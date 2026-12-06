using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 지도 위 장소 · 칩 (R0926FriendsMap 의 한 부분 — 12-04 지도 개선 4, 대표님 「어 좋은데? 다 해」).
///  · 칩 줄 — 친구 · 우팡 장소 · 가게 · 공공데이터 · 공공기관 · 교통 · 보물찾기. 누르면 켜고 끈다 (기기에 저장 · 처음엔 친구 · 우팡 장소 · 공공데이터 · 보물찾기).
///    공공데이터 · 공공기관은 목록 칩과 같은 기준 (FilterManager.ChipKey — 관공서 · 학교 · 우체국/농협만 공공기관) · 공공교통(교통)과 관광공사(공공데이터)는 따로.
///  · 화면에 보이는 범위의 장소를 우팡 서버 /api/map/places 에서 한 번에 — 지도가 멈추고 잠깐 뒤 · 둘레를 조금 넉넉히 · 한 번에 하나.
///    넓게 보면 서버가 그 종류를 주지 않는다 (가게는 동네 · 나머지는 도시 크기까지) — 그때는 칩 줄 아래 「더 확대하면 …」 한 줄.
///  · 핀 — 칩 색 테 안의 분류 그림 (목록 줄과 같은 r0926_c_*). 가까운 핀은 칩마다 묶어 「+N」. 묶음을 누르면 그 자리로 확대,
///    끝까지 확대해도 겹치면(한 건물의 가게들) 고르는 창 (친구 고르기와 같은 창).
///  · 핀을 누르면 「두 번 누른 창」 — 장소 공유 링크와 같은 길 (R0926PlaceLink.Fetch → R0926PlaceRows.OpenInfo · AR 에 없어도 · 거리와 상관없이).
/// 핀은 친구 · 보물 · 단골가게 핀 아래 층(PlacePins0926)에 — 이름표도 그 핀들과 겹치면 숨긴다.
/// </summary>
public partial class R0926FriendsMap
{
    public enum MapChip { Friends, Places, Stores, PublicData, PublicOrgs, Transit, Hunts }

    private const int ChipCount = 7;
    private const string ChipsKey = "R0926Map.Chips";
    private const int DefaultChips = (1 << (int)MapChip.Friends) | (1 << (int)MapChip.Places) | (1 << (int)MapChip.PublicData) | (1 << (int)MapChip.Hunts);
    private const int PlaceChipMask = (1 << (int)MapChip.Places) | (1 << (int)MapChip.Stores) | (1 << (int)MapChip.PublicData) | (1 << (int)MapChip.PublicOrgs) | (1 << (int)MapChip.Transit);
    // 서버(map_places.MAX_SPAN)와 같은 값 — 이보다 넓게 보면 그 종류는 오지 않는다 (위도 폭 · 경도 폭×cos 중 큰 것)
    private const double SpanStores = 0.06, SpanOthers = 0.5;

    // 칩 이름 ko/en/ja/zh/es (12-06 기기 언어로)
    private static readonly string[][] ChipWords =
    {
        new[] { "친구", "Friends", "友だち", "好友", "Amigos" },
        new[] { "우팡 장소", "Woopang places", "ウーパンの場所", "Woopang 地点", "Lugares Woopang" },
        new[] { "가게", "Stores", "お店", "店铺", "Tiendas" },
        new[] { "공공데이터", "Public data", "公共データ", "公共数据", "Datos públicos" },
        new[] { "공공기관", "Public orgs", "公共機関", "公共机构", "Organismos" },
        new[] { "교통", "Transit", "交通", "交通", "Transporte" },
        new[] { "보물찾기", "Treasure hunt", "宝探し", "寻宝", "Búsqueda del tesoro" },
    };
    private static string ChipWord(int i) { var w = ChipWords[i]; return L(w[0], w[1], w[2], w[3], w[4]); }
    private static readonly Color[] ChipColors =
    {
        new Color(0.914f, 0.325f, 0.514f),   // 친구 — 분홍 (목록의 사람 칩)
        new Color(1f, 0.624f, 0.263f),       // 우팡 장소 — 주황
        new Color(0.624f, 0.482f, 1f),       // 가게 — 보라 (목록의 공공데이터 칩 · 근처 가게)
        new Color(0.49f, 0.863f, 0.329f),    // 공공데이터 — 초록
        new Color(0.349f, 0.718f, 1f),       // 공공기관 — 파랑 (목록의 공공기관 칩)
        new Color(0.247f, 0.757f, 0.69f),    // 교통 — 청록 (목록의 지하철 칩)
        new Color(0.96f, 0.77f, 0.32f),      // 보물찾기 — 금빛 (상자 테)
    };
    private static readonly Color ChipOffBg = new Color(0.055f, 0.067f, 0.078f, 0.86f);

