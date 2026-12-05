using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 프로필 편집 › 「차단한 친구」 — 12-03 대표님 「'프로필 편집' 하단에 '차단한 친구' 버튼 하나 만들어서 차단한 리스트 쭉 보일 수 있도록 하고,
/// 차단해제 버튼 만들어서 해제하고 추가도 할 수 있도록 해줘. 차단해제 하고 바로 추가할 수는 있는데, 차단해제 하고 나면 해당 창 나가고 다시 들어오면 해당 리스트는 보이지 않도록」.
/// 프로필 편집 카드 안의 아래 쪽 (R0926SubPages — docs/claude/unity-app.md 「창 안의 아래 쪽」). 이 쪽이 켜질 때마다 서버에서 새로 받는다:
/// 차단을 푼 사람은 이 쪽에 있는 동안엔 줄이 남아 「팔로우」(= 다시 추가)를 누를 수 있고, 나갔다 다시 들어오면 목록에서 빠진다.
/// 줄 오른쪽 버튼: 차단 해제 → 팔로우 → 팔로잉(끝).
/// 서버: GET /api/blocked-users · POST /api/unblock · POST /api/follow (로그인 토큰 — 없으면 401).
/// </summary>
public class R0926BlockedList : MonoBehaviour
{
    [SerializeField] private R0926SubPages pages;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private RectTransform content;
    [Tooltip("꺼 둔 줄 틀 — Avatar/Photo · Name · Action/Label")]
    [SerializeField] private GameObject rowTemplate;
    [Tooltip("불러오는 중 · 없어요 · 못 불러왔어요")]
    [SerializeField] private Text note;
    [Header("줄 오른쪽 버튼 색")]
    [SerializeField] private Color unblockFill = new Color(1f, 1f, 1f, 0.12f);
    [SerializeField] private Color unblockWord = new Color(0.93f, 0.94f, 0.95f, 1f);
    [SerializeField] private Color followFill = new Color(0.914f, 0.325f, 0.514f, 1f);
    [SerializeField] private Color followWord = new Color(0.07f, 0.07f, 0.09f, 1f);
    [SerializeField] private Color doneFill = new Color(1f, 1f, 1f, 0.05f);
    [SerializeField] private Color doneWord = new Color(0.549f, 0.584f, 0.616f, 1f);
    [Tooltip("서버에 묻는 동안 버튼 밝기")]
    [SerializeField] private float busyAlpha = 0.5f;

    private enum Step { Blocked, Unblocked, Following }

    private class Row
    {
        public string id;
        public GameObject go;
        public Button button;
        public Image fill;
        public Text word;
        public Step step;
        public bool busy;
    }

    private readonly List<Row> rows = new List<Row>();
    private int gen;
    private string me;

    /// <summary>프로필 편집 맨 아래 「차단한 친구 ›」 — 이 쪽이 오른쪽에서 들어온다</summary>
    public void Open()
    {
        if (pages != null) pages.Open((RectTransform)transform);
    }

    /// <summary>머리 줄 「‹ 차단한 친구」 · 안드로이드 뒤로 — 프로필 편집으로</summary>
    public void Back()
    {
        if (pages != null) pages.Back();
    }

    // 들어올 때마다 (이 쪽이 떠 있던 채 프로필 편집을 다시 열었을 때도) 새로 받는다 — 차단을 푼 사람은 여기서 빠진다
    private void OnEnable()
    {
        gen++;
        if (scroll != null) scroll.verticalNormalizedPosition = 1f;
        StartCoroutine(Load(gen));
    }

    private void OnDisable() => gen++;

    private IEnumerator Load(int g)
    {
        Clear();
        var user = LoginManager.Instance != null ? LoginManager.Instance.CurrentUser : null;
        me = user != null ? user.id : null;
        if (string.IsNullOrEmpty(me)) { Say(ReloginText); yield break; }
        Say(T("불러오는 중…", "Loading…", "読み込み中…", "正在加载…", "Cargando…"));
        long code = 0;
        JSONNode j = null;
        yield return R0926HuntApi.Get("/api/blocked-users?user_id=" + UnityWebRequest.EscapeURL(me), (c, r) => { code = c; j = r; });
        if (g != gen) yield break;
        if (code != 200 || j == null)
        {
            Say(code == 401 ? ReloginText : T("목록을 불러오지 못했어요 — 잠시 뒤 다시 들어와 주세요", "Couldn't load the list — please try again in a moment",
                "リストを読み込めませんでした — しばらくしてからもう一度開いてください", "无法加载列表 — 请稍后再试", "No se pudo cargar la lista — inténtalo de nuevo en un momento"));
            yield break;
        }
        foreach (JSONNode u in j["blocked_users"].AsArray) Add(Str(u["id"]), Str(u["username"]), Str(u["avatar_url"]));
        Say(rows.Count == 0 ? T("차단한 친구가 없어요", "You haven't blocked anyone", "ブロックした友だちはいません", "没有已屏蔽的好友", "No has bloqueado a nadie") : "");
    }

