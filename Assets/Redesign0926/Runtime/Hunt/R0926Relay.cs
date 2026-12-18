using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 릴레이 보물찾기 화면 (2026-12-18 대표님 기획 — 팀 보물찾기). 보물찾기 카드 안의 「아래 쪽」(R0926SubPages)으로 연다.
///  들어가기 — 운영자가 나눠 준 코스 코드(또는 팀장이 알려 준 팀 코드) 6자리 → 환영 안내 · 게임 규칙 · 상품 · 지점
///  환영     — 코스 코드: 팀 이름을 정해 「팀 만들기」(내가 팀장) · 팀 코드: 「참가 요청」(팀장이 수락) · 처음 시작 전 플레이 가능 시간 안내
///  대기실   — 팀 코드(복사) · 팀원 · 참가 요청 수락/거절(팀장) · 고리 순서면 출발 지점 고르기 · 대회면 함께 출발할 시각까지 남은 시간
///  진행     — 팀 지도(지점 · 팀원 위치 · 인증 상태) · 통과 n/m · 지점마다 인증 · 정답 수와 대략 거리 · 「문제 풀기」 · 10분 뒤 팀장 「빼고 진행」 · 대회 순위
///  완주     — 상품 카드 · 걸린 시간 · 순위 (완주 순간엔 R0926HuntCelebrate 의 상자 열림 · 금박 카드)
///  잠금     — 시속 10km 넘게 움직이거나 플레이 시간 밖이면 이 화면만 잠근다 (앱의 다른 화면은 그대로)
/// 진행 상태 · 서버 부르기는 R0926RelaySession (캔버스에서 늘 돈다), 이 화면은 그 상태를 그린다.
/// </summary>
public class R0926Relay : MonoBehaviour
{
    public static R0926Relay I { get; private set; }

    [Header("쪽")]
    [SerializeField] private R0926SubPages pages;
    [SerializeField] private RectTransform page;
    [SerializeField] private RectTransform hostPage;
    [SerializeField] private Button entryButton;          // 보물찾기 처음 화면의 「릴레이 보물찾기」
    [SerializeField] private Button hostButton;           // 관리자만 — 릴레이 주최하기
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private Text toast;
    [SerializeField] private Button closeWindow;          // 추가 창 닫기 — AR 화면으로
    [SerializeField] private Button pageBack;             // 머리 줄 '‹ 릴레이 보물찾기' (뒤로가기 키도)
    [SerializeField] private Button hostBack;             // 머리 줄 '‹ 릴레이 주최하기'
    [Header("들어가기")]
    [SerializeField] private GameObject entryBox;
    [SerializeField] private InputField codeInput;
    [SerializeField] private Button codeButton;
    [SerializeField] private GameObject mineHead;
    [SerializeField] private RectTransform mineList;
    [SerializeField] private GameObject hostBox;
    [Header("환영")]
    [SerializeField] private GameObject welcomeBox;
    [SerializeField] private Text wTitle;
    [SerializeField] private Text wRegion;
    [SerializeField] private Text wWelcome;
    [SerializeField] private RectTransform wRules;
    [SerializeField] private RectTransform wPrizes;
    [SerializeField] private Text wPoints;
    [SerializeField] private Text wTeamLine;
    [SerializeField] private InputField teamNameInput;
    [SerializeField] private Button wPrimary;
    [SerializeField] private Text wPrimaryLabel;
    [SerializeField] private Button wOther;
    [SerializeField] private Text wNote;
    [Header("대기실")]
    [SerializeField] private GameObject lobbyBox;
    [SerializeField] private Text lTitle;
    [SerializeField] private Text lSub;
    [SerializeField] private Text lCode;
    [SerializeField] private Button lCopy;
    [SerializeField] private Text lMembersHead;
    [SerializeField] private RectTransform lMembers;
    [SerializeField] private GameObject lStartHead;
    [SerializeField] private RectTransform lStartChips;
    [SerializeField] private Text lInfo;
    [SerializeField] private Button lStart;
    [SerializeField] private Text lStartLabel;
    [SerializeField] private Button lLeave;
    [Header("진행")]
    [SerializeField] private GameObject playBox;
    [SerializeField] private R0926RelayMap map;
    [SerializeField] private Text pProgress;
    [SerializeField] private Button pAr;
    [SerializeField] private RectTransform pPoints;
    [SerializeField] private Text pMembersHead;
    [SerializeField] private RectTransform pMembers;
    [SerializeField] private GameObject pBoardHead;
    [SerializeField] private RectTransform pBoard;
    [SerializeField] private Button pLeave;
    [Header("완주")]
    [SerializeField] private GameObject doneBox;
    [SerializeField] private Text dTitle;
    [SerializeField] private Text dSub;
    [SerializeField] private RectTransform dPrize;
    [SerializeField] private GameObject dBoardHead;
    [SerializeField] private RectTransform dBoard;
    [SerializeField] private Button dClose;
    [Header("본보기")]
    [SerializeField] private GameObject ruleTpl;
    [SerializeField] private GameObject prizeTpl;
    [SerializeField] private GameObject pointTpl;
    [SerializeField] private GameObject memberTpl;
    [SerializeField] private GameObject chipTpl;
    [SerializeField] private GameObject boardTpl;
    [SerializeField] private GameObject mineTpl;
    [Header("아이콘")]
    [SerializeField] private Sprite[] ruleIcons = new Sprite[0];   // map · flag · people · ar · quiz · clock · car · shield
    [Header("잠금 · 안내")]
    [SerializeField] private CanvasGroup lockCover;
    [SerializeField] private Image lockIcon;
    [SerializeField] private Text lockTitle;
    [SerializeField] private Text lockSub;
    [SerializeField] private Sprite carSprite;
    [SerializeField] private Sprite clockSprite;
    [SerializeField] private GameObject noticeSheet;
    [SerializeField] private Text nHours;
    [SerializeField] private Text nBody;
    [SerializeField] private Button nOk;
    [SerializeField] private Button nCancel;