    [Header("지도 위 장소 · 칩")]
    [Tooltip("장소 핀 층 — 친구 · 보물 · 단골가게 핀(Pins0926) 바로 아래")]
    [SerializeField] private RectTransform placeLayer;
    [Tooltip("장소 핀 — 칩 색 테 안의 분류 그림 + 이름. 누르면 그 장소의 정보 창 (두 번 누른 것과 같은 창)")]
    [SerializeField] private GameObject placePinTemplate;
    [Tooltip("칩 줄 (가로로 밀린다) — 친구 수 칩 아래 · 친구 수 칩이 없으면 그 자리")]
    [SerializeField] private RectTransform placeChipRail;
    [Tooltip("칩 — MapChip 순서 (친구 · 우팡 장소 · 가게 · 공공데이터 · 공공기관 · 교통 · 보물찾기). 자식 Icon · Label")]
    [SerializeField] private Button[] placeChips;
    [Tooltip("칩 줄 아래 「더 확대하면 …」 한 줄")]
    [SerializeField] private Text placeHint;
    [Tooltip("분류 그림 r0926_c_* — 목록 줄과 같은 그림")]
    [SerializeField] private Sprite[] placeIcons;
    [Tooltip("핀을 누르면 목록 사진과 같은 길로 정보 창을 연다")]
    [SerializeField] private R0926PlaceRows placeRows;
    [Tooltip("이보다 가까운 같은 칩의 핀은 하나로 묶는다 (지도 픽셀 칸)")]
    [SerializeField] private float placeClusterRadius = 96f;
    [Tooltip("한 화면에 그리는 장소 핀 수 — 넘으면 더 넓게 묶는다")]
    [SerializeField] private int placePinLimit = 60;
    [Tooltip("지도가 멈추고 이만큼 뒤에 묻는다 (초)")]
    [SerializeField] private float placeFetchDelay = 0.45f;
    [Tooltip("받은 장소를 이만큼 쓰고 다시 묻는다 (초)")]
    [SerializeField] private float placeStaleSeconds = 300f;
    [SerializeField] private float chipRailGap = 14f;

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 대신: 주소 → (응답 코드 · 본문)</summary>
    public static Func<string, (long, string)> EditorPlacesGet;
#endif

    private sealed class MapPlace
    {
        public string kind, id, name, cat, type, svc, photo, icon;
        public double lat, lon;
        public int chip;
        public D2 n;
    }

    private sealed class PlacePin
    {
        public GameObject go, nameBox, more;
        public RectTransform rt;
        public Image ring, icon, moreIn;
        public Text name, moreText;
        public string key;
        public int group = -1, count;
    }

    private struct PlaceGroup { public Vector2 sum; public int first, count; }

    [Serializable] private class PlaceItemJson { public string k, id, n, c, t, svc, ph; public double la, lo; public int pub; }
    [Serializable] private class PlaceHiddenJson { public string pl, st, tour, fac; }
    [Serializable] private class PlaceRespJson { public string status; public PlaceItemJson[] items; public PlaceHiddenJson hidden; }

    private readonly List<MapPlace> placeItems = new List<MapPlace>();
    private readonly List<MapPlace> placeSpare = new List<MapPlace>();
    private readonly List<PlacePin> placePins = new List<PlacePin>();
    private readonly List<PlaceGroup> placeGroups = new List<PlaceGroup>();
    private readonly Dictionary<(long, long, int), int> placeGrid = new Dictionary<(long, long, int), int>();
    private readonly Dictionary<string, Sprite> placeIconMap = new Dictionary<string, Sprite>();
    private int[] placeGroupOf = new int[0];
    private int chipMask = DefaultChips;
    private bool placeRefill, placeOpening, placeCapped;
    private UnityWebRequest placeReq;
    private Coroutine placeCo;
    private (double, double, double, float) placeViewKey;
    private float placeMovedAt, placeFetchedAt = float.NegativeInfinity, placeRetryAt;
    private double pS, pW, pN, pE;          // 받아 둔 범위
    private bool hasPlaceBox;
    private string placeKinds = "";          // 받아 둔 종류
    private readonly HashSet<string> placeZoomIn = new HashSet<string>();   // 받아 둔 범위에서 「더 확대하면」이라 한 종류
    private int placeMore;                   // 관광공사 칸이 덜 찼다 — 곧 다시 (몇 번까지)
    private float railY = float.NaN;

    private bool ChipOn(MapChip c) => (chipMask & (1 << (int)c)) != 0;
    private bool ChipOn(int c) => (chipMask & (1 << c)) != 0;
    private bool HasPlaceLayer => (chipMask & PlaceChipMask) != 0;
    private bool ConsentUp => consentCard != null && consentCard.activeSelf;

    /// <summary>켜진 칩 (비트 — MapChip 순서 · 플레이 시험)</summary>
    public int ChipMask => chipMask;

