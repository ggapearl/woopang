using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 카드 배치 (0930 시안) — 보이는 항목만 위에서부터 차례로 쌓고 카드 높이를 내용에 맞춘다.
/// 내 프로필/남의 프로필에 따라 ProfileManager 가 버튼·SNS 줄을 켜고 끄고 위치도 옮기는데,
/// 예전엔 좌표가 박혀 있어 빈칸이 그대로 남았다. 여기서 매 프레임 끝에 다시 놓아 늘 촘촘하게.
///  · 공개 상태: 글자 색(분홍/노랑/회색) 그대로 옅은 알약 + 점
///  · 팔로잉·팔로워: "12\n팔로잉" → 숫자는 크고 굵게, 이름은 작고 옅게
///  · 보물찾기 펼침처럼 길어지는 칸은 카드가 화면(위 안전 영역 ~ 도크 위)을 넘지 않게 그 칸만 줄인다 — 그 안은 스크롤
/// </summary>
public class R0926ProfileLayout : MonoBehaviour
{
    [Serializable]
    public class Item
    {
        public RectTransform rt;
        [Tooltip("이 오브젝트가 꺼져 있으면 건너뛴다 (비우면 rt)")]
        public GameObject activeIf;
        public float height;
        [Tooltip("0 이하면 지금 폭 그대로")]
        public float width;
        public float gapBefore;
        [Tooltip("같은 가운데에 함께 놓을 것 (예: 사진 위 테두리)")]
        public RectTransform companion;
        [Tooltip("켜져 있으면 오른쪽에 나란히 — 두 칸이 폭을 반씩 (예: '팔로우 중 | 메세지 보내기')")]
        public RectTransform pair;
        [Tooltip("글 끝에 붙는 인장 (반려동물 인증) — 보이는 동안 그 폭만큼 칸을 좁혀 「글 + 인장」이 가운데 오게 한다 (폭을 정해 둔 항목만 · 12-03)")]
        public R0926PetMark tail;
        [Tooltip("글 칸 — 0 이면 높이 고정. 1 이상이면 글 줄 수(이만큼까지)에 맞춰 칸을 늘리고 넘치는 끝은 … 로 줄인다 (height 는 가장 작은 높이) — 소개를 길게 써도 아이디·숫자 줄을 덮지 않게 (12-05)")]
        public int maxLines;
        [Tooltip("0 이면 끔 — 한 줄 글(아이디). 칸 폭에 안 들어가면 이 크기까지 글씨를 줄이고, 그래도 넘치면 끝을 … 로 — 두 줄로 꺾여 위 공개 알약 · 아래 소개와 겹치지 않게 (12-05)")]
        public int minFont;
        [NonSerialized] public float extra;   // 실행 중 더한 높이 (SetExtra)
        [NonSerialized] public Text text;
        [NonSerialized] public string full, shown;   // 받은 글 · 줄여 보인 글
        [NonSerialized] public float fitW = -1f, fitH;
        [NonSerialized] public int fitSize;
        [NonSerialized] public int baseFont;   // 줄이기 전 글씨 크기 (처음 잰 값)
        [NonSerialized] public bool fitSeal;   // 맞출 때 인장이 있었는지
    }

    [SerializeField] private RectTransform card;
    [SerializeField] private RectTransform[] stretchParents;   // TopPanel·BottomPanel — 카드와 같은 크기로
    [SerializeField] private Item[] items;
    [SerializeField] private float padTop = 80f;
    [SerializeField] private float padBottom = 74f;
    [SerializeField] private float minHeight = 900f;
    [SerializeField] private float pairGap = 24f;

    [Header("공개 상태 알약")]
    [SerializeField] private Text visText;
    [SerializeField] private Image visPill;
    [SerializeField] private Image visDot;

    [Header("팔로잉 · 팔로워")]
    [SerializeField] private Text[] countTexts;
    [SerializeField] private int countSize = 88;
    [SerializeField] private int labelSize = 46;

    [Header("화면에 맞추기 — 카드가 화면보다 길면 이 항목만 줄인다 (그 안은 스스로 스크롤)")]
    [SerializeField] private RectTransform shrinkItem;
    [Tooltip("이 위로만 — 도크 자리 (비우면 화면 아래 끝)")]
    [SerializeField] private RectTransform floor;
    [Tooltip("카드 가운데 자리 — 부모 가운데에서 위로")]
    [SerializeField] private float homeY = 90f;
    [SerializeField] private float margin = 40f;
    [SerializeField] private float minShrink = 360f;

    [Header("틀 크기 고정 (12-01 — 목록 창과 같은 틀)")]
    [Tooltip("켜면 카드 크기를 바꾸지 않는다 — 틀 안에서 내용을 가운데로, 넘치면 줄일 항목을 줄이고 그래도 넘치면 내용을 작게 (가로 화면)")]
    [SerializeField] private bool fixedFrame;
    [Tooltip("남는 자리를 어디에 — 0 위로 붙임 · 0.5 가운데")]
    [SerializeField] private float centerBias = 0.5f;

