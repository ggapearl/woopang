using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 가게 서버 호출 — /api/shop · /api/prepaid (server/shop · 흐름 documents/woopang_next_flow.html 10번).
/// 로그인 토큰을 붙여 JSON 으로 주고받는다. 응답 코드와 본문(못 읽으면 빈 객체)을 돌려준다 — 서버에 닿지 못하면 코드 0.
/// 「서비스 준비중」은 서버가 들고 있다(503 PREPARING) — 앱은 그 대답을 그대로 알림으로 보여 줄 뿐 스위치를 기억하지 않는다.
/// </summary>
public static class R0926ShopApi
{
    public static string PreparingText => L("서비스 준비중입니다", "Coming soon", "サービス準備中です", "服务筹备中", "Próximamente");
    public static string OfflineText => L("인터넷 연결을 확인해 주세요", "Check your internet connection", "インターネット接続を確認してください", "请检查网络连接", "Revisa tu conexión a internet");
    public static string RetryText => L("잠시 뒤 다시 해 주세요", "Please try again shortly", "しばらくしてからもう一度お試しください", "请稍后再试", "Inténtalo de nuevo en un momento");

#if UNITY_EDITOR
    /// <summary>
    /// 플레이 시험 — 이 값이 있으면 서버 대신 이 함수가 대답한다 (method, path, 보낸 본문 글 → (코드, 대답 글) · null 이면 진짜 서버로).
    /// 글로 주고받는다 — 에디터 쪽엔 SimpleJSON 과 이름이 같은 다른 dll(TextMateSharp)이 있어 시험 코드가 JSONNode 타입을 쓰지 못한다
    /// </summary>
    public static Func<string, string, string, KeyValuePair<long, string>?> EditorFake;
    /// <summary>플레이 시험이 본다 — 부른 순서대로 "GET /api/…"</summary>
    public static readonly List<string> EditorCalls = new List<string>();
#endif

