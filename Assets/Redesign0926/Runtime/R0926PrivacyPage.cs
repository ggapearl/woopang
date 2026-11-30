using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 › 앱 정보 › 개인정보처리방침 — 설정 쪽을 덮고 바로 보인다 (2026-10-23 대표님: 홈페이지로 보내지 말고 바로 보이게).
/// 글은 Text/privacy_ko.txt · privacy_en.txt (일본어·중국어·스페인어는 영어). 줄 머리: '## ' 제목 · '### ' 작은 제목 · '- ' 점 목록 ·
/// '  - ' 안쪽 목록 · '> ' 흐린 줄 · 빈 줄은 띄움. 오른쪽에서 밀려 들어오고, ‹ · 안드로이드 뒤로가기 · 설정 탭으로 닫는다.
/// 오픈소스 라이센스 장(LicensePage0926)도 이 부품 — 글만 Text/licenses_*.txt (11-02).
/// 들어오는 동안 밑의 설정 목록(under)은 왼쪽으로 같이 밀려 나가며 사라진다 — 물방울 · 네온 모드에선 이 장의 바탕을 그리지 않아
/// (창 바탕이 대신 · R0926WindowFill) 설정 줄이 겹쳐 비쳤다 (11-30 대표님 「기존 것들이 함께 슬라이드 이동하면서 안보이고 해당 관련 내용만 보이도록」).
/// </summary>
public class R0926PrivacyPage : MonoBehaviour
{
    [SerializeField] private TextAsset korean;
    [SerializeField] private TextAsset english;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform content;
    [SerializeField] private Text headTemplate;
    [SerializeField] private Text subTemplate;
    [SerializeField] private Text bodyTemplate;
    [SerializeField] private Text noteTemplate;
    [Tooltip("이 장이 들어오면 왼쪽으로 밀려 나가며 사라지는 밑의 목록 (설정 탭의 Viewport)")]
    [SerializeField] private RectTransform under;

    private const float SlideTime = 0.22f;
    private RectTransform rt;
    private string builtLang;
    private float slide = 1f;   // 0 = 오른쪽 밖 · 1 = 제자리
    private bool closing;
    private CanvasGroup underGroup;
    private float underX;
    private bool underKnown;

    public void Open()
    {
        Build();
        closing = false;
        if (!gameObject.activeSelf)
        {
            slide = 0f;
            gameObject.SetActive(true);
        }
        scroll.StopMovement();
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0f);   // 맨 위부터
        Place();
    }

    public void Close()
    {
        if (!gameObject.activeSelf) return;   // 이미 닫힘 — 다른 장이 열려 있으면 그 장이 밑의 목록을 맡는다
        if (!gameObject.activeInHierarchy)
        {
            // 설정 쪽이 꺼진 채(목록 · 지도 탭에서 설정 탭을 누름) 닫힌다 — OnDisable 이 안 불리니 밑의 목록을 여기서 제자리로
            closing = false;
            slide = 0f;
            Place();
            gameObject.SetActive(false);
            return;
        }
        closing = true;
    }

    private void Update()
    {
        float target = closing ? 0f : 1f;
        if (slide != target)
        {
            slide = Mathf.MoveTowards(slide, target, Time.unscaledDeltaTime / SlideTime);
            Place();
        }
        if (closing && slide <= 0f)
        {
            gameObject.SetActive(false);   // closing 인 채로 끈다 — OnDisable 이 밑의 목록을 제자리로 둔다
            closing = false;
        }
    }

    // 나가는 중에 설정 쪽이 꺼지면 다시 켜질 때 마저 닫힌다
    private void OnDisable()
    {
        slide = closing ? 0f : 1f;
        Place();
    }

    private void Place()
    {
        if (rt == null) rt = (RectTransform)transform;
        float e = 1f - Mathf.Pow(1f - slide, 3f);
        float w = rt.rect.width;
        rt.anchoredPosition = new Vector2((1f - e) * w, rt.anchoredPosition.y);
        if (under == null) return;
        // 밑의 목록 — 이 장 왼쪽 끝에 붙어 같이 밀려 나가고, 들어올수록 옅어진다 (다 들어오면 안 보이고 안 눌린다)
        if (!underKnown) { underX = under.anchoredPosition.x; underKnown = true; }
        under.anchoredPosition = new Vector2(underX - e * w, under.anchoredPosition.y);
        if (underGroup == null && !under.TryGetComponent(out underGroup)) underGroup = under.gameObject.AddComponent<CanvasGroup>();
        underGroup.alpha = 1f - e;
        underGroup.blocksRaycasts = e < 0.5f;
    }

    private void Build()
    {
        string lang = R0926LocalizedText.Lang() == "ko" ? "ko" : "en";
        var src = lang == "ko" ? korean : english;
        if (builtLang == lang || src == null) return;
        builtLang = lang;

        for (int i = content.childCount - 1; i >= 0; i--)
        {
            var c = content.GetChild(i);
            if (c != headTemplate.transform && c != subTemplate.transform && c != bodyTemplate.transform && c != noteTemplate.transform)
                Destroy(c.gameObject);
        }

        bool first = true;
        foreach (var raw in src.text.Replace("\r", "").Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.Length == 0) Gap(14f);
            else if (line.StartsWith("## "))
            {
                if (!first) Gap(30f);
                Add(headTemplate, content, line.Substring(3));
            }
            else if (line.StartsWith("### ")) { Gap(8f); Add(subTemplate, content, line.Substring(4)); }
            else if (line.StartsWith("  - ")) Item(line.Substring(4), "–", 44);
            else if (line.StartsWith("- ")) Item(line.Substring(2), "·", 0);
            else if (line.StartsWith("> ")) Add(noteTemplate, content, line.Substring(2));
            else Add(bodyTemplate, content, line);
            first = false;
        }
    }

    private static Text Add(Text template, Transform parent, string text)
    {
        var t = Instantiate(template, parent);
        t.name = template.name.Replace("Tpl", "");
        t.text = text;
        t.gameObject.SetActive(true);
        return t;
    }

    private void Gap(float h)
    {
        var g = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
        g.layer = content.gameObject.layer;
        g.transform.SetParent(content, false);
        var le = g.GetComponent<LayoutElement>();
        le.minHeight = h; le.preferredHeight = h;
    }

    // 점 목록 한 줄 — 둘째 줄부터도 글 머리에 맞춰 들어간다
    private void Item(string text, string mark, int indent)
    {
        var row = new GameObject("Item", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        row.layer = content.gameObject.layer;
        row.transform.SetParent(content, false);
        var h = row.GetComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(indent, 0, 0, 0);
        h.spacing = 6f;
        h.childAlignment = TextAnchor.UpperLeft;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = false; h.childForceExpandHeight = false;
        var dot = Add(bodyTemplate, row.transform, mark);
        var dle = dot.gameObject.AddComponent<LayoutElement>();
        dle.minWidth = 34f; dle.preferredWidth = 34f;
        Add(bodyTemplate, row.transform, text).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
    }
}