    private Canvas rootCanvas;
    private static readonly Vector3[] corners = new Vector3[4];

    /// <summary>항목 높이에 실행 중 더한다 (0 이면 원래대로) — 숫자 줄에 '주최' 칸이 붙을 때 · 보물찾기 펼침 칸</summary>
    public void SetExtra(RectTransform rt, float extra)
    {
        if (items == null) return;
        foreach (var it in items) if (it != null && it.rt == rt) it.extra = extra;
    }

    /// <summary>나란히 놓던 두 칸 중 왼쪽(rt)을 빼고 오른쪽(pair)만 한 칸으로 — 화면녹화가 없는 휴대폰의 「화면녹화 | 로그아웃」 줄 (12-10)</summary>
    public void Unpair(RectTransform rt)
    {
        if (items == null || rt == null) return;
        foreach (var it in items)
            if (it != null && it.rt == rt && it.pair != null) { it.rt = it.pair; it.pair = null; it.text = null; }
    }

    private void LateUpdate()
    {
        if (card == null || items == null) return;
        if (stretchParents != null)
            foreach (var p in stretchParents)
            {
                if (p == null) continue;
                // 가로 자리(x)는 건드리지 않는다 — 보물찾기 쪽이 들어오면 R0926SubPages 가 첫 쪽(TopPanel · BottomPanel)을 왼쪽으로 민다 (12-05)
                if (p.anchorMin != Vector2.zero || p.anchorMax != Vector2.one || p.sizeDelta != Vector2.zero)
                {
                    p.anchorMin = Vector2.zero; p.anchorMax = Vector2.one;
                    p.sizeDelta = Vector2.zero;
                }
                if (p.anchoredPosition.y != 0f) p.anchoredPosition = new Vector2(p.anchoredPosition.x, 0f);
            }

        StyleVisibility();
        StyleCounts();
        if (fixedFrame) { LayoutFixed(); return; }

        // 화면보다 길면 줄일 항목(보물찾기 펼침)에서 넘치는 만큼 덜어 낸다
        float cut = 0f;
        float room = Room();
        if (room > 0f)
        {
            float over = Stack(false, 0f) + padBottom - room;
            foreach (var it in items)
                if (over > 0f && it != null && it.rt == shrinkItem && Visible(it))
                    cut = Mathf.Min(over, Mathf.Max(0f, it.height + it.extra - minShrink));
        }
        float h = Mathf.Max(minHeight, Stack(true, cut) + padBottom);
        if (!Mathf.Approximately(card.sizeDelta.y, h)) card.sizeDelta = new Vector2(card.sizeDelta.x, h);
    }

    // 틀 크기 그대로 — 넘치면 줄일 항목을 줄이고, 남으면 가운데로, 그래도 넘치면(가로 화면) 안쪽(TopPanel · BottomPanel)을 위 끝 기준으로 줄인다
    private void LayoutFixed()
    {
        float room = card.rect.height;
        if (room <= 1f) return;
        float cut = 0f;
        float over = Stack(false, 0f) + padBottom - room;
        if (over > 0f)
            foreach (var it in items)
                if (it != null && it.rt == shrinkItem && Visible(it))
                    cut = Mathf.Min(over, Mathf.Max(0f, it.height + it.extra - minShrink));
        float need = Stack(false, cut) + padBottom;
        float k = need > room ? room / need : 1f;
        float shift = need < room ? (room - need) * Mathf.Clamp01(centerBias) : 0f;
        Stack(true, cut, shift);
        if (stretchParents == null) return;
        foreach (var p in stretchParents)
        {
            if (p == null) continue;
            if (p.pivot != new Vector2(0.5f, 1f)) p.pivot = new Vector2(0.5f, 1f);
            if (!Mathf.Approximately(p.localScale.x, k)) p.localScale = new Vector3(k, k, 1f);
            if (p.anchoredPosition.y != 0f) p.anchoredPosition = new Vector2(p.anchoredPosition.x, 0f);   // x 는 R0926SubPages 몫
        }
    }

