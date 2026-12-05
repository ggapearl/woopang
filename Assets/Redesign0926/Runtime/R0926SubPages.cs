using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 창 안의 아래 쪽 — 12-03 대표님 「'주최수칙 보기' … 우측에서 좌측으로 슬라이드로 발생하도록 하고, 다시 돌아갈 때도 슬라이드로 … 스와이프를 통해서 돌아가기」 ·
/// 「'보물찾기' 아래 '&lt;이 위치에 보물 숨기기' 이런식으로 … 좌측에서 우측으로 스와이프하면 이전 페이지(보물찾기 탭) 로 슬라이드로 이동」 ·
/// 「우팡앱에 있어서 향후 만드는 페이지 로직은 이렇게 하는게 일반적일 것 같으니까」 (규칙: docs/claude/unity-app.md 「창 안의 아래 쪽」).
/// 창 하나에 첫 쪽(home) 하나 + 아래 쪽 여럿. 아래 쪽은 오른쪽에서 밀려 들어오고, 그동안 밑의 쪽은 왼쪽으로 같이 밀려 나가며 옅어진다
/// (물방울 · 네온 모드에선 쪽 바탕을 그리지 않아 겹쳐 비친다 — 설정 › 개인정보처리방침 R0926PrivacyPage 와 같은 움직임).
///  · 아래 쪽 위에서 오른쪽으로 밀면 뒤로 — 쪽이 손가락을 따라 나가고 첫 쪽이 왼쪽 끝에 붙어 돌아온다 (놓으면 닫히거나 제자리)
///  · 왼쪽으로 밀기는 받지 않는다 — 하단 탭 넘기기(R0926TabPager)가 다음 탭으로 넘긴다
///  · 아래 쪽에서 다른 아래 쪽으로(주최수칙 → 숨기기 양식)는 앞 쪽이 왼쪽으로 나가고 새 쪽이 들어온다. 뒤로는 늘 첫 쪽
///  · 창이 닫혀도 떠 있던 쪽은 그대로 — 다시 열면 보던 쪽 그대로다 (움직이던 중이면 마저 끝낸 자리)
/// </summary>
public class R0926SubPages : MonoBehaviour
{
    [Tooltip("첫 쪽 — 아래 쪽이 들어오면 왼쪽으로 밀려 나가며 옅어진다")]
    [SerializeField] private RectTransform home;
    [Tooltip("아래 쪽들 (꺼 둔 채) — Open 으로 연다")]
    [SerializeField] private RectTransform[] pages = new RectTransform[0];
    [Tooltip("첫 쪽과 같이 밀려 나가고 옅어지는 것 — 첫 쪽이 둘로 나뉜 창 (프로필 카드: home = TopPanel · 여기 BottomPanel)")]
    [SerializeField] private RectTransform[] homeAlso = new RectTransform[0];
    [Tooltip("첫 쪽에서만 보이는 것 (제목 옆 '주최수칙 보기') — 첫 쪽과 같이 옅어지고 눌리지 않는다")]
    [SerializeField] private CanvasGroup[] homeOnly = new CanvasGroup[0];
    [Header("움직임")]
    [Tooltip("들어오고 나가는 데 걸리는 시간 (초)")]
    [SerializeField] private float slideTime = 0.22f;
    [Tooltip("이만큼(쪽 폭 비율) 오른쪽으로 밀고 놓으면 뒤로")]
    [SerializeField] private float backAt = 0.3f;
    [Tooltip("이보다 빠르게 오른쪽으로 튕기면 짧게 밀어도 뒤로 (캔버스 단위/초)")]
    [SerializeField] private float backFlick = 1000f;

    private const float DecidePx = 14f;   // 다른 끌기들(R0926TabPager · SwipePanelController · R0926SwipeDismiss)과 같은 순간에 방향을 정한다

    private RectTransform cur, prev;      // 떠 있는(들어오는 · 나가는) 쪽 · 그 밑에서 왼쪽으로 나가는 앞 쪽
    private float slide = 1f;             // 0 = 오른쪽 밖 · 1 = 제자리
    private bool closing;
    private CanvasGroup homeGroup;
    private readonly Dictionary<RectTransform, CanvasGroup> groups = new Dictionary<RectTransform, CanvasGroup>();

