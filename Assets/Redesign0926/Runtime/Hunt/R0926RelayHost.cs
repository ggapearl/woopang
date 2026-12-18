using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 릴레이 보물찾기 주최하기 — 앱 관리자 (2026-12-18 대표님 「코스 만드는 건 운영자만」 · 우팡M 에서도 같은 것).
///  목록  — 만든 코스 · 코드 · 상태 · 팀 수 → 누르면 현황
///  현황  — 코스 코드(복사 · 참가자에게 나눠 줌) · 공개 / 비공개 / 끝내기 · 상품 카드 · 팀 현황(통과 수 · 순위 · 부정 의심)
///  만들기 · 고치기 — 제목 · 지역 · 환영 메세지 · 순서(자유 / 고리) · 방식(미션 / 대회 · 출발 시각) · 팀 인원 1~10 ·
///         통과 조건(팀원 모두 / 최소 N명 — 첫 인증 10분 뒤 팀장이 안 온 팀원을 빼고 넘어가기, 게임 시작 전에만 바꿈) ·
///         플레이 시간(안전 잠금) · 상품(대회는 등수) · 지점(현재 위치로 추가 · 힌트 · 이야기 · 주관식 문제 · 정답)
/// 서버 /api/relay/admin/* — 관리자 아이디(HUNT_ADMIN_USER_IDS)만.
/// </summary>
public class R0926RelayHost : MonoBehaviour
{
    [SerializeField] private R0926SubPages pages;
    [SerializeField] private RectTransform page;
    [SerializeField] private ScrollRect scroll;
    [SerializeField] private Text toast;
    [Header("목록")]
    [SerializeField] private GameObject listBox;
    [SerializeField] private Button newButton;
    [SerializeField] private RectTransform courseList;
    [SerializeField] private GameObject courseTpl;
    [SerializeField] private Text listEmpty;
    [Header("현황")]
    [SerializeField] private GameObject detailBox;
    [SerializeField] private Text dTitle;
    [SerializeField] private Text dSub;
    [SerializeField] private Text dCode;
    [SerializeField] private Button dCopy;
    [SerializeField] private Button dLive;
    [SerializeField] private Button dDraft;
    [SerializeField] private Button dEnd;
    [SerializeField] private Button dEdit;
    [SerializeField] private RectTransform dPrizes;
    [SerializeField] private GameObject prizeTpl;
    [SerializeField] private Text dTeamsHead;
    [SerializeField] private RectTransform dTeams;
    [SerializeField] private GameObject teamTpl;
    [SerializeField] private Text dPoints;
    [Header("만들기 · 고치기")]
    [SerializeField] private GameObject formBox;
    [SerializeField] private Text fHead;
    [SerializeField] private InputField fTitle, fRegion, fWelcome, fProvider, fTeamMin, fTeamMax, fFrom, fTo, fRace;
    [SerializeField] private Button orderFree, orderRing, modeMission, modeRace;
    [SerializeField] private GameObject raceRow;
    [Tooltip("통과 조건 — 팀원 모두 / 최소 인원(첫 인증 10분 뒤 팀장이 안 온 팀원을 빼고 넘어가기)")]
    [SerializeField] private Button passAll, passSome;
    [SerializeField] private GameObject passMinRow;
    [SerializeField] private InputField fPassMin;
    [SerializeField] private Button rivalOn, rivalOff;    // 경쟁팀 소식 알림 — 보냄 / 안 보냄 (12-18 대표님 「게임 시작 전에 관리자가 선택」)
    [SerializeField] private RectTransform fPrizes;
    [SerializeField] private GameObject fPrizeTpl;
    [SerializeField] private Button addPrize;
    [SerializeField] private RectTransform fPoints;
    [SerializeField] private GameObject fPointTpl;
    [SerializeField] private Button addPoint;
    [SerializeField] private Button save;
    [SerializeField] private Text saveLabel;
    [SerializeField] private Button cancel;

    private static readonly Color Gold = new Color(0.910f, 0.749f, 0.310f, 1f);
    private static readonly Color GoldDark = new Color(0.102f, 0.078f, 0.020f, 1f);
    private static readonly Color Ink = new Color(0.953f, 0.961f, 0.965f, 1f);
    private static readonly Color Off = new Color(1f, 1f, 1f, 0.08f);
    private static readonly Color Green = new Color(0.36f, 0.80f, 0.55f, 1f);

