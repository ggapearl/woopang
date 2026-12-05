using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 상세페이지 장소 이름 바로 오른쪽 단골 배지 (12-05 대표님 A안 · 「상세페이지는 문제없는데」 · 「장소의 이름 우측에 '단골모양' 이모지 … 에 숫자가
/// 하나 더 올라가는 게 바로 보이겠지?」).
///  · 이름과 배지가 한 덩어리로 가운데 — 이름 칸을 배지 폭만큼 좁히고 그 절반만큼 왼쪽으로 (반려동물 인장과 같은 방식 · R0926PetMark).
///    이름이 길면 좁힌 칸 안에서 줄이 바뀌고, 배지는 마지막 줄 끝 바로 오른쪽 · 글줄 가운데 높이에 선다 (배지는 잘리지 않는다).
///  · 창이 열릴 때 그 장소의 수를 새로 묻는다 (오래된 수를 쓰지 않게). 「…」 → 「단골등록」을 누르면 그 자리에서 +1 · 톡 튄다.
///  · 0명이면 배지가 없고 이름 칸도 원래대로. 이름 칸 크기는 다른 것(가로 · 세로 배치)이 바꾸면 그 값을 새 기준으로 삼는다.
/// Redesign0926 적용(ApplyRegularBadge)이 이름(PlaceName)에 붙이고, 배지(RegularBadge0926)는 이름의 자식 — 이름이 꺼지면 같이 꺼진다.
/// </summary>
[DefaultExecutionOrder(1000)]
public class R0926RegularNameBadge : MonoBehaviour
{
    [SerializeField] private Text target;
    [SerializeField] private R0926RegularBadge badge;
    [Tooltip("배지 1단계 높이 (이름 글자 크기 배)")] [SerializeField] private float heightK = 0.80f;
    [Tooltip("이름 끝과 배지 사이 (이름 글자 크기 배)")] [SerializeField] private float gapK = 0.2f;
    [Tooltip("배지를 글 줄 칸 가운데보다 이만큼(이름 글자 크기 배) 아래로 — 한글 글자는 칸 가운데보다 아래에 그려져 배지가 떠 보였다 (12-06 대표님 「배지가 조금 올라가있거든?」 2차)")]
    [SerializeField] private float inkDropK = 0.02f;
    /// <summary>배지를 글 줄 가운데보다 내린 만큼 (이름 글자 크기 배 · 플레이 시험)</summary>
    public float InkDropK => inkDropK;
    [Tooltip("창이 열릴 때 이보다 오래된 수면 새로 묻는다 (초)")] [SerializeField] private float freshOnOpen = 5f;

    private DoubleTap3D lastDt;
    private object lastSource;
    private string key;
    private bool applied;
    private Vector2 basePos, baseSize, wrotePos, wroteSize;
    private float slot;

    public string Key => key;
    public bool Showing => badge != null && badge.gameObject.activeSelf;
    public R0926RegularBadge Badge => badge;

    private void LateUpdate()
    {
        if (target == null || badge == null) return;
        var dt = DoubleTap3D.Shown;
        // 장소 열쇠 — 창의 자료가 바뀔 때만 다시 (R0926Regulars.Of 는 새 것을 만든다)
        object src = dt != null ? (dt.InfoSource ?? (object)dt.GetName()) : null;
        if (dt != lastDt || !ReferenceEquals(src, lastSource))
        {
            lastDt = dt;
            lastSource = src;
            var p = dt != null ? R0926Regulars.Of(dt) : null;
            string k = p != null ? p.key : null;
            if (k != key)
            {
                key = k;
                if (key != null) R0926RegularCounts.Want(key, freshOnOpen);
                badge.gameObject.SetActive(false);   // 다른 장소 — 톡 없이 새로
            }
        }

        int n = key != null ? R0926RegularCounts.Get(key) : -1;
        bool on = n > 0 && dt != null && target.isActiveAndEnabled && !string.IsNullOrEmpty(target.text);
        float fs = target.fontSize;
        if (on)
        {
            bool fresh = !badge.gameObject.activeSelf;
            if (fresh) badge.gameObject.SetActive(true);
            badge.SetHeight(Mathf.Max(8f, fs * heightK));
            badge.Set(n, !fresh && badge.Count > 0 && n != badge.Count);
        }
        else if (badge.gameObject.activeSelf) badge.gameObject.SetActive(false);

        slot = on ? fs * gapK + badge.Size.x : 0f;
        FitName();
        if (on) PlaceBadge(fs);
    }

    private void Awake()
    {
        if (target == null) target = GetComponent<Text>();
    }

    // 이름이 꺼졌다 (창이 닫힘 · 이름 없는 대상) — 배지도 끄고 이름 칸을 원래대로
    private void OnDisable()
    {
        if (badge != null && badge.gameObject.activeSelf) badge.gameObject.SetActive(false);
        key = null; lastDt = null; lastSource = null;
        slot = 0f;
        FitName();
    }

    // 이름 칸 — 배지 폭만큼 좁히고 절반만큼 왼쪽으로. 다른 것이 칸을 바꿨으면 그 값을 새 기준으로
    private void FitName()
    {
        if (target == null) return;
        var t = target.rectTransform;
        Vector2 pos = t.anchoredPosition, size = t.sizeDelta;
        if (!applied || pos != wrotePos || size != wroteSize) { basePos = pos; baseSize = size; applied = true; }
        var np = new Vector2(basePos.x - slot / 2f, basePos.y);
        var ns = new Vector2(Mathf.Max(10f, baseSize.x - slot), baseSize.y);
        if (np != pos) t.anchoredPosition = np;
        if (ns != size) t.sizeDelta = ns;
        wrotePos = np;
        wroteSize = ns;
    }

    // 배지 자리 — 그려진 글자의 마지막 줄 끝 바로 오른쪽 · 그 줄 가운데 높이 (아직 안 그려졌으면 글 폭으로 어림)
    private void PlaceBadge(float fs)
    {
        var t = target.rectTransform;
        var r = t.rect;
        var gen = target.cachedTextGenerator;
        float ppu = Mathf.Max(0.01f, target.pixelsPerUnit);
        float right, cy;
        int n = gen.characterCountVisible;
        if (n > 0 && gen.lineCount > 0)
        {
            var lines = gen.lines;
            var chars = gen.characters;
            int last = gen.lineCount - 1;
            int start = lines[last].startCharIdx, end = Mathf.Min(n, chars.Count);
            right = float.NegativeInfinity;
            for (int i = start; i < end; i++) right = Mathf.Max(right, (chars[i].cursorPos.x + chars[i].charWidth) / ppu);
            if (float.IsNegativeInfinity(right)) right = r.center.x;
            cy = (lines[last].topY - lines[last].height / 2f) / ppu - fs * inkDropK;
        }
        else
        {
            float w = Mathf.Min(target.preferredWidth, r.width);
            right = r.center.x + w / 2f;
            cy = r.center.y;
        }
        var brt = (RectTransform)badge.transform;
        brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
        brt.pivot = new Vector2(0.5f, 0.5f);
        var local = new Vector3(right + fs * gapK + badge.Size.x / 2f, cy, 0f);
        brt.position = t.TransformPoint(local);
    }
}
