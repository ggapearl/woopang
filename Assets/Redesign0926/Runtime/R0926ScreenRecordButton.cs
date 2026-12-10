using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 「화면녹화」 버튼 글 — 녹화 중이면 「녹화 끝내기」 · 글 왼쪽 빨간 점은 글 폭에 맞춰 붙인다 (12-10 · R0926ScreenRecord).
/// 버튼 · 점 · 글은 적용 단계(Redesign0926ApplyScreenRecord)가 만든다.
/// </summary>
public class R0926ScreenRecordButton : MonoBehaviour
{
    [SerializeField] private Text label;
    [SerializeField] private RectTransform dot;
    [Tooltip("점과 글 사이")] public float dotGap = 18f;

    private bool shown;
    private string last;

    private void OnEnable() => Paint(true);

    private void LateUpdate() => Paint(false);

    private void Paint(bool force)
    {
        if (label == null) return;
        bool rec = R0926ScreenRecord.Recording;
        if (!force && rec == shown && last == label.text) return;
        shown = rec;
        label.text = rec ? "녹화 끝내기" : "화면녹화";
        last = label.text;
        if (dot == null) return;
        float w = Mathf.Min(label.preferredWidth, label.rectTransform.rect.width);
        float dw = dot.sizeDelta.x;
        // 「● 글」 묶음이 가운데 오게 — 글은 점 폭만큼 오른쪽으로
        label.rectTransform.anchoredPosition = new Vector2((dw + dotGap) / 2f, label.rectTransform.anchoredPosition.y);
        dot.anchoredPosition = new Vector2(label.rectTransform.anchoredPosition.x - w / 2f - dotGap - dw / 2f, dot.anchoredPosition.y);
    }
}
