using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 숫자 줄 한 칸의 글 — 「숫자(크게)\n이름(작게 · 옅게)」. 이름이 칸 폭보다 넓으면 이름 글씨만 줄여 옆 칸과 겹치지 않게 한다.
/// (12-06 대표님 「프로필 같은 경우에는 단골가게 favorite places 이렇게 나오다 보니까 너무 길어서 텍스트가 겹쳐서 … 겹치거나 하는 게 없도록」
///  — 팔로잉 · 팔로워 · 등록장소 · 단골가게 · 보물찾기 다섯 칸이 200 씩이라 영어 · 스페인어 이름이 옆 칸을 덮었다)
/// </summary>
public static class R0926StatLabel
{
    public const string MutedHex = "#8C959D";
    private const int MinLabel = 26;

    public static string Make(Text t, string num, string label, int countSize = 88, int labelSize = 46, string colorHex = MutedHex)
    {
        int size = FitSize(t, label, labelSize);
        return "<size=" + countSize + "><b>" + num + "</b></size>\n<size=" + size + "><color=" + colorHex + ">" + label + "</color></size>";
    }

    private static int FitSize(Text t, string label, int labelSize)
    {
        if (t == null || t.font == null || string.IsNullOrEmpty(label)) return labelSize;
        float avail = t.rectTransform.rect.width - 10f;
        if (avail <= 0f) return labelSize;
        var set = t.GetGenerationSettings(new Vector2(100000f, 1000f));
        set.fontSize = labelSize;
        set.richText = false;
        set.resizeTextForBestFit = false;
        set.horizontalOverflow = HorizontalWrapMode.Overflow;
        float w = t.cachedTextGeneratorForLayout.GetPreferredWidth(label, set) / t.pixelsPerUnit;
        return w <= avail ? labelSize : Mathf.Max(MinLabel, Mathf.FloorToInt(labelSize * avail / w));
    }
}
