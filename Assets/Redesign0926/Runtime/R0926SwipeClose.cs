using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 오른쪽으로 밀어 닫기 — 따로 뜨는 창의 한 장(반려동물 카드 등)을 ‹ 처럼
/// (12-05 밤 대표님 「아이디 옆 배지 버튼 눌렀을 때도 좌측상단에 뒤로가기 버튼 만들어주고 이 역시 좌측에서 우측으로 스와이프하면 이전 페이지로(프로필페이지)」).
///  · 장 위에서 오른쪽으로 밀면 장(page)이 손가락을 따라 나가고 뒤 그늘(dim)은 제자리에서 옅어진다 — 밑의 화면(프로필)이 드러난다
///  · 놓으면 그만큼 마저 나가며 back(‹ · 뒤로가기와 같은 길)을 누르거나, 덜 밀었으면 제자리로
///  · 위아래(글 넘기기) · 왼쪽 밀기는 손가락을 놓는다. 판단 거리(14px) · 문턱(폭 30% · 1000/초)은 R0926PrivacyPage · R0926ShopSheet 와 같다
///  · 장 안의 카드 자리는 창이 매 프레임 맞추므로(R0926PetModal.FitCards) 카드가 아니라 장(page)을 옮긴다
/// </summary>
public class R0926SwipeClose : MonoBehaviour
{
    [Tooltip("손가락을 따라 움직일 장 (비우면 이 오브젝트)")]
    [SerializeField] private RectTransform page;
    [Tooltip("장 안의 뒤 그늘 — 장과 함께 가지 않고 제자리에서 옅어진다 (없어도 된다)")]
    [SerializeField] private Image dim;
    [Tooltip("다 밀면 누를 버튼 — ‹ (뒤로가기와 같은 길)")]
    [SerializeField] private Button back;
    [Tooltip("이만큼(장 폭 비율) 오른쪽으로 밀고 놓으면 닫힌다")]
    [SerializeField] private float backAt = 0.3f;
    [Tooltip("이보다 빠르게 오른쪽으로 튕기면 짧게 밀어도 닫힌다 (캔버스 단위/초)")]
    [SerializeField] private float backFlick = 1000f;

    private const float DecidePx = 14f, OutTime = 0.16f, HomeTime = 0.2f;
    private enum Phase { Idle, Pending, Ignored, Dragging, Settling }
    private Phase phase;
    private Pointer tracked;
    private Vector2 startPos, lastPos;
    private float lastTime, velocity;
    private float x, from, to, settleT, settleTime;
    private float dimAlpha = -1f;
    private Button pressed;
    private readonly List<ScrollRect> frozen = new List<ScrollRect>();
    private Canvas rootCanvas;
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    /// <summary>손가락이 장을 잡고 있다 (시험용)</summary>
    public bool Dragging => phase == Phase.Dragging;
    /// <summary>지금 밀린 만큼 (캔버스 단위 · 시험용)</summary>
    public float Offset => x;

    private RectTransform Page => page != null ? page : (RectTransform)transform;

    private void OnDisable()
    {
        Unfreeze();
        LetButtonGo();
        phase = Phase.Idle;
        Apply(0f);
    }

    private void Update()
    {
        if (phase == Phase.Settling) { Settle(); return; }
        Track();
    }

    private void Track()
    {
        if (phase == Phase.Idle)
        {
            tracked = null;
            foreach (var d in InputSystem.devices)
                if (d is Pointer p && d.enabled && p.press.wasPressedThisFrame) { tracked = p; break; }
            if (tracked != null) Begin(tracked.position.ReadValue());
            return;
        }
        if (tracked == null || !tracked.added || !tracked.press.isPressed)
        {
            if (phase == Phase.Dragging) Release();
            else phase = Phase.Idle;
            return;
        }
        Vector2 now = tracked.position.ReadValue();
        if (phase == Phase.Pending)
        {
            Vector2 d = now - startPos;
            if (d.magnitude < DecidePx) return;
            if (d.x <= 0f || d.x < Mathf.Abs(d.y) * 1.3f) { phase = Phase.Ignored; return; }
            phase = Phase.Dragging;
            startPos = lastPos = now;   // 여기서부터 따라간다 (판단 거리만큼 튀지 않게)
            lastTime = Time.unscaledTime;
            velocity = 0f;
            Freeze();
            HoldButton();
        }
        if (phase != Phase.Dragging) return;
        float scale = Scale();
        float w = Width();
        float nx = Mathf.Clamp((now.x - startPos.x) / scale, 0f, w);
        float dt = Time.unscaledTime - lastTime;
        if (dt > 0.0001f) velocity = Mathf.Lerp(velocity, (now.x - lastPos.x) / scale / dt, 0.5f);
        lastPos = now;
        lastTime = Time.unscaledTime;
        Apply(nx);
    }

