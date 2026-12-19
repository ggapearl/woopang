using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System.Linq;

public class PlaceListManager : MonoBehaviour
{
    public DataManager dataManager;
    public TourAPIManager tourAPIManager;
    
    [Header("New Public Data Managers")]
    public TerminalManager terminalManager;
    public TrainStationManager trainManager;
    public SubwayManager subwayManager;
    public StoreManager storeManager;   // 근처 가게 — 소상공인 상가정보 (「공공데이터」 칩 · 11-20 N8a)
    public WorldManager worldManager;   // 해외 장소 — Overture (한국 밖 · 같은 「공공데이터」 칩 · 12-19)

    [Header("P2P User Manager")]
    public P2PManager p2pManager;

    public Text listText;

    [Header("UI Update Settings")]
    [SerializeField] private GameObject listPanel;
    [SerializeField] private PlaceListSkeletonLoader skeletonLoader;
    [SerializeField] private float updateInterval = 10f;

    [Header("List Size Limits")]
    [Tooltip("리스트에 표시할 최대 항목 수 (거리 가까운 순). 성능 보호용 상한 — DB가 커져도 이 값 이상은 안 만짐")]
    [SerializeField] private int maxListEntries = 1000;

    [Header("Distance Control")]
    [SerializeField] private Slider distanceSlider;
    [SerializeField] private Text distanceValueText;
    private float maxDisplayDistance;

    private List<(object place, float distance, string id, string displayText, string colorHex)> combinedPlaces = new List<(object, float, string, string, string)>();

    // 매 프레임 거리/정렬만 갱신용 — 풀빌드 시 채우고 Update()에서 GPS 변동분만 반영
    // targetTf가 살아있으면 카메라 transform 기준 (OffScreenIndicator와 동일 — 매끄러움 GPS udpate freq 무관)
    // 비어있으면 GPS baseLat/baseLon fallback (먼 POI, 스폰 안 된 것)
    private class LiveEntry
    {
        public string id;
        public string baseLabel;     // 거리 빼고 표시명만 (예: "스타벅스" 또는 "@user")
        public string colorHex;
        public double baseLat;
        public double baseLon;
        public Transform targetTf;   // 스폰된 GameObject가 있으면 카메라 거리 우선
        public Target target;        // 같은 오브젝트의 Target (목록 줄 누르기·방향)
        public EntryKind kind;
        public int huntId;
        public R0926HuntList.Coord huntCoord;
        public bool huntFound;       // 내가 이미 찾은 보물 — 진행 중이라 남기되 못 찾은 것 뒤로 ('찾은 보물입니다')
        public float approxM;
        public float fixedDistance = -1f;   // 0 이상이면 이 거리 그대로 (비공개 보물찾기 — 자리를 모른다)
        public string icon;          // 장소 — 분류 그림(r0926_c_<이름>, PlaceIcon) · 축제·보호소 — 줄 앞 그림 · 보물찾기는 "lock" = 비밀번호를 건 보물 (R0926PlaceRows)
        public string start, end;    // 축제 날짜 (YYYYMMDD)
        public string link;          // 축제·보호소 — 누르면 여는 쪽
        public byte pin;             // 목록 맨 위에 — 클수록 위: 4 광고 줄 · 3 축제 칩의 맨 위 축제 하나 · 2 근처 보물찾기 · 1 애견동반의 보호소 (0 은 거리순 — 나머지 축제도)
        public bool anyDistance;     // 거리 슬라이더와 상관없이 (축제·보호소·맨 위 보물찾기)
        public bool promo;           // 관리자가 띄운 협력 업체(광고) 줄 — '광고'를 밝히고 노출·클릭을 센다
        public string adId, emojiUrl;
        public bool pet;             // 애견동반 되는 장소 — 목록 이름이 노랑 (R0926PlaceRows)
        public object data;          // 원본 자료 — 줄 오른쪽 사진·사진을 누르면 여는 정보 창 (PlaceData · CachedPlaceData · TourPlaceData · FacilityData · NearbyUserData · 축제)
        public double seenAt;        // 지도에서 온 친구 — 그 자리를 보낸 때 (유닉스 초, 거리 칸에 '12분 전 · 8m'). 0 이면 지금 앱을 켠 근처 사람
        public bool strict;          // 단골가게 보기의 줄 — AR 오브젝트는 번호와 이름이 둘 다 맞을 때만 잇는다 (먼 가게를 이름만 같은 근처 오브젝트에 잇지 않는다)
    }
    private List<LiveEntry> liveEntries = new List<LiveEntry>();
    private readonly HashSet<string> livePeople = new HashSet<string>();   // 이번에 근처 사람(P2P)으로 온 아이디 — 지도 친구와 겹치지 않게

    /// <summary>목록 줄 앞의 그림 — 장소는 분류 그림(분류가 없으면 색 점), 사람은 분홍 사람, 보물찾기는 금빛 상자, 축제는 축제 분위기 그림, 보호소는 강아지</summary>
    public enum EntryKind : byte { Place, Person, Hunt, Festival, Shelter }

    /// <summary>목록 글자의 장소 한 줄 — 글자와 같은 순서·같은 개수 (R0926PlaceRows 가 줄 누르기·방향 표시에 쓴다)</summary>
    public struct ListEntry
    {
        public string id;        // DataManager·TourAPI·P2P id, 공공교통은 "종류_이름", 보물찾기는 "hunt:번호"
        public string name;      // 글자 줄의 이름 그대로 (P2P 는 '@이름')
        public float distance;   // m
        public float lat;
        public float lon;
        public Target target;    // 목록을 새로 만들 때 찾은 AR 오브젝트 — 없거나 사라졌을 수 있다 (FindTarget 으로 다시 찾는다)
        public EntryKind kind;
        public int huntId;           // 보물찾기 — 누르면 그 게임 상세
        public string distanceText;  // 거리 칸에 숫자 대신 쓸 말 (보물찾기 대략·비공개) — null 이면 숫자
        public bool noDirection;     // 방향을 보이지 않는다 (비공개 보물찾기 · 대략 원 안 · 축제)
        public string icon;          // 장소는 분류 그림 이름 · 축제·보호소 줄 앞 그림 · 보물찾기는 "lock" (자물쇠 배지)
        public string link;          // 축제·보호소 — 누르면 여는 쪽
        public bool promo;           // 광고 줄 (축제 칩 맨 위) — 거리 칸 '광고 · 거리' · 줄 앞은 고른 이모지 그림
        public string adId, emojiUrl;
        public bool pet;             // 애견동반 되는 장소 — 이름을 노랑으로
        public bool top;             // 축제 칩의 맨 위 축제 하나 (무작위) — 줄에 축제 색 바탕 · 흰 글자 (11-17 K1)
        public bool mutual;          // 서로 아는 사람 (지도에서 온 친구) — 네온 모드에서 분홍 네온 줄 (11-23 S8)
        public object data;          // 원본 자료 — 줄 오른쪽 사진 · 사진을 누르면 여는 정보 창 (R0926PlaceRows · R0926PlaceInfo)
        public bool strict;          // 단골가게 보기의 줄 — FindTarget 이 번호와 이름이 둘 다 맞는 오브젝트만 돌려준다
    }
    private readonly List<ListEntry> shownEntries = new List<ListEntry>();
    /// <summary>listText 의 장소 줄과 같은 순서의 장소 정보. 글자는 예전 그대로다 (다른 코드가 글자를 읽는다)</summary>
    public IReadOnlyList<ListEntry> ShownEntries => shownEntries;
    // 검색창으로 거르기 전 목록 (거리 막대 · 칩까지 고른 것) — 말로 찾기가 이름 후보로 쓴다. 다음 UpdateUI 가 새 목록을 만들 뿐 이 목록은 건드리지 않는다
    private List<LiveEntry> unsearchedLive;
    private List<(object place, float distance, string id, string displayText, string colorHex)> unsearchedPlaces;

    /// <summary>지금 목록에서 검색어로 거르기 전 이름들 — 가까운 순 · 같은 이름 한 번 (R0926ListSearch 말로 찾기)</summary>
    public List<string> CandidateNames(int max)
    {
        var names = new List<string>();
        var live = unsearchedLive;
        var places = unsearchedPlaces;
        if (live == null || places == null) return names;
        int n = Mathf.Min(live.Count, places.Count);
        var seen = new HashSet<string>();
        foreach (int i in Enumerable.Range(0, n).OrderBy(i => places[i].distance))
        {
            string name = live[i].baseLabel;
            if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
            names.Add(name);
            if (names.Count >= max) break;
        }
        return names;
    }
    private System.Text.StringBuilder liveBuilder = new System.Text.StringBuilder(2048);
    private (float d, int idx)[] orderedBuffer = new (float, int)[64];
    private float[] distBuffer = new float[64];
    private const float PinnedFirst = 1e7f;   // 맨 위 줄은 정렬 열쇠에서 pin 마다 이만큼 빼 앞으로
    private const float FestivalMaxMeters = 100000f;   // 축제 칩은 100km 안만 (11-26 대표님 · AddFestivalData)
    private const int ShelterPool = 3, FestivalPool = 3, MaxNearHunts = 3;   // 보호소 · 맨 위 축제는 가까운 세 곳 중 한 곳만 띄운다 (AddShelterData · AddFestivalData)
    private float lastGpsLat;
    private float lastGpsLon;
    private bool hasLiveSnapshot = false;
    private Camera arCameraCache;
    private string lastDisplayedText = null;       // UI Text mesh rebuild 방지 — 변경 시에만 set
    private bool wasListPanelActive = false;       // listPanel 활성 전환 감지 → 즉시 풀빌드
    private int dataLoadRetryAttempts = 0;         // 데이터 비어있을 때 재시도 카운터
    private const int MAX_DATA_LOAD_RETRIES = 3;   // 최대 3회 (총 3초)

