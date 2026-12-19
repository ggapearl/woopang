using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;

/// <summary>
/// 해외 장소 — Overture Maps Places (12-19 대표님 「해외DB 매니저를 새로 만들어서 제공하도록」).
/// 일곱 번째 데이터 매니저 — 한국 밖에서만 받는다 (한국은 공공DB: 근처 가게 StoreManager · 관광공사 TourAPIManager).
/// 앱에서는 한국과 똑같이 움직인다 (12-19 대표님 「앱작동 및 분류, 카테고리 선택해서 보이도록 하는 로직은 우리나라에서 사용하는 것과
/// 다를 바 없이 동일하게」):
///  · 분류는 칩 8개 이름 그대로(shop · food · cafe · stay · park · sport · landmark · toilet — 종교 · 문화는 서버가 landmark 로)
///    · 칩은 근처 가게와 같은 「공공데이터」(filterKey stores) · 분류를 고르면 그 분류만 (ShouldShow · FilterManager.PassesSourceOrCategory)
///  · 가게류(food · cafe · shop)는 근처 가게처럼 50m · 20곳 · 25m 마다 다시, 넓게 보는 것은 관광공사처럼 5km · 100곳 · 1km 마다 다시
///  · '전체'에서 가게류는 근처 가게 한도(maxStoreObjects) · 숙소는 관광공사 숙박 한도(maxStayObjects)를 같이 쓴다 (FilterManager)
///  · 사진이 없다 — 큐브 앞면 · 목록 줄은 분류 스티커(Resources/PublicIcons)
///  · 상세 만든 사람 줄 「Presented by Overture Maps Foundation」(DoubleTap3D.CreatedByLine) · 정보 글 끝에 출처
///  · 서버가 「여기는 없음」(no_region — 한국 · 아직 안 넣은 나라 · 바다)이면 30분 쉬고, 그 사이 5km 넘게 움직이면 바로 다시 묻는다
/// </summary>
public class WorldManager : MonoBehaviour, IPlaceCacheProvider, IPlaceCacheLoadTime
{
    private static WorldManager instance;
    private static float nextLookAt;
    /// <summary>못 찾았으면 2초에 한 번만 다시 찾는다 — 거리 흐림(R0926DistanceFade)이 매 프레임 부른다</summary>
    public static WorldManager Instance
    {
        get
        {
            if (instance == null && Time.unscaledTime >= nextLookAt)
            {
                instance = FindAnyObjectByType<WorldManager>(FindObjectsInactive.Include);
                if (instance == null) nextLookAt = Time.unscaledTime + 2f;
            }
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { instance = null; nextLookAt = 0f; }

    public const string Prefix = "world_";
    public const string SourceName = "World";
    private const string KeyName = "stores";   // 한국의 근처 가게와 같은 「공공데이터」 칩
    private static readonly string[] Categories = { "shop", "food", "cafe", "stay", "park", "sport", "landmark", "toilet" };

#if UNITY_EDITOR
    public static string EditorBase;   // 플레이 시험 — 내 PC 시험 서버에서 받는다 (끝나면 null)
#endif
    private static string NearUrl
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorBase)) return EditorBase.TrimEnd('/') + "/api/world/near";
#endif
            return ApiConfig.WORLD_NEAR;
        }
    }

    public GameObject samplePrefab;
    [SerializeField] private GameObject indicatorOnlyPrefab;

    [Header("가게류 — 근처 가게(StoreManager)와 같은 값")]
    [Tooltip("이 반경(m) 안의 음식점 · 카페 · 샵만 받는다 — 서버 허용 10~200")]
    [SerializeField] private int nearRadius = 50;
    [Tooltip("한 번에 받는 가게류 수 — 서버 허용 1~50")]
    [SerializeField] private int nearLimit = 20;
    [Tooltip("마지막으로 받은 자리에서 이만큼(m) 움직이면 다시 묻는다")]
    [SerializeField] private float refetchMeters = 25f;

    [Header("넓게 — 관광공사(TourAPIManager)처럼")]
    [Tooltip("이 반경(m) 안의 랜드마크 · 공원 · 숙소 · 스포츠 · 화장실을 받는다 — 서버 허용 300~5000")]
    [SerializeField] private int wideRadius = 5000;
    [Tooltip("한 번에 받는 수 (가까운 순) — 서버 허용 1~100")]
    [SerializeField] private int wideLimit = 100;
    [Tooltip("넓은 쪽은 이만큼(m) 움직였을 때만 다시 받는다 (그 사이엔 가게류만)")]
    [SerializeField] private float wideRefetchMeters = 1000f;
    [Tooltip("같은 자리여도 이만큼(초) 지나면 넓은 쪽도 다시 받는다")]
    [SerializeField] private float wideRefreshSeconds = 1800f;

    [Header("공통")]
    [Tooltip("다시 묻는 최소 간격 (초)")]
    [SerializeField] private float minFetchInterval = 8f;
    [Tooltip("이보다 빠르면(km/h — 차 · 지하철) 다시 묻지 않는다")]
    [SerializeField] private float maxFetchSpeedKmh = 25f;
    [Tooltip("여기엔 해외 장소가 없을 때(한국 · 아직 안 넣은 나라) 쉬는 시간 (초)")]
    [SerializeField] private float dormantSeconds = 1800f;
    [Tooltip("쉬는 중이어도 이만큼(m) 움직이면 다시 묻는다 (비행기에서 내린 뒤)")]
    [SerializeField] private float wakeMeters = 5000f;
    [SerializeField] private int poolSize = 8;

    private readonly Dictionary<string, GameObject> spawnedObjects = new Dictionary<string, GameObject>();
    private readonly Dictionary<string, WorldData> placeDataMap = new Dictionary<string, WorldData>();
    private readonly Dictionary<string, GameObject> indicatorOnlyObjects = new Dictionary<string, GameObject>();
    private readonly Queue<GameObject> objectPool = new Queue<GameObject>();
    private readonly Queue<GameObject> indicatorOnlyPool = new Queue<GameObject>();
    private readonly List<CachedPlaceData> lightCache = new List<CachedPlaceData>();
    private Dictionary<string, bool> currentFilters;

    private bool isCacheReady;
    private bool cacheReadyEventFired;
    public event System.Action CacheBecameReady;

    private bool fetching;
    private bool hasFetchPos;
    private double fetchLat, fetchLon;
    private float lastFetchAt = -999f;
    private float dormantUntil;
    private float backoffUntil;
    private int fails;
    private bool parseErrorLogged;
    private FilterManager fm;

    private List<WorldData> nearItems;   // 가게류 (50m)
    private List<WorldData> wideItems;   // 넓게 보는 것 (5km)
    private bool wideHasPos;
    private double wideLat, wideLon;
    private float wideAt = -999f;

    private void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
    }

    private void Start()
    {
        // 칩 값은 FilterManager 가 곧 넣는다 — 먼저 넣었으면 그대로 (근처 가게와 같은 저장값을 읽는다)
        if (currentFilters == null)
        {
            currentFilters = new Dictionary<string, bool>
            {
                { "petFriendlyOnly", PlayerPrefs.GetInt("Filter_PetFriendly_V3", 0) == 1 },
                { KeyName, PlayerPrefs.GetInt("Filter_Stores_V1", 1) == 1 },
                { "categoryFilter", PlayerPrefs.GetInt("Filter_Category_V1", 0) != 0 }
            };
        }
        StartCoroutine(InitializeObjectPool());
        if (FindFm() != null) fm.RegisterCacheProvider(this);
    }

    private void OnEnable() => StartCoroutine(FollowPosition());

    private void OnDisable() => fetching = false;   // 꺼지면 받던 코루틴이 멈춘다 — 다시 켜지면 새로 묻게

    private FilterManager FindFm()
    {
        if (fm == null) fm = FindAnyObjectByType<FilterManager>(FindObjectsInactive.Include);
        return fm;
    }

    // 오프닝이 걷힌 뒤 한가한 프레임에 하나씩 (근처 가게와 같다)
    private IEnumerator InitializeObjectPool()
    {
        if (samplePrefab == null) yield break;
        while (objectPool.Count + spawnedObjects.Count < poolSize)
        {
            yield return null;
            if (!SpawnPace.Idle) continue;
            GameObject obj = NewObject();
            obj.SetActive(false);
            objectPool.Enqueue(obj);
            SpawnPace.Took();
        }
    }

    // ── 받기 ──

    private bool TryHere(out double lat, out double lon)
    {
        lat = lon = 0;
        if (FindFm() != null)
        {
            Vector2 h = fm.Here;
            if (h.x != 0f || h.y != 0f) { lat = h.x; lon = h.y; return true; }
        }
        return GeoHere.TryGet(out lat, out lon, out _);
    }

    private bool NeedWide(double lat, double lon) =>
        !wideHasPos || Time.realtimeSinceStartup - wideAt >= wideRefreshSeconds || GeoHere.Meters(wideLat, wideLon, lat, lon) >= wideRefetchMeters;

    // 걸으면서 따라간다 — 첫 목록은 FilterManager(RefreshAllCaches · 못 받으면 다시 받기)가 묻는다
    private IEnumerator FollowPosition()
    {
        var wait = new WaitForSeconds(3f);
        while (true)
        {
            yield return wait;
            if (BootOverlay.Showing || !isCacheReady || fetching) continue;
            float now = Time.realtimeSinceStartup;
            if (now < backoffUntil) continue;
            if (!TryHere(out double lat, out double lon)) continue;
            bool movedFar = hasFetchPos && GeoHere.Meters(fetchLat, fetchLon, lat, lon) >= wakeMeters;
            if (now < dormantUntil && !movedFar) continue;
            if (dormantUntil > 0f)
            {
                dormantUntil = 0f;   // 쉬는 시간이 끝났거나 멀리 왔다 — 자리와 상관없이 한 번 다시 묻는다
                StartCoroutine(Fetch(lat, lon, true));
                continue;
            }
            if (now - lastFetchAt < minFetchInterval) continue;
            if (fm != null && fm.CurrentSpeedKmh > maxFetchSpeedKmh) continue;
            if (hasFetchPos && GeoHere.Meters(fetchLat, fetchLon, lat, lon) < refetchMeters) continue;
            StartCoroutine(Fetch(lat, lon, NeedWide(lat, lon)));
        }
    }

    private IEnumerator Fetch(double lat, double lon, bool wide)
    {
        fetching = true;
        lastFetchAt = Time.realtimeSinceStartup;
        string url = NearUrl
            + "?lat=" + lat.ToString("F6", CultureInfo.InvariantCulture)
            + "&lon=" + lon.ToString("F6", CultureInfo.InvariantCulture)
            + "&near_radius=" + nearRadius.ToString(CultureInfo.InvariantCulture)
            + "&near_limit=" + nearLimit.ToString(CultureInfo.InvariantCulture)
            + "&wide_radius=" + wideRadius.ToString(CultureInfo.InvariantCulture)
            + "&wide_limit=" + wideLimit.ToString(CultureInfo.InvariantCulture)
            + (wide ? "" : "&wide=0");
        using (UnityWebRequest req = UnityWebRequest.Get(url))
        {
            req.timeout = 10;
            yield return req.SendWebRequest();
            fetching = false;
            if (this == null) yield break;

            if (req.result != UnityWebRequest.Result.Success)
            {
                if (req.responseCode == 404) Sleep(lat, lon);                                       // 서버에 아직 해외 길이 없다
                else if (req.responseCode == 429) backoffUntil = Time.realtimeSinceStartup + 60f;  // 너무 자주 물었다
                else Fail();                                                                        // 끊김 · 서버 오류 — FilterManager 도 다시 받는다
                yield break;
            }

            WorldResponse res = null;
            try { res = JsonConvert.DeserializeObject<WorldResponse>(req.downloadHandler.text); }
            catch (System.Exception ex)
            {
                if (!parseErrorLogged) { parseErrorLogged = true; Debug.LogError($"[WorldManager] 해외 장소 목록을 읽지 못함: {ex.Message}"); }
            }
            if (res == null) { Sleep(lat, lon); yield break; }   // 해외 길이 아닌 응답 — 404 와 같이 쉰다
            if (!res.ok) { Fail(); yield break; }
            fails = 0;
            if (res.status == "no_region") { Sleep(lat, lon); yield break; }
            var near = new List<WorldData>();
            var far = new List<WorldData>();
            if (res.items != null)
                foreach (var w in res.items)
                    if (w != null) (IsShopCategory(w.category) ? near : far).Add(w);
            RememberReads(res.items);
            nearItems = near;
            if (wide)
            {
                wideItems = far;
                wideHasPos = true;
                wideLat = lat;
                wideLon = lon;
                wideAt = Time.realtimeSinceStartup;
            }
            Adopt(lat, lon);
        }
    }

    // 서버가 보낸 「읽는 줄」을 기억해 둔다 — AR 이름표 · 목록 · 정보 창이 이름으로 찾아 쓴다 (R0926Romanizer.ReadFor)
    private static void RememberReads(List<WorldData> items)
    {
        if (items == null) return;
        foreach (var w in items) if (w != null) R0926Romanizer.Remember(w.name, w.name_read, w.name_lang);
    }

    private void Fail()
    {
        fails++;
        backoffUntil = Time.realtimeSinceStartup + Mathf.Min(120f, 8f * Mathf.Pow(2f, Mathf.Min(fails, 4)));
    }

    // 빈 목록으로 준비를 마치고 쉰다 — 배분 · 다시 받기가 기다리지 않게
    private void Sleep(double lat, double lon)
    {
        dormantUntil = Time.realtimeSinceStartup + dormantSeconds;
        nearItems = null;
        wideItems = null;
        wideHasPos = false;
        Adopt(lat, lon);
    }

    private void Adopt(double lat, double lon)
    {
        bool wasReady = isCacheReady;
        hasFetchPos = true;
        fetchLat = lat;
        fetchLon = lon;
        lightCache.Clear();
        var keep = new HashSet<string>();
        Take(nearItems, keep);
        Take(wideItems, keep);
        // 떠 있는 곳 정보는 배분이 거둘 때까지 둔다
        var drop = new List<string>();
        foreach (var id in placeDataMap.Keys)
            if (!keep.Contains(id) && !spawnedObjects.ContainsKey(id) && !indicatorOnlyObjects.ContainsKey(id)) drop.Add(id);
        foreach (var id in drop) placeDataMap.Remove(id);

        MarkCacheReady();
        if (wasReady && FindFm() != null) fm.TriggerReallocation();   // 처음은 CacheBecameReady 로 배분이 다시 돈다
    }

    private void Take(List<WorldData> items, HashSet<string> keep)
    {
        if (items == null) return;
        foreach (var w in items)
        {
            if (lightCache.Count >= MaxCacheSize) return;
            if (w == null || string.IsNullOrEmpty(w.id) || (w.lat == 0 && w.lon == 0) || keep.Contains(w.id) || !Known(w.category)) continue;
            keep.Add(w.id);
            placeDataMap[w.id] = w;
            lightCache.Add(new CachedPlaceData
            {
                uniqueId = Prefix + w.id,
                rawId = w.id,
                displayName = w.name ?? "",
                latitude = w.lat,
                longitude = w.lon,
                altitude = 0,
                category = w.category,
                sourceManager = SourceName,
                modelType = "cube",
                petFriendly = false,   // 해외 자료엔 애견동반이 없다 — 애견동반을 켜면 숨는다 (근처 가게와 같다)
                filterKey = KeyName
            });
        }
    }

    private void MarkCacheReady()
    {
        isCacheReady = true;
        LastLoadedAt = Time.realtimeSinceStartup;
        if (cacheReadyEventFired) return;
        cacheReadyEventFired = true;
        CacheBecameReady?.Invoke();
    }

