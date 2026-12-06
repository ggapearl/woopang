using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 장소 공유 링크 — 12-01 대표님 「'근처장소' 모달 발생했을 경우에도(모달탭 말고) 해당 모달에서 좌측상단에 x표시, 우측상단에 공유 버튼 만들어서 해당 오브젝트를
/// 공유해서 링크로 보내줄 수 있도록 해줘. 그리고 링크를 통해 앱으로 이동햇을 경우에는 해당 거리와 가까이있지 않음에도 불구하고 더블탭으로 열린 상태의 모습이 보일 수 있도록 하자」.
///  · 보내기 — 근처 카드(R0926NearModal) 오른쪽 위 「공유」: 서버(/api/place/share)가 그 장소를 진짜 자료와 맞춰 woopang.com/p/&lt;토큰&gt; 과 보낼 글을 주면 시스템 공유 창으로.
///    로그인했으면 「○○님이 ○○동에서 발견한 장소 ‘장소’ - 우팡에서 함께해요♥」, 로그인 안 했으면 「○○동에서 발견한 장소 ‘장소’ - …」 (12-05 대표님 — 로그인 없이도 공유된다 ·
///    동네 이름은 서버가 장소 자리로 찾는다). 앱 언어(lang)를 보내면 글 · 카드 · 링크 화면이 그 언어로 (영어 · 일본어 · 중국어 · 스페인어)
///  · 받기 — woopang://place?t=&lt;토큰&gt; · https://woopang.com/p/&lt;토큰&gt;: R0926HuntPush 가 받아 덮인 창을 닫고 Show. 토큰을 풀고(/api/place/share/resolve · 로그인 없이)
///    그 장소 자료는 앱이 늘 받던 곳에서 다시 받는다 — 우팡 장소 /locations_detail · 가게 /api/stores/near · 교통 /api/nearby-facilities · 관광공사는 창이 열릴 때 상세를 받는다.
///    AR 에 떠 있으면 그 오브젝트의 창, 아니면(멀리) 대리 오브젝트(R0926PlaceInfo)에 채워 — 두 번 누른 것과 같은 창이 거리와 상관없이 열린다.
/// 서버: server/place_share.py
/// </summary>
public static class R0926PlaceLink
{
    /// <summary>공유할 장소 — 종류(pl 우팡 장소 · st 가게 · fac 교통 · tour 관광공사) · 번호 · 자리 (교통은 자리로 찾는다)</summary>
    public struct Ref
    {
        public string kind, id, svc;
        public double lat, lon;
        public bool hasPos;
    }

    /// <summary>링크를 푼 장소 — 이름 · 자리는 서버가 진짜 자료에서 가져온 값</summary>
    public sealed class Place
    {
        public string kind, id, name, svc, ctype, type, photo;
        public double lat, lon;
    }

    private const float HostWait = 10f;   // 앱을 막 켰을 때 — 장면에 창 연결을 가진 장소가 뜰 때까지
    private static bool sharing;

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 대신: 주소 → (응답 코드 · 본문) (에디터 쪽은 SimpleJSON 이름이 다른 꾸러미와 겹쳐 글로 넘긴다)</summary>
    public static Func<string, (long, string)> EditorGet;
    /// <summary>플레이 시험 — 공유 링크 만들기: 보낸 본문 JSON → (응답 코드 · 본문)</summary>
    public static Func<string, (long, string)> EditorShare;
    public static int EditorShared;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { sharing = false; EditorShared = 0; }
#endif

    public static bool Sharing => sharing;

    // ── 무엇을 공유하나 ───────────────────────────────────────

