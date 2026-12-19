using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using TMPro;
using System.Linq;

public class FilterManager : MonoBehaviour
{
    [Header("Filter Toggles")]
    [SerializeField] private Toggle petFriendlyToggle;
    private Toggle p2pToggle;  // 자동 연결 (Inspector 사용 안함)
    [SerializeField] private Toggle publicDataToggle;
    [SerializeField] private Toggle subwayToggle;
    [SerializeField] private Toggle alcoholToggle;
    [SerializeField] private Toggle trainToggle;
    [SerializeField] private Toggle terminalToggle;
    [SerializeField] private Toggle object3DToggle;
    [SerializeField] private Toggle categoryToggle;
    [Tooltip("축제 칩 — 켜면 목록이 근처 축제만 (AR 은 그대로). 앱을 켤 때마다 꺼진 채 시작")]
    [SerializeField] private Toggle festivalToggle;
    [Tooltip("「공공데이터」 칩 — 근처 가게 (소상공인 상가정보 · StoreManager, 11-20 N8a) + 관광공사 자료 + 기관 자료 중 학교 · 관공서 · 우체국/농협을 뺀 전부 (병원 · 박물관 · 화장실 … · 11-27 · ChipKey). 학교 · 관공서 · 우체국/농협은 「공공기관」 칩(publicDataToggle)")]
    [SerializeField] private Toggle storesToggle;


    [Header("References")]
    [SerializeField] private PlaceListManager placeListManager;
    [SerializeField] private DataManager dataManager;
    [SerializeField] private TourAPIManager tourAPIManager;
    [SerializeField] private TerminalManager terminalManager;
    [SerializeField] private TrainStationManager trainStationManager;
    [SerializeField] private SubwayManager subwayManager;
    [SerializeField] private StoreManager storeManager;
    [SerializeField] private WorldManager worldManager;   // 해외 장소 (Overture · 12-19) — 근처 가게와 같은 「공공데이터」 칩

    [Header("Long Press Settings")]
    [SerializeField] private float longPressDuration = 0.8f;

    // 필터 상태
    // 반려견은 두 가지 — 전부 / 반려견 되는 곳만 (10-18 대표님: '애견동반 안 되는 곳만'(옛 2)은 없앴다)
    public enum PetFriendlyFilterState
    {
        All = 0,                 // 모두 표시 (흰색)
        OnlyPetFriendly = 1      // 애견동반 되는 곳만 (노란색)
    }

    // P2P 사용자 필터 상태
    public enum P2PFilterState
    {
        All = 0,                 // P2P 전체 (핑크색)
        FollowingOnly = 1,       // P2P 팔로잉 (흰색)
        None = 2                 // P2P 제외 (회색)
    }

    // 카테고리 필터 상태
    public enum CategoryFilterState
    {
        All = 0,    // 전체 (흰색)
        Shop = 1,
        Food = 2,
        Cafe = 3,
        Park = 4,
        Toilet = 5,  // 공중화장실 — 색은 모두 DataManager.GetCategoryColor
        Sport = 6,
        Landmark = 7,
        Stay = 8     // 숙소 (11-19 L1) — 저장값이 이 번호라 맨 뒤에 붙인다 (보여 주는 순서는 R0926FilterChip.CatOrder)
    }

    private static readonly string[] categoryStateValues = { "", "shop", "food", "cafe", "park", "toilet", "sport", "landmark", "stay" };

    // 공공데이터가 주로 쓰는 카테고리 — 판별은 IsPublicSource 로 (서버가 is_public 을 안 주는 옛 서버일 때만 이 목록으로 짐작)
    public static readonly HashSet<string> PublicDataCategories = new HashSet<string>
    {
        "gov", "edu", "utility", "landmark", "medical",
        "culture", "sport", "religious", "welfare", "park",
        // toilet은 2026-09 전국 데이터(5.2만건) 구축 후 추가.
        // 빠져 있으면 ① publicData 토글로 끌 수 없어 항상 표시되고
        // ② isPublic=false로 분류돼 공공 별도예산이 아닌 메인예산(maxTotalObjects)에서
        //    사용자 업로드 장소와 경쟁해 도심에서 이들을 밀어낸다.
        "toilet"
    };

    /// <summary>
    /// 기관이 등록한 공공데이터 장소인지 — 서버가 등록자(기관 도메인: DATA.GO.KR · SEOUL.GO.KR …)로 가른 is_public 을 따른다.
    /// 카테고리로 가르면 사람이 '공원'으로 올린 사진도 공공데이터가 돼 '전체'에서 숨고 공원 기본 그림으로 떴다 (10-17 공주대 운동장).
    /// </summary>
    public static bool IsPublicSource(bool? serverFlag, string category)
        => serverFlag ?? PublicDataCategories.Contains(category ?? "");

    /// <summary>
    /// 「공공기관」 칩(publicData 키)에 남는 기관 자료 분류 — 관공서(시청 · 주민센터 · 경찰서 · 소방서) · 학교 · 우체국/농협. 나머지는 모두 「공공데이터」 칩(stores 키).
    /// 11-27 대표님 「'병원 / 화장실 / 박물관' 등은 공공데이터로 … 공공기관(학교 / 소방서 / 경찰서 / 시도 주무관청 / 주민센터 등) 이 아니라」 —
    /// 그래서 병원 · 박물관 · 복지 · 종교와 관광공사 자료(관광지 · 문화시설 · 숙소 · 음식점 …)도 「공공데이터」로 옮겼다
    /// (11-26 9번은 랜드마크 · 공원 · 스포츠 · 화장실 넷만 옮겼고, 박물관 · 병원과 관광공사 자료는 「공공기관」에 남아 있었다).
    /// 기관 칩에 둘 것만 적어 두면 새 공공 분류가 생겨도 「공공데이터」로 간다.
    /// filterKey 는 바꾸지 않는다 — 공공 별도 예산 · 내장 그림 · 애견동반 규칙은 등록자 기준 그대로
    /// </summary>
    public static readonly HashSet<string> PublicOrgChipCategories = new HashSet<string> { "gov", "edu", "utility" };

    /// <summary>이 장소를 켜고 끄는 칩의 키 — 기관 · 관광공사 자료(publicData)는 관공서 · 학교 · 우체국/농협만 「공공기관」(publicData), 나머지는 「공공데이터」(stores). 그 밖은 filterKey 그대로 (목록 · AR 배분 · DataManager · TourAPIManager 가 같이 쓴다)</summary>
    public static string ChipKey(string filterKey, string category)
        => filterKey == "publicData" && !PublicOrgChipCategories.Contains(category ?? "") ? "stores" : filterKey;

    private PetFriendlyFilterState petFriendlyState = PetFriendlyFilterState.All;  // 기본값: 포함
    public PetFriendlyFilterState PetState => petFriendlyState;

    private static FilterManager live;
    /// <summary>3D(Full) 로 띄우는 반경 (m) — 거리로 3D · 인디케이터를 끄는 스크립트가 이 안에서는 끄지 않는다 (11-18 H3). 켜지기 전이면 0</summary>
    public static float FullRadiusNow => live != null ? live.fullObjectRadius : 0f;
    /// <summary>하늘 랜드마크(우팡M 「하늘에 띄우기」)를 3D 로 두는 반경 (m) — 거리로 끄는 스크립트가 하늘 장소는 이 안에서 끄지 않는다 (11-30)</summary>
    public static float SkyRadiusNow => live != null ? live.skyObjectRadius : 0f;
    /// <summary>
    /// 애견동반만 보기가 켜져 있는지 — 교통 매니저가 목록을 다시 받아 스스로 만들 때도 이 값을 본다
    /// (11-14 대표님 「애견동반에서는 지하철, 기차, 터미널 모두 그냥 발생하지 않으면」). 켜지기 전이면 저장된 값
    /// </summary>
    public static bool PetOnlyNow => live != null
        ? live.petFriendlyState == PetFriendlyFilterState.OnlyPetFriendly
        : PlayerPrefs.GetInt(PREF_PET_FRIENDLY, 0) == 1;
    /// <summary>
    /// 지금 고른 분류 값 ("" = 전체) — 관광공사 자료(TourAPIManager)가 숙박만 '숙소'로 보이고 나머지는 숨길 때 (11-19 L1). 켜지기 전이면 저장된 값
    /// </summary>
    public static string ActiveCategoryNow
    {
        get
        {
            if (live != null) return live.GetActiveCategoryFilter();
            int saved = PlayerPrefs.GetInt(PREF_CATEGORY, 0);
            return saved >= 0 && saved < categoryStateValues.Length ? categoryStateValues[saved] : "";
        }
    }
    /// <summary>
    /// 사람 칩의 지금 상태 — 칩을 누르는 건 P2PUserFilterPanel 이 맡으니 그쪽 값을 읽는다.
    /// 예전엔 여기 따로 둔 값(누를 때 바뀌지 않음)을 읽어 칩이 늘 '팔로잉'으로 보였고, 분류를 풀 때도 그 값으로 되돌렸다
    /// </summary>
    public P2PFilterState P2PState
    {
        get
        {
            if (p2pFilterPanel == null) p2pFilterPanel = Object.FindFirstObjectByType<P2PUserFilterPanel>(FindObjectsInactive.Include);
            if (p2pFilterPanel == null) return p2pFilterState;
            switch (p2pFilterPanel.GetCurrentFilterMode())
            {
                case UserFilterMode.All: return P2PFilterState.All;
                case UserFilterMode.FollowingOnly: return P2PFilterState.FollowingOnly;
                default: return P2PFilterState.None;
            }
        }
    }
    private P2PUserFilterPanel p2pFilterPanel;
    public CategoryFilterState CategoryState => categoryState;
    private P2PFilterState p2pFilterState = P2PFilterState.FollowingOnly;  // 기본값: 팔로잉
    private CategoryFilterState categoryState = CategoryFilterState.All;  // 기본값: 전체
    private bool filterPublicData = true;
    private bool filterSubway = true;
    private bool filterAlcohol = true;
    private bool filterTrain = true;
    private bool filterTerminal = true;
    private bool filterObject3D = true;
    private bool filterFestival;   // 축제 / 보물 — 목록 맨 위에 근처 축제 · 보물찾기 (기본 꺼짐)
    private bool filterStores = true;   // 근처 가게 (「공공데이터」 칩)

    private bool isUpdatingToggles = false;

    // 카테고리 선택 시 비활성화할 토글들의 원래 상태 저장
    private bool savedPublicData;
    private bool savedStores;
    private bool savedSubway;
    private bool savedTrain;
    private bool savedTerminal;
    private bool savedAlcohol;
    private bool isCategoryOverrideActive = false;
    private static readonly Color DISABLED_GRAY = new Color(0.5f, 0.5f, 0.5f, 1f);

    // PlayerPrefs 키 (V2)
    private const string PREF_PET_FRIENDLY = "Filter_PetFriendly_V3";
    private const string PREF_P2P = "Filter_P2P_V1";
    private const string PREF_PUBLIC_DATA = "Filter_PublicData_V2";
    private const string PREF_SUBWAY = "Filter_Subway_V2";
    private const string PREF_ALCOHOL = "Filter_Alcohol_V2";
    private const string PREF_TRAIN = "Filter_Train_V2";
    private const string PREF_TERMINAL = "Filter_Terminal_V2";
    private const string PREF_OBJECT3D = "Filter_Object3D_V2";
    private const string PREF_CATEGORY = "Filter_Category_V1";
    private const string PREF_FESTIVAL = "Filter_Festival_V1";
    private const string PREF_STORES = "Filter_Stores_V1";