    private static readonly string[] IconNames = { "map", "flag", "people", "ar", "quiz", "clock", "car", "shield" };
    private static readonly Color Gold = new Color(0.910f, 0.749f, 0.310f, 1f);
    private static readonly Color GoldDark = new Color(0.102f, 0.078f, 0.020f, 1f);
    private static readonly Color Green = new Color(0.36f, 0.80f, 0.55f, 1f);
    private static readonly Color Grey = new Color(0.55f, 0.58f, 0.62f, 1f);
    private static readonly Color Ink = new Color(0.953f, 0.961f, 0.965f, 1f);
    private static readonly Color Muted = new Color(0.549f, 0.584f, 0.616f, 1f);
    private const string NoticeKey = "r0926_relay_notice_";

    private JSONNode preview;      // 코드로 본 코스 (환영)
    private string previewCode;
    private JSONNode home;
    private bool loadingHome;
    private int startPick;
    private Action afterNotice;
    private Coroutine toastCo;
    private string drawnKey;
    private float nextTick;

    public bool PageShowing => pages != null && page != null && pages.IsShowing(page);

    private void Awake()
    {
        I = this;
        if (entryButton != null) entryButton.onClick.AddListener(() => OpenPage());
        if (pageBack != null) pageBack.onClick.AddListener(() => { if (pages != null) pages.Back(); });
        if (hostBack != null) hostBack.onClick.AddListener(() => { if (pages != null) pages.Back(); });
        if (codeButton != null) codeButton.onClick.AddListener(() => StartCoroutine(Lookup(codeInput != null ? codeInput.text : "")));
        if (hostButton != null) hostButton.onClick.AddListener(OpenHost);
        if (wPrimary != null) wPrimary.onClick.AddListener(Primary);
        if (wOther != null) wOther.onClick.AddListener(() => { preview = null; Render(true); });
        if (lCopy != null) lCopy.onClick.AddListener(CopyCode);
        if (lStart != null) lStart.onClick.AddListener(StartTeam);
        if (lLeave != null) lLeave.onClick.AddListener(() => StartCoroutine(Leave()));
        if (pLeave != null) pLeave.onClick.AddListener(() => StartCoroutine(Leave()));
        if (pAr != null) pAr.onClick.AddListener(ToAr);
        if (dClose != null) dClose.onClick.AddListener(() => { R0926RelaySession.Forget(); preview = null; Render(true); StartCoroutine(Home()); });
        if (nOk != null) nOk.onClick.AddListener(() => { if (noticeSheet != null) noticeSheet.SetActive(false); var a = afterNotice; afterNotice = null; a?.Invoke(); });
        if (nCancel != null) nCancel.onClick.AddListener(() => { if (noticeSheet != null) noticeSheet.SetActive(false); afterNotice = null; });
        foreach (var t in new[] { ruleTpl, prizeTpl, pointTpl, memberTpl, chipTpl, boardTpl, mineTpl }) if (t != null) t.SetActive(false);
        if (noticeSheet != null) noticeSheet.SetActive(false);
        if (lockCover != null) { lockCover.alpha = 0f; lockCover.blocksRaycasts = false; lockCover.gameObject.SetActive(false); }
        R0926RelaySession.Changed += OnChanged;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        R0926RelaySession.Changed -= OnChanged;
    }

    private void OnEnable()
    {
        R0926RelaySession.LoadSaved();
        Render(true);
    }

    private void OnChanged() { if (isActiveAndEnabled) Render(false); }

    /// <summary>보물찾기 처음 화면의 「릴레이 보물찾기」 — 이 쪽을 연다</summary>
    public void OpenPage(bool instant = false)
    {
        if (pages == null || page == null) return;
        pages.Open(page, instant);
        R0926RelaySession.LoadSaved();
        R0926RelaySession.PollSoon();
        Render(true);
        StartCoroutine(Home());
    }

    /// <summary>릴레이 알림을 눌렀다 (R0926HuntPush) — 이 쪽을 열고 그 팀으로 (보던 팀이 아니면 서버에서 받아 바꾼다)</summary>
    public void OpenTeam(int tid)
    {
        preview = null;
        OpenPage();
        if (R0926RelaySession.TeamId == tid) R0926RelaySession.PollSoon();
        else StartCoroutine(LoadTeam(tid));
    }

