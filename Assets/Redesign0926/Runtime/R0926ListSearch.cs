using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 목록 쪽 맨 위 검색창 — 12-10 효딩쓰 전달 「목록 탭 맨 위에 검색창을 만들고 초성 검색(예: ㅎㄷㅇㄱ → 홍대입구)이 되게 해 주세요」.
/// 글자를 넣는 대로 지금 목록(거리 막대 · 칩으로 고른 것) 가운데 이름이 맞는 줄만 남긴다 (PlaceListManager 가 정렬 전에 Match 로 거른다).
/// 맞추기: 띄어쓰기 · 대소문자 무시 · 이름 어디든(가운데도) · 초성(ㄱ~ㅎ)은 그 글자의 첫소리와 맞춘다 — 「ㅎㄷㅇㄱ」 「홍ㄷ」 「홍대」 모두 홍대입구.
/// 단골가게 보기 동안은 숨기고 검색어를 비운다 (그 자리에 「돌아가기」 줄이 온다).
/// </summary>
public class R0926ListSearch : MonoBehaviour
{
    [SerializeField] private InputField input;
    [SerializeField] private Button clear;
    [SerializeField] private CanvasGroup group;

    private static string query = "";       // 맞출 꼴 (띄어쓰기 뺌 · 소문자)
    private PlaceListManager places;
    private bool hidden;

    /// <summary>검색어가 있나</summary>
    public static bool Active => query.Length > 0;
    /// <summary>사람이 넣은 그대로 (안내 글에 쓴다)</summary>
    public static string Typed { get; private set; } = "";

    // 에디터에서 도메인 리로드 없이 플레이를 다시 시작해도 빈 검색어로
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatic() { query = ""; Typed = ""; }

    private void Awake()
    {
        if (input != null) input.onValueChanged.AddListener(OnChanged);
        if (clear != null) clear.onClick.AddListener(Clear);
        ShowClear();
    }

    private void OnDestroy()
    {
        if (input != null) input.onValueChanged.RemoveListener(OnChanged);
        if (clear != null) clear.onClick.RemoveListener(Clear);
    }

    private void Update()
    {
        bool hide = R0926Regulars.ViewItems != null;   // 단골가게 보기 — 그 자리는 「돌아가기」 줄
        if (hide == hidden) return;
        hidden = hide;
        if (group != null) { group.alpha = hide ? 0f : 1f; group.blocksRaycasts = !hide; group.interactable = !hide; }
        if (hide && input != null && input.text.Length > 0) input.text = "";
    }

    public void Clear()
    {
        if (input == null) return;
        input.text = "";
        input.DeactivateInputField();
    }

    private void OnChanged(string s)
    {
        Typed = (s ?? "").Trim();
        string q = Fold(s);
        ShowClear();
        if (q == query) return;
        query = q;
        if (places == null) places = FindAnyObjectByType<PlaceListManager>(FindObjectsInactive.Include);
        if (places != null && places.isActiveAndEnabled) places.UpdateUI();
    }

    private void ShowClear()
    {
        if (clear != null) clear.gameObject.SetActive(input != null && !string.IsNullOrEmpty(input.text));
    }

    /// <summary>이 이름이 지금 검색어에 맞나 (검색어가 없으면 늘 맞다)</summary>
    public static bool Match(string name) => query.Length == 0 || Matches(name, query);

    /// <summary>name 에 q(Fold 한 꼴)가 들어 있나 — q 의 초성 글자는 name 글자의 첫소리와, 나머지는 같은 글자와</summary>
    public static bool Matches(string name, string q)
    {
        if (string.IsNullOrEmpty(q)) return true;
        string n = Fold(name);
        for (int start = 0; start + q.Length <= n.Length; start++)
        {
            int k = 0;
            while (k < q.Length && Same(n[start + k], q[k])) k++;
            if (k == q.Length) return true;
        }
        return false;
    }

    // 띄어쓰기 · 줄바꿈 · @ 를 빼고 소문자로 (영문 · 숫자는 대소문자 없이)
    public static string Fold(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var b = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (char.IsWhiteSpace(c) || c == '@') continue;
            b.Append(char.ToLowerInvariant(c));
        }
        return b.ToString();
    }

    // 한글 호환 자모의 초성 19자 (첫소리 순서 그대로)
    private const string Initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";

    private static bool Same(char n, char q)
    {
        if (n == q) return true;
        int qi = Initials.IndexOf(q);
        if (qi < 0) return false;
        if (n >= '가' && n <= '힣') return (n - '가') / 588 == qi;   // 21 × 28 = 588 글자마다 첫소리가 바뀐다
        return false;
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 검색칸에 글자를 넣은 것처럼</summary>
    public void EditorType(string s) { if (input != null) input.text = s; }
    public bool EditorClearShown => clear != null && clear.gameObject.activeSelf;
    public bool EditorHidden => hidden;
#endif
}
