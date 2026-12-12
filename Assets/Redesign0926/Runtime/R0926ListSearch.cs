using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 목록 쪽 맨 위 검색창 — 12-10 효딩쓰 전달 「목록 탭 맨 위에 검색창을 만들고 초성 검색(예: ㅎㄷㅇㄱ → 홍대입구)이 되게 해 주세요」.
/// 글자를 넣는 대로 지금 목록(거리 막대 · 칩으로 고른 것) 가운데 이름이 맞는 줄만 남긴다 (PlaceListManager 가 정렬 전에 Match 로 거른다).
/// 맞추기: 띄어쓰기 · 대소문자 무시 · 이름 어디든(가운데도) · 초성(ㄱ~ㅎ)은 그 글자의 첫소리와 맞춘다 — 「ㅎㄷㅇㄱ」 「홍ㄷ」 「홍대」 모두 홍대입구.
/// 단골가게 보기 동안은 숨기고 검색어를 비운다 (그 자리에 「돌아가기」 줄이 온다).
///
/// 오른쪽 끝 마이크 — 말로 찾기 (12-11 대표님 「검색창 우측에 버튼 하나 만들어서 목소리가 바로 반영되어서 나오도록 하고
/// 해당 관련해서 내용이 적절히 인식해서 나올 수 있도록 … 디바이스 자체의 받아쓰기」). 휴대폰 받아쓰기(R0926Voice)로:
///  · 말하는 동안 알아들은 글이 칸에 바로 들어가 목록이 따라 걸러진다 (「찾아줘」 같은 시키는 말은 뺀다).
///  · 지금 목록의 이름들을 받아쓰기에 힌트로 주고, 말이 끝나면 목록 이름에 맞춰 고른다(Refine) —
///    시키는 말 · 조사 빼기 → 이름 안에 든 말 / 말 안에 든 이름 → 자모로 비슷한 이름(한두 소리 틀렸을 때).
///  · 다시 누르면 바로 끝내고, 칸을 눌러 글을 치기 시작하면 그만둔다. 마이크가 듣는 동안은 분홍 원이 소리 크기에 맞춰 커진다.
///
/// 글 치기 — 칸을 누르면 키보드 위 입력줄(UploadInputMirror · 장소 추가 · 프로필 편집과 같은 큰 줄)이 뜨고, 친 글이 이 칸으로 바로 옮겨져 목록이 따라 걸러진다
/// (12-11 대표님 「리스트에서 검색하는 거 textinputfield 가 옛날걸로 적용되서 아주 작거든? … 지금 텍스트 다른 데에서 입력하는 사이즈로」 — 예전엔 칸 안에서 바로 쳐 글이 작았다).
/// </summary>
public class R0926ListSearch : MonoBehaviour
{
    [SerializeField] private InputField input;
    [SerializeField] private Button clear;
    [SerializeField] private CanvasGroup group;
    [SerializeField] private Button mic;
    [SerializeField] private Image micGlyph;
    [SerializeField] private Image micRing;
    [Tooltip("키보드 위 입력줄 — 이 칸을 누르면 뜬다 (목록 창 ListPanel 의 UploadInputMirror)")]
    [SerializeField] private UploadInputMirror mirror;