    // Stats
    private int woopangCount;
    private int tourAPICount;
    private int storeCount;
    private int publicTransportCount;
    private int p2pUserCount;
    private int huntCount;
    private int festivalCount;
    private int shelterCount;
    private string shelterPick;            // 지금 맨 위에 띄운 보호소 id — 목록을 열 때 · 애견동반을 켤 때만 다시 고른다
    private bool shelterReroll = true;
    private string festivalPick;           // 지금 맨 위에 띄운 축제 id — 목록을 열 때 · 축제 칩을 켤 때만 다시 고른다
    private bool festivalReroll = true;
    private P2PManager filterSource;   // 사람 칩(팔로잉·전체·제외)이 바뀌면 바로 다시 그린다

    // P2P 사용자 색상 (핑크)
    private const string P2P_USER_COLOR = "E95383";

    // 교통 수단별 색상
    private const string TERMINAL_COLOR = "00FF00";
    private const string TRAIN_COLOR = "00FF00";
    private const string SUBWAY_COLOR = "3DA29C";

    // 카테고리 색상은 DataManager.GetCategoryColor / ResolvePlaceColorHex 로 단일화
    // (인디케이터·풀오브젝트·리스트가 같은 소스를 써서 항상 일치)

    private Coroutine updatePeriodicCoroutine;

    private Dictionary<string, bool> activeFilters = new Dictionary<string, bool>
    {
        { "woopangData", true },
        { "petFriendly", true },
        { "publicData", true },
        { "subway", true },
        { "bus", true },
        { "p2pUsers", true }
    };

    private Dictionary<string, Dictionary<string, string>> languageTexts = new Dictionary<string, Dictionary<string, string>>
    {
        { "en", new Dictionary<string, string> {
            { "petFriendly", "[PetFriendly]" }, { "noImage", "[No Image]" },
            { "woopangData", "WOOPANG" }, { "tourApiData", "Public orgs" }, { "storeData", "Public data" },
            { "transportData", "Transit" }, { "p2pUserData", "People" }, { "huntData", "Hunts" }, { "festivalData", "Festivals" }, { "shelterData", "Shelters" },
            { "noNearbyData", "No nearby data found.\nTry adjusting the distance slider or moving to a different area." },
            { "noInternet", "No internet connection.\nNearby places will load automatically once you're back online." },
            { "listNotLoaded", "Couldn't load nearby places yet.\nWe'll try again automatically." }
        }},
        { "ko", new Dictionary<string, string> {
            { "petFriendly", "[애견동반]" }, { "noImage", "[이미지없음]" },
            { "woopangData", "우팡 데이터" }, { "tourApiData", "공공기관" }, { "storeData", "공공데이터" },
            { "transportData", "대중교통 데이터" }, { "p2pUserData", "근처 사용자" }, { "huntData", "보물찾기" }, { "festivalData", "축제" }, { "shelterData", "보호소" },
            { "noNearbyData", "주변에 데이터가 없습니다.\n거리 슬라이더를 조정하거나 다른 위치로 이동해보세요." },
            { "noInternet", "인터넷 연결이 없어요.\n연결되면 주변 장소를 저절로 불러와요." },
            { "listNotLoaded", "주변 장소를 아직 받지 못했어요.\n잠시 뒤 저절로 다시 불러와요." }
        }},
        { "ja", new Dictionary<string, string> {
            { "petFriendly", "[ペット同伴]" }, { "noImage", "[画像なし]" },
            { "woopangData", "WOOPANG" }, { "tourApiData", "公共機関" }, { "storeData", "公共データ" },
            { "transportData", "交通" }, { "p2pUserData", "近くの人" }, { "huntData", "宝探し" }, { "festivalData", "お祭り" }, { "shelterData", "保護施設" },
            { "noNearbyData", "近くにデータがありません。\n距離スライダーを調整するか、別の場所に移動してみてください。" },
            { "noInternet", "インターネットに接続されていません。\n接続すると周辺の場所を自動で読み込みます。" },
            { "listNotLoaded", "周辺の場所をまだ読み込めていません。\nしばらくすると自動で再読み込みします。" }
        }},
        { "zh", new Dictionary<string, string> {
            { "petFriendly", "[宠物友好]" }, { "noImage", "[无图片]" },
            { "woopangData", "WOOPANG数据" }, { "tourApiData", "公共机构" }, { "storeData", "公共数据" },
            { "transportData", "交通数据" }, { "p2pUserData", "附近用户" }, { "huntData", "寻宝" }, { "festivalData", "节庆" }, { "shelterData", "收容所" },
            { "noNearbyData", "附近没有数据。\n请调整距离滑块或换个地方试试。" },
            { "noInternet", "没有网络连接。\n连接后会自动加载附近地点。" },
            { "listNotLoaded", "暂时无法加载附近地点。\n稍后会自动重试。" }
        }},
        { "es", new Dictionary<string, string> {
            { "petFriendly", "[Mascotas]" }, { "noImage", "[Sin imagen]" },
            { "woopangData", "WOOPANG" }, { "tourApiData", "Organismos" }, { "storeData", "Datos públicos" },
            { "transportData", "Transporte" }, { "p2pUserData", "Personas" }, { "huntData", "Tesoros" }, { "festivalData", "Festivales" }, { "shelterData", "Refugios" },
            { "noNearbyData", "No hay datos cerca.\nAjusta el control de distancia o muévete a otra zona." },
            { "noInternet", "Sin conexión a internet.\nLos lugares cercanos se cargarán automáticamente al reconectar." },
            { "listNotLoaded", "Aún no se pudieron cargar los lugares cercanos.\nLo intentaremos de nuevo automáticamente." }
        }}
    };

    void Start()
    {
        HiddenPlaces.Hidden += OnPlaceHidden;
        R0926HuntList.Changed += OnSourceChanged;
        R0926Nearby.Changed += OnSourceChanged;
        R0926FriendsMap.SharedChanged += OnSourceChanged;
        R0926PeopleSettings.Changed += OnSourceChanged;
        R0926Regulars.ViewChanged += OnFocusChanged;
        filterSource = p2pManager != null ? p2pManager : P2PManager.Instance;
        if (filterSource != null) filterSource.UserFilterChanged += OnSourceChanged;
        // 슬라이더 유무와 무관하게 기본값 보장 — 슬라이더 없으면 maxDisplayDistance=0이 되어 모든 POI 걸리는 버그 방지
        maxDisplayDistance = PlayerPrefs.GetFloat("MaxDisplayDistance", 5000f);

        if (distanceSlider != null)
        {
            distanceSlider.minValue = 100f;
            distanceSlider.maxValue = 10000f;
            distanceSlider.value = maxDisplayDistance;
            distanceSlider.onValueChanged.AddListener(OnDistanceSliderChanged);
            UpdateDistanceValueText();

            // FilterManager IndicatorOnly 반경 초기 동기화 (FilterManager가 비활성일 수 있으므로 Include)
            FilterManager filterMgr = UnityEngine.Object.FindFirstObjectByType<FilterManager>(FindObjectsInactive.Include);
            if (filterMgr != null) filterMgr.SetIndicatorRadius(maxDisplayDistance);
        }

        StartCoroutine(InitializeAndUpdateUI());
    }

    private string GetLocalizedText(string key)
    {
        // 예전엔 한국어가 아니면 전부 영어였다 — 일본어·중국어·스페인어 표도 쓰고, 없는 문구만 영어로
        string lang = AppLanguage.Code;
        if (languageTexts.TryGetValue(lang, out var t) && t.TryGetValue(key, out var v)) return v;
        return languageTexts["en"].TryGetValue(key, out var en) ? en : key;
    }

    private IEnumerator InitializeAndUpdateUI()
    {
        if (skeletonLoader != null) skeletonLoader.ShowSkeletonLoader();
        
        // Wait for data (Simplified check)
        yield return new WaitForSeconds(2f);

        if (skeletonLoader != null) skeletonLoader.HideSkeletonAndShowText();
        UpdateUI();
        updatePeriodicCoroutine = StartCoroutine(UpdateUIPeriodically());
    }

    private IEnumerator UpdateUIPeriodically()
    {
        while (true)
        {
            yield return new WaitForSeconds(updateInterval);
            if (listPanel != null && listPanel.activeInHierarchy) UpdateUI();
        }
    }

    private Coroutine updateUICoroutine;

    // 인디케이터 X 로 숨긴 장소는 목록에서도 뺀다 (HiddenPlaces — 앱을 다시 켜면 초기화)
    private void OnPlaceHidden(string uniqueId)
    {
        if (isActiveAndEnabled) UpdateUI();
    }

    // 사람 칩을 누름 · 팔로잉 목록이 도착함 · 보물찾기 게임 목록 · 근처 축제·보호소가 바뀜 — 열려 있으면 바로 (예전엔 10초 주기를 기다려 '팔로잉'을 눌러도 그대로였다).
    // 닫혀 있으면 열 때 새로 그린다
    private void OnSourceChanged()
    {
        if (isActiveAndEnabled && listPanel != null && listPanel.activeInHierarchy) UpdateUI();
    }