    /// <summary>앱을 보는 중 온 릴레이 알림 — 그 팀 화면을 보고 있으면 바로 다시 받고 true</summary>
    public bool RefreshIfShowing(int tid)
    {
        if (!isActiveAndEnabled || !PageShowing || R0926RelaySession.TeamId != tid) return false;
        R0926RelaySession.PollSoon();
        return true;
    }

    private void OpenHost()
    {
        if (pages != null && hostPage != null) pages.Open(hostPage);
        var host = hostPage != null ? hostPage.GetComponentInParent<R0926RelayHost>(true) : null;
        if (host == null) host = FindAnyObjectByType<R0926RelayHost>(FindObjectsInactive.Include);
        host?.Opened();
    }

    private void ToAr()
    {
        if (closeWindow != null) closeWindow.onClick.Invoke();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextTick) return;
        nextTick = Time.unscaledTime + 1f;
        Clock();
        Lock();
    }

    // ── 그리기 ──
    private enum View { Entry, Welcome, Lobby, Play, Done }

    private View Current()
    {
        var t = R0926RelaySession.Team;
        if (t != null)
        {
            string st = t["status"];
            if (st == "playing") return View.Play;
            if (st == "done") return View.Done;
            if (st == "forming" || st == "ready") return View.Lobby;
        }
        return preview != null ? View.Welcome : View.Entry;
    }

    private void Render(bool scrollTop)
    {
        var v = Current();
        if (entryBox != null) entryBox.SetActive(v == View.Entry);
        if (welcomeBox != null) welcomeBox.SetActive(v == View.Welcome);
        if (lobbyBox != null) lobbyBox.SetActive(v == View.Lobby);
        if (playBox != null) playBox.SetActive(v == View.Play);
        if (doneBox != null) doneBox.SetActive(v == View.Done);
        string key = v.ToString();
        if (key != drawnKey) scrollTop = true;
        drawnKey = key;
        switch (v)
        {
            case View.Entry: DrawEntry(); break;
            case View.Welcome: DrawWelcome(); break;
            case View.Lobby: DrawLobby(); break;
            case View.Play: DrawPlay(); break;
            case View.Done: DrawDone(); break;
        }
        Lock();
        Clock();
        if (scrollTop && scroll != null) { Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = 1f; }
    }

    private static void Clear(RectTransform list)
    {
        if (list == null) return;
        for (int i = list.childCount - 1; i >= 0; i--) Destroy(list.GetChild(i).gameObject);
    }

    private static GameObject Make(GameObject tpl, RectTransform parent)
    {
        if (tpl == null || parent == null) return null;
        var g = Instantiate(tpl, parent);
        g.SetActive(true);
        return g;
    }

    private static Text Tx(GameObject g, string path)
    {
        var t = g != null ? g.transform.Find(path) : null;
        return t != null ? t.GetComponent<Text>() : null;
    }

    private static void Set(GameObject g, string path, string s)
    {
        var t = Tx(g, path);
        if (t == null) return;
        t.text = s ?? "";
        t.gameObject.SetActive(!string.IsNullOrEmpty(s));
    }

    // ── 들어가기 ──
    private void DrawEntry()
    {
        Clear(mineList);
        bool any = false;
        if (home != null)
            foreach (var m in home["mine"].Children)
            {
                any = true;
                var g = Make(mineTpl, mineList);
                Set(g, "Texts/Title", m["course_title"]);
                string st = m["my_status"] == "pending" ? "수락 기다리는 중" : StatusWord(m["team_status"]);
                Set(g, "Texts/Sub", m["team_name"] + " · " + st);
                int tid = m["team_id"].AsInt;
                var b = g.GetComponent<Button>();
                if (b != null) b.onClick.AddListener(() => StartCoroutine(LoadTeam(tid)));
            }
        if (mineHead != null) mineHead.SetActive(any);
        if (hostBox != null) hostBox.SetActive(home != null && home["admin"].AsBool);
    }

    private static string StatusWord(string st) => st == "forming" ? "팀 모으는 중" : st == "ready" ? "출발 준비 완료" : st == "playing" ? "진행 중" : st == "done" ? "완주" : "";

    private IEnumerator Home()
    {
        if (loadingHome || !R0926HuntApi.CanCall) yield break;
        loadingHome = true;
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/relay/home", (c, r) => { code = c; j = r; });
        loadingHome = false;
        if (code == 200 && j != null) { home = j; if (Current() == View.Entry) DrawEntry(); }
    }

    private IEnumerator LoadTeam(int tid)
    {
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/relay/team/" + tid, (c, r) => { code = c; j = r; });
        if (code == 200 && j != null) { R0926RelaySession.SetTeam(j["team"]); Render(true); }
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    private IEnumerator Lookup(string raw)
    {
        string c6 = (raw ?? "").Trim().ToUpperInvariant().Replace(" ", "");
        if (c6.Length != 6) { Toast("코드 6자리를 넣어 주세요"); yield break; }
        if (!R0926HuntApi.CanCall) { Toast("로그인하면 참가할 수 있어요"); yield break; }
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/relay/code", new JSONObject { ["code"] = c6 }, (c, r) => { code = c; j = r; });
        if (code == 200 && j != null && j["ok"].AsBool)
        {
            preview = j; previewCode = c6;
            if (codeInput != null) codeInput.text = "";
            Render(true);
        }
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    // ── 환영 ──
    private void DrawWelcome()
    {
        var c = preview["course"];
        bool team = preview["kind"] == "team";
        if (wTitle != null) wTitle.text = c["title"];
        if (wRegion != null)
        {
            string order = c["order_mode"] == "ring" ? "고리 순서" : "자유 순서";
            string mode = c["play_mode"] == "race" ? "대회" : "미션 수행";
            wRegion.text = Join(" · ", c["region"], order, mode, "팀 " + c["team_min"].AsInt + "~" + c["team_max"].AsInt + "명");
        }
        if (wWelcome != null) { wWelcome.text = c["welcome"]; wWelcome.gameObject.SetActive(!string.IsNullOrEmpty(c["welcome"])); }
        Clear(wRules);
        foreach (var r in c["rules"].Children)
        {
            var g = Make(ruleTpl, wRules);
            Set(g, "Texts/Title", r["title"]);
            Set(g, "Texts/Text", r["text"]);
            var icon = g.transform.Find("Icon/Glyph")?.GetComponent<Image>();
            int k = Array.IndexOf(IconNames, (string)r["icon"]);
            if (icon != null && k >= 0 && k < ruleIcons.Length) icon.sprite = ruleIcons[k];
        }
        DrawPrizes(wPrizes, c["prizes"], c["provider"], c["play_mode"] == "race", -1);
        if (wPoints != null)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in c["points"].Children) sb.Append(sb.Length > 0 ? "\n" : "").Append(p["seq"].AsInt).Append(". ").Append((string)p["name"]).Append(string.IsNullOrEmpty(p["hint"]) ? "" : "  <color=#8C959D>— " + p["hint"] + "</color>");
            wPoints.text = sb.ToString();
        }
        var my = preview["my_team"];
        string block = preview["join_block"];
        if (wTeamLine != null)
        {
            string line = team ? $"'{preview["team"]["name"]}' 팀 · 팀장 {preview["team"]["leader_name"]} · 지금 {preview["team"]["members"].AsInt}명" : "";
            wTeamLine.text = line;
            wTeamLine.gameObject.SetActive(line.Length > 0);
        }
        if (teamNameInput != null) teamNameInput.gameObject.SetActive(!team && my == null && string.IsNullOrEmpty(block));
        string label, note;
        bool on = true;
        if (my != null) { label = "내 팀으로 가기"; note = "이 코스에 이미 팀이 있어요"; }
        else if (!string.IsNullOrEmpty(block)) { label = block == "closed" ? "끝난 코스예요" : "아직 열리지 않았어요"; note = ""; on = false; }
        else if (team && preview["team"]["status"] != "forming") { label = "이미 출발한 팀이에요"; note = "출발 뒤에는 들어갈 수 없어요"; on = false; }
        else if (team && preview["team"]["full"].AsBool) { label = "팀 인원이 다 찼어요"; note = ""; on = false; }
        else if (team) { label = $"'{preview["team"]["name"]}' 팀에 참가 요청"; note = "팀장이 수락하면 팀에 들어가요"; }
        else { label = "팀 만들기 — 내가 팀장"; note = "팀을 만들면 팀 코드가 나와요. 팀원은 그 코드로 들어오고, 팀장이 수락해요"; }
        if (wPrimaryLabel != null) wPrimaryLabel.text = label;
        if (wPrimary != null) wPrimary.interactable = on;
        if (wNote != null) { wNote.text = note; wNote.gameObject.SetActive(note.Length > 0); }
    }

    private void DrawPrizes(RectTransform list, JSONNode prizes, string provider, bool race, int onlyRank)
    {
        Clear(list);
        if (list == null) return;
        foreach (var p in prizes.Children)
        {
            int rank = p["rank"].AsInt;
            if (onlyRank >= 0 && rank != onlyRank) continue;
            var g = Make(prizeTpl, list);
            Set(g, "Label", rank > 0 ? rank + "등 상품" : race ? "완주한 모든 팀" : "완주 상품");
            Set(g, "Title", p["title"]);
            Set(g, "Detail", p["detail"]);
            Set(g, "Provider", string.IsNullOrEmpty(provider) ? "" : "제공 " + provider);
        }
        list.gameObject.SetActive(list.childCount > 0);
    }

    private void Primary()
    {
        if (preview == null) return;
        var my = preview["my_team"];
        if (my != null) { StartCoroutine(LoadTeam(my["team_id"].AsInt)); return; }
        var c = preview["course"];
        bool team = preview["kind"] == "team";
        Action go = team ? (Action)(() => StartCoroutine(Join())) : () => StartCoroutine(Create());
        Notice(c, go);
    }

    /// <summary>처음 게임 시작 전 — 플레이 가능 시간 안내 (코스마다 한 번)</summary>
    private void Notice(JSONNode c, Action then)
    {
        string k = NoticeKey + c["id"].AsInt;
        if (PlayerPrefs.GetInt(k, 0) == 1 || noticeSheet == null) { then(); return; }
        if (nHours != null) nHours.text = c["hours_text"];
        if (nBody != null)
            nBody.text = "· 이 시간 밖에는 출발하거나 보물을 인증할 수 없어요\n"
                       + "· 시속 10km 가 넘게 움직이면 게임 화면이 잠겨요 — 차에서 내려 걸어서 인증해 주세요\n"
                       + "· 차도 · 물가 · 출입 금지 구역에는 들어가지 마세요\n"
                       + "· 팀원 위치는 게임 중 같은 팀에게만 보여요";
        afterNotice = () => { PlayerPrefs.SetInt(k, 1); PlayerPrefs.Save(); then(); };
        noticeSheet.SetActive(true);
        noticeSheet.transform.SetAsLastSibling();
    }

    private IEnumerator Create()
    {
        var c = preview["course"];
        var b = new JSONObject();
        b["code"] = previewCode;
        b["name"] = teamNameInput != null ? teamNameInput.text.Trim() : "";
        b["device_id"] = SystemInfo.deviceUniqueIdentifier;
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Call("POST", "/api/relay/courses/" + c["id"].AsInt + "/team", b, (cc, r) => { code = cc; j = r; });
        if (code == 200 && j != null && j["ok"].AsBool) { preview = null; Toast("팀을 만들었어요 — 팀 코드를 팀원에게 알려 주세요", 3.5f); Render(true); }
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    private IEnumerator Join()
    {
        var b = new JSONObject();
        b["code"] = previewCode;
        b["device_id"] = SystemInfo.deviceUniqueIdentifier;
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Call("POST", "/api/relay/join", b, (cc, r) => { code = cc; j = r; });
        if (code == 200 && j != null && j["ok"].AsBool) { preview = null; Toast("참가 요청을 보냈어요 — 팀장이 수락하면 들어가요", 3.5f); Render(true); }
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    // ── 대기실 ──
    private void DrawLobby()
    {
        var t = R0926RelaySession.Team;
        var c = t["course"];
        bool leader = t["leader"].AsBool;
        bool pending = R0926RelaySession.MyStatus == "pending";
        if (lTitle != null) lTitle.text = t["name"];
        if (lSub != null) lSub.text = Join(" · ", c["title"], c["order_mode"] == "ring" ? "고리 순서" : "자유 순서", c["play_mode"] == "race" ? "대회" : "미션 수행");
        if (lCode != null) lCode.text = pending ? "······" : (string)t["code"];
        if (lCopy != null) lCopy.gameObject.SetActive(!pending);
        int ins = 0, waits = 0;
        foreach (var m in t["members"].Children) { if (m["status"] == "in") ins++; else waits++; }
        if (lMembersHead != null) lMembersHead.text = $"팀원 {ins}명" + (waits > 0 && leader ? $" · 참가 요청 {waits}" : "") + $"  (최대 {c["team_max"].AsInt}명)";
        Clear(lMembers);
        foreach (var m in t["members"].Children) Member(lMembers, m, leader && t["status"] == "forming", false);
        bool ring = c["order_mode"] == "ring";
        bool ready = t["status"] == "ready";
        if (lStartHead != null) lStartHead.SetActive(ring && leader && !ready);
        Clear(lStartChips);
        if (lStartChips != null) lStartChips.gameObject.SetActive(ring && leader && !ready);
        if (ring && leader && !ready)
        {
            if (startPick == 0 && t["points"].Count > 0) startPick = t["points"][0]["id"].AsInt;
            foreach (var p in t["points"].Children)
            {
                var g = Make(chipTpl, lStartChips);
                int pid = p["id"].AsInt;
                bool on = pid == startPick;
                Set(g, "Label", p["seq"].AsInt + ". " + p["name"]);
                var img = g.GetComponent<Image>();
                if (img != null) img.color = on ? Gold : new Color(1, 1, 1, 0.08f);
                var lt = Tx(g, "Label");
                if (lt != null) lt.color = on ? GoldDark : Ink;
                g.GetComponent<Button>()?.onClick.AddListener(() => { startPick = pid; DrawLobby(); });
            }
        }
        if (lStart != null) lStart.gameObject.SetActive(leader && !ready);
        if (lStartLabel != null) lStartLabel.text = c["play_mode"] == "race" ? "출발 준비 완료" : "출발하기";
        if (lLeave != null) lLeave.GetComponentInChildren<Text>().text = pending ? "참가 요청 취소" : leader ? "팀 해체하기" : "팀 나가기";
        Clock();
    }

    private void Member(RectTransform list, JSONNode m, bool canAct, bool play)
    {
        var g = Make(memberTpl, list);
        string name = m["name"];
        Set(g, "Avatar/Initial", string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1));
        Set(g, "Texts/Name", name + (m["leader"].AsBool ? "  <color=#E8BF4F>팀장</color>" : "") + (m["me"].AsBool ? "  <color=#8C959D>나</color>" : ""));
        string sub;
        var av = g.transform.Find("Avatar")?.GetComponent<Image>();
        if (m["status"] == "pending") sub = "참가 요청 — 수락을 기다려요";
        else if (!play) sub = "준비됐어요";
        else
        {
            string chk = m["check"];
            string at = m["check_point"];
            string state = chk == "solved" ? at + " 통과 준비 완료" : chk == "ar" ? at + " 보물 열고 문제 푸는 중" : "";
            string dist = m.HasKey("dist_text") ? m["target_name"] + "까지 " + m["dist_text"] : m.HasKey("lat") ? "" : "위치 확인 중";
            if (m["moving"].AsBool) dist = "이동 중 · " + dist;
            sub = Join(" · ", state, dist);
            if (av != null) av.color = chk == "solved" ? Green : chk == "ar" ? Gold : new Color(1, 1, 1, 0.16f);
        }
        Set(g, "Texts/Sub", sub);
        bool act = canAct && m["status"] == "pending";
        var accept = g.transform.Find("Accept"); var reject = g.transform.Find("Reject");
        if (accept != null) accept.gameObject.SetActive(act);
        if (reject != null) reject.gameObject.SetActive(act);
        if (act)
        {
            string uid = m["user_id"];
            accept.GetComponent<Button>()?.onClick.AddListener(() => StartCoroutine(MemberAct(uid, "accept")));
            reject.GetComponent<Button>()?.onClick.AddListener(() => StartCoroutine(MemberAct(uid, "reject")));
        }
    }

    private IEnumerator MemberAct(string uid, string act)
    {
        if (R0926RelaySession.Busy) yield break;
        var b = new JSONObject(); b["user_id"] = uid; b["action"] = act;
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Call("POST", "/api/relay/team/" + R0926RelaySession.TeamId + "/member", b, (c, r) => { code = c; j = r; });
        if (code == 200) Toast(act == "accept" ? "팀원으로 수락했어요" : "참가 요청을 거절했어요", 2f);
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    private void CopyCode()
    {
        var t = R0926RelaySession.Team;
        if (t == null) return;
        GUIUtility.systemCopyBuffer = t["code"];
        Toast("팀 코드를 복사했어요 — 팀원에게 보내 주세요", 2.5f);
    }

    private void StartTeam()
    {
        var t = R0926RelaySession.Team;
        if (t == null || R0926RelaySession.Busy) return;
        Notice(t["course"], () => StartCoroutine(StartCo()));
    }

    private IEnumerator StartCo()
    {
        var t = R0926RelaySession.Team;
        var b = new JSONObject();
        if (t["course"]["order_mode"] == "ring" && startPick > 0) b["start_point_id"] = startPick;
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Call("POST", "/api/relay/team/" + R0926RelaySession.TeamId + "/start", b, (c, r) => { code = c; j = r; });
        if (code == 200) { map?.Clear(); Toast(R0926RelaySession.Status == "ready" ? "준비 완료 — 출발 시각에 모든 팀이 함께 출발해요" : "출발! 지도에서 지점을 확인해 주세요", 3f); Render(true); }
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    private IEnumerator Leave()
    {
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Call("POST", "/api/relay/team/" + R0926RelaySession.TeamId + "/leave", null, (c, r) => { code = c; j = r; });
        if (code == 200) { R0926RelaySession.Forget(); Toast("팀에서 나왔어요", 2f); Render(true); StartCoroutine(Home()); }
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    // ── 진행 ──
    private void DrawPlay()
    {
        var t = R0926RelaySession.Team;
        var c = t["course"];
        bool leader = t["leader"].AsBool;
        map?.SetData(t["points"], t["members"]);
        Clear(pPoints);
        foreach (var p in t["points"].Children)
        {
            var g = Make(pointTpl, pPoints);
            string st = p["state"];
            int pid = p["id"].AsInt;
            Set(g, "Top/Num/Text", st == "done" ? "✓" : p["seq"].AsInt.ToString());
            var num = g.transform.Find("Top/Num")?.GetComponent<Image>();
            if (num != null) num.color = st == "done" ? Green : st == "open" ? Gold : Grey;
            Set(g, "Top/Texts/Name", p["name"]);
            string sub;
            if (st == "done") sub = p["skipped"].AsBool ? "통과 (팀장이 빼고 진행)" : "통과";
            else if (st == "locked") sub = "앞 지점을 통과하면 열려요 · 대략 위치만 보여요";
            else
            {
                sub = $"보물 연 팀원 {p["checked"].AsInt}/{p["members"].AsInt}" + (p["has_quiz"].AsBool ? $" · 정답 {p["solved"].AsInt}/{p["members"].AsInt}" : "");
                var me = Me(t);
                if (me != null && me["target_id"].AsInt == pid && me.HasKey("dist_text")) sub += " · 나와 " + me["dist_text"];
            }
            Set(g, "Top/Texts/Sub", sub);
            Set(g, "Top/Texts/Hint", st == "open" && !p["my_ar"].AsBool ? (string.IsNullOrEmpty(p["hint"]) ? "" : p["hint"] + " — ") + "도착하면 AR 화면에서 보물을 두 번 눌러요" : st == "done" ? (string)p["story"] : "");
            var act = g.transform.Find("Action");
            string label = null;
            Action onTap = null;
            if (st == "open" && p["my_ar"].AsBool && p["has_quiz"].AsBool && !p["my_answered"].AsBool) { label = "문제 풀기"; onTap = () => R0926RelayQuiz.I?.Open(pid); }
            else if (st == "open" && leader && p["skip_ready"].AsBool) { label = "안 온 팀원 빼고 넘어가기"; onTap = () => StartCoroutine(Skip(pid)); }   // 통과 조건(최소 인원 · 10분)은 서버가 본다
            if (act != null)
            {
                act.gameObject.SetActive(label != null);
                if (label != null)
                {
                    var at = act.Find("Label")?.GetComponent<Text>();
                    if (at != null) at.text = label;
                    act.GetComponent<Button>()?.onClick.AddListener(() => onTap());
                }
            }
        }
        int ins = 0;
        foreach (var m in t["members"].Children) if (m["status"] == "in") ins++;
        if (pMembersHead != null) pMembersHead.text = $"팀원 {ins}명 — 위치 · 인증 상태";
        Clear(pMembers);
        foreach (var m in t["members"].Children) if (m["status"] == "in") Member(pMembers, m, false, true);
        bool race = c["play_mode"] == "race";
        if (pBoardHead != null) pBoardHead.SetActive(race);
        Board(pBoard, race ? t["board"] : null, t["id"].AsInt);
        Clock();
    }

    private static JSONNode Me(JSONNode t)
    {
        foreach (var m in t["members"].Children) if (m["me"].AsBool) return m;
        return null;
    }

    private void Board(RectTransform list, JSONNode board, int mine)
    {
        Clear(list);
        if (list == null) return;
        list.gameObject.SetActive(board != null && board.Count > 0);
        if (board == null) return;
        int total = R0926RelaySession.Team != null ? R0926RelaySession.Team["total"].AsInt : 0;
        foreach (var b in board.Children)
        {
            var g = Make(boardTpl, list);
            int rank = b["rank"].AsInt;
            Set(g, "Rank", rank > 0 ? rank + "등" : "-");
            Set(g, "Name", b["name"] + (b["team_id"].AsInt == mine ? "  <color=#E8BF4F>우리 팀</color>" : ""));
            string sub = b["status"] == "done" ? "완주 · " + Dur(b["elapsed_s"].AsInt) : b["status"] == "ready" ? "출발 대기" : $"통과 {b["done"].AsInt}/{total}";
            Set(g, "Sub", sub);
        }
    }

    private IEnumerator Skip(int pid)
    {
        long code = 0; JSONNode j = null;
        yield return R0926RelaySession.Call("POST", "/api/relay/team/" + R0926RelaySession.TeamId + "/skip", new JSONObject { ["point_id"] = pid }, (c, r) => { code = c; j = r; });
        if (code == 200) Toast("안 온 팀원을 빼고 넘어갔어요", 2.5f);
        else Toast(R0926RelaySession.Say(R0926RelaySession.Code(j), j));
    }

    // ── 완주 ──
    private void DrawDone()
    {
        var t = R0926RelaySession.Team;
        var c = t["course"];
        bool race = c["play_mode"] == "race";
        if (dTitle != null) dTitle.text = race && t["rank"].AsInt > 0 ? t["rank"].AsInt + "등으로 완주했어요!" : "모든 지점을 통과했어요!";
        if (dSub != null) dSub.text = Join(" · ", t["name"], c["title"], t["elapsed_s"].AsInt > 0 ? "걸린 시간 " + Dur(t["elapsed_s"].AsInt) : "");
        Clear(dPrize);
        if (dPrize != null)
        {
            var p = t["prize"];
            if (p != null && p.Tag == JSONNodeType.Object)
            {
                var g = Make(prizeTpl, dPrize);
                int rank = p["rank"].AsInt;
                Set(g, "Label", rank > 0 ? rank + "등 상품" : "완주 상품");
                Set(g, "Title", p["title"]);
                Set(g, "Detail", p["detail"]);
                Set(g, "Provider", string.IsNullOrEmpty(p["provider"]) ? "" : "제공 " + p["provider"]);
            }
            dPrize.gameObject.SetActive(dPrize.childCount > 0);
        }
        if (dBoardHead != null) dBoardHead.SetActive(race);
        Board(dBoard, race ? t["board"] : null, t["id"].AsInt);
    }

    // ── 시간 · 잠금 ──
    private void Clock()
    {
        var t = R0926RelaySession.Team;
        if (t == null) return;
        string st = t["status"];
        var c = t["course"];
        if ((st == "forming" || st == "ready") && lInfo != null)
        {
            bool race = c["play_mode"] == "race";
            bool leader = t["leader"].AsBool;
            string s;
            if (R0926RelaySession.MyStatus == "pending") s = "팀장 수락을 기다리고 있어요";
            else if (race)
            {
                var at = ParseIso(c["race_start_at"]);
                string when = at.HasValue ? at.Value.ToLocalTime().ToString("HH:mm") : "";
                int left = at.HasValue ? (int)Math.Max(0, (at.Value - DateTime.UtcNow).TotalSeconds) : 0;
                s = st == "ready" ? $"출발 준비 완료 — {when}에 모든 팀이 함께 출발해요 · 남은 시간 {Dur(left)}"
                  : leader ? $"대회 — {when}에 모든 팀이 함께 출발해요. 팀원이 모이면 「출발 준비 완료」를 눌러 주세요"
                  : $"대회 — {when}에 함께 출발해요. 팀장이 준비를 마치면 시작돼요";
            }
            else s = leader ? "팀원이 다 모이면 「출발하기」를 눌러 주세요 · 출발한 뒤에는 새로 들어올 수 없어요" : "팀장이 출발하면 시작돼요";
            s += "\n플레이 가능 시간 " + c["hours_text"];
            lInfo.text = s;
        }
        if (st == "playing" && pProgress != null)
        {
            var sa = ParseIso(t["started_at"]);
            int el = sa.HasValue ? (int)Math.Max(0, (DateTime.UtcNow - sa.Value).TotalSeconds) : 0;
            pProgress.text = $"통과 {t["done"].AsInt} / {t["total"].AsInt}   ·   진행 {Dur(el)}";
        }
    }

    private void Lock()
    {
        if (lockCover == null) return;
        bool on = Current() == View.Play && R0926RelaySession.Locked;
        if (on)
        {
            bool moving = R0926RelaySession.Moving;
            if (lockIcon != null) lockIcon.sprite = moving ? carSprite : clockSprite;
            if (lockTitle != null) lockTitle.text = moving ? "이동 중에는 게임 화면이 잠겨요" : "지금은 플레이 시간이 아니에요";
            if (lockSub != null)
                lockSub.text = moving ? $"시속 {Mathf.RoundToInt(R0926RelaySession.SpeedKmh)}km 로 움직이고 있어요\n멈추면 다시 열려요 — 차에서 내려 걸어서 인증해 주세요\n(앱의 다른 화면은 그대로 쓸 수 있어요)"
                                      : "플레이 가능 시간 " + R0926RelaySession.Course["hours_text"] + "\n이 시간에 다시 만나요";
        }
        if (lockCover.gameObject.activeSelf != on) lockCover.gameObject.SetActive(on);
        lockCover.alpha = on ? 1f : 0f;
        lockCover.blocksRaycasts = on;
    }

    private static DateTime? ParseIso(string s)
    {
        if (string.IsNullOrEmpty(s)) return null;
        if (DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d)) return d;
        return null;
    }

    private static string Dur(int s)
    {
        if (s <= 0) return "0:00";
        int h = s / 3600, m = s / 60 % 60, sec = s % 60;
        return h > 0 ? $"{h}:{m:00}:{sec:00}" : $"{m}:{sec:00}";
    }

    private static string Join(string sep, params string[] parts)
    {
        var l = new List<string>();
        foreach (var p in parts) if (!string.IsNullOrEmpty(p)) l.Add(p);
        return string.Join(sep, l);
    }

    public void Toast(string s, float secs = 3f)
    {
        if (toast == null || !isActiveAndEnabled) { R0926RelayQuiz.I?.Notice(s, secs); return; }
        if (toastCo != null) StopCoroutine(toastCo);
        toastCo = StartCoroutine(ToastCo(s, secs));
    }

    private IEnumerator ToastCo(string s, float secs)
    {
        toast.text = s;
        toast.transform.parent.gameObject.SetActive(true);
        toast.transform.parent.SetAsLastSibling();
        yield return new WaitForSecondsRealtime(secs);
        toast.transform.parent.gameObject.SetActive(false);
        toastCo = null;
    }

#if UNITY_EDITOR
    public string EditorView => Current().ToString();
    public void EditorLookup(string code) => StartCoroutine(Lookup(code));
    public void EditorPrimary() => Primary();
    public void EditorNoticeOk() => nOk?.onClick.Invoke();
    public bool EditorNoticeShowing => noticeSheet != null && noticeSheet.activeSelf;
    public void EditorTeamName(string s) { if (teamNameInput != null) teamNameInput.text = s; }
    public void EditorStart() => StartTeam();
    public void EditorAccept(string uid) => StartCoroutine(MemberAct(uid, "accept"));
    public void EditorPickStart(int pid) { startPick = pid; DrawLobby(); }
    public void EditorScroll(float v) { if (scroll != null) scroll.verticalNormalizedPosition = v; }
    public bool EditorLocked => lockCover != null && lockCover.gameObject.activeSelf;
    public void EditorRender() => Render(false);
#endif
}