    // 위에서부터 쌓는다 — 카드 위 끝이 0, 아래로 음수. 쌓은 높이를 돌려준다 (shift = 위 여백에 더함)
    private float Stack(bool place, float cut, float shift = 0f)
    {
        float y = padTop + shift;
        bool first = true;
        foreach (var it in items)
        {
            if (!Visible(it))
            {
                // 접은 빈 글(소개 없는 계정)은 켜진 채 옛 자리에 남는다 — 보이지 않는 칸이 아이디 옆 인장 위를 덮어 누름을 가로챘다 (12-03). 높이를 0 으로
                if (place && Gate(it) && it.rt.sizeDelta.y != 0f) it.rt.sizeDelta = new Vector2(it.rt.sizeDelta.x, 0f);
                continue;
            }
            if (!first) y += it.gapBefore;
            first = false;
            float ih = it.height + it.extra - (it.rt == shrinkItem ? cut : 0f);
            float w = it.width > 0f ? it.width : it.rt.sizeDelta.x;
            bool paired = it.pair != null && it.pair.gameObject.activeSelf;
            float slot = !paired && it.tail != null && it.width > 0f ? Mathf.Min(it.tail.Slot, w * 0.3f) : 0f;
            if (it.minFont > 0)
            {
                var seal = !paired && it.width > 0f ? it.tail : null;
                FitLine(it, paired ? (w - pairGap) / 2f : w, seal);
                if (seal != null && it.text != null) slot = Mathf.Min(seal.SlotAt(it.text.fontSize), w * 0.3f);   // 줄인 글씨에 맞춘 인장 폭 (인장은 다음 프레임에 작아진다)
            }
            else if (it.maxLines > 0 && !paired) ih = Mathf.Max(ih, FitText(it, w - slot));
            if (place)
            {
                if (paired)
                {
                    float half = (w - pairGap) / 2f;
                    Place(it.rt, y, half, ih, -(half + pairGap) / 2f);
                    Place(it.pair, y, half, ih, (half + pairGap) / 2f);
                }
                else Place(it.rt, y, w - slot, ih, -slot / 2f);
                if (it.companion != null)
                {
                    // 같은 가운데에 (크기는 그대로)
                    var c = it.companion;
                    c.anchorMin = c.anchorMax = new Vector2(0.5f, 1f);
                    c.pivot = new Vector2(0.5f, 0.5f);
                    c.anchoredPosition = new Vector2(0f, -(y + ih / 2f));
                }
            }
            y += ih;
        }
        return y - shift;
    }

    // 글 칸 높이 — maxLines 줄까지는 글에 맞춰 늘리고, 넘치면 끝을 … 로 줄인다. 글 · 폭 · 크기가 그대로면 지난 값
    private static float FitText(Item it, float width)
    {
        if (it.text == null) it.text = it.rt.GetComponent<Text>();
        var tx = it.text;
        if (tx == null) return 0f;
        string now = tx.text ?? "";
        if (now != it.shown) { it.full = now; it.fitW = -1f; }   // 누가 새 글을 넣었다 (ProfileManager)
        if (Mathf.Approximately(width, it.fitW) && it.fitSize == tx.fontSize) return it.fitH;
        string s = R0926TextFit.Fit(tx, it.full, width, it.maxLines, "…");
        if (s != now) tx.text = s;
        it.shown = s;
        it.fitW = width;
        it.fitSize = tx.fontSize;
        R0926TextFit.Lines(tx, s, width, out it.fitH);
        return it.fitH;
    }

    // 한 줄 글(아이디) — 칸(인장 자리 빼고)에 안 들어가면 minFont 까지 글씨를 줄이고, 그래도 넘치면 끝을 … 로. 글 · 폭 · 인장이 그대로면 그냥 둔다
    private static void FitLine(Item it, float width, R0926PetMark seal)
    {
        if (it.text == null) it.text = it.rt.GetComponent<Text>();
        var tx = it.text;
        if (tx == null) return;
        string now = tx.text ?? "";
        if (now != it.shown) { it.full = now; it.fitW = -1f; }   // 새 아이디 (ProfileManager)
        bool sealOn = seal != null && seal.SlotAt(1f) > 0f;
        if (Mathf.Approximately(width, it.fitW) && sealOn == it.fitSeal) return;
        if (it.baseFont <= 0) it.baseFont = tx.fontSize;
        string full = it.full ?? "";
        int size = it.baseFont;
        float w0 = R0926TextFit.Width(tx, full, size);
        if (w0 > Room(width, seal, size))
        {
            // 글 폭은 글씨 크기에 거의 비례 — 어림한 크기에서 실제로 재며 한 칸씩 맞춘다
            size = Mathf.Clamp(Mathf.FloorToInt(size * Room(width, seal, size) / w0), it.minFont, it.baseFont);
            while (size < it.baseFont && R0926TextFit.Width(tx, full, size + 1) <= Room(width, seal, size + 1)) size++;
            while (size > it.minFont && R0926TextFit.Width(tx, full, size) > Room(width, seal, size)) size--;
        }
        if (tx.fontSize != size) tx.fontSize = size;
        string s = R0926TextFit.Fit(tx, full, Room(width, seal, size), 1, "…");
        if (s != now) tx.text = s;
        it.shown = s;
        it.fitW = width;
        it.fitSeal = sealOn;
    }

