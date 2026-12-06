using System;
using System.Collections;
using System.Collections.Generic;
using Newtonsoft.Json;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>단골가게 한 곳 — 서버 목록의 한 줄 · 지금 창에 뜬 장소 (R0926Regulars.Of)</summary>
public sealed class R0926RegularPlace
{
    public string key;      // pl_<우팡 장소 번호> · st_<상가업소번호> · tr_<관광공사 번호>
    public string kind;     // place · store · tour
    public string name;
    public double lat, lon;
    public bool mine;       // 그 회원이 직접 올린 장소
    public bool reg;        // 그 회원이 단골로 등록한 곳 — 올린 사람도 제 장소를 등록할 수 있다 (12-05 · 올린 장소는 등록했을 때만)
    public object data;     // PlaceData · StoreData · TourPlaceData — 목록 줄 · 정보 창이 쓰는 그대로

    /// <summary>목록 줄 id — 다른 목록 줄과 같은 규칙 (우팡 장소는 번호 · 관광공사는 contentid · 가게는 st_…)</summary>
    public string ListId => data is PlaceData p ? p.id.ToString() : data is TourPlaceData t ? t.contentid : key;

    /// <summary>대표 사진 열쇠 — 주소 · "res:" 앱 그림 · "" 없음 (목록 줄 사진과 같은 판단)</summary>
    public string PhotoKey(int size = 256)
    {
        switch (data)
        {
            case PlaceData p: return R0926PlaceRows.PlacePhoto(p, size);
            case TourPlaceData t: return R0926PlaceRows.PhotoUrl(!string.IsNullOrEmpty(t.firstimage2) ? t.firstimage2 : t.firstimage, size);
            case StoreData s: return string.IsNullOrEmpty(s.photo) ? "res:" + StoreManager.StickerPath(s.category) : R0926PlaceRows.PhotoUrl(s.photo, size);
        }
        return "";
    }

    internal static R0926RegularPlace From(JSONNode n)
    {
        if (n == null) return null;
        string key = n["key"].Value, kind = n["kind"].Value;
        if (string.IsNullOrEmpty(key) || !R0926ShopApi.Obj(n["data"])) return null;
        string raw = n["data"].ToString();
        object data = null;
        try
        {
            switch (kind)
            {
                case "place": data = JsonConvert.DeserializeObject<PlaceData>(raw); break;
                case "store": data = JsonConvert.DeserializeObject<StoreData>(raw); break;
                case "tour":
                    var t = JsonConvert.DeserializeObject<TourPlaceData>(raw);
                    if (t != null)
                    {
                        t.stayOnly = n["data"]["stayOnly"].AsBool;   // 국문 관광정보(숙박)에서만 온 곳 — 상세는 숙박 길 · 애견동반 자료가 아니다
                        t.petFriendly = !t.stayOnly;
                    }
                    data = t;
                    break;
            }
        }
        catch (Exception) { data = null; }
        if (data == null) return null;
        return new R0926RegularPlace { key = key, kind = kind, name = n["name"].Value, lat = n["lat"].AsDouble, lon = n["lon"].AsDouble, mine = n["mine"].AsBool,
                                       reg = n.HasKey("reg") ? n["reg"].AsBool : !n["mine"].AsBool, data = data };
    }
}

/// <summary>
/// 단골가게 (12-03 대표님 「'단골등록' 버튼을 만들어서 단골등록이 되도록 하고 등록을 하면 지도에서 이 가게가 보이도록」 · 「'등록해제' 버튼」 ·
/// 「프로필에서 '단골가게' 를 공개할 건지 … 'ㅇㅇㅇ님의 단골가게' 라고 리스트가 쭉 나오고 지도에서도 그 때는 그 리스트만」).
///  · 내 목록 — 서버(/api/regulars)가 정본. 로그인 아이디가 바뀌면 버리고 새로 받는다. 등록 · 해제는 서버가 돌려준 목록으로 바로 맞춘다.
///  · 장소 열쇠 — 우팡 장소 pl_ · 근처 가게 st_ · 관광공사 tr_. 열쇠가 없는 것(지하철 · 사람 · 보물찾기)은 등록 칸이 없다.
///  · 보기 — 「ㅇㅇㅇ님의 단골가게」: 목록 시트가 그 목록만 (PlaceListManager · R0926FriendsMap · R0926RegularView 가 ViewChanged 를 듣는다).
///    남의 목록은 서버가 「공개 + 내가 팔로우 + 차단 아님」일 때만 준다. 시트가 닫히면 보기도 끝난다.
///  · 「ㅇㅇㅇ님의 등록장소」 — 같은 보기에 그 사람이 올린 장소만 (Open(…, places: true) · 12-05 대표님 「'팔로잉 / 팔로워 / 등록장소 / 단골가게 / 보물찾기' …
///    '등록장소' 를 누르면 내가 등록한 장소가 쭉 나오도록 … 이것도 공개여부를 선택해서」). 공개 스위치도 따로 (placesPublic).
/// Redesign0926 적용이 Shop0926 에 붙이고 칸을 잇는다.
/// </summary>
public class R0926Regulars : MonoBehaviour
{
    public static R0926Regulars I { get; private set; }