    // ── 켜짐 · 꺼짐 ──────────────────────────────────────────
    private void PlacesAwake()
    {
        chipMask = PlayerPrefs.GetInt(ChipsKey, DefaultChips) & ((1 << ChipCount) - 1);
        if (placePinTemplate != null) placePinTemplate.SetActive(false);
        if (placeHint != null) placeHint.transform.parent.gameObject.SetActive(false);
        StyleChips();
    }

    private void PlacesEnable()
    {
        placeViewKey = default;
        placeRetryAt = 0f;
        railY = float.NaN;
        StyleChips();
    }

    private void PlacesDisable()
    {
        StopPlaceFetch();
        placeOpening = false;   // 열던 코루틴은 꺼지면 멈춘다
    }

    private void StopPlaceFetch()
    {
        if (placeCo != null) { StopCoroutine(placeCo); placeCo = null; }
        if (placeReq != null) { placeReq.Abort(); placeReq.Dispose(); placeReq = null; }
    }

    private void PlacesClear()
    {
        StopPlaceFetch();
        foreach (var p in placePins) Kill(p.go);
        placePins.Clear();
        placeItems.Clear();
        placeSpare.Clear();
        placeGroups.Clear();
        hasPlaceBox = false;
        placeKinds = "";
        placeZoomIn.Clear();
        placeMore = 0;
        placeCapped = false;
        placeFetchedAt = float.NegativeInfinity;
    }

    // ── 칩 ───────────────────────────────────────────────────
    /// <summary>칩을 누름 — 그 층을 켜고 끈다 (기기에 저장)</summary>
    public void OnChip(int i)
    {
        if (i < 0 || i >= ChipCount) return;
        chipMask ^= 1 << i;
        PlayerPrefs.SetInt(ChipsKey, chipMask);
        StyleChips();
        if (viewport == null || !isActiveAndEnabled) return;   // 지도가 아직 열린 적 없다 — 열릴 때 그린다
        HidePick();
        if (i == (int)MapChip.Friends || i == (int)MapChip.Hunts) Refresh();   // 동의 카드 · 친구 수도 같이
        else Layout(force: true);
    }

    private void StyleChips()
    {
        if (placeChips == null) return;
        for (int i = 0; i < placeChips.Length && i < ChipCount; i++)
        {
            var b = placeChips[i];
            if (b == null) continue;
            bool on = ChipOn(i);
            var body = b.GetComponent<Image>();
            if (body != null)
            {
                var c = Color.Lerp(ChipOffBg, ChipColors[i], 0.42f);
                body.color = on ? new Color(c.r, c.g, c.b, 0.95f) : ChipOffBg;
            }
            var label = b.transform.Find("Label")?.GetComponent<Text>();
            if (label != null)
            {
                label.text = ChipWord(i);
                label.color = on ? Color.white : new Color(0.91f, 0.93f, 0.945f, 0.55f);
            }
            var icon = b.transform.Find("Icon")?.GetComponent<Image>();
            if (icon != null) icon.color = on ? Color.white : new Color(1f, 1f, 1f, 0.4f);
        }
    }

    // 칩 줄 · 안내 한 줄 — 친구 수 칩이 있으면 그 아래, 없으면 그 자리. 검색 중 · 단골가게 보기 · 동의 카드 아래에선 숨긴다
    private void UpdateChipRail()
    {
        if (placeChipRail == null) return;
        bool show = !Searching && !regularFocus && !ConsentUp;
        if (placeChipRail.gameObject.activeSelf != show) placeChipRail.gameObject.SetActive(show);
        var box = ChipBox;
        float top = -30f;
        if (box != null && box.activeSelf) top -= ((RectTransform)box.transform).rect.height + chipRailGap;
        if (top != railY)
        {
            railY = top;
            var p = placeChipRail.anchoredPosition;
            placeChipRail.anchoredPosition = new Vector2(p.x, top);
        }
        if (placeHint == null) return;
        string hint = show ? PlaceHintText() : null;
        var hb = (RectTransform)placeHint.transform.parent;
        if (hb.gameObject.activeSelf != (hint != null)) hb.gameObject.SetActive(hint != null);
        if (hint == null) return;
        if (placeHint.text != hint) placeHint.text = hint;
        float y = top - placeChipRail.rect.height - 12f;
        if (hb.anchoredPosition.y != y) hb.anchoredPosition = new Vector2(hb.anchoredPosition.x, y);
    }

