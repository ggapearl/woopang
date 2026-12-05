using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 하단 탭 — 열린 칸 강조 · 누르면 움찔 · 탭 줄 위에서 밀어 고르기 · 꺼진 칸 대역.
/// 12-03 대표님 「하단탭에서 열려있는 탭이 있는 경우 하단탭에 '닫기' 버튼 말고 해당 창이 열려있는 다는 느낌이 들도록 적당히 포커싱된 느낌 …
/// 해당 부분을 터치했을 때 하단탭 바 전체가 살짝 반응해서 애니메이션이 있도록 (살짝 움찔하는) … 첨부한 사진처럼 열려있는 부분에 적당히 하이라이트를 줘서
/// 어떤 탭이 열려있는지 … 이 하단버튼들 내에서도 스와이프를 통해서 해당 탭으로 이동」.
///  · 강조 (12-04 대표님 「좀 너무 뻔한느낌 … 테두리불빛이랑 네온 불켜짐 둘다 적용해서 … 네온불켜짐에 있어서 깜빡임 없이 그냥 바로 해당 색이 발생하도록」 —
///    예전의 옅은 회색 알약은 없앴다):
///    ① 테두리 불빛 — 도크가 두른 테두리가 열린 칸 쪽에서 분홍으로 밝아지고 그 빛이 칸 안으로 번진다. 색 테두리(도크와 같은 모양 한 겹)를
///       부드러운 가림막(RectMask2D)이 열린 칸 자리만 보여 준다. 다른 칸으로 바꾸면 불빛이 테두리를 타고 미끄러지고, 창을 옆으로 넘기는 동안
///       (R0926TabPager)은 넘긴 만큼 따라간다. 창이 닫히는 동안은 창이 남은 만큼 옅어진다
///    ② 네온 불 켜짐 — 열린 칸의 아이콘 · 이름이 분홍 네온으로 (뒤에 번짐 한 장). 켜질 때는 바로 그 색 — 깜빡임도 서서히도 없다
///    칸은 창이 열려도 아이콘 · 이름 그대로다 (R0926DockSlotSwap)
///  · 움찔 — 도크(칸 · 바탕)를 누르는 순간 도크 전체가 살짝 줄었다 돌아온다
///  · 톡 · 꿀렁 (12-04 대표님 「그냥 툭툭 바로 바뀌는게 아니라 살짝 눌러짐이 있는 느낌으로 이모지(살짝의 확대) 및 배경 레이아웃 창(하단 메뉴 외곽선 >
///    쪼금 확대 및 꿀렁거림)」) — 불이 켜지는 칸은 살짝 눌렸다가 톡 커진 채로 있고(꺼지면 제 크기로), 도크는 가로 · 세로가 엇갈리게 살짝 커졌다
///    출렁이며 돌아온다. 밀어 고르는 동안은 칸을 지날 때마다 칸만 톡 — 도크는 놓아서 고를 때 한 번
///  · 밀어 고르기 — 도크를 누른 채 탭 줄 방향으로 밀면 불빛이 손가락을 따라가고, 놓은 자리의 탭이 열린다 (그 칸을 누른 것과 같은 길 · 인증 전 칸은 안내만).
///    미는 동안 칸들은 손가락을 받지 않는다 (R0926DockSlotSwap) — 놓을 때 처음 누른 칸이 눌린 것으로 되지 않게
///  · 대역 — 목록 · 추가 칸은 창이 열리면 버튼이 스스로 꺼진다 (버튼의 옛 OnClick · 추가 창이 사진 자르기에 가 있는 동안도). 그동안 도크 안 대역이
///    같은 아이콘 · 이름을 그 자리에 그린다 — 도크는 어느 창이 떠 있어도 다섯 칸이 다 보인다 (11-30 대표님 「하단 탭버튼 사라지는 이슈 … 잘 위치하도록」)
/// 더블탭 정보 창 · 사진 자르기처럼 도크가 눌리지 않는 동안은 움찔 · 밀기도 없다 (그때도 눌리는 칸 — 목록에서 연 정보 창 위의 목록 칸 — 은 움찔한다).
/// 가로 화면(오른쪽 세로 막대)에서는 위아래로 민다.
/// </summary>
[DefaultExecutionOrder(60)]   // R0926DockSlotSwap 이 칸 상태를 정한 뒤
public class R0926DockFocus : MonoBehaviour
{
    [Tooltip("도크 순서 — 목록 · 추가 · 보물찾기 · 메세지 · 프로필 (R0926TabPager.Kind 순서)")]
    [SerializeField] private RectTransform[] tabs = new RectTransform[0];
    [Tooltip("불빛 가림막 (Focus0926 — 도크 안 · 아이콘 뒤). 열린 칸 자리로 움직이는 부드러운 가림막 — 그 안의 색 테두리는 도크 자리에 붙어 있다")]
    [SerializeField] private RectTransform pill;
    [SerializeField] private RectMask2D lightClip;
    [Tooltip("색 테두리 (선 + 번짐) — 가림막 안에 있지만 늘 도크 테두리 자리")]
    [SerializeField] private RectTransform lightRim;
    [SerializeField] private Image lightLine;
    [SerializeField] private Image lightGlow;
    [Tooltip("도크 바탕 그림 — 모서리 둥글기를 여기서 읽는다")]
    [SerializeField] private Image dockShape;
    [Tooltip("칸 안 번짐 — 도크 모양으로 자르는 틀(Spill0926 · Mask)과 그 안의 빛")]
    [SerializeField] private Image spillShape;
    [SerializeField] private RectTransform spill;
    [SerializeField] private Graphic spillGraphic;
    [Tooltip("탭마다 (tabs 와 같은 순서) — 불이 켜지는 아이콘 · 이름과 그 뒤의 번짐")]
    [SerializeField] private Look[] looks = new Look[0];
    [Tooltip("창들의 도크 거울 (열린 칸 누름 자리) — 그 안을 눌러도 도크를 누른 것")]
    [SerializeField] private RectTransform[] mirrors = new RectTransform[0];
    [Tooltip("칸 버튼이 꺼져 있는 동안 그 자리에 대신 그리는 같은 모습 — tabs 와 같은 순서 (없는 칸은 비움)")]
    [SerializeField] private RectTransform[] stands = new RectTransform[0];

