using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 가게 화면을 그리는 부품 — 줄 · 칸 · 알약 · 칩 · 큰 버튼 · 사진 칸 · 개수 단추 · 체크 · 두 칸 고르기 · 입력 칸.
/// 화면마다 따로 그리지 않고 이 부품만 쓴다 — 색 · 크기는 R0926ShopStyle(Inspector) 한 곳에서.
/// 레이아웃은 세로 · 가로 묶음(LayoutGroup)으로 — 글 길이 · 화면 폭이 달라도 줄이 스스로 맞춘다.
/// </summary>
public static class R0926ShopUI
{
    private static R0926ShopStyle S => R0926ShopStyle.I;

    // ============================================================
    // 기본
    // ============================================================

    public static RectTransform Make(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        if (parent != null)
        {
            go.layer = parent.gameObject.layer;
            rt.SetParent(parent, false);
        }
        return rt;
    }

    /// <summary>부모를 꽉 채운다 (가장자리에서 l · b · r · t 만큼 안쪽)</summary>
    public static RectTransform Stretch(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = new Vector2(l, b);
        rt.offsetMax = new Vector2(-r, -t);
        return rt;
    }

    /// <summary>바탕 — radius 가 있으면 둥근 네모(r0926_pill 9조각)로 모서리를 깎는다</summary>
    public static Image Box(RectTransform rt, Color c, float radius = 0f, bool raycast = false)
    {
        var img = rt.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.color = c;
        img.raycastTarget = raycast;
        if (radius > 0f) Round(img, radius);
        return img;
    }

    public static void Round(Image img, float radius)
    {
        if (img == null || S.round == null || radius <= 0f) return;
        img.sprite = S.round;
        img.type = Image.Type.Sliced;
        img.fillCenter = true;
        img.pixelsPerUnitMultiplier = Mathf.Max(0.01f, S.roundBorderPx / radius);
    }