    /// <summary>목록 줄의 원본 자료(「근처 장소」)로 — 모르는 자료면 false</summary>
    public static bool FromData(object data, out Ref r)
    {
        r = default;
        switch (data)
        {
            case PlaceData p:
                r = new Ref { kind = "pl", id = p.id.ToString(CultureInfo.InvariantCulture) };
                return p.id > 0;
            case StoreData s:
                r = new Ref { kind = "st", id = s.id, lat = s.lat, lon = s.lon, hasPos = true };
                return !string.IsNullOrEmpty(s.id);
            case FacilityData f:
                r = new Ref { kind = "fac", id = f.type + ":" + f.name, lat = f.latitude, lon = f.longitude, hasPos = true };
                return !string.IsNullOrEmpty(f.type) && !string.IsNullOrEmpty(f.name);
            case TourPlaceData t:
                r = new Ref { kind = "tour", id = t.contentid, svc = t.stayOnly ? "kor" : "pet", lat = t.mapy, lon = t.mapx, hasPos = true };
                return !string.IsNullOrEmpty(t.contentid);
            case CachedPlaceData c:
                return FromCached(c, out r);
        }
        return false;
    }

    private static bool FromCached(CachedPlaceData c, out Ref r)
    {
        r = new Ref { lat = c.latitude, lon = c.longitude, hasPos = true };
        switch (c.sourceManager)
        {
            case "DataManager": r.kind = "pl"; r.id = c.rawId; break;
            case "TourAPI": r.kind = "tour"; r.id = c.rawId; break;
            case "Subway": r.kind = "fac"; r.id = "subway:" + c.displayName; break;
            case "Train": r.kind = "fac"; r.id = "train:" + c.displayName; break;
            case "Terminal": r.kind = "fac"; r.id = "terminal:" + c.displayName; break;
            default:
                if (c.rawId != null && c.rawId.StartsWith("st_")) { r.kind = "st"; r.id = c.rawId; break; }
                return false;
        }
        return !string.IsNullOrEmpty(r.id);
    }

    /// <summary>「발견한 장소」 — AR 물체의 열쇠(R0926NearModal.KeyOf: dm: · tour: · sub: · train: · term: · store:) · 그 물체의 Target 으로</summary>
    public static bool FromKey(string key, Target t, out Ref r)
    {
        r = default;
        if (string.IsNullOrEmpty(key)) return false;
        int colon = key.IndexOf(':');
        if (colon <= 0) return false;
        string prefix = key.Substring(0, colon), raw = key.Substring(colon + 1);
        if (string.IsNullOrEmpty(raw)) return false;
        bool pos = t != null && (t.gpsLatitude != 0 || t.gpsLongitude != 0);
        r = new Ref { lat = pos ? t.gpsLatitude : 0, lon = pos ? t.gpsLongitude : 0, hasPos = pos };
        switch (prefix)
        {
            case "dm": r.kind = "pl"; r.id = raw; return true;
            case "tour": r.kind = "tour"; r.id = raw; return true;   // 반려동물 여행인지 숙박인지는 서버가 차례로 찾아본다
            case "store": r.kind = "st"; r.id = raw; return true;
            case "sub": case "train": case "term":
                // 교통 열쇠 = 이름_위도_경도 (SubwayManager · TrainStationManager · TerminalManager)
                string name = FacilityName(raw, out double la, out double lo);
                if (string.IsNullOrEmpty(name)) return false;
                if (!r.hasPos) { r.lat = la; r.lon = lo; r.hasPos = la != 0 || lo != 0; }
                r.kind = "fac";
                r.id = (prefix == "sub" ? "subway" : prefix == "train" ? "train" : "terminal") + ":" + name;
                return r.hasPos;
        }
        return false;
    }

    private static string FacilityName(string raw, out double lat, out double lon)
    {
        lat = lon = 0;
        int b = raw.LastIndexOf('_');
        int a = b > 0 ? raw.LastIndexOf('_', b - 1) : -1;
        if (a <= 0) return null;
        double.TryParse(raw.Substring(a + 1, b - a - 1), NumberStyles.Float, CultureInfo.InvariantCulture, out lat);
        double.TryParse(raw.Substring(b + 1), NumberStyles.Float, CultureInfo.InvariantCulture, out lon);
        return raw.Substring(0, a);
    }