    [Header("테두리 불빛 (캔버스 단위)")]
    [Tooltip("불빛 길이 — 탭 줄 방향 끝에서 끝")]
    [SerializeField] private float lightAlong = 320f;
    [Tooltip("양 끝이 옅어지는 길이")]
    [SerializeField] private float fadeLength = 108f;
    [Tooltip("불빛 길이는 칸 간격의 이 배수를 넘지 않는다 — 가로 화면처럼 칸이 촘촘하면 불빛 · 옅어지는 길이 · 칸 안 번짐이 같은 비율로 줄어든다")]
    [SerializeField] private float maxSlots = 1.2f;
    [Tooltip("반대쪽 테두리(세로 화면 = 아래 · 가로 화면 = 화면 바깥쪽)의 밝기 — 가림막 끝을 S자로 옅게 하는 재질(R0926SoftLightUI)을 거쳐 0.36 이 약 0.3 으로 보인다")]
    [Range(0f, 1f)] [SerializeField] private float farSide = 0.36f;
    [Tooltip("색 테두리 그림(r0926_dock_lit_*)의 모서리 반지름 · 바깥 번짐 여백 (픽셀)")]
    [SerializeField] private float rimRadiusPx = 112f;
    [SerializeField] private float rimMarginPx = 64f;
    [Tooltip("불빛 색 (번짐 · 칸 안 번짐 · 아이콘 뒤 번짐)")]
    [SerializeField] private Color lightColor = new Color(1f, 86f / 255f, 150f / 255f, 1f);
    [Tooltip("테두리 선 색 — 불빛보다 밝게")]
    [SerializeField] private Color lineColor = new Color(1f, 200f / 255f, 223f / 255f, 1f);
    [Tooltip("테두리 불빛 진하기")]
    [Range(0f, 1f)] [SerializeField] private float lightStrength = 1f;
    [Tooltip("칸 안 번짐 크기 (탭 줄 방향 x 두께 방향)")]
    [SerializeField] private Vector2 spillSize = new Vector2(304f, 420f);
    [Tooltip("칸 안 번짐 진하기")]
    [Range(0f, 1f)] [SerializeField] private float spillStrength = 0.6f;
    [Tooltip("다른 칸으로 미끄러지는 빠르기")]
    [SerializeField] private float moveRate = 18f;
    [Tooltip("나타나는 시간 (초)")]
    [SerializeField] private float fadeIn = 0.12f;
    [Tooltip("창이 한 번에 꺼졌을 때 사라지는 시간 (초) — 닫히는 움직임이 있으면 그 창이 남은 만큼 따라 옅어진다")]
    [SerializeField] private float fadeOut = 0.12f;

    [Header("네온 불 켜짐 — 열린 칸의 아이콘 · 이름")]
    [Tooltip("켜진 아이콘 · 이름 색")]
    [SerializeField] private Color neonColor = new Color(1f, 200f / 255f, 223f / 255f, 1f);
    [Tooltip("아이콘 뒤 번짐 진하기")]
    [Range(0f, 1f)] [SerializeField] private float neonGlow = 0.9f;

    /// <summary>한 칸의 네온 — 아이콘 · 이름(칸 + 꺼진 칸 대역)과 아이콘 뒤 번짐</summary>
    [System.Serializable]
    public class Look
    {
        [Tooltip("아이콘 · 이름 (칸 + 꺼진 칸 대역)")]
        public Graphic[] marks = new Graphic[0];
        [Tooltip("아이콘 뒤 번짐 그림")]
        public Graphic[] glows = new Graphic[0];
        [System.NonSerialized] public Color[] normal;   // 꺼져 있을 때의 색 — 처음 칠할 때 읽어 둔다
        [System.NonSerialized] public float shown;

        public void Paint(float v, Color lit, Color glow, float glowStrength)
        {
            if (normal == null)
            {
                normal = new Color[marks.Length];
                for (int j = 0; j < marks.Length; j++) normal[j] = marks[j] != null ? marks[j].color : Color.white;
            }
            shown = v;
            for (int j = 0; j < marks.Length; j++)
            {
                if (marks[j] == null) continue;
                Color c = Color.Lerp(normal[j], lit, v);
                if (marks[j].color != c) marks[j].color = c;
            }
            bool on = v > 0.002f;
            glow.a = glowStrength * v;
            foreach (var g in glows)
            {
                if (g == null) continue;
                if (g.enabled != on) g.enabled = on;
                if (on && g.color != glow) g.color = glow;
            }
        }
    }

