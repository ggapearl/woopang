using System;
using System.Collections;
using SimpleJSON;
using UnityEngine;

/// <summary>
/// 릴레이 보물찾기 진행 상태 (2026-12-18) — 화면(R0926Relay · 추가 창 안)이 닫혀 있어도 AR 화면에서 게임이 이어지게
/// 늘 켜져 있는 캔버스의 R0926RelayTreasure 에서 돈다.
///  · 내 팀 번호는 기기에 적어 두어 앱을 다시 켜도 이어 간다
///  · 모으는 중 · 출발 대기엔 6초, 진행 중엔 5초마다 내 위치(속도 포함)를 보내고 팀 상태를 받는다 — 팀원 위치 · 인증 상태 · 대략 거리
///  · 시속 10km 가 넘으면 게임 화면을 잠근다(앱의 다른 화면은 그대로) · 플레이 시간 밖이면 잠금
///  · AR 보물 두 번 톡톡 → /ar → 문제 창(R0926RelayQuiz) → /answer — 팀원 모두가 맞혀야 통과
/// </summary>
public static class R0926RelaySession
{
    private const string TeamKey = "r0926_relay_team";
    public const float SpeedLock = 10f;

    public static int TeamId { get; private set; }
    public static JSONNode Team { get; private set; }
    public static JSONNode Course => Team != null ? Team["course"] : null;
    public static string Status => Team != null ? (string)Team["status"] : "";
    public static bool Playing => Status == "playing";
    public static float SpeedKmh { get; private set; }
    public static bool Moving => SpeedKmh > SpeedLock;
    public static bool InHours => Course == null || Course["in_hours"].AsBool;
    public static bool Locked => Playing && (Moving || !InHours);
    public static bool Busy { get; private set; }
    /// <summary>팀에서 내 자리 — in(팀원) · pending(수락 기다림) · "" (모름)</summary>
    public static string MyStatus
    {
        get
        {
            if (Team == null) return "";
            foreach (var m in Team["members"].Children) if (m["me"].AsBool) return m["status"];
            return "";
        }
    }

    /// <summary>팀 상태가 바뀌었다 (화면을 다시 그린다)</summary>
    public static event Action Changed;
    /// <summary>지점 하나를 통과했다 (point id, 이름) · 완주 (팀)</summary>
    public static event Action<int, string> PointPassed;
    public static event Action<JSONNode> Finished;

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 이 값이 0 이상이면 속도 대신 쓴다</summary>
    public static float EditorSpeedKmh = -1f;
#endif

    private static double lastLat, lastLon;
    private static float lastFixAt = -1f, nextPoll;
    private static bool polling;
    private static readonly System.Collections.Generic.HashSet<int> doneSeen = new System.Collections.Generic.HashSet<int>();
    private static bool finishedSeen;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset()
    {
        TeamId = 0; Team = null; SpeedKmh = 0; Busy = false; polling = false;
        lastFixAt = -1f; nextPoll = 0; doneSeen.Clear(); finishedSeen = false;
        Changed = null; PointPassed = null; Finished = null;
    }

    public static void LoadSaved()
    {
        if (TeamId == 0) TeamId = PlayerPrefs.GetInt(TeamKey, 0);
    }

    public static void SetTeam(JSONNode t, bool save = true)
    {
        int id = t != null ? t["id"].AsInt : 0;
        if (id != TeamId) { doneSeen.Clear(); finishedSeen = false; if (t != null) Seed(t); }
        TeamId = id;
        Team = t;
        if (save) { if (id > 0) PlayerPrefs.SetInt(TeamKey, id); else PlayerPrefs.DeleteKey(TeamKey); PlayerPrefs.Save(); }
        nextPoll = 0;
        Changed?.Invoke();
    }

    // 처음 받은 팀 — 이미 통과한 지점 · 완주는 '방금 통과'로 알리지 않는다
    private static void Seed(JSONNode t)
    {
        foreach (var p in t["points"].Children) if (p["state"] == "done") doneSeen.Add(p["id"].AsInt);
        finishedSeen = t["status"] == "done";
    }

    public static void Forget()
    {
        R0926RelayTreasure.I?.ClearAll();
        SetTeam(null);
    }

