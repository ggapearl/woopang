using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 카드가 낮으면 위아래로 넘겨 보는 판 — 12-12 대표님 「모델추가, 보물찾기 등도 현재 가로화면 작동 안되도록 되어잇는데 그냥 가로화면에서도 사용할 수 있도록 해줘」 ·
/// 「좌우측 화면 확대되는 폴더블 폰의 경우에도 대응」.
/// 장소 추가 · 3D 모델 추가 · 정보 수정 카드는 칸마다 위에서부터 자리를 정해 두어(세로 폰 높이 기준) 카드가 낮아지면(가로 화면 · 펼친 폴더블 · 16:9 폰)
/// 아래 칸이 잘리고 「등록하기」가 칸 위에 겹쳤다 — 그래서 가로에서는 「세로로 돌려 주세요」로 막아 두었다.
/// 카드 높이가 판 높이(contentHeight)보다 낮을 때만 판(Panel)을 그 높이로 위에 붙이고 ScrollRect 로 넘긴다.
/// 위 머리(제목 · 탭 · 닫기)는 그대로 두고, 판은 머리 아래에서만 보이게 자른다(RectMask2D 위 여백 — 머리 그림은 자르지 않는다).
/// 카드가 넉넉하면(보통 세로 폰) 예전 그대로 — 넘기기 · 자르기 모두 꺼 둔다.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class R0926LandScroll : MonoBehaviour
{
    [Tooltip("판 (Panel) — 넉넉할 땐 카드에 꽉 차게 늘어난다")]
    [SerializeField] private RectTransform content;
    [Tooltip("판의 칸이 다 들어가는 높이 (「등록하기」까지)")]
    [SerializeField] private float contentHeight = 2460f;
    [Tooltip("위 머리 높이 — 판은 이 아래에서만 보인다")]
    [SerializeField] private float headHeight = 250f;
    [Tooltip("자르지 않는 것 (제목 · 탭 · 손잡이 · 닫기)")]
    [SerializeField] private RectTransform[] heads;

    private ScrollRect sr;
    private RectMask2D mask;
    private int state = -1;
    private float seenH = -1f;

    /// <summary>지금 넘겨 보는 중인가 (카드가 낮다)</summary>
    public bool Scrolling => state == 1;
    public float ContentHeight => contentHeight;

    private void OnEnable()
    {
        seenH = -1f;
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (content == null) return;
        float h = ((RectTransform)transform).rect.height;
        if (Mathf.Abs(h - seenH) < 0.5f) return;
        seenH = h;
        int want = h + 0.5f < contentHeight ? 1 : 0;
        if (want == state) return;
        state = want;
        Apply(want == 1);
    }

    private void Apply(bool on)
    {
        if (sr == null) sr = GetComponent<ScrollRect>();
        if (mask == null) mask = GetComponent<RectMask2D>();
        if (heads != null)
            foreach (var hd in heads)
                if (hd != null)
                    foreach (var g in hd.GetComponentsInChildren<MaskableGraphic>(true)) g.maskable = !on;
        content.anchorMin = on ? new Vector2(0f, 1f) : Vector2.zero;
        content.anchorMax = Vector2.one;
        content.pivot = on ? new Vector2(0.5f, 1f) : new Vector2(0.5f, 0.5f);
        content.sizeDelta = on ? new Vector2(0f, contentHeight) : Vector2.zero;
        content.anchoredPosition = Vector2.zero;
        if (mask != null)
        {
            mask.padding = new Vector4(0f, 0f, 0f, on ? headHeight : 0f);
            mask.enabled = on;
        }
        if (sr != null)
        {
            sr.StopMovement();
            sr.enabled = on;
            if (on) sr.verticalNormalizedPosition = 1f;
        }
    }
}
