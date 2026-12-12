using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 입력칸 마이크 — 말로 쓰기 (12-11 대표님 「다른 채팅창에서도 마이크 버튼 있어서 입력을 말로 할 수 있도록 해줘.
/// 누르고 그냥 입력되면 떼는 식으로 하면 돼. (지금 검색창에서 발생하는 것처럼)」). 대화방 · 댓글 입력칸 안, 이모지 단추 왼쪽.
/// 12-13 대표님 「'장소추가' 의 이름 입력하는 창에도 마이크버튼 달아주고, (3D모델 추가 포함)」 — 장소 · 3D 모델 이름 칸에도 (키보드 위 입력줄(mirror)이 떠 있으면 닫고 듣는다).
/// 「텍스트입력필드에 마이크 버튼 누르면 '듣고 있어요' 만 나오도록」 — 듣는 동안 안내 글은 「듣고 있어요」 한마디.
/// 목록 검색창 마이크(R0926ListSearch)와 같은 동작 — 휴대폰 받아쓰기(R0926Voice)로:
///  · 누르면 듣기 시작 (키보드 · 이모지 창은 내린다). 말하는 동안 알아들은 글이 칸에 바로 들어가고, 말이 멈추면 저절로 끝난다.
///  · 다시 누르면 바로 끝. 칸을 눌러 치기 시작하면 그만 (그때까지 들어간 글은 둔다).
///  · 이미 쓴 글이 있으면 그 뒤에 이어 붙인다. 보내기는 원래 보내기 단추로.
///  · 듣는 동안 마이크는 흰색 · 분홍 원이 소리 크기만큼 커진다. 칸이 꺼진 방(공지)에서는 흐리게 · 눌러도 안 듣는다.
/// </summary>
[RequireComponent(typeof(Button))]
public class R0926VoiceKey : MonoBehaviour
{
    [SerializeField] private InputField input;
    [Tooltip("이 칸의 키보드 처리기 — 누를 때 키보드가 떠 있으면 내린다")]
    [SerializeField] private MobileKeyboardHandler keyboard;
    [SerializeField] private Image glyph;
    [SerializeField] private Image ring;
    [Tooltip("이 칸을 키보드 위 입력줄로 치는 곳(장소 추가 등) — 누를 때 그 줄을 닫고, 다시 열면(치기 시작) 말로 쓰기는 그만")]
    [SerializeField] private UploadInputMirror mirror;
    [SerializeField] private string listeningHint = "듣고 있어요";

    private bool voice;              // 말로 쓰기 중 (눌렀고 아직 결과 전)
    private string prefix = "";      // 누르기 전에 쓰여 있던 글 (+ 띄어쓰기)
    private string savedHint;        // 듣는 동안 바꾼 안내 글의 원래 글 (방마다 다르다 — 공지 방 등) · null 이면 안 바꿈
    private Color glyphIdle;
    private float ringScale = 1f;
    private bool focusedAtStart;     // 누를 때 칸이 키보드를 쥐고 있었다 — 그 포커스는 「치기 시작」으로 보지 않는다

    private void Awake()
    {
        GetComponent<Button>().onClick.AddListener(Toggle);
        if (!R0926Voice.Supported) gameObject.SetActive(false);
        if (glyph != null) glyphIdle = glyph.color;
        Paint();
    }

    private void OnDisable()
    {
        if (voice && R0926Voice.IsFor(this)) R0926Voice.Cancel();
        if (voice) { voice = false; Paint(); }
    }

    private void Update()
    {
        if (voice)
        {
            bool focused = input != null && input.isFocused;
            if (!focused) focusedAtStart = false;
            if (!R0926Voice.IsFor(this)) { voice = false; Paint(); }       // 다른 마이크가 듣기를 넘겨받음
            else if (focused && !focusedAtStart || Typing()) R0926Voice.Cancel();   // 칸을 눌러 치기 시작 — 말로 쓰기는 그만
            else AnimateRing();
        }
        if (glyph != null && !voice)
        {
            float a = input != null && input.interactable ? glyphIdle.a : glyphIdle.a * 0.35f;   // 공지 방처럼 칸이 꺼져 있으면 흐리게 (이모지 단추와 같게)
            if (!Mathf.Approximately(glyph.color.a, a)) glyph.color = new Color(glyphIdle.r, glyphIdle.g, glyphIdle.b, a);
        }
    }

    private void Toggle()
    {
        if (voice)
        {
            if (R0926Voice.Listening) R0926Voice.Finish();   // 다 말했어요 — 알아들은 것으로
            else R0926Voice.Cancel();                       // 허락 창 · 준비 중 — 그만
            return;
        }
        if (input == null || !input.interactable || !input.gameObject.activeInHierarchy) return;
        // 이모지 창 · 키보드를 내리고 듣는다 (말하는 동안 대화가 보이게)
        if (R0926EmojiPanel.IsOpenFor(input)) FindAnyObjectByType<R0926EmojiPanel>(FindObjectsInactive.Include)?.CloseByBack();
        if (keyboard != null && keyboard.KeyboardUp) keyboard.DismissBySwipe();
        if (Typing()) mirror.CloseBySwipe();   // 키보드 위 입력줄로 치던 중 — 줄을 닫고 듣는다 (닫히는 중이면 ActiveSource 는 null)
        focusedAtStart = input.isFocused;
        string before = (input.text ?? "").TrimEnd();
        prefix = before.Length > 0 ? before + " " : "";
        voice = true;
        Paint();
        R0926Voice.Begin(this, null, Started, Partial, Final, Failed);
    }

    private void Started()
    {
        if (input == null) return;
        if (prefix.Length > 0 || savedHint != null || !(input.placeholder is Text ph)) return;
        savedHint = ph.text;
        ph.text = listeningHint;
    }

    private void Partial(string text)
    {
        if (input != null && !string.IsNullOrEmpty(text)) Put(text);
    }

    private void Final(string[] alts)
    {
        voice = false;
        Paint();
        string pick = alts != null && alts.Length > 0 ? alts[0].Trim() : "";
        if (pick.Length > 0) Put(pick);
        else R0926ShopApi.Toast("잘 듣지 못했어요 — 마이크를 누르고 다시 말해 주세요");
    }

    private void Failed(string why)
    {
        voice = false;
        Paint();
        switch (why)
        {
            case "cancel": break;
            case "nospeech": R0926ShopApi.Toast("잘 듣지 못했어요 — 마이크를 누르고 다시 말해 주세요"); break;
            case "denied_mic": R0926ShopApi.Toast("마이크 권한이 꺼져 있어요 — 설정에서 woopang 의 마이크를 켜 주세요"); break;
            case "denied_speech": R0926ShopApi.Toast("음성 인식 권한이 꺼져 있어요 — 설정 › woopang › 음성 인식을 켜 주세요"); break;
            case "network": R0926ShopApi.Toast("인터넷 연결이 약해 알아듣지 못했어요"); break;
            case "busy": R0926ShopApi.Toast("잠시 뒤 다시 눌러 주세요"); break;
            default: R0926ShopApi.Toast("이 휴대폰에서는 말로 쓰기를 쓸 수 없어요"); break;
        }
    }

    // 키보드 위 입력줄이 이 칸을 치고 있다
    private bool Typing() => mirror != null && input != null && mirror.ActiveSource == input;

    // 누르기 전 글 + 알아들은 글 (칸의 글자 수 제한 안에서)
    private void Put(string heard)
    {
        string t = prefix + heard;
        if (input.characterLimit > 0 && t.Length > input.characterLimit) t = t.Substring(0, input.characterLimit);
        input.text = t;
        if (input.isFocused) input.caretPosition = t.Length;
    }

    // 듣는 중이면 분홍 원 · 흰 마이크, 아니면 원래 색
    private void Paint()
    {
        if (!voice && savedHint != null)
        {
            if (input != null && input.placeholder is Text ph && ph.text == listeningHint) ph.text = savedHint;
            savedHint = null;
        }
        if (glyph != null) glyph.color = voice ? Color.white : glyphIdle;
        if (ring != null)
        {
            var c = ring.color; c.a = voice ? 0.55f : 0f; ring.color = c;
            ringScale = 1f;
            ring.rectTransform.localScale = Vector3.one;
        }
    }

    // 듣는 동안 소리 크기만큼 원이 커진다 (허락 창 · 준비 중엔 옅게)
    private void AnimateRing()
    {
        if (ring == null) return;
        float target = R0926Voice.Listening ? 1f + 0.32f * R0926Voice.Level : 1f;
        ringScale = Mathf.Lerp(ringScale, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
        ring.rectTransform.localScale = Vector3.one * ringScale;
        var c = ring.color; c.a = R0926Voice.Listening ? 1f : 0.55f; ring.color = c;
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 마이크를 누른 것처럼</summary>
    public void EditorTap() => Toggle();
    public bool EditorVoice => voice;
    public InputField EditorInput => input;
    public string EditorPlaceholder => input != null && input.placeholder is Text ph ? ph.text : "";
    public UploadInputMirror EditorMirror => mirror;
    /// <summary>플레이 시험 — 칸 · 키보드 처리기를 바꿔 끼운다 (시험용 칸)</summary>
    public void EditorWire(InputField f, Image g, Image r)
    {
        input = f; glyph = g; ring = r;
        if (glyph != null) glyphIdle = glyph.color;
        Paint();
    }
#endif
}