    private static void Take(JSONNode t)
    {
        if (t == null || t.Tag != JSONNodeType.Object) return;
        if (Team == null || Team["id"].AsInt != t["id"].AsInt) { SetTeam(t); return; }
        Team = t;
        foreach (var p in t["points"].Children)
        {
            int id = p["id"].AsInt;
            if (p["state"] == "done" && doneSeen.Add(id)) PointPassed?.Invoke(id, p["name"]);
        }
        if (t["status"] == "done" && !finishedSeen) { finishedSeen = true; Finished?.Invoke(t); }
        Changed?.Invoke();
    }

    // ── 위치 · 속도 ──
    public static bool Fix(out double lat, out double lon, out float acc)
    {
        if (!GeoHere.TryGet(out lat, out lon, out _, out acc)) return false;
        lat = Math.Round(lat, 6); lon = Math.Round(lon, 6);
        float now = Time.unscaledTime;
        if (lastFixAt < 0f) { lastLat = lat; lastLon = lon; lastFixAt = now; }
        else if (now - lastFixAt >= 2.5f)
        {
            double d = Dist(lastLat, lastLon, lat, lon);
            float kmh = (float)(d / (now - lastFixAt) * 3.6);
            SpeedKmh = Mathf.Lerp(SpeedKmh, kmh, 0.6f);   // 한 번 튄 값에 잠기지 않게 부드럽게
            lastLat = lat; lastLon = lon; lastFixAt = now;
        }
#if UNITY_EDITOR
        if (EditorSpeedKmh >= 0f) SpeedKmh = EditorSpeedKmh;
#endif
        return true;
    }