    private enum View { List, Detail, Form }
    private View view = View.List;
    private JSONNode items;
    private JSONNode course;          // 현황 · 고치는 코스 (새로 만들면 null)
    private bool ring, race, passAllOn, rivalPush = true, busy;
    private readonly Dictionary<GameObject, PointPos> pos = new Dictionary<GameObject, PointPos>();
    private Coroutine toastCo;

    private class PointPos { public int id; public double lat, lon; }

    private void Awake()
    {
        if (newButton != null) newButton.onClick.AddListener(() => Form(null));
        if (dCopy != null) dCopy.onClick.AddListener(() => { if (course != null) { GUIUtility.systemCopyBuffer = course["code"]; Toast("코스 코드를 복사했어요"); } });
        if (dLive != null) dLive.onClick.AddListener(() => StartCoroutine(SetStatus("live")));
        if (dDraft != null) dDraft.onClick.AddListener(() => StartCoroutine(SetStatus("draft")));
        if (dEnd != null) dEnd.onClick.AddListener(() => StartCoroutine(SetStatus("ended")));
        if (dEdit != null) dEdit.onClick.AddListener(() => Form(course));
        if (orderFree != null) orderFree.onClick.AddListener(() => { ring = false; Segs(); });
        if (orderRing != null) orderRing.onClick.AddListener(() => { ring = true; Segs(); });
        if (modeMission != null) modeMission.onClick.AddListener(() => { race = false; Segs(); });
        if (modeRace != null) modeRace.onClick.AddListener(() => { race = true; Segs(); });
        if (passAll != null) passAll.onClick.AddListener(() => { passAllOn = true; Segs(); });
        if (passSome != null) passSome.onClick.AddListener(() => { passAllOn = false; Segs(); });
        if (rivalOn != null) rivalOn.onClick.AddListener(() => { rivalPush = true; Segs(); });
        if (rivalOff != null) rivalOff.onClick.AddListener(() => { rivalPush = false; Segs(); });
        if (addPrize != null) addPrize.onClick.AddListener(() => AddPrize(null));
        if (addPoint != null) addPoint.onClick.AddListener(AddHere);
        if (save != null) save.onClick.AddListener(() => StartCoroutine(Save()));
        if (cancel != null) cancel.onClick.AddListener(() => Show(course != null ? View.Detail : View.List));
        foreach (var t in new[] { courseTpl, prizeTpl, teamTpl, fPrizeTpl, fPointTpl }) if (t != null) t.SetActive(false);
    }

    /// <summary>쪽이 열렸다 (R0926Relay 의 「주최하기」)</summary>
    public void Opened()
    {
        course = null;
        Show(View.List);
        StartCoroutine(LoadList());
    }

    private void Show(View v)
    {
        view = v;
        if (listBox != null) listBox.SetActive(v == View.List);
        if (detailBox != null) detailBox.SetActive(v == View.Detail);
        if (formBox != null) formBox.SetActive(v == View.Form);
        if (scroll != null) { Canvas.ForceUpdateCanvases(); scroll.verticalNormalizedPosition = 1f; }
    }

    private static string Q()
    {
#if UNITY_EDITOR
        if (!string.IsNullOrEmpty(R0926HuntApi.EditorTestUser)) return "?test=1";   // 플레이 시험 — 시험 코스만
#endif
        return "";
    }

    // ── 목록 ──
    private IEnumerator LoadList()
    {
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/relay/admin/courses" + Q(), (c, r) => { code = c; j = r; });
        if (code != 200 || j == null) { Toast(code == 401 || code == 403 ? "관리자만 주최할 수 있어요" : "목록을 불러오지 못했어요"); yield break; }
        items = j["items"];
        DrawList();
    }

    private void DrawList()
    {
        Clear(courseList);
        int n = 0;
        if (items != null)
            foreach (var c in items.Children)
            {
                n++;
                var g = Make(courseTpl, courseList);
                Set(g, "Texts/Title", c["title"]);
                Set(g, "Texts/Sub", Join(" · ", "코드 " + c["code"], c["region"], Mode(c), "지점 " + c["points_count"].AsInt + "곳", "팀 " + c["teams"].Count));
                Badge(g, c["status"]);
                int id = c["id"].AsInt;
                g.GetComponent<Button>()?.onClick.AddListener(() => StartCoroutine(LoadCourse(id)));
            }
        if (listEmpty != null) listEmpty.gameObject.SetActive(n == 0);
    }