    // 단골가게 보기가 시작됐다 · 끝났다 · 보는 목록이 바뀌었다 (R0926Regulars) — 열려 있으면 바로 다시 그린다.
    // 닫혀 있으면 앞 목록을 비워 둔다 — 다음에 열 때 앞 목록(평소 목록 ↔ 남의 단골가게)이 잠깐 비치지 않게 (열면 그 자리에서 새로 만든다)
    private void OnFocusChanged()
    {
        if (!isActiveAndEnabled) return;
        if (listPanel != null && listPanel.activeInHierarchy) { UpdateUI(); return; }
        if (updateUICoroutine != null) { StopCoroutine(updateUICoroutine); updateUICoroutine = null; }
        combinedPlaces.Clear();
        liveEntries.Clear();
        shownEntries.Clear();
        hasLiveSnapshot = false;
        dataLoadRetryAttempts = 0;
        cachedFooter = "";
        if (listText != null) listText.text = "";
        lastDisplayedText = "";
    }

    private void OnDestroy()
    {
        HiddenPlaces.Hidden -= OnPlaceHidden;
        R0926HuntList.Changed -= OnSourceChanged;
        R0926Nearby.Changed -= OnSourceChanged;
        R0926FriendsMap.SharedChanged -= OnSourceChanged;
        R0926PeopleSettings.Changed -= OnSourceChanged;
        R0926Regulars.ViewChanged -= OnFocusChanged;
        if (filterSource != null) filterSource.UserFilterChanged -= OnSourceChanged;
        if (updatePeriodicCoroutine != null) StopCoroutine(updatePeriodicCoroutine);
        if (updateUICoroutine != null) StopCoroutine(updateUICoroutine);
        if (distanceSlider != null) distanceSlider.onValueChanged.RemoveListener(OnDistanceSliderChanged);
    }

    public void UpdateUI()
    {
        if (updateUICoroutine != null) StopCoroutine(updateUICoroutine);
        updateUICoroutine = StartCoroutine(UpdateUIWithFadeIn());
    }