    [Header("움찔")]
    [Tooltip("누를 때 주는 빠르기 — 클수록 깊이 줄어든다 (1.5 ≈ 3%)")]
    [SerializeField] private float flinch = 1.5f;
    [SerializeField] private float stiffness = 620f;
    [SerializeField] private float damping = 30f;

    [Header("꿀렁 — 열린 칸이 바뀔 때 도크가 살짝 커졌다 출렁이며 돌아온다 (12-04)")]
    [Tooltip("가로 · 세로로 주는 만큼 — 감쇠 때문에 가장 커지는 건 약 0.7배 (0.03 ≈ 2%)")]
    [SerializeField] private Vector2 wobble = new Vector2(0.03f, 0.022f);
    [Tooltip("가로 · 세로 출렁임의 단단함 — 둘이 달라 젤리처럼 엇갈린다")]
    [SerializeField] private Vector2 wobbleStiffness = new Vector2(380f, 520f);
    [Tooltip("출렁임 감쇠비 — 작을수록 오래 출렁인다")]
    [Range(0.05f, 1f)] [SerializeField] private float wobbleDamping = 0.3f;

    [Header("톡 — 불이 켜진 칸(아이콘 · 이름)이 살짝 눌렸다 커진다 (12-04)")]
    [Tooltip("불이 켜진 동안의 칸 크기")]
    [SerializeField] private float popScale = 1.07f;
    [Tooltip("켜질 때 먼저 눌리는 빠르기 — 클수록 깊이 눌린다")]
    [SerializeField] private float popPress = 1.2f;
    [SerializeField] private float popStiffness = 520f;
    [Range(0.05f, 1f)] [SerializeField] private float popDamping = 0.42f;

    [Header("탭 줄에서 밀어 고르기 (캔버스 단위)")]
    [Tooltip("이만큼 탭 줄 방향으로 밀어야 고르기 시작 — 그 전엔 그냥 누름")]
    [SerializeField] private float scrubStart = 36f;
    [Tooltip("미는 동안 불빛이 길어지는 만큼")]
    [SerializeField] private float scrubGrow = 0.06f;
    [Tooltip("탭 줄에서 이만큼(줄 두께 배) 벗어난 채 놓으면 고르지 않는다")]
    [SerializeField] private float cancelAcross = 1.6f;
    [Tooltip("놓은 뒤 고른 탭의 창이 열리기를 기다리며 불빛을 그 칸에 두는 시간 (초)")]
    [SerializeField] private float holdTime = 0.5f;

    private const int AddTab = 1;   // R0926TabPager.Kind.Add — 추가 창이 사진 자르기 · AR 미리보기에 가 있는 동안에도 이 칸을 강조한다

    private enum Phase { Idle, Pending, Scrub, Ignored }

    private Phase phase;
    private Pointer tracked;
    private Vector2 pressPos, lastPos;
    private Selectable pressedLook;   // 처음 누른 칸 — 밀기 시작하면 눌린 빛(어두워진 아이콘)을 풀어 준다
    private int scrubEndFrame = -1;
    private int holdTab = -1;
    private float holdUntil;
    private Vector2 pos;
    private float alpha, grow;
    private float neon;         // 네온이 켜진 만큼 (0 ~ 1)
    private int litTab = -1;    // 불이 켜진 칸
    private float dip, dipVel;
    private bool dipping;
    private Vector2 wob, wobVel;
    private bool wobbling;
    private float[] popP, popV;          // 칸마다 크기 배율 · 빠르기
    private Vector3[] popBase, popStandBase;
    private bool[] popBusy;
    private int popLit = -1;
    private Canvas root;
    private RectTransform rt;

    private static R0926DockFocus live;
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => live = null;

    /// <summary>탭 줄 위에서 밀어 고르는 중 (놓은 뒤 두 프레임까지) — 도크 칸 · 창의 도크 거울 버튼은 손가락을 받지 않는다</summary>
    public static bool Scrubbing => live != null && (live.phase == Phase.Scrub || Time.frameCount <= live.scrubEndFrame);

    /// <summary>열린 칸 불빛이 보이는 만큼 (0 ~ 1) · 선 자리 (도크 가운데 기준) — 시험용</summary>
    public float Alpha => alpha;
    public Vector2 Position => pos;
    /// <summary>네온이 켜진 칸 (-1 = 없음) · 켜진 만큼 — 시험용</summary>
    public int LitTab => neon > 0.002f ? litTab : -1;
    public float Neon => neon;
    /// <summary>밀어 고르는 동안 불빛이 길어진 배율 (1 = 평소) — 시험용</summary>
    public float Grown => 1f + scrubGrow * grow;
    /// <summary>움찔로 줄어든 만큼 (음수 = 줄어듦) — 시험용</summary>
    public float Dip => dipping ? dip : 0f;
    /// <summary>꿀렁으로 커진 만큼 (가로 · 세로) · i 번째 칸의 톡 배율 (1 = 제 크기) — 시험용</summary>
    public Vector2 Wobble => wobbling ? wob : Vector2.zero;
    public float Pop(int i) => popP != null && i >= 0 && i < popP.Length ? popP[i] : 1f;
    /// <summary>i 번째 탭 칸의 가운데 (도크 가운데 기준) — 시험용</summary>
    public Vector2 TabCenter(int i) => Has(i) ? Center(i, rt != null ? rt.rect : ((RectTransform)transform).rect) : Vector2.zero;