    private static string Mode(JSONNode c) => (c["order_mode"] == "ring" ? "고리 순서" : "자유 순서") + " · " + (c["play_mode"] == "race" ? "대회" : "미션 수행");
    private static bool RivalOff(JSONNode c) => c != null && c["rival_push"].IsBoolean && !c["rival_push"].AsBool;
    private static string Pass(JSONNode c) => c["pass_rule"] == "all" ? "팀원 모두 인증" : "최소 " + Mathf.Max(1, c["pass_min"].AsInt) + "명 인증";

    private static void Badge(GameObject g, string st)
    {
        var b = g.transform.Find("Badge");
        if (b == null) return;
        var img = b.GetComponent<Image>();
        var t = b.Find("Text")?.GetComponent<Text>();
        if (t != null) t.text = st == "live" ? "공개 중" : st == "ended" ? "끝남" : "준비 중";
        if (img != null) img.color = st == "live" ? Green : st == "ended" ? new Color(1, 1, 1, 0.12f) : Gold;
        if (t != null) t.color = st == "ended" ? Ink : GoldDark;
    }

    // ── 현황 ──
    private IEnumerator LoadCourse(int id)
    {
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/relay/admin/courses/" + id, (c, r) => { code = c; j = r; });
        if (code != 200 || j == null) { Toast("코스를 불러오지 못했어요"); yield break; }
        course = j["course"];
        DrawDetail();
        Show(View.Detail);
    }

    private void DrawDetail()
    {
        var c = course;
        if (dTitle != null) dTitle.text = c["title"];
        if (dSub != null)
        {
            string race = c["play_mode"] == "race" && !string.IsNullOrEmpty(c["race_start_at"]) ? "출발 " + Local(c["race_start_at"]) : "";
            dSub.text = Join(" · ", c["region"], Mode(c), "팀 " + c["team_min"].AsInt + "~" + c["team_max"].AsInt + "명", Pass(c),
                             RivalOff(c) ? "경쟁팀 알림 안 보냄" : "", "플레이 " + c["hours_from"] + "~" + c["hours_to"], race);
        }
        if (dCode != null) dCode.text = c["code"];
        string st = c["status"];
        if (dLive != null) dLive.gameObject.SetActive(st != "live");
        if (dDraft != null) dDraft.gameObject.SetActive(st == "live");
        if (dEnd != null) dEnd.gameObject.SetActive(st != "ended");
        Clear(dPrizes);
        foreach (var p in c["prizes"].Children)
        {
            var g = Make(prizeTpl, dPrizes);
            int rank = p["rank"].AsInt;
            Set(g, "Label", rank > 0 ? rank + "등 상품" : c["play_mode"] == "race" ? "완주한 모든 팀" : "완주 상품");
            Set(g, "Title", p["title"]);
            Set(g, "Detail", p["detail"]);
            Set(g, "Provider", string.IsNullOrEmpty(c["provider"]) ? "" : "제공 " + c["provider"]);
        }
        if (dPrizes != null) dPrizes.gameObject.SetActive(dPrizes.childCount > 0);
        int total = c["points"].Count;
        Clear(dTeams);
        foreach (var t in c["teams"].Children)
        {
            var g = Make(teamTpl, dTeams);
            string ts = t["status"];
            string state = ts == "forming" ? "모으는 중" : ts == "ready" ? "출발 대기" : ts == "playing" ? "진행 중" : ts == "done" ? (t["rank"].AsInt > 0 && c["play_mode"] == "race" ? t["rank"].AsInt + "등 완주" : "완주") : ts;
            Set(g, "Texts/Name", t["name"] + "  <color=#8C959D>" + t["code"] + "</color>");
            Set(g, "Texts/Sub", Join(" · ", state, "팀장 " + t["leader_name"], "팀원 " + t["members"].AsInt + "명" + (t["pending"].AsInt > 0 ? $" (요청 {t["pending"].AsInt})" : ""),
                                     "통과 " + t["done"].AsInt + "/" + total, t["flags"].AsInt > 0 ? $"<color=#FF8585>부정 의심 {t["flags"].AsInt}</color>" : ""));
        }
        if (dTeamsHead != null) dTeamsHead.text = c["teams"].Count > 0 ? $"참가 팀 {c["teams"].Count}" : "참가 팀 — 아직 없어요";
        if (dPoints != null)
        {
            var sb = new System.Text.StringBuilder();
            foreach (var p in c["points"].Children)
            {
                if (!p["active"].AsBool) continue;
                sb.Append(sb.Length > 0 ? "\n" : "").Append(p["seq"].AsInt).Append(". ").Append((string)p["name"]);
                if (!string.IsNullOrEmpty(p["quiz_q"])) sb.Append("\n   <color=#8C959D>문제 · ").Append((string)p["quiz_q"]).Append(" → ").Append((string)p["quiz_a"]).Append("</color>");
            }
            dPoints.text = sb.ToString();
        }
    }

