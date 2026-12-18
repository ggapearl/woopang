using System.Collections;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 릴레이 보물찾기 문제 창 (2026-12-18 대표님 「해당 AR이 열리면 문제가 나와서 맞추는 식 (주관식) … 팀원들이 다 다시 기입하면 그게 통과」).
/// AR 화면 위에 뜨므로 캔버스 맨 위(추가 창 밖)에 둔다. 키보드가 가리지 않게 화면 위쪽에 놓는다.
///  · AR 보물 두 번 톡톡 → 서버 인증(/ar) → 상자가 열리고 이 창 — 지점 이름 · 이야기 · 문제 · 답 칸
///  · 누가 먼저 맞혔으면 「○○님이 맞혔어요 — 같은 답을 입력해 주세요」 · 정답 n/m
///  · 팀원 모두 맞히면 「지점 통과!」 — 고리 순서면 다음 지점이 열린다
///  · 위 알약(Pill) — AR 화면에서의 짧은 알림 (멀어요 · 이동 중 · 시간 밖)
/// </summary>
public class R0926RelayQuiz : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform card;
    [SerializeField] private Text pointText;
    [SerializeField] private Text storyText;
    [SerializeField] private Text questionText;
    [SerializeField] private Text noteText;
    [SerializeField] private InputField input;
    [SerializeField] private Button submit;
    [SerializeField] private Text submitLabel;
    [SerializeField] private Button later;
    [SerializeField] private Text resultText;
    [SerializeField] private Image badge;            // 통과하면 초록 ✓ 동그라미
    [Header("위 알약")]
    [SerializeField] private CanvasGroup pill;
    [SerializeField] private Text pillText;

    private static readonly Color Gold = new Color(0.910f, 0.749f, 0.310f, 1f);
    private static readonly Color Green = new Color(0.36f, 0.80f, 0.55f, 1f);
    private static readonly Color Red = new Color(1f, 0.52f, 0.52f, 1f);

    public static R0926RelayQuiz I { get; private set; }
    public static bool Showing => I != null && I.panel != null && I.panel.activeSelf;
    public int PointId { get; private set; }

    private bool sending;
    private Coroutine pillCo;

    private void Awake()
    {
        I = this;
        if (submit != null) submit.onClick.AddListener(Submit);
        if (later != null) later.onClick.AddListener(Close);
        if (input != null) input.onEndEdit.AddListener(s => { if (Showing && !sending && s.Trim().Length > 0 && WasEnter()) Submit(); });
        if (panel != null) panel.SetActive(false);
        if (pill != null) { pill.alpha = 0f; pill.gameObject.SetActive(false); }
        R0926RelaySession.Changed += Refresh;
        R0926RelaySession.PointPassed += OnPassed;
        R0926RelaySession.Finished += OnFinished;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        R0926RelaySession.Changed -= Refresh;
        R0926RelaySession.PointPassed -= OnPassed;
        R0926RelaySession.Finished -= OnFinished;
    }

    // 지점 통과 — 팀원 누가 마지막으로 맞혔든 모두에게 (완주면 축하 화면이 대신)
    private void OnPassed(int id, string name)
    {
        if (R0926RelaySession.Status == "done") return;
        bool ring = R0926RelaySession.Course != null && R0926RelaySession.Course["order_mode"] == "ring";
        string msg = $"'{name}' 통과!" + (ring ? " 다음 지점이 열렸어요" : "");
        if (Showing && PointId == id) { Result(msg, Green); Refresh(); }   // 그 지점 문제 창이 열려 있으면 알약 대신 창 안에 (겹치지 않게)
        else Notice(msg, 3.5f);
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.TriggerMediumHaptic();
    }

    // 완주 — 상자가 열리고 금박 카드(릴레이 완주 · 상품) → 확인을 누르면 릴레이 화면의 완주 쪽
    private void OnFinished(JSONNode t) => StartCoroutine(FinishCo(t));

    private IEnumerator FinishCo(JSONNode t)
    {
        yield return new WaitForSecondsRealtime(Showing ? 1.7f : 0.3f);
        Close();
        var c = t["course"];
        var p = t["prize"];
        bool prize = p != null && p.Tag == JSONNodeType.Object;
        bool shown = R0926HuntCelebrate.ShowRelay(c["title"], t["name"], t["rank"].AsInt, prize ? (string)p["title"] : "", prize ? (string)p["detail"] : "",
                                                  c["provider"], t["elapsed_s"].AsInt, () => StartCoroutine(ToRelay()));
        if (!shown) StartCoroutine(ToRelay());
    }

    /// <summary>릴레이 화면을 연다 — 추가 창이 닫혀 있으면 도크의 보물찾기 칸을 누른 것처럼 연 뒤</summary>
    public IEnumerator ToRelay()
    {
        if (R0926Relay.I != null && R0926Relay.I.isActiveAndEnabled && R0926Relay.I.PageShowing) yield break;   // 추가 창이 닫혀 있으면 쪽 상태만 남아 있다
        if (R0926HuntDock.Instance != null) R0926HuntDock.Instance.Open();
        yield return null;
        yield return null;
        float until = Time.unscaledTime + 3f;
        while ((R0926Relay.I == null || !R0926Relay.I.isActiveAndEnabled) && Time.unscaledTime < until) yield return null;
        if (R0926Relay.I != null && R0926Relay.I.isActiveAndEnabled) R0926Relay.I.OpenPage(true);
    }

    private static bool WasEnter()
    {
        var k = UnityEngine.InputSystem.Keyboard.current;
        return k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame);
    }

    /// <summary>AR 보물을 두 번 눌렀다 (R0926RelayTreasure)</summary>
    public void ArTapped(int pointId)
    {
        if (sending) return;
        if (R0926RelaySession.Locked)
        {
            Notice(R0926RelaySession.Moving ? "이동 중에는 게임이 잠겨요 — 멈춰서 걸어서 인증해 주세요" : R0926RelaySession.Say("closed_hours", R0926RelaySession.Course != null ? new JSONObject { ["hours"] = R0926RelaySession.Course["hours_text"] } : null));
            return;
        }
        StartCoroutine(ArCo(pointId));
    }

    private IEnumerator ArCo(int pointId)
    {
        sending = true;
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Ar(pointId, (c, r) => { code = c; j = r; });
        sending = false;
        if (code == 200 && j != null && j["ok"].AsBool)
        {
            R0926RelayTreasure.I?.Opened(pointId);
            if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
            if (!string.IsNullOrEmpty(j["quiz_q"])) { yield return new WaitForSecondsRealtime(0.9f); Open(pointId); }
            else Notice(j["point_state"] == "open" ? "보물을 열었어요 — 팀원 모두가 열면 통과예요" : "지점 통과!");
        }
        else Notice(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    /// <summary>그 지점 문제를 연다 — AR 을 연 뒤 (팀 화면의 「문제 풀기」에서도)</summary>
    public void Open(int pointId)
    {
        var p = R0926RelaySession.Point(pointId);
        if (p == null || panel == null) return;
        PointId = pointId;
        panel.SetActive(true);
        transform.SetAsLastSibling();
        if (pointText != null) pointText.text = p["seq"].AsInt + ". " + p["name"];
        if (storyText != null) { storyText.text = p["story"]; storyText.gameObject.SetActive(!string.IsNullOrEmpty(p["story"])); }
        if (questionText != null) questionText.text = string.IsNullOrEmpty(p["quiz_q"]) ? "문제를 불러오는 중…" : (string)p["quiz_q"];
        if (input != null) { input.text = ""; input.interactable = true; }
        if (resultText != null) resultText.text = "";
        if (badge != null) badge.gameObject.SetActive(false);
        Refresh();
    }

    public void Close()
    {
        if (panel != null) panel.SetActive(false);
        PointId = 0;
    }

    private void Refresh()
    {
        if (!Showing || PointId == 0) return;
        var p = R0926RelaySession.Point(PointId);
        if (p == null) { Close(); return; }
        if (questionText != null && !string.IsNullOrEmpty(p["quiz_q"])) questionText.text = p["quiz_q"];
        string who = p["solved_by"];
        int solved = p["solved"].AsInt, members = p["members"].AsInt;
        bool mine = p["my_answered"].AsBool, done = p["state"] == "done";
        if (noteText != null)
            noteText.text = done ? "팀원 모두 맞혔어요 — 지점 통과!"
                          : mine ? $"정답! 팀원 정답 {solved}/{members} — 모두 입력하면 통과예요"
                          : !string.IsNullOrEmpty(who) ? $"{who}님이 맞혔어요 — 같은 답을 입력해 주세요 (정답 {solved}/{members})"
                          : $"팀원 누가 먼저 맞혀도 돼요 — 모두 한 번씩 입력해야 통과 (정답 {solved}/{members})";
        if (noteText != null) noteText.color = done || mine ? Green : Gold;
        if (input != null) input.interactable = !mine && !done;
        if (submit != null) submit.gameObject.SetActive(!mine && !done);
        if (later != null) later.GetComponentInChildren<Text>().text = mine || done ? "확인" : "나중에";
        if (badge != null) badge.gameObject.SetActive(mine || done);
    }

    private void Submit()
    {
        if (sending || input == null) return;
        string a = input.text.Trim();
        if (a.Length == 0) { Result("답을 입력해 주세요", Red); return; }
        StartCoroutine(SubmitCo(a));
    }

    private IEnumerator SubmitCo(string a)
    {
        sending = true;
        if (submitLabel != null) submitLabel.text = "확인 중…";
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Answer(PointId, a, (c, r) => { code = c; j = r; });
        sending = false;
        if (submitLabel != null) submitLabel.text = "정답 보내기";
        if (code == 200 && j != null && j["ok"].AsBool)
        {
            if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
            string st = j["point_state"];
            Result(st == "finished" ? "모든 지점 통과 — 완주!" : st == "done" ? "지점 통과! 다음 지점으로 가요" : "정답! 팀원들도 입력하면 통과예요", Green);
            Refresh();
            if (st == "done" || st == "finished") { yield return new WaitForSecondsRealtime(1.6f); Close(); }
        }
        else Result(R0926RelaySession.Say(R0926RelaySession.Code(j), j), Red);
    }

    private void Result(string s, Color c)
    {
        if (resultText == null) return;
        resultText.text = s;
        resultText.color = c;
    }

    // ── 위 알약 ──
    public void Notice(string s, float secs = 3f)
    {
        if (pill == null || pillText == null) return;
        if (pillCo != null) StopCoroutine(pillCo);
        pillCo = StartCoroutine(PillCo(s, secs));
    }

    private IEnumerator PillCo(string s, float secs)
    {
        pillText.text = s;
        pill.gameObject.SetActive(true);
        transform.SetAsLastSibling();
        for (float t = 0; t < 0.18f; t += Time.unscaledDeltaTime) { pill.alpha = t / 0.18f; yield return null; }
        pill.alpha = 1f;
        yield return new WaitForSecondsRealtime(secs);
        for (float t = 0; t < 0.25f; t += Time.unscaledDeltaTime) { pill.alpha = 1f - t / 0.25f; yield return null; }
        pill.alpha = 0f;
        pill.gameObject.SetActive(false);
        pillCo = null;
    }

#if UNITY_EDITOR
    public void EditorType(string s) { if (input != null) input.text = s; }
    public void EditorSubmit() => Submit();
    public string EditorNote => noteText != null ? noteText.text : "";
    public string EditorResult => resultText != null ? resultText.text : "";
#endif
}
