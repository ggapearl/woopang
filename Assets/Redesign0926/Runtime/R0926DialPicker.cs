using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 편집 › 전화번호 칸 왼쪽 「+82 (KR)」을 누르면 여는 국가 번호 고르기 (11-30 대표님 「각 나라 번호(국가코드 ex. '+82 (KR)') 이 있고 그 다음에 번호가 위치하도록」).
/// 카드 안에서 오른쪽에서 밀려 들어오고, 카드의 칸들(under — 제목·X·칸 목록·안내·저장하기)은 왼쪽으로 같이 밀려 나가며 사라진다
/// (설정 › 개인정보처리방침과 같은 움직임 — 11-30 대표님 「기존 것들이 함께 슬라이드 이동하면서 안보이고 해당 관련 내용만 보이도록」).
/// 줄은 처음 열 때 한 번 만든다 — 자주 찾는 나라 → 가나다 (ㄱ ㄴ … 묶음). 위 첫소리 줄을 누르면 그 묶음으로.
/// ‹ · 안드로이드 뒤로가기 · 나라를 고르면 닫힌다. 열려 있는 동안엔 끌어내려 시트를 닫지 않는다(R0926SwipeDismiss).
/// </summary>
public class R0926DialPicker : MonoBehaviour
{
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform content;
    [Tooltip("나라 한 줄 — 꺼 둔 틀 (이름 Text 'Name' · 번호 Text 'Code')")]
    [SerializeField] private Button rowTemplate;
    [Tooltip("묶음 제목 한 줄 — 꺼 둔 틀")]
    [SerializeField] private Text headTemplate;
    [Tooltip("첫소리 줄 버튼 — 글은 버튼 아래 Text (ㄱ ㄴ ㄷ …)")]
    [SerializeField] private Button[] jumps;
    [Tooltip("이 장이 들어오면 왼쪽으로 밀려 나가며 사라지는 카드의 칸들")]
    [SerializeField] private RectTransform[] under;
    [SerializeField] private float rowHeight = 124f;
    [SerializeField] private float headHeight = 84f;
    [SerializeField] private float slideTime = 0.22f;
    [SerializeField] private Color nameColor = new Color(0.953f, 0.961f, 0.965f, 1f);
    [SerializeField] private Color codeColor = new Color(0.549f, 0.584f, 0.616f, 1f);
    [SerializeField] private Color pickedColor = new Color(0.914f, 0.325f, 0.514f, 1f);
    [SerializeField] private Color pickedFill = new Color(1f, 1f, 1f, 0.08f);

    private static R0926DialPicker live;
    /// <summary>열려 있다 — 끌어내려 닫기를 막는다</summary>
    public static bool Showing => live != null && live.isActiveAndEnabled && !live.closing;

    private class Row { public string iso; public Image fill; public Text name, code; }
    private readonly List<Row> rows = new List<Row>();
    private readonly Dictionary<char, RectTransform> heads = new Dictionary<char, RectTransform>();
    private bool built;
    private string picked;
    private Action<string> onPick;
    private float slide;          // 0 = 오른쪽 밖 · 1 = 제자리
    private bool closing;
    private RectTransform rt;
    private float[] shifted;      // under 를 옮긴 만큼 — 다른 쪽(저장 버튼 숨쉬기 등)이 옮긴 것 위에 더한다
    private CanvasGroup[] groups;

    /// <summary>열기 — iso 는 지금 고른 나라 · 고르면 pick(iso)</summary>
    public void Open(string iso, Action<string> pick)
    {
        picked = iso;
        onPick = pick;
        Build();
        Mark();
        closing = false;
        if (!gameObject.activeSelf)
        {
            slide = 0f;
            gameObject.SetActive(true);
        }
        Canvas.ForceUpdateCanvases();
        ScrollToPicked();
        Place();
    }

    /// <summary>밀려 나가며 닫기</summary>
    public void Close()
    {
        if (!gameObject.activeSelf) return;
        if (!gameObject.activeInHierarchy) { Hide(); return; }
        closing = true;
    }

    /// <summary>바로 닫기 — 시트를 다시 열 때</summary>
    public void Hide()
    {
        closing = false;
        slide = 0f;
        Place();
        if (gameObject.activeSelf) gameObject.SetActive(false);
    }

    private void OnEnable() => live = this;

    private void OnDisable()
    {
        if (live == this) live = null;
        slide = 0f;   // 시트째 꺼져도 밑의 칸들은 제자리로
        closing = false;
        Place();
    }