    private IEnumerator SetStatus(string st)
    {
        if (course == null || busy) yield break;
        busy = true;
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/relay/admin/courses/" + course["id"].AsInt + "/status", new JSONObject { ["status"] = st }, (c, r) => { code = c; j = r; });
        busy = false;
        if (code == 200 && j != null && j["ok"].AsBool)
        {
            course = j["course"];
            DrawDetail();
            Toast(st == "live" ? "공개했어요 — 코스 코드를 참가자에게 나눠 주세요" : st == "ended" ? "코스를 끝냈어요" : "비공개로 돌렸어요");
            StartCoroutine(LoadList());
        }
        else Toast("바꾸지 못했어요");
    }

    // ── 만들기 · 고치기 ──
    private void Form(JSONNode c)
    {
        course = c;
        if (fHead != null) fHead.text = c == null ? "새 릴레이 코스" : "코스 고치기";
        Put(fTitle, c != null ? (string)c["title"] : "");
        Put(fRegion, c != null ? (string)c["region"] : "");
        Put(fWelcome, c != null ? (string)c["welcome"] : "");
        Put(fProvider, c != null ? (string)c["provider"] : "");
        Put(fTeamMin, c != null ? c["team_min"].AsInt.ToString() : "1");
        Put(fTeamMax, c != null ? c["team_max"].AsInt.ToString() : "4");
        Put(fFrom, c != null ? (string)c["hours_from"] : "09:00");
        Put(fTo, c != null ? (string)c["hours_to"] : "18:00");
        Put(fRace, c != null && !string.IsNullOrEmpty(c["race_start_at"]) ? Local(c["race_start_at"], true) : "");
        ring = c != null && c["order_mode"] == "ring";
        race = c != null && c["play_mode"] == "race";
        passAllOn = c != null && c["pass_rule"] == "all";
        Put(fPassMin, c != null ? Mathf.Max(1, c["pass_min"].AsInt).ToString() : "1");
        rivalPush = !RivalOff(c);   // 없으면(예전 서버) 보냄
        Clear(fPrizes);
        Clear(fPoints);
        pos.Clear();
        if (c != null)
        {
            foreach (var p in c["prizes"].Children) AddPrize(p);
            foreach (var p in c["points"].Children) if (p["active"].AsBool) AddPoint(p, p["lat"].AsDouble, p["lon"].AsDouble);
        }
        else AddPrize(null);
        Segs();
        Show(View.Form);
        StartCoroutine(Relabel());
    }

    // 꺼져 있던 칸에 넣은 글은 보이는 범위가 0 폭으로 잡혀 첫 글자만(한글은 아무것도) 보인다 — 자리가 잡힌 뒤 다시 그린다
    private IEnumerator Relabel()
    {
        yield return null;
        Canvas.ForceUpdateCanvases();
        if (formBox != null) foreach (var f in formBox.GetComponentsInChildren<InputField>(true)) f.ForceLabelUpdate();
    }

    private void Segs()
    {
        Seg(orderFree, !ring); Seg(orderRing, ring);
        Seg(modeMission, !race); Seg(modeRace, race);
        Seg(passAll, passAllOn); Seg(passSome, !passAllOn);
        Seg(rivalOn, rivalPush); Seg(rivalOff, !rivalPush);
        if (raceRow != null) raceRow.SetActive(race);
        if (passMinRow != null) passMinRow.SetActive(!passAllOn);
        if (fPrizes != null)
            foreach (Transform r in fPrizes)
            {
                var rk = r.Find("Rank");
                if (rk != null) rk.gameObject.SetActive(race);
            }
    }