    private IEnumerator UpdateUIWithFadeIn()
    {
        float lat = 36.6361f; float lon = 126.8280f; // Default fallback
#if UNITY_EDITOR
        // 에디터에서는 VirtualLocation 사용
        if (VirtualLocation.Instance != null) {
            lat = VirtualLocation.Instance.Latitude;
            lon = VirtualLocation.Instance.Longitude;
        }
#else
        if (Input.location.status == LocationServiceStatus.Running) {
            lat = Input.location.lastData.latitude; lon = Input.location.lastData.longitude;
        }
#endif

        combinedPlaces.Clear();
        liveEntries.Clear();
        lastGpsLat = lat; lastGpsLon = lon;
        woopangCount = 0; tourAPICount = 0; storeCount = 0; publicTransportCount = 0; p2pUserCount = 0; huntCount = 0; festivalCount = 0; shelterCount = 0;

        // 단골가게 보기 (12-03 대표님 「'ㅇㅇㅇ님의 단골가게' 라고 리스트가 쭉 나오고」) — 그 목록만: 근처 장소 · 교통 · 사람 · 보물찾기 · 축제 · 보호소는 모두 뺀다
        var focusPlaces = R0926Regulars.ViewItems;
        bool focusOnly = focusPlaces != null;
        int focusCount = 0;

        // 축제 / 보물 칩 — 다른 칩은 그대로 두고 지금 목록 맨 위에 가까운 축제 · 보물찾기를 더한다 (10-27 대표님, 예전엔 목록이 축제만)
        bool festivalMode = !focusOnly && activeFilters.GetValueOrDefault("festival", false);
        bool petFriendlyOnly = !focusOnly && activeFilters.GetValueOrDefault("petFriendlyOnly", false);
        bool petFriendlyAll = activeFilters.GetValueOrDefault("petFriendlyAll", true);
        bool showPublic = activeFilters.GetValueOrDefault("publicData", true);
        bool showStores = activeFilters.GetValueOrDefault("stores", true);   // 「공공데이터」 칩 — 근처 가게 + 관광공사 + 병원 · 박물관 · 화장실 같은 기관 공공시설 (ChipKey · 11-27)
        bool showSubway = activeFilters.GetValueOrDefault("subway", true);
        bool showTrain = activeFilters.GetValueOrDefault("train", true);
        bool showTerminal = activeFilters.GetValueOrDefault("terminal", true);
        bool showObject3D = activeFilters.GetValueOrDefault("object3D", true);
        bool categoryFilterActive = activeFilters.GetValueOrDefault("categoryFilter", false);

        // 카테고리 필터 값 가져오기
        string activeCategoryFilter = "";
        FilterManager filterMgr = UnityEngine.Object.FindFirstObjectByType<FilterManager>(FindObjectsInactive.Include);
        if (filterMgr != null)
            activeCategoryFilter = filterMgr.GetActiveCategoryFilter();

        // 1. Woopang Data (lightCache 기반 — placeDataMap에 있으면 상세 데이터 활용)
        if (!focusOnly && dataManager != null) {
            HashSet<int> addedIds = new HashSet<int>();
            var placeDataMap = dataManager.GetPlaceDataMap();

            // 1a. lightCache에서 전체 목록 빌드
            foreach (var cached in dataManager.GetLightCache()) {
                if (!int.TryParse(cached.rawId, out int id)) continue;
                if (HiddenPlaces.IsHidden("dm_" + cached.rawId)) continue;
                string cat = cached.category ?? "";
                string modelType = cached.modelType ?? "cube";

                if (!showObject3D && FilterManager.Is3D(cat, modelType)) continue;
                if (petFriendlyOnly && !FilterManager.PetAllowed(cached.filterKey, cached.filterKey == "publicData", cat, cached.petFriendly)) continue;   // 기관 공공시설은 표시와 상관없이 뺀다 (11-13)
                if (categoryFilterActive && !string.IsNullOrEmpty(activeCategoryFilter))
                {
                    if (cat != activeCategoryFilter) continue;
                }

                float d = CalculateDistance(lat, lon, cached.latitude, cached.longitude);
                if (d <= maxDisplayDistance) {
                    bool isPublicData = cached.filterKey == "publicData";   // 등록자 기준 (카테고리 아님)
                    if (isPublicData)
                    {
                        // 칩은 FilterManager.ChipKey — 관공서 · 학교 · 우체국/농협만 「공공기관」, 그 밖은 「공공데이터」 (11-27 대표님)
                        // 카테고리 필터 활성 시 칩 무시 (카테고리 매칭이 이미 필터링)
                        bool dataChip = FilterManager.ChipKey(cached.filterKey, cat) == "stores";
                        if (!categoryFilterActive && !(dataChip ? showStores : showPublic)) continue;
                        if (dataChip) storeCount++; else tourAPICount++;
                    }
                    else
                    {
                        woopangCount++;
                    }

                    // 색상: DataManager 단일 소스 (칩 분류는 칩 색 · 분류 없음은 흰색 · 그 밖은 서버 color(HEX) 우선)
                    string displayName = cached.displayName;
                    string rawColor = placeDataMap.ContainsKey(id) ? placeDataMap[id].color : null;
                    string colorHex = DataManager.ResolvePlaceColorHex(rawColor, cat, displayName);
                    combinedPlaces.Add((cached, d, id.ToString(), $"{displayName} - {Mathf.FloorToInt(d)}m", colorHex));
                    liveEntries.Add(new LiveEntry { id = id.ToString(), baseLabel = displayName, colorHex = colorHex, baseLat = cached.latitude, baseLon = cached.longitude, icon = PlaceIcon(cat, modelType == "custom"), pet = cached.petFriendly,
                                                    data = placeDataMap.TryGetValue(id, out PlaceData full) ? (object)full : cached });
                    addedIds.Add(id);
                }
            }

            // 1b. placeDataMap에만 있고 lightCache에 없는 데이터 (Detail API로 가져온 것)
            foreach (var p in placeDataMap.Values) {
                if (addedIds.Contains(p.id)) continue;
                if (HiddenPlaces.IsHidden("dm_" + p.id)) continue;
                string origType = p.original_model_type ?? p.model_type;
                if (!showObject3D && FilterManager.Is3D(p.category, origType)) continue;
                if (petFriendlyOnly && !FilterManager.PetAllowed(null, FilterManager.IsPublicSource(p.is_public, p.category), p.category, p.pet_friendly)) continue;
                if (categoryFilterActive && !string.IsNullOrEmpty(activeCategoryFilter))
                {
                    if ((p.category ?? "") != activeCategoryFilter) continue;
                }

                float d = CalculateDistance(lat, lon, p.latitude, p.longitude);
                if (d <= maxDisplayDistance) {
                    bool isPublicData = FilterManager.IsPublicSource(p.is_public, p.category);
                    if (isPublicData)
                    {
                        bool dataChip = FilterManager.ChipKey("publicData", p.category) == "stores";
                        if (!categoryFilterActive && !(dataChip ? showStores : showPublic)) continue;
                        if (dataChip) storeCount++; else tourAPICount++;
                    }
                    else
                    {
                        woopangCount++;
                    }
                    string pColor = DataManager.ResolvePlaceColorHex(p.color, p.category, p.name);
                    combinedPlaces.Add((p, d, p.id.ToString(), $"{p.name} - {Mathf.FloorToInt(d)}m", pColor));
                    liveEntries.Add(new LiveEntry { id = p.id.ToString(), baseLabel = p.name, colorHex = pColor, baseLat = p.latitude, baseLon = p.longitude, icon = PlaceIcon(p.category, origType == "custom"), pet = p.pet_friendly, data = p });
                }
            }
        }

        // 2. TourAPI — '전체'면 칩(ChipKey — 「공공데이터」 · 11-27, 예전 「공공기관」)대로, 분류를 고르면 그 분류만 (숙박은 '숙소' — 11-19 L1. 예전엔 분류를 고르면 통째로 빠졌다)
        if (!focusOnly && tourAPIManager != null) {
            foreach(var p in tourAPIManager.GetPlaceDataMap().Values) {
                if (HiddenPlaces.IsHidden("tour_" + p.contentid)) continue;
                string tcat = TourAPIManager.CategoryOf(p);
                bool tourDataChip = FilterManager.ChipKey(tourAPIManager.FilterKey, tcat) == "stores";
                if (!categoryFilterActive && !(tourDataChip ? showStores : showPublic)) continue;
                if (categoryFilterActive && !string.IsNullOrEmpty(activeCategoryFilter) && tcat != activeCategoryFilter) continue;
                if (petFriendlyOnly && !p.petFriendly) continue;   // 국문 관광정보에서만 온 숙박은 애견동반 자료가 아니다 — 배분(PetAllowed)과 같은 규칙 (11-19 L3)
                float d = CalculateDistance(lat, lon, p.mapy, p.mapx);
                if (d <= maxDisplayDistance) {
                    if (tourDataChip) storeCount++; else tourAPICount++;
                    combinedPlaces.Add((p, d, p.contentid, $"{p.title} - {Mathf.FloorToInt(d)}m", p.color));
                    // 반려동물 여행 자료는 애견동반(이름 노랑) · 국문 관광정보에서만 온 숙박은 아니다 (11-19 L3 — TourAPIManager 캐시도 같은 값)
                    liveEntries.Add(new LiveEntry { id = p.contentid, baseLabel = p.title, colorHex = p.color, baseLat = p.mapy, baseLon = p.mapx, icon = tcat, pet = p.petFriendly, data = p });
                }
            }
        }

        // 2b. 근처 가게 (소상공인 상가정보 · 「공공데이터」 칩 — 11-20 N8a) — '전체'면 칩대로, 분류를 고르면 그 분류 가게만.
        //     애견동반을 켜면 뺀다 (가게 자료엔 애견동반이 없다 — 배분 FilterManager.PetAllowed 와 같은 규칙)
        if (!focusOnly && (showStores || categoryFilterActive) && !petFriendlyOnly && storeManager != null) {
            foreach (var s in storeManager.GetPlaceDataMap().Values) {
                if (HiddenPlaces.IsHidden(StoreManager.Prefix + s.id)) continue;
                if (categoryFilterActive && !string.IsNullOrEmpty(activeCategoryFilter) && s.category != activeCategoryFilter) continue;
                float d = CalculateDistance(lat, lon, s.lat, s.lon);
                if (d > maxDisplayDistance) continue;
                storeCount++;
                string sName = s.name ?? "";
                string sColor = DataManager.ResolvePlaceColorHex(null, s.category, sName);
                combinedPlaces.Add((s, d, s.id, $"{sName} - {Mathf.FloorToInt(d)}m", sColor));
                liveEntries.Add(new LiveEntry { id = s.id, baseLabel = sName, colorHex = sColor, baseLat = s.lat, baseLon = s.lon, icon = s.category, data = s });
            }
        }

        // 2c. 해외 장소 (Overture · 12-19) — 근처 가게와 똑같이: '전체'면 「공공데이터」 칩대로, 분류를 고르면 그 분류만 · 애견동반을 켜면 뺀다
        if (worldManager == null) worldManager = WorldManager.Instance;
        if (!focusOnly && (showStores || categoryFilterActive) && !petFriendlyOnly && worldManager != null) {
            foreach (var w in worldManager.GetPlaceDataMap().Values) {
                if (HiddenPlaces.IsHidden(WorldManager.Prefix + w.id)) continue;
                if (categoryFilterActive && !string.IsNullOrEmpty(activeCategoryFilter) && w.category != activeCategoryFilter) continue;
                float d = CalculateDistance(lat, lon, w.lat, w.lon);
                if (d > maxDisplayDistance) continue;
                storeCount++;
                string wName = w.name ?? "";
                string wColor = DataManager.ResolvePlaceColorHex(null, w.category, wName);
                combinedPlaces.Add((w, d, w.id, $"{wName} - {Mathf.FloorToInt(d)}m", wColor));
                liveEntries.Add(new LiveEntry { id = w.id, baseLabel = wName, colorHex = wColor, baseLat = w.lat, baseLon = w.lon, icon = w.category, data = w });
            }
        }

        // 3. New Public Transport Managers — 애견동반을 켜면 교통은 공항까지 뺀다 (11-13 대표님 「애견동반이 가능한 공간만」 · 11-15 「그냥 공항도」 · FilterManager.PetAllowed)
        AddTransportData(terminalManager, showTerminal && !petFriendlyOnly && !focusOnly, ref publicTransportCount, lat, lon, TERMINAL_COLOR, "terminal_", "bus");
        AddTransportData(trainManager, showTrain && !petFriendlyOnly && !focusOnly, ref publicTransportCount, lat, lon, TRAIN_COLOR, "train_", "train");
        AddTransportData(subwayManager, showSubway && !petFriendlyOnly && !focusOnly, ref publicTransportCount, lat, lon, SUBWAY_COLOR, "subway_", "subway");

        // 4. P2P Users (근처 사용자)
        bool showP2PUsers = activeFilters.GetValueOrDefault("p2pUsers", true);
        if (!focusOnly && showP2PUsers && p2pManager != null)
        {
            AddP2PUserData(lat, lon);
        }

        // 5. 보물찾기 — 내가 연 게임 · 참가 중인 게임 (분류를 고른 동안은 뺀다). 축제 / 보물 칩을 켜지 않아도 보인다
        if (!focusOnly && !categoryFilterActive) AddHuntData(lat, lon);
        if (listPanel != null && listPanel.activeInHierarchy)
        {
            var huntFetch = R0926HuntList.RefreshIfDue();   // 열려 있는 동안 1분에 한 번 — 받으면 Changed 로 다시 그린다
            if (huntFetch != null) StartCoroutine(huntFetch);
            // 근처 축제·보호소 — 1km 넘게 움직였거나 30분이 지났을 때만 다시 묻는다 (받으면 Changed)
            var festFetch = festivalMode ? R0926Nearby.FestivalsIfDue(lat, lon) : null;
            if (festFetch != null) StartCoroutine(festFetch);
            var shelterFetch = petFriendlyOnly ? R0926Nearby.SheltersIfDue(lat, lon) : null;
            if (shelterFetch != null) StartCoroutine(shelterFetch);
            // 지도의 친구 자리 — 1분에 한 번 (받으면 SharedChanged). 사람을 숨겼으면 묻지 않는다
            var friendFetch = showP2PUsers && p2pManager != null && p2pManager.GetUserFilterMode() != UserFilterMode.None ? R0926FriendsMap.SharedIfDue() : null;
            if (friendFetch != null) StartCoroutine(friendFetch);
        }

        // 6. 맨 위 줄 (거리 슬라이더와 상관없이) — 축제 / 보물: 광고 줄 · 가까운 축제 · 참가할 수 있는 근처 보물찾기 / 애견동반: 가까운 보호소
        if (festivalMode)
        {
            AddFestivalData(lat, lon);
            if (!categoryFilterActive) AddNearHuntData(lat, lon);
        }
        if (petFriendlyOnly) AddShelterData(lat, lon);
        if (focusOnly) focusCount = AddFocusData(lat, lon, focusPlaces);

        // 거리순 정렬 + 상위 maxListEntries개만 (DB 커져도 이 값 이상은 안 만짐) — 맨 위 줄은 먼저 (pin 큰 것부터)
        // liveEntries 는 combinedPlaces 와 같은 순서로 하나씩 쌓였다 — 같은 순서로 골라 목록 줄과 1:1 로 맞춘다
        // (예전 id 기준 자르기는 매니저끼리 id 가 겹치면 어긋났다)
        // 목록 맨 위 검색창 (12-10 · R0926ListSearch) — 이름이 맞는 것만 (초성 · 띄어쓰기 무시). 검색어가 없으면 그대로
        unsearchedLive = liveEntries;
        unsearchedPlaces = combinedPlaces;
        var order = Enumerable.Range(0, combinedPlaces.Count)
            .Where(i => !R0926ListSearch.Active || i < liveEntries.Count && R0926ListSearch.Match(liveEntries[i].baseLabel))
            .OrderByDescending(i => i < liveEntries.Count ? liveEntries[i].pin : 0).ThenBy(i => i < liveEntries.Count && liveEntries[i].huntFound ? 1 : 0).ThenBy(i => combinedPlaces[i].distance)
            .Take(maxListEntries).ToList();
        var sortedPlaces = new List<(object place, float distance, string id, string displayText, string colorHex)>(order.Count);
        var sortedLive = new List<LiveEntry>(order.Count);
        foreach (int i in order)
        {
            sortedPlaces.Add(combinedPlaces[i]);
            if (i < liveEntries.Count) sortedLive.Add(liveEntries[i]);
        }
        combinedPlaces = sortedPlaces;
        liveEntries = sortedLive;

        System.Text.StringBuilder sb = new System.Text.StringBuilder();
        foreach (var item in combinedPlaces) {
            string color = string.IsNullOrEmpty(item.colorHex) ? "FFFFFF" : item.colorHex;
            sb.Append($"<color=#{color}>{item.displayText}</color>\n");
        }

        cachedFooter = $"\n{GetLocalizedText("woopangData")}: {woopangCount}\n{GetLocalizedText("tourApiData")}: {tourAPICount}\n{GetLocalizedText("transportData")}: {publicTransportCount}\n{GetLocalizedText("p2pUserData")}: {p2pUserCount}";
        if (storeCount > 0) cachedFooter += $"\n{GetLocalizedText("storeData")}: {storeCount}";
        if (huntCount > 0) cachedFooter += $"\n{GetLocalizedText("huntData")}: {huntCount}";
        // 축제 수 (광고 줄은 빼고) — 없으면 까닭 한 줄 (아직 받는 중 · 공공데이터 신청 전 · 근처에 없음)
        if (festivalMode) cachedFooter += festivalCount > 0 ? $"\n{GetLocalizedText("festivalData")}: {festivalCount}" : "\n" + R0926Nearby.EmptyMessage();
        if (shelterCount > 0) cachedFooter += $"\n{GetLocalizedText("shelterData")}: {shelterCount}";
        // 요약 줄 — 줄 수는 창 제목(「단골가게 12」 · R0926RegularView)에 있다 → 여기는 차례만 「가까운 순」 (한 곳이면 예전처럼 「단골가게 1」)
        if (focusOnly) cachedFooter = focusCount > 1 ? "\n" + R0926Regulars.NearestText : $"\n{R0926Regulars.Word}: {focusCount}";
        sb.Append(cachedFooter);

        // 검색어에 맞는 곳이 없다 — 다시 받지 않고 그대로 알린다 (R0926ListSearch)
        if (combinedPlaces.Count == 0 && R0926ListSearch.Active)
        {
            string none = $"「{R0926ListSearch.Typed}」에 맞는 장소가 없어요";
            if (listText != null) listText.text = none;
            lastDisplayedText = none;
            shownEntries.Clear();
            hasLiveSnapshot = false;
            yield break;
        }

        // 데이터 비어있고 panel 열려있으면 자동 재시도 (데이터 로드 race condition 대응)
        if (combinedPlaces.Count == 0 && listPanel != null && listPanel.activeInHierarchy)
        {
            if (focusOnly)
            {
                // 단골가게 보기 — 받아 온 목록이 전부라 다시 시도하지 않는다 · 「아직 단골가게가 없어요」
                string none = R0926Regulars.EmptyText;
                if (listText != null) listText.text = none;
                lastDisplayedText = none;
                shownEntries.Clear();
                hasLiveSnapshot = false;
                yield break;
            }
            bool noInternet = Application.internetReachability == NetworkReachability.NotReachable;
            if (!noInternet && dataLoadRetryAttempts < MAX_DATA_LOAD_RETRIES)
            {
                dataLoadRetryAttempts++;
                yield return new WaitForSeconds(1f);
                UpdateUI();
                yield break;
            }
            else
            {
                // 재시도 후에도 빈 결과 → 안내 표시. 받아 둔 장소가 하나도 없을 때만 못 받은 까닭을 말한다 —
                // 인터넷이 끊겼으면 바로 '인터넷 연결이 없어요', 서버가 응답 없거나 아직 못 받았으면 '아직 받지 못했어요'.
                // 받아 둔 게 있는데 비었으면 거리·분류 때문이니 '없음'. 연결되어 받으면 다음 주기 갱신(updateInterval)이 줄로 바꾼다
                if (listText != null)
                {
                    bool nothingCached = (dataManager == null || dataManager.GetLightCache().Count == 0)
                                         && (tourAPIManager == null || tourAPIManager.GetPlaceDataMap().Count == 0)
                                         && (storeManager == null || storeManager.GetPlaceDataMap().Count == 0)
                                         && (worldManager == null || worldManager.GetPlaceDataMap().Count == 0);
                    string emptyMsg = GetLocalizedText(!nothingCached ? "noNearbyData"
                        : noInternet ? "noInternet"
                        : ServerHealth.Down || dataManager == null || !dataManager.IsCacheReady ? "listNotLoaded"
                        : "noNearbyData");
                    listText.text = emptyMsg;
                    lastDisplayedText = emptyMsg;
                }
                shownEntries.Clear();
                hasLiveSnapshot = false;
                yield break;
            }
        }

        dataLoadRetryAttempts = 0; // 데이터 들어왔으면 카운터 리셋

        if (listText != null)
        {
            string newText = sb.ToString();
            listText.text = newText;
            lastDisplayedText = newText;
        }

        // 활성 Target들을 placeId 기준으로 liveEntries에 매핑 (스폰된 POI는 카메라 거리 우선 사용)
        Target[] activeTargets = UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        if (activeTargets != null && activeTargets.Length > 0)
        {
            var byId = new Dictionary<string, Target>(activeTargets.Length);
            var byName = new Dictionary<string, Target>(activeTargets.Length);
            foreach (var t in activeTargets)
            {
                if (t == null) continue;
                if (!string.IsNullOrEmpty(t.placeId) && !byId.ContainsKey(t.placeId)) byId[t.placeId] = t;
                if (!string.IsNullOrEmpty(t.PlaceName) && !byName.ContainsKey(t.PlaceName)) byName[t.PlaceName] = t;
            }
            for (int i = 0; i < liveEntries.Count; i++)
            {
                var e = liveEntries[i];
                if (e.kind == EntryKind.Hunt) continue;   // AR 보물 자리는 목록에 쓰지 않는다 (공개 설정만 — R0926HuntList)
                if (e.kind == EntryKind.Festival || e.kind == EntryKind.Shelter) continue;   // AR 로 띄우지 않는다 — 이름이 같은 장소와 엮이지 않게
                Target tg;
                if (e.strict)
                {
                    // 단골가게 보기 — 번호와 이름이 둘 다 맞는 오브젝트만 (이름만 같은 근처 오브젝트 · 번호만 같은 다른 매니저의 오브젝트에 잇지 않는다)
                    if (!string.IsNullOrEmpty(e.id) && byId.TryGetValue(e.id, out tg) && SameName(tg, e.baseLabel)) { e.target = tg; e.targetTf = tg.transform; }
                    continue;
                }
                if (!string.IsNullOrEmpty(e.id) && byId.TryGetValue(e.id, out tg)) { e.target = tg; e.targetTf = tg.transform; continue; }
                if (!string.IsNullOrEmpty(e.baseLabel) && byName.TryGetValue(e.baseLabel, out tg)) { e.target = tg; e.targetTf = tg.transform; }
            }
        }

        // 목록 줄과 같은 순서의 장소 정보 (글자는 위에서 그대로 썼다)
        shownEntries.Clear();
        for (int i = 0; i < liveEntries.Count && i < combinedPlaces.Count; i++)
            shownEntries.Add(ToListEntry(liveEntries[i], combinedPlaces[i].distance));
        hasLiveSnapshot = liveEntries.Count > 0;
        if (arCameraCache == null) arCameraCache = Camera.main;
        yield return null;
    }

