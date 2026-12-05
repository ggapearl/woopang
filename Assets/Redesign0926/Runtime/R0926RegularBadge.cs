using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 단골 배지 그림 — 하트 + 단골 수 (12-05 대표님 A안 · 시안 「우팡_단골배지_시안_1205.html」의 .bdg · .a1~.a4 를 그대로).
///  · 12-05 저녁 대표님 「내부 회색배경이 맘에 안드는데 좀 투명하게 … 하트수가 많아져서 디자인이 바뀌더라도 이러한 어둑한 배경보다는 투명한 배경이」 —
///    테 그림(ring · r0926_pill_ring)이 있으면 안쪽 바탕 없이 테 선만. 단계는 테 색 · 하트 색 · 빛으로 (글자는 흰색 + 옅은 그림자 — 밝은 하늘에서도 읽히게):
///    1~9명 흰 테 + 빨간 하트 · 10~29명 분홍 테 + 분홍 하트 + 분홍 빛 (1.06배) · 30~99명 금테 + 분홍 하트 + 별빛 하나 (1.12배)
///    · 100명~ 밝은 금테 + 흰 테 두른 빨간 하트 + 금빛 글자 + 별빛 둘 + 천천히 숨 쉬는 빛 (1.24배)
///  · ring 이 없으면 예전 그대로 — 1~9명 남색 바탕 · 10~ 분홍 · 30~ 진한 분홍 · 100~ 금색 바탕
///  · 수가 바뀌면 톡 튄다 (Set(n, pop)). 0 이면 스스로 숨지 않는다 — 쓰는 쪽(R0926RegularNameBadge · R0926RegularBadge3D)이 끈다.
/// 부품은 실행 때 스스로 만든다 (AR 오브젝트 위 배지는 실행 중에만 생기고, 이름 옆 배지도 같은 모양이어야 해서 한 곳에서).
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class R0926RegularBadge : MonoBehaviour
{
    [Tooltip("1단계 높이 (캔버스 단위) — 단계마다 1.06 · 1.12 · 1.24 배")] public float height = 56f;
    public Font font;
    [Tooltip("숫자 글꼴 (주아 · 12-06 대표님 「숫자도 주아체로」) — 비우면 font 를 굵게")] public Font numFont;
    [Tooltip("숫자(잉크) 가운데를 하트 가운데보다 이만큼(높이 배) 위로 (12-06 2차 A 4% → 「아주 조금 숫자 내려야 해」 2.5%)")] public float numLiftK = 0.025f;
    [Tooltip("숫자 글꼴에서 숫자 잉크 가운데가 글 칸 가운데보다 위인 만큼 (글자 크기 배) — 이만큼 내려 잉크 가운데를 맞춘다. 화면을 찍어 잰 값")] public float numInkK = 0.065f;
    [Tooltip("둥근 알약 (r0926_pill — 9분할)")] public Sprite pill;
    [Tooltip("알약 테 선 (r0926_pill_ring — 9분할) · 있으면 안쪽 바탕 없이 투명")] public Sprite ring;
    [Tooltip("숫자 크기 (높이 배)")] public float numK = 0.56f;
    [Tooltip("하트 크기 (높이 배)")] public float heartK = 0.62f;
    [Tooltip("채운 하트 (r0926_i_regular_on)")] public Sprite heart;
    [Tooltip("네 갈래 별빛 (r0926_glint)")] public Sprite glint;
    [Tooltip("둘레 빛 (r0926_glow)")] public Sprite glow;

    private static readonly float[] TierK = { 1f, 1.06f, 1.12f, 1.24f };
    private static readonly Color Navy = new Color(14 / 255f, 16 / 255f, 32 / 255f, 0.8f);
    private static readonly Color Rose = Hex(0xFF4766), RoseDeep = Hex(0xFF3355);
    private static readonly Color PinkA = Hex(0xFF7BA7), PinkB = Hex(0xE95383), PinkC = Hex(0xDF4479);
    private static readonly Color GoldRim = Hex(0xFFD66E), GoldA = Hex(0xFFF1BC), GoldB = Hex(0xF9CD52), GoldC = Hex(0xE7A22B), GoldEdge = Hex(0xFFF7D8);
    private static readonly Color GoldInk = Hex(0x4A2600), Spark = Hex(0xFFE38A);

    private RectTransform rt, glowRt, rimRt, fillRt, heartRt, heartRimRt, numRt, sparkR, sparkL;
    private Image glowImg, rimImg, fillImg, heartImg, heartRimImg, sparkRImg, sparkLImg;
    private R0926BadgeGradient grad;
    private Text num;
    private Shadow numShadow;
    private bool built;
    private int count = -1, tier = -1;
    private float popAt = -10f, glowBase;

    /// <summary>지금 그린 수 (아직 없으면 -1)</summary>
    public int Count => count;
    /// <summary>지금 폭 · 높이 (캔버스 단위 · 톡 튀는 크기는 빼고)</summary>
    public Vector2 Size => rt != null ? rt.sizeDelta : Vector2.zero;
    /// <summary>톡 튀는 중 (수가 바뀐 뒤 0.45초)</summary>
    public bool Popping => built && Time.unscaledTime - popAt < 0.45f;
    /// <summary>지금 단계 (0 = 1~9명 · 1 = 10~ · 2 = 30~ · 3 = 100~)</summary>
    public int Tier => tier;

    private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
    private static Color A(Color c, float a) { c.a = a; return c; }

    public static int TierOf(int n) => n >= 100 ? 3 : n >= 30 ? 2 : n >= 10 ? 1 : 0;

    /// <summary>수를 그린다 — pop 이면 톡 튄다 (「단골등록」을 누른 자리에서 +1)</summary>
    public void Set(int n, bool pop)
    {
        Build();
        n = Mathf.Max(0, n);
        int t = TierOf(n);
        if (n == count && t == tier) return;
        count = n;
        if (t != tier) { tier = t; Paint(); }
        num.text = R0926RegularCounts.Text(n);
        Layout();
        if (pop) popAt = Time.unscaledTime;
    }

    /// <summary>높이를 바꾼다 (이름 글자 크기가 바뀌었을 때)</summary>
    public void SetHeight(float h)
    {
        if (Mathf.Abs(h - height) < 0.01f) return;
        height = h;
        if (built && count >= 0) { Paint(); Layout(); }
    }

    private void Awake() => Build();

    private void Build()
    {
        if (built) return;
        built = true;
        rt = (RectTransform)transform;
        rt.pivot = new Vector2(0.5f, 0.5f);
        if (GetComponent<R0926SkinIgnore>() == null) gameObject.AddComponent<R0926SkinIgnore>();   // 물방울 · 네온 창 바탕 맞춤이 배지 색을 바꾸지 않게
        glowImg = Part("Glow", glow, out glowRt, false);
        rimImg = Part("Rim", pill, out rimRt, true);
        fillImg = Part("Fill", pill, out fillRt, true);
        grad = fillImg.gameObject.AddComponent<R0926BadgeGradient>();
        heartRimImg = Part("HeartRim", heart, out heartRimRt, false);
        heartImg = Part("Heart", heart, out heartRt, false);
        var ngo = new GameObject("Num", typeof(RectTransform));
        ngo.layer = gameObject.layer;
        numRt = (RectTransform)ngo.transform;
        numRt.SetParent(rt, false);
        num = ngo.AddComponent<Text>();
        num.font = numFont != null ? numFont : font != null ? font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        num.fontStyle = numFont != null ? FontStyle.Normal : FontStyle.Bold;   // 주아는 굵은 글씨가 따로 없다
        num.alignment = TextAnchor.MiddleLeft;
        num.horizontalOverflow = HorizontalWrapMode.Overflow;
        num.verticalOverflow = VerticalWrapMode.Overflow;
        num.raycastTarget = false;
        numShadow = ngo.AddComponent<Shadow>();
        numShadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        numShadow.enabled = false;
        sparkRImg = Part("SparkR", glint, out sparkR, false);
        sparkLImg = Part("SparkL", glint, out sparkL, false);
    }

    private Image Part(string name, Sprite sprite, out RectTransform prt, bool sliced)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = gameObject.layer;
        prt = (RectTransform)go.transform;
        prt.SetParent(rt, false);
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.type = sliced ? Image.Type.Sliced : Image.Type.Simple;
        img.preserveAspect = !sliced;
        img.raycastTarget = false;
        return img;
    }

    private float H => height * TierK[Mathf.Clamp(tier, 0, 3)];
    private bool Clear => ring != null;   // 안쪽 바탕 없이 테 선만 (12-05 저녁)

    // 단계 색 — 시안 .a1 ~ .a4
    private void Paint()
    {
        rimImg.sprite = Clear ? ring : pill;
        fillImg.enabled = !Clear;
        numShadow.enabled = false;   // 12-06 대표님 「글자 뒤에 셰도우는 없애고」 (12-05 투명 바탕에서 켰던 옅은 그림자)
        if (Clear) PaintClear();
        else switch (tier)
        {
            case 0:
                rimImg.color = A(Color.white, 0.9f);
                fillImg.color = Navy; grad.Set(Color.white, Color.white);
                heartImg.color = Rose; num.color = Color.white;
                glowBase = 0f;
                break;
            case 1:
                rimImg.color = A(Color.white, 0.92f);
                fillImg.color = Color.white; grad.Set(PinkA, PinkB);
                heartImg.color = Color.white; num.color = Color.white;
                glowImg.color = A(PinkB, 0.6f); glowBase = 0.6f;
                break;
            case 2:
                rimImg.color = GoldRim;
                fillImg.color = Color.white; grad.Set(PinkA, PinkC);
                heartImg.color = Color.white; num.color = Color.white;
                glowImg.color = A(new Color(1f, 190 / 255f, 80 / 255f), 0.5f); glowBase = 0.5f;
                break;
            default:
                rimImg.color = GoldEdge;
                fillImg.color = Color.white; grad.Set(GoldA, GoldB, GoldC, 0.45f);
                heartImg.color = RoseDeep; num.color = GoldInk;
                glowImg.color = A(GoldB, 0.55f); glowBase = 0.55f;
                break;
        }
        glowImg.enabled = glowBase > 0f && glow != null;
        heartRimImg.enabled = tier == 3;
        heartRimImg.color = Color.white;
        sparkRImg.enabled = tier >= 2 && glint != null;
        sparkLImg.enabled = tier >= 3 && glint != null;
        sparkRImg.color = sparkLImg.color = Spark;
    }

    // 투명 바탕 — 테 선 · 하트 · 글자 · 빛만
    private void PaintClear()
    {
        switch (tier)
        {
            case 0:
                rimImg.color = A(Color.white, 0.88f);
                heartImg.color = Rose; num.color = Color.white;
                glowBase = 0f;
                break;
            case 1:
                rimImg.color = PinkA;
                heartImg.color = PinkA; num.color = Color.white;
                glowImg.color = A(PinkB, 0.45f); glowBase = 0.45f;
                break;
            case 2:
                rimImg.color = GoldRim;
                heartImg.color = PinkA; num.color = Color.white;
                glowImg.color = A(new Color(1f, 190 / 255f, 80 / 255f), 0.42f); glowBase = 0.42f;
                break;
            default:
                rimImg.color = GoldEdge;
                heartImg.color = RoseDeep; num.color = GoldA;
                glowImg.color = A(GoldB, 0.5f); glowBase = 0.5f;
                break;
        }
    }

    // 자리 — 시안: 높이 h · 왼쪽 0.27h · 오른쪽 0.36h · 하트 0.62h · 사이 0.14h · 글자 0.56h · 테 0.065h (금테 0.085h · 금색 0.07h)
    private void Layout()
    {
        float h = H;
        num.fontSize = Mathf.Max(1, Mathf.RoundToInt(h * numK));
        float numW = num.preferredWidth;
        float heartS = h * heartK, padL = h * 0.27f, padR = h * (numK > 0.6f ? 0.3f : 0.36f), gap = h * 0.14f;
        float sd = h * 0.035f;
        numShadow.effectDistance = new Vector2(sd, -sd);
        float w = padL + heartS + gap + numW + padR;
        rt.sizeDelta = new Vector2(w, h);
        float rim = h * (tier == 2 ? 0.085f : tier == 3 ? 0.07f : 0.065f);
        Sliced(rimImg, rimRt, new Vector2(w, h));
        Sliced(fillImg, fillRt, new Vector2(w - rim * 2f, h - rim * 2f));
        glowRt.sizeDelta = new Vector2(w + h * 1.3f, h * 2.3f);
        glowRt.anchoredPosition = Vector2.zero;
        float hx = -w / 2f + padL + heartS / 2f;
        heartRt.sizeDelta = Vector2.one * heartS;
        heartRt.anchoredPosition = new Vector2(hx, 0f);
        heartRimRt.sizeDelta = Vector2.one * (heartS + h * 0.12f);
        heartRimRt.anchoredPosition = new Vector2(hx, 0f);
        numRt.pivot = new Vector2(0f, 0.5f);
        numRt.sizeDelta = new Vector2(numW + 2f, h);
        // 하트 그림의 잉크는 칸 가운데보다 2/128 위 (r0926_i_regular_on 12~112)
        numRt.anchoredPosition = new Vector2(-w / 2f + padL + heartS + gap, heartS * (2f / 128f) + h * numLiftK - num.fontSize * numInkK);
        // 별빛 — 시안 .spk.r (오른쪽 -0.2h · 위 -0.3h · 0.52h) · .spk.l (왼쪽 -0.1h · 위 -0.22h · 0.34h)
        float sr = h * 0.52f, sl = h * 0.34f;
        sparkR.sizeDelta = Vector2.one * sr;
        sparkR.anchoredPosition = new Vector2(w / 2f + h * 0.2f - sr / 2f, h / 2f + h * 0.3f - sr / 2f);
        sparkL.sizeDelta = Vector2.one * sl;
        sparkL.anchoredPosition = new Vector2(-w / 2f - h * 0.1f + sl / 2f, h / 2f + h * 0.22f - sl / 2f);
    }

    // 알약 9분할 — 높이의 절반이 둥근 끝이 되게 (그림 테두리 63px)
    private static void Sliced(Image img, RectTransform prt, Vector2 size)
    {
        prt.sizeDelta = size;
        prt.anchoredPosition = Vector2.zero;
        float ppu = size.y > 1f ? 126f / size.y : 1f;
        if (Mathf.Abs(img.pixelsPerUnitMultiplier - ppu) > 0.0001f) img.pixelsPerUnitMultiplier = ppu;
    }

    private void LateUpdate()
    {
        if (!built || count < 0) return;
        float now = Time.unscaledTime;
        // 톡 — 0.45초 (시안 pop: 커졌다가 살짝 넘쳐 제자리)
        float pt = (now - popAt) / 0.45f;
        float s = pt >= 0f && pt < 1f ? 1f + 0.24f * Mathf.Sin(pt * Mathf.PI) * (1f - 0.35f * pt) : 1f;
        if (Mathf.Abs(rt.localScale.x - s) > 0.0001f) rt.localScale = new Vector3(s, s, 1f);
        // 별빛 반짝임 — 2.6초 (왼쪽은 1.2초 늦게)
        if (sparkRImg.enabled) Twinkle(sparkR, sparkRImg, now);
        if (sparkLImg.enabled) Twinkle(sparkL, sparkLImg, now - 1.2f);
        // 100명~ 둘레 빛이 천천히 숨 쉰다 — 3.4초
        if (glowImg.enabled && tier == 3)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(now * Mathf.PI * 2f / 3.4f);
            var c = glowImg.color; c.a = glowBase * (0.55f + 0.45f * k); glowImg.color = c;
        }
    }

    private static void Twinkle(RectTransform r, Image img, float t)
    {
        float k = 0.5f + 0.5f * Mathf.Sin(t * Mathf.PI * 2f / 2.6f);
        float s = 0.72f + 0.28f * k;
        r.localScale = new Vector3(s, s, 1f);
        r.localRotation = Quaternion.Euler(0f, 0f, 20f * (1f - k));
        var c = img.color; c.a = 0.35f + 0.65f * k; img.color = c;
    }
}