    // 지금 보는 넓이에서 서버가 주지 않는 켜진 칩
    private string PlaceHintText()
    {
        if (!HasPlaceLayer || viewport.rect.width < 1f) return null;
        double span = ViewSpan(out _, out _, out _, out _);
        if (span > SpanOthers) return L("더 확대하면 장소가 보여요", "Zoom in to see places", "拡大すると場所が表示されます", "放大后可查看地点", "Acerca para ver lugares");
        if (ChipOn(MapChip.Stores) && span > SpanStores) return L("더 확대하면 가게도 보여요", "Zoom in to see stores too", "拡大するとお店も表示されます", "放大后也可查看店铺", "Acerca para ver también tiendas");
        return null;
    }

    // ── 받기 ─────────────────────────────────────────────────
    private void PlacesUpdate()
    {
        UpdateChipRail();
        if (!HasPlaceLayer || regularFocus || ConsentUp || viewport.rect.width < 1f) return;
        var key = (origin.x, origin.y, zoom, viewport.rect.width);
        if (key != placeViewKey) { placeViewKey = key; placeMovedAt = Time.unscaledTime; }
        if (placeCo != null || anim != null || prevPinch >= 0f) return;
        if (Time.unscaledTime - placeMovedAt < placeFetchDelay || Time.unscaledTime < placeRetryAt) return;

        double span = ViewSpan(out double s, out double w, out double n, out double e);
        string kinds = PlaceKinds();
        if (kinds.Length == 0) return;
        // 「더 확대하면」이라 한 종류 — 받아 둔 범위가 그 넓이보다 넓었고 지금 화면은 그 안이면 다시 (같은 범위로 같은 답을 받았으면 다시 묻지 않는다)
        double boxSpan = hasPlaceBox ? Span(pS, pW, pN, pE) : 0;
        bool need = !KindsCovered(kinds) || !hasPlaceBox || s < pS || n > pN || w < pW || e > pE
                    || Time.unscaledTime > placeFetchedAt + placeStaleSeconds
                    || placeMore > 0 && Time.unscaledTime > placeFetchedAt + 1.2f
                    || placeZoomIn.Contains("st") && span <= SpanStores * 0.97 && boxSpan > SpanStores * 0.95
                    || placeZoomIn.Count > (placeZoomIn.Contains("st") ? 1 : 0) && span <= SpanOthers * 0.97 && boxSpan > SpanOthers * 0.95
                    || placeCapped && (n - s) * (e - w) * 4 < (pN - pS) * (pE - pW);   // 덜어 낸 범위 — 크게 확대했으면 그 안을 다시
        if (!need) return;

        // 둘레를 조금 넉넉히 (반 화면씩) — 다만 가게가 오는 넓이의 90% 를 넘지 않게 (딱 맞추면 반올림으로 넘어 서버가 「더 확대하면」이라 한다)
        double limit = ChipOn(MapChip.Stores) && span <= SpanStores * 0.9 ? SpanStores * 0.9 : span <= SpanOthers * 0.9 ? SpanOthers * 0.9 : double.MaxValue;
        double grow = Math.Max(1.0, Math.Min(1.5, limit / Math.Max(span, 1e-9)));
        double padLat = (n - s) * (grow - 1) / 2, padLon = (e - w) * (grow - 1) / 2;
        s = Math.Max(-85, s - padLat); n = Math.Min(85, n + padLat);
        w = Math.Max(-180, w - padLon); e = Math.Min(180, e + padLon);
        placeCo = StartCoroutine(FetchPlaces(s, w, n, e, kinds));
    }

    // 지금 화면의 위경도 범위와 넓이 (서버와 같은 셈 — 위도 폭과 경도 폭×cos 중 큰 것)
    private double ViewSpan(out double s, out double w, out double n, out double e)
    {
        Vector2 v = viewport.rect.size;
        LatLon(ToNorm(Vector2.zero), out n, out w);
        LatLon(ToNorm(v), out s, out e);
        if (Spinning)   // 돌린 지도 — 네 모서리를 다 넣는다
        {
            LatLon(ToNorm(new Vector2(v.x, 0f)), out double n2, out double e2);
            LatLon(ToNorm(new Vector2(0f, v.y)), out double s2, out double w2);
            double nn = Math.Max(Math.Max(n, s), Math.Max(n2, s2)), ss = Math.Min(Math.Min(n, s), Math.Min(n2, s2));
            double ee = Math.Max(Math.Max(e, w), Math.Max(e2, w2)), ww = Math.Min(Math.Min(e, w), Math.Min(e2, w2));
            n = nn; s = ss; e = ee; w = ww;
        }
        n = Math.Min(85, n); s = Math.Max(-85, s);
        return Span(s, w, n, e);
    }

    private static double Span(double s, double w, double n, double e) => Math.Max(n - s, (e - w) * Math.Max(0.1, Math.Cos((s + n) / 2 * Math.PI / 180)));