    // 다국어 데이터
    private Dictionary<string, Dictionary<string, string>> localizedFilterNames = new Dictionary<string, Dictionary<string, string>>
    {
        { "en", new Dictionary<string, string> {
            { "petFriendlyInclude", "Pet Friendly (Include)" },
            { "petFriendlyRequired", "Pet Friendly (Required)" },
            { "p2pAll", "P2P (All)" },
            { "p2pFollowing", "P2P (Following)" },
            { "p2pNone", "P2P (Exclude)" },
            { "publicData", "Public Orgs" },
            { "stores", "Public Data" },
            { "subway", "Metro" },
            { "alcohol", "Alcohol" },
            { "train", "Train" },
            { "terminal", "Bus / Train" },
            { "object3D", "3D Objects" },
            { "festival", "Festivals" },
            { "categoryAll", "Category (All)" },
            { "categoryShop", "Shop" },
            { "categoryFood", "Food" },
            { "categoryCafe", "Cafe" },
            { "categoryPark", "Park" },
            { "categoryToilet", "Public Restroom" },
            { "categorySport", "Sports" },
            { "categoryLandmark", "Landmark" },
            { "categoryStay", "Stays" }
        }},
        { "ko", new Dictionary<string, string> {
            { "petFriendlyInclude", "애견동반(포함)" },
            { "petFriendlyRequired", "애견동반(필수)" },
            { "p2pAll", "P2P(전체)" },
            { "p2pFollowing", "P2P(팔로잉)" },
            { "p2pNone", "P2P(제외)" },
            { "publicData", "공공기관" },   // 기관이 올린 관공서 · 학교 · 우체국/농협만 (ChipKey · 11-27 — 11-18 엔 관광공사 · 기관 자료 전부였다)
            { "stores", "공공데이터" },      // 근처 가게 (StoreManager) + 관광공사 자료 + 병원 · 박물관 · 화장실 같은 기관 공공시설 (ChipKey · 11-27)
            { "subway", "지하철" },
            { "alcohol", "주류판매" },
            { "train", "기차역" },
            { "terminal", "터미널 / 기차" },
            { "object3D", "3D 오브젝트" },
            { "festival", "축제" },
            { "categoryAll", "카테고리(전체)" },
            { "categoryShop", "샵" },
            { "categoryFood", "음식점" },
            { "categoryCafe", "카페" },
            { "categoryPark", "공원" },
            { "categoryToilet", "공중화장실" },
            { "categorySport", "스포츠" },
            { "categoryLandmark", "랜드마크" },
            { "categoryStay", "숙소" }
        }},
        { "ja", new Dictionary<string, string> {
            { "petFriendlyInclude", "ペット同伴(含む)" },
            { "petFriendlyRequired", "ペット同伴(必須)" },
            { "p2pAll", "P2P(全員)" },
            { "p2pFollowing", "P2P(フォロー中)" },
            { "p2pNone", "P2P(除外)" },
            { "publicData", "公共機関" },
            { "stores", "公共データ" },
            { "subway", "地下鉄" },
            { "alcohol", "アルコール" },
            { "train", "鉄道駅" },
            { "terminal", "ターミナル / 駅" },
            { "object3D", "3Dオブジェクト" },
            { "festival", "祭り" },
            { "categoryAll", "カテゴリ(全体)" },
            { "categoryShop", "ショップ" },
            { "categoryFood", "グルメ" },
            { "categoryCafe", "カフェ" },
            { "categoryPark", "公園" },
            { "categoryToilet", "公衆トイレ" },
            { "categorySport", "スポーツ" },
            { "categoryLandmark", "ランドマーク" },
            { "categoryStay", "宿泊" }
        }},
        { "zh", new Dictionary<string, string> {
            { "petFriendlyInclude", "宠物友好(包含)" },
            { "petFriendlyRequired", "宠物友好(必须)" },
            { "p2pAll", "P2P(全部)" },
            { "p2pFollowing", "P2P(关注)" },
            { "p2pNone", "P2P(排除)" },
            { "publicData", "公共机构" },
            { "stores", "公共数据" },
            { "subway", "地铁" },
            { "alcohol", "酒类销售" },
            { "train", "火车站" },
            { "terminal", "客运站 / 火车站" },
            { "object3D", "3D对象" },
            { "festival", "节庆" },
            { "categoryAll", "分类(全部)" },
            { "categoryShop", "商店" },
            { "categoryFood", "美食" },
            { "categoryCafe", "咖啡厅" },
            { "categoryPark", "公园" },
            { "categoryToilet", "公共卫生间" },
            { "categorySport", "运动" },
            { "categoryLandmark", "地标" },
            { "categoryStay", "住宿" }
        }},
        { "es", new Dictionary<string, string> {
            { "petFriendlyInclude", "Mascotas (Incluir)" },
            { "petFriendlyRequired", "Mascotas (Obligatorio)" },
            { "p2pAll", "P2P (Todos)" },
            { "p2pFollowing", "P2P (Siguiendo)" },
            { "p2pNone", "P2P (Excluir)" },
            { "publicData", "Organismos Públicos" },
            { "stores", "Datos Públicos" },
            { "subway", "Metro" },
            { "alcohol", "Alcohol" },
            { "train", "Estación de Tren" },
            { "terminal", "Terminal / Tren" },
            { "object3D", "Objetos 3D" },
            { "festival", "Fiestas" },
            { "categoryAll", "Categoría (Todo)" },
            { "categoryShop", "Tienda" },
            { "categoryFood", "Comida" },
            { "categoryCafe", "Café" },
            { "categoryPark", "Parque" },
            { "categoryToilet", "Baño Público" },
            { "categorySport", "Deportes" },
            { "categoryLandmark", "Punto de Interés" },
            { "categoryStay", "Alojamiento" }
        }}
    };

    // 현재 언어 코드 저장
    private string currentLangCode = "en";

    // P2P 토글은 P2PUserFilterPanel이 전담 처리 (충돌 방지)
    // FilterManager에서는 P2P 토글을 연결하지 않음

    private void AutoConnectFields()
    {
        if (categoryToggle == null)
        {
            Transform ct = transform.Find("CategoryToggle");
            if (ct != null) categoryToggle = ct.GetComponent<Toggle>();
        }
    }

    void Start()
    {
        AutoConnectFields();
        HiddenPlaces.Hidden += OnPlaceHidden;   // 패널이 닫혀 있어도 받도록 OnEnable 이 아닌 여기서

        // Inspector에 연결되지 않은 매니저는 자동으로 찾기
        if (terminalManager == null) terminalManager = Object.FindFirstObjectByType<TerminalManager>();
        if (trainStationManager == null) trainStationManager = Object.FindFirstObjectByType<TrainStationManager>();
        if (subwayManager == null) subwayManager = Object.FindFirstObjectByType<SubwayManager>();
        if (storeManager == null) storeManager = Object.FindAnyObjectByType<StoreManager>(FindObjectsInactive.Include);
        if (worldManager == null) worldManager = Object.FindAnyObjectByType<WorldManager>(FindObjectsInactive.Include);

        live = this;
        LoadFilterSettings();
        UpdateLanguage();

        // PetFriendly는 별도 처리 (3-state)
        if (petFriendlyToggle != null)
        {
            petFriendlyToggle.onValueChanged.AddListener(OnPetFriendlyToggleChanged);
            UpdatePetFriendlyToggleUI();
        }

        SetupToggle(publicDataToggle, filterPublicData, OnPublicDataToggleChanged, "publicData");
        SetupToggle(subwayToggle, filterSubway, OnSubwayToggleChanged, "subway");
        SetupToggle(alcoholToggle, filterAlcohol, OnAlcoholToggleChanged, "alcohol");
        SetupToggle(trainToggle, filterTrain, OnTrainToggleChanged, "train");
        SetupToggle(terminalToggle, filterTerminal, OnTerminalToggleChanged, "terminal");
        SetupToggle(object3DToggle, filterObject3D, OnObject3DToggleChanged, "object3D");
        SetupToggle(festivalToggle, filterFestival, OnFestivalToggleChanged, "festival");
        SetupToggle(storesToggle, filterStores, OnStoresToggleChanged, "stores");

        // Category는 PetFriendly처럼 multi-state이므로 별도 처리
        if (categoryToggle != null)
        {
            categoryToggle.onValueChanged.AddListener(OnCategoryToggleChanged);
            UpdateCategoryToggleUI();
        }

        // 저장된 카테고리 상태가 All이 아니면 오버라이드 적용
        if (categoryState != CategoryFilterState.All)
        {
            ApplyCategoryOverride();
        }

        ApplyAllFilters();

        // Start 시점에서 이미 프로바이더가 등록되어 있으면 바로 시작
        EnsureAllocationLoopStarted();

        // 역방향 안전장치: 매니저들이 먼저 Start되어 등록 실패한 경우 여기서 재탐색
        StartCoroutine(DelayedProviderScan());
    }

    /// <summary>
    /// Start 직후 1초 뒤 프로바이더 탐색 (매니저보다 늦게 Start되는 경우 대비)
    /// </summary>
    private IEnumerator DelayedProviderScan()
    {
        yield return new WaitForSeconds(1f);

        // 아직 등록되지 않은 프로바이더 탐색
        IPlaceCacheProvider[] allProviders = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            as IPlaceCacheProvider[];

        // FindObjectsByType는 인터페이스로 직접 검색 불가 → 개별 매니저 탐색
        if (dataManager != null && dataManager is IPlaceCacheProvider dmProvider && !cacheProviders.Contains(dmProvider))
            RegisterCacheProvider(dmProvider);
        if (tourAPIManager != null && tourAPIManager is IPlaceCacheProvider tourProvider && !cacheProviders.Contains(tourProvider))
            RegisterCacheProvider(tourProvider);
        if (subwayManager != null && subwayManager is IPlaceCacheProvider subwayProvider && !cacheProviders.Contains(subwayProvider))
            RegisterCacheProvider(subwayProvider);
        if (trainStationManager != null && trainStationManager is IPlaceCacheProvider trainProvider && !cacheProviders.Contains(trainProvider))
            RegisterCacheProvider(trainProvider);
        if (terminalManager != null && terminalManager is IPlaceCacheProvider terminalProvider && !cacheProviders.Contains(terminalProvider))
            RegisterCacheProvider(terminalProvider);
        if (storeManager != null && !cacheProviders.Contains(storeManager))
            RegisterCacheProvider(storeManager);
        if (worldManager != null && !cacheProviders.Contains(worldManager))
            RegisterCacheProvider(worldManager);

        // 프로바이더가 있으면 AllocationLoop 시작 보장
        EnsureAllocationLoopStarted();
    }

    private void UpdateLanguage()
    {
        currentLangCode = AppLanguage.Code;

        if (!localizedFilterNames.ContainsKey(currentLangCode)) currentLangCode = "en";
        var texts = localizedFilterNames[currentLangCode];

        // petFriendly는 상태에 따라 다르게 표시하므로 UpdatePetFriendlyToggleUI에서 처리
        SetToggleLabel(publicDataToggle, texts["publicData"]);
        SetToggleLabel(subwayToggle, texts["subway"]);
        SetToggleLabel(alcoholToggle, texts["alcohol"]);
        SetToggleLabel(trainToggle, texts["train"]);
        SetToggleLabel(terminalToggle, texts["terminal"]);
        SetToggleLabel(object3DToggle, texts["object3D"]);
        SetToggleLabel(festivalToggle, texts["festival"]);
        SetToggleLabel(storesToggle, texts["stores"]);
    }

    private void SetToggleLabel(Toggle toggle, string text)
    {
        if (toggle == null) return;

        // Legacy Text 시도
        Text label = toggle.GetComponentInChildren<Text>(true);
        if (label != null)
        {
            label.text = text;
        }

        // TMPro Text 시도
        TextMeshProUGUI tmpLabel = toggle.GetComponentInChildren<TextMeshProUGUI>(true);
        if (tmpLabel != null)
        {
            tmpLabel.text = text;
        }
    }

    // 애견동반 필터 색상 (하드코딩)
    private static readonly Color PET_COLOR_YELLOW = new Color(0.984f, 0.757f, 0.365f);  // 노란색 #fbc15d (필수)
    private static readonly Color PET_COLOR_WHITE = Color.white;                          // 흰색 (포함)

    private void UpdatePetFriendlyToggleUI()
    {
        if (petFriendlyToggle == null) return;

        isUpdatingToggles = true;

        // isOn은 항상 true로 유지 (Unity Toggle 색상 처리 방지)
        petFriendlyToggle.isOn = true;

        // 다국어 텍스트 가져오기
        var texts = localizedFilterNames.ContainsKey(currentLangCode)
            ? localizedFilterNames[currentLangCode]
            : localizedFilterNames["en"];

        string newLabelText = "";
        Color bgColor = PET_COLOR_YELLOW;

        // 상태에 따라 UI 업데이트
        // 필수(노란색) / 포함(흰색)
        switch (petFriendlyState)
        {
            case PetFriendlyFilterState.OnlyPetFriendly:
                bgColor = PET_COLOR_YELLOW;  // 노란색
                newLabelText = texts["petFriendlyRequired"];  // 애견동반(필수)
                break;
            default:
                bgColor = PET_COLOR_WHITE;  // 흰색
                newLabelText = texts["petFriendlyInclude"];  // 애견동반(포함)
                break;
        }

        SetToggleBackgroundAndCheckmark(petFriendlyToggle, bgColor);
        SetToggleLabel(petFriendlyToggle, newLabelText);

        isUpdatingToggles = false;
    }

    // P2P 필터 색상 (하드코딩)
    private static readonly Color P2P_COLOR_FOLLOWING = new Color(0.91f, 0.33f, 0.63f);  // 핑크색 #E854A1 (팔로잉)
    private static readonly Color P2P_COLOR_ALL = Color.white;                            // 흰색 (전체)
    private static readonly Color P2P_COLOR_NONE = new Color(0.5f, 0.5f, 0.5f);          // 회색 (제외)