    private string cachedFooter = "";

    void Update()
    {
        if (listText == null) return;

        // listPanel 활성 전환 감지 — 비활성→활성 전환 시 즉시 풀빌드 (10초 대기 안 함)
        bool nowActive = listPanel != null && listPanel.activeInHierarchy;
        if (nowActive && !wasListPanelActive)
        {
            wasListPanelActive = true;
            shelterReroll = true;   // 목록을 열 때마다 보호소를 새로 고른다
            festivalReroll = true;  // 맨 위 축제도
            UpdateUI();
            return;
        }
        wasListPanelActive = nowActive;

        if (!hasLiveSnapshot || !nowActive) return;

        float lat = lastGpsLat;
        float lon = lastGpsLon;
#if UNITY_EDITOR
        if (VirtualLocation.Instance != null)
        {
            lat = VirtualLocation.Instance.Latitude;
            lon = VirtualLocation.Instance.Longitude;
        }
#else
        if (Input.location.status == LocationServiceStatus.Running)
        {
            lat = Input.location.lastData.latitude;
            lon = Input.location.lastData.longitude;
        }
#endif

        // 카메라 위치 (스폰된 POI 거리 계산용 — OffScreenIndicator와 동일 방식)
        if (arCameraCache == null) arCameraCache = Camera.main;
        Vector3 camPos = arCameraCache != null ? arCameraCache.transform.position : Vector3.zero;
        bool hasCam = arCameraCache != null;

        // GPS fallback용 평면 근사 상수 (프레임당 1회 cos 계산 — Update 안에서 Haversine trig 누적 비용 제거)
        float cosLat = Mathf.Cos(Mathf.Deg2Rad * lat);

        int count = liveEntries.Count;
        if (orderedBuffer.Length < count)
        {
            Array.Resize(ref orderedBuffer, Mathf.NextPowerOfTwo(count));
            Array.Resize(ref distBuffer, orderedBuffer.Length);
        }
        for (int i = 0; i < count; i++)
        {
            var e = liveEntries[i];
            float d;
            if (e.fixedDistance >= 0f) d = e.fixedDistance;   // 비공개 보물찾기 — 굵은 거리 그대로
            // 1순위: 스폰된 Target transform이 살아있으면 카메라 거리 (1cm 단위로 매끄럽게 갱신) — 땅 위 거리만, 높이는 보지 않는다 (11-16 대표님 「평면거리로만」)
            // 앵커가 자리를 잡은 뒤에만 (IsAnchorReady) — 추적 전 앵커는 AR 원점(앱을 켠 자리)에 있어 친구가 「0m」로 보였다 (12-05). 그 전엔 아래 GPS 거리
            else if (hasCam && e.targetTf != null && e.target != null && e.target.IsAnchorReady)
            {
                Vector3 tp = e.targetTf.position;
                float fx = tp.x - camPos.x, fz = tp.z - camPos.z;
                d = Mathf.Sqrt(fx * fx + fz * fz);
            }
            else
            {
                // 2순위: GPS 거리 fallback — 평면 근사 (한국 위도/5km 이내 오차 0.5% 미만, 매 프레임 trig 회피)
                // 단골가게 보기의 먼 곳(수백 km)은 두 자리의 가운데 위도로 — 내 위도만 쓰면 몇 % 어긋나 목록을 만들 때의 거리(정확한 계산)와 달라 보인다
                float cosHere = e.strict ? Mathf.Cos(Mathf.Deg2Rad * (float)((e.baseLat + lat) * 0.5)) : cosLat;
                float dLatM = (float)((e.baseLat - lat) * 111320.0);   // 빼기는 double 로 — float 끼리 빼면 0.4m 단위로 끊긴다
                float dLonM = (float)((e.baseLon - lon) * 111320.0 * cosHere);
                d = Mathf.Sqrt(dLatM * dLatM + dLonM * dLonM);
            }
            distBuffer[i] = d;
            orderedBuffer[i] = (d - PinnedFirst * e.pin, i);
        }
        Array.Sort(orderedBuffer, 0, count, OrderedComparer.Instance);

        liveBuilder.Clear();
        shownEntries.Clear();
        for (int i = 0; i < count; i++)
        {
            var pair = orderedBuffer[i];
            var e = liveEntries[pair.idx];
            float d = distBuffer[pair.idx];
            if (!InRange(e, d)) continue;
            string color = string.IsNullOrEmpty(e.colorHex) ? "FFFFFF" : e.colorHex;
            liveBuilder.Append("<color=#").Append(color).Append('>')
                       .Append(e.baseLabel).Append(" - ")
                       .Append(Mathf.FloorToInt(d)).Append("m</color>\n");
            shownEntries.Add(ToListEntry(e, d));
        }
        liveBuilder.Append(cachedFooter);

        // 텍스트가 실제로 바뀌었을 때만 set — UI Text mesh rebuild 비용 회피 (모바일에서 큼)
        string newText = liveBuilder.ToString();
        if (newText != lastDisplayedText)
        {
            listText.text = newText;
            lastDisplayedText = newText;
        }
    }