    // 받아 둔 종류에 다 들어 있나 — 칩을 끄기만 했으면 다시 묻지 않는다 (받아 둔 것에서 숨긴다)
    private bool KindsCovered(string kinds)
    {
        foreach (var k in kinds.Split(',')) if (Array.IndexOf(placeKinds.Split(','), k) < 0) return false;
        return true;
    }

    private string PlaceKinds()
    {
        var k = new List<string>(4);
        if (ChipOn(MapChip.Places) || ChipOn(MapChip.PublicData) || ChipOn(MapChip.PublicOrgs)) k.Add("pl");
        if (ChipOn(MapChip.Stores)) k.Add("st");
        if (ChipOn(MapChip.PublicData)) k.Add("tour");
        if (ChipOn(MapChip.Transit)) k.Add("fac");
        return string.Join(",", k);
    }

    private IEnumerator FetchPlaces(double s, double w, double n, double e, string kinds)
    {
        var inv = CultureInfo.InvariantCulture;
        string url = Api(ApiConfig.MAIN_SERVER + "/api/map/places") + string.Format(inv, "?s={0:F5}&w={1:F5}&n={2:F5}&e={3:F5}&kinds={4}", s, w, n, e, kinds);
        long code = 0;
        string body = null;
#if UNITY_EDITOR
        if (EditorPlacesGet != null)
        {
            yield return null;
            (code, body) = EditorPlacesGet(url);
        }
        else
#endif
        {
            placeReq = UnityWebRequest.Get(url);
            placeReq.timeout = 15;
            yield return placeReq.SendWebRequest();
            code = placeReq.result == UnityWebRequest.Result.ConnectionError ? 0 : placeReq.responseCode;
            body = placeReq.downloadHandler != null ? placeReq.downloadHandler.text : null;
            placeReq.Dispose();
            placeReq = null;
        }
        placeCo = null;
        PlaceRespJson r = null;
        if (code == 200)
        {
            try { r = JsonUtility.FromJson<PlaceRespJson>(body ?? ""); }
            catch (Exception) { r = null; }
        }
        if (r == null || r.status != "ok")
        {
            placeRetryAt = Time.unscaledTime + (code == 429 ? 15f : 5f);   // 끊김 · 바쁨 — 조금 뒤 다시 (그동안 받아 둔 핀은 그대로)
            yield break;
        }
        TakePlaces(r, s, w, n, e, kinds);
    }

    private void TakePlaces(PlaceRespJson r, double s, double w, double n, double e, string kinds)
    {
        bool sameBox = hasPlaceBox && placeKinds == kinds && Math.Abs(s - pS) < 1e-6 && Math.Abs(n - pN) < 1e-6 && Math.Abs(w - pW) < 1e-6 && Math.Abs(e - pE) < 1e-6;
        pS = s; pW = w; pN = n; pE = e;
        hasPlaceBox = true;
        placeKinds = kinds;
        placeFetchedAt = Time.unscaledTime;
        placeZoomIn.Clear();
        placeCapped = false;
        bool more = false;
        var h = r.hidden;
        if (h != null)
        {
            void Note(string kind, string why)
            {
                if (why == "zoom_in") placeZoomIn.Add(kind);
                else if (why == "cap") placeCapped = true;
                else if (why == "more") more = true;
            }
            Note("pl", h.pl); Note("st", h.st); Note("tour", h.tour); Note("fac", h.fac);
        }
        placeMore = more ? (sameBox ? Math.Max(0, placeMore - 1) : 8) : 0;   // 같은 범위를 몇 번까지만 다시

        placeSpare.AddRange(placeItems);
        placeItems.Clear();
        if (r.items != null)
        {
            foreach (var x in r.items)
            {
                if (x == null || string.IsNullOrEmpty(x.id) || string.IsNullOrEmpty(x.n)) continue;
                int chip = ChipOf(x);
                if (chip < 0) continue;
                MapPlace p;
                if (placeSpare.Count > 0) { p = placeSpare[placeSpare.Count - 1]; placeSpare.RemoveAt(placeSpare.Count - 1); }
                else p = new MapPlace();
                p.kind = x.k; p.id = x.id; p.name = x.n; p.cat = x.c ?? ""; p.type = x.t ?? ""; p.svc = x.svc ?? ""; p.photo = x.ph ?? "";
                p.lat = x.la; p.lon = x.lo; p.chip = chip; p.n = NormD(x.la, x.lo);
                p.icon = IconOf(x);
                placeItems.Add(p);
            }
        }
        placeRefill = true;
        Layout();
    }

    // 어느 칩인가 — 목록과 같은 기준 (기관 자료는 관공서 · 학교 · 우체국/농협만 공공기관)
    private static int ChipOf(PlaceItemJson x)
    {
        switch (x.k)
        {
            case "pl":
                if (x.pub == 0) return (int)MapChip.Places;
                return FilterManager.ChipKey("publicData", x.c) == "publicData" ? (int)MapChip.PublicOrgs : (int)MapChip.PublicData;
            case "st": return (int)MapChip.Stores;
            case "tour": return (int)MapChip.PublicData;
            case "fac": return (int)MapChip.Transit;
        }
        return -1;
    }