    private enum Phase { Idle, Pending, Ignored, Dragging }
    private Phase phase;
    private Pointer tracked;
    private Vector2 startPos, lastPos;
    private float lastTime, velocity;
    private ScrollRect frozen;
    private R0926SwipeDismiss sheet;
    private Canvas rootCanvas;

    private static readonly List<R0926SubPages> live = new List<R0926SubPages>();
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => live.Clear();

    /// <summary>손가락으로 밀어 뒤로 가기로 정해졌다 (나가는 움직임이 시작될 때) — 그 쪽을 알려 준다. Back() 으로 닫을 때는 부르지 않는다</summary>
    public Action<RectTransform> SwipedBack;

    /// <summary>지금 떠 있는 아래 쪽 (없거나 나가는 중이면 null)</summary>
    public RectTransform Current => closing ? null : cur;

    /// <summary>들어오거나 나가는 중 · 손가락이 잡고 있다</summary>
    public bool Moving => cur != null && (closing || slide < 1f || phase == Phase.Dragging);

    /// <summary>들어온 만큼 (0 = 첫 쪽만 · 1 = 아래 쪽이 다 들어옴)</summary>
    public float Shown => cur == null ? 0f : Eased();

    /// <summary>그 쪽이 떠 있다 (나가는 중은 빼고)</summary>
    public bool IsShowing(RectTransform page) => page != null && cur == page && !closing;

    /// <summary>root 아래 어느 창에든 아래 쪽이 떠 있다 (나가는 중은 빼고) — 그 위 오른쪽 밀기는 '뒤로' 몫 (SwipePanelController 가 묻는다)</summary>
    public static bool ShowingIn(Transform root)
    {
        foreach (var p in live)
            if (p != null && p.isActiveAndEnabled && p.cur != null && !p.closing && (root == null || p.transform.IsChildOf(root))) return true;
        return false;
    }

    /// <summary>손가락이 아래 쪽을 잡고 뒤로 끄는 중</summary>
    public static bool Dragging
    {
        get
        {
            foreach (var p in live) if (p != null && p.phase == Phase.Dragging) return true;
            return false;
        }
    }

    /// <summary>아래 쪽을 연다 — 오른쪽에서 밀려 들어온다 (instant 면 바로 제자리). 다른 아래 쪽이 떠 있었으면 그 쪽이 왼쪽으로 나간다</summary>
    public void Open(RectTransform page, bool instant = false)
    {
        if (page == null) return;
        if (phase == Phase.Dragging) EndDrag();
        phase = Phase.Idle;
        if (cur == page)
        {
            closing = false;
            if (instant) { slide = 1f; DropPrev(); }
            Place();
            return;
        }
        DropPrev();
        if (cur != null)
        {
            if (closing || !isActiveAndEnabled || instant) Park(cur);   // 나가던 쪽 · 창이 꺼져 있다 — 겹쳐 움직이지 않고 바로 치운다
            else prev = cur;
        }
        cur = page;
        closing = false;
        slide = instant || !isActiveAndEnabled ? 1f : 0f;
        if (!page.gameObject.activeSelf) page.gameObject.SetActive(true);
        if (slide >= 1f) DropPrev();
        Place();
    }

    /// <summary>첫 쪽으로 — 떠 있는 쪽이 오른쪽으로 나간다 (instant 면 바로)</summary>
    public void Back(bool instant = false)
    {
        if (phase == Phase.Dragging) EndDrag();
        phase = Phase.Idle;
        if (cur == null) { Place(); return; }
        DropPrev();
        if (instant || !isActiveAndEnabled) { Park(cur); cur = null; closing = false; slide = 1f; Place(); return; }
        closing = true;
    }

    /// <summary>머리 줄 「‹ 쪽 이름」 — 버튼에 바로 잇는다 (Back 은 인자가 있어 버튼에 못 붙인다)</summary>
    public void GoBack() => Back();