    // 글이 쓸 폭 — 인장이 있으면 그 글씨 크기의 인장 자리만큼 뺀다 (배치와 같게 폭의 30% 까지)
    private static float Room(float width, R0926PetMark seal, int fontSize) =>
        width - (seal != null ? Mathf.Min(seal.SlotAt(fontSize), width * 0.3f) : 0f);

    private static bool Visible(Item it)
    {
        if (!Gate(it)) return false;
        // 비어 있는 글(소개 없는 계정)은 자리를 접는다 — 이름과 숫자 사이가 휑하게 비었다
        var tx = it.rt.GetComponent<Text>();
        return tx == null || !string.IsNullOrWhiteSpace(tx.text);
    }

    // 켜져 있는 항목인지 (글이 비었는지는 따로 — Visible)
    private static bool Gate(Item it)
    {
        if (it == null || it.rt == null) return false;
        // 부모(TopPanel·BottomPanel)는 늘 켜져 있다 — 자기 자신이 켜졌는지만 본다
        var gate = it.activeIf != null ? it.activeIf : it.rt.gameObject;
        return gate.activeSelf;
    }

    // 카드가 쓸 수 있는 높이 — 가운데 자리(homeY)는 그대로, 위(안전 영역 아래)와 아래(도크 위) 중 가까운 쪽까지 같은 만큼.
    // 끌어 내려 닫는 동안 카드가 움직여도 바뀌지 않게 카드 위치는 보지 않는다
    private float Room()
    {
        var parent = card.parent as RectTransform;
        if (shrinkItem == null || parent == null) return 0f;
        if (rootCanvas == null) { var c = GetComponentInParent<Canvas>(); rootCanvas = c != null ? c.rootCanvas : null; }
        float scale = rootCanvas != null && rootCanvas.scaleFactor > 0f ? rootCanvas.scaleFactor : 1f;
        Rect r = parent.rect, safe = Screen.safeArea;
        float top = r.yMax - (Screen.height - safe.yMax) / scale - margin;
        float bottom = r.yMin + safe.yMin / scale + margin;
        if (floor != null && floor.gameObject.activeInHierarchy)
        {
            floor.GetWorldCorners(corners);
            bottom = Mathf.Max(bottom, parent.InverseTransformPoint(corners[1]).y + margin);
        }
        float center = r.center.y + homeY;
        return 2f * Mathf.Min(top - center, center - bottom);
    }

    private static void Place(RectTransform rt, float top, float w, float h, float x = 0f)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x, -top);
        rt.sizeDelta = new Vector2(w, h);
    }

    private void StyleVisibility()
    {
        if (visText == null || visPill == null) return;
        // 글자는 알약의 자식 — 알약을 꺼도 글자 자신의 켜짐(내 프로필일 때만)은 따로 본다
        bool on = visText.gameObject.activeSelf && !string.IsNullOrEmpty(visText.text);
        if (visPill.gameObject.activeSelf != on) visPill.gameObject.SetActive(on);
        if (!on) return;
        Color c = visText.color;
        float tw = visText.preferredWidth;
        float dot = visDot != null ? visDot.rectTransform.sizeDelta.x : 0f;
        float pad = 36f, gap = dot > 0f ? 16f : 0f;
        float w = pad + dot + gap + tw + pad;
        visPill.rectTransform.sizeDelta = new Vector2(w, visPill.rectTransform.sizeDelta.y);
        visPill.color = new Color(c.r, c.g, c.b, 0.13f);
        // 글자는 알약 안 (알약과 같은 가운데에서 점만큼 오른쪽)
        var trt = visText.rectTransform;
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.5f, 0.5f);
        trt.anchoredPosition = new Vector2((dot + gap) / 2f, 0f);
        trt.sizeDelta = new Vector2(tw + 4f, visPill.rectTransform.sizeDelta.y);
        if (visDot != null)
        {
            visDot.color = c;
            var drt = visDot.rectTransform;
            drt.anchorMin = drt.anchorMax = drt.pivot = new Vector2(0.5f, 0.5f);
            drt.anchoredPosition = new Vector2(-w / 2f + pad + dot / 2f, 0f);
        }
    }

    private void StyleCounts()
    {
        if (countTexts == null) return;
        foreach (var t in countTexts)
        {
            if (t == null || string.IsNullOrEmpty(t.text) || t.text.IndexOf('<') >= 0) continue;
            int k = t.text.IndexOf('\n');
            if (k < 0) continue;
            string num = t.text.Substring(0, k).Trim(), label = t.text.Substring(k + 1).Trim();
            t.supportRichText = true;
            t.text = R0926StatLabel.Make(t, num, label, countSize, labelSize);   // 칸보다 긴 이름(Seguidores 등)은 글씨만 줄인다 (12-06)
        }
    }
}