    // 분류 그림 이름 — 목록 줄과 같은 셈 (PlaceListManager.PlaceIcon · TourAPIManager.CategoryOf · 가게 분류)
    private static string IconOf(PlaceItemJson x)
    {
        switch (x.k)
        {
            case "pl": return string.IsNullOrEmpty(x.c) || x.c == "anim" ? "3d" : x.c;
            case "st": return string.IsNullOrEmpty(x.c) ? "store" : x.c;
            case "tour": return x.c == "32" ? "stay" : "tour";
            case "fac":
                switch (x.t)
                {
                    case "train": return "train";
                    case "terminal": return "bus";
                    case "airport": return "airport";
                    default: return "subway";
                }
        }
        return "etc";
    }

    private Sprite PlaceSprite(string key, int chip)
    {
        if (placeIconMap.Count == 0 && placeIcons != null)
            foreach (var sp in placeIcons)
                if (sp != null) placeIconMap[sp.name.StartsWith("r0926_c_", StringComparison.Ordinal) ? sp.name.Substring(8) : sp.name] = sp;
        if (key != null && placeIconMap.TryGetValue(key, out var s)) return s;
        string fallback = chip == (int)MapChip.Stores ? "store" : chip == (int)MapChip.Transit ? "subway" : chip == (int)MapChip.PublicOrgs ? "gov" : chip == (int)MapChip.Places ? "3d" : "tour";
        return placeIconMap.TryGetValue(fallback, out s) ? s : null;
    }

    // ── 핀 ───────────────────────────────────────────────────
    // 칩마다 지도 픽셀 칸으로 묶는다 (칸이 지도에 붙어 있어 끌기만 할 땐 묶음이 바뀌지 않는다). 핀이 많으면 칸을 키운다
    private void LayoutPlaces(Vector2 v, bool force)
    {
        int used = 0;
        bool show = placePinTemplate != null && placeLayer != null && !regularFocus && HasPlaceLayer && !ConsentUp && placeItems.Count > 0;
        if (show)
        {
            if (placeRefill) { placeRefill = false; force = true; }
            if (placeGroupOf.Length < placeItems.Count) placeGroupOf = new int[Mathf.NextPowerOfTwo(placeItems.Count)];
            D2 m = MapSize;
            float radius = placeClusterRadius;
            for (int pass = 0; ; pass++)
            {
                placeGroups.Clear();
                placeGrid.Clear();
                float margin = radius + 80f;
                for (int i = 0; i < placeItems.Count; i++)
                {
                    placeGroupOf[i] = -1;
                    var it = placeItems[i];
                    if (!ChipOn(it.chip)) continue;
                    double px = it.n.x * m.x, py = it.n.y * m.y;
                    var q = SpinV(origin.x + px, origin.y + py);   // 지도를 돌렸으면 돌린 자리 (칸은 지도에 붙어 그대로)
                    if (q.x < -margin || q.y < -margin || q.x > v.x + margin || q.y > v.y + margin) continue;
                    var cell = ((long)Math.Floor(px / radius), (long)Math.Floor(py / radius), it.chip);
                    if (!placeGrid.TryGetValue(cell, out int g))
                    {
                        g = placeGroups.Count;
                        placeGrid[cell] = g;
                        placeGroups.Add(new PlaceGroup { sum = q, first = i, count = 1 });
                    }
                    else
                    {
                        var grp = placeGroups[g];
                        grp.sum += q;
                        grp.count++;
                        placeGroups[g] = grp;
                    }
                    placeGroupOf[i] = g;
                }
                if (placeGroups.Count <= placePinLimit || pass >= 3) break;
                radius *= 1.6f;
            }
            for (int g = 0; g < placeGroups.Count && used < placePinLimit; g++)
            {
                var grp = placeGroups[g];
                Vector2 pos = grp.sum / grp.count;
                if (pos.x < -80f || pos.y < -80f || pos.x > v.x + 80f || pos.y > v.y + 80f) continue;
                var it = placeItems[grp.first];
                var pin = PlacePinAt(used++);
                pin.group = g;
                string key = it.kind + ":" + it.id;
                if (force || pin.key != key) FillPlacePin(pin, it);
                if (pin.count != grp.count)
                {
                    pin.count = grp.count;
                    bool many = grp.count > 1;
                    if (pin.more != null && pin.more.activeSelf != many) pin.more.SetActive(many);
                    if (many && pin.moreText != null) pin.moreText.text = "+" + (grp.count - 1);
                }
                Place(pin.rt, pos);
                // 이름표 — 한 곳짜리만, 친구 · 상자 · 단골가게 · 먼저 놓인 장소 이름표와 겹치지 않을 때
                bool label = grp.count == 1;
                if (label)
                    foreach (var t in labelTaken)
                        if (Mathf.Abs(t.x - pos.x) < 220f && Mathf.Abs(t.y - pos.y) < 96f) { label = false; break; }
                if (pin.nameBox != null && pin.nameBox.activeSelf != label) pin.nameBox.SetActive(label);
                if (label) labelTaken.Add(pos);
            }
        }
        for (int i = used; i < placePins.Count; i++)
        {
            var pin = placePins[i];
            if (pin.go == null || !pin.go.activeSelf) continue;
            pin.go.SetActive(false);
            pin.key = null;
            pin.group = -1;
            pin.count = 0;
        }
    }