    // 거리 슬라이더 안인지 — 대략 공개 보물찾기는 원 가장자리까지 (비공개는 목록을 만들 때 이미 걸렀다) · 축제·보호소는 늘
    private bool InRange(LiveEntry e, float d)
    {
        if (maxDisplayDistance <= 0f || e.fixedDistance >= 0f || e.anyDistance) return true;
        return d - e.approxM <= maxDisplayDistance;
    }

    private static ListEntry ToListEntry(LiveEntry e, float distance)
    {
        var le = new ListEntry { id = e.id, name = e.baseLabel, distance = distance, lat = (float)e.baseLat, lon = (float)e.baseLon, target = e.target, kind = e.kind, huntId = e.huntId, icon = e.icon, link = e.link,
                                 promo = e.promo, adId = e.adId, emojiUrl = e.emojiUrl, pet = e.pet, data = e.data,
                                 top = e.kind == EntryKind.Festival && !e.promo && e.pin > 0,
                                 mutual = e.kind == EntryKind.Person && e.seenAt > 0, strict = e.strict };
        if (e.kind == EntryKind.Hunt)
        {
            le.distanceText = e.huntFound ? R0926HuntList.FoundText : R0926HuntList.Label(e.huntCoord, distance, e.approxM, e.fixedDistance);
            le.noDirection = R0926HuntList.NoDirection(e.huntCoord, distance, e.approxM);
        }
        else if (e.kind == EntryKind.Festival)
        {
            // '10.30부터 · 12km' — 방향 자리까지 쓴다. 광고 줄은 '광고 · 6.7km'
            le.distanceText = e.promo ? R0926Nearby.AdLabel + " · " + R0926Nearby.Km(distance) : R0926Nearby.FestivalLabel(e.start, e.end, distance);
            le.noDirection = true;
        }
        else if (e.kind == EntryKind.Person && e.seenAt > 0)
        {
            // 지도에서 온 친구 — 언제 자리인지 ('12분 전 · 8m'). 방향은 그 자리 쪽으로
            int ago = Mathf.Max(0, (int)(R0926FriendsMap.NowUnix() - e.seenAt));
            le.distanceText = R0926FriendsMap.Ago(ago) + " · " + (distance >= 1000f ? (distance / 1000f).ToString("0.0") + "km" : Mathf.FloorToInt(distance) + "m");
        }
        return le;
    }