    [Tooltip("내 단골가게 목록을 다시 묻기까지(초) — 지도가 열려 있을 때만 다시 묻는다")] public float keepSeconds = 120f;
    [Tooltip("받지 못했을 때 다시 묻기까지(초) — 거듭 못 받으면 두 배씩 뜸하게 (가장 길게 16배)")] public float retrySeconds = 15f;
    [Tooltip("보기를 시작하며 프로필이 디졸브로 닫히기를 기다리는 시간(초) — 넘도록 떠 있으면 직접 닫는다")] public float openWait = 1.5f;
    [Tooltip("목록 시트가 이만큼(초) 닫혀 있으면 보기를 끝낸다 — 잠깐 꺼졌다 켜지는 것은 넘긴다")] public float closeGrace = 0.3f;
    [Tooltip("목록 시트 (ListPanel) — 보기를 시작할 때 닫혀 있으면 연다")] public GameObject listPanel;
    [Tooltip("목록 시트를 여는 도크 버튼 (List_Button) — 비우면 ProfileManager 의 것")] public Button listOpen;
    [Tooltip("목록 | 지도 | 설정 — 보기는 목록 쪽에서 시작한다")] public R0926SheetModes modes;
    [Tooltip("목록 줄 — 지도 핀을 누르면 목록 사진과 같은 길로 장소 창을 연다")] public R0926PlaceRows rows;

    public sealed class ViewState
    {
        public string ownerId, ownerName;
        public bool self;                          // 내 목록 (「나의 단골가게」)
        public bool places;                        // 「등록장소」 — 그 사람이 올린 장소만 (아니면 단골가게만)
        public List<R0926RegularPlace> items;
    }

    private static readonly List<R0926RegularPlace> mine = new List<R0926RegularPlace>();
    private static readonly HashSet<string> mineKeys = new HashSet<string>();
    private static readonly List<R0926RegularPlace> none = new List<R0926RegularPlace>();
    // 누른 대로 보이는 상태 — 서버에 보내는 중 · 보낼 차례인 곳 (12-05 「창이 사라지지 않고 그냥 '등록해제' 로 바뀌면서 하트가 채워지도록」)
    private static readonly Dictionary<string, bool> want = new Dictionary<string, bool>();
    // 누른 자리에서 단골 수에 더한 만큼 — 서버가 받아 주면 0, 못 받으면 되돌린다
    private static readonly Dictionary<string, int> bumped = new Dictionary<string, int>();
    private static bool minePublic, placesPublic, mineLoaded, mineBusy, wanted;
    private static string mineUser;
    private static float mineAt = float.NegativeInfinity;
    private static int gen, fails;
    private static ViewState view;
    private static int returnPage = -1;   // 보기를 시작하기 전에 시트가 보이던 쪽 (목록 · 지도 · 설정) — 보기가 끝나면 그쪽으로

    /// <summary>내 목록이 바뀌었다 (등록 · 해제 · 새로 받음 · 아이디가 바뀜)</summary>
    public static event Action Changed;
    /// <summary>단골가게 보기가 시작됐다 · 끝났다 · 보는 목록이 바뀌었다</summary>
    public static event Action ViewChanged;

