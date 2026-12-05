using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 설정 › 앱 정보 › 개인정보처리방침 — 설정 쪽을 덮고 바로 보인다 (2026-10-23 대표님: 홈페이지로 보내지 말고 바로 보이게).
/// 글은 Text/privacy_ko.txt · privacy_en.txt (일본어·중국어·스페인어는 영어). 줄 머리: '## ' 제목 · '### ' 작은 제목 · '- ' 점 목록 ·
/// '  - ' 안쪽 목록 · '> ' 흐린 줄 · 빈 줄은 띄움. 오른쪽에서 밀려 들어오고, ‹ · 안드로이드 뒤로가기 · 설정 탭으로 닫는다.
/// 오픈소스 라이센스 장(LicensePage0926)도 이 부품 — 글만 Text/licenses_*.txt (11-02).
/// 들어오는 동안 밑의 설정 목록(under)은 왼쪽으로 같이 밀려 나가며 사라진다 — 물방울 · 네온 모드에선 이 장의 바탕을 그리지 않아
/// (창 바탕이 대신 · R0926WindowFill) 설정 줄이 겹쳐 비쳤다 (11-30 대표님 「기존 것들이 함께 슬라이드 이동하면서 안보이고 해당 관련 내용만 보이도록」).
/// 장 위에서 오른쪽으로 밀면 뒤로 — 장이 손가락을 따라 나가고 설정 목록이 장 왼쪽 끝에 붙어 돌아온다(놓으면 닫히거나 제자리). 왼쪽으로 밀면 이웃 탭 '추가'로
/// (12-03 대표님 「'설정'탭에서 상세페이지 들어갔을 때도 … 우측에서 좌측으로 스와이프하는 경우에는 '추가'탭으로 이동」 — R0926TabPager 몫. 11-30 엔 아무것도 안 했다)
/// (11-30 대표님 「오픈소스 라이센스 등의 상세정보 발생하고 나서도 좌측으로 스와이프하면 뒤로가기가 발생하도록 … 이럴 때는 우측으로 스와이프해도 다음 탭으로 넘어가지 않도록」 —
/// 목록 '목록|지도|설정'(R0926SheetModes)은 이 장 위의 손가락을 받지 않는다). 같은 꼴의 다른 창 안 장은 R0926SubPages (보물찾기 주최수칙 · 숨기기).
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
    [Header("밀어서 뒤로")]
    [Tooltip("이만큼(장 폭 비율) 오른쪽으로 밀고 놓으면 닫힌다")]
    [SerializeField] private float backAt = 0.3f;
    [Tooltip("이보다 빠르게 오른쪽으로 튕기면 짧게 밀어도 닫힌다 (캔버스 단위/초)")]
    [SerializeField] private float backFlick = 1000f;

    private const float SlideTime = 0.22f;
    private const float DecidePx = 14f;   // 다른 끌기들(R0926SheetModes · R0926TabPager)과 같은 순간에 방향을 정한다
    private RectTransform rt;
    private string builtLang;
    private float slide = 1f;   // 0 = 오른쪽 밖 · 1 = 제자리
    private bool closing;
    private CanvasGroup underGroup;
    private float underX;
    private bool underKnown;

    private enum Phase { Idle, Pending, Ignored, Dragging }
    private Phase phase;
    private Pointer tracked;
    private Vector2 startPos, lastPos;
    private float lastTime, velocity;
    private R0926SwipeDismiss sheet;
    private Canvas rootCanvas;

    private static readonly List<R0926PrivacyPage> shown = new List<R0926PrivacyPage>();
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => shown.Clear();

    /// <summary>설정 위에 장이 떠 있다 (닫히는 중은 빼고) — 그동안 목록 시트의 오른쪽 밀기는 이 장의 뒤로, 왼쪽 밀기만 '추가'로 (R0926TabPager)</summary>
    public static bool Showing
    {
        get
        {
            foreach (var p in shown) if (p != null && p.isActiveAndEnabled && !p.closing) return true;
            return false;
        }
    }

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

    private void OnEnable()
    {
        if (!shown.Contains(this)) shown.Add(this);
    }

    private void Update()
    {
        Swipe();
        if (phase == Phase.Dragging) return;   // 손가락이 장을 잡고 있다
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
        shown.Remove(this);
        if (phase == Phase.Dragging) EndDrag();   // 끄는 도중 시트가 닫혔다
        phase = Phase.Idle;
        slide = closing ? 0f : 1f;
        Place();
    }

    // ── 밀어서 뒤로 ──
    // 오른쪽으로 밀면 장이 손가락을 따라 나가고, 놓으면 그만큼 마저 닫히거나 제자리로 (Update 가 이어서 움직인다).
    // 왼쪽 · 위아래(글 넘기기)는 손가락을 놓는다 — 왼쪽 밀기는 하단 탭 넘기기(R0926TabPager)가 '추가'로 넘긴다 (12-03)
    private void Swipe()
    {
        if (phase == Phase.Idle)
        {
            if (closing || slide < 1f) return;   // 들어오는 중 · 나가는 중엔 잡지 않는다
            tracked = null;
            foreach (var d in InputSystem.devices)
                if (d is Pointer p && d.enabled && p.press.wasPressedThisFrame) { tracked = p; break; }
            if (tracked != null) Begin(tracked.position.ReadValue());
            return;
        }
        if (tracked == null || !tracked.added || !tracked.press.isPressed)
        {
            if (phase == Phase.Dragging) Release();
            phase = Phase.Idle;
            return;
        }
        Vector2 now = tracked.position.ReadValue();
        if (phase == Phase.Pending)
        {
            Vector2 d = now - startPos;
            if (d.magnitude < DecidePx) return;
            if (d.x <= 0f || d.x < Mathf.Abs(d.y) * 1.3f) { phase = Phase.Ignored; return; }
            phase = Phase.Dragging;
            startPos = lastPos = now;   // 여기서부터 따라간다 (판단 거리만큼 튀지 않게)
            lastTime = Time.unscaledTime;
            velocity = 0f;
            if (scroll != null) { scroll.StopMovement(); scroll.enabled = false; }   // 옆으로 미는 동안 글이 위아래로 흔들리지 않게
            if (sheet == null) sheet = GetComponentInParent<R0926SwipeDismiss>(true);
            if (sheet != null) sheet.HoldClicks();   // 손을 뗄 때 밑의 ‹ · 줄이 눌리지 않게
        }
        if (phase != Phase.Dragging) return;
        if (rt == null) rt = (RectTransform)transform;
        if (rootCanvas == null) { var c = GetComponentInParent<Canvas>(true); rootCanvas = c != null ? c.rootCanvas : null; }
        float scale = rootCanvas != null ? rootCanvas.scaleFactor : 1f;
        float w = Mathf.Max(1f, rt.rect.width);
        float x = Mathf.Clamp((now.x - startPos.x) / scale, 0f, w);
        float dt = Time.unscaledTime - lastTime;
        if (dt > 0.0001f) velocity = Mathf.Lerp(velocity, (now.x - lastPos.x) / scale / dt, 0.5f);
        lastPos = now;
        lastTime = Time.unscaledTime;
        slide = 1f - Mathf.Pow(x / w, 1f / 3f);   // Place 의 부드럽게를 거꾸로 — 장 왼쪽 끝이 손가락이 간 만큼
        Place();
    }

    private void Begin(Vector2 at)
    {
        phase = Phase.Ignored;
        var es = EventSystem.current;
        if (es == null) return;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(transform)) return;   // 장 위가 아니거나 다른 창에 가려짐
        startPos = at;
        phase = Phase.Pending;
    }

    private void Release()
    {
        EndDrag();
        float gone = 1f - Eased();   // 0 = 제자리 · 1 = 다 나감
        if (velocity > -backFlick && (gone > backAt || velocity > backFlick)) closing = true;
    }

    private void EndDrag()
    {
        if (scroll != null) scroll.enabled = true;
        if (sheet != null) sheet.ReleaseClicks();
    }

    private float Eased() => 1f - Mathf.Pow(1f - slide, 3f);

    private void Place()
    {
        if (rt == null) rt = (RectTransform)transform;
        float e = Eased();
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