#if UNITY_EDITOR
    /// <summary>시험용 — 쉬는 중 · 기다리는 중을 풀고 지금 자리로 바로 묻는다 (넓은 쪽 포함)</summary>
    public void EditorRefetch()
    {
        dormantUntil = backoffUntil = 0f;
        fails = 0;
        if (!fetching && isActiveAndEnabled && TryHere(out double lat, out double lon)) StartCoroutine(Fetch(lat, lon, true));
    }

    public bool EditorDormant => Time.realtimeSinceStartup < dormantUntil;
    public bool EditorFetching => fetching;
#endif

    // ── 보이기 ──

    private static bool Known(string category) => System.Array.IndexOf(Categories, category) >= 0;

    /// <summary>근처 가게 한도(maxStoreObjects)를 같이 쓰는 분류 — 음식점 · 카페 · 샵 (FilterManager 배분)</summary>
    public static bool IsShopCategory(string category) => category == "food" || category == "cafe" || category == "shop";

    /// <summary>분류 스티커 (큐브 앞면 · 목록 줄 그림) — 근처 가게 · 공공데이터 스티커와 같은 모양</summary>
    public static string StickerPath(string category) => "PublicIcons/" + (Known(category) ? category : "landmark");

    /// <summary>정보 창 글 — 오브젝트를 띄울 때와 목록 사진으로 열 때(R0926PlaceInfo) 같은 값</summary>
    public static void ConfigureInfo(DoubleTap3D dt, WorldData w)
    {
        if (dt == null || w == null) return;
        dt.SetInfoImages(
            sprite1: null,
            sprite2: null,
            petFriendly: false,
            separateRestroom: false,
            description: null,
            name: w.name,
            id: -1,
            username: DoubleTap3D.OvertureBy,   // 「Presented by Overture Maps Foundation」
            instagramId: null,
            tel: string.IsNullOrEmpty(w.tel) ? null : w.tel,
            address: string.IsNullOrEmpty(w.addr) ? null : w.addr,
            overview: Overview(w),
            petInfo: null);
        dt.InfoSource = w;
    }

    /// <summary>종류 · 누리집 / 출처 (원 출처 — meta · Foursquare …)</summary>
    public static string Overview(WorldData w)
    {
        var sb = new System.Text.StringBuilder();
        string kind = KindText(w.kind);
        if (kind.Length > 0) sb.Append(kind);
        if (!string.IsNullOrEmpty(w.web)) sb.Append(sb.Length > 0 ? "\n" : "").Append(w.web);
        if (sb.Length > 0) sb.Append("\n\n");
        sb.Append(R0926LocalizedText.Say("출처: ", "Source: ", "出典: ", "来源: ", "Fuente: "));
        sb.Append(DoubleTap3D.OvertureBy);
        if (!string.IsNullOrEmpty(w.src)) sb.Append(" (").Append(w.src).Append(')');
        return sb.ToString();
    }

    /// <summary>Overture 종류 이름 — "casual_eatery" → "Casual eatery"</summary>
    public static string KindText(string kind)
    {
        if (string.IsNullOrEmpty(kind)) return "";
        string s = kind.Replace('_', ' ').Trim();
        return s.Length == 0 ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1);
    }

    /// <summary>
    /// 칩 · 분류 — 분류를 고른 동안은 그 분류만, '전체'면 「공공데이터」 칩. 애견동반을 켜면 숨긴다 (근처 가게 StoreManager.ShouldShow 와 같다)
    /// </summary>
    private bool ShouldShow(string category)
    {
        if (currentFilters == null) return true;
        if (currentFilters.TryGetValue("petFriendlyOnly", out bool petOnly) && petOnly) return false;
        if (currentFilters.TryGetValue("categoryFilter", out bool categoryActive) && categoryActive)
        {
            string want = FilterManager.ActiveCategoryNow;
            return string.IsNullOrEmpty(want) || want == category;
        }
        return !currentFilters.TryGetValue(KeyName, out bool on) || on;
    }

    private string CategoryOfId(string rawId)
    {
        if (rawId != null && placeDataMap.TryGetValue(rawId, out WorldData w)) return w.category;
        var c = rawId != null ? lightCache.Find(x => x.rawId == rawId) : null;
        return c != null ? c.category : "landmark";
    }

    private bool InRange(WorldData w, float maxDist)
    {
        if (!TryHere(out double lat, out double lon)) return true;
        return GeoHere.Meters(lat, lon, w.lat, w.lon) <= maxDist;
    }

    public void ApplyFilters(Dictionary<string, bool> filters)
    {
        if (filters == null) return;
        currentFilters = new Dictionary<string, bool>(filters);
        foreach (var kvp in spawnedObjects)
            if (kvp.Value != null) kvp.Value.SetActive(ShouldShow(CategoryOfId(kvp.Key)));
        foreach (var kvp in indicatorOnlyObjects)
            if (kvp.Value != null) kvp.Value.SetActive(ShouldShow(CategoryOfId(kvp.Key)));
    }

    public void UpdateDistanceFilter(float maxDistance, float currentLat, float currentLon)
    {
        foreach (var kvp in spawnedObjects)
        {
            GameObject obj = kvp.Value;
            if (obj == null) continue;
            bool show = ShouldShow(CategoryOfId(kvp.Key));
            if (show && placeDataMap.TryGetValue(kvp.Key, out WorldData w))
                show = GeoHere.Meters(currentLat, currentLon, w.lat, w.lon) <= maxDistance;
            if (obj.activeSelf != show) obj.SetActive(show);
        }
    }

    public void SetAllRenderersVisible(bool visible)
    {
        foreach (var kvp in spawnedObjects)
        {
            if (kvp.Value == null) continue;
            var anchor = kvp.Value.GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true);
            if (anchor != null) anchor.SetForceHideRenderers(!visible);
        }
    }

    public void SetAllObjectsVisible(bool visible)
    {
        if (visible)
        {
            float maxDist = PlayerPrefs.GetFloat("MaxDisplayDistance", 5000f);
            if (TryHere(out double lat, out double lon)) UpdateDistanceFilter(maxDist, (float)lat, (float)lon);
            else ApplyFilters(currentFilters);
            return;
        }
        foreach (var kvp in spawnedObjects)
            if (kvp.Value != null) kvp.Value.SetActive(false);
    }

    public Dictionary<string, WorldData> GetPlaceDataMap() => placeDataMap;
    public Dictionary<string, GameObject> GetSpawnedObjects() => spawnedObjects;
    public Dictionary<string, GameObject> GetIndicatorOnlyObjects() => indicatorOnlyObjects;

    public int GetVisibleObjectCount()
    {
        int count = 0;
        foreach (var kvp in spawnedObjects)
            if (kvp.Value != null && kvp.Value.activeSelf) count++;
        return count;
    }

    // ── 만들기 ──

    private GameObject CreateObject(WorldData w)
    {
        GameObject obj = BuildObject(w);
        if (obj != null)
        {
            var display = obj.GetComponentInChildren<ImageDisplayController>(true);
            if (display != null) display.SetBaseMapFromResources(StickerPath(w.category));
        }
        return obj;
    }

    private GameObject BuildObject(WorldData w)
    {
        if (HiddenPlaces.IsHidden(Prefix + w.id) || samplePrefab == null) return null;
        GameObject obj = GetFromPool();
        if (obj == null) return null;

        bool show = ShouldShow(w.category) && InRange(w, PlayerPrefs.GetFloat("MaxDisplayDistance", 5000f));
        Target target = obj.GetComponentInChildren<Target>(true);
        if (!show && target != null) target.enabled = false;   // 켜는 순간 인디케이터가 등록되지 않게

        obj.SetActive(true);
        obj.name = "World_" + w.id;
        if (!Setup(obj, w))
        {
            if (target != null) target.enabled = true;
            ReturnToPool(obj);
            return null;
        }
        if (!show)
        {
            obj.SetActive(false);
            if (target != null) target.enabled = true;
        }
        ARObjectZoomController.Fit(obj);   // 핀치 줌 중에 뜨거나 풀에서 다시 꺼내도 지금 배율로
        spawnedObjects[w.id] = obj;
        return obj;
    }

    private bool Setup(GameObject obj, WorldData w)
    {
        var doubleTap = obj.GetComponentInChildren<DoubleTap3D>(true);
        var anchor = obj.GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true);
        var target = obj.GetComponentInChildren<Target>(true);
        if (doubleTap == null || anchor == null || target == null) return false;

        ConfigureInfo(doubleTap, w);
        doubleTap.SetImageUrls(new List<string>(), false);   // 사진 없음 — 우팡 서버에서 찾지 않는다
        anchor.SetCoordinatesAndCreateAnchor(w.lat, w.lon, 0);   // 땅 높이 (근처 가게와 같다)
        target.PlaceName = string.IsNullOrEmpty(w.name)
            ? R0926LocalizedText.Say("알 수 없는 장소", "Unknown place", "不明な場所", "未知地点", "Lugar desconocido")
            : w.name;
        target.placeId = w.id;
        target.gpsLatitude = w.lat;    // 거리 · 길 안내 화살표 (R0926DetailGuide) — 앵커가 아직 없어도
        target.gpsLongitude = w.lon;
        target.TargetColor = DataManager.GetCategoryColor(w.category);
        return true;
    }

    private GameObject GetFromPool()
    {
        while (objectPool.Count > 0)
        {
            GameObject obj = objectPool.Dequeue();
            if (obj == null) continue;
            var doubleTap = obj.GetComponentInChildren<DoubleTap3D>(true);
            if (doubleTap != null) doubleTap.ResetData();
            return obj;
        }
        if (spawnedObjects.Count >= poolSize * 4) return null;
        return NewObject();
    }

    // 본(관광공사 큐브)에는 앞면에 그림을 붙이는 부품이 없다 — 만들 때 붙인다 (StoreManager.NewObject 와 같다)
    private GameObject NewObject()
    {
        GameObject obj = Instantiate(samplePrefab, Vector3.zero, Quaternion.identity);
        if (obj.GetComponentInChildren<ImageDisplayController>(true) != null) return obj;
        var doubleTap = obj.GetComponentInChildren<DoubleTap3D>(true);
        var face = doubleTap != null ? doubleTap.GetComponent<Renderer>() : null;
        if (face == null) { Debug.LogError("[WorldManager] 오브젝트 본에 앞면이 없음"); return obj; }
        var display = obj.AddComponent<ImageDisplayController>();
        display.cubeRenderer = face;
        display.doubleTap3DScript = doubleTap;
        return obj;
    }

    private void ReturnToPool(GameObject obj)
    {
        if (obj == null) return;
        var display = obj.GetComponentInChildren<ImageDisplayController>(true);
        if (display != null) display.ClearImages();
        var doubleTap = obj.GetComponentInChildren<DoubleTap3D>(true);
        if (doubleTap != null) doubleTap.ReleasePhotos();
        obj.SetActive(false);
        objectPool.Enqueue(obj);
    }

    // ============================================================
    // IPlaceCacheProvider
    // ============================================================

    public string FilterKey => KeyName;
    public int MaxCacheSize => 150;   // 가게류 20 + 넓게 100
    public bool IsCacheReady => isCacheReady;
    public float LastLoadedAt { get; private set; } = -1f;

    public List<CachedPlaceData> GetCachedPlaces() => lightCache;

    public bool SpawnFullObject(string rawId)
    {
        if (HiddenPlaces.IsHidden(Prefix + rawId)) return false;   // 이 기기에서 X 로 숨긴 장소
        if (spawnedObjects.ContainsKey(rawId)) return true;
        if (!placeDataMap.TryGetValue(rawId, out WorldData w)) return false;
        return CreateObject(w) != null;
    }

    public bool SpawnIndicatorOnly(string rawId)
    {
        if (HiddenPlaces.IsHidden(Prefix + rawId)) return false;
        if (indicatorOnlyObjects.ContainsKey(rawId)) return true;
        if (indicatorOnlyPrefab == null) return false;
        CachedPlaceData cached = lightCache.Find(c => c.rawId == rawId);
        if (cached == null) return false;

        GameObject obj = null;
        while (obj == null && indicatorOnlyPool.Count > 0) obj = indicatorOnlyPool.Dequeue();
        if (obj == null) obj = Instantiate(indicatorOnlyPrefab);
        obj.name = "Indicator_World_" + rawId;
        obj.SetActive(true);

        var target = obj.GetComponentInChildren<Target>(true);
        if (target != null)
        {
            target.PlaceName = cached.displayName;
            target.placeId = cached.rawId;
            target.gpsLatitude = cached.latitude;
            target.gpsLongitude = cached.longitude;
            target.TargetColor = DataManager.GetCategoryColor(cached.category);
        }
        var anchor = obj.GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true);
        if (anchor != null) anchor.SetCoordinatesAndCreateAnchor(cached.latitude, cached.longitude, 0);

        indicatorOnlyObjects[rawId] = obj;
        return true;
    }

    public void DespawnFullObject(string rawId)
    {
        if (!spawnedObjects.TryGetValue(rawId, out GameObject obj)) return;
        spawnedObjects.Remove(rawId);
        ReturnToPool(obj);
        ForgetIfGone(rawId);
    }

    public void DespawnIndicatorOnly(string rawId)
    {
        if (!indicatorOnlyObjects.TryGetValue(rawId, out GameObject obj)) return;
        indicatorOnlyObjects.Remove(rawId);
        ForgetIfGone(rawId);
        if (obj == null) return;
        obj.SetActive(false);
        indicatorOnlyPool.Enqueue(obj);
    }

    private bool InList(string rawId) => lightCache.Exists(c => c.rawId == rawId);

    // 새 목록에서 빠진 곳 — 떠 있는 동안 남겨 둔 정보를 배분이 거둔 뒤에 지운다 (목록 · 근처 모달에 남지 않게)
    private void ForgetIfGone(string rawId)
    {
        if (spawnedObjects.ContainsKey(rawId) || indicatorOnlyObjects.ContainsKey(rawId) || InList(rawId)) return;
        placeDataMap.Remove(rawId);
    }

    public HashSet<string> GetSpawnedFullIds()
    {
        var result = new HashSet<string>();
        foreach (string id in spawnedObjects.Keys) result.Add(Prefix + id);
        return result;
    }

    public HashSet<string> GetSpawnedIndicatorIds()
    {
        var result = new HashSet<string>();
        foreach (string id in indicatorOnlyObjects.Keys) result.Add(Prefix + id);
        return result;
    }

    public void RefreshCache(float lat, float lon)
    {
        float now = Time.realtimeSinceStartup;
        if (now < dormantUntil)
        {
            MarkCacheReady();   // 쉬는 중 — 빈 목록 그대로 받은 것으로 (다시 받기가 계속 묻지 않게)
            return;
        }
        if (fetching || now < backoffUntil || !isActiveAndEnabled) return;
        StartCoroutine(Fetch(lat, lon, NeedWide(lat, lon)));
    }

    /// <summary>앵커 생성에 실패한 오브젝트만 선별하여 재시도 — FilterManager.AllocationLoop 가 매 tick 호출</summary>
    public void RetryFailedAnchors()
    {
        RetryFailedAnchorsIn(spawnedObjects);
        RetryFailedAnchorsIn(indicatorOnlyObjects);
    }

    private static void RetryFailedAnchorsIn(Dictionary<string, GameObject> objects)
    {
        foreach (var kvp in objects)
        {
            if (kvp.Value == null || !kvp.Value.activeSelf) continue;
            var anchor = kvp.Value.GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true);
            if (anchor == null || anchor.IsAnchorCreated || anchor.IsRetrying) continue;
            anchor.RecreateAnchor();
        }
    }
}