    // ── 보내기 ───────────────────────────────────────────────

    /// <summary>링크를 받아 시스템 공유 창으로 (카톡 · 문자 …). 로그인 안 했어도 된다 — 글에 「○○님이 발견한」만 빠진다 (서버가 정한다)</summary>
    public static IEnumerator Share(Ref r, string chooserTitle)
    {
        if (sharing) yield break;
        sharing = true;
        var body = new SimpleJSON.JSONObject();
        body["kind"] = r.kind;
        body["ref"] = r.id;
        if (r.hasPos) { body["lat"] = r.lat; body["lon"] = r.lon; }
        if (!string.IsNullOrEmpty(r.svc)) body["svc"] = r.svc;
        body["lang"] = R0926LocalizedText.Lang();   // 12-05 대표님 「디바이스 언어가 영어이면 영어버전으로 공유되도록」 — 보낼 글 · 미리보기 카드 · 링크 화면 언어
        long code = 0;
        string url = null, text = null;
        bool stub = false;
#if UNITY_EDITOR
        if (EditorShare != null)
        {
            stub = true;
            EditorShared++;
            yield return null;
            var x = EditorShare(body.ToString());
            code = x.Item1;
            var j = SimpleJSON.JSON.Parse(x.Item2 ?? "{}");
            url = j != null ? (string)j["url"] : null;
            text = j != null ? (string)j["text"] : null;
        }
#endif
        if (!stub)
            yield return R0926HuntApi.Post("/api/place/share", body, (c, j) =>
            {
                code = c;
                url = j != null ? (string)j["url"] : null;
                text = j != null ? (string)j["text"] : null;
            });
        sharing = false;
        if (code == 401) yield break;   // 로그인이 끊겼다 — 다시 로그인하라는 안내는 R0926HuntApi(CheckUnauthorized)가 띄운다
        if (code != 200 || string.IsNullOrEmpty(url))
        {
            Toast(false, code == 404
                ? R0926LocalizedText.Say("공유할 수 없는 장소예요", "This place can't be shared", "共有できない場所です", "无法分享此地点", "No se puede compartir este lugar")
                : R0926LocalizedText.Say("링크를 만들지 못했어요 — 잠시 뒤 다시 해 주세요", "Couldn't create the link — try again later", "リンクを作成できませんでした — 少し後でもう一度お試しください", "无法生成链接 — 请稍后再试", "No se pudo crear el enlace — inténtalo más tarde"));
            yield break;
        }
        if (R0926Share.Text(string.IsNullOrEmpty(text) ? url : text + "\n" + url, chooserTitle)) yield break;
        Toast(true, R0926LocalizedText.Say("링크를 복사했어요 — 붙여 넣어 보내 주세요", "Link copied — paste it to share", "リンクをコピーしました — 貼り付けて送ってください", "链接已复制 — 粘贴后发送即可", "Enlace copiado — pégalo para compartir"));
    }

    // ── 받기 ─────────────────────────────────────────────────