    private PlacePin PlacePinAt(int index)
    {
        while (placePins.Count <= index)
        {
            var go = Instantiate(placePinTemplate, placeLayer);
            go.name = "_";
            var t = go.transform;
            var pin = new PlacePin
            {
                go = go,
                rt = (RectTransform)t,
                ring = t.Find("Ring")?.GetComponent<Image>(),
                icon = t.Find("Ring/Face/Icon")?.GetComponent<Image>(),
                nameBox = t.Find("Name")?.gameObject,
                name = t.Find("Name/Text")?.GetComponent<Text>(),
                more = t.Find("More")?.gameObject,
                moreIn = t.Find("More/In")?.GetComponent<Image>(),
            };
            pin.moreText = pin.more != null ? pin.more.GetComponentInChildren<Text>(true) : null;
            var btn = go.GetComponent<Button>();
            if (btn != null) btn.onClick.AddListener(() => TapPlacePin(pin));
            placePins.Add(pin);
        }
        var found = placePins[index];
        if (!found.go.activeSelf) found.go.SetActive(true);
        return found;
    }

    private void FillPlacePin(PlacePin pin, MapPlace it)
    {
        pin.key = it.kind + ":" + it.id;
        pin.go.name = "Place_" + pin.key;
        var c = ChipColors[it.chip];
        if (pin.ring != null) pin.ring.color = c;
        if (pin.moreIn != null) pin.moreIn.color = c;
        if (pin.icon != null) { pin.icon.sprite = PlaceSprite(it.icon, it.chip); pin.icon.enabled = pin.icon.sprite != null; }
        if (pin.name != null) pin.name.text = Ellipsis(it.name ?? "", 12);
    }

    // 핀 — 한 곳이면 정보 창 · 묶음이면 그 자리로 확대, 끝까지 확대해도 겹치면 고르는 창
    private void TapPlacePin(PlacePin pin)
    {
        HidePick();
        if (pin.group < 0 || pin.group >= placeGroups.Count) return;
        var grp = placeGroups[pin.group];
        if (grp.count == 1) { OpenPlace(placeItems[grp.first]); return; }
        var members = new List<MapPlace>();
        for (int i = 0; i < placeItems.Count && i < placeGroupOf.Length; i++) if (placeGroupOf[i] == pin.group) members.Add(placeItems[i]);
        if (members.Count == 0) return;
        D2 min = members[0].n, max = min;
        foreach (var p in members)
        {
            min = new D2(Math.Min(min.x, p.n.x), Math.Min(min.y, p.n.y));
            max = new D2(Math.Max(max.x, p.n.x), Math.Max(max.y, p.n.y));
        }
        double w = viewport.rect.width;
        double spread = Math.Max((max.x - min.x) * w, (max.y - min.y) * w / mapAspect);   // 배율 1 에서 묶음의 폭
        if (spread * MaxZoom < placeClusterRadius * 1.2 || zoom >= MaxZoom * 0.98) { ShowPlacePick(members, 0); return; }
        StartAnim(new D2((min.x + max.x) / 2, (min.y + max.y) / 2), Clip(Math.Max(zoom * 3, placeClusterRadius * 2.4 / Math.Max(spread, 1e-9)), 1, MaxZoom));
    }