    private static void Seg(Button b, bool on)
    {
        if (b == null) return;
        var img = b.GetComponent<Image>();
        if (img != null) img.color = on ? Gold : Off;
        var t = b.GetComponentInChildren<Text>();
        if (t != null) t.color = on ? GoldDark : Ink;
    }

    private void AddPrize(JSONNode p)
    {
        var g = Make(fPrizeTpl, fPrizes);
        if (g == null) return;
        Put(In(g, "Rank"), p != null && p["rank"].AsInt > 0 ? p["rank"].AsInt.ToString() : "");
        Put(In(g, "Title"), p != null ? (string)p["title"] : "");
        Put(In(g, "Detail"), p != null ? (string)p["detail"] : "");
        var rk = g.transform.Find("Rank");
        if (rk != null) rk.gameObject.SetActive(race);
        g.transform.Find("Remove")?.GetComponent<Button>()?.onClick.AddListener(() => Destroy(g));
    }

    private void AddHere()
    {
        if (!GeoHere.TryGet(out double lat, out double lon, out _, out float acc)) { Toast("현재 위치를 알 수 없어요 — GPS 를 켜 주세요"); return; }
        AddPoint(null, lat, lon);
        Toast($"지금 자리를 지점으로 넣었어요 (오차 약 {Mathf.RoundToInt(acc)}m)");
    }

    private void AddPoint(JSONNode p, double lat, double lon)
    {
        var g = Make(fPointTpl, fPoints);
        if (g == null) return;
        pos[g] = new PointPos { id = p != null ? p["id"].AsInt : 0, lat = lat, lon = lon };
        Put(In(g, "Name"), p != null ? (string)p["name"] : "");
        Put(In(g, "Hint"), p != null ? (string)p["hint"] : "");
        Put(In(g, "Story"), p != null ? (string)p["story"] : "");
        Put(In(g, "QuizQ"), p != null ? (string)p["quiz_q"] : "");
        Put(In(g, "QuizA"), p != null ? (string)p["quiz_a"] : "");
        Coord(g);
        g.transform.Find("Head/Here")?.GetComponent<Button>()?.onClick.AddListener(() =>
        {
            if (!GeoHere.TryGet(out double la, out double lo, out _, out _)) { Toast("현재 위치를 알 수 없어요"); return; }
            pos[g].lat = la; pos[g].lon = lo; Coord(g); Toast("지점 자리를 지금 위치로 옮겼어요");
        });
        g.transform.Find("Head/Remove")?.GetComponent<Button>()?.onClick.AddListener(() => { pos.Remove(g); Destroy(g); StartCoroutine(Renumber()); });
        StartCoroutine(Renumber());
    }

    private void Coord(GameObject g)
    {
        var p = pos[g];
        Set(g, "Head/Coord", p.lat.ToString("F5") + ", " + p.lon.ToString("F5"));
    }

    private IEnumerator Renumber()
    {
        yield return null;
        int k = 0;
        foreach (Transform r in fPoints) if (r.gameObject.activeSelf) Set(r.gameObject, "Head/Num", "지점 " + (++k));
    }