    /// <summary>장소 공유 링크에서 토큰(영문 · 숫자 · - _ 12~32자 — 서버 place_share._TOKEN 과 같다)을 꺼낸다</summary>
    public static bool TryParse(string url, out string token)
    {
        token = null;
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        string scheme = uri.Scheme.ToLowerInvariant(), host = uri.Host.ToLowerInvariant(), t = null;
        if (scheme == "woopang" && host == "place")
        {
            foreach (var part in (uri.Query ?? "").TrimStart('?').Split('&'))
                if (part.StartsWith("t=")) t = Uri.UnescapeDataString(part.Substring(2));
        }
        else if ((scheme == "https" || scheme == "http") && (host == "woopang.com" || host == "www.woopang.com") && uri.AbsolutePath.StartsWith("/p/"))
            t = uri.AbsolutePath.Substring("/p/".Length).TrimEnd('/');
        else return false;
        if (string.IsNullOrEmpty(t) || t.Length < 12 || t.Length > 32) return false;
        foreach (char ch in t)
            if (!((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-' || ch == '_')) return false;
        token = t;
        return true;
    }

    /// <summary>토큰 → 장소 (못 찾으면 place = null · 코드 404 = 없는 링크 / 지워진 장소)</summary>
    public static IEnumerator Resolve(string token, Action<long, Place> done)
    {
        long code = 0;
        string text = null;
        yield return Get(R0926HuntApi.Url("/api/place/share/resolve?t=" + Uri.EscapeDataString(token ?? "")), (c, s) => { code = c; text = s; });
        Place p = null;
        if (code == 200)
        {
            try
            {
                var j = JObject.Parse(text ?? "{}");
                p = new Place
                {
                    kind = (string)j["kind"], id = (string)j["ref"], name = (string)j["name"] ?? "",
                    svc = (string)j["svc"], ctype = (string)j["ctype"], type = (string)j["type"], photo = (string)j["photo"],
                    lat = j["lat"] != null && j["lat"].Type != JTokenType.Null ? (double)j["lat"] : 0,
                    lon = j["lon"] != null && j["lon"].Type != JTokenType.Null ? (double)j["lon"] : 0,
                };
                if (string.IsNullOrEmpty(p.kind) || string.IsNullOrEmpty(p.id)) p = null;
            }
            catch (Exception) { p = null; }
        }
        done?.Invoke(code, p);
    }

    /// <summary>그 장소의 자료 — 앱이 늘 받던 곳에서 다시 (R0926PlaceInfo.Fill 에 넣는 꼴). 못 받으면 null</summary>
    public static IEnumerator Fetch(Place p, Action<object> done)
    {
        object data = null;
        var inv = CultureInfo.InvariantCulture;
        switch (p.kind)
        {
            case "pl":
                yield return Get(ApiConfig.LOCATIONS_DETAIL + "?ids=" + Uri.EscapeDataString(p.id), (c, s) =>
                {
                    if (c != 200) return;
                    try
                    {
                        var list = JsonConvert.DeserializeObject<List<PlaceData>>(s ?? "[]");
                        if (list == null) return;
                        foreach (var x in list)
                        {
                            if (x == null || x.id.ToString(inv) != p.id) continue;
                            // DataManager.Adopt 와 같다 — 춤 모델(anim)은 정육면체가 아니라 그 모델로
                            if (x.category == "anim" && x.model_type == "cube" && !string.IsNullOrEmpty(x.model_url)) x.model_type = "custom";
                            data = x;
                            break;
                        }
                    }
                    catch (Exception) { }
                });
                break;
            case "st":
                yield return Get(string.Format(inv, "{0}?lat={1}&lon={2}&radius=80", ApiConfig.STORES_NEAR, p.lat, p.lon), (c, s) =>
                {
                    if (c != 200) return;
                    try
                    {
                        var res = JsonConvert.DeserializeObject<StoresResponse>(s ?? "{}");
                        if (res?.items != null) foreach (var x in res.items) if (x != null && x.id == p.id) { data = x; break; }
                    }
                    catch (Exception) { }
                });
                if (data == null) data = new StoreData { id = p.id, name = p.name, lat = p.lat, lon = p.lon, addr = "", category = "", upjong = "", floor = "", tel = "", source = "" };
                break;
            case "fac":
                string type = !string.IsNullOrEmpty(p.type) ? p.type : p.id.Split(':')[0];
                string fname = p.id.Contains(":") ? p.id.Substring(p.id.IndexOf(':') + 1) : p.name;
                yield return Get(string.Format(inv, "{0}?lat={1}&lon={2}&radius=150&type={3}", ApiConfig.NEARBY_FACILITIES, p.lat, p.lon, Uri.EscapeDataString(type)), (c, s) =>
                {
                    if (c != 200) return;
                    try
                    {
                        var list = JsonConvert.DeserializeObject<List<FacilityData>>(s ?? "[]");
                        if (list != null) foreach (var x in list) if (x != null && x.name == fname) { data = x; break; }
                    }
                    catch (Exception) { }
                });
                if (data == null) data = new FacilityData { type = type, name = fname, latitude = p.lat, longitude = p.lon };
                break;
            case "tour":
                var tp = new TourPlaceData
                {
                    contentid = p.id, contenttypeid = p.ctype, title = p.name, mapx = p.lon, mapy = p.lat, firstimage = p.photo,
                    stayOnly = p.svc == "kor", petFriendly = p.svc != "kor",
                };
                tp.imageUrls = string.IsNullOrEmpty(p.photo) ? new List<string>() : new List<string> { p.photo };   // 나머지 사진 · 소개는 창이 열릴 때 받는다 (InfoSource)
                data = tp;
                break;
        }
        done?.Invoke(data);
    }

    /// <summary>그 장소가 AR 에 떠 있나 — 떠 있으면 자료를 다시 받지 않고 그 오브젝트의 창을 연다</summary>
    public static bool InAR(Place p) => Spawned(p) != null;

    /// <summary>두 번 누른 것과 같은 창을 연다 — AR 에 떠 있으면 그 오브젝트로, 아니면 대리 오브젝트에 채워서 (거리와 상관없이)</summary>
    public static IEnumerator Show(Place p, object data, Action<bool> done)
    {
        DoubleTap3D dt = Spawned(p);
        if (dt != null && dt.OpenInfo()) { done?.Invoke(true); yield break; }
        if (data == null) { done?.Invoke(false); yield break; }
        R0926PlaceInfo.Mark((float)p.lat, (float)p.lon, p.name);   // 상세 위 「길안내」가 이 자리로
        float until = Time.unscaledTime + HostWait;
        dt = R0926PlaceInfo.Host();
        while (dt == null && Time.unscaledTime < until)   // 앱을 막 켰다 — 창 연결을 가진 장소가 아직 없다
        {
            yield return new WaitForSecondsRealtime(0.25f);
            dt = R0926PlaceInfo.Host();
        }
        while (dt != null && !dt.IsReady && Time.unscaledTime < until) yield return null;   // 처음 만든 대리 오브젝트는 한 프레임 뒤에 준비된다
        bool ok = dt != null && dt.IsReady && R0926PlaceInfo.Fill(dt, data) && dt.OpenInfo();
        done?.Invoke(ok);
    }

    /// <summary>AR 에 떠 있는 그 장소 (번호 · 이름이 둘 다 맞고 준비를 마친 것) — 교통은 대리 오브젝트로</summary>
    private static DoubleTap3D Spawned(Place p)
    {
        if (p == null || p.kind == "fac") return null;
        foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (t == null || t.placeId != p.id || t.PlaceName != p.name) continue;
            var dt = t.GetComponentInParent<DoubleTap3D>();
            if (dt != null && dt.isActiveAndEnabled && dt.IsReady && !R0926PlaceInfo.IsHost(dt)) return dt;
        }
        return null;
    }

    private static IEnumerator Get(string url, Action<long, string> done)
    {
#if UNITY_EDITOR
        if (EditorGet != null)
        {
            yield return null;
            var r = EditorGet(url);
            done?.Invoke(r.Item1, r.Item2);
            yield break;
        }
#endif
        using (var req = UnityWebRequest.Get(url))
        {
            req.timeout = 15;
            yield return req.SendWebRequest();
            done?.Invoke(req.result == UnityWebRequest.Result.ConnectionError ? 0 : req.responseCode, req.downloadHandler != null ? req.downloadHandler.text : null);
        }
    }

    private static void Toast(bool ok, string msg)
    {
        var tm = ToastManager.Instance;
        if (tm == null) return;
        if (ok) tm.ShowSuccess(msg);
        else tm.ShowError(msg);
    }
}