    // 한자리에 모인 장소 (한 건물의 가게들) — 친구 고르기와 같은 창. 다섯 곳이 넘으면 네 곳씩 + 「다음 곳 보기」
    private void ShowPlacePick(List<MapPlace> members, int page)
    {
        if (clusterPick == null || clusterPickList == null || rowTemplate == null) { OpenPlace(members[0]); return; }
        if (Searching) CloseSearch();
        ClearPick();
        int total = members.Count;
        int per = total > PickRows ? PickRows - 1 : PickRows;
        int pages = (total + per - 1) / per;
        page = ((page % pages) + pages) % pages;
        int start = page * per, end = Math.Min(total, start + per);
        Vector2 me = MyLatLon();
        for (int i = start; i < end; i++)
        {
            var p = members[i];
            var go = PickRow("PickPlace_" + p.kind + ":" + p.id, p.name, ChipWord(p.chip) + (me != Vector2.zero ? " · " + Dist(KmTo(me, p.lat, p.lon), true) : ""));
            var icon = go.transform.Find("RegularIcon");
            if (icon != null)
            {
                icon.gameObject.SetActive(true);
                var ring = icon.Find("Ring")?.GetComponent<Image>();
                if (ring != null) ring.color = ChipColors[p.chip];
                var ii = icon.Find("Ring/Face/Icon")?.GetComponent<Image>();
                if (ii != null) { ii.gameObject.SetActive(true); ii.sprite = PlaceSprite(p.icon, p.chip); }
                icon.Find("Ring/Face/Photo")?.gameObject.SetActive(false);
                var face = icon.GetComponent<Button>();
                if (face != null) { var place = p; face.onClick.AddListener(() => PickPlace(place)); }
            }
            var btn = go.GetComponent<Button>();
            if (btn != null) { var place = p; btn.onClick.AddListener(() => PickPlace(place)); }
        }
        if (pages > 1)
        {
            int next = page + 1;
            var go = PickRow("PickPlaceMore", L("다음 곳 보기 ›", "See more ›", "次を見る ›", "查看更多 ›", "Ver más ›"), (start + 1) + "–" + end + " / " + total);
            var btn = go.GetComponent<Button>();
            if (btn != null) btn.onClick.AddListener(() => ShowPlacePick(members, next));
        }
        if (clusterPickTitle != null) clusterPickTitle.text = string.Format(L("여기 모인 장소 {0}곳", "{0} places here", "ここに集まった場所 {0}件", "这里有{0}个地点", "{0} lugares aquí"), total);
        clusterPick.SetActive(true);
        LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)clusterPick.transform);
    }

    private GameObject PickRow(string goName, string name, string sub)
    {
        var go = Instantiate(rowTemplate, clusterPickList);
        go.name = goName;
        go.SetActive(true);
        go.transform.Find("Avatar")?.gameObject.SetActive(false);
        go.transform.Find("HuntIcon")?.gameObject.SetActive(false);
        go.transform.Find("RegularIcon")?.gameObject.SetActive(false);
        go.transform.Find("Sel")?.gameObject.SetActive(false);
        var nt = go.transform.Find("Name")?.GetComponent<Text>();
        if (nt != null) nt.text = Ellipsis(name ?? "", 18);
        var st = go.transform.Find("Sub")?.GetComponent<Text>();
        if (st != null) st.text = sub;
        pickRows.Add(go);
        return go;
    }

    private void PickPlace(MapPlace p)
    {
        HidePick();
        OpenPlace(p);
    }

    // 「두 번 누른 창」 — 장소 공유 링크로 연 것과 같은 길 (그 장소의 자료를 앱이 늘 받던 곳에서 다시 받아 채운다)
    private void OpenPlace(MapPlace it)
    {
        if (it == null || placeOpening) return;
        var rows = placeRows != null ? placeRows : R0926Regulars.I != null ? R0926Regulars.I.rows : null;
        if (rows == null) return;
        var p = new R0926PlaceLink.Place
        {
            kind = it.kind, id = it.id, name = it.name, svc = it.svc, type = it.type, photo = it.photo,
            ctype = it.kind == "tour" ? it.cat : null, lat = it.lat, lon = it.lon,
        };
        placeOpening = true;
        StartCoroutine(OpenPlaceRoutine(p, rows));
    }

    private IEnumerator OpenPlaceRoutine(R0926PlaceLink.Place p, R0926PlaceRows rows)
    {
        object data = null;
        yield return R0926PlaceLink.Fetch(p, d => data = d);
        placeOpening = false;
        if (data == null || !rows.OpenInfo(data, p.id, p.lat, p.lon, p.name, ok => { if (!ok) PlaceFailed(); })) PlaceFailed();
    }

    private static void PlaceFailed()
    {
        if (ToastManager.Instance != null)
            ToastManager.Instance.ShowWarning(L("정보를 불러오지 못했어요", "Couldn't load the info", "情報を読み込めませんでした", "无法加载信息", "No se pudo cargar la información"));
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 장소 상태</summary>
    public int EditorPlaceCount => placeItems.Count;
    public bool EditorPlaceBusy => placeCo != null;
    public string EditorPlaceHint => placeHint != null && placeHint.transform.parent.gameObject.activeSelf ? placeHint.text : null;
    public void EditorSetChips(int mask) { chipMask = mask & ((1 << ChipCount) - 1); StyleChips(); if (viewport != null && isActiveAndEnabled) Layout(force: true); }
    public void EditorPlacesReset() { PlacesClear(); placeRetryAt = 0f; }
#endif
}