    private IEnumerator Save()
    {
        if (busy) yield break;
        var b = new JSONObject();
        if (course != null) b["id"] = course["id"].AsInt;
        b["title"] = Val(fTitle); b["region"] = Val(fRegion); b["welcome"] = Val(fWelcome); b["provider"] = Val(fProvider);
        b["order_mode"] = ring ? "ring" : "free"; b["play_mode"] = race ? "race" : "mission";
        b["team_min"] = Num(fTeamMin, 1); b["team_max"] = Num(fTeamMax, 10);
        b["pass_rule"] = passAllOn ? "all" : "some"; b["pass_min"] = Mathf.Clamp(Num(fPassMin, 1), 1, 10);
        b["rival_push"] = rivalPush;
        b["hours_from"] = Val(fFrom); b["hours_to"] = Val(fTo);
        if (race) b["race_start_at"] = Val(fRace).Replace(' ', 'T');
        var prizes = new JSONArray();
        foreach (Transform r in fPrizes)
        {
            if (!r.gameObject.activeSelf) continue;
            string t = Val(In(r.gameObject, "Title"));
            if (t.Length == 0) continue;
            var o = new JSONObject { ["title"] = t, ["detail"] = Val(In(r.gameObject, "Detail")) };
            int rank = Num(In(r.gameObject, "Rank"), 0);
            if (race && rank > 0) o["rank"] = rank;
            prizes.Add(o);
        }
        b["prizes"] = prizes;
        var pts = new JSONArray();
        foreach (Transform r in fPoints)
        {
            if (!r.gameObject.activeSelf || !pos.TryGetValue(r.gameObject, out var p)) continue;
            var o = new JSONObject
            {
                ["name"] = Val(In(r.gameObject, "Name")), ["lat"] = p.lat, ["lon"] = p.lon, ["hint"] = Val(In(r.gameObject, "Hint")),
                ["story"] = Val(In(r.gameObject, "Story")), ["quiz_q"] = Val(In(r.gameObject, "QuizQ")), ["quiz_a"] = Val(In(r.gameObject, "QuizA")),
            };
            if (p.id > 0) o["id"] = p.id;
            pts.Add(o);
        }
        b["points"] = pts;
        if (Val(fTitle).Length == 0) { Toast("코스 제목을 넣어 주세요"); yield break; }
        if (pts.Count == 0) { Toast("지점을 한 곳 이상 넣어 주세요"); yield break; }
        busy = true;
        if (saveLabel != null) saveLabel.text = "저장하는 중…";
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/relay/admin/courses", b, (c, r) => { code = c; j = r; });
        busy = false;
        if (saveLabel != null) saveLabel.text = "저장";
        if (code == 200 && j != null && j["ok"].AsBool)
        {
            course = j["course"];
            DrawDetail();
            Show(View.Detail);
            Toast("저장했어요 — 「공개하기」를 누르면 코스 코드로 참가할 수 있어요", 3.5f);
            StartCoroutine(LoadList());
        }
        else
        {
            string e = j != null ? (string)j["error"] : "";
            int k = j != null ? j["index"].AsInt + 1 : 0;
            Toast(e == "point" ? $"지점 {k} — 이름과 자리를 확인해 주세요" : e == "quiz_answer" ? $"지점 {k} — 문제의 정답을 넣어 주세요"
                : e == "race_time" ? "대회는 함께 출발할 시각을 넣어 주세요 (예: 2026-12-20 10:00)" : e == "in_play" ? "진행 중인 팀이 있어 순서 · 방식 · 통과 조건 · 경쟁팀 알림은 바꿀 수 없어요"
                : e == "title" ? "코스 제목을 넣어 주세요" : e == "no_points" ? "지점을 한 곳 이상 넣어 주세요" : "저장하지 못했어요");
        }
    }

    // ── 작은 도구 ──
    private static string Local(string iso, bool input = false)
    {
        if (!System.DateTime.TryParse(iso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d)) return "";
        var k = d.AddHours(9);   // 서버 · 코스는 한국 시각
        return input ? k.ToString("yyyy-MM-dd HH:mm") : k.ToString("M월 d일 HH:mm");
    }

    private static InputField In(GameObject g, string path)
    {
        var t = g != null ? g.transform.Find(path) : null;
        return t != null ? t.GetComponent<InputField>() : null;
    }

    private static void Put(InputField f, string s) { if (f != null) f.text = s ?? ""; }
    private static string Val(InputField f) => f != null ? f.text.Trim() : "";
    private static int Num(InputField f, int d) => int.TryParse(Val(f), out int v) ? v : d;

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

    private static void Set(GameObject g, string path, string s)
    {
        var t = g != null ? g.transform.Find(path)?.GetComponent<Text>() : null;
        if (t == null) return;
        t.text = s ?? "";
        t.gameObject.SetActive(!string.IsNullOrEmpty(s));
    }

    private static string Join(string sep, params string[] parts)
    {
        var l = new List<string>();
        foreach (var p in parts) if (!string.IsNullOrEmpty(p)) l.Add(p);
        return string.Join(sep, l);
    }

    private void Toast(string s, float secs = 2.5f)
    {
        if (toast == null) return;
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
    public string EditorView => view.ToString();
    public void EditorOpenCourse(int id) => StartCoroutine(LoadCourse(id));
    public void EditorForm(bool edit) => Form(edit ? course : null);
    public int EditorCourses => items != null ? items.Count : 0;
#endif
}