    private const string ListeningHint = "듣고 있어요";   // 12-13 대표님 「마이크 버튼 누르면 '듣고 있어요' 만 나오도록」
    private bool voice;                    // 말로 찾기 중 (마이크를 눌렀고 아직 결과 전)
    private string placeholderText;
    private Color glyphIdle;
    private float ringScale = 1f;
    private List<string> candidates = new List<string>();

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
        if (mic != null)
        {
            mic.onClick.AddListener(ToggleVoice);
            if (!R0926Voice.Supported) mic.gameObject.SetActive(false);
        }
        if (micGlyph != null) glyphIdle = micGlyph.color;
        if (input != null && input.placeholder is Text ph) placeholderText = ph.text;
        ShowClear();
        PaintVoice();
    }

    private void OnDisable()
    {
        if (voice) R0926Voice.Cancel();
    }

    private void OnDestroy()
    {
        if (input != null) input.onValueChanged.RemoveListener(OnChanged);
        if (clear != null) clear.onClick.RemoveListener(Clear);
        if (mic != null) mic.onClick.RemoveListener(ToggleVoice);
    }

    private void Update()
    {
        if (voice)
        {
            if (!R0926Voice.IsFor(this)) { voice = false; PaintVoice(); }   // 다른 마이크(대화 · 댓글)가 듣기를 넘겨받음 — 이쪽은 원래대로
            else if (input != null && (input.isFocused || mirror != null && mirror.ActiveSource == input)) R0926Voice.Cancel();   // 칸을 눌러 치기 시작 — 말로 찾기는 그만
            else AnimateRing();
        }
        bool hide = R0926Regulars.ViewItems != null;   // 단골가게 보기 — 그 자리는 「돌아가기」 줄
        if (hide == hidden) return;
        hidden = hide;
        if (hide && voice) R0926Voice.Cancel();
        if (group != null) { group.alpha = hide ? 0f : 1f; group.blocksRaycasts = !hide; group.interactable = !hide; }
        if (hide && input != null && input.text.Length > 0) input.text = "";
    }

    public void Clear()
    {
        if (input == null) return;
        if (voice) R0926Voice.Cancel();
        input.text = "";
        input.DeactivateInputField();
    }

    // ============================================================
    // 말로 찾기
    // ============================================================

    private void ToggleVoice()
    {
        if (voice)
        {
            if (R0926Voice.Listening) R0926Voice.Finish();   // 다 말했어요 — 알아들은 것으로
            else R0926Voice.Cancel();                       // 허락 창 · 준비 중 — 그만
            return;
        }
        if (hidden || input == null) return;
        if (places == null) places = FindAnyObjectByType<PlaceListManager>(FindObjectsInactive.Include);
        candidates = places != null ? places.CandidateNames(200) : new List<string>();
        input.DeactivateInputField();
        voice = true;
        PaintVoice();
        R0926Voice.Begin(this, candidates, VoiceStarted, VoicePartial, VoiceFinal, VoiceFailed);
    }

    private void VoiceStarted()
    {
        if (input == null) return;
        SetPlaceholder(ListeningHint);
        input.text = "";
    }

    private void VoicePartial(string text)
    {
        if (input != null) input.text = StripCommands(Punct(text));
    }

    private void VoiceFinal(string[] alts)
    {
        voice = false;
        PaintVoice();
        string pick = Refine(alts, candidates);
        if (input != null) input.text = pick;
        if (pick.Length == 0) R0926ShopApi.Toast("잘 듣지 못했어요 — 마이크를 누르고 장소 이름을 말해 주세요");
    }

    private void VoiceFailed(string why)
    {
        voice = false;
        PaintVoice();
        switch (why)
        {
            case "cancel": break;
            case "nospeech": R0926ShopApi.Toast("잘 듣지 못했어요 — 마이크를 누르고 장소 이름을 말해 주세요"); break;
            case "denied_mic": R0926ShopApi.Toast("마이크 권한이 꺼져 있어요 — 설정에서 woopang 의 마이크를 켜 주세요"); break;
            case "denied_speech": R0926ShopApi.Toast("음성 인식 권한이 꺼져 있어요 — 설정 › woopang › 음성 인식을 켜 주세요"); break;
            case "network": R0926ShopApi.Toast("인터넷 연결이 약해 알아듣지 못했어요"); break;
            case "busy": R0926ShopApi.Toast("잠시 뒤 다시 눌러 주세요"); break;
            default: R0926ShopApi.Toast("이 휴대폰에서는 말로 찾기를 쓸 수 없어요"); break;
        }
    }

    private void SetPlaceholder(string s)
    {
        if (input != null && input.placeholder is Text ph && s != null) ph.text = s;
    }

    // 듣는 중이면 분홍 원 · 흰 마이크, 아니면 흐린 마이크
    private void PaintVoice()
    {
        if (!voice) SetPlaceholder(placeholderText);
        if (micGlyph != null) micGlyph.color = voice ? Color.white : glyphIdle;
        if (micRing != null)
        {
            var c = micRing.color; c.a = voice ? 0.55f : 0f; micRing.color = c;
            ringScale = 1f;
            micRing.rectTransform.localScale = Vector3.one;
        }
    }

    // 듣는 동안 소리 크기만큼 원이 커진다 (허락 창 · 준비 중엔 옅게)
    private void AnimateRing()
    {
        if (micRing == null) return;
        float target = R0926Voice.Listening ? 1f + 0.32f * R0926Voice.Level : 1f;
        ringScale = Mathf.Lerp(ringScale, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
        micRing.rectTransform.localScale = Vector3.one * ringScale;
        var c = micRing.color; c.a = R0926Voice.Listening ? 1f : 0.55f; micRing.color = c;
    }

    // ============================================================
    // 알아들은 말 → 검색어
    // ============================================================

    // 뒤에 붙는 시키는 말 (긴 것부터) · 앞에 붙는 말
    private static readonly string[] TailWords =
    {
        "찾아 주시겠어요", "찾아 주세요", "찾아주세요", "찾아 줄래", "찾아줄래", "찾아 봐 줘", "찾아봐줘", "찾아 줘", "찾아줘", "찾아 봐", "찾아봐", "찾기", "찾아",
        "검색해 주세요", "검색해주세요", "검색해 줘", "검색해줘", "검색해", "검색",
        "보여 주세요", "보여주세요", "보여 줘", "보여줘", "알려 주세요", "알려주세요", "알려 줘", "알려줘",
        "어디에 있어요", "어디에 있어", "어디 있어요", "어디 있어", "어디있어", "어딨어", "어디예요", "어디에요", "어디야", "어디",
        "가는 길", "가는길", "가고 싶어", "가 줘", "가줘", "가자", "좀",
    };
    private static readonly string[] HeadWords =
    {
        "제일 가까운", "가장 가까운", "근처에 있는", "주변에 있는", "가까운", "근처에", "주변에", "근처", "주변", "여기",
    };
    private static readonly string[] Particles = { "에서", "으로", "까지", "을", "를", "은", "는", "이", "가", "에", "로", "도" };

    /// <summary>받아쓰기 후보들 → 검색칸에 넣을 말. 목록 이름(names)에 맞는 것을 먼저 고른다</summary>
    public static string Refine(IList<string> alts, IList<string> names)
    {
        if (alts == null || alts.Count == 0) return "";
        if (names == null) names = new string[0];

        // 1. 이름 안에 든 말 — 시키는 말 뺀 것 · 조사까지 뺀 것 · 그대로 차례로
        foreach (var a in alts)
            foreach (var v in Variants(a))
            {
                string q = Fold(v);
                if (q.Length == 0) continue;
                foreach (var n in names) if (Matches(n, q)) return v;
            }

        // 2. 말 안에 든 이름 (「홍대 스타벅스」 → 스타벅스) — 가장 긴 이름
        string inside = null;
        foreach (var a in alts)
        {
            string q = Fold(StripCommands(Punct(a)));
            foreach (var n in names)
            {
                string f = Fold(n);
                if (f.Length >= 2 && q.Contains(f) && (inside == null || f.Length > Fold(inside).Length)) inside = n;
            }
        }
        if (inside != null) return inside;

        // 3. 자모로 비슷한 이름 (받아쓰기가 한두 소리 틀렸을 때) — 앞쪽(가까운) 이름이 같은 점수면 먼저
        string best = null;
        double bestScore = 0;
        foreach (var a in alts)
        {
            string q = Jamo(Fold(StripParticle(StripCommands(Punct(a)))));
            if (q.Length < 4) continue;
            foreach (var n in names)
            {
                double sc = Similar(q, Jamo(Fold(n)));
                if (sc > bestScore + 1e-9) { bestScore = sc; best = n; }
            }
        }
        if (best != null && bestScore >= 0.72) return best;

        // 4. 맞는 이름이 없으면 시키는 말만 뺀 것 (목록에 「없음」이 보인다)
        return StripCommands(Punct(alts[0]));
    }

    // 시키는 말 뺀 것 → 조사까지 뺀 것 → 그대로 (빈 것 · 같은 것은 한 번)
    private static List<string> Variants(string a)
    {
        var list = new List<string>(3);
        string raw = Punct(a);
        string bare = StripCommands(raw);
        string noParticle = StripParticle(bare);
        foreach (var v in new[] { bare, noParticle, raw })
            if (v.Length > 0 && !list.Contains(v)) list.Add(v);
        return list;
    }

    // 문장부호를 빼고 띄어쓰기를 하나로
    public static string Punct(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var b = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (".,?!~…·\"'“”‘’。、？！¿¡:;".IndexOf(c) >= 0) { b.Append(' '); continue; }
            b.Append(c);
        }
        var parts = b.ToString().Split(new[] { ' ', '\t', '\n' }, System.StringSplitOptions.RemoveEmptyEntries);
        return string.Join(" ", parts);
    }

    /// <summary>앞뒤의 시키는 말(「찾아줘」 「근처에」 …)을 뺀다 — 다 빠지면 원래 말</summary>
    public static string StripCommands(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        string cur = s.Trim();
        for (int round = 0; round < 4; round++)
        {
            string before = cur;
            foreach (var w in TailWords)
                if (cur.Length > w.Length && cur.EndsWith(w, System.StringComparison.Ordinal)) { cur = cur.Substring(0, cur.Length - w.Length).Trim(); break; }
            foreach (var w in HeadWords)
                if (cur.Length > w.Length && cur.StartsWith(w, System.StringComparison.Ordinal)) { cur = cur.Substring(w.Length).Trim(); break; }
            if (cur == before) break;
        }
        return cur.Length > 0 ? cur : s.Trim();
    }

    private static string StripParticle(string s)
    {
        foreach (var p in Particles)
            if (s.Length >= p.Length + 2 && s.EndsWith(p, System.StringComparison.Ordinal)) return s.Substring(0, s.Length - p.Length).Trim();
        return s;
    }

    // 한글을 자모로 풀어 쓴다 (홍 → ㅎㅗㅇ) — 비슷한 이름 찾기용
    private const string Jung = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
    private const string Jong = " ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
    public static string Jamo(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var b = new StringBuilder(s.Length * 3);
        foreach (char c in s)
        {
            if (c >= '가' && c <= '힣')
            {
                int i = c - '가';
                b.Append(Initials[i / 588]).Append(Jung[i % 588 / 28]);
                if (i % 28 != 0) b.Append(Jong[i % 28]);
            }
            else b.Append(c);
        }
        return b.ToString();
    }

    // q 가 n 의 어느 부분과 얼마나 같은가 (0~1) — 고치는 횟수가 가장 적은 부분 (q 길이로 나눔).
    // n 이 충분히 길면 거꾸로(n 이 q 안에)도 본다 — 「스타벅스 홍대점이요」 처럼 말이 이름보다 길 때
    public static double Similar(string q, string n)
    {
        if (q.Length == 0 || n.Length == 0) return 0;
        double s = 1.0 - (double)SubDistance(q, n) / q.Length;
        if (n.Length >= 6 && n.Length < q.Length) s = System.Math.Max(s, 0.95 * (1.0 - (double)SubDistance(n, q) / n.Length));
        return s;
    }

    private static int SubDistance(string q, string n)
    {
        int m = q.Length;
        var col = new int[m + 1];
        var next = new int[m + 1];
        for (int i = 0; i <= m; i++) col[i] = i;
        int best = col[m];
        foreach (char c in n)
        {
            next[0] = 0;
            for (int i = 1; i <= m; i++)
                next[i] = System.Math.Min(System.Math.Min(col[i - 1] + (q[i - 1] == c ? 0 : 1), col[i] + 1), next[i - 1] + 1);
            if (next[m] < best) best = next[m];
            var t = col; col = next; next = t;
        }
        return best;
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
    public bool EditorVoice => voice;
    public bool EditorMicShown => mic != null && mic.gameObject.activeInHierarchy;
    public string EditorText => input != null ? input.text : "";
    public string EditorPlaceholder => input != null && input.placeholder is Text ph ? ph.text : "";
    public void EditorMic() => ToggleVoice();
    public UploadInputMirror EditorMirror => mirror;
    public InputField EditorInput => input;
#endif
}