    // 처음 켜질 때 — 떠 있지 않은 아래 쪽은 꺼 둔 제자리로 (적용이 꺼 두지만, 손으로 켜 둔 쪽이 첫 쪽을 가리지 않게)
    private void Awake()
    {
        foreach (var p in pages) if (p != null && p != cur) Park(p);
    }

    private void OnEnable()
    {
        if (!live.Contains(this)) live.Add(this);
        Place();
    }

    // 움직이던 중에 창이 닫혔다 — 마저 끝낸 자리로 (나가던 쪽은 나간 것으로, 들어오던 쪽은 들어온 것으로)
    private void OnDisable()
    {
        live.Remove(this);
        if (phase == Phase.Dragging) EndDrag();
        phase = Phase.Idle;
        DropPrev();
        if (cur != null && closing) { Park(cur); cur = null; }
        closing = false;
        slide = 1f;
        Place();
    }

    private void Update()
    {
        Swipe();
        if (phase == Phase.Dragging || cur == null) return;
        float target = closing ? 0f : 1f;
        if (slide != target)
        {
            slide = Mathf.MoveTowards(slide, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, slideTime));
            Place();
        }
        if (!closing && slide >= 1f && prev != null) { DropPrev(); Place(); }
        if (closing && slide <= 0f)
        {
            Park(cur);
            cur = null;
            closing = false;
            slide = 1f;
            Place();
        }
    }

    // ── 밀어서 뒤로 ──
    private void Swipe()
    {
        if (phase == Phase.Idle)
        {
            if (cur == null || closing || slide < 1f) return;   // 들어오는 중 · 나가는 중엔 잡지 않는다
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
        if (cur == null) { phase = Phase.Ignored; return; }
        Vector2 now = tracked.position.ReadValue();
        if (phase == Phase.Pending)
        {
            Vector2 d = now - startPos;
            if (d.magnitude < DecidePx) return;
            if (d.x <= 0f || d.x < Mathf.Abs(d.y) * 1.3f || Busy()) { phase = Phase.Ignored; return; }
            phase = Phase.Dragging;
            startPos = lastPos = now;   // 여기서부터 따라간다 (판단 거리만큼 튀지 않게)
            lastTime = Time.unscaledTime;
            velocity = 0f;
            frozen = cur.GetComponentInChildren<ScrollRect>();
            if (frozen != null) { frozen.StopMovement(); frozen.enabled = false; }   // 옆으로 미는 동안 글이 위아래로 흔들리지 않게
            if (sheet == null) sheet = GetComponentInParent<R0926SwipeDismiss>(true);
            if (sheet != null) sheet.HoldClicks();   // 손을 뗄 때 밑의 버튼이 눌리지 않게
        }
        if (phase != Phase.Dragging) return;
        float scale = Scale;
        float w = Mathf.Max(1f, cur.rect.width);
        float x = Mathf.Clamp((now.x - startPos.x) / scale, 0f, w);
        float dt = Time.unscaledTime - lastTime;
        if (dt > 0.0001f) velocity = Mathf.Lerp(velocity, (now.x - lastPos.x) / scale / dt, 0.5f);
        lastPos = now;
        lastTime = Time.unscaledTime;
        slide = 1f - Mathf.Pow(x / w, 1f / 3f);   // Place 의 부드럽게를 거꾸로 — 쪽 왼쪽 끝이 손가락이 간 만큼
        Place();
    }

    private void Begin(Vector2 at)
    {
        phase = Phase.Ignored;
        if (Busy() || R0926KeyboardSwipe.Claims(at) || R0926PhotoStrip.Covers(at)) return;
        var es = EventSystem.current;
        if (es == null) return;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(cur)) return;   // 쪽 위가 아니거나 다른 창에 가려짐
        var handler = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
        if (handler != null && handler.transform.IsChildOf(cur))
        {
            var sr = handler.GetComponent<ScrollRect>();
            if (sr == null || sr.horizontal) return;   // 슬라이더 · 입력창 · 가로 목록 — 그쪽 끌기
        }
        startPos = at;
        phase = Phase.Pending;
    }

    // 다른 손가락 일 — 그동안은 뒤로 끌지 않는다
    private static bool Busy() =>
        R0926SwipeDismiss.AnyDragging || R0926TabPager.Paging || R0926PhotoReorder.Holding || R0926DockSlotSwap.Switching;

    private void Release()
    {
        EndDrag();
        float gone = 1f - Eased();   // 0 = 제자리 · 1 = 다 나감
        if (velocity > -backFlick && (gone > backAt || velocity > backFlick))
        {
            var page = cur;
            closing = true;
            SwipedBack?.Invoke(page);
        }
    }

    private void EndDrag()
    {
        if (frozen != null) frozen.enabled = true;
        frozen = null;
        if (sheet != null) sheet.ReleaseClicks();
    }

    // ── 자리 ──
    private float Scale
    {
        get
        {
            if (rootCanvas == null) { var c = GetComponentInParent<Canvas>(true); rootCanvas = c != null ? c.rootCanvas : null; }
            return rootCanvas != null ? rootCanvas.scaleFactor : 1f;
        }
    }

    private float Eased() => 1f - Mathf.Pow(1f - Mathf.Clamp01(slide), 3f);

    private void Place()
    {
        float e = cur != null ? Eased() : 0f;
        float w = cur != null ? cur.rect.width : home != null ? home.rect.width : 0f;
        if (cur != null)
        {
            SetX(cur, (1f - e) * w);
            Fade(Group(cur), 1f, true);
        }
        if (prev != null)
        {
            // 앞 아래 쪽 — 새 쪽 왼쪽 끝에 붙어 같이 밀려 나가며 옅어진다. 첫 쪽은 그동안 다 나가 있다
            SetX(prev, -e * w);
            Fade(Group(prev), 1f - e, false);
        }
        float he = prev != null ? 1f : e;
        if (home != null)
        {
            SetX(home, -he * w);
            if (homeGroup == null && !home.TryGetComponent(out homeGroup)) homeGroup = home.gameObject.AddComponent<CanvasGroup>();
            Fade(homeGroup, 1f - he, he < 0.5f);
        }
        if (homeAlso != null)
            foreach (var t in homeAlso)
                if (t != null) { SetX(t, -he * w); Fade(Group(t), 1f - he, he < 0.5f); }
        if (homeOnly != null)
            foreach (var g in homeOnly)
                if (g != null) Fade(g, 1f - he, he < 0.5f);
    }

    private static void SetX(RectTransform t, float x)
    {
        var p = t.anchoredPosition;
        if (p.x != x) t.anchoredPosition = new Vector2(x, p.y);
    }

    private static void Fade(CanvasGroup g, float a, bool touch)
    {
        if (g.alpha != a) g.alpha = a;
        if (g.blocksRaycasts != touch) g.blocksRaycasts = touch;
    }

    private CanvasGroup Group(RectTransform t)
    {
        if (groups.TryGetValue(t, out var g) && g != null) return g;
        if (!t.TryGetComponent(out g)) g = t.gameObject.AddComponent<CanvasGroup>();
        groups[t] = g;
        return g;
    }

    // 다 나간 쪽 — 끄고 제자리 · 제 밝기로 (다음에 다시 열 때 그대로 쓴다)
    private void Park(RectTransform t)
    {
        if (t == null) return;
        SetX(t, 0f);
        Fade(Group(t), 1f, true);
        if (t.gameObject.activeSelf) t.gameObject.SetActive(false);
    }

    private void DropPrev()
    {
        if (prev == null) return;
        var p = prev;
        prev = null;
        if (p != cur) Park(p);
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 움직임을 건너뛰고 지금 가는 자리로</summary>
    public void EditorSettle()
    {
        if (cur == null) return;
        if (closing) { Park(cur); cur = null; closing = false; slide = 1f; }
        else { slide = 1f; DropPrev(); }
        Place();
    }
#endif
}