    private void UpdateP2PToggleUI()
    {
        if (p2pToggle == null) return;

        isUpdatingToggles = true;

        // isOn은 항상 true로 유지 (Unity Toggle 색상 처리 방지)
        p2pToggle.isOn = true;

        // 다국어 텍스트 가져오기
        var texts = localizedFilterNames.ContainsKey(currentLangCode)
            ? localizedFilterNames[currentLangCode]
            : localizedFilterNames["en"];

        string newLabelText = "";
        Color bgColor = P2P_COLOR_FOLLOWING;

        // 상태에 따라 UI 업데이트
        // 팔로잉(핑크색) -> 전체(흰색) -> 제외(회색)
        switch (p2pFilterState)
        {
            case P2PFilterState.FollowingOnly:
                bgColor = P2P_COLOR_FOLLOWING;  // 핑크색
                newLabelText = texts["p2pFollowing"];
                break;
            case P2PFilterState.All:
                bgColor = P2P_COLOR_ALL;        // 흰색
                newLabelText = texts["p2pAll"];
                break;
            case P2PFilterState.None:
                bgColor = P2P_COLOR_NONE;       // 회색
                newLabelText = texts["p2pNone"];
                break;
        }

        SetToggleBackgroundAndCheckmark(p2pToggle, bgColor);
        SetToggleLabel(p2pToggle, newLabelText);

        isUpdatingToggles = false;
    }

    private void SetToggleBackground(Toggle toggle, Color color)
    {
        if (toggle == null) return;

        // Toggle의 "Background" 자식 오브젝트에서 Image 찾기
        Transform bgTransform = toggle.transform.Find("Background");
        if (bgTransform != null)
        {
            Image bgImage = bgTransform.GetComponent<Image>();
            if (bgImage != null)
            {
                bgImage.color = color;
            }
        }
    }

    /// <summary>
    /// Toggle의 Background와 Checkmark 모두 같은 색상으로 설정
    /// </summary>
    private void SetToggleBackgroundAndCheckmark(Toggle toggle, Color color)
    {
        if (toggle == null) return;

        // Background 색상 설정
        Transform bgTransform = toggle.transform.Find("Background");
        if (bgTransform != null)
        {
            Image bgImage = bgTransform.GetComponent<Image>();
            if (bgImage != null)
            {
                bgImage.color = color;
            }

            // Checkmark도 같은 색상으로 (Background 아래에 있는 경우)
            Transform checkmark = bgTransform.Find("Checkmark");
            if (checkmark != null)
            {
                Image checkImage = checkmark.GetComponent<Image>();
                if (checkImage != null)
                {
                    checkImage.color = color;
                }
            }
        }

        // Checkmark가 직접 자식인 경우
        Transform directCheckmark = toggle.transform.Find("Checkmark");
        if (directCheckmark != null)
        {
            Image checkImage = directCheckmark.GetComponent<Image>();
            if (checkImage != null)
            {
                checkImage.color = color;
            }
        }

        // Graphic (targetGraphic) 색상도 설정
        if (toggle.graphic != null)
        {
            toggle.graphic.color = color;
        }
    }

    private void SetToggleLabelColor(Toggle toggle, Color color)
    {
        if (toggle == null) return;

        // Toggle의 Label Text 찾기
        Text label = toggle.GetComponentInChildren<Text>();
        if (label != null)
        {
            label.color = color;
        }
    }

    private void SetupToggle(Toggle toggle, bool initialValue, UnityEngine.Events.UnityAction<bool> callback, string filterName)
    {
        if (toggle != null)
        {
            toggle.isOn = initialValue;
            toggle.onValueChanged.AddListener(callback);

            // 0926 칩은 길게 누르기('이것만')를 칩이 직접 한다 — 여기서도 걸면 0.8초 넘게 누른 손을 뗄 때 칩이 다시 꺼졌다
            if (toggle.GetComponent<R0926FilterChip>() != null) return;
            LongPressHandler handler = toggle.gameObject.AddComponent<LongPressHandler>();
            handler.longPressDuration = longPressDuration;
            handler.onLongPress = () => OnLongPress(filterName);
        }
    }

    private void OnLongPress(string filterName)
    {
        isUpdatingToggles = true;

        // 반려견은 조건을 걸지 않는다 ('이것만'이어도 반려견 되는 곳만으로 좁히지 않게)
        petFriendlyState = PetFriendlyFilterState.All;
        // P2P도 마찬가지
        p2pFilterState = (filterName == "p2p") ? P2PFilterState.All : P2PFilterState.None;
        filterPublicData = (filterName == "publicData");
        filterStores = (filterName == "stores");
        filterSubway = (filterName == "subway");
        filterAlcohol = (filterName == "alcohol");
        filterTrain = filterTerminal = (filterName == "train" || filterName == "terminal");   // 터미널 / 기차는 한 칩
        filterObject3D = object3DToggle == null || filterName == "object3D";   // 3D 칩이 없으면 3D 는 늘 보인다 (11-18)
        categoryState =(filterName == "category") ? CategoryFilterState.All : CategoryFilterState.All;

        UpdateAllToggleUI();
        SaveFilterSettings();

        isUpdatingToggles = false;
        ApplyAllFilters();
    }

    private void LoadFilterSettings()
    {
        // 옛 '애견동반 안 되는 곳만'(2)으로 저장돼 있으면 전부(0)로
        petFriendlyState = PlayerPrefs.GetInt(PREF_PET_FRIENDLY, 0) == 1 ? PetFriendlyFilterState.OnlyPetFriendly : PetFriendlyFilterState.All;
        p2pFilterState = (P2PFilterState)PlayerPrefs.GetInt(PREF_P2P, 1); // 기본값 FollowingOnly (1) = 팔로잉
        filterPublicData = PlayerPrefs.GetInt(PREF_PUBLIC_DATA, 1) == 1;
        filterSubway = PlayerPrefs.GetInt(PREF_SUBWAY, 1) == 1;
        // 주류 칩은 화면에 없다 — 예전엔 기차역 칩이 이 토글로도 잘못 이어져, 기차역을 끄면 술 파는 가게까지 숨었다 (10-19). 칩이 없으면 늘 보인다
        filterAlcohol = alcoholToggle == null || PlayerPrefs.GetInt(PREF_ALCOHOL, 1) == 1;
        // 터미널 / 기차는 한 칩 (10-18) — 따로 저장돼 있던 값은 하나라도 켜져 있으면 둘 다 켠다
        filterTrain = filterTerminal = PlayerPrefs.GetInt(PREF_TRAIN, 1) == 1 || PlayerPrefs.GetInt(PREF_TERMINAL, 1) == 1;
        // 3D 칩은 없앴다 (11-18 대표님 — 3D 는 늘 보이게 · 그 자리는 「공공기관」 칩). 칩이 없으면 예전에 꺼 둔 값이 남아 있어도 늘 보인다
        filterObject3D = object3DToggle == null || PlayerPrefs.GetInt(PREF_OBJECT3D, 1) == 1;
        if (object3DToggle == null && PlayerPrefs.GetInt(PREF_OBJECT3D, 1) != 1) PlayerPrefs.SetInt(PREF_OBJECT3D, 1);   // 저장값을 처음 읽는 DataManager 도 숨기지 않게
        filterStores = PlayerPrefs.GetInt(PREF_STORES, 1) == 1;
        int savedCategory = PlayerPrefs.GetInt(PREF_CATEGORY, 0);
        categoryState = savedCategory >= 0 && savedCategory < categoryStateValues.Length ? (CategoryFilterState)savedCategory : CategoryFilterState.All;   // 모르는 번호는 전체로
        filterFestival = PlayerPrefs.GetInt(PREF_FESTIVAL, 0) == 1;
    }

    private void SaveFilterSettings()
    {
        PlayerPrefs.SetInt(PREF_PET_FRIENDLY, (int)petFriendlyState);
        PlayerPrefs.SetInt(PREF_P2P, (int)p2pFilterState);
        PlayerPrefs.SetInt(PREF_PUBLIC_DATA, filterPublicData ? 1 : 0);
        PlayerPrefs.SetInt(PREF_SUBWAY, filterSubway ? 1 : 0);
        PlayerPrefs.SetInt(PREF_ALCOHOL, filterAlcohol ? 1 : 0);
        PlayerPrefs.SetInt(PREF_TRAIN, filterTrain ? 1 : 0);
        PlayerPrefs.SetInt(PREF_TERMINAL, filterTerminal ? 1 : 0);
        PlayerPrefs.SetInt(PREF_OBJECT3D, filterObject3D ? 1 : 0);
        PlayerPrefs.SetInt(PREF_CATEGORY, (int)categoryState);
        PlayerPrefs.SetInt(PREF_FESTIVAL, filterFestival ? 1 : 0);
        PlayerPrefs.SetInt(PREF_STORES, filterStores ? 1 : 0);
        PlayerPrefs.Save();
    }

    private void UpdateAllToggleUI()
    {
        UpdatePetFriendlyToggleUI();
        // P2P 토글은 P2PUserFilterPanel이 전담 처리
        if (publicDataToggle != null) publicDataToggle.isOn = filterPublicData;
        if (storesToggle != null) storesToggle.isOn = filterStores;
        if (subwayToggle != null) subwayToggle.isOn = filterSubway;
        if (alcoholToggle != null) alcoholToggle.isOn = filterAlcohol;
        if (trainToggle != null) trainToggle.isOn = filterTrain;
        if (terminalToggle != null) terminalToggle.isOn = filterTerminal;
        if (object3DToggle != null) object3DToggle.isOn = filterObject3D;
        UpdateCategoryToggleUI();
    }

    private void OnPetFriendlyToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;

        // 두 가지를 오간다: 포함 <-> 반려견 되는 곳만 (10-18 대표님 — '애견동반 안 됨'은 없앴다)
        petFriendlyState = petFriendlyState == PetFriendlyFilterState.OnlyPetFriendly
            ? PetFriendlyFilterState.All
            : PetFriendlyFilterState.OnlyPetFriendly;