    private void Awake()
    {
        live = this;
        rt = (RectTransform)transform;
        var c = GetComponentInParent<Canvas>(true);
        root = c != null ? c.rootCanvas : null;
    }

    private void OnEnable() => live = this;

    private void OnDisable()
    {
        phase = Phase.Idle;
        pressedLook = null;
        scrubEndFrame = -1;
        holdTab = -1;
        EndDip();
        EndWobble();
        EndPops();
        alpha = grow = neon = 0f;
        litTab = -1;
        Paint(rt != null ? rt.rect : ((RectTransform)transform).rect);
    }

    private void OnDestroy()
    {
        if (live == this) live = null;
    }

    private void Update()
    {
        if (phase == Phase.Idle) Watch();
        else Track();
    }

    private void LateUpdate()
    {
        StepStands();
        StepPill();
        StepPop();
        StepDip();
    }

    // ── 꺼진 칸 대역 ──
    private void StepStands()
    {
        if (stands == null || tabs == null) return;
        for (int i = 0; i < stands.Length && i < tabs.Length; i++)
        {
            RectTransform st = stands[i], tab = tabs[i];
            if (st == null || tab == null) continue;
            bool off = !tab.gameObject.activeSelf;
            if (st.gameObject.activeSelf != off) st.gameObject.SetActive(off);
            if (!off) continue;
            // 칸 자리 그대로 (가로 화면이면 오른쪽 막대의 그 칸)
            if (st.anchorMin != tab.anchorMin) st.anchorMin = tab.anchorMin;
            if (st.anchorMax != tab.anchorMax) st.anchorMax = tab.anchorMax;
            if (st.pivot != tab.pivot) st.pivot = tab.pivot;
            if (st.anchoredPosition != tab.anchoredPosition) st.anchoredPosition = tab.anchoredPosition;
            if (st.sizeDelta != tab.sizeDelta) st.sizeDelta = tab.sizeDelta;
        }
    }

    // ── 손가락 ──
    private void Watch()
    {
        tracked = null;
        foreach (var d in InputSystem.devices)
            if (d is Pointer p && d.enabled && p.press.wasPressedThisFrame) { tracked = p; break; }
        if (tracked == null) return;
        Vector2 at = tracked.position.ReadValue();
        if (!OnDock(at)) { tracked = null; return; }
        Flinch();
        pressPos = lastPos = at;
        phase = Phase.Pending;
    }

    private void Track()
    {
        if (tracked == null || !tracked.added || !tracked.press.isPressed)
        {
            if (phase == Phase.Scrub) Release();
            phase = Phase.Idle;
            tracked = null;
            pressedLook = null;
            return;
        }
        lastPos = tracked.position.ReadValue();
        if (phase != Phase.Pending) return;
        if (Locked || R0926TabPager.Paging || R0926DockSlotSwap.Switching || R0926SwipeDismiss.AnyDragging) { phase = Phase.Ignored; pressedLook = null; return; }
        float scale = root != null && root.scaleFactor > 0f ? root.scaleFactor : 1f;
        Vector2 d = (lastPos - pressPos) / scale;
        bool land = Landscape;
        float a = Mathf.Abs(land ? d.y : d.x), c = Mathf.Abs(land ? d.x : d.y);
        if (a < scrubStart || a < c * 1.2f) return;
        phase = Phase.Scrub;   // 여기서부터 불빛이 손가락을 따라간다 · 칸들은 손가락을 받지 않는다
        ReleasePressedLook();
    }

    // 처음 누른 칸은 손을 뗄 때까지 「눌린 빛」으로 남는다 — 불빛은 이미 다른 칸에 가 있어 그 칸만 어두워 보인다. 밀기 시작하면 바로 풀어 준다
    private void ReleasePressedLook()
    {
        var s = pressedLook;
        pressedLook = null;
        var es = EventSystem.current;
        if (s == null || es == null) return;
        s.OnPointerUp(new PointerEventData(es) { button = PointerEventData.InputButton.Left, position = lastPos });
    }

    // 놓았다 — 손가락 아래(가장 가까운) 탭을 연다. 이미 열려 있는 탭 · 탭 줄에서 멀리 벗어난 채 놓으면 그대로
    private void Release()
    {
        scrubEndFrame = Time.frameCount + 2;   // 놓는 프레임의 누름 처리가 끝날 때까지 칸은 계속 손가락을 받지 않는다
        Rect r = rt.rect;
        bool land = Landscape;
        Vector2 f = Local(r);
        float off = Mathf.Abs(land ? f.x : f.y), thick = land ? r.width : r.height;
        if (off > thick * cancelAcross) return;
        int to = Nearest(f, r, land);
        if (to < 0 || R0926DockSlotSwap.Shown(tabs[to], out _) > 0f) return;
        Select(to);
    }