    private static string Base => ApiConfig.MAIN_SERVER;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
#if UNITY_EDITOR
        EditorCalls.Clear();
#endif
    }

    public static bool LoggedIn => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn;

    public static IEnumerator Get(string path, Action<long, JSONNode> done, int timeout = 15) => Send("GET", path, null, done, timeout);

    public static IEnumerator Post(string path, JSONNode body, Action<long, JSONNode> done, int timeout = 15) => Send("POST", path, body ?? new JSONObject(), done, timeout);

    public static IEnumerator Delete(string path, JSONNode body, Action<long, JSONNode> done, int timeout = 15) => Send("DELETE", path, body ?? new JSONObject(), done, timeout);

    public static IEnumerator Put(string path, JSONNode body, Action<long, JSONNode> done, int timeout = 15) => Send("PUT", path, body ?? new JSONObject(), done, timeout);

    private static IEnumerator Send(string method, string path, JSONNode body, Action<long, JSONNode> done, int timeout)
    {
#if UNITY_EDITOR
        EditorCalls.Add(method + " " + path);
        if (EditorFake != null)
        {
            var fake = EditorFake(method, path, body != null ? body.ToString() : null);
            if (fake.HasValue)
            {
                yield return null;   // 진짜처럼 한 프레임 뒤에
                JSONNode fj = null;
                try { fj = JSON.Parse(fake.Value.Value ?? ""); }
                catch (Exception) { fj = null; }
                done?.Invoke(fake.Value.Key, fj ?? new JSONObject());
                yield break;
            }
        }
#endif
        using (var req = new UnityWebRequest(Base + path, method))
        {
            if (body != null)
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body.ToString()));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = timeout;
            LoginManager.ApplyAuth(req);
            yield return req.SendWebRequest();
            LoginManager.CheckUnauthorized(req);   // 401 이면 로그인이 살아 있는지 서버에 확인 — 죽었으면 다시 로그인하라고
            JSONNode j = null;
            try { j = JSON.Parse(req.downloadHandler != null ? req.downloadHandler.text : ""); }
            catch (Exception) { j = null; }
            long code = req.result == UnityWebRequest.Result.ConnectionError ? 0 : req.responseCode;
            done?.Invoke(code, j ?? new JSONObject());
        }
    }

    // ── 대답 읽기 ───────────────────────────────────────

    public static bool Ok(long code, JSONNode j) => code >= 200 && code < 300 && j != null && j["ok"].AsBool;

    public static bool Preparing(long code, JSONNode j) => code == 503 && j != null && j["error"].Value == "PREPARING";

    public static string Error(JSONNode j) => j != null ? j["error"].Value : "";

    /// <summary>실패를 알림으로 — 끊김 · 준비중 · 로그인 · 서버가 준 말 · 그 밖은 「잠시 뒤 다시」 (같은 말은 알림이 하나로 모은다)</summary>
    public static void Warn(long code, JSONNode j, string fallback = null)
    {
        if (code == 0) { Toast(OfflineText); return; }
        if (Preparing(code, j)) { Toast(PreparingText); return; }
        if (code == 401 || Error(j) == "login") { AskLogin(); return; }
        string msg = j != null ? j["message"].Value : "";
        Toast(!string.IsNullOrEmpty(msg) ? msg : (fallback ?? RetryText));
    }

    public static void Toast(string text)
    {
        if (!string.IsNullOrEmpty(text) && ToastManager.Instance != null) ToastManager.Instance.ShowWarning(text);
    }

    public static void Info(string text)
    {
        if (!string.IsNullOrEmpty(text) && ToastManager.Instance != null) ToastManager.Instance.ShowInfo(text);
    }

    /// <summary>앱 안 로그인 안내(지금과 같은 창) — 끝나면 하던 화면으로 (R0926ShopSheet 가 로그인 소식을 기다린다)</summary>
    public static void AskLogin()
    {
        if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
    }

    // ── 글 모양 ─────────────────────────────────────────

    private static readonly CultureInfo Num = CultureInfo.InvariantCulture;

    /// <summary>12,600원</summary>
    public static string Won(long v) => string.Format(L("{0}원", "₩{0}", "{0}ウォン", "{0}韩元", "₩{0}"), Comma(v));

    /// <summary>12,600 (원 없이)</summary>
    public static string Comma(long v) => v.ToString("#,0", Num);

    /// <summary>+500 (옵션 추가금 — 0 이면 빈 글)</summary>
    public static string Plus(long v) => v == 0 ? "" : (v > 0 ? "+" : "−") + Comma(Math.Abs(v));

    /// <summary>주문 열쇠 — 같은 주문을 두 번 눌러도 한 건만 (서버: 8~64자 영문·숫자·-_)</summary>
    public static string Idem() => Guid.NewGuid().ToString("N");

    /// <summary>서버 시각(ISO, 시간대 포함) → 이 휴대폰 시각. 못 읽으면 null</summary>
    public static DateTime? Time(string iso)
    {
        if (string.IsNullOrEmpty(iso)) return null;
        if (DateTimeOffset.TryParse(iso, Num, DateTimeStyles.AssumeUniversal, out var t)) return t.ToLocalTime().DateTime;
        return null;
    }

    /// <summary>14:20 — 못 읽으면 빈 글</summary>
    public static string Hm(string iso)
    {
        var t = Time(iso);
        return t.HasValue ? t.Value.ToString("HH:mm", Num) : "";
    }

    /// <summary>JSON 문자열 배열 → 목록</summary>
    public static List<string> Strings(JSONNode arr)
    {
        var list = new List<string>();
        if (arr == null || !arr.IsArray) return list;
        foreach (JSONNode s in arr.AsArray) if (!string.IsNullOrEmpty(s.Value)) list.Add(s.Value);
        return list;
    }

    private static readonly JSONArray NoArray = new JSONArray();

    /// <summary>글 — 없거나 null 이면 빈 글 (SimpleJSON 의 null 은 Value 가 "null" 이다)</summary>
    public static string Str(JSONNode n) => n == null ? "" : n.Value;

    /// <summary>배열 — 없거나 배열이 아니면 빈 배열 (없는 키에 AsArray 를 부르면 원본에 키가 생긴다)</summary>
    public static JSONArray Arr(JSONNode n) => n != null && n.IsArray ? n.AsArray : NoArray;

    /// <summary>객체인가 — null · 없는 키 · 다른 형은 아니다 (null 객체의 키를 읽으면 C# null 이 나온다)</summary>
    public static bool Obj(JSONNode n) => n != null && n.IsObject;

    /// <summary>메뉴 사진 기기 캐시 이름 — 주소 끝(가게 · 이름 · 크기)이 바뀌면 다른 사진이다</summary>
    public static string PhotoKey(string url)
    {
        if (string.IsNullOrEmpty(url)) return "";
        string tail = url;
        int at = url.IndexOf("/shop/img/", StringComparison.Ordinal);
        if (at >= 0) tail = url.Substring(at + "/shop/img/".Length);
        var sb = new StringBuilder("sp_");
        foreach (char c in tail) sb.Append(char.IsLetterOrDigit(c) || c == '.' || c == '-' ? c : '_');
        return sb.ToString();
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}