/// <summary>해외 장소 한 곳 — 서버 /api/world/near 의 items 한 줄</summary>
[System.Serializable]
public class WorldData
{
    public string id { get; set; }              // "ov_<Overture 번호>"
    public string name { get; set; }
    public string category { get; set; }        // 칩 8개 중 하나
    public string kind { get; set; }            // Overture 종류 그대로 (casual_eatery · art_gallery …)
    public string addr { get; set; }
    public double lat { get; set; }
    public double lon { get; set; }
    public string tel { get; set; }
    public string web { get; set; }
    public string src { get; set; }             // 원 출처 (meta · Foursquare · AllThePlaces …)
    public string brand { get; set; }
    public string country { get; set; }
    public string source { get; set; }
    public float dist { get; set; }
    public string name_read { get; set; }       // 이름 아래 로마자 한 줄 (R0926Romanizer)
    public string name_lang { get; set; }       // 이름의 언어 — 기기 언어와 같으면 줄을 숨긴다
}

public class WorldResponse
{
    public bool ok { get; set; }
    public string status { get; set; }          // "ok" · "no_region" (한국 · 아직 안 넣은 나라 · 바다)
    public string region { get; set; }          // 나라 (JP · TW …)
    public string source { get; set; }
    public bool wide { get; set; }              // 넓은 쪽도 보냈나 (wide=0 이면 가게류만)
    public List<WorldData> items { get; set; }
}