        UpdatePetFriendlyToggleUI();
        SaveFilterSettings();
        ApplyAllFilters();
    }

    private void OnP2PToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;

        // 3단계 순환: 팔로잉(핑크색) -> 전체(흰색) -> 제외(회색)
        switch (p2pFilterState)
        {
            case P2PFilterState.FollowingOnly:
                p2pFilterState = P2PFilterState.All;
                break;
            case P2PFilterState.All:
                p2pFilterState = P2PFilterState.None;
                break;
            case P2PFilterState.None:
                p2pFilterState = P2PFilterState.FollowingOnly;
                break;
        }

        UpdateP2PToggleUI();
        SaveFilterSettings();
        ApplyAllFilters();
    }

    private void OnPublicDataToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterPublicData = isOn;
        SaveFilterSettings();
        ApplyAllFilters();
    }

    private void OnStoresToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterStores = isOn;
        SaveFilterSettings();
        ApplyAllFilters();
    }

    private void OnSubwayToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterSubway = isOn;
        SaveFilterSettings();
        ApplyAllFilters();
    }

    private void OnAlcoholToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterAlcohol = isOn;
        SaveFilterSettings();
        ApplyAllFilters();
    }

    // 터미널 / 기차는 한 칩 (10-18 대표님) — 어느 토글로 와도 둘 다 켜고 끈다
    private void OnTrainToggleChanged(bool isOn) => OnTerminalToggleChanged(isOn);

    private void OnTerminalToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterTrain = filterTerminal = isOn;
        if (trainToggle != null && trainToggle.isOn != isOn) trainToggle.SetIsOnWithoutNotify(isOn);
        if (terminalToggle != null && terminalToggle.isOn != isOn) terminalToggle.SetIsOnWithoutNotify(isOn);
        SaveFilterSettings();
        ApplyAllFilters();
    }

    private void OnObject3DToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterObject3D = isOn;
        SaveFilterSettings();
        ApplyAllFilters();
    }

    // 축제 / 보물 칩 (10-23 · 10-27 대표님) — 다른 칩은 그대로, 목록 맨 위에 근처 축제 · 보물찾기를 더한다 (AR 배분은 그대로라 목록에만 알린다)
    private void OnFestivalToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;
        filterFestival = isOn;
        SaveFilterSettings();
        if (placeListManager != null) placeListManager.ApplyFilters(GetActiveFilters());
    }

    // ============================================================
    // 카테고리 토글 — 고르기 목록이 걸려 있으면 펼치고, 없으면 누를 때마다 다음 분류로
    // ============================================================

    /// <summary>
    /// 분류 칩을 누르면 펼치는 고르기 목록 — 목록 시트의 R0926CategoryMenu 가 켜져 있는 동안 건다.
    /// 10-17 대표님: 누를 때마다 넘어가면 지금이 '전체'인지, 몇 번째가 샵·음식점인지 계속 눌러 봐야 안다.
    /// </summary>
    public System.Action CategoryPicker;

    private void OnCategoryToggleChanged(bool isOn)
    {
        if (isUpdatingToggles) return;

        if (CategoryPicker != null)
        {
            UpdateCategoryToggleUI();   // 누르며 꺼진 토글을 다시 켜 둔다 (분류 칩은 늘 켜짐)
            CategoryPicker();
            return;
        }

        // 순환 (보여 주는 순서): 전체 → 음식점 → 카페 → 샵 → 숙소 → 공원 → 스포츠 → 화장실 → 랜드마크 → 전체
        var order = R0926FilterChip.CatOrder;
        int at = System.Array.IndexOf(order, (int)categoryState);
        SetCategory((CategoryFilterState)order[(at + 1) % order.Length]);
    }

    /// <summary>분류를 고른다 — 고르기 목록과 순환이 같이 쓴다</summary>
    public void SetCategory(CategoryFilterState state)
    {
        if ((int)state < 0 || (int)state >= categoryStateValues.Length || state == categoryState) return;
        categoryState = state;

        // 카테고리 선택 시 공공데이터·교통 토글 비활성화 (사람 칩은 분류와 따로)
        ApplyCategoryOverride();

        UpdateCategoryToggleUI();
        SaveFilterSettings();
        ApplyAllFilters();
    }

    /// <summary>
    /// 카테고리가 선택되면 공공데이터/교통/주류 토글을 회색으로 비활성화
    /// 카테고리=All로 돌아오면 원래 상태 복원
    /// (사람 칩은 분류와 따로 — 분류를 골라도 사람은 사람 칩대로 보이고 칩도 누를 수 있다. 11-30 대표님 「분류랑 사람은 상관없으니 그냥 보이도록」)
    /// (분류를 고르면 「공공기관」 · 「공공데이터」 칩과 상관없이 그 분류 전부 — 11-22 대표님 「원래대로 '전체'보다 많을 수 있도록 … '공공데이터' 를 키지 않아도 해당 분류를 눌렀을 때 관련한 내용이 모두 발생하도록」 · 11-21 S7 에 칩대로 바꿨다가 되돌림)
    /// </summary>
    private void ApplyCategoryOverride()
    {
        bool categoryActive = categoryState != CategoryFilterState.All;

        if (categoryActive && !isCategoryOverrideActive)
        {
            // 카테고리 선택됨 → 현재 상태 저장 후 비활성화
            isCategoryOverrideActive = true;
            savedPublicData = filterPublicData;
            savedStores = filterStores;
            savedSubway = filterSubway;
            savedTrain = filterTrain;
            savedTerminal = filterTerminal;
            savedAlcohol = filterAlcohol;
        }
        else if (!categoryActive && isCategoryOverrideActive)
        {
            // 카테고리=All로 복귀 → 원래 상태 복원
            isCategoryOverrideActive = false;
            filterPublicData = savedPublicData;
            filterStores = savedStores;
            filterSubway = savedSubway;
            filterTrain = savedTrain;
            filterTerminal = savedTerminal;
            filterAlcohol = savedAlcohol;
        }

        isUpdatingToggles = true;

        if (categoryActive)
        {
            // 체크된 채로 회색 박스 표시 (비활성화 상태)
            SetToggleDisabledVisual(publicDataToggle);
            SetToggleDisabledVisual(storesToggle);
            SetToggleDisabledVisual(subwayToggle);
            SetToggleDisabledVisual(trainToggle);
            SetToggleDisabledVisual(terminalToggle);
            SetToggleDisabledVisual(alcoholToggle);

            // 토글 터치 불가
            SetToggleInteractable(publicDataToggle, false);
            SetToggleInteractable(storesToggle, false);
            SetToggleInteractable(subwayToggle, false);
            SetToggleInteractable(trainToggle, false);
            SetToggleInteractable(terminalToggle, false);
            SetToggleInteractable(alcoholToggle, false);
        }
        else
        {
            // 원래 상태로 복원 (SetIsOnWithoutNotify로 이벤트 발생 방지)
            if (publicDataToggle != null) publicDataToggle.SetIsOnWithoutNotify(filterPublicData);
            if (storesToggle != null) storesToggle.SetIsOnWithoutNotify(filterStores);
            if (subwayToggle != null) subwayToggle.SetIsOnWithoutNotify(filterSubway);
            if (trainToggle != null) trainToggle.SetIsOnWithoutNotify(filterTrain);
            if (terminalToggle != null) terminalToggle.SetIsOnWithoutNotify(filterTerminal);
            if (alcoholToggle != null) alcoholToggle.SetIsOnWithoutNotify(filterAlcohol);

            // 토글 터치 가능으로 복원
            SetToggleInteractable(publicDataToggle, true);
            SetToggleInteractable(storesToggle, true);
            SetToggleInteractable(subwayToggle, true);
            SetToggleInteractable(trainToggle, true);
            SetToggleInteractable(terminalToggle, true);
            SetToggleInteractable(alcoholToggle, true);

            // 비활성화 비주얼 해제 → 원래 on/off 색상 복원
            RestoreToggleVisual(publicDataToggle, filterPublicData);
            RestoreToggleVisual(storesToggle, filterStores);
            RestoreToggleVisual(subwayToggle, filterSubway);
            RestoreToggleVisual(trainToggle, filterTrain);
            RestoreToggleVisual(terminalToggle, filterTerminal);
            RestoreToggleVisual(alcoholToggle, filterAlcohol);

            // Unity Toggle 내부 PlayEffect가 비동기로 색상을 덮어쓸 수 있으므로
            // 1프레임 후 색상 강제 재적용
            StartCoroutine(DelayedRestoreToggleVisuals());
        }

        isUpdatingToggles = false;
    }

    /// <summary>
    /// Unity Toggle 내부 PlayEffect가 비동기로 graphic 색상을 덮어쓰는 문제 방지
    /// 1프레임 뒤에 색상 강제 재적용
    /// </summary>
    private IEnumerator DelayedRestoreToggleVisuals()
    {
        yield return null;
        RestoreToggleVisual(publicDataToggle, filterPublicData);
        RestoreToggleVisual(storesToggle, filterStores);
        RestoreToggleVisual(subwayToggle, filterSubway);
        RestoreToggleVisual(trainToggle, filterTrain);
        RestoreToggleVisual(terminalToggle, filterTerminal);
        RestoreToggleVisual(alcoholToggle, filterAlcohol);
    }

    /// <summary>
    /// 토글을 체크된 상태로 유지하면서 박스만 회색으로 표시
    /// </summary>
    private void SetToggleDisabledVisual(Toggle toggle)
    {
        if (toggle == null) return;
        toggle.SetIsOnWithoutNotify(true);
        SetToggleBackgroundAndCheckmark(toggle, DISABLED_GRAY);
        SetToggleLabelColor(toggle, DISABLED_GRAY);
    }

    /// <summary>
    /// 토글 원래 색상 복원
    /// </summary>
    private void RestoreToggleVisual(Toggle toggle, bool isOn)
    {
        if (toggle == null) return;
        toggle.SetIsOnWithoutNotify(isOn);
        Color color = isOn ? Color.white : DISABLED_GRAY;
        SetToggleBackgroundAndCheckmark(toggle, color);
        SetToggleLabelColor(toggle, Color.white);
    }

    private void SetToggleInteractable(Toggle toggle, bool interactable)
    {
        if (toggle == null) return;
        toggle.interactable = interactable;
    }

    private void UpdateCategoryToggleUI()
    {
        if (categoryToggle == null) return;

        isUpdatingToggles = true;

        // isOn은 항상 true로 유지 (Unity Toggle 색상 처리 방지)
        categoryToggle.isOn = true;

        var texts = localizedFilterNames.ContainsKey(currentLangCode)
            ? localizedFilterNames[currentLangCode]
            : localizedFilterNames["en"];

        string labelText = "";
        Color bgColor = Color.white;

        switch (categoryState)
        {
            case CategoryFilterState.All:
                bgColor = Color.white;
                labelText = texts["categoryAll"];
                break;
            case CategoryFilterState.Shop:
                bgColor = DataManager.GetCategoryColor("shop");
                labelText = texts["categoryShop"];
                break;
            case CategoryFilterState.Food:
                bgColor = DataManager.GetCategoryColor("food");
                labelText = texts["categoryFood"];
                break;
            case CategoryFilterState.Cafe:
                bgColor = DataManager.GetCategoryColor("cafe");
                labelText = texts["categoryCafe"];
                break;
            case CategoryFilterState.Park:
                bgColor = DataManager.GetCategoryColor("park");
                labelText = texts["categoryPark"];
                break;
            case CategoryFilterState.Toilet:
                bgColor = DataManager.GetCategoryColor("toilet");
                labelText = texts["categoryToilet"];
                break;
            case CategoryFilterState.Sport:
                bgColor = DataManager.GetCategoryColor("sport");
                labelText = texts["categorySport"];
                break;
            case CategoryFilterState.Landmark:
                bgColor = DataManager.GetCategoryColor("landmark");
                labelText = texts["categoryLandmark"];
                break;
            case CategoryFilterState.Stay:
                bgColor = DataManager.GetCategoryColor("stay");
                labelText = texts["categoryStay"];
                break;
        }

        SetToggleBackgroundAndCheckmark(categoryToggle, bgColor);
        SetToggleLabel(categoryToggle, labelText);
        SetToggleLabelColor(categoryToggle, categoryState == CategoryFilterState.All ? Color.white : bgColor);

        isUpdatingToggles = false;
    }

    /// <summary>
    /// 현재 선택된 카테고리 필터 값 반환 (빈 문자열 = 전체)
    /// </summary>
    public string GetActiveCategoryFilter()
    {
        return categoryStateValues[(int)categoryState];
    }

    private void ApplyAllFilters()
    {
        Dictionary<string, bool> filters = GetActiveFilters();

        // 필터로 끄는 오브젝트는 화살표 모드여도 화살표를 남기지 않는다
        OffScreenIndicator.DropDisabledArrows = true;
        try
        {
            if (placeListManager != null) placeListManager.ApplyFilters(filters);
            if (dataManager != null) dataManager.ApplyFilters(filters);
            if (tourAPIManager != null) tourAPIManager.ApplyFilters(filters);
            if (terminalManager != null) terminalManager.ApplyFilters(filters);
            if (trainStationManager != null) trainStationManager.ApplyFilters(filters);
            if (subwayManager != null) subwayManager.ApplyFilters(filters);
            if (storeManager != null) storeManager.ApplyFilters(filters);
            if (worldManager != null) worldManager.ApplyFilters(filters);

            // P2P 필터는 P2PUserFilterPanel이 전담 처리

            // 중앙 배분 즉시 재실행 (필터 변경 반영)
            TriggerReallocation();
        }
        finally { OffScreenIndicator.DropDisabledArrows = false; }
    }

    public Dictionary<string, bool> GetActiveFilters()
    {
        bool categoryActive = categoryState != CategoryFilterState.All;

        return new Dictionary<string, bool>
        {
            { "petFriendlyOnly", petFriendlyState == PetFriendlyFilterState.OnlyPetFriendly },
            { "petFriendlyAll", petFriendlyState == PetFriendlyFilterState.All },
            { "publicData", categoryActive ? false : filterPublicData },
            { "stores", categoryActive ? false : filterStores },   // 분류를 고른 동안은 그 분류의 가게만 (StoreManager · PassesSourceOrCategory)
            { "subway", categoryActive ? false : filterSubway },
            { "alcohol", filterAlcohol },   // 분류를 골라도 술 파는 곳을 숨기지 않는다 (예전 false — '음식점'을 고르면 술 파는 식당이 빠졌다)
            { "train", categoryActive ? false : filterTrain },
            { "terminal", categoryActive ? false : filterTerminal },
            { "object3D", filterObject3D },
            { "categoryFilter", categoryActive },
            { "p2pUsers", true },   // 분류를 골라도 사람은 사람 칩대로 (11-30)
            { "festival", filterFestival }   // 목록만 — 맨 위에 근처 축제 · 보물찾기 (PlaceListManager)
        };
    }

    // ============================================================
    // 중앙 배분 시스템 — Full 20개 + IndicatorOnly 20개 + OffScreen 16개
    // ============================================================

    [Header("Central Allocation")]
    [Tooltip("화면에 동시 표시되는 오브젝트 총 한도 (Full + IndicatorOnly 합계)")]
    [SerializeField] private int maxTotalObjects = 16;
    [Tooltip("Full 3D 오브젝트 최대 수 — maxTotalObjects 한도 안에서 추가 제한")]
    [SerializeField] private int maxFullObjects = 16;
    [Tooltip("공공데이터(앱 내장 이미지) 전용 Full 한도 — 메인 예산과 별도(가산). 근처 공공시설을 박스 대신 실제 오브젝트로 보장 표시. ⚠️ 너무 크면 저사양폰 부담(권장 16~24)")]
    [SerializeField] private int maxPublicFullObjects = 20;
    [Tooltip("공중화장실은 가까운 이 수만큼만 (3D·화살표 합쳐) — 화장실이 공공데이터의 대부분이라 도심에선 화장실로만 찰 수 있다. 넘는 화장실은 예산을 쓰지 않고 건너뛴다 ('화장실' 분류 칩을 고른 동안은 넘는 것도 화살표로)")]
    [SerializeField] private int maxToiletFullObjects = 3;
    [Tooltip("관광공사 숙박(호텔 · 펜션 · 게스트하우스 · 한옥 …)도 '전체'일 땐 가까운 이 수만큼만 (3D·화살표 합쳐) — 도심엔 숙소가 수십 곳이라 사람이 올린 곳이 밀려난다. '숙소'를 고른 동안은 한도 없음 (11-19 L3)")]
    [SerializeField] private int maxStayObjects = 4;
    [Tooltip("근처 가게(소상공인 상가정보 · 「공공데이터」 칩)도 '전체'일 땐 가까운 이 수만큼만 (3D·화살표 합쳐) — 상가엔 50m 안에도 가게가 수십 곳이라 사람이 올린 곳이 밀려난다. 분류를 고르거나 「공공데이터」 칩만 볼 때(길게 누르기)는 한도 없음 (11-20 N8a)")]
    [SerializeField] private int maxStoreObjects = 6;
    [Tooltip("IndicatorOnly 경량 오브젝트 최대 수 — maxTotalObjects 한도 안에서 추가 제한")]
    [SerializeField] private int maxIndicatorObjects = 16;
    [Tooltip("Full 오브젝트 생성 반경 (m) — 이 안에서만 Full 스폰")]
    [SerializeField] private float fullObjectRadius = 500f;
    /// <summary>3D 오브젝트가 실제로 생기는 최대 거리 (m) — 이 밖은 화살표·박스만</summary>
    public float FullObjectRadius => fullObjectRadius;
    [Tooltip("IndicatorOnly 생성 반경 (m) — PlaceListManager.distanceSlider로 런타임 동기화됨")]
    [SerializeField] private float indicatorObjectRadius = 5000f;
    [Tooltip("하늘 랜드마크(우팡M 「하늘에 띄우기」)를 3D 로 띄우는 반경 (m) — 거리 밀어 주기 · fullObjectRadius 와 따로. 땅 위 약 200m 라 3km 면 지평선 위 약 4° (11-30)")]
    [SerializeField] private float skyObjectRadius = 3000f;
    [Tooltip("하늘 랜드마크 3D 최대 수 — 메인 · 공공 예산과 따로(가산)")]
    [SerializeField] private int maxSkyObjects = 4;
    [Tooltip("배분 갱신 주기 (초) — 도보 1.1m/s 기준 10초 = 11m 이동, 충분한 정밀도")]
    [SerializeField] private float allocationInterval = 10f;
    [Tooltip("배분 히스테리시스 (m) — 이미 표시 중인 오브젝트는 거리를 이만큼 깎아 우대. 예산 경계에서 GPS 노이즈로 매 사이클 디스폰/재스폰 진동(화살표 깜빡임·GLB 재로드 끊김) 방지")]
    [SerializeField] private float allocationHysteresisMeters = 20f;
    [Tooltip("캐시 갱신 거리 (m) — 이만큼 이동 시 전체 캐시 새로고침")]
    [SerializeField] private float cacheRefreshDistance = 1000f;
    [Tooltip("장소 목록을 아직 못 받은 매니저(인터넷 끊김·서버 응답 없음)를 다시 요청하는 간격 (초). 인터넷·서버가 다시 이어지면 기다리지 않고 바로 요청")]
    [SerializeField] private float unreadyCacheRetryInterval = 20f;
    [Tooltip("계속 실패하면 다시 요청하는 간격을 두 배씩 늘리는 최대치 (초) — 서버 장애 때 모든 기기가 같은 간격으로 몰리지 않게. 간격 이하로 두면 늘리지 않는다")]
    [SerializeField] private float unreadyCacheRetryMaxInterval = 160f;

    [Header("Speed Tracking — LoadingManager fallback 판정용")]
    [Tooltip("속도 샘플링 주기 (초) — 3초 권장. 1~2초는 GPS 노이즈 필터(8m) 때문에 중속 구간이 노이즈로 먹힘")]
    [SerializeField] private float speedSampleInterval = 3f;
    [Tooltip("속도 계산 이동 평균 윈도우 (초) — 길수록 GPS 노이즈에 덜 민감, 짧을수록 감속 반응 빠름")]
    [SerializeField] private float speedAverageWindow = 6f;
    [Tooltip("GPS 노이즈 필터 — 이 거리(m) 미만 변화는 무시 (정지/도보 시 좌표 떨림 제거)")]
    [SerializeField] private float gpsNoiseThresholdMeters = 8f;

    [Header("Slow-down Refresh — 감속 시 위치 재검토")]
    [Tooltip("이 속도(km/h) 미만으로 감속 시 한 번 리프레쉬 (차량/지하철 하차 후 정확한 위치 재동기화)")]
    [SerializeField] private float slowRefreshThresholdKmh = 5f;
    [Tooltip("리프레쉬를 트리거하기 위해 필요한 직전 최고 속도 (km/h) — 이보다 빨랐어야 감속으로 인정")]
    [SerializeField] private float slowRefreshRequiredPeakKmh = 25f;
    [Tooltip("'직전에 빨랐다' 인정 시간 (초) — 이 시간 안에 고속이었어야 감속 리프레쉬 트리거")]
    [SerializeField] private float recentFastWindow = 60f;
    [Tooltip("감속 리프레쉬 쿨다운 (초) — 이 시간 이내 재트리거 방지")]
    [SerializeField] private float slowRefreshCooldown = 30f;

    // GPS 샘플 큐: (time, lat, lon)
    private Queue<(float time, float lat, float lon)> gpsSamples = new Queue<(float, float, float)>();
    // 외부 조회용 최근 계산 속도 (km/h). -1 = 샘플 부족
    private float cachedSpeedKmh = -1f;
    public float CurrentSpeedKmh => cachedSpeedKmh;

    // 감속 리프레쉬 상태
    private float lastFastTime = -999f;         // 마지막으로 slowRefreshRequiredPeakKmh 이상이었던 시각
    private float lastSlowRefreshTime = -999f;  // 마지막 감속 리프레쉬 시각
    private Vector2 lastValidGpsPosition = Vector2.zero; // GPS 노이즈 필터용 마지막 유효 위치

    private List<IPlaceCacheProvider> cacheProviders = new List<IPlaceCacheProvider>();
    private HashSet<string> currentFullAllocations = new HashSet<string>();
    private HashSet<string> currentIndicatorAllocations = new HashSet<string>();
    // Detail API 응답 대기 중인 ID + 큐잉 시각 (타임아웃 판정용)
    private Dictionary<string, float> detailPendingIds = new Dictionary<string, float>();
    private const float DETAIL_PENDING_TIMEOUT = 15f; // Detail API 대기 타임아웃 (초)
    private Vector2 lastAllocationPosition;
    private Vector2 lastCacheRefreshPosition;
    private bool allocationStarted = false;
    private Coroutine allocationCoroutine;
    // 목록을 못 받은 매니저 다시 받기 — 매니저별 마지막 요청 시각 · 연속 재요청 횟수
    private readonly Dictionary<IPlaceCacheProvider, float> lastCacheRequestTime = new Dictionary<IPlaceCacheProvider, float>();
    private readonly Dictionary<IPlaceCacheProvider, int> cacheRetryCount = new Dictionary<IPlaceCacheProvider, int>();

    /// <summary>
    /// IPlaceCacheProvider를 등록 (각 매니저가 Start에서 호출)
    /// 코루틴은 여기서 시작하지 않음 — FilterManager 자체 OnEnable에서 시작
    /// </summary>
    public void RegisterCacheProvider(IPlaceCacheProvider provider)
    {
        if (provider != null && !cacheProviders.Contains(provider))
        {
            cacheProviders.Add(provider);

            // 캐시 준비 완료 이벤트 구독 — 도착 즉시 재배분 (AllocationLoop의 2초 대기 + interval 회피)
            // false→true 1회만 발행되므로 중복 호출 걱정 없음
            provider.CacheBecameReady += OnProviderCacheReady;

            // 활성 상태이면 즉시 시작 시도 (비활성이면 OnEnable에서 나중에 시작)
            EnsureAllocationLoopStarted();
        }
    }

    /// <summary>
    /// 어느 provider든 캐시가 준비되면 즉시 재배분 트리거.
    /// AllocationLoop가 다음 tick을 기다리지 않게 해서 "리스트 빈 표시 / IndicatorOnly 미발생" 회피.
    /// </summary>
    private void OnProviderCacheReady()
    {
        // 시작화면 동안은 배분하지 않는다 — 걷히면 AllocationLoop 가 바로 이어서 한다 (예전엔 목록이 오자마자 여기로 새어 시작화면 뒤에서 만들었다)
        if (BootOverlay.Showing) return;
        Vector2 gps = GetCurrentGPS();
        if (gps.x != 0f || gps.y != 0f)
        {
            AllocateObjects(gps.x, gps.y);
            lastAllocationPosition = gps;
        }
    }

    private void OnEnable()
    {
        // 비활성→활성 전환 시 AllocationLoop 시작 (코루틴은 활성 오브젝트에서만 실행 가능)
        if (!allocationStarted && cacheProviders.Count > 0)
        {
            allocationStarted = true;
            allocationCoroutine = StartCoroutine(AllocationLoop());
            StartCoroutine(SpeedTrackingLoop());
            StartCoroutine(UnreadyCacheRetryLoop());
        }
    }

    /// <summary>
    /// AllocationLoop를 확실히 시작 — Start/DelayedProviderScan 등에서 호출
    /// </summary>
    private void EnsureAllocationLoopStarted()
    {
        if (!allocationStarted && gameObject.activeInHierarchy && cacheProviders.Count > 0)
        {
            allocationStarted = true;
            allocationCoroutine = StartCoroutine(AllocationLoop());
            StartCoroutine(SpeedTrackingLoop());
            StartCoroutine(UnreadyCacheRetryLoop());
        }
    }

    /// <summary>
    /// 배분 주기 코루틴 — allocationInterval마다 재배분
    /// </summary>
    private IEnumerator AllocationLoop()
    {
        // 최초 캐시 준비 대기 (최소 1개 프로바이더 준비)
        yield return new WaitForSeconds(2f);

        while (true)
        {
            // 시작화면이 떠 있는 동안엔 3D 생성·GLB 읽기를 미룬다 — 그 순간의 멈칫이 시작화면을 뚝뚝 끊기게 했다
            while (BootOverlay.Showing) yield return null;

            Vector2 gps = GetCurrentGPS();

            if (gps.x != 0f || gps.y != 0f)
            {
                // 속도 계산은 SpeedTrackingLoop(3초 주기)가 전담 — 여기서는 호출 안 함

                // cacheRefreshDistance(기본 1km) 이상 이동 시 캐시 갱신
                float movedFromCache = CalculateGPSDistance(lastCacheRefreshPosition.x, lastCacheRefreshPosition.y, gps.x, gps.y);
                if (lastCacheRefreshPosition == Vector2.zero || movedFromCache >= cacheRefreshDistance)
                {
                    RefreshAllCaches(gps.x, gps.y);
                    lastCacheRefreshPosition = gps;
                }

                AllocateObjects(gps.x, gps.y);
                lastAllocationPosition = gps;

                // 앵커 생성 실패한 오브젝트 선별 복구 — AR Limited 구간에서 실패한 항목 자동 재시도
                foreach (var provider in cacheProviders)
                {
                    if (provider == null) continue;
                    provider.RetryFailedAnchors();
                }
            }

            yield return new WaitForSeconds(allocationInterval);
        }
    }

    /// <summary>
    /// 속도 샘플링 전용 루프 — speedSampleInterval(기본 3초)마다 GPS 속도 갱신.
    /// AllocationLoop(10초)와 분리한 이유: 감속 새로고침 트리거가 제때 발동하려면
    /// 10초 간격으로는 너무 성겨서 25→5km/h 감속을 놓침.
    /// </summary>
    private IEnumerator SpeedTrackingLoop()
    {
        // 최초 GPS 준비 대기 (AllocationLoop와 동일)
        yield return new WaitForSeconds(2f);

        while (true)
        {
            Vector2 gps = GetCurrentGPS();
            if (gps.x != 0f || gps.y != 0f)
            {
                UpdateSpeed(gps);
            }
            yield return new WaitForSeconds(speedSampleInterval > 0.5f ? speedSampleInterval : 3f);
        }
    }

    /// <summary>
    /// PlaceListManager.distanceSlider 변경 시 호출 — IndicatorOnly 스폰 반경 동기화
    /// 사용자가 직접 조절하는 표시 거리(100m~10km)를 IndicatorOnly 배분에 반영
    /// </summary>
    public void SetIndicatorRadius(float meters)
    {
        indicatorObjectRadius = Mathf.Max(meters, fullObjectRadius);
        TriggerReallocation();
    }

    private void OnDestroy()
    {
        HiddenPlaces.Hidden -= OnPlaceHidden;
    }

    /// <summary>지워진 장소(올린 사람이 지움 · 2026-10-26) — 숨긴 장소와 같이 바로 치우고 빈자리를 채운다</summary>
    public void ForgetPlace(string uniqueId) => OnPlaceHidden(uniqueId);

    /// <summary>
    /// 인디케이터 X 로 숨긴 장소 — 바로 치우고(3D·박스·화살표), 빈자리는 다음 장소로 채운다
    /// </summary>
    private void OnPlaceHidden(string uniqueId)
    {
        string raw = ExtractRawId(uniqueId);
        foreach (var provider in cacheProviders)
        {
            if (provider.GetSpawnedFullIds().Contains(uniqueId)) provider.DespawnFullObject(raw);
            if (provider.GetSpawnedIndicatorIds().Contains(uniqueId)) provider.DespawnIndicatorOnly(raw);
        }
        currentFullAllocations.Remove(uniqueId);
        currentIndicatorAllocations.Remove(uniqueId);
        detailPendingIds.Remove(uniqueId);
        TriggerReallocation();
    }

    /// <summary>
    /// 필터 변경 시 즉시 재배분 트리거
    /// </summary>
    public void TriggerReallocation()
    {
        if (cacheProviders.Count == 0) return;
        if (BootOverlay.Showing) return;   // 시작화면이 걷히면 AllocationLoop 가 바로 이어서 한다
        Vector2 gps = GetCurrentGPS();
        if (gps.x != 0f || gps.y != 0f)
        {
            AllocateObjects(gps.x, gps.y);
        }
    }

    /// <summary>
    /// GPS 샘플 기반 평균 속도 계산 (SpeedTrackingLoop가 speedSampleInterval마다 호출)
    /// LoadingManager가 fallback 진입 시 차량 속도 임계값 판정에 사용 (CurrentSpeedKmh 프로퍼티)
    /// 감속 시 (차량/지하철 하차 등) 한 번 리프레쉬 트리거도 여기서 판정
    ///
    /// 트리거는 타임스탬프 방식 — 고속(slowRefreshRequiredPeakKmh 이상)이었던 마지막 시각을
    /// lastFastTime에 기록하고, 현재 저속 + 최근 recentFastWindow 내 고속 + 쿨다운으로 판정.
    /// (이전 peak 감쇠 모델은 10초 샘플링 + 2km/h/s 감쇠로 인해 한 틱 만에 peak가
    ///  소멸 → 트리거가 사실상 발동 불가능했던 버그. 감쇠 모델 폐기.)
    /// </summary>
    private void UpdateSpeed(Vector2 gps)
    {
        float now = Time.realtimeSinceStartup;

        // === GPS 노이즈 필터 ===
        // 직전 유효 위치와 gpsNoiseThresholdMeters 미만 차이는 노이즈로 판정
        // → lastValidGpsPosition 그대로 유지 + 0속도로 처리 (정지/도보 시 좌표 떨림 무시)
        if (lastValidGpsPosition == Vector2.zero)
        {
            lastValidGpsPosition = gps;
        }
        else
        {
            float diffMeters = CalculateGPSDistance(lastValidGpsPosition.x, lastValidGpsPosition.y, gps.x, gps.y);
            if (diffMeters < gpsNoiseThresholdMeters)
            {
                // 노이즈 — 샘플 큐에는 마지막 유효 위치를 추가 (실제 이동 0)
                gps = lastValidGpsPosition;
            }
            else
            {
                lastValidGpsPosition = gps;
            }
        }

        gpsSamples.Enqueue((now, gps.x, gps.y));
        while (gpsSamples.Count > 0 && now - gpsSamples.Peek().time > speedAverageWindow)
            gpsSamples.Dequeue();

        float speedKmh = -1f;
        if (gpsSamples.Count >= 2)
        {
            var first = gpsSamples.Peek();
            float elapsed = now - first.time;
            if (elapsed >= 1f)
            {
                float meters = CalculateGPSDistance(first.lat, first.lon, gps.x, gps.y);
                speedKmh = (meters / elapsed) * 3.6f;
            }
        }
        cachedSpeedKmh = speedKmh;

        if (speedKmh < 0f) return; // 샘플 부족 — 감속 판정 불가

        // === 감속 리프레쉬 판정 (타임스탬프 방식) ===
        // 고속이었던 마지막 시각 기록 → 현재 저속 + 최근 고속 이력 + 쿨다운 경과 시 트리거
        if (speedKmh >= slowRefreshRequiredPeakKmh)
            lastFastTime = now;

        bool cooldownPassed = (now - lastSlowRefreshTime) >= slowRefreshCooldown;
        bool wasRecentlyFast = (now - lastFastTime) <= recentFastWindow;
        bool nowSlowEnough = speedKmh < slowRefreshThresholdKmh;

        if (cooldownPassed && wasRecentlyFast && nowSlowEnough)
        {
            TriggerSlowdownRefresh();
            lastSlowRefreshTime = now;
            lastFastTime = -999f; // 다음 감속 사이클 준비 (즉시 재트리거 방지)
        }
    }

    /// <summary>
    /// 감속 시 LoadingManager의 SlowdownRefresh 코루틴 호출
    /// — fallback ON (화살표) + ARSession.Reset (drift 제거) + VPS 안정 대기 + anchor 재생성 + fallback OFF
    /// — LoadingManager가 BG 복구 중이거나 SlowdownRefresh 진행 중이면 중복 방지 스킵
    /// </summary>
    private void TriggerSlowdownRefresh()
    {
        LoadingManager loadingMgr = UnityEngine.Object.FindFirstObjectByType<LoadingManager>();
        if (loadingMgr == null) return;

        if (loadingMgr.IsBackgroundRecovering) return;
        if (loadingMgr.IsSlowdownRefreshing) return;
        // 백그라운드 복귀 직후 30초 이내면 스킵 — 복귀 중 GPS 노이즈가 가짜 감속을 유발하는 문제 방지
        if (loadingMgr.TimeSinceLastBackgroundRecovery < 30f) return;

        loadingMgr.StartSlowdownRefresh();
    }

    /// <summary>
    /// 백그라운드 복귀 시 LoadingManager에서 호출 — GPS 샘플 큐 + peak 속도 리셋
    /// 백그라운드 진입 중 끊긴 GPS가 복귀 시 가짜 감속을 유발하는 문제 방지
    /// </summary>
    public void ResetSpeedTracking()
    {
        gpsSamples.Clear();
        cachedSpeedKmh = -1f;
        lastValidGpsPosition = Vector2.zero;
        lastFastTime = -999f; // 묵은 "고속" 이력 제거 — 복귀 직후 가짜 감속 트리거 방지
        // 쿨다운도 리셋해서 복귀 직후 정당한 감속이 와도 30초 cooldown 위에 추가로 막진 않음
        // (TriggerSlowdownRefresh의 TimeSinceLastBackgroundRecovery 가드가 우선)
    }

    /// <summary>
    /// 핵심 배분 로직
    /// 1) 모든 매니저 캐시에서 데이터 수집
    /// 2) Full 후보: 필터 통과 + fullObjectRadius 이내 + 거리순 → 최대 maxFullObjects
    /// 3) IndicatorOnly 후보: Full 과 같은 필터 + Full 아닌 것 + 거리순 → 최대 maxIndicatorObjects
    /// 4) 이전 배분과 비교하여 스폰/디스폰 — 디스폰한 오브젝트는 화살표 모드여도 화살표를 남기지 않는다
    /// </summary>
    private void AllocateObjects(float lat, float lon)
    {
        bool prevDrop = OffScreenIndicator.DropDisabledArrows;
        OffScreenIndicator.DropDisabledArrows = true;
        try { AllocateObjectsCore(lat, lon); }
        finally { OffScreenIndicator.DropDisabledArrows = prevDrop; }
    }

    private void AllocateObjectsCore(float lat, float lon)
    {
        // 1) 전체 캐시 수집 + 거리 계산
        List<(CachedPlaceData data, IPlaceCacheProvider provider, float distance)> allPlaces
            = new List<(CachedPlaceData, IPlaceCacheProvider, float)>();

        foreach (var provider in cacheProviders)
        {
            if (!provider.IsCacheReady) continue;

            foreach (var place in provider.GetCachedPlaces())
            {
                if (HiddenPlaces.IsHidden(place.uniqueId)) continue;   // 이 기기에서 X 로 숨긴 장소 — 예산도 다음 장소에게
                float dist = CalculateGPSDistance(lat, lon, place.latitude, place.longitude);
                // 히스테리시스: 이미 표시 중인 오브젝트는 거리 우대 → 예산 경계 진동 방지
                if (allocationHysteresisMeters > 0f &&
                    (currentFullAllocations.Contains(place.uniqueId) ||
                     currentIndicatorAllocations.Contains(place.uniqueId)))
                {
                    dist = Mathf.Max(0f, dist - allocationHysteresisMeters);
                }
                allPlaces.Add((place, provider, dist));
            }
        }

        // 캐시가 모두 준비 안 된 상태라면 조용히 리턴 (이른 호출 방어)
        if (allPlaces.Count == 0) return;

        // 거리순 정렬
        allPlaces.Sort((a, b) => a.distance.CompareTo(b.distance));

        Dictionary<string, bool> filters = GetActiveFilters();

        // 통합 예산 방식: 가까운 순으로 maxTotalObjects(16)개를 채움
        // - fullObjectRadius(500m) 이내 → Full 우선 (단, maxFullObjects 한도)
        // - 그 외 → IndicatorOnly (단, maxIndicatorObjects 한도)
        // 가까운 곳에 풀이 다 차면 인디케이터는 0개, 가까운 곳이 부족하면 인디케이터로 채움
        HashSet<string> newFullSet = new HashSet<string>();
        Dictionary<string, IPlaceCacheProvider> fullProviderMap = new Dictionary<string, IPlaceCacheProvider>();
        HashSet<string> newIndicatorSet = new HashSet<string>();
        Dictionary<string, IPlaceCacheProvider> indicatorProviderMap = new Dictionary<string, IPlaceCacheProvider>();

        // 공공데이터 Full은 앱 내장 이미지(서버 로딩 0)라 가볍다 → 메인 예산과 별도(가산) 예산으로
        // 근처 공공시설을 박스 대신 실제 오브젝트로 보장 표시. 메인 예산(비공공 Full+Indicator)은
        // 기존대로 maxTotalObjects로 묶음. early-break 대신 끝까지 순회(반경 내 후보만 평가, 저비용).
        int publicFullCount = 0;
        int toiletFullCount = 0;
        // 화장실은 가까운 maxToiletFullObjects 곳까지만 (3D·화살표 합쳐). 넘는 화장실이 화살표·박스로 메인 예산을 차지해
        // 화장실 많은 도심에서 사용자 업로드 장소가 밀려났다 → 넘는 화장실은 건너뛰고 다음 장소가 그 자리를 채운다.
        // 건너뛴 화장실은 배분되지 않아 히스테리시스(20m 우대)를 받지 못하므로 3번째 경계에서 깜빡이지 않는다.
        // '화장실' 분류 칩을 고른 동안은 화장실을 찾는 중이라 넘는 화장실도 예전처럼 화살표로 둔다
        bool toiletFocus = GetActiveCategoryFilter() == "toilet";
        int toiletShown = 0;
        // 관광공사 숙박도 같은 식 — '전체'에선 가까운 maxStayObjects 곳까지만, '숙소'를 고르면 한도 없음 (11-19 L3 — 국문 관광정보 숙박을 받는다)
        bool stayFocus = GetActiveCategoryFilter() == "stay";
        int stayShown = 0;
        // 근처 가게도 같은 식 — 분류를 고르면(그 분류 가게만 남는다) · 「공공데이터」 칩만 켜 두면 한도 없음
        bool storeFocus = GetActiveCategoryFilter() != "" || (filterStores && !filterPublicData && !filterSubway && !filterTrain && !filterTerminal);
        int storeShown = 0;
        int skyCount = 0;
        foreach (var item in allPlaces)
        {
            // 0) 하늘 랜드마크 — 우팡M 「하늘에 띄우기」로만 켠다 (11-30). 거리 밀어 주기 · 메인 예산과 따로 skyObjectRadius 안이면 3D.
            //    분류 칩 · 애견동반 같은 필터는 그대로 따른다. 하늘 반경 밖이거나 한도를 넘으면 아래 보통 규칙으로
            if (item.data.sky && item.distance <= skyObjectRadius && skyCount < maxSkyObjects && IsPassingFilter(item.data, filters))
            {
                if (newFullSet.Add(item.data.uniqueId))
                {
                    fullProviderMap[item.data.uniqueId] = item.provider;
                    skyCount++;
                }
                continue;
            }

            // 표시 반경 밖은 제외 (PlaceListManager.distanceSlider 동기화)
            if (item.distance > indicatorObjectRadius) continue;

            // 춤 모델(category="anim")도 특수 케이스 없이 일반 흐름 — 11-19 L6 부터 처음부터 3D(GLB)로 뜬다
            // (DataManager.Adopt · 예전엔 큐브로 떴다가 두 번 누르면 받기 창)

            // 공공 예산은 앱 내장 그림을 쓰는 우팡 DB 의 기관 자료만 (관광공사 자료는 서버 사진이라 메인 예산)
            bool isPublic = item.data.filterKey == "publicData" && item.data.sourceManager == "DataManager";
            bool withinFull = item.distance <= fullObjectRadius;
            int nonPublicFull = newFullSet.Count - publicFullCount;
            bool mainBudgetFull = (nonPublicFull + newIndicatorSet.Count) >= maxTotalObjects;

            bool isToilet = item.data.category == "toilet";
            if (isToilet && !toiletFocus && toiletShown >= maxToiletFullObjects) continue;
            // 해외 장소(WorldManager · 12-19)도 한국과 같은 한도 — 숙소는 관광공사 숙박 한도, 음식점 · 카페 · 샵은 근처 가게 한도
            bool isWorld = item.data.sourceManager == WorldManager.SourceName;
            bool isTourStay = (item.data.sourceManager == "TourAPI" || isWorld) && item.data.category == "stay";
            if (isTourStay && !stayFocus && stayShown >= maxStayObjects) continue;
            bool isStore = item.data.sourceManager == "Store" || (isWorld && WorldManager.IsShopCategory(item.data.category));
            if (isStore && !storeFocus && storeShown >= maxStoreObjects) continue;

            // 1) 공공데이터 Full — 별도 예산(가산), 메인 total 한도와 무관
            //    화장실 Full 은 maxToiletFullObjects 까지만
            if (isPublic && withinFull
                && publicFullCount < maxPublicFullObjects
                && (!isToilet || toiletFullCount < maxToiletFullObjects)
                && IsPassingFilter(item.data, filters))
            {
                if (newFullSet.Add(item.data.uniqueId))
                {
                    fullProviderMap[item.data.uniqueId] = item.provider;
                    publicFullCount++;
                    if (isToilet) { toiletFullCount++; toiletShown++; }
                }
                continue;
            }

            // 2) 비공공 Full — 메인 예산
            if (!isPublic && withinFull && !mainBudgetFull
                && nonPublicFull < maxFullObjects
                && IsPassingFilter(item.data, filters))
            {
                if (newFullSet.Add(item.data.uniqueId)) { if (isTourStay) stayShown++; if (isStore) storeShown++; }
                fullProviderMap[item.data.uniqueId] = item.provider;
                continue;
            }

            // 3) IndicatorOnly — Full 못 받은 것 (공공/비공공 공통). 필터는 Full 과 같다 — 목록에 없는 곳은 화살표·박스로도 띄우지 않는다
            if (!mainBudgetFull
                && newIndicatorSet.Count < maxIndicatorObjects
                && IsPassingFilter(item.data, filters))
            {
                if (newIndicatorSet.Add(item.data.uniqueId)) { if (isToilet) toiletShown++; if (isTourStay) stayShown++; if (isStore) storeShown++; }
                indicatorProviderMap[item.data.uniqueId] = item.provider;
            }
        }

        // 4) Diff: 디스폰 → 스폰 순서로 처리
        // 매니저의 GetSpawned*Ids() 는 부를 때마다 HashSet 과 "dm_"+id 문자열을 새로 만든다 → id 마다 부르면
        // 10초마다 수백 개 할당(저사양폰 GC 끊김). 한 사이클 안에서는 재사용하고, 스폰/디스폰한 매니저만 버린다.
        var fullIdsMemo = new Dictionary<IPlaceCacheProvider, HashSet<string>>();
        var indIdsMemo = new Dictionary<IPlaceCacheProvider, HashSet<string>>();
        HashSet<string> FullIds(IPlaceCacheProvider p)
        {
            if (!fullIdsMemo.TryGetValue(p, out var set)) { set = p.GetSpawnedFullIds(); fullIdsMemo[p] = set; }
            return set;
        }
        HashSet<string> IndIds(IPlaceCacheProvider p)
        {
            if (!indIdsMemo.TryGetValue(p, out var set)) { set = p.GetSpawnedIndicatorIds(); indIdsMemo[p] = set; }
            return set;
        }
        void Touched(IPlaceCacheProvider p) { fullIdsMemo.Remove(p); indIdsMemo.Remove(p); }

        // Full 디스폰 (이전에 있었지만 새 배분에 없는 것)
        foreach (string id in currentFullAllocations)
        {
            if (!newFullSet.Contains(id))
            {
                detailPendingIds.Remove(id);
                foreach (var provider in cacheProviders)
                {
                    if (FullIds(provider).Contains(id))
                    {
                        provider.DespawnFullObject(ExtractRawId(id));
                        Touched(provider);
                        break;
                    }
                    // Detail 대기 중 임시 IndicatorOnly도 함께 디스폰
                    if (IndIds(provider).Contains(id))
                    {
                        provider.DespawnIndicatorOnly(ExtractRawId(id));
                        Touched(provider);
                        break;
                    }
                }
            }
        }

        // IndicatorOnly 디스폰 — 3D 로 올라가는 곳의 화살표는 3D 가 뜰 때 치운다 (SpawnDrip · 상세 응답).
        // 만들 차례를 기다리는 동안 그 자리가 비지 않게. 차례 전에 배분에서 빠지면 다음 배분의 Full 디스폰이 이 화살표를 거둔다
        foreach (string id in currentIndicatorAllocations)
        {
            if (!newIndicatorSet.Contains(id) && !newFullSet.Contains(id))
            {
                foreach (var provider in cacheProviders)
                {
                    if (IndIds(provider).Contains(id))
                    {
                        provider.DespawnIndicatorOnly(ExtractRawId(id));
                        Touched(provider);
                        break;
                    }
                }
            }
        }

        // Full 스폰 (새로 추가된 것)
        // Detail API 대기 중인 Full은 임시로 IndicatorOnly 표시
        float nowTime = Time.realtimeSinceStartup;

        // pending 정리:
        //   1) Full 스폰 성공 (Detail API 응답 도착 → Full 오브젝트 생성됨)
        //   2) 타임아웃 경과 (API 응답 실패/지연 — 다시 시도 가능하게 해제)
        List<string> pendingToRemove = new List<string>();
        foreach (var kv in detailPendingIds)
        {
            bool fullSpawned = fullProviderMap.TryGetValue(kv.Key, out var pp) && FullIds(pp).Contains(kv.Key);
            bool timedOut = (nowTime - kv.Value) >= DETAIL_PENDING_TIMEOUT;
            if (fullSpawned || timedOut)
                pendingToRemove.Add(kv.Key);
        }
        foreach (string rid in pendingToRemove) detailPendingIds.Remove(rid);

        // 5) 만들기 — 가까운 것부터 한 프레임에 하나씩 (SpawnDrip · 11-13 제안 · 11-14 대표님 「제안한대로 작업해줘」).
        //    무엇을 둘지(배분) · 치우기 · 임시 화살표 정리 · 상세 요청은 지금 하고, 만들기만 차례로 미룬다.
        //    예전엔 여기서 3D 수십 개(공공 20 + 우팡 16)와 화살표를 한 프레임에 만들어 화면이 멈칫했다.
        //    배분(currentFull/IndicatorAllocations)은 지금 바꾼다 — 상세 응답(WantsFull) · 다음 배분이 새 배분을 보게.
        //    아직 차례가 안 온 곳은 다음 배분에서 '떠 있어야 하는데 없는 곳'으로 다시 계획된다 (예전 복구 갈래와 같다)
        dripOps.Clear();
        dripNext = 0;
        foreach (var item in allPlaces)   // 거리순 (히스테리시스 포함)
        {
            string id = item.data.uniqueId;
            if (newFullSet.Contains(id))
            {
                if (!fullProviderMap.TryGetValue(id, out var provider)) continue;
                if (FullIds(provider).Contains(id))
                {
                    // 이미 떠 있다 — 상세를 기다리며 띄운 임시 화살표 · 화살표에서 올라온 곳의 화살표만 치운다
                    if (IndIds(provider).Contains(id))
                    {
                        provider.DespawnIndicatorOnly(ExtractRawId(id));
                        Touched(provider);
                    }
                    detailPendingIds.Remove(id);
                    continue;
                }
                // 상세를 기다리는 중 — 응답이 오면 DataManager 가 3D 로 띄운다 (타임아웃이 지나면 다시 시도)
                if (currentFullAllocations.Contains(id) && detailPendingIds.ContainsKey(id)) continue;
                // 상세가 없으면 이번 배분의 것을 한 번에 미리 묻는다 — 만들 차례를 기다리지 않고
                if (provider is DataManager dm) dm.PrefetchDetail(ExtractRawId(id));
                dripOps.Add(new DripOp { id = id, provider = provider, full = true });
            }
            else if (newIndicatorSet.Contains(id))
            {
                // 새로 받은 화살표 · 배분엔 있는데 실제로는 없는 고아 (백그라운드 복귀로 풀에 돌아간 것) — 차례로 띄운다
                if (!indicatorProviderMap.TryGetValue(id, out var provider)) continue;
                if (IndIds(provider).Contains(id)) continue;
                dripOps.Add(new DripOp { id = id, provider = provider, full = false });
            }
        }

        currentFullAllocations = newFullSet;
        currentIndicatorAllocations = newIndicatorSet;
        if (dripOps.Count > 0 && dripCoroutine == null && isActiveAndEnabled) dripCoroutine = StartCoroutine(SpawnDrip());
    }

    // ── 한 프레임에 하나씩 만들기 (SpawnPace — DataManager 상세 응답 · 교통/관광 직접 생성과 같은 문) ──
    private struct DripOp { public string id; public IPlaceCacheProvider provider; public bool full; }
    private readonly List<DripOp> dripOps = new List<DripOp>();
    private int dripNext;
    private Coroutine dripCoroutine;

    /// <summary>배분한 것을 아직 차례로 만드는 중인지</summary>
    public bool Dripping => dripCoroutine != null;

    private IEnumerator SpawnDrip()
    {
        while (dripNext < dripOps.Count)
        {
            if (!SpawnPace.Ready) { yield return null; continue; }
            DripOp op = dripOps[dripNext++];
            if (RunDripOp(op)) SpawnPace.Took();
        }
        dripOps.Clear();
        dripNext = 0;
        dripCoroutine = null;
    }

    /// <summary>차례가 온 것 하나 — 그새 배분에서 빠졌으면 건너뛴다. 만들었으면 true (예전 AllocateObjectsCore 의 스폰과 같은 규칙)</summary>
    private bool RunDripOp(DripOp op)
    {
        if (op.provider == null || (op.provider is UnityEngine.Object uo && uo == null)) return false;
        string raw = ExtractRawId(op.id);
        bool prevDrop = OffScreenIndicator.DropDisabledArrows;
        OffScreenIndicator.DropDisabledArrows = true;   // 치우는 화살표는 화살표 모드여도 남기지 않는다 (AllocateObjects 와 같다)
        try
        {
            if (!op.full)
                return currentIndicatorAllocations.Contains(op.id) && op.provider.SpawnIndicatorOnly(raw);

            if (!currentFullAllocations.Contains(op.id)) return false;
            if (op.provider.SpawnFullObject(raw))
            {
                op.provider.DespawnIndicatorOnly(raw);   // 화살표에서 올라온 곳 · 상세를 기다리며 띄운 임시 화살표
                detailPendingIds.Remove(op.id);
            }
            else
            {
                // 상세 대기 중 → 임시 화살표 (응답이 오면 DataManager 가 3D 로 바꾼다 · 타임아웃 뒤 다시 시도)
                detailPendingIds[op.id] = Time.realtimeSinceStartup;
                op.provider.SpawnIndicatorOnly(raw);
            }
            return true;
        }
        finally { OffScreenIndicator.DropDisabledArrows = prevDrop; }
    }

    private void OnDisable()
    {
        // 꺼지면 코루틴이 멈춘다 — 다시 켜졌을 때 다음 배분이 새로 시작하게
        dripCoroutine = null;
        dripOps.Clear();
        dripNext = 0;
    }

    /// <summary>
    /// CachedPlaceData가 현재 필터를 통과하는지 — Full 과 IndicatorOnly(화살표·박스) 모두 이 검사 하나로, 목록(PlaceListManager.UpdateUI)과 같은 규칙.
    /// 11-13 대표님 「애견동반을 체크해서 활성화된 경우 애견동반 되지 않는 곳은 결국 목록에서 보이지 않으니까 AR화면에서도 보이지 않도록」 —
    /// 예전 IndicatorOnly 는 애견동반을 보지 않아, 켜 두면 동반 안 되는 곳이 화살표·박스로만 떴다 (오브젝트 없이 인디케이터만).
    /// 애견동반으로 무엇을 남기는지는 PetAllowed 하나 (목록 · DataManager 도 같은 것)
    /// </summary>
    private bool IsPassingFilter(CachedPlaceData place, Dictionary<string, bool> filters)
    {
        if (filters == null) return true;

        if (!PassesSourceOrCategory(place, filters)) return false;

        if (!Passes3D(place, filters)) return false;

        bool petFriendlyOnly = filters.ContainsKey("petFriendlyOnly") && filters["petFriendlyOnly"];
        if (petFriendlyOnly && !PetAllowed(place.filterKey, place.filterKey == "publicData", place.category, place.petFriendly)) return false;

        return true;
    }

    /// <summary>
    /// 애견동반을 켰을 때 남는 곳인지 — 목록(PlaceListManager) · AR 배분(IsPassingFilter) · DataManager 가 같은 규칙을 쓴다.
    /// 11-13 대표님 「'애견동반' 을 켰을 때는 실제로 모두 애견동반이 가능한 공간만 보이도록 … 공원 같은 곳은 괜찮을테니까 남겨두는데
    /// 기본적으로 공공데이터의 경우 정부기관이니까 … (공항 정도?) 확인해보고 숨겨지도록」
    /// ① 지하철·기차·터미널은 공항까지 모두 숨긴다 (11-15 대표님 「그냥 공항도 애견동반하면 안보이도록 해도돼」 — 11-14 엔 터미널 칩의 'OO공항'을 남겼다)
    /// ② 기관이 올린 공공시설(시청·경찰서·학교·도서관·병원·우체국·복지관·박물관·체육관·공중화장실)은 DB 표시와 상관없이 숨긴다 —
    ///    넣을 때 규칙도 '공공기관은 false' 지만 표시 하나가 잘못 들어가도 새지 않게. 사람이 '스포츠'·'화장실'로 올린 곳은 표시대로 (애견 운동장 등)
    /// ③ 나머지(공원 · 명소 · 관광공사 반려동물 여행지 · 사람이 올린 곳)는 애견동반 표시대로 — 반려견 금지 공원은 표시가 꺼져 있다
    /// </summary>
    public static bool PetAllowed(string filterKey, bool publicSource, string category, bool petFriendly)
    {
        if (IsTransitKey(filterKey)) return false;
        if (publicSource && PetBarredPublicCategories.Contains(category ?? "")) return false;
        return petFriendly;
    }

    public static bool IsTransitKey(string filterKey) => filterKey == "subway" || filterKey == "train" || filterKey == "terminal";

    /// <summary>터미널 칩의 공항인지 — 이름에 '공항' · airport (목록의 비행기 그림)</summary>
    public static bool IsAirportName(string name) =>
        !string.IsNullOrEmpty(name) && (name.Contains("공항") || name.IndexOf("airport", System.StringComparison.OrdinalIgnoreCase) >= 0);

    private static readonly HashSet<string> PetBarredPublicCategories = new HashSet<string>
    {
        "gov", "edu", "utility", "medical", "welfare", "culture", "sport", "toilet"
    };

    /// <summary>지금 배분이 이 장소를 3D(Full)로 두는지 — 상세 응답이 늦게 와서 그새 빠진 장소를 띄우지 않게 (DataManager)</summary>
    public bool WantsFull(string uniqueId) => currentFullAllocations.Contains(uniqueId);

    /// <summary>배분이 쓰는 지금 위치 (위도, 경도) — DataManager 가 상세 응답을 가까운 것부터 띄울 때</summary>
    public Vector2 Here => GetCurrentGPS();

    /// <summary>
    /// 3D 오브젝트 — 올린 3D 모델(분류 anim · 11-19 L6 부터 처음부터 GLB) 또는 model_type custom.
    /// 11-05 대표님 「3D 체크를 해제하더라도 '시바견'이 계속 보이는데」 — 서버의 장소는 전부 model_type cube 라
    /// custom 만 보던 3D 끄기가 아무것도 숨기지 못했고, 큰 예산에서 빠진 것은 화살표로 다시 떴다
    /// </summary>
    public static bool Is3D(string category, string modelType) => modelType == "custom" || category == "anim";

    private static bool Passes3D(CachedPlaceData place, Dictionary<string, bool> filters)
    {
        bool show = !filters.ContainsKey("object3D") || filters["object3D"];
        return show || !Is3D(place.category, place.modelType);
    }

    /// <summary>
    /// 분류(카테고리)를 고른 동안은 그 분류만 — 출처 칩(공공데이터·지하철·터미널/기차)은 보지 않는다.
    /// 분류가 '전체'면 출처 칩만 본다. 공공데이터인지는 filterKey (등록자 기준 — 카테고리 아님).
    /// 기관 · 관광공사 자료가 어느 칩인지는 ChipKey — 관공서 · 학교 · 우체국/농협만 「공공기관」, 그 밖은 「공공데이터」 (11-27 대표님).
    /// 예전엔 분류를 골라도 공공 칩(그때는 늘 꺼짐)에 걸려 공공 장소가 화살표로만 떴다.
    /// 그래서 칩을 꺼 둔 채면 분류 쪽이 '전체'보다 많을 수 있다 — 그게 맞다 (11-22 대표님 「원래대로 '전체'보다 많을 수 있도록 … '공공데이터' 를 키지 않아도 해당 분류를 눌렀을 때 관련한 내용이 모두 발생하도록」 · 11-21 S7 에 칩대로 바꿨다가 되돌림)
    /// </summary>
    private bool PassesSourceOrCategory(CachedPlaceData place, Dictionary<string, bool> filters)
    {
        bool categoryFilterActive = filters.ContainsKey("categoryFilter") && filters["categoryFilter"];
        if (categoryFilterActive)
        {
            string activeCat = GetActiveCategoryFilter();
            return string.IsNullOrEmpty(activeCat) || place.category == activeCat;
        }
        string fk = ChipKey(place.filterKey, place.category);
        return string.IsNullOrEmpty(fk) || !filters.ContainsKey(fk) || filters[fk];
    }

    /// <summary>
    /// 모든 프로바이더 캐시 갱신
    /// - 최초 호출(hasInitiatedCacheOnce=false): isCacheReady=false인 provider만 호출 (중복 페치 방지)
    /// - 이후 호출(cacheRefreshDistance 이동): 모든 provider 호출
    /// </summary>
    private bool hasInitiatedCacheOnce = false;
    private void RefreshAllCaches(float lat, float lon)
    {
        detailPendingIds.Clear();
        float now = Time.realtimeSinceStartup;
        foreach (var provider in cacheProviders)
        {
            // 최초 호출 시 이미 준비된 provider는 건너뜀 (자체 Start 로드와 중복 방지)
            if (!hasInitiatedCacheOnce && provider.IsCacheReady) continue;
            lastCacheRequestTime[provider] = now;
            cacheRetryCount[provider] = 0;
            provider.RefreshCache(lat, lon);
        }
        hasInitiatedCacheOnce = true;
    }

    // ============================================================
    // 목록을 못 받은 매니저 다시 받기 — 처음 켤 때 인터넷이 끊겨 있었으면 1km 이동이나 백그라운드 복귀 전까지
    // 다시 받지 않아, 끊김 안내의 '다시 이어지면 저절로 불러와요' 가 지켜지지 않았다.
    // 1km 이동 뒤 다시 받기가 실패한 매니저(IPlaceCacheLoadTime — 보낸 뒤로 받은 적 없음)도 같은 간격으로 다시 받는다
    // (예전엔 다음 1km 를 갈 때까지 옛 자리 목록 그대로). 잘 받고 있는 매니저는 건드리지 않는다.
    // ============================================================

    private static bool IsOnline()
        => Application.internetReachability != NetworkReachability.NotReachable && !ServerHealth.Down;

    private IEnumerator UnreadyCacheRetryLoop()
    {
        var wait = new WaitForSeconds(1f);
        bool wasOnline = IsOnline();
        while (true)
        {
            yield return wait;
            bool online = IsOnline();
            bool cameBack = online && !wasOnline;   // 인터넷이 다시 이어졌거나 우팡 서버가 다시 응답 — 바로 받는다
            wasOnline = online;
            if (!hasInitiatedCacheOnce) continue;   // 첫 요청은 AllocationLoop(RefreshAllCaches) 몫
            RetryUnreadyCaches(cameBack);
        }
    }

    private void RetryUnreadyCaches(bool immediate)
    {
        // 기기가 오프라인이면 보내지 않는다 (서버만 안 될 때는 간격을 두고 계속 시도 — 그 응답이 서버 복구 신호)
        if (Application.internetReachability == NetworkReachability.NotReachable) return;
        Vector2 gps = GetCurrentGPS();
        if (gps.x == 0f && gps.y == 0f) return;

        float now = Time.realtimeSinceStartup;
        foreach (var provider in cacheProviders)
        {
            if (provider == null || (provider.IsCacheReady && !RefreshFailed(provider))) continue;
            cacheRetryCount.TryGetValue(provider, out int tries);
            // 다시 이어졌을 때 바로 보내되, 방금 보낸 다시 받기(1km 이동)가 아직 오는 중이면 겹쳐 보내지 않는다
            if (immediate && provider.IsCacheReady && lastCacheRequestTime.TryGetValue(provider, out float sent) && now - sent < 10f) continue;
            if (immediate) tries = 0;
            else if (lastCacheRequestTime.TryGetValue(provider, out float last))
            {
                float interval = unreadyCacheRetryInterval * Mathf.Pow(2f, Mathf.Min(tries, 10));
                if (unreadyCacheRetryMaxInterval > unreadyCacheRetryInterval)
                    interval = Mathf.Min(interval, unreadyCacheRetryMaxInterval);
                else
                    interval = unreadyCacheRetryInterval;
                if (now - last < interval) continue;
                tries++;
            }
            lastCacheRequestTime[provider] = now;
            cacheRetryCount[provider] = tries;
            provider.RefreshCache(gps.x, gps.y);
        }
    }

    // 다시 받기를 보낸 뒤로 한 번도 받지 못했다 — 받는 중일 수도 있어 위 간격(처음 20초)이 지난 뒤에만 다시 보낸다
    private bool RefreshFailed(IPlaceCacheProvider provider)
        => provider is IPlaceCacheLoadTime lt && lastCacheRequestTime.TryGetValue(provider, out float asked) && lt.LastLoadedAt < asked;

    /// <summary>
    /// uniqueId에서 rawId 추출 ("dm_123" → "123", "subway_강남역" → "강남역")
    /// </summary>
    private string ExtractRawId(string uniqueId)
    {
        int underscoreIndex = uniqueId.IndexOf('_');
        if (underscoreIndex >= 0 && underscoreIndex < uniqueId.Length - 1)
            return uniqueId.Substring(underscoreIndex + 1);
        return uniqueId;
    }

    private Vector2 GetCurrentGPS()
    {
#if UNITY_EDITOR
        if (VirtualLocation.Instance != null)
            return new Vector2(VirtualLocation.Instance.Latitude, VirtualLocation.Instance.Longitude);
        return Vector2.zero;
#else
        if (Input.location.status == LocationServiceStatus.Running)
            return new Vector2(Input.location.lastData.latitude, Input.location.lastData.longitude);
        // fallback: DataManager의 마지막 위치
        if (dataManager != null)
            return dataManager.GetLastFetchPosition();
        return Vector2.zero;
#endif
    }

    /// <summary>
    /// GPS 거리 계산 (Haversine)
    /// </summary>
    private float CalculateGPSDistance(double lat1, double lon1, double lat2, double lon2) => (float)GeoHere.Meters(lat1, lon1, lat2, lon2);
}

public class LongPressHandler : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public float longPressDuration = 0.8f;
    public System.Action onLongPress;

    private bool isPressed = false;
    private float pressedTime = 0f;
    private bool longPressTriggered = false;
    private Toggle cachedToggle;

    void Awake()
    {
        cachedToggle = GetComponent<Toggle>();
    }

    void Update()
    {
        if (isPressed && !longPressTriggered)
        {
            pressedTime += Time.deltaTime;
            if (pressedTime >= longPressDuration)
            {
                longPressTriggered = true;
                onLongPress?.Invoke();
            }
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        isPressed = true;
        pressedTime = 0f;
        longPressTriggered = false;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        isPressed = false;
        pressedTime = 0f;
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (longPressTriggered)
        {
            if (cachedToggle != null) cachedToggle.isOn = !cachedToggle.isOn;
            longPressTriggered = false;
            eventData.Use();
        }
        else
        {
            longPressTriggered = false;
        }
    }
}