    /// <summary>
    /// 목록 장소의 AR 오브젝트(Target) — 지금 떠 있으면, 없으면 null.
    /// id 와 이름이 둘 다 맞는 것을 먼저 고른다 (매니저끼리 숫자 id 가 겹칠 수 있다). 공공교통은 id 가 없어 이름으로.
    /// </summary>
    public Target FindTarget(ListEntry entry)
    {
        if (entry.target != null && entry.target.isActiveAndEnabled && SameName(entry.target, entry.name)) return entry.target;
        Target idOnly = null, nameOnly = null;
        foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            bool nameOk = SameName(t, entry.name);
            if (!string.IsNullOrEmpty(entry.id) && t.placeId == entry.id)
            {
                if (nameOk) return t;
                if (idOnly == null) idOnly = t;
            }
            else if (nameOk && nameOnly == null) nameOnly = t;
        }
        if (entry.strict) return null;   // 단골가게 보기 — 번호만 · 이름만 맞는 것은 다른 장소다 (멀리 있는 그 가게는 AR 에 없다)
        return idOnly != null ? idOnly : nameOnly;
    }

    // 목록 이름과 Target 이름 비교 — P2P 사용자는 목록에 '@이름', Target 에는 '이름'
    private static bool SameName(Target t, string name)
    {
        string p = t.PlaceName;
        if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(p)) return false;
        if (p == name) return true;
        return name.Length == p.Length + 1 && name[0] == '@' && string.CompareOrdinal(name, 1, p, 0, p.Length) == 0;
    }

    /// <summary>
    /// P2P 사용자 데이터 추가
    /// P2PManager의 필터 모드에 따라 표시 여부 결정
    /// - None: 목록에 표시 안함
    /// - All: 모든 사용자 표시
    /// - FollowingOnly: 팔로잉한 사용자만 표시
    /// </summary>
    private void AddP2PUserData(float lat, float lon)
    {
        livePeople.Clear();
        if (p2pManager == null) return;

        // 필터링된 사용자 목록 가져오기 (None이면 빈 리스트 반환)
        var nearbyUsers = p2pManager.GetFilteredNearbyUsers();
        if (nearbyUsers != null)
        {
            foreach (var user in nearbyUsers)
            {
                if (!string.IsNullOrEmpty(user.user_id)) livePeople.Add(user.user_id);
                if (user.distance <= maxDisplayDistance)
                {
                    p2pUserCount++;
                    string displayText = $"@{user.username} - {Mathf.FloorToInt(user.distance)}m";   // 이모지는 앱 글꼴에 없어 □로 보였다
                    combinedPlaces.Add((user, user.distance, user.user_id, displayText, P2P_USER_COLOR));
                    liveEntries.Add(new LiveEntry { id = user.user_id, baseLabel = $"@{user.username}", colorHex = P2P_USER_COLOR, baseLat = (float)user.latitude, baseLon = (float)user.longitude, kind = EntryKind.Person, data = user });
                }
            }
        }
        AddMapFriends(lat, lon);
    }

    /// <summary>
    /// 지도에 보이는 친구 (맞팔 · 둘 다 지도 공유 — R0926FriendsMap) — 앱을 꺼 둬 근처 사람(P2P)에서 빠진 친구도 마지막 자리로.
    /// 근처 사람은 지금 앱을 켠 사람만 오고 10분 넘게 소식이 없으면 서버가 뺀다 — 지도에는 보이는 친구가 목록에는 없었다 (11-14).
    /// 지금 앱을 켠 친구는 근처 사람 줄(지금 자리)이 있으니 넣지 않는다. 애견동반과 상관없이 · 사람 칩 '숨기기'면 빼고 · 거리 슬라이더 안만 ·
    /// 마지막 접속이 '사용자 오브젝트 유효시간'(설정 › 사람) 안만 (11-17 D1 — AR 도 같은 조건으로 띄운다: P2PManager.SyncMapFriends)
    /// </summary>
    private void AddMapFriends(float lat, float lon)
    {
        var list = R0926FriendsMap.Shared;
        if (list.Count == 0 || p2pManager.GetUserFilterMode() == UserFilterMode.None) return;
        double now = R0926FriendsMap.NowUnix();
        foreach (var f in list)
        {
            if (string.IsNullOrEmpty(f.name) || livePeople.Contains(f.id)) continue;
            if (!R0926PeopleSettings.Fresh(f.seenAt, now)) continue;
            float d = CalculateDistance(lat, lon, f.lat, f.lon);
            if (d > maxDisplayDistance) continue;
            livePeople.Add(f.id);
            p2pUserCount++;
            var user = new NearbyUserData { user_id = f.id, username = f.name, latitude = f.lat, longitude = f.lon, avatar_url = f.avatar ?? "", distance = d, visibility_mode = f.vis };
            combinedPlaces.Add((user, d, f.id, $"@{f.name} - {Mathf.FloorToInt(d)}m", P2P_USER_COLOR));
            liveEntries.Add(new LiveEntry { id = f.id, baseLabel = "@" + f.name, colorHex = P2P_USER_COLOR, baseLat = f.lat, baseLon = f.lon, kind = EntryKind.Person, data = user, seenAt = f.seenAt });
        }
    }

    /// <summary>
    /// 보물찾기 — 내가 연 게임 · 참가 중인 게임 (R0926HuntList). 자리는 게임의 공개 설정대로만:
    /// 정확히 공개·주최자는 그 자리, 대략 공개는 원 가운데(원 가장자리가 슬라이더 안이면 넣는다), 비공개는 굵은 거리의 끝으로 줄을 세운다
    /// </summary>
    private void AddHuntData(float lat, float lon)
    {
        foreach (var s in R0926HuntList.Spots)
        {
            var e = new LiveEntry { id = "hunt:" + s.id, baseLabel = s.title, colorHex = R0926HuntList.ColorHex, kind = EntryKind.Hunt, huntId = s.id, huntCoord = s.coord, huntFound = s.found, icon = s.locked ? "lock" : null };
            float d;
            if (s.coord == R0926HuntList.Coord.Hidden)
            {
                if (s.bandFromM >= maxDisplayDistance) continue;
                d = e.fixedDistance = s.bandM;
            }
            else
            {
                e.baseLat = (float)s.lat;
                e.baseLon = (float)s.lon;
                e.approxM = s.coord == R0926HuntList.Coord.Approx ? s.approxM : 0f;
                d = CalculateDistance(lat, lon, e.baseLat, e.baseLon);
                if (d - e.approxM > maxDisplayDistance) continue;
            }
            huntCount++;
            combinedPlaces.Add((s, d, e.id, $"{s.title} - {Mathf.FloorToInt(d)}m", e.colorHex));
            liveEntries.Add(e);
        }
    }

    /// <summary>
    /// 축제 칩 — 받아 둔 근처 축제 중 가깝고 곧 하는 세 곳(서버가 그 순으로 준다)에서 한 곳만 골라 목록 맨 위에 (축제 색 바탕 · 흰 글자 — R0926PlaceRows),
    /// 나머지 축제는 모두 장소와 섞여 거리순으로 아래에 — 거리 슬라이더와 상관없이 (10km 넘게 먼 축제는 장소들 아래 맨 끝 쪽).
    /// 100km 넘게 먼 축제는 넣지 않는다 (11-26 대표님 「100km 이내까지만 · 가까운 거 상단은 그대로」 — 광고 줄은 관리자가 띄운 것이라 그대로).
    /// 11-17 대표님 K1 「'축제' 체크했을 경우 … 랜덤으로 하나만 상단에」 · 「나머지는 그냥 거리에 따라 하단에 … 10km 외에 있어도 하단에 발생하도록」.
    /// 고르는 때는 보호소와 같다 — 목록을 열 때 · 축제 칩을 켤 때 앞과 다른 곳, 그 사이 몇 초마다 다시 그릴 때는 같은 곳 (고른 곳이 세 곳에서 빠지면 그때도 다시).
    /// 줄 앞은 축제 분위기 그림, 거리 칸은 '며칠부터 · 거리'. 누르면 축제 이름으로 찾은 쪽 (R0926PlaceRows).
    /// 관리자가 띄운 광고 줄은 그보다 위에 '광고 · 거리' — 누르면 업체 링크, 축제 수에는 넣지 않는다
    /// </summary>
    private void AddFestivalData(float lat, float lon)
    {
        var pool = R0926Nearby.Festivals.Where(x => x != null && !x.promo && !string.IsNullOrEmpty(x.title)
                                                    && CalculateDistance(lat, lon, (float)x.lat, (float)x.lon) <= FestivalMaxMeters).Take(FestivalPool).ToList();
        R0926Nearby.Festival top = null;
        if (pool.Count > 0)
        {
            top = pool.Find(x => FestKey(x) == festivalPick);
            if (top == null || festivalReroll)
            {
                var others = pool.FindAll(x => FestKey(x) != festivalPick);   // 앞과 다른 곳 (한 곳뿐이면 그곳)
                top = others.Count > 0 ? others[UnityEngine.Random.Range(0, others.Count)] : pool[0];
                festivalPick = FestKey(top);
                festivalReroll = false;
            }
        }
        foreach (var f in R0926Nearby.Festivals)
        {
            if (f == null || string.IsNullOrEmpty(f.title)) continue;
            string title = f.title.Replace('\r', ' ').Replace('\n', ' ').Trim();
            var e = new LiveEntry
            {
                id = "fest:" + f.id, baseLabel = title, colorHex = R0926Nearby.FestivalHex, baseLat = (float)f.lat, baseLon = (float)f.lon,
                kind = EntryKind.Festival, icon = f.icon, start = f.start, end = f.end, anyDistance = true,
                link = f.promo ? R0926Nearby.PromoLink(f.link, title, f.lat, f.lon) : R0926Nearby.FestivalLink(title),
                pin = (byte)(f.promo ? 4 : f == top ? 3 : 0), promo = f.promo, adId = f.ad_id, emojiUrl = f.emoji_url, data = f
            };
            float d = CalculateDistance(lat, lon, e.baseLat, e.baseLon);
            if (!f.promo && d > FestivalMaxMeters) continue;
            if (!f.promo) festivalCount++;
            combinedPlaces.Add((f, d, e.id, $"{title} - {Mathf.FloorToInt(d)}m", e.colorHex));
            liveEntries.Add(e);
        }
    }

    private static string FestKey(R0926Nearby.Festival f) => string.IsNullOrEmpty(f.id) ? f.title : f.id;

    /// <summary>
    /// 애견동반 — 가까운 유기동물 보호소 세 곳 중 한 곳을 골라 목록 맨 위에 (거리 슬라이더와 상관없이). 누르면 카카오맵 장소 쪽 (전화·길찾기).
    /// 11-12 대표님 「보호소 리스트 3개는 너무 많거든? … 가까운 3군데 리스트 중에서 랜덤으로 1개씩 상단에」 —
    /// 목록을 열 때 · 애견동반을 켤 때 앞과 다른 곳으로 고르고, 그 사이 몇 초마다 다시 그릴 때는 같은 곳 (매번 고르면 맨 윗줄이 깜빡인다).
    /// 고른 곳이 가까운 세 곳에서 빠지면(멀리 옮김) 그때도 다시 고른다
    /// </summary>
    private void AddShelterData(float lat, float lon)
    {
        var near = R0926Nearby.Shelters.Where(x => x != null && !string.IsNullOrEmpty(x.name))
            .OrderBy(x => CalculateDistance(lat, lon, (float)x.lat, (float)x.lon)).Take(ShelterPool).ToList();
        if (near.Count == 0) return;
        var s = near.Find(x => x.id == shelterPick);
        if (s == null || shelterReroll)
        {
            var others = near.FindAll(x => x.id != shelterPick);   // 앞과 다른 곳 (한 곳뿐이면 그곳)
            s = others.Count > 0 ? others[UnityEngine.Random.Range(0, others.Count)] : near[0];
            shelterPick = s.id;
            shelterReroll = false;
        }
        string name = s.name.Replace('\r', ' ').Replace('\n', ' ').Trim();
        var e = new LiveEntry
        {
            id = "shelter:" + s.id, baseLabel = name, colorHex = R0926Nearby.ShelterHex, baseLat = (float)s.lat, baseLon = (float)s.lon,
            kind = EntryKind.Shelter, icon = "shelter", link = s.url, pin = 1, anyDistance = true
        };
        float d = CalculateDistance(lat, lon, e.baseLat, e.baseLon);
        shelterCount = 1;
        combinedPlaces.Add((s, d, e.id, $"{name} - {Mathf.FloorToInt(d)}m", e.colorHex));
        liveEntries.Add(e);
    }

    /// <summary>
    /// 축제 / 보물 칩 — 아직 참가하지 않은 근처 보물찾기 세 곳을 축제와 함께 맨 위에 (R0926HuntList.Nearby: 주최자가 정한 범위 안 · 진행 중이거나 곧 시작 · 자리가 남은 것).
    /// 누르면 그 게임 상세에서 보고 참가한다 (10-27 대표님 「보물찾기 참여자가 아니어도 근처 보물찾기·축제가 목록에 나오고, 누르면 정보를 보고 참가」).
    /// 참가한 게임은 칩과 상관없이 AddHuntData 가 넣는다. 자리는 게임의 공개 설정대로만 (AddHuntData 와 같다)
    /// </summary>
    private void AddNearHuntData(float lat, float lon)
    {
        int added = 0;
        foreach (var n in R0926HuntList.Nearby)
        {
            if (added >= MaxNearHunts) break;
            if (n.joined) continue;
            var e = new LiveEntry { id = "hunt:" + n.id, baseLabel = n.title, colorHex = R0926HuntList.ColorHex, kind = EntryKind.Hunt, huntId = n.id, huntCoord = n.coord,
                                    icon = n.locked ? "lock" : null, pin = 2, anyDistance = true };
            float d;
            if (n.coord == R0926HuntList.Coord.Hidden)
            {
                if (n.bandM <= 0f) continue;   // '20km 넘게' — 거리를 말할 수 없다
                d = e.fixedDistance = n.bandM;
            }
            else
            {
                e.baseLat = n.lat;
                e.baseLon = n.lon;
                e.approxM = n.coord == R0926HuntList.Coord.Approx ? n.approxM : 0f;
                d = CalculateDistance(lat, lon, e.baseLat, e.baseLon);
            }
            added++;
            huntCount++;
            combinedPlaces.Add((n, d, e.id, $"{n.title} - {Mathf.FloorToInt(d)}m", e.colorHex));
            liveEntries.Add(e);
        }
    }

    private void AddTransportData<T>(T manager, bool filter, ref int count, float lat, float lon, string colorHex = "00FF00", string hiddenPrefix = null, string icon = null) where T : MonoBehaviour
    {
        if (!filter || manager == null) return;

        var method = manager.GetType().GetMethod("GetPlaceDataMap");
        if (method == null) return;

        var dataMap = method.Invoke(manager, null) as IDictionary;
        if (dataMap == null) return;

        foreach (var val in dataMap.Values) {
            var latProp = val.GetType().GetProperty("latitude");
            var lonProp = val.GetType().GetProperty("longitude");
            var nameProp = val.GetType().GetProperty("name");
            var typeProp = val.GetType().GetProperty("type");

            if (latProp == null || lonProp == null || nameProp == null) continue;

            object rawLat = latProp.GetValue(val);
            object rawLon = lonProp.GetValue(val);
            string pName = (string)nameProp.GetValue(val);
            if (hiddenPrefix != null && HiddenPlaces.IsHidden(hiddenPrefix + pName + "_" + rawLat + "_" + rawLon)) continue;
            float pLat = Convert.ToSingle(rawLat);
            float pLon = Convert.ToSingle(rawLon);
            string pType = typeProp != null ? (string)typeProp.GetValue(val) : "unknown";
            string pId = $"{pType}_{pName}";

            float d = CalculateDistance(lat, lon, pLat, pLon);
            if (d <= maxDisplayDistance) {
                count++;
                combinedPlaces.Add((val, d, pId, $"{pName} - {Mathf.FloorToInt(d)}m", colorHex));
                // 터미널 칩에는 버스터미널과 공항이 함께 있다 — 공항은 비행기 그림
                string pIcon = icon == "bus" && FilterManager.IsAirportName(pName) ? "airport" : icon;
                liveEntries.Add(new LiveEntry { id = pId, baseLabel = pName, colorHex = colorHex, baseLat = pLat, baseLon = pLon, icon = pIcon, data = val });
            }
        }
    }

    // 단골가게 보기 — 그 회원의 목록 (올린 장소 + 단골가게). 거리 슬라이더 · 칩과 상관없이 전부 · 가까운 순 · 줄 모양은 평소 목록과 같다.
    // 줄을 누르면 길안내 · 사진을 누르면 그 장소 창 (R0926PlaceRows — AR 에 없는 곳은 대리 오브젝트로)
    private int AddFocusData(float lat, float lon, IReadOnlyList<R0926RegularPlace> places)
    {
        int n = 0;
        for (int i = 0; i < places.Count; i++)
        {
            var r = places[i];
            if (r == null) continue;
            string name, colorHex, icon;
            bool pet = false;
            switch (r.data)
            {
                case PlaceData p:
                    name = p.name;
                    colorHex = DataManager.ResolvePlaceColorHex(p.color, p.category, p.name);
                    icon = PlaceIcon(p.category, (p.original_model_type ?? p.model_type) == "custom");
                    pet = p.pet_friendly;
                    break;
                case TourPlaceData t:
                    name = t.title;
                    colorHex = t.color;
                    icon = TourAPIManager.CategoryOf(t);
                    pet = t.petFriendly;
                    break;
                case StoreData s:
                    name = s.name;
                    colorHex = DataManager.ResolvePlaceColorHex(null, s.category, s.name);
                    icon = s.category;
                    break;
                default: continue;
            }
            // 한 줄 글자("<color=#색>이름 - 12m</color>")로 쓰인다 — 줄바꿈이 든 이름 · HEX 가 아닌 색은 줄을 깨뜨린다 (남이 등록한 관광 장소 요약일 수 있다)
            name = string.IsNullOrEmpty(name) ? "" : name.Replace('\n', ' ').Replace('\r', ' ').Trim();
            if (name.Length == 0) continue;
            if (!IsHexColor(colorHex)) colorHex = "FFFFFF";
            float d = CalculateDistance(lat, lon, r.lat, r.lon);
            string id = r.ListId;
            combinedPlaces.Add((r.data, d, id, $"{name} - {Mathf.FloorToInt(d)}m", colorHex));
            liveEntries.Add(new LiveEntry { id = id, baseLabel = name, colorHex = colorHex, baseLat = r.lat, baseLon = r.lon, icon = icon, pet = pet, data = r.data, anyDistance = true, strict = true });
            n++;
        }
        return n;
    }

    private static bool IsHexColor(string s)
    {
        if (s == null || (s.Length != 6 && s.Length != 8)) return false;
        foreach (char c in s) if (!Uri.IsHexDigit(c)) return false;
        return true;
    }

    private float CalculateDistance(double lat1, double lon1, double lat2, double lon2) => (float)GeoHere.Meters(lat1, lon1, lat2, lon2);

    /// <summary>장소 줄 앞 분류 그림 이름 (r0926_c_<이름> — 업로드 칩·필터 칩과 같은 그림). 분류가 없는 3D 모델 · 춤 모델(anim)은 3d,
    /// 둘 다 아니면 null = 흰 점 (10-27 대표님 「아무런 필터, 분류값이 없는 건 흰색 동그라미」)</summary>
    private static string PlaceIcon(string category, bool model)
    {
        if (category == "anim" || string.IsNullOrEmpty(category) && model) return "3d";
        return string.IsNullOrEmpty(category) ? null : category;
    }

    public void ApplyFilters(Dictionary<string, bool> filters) {
        bool petWas = activeFilters != null && activeFilters.GetValueOrDefault("petFriendlyOnly", false);
        bool festWas = activeFilters != null && activeFilters.GetValueOrDefault("festival", false);
        activeFilters = filters;
        if (!petWas && filters != null && filters.GetValueOrDefault("petFriendlyOnly", false)) shelterReroll = true;   // 애견동반을 켤 때마다 보호소를 새로 고른다
        if (!festWas && filters != null && filters.GetValueOrDefault("festival", false)) festivalReroll = true;      // 축제를 켤 때마다 맨 위 축제를 새로 고른다
        UpdateUI();
    }

    private void OnDistanceSliderChanged(float value) {
        maxDisplayDistance = value;
        PlayerPrefs.SetFloat("MaxDisplayDistance", value);
        UpdateDistanceValueText();
        UpdateUI();

        // Propagate distance filter to all managers
        float lat = 36.6361f; float lon = 126.8280f;
#if UNITY_EDITOR
        // 에디터에서는 VirtualLocation 사용
        if (VirtualLocation.Instance != null) {
            lat = VirtualLocation.Instance.Latitude;
            lon = VirtualLocation.Instance.Longitude;
        }
#else
        // GPS 미초기화/권한거부 시 (0,0) 같은 잘못된 좌표 전파 방지
        if (Input.location.status == LocationServiceStatus.Running) {
            lat = Input.location.lastData.latitude;
            lon = Input.location.lastData.longitude;
        }
#endif
        if (dataManager != null) dataManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (tourAPIManager != null) tourAPIManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (terminalManager != null) terminalManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (trainManager != null) trainManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (subwayManager != null) subwayManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (storeManager != null) storeManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (worldManager != null) worldManager.UpdateDistanceFilter(maxDisplayDistance, lat, lon);
        if (p2pManager != null) p2pManager.SetMaxTrackingDistance(maxDisplayDistance);

        // OffScreenIndicator 거리 필터 동기화
        OffScreenIndicator osi = FindFirstObjectByType<OffScreenIndicator>();
        if (osi != null) osi.SetMaxIndicatorDistance(maxDisplayDistance);

        // FilterManager IndicatorOnly 스폰 반경 동기화 — 사용자가 슬라이더로 줄이면 먼 POI도 즉시 제외
        FilterManager filterMgr = UnityEngine.Object.FindFirstObjectByType<FilterManager>(FindObjectsInactive.Include);
        if (filterMgr != null) filterMgr.SetIndicatorRadius(maxDisplayDistance);
    }

    private void UpdateDistanceValueText() {
        if (distanceValueText != null)
            distanceValueText.text = maxDisplayDistance >= 1000f ? $"{(maxDisplayDistance / 1000f):F1}km" : $"{Mathf.RoundToInt(maxDisplayDistance)}m";
    }

    // 캐시된 비교자 — Array.Sort lambda boxing 방지
    private sealed class OrderedComparer : IComparer<(float d, int idx)>
    {
        public static readonly OrderedComparer Instance = new OrderedComparer();
        public int Compare((float d, int idx) a, (float d, int idx) b) => a.d.CompareTo(b.d);
    }
}