    private void Begin(Vector2 at)
    {
        phase = Phase.Ignored;
        var es = EventSystem.current;
        if (es == null || back == null) return;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(transform)) return;   // 장 위가 아니거나 다른 창에 가려짐
        // 가로로 굴리는 칸(사진 넘기기 등) 위에선 그 칸 몫
        var sr = hits[0].gameObject.GetComponentInParent<ScrollRect>();
        if (sr != null && sr.horizontal && sr.transform.IsChildOf(transform)) return;
        pressed = hits[0].gameObject.GetComponentInParent<Button>();
        startPos = at;
        phase = Phase.Pending;
    }

    private void Release()
    {
        Unfreeze();
        float w = Width();
        bool go = velocity > -backFlick && (x / w > backAt || velocity > backFlick);
        StartSettle(go ? w : 0f, go ? OutTime : HomeTime);
    }

    private void StartSettle(float target, float time)
    {
        phase = Phase.Settling;
        from = x;
        to = target;
        settleT = 0f;
        settleTime = Mathf.Max(0.05f, time * Mathf.Abs(target - x) / Mathf.Max(1f, Width()));
    }

    private void Settle()
    {
        settleT += Mathf.Min(Time.unscaledDeltaTime, 1f / 30f);
        float k = Mathf.Clamp01(settleT / settleTime);
        float e = 1f - Mathf.Pow(1f - k, 3f);
        Apply(Mathf.Lerp(from, to, e));
        if (k < 1f) return;
        phase = Phase.Idle;
        LetButtonGo();
        if (to > 0f && back != null) back.onClick.Invoke();   // 다 나갔다 — ‹ 와 같은 길로 닫는다 (창이 꺼지면 OnDisable 이 제자리로)
        if (isActiveAndEnabled) Apply(0f);                    // 안 닫혔으면(또는 덜 밀었으면) 제자리
    }

    // 장을 x 만큼 오른쪽으로 · 그늘은 제자리에서 옅게
    private void Apply(float nx)
    {
        x = nx;
        var rt = Page;
        if (rt == null) return;
        rt.anchoredPosition = new Vector2(nx, rt.anchoredPosition.y);
        if (dim == null) return;
        if (dimAlpha < 0f) dimAlpha = dim.color.a;
        var drt = dim.rectTransform;
        if (drt.IsChildOf(rt)) drt.anchoredPosition = new Vector2(-nx, drt.anchoredPosition.y);
        var c = dim.color;
        c.a = dimAlpha * (1f - Mathf.Clamp01(nx / Width()));
        dim.color = c;
    }

    // 옆으로 미는 동안 장 안의 글이 위아래로 흔들리지 않게
    private void Freeze()
    {
        frozen.Clear();
        foreach (var sr in Page.GetComponentsInChildren<ScrollRect>())
        {
            if (!sr.enabled) continue;
            sr.StopMovement();
            sr.enabled = false;
            frozen.Add(sr);
        }
    }

    private void Unfreeze()
    {
        foreach (var sr in frozen) if (sr != null) sr.enabled = true;
        frozen.Clear();
    }

    // 손을 뗄 때 누른 버튼이 눌리지 않게 — 끝날 때까지 꺼 둔다
    private void HoldButton()
    {
        if (pressed != null && pressed.enabled) pressed.enabled = false;
        else pressed = null;
    }

    private void LetButtonGo()
    {
        if (pressed != null) pressed.enabled = true;
        pressed = null;
    }

    private float Width() => Mathf.Max(1f, Page.rect.width);

    private float Scale()
    {
        if (rootCanvas == null) { var c = GetComponentInParent<Canvas>(true); rootCanvas = c != null ? c.rootCanvas : null; }
        return rootCanvas != null && rootCanvas.scaleFactor > 0f ? rootCanvas.scaleFactor : 1f;
    }
}