    private void Select(int to)
    {
        var tab = tabs[to];
        if (tab == null || !tab.gameObject.activeInHierarchy || Locked) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        // 반려동물 인증 전 — 칸 위 덮개(R0926PetLock)를 누른 것과 같게 안내만
        if (tab.GetComponentInChildren<R0926PetLock>(true) != null && !R0926PetGate.Allowed)
        {
            R0926PetGate.Prompt(R0926PetGate.Reason.Blocked);
            return;
        }
        var b = tab.GetComponent<Button>();
        if (b == null || !b.IsInteractable()) return;
        holdTab = to;
        holdUntil = Time.unscaledTime + holdTime;
        StartWobble();
        b.onClick.Invoke();   // 그 칸을 누른 것과 같은 길 — 열린 창이 있으면 제자리 디졸브로 바뀐다 (R0926DockSlotSwap)
    }

    // 그 점을 누르면 도크(칸 · 바탕 · 창 쪽 도크 거울)가 받는지 — 위에 다른 것이 덮여 있으면 아니다.
    // 도크가 눌리지 않는 동안엔 그래도 눌리는 것(목록에서 연 정보 창 위의 목록 칸)을 눌렀을 때만
    private bool OnDock(Vector2 at)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, hits);
        if (hits.Count == 0) return false;
        var go = hits[0].gameObject;
        hits.Clear();
        if (!Inside(go.transform)) return false;
        var down = ExecuteEvents.GetEventHandler<IPointerDownHandler>(go);
        pressedLook = down != null ? down.GetComponent<Selectable>() : null;
        if (!Locked) return true;
        var h = ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);
        return h != null && h.transform != transform && Inside(h.transform);
    }

    private bool Inside(Transform t)
    {
        if (t.IsChildOf(transform)) return true;
        foreach (var m in mirrors)
            if (m != null && t.IsChildOf(m)) return true;
        return false;
    }

    // 도크가 눌리지 않는 동안 — 더블탭 정보 창 · 추가 창이 자르기/AR 미리보기에 가 있음 · 덮는 창 위로 올라가 그려지기만 함
    private static bool Locked => DoubleTap3D.Shown != null || R0926DockKeep.Away || R0926DockKeep.Lifted;

    private bool Landscape { get { Rect r = rt.rect; return r.height > r.width; } }

    // ── 움찔 ──
    private void Flinch()
    {
        if (flinch <= 0f) return;
        dipVel -= flinch;
        dipping = true;
    }

    // 도크 크기 = 움찔(같은 비율) + 꿀렁(가로 · 세로 따로)
    private void StepDip()
    {
        if (!dipping && !wobbling) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        const float h = 1f / 240f;
        float kx = Mathf.Max(1f, wobbleStiffness.x), ky = Mathf.Max(1f, wobbleStiffness.y);
        float cx = 2f * wobbleDamping * Mathf.Sqrt(kx), cy = 2f * wobbleDamping * Mathf.Sqrt(ky);
        while (dt > 0f)
        {
            float s = Mathf.Min(h, dt);
            if (dipping)
            {
                dipVel += (-stiffness * dip - damping * dipVel) * s;
                dip += dipVel * s;
            }
            if (wobbling)
            {
                wobVel.x += (-kx * wob.x - cx * wobVel.x) * s;
                wobVel.y += (-ky * wob.y - cy * wobVel.y) * s;
                wob += wobVel * s;
            }
            dt -= s;
        }
        if (dipping && Mathf.Abs(dip) < 0.0004f && Mathf.Abs(dipVel) < 0.01f) { dipping = false; dip = dipVel = 0f; }
        if (wobbling && Mathf.Abs(wob.x) < 0.0012f && Mathf.Abs(wob.y) < 0.0012f && Mathf.Abs(wobVel.x) < 0.025f && Mathf.Abs(wobVel.y) < 0.025f) { wobbling = false; wob = wobVel = Vector2.zero; }   // 0.12% — 보이지 않는 만큼에서 끝 (약 0.5초)
        ApplyScale();
    }

    private void EndDip()
    {
        if (!dipping && dip == 0f && dipVel == 0f) return;
        dipping = false;
        dip = dipVel = 0f;
        ApplyScale();
    }

    // 꿀렁 — 가로 · 세로를 같은 방향(커지는 쪽)으로 밀어 주면 단단함이 달라 곧 엇갈리며 출렁인다
    private void StartWobble()
    {
        if (wobble.x <= 0f && wobble.y <= 0f) return;
        wobVel.x += Mathf.Max(0f, wobble.x) * Mathf.Sqrt(Mathf.Max(1f, wobbleStiffness.x));   // 감쇠가 없으면 가장 커지는 만큼 = 빠르기 / ω
        wobVel.y += Mathf.Max(0f, wobble.y) * Mathf.Sqrt(Mathf.Max(1f, wobbleStiffness.y));
        wobbling = true;
    }

    private void EndWobble()
    {
        if (!wobbling && wob == Vector2.zero && wobVel == Vector2.zero) return;
        wobbling = false;
        wob = wobVel = Vector2.zero;
        ApplyScale();
    }

    private void ApplyScale()
    {
        float d = dipping ? Mathf.Clamp(dip, -0.2f, 0.2f) : 0f;
        float wx = wobbling ? Mathf.Clamp(wob.x, -0.1f, 0.1f) : 0f, wy = wobbling ? Mathf.Clamp(wob.y, -0.1f, 0.1f) : 0f;
        var v = new Vector3(1f + d + wx, 1f + d + wy, 1f);
        if (rt == null) rt = (RectTransform)transform;
        if (!rt.localScale.Equals(v)) rt.localScale = v;   // != 는 0.00001 안쪽 차이를 같다고 봐서, 끝날 때 1.000002 같은 값이 남는다
    }

    // ── 톡 — 불이 켜진 칸은 살짝 눌렸다가 커진 채로 · 꺼지면 제 크기로 ──
    // 칸(버튼)과 그 칸의 대역을 함께 키운다 — 아이콘 · 이름 · 뒤 번짐이 한 덩어리로. 쉬는 칸(배율 1)은 건드리지 않는다
    private void StepPop()
    {
        if (tabs == null) return;
        int n = tabs.Length;
        if (popP == null || popP.Length != n)
        {
            popP = new float[n]; popV = new float[n];
            popBase = new Vector3[n]; popStandBase = new Vector3[n];
            popBusy = new bool[n];
            for (int i = 0; i < n; i++) popP[i] = 1f;
            popLit = -1;
        }
        int lit = LitTab;
        if (lit != popLit)
        {
            if (lit >= 0 && lit < n)
            {
                popV[lit] -= popPress;                  // 먼저 살짝 눌렸다가 커진다
                if (phase != Phase.Scrub) StartWobble();     // 밀어 고르는 동안은 칸만 — 놓아서 고르면 Select 가 출렁인다
            }
            popLit = lit;
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float k = Mathf.Max(1f, popStiffness), c = 2f * popDamping * Mathf.Sqrt(k);
        const float h = 1f / 240f;
        for (int i = 0; i < n; i++)
        {
            if (tabs[i] == null) continue;
            float target = i == lit ? popScale : 1f;
            RectTransform st = stands != null && i < stands.Length ? stands[i] : null;
            if (!popBusy[i])
            {
                if (target == 1f && popV[i] == 0f && popP[i] == 1f) continue;
                popBase[i] = tabs[i].localScale;
                popStandBase[i] = st != null ? st.localScale : Vector3.one;
                popBusy[i] = true;
            }
            for (float t = dt; t > 0f; t -= h)
            {
                float s = Mathf.Min(h, t);
                popV[i] += (k * (target - popP[i]) - c * popV[i]) * s;
                popP[i] += popV[i] * s;
            }
            bool rest = target == 1f && Mathf.Abs(popP[i] - 1f) < 0.0005f && Mathf.Abs(popV[i]) < 0.005f;
            if (rest) { popP[i] = 1f; popV[i] = 0f; }
            SetPop(tabs[i], popBase[i], popP[i]);
            if (st != null) SetPop(st, popStandBase[i], popP[i]);
            if (rest) popBusy[i] = false;
        }
    }

    private static void SetPop(RectTransform t, Vector3 b, float p)
    {
        var v = new Vector3(b.x * p, b.y * p, b.z);
        if (!t.localScale.Equals(v)) t.localScale = v;
    }

    private void EndPops()
    {
        if (popP == null || tabs == null) return;
        for (int i = 0; i < popP.Length && i < tabs.Length; i++)
        {
            if (popBusy[i])
            {
                if (tabs[i] != null) tabs[i].localScale = popBase[i];
                if (stands != null && i < stands.Length && stands[i] != null) stands[i].localScale = popStandBase[i];
            }
            popP[i] = 1f; popV[i] = 0f; popBusy[i] = false;
        }
        popLit = -1;
    }

    // ── 열린 칸 표시 — 테두리 불빛 + 네온 ──
    private void StepPill()
    {
        if (pill == null || tabs == null || tabs.Length == 0) return;
        Rect r = rt.rect;
        bool land = r.height > r.width;
        float dt = Time.unscaledDeltaTime;

        Vector2 to = pos;
        float want = 0f, rate = moveRate;
        bool direct = false, big = false;
        int lit = -1;   // 네온이 켜질 칸 — 불빛은 미끄러지지만 아이콘은 칸 단위로 바로 바뀐다
        if (phase == Phase.Scrub)
        {
            to = Finger(r, land);
            want = 1f;
            rate = moveRate * 2.2f;
            big = true;
            lit = Nearest(to, r, land);
        }
        else
        {
            if (holdTab >= 0 && (Time.unscaledTime > holdUntil || !Has(holdTab) || R0926DockSlotSwap.Shown(tabs[holdTab], out _) > 0f)) holdTab = -1;   // 열렸다 · 로그인 안내 등으로 안 열렸다
            if (holdTab >= 0) { to = Center(holdTab, r); want = 1f; lit = holdTab; }
            else if (R0926TabPager.Sliding(out var a, out var b, out float t) && Has((int)a) && Has((int)b))
            {
                to = Vector2.Lerp(Center((int)a, r), Center((int)b, r), t);   // 창을 옆으로 넘긴 만큼
                want = 1f;
                direct = true;
                lit = t < 0.5f ? (int)a : (int)b;
            }
            else
            {
                int focus = Focus(out float shown);
                if (focus >= 0) { to = Center(focus, r); want = shown; lit = focus; }
                else if (R0926DockKeep.Away && Has(AddTab)) { to = Center(AddTab, r); want = 1f; lit = AddTab; }
            }
        }

        if (alpha <= 0.001f || direct) pos = to;   // 안 보이다 나타날 땐 그 칸에서 바로
        else
        {
            pos = Vector2.Lerp(pos, to, 1f - Mathf.Exp(-rate * dt));
            if ((pos - to).sqrMagnitude < 0.25f) pos = to;
        }
        bool rising = want >= alpha;
        alpha = want < alpha ? Mathf.Max(want, alpha - dt / Mathf.Max(0.01f, fadeOut)) : Mathf.Min(want, alpha + dt / Mathf.Max(0.01f, fadeIn));
        grow = Mathf.MoveTowards(grow, big ? 1f : 0f, dt / 0.12f);

        // 네온 — 켜질 때는 바로 그 색 (12-04 대표님 「깜빡임 없이 그냥 바로 해당 색이 발생하도록」). 창이 닫히는 동안만 창이 남은 만큼 옅어진다
        if (lit >= 0) litTab = lit;
        neon = alpha <= 0.002f ? 0f : lit >= 0 && rising ? 1f : alpha;
        if (neon <= 0.002f && lit < 0) litTab = -1;
        Paint(r);
    }

    private void Paint(Rect r)
    {
        bool on = alpha > 0.002f;
        if (lightLine != null && lightLine.enabled != on) lightLine.enabled = on;
        if (lightGlow != null && lightGlow.enabled != on) lightGlow.enabled = on;
        // 칸 안 번짐은 오브젝트를 끄지 않고 그림만 끈다 — 도크가 꺼지는 중(OnDisable)에 자식을 SetActive 하면 유니티가 막는다
        if (spillShape != null && spillShape.enabled != on) spillShape.enabled = on;
        if (spillGraphic != null && spillGraphic.enabled != on) spillGraphic.enabled = on;
        PaintNeon();
        if (!on || pill == null) return;

        bool land = r.height > r.width;
        float th = land ? r.width : r.height;   // 탭 줄 두께
        float radius = dockShape != null ? R0926WindowSkin.Radius(dockShape, r.width * 0.5f, r.height * 0.5f) : 0f;
        if (radius <= 0f) radius = th * 0.5f;
        float mul = rimRadiusPx / Mathf.Max(1f, radius);   // 색 테두리 그림의 모서리가 도크 모서리와 같아지는 배율
        float margin = rimMarginPx / mul;

        // 가림막 — 탭 줄 방향: 칸 가운데에서 양쪽으로 lightAlong / 2, 끝 fadeLength 는 옅어진다.
        // 두께 방향: 밝은 쪽(세로 화면 = 위 · 가로 화면 = 화면 안쪽) 테두리는 다 보이고 반대쪽 테두리는 farSide 만큼만.
        // RectMask2D 의 부드러운 끝은 가장자리에서 softness / 2 만큼 들어가야 다 보인다 → softness = 옅어지는 길이의 2배.
        // 색 테두리의 재질(R0926SoftLightUI)이 그 구간을 직선이 아니라 S자로 옅게 한다 (직선이면 어두운 바탕에서 끝이 네모나게 보인다)
        // 칸이 촘촘하면(가로 화면 · 좁은 기기) 이웃 칸까지 번지지 않게 같은 비율로 줄인다
        float spacing = Spacing(r, land);
        float fit = spacing > 1f ? Mathf.Min(1f, spacing * maxSlots / Mathf.Max(1f, lightAlong)) : 1f;
        float len = lightAlong * fit * (1f + scrubGrow * grow);
        float weak = farSide * th;                  // 반대쪽 테두리 밖으로 이만큼 — 그 테두리의 밝기 = weak / th
        float span = th * 2f + weak + margin;       // 반대쪽 끝 ~ 밝은 쪽 테두리 + 번짐 + 여유(th — 밝은 쪽은 옅어지지 않게)
        float mid = (th + margin - weak) * 0.5f;    // 가림막 가운데 (도크 가운데에서 밝은 쪽으로)
        Vector2 at = land ? new Vector2(-mid, pos.y) : new Vector2(pos.x, mid);
        Vector2 sz = land ? new Vector2(span, len) : new Vector2(len, span);
        if (pill.anchoredPosition != at) pill.anchoredPosition = at;
        if (pill.sizeDelta != sz) pill.sizeDelta = sz;
        if (lightClip != null)
        {
            int along = Mathf.RoundToInt(fadeLength * fit * 2f), across = Mathf.RoundToInt(th * 2f);
            var soft = land ? new Vector2Int(across, along) : new Vector2Int(along, across);
            if (lightClip.softness != soft) lightClip.softness = soft;
        }
        // 색 테두리 — 가림막이 움직여도 도크 테두리 자리 그대로
        if (lightRim != null)
        {
            Vector2 rs = r.size + new Vector2(margin, margin) * 2f;
            if (lightRim.anchoredPosition != -at) lightRim.anchoredPosition = -at;
            if (lightRim.sizeDelta != rs) lightRim.sizeDelta = rs;
        }
        float a = lightStrength * alpha;
        Tint(lightLine, lineColor, a, mul);
        Tint(lightGlow, lightColor, a, mul);

        // 칸 안 번짐 — 밝은 쪽 테두리에서 칸 안으로 (도크 모양 밖은 Spill0926 의 Mask 가 자른다)
        if (spill != null)
        {
            Vector2 sp = land ? new Vector2(-r.width * 0.5f, pos.y) : new Vector2(pos.x, r.height * 0.5f);
            Vector2 ss = land ? new Vector2(spillSize.y, spillSize.x * fit) : new Vector2(spillSize.x * fit, spillSize.y);
            if (spill.anchoredPosition != sp) spill.anchoredPosition = sp;
            if (spill.sizeDelta != ss) spill.sizeDelta = ss;
        }
        if (spillGraphic != null)
        {
            Color c = lightColor;
            c.a = spillStrength * alpha;
            if (spillGraphic.color != c) spillGraphic.color = c;
        }
        if (spillShape != null && dockShape != null && !Mathf.Approximately(spillShape.pixelsPerUnitMultiplier, dockShape.pixelsPerUnitMultiplier))
            spillShape.pixelsPerUnitMultiplier = dockShape.pixelsPerUnitMultiplier;
    }

    private static void Tint(Image im, Color c, float a, float mul)
    {
        if (im == null) return;
        c.a = a;
        if (im.color != c) im.color = c;
        if (!Mathf.Approximately(im.pixelsPerUnitMultiplier, mul)) im.pixelsPerUnitMultiplier = mul;
    }

    private void PaintNeon()
    {
        if (looks == null) return;
        for (int i = 0; i < looks.Length; i++)
        {
            var l = looks[i];
            if (l == null) continue;
            float v = i == litTab ? neon : 0f;
            if (l.normal != null && Mathf.Approximately(l.shown, v)) continue;
            l.Paint(v, neonColor, lightColor, neonGlow);
        }
    }

    // 가장 늦게 열린 칸 — 칸을 바꾸는 디졸브 동안엔 새 칸
    private int Focus(out float shown)
    {
        int best = -1;
        float bestSince = float.NegativeInfinity;
        shown = 0f;
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            float v = R0926DockSlotSwap.Shown(tabs[i], out float since);
            if (v <= 0f || since < bestSince) continue;
            best = i;
            bestSince = since;
            shown = v;
        }
        return best;
    }

    private bool Has(int i) => tabs != null && i >= 0 && i < tabs.Length && tabs[i] != null;

    // 칸의 가운데 (도크 가운데 기준) — 꺼져 있는 칸(추가 · 목록은 열리면 스스로 꺼진다)도 앵커로 구한다
    private static Vector2 Center(RectTransform t, Rect r)
    {
        Vector2 a = (t.anchorMin + t.anchorMax) * 0.5f;
        Vector2 p = new Vector2(r.xMin + a.x * r.width, r.yMin + a.y * r.height) + t.anchoredPosition;
        Vector2 sz = t.sizeDelta + Vector2.Scale(t.anchorMax - t.anchorMin, r.size);
        p += new Vector2((0.5f - t.pivot.x) * sz.x, (0.5f - t.pivot.y) * sz.y);
        return p - r.center;
    }

    private Vector2 Center(int i, Rect r) => Center(tabs[i], r);

    // 이웃 칸 가운데 사이 (탭 줄 방향) — 가장 좁은 곳
    private float Spacing(Rect r, bool land)
    {
        int prev = -1;
        float best = float.MaxValue;
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            if (prev >= 0)
            {
                Vector2 d = Center(i, r) - Center(prev, r);
                float v = Mathf.Abs(land ? d.y : d.x);
                if (v > 1f && v < best) best = v;
            }
            prev = i;
        }
        return best < float.MaxValue ? best : 0f;
    }

    // 손가락 자리 (도크 가운데 기준)
    private Vector2 Local(Rect r)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, lastPos, null, out Vector2 local);
        return local - r.center;
    }

    // 불빛이 따라갈 자리 — 탭 줄 방향으로만 · 첫 칸과 끝 칸 사이
    private Vector2 Finger(Rect r, bool land)
    {
        Vector2 f = Local(r);
        int first = -1, last = -1;
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            if (first < 0) first = i;
            last = i;
        }
        if (first < 0) return pos;
        Vector2 a = Center(first, r), b = Center(last, r);
        return land ? new Vector2(a.x, Mathf.Clamp(f.y, Mathf.Min(a.y, b.y), Mathf.Max(a.y, b.y)))
                    : new Vector2(Mathf.Clamp(f.x, Mathf.Min(a.x, b.x), Mathf.Max(a.x, b.x)), a.y);
    }

    private int Nearest(Vector2 f, Rect r, bool land)
    {
        int best = -1;
        float bd = float.MaxValue;
        for (int i = 0; i < tabs.Length; i++)
        {
            if (tabs[i] == null) continue;
            Vector2 c = Center(i, r);
            float d = Mathf.Abs(land ? f.y - c.y : f.x - c.x);
            if (d < bd) { bd = d; best = i; }
        }
        return best;
    }
}