    public static Text Label(Transform parent, string text, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, bool wrap = true, FontStyle style = FontStyle.Normal)
    {
        var rt = Make("Text", parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = S.font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.horizontalOverflow = wrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.lineSpacing = 1.08f;
        t.raycastTarget = false;
        t.text = text ?? "";
        return t;
    }

    /// <summary>세로 묶음 — 자식 폭은 꽉, 높이는 자식이 원하는 만큼</summary>
    public static VerticalLayoutGroup Column(RectTransform rt, float spacing, float padX = 0f, float padTop = 0f, float padBottom = 0f, TextAnchor align = TextAnchor.UpperLeft)
    {
        var v = rt.GetComponent<VerticalLayoutGroup>();
        if (v == null) v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = new RectOffset(Mathf.RoundToInt(padX), Mathf.RoundToInt(padX), Mathf.RoundToInt(padTop), Mathf.RoundToInt(padBottom));
        v.childAlignment = align;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        return v;
    }

    /// <summary>가로 묶음 — 자식은 원하는 폭, 남는 폭은 Flex 를 준 자식이 가진다</summary>
    public static HorizontalLayoutGroup Row(RectTransform rt, float spacing, float padX = 0f, float padY = 0f, TextAnchor align = TextAnchor.MiddleLeft)
    {
        var h = rt.GetComponent<HorizontalLayoutGroup>();
        if (h == null) h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = spacing;
        h.padding = new RectOffset(Mathf.RoundToInt(padX), Mathf.RoundToInt(padX), Mathf.RoundToInt(padY), Mathf.RoundToInt(padY));
        h.childAlignment = align;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        return h;
    }

    public static LayoutElement Size(Component c, float w = -1f, float h = -1f, float flexW = -1f, float flexH = -1f)
    {
        var le = c.GetComponent<LayoutElement>();
        if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
        if (w >= 0f) { le.minWidth = w; le.preferredWidth = w; }
        if (h >= 0f) { le.minHeight = h; le.preferredHeight = h; }
        if (flexW >= 0f) le.flexibleWidth = flexW;
        if (flexH >= 0f) le.flexibleHeight = flexH;
        return le;
    }

    /// <summary>가로 줄에서 남는 폭을 다 가진다 (글이 길면 줄을 바꾼다)</summary>
    public static LayoutElement Flex(Component c)
    {
        var le = Size(c);
        le.minWidth = 0f;
        le.preferredWidth = 0f;
        le.flexibleWidth = 1f;
        return le;
    }

    /// <summary>누르면 — 바탕이 있으면 누르는 동안 살짝 어두워진다</summary>
    public static Button Tap(Component c, Action onTap)
    {
        var b = c.GetComponent<Button>();
        if (b == null) b = c.gameObject.AddComponent<Button>();
        var g = c.GetComponent<Graphic>();
        if (g == null)
        {
            var hit = c.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            g = hit;
        }
        g.raycastTarget = true;
        b.targetGraphic = g;
        b.transition = Selectable.Transition.ColorTint;
        var cb = b.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = Color.white;
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        cb.disabledColor = new Color(1f, 1f, 1f, 0.45f);
        cb.fadeDuration = 0.08f;
        b.colors = cb;
        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;
        b.onClick.RemoveAllListeners();
        if (onTap != null) b.onClick.AddListener(() => { if (!R0926ShopSheet.Locked) onTap(); });
        return b;
    }

    public static RectTransform Space(Transform parent, float h)
    {
        var rt = Make("Space", parent);
        Size(rt, -1f, h);
        return rt;
    }

    public static Image Divider(Transform parent)
    {
        var rt = Make("Line", parent);
        Size(rt, -1f, 2f);
        return Box(rt, S.line);
    }

    // ============================================================
    // 묶음 부품
    // ============================================================

    /// <summary>둥근 알약 버튼 — 글 폭만큼</summary>
    public static Button Pill(Transform parent, string text, Color bg, Color fg, float h, float pad, int fontSize, Action onTap, FontStyle style = FontStyle.Bold)
    {
        var rt = Make("Pill", parent);
        Box(rt, bg, h * 0.5f, true);
        Row(rt, 0f, pad, 0f, TextAnchor.MiddleCenter);
        Size(rt, -1f, h);
        var t = Label(rt, text, fontSize, fg, TextAnchor.MiddleCenter, false, style);
        Size(t, -1f, h);
        return Tap(rt, onTap);
    }

    /// <summary>테두리 칩 (분류 · 옵션) — 고른 것은 채운 바탕. struck: 고를 수 없음(줄 긋기 · 흐리게)</summary>
    public static Button Chip(Transform parent, string text, bool on, Action onTap, bool struck = false, Color? onColor = null, Color? onInk = null)
    {
        float h = S.chipH;
        var rt = Make("Chip", parent);
        var border = Box(rt, on ? (onColor ?? S.chipOn) : S.chipLine, h * 0.5f, true);
        var inner = Make("Fill", rt);
        Stretch(inner, 3f, 3f, 3f, 3f);
        Box(inner, on ? (onColor ?? S.chipOn) : S.bg, (h - 6f) * 0.5f);
        Row(rt, 0f, S.chipPad, 0f, TextAnchor.MiddleCenter);
        Size(rt, -1f, h);
        var t = Label(rt, struck ? Strike(text) : text, S.subSize, on ? (onInk ?? S.chipOnInk) : S.sub, TextAnchor.MiddleCenter, false, on ? FontStyle.Bold : FontStyle.Normal);
        Size(t, -1f, h);
        inner.SetAsFirstSibling();
        var le = inner.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        var b = Tap(rt, onTap);
        b.targetGraphic = border;
        if (struck) rt.gameObject.AddComponent<CanvasGroup>().alpha = 0.45f;
        return b;
    }

    /// <summary>칩을 다시 만들지 않고 고름 · 안 고름만 바꾼다 (분류 칩 — 내릴 때 지금 보는 분류 따라가기)</summary>
    public static void SetChip(Button chip, bool on, Color? onColor = null, Color? onInk = null)
    {
        if (chip == null) return;
        var border = chip.GetComponent<Image>();
        if (border != null) border.color = on ? (onColor ?? S.chipOn) : S.chipLine;
        var fill = chip.transform.Find("Fill");
        var fillImg = fill != null ? fill.GetComponent<Image>() : null;
        if (fillImg != null) fillImg.color = on ? (onColor ?? S.chipOn) : S.bg;
        var t = chip.GetComponentInChildren<Text>();
        if (t != null)
        {
            t.color = on ? (onInk ?? S.chipOnInk) : S.sub;
            t.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
        }
    }

    /// <summary>글자마다 가운데 줄 (U+0336) — 꽉 찬 시간 칸</summary>
    public static string Strike(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new System.Text.StringBuilder(s.Length * 2);
        foreach (char c in s) { sb.Append(c); if (c != ' ') sb.Append('̶'); }
        return sb.ToString();
    }

    /// <summary>큰 버튼 (아래 띠 · 꽉 찬 폭)</summary>
    public static Button Cta(Transform parent, string text, Color bg, Color fg, Action onTap)
    {
        var rt = Make("Cta", parent);
        Box(rt, bg, S.ctaRadius, true);
        Size(rt, -1f, S.ctaH, 1f);
        var t = Label(rt, text, S.ctaSize, fg, TextAnchor.MiddleCenter, false, FontStyle.Bold);
        Stretch((RectTransform)t.transform, 24f, 0f, 24f, 0f);
        t.name = "Label";
        return Tap(rt, onTap);
    }

    /// <summary>테두리만 있는 큰 버튼 (주문 취소 · 그대로 두기 같은 둘째 버튼)</summary>
    public static Button Ghost(Transform parent, string text, Color ink, Action onTap, float h = -1f)
    {
        if (h <= 0f) h = S.buttonH;
        var rt = Make("Ghost", parent);
        var border = Box(rt, S.chipLine, S.ctaRadius, true);
        var inner = Make("Fill", rt);
        Stretch(inner, 3f, 3f, 3f, 3f);
        Box(inner, S.bg, S.ctaRadius - 3f);
        Size(rt, -1f, h, 1f);
        var t = Label(rt, text, S.bodySize, ink, TextAnchor.MiddleCenter, false, FontStyle.Bold);
        Stretch((RectTransform)t.transform, 24f, 0f, 24f, 0f);
        t.name = "Label";
        var b = Tap(rt, onTap);
        b.targetGraphic = border;
        return b;
    }

    /// <summary>한 줄에 놓인 큰 버튼 — 너비 몫(flex) · 글이 넘치면 줄여서 맞춘다 (12-10 「한 줄에」 버튼들)</summary>
    public static Button Fit(Button b, float flex)
    {
        if (b == null) return null;
        var le = b.GetComponent<LayoutElement>();
        if (le != null) le.flexibleWidth = flex;
        var t = b.transform.Find("Label")?.GetComponent<Text>();
        if (t != null)
        {
            t.resizeTextForBestFit = true;
            t.resizeTextMaxSize = t.fontSize;
            t.resizeTextMinSize = Mathf.Max(20, Mathf.RoundToInt(t.fontSize * 0.6f));
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            ((RectTransform)t.transform).offsetMin = new Vector2(16f, 0f);
            ((RectTransform)t.transform).offsetMax = new Vector2(-16f, 0f);
        }
        return b;
    }

    /// <summary>묶음 칸 (카드) — 안쪽 세로 묶음을 돌려준다</summary>
    public static RectTransform Card(Transform parent, float spacing = -1f, Color? color = null)
    {
        var rt = Make("Card", parent);
        Box(rt, color ?? S.card, S.cardRadius);
        Column(rt, spacing >= 0f ? spacing : S.rowGap, S.cardPad, S.cardPad, S.cardPad);
        return rt;
    }

    /// <summary>왼쪽 이름 · 오른쪽 값 한 줄</summary>
    public static RectTransform Pair(Transform parent, string left, string right, int size, Color lc, Color rc, bool boldRight = false)
    {
        var row = Make("Pair", parent);
        Row(row, 24f, 0f, 6f, TextAnchor.UpperLeft);
        var l = Label(row, left, size, lc, TextAnchor.UpperLeft);
        Flex(l);
        var r = Label(row, right, size, rc, TextAnchor.UpperRight, false, boldRight ? FontStyle.Bold : FontStyle.Normal);
        r.name = "Value";
        return row;
    }

    /// <summary>사진 칸 — 둥근 칸에 꽉 채워(가운데 자름) 보인다. 사진이 없으면 이름 첫 글자</summary>
    public static RawImage Thumb(Transform parent, float size, float radius, string initial, Color? tint = null)
    {
        var rt = Make("Thumb", parent);
        Size(rt, size, size);
        var bg = Box(rt, tint ?? new Color(0.173f, 0.153f, 0.314f, 1f), radius);   // #2C2750
        var mask = rt.gameObject.AddComponent<Mask>();
        mask.showMaskGraphic = true;
        if (!string.IsNullOrEmpty(initial))
        {
            var t = Label(rt, initial.Substring(0, 1), Mathf.RoundToInt(size * 0.42f), S.sub, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            Stretch((RectTransform)t.transform);
            t.name = "Initial";
        }
        var pic = Make("Photo", rt);
        Stretch(pic);
        var raw = pic.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        raw.enabled = false;
        return raw;
    }

    /// <summary>사진을 칸에 꽉 채운다 (가운데를 잘라 비율 유지)</summary>
    public static void Cover(RawImage img, Texture tex)
    {
        if (img == null) return;
        img.texture = tex;
        img.enabled = tex != null;
        if (tex == null) return;
        var r = ((RectTransform)img.transform).rect;
        float boxAspect = r.height > 1f ? r.width / r.height : 1f;
        float texAspect = tex.height > 0 ? tex.width / (float)tex.height : 1f;
        if (texAspect > boxAspect) { float w = boxAspect / texAspect; img.uvRect = new Rect((1f - w) * 0.5f, 0f, w, 1f); }
        else { float h = texAspect / boxAspect; img.uvRect = new Rect(0f, (1f - h) * 0.5f, 1f, h); }
        var initial = img.transform.parent != null ? img.transform.parent.Find("Initial") : null;
        if (initial != null) initial.gameObject.SetActive(false);
    }

    /// <summary>사진 받기 — 기기에 둔 것은 바로. textures 에 모아 화면을 닫을 때 한꺼번에 놓는다</summary>
    public static IEnumerator Load(string url, Dictionary<string, Texture2D> textures, Action<Texture2D> done)
    {
        if (string.IsNullOrEmpty(url)) { done?.Invoke(null); yield break; }
        if (textures != null && textures.TryGetValue(url, out var have) && have != null) { done?.Invoke(have); yield break; }
        byte[] bytes = null;
        yield return R0926ChatPhoto.Fetch(url, R0926ShopApi.PhotoKey(url), b => bytes = b);
        var tex = R0926ChatPhoto.Decode(bytes);
        if (tex != null && textures != null)
        {
            if (textures.TryGetValue(url, out var dup) && dup != null) { UnityEngine.Object.Destroy(tex); tex = dup; }
            else textures[url] = tex;
        }
        done?.Invoke(tex);
    }

    public static void Release(Dictionary<string, Texture2D> textures)
    {
        if (textures == null) return;
        foreach (var t in textures.Values) if (t != null) UnityEngine.Object.Destroy(t);
        textures.Clear();
    }

    /// <summary>개수 단추 [− n +] — 바뀐 값을 알린다 (min 밑 · max 위로는 안 간다)</summary>
    public static Text Stepper(Transform parent, int qty, Action<int> onChange, int min = 0, int max = 99)
    {
        float h = S.stepperH, cell = S.stepperCell;
        var rt = Make("Stepper", parent);
        var border = Box(rt, S.chipLine, h * 0.5f);
        var inner = Make("Fill", rt);
        Stretch(inner, 3f, 3f, 3f, 3f);
        Box(inner, S.bg, (h - 6f) * 0.5f);
        inner.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Row(rt, 0f, 0f, 0f, TextAnchor.MiddleCenter);
        Size(rt, cell * 3f, h);
        int value = qty;
        Text num = null;
        void Btn(string sign, int d)
        {
            var b = Make(d < 0 ? "Minus" : "Plus", rt);
            Size(b, cell, h);
            var t = Label(b, sign, S.headSize, S.ink, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            Stretch((RectTransform)t.transform);
            Tap(b, () =>
            {
                int next = Mathf.Clamp(value + d, min, max);
                if (next == value) return;
                value = next;
                if (num != null) num.text = value.ToString();
                onChange?.Invoke(value);
            });
        }
        Btn("−", -1);
        var mid = Make("Qty", rt);
        Size(mid, cell, h);
        num = Label(mid, qty.ToString(), S.bodySize, S.ink, TextAnchor.MiddleCenter, false, FontStyle.Bold);
        Stretch((RectTransform)num.transform);
        Btn("+", 1);
        border.raycastTarget = false;
        return num;
    }

    /// <summary>체크 줄 — 네모(체크) + 글. 누르면 바뀐 값을 알린다</summary>
    public static Button CheckRow(Transform parent, string text, bool on, Action<bool> onChange, int fontSize = -1)
    {
        var row = Make("Check", parent);
        Row(row, 28f, 0f, 10f, TextAnchor.MiddleLeft);
        var box = Make("Box", row);
        Size(box, S.checkSize, S.checkSize);
        var boxImg = Box(box, on ? S.pink : S.chipLine, S.checkSize * 0.28f);
        var inner = Make("Fill", box);
        Stretch(inner, 4f, 4f, 4f, 4f);
        var innerImg = Box(inner, on ? S.pink : S.bg, S.checkSize * 0.24f);
        var mark = Make("Mark", box);
        Stretch(mark, 10f, 10f, 10f, 10f);
        var markImg = mark.gameObject.AddComponent<Image>();
        markImg.sprite = S.check;
        markImg.color = Color.white;
        markImg.preserveAspect = true;
        markImg.raycastTarget = false;
        markImg.enabled = on && S.check != null;
        var t = Label(row, text, fontSize > 0 ? fontSize : S.subSize, S.ink, TextAnchor.MiddleLeft);
        Flex(t);
        bool value = on;
        return Tap(row, () =>
        {
            value = !value;
            boxImg.color = value ? S.pink : S.chipLine;
            innerImg.color = value ? S.pink : S.bg;
            markImg.enabled = value && S.check != null;
            onChange?.Invoke(value);
        });
    }

    /// <summary>두 칸 고르기 (포장 / 매장에서) — 고른 칸은 흰 바탕</summary>
    public static RectTransform Segment(Transform parent, string[] labels, int on, Action<int> onPick)
    {
        float h = S.buttonH;
        var rt = Make("Segment", parent);
        Box(rt, S.card, h * 0.5f);
        Row(rt, 0f, 6f, 6f, TextAnchor.MiddleCenter);
        var hg = rt.GetComponent<HorizontalLayoutGroup>();
        hg.childForceExpandWidth = true;
        Size(rt, -1f, h);
        for (int i = 0; i < labels.Length; i++)
        {
            int k = i;
            var cell = Make("Cell" + i, rt);
            Size(cell, -1f, h - 12f, 1f);
            Box(cell, i == on ? S.chipOn : new Color(0, 0, 0, 0), (h - 12f) * 0.5f, true);
            var t = Label(cell, labels[i], S.bodySize, i == on ? S.chipOnInk : S.mute, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            Stretch((RectTransform)t.transform);
            Tap(cell, () => { if (k != on) onPick?.Invoke(k); });
        }
        return rt;
    }

    /// <summary>한 줄 입력 칸 — 글자 수 제한 · 바뀔 때마다 알림</summary>
    public static InputField Input(Transform parent, string placeholder, int maxLen, string value, Action<string> onChange)
    {
        float h = S.buttonH;
        var rt = Make("Input", parent);
        Box(rt, S.card, S.cardRadius * 0.6f, true);
        Size(rt, -1f, h);
        var tx = Label(rt, "", S.bodySize, S.ink, TextAnchor.MiddleLeft, false);
        Stretch((RectTransform)tx.transform, 36f, 0f, 36f, 0f);
        tx.supportRichText = false;
        var ph = Label(rt, placeholder, S.bodySize, S.mute, TextAnchor.MiddleLeft, false);
        Stretch((RectTransform)ph.transform, 36f, 0f, 36f, 0f);
        ph.name = "Placeholder";
        var input = rt.gameObject.AddComponent<InputField>();
        input.textComponent = tx;
        input.placeholder = ph;
        input.characterLimit = maxLen;
        input.lineType = InputField.LineType.SingleLine;
        input.caretColor = S.pink;
        input.selectionColor = new Color(S.pink.r, S.pink.g, S.pink.b, 0.35f);
        input.text = value ?? "";
        if (onChange != null) input.onValueChanged.AddListener(v => onChange(v));
        return input;
    }

    // ============================================================
    // 움직임
    // ============================================================

    public static float EaseOut(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }

    public static IEnumerator Fade(CanvasGroup cg, float to, float time)
    {
        if (cg == null) yield break;
        float from = cg.alpha, t = 0f;
        while (t < time && cg != null)
        {
            t += Time.unscaledDeltaTime;
            cg.alpha = Mathf.Lerp(from, to, EaseOut(t / time));
            yield return null;
        }
        if (cg != null) cg.alpha = to;
    }

    /// <summary>살짝 흔들기 — 옵션을 최대보다 더 고르려 할 때</summary>
    public static IEnumerator Shake(RectTransform rt, float amp = 18f, float time = 0.36f)
    {
        if (rt == null) yield break;
        var start = rt.anchoredPosition;
        float t = 0f;
        while (t < time && rt != null)
        {
            t += Time.unscaledDeltaTime;
            float k = 1f - t / time;
            rt.anchoredPosition = start + new Vector2(Mathf.Sin(t * 60f) * amp * k, 0f);
            yield return null;
        }
        if (rt != null) rt.anchoredPosition = start;
    }

    /// <summary>화면 아래 · 위 안전영역(노치 · 홈 막대)을 캔버스 단위로</summary>
    public static void SafeInsets(RectTransform within, out float top, out float bottom)
    {
        top = bottom = 0f;
#if !UNITY_EDITOR
        var canvas = within != null ? within.GetComponentInParent<Canvas>() : null;
        float k = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        if (k <= 0f) k = 1f;
        var safe = Screen.safeArea;
        top = Mathf.Max(0f, (Screen.height - safe.yMax) / k);
        bottom = Mathf.Max(0f, safe.yMin / k);
#endif
    }
}

/// <summary>누르고 있으면 (계산대 쿠폰 길게 누르기) — 시간을 채우면 한 번 알린다</summary>
public class R0926ShopHold : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public float holdFor = 1.2f;
    public Action<float> progress;
    public Action done;
    private float since = -1f;
    private bool fired;

    public void OnPointerDown(PointerEventData e) { since = Time.unscaledTime; fired = false; }
    public void OnPointerUp(PointerEventData e) => Cancel();
    public void OnPointerExit(PointerEventData e) => Cancel();

    private void Cancel()
    {
        since = -1f;
        if (!fired) progress?.Invoke(0f);
    }

    private void Update()
    {
        if (since < 0f || fired) return;
        float k = (Time.unscaledTime - since) / Mathf.Max(0.1f, holdFor);
        progress?.Invoke(Mathf.Clamp01(k));
        if (k >= 1f) { fired = true; since = -1f; done?.Invoke(); }
    }
}