    private void Update()
    {
        float target = closing ? 0f : 1f;
        if (slide != target)
        {
            slide = Mathf.MoveTowards(slide, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, slideTime));
            Place();
        }
        if (closing && slide <= 0f) gameObject.SetActive(false);
    }

    private void Place()
    {
        if (rt == null) rt = (RectTransform)transform;
        float e = 1f - Mathf.Pow(1f - slide, 3f);
        float w = rt.rect.width;
        rt.anchoredPosition = new Vector2((1f - e) * w, rt.anchoredPosition.y);
        if (under == null || shifted == null && e <= 0f) return;   // 밑의 칸들을 아직 옮긴 적 없다
        if (shifted == null || shifted.Length != under.Length) { shifted = new float[under.Length]; groups = new CanvasGroup[under.Length]; }
        for (int i = 0; i < under.Length; i++)
        {
            var u = under[i];
            if (u == null) continue;
            float want = -e * w;
            u.anchoredPosition += new Vector2(want - shifted[i], 0f);
            shifted[i] = want;
            if (groups[i] == null && !u.TryGetComponent(out groups[i])) groups[i] = u.gameObject.AddComponent<CanvasGroup>();
            groups[i].alpha = 1f - e;
            groups[i].blocksRaycasts = e < 0.5f;
        }
    }

    private void Pick(string iso)
    {
        if (closing) return;
        picked = iso;
        Mark();
        onPick?.Invoke(iso);
        Close();
    }

    private void Jump(char initial)
    {
        if (!heads.TryGetValue(initial, out var h) || scroll == null) return;
        scroll.StopMovement();
        ScrollTo(h, 0f);
    }

    // 고른 나라가 보이게 — 자주 찾는 나라면 맨 위, 아니면 가나다 묶음에서 화면 가운데쯤
    private void ScrollToPicked()
    {
        if (scroll == null || content == null) return;
        scroll.StopMovement();
        if (Array.IndexOf(R0926DialCodes.Top, picked) >= 0) { content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f); return; }
        for (int i = rows.Count - 1; i >= 0; i--)
            if (rows[i].iso == picked) { ScrollTo((RectTransform)rows[i].fill.transform, 0.4f); return; }
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f);
    }

    private void ScrollTo(RectTransform item, float fromTop)
    {
        var view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        float top = -(item.anchoredPosition.y + item.rect.height * (1f - item.pivot.y));   // 목록 맨 위에서 이 줄 윗변까지
        float max = Mathf.Max(0f, content.rect.height - view.rect.height);
        float y = Mathf.Clamp(top - view.rect.height * fromTop, 0f, max);
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
    }

    private void Mark()
    {
        foreach (var r in rows)
        {
            bool on = r.iso == picked;
            if (r.fill != null) r.fill.color = on ? pickedFill : new Color(1f, 1f, 1f, 0f);
            if (r.name != null) { r.name.color = on ? pickedColor : nameColor; r.name.fontStyle = on ? FontStyle.Bold : FontStyle.Normal; }
            if (r.code != null) r.code.color = on ? pickedColor : codeColor;
        }
    }

    private void Build()
    {
        if (built || content == null || rowTemplate == null || headTemplate == null) return;
        built = true;
        rowTemplate.gameObject.SetActive(false);
        headTemplate.gameObject.SetActive(false);

        AddHead("자주 찾는 나라", '\0');
        foreach (var iso in R0926DialCodes.Top)
            if (R0926DialCodes.TryFind(iso, out var c)) AddRow(c);
        char last = '\0';
        foreach (var c in R0926DialCodes.All)
        {
            char k = R0926DialCodes.Initial(c.Name);
            if (k != last) { AddHead(k.ToString(), k); last = k; }
            AddRow(c);
        }

        if (jumps != null)
            foreach (var b in jumps)
            {
                if (b == null) continue;
                var t = b.GetComponentInChildren<Text>(true);
                char k = t != null && t.text.Length > 0 ? t.text[0] : '\0';
                b.onClick.RemoveAllListeners();
                b.onClick.AddListener(() => Jump(k));
                b.interactable = heads.ContainsKey(k);
            }
        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
    }

    private void AddHead(string text, char key)
    {
        var t = Instantiate(headTemplate, content);
        t.gameObject.name = "Head_" + text;
        t.text = text;
        t.gameObject.SetActive(true);
        var le = t.GetComponent<LayoutElement>();
        if (le != null) le.preferredHeight = headHeight;
        if (key != '\0') heads[key] = t.rectTransform;
    }

    private void AddRow(R0926DialCodes.Country c)
    {
        var b = Instantiate(rowTemplate, content);
        b.gameObject.name = "Row_" + c.Iso;
        b.gameObject.SetActive(true);
        var le = b.GetComponent<LayoutElement>();
        if (le != null) le.preferredHeight = rowHeight;
        var r = new Row { iso = c.Iso, fill = b.targetGraphic as Image };
        var n = b.transform.Find("Name");
        var k = b.transform.Find("Code");
        r.name = n != null ? n.GetComponent<Text>() : null;
        r.code = k != null ? k.GetComponent<Text>() : null;
        if (r.name != null) r.name.text = c.Name;
        if (r.code != null) r.code.text = "+" + c.Code;
        string iso = c.Iso;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => Pick(iso));
        rows.Add(r);
    }

#if UNITY_EDITOR
    public int EditorRowCount => rows.Count;
    public bool EditorHasHead(char k) => heads.ContainsKey(k);
    public void EditorPick(string iso) => Pick(iso);
    public void EditorJump(char k) => Jump(k);
    public float EditorScrollY => content != null ? content.anchoredPosition.y : 0f;
    public float EditorSlide => slide;
#endif
}