    public static double Dist(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371000.0;
        double p1 = lat1 * Math.PI / 180, p2 = lat2 * Math.PI / 180, dp = p2 - p1, dl = (lon2 - lon1) * Math.PI / 180;
        double a = Math.Sin(dp / 2) * Math.Sin(dp / 2) + Math.Cos(p1) * Math.Cos(p2) * Math.Sin(dl / 2) * Math.Sin(dl / 2);
        return 2 * r * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    // ── 돌기 (R0926RelayTreasure.Update 가 부른다) ──
    public static void Tick(MonoBehaviour host)
    {
        LoadSaved();
        if (TeamId == 0 || polling || !R0926HuntApi.CanCall) return;
        if (Time.unscaledTime < nextPoll) return;
        string st = Status;
        if (Team != null && (st == "done" || st == "quit")) { nextPoll = Time.unscaledTime + 30f; return; }
        host.StartCoroutine(Poll());
    }

    private static IEnumerator Poll()
    {
        polling = true;
        nextPoll = Time.unscaledTime + (Playing ? 5f : 6f);
        int tid = TeamId;
        long code = 0; JSONNode j = null;
        bool fix = Fix(out double lat, out double lon, out float acc);
        if (Team != null && fix && (Playing || Status == "ready" || Status == "forming") && MyStatus == "in")
        {
            var b = new JSONObject(); b["lat"] = lat; b["lon"] = lon; b["acc"] = acc; b["speed_kmh"] = SpeedKmh;
            yield return R0926HuntApi.Post("/api/relay/team/" + tid + "/pos", b, (c, r) => { code = c; j = r; });
        }
        else yield return R0926HuntApi.Get("/api/relay/team/" + tid, (c, r) => { code = c; j = r; });
        polling = false;
        if (tid != TeamId) yield break;
        if (code == 200 && j != null) Take(j["team"]);
        else if (code == 403 || code == 404) { Forget(); }
        else nextPoll = Time.unscaledTime + 10f;
        R0926RelayTreasure.I?.Sync(Team, lat, lon, fix, Course != null ? Course["visible_m"].AsFloat : 30f);
    }

    /// <summary>지금 바로 다시 받기 (수락 · 출발 뒤)</summary>
    public static void PollSoon() => nextPoll = 0;

    // ── 부르기 ──
    public static IEnumerator Call(string method, string path, JSONNode body, Action<long, JSONNode> done)
    {
        Busy = true;
        long code = 0; JSONNode j = null;
        if (method == "GET") yield return R0926HuntApi.Get(path, (c, r) => { code = c; j = r; });
        else yield return R0926HuntApi.Post(path, body ?? new JSONObject(), (c, r) => { code = c; j = r; });
        Busy = false;
        if (j != null && j["team"] != null && j["team"].Tag == JSONNodeType.Object) Take(j["team"]);
        done?.Invoke(code, j);
    }

    /// <summary>AR 보물을 두 번 눌렀다 — 서버 인증 → 문제 (팀원 모두 각자)</summary>
    public static IEnumerator Ar(int pointId, Action<long, JSONNode> done)
    {
        if (!Fix(out double lat, out double lon, out float acc)) { done?.Invoke(0, null); yield break; }
        var b = new JSONObject();
        b["point_id"] = pointId; b["lat"] = lat; b["lon"] = lon; b["acc"] = acc; b["mock"] = false;
        b["device_id"] = SystemInfo.deviceUniqueIdentifier; b["speed_kmh"] = SpeedKmh;
        yield return Call("POST", "/api/relay/team/" + TeamId + "/ar", b, done);
    }

    public static IEnumerator Answer(int pointId, string answer, Action<long, JSONNode> done)
    {
        var b = new JSONObject();
        b["point_id"] = pointId; b["answer"] = answer; b["device_id"] = SystemInfo.deviceUniqueIdentifier; b["speed_kmh"] = SpeedKmh;
        yield return Call("POST", "/api/relay/team/" + TeamId + "/answer", b, done);
    }

    public static JSONNode Point(int id)
    {
        if (Team == null) return null;
        foreach (var p in Team["points"].Children) if (p["id"].AsInt == id) return p;
        return null;
    }

    /// <summary>서버 대답의 결과 코드 — result 가 있으면 그것, 없으면 error</summary>
    public static string Code(JSONNode j)
    {
        if (j == null) return "";
        string r = j["result"];
        return !string.IsNullOrEmpty(r) ? r : (string)j["error"];
    }

    /// <summary>결과 코드 → 짧은 안내 (서버 result · error)</summary>
    public static string Say(string code, JSONNode j = null)
    {
        switch (code)
        {
            case "moving": return "이동 중이에요 — 멈춰서 걸어서 인증해 주세요";
            case "closed_hours": return "지금은 플레이 시간이 아니에요" + (j != null && j["hours"] != null ? " (" + j["hours"] + ")" : "");
            case "too_far": return "조금만 더 가까이 — 약 " + (j != null ? j["remaining_m"].AsInt : 0) + "m";
            case "weak_gps": return "GPS 가 약해요 — 하늘이 트인 곳에서 다시 눌러 주세요";
            case "mock_location": return "위치를 바꾸는 앱이 켜져 있으면 인증할 수 없어요";
            case "teleport": return "위치가 너무 갑자기 바뀌었어요 — 잠시 뒤 다시";
            case "device_shared": return "이 기기는 다른 아이디가 이미 쓰고 있어요 — 한 사람 한 기기만 인증돼요";
            case "locked": return "아직 열리지 않은 지점이에요";
            case "not_playing": return "팀이 아직 출발하지 않았어요";
            case "need_ar": return "먼저 그 자리에서 AR 보물을 열어 주세요";
            case "wrong": return "정답이 아니에요" + (j != null && j["tries_left"] != null ? " — 남은 기회 " + j["tries_left"].AsInt + "번" : "");
            case "wait": return "잠시 뒤 다시 입력해 주세요" + (j != null && j["retry_s"] != null ? " (" + j["retry_s"].AsInt + "초)" : "");
            case "bad_code": return "코드 6자리를 넣어 주세요";
            case "not_found": return "코드를 찾지 못했어요 — 다시 확인해 주세요";
            case "started": return "이미 출발한 팀이에요 — 출발 뒤에는 들어갈 수 없어요";
            case "full": return "팀 인원이 다 찼어요";
            case "already_in_team": return "이 코스에서 이미 다른 팀에 있어요";
            case "race_started": return "대회가 이미 시작됐어요";
            case "not_open": return "아직 열리지 않은 코스예요";
            case "closed": return "끝난 코스예요";
            case "too_few": return "팀원이 " + (j != null ? j["need"].AsInt : 1) + "명 이상이어야 출발할 수 있어요";
            case "too_soon": return "첫 인증 10분 뒤부터 넘어갈 수 있어요";
            case "nobody_solved": return "적어도 한 명은 정답까지 마쳐야 넘어갈 수 있어요";
            case "need_more": return (j != null ? j["need"].AsInt : 1) + "명 이상이 정답까지 마쳐야 넘어갈 수 있어요";
            case "all_required": return "이 코스는 팀원 모두가 인증해야 통과예요";
            case "in_play": return "진행 중인 팀이 있어 순서 · 방식 · 통과 조건은 바꿀 수 없어요";
            case "not_leader": return "팀장만 할 수 있어요";
            case "login": return "로그인이 필요해요";
            case "device": return "기기 정보를 읽지 못했어요";
            default: return "잠시 뒤 다시 해 주세요";
        }
    }
}