    private readonly HashSet<string> busyKeys = new HashSet<string>();
    private bool opening, publicBusy, backing;
    private float closedAt = -1f;   // 보는 중에 목록 시트가 닫힌 때 (열려 있으면 -1)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        I = null;
        mine.Clear(); mineKeys.Clear(); want.Clear(); bumped.Clear();
        minePublic = placesPublic = mineLoaded = mineBusy = wanted = false;
        mineUser = null;
        mineAt = float.NegativeInfinity;
        gen = 0; fails = 0;
        view = null;
        returnPage = -1;
        Changed = null;
        ViewChanged = null;
    }

    // ============================================================
    // 밖에서 읽는 것
    // ============================================================

    /// <summary>내 단골가게인지 — 누른 뒤 서버 대답 전에도 누른 대로</summary>
    public static bool Has(string key) => !string.IsNullOrEmpty(key) && (want.TryGetValue(key, out bool w) ? w : mineKeys.Contains(key));
    public static IReadOnlyList<R0926RegularPlace> Mine => mine;
    public static bool MineLoaded => mineLoaded;
    public static bool Public => minePublic;
    /// <summary>보는 목록의 공개 스위치 — 「나의 등록장소」면 등록장소 것, 아니면 단골가게 것</summary>
    public static bool ViewPublic => ViewPlaces ? placesPublic : minePublic;
    /// <summary>「등록장소」를 보는 중</summary>
    public static bool ViewPlaces => view != null && view.places;
    public static bool Viewing => view != null;
    public static ViewState View => view;
    /// <summary>보는 중이면 그 목록, 아니면 null (PlaceListManager 가 이 목록만 그린다)</summary>
    public static IReadOnlyList<R0926RegularPlace> ViewItems => view != null ? view.items : null;
    /// <summary>지도에 그릴 곳 — 보는 중이면 그 목록, 아니면 내 단골가게</summary>
    public static IReadOnlyList<R0926RegularPlace> MapItems => view != null ? view.items : mineUser != null ? mine : none;

    /// <summary>「ㅇㅇㅇ님의 단골가게」 · 내 것이면 「나의 단골가게」</summary>
    public static string ViewTitle =>
        view == null ? "" : view.self || string.IsNullOrEmpty(view.ownerName) ? MyTitle : string.Format(OwnerTitleFormat, view.ownerName);

    public static string MyTitle => ViewPlaces ? L("나의 등록장소", "My places", "登録した場所", "我的地点", "Mis lugares") : L("나의 단골가게", "My favorite places", "私の常連のお店", "我的常去店铺", "Mis favoritos");
    public static string OwnerTitleFormat => ViewPlaces ? L("{0}님의 등록장소", "{0}'s places", "{0}さんの登録した場所", "{0}的地点", "Lugares de {0}") : L("{0}님의 단골가게", "{0}'s favorite places", "{0}さんの常連のお店", "{0}的常去店铺", "Favoritos de {0}");
    public static string Word => ViewPlaces ? PlacesWord : RegularWord;
    public static string RegularWord => L("단골가게", "Favorite places", "常連のお店", "常去店铺", "Favoritos");
    public static string PlacesWord => L("등록장소", "My places", "登録した場所", "我的地点", "Mis lugares");
    /// <summary>프로필 숫자 줄의 짧은 이름 — 다섯 칸(각 200)에 겹치지 않게 (12-06 대표님 「단골가게 favorite places 이렇게 나오다 보니 너무 길어서 텍스트가 겹쳐서」)</summary>
    public static string PlacesStatWord => L("등록장소", "Places", "登録場所", "地点", "Lugares");
    public static string RegularStatWord => L("단골가게", "Favorites", "常連店", "常去店", "Favoritos");
    public static string EmptyText => ViewPlaces ? L("아직 등록한 장소가 없어요", "No places yet", "登録した場所はまだありません", "还没有登记的地点", "Aún no hay lugares") : L("아직 단골가게가 없어요", "No favorite places yet", "常連のお店はまだありません", "还没有常去店铺", "Aún no hay favoritos");
    public static string CountText(int n) => string.Format(L("{0}곳", "{0}", "{0}件", "{0}家", "{0}"), n);
    public static string NearestText => L("가까운 순", "Nearest first", "近い順", "由近到远", "Más cercanos primero");

    /// <summary>지도가 열려 있다 — 내 목록이 오래됐으면 다시 받는다</summary>
    public static void Touch() => wanted = true;

    /// <summary>지금 창에 뜬 장소 → 단골가게 한 곳. 열쇠가 없는 것(지하철 · 사람 · 보물찾기)은 null</summary>
    public static R0926RegularPlace Of(DoubleTap3D dt)
    {
        if (dt == null) return null;
        switch (dt.InfoSource)
        {
            case StoreData s when !string.IsNullOrEmpty(s.id) && s.id.StartsWith("st_"):
                return new R0926RegularPlace { key = s.id, kind = "store", name = s.name ?? "", lat = s.lat, lon = s.lon, data = s };
            case TourPlaceData t when !string.IsNullOrEmpty(t.contentid):
                return new R0926RegularPlace { key = "tr_" + t.contentid, kind = "tour", name = t.title ?? "", lat = t.mapy, lon = t.mapx, data = t };
        }
        var dm = DataManager.Instance;
        var p = dm != null ? dm.PlaceOf(dt) : null;
        return p != null && p.id > 0 ? new R0926RegularPlace { key = "pl_" + p.id, kind = "place", name = p.name ?? "", lat = p.latitude, lon = p.longitude, data = p } : null;
    }

    // ============================================================
    // 사는 동안
    // ============================================================

    private void Awake()
    {
        if (I == null) I = this;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private void Update()
    {
        string uid = CurrentUserId();
        if (uid != mineUser)
        {
            // 로그인 아이디가 바뀌었다 (로그인 · 로그아웃 · 계정 바꿈) — 앞 사람의 목록과 보던 화면을 버린다
            mineUser = uid;
            mine.Clear(); mineKeys.Clear(); want.Clear(); bumped.Clear();
            minePublic = placesPublic = false; mineLoaded = false; mineBusy = false;
            mineAt = float.NegativeInfinity;
            gen++; fails = 0;
            busyKeys.Clear();
            EndView();
            Changed?.Invoke();
        }
        // 목록 시트가 닫히면 보기도 끝난다 — 다음에 목록을 열면 평소 목록 (시트를 여는 중 · 잠깐 꺼졌다 켜지는 것은 넘긴다)
        if (view != null && listPanel != null && !listPanel.activeInHierarchy)
        {
            if (closedAt < 0f) closedAt = Time.unscaledTime;
            else if (Time.unscaledTime - closedAt > closeGrace) EndView();
        }
        else closedAt = -1f;
        R0926RegularCounts.Tick(this, uid);   // 단골 수 (배지) — 모인 장소를 묶어서 묻는다
        if (uid == null) { wanted = false; return; }
        bool due = !mineLoaded || wanted;
        wanted = false;
        float wait = mineLoaded ? keepSeconds : retrySeconds * (1 << Mathf.Min(fails, 4));
        if (due && !mineBusy && Time.unscaledTime - mineAt >= wait) StartCoroutine(FetchMine());
    }

    private static string CurrentUserId()
    {
        var lm = LoginManager.Instance;
        return lm != null && lm.IsLoggedIn && lm.CurrentUser != null && !string.IsNullOrEmpty(lm.CurrentUser.id) ? lm.CurrentUser.id : null;
    }

    private IEnumerator FetchMine()
    {
        mineBusy = true;
        mineAt = Time.unscaledTime;   // 받지 못해도 retrySeconds 뒤에나 다시
        int g = gen;
        long code = 0; JSONNode j = null;
        yield return R0926ShopApi.Get("/api/regulars", (c, r) => { code = c; j = r; });
        if (g != gen) yield break;    // 그사이 아이디가 바뀌었다 (mineBusy 는 바뀔 때 풀었다)
        mineBusy = false;
        if (R0926ShopApi.Ok(code, j)) TakeMine(j);
        else fails++;
    }

    private static void TakeMine(JSONNode j)
    {
        mine.Clear(); mineKeys.Clear();
        Parse(j["items"], mine);
        foreach (var p in mine) if (p.reg) mineKeys.Add(p.key);   // 단골로 등록한 곳만 (올리기만 한 장소는 아니다)
        if (j.HasKey("public")) minePublic = j["public"].AsBool;
        mineLoaded = true;
        fails = 0;
        mineAt = Time.unscaledTime;
        Changed?.Invoke();
    }

    private static void Parse(JSONNode arr, List<R0926RegularPlace> into)
    {
        foreach (JSONNode n in R0926ShopApi.Arr(arr))
        {
            var p = R0926RegularPlace.From(n);
            if (p != null) into.Add(p);
        }
    }

    // ============================================================
    // 등록 · 해제 · 공개
    // ============================================================

    /// <summary>
    /// 「단골등록」 ↔ 「등록해제」 — 로그인 전이면 로그인 안내. 누른 자리에서 바로 바뀐다 (하트 · 글 · 이름 옆 수 ±1) → 서버가 받으면 그 수로 바로잡고,
    /// 못 받으면 되돌린다. 보내는 동안 또 누르면 끝난 뒤 마지막 상태로 한 번 더. quiet 면 알림 없이 (⋯ 시트 — 칸이 바뀌는 것으로 충분하다)
    /// </summary>
    public void Toggle(R0926RegularPlace p, bool quiet = false)
    {
        if (p == null || string.IsNullOrEmpty(p.key)) return;
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); return; }
        Flip(p, !Has(p.key), quiet);
    }

    /// <summary>등록해제 — 열쇠만으로 (목록 · 지도에서)</summary>
    public void Remove(string key)
    {
        if (string.IsNullOrEmpty(key) || !R0926ShopApi.LoggedIn || !Has(key)) return;
        Flip(new R0926RegularPlace { key = key }, false, false);
    }

    private void Flip(R0926RegularPlace p, bool on, bool quiet)
    {
        string key = p.key;
        want[key] = on;
        int d = on ? 1 : -1;
        bumped[key] = (bumped.TryGetValue(key, out int b) ? b : 0) + d;
        R0926RegularCounts.Bump(key, d);
        Changed?.Invoke();
        if (busyKeys.Add(key)) StartCoroutine(SyncRoutine(p, quiet));
    }

    // 누른 상태(want)가 서버(mineKeys)와 같아질 때까지 보낸다
    private IEnumerator SyncRoutine(R0926RegularPlace p, bool quiet)
    {
        string key = p.key;
        int g = gen;
        while (want.TryGetValue(key, out bool on) && on != mineKeys.Contains(key))
        {
            var body = new JSONObject();
            body["key"] = key;
            if (on && p.data is TourPlaceData t) body["data"] = TourSnapshot(t);   // 관광공사 장소는 서버에 없다 — 창에 뜬 자료를 같이 보낸다 (서버가 칸 · 길이 · 사진 주소를 거른다)
            long code = 0; JSONNode j = null;
            yield return R0926ShopApi.Post(on ? "/api/regulars/add" : "/api/regulars/remove", body, (c, r) => { code = c; j = r; });
            if (g != gen) yield break;   // 그사이 아이디가 바뀌었다 (want · bumped · busyKeys 는 바뀔 때 비웠다)
            if (!R0926ShopApi.Ok(code, j))
            {
                // 못 받았다 — 누른 것을 다 되돌린다 (칸 · 하트 · 수)
                busyKeys.Remove(key);
                want.Remove(key);
                if (bumped.TryGetValue(key, out int b)) { R0926RegularCounts.Bump(key, -b); bumped.Remove(key); }
                Changed?.Invoke();
                Warn(code, j);
                yield break;
            }
            TakeMine(j);
            if (mineKeys.Contains(key) != on)
            {
                // 받았다는데 목록이 그대로다 (그사이 장소가 없어짐 등) — 서버를 따르고 멈춘다 (같은 부름을 되풀이하지 않게)
                want.Remove(key);
                bumped.Remove(key);
                if (j.HasKey("count")) R0926RegularCounts.Set(key, j["count"].AsInt);
                break;
            }
            // 서버 수 + 아직 보내지 않은 누름 (보내는 동안 또 눌렀으면 그만큼)
            int pending = want.TryGetValue(key, out bool now) && now != mineKeys.Contains(key) ? (now ? 1 : -1) : 0;
            bumped[key] = pending;
            if (j.HasKey("count")) R0926RegularCounts.Set(key, j["count"].AsInt + pending);
            if (pending == 0 && !quiet)
                R0926ShopApi.Info(on ? L("단골가게로 등록했어요 — 지도에서 볼 수 있어요", "Added to your favorites — see it on the map", "常連のお店に登録しました — 地図で見られます", "已加入常去店铺 — 可在地图上查看", "Añadido a favoritos — míralo en el mapa")
                                     : L("단골가게에서 뺐어요", "Removed from your favorites", "常連のお店から外しました", "已从常去店铺移除", "Quitado de favoritos"));
        }
        busyKeys.Remove(key);
        want.Remove(key);
        bumped.Remove(key);
        Changed?.Invoke();
        RefreshSelfView();
    }

    private static JSONObject TourSnapshot(TourPlaceData t)
    {
        var d = new JSONObject();
        d["contentid"] = t.contentid ?? "";
        d["contenttypeid"] = t.contenttypeid ?? "";
        d["title"] = t.title ?? "";
        d["tel"] = t.tel ?? "";
        d["addr1"] = t.addr1 ?? "";
        d["addr2"] = t.addr2 ?? "";
        d["overview"] = t.overview ?? "";
        d["petInfo"] = t.petInfo ?? "";
        d["color"] = t.color ?? "";
        d["mapx"] = t.mapx;
        d["mapy"] = t.mapy;
        d["firstimage"] = t.firstimage ?? "";
        d["firstimage2"] = t.firstimage2 ?? "";
        var imgs = new JSONArray();
        if (t.imageUrls != null) foreach (var u in t.imageUrls) if (!string.IsNullOrEmpty(u)) imgs.Add(u);
        d["imageUrls"] = imgs;
        d["stayOnly"] = t.stayOnly;
        return d;
    }

    /// <summary>「팔로워에게 공개」 (내 목록의 돌아가기 줄 스위치 — R0926RegularView) — places 면 「등록장소」 스위치. 끝나면 done(지금 값)</summary>
    public void SetPublic(bool on, Action<bool> done = null, bool places = false)
    {
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); done?.Invoke(places ? placesPublic : minePublic); return; }
        if (publicBusy) { done?.Invoke(places ? placesPublic : minePublic); return; }
        StartCoroutine(PublicRoutine(on, done, places));
    }

    private IEnumerator PublicRoutine(bool on, Action<bool> done, bool places)
    {
        publicBusy = true;
        var body = new JSONObject();
        body["public"] = on;
        body["what"] = places ? "places" : "regulars";
        int g = gen;
        long code = 0; JSONNode j = null;
        yield return R0926ShopApi.Post("/api/regulars/public", body, (c, r) => { code = c; j = r; });
        publicBusy = false;
        if (g != gen) yield break;
        if (R0926ShopApi.Ok(code, j))
        {
            if (places) placesPublic = j["public"].AsBool;
            else minePublic = j["public"].AsBool;
            Changed?.Invoke();
        }
        else Warn(code, j, places);
        done?.Invoke(places ? placesPublic : minePublic);
    }

    /// <summary>프로필 숫자 칸 하나 — 볼 수 있는지 · 몇 곳인지 · 못 보는 까닭(private 공개 안 함 · follow 팔로우하면 보임)</summary>
    public struct PeekPart
    {
        public bool visible;
        public int count;
        public string why;
    }

    /// <summary>그 회원의 단골가게 · 등록장소를 볼 수 있는지 · 몇 곳인지 (프로필 숫자 줄) — 못 받으면 done(false, …)</summary>
    public IEnumerator Peek(string userId, Action<bool, PeekPart, PeekPart> done)
    {
        long code = 0; JSONNode j = null;
        yield return R0926ShopApi.Get("/api/regulars/peek?user_id=" + UnityWebRequest.EscapeURL(userId ?? ""), (c, r) => { code = c; j = r; });
        bool ok = R0926ShopApi.Ok(code, j);
        PeekPart Part(JSONNode n) => new PeekPart { visible = ok && n["visible"].AsBool, count = ok ? n["count"].AsInt : 0, why = ok ? R0926ShopApi.Str(n["why"]) : "" };
        done?.Invoke(ok, Part(j), ok && j.HasKey("places") ? Part(j["places"]) : new PeekPart());
    }

    /// <summary>볼 수 없는 목록을 눌렀을 때 — 공개 안 함 · 팔로우하면 볼 수 있음</summary>
    public static void SayHidden(string why, bool places)
    {
        string msg = why == "follow"
            ? (places ? L("팔로우하면 등록장소를 볼 수 있어요", "Follow to see their places", "フォローすると登録した場所を見られます", "关注后可查看其地点", "Sigue para ver sus lugares")
                      : L("팔로우하면 단골가게를 볼 수 있어요", "Follow to see their favorites", "フォローすると常連のお店を見られます", "关注后可查看其常去店铺", "Sigue para ver sus favoritos"))
            : (places ? L("등록장소를 공개하지 않았어요", "Their places are private", "登録した場所は非公開です", "其地点未公开", "Sus lugares son privados")
                      : L("단골가게를 공개하지 않았어요", "Their favorites are private", "常連のお店は非公開です", "其常去店铺未公开", "Sus favoritos son privados"));
        R0926ShopApi.Info(msg);
    }

    // ============================================================
    // 보기 — 「ㅇㅇㅇ님의 단골가게」
    // ============================================================

    /// <summary>그 회원의 단골가게(places 면 등록장소) 보기를 시작한다 (프로필 숫자 칸) — 프로필을 닫고 목록 시트가 그 목록만 보인다</summary>
    public void Open(string userId, string username, bool places = false)
    {
        if (string.IsNullOrEmpty(userId) || opening) return;
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); return; }
        StartCoroutine(OpenRoutine(userId, username, places));
    }

    private static string ListPath(string userId, bool places) =>
        "/api/regulars/user/" + UnityWebRequest.EscapeURL(userId) + "?kind=" + (places ? "places" : "regulars");

    private IEnumerator OpenRoutine(string userId, string username, bool places)
    {
        opening = true;
        int g = gen;
        long code = 0; JSONNode j = null;
        yield return R0926ShopApi.Get(ListPath(userId, places), (c, r) => { code = c; j = r; });
        opening = false;
        if (g != gen) yield break;
        if (!R0926ShopApi.Ok(code, j)) { Warn(code, j, places); yield break; }
        var items = new List<R0926RegularPlace>();
        Parse(j["items"], items);
        string name = R0926ShopApi.Str(j["username"]);
        bool self = j["mine"].AsBool;
        if (self && j.HasKey("public")) { if (places) placesPublic = j["public"].AsBool; else minePublic = j["public"].AsBool; }
        view = new ViewState { ownerId = userId, ownerName = string.IsNullOrEmpty(name) ? username : name, self = self, places = places, items = items };
        var v = view;
        var pm = ProfileManager.Instance;
        if (pm != null) pm.ForgetReturn();   // 프로필이 닫히며 목록 · 팔로우 창 · 대화방을 되살리지 않게 (닫는 것은 아래 도크가)
        if (modes != null) { if (returnPage < 0) returnPage = modes.Current; modes.Show(0); }   // 보기는 목록 쪽에서 시작 (끝나면 보던 쪽으로)
        ViewChanged?.Invoke();
        // 목록 시트를 연다 — 도크 「목록」을 누른 것과 같은 길: 프로필이 떠 있으면 도크가 제자리 디졸브로 바꾼다
        // (프로필은 옅어지며 닫히고 목록은 진해진다 — R0926DockSlotSwap). 버튼은 「켜기」뿐이라 이미 열려 있어도 탈이 없다
        var open = listOpen != null ? listOpen : pm != null ? pm.listSheetOpen : null;
        if (listPanel != null && !listPanel.activeInHierarchy && open != null) open.onClick.Invoke();
        // 디졸브로 닫히지 않은 프로필은 직접 닫는다 — 목록 밑에 남으면 목록을 닫을 때 다시 드러난다
        float until = Time.unscaledTime + openWait;
        while (view == v && pm != null && pm.Showing && Time.unscaledTime < until) yield return null;
        if (view != v) yield break;
        if (pm != null && pm.Showing) pm.CloseAway();
        // 목록을 못 열었으면 Update 가 closeGrace 뒤에 보기를 끝낸다 — 숨은 채로 목록 · 지도를 바꿔 두지 않는다
    }

    // 내 목록(단골가게 · 등록장소)을 보는 중에 등록 · 해제했다 — 보는 목록도 새로 (등록장소는 하트 표시가 바뀐다)
    private void RefreshSelfView()
    {
        if (view != null && view.self) StartCoroutine(ReloadView(view));
    }

    private IEnumerator ReloadView(ViewState v)
    {
        long code = 0; JSONNode j = null;
        yield return R0926ShopApi.Get(ListPath(v.ownerId, v.places), (c, r) => { code = c; j = r; });
        if (view != v || !R0926ShopApi.Ok(code, j)) yield break;
        var items = new List<R0926RegularPlace>();
        Parse(j["items"], items);
        v.items = items;
        ViewChanged?.Invoke();
    }

    /// <summary>「‹ ㅇㅇㅇ님의 단골가게」 — 보기를 끝내고 그 사람 프로필로 돌아간다 (프로필이 뜨며 목록 시트는 닫힌다)</summary>
    public void Back()
    {
        var v = view;
        if (v == null || backing) return;
        var pm = ProfileManager.Instance;
        if (pm == null || string.IsNullOrEmpty(v.ownerId)) { EndView(); return; }
        // 프로필이 뜬 뒤에 보기를 끝낸다 — 받는 동안 평소 목록이 잠깐 비치지 않게 · 못 받으면 보던 목록 그대로.
        // 프로필은 뜨며 목록 시트를 닫는다 (ProfileManager) — 닫을 때 그 목록을 되살리지 않게 돌아갈 곳을 잊는다 (도크에서 연 프로필처럼)
        backing = true;
        Action<bool> shown = ok =>
        {
            backing = false;
            if (!ok) { if (view == v) R0926ShopApi.Toast(L("프로필을 불러오지 못했어요", "Couldn't load the profile", "プロフィールを読み込めませんでした", "无法加载个人资料", "No se pudo cargar el perfil")); return; }
            pm.ForgetReturn();
            if (view == v) EndView();
        };
        if (v.self && pm.OpenMine(null, shown)) return;
        pm.ShowProfile(v.ownerId, shown);
    }

    /// <summary>보기를 끝낸다 — 목록 · 지도가 평소대로 (시트가 닫힐 때 · 아이디가 바뀔 때도)</summary>
    public static void EndView()
    {
        if (view == null) return;
        view = null;
        int page = returnPage;
        returnPage = -1;
        if (page >= 0 && I != null && I.modes != null) I.modes.Show(page);   // 보기 전에 보던 쪽 (지도 · 설정)으로 — 닫힌 시트는 다음에 열 때 그쪽
        ViewChanged?.Invoke();
    }

    /// <summary>지도의 단골가게 핀 · 줄 사진 — 그 장소의 정보 창 (두 번 누른 것과 같은 창 · AR 에 없어도)</summary>
    public void OpenDetail(R0926RegularPlace p)
    {
        if (p == null || p.data == null || rows == null) return;
        rows.OpenInfo(p.data, p.ListId, p.lat, p.lon, p.name, ok =>
        {
            if (!ok) R0926ShopApi.Toast(L("정보를 불러오지 못했어요", "Couldn't load the info", "情報を読み込めませんでした", "无法加载信息", "No se pudo cargar la información"));
        });
    }

    internal static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    // 실패 안내 — 서버가 준 말은 한국어뿐이라 오류 코드로 그 기기 말을 고른다 (끊김 · 로그인 · 준비중은 가게 쪽과 같은 길)
    private static void Warn(long code, JSONNode j, bool places = false)
    {
        string err = R0926ShopApi.Error(j);
        if (places && code != 0 && (err == "private" || err == "follow")) { R0926ShopApi.Toast(err == "follow" ? "팔로우하면 등록장소를 볼 수 있어요" : "등록장소를 공개하지 않은 회원이에요"); return; }
        if (code == 401 || R0926ShopApi.Preparing(code, j)) { R0926ShopApi.Warn(code, j); return; }
        string text;
        if (code == 0) text = L("인터넷 연결을 확인해 주세요", "Please check your internet connection", "インターネット接続を確認してください", "请检查网络连接", "Comprueba tu conexión a internet");
        else switch (R0926ShopApi.Error(j))
        {
            case "login": R0926ShopApi.AskLogin(); return;
            case "private": text = L("단골가게를 공개하지 않은 회원이에요", "This member keeps their favorite places private", "常連のお店を公開していない会員です", "该会员未公开常去店铺", "Este miembro no comparte sus favoritos"); break;
            case "follow": text = L("팔로우하면 단골가게를 볼 수 있어요", "Follow this member to see their favorite places", "フォローすると常連のお店が見られます", "关注后即可查看常去店铺", "Sigue a este miembro para ver sus favoritos"); break;
            case "not_found": text = L("없는 회원이에요", "This member doesn't exist", "存在しない会員です", "该会员不存在", "Este miembro no existe"); break;
            case "full": text = L("단골가게는 300곳까지 등록할 수 있어요", "You can save up to 300 favorite places", "常連のお店は300件まで登録できます", "最多可收藏300家常去店铺", "Puedes guardar hasta 300 favoritos"); break;
            case "gone": text = L("지금은 없는 장소예요", "This place is no longer available", "今はない場所です", "该地点已不存在", "Este lugar ya no está disponible"); break;
            case "key":
            case "data": text = L("단골로 등록할 수 없는 장소예요", "This place can't be saved as a favorite", "常連に登録できない場所です", "该地点无法收藏", "Este lugar no se puede guardar como favorito"); break;
            default: text = L("잠시 뒤 다시 해 주세요", "Please try again in a moment", "しばらくしてからもう一度お試しください", "请稍后再试", "Inténtalo de nuevo en un momento"); break;
        }
        R0926ShopApi.Toast(text);
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 내 목록을 곧바로 다시 받는다</summary>
    public void EditorRefetch() { mineAt = float.NegativeInfinity; mineLoaded = false; }
#endif
}