    private void Add(string id, string name, string avatarUrl)
    {
        if (rowTemplate == null || content == null || string.IsNullOrEmpty(id)) return;
        var go = Instantiate(rowTemplate, content);
        go.name = "Row_" + id;
        go.SetActive(true);
        var t = go.transform;
        var r = new Row { id = id, go = go };
        var nameText = t.Find("Name")?.GetComponent<Text>();
        if (nameText != null) nameText.text = string.IsNullOrEmpty(name) ? T("알 수 없는 사용자", "Unknown user", "不明なユーザー", "未知用户", "Usuario desconocido") : name;
        var photo = t.Find("Avatar/Photo")?.GetComponent<Image>();
        if (photo != null) ProfileManager.LoadAvatarAsync(id, avatarUrl, photo, name);
        r.button = t.Find("Action")?.GetComponent<Button>();
        r.fill = r.button != null ? r.button.targetGraphic as Image : null;
        r.word = t.Find("Action/Label")?.GetComponent<Text>();
        if (r.button != null) r.button.onClick.AddListener(() => OnAction(r));
        rows.Add(r);
        Paint(r);
    }

    private void Clear()
    {
        foreach (var r in rows) if (r.go != null) Destroy(r.go);
        rows.Clear();
    }

    private void OnAction(Row r)
    {
        if (r.busy || r.step == Step.Following || string.IsNullOrEmpty(me)) return;
        StartCoroutine(r.step == Step.Blocked ? Unblock(r) : Follow(r));
    }

    private IEnumerator Unblock(Row r)
    {
        r.busy = true;
        Paint(r);
        var b = new JSONObject();
        b["blocker_id"] = me;
        b["blocked_id"] = r.id;
        long code = 0;
        yield return R0926HuntApi.Post("/api/unblock", b, (c, _) => code = c);
        r.busy = false;
        if (code == 200)   // 이미 풀려 있어도(Block not found) 200 — 풀린 것으로 본다
        {
            r.step = Step.Unblocked;
            Toast(true, T("차단을 풀었어요", "Unblocked", "ブロックを解除しました", "已解除屏蔽", "Desbloqueado"));
        }
        else Toast(false, code == 401 ? ReloginText : T("차단을 풀지 못했어요", "Couldn't unblock", "ブロックを解除できませんでした", "解除屏蔽失败", "No se pudo desbloquear"));
        Paint(r);
    }

    private IEnumerator Follow(Row r)
    {
        r.busy = true;
        Paint(r);
        var b = new JSONObject();
        b["follower_id"] = me;
        b["following_id"] = r.id;
        long code = 0;
        yield return R0926HuntApi.Post("/api/follow", b, (c, _) => code = c);
        r.busy = false;
        if (code == 200) r.step = Step.Following;
        else Toast(false, code == 401 ? ReloginText
            : code == 403 ? T("팔로우할 수 없는 상대예요", "You can't follow this user", "このユーザーはフォローできません", "无法关注此用户", "No puedes seguir a este usuario")
            : T("잠시 후 다시 해 주세요", "Please try again in a moment", "しばらくしてからもう一度お試しください", "请稍后再试", "Inténtalo de nuevo en un momento"));
        Paint(r);
    }

    private void Paint(Row r)
    {
        if (r.button != null) r.button.interactable = !r.busy && r.step != Step.Following;
        float a = r.busy ? busyAlpha : 1f;
        Color fill = r.step == Step.Blocked ? unblockFill : r.step == Step.Unblocked ? followFill : doneFill;
        Color word = r.step == Step.Blocked ? unblockWord : r.step == Step.Unblocked ? followWord : doneWord;
        if (r.fill != null) r.fill.color = new Color(fill.r, fill.g, fill.b, fill.a * a);
        if (r.word == null) return;
        r.word.color = new Color(word.r, word.g, word.b, word.a * a);
        r.word.text = r.step == Step.Blocked ? T("차단 해제", "Unblock", "ブロック解除", "解除屏蔽", "Desbloquear")
            : r.step == Step.Unblocked ? T("팔로우", "Follow", "フォロー", "关注", "Seguir")
            : T("팔로잉", "Following", "フォロー中", "已关注", "Siguiendo");
    }

    private void Say(string text)
    {
        if (note == null) return;
        note.text = text;
        note.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    private static string ReloginText => T("로그인이 풀렸어요 — 다시 로그인해 주세요", "You've been signed out — please sign in again",
        "ログインが切れました — もう一度ログインしてください", "登录已失效 — 请重新登录", "Se cerró tu sesión — vuelve a iniciarla");

    // 서버의 null(탈퇴한 사람 이름 · 사진 없음)은 빈 글로 — SimpleJSON 은 null 을 "null" 글자로 준다
    private static string Str(JSONNode n) => n == null || n.IsNull ? "" : n.Value;

    private static string T(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    private static void Toast(bool ok, string msg)
    {
        if (ToastManager.Instance == null) return;
        if (ok) ToastManager.Instance.ShowSuccess(msg);
        else ToastManager.Instance.ShowWarning(msg);
    }

#if UNITY_EDITOR
    public int EditorRows => rows.Count;
    public string EditorRowId(int i) => i >= 0 && i < rows.Count ? rows[i].id : null;
    public string EditorWord(int i) => i >= 0 && i < rows.Count && rows[i].word != null ? rows[i].word.text : null;
    public bool EditorBusy(int i) => i >= 0 && i < rows.Count && rows[i].busy;
    public string EditorNote => note != null && note.gameObject.activeSelf ? note.text : "";
#endif
}
