using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 글 줄 수 재기 · 줄이기 — 글이 보일 자리(Text)와 같은 글꼴·크기·줄 간격·폭으로 잰다
/// (12-05 대표님 「'소개' 입력한 바에 있어서 3줄까지만 … 길게 치면 프로필아이디에 뭐 다 겹쳐보이고」).
///  · Lines — 몇 줄로 보일지 · 그 높이 (캔버스 단위)
///  · Fit — maxLines 줄을 넘으면 뒤를 덜어 낸다. tail(…)을 주면 덜어 낸 끝에 붙이고, 붙여도 maxLines 안에 들게
/// </summary>
public static class R0926TextFit
{
    private static TextGenerator gen;
    private static readonly List<UILineInfo> lines = new List<UILineInfo>();

    private static TextGenerationSettings Settings(Text style, float width)
    {
        var s = style.GetGenerationSettings(new Vector2(Mathf.Max(1f, width), 0f));
        s.horizontalOverflow = HorizontalWrapMode.Wrap;
        s.verticalOverflow = VerticalWrapMode.Overflow;
        s.resizeTextForBestFit = false;
        s.updateBounds = true;
        return s;
    }

    private static int Count(string s, TextGenerationSettings set)
    {
        if (gen == null) gen = new TextGenerator();
        gen.Populate(s, set);
        return gen.lineCount;
    }

    /// <summary>width 폭에서 몇 줄인지 — height 는 그 글 높이 (캔버스 단위)</summary>
    public static int Lines(Text style, string s, float width, out float height)
    {
        height = 0f;
        if (style == null || style.font == null || string.IsNullOrEmpty(s)) return 0;
        int n = Count(s, Settings(style, width));
        float ppu = style.pixelsPerUnit > 0f ? style.pixelsPerUnit : 1f;
        height = gen.rectExtents.height / ppu;
        return n;
    }

    /// <summary>한 줄로 쓸 때 폭 (캔버스 단위) — fontSize 를 주면 그 크기로 잰다 (아이디 글씨 줄이기 · R0926ProfileLayout)</summary>
    public static float Width(Text style, string s, int fontSize = 0)
    {
        if (style == null || style.font == null || string.IsNullOrEmpty(s)) return 0f;
        var set = Settings(style, 0f);
        set.horizontalOverflow = HorizontalWrapMode.Overflow;
        if (fontSize > 0) set.fontSize = fontSize;
        if (gen == null) gen = new TextGenerator();
        gen.Populate(s, set);
        float ppu = style.pixelsPerUnit > 0f ? style.pixelsPerUnit : 1f;
        return gen.rectExtents.width / ppu;
    }

    /// <summary>maxLines 줄 안에 드는 가장 긴 앞부분 (넘치지 않으면 그대로) — tail 이 있으면 덜어 낸 때만 끝에 붙인다</summary>
    public static string Fit(Text style, string s, float width, int maxLines, string tail = null)
    {
        if (style == null || style.font == null || string.IsNullOrEmpty(s) || maxLines <= 0) return s;
        var set = Settings(style, width);
        if (Count(s, set) <= maxLines) return s;

        // 앞 maxLines 줄은 반드시 든다 — 거기서부터 끝 쪽으로 반씩 좁혀 가장 긴 앞부분을 찾는다 (글자 하나 칠 때마다 몇 번만 잰다)
        int lo = 0;
        if (tail == null)
        {
            gen.GetLines(lines);
            lo = maxLines < lines.Count ? Mathf.Clamp(lines[maxLines].startCharIdx, 0, s.Length) : 0;
            if (lo > 0 && s[lo - 1] == '\n') lo--;   // 줄바꿈으로 끝나면 그 뒤 빈 줄이 한 줄 더
            if (lo > 0 && s[lo - 1] == '\r') lo--;
        }
        int hi = s.Length - 1;
        lo = Mathf.Min(lo, hi);
        while (lo < hi)
        {
            int mid = (lo + hi + 1) / 2;
            if (Count(Part(s, mid, tail), set) <= maxLines) lo = mid;
            else hi = mid - 1;
        }
        return Part(s, lo, tail);
    }

    // 앞 n 글자 (+ tail) — 이모지 반쪽(서로게이트)이 남지 않게
    private static string Part(string s, int n, string tail)
    {
        if (n > 0 && n < s.Length && char.IsHighSurrogate(s[n - 1])) n--;
        string p = s.Substring(0, n);
        return tail == null ? p : p.TrimEnd() + tail;
    }
}
