using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 메시지 목록 ↔ 대화방을 '메시지 안에서' 옆으로 넘긴다 (2026-10-04 대표님: 대화방에서 나올 때마다 목록이 아래에서
/// 다시 올라와 껐다 켜는 느낌이었다).
///  · 목록 → 대화방: 대화방이 오른쪽에서 밀려 들어오고 목록은 왼쪽으로 살짝 비켜났다가 꺼진다
///  · ← · 뒤로가기: 대화방이 오른쪽으로 빠지고 목록이 제자리로 돌아온 뒤 원래 ← 를 누른다(정리 로직은 그대로)
///  · 대화방을 왼쪽에서 오른쪽으로 밀면 ← 와 같다 — 대화방이 손가락을 따라 빠지고 목록이 왼쪽에서 따라 들어온다. 놓으면 마저 목록으로 · 덜 밀었으면 제자리
///    (12-05 대표님 「채팅창에서 좌측에서 우측으로 스와이프 했을 때 해당 채팅창을 나와서 '메세지창' 으로 이동하도록」).
///    위아래 · 왼쪽 밀기 · 입력칸 · 가로 목록 · 키보드 위 입력줄 · 대화방 위에 뜬 창(신고 · 메뉴 · 사진)은 손가락을 놓는다
///  · 깜빡임 없이 (12-05 저녁 대표님 「메세지창에서 채팅창 들어갈 때 한번 깜빡이면서 들어가지는데」):
///    대화방은 켜지는 그 프레임부터 오른쪽 밖에 있다 (예전엔 첫 프레임에 제자리에 한 번 그려진 뒤 밖으로 옮겨져 들어왔다) ·
///    두 창이 같이 떠 있는 동안 대화방 그늘은 걷는다 (예전엔 그늘 35% 두 겹이 0.3초 겹쳐 확 어두워졌다가 목록이 꺼지며 다시 밝아졌다)
/// 패널 켜고 끄기·대화 정리는 MessagePanelManager 그대로 — 이 컴포넌트는 그 사이의 움직임만 맡는다.
/// 늘 켜져 있는 오브젝트(메시지 매니저 쪽)에 붙인다.
/// </summary>
public class R0926ChatNav : MonoBehaviour
{
    public static R0926ChatNav Instance { get; private set; }

    [SerializeField] private GameObject messagePanel;
    [SerializeField] private GameObject chatPanel;
    [SerializeField] private RectTransform messageSheet;
    [SerializeField] private RectTransform chatSheet;
    [SerializeField] private R0926SlideIn messageSlide;
    [SerializeField] private R0926SlideIn chatSlide;
    [Tooltip("원래 ← 버튼 — 넘긴 뒤에 대신 누른다")]
    [SerializeField] private Button backButton;
    [SerializeField] private float duration = 0.3f;
    [Tooltip("한 프레임에 넘기는 시간의 끝 (초) — 대화방을 켠 첫 프레임이 무거우면(배치 · 사진) 그 시간만큼 한 번에 건너뛰어 대화방이 70% 들어온 자리에서 갑자기 나타났다 (12-05 밤 · 깜빡임). 느린 프레임은 이만큼만 넘긴다")]
    [SerializeField] private float maxStep = 1f / 30f;
    [Tooltip("목록이 비켜나는 정도 (시트 폭 대비)")]
    [SerializeField] private float parallax = 0.28f;
    [Header("밀어서 목록으로 (12-05)")]
    [Tooltip("이만큼(폭 비율) 오른쪽으로 밀고 놓으면 목록으로")]
    [SerializeField] private float backAt = 0.3f;
    [Tooltip("이보다 빠르게 오른쪽으로 튕기면 짧게 밀어도 목록으로 (캔버스 단위/초)")]
    [SerializeField] private float backFlick = 1000f;

    private const float DecidePx = 14f;   // 다른 끌기들(끌어 닫기 · 하단 탭 넘기기)과 같은 순간에 방향을 정한다
    private enum Phase { Idle, Pending, Ignored, Dragging }
    private Phase phase;
    private Pointer tracked;
    private Vector2 startPos, lastPos;
    private float lastTime, velocity, dragW, dragX;
    private ScrollRect frozen;
    private R0926SwipeDismiss chatSwipe;
    private Canvas rootCanvas;
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    private Coroutine running;
    private float msgApplied, chatApplied;   // 지금 더해 둔 가로 오프셋 (안전영역·다른 배치와 겹쳐도 정확히 되돌리게 증분으로만)

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void OnDisable()
    {
        if (phase == Phase.Dragging) EndDrag();
        phase = Phase.Idle;
    }

    private void Update() => Swipe();

    /// <summary>목록에서 넘기며 대화방을 막 켰다 (MessagePanelManager.OpenChatRoom) — 그 자리에서 대화방 그늘을 걷는다.
    /// 켜기 전엔 그늘 부품이 아직 깨어나지 않았을 수 있어(처음 여는 대화방) 켠 뒤에 부른다</summary>
    public void ChatShown()
    {
        if (running != null) ChatDim(false);
    }

    // 대화방 그늘 — 목록이 밑에 같이 떠 있는 동안은 끈다 (목록 그늘 한 겹만)
    private void ChatDim(bool on)
    {
        if (chatSwipe == null && chatSheet != null) chatSwipe = chatSheet.GetComponent<R0926SwipeDismiss>();
        if (chatSwipe != null) chatSwipe.HideDim(!on);
    }

    /// <summary>목록이 떠 있을 때 대화방을 열기 직전에 부른다 — 대화방은 아래에서 올라오지 않고 옆에서 들어온다</summary>
    public bool TryPushFromList()
    {
        if (messagePanel == null || !messagePanel.activeInHierarchy || chatSheet == null) return false;
        if (chatSlide != null) chatSlide.SkipNext();
        SetChat(Width()); SetMsg(0f);   // 켜지는 그 프레임부터 오른쪽 밖 (폭은 꺼져 있어도 읽힌다 — 다음 프레임에 한 번 더 맞춘다)
        Run(Push());
        return true;
    }

    /// <summary>← · 뒤로가기 — 목록으로 옆으로 돌아간다</summary>
    public void Back()
    {
        if (running != null) return;
        if (chatPanel == null || !chatPanel.activeInHierarchy || messagePanel == null || chatSheet == null)
        {
            if (backButton != null) backButton.onClick.Invoke();
            return;
        }
        Run(Pop());
    }

    private void Run(IEnumerator r)
    {
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(r);
    }

    private IEnumerator Push()
    {
        yield return null;   // 대화방이 켜지고 배치가 잡힌 다음 프레임부터 (폭을 읽는다)
        float w = Width();
        SetChat(w); SetMsg(0f);
        ChatDim(false);
        for (float t = 0f; t < duration; t += Step())
        {
            float e = Ease(t / duration);
            SetChat(w * (1f - e));
            SetMsg(-w * parallax * e);
            yield return null;
        }
        SetChat(0f);
        SetMsg(0f);
        if (messagePanel != null) messagePanel.SetActive(false);   // 예전처럼 대화방에 있는 동안 목록은 꺼 둔다
        ChatDim(true);   // 같은 프레임에 — 목록 그늘이 걷히는 순간 대화방 그늘
        running = null;
    }

    private IEnumerator Pop() => Pop(-1f, 0f);

    // from < 0 — ← · 뒤로가기 (처음부터) · 아니면 손가락이 from 까지 끌어 놓았다 (목록은 이미 켜져 있다)
    private IEnumerator Pop(float from, float w)
    {
        if (from < 0f)
        {
            // 키패드(또는 이모지 창)가 떠 있으면 대화방이 빠지기 시작할 때 같이 내린다 (11-30) — 창은 키패드 몫만 덜고,
            // 옆으로 빠지는 몫은 키보드 처리기가 건드리지 않는다 (예전엔 제자리로 당겨 오른쪽으로 빠지다가 왼쪽으로 살짝 되돌아왔다)
            var kb = Keyboard();
            if (kb != null && kb.KeyboardUp) kb.DismissBySwipe();
            w = Width();
            from = 0f;
            if (messageSlide != null) messageSlide.SkipNext();
            messagePanel.SetActive(true);
            ChatDim(false);
            SetMsg(-w * parallax);
        }
        float start = Mathf.Clamp01(from / w), left = duration * (1f - start);
        for (float t = 0f; t < left; t += Step())
        {
            float e = start + (1f - start) * Ease(t / left);
            SetChat(w * e);
            SetMsg(-w * parallax * (1f - e));
            yield return null;
        }
        SetChat(0f);
        SetMsg(0f);
        running = null;
        // 원래 ← — 대화 정리(폴링 멈춤·읽음 시간) 후 목록을 다시 연다. 그때 목록이 꺼졌다 켜지며 아래에서 올라오지 않게 한 번 건너뛴다
        if (messageSlide != null) messageSlide.SkipNext();
        if (backButton != null) backButton.onClick.Invoke();
        if (messageSlide != null) messageSlide.ClearSkip();
    }

    // 덜 밀고 놓았다 — 대화방이 제자리로, 목록은 왼쪽으로 비켜났다가 다시 꺼진다 (Push 끝과 같게)
    private IEnumerator Stay(float from, float w)
    {
        float start = Mathf.Clamp01(from / w), left = Mathf.Max(0.08f, duration * start);
        for (float t = 0f; t < left; t += Step())
        {
            float e = start * (1f - Ease(t / left));
            SetChat(w * e);
            SetMsg(-w * parallax * (1f - e));
            yield return null;
        }
        SetChat(0f);
        SetMsg(0f);
        if (messagePanel != null && chatPanel != null && chatPanel.activeInHierarchy) messagePanel.SetActive(false);
        ChatDim(true);
        running = null;
    }

    // ── 밀어서 목록으로 (12-05) ──
    private void Swipe()
    {
        if (phase == Phase.Idle)
        {
            if (running != null || chatPanel == null || !chatPanel.activeInHierarchy || chatSheet == null || messagePanel == null) return;
            tracked = null;
            foreach (var d in InputSystem.devices)
                if (d is Pointer p && d.enabled && p.press.wasPressedThisFrame) { tracked = p; break; }
            if (tracked != null) Begin(tracked.position.ReadValue());
            return;
        }
        if (tracked == null || !tracked.added || !tracked.press.isPressed)
        {
            if (phase == Phase.Dragging) Release();
            phase = Phase.Idle;
            return;
        }
        Vector2 now = tracked.position.ReadValue();
        if (phase == Phase.Pending)
        {
            Vector2 d = now - startPos;
            if (d.magnitude < DecidePx) return;
            if (d.x <= 0f || d.x < Mathf.Abs(d.y) * 1.3f || R0926SwipeDismiss.AnyDragging || !chatPanel.activeInHierarchy) { phase = Phase.Ignored; return; }
            StartDrag(now);
        }
        if (phase != Phase.Dragging) return;
        if (!chatPanel.activeInHierarchy) { EndDrag(); phase = Phase.Ignored; SetChat(0f); SetMsg(0f); ChatDim(true); return; }   // 끄는 도중 다른 길로 닫혔다
        float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
        float x = Mathf.Clamp((now.x - startPos.x) / scale, 0f, dragW);
        float dt = Time.unscaledTime - lastTime;
        if (dt > 0.0001f) velocity = Mathf.Lerp(velocity, (now.x - lastPos.x) / scale / dt, 0.5f);
        lastPos = now;
        lastTime = Time.unscaledTime;
        dragX = x;
        SetChat(x);
        SetMsg(-dragW * parallax * (1f - x / dragW));
    }

    private void Begin(Vector2 at)
    {
        phase = Phase.Ignored;
        if (chatSwipe == null) chatSwipe = chatSheet.GetComponent<R0926SwipeDismiss>();
        if (chatSwipe != null && chatSwipe.Busy) return;
        if (R0926SwipeDismiss.AnyDragging || R0926KeyboardSwipe.Claims(at)) return;
        var es = EventSystem.current;
        if (es == null) return;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(chatSheet)) return;   // 대화방 위가 아니거나 그 위에 뜬 창(신고 · 사진)에 가려짐
        for (var t = hits[0].gameObject.transform; t != null && t != chatSheet; t = t.parent)
            if (t.name == "Popover0926") return;   // '···' 메뉴
        frozen = null;
        var handler = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
        if (handler != null && handler.transform.IsChildOf(chatSheet))
        {
            var sr = handler.GetComponent<ScrollRect>();
            if (sr == null || sr.horizontal) return;   // 입력칸 · 슬라이더 · 가로 목록 — 그쪽 끌기
            frozen = sr;
        }
        startPos = at;
        phase = Phase.Pending;
    }

    private void StartDrag(Vector2 now)
    {
        phase = Phase.Dragging;
        startPos = lastPos = now;   // 여기서부터 따라간다 (판단 거리만큼 튀지 않게)
        lastTime = Time.unscaledTime;
        velocity = dragX = 0f;
        if (rootCanvas == null) { var c = chatSheet.GetComponentInParent<Canvas>(true); rootCanvas = c != null ? c.rootCanvas : null; }
        if (frozen != null) { frozen.StopMovement(); frozen.enabled = false; }   // 옆으로 미는 동안 말풍선이 위아래로 흔들리지 않게
        if (chatSwipe != null) chatSwipe.HoldClicks();   // 손을 뗄 때 밑의 말풍선 · 버튼이 눌리지 않게
        var kb = Keyboard();
        if (kb != null && kb.KeyboardUp) kb.DismissBySwipe();
        dragW = Width();
        if (messageSlide != null) messageSlide.SkipNext();
        messagePanel.SetActive(true);   // 밑에서 따라 들어올 목록 (← 와 같은 길)
        ChatDim(false);
        SetMsg(-dragW * parallax);
    }

    private void Release()
    {
        EndDrag();
        float gone = dragW > 0f ? dragX / dragW : 0f;
        if (velocity > -backFlick && (gone > backAt || velocity > backFlick)) Run(Pop(dragX, dragW));
        else Run(Stay(dragX, dragW));
    }

    private void EndDrag()
    {
        if (frozen != null) frozen.enabled = true;
        frozen = null;
        if (chatSwipe != null) chatSwipe.ReleaseClicks();
    }

    private MobileKeyboardHandler keyboard;
    private MobileKeyboardHandler Keyboard()
    {
        if (keyboard == null && chatPanel != null) keyboard = chatPanel.GetComponentInChildren<MobileKeyboardHandler>(true);
        return keyboard;
    }

    private float Width()
    {
        float w = chatSheet != null ? chatSheet.rect.width : 0f;
        if (w <= 1f && messageSheet != null) w = messageSheet.rect.width;
        return Mathf.Max(w, 400f) + 40f;
    }

    private void SetChat(float x)
    {
        if (chatSheet == null) return;
        chatSheet.anchoredPosition += new Vector2(x - chatApplied, 0f);
        chatApplied = x;
    }

    private void SetMsg(float x)
    {
        if (messageSheet == null) return;
        messageSheet.anchoredPosition += new Vector2(x - msgApplied, 0f);
        msgApplied = x;
    }

    // 넘기는 시계 — 무거운 프레임 하나가 움직임을 먹지 않게
    private float Step() => Mathf.Min(Time.unscaledDeltaTime, maxStep);

    private static float Ease(float p)
    {
        p = Mathf.Clamp01(p);
        return 1f - Mathf.Pow(1f - p, 3f);
    }
}
