using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using System.Collections.Generic;
using System;

/// <summary>
/// 프로필 관리 시스템
/// - 프로필 조회/표시
/// - 팔로우/언팔로우
/// - 팔로워/팔로잉 목록
/// </summary>
public class ProfileManager : MonoBehaviour
{
    public static ProfileManager Instance { get; private set; }

    [Header("Mini Profile (화면 상단)")]
    [Tooltip("화면 상단에 표시되는 미니 프로필")]
    public GameObject miniProfilePanel;
    public Image miniAvatarImage;
    [Tooltip("3D 모델로 보이게 한 사람 — 하단 탭 프로필 칸의 모델 모습 (정지 사진 · 12-03 · Redesign0926Apply 도크가 연결)")]
    public R0926AvatarStill miniAvatarModel;
    public Text miniUsernameText;
    public Button miniProfileButton;  // 클릭 시 전체 프로필 열기

    [Header("Full Profile Panel")]
    [Tooltip("전체 프로필 패널")]
    public GameObject fullProfilePanel;
    public Image avatarImage;
    [Tooltip("3D 모델로 보이게 한 사람 — 사진 위에 띄우는 칸 (Redesign0926ApplyProfileEdit 이 연결)")]
    public R0926ProfileModelView avatarModel;
    public Text usernameText;
    public Text bioText;
    public Text followersCountText;
    public Text followingCountText;
    public Button followersButton;
    public Button followingButton;
    public Button followButton;
    public Button followedButton;  // 팔로우 중 상태 버튼 (다른 배경)
    public Text followButtonText;  // 팔로우 버튼 텍스트
    public Text followedButtonText; // 팔로우 중 버튼 텍스트
    public Button editProfileButton;  // 내 프로필: 웹으로 이동, 다른 사람: DM 보내기
    public Text editProfileButtonText;  // 버튼 텍스트 (동적 변경용)
    public Button messageButton;  // 팔로우 중인 사람: '팔로우 중' 옆 '메세지 보내기'
    public Button closeButton;
    public R0926ProfileShare shareLink;   // 내 프로필: X 자리에 「링크공유」 (11-30 대표님 — X 는 안 보이게만, 닫기 길은 그대로)
    [Tooltip("아이디 오른쪽 노란 인장 — 반려동물 인증한 사람 · 누르면 그 사람의 반려동물 카드 (12-03 · Redesign0926ApplyPetGate 가 연결)")]
    public R0926PetMark petNameMark;
    [Tooltip("내 프로필 · 인증 전 — 아이디 옆 「반려동물 인증」 (아이디 칸을 반으로 · 12-01)")]
    public GameObject petBadge;

    [Header("목록 시트 (도크 '목록' 칸) — 프로필보다 위 층이라 프로필을 띄우면 닫았다가 프로필을 닫으면 다시 연다")]
    public Button listSheetClose;   // XButton_List
    public Button listSheetOpen;    // List_Button
    private bool reopenListSheet;

    [Header("Logout Button (내 프로필에서만 표시)")]
    [Tooltip("로그아웃 버튼 - 내 프로필에서만 표시")]
    public Button logoutButton;
    [Tooltip("로그아웃 버튼 Y 위치 (편집 버튼 아래)")]
    public float logoutButtonYPosition = -520f;
    [Tooltip("로그아웃 버튼 사이즈")]
    public Vector2 logoutButtonSize = new Vector2(200f, 50f);
    [Tooltip("화면녹화 버튼 — 로그아웃 왼쪽, 내 프로필에서만 (12-10 · R0926ScreenRecord). 누르면 프로필을 닫고 3 · 2 · 1 뒤 녹화")]
    public Button screenRecordButton;

    [Header("Logout Confirm Dialog")]
    [Tooltip("로그아웃 확인 다이얼로그 패널")]
    public GameObject logoutConfirmDialog;
    [Tooltip("로그아웃 확인 메시지 텍스트")]
    public Text logoutConfirmText;
    [Tooltip("로그아웃 확인 버튼")]
    public Button logoutConfirmButton;
    [Tooltip("로그아웃 취소 버튼")]
    public Button logoutCancelButton;

    [Header("Logout Dialog Settings (Inspector에서 조절)")]
    [Tooltip("다이얼로그 패널 사이즈")]
    public Vector2 logoutDialogSize = new Vector2(300f, 180f);
    [Tooltip("다이얼로그 배경 색상")]
    public Color logoutDialogBgColor = new Color(0.15f, 0.15f, 0.15f, 1f);
    [Tooltip("다이얼로그 오버레이 색상")]
    public Color logoutDialogOverlayColor = new Color(0f, 0f, 0f, 0.7f);
    [Tooltip("확인 버튼 색상")]
    public Color logoutConfirmButtonColor = new Color(0.9f, 0.3f, 0.3f, 1f);
    [Tooltip("취소 버튼 색상")]
    public Color logoutCancelButtonColor = new Color(0.4f, 0.4f, 0.4f, 1f);
    [Tooltip("버튼 사이즈")]
    public Vector2 logoutDialogButtonSize = new Vector2(100f, 40f);

    [Header("SNS Icons (팔로우 버튼 영역에 표시)")]
    [Tooltip("Instagram 아이콘 버튼")]
    public Button instagramButton;
    [Tooltip("X (Twitter) 아이콘 버튼")]
    public Button xButton;
    [Tooltip("Facebook 아이콘 버튼")]
    public Button facebookButton;
    [Tooltip("LinkedIn 아이콘 버튼")]
    public Button linkedinButton;
    [Tooltip("SNS 아이콘 부모 오브젝트 (내 프로필에서 팔로우 버튼 대신 표시)")]
    public GameObject snsIconsContainer;
    [Tooltip("SNS 아이콘 크기 (가로, 세로)")]
    public Vector2 snsIconSize = new Vector2(50f, 50f);
    [Tooltip("SNS 아이콘 간격")]
    public float snsIconSpacing = 20f;
    [Tooltip("SNS 컨테이너 Y 위치 (내 프로필)")]
    public float snsContainerYPositionMine = -300f;
    [Tooltip("SNS 컨테이너 Y 위치 (타인 프로필)")]
    public float snsContainerYPositionOther = -440f;

    [Header("Follow List Panel (Instagram Style)")]
    public GameObject followListPanel;
    public Text followListTitleText;           // 상단 사용자명
    public Button followListBackButton;        // 뒤로가기 버튼

    [Header("Follow List - Tab Bar")]
    public Button followersTabButton;          // "XXX 팔로워" 탭
    public Button followingTabButton;          // "XXX 팔로잉" 탭
    public Text followersTabText;              // 팔로워 탭 텍스트
    public Text followingTabText;              // 팔로잉 탭 텍스트
    public GameObject followersTabIndicator;   // 팔로워 탭 언더라인
    public GameObject followingTabIndicator;   // 팔로잉 탭 언더라인

    [Header("Follow List - Search")]
    public InputField followListSearchInput;   // 검색 입력 필드

    [Header("Follow List - Content")]
    public Transform followersListContent;     // 팔로워 목록 Content
    public Transform followingListContent;     // 팔로잉 목록 Content
    public ScrollRect followListSlideScrollRect; // 좌우 슬라이드 ScrollRect
    public GameObject followersPage;           // 팔로워 페이지
    public GameObject followingPage;           // 팔로잉 페이지
    public SwipePageHandler swipePageHandler;  // 스와이프 페이지 핸들러

    [Header("Follow List - Item Prefabs")]
    public GameObject followingItemPrefab;     // 팔로잉 아이템 (메시지 보내기 버튼)
    public GameObject followerItemPrefab;      // 팔로워 아이템 (맞팔로우/팔로우 버튼)

    [Header("Visibility Settings (내 프로필에서만 표시)")]
    [Tooltip("위치공개 상태 텍스트")]
    public Text visibilityStatusText;
    [Tooltip("아바타 이미지 버튼 (터치로 공개상태 변경)")]
    public Button avatarButton;
    [Tooltip("아바타 테두리 이미지 (FullProfile)")]
    public Image avatarOutlineImage;
    [Tooltip("미니 프로필 아바타 테두리 이미지")]
    public Image miniAvatarOutlineImage;

    // 공개상태별 테두리 색상
    private static readonly Color PUBLIC_OUTLINE_COLOR = new Color(0.914f, 0.325f, 0.514f, 1f);      // #e95383 핑크
    private static readonly Color FOLLOWING_ONLY_OUTLINE_COLOR = new Color(1f, 0.843f, 0f, 1f);      // #FFD700 금색/노란색
    private static readonly Color PRIVATE_OUTLINE_COLOR = new Color(0.5f, 0.5f, 0.5f, 1f);           // #808080 회색

    /// <summary>다른 사람의 공개 범위(서버 visibility_mode) 테두리 색 — 도크 프로필 사진과 같은 색 (11-17 목록의 사람 사진). 모르면 전체공개(분홍)</summary>
    public static Color OutlineColor(string visibilityMode) =>
        visibilityMode == "followingonly" ? FOLLOWING_ONLY_OUTLINE_COLOR
      : visibilityMode == "private" ? PRIVATE_OUTLINE_COLOR
      : PUBLIC_OUTLINE_COLOR;

    [Header("Settings")]
    public Sprite defaultAvatarSprite;
    [Tooltip("프로필 사진 왼쪽 위 빛 (r0926_avatar_gloss · R0926AvatarGloss — 12-06)")]
    [SerializeField] private Sprite avatarGloss;
    [Tooltip("프로필 사진을 자르는 원 (r0926_circle 256) — Unity 기본 Knob(작은 그림)은 큰 칸에서 가장자리가 계단졌다 (12-07 대표님 「원 모양이 동그랗지 않고, 약간 픽셀화」)")]
    [SerializeField] private Sprite avatarCircle;
    /// <summary>사진을 자르는 원 그림 — 비었으면 null (부르는 쪽이 Knob 으로)</summary>
    public static Sprite AvatarCircle => Instance != null ? Instance.avatarCircle : null;

#if UNITY_EDITOR
    public static string EditorBase;   // 플레이 시험 — 프로필·팔로우를 내 PC 시험 서버에서 (운영 서버에 시험 아이디로 묻지 않게)
    public static string ServerBase => string.IsNullOrEmpty(EditorBase) ? ApiConfig.MAIN_SERVER : EditorBase;
#else
    public static string ServerBase => ApiConfig.MAIN_SERVER;
#endif
    private string BASE_URL => ServerBase;

    // 현재 표시 중인 프로필
    private ProfileData currentProfile;
    private bool isMyProfile = false;
    public string CurrentProfileId => currentProfile != null ? currentProfile.id : null;
    public string CurrentProfileName => currentProfile != null ? currentProfile.username : null;   // 보물찾기 쪽 머리 줄 「ㅇㅇㅇ님의 보물찾기」 (R0926HuntProfile)

    // FollowPanel에서 열렸는지 여부
    public static bool openedFromFollowPanel = false;

    // 프로필 패널 닫힐 때 콜백 (ChatRoomPanel 등에서 사용)
    private Action onCloseCallback;

    // 이미지 캐시
    private Dictionary<string, Sprite> avatarCache = new Dictionary<string, Sprite>();

    // ============================================================
    // Centralized Avatar Cache System
    // ============================================================

    [Header("Avatar Loading Settings")]
    [Tooltip("쉬머 애니메이션 밝기 최소값")]
    public float shimmerMinAlpha = 0.3f;
    [Tooltip("쉬머 애니메이션 밝기 최대값")]
    public float shimmerMaxAlpha = 0.7f;
    [Tooltip("쉬머 애니메이션 속도 (초)")]
    public float shimmerCycleDuration = 1.2f;
    [Tooltip("쉬머 베이스 색상")]
    public Color shimmerBaseColor = new Color(0.75f, 0.75f, 0.78f, 1f);

    // userId 기반 캐시 — 받아 온 진짜 사진만 (주소 없이 불렸을 때 쓴다)
    private Dictionary<string, Sprite> userAvatarCache = new Dictionary<string, Sprite>();
    // 이름으로 만든 기본 그림 — 사진 칸과 따로 둔다. 같이 두면 나중에 받은 진짜 사진 주소를 무시했다(대화창 상대 사진 안 뜸)
    private readonly Dictionary<string, Sprite> defaultAvatarByName = new Dictionary<string, Sprite>();
    // 받는 중인 사진 주소 → 시작 시각. 같은 사진을 말풍선마다 따로 받아 텍스처가 쌓였다
    private readonly Dictionary<string, float> avatarDownloading = new Dictionary<string, float>();
    // 요청 버전 카운터: Image 인스턴스 ID → 현재 요청 버전
    private Dictionary<int, int> avatarRequestVersions = new Dictionary<int, int>();
    // 현재 쉬머 중인 Image 추적
    private Dictionary<int, Coroutine> activeShimmerCoroutines = new Dictionary<int, Coroutine>();

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }
        if (avatarGloss != null) R0926AvatarGloss.Sprite = avatarGloss;

        // Inspector 참조 검증
        if (avatarImage != null && miniAvatarImage != null && avatarImage == miniAvatarImage)
        {
            Debug.LogError("[ProfileManager] avatarImage와 miniAvatarImage가 같은 오브젝트를 가리킵니다! FullProfile 아바타에 별도 Image를 연결하세요.");
        }

        // 버튼 리스너
        if (miniProfileButton != null)
            miniProfileButton.onClick.AddListener(OnMiniProfileClicked);
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseFullProfile);
        if (followersButton != null)
            followersButton.onClick.AddListener(() => ShowFollowList("followers"));
        if (followingButton != null)
            followingButton.onClick.AddListener(() => ShowFollowList("following"));
        if (followButton != null)
            followButton.onClick.AddListener(OnFollowButtonClicked);
        if (editProfileButton != null)
            editProfileButton.onClick.AddListener(OpenEditProfileWeb);
        if (messageButton != null)
            messageButton.onClick.AddListener(OpenDMWithUser);
        // avatarButton 런타임 fallback (에디터에서 연결 안 된 경우)
        if (avatarButton == null && fullProfilePanel != null)
        {
            Transform fpContent = fullProfilePanel.transform.Find("Content");
            if (fpContent != null)
            {
                Transform topSection = fpContent.Find("TopSection");
                if (topSection != null)
                {
                    Transform avatarMask = topSection.Find("AvatarMask");
                    if (avatarMask != null)
                        avatarButton = avatarMask.GetComponent<Button>();
                }
            }
        }
        if (avatarButton != null)
            avatarButton.onClick.AddListener(OnAvatarClicked);
        if (logoutButton != null)
            logoutButton.onClick.AddListener(OnLogoutButtonClicked);
        if (screenRecordButton != null)
        {
            if (R0926ScreenRecord.Available())
                screenRecordButton.onClick.AddListener(OnScreenRecordClicked);
            else
            {
                // 화면녹화가 없는 휴대폰(1.2.85 안드로이드) — 버튼을 빼고 로그아웃만 한 줄로
                var lay = screenRecordButton.GetComponentInParent<R0926ProfileLayout>(true);
                if (lay != null) lay.Unpair((RectTransform)screenRecordButton.transform);
                screenRecordButton.gameObject.SetActive(false);
                screenRecordButton = null;
            }
        }
        if (logoutConfirmButton != null)
            logoutConfirmButton.onClick.AddListener(OnLogoutConfirmed);
        if (logoutCancelButton != null)
            logoutCancelButton.onClick.AddListener(OnLogoutCancelled);

        // SNS 아이콘 버튼 리스너
        if (instagramButton != null)
            instagramButton.onClick.AddListener(OnInstagramClicked);
        if (xButton != null)
            xButton.onClick.AddListener(OnXClicked);
        if (facebookButton != null)
            facebookButton.onClick.AddListener(OnFacebookClicked);
        if (linkedinButton != null)
            linkedinButton.onClick.AddListener(OnLinkedInClicked);

        // 인스타그램 스타일 Follow List 버튼 리스너
        // 탭 순서: 팔로잉(왼쪽/페이지0), 팔로워(오른쪽/페이지1)
        SetupFollowListButtonListeners();
    }

    /// <summary>
    /// 팔로우 리스트 버튼 리스너 설정 (Awake 또는 지연 초기화에서 호출)
    /// </summary>
    private void SetupFollowListButtonListeners()
    {
        // followListPanel이 null이면 런타임에서 찾기
        if (followListPanel == null)
        {
            // 씬에서 FollowListPanel 찾기
            GameObject foundPanel = GameObject.Find("FollowListPanel");
            if (foundPanel != null)
            {
                followListPanel = foundPanel;
            }
            else
            {
                // Canvas 아래에서 찾기
                Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var canvas in canvases)
                {
                    Transform found = canvas.transform.Find("FollowListPanel");
                    if (found != null)
                    {
                        followListPanel = found.gameObject;
                        break;
                    }
                }
            }
        }

        // 버튼이 연결 안 되어 있으면 런타임에서 찾기
        if (followListPanel != null)
        {
            if (followingTabButton == null)
                followingTabButton = followListPanel.transform.Find("TabBar/FollowingTab")?.GetComponent<Button>();
            if (followersTabButton == null)
                followersTabButton = followListPanel.transform.Find("TabBar/FollowersTab")?.GetComponent<Button>();
            if (followListBackButton == null)
                followListBackButton = followListPanel.transform.Find("Header/BackButton")?.GetComponent<Button>();
            if (swipePageHandler == null)
                swipePageHandler = followListPanel.transform.Find("ContentArea")?.GetComponent<SwipePageHandler>();
            if (followListSearchInput == null)
                followListSearchInput = followListPanel.transform.Find("SearchBar/InputField")?.GetComponent<InputField>();
            if (followersListContent == null)
                followersListContent = followListPanel.transform.Find("ContentArea/SwipeViewport/SwipeContent/FollowersPage/Viewport/Content");
            if (followingListContent == null)
                followingListContent = followListPanel.transform.Find("ContentArea/SwipeViewport/SwipeContent/FollowingPage/Viewport/Content");
            if (followersTabText == null)
                followersTabText = followListPanel.transform.Find("TabBar/FollowersTab/Text")?.GetComponent<Text>();
            if (followingTabText == null)
                followingTabText = followListPanel.transform.Find("TabBar/FollowingTab/Text")?.GetComponent<Text>();
            if (followersTabIndicator == null)
                followersTabIndicator = followListPanel.transform.Find("TabBar/FollowersTab/Indicator")?.gameObject;
            if (followingTabIndicator == null)
                followingTabIndicator = followListPanel.transform.Find("TabBar/FollowingTab/Indicator")?.gameObject;
            if (followListTitleText == null)
                followListTitleText = followListPanel.transform.Find("Header/TitleText")?.GetComponent<Text>();

            // 런타임 프리팹 로딩 (Resources 폴더에서)
            if (followingItemPrefab == null)
                followingItemPrefab = Resources.Load<GameObject>("Prefabs/Profile/FollowingItem");
            if (followerItemPrefab == null)
                followerItemPrefab = Resources.Load<GameObject>("Prefabs/Profile/FollowerItem");
        }

        // 탭 버튼 리스너
        if (followingTabButton != null)
        {
            followingTabButton.onClick.RemoveAllListeners();
            followingTabButton.onClick.AddListener(() =>
            {
                SwitchFollowListTab(false);
            });
        }
        if (followersTabButton != null)
        {
            followersTabButton.onClick.RemoveAllListeners();
            followersTabButton.onClick.AddListener(() =>
            {
                SwitchFollowListTab(true);
            });
        }
        // 뒤로가기 버튼 (새 UI와 레거시 모두 지원)
        if (followListBackButton != null)
        {
            followListBackButton.onClick.RemoveAllListeners();
            followListBackButton.onClick.AddListener(() =>
            {
                CloseFollowList();
            });
        }

        // 스와이프 페이지 핸들러 이벤트 리스너
        if (swipePageHandler != null)
        {
            swipePageHandler.OnPageChanged -= OnSwipePageChanged;
            swipePageHandler.OnPageChanged += OnSwipePageChanged;
        }

        // 검색 입력 필드 이벤트
        if (followListSearchInput != null)
        {
            followListSearchInput.onValueChanged.RemoveAllListeners();
            followListSearchInput.onValueChanged.AddListener(OnFollowListSearchChanged);
        }

    }

    void Start()
    {
        R0926PetGate.Changed += RefreshPet;
        // 로그인 상태 변경 이벤트 구독
        if (LoginManager.Instance != null)
        {
            LoginManager.Instance.OnLoginStateChanged += OnLoginStateChanged;

            // 이미 로그인 되어있으면 프로필 로드, 아니면 Login 표시
            if (LoginManager.Instance.IsLoggedIn)
            {
                LoadMyProfile();
            }
            else
            {
                ClearMiniProfile();
            }
        }

        HookClosers();

        // 앱 시작 시 미니 프로필 아웃라인 색상 초기화
        StartCoroutine(InitializeMiniProfileOutlineDelayed());

        // SNS 아이콘 컨테이너 초기화 (Inspector에서 연결 안 되어 있으면 동적 생성)
        StartCoroutine(InitializeSnsContainerDelayed());

        // SwipeViewport 투명화 수정 (잘못된 이미지가 설정되어 있을 수 있음)
        FixSwipeViewportTransparency();

    }

    // 팔로우 목록에서 연 프로필은 닫으면 팔로우 목록(같은 도크 칸)으로 돌아간다 — 닫히는 동안 도크 칸은 X 그대로 (R0926DockSlotSwap · 12-01)
    private bool closersHooked;
    private void HookClosers()
    {
        if (closersHooked || fullProfilePanel == null) return;
        closersHooked = true;
        foreach (var c in fullProfilePanel.GetComponentsInChildren<R0926Closer>(true)) c.backInSlot = () => openedFromFollowPanel;
    }

    /// <summary>
    /// SwipeViewport와 내부 Viewport들을 투명하게 설정
    /// </summary>
    private void FixSwipeViewportTransparency()
    {
        if (followListPanel == null) return;

        // SwipeViewport 찾기
        Transform swipeViewport = followListPanel.transform.Find("ContentArea/SwipeViewport");
        if (swipeViewport != null)
        {
            Image vpImage = swipeViewport.GetComponent<Image>();
            if (vpImage != null)
            {
                vpImage.sprite = null;
                vpImage.color = Color.clear;
            }

            Mask vpMask = swipeViewport.GetComponent<Mask>();
            if (vpMask != null)
            {
                vpMask.showMaskGraphic = false;
            }
        }

        // 각 페이지의 Viewport도 수정
        string[] paths = {
            "ContentArea/SwipeViewport/SwipeContent/FollowersPage/Viewport",
            "ContentArea/SwipeViewport/SwipeContent/FollowingPage/Viewport"
        };

        foreach (string path in paths)
        {
            Transform viewport = followListPanel.transform.Find(path);
            if (viewport != null)
            {
                Image img = viewport.GetComponent<Image>();
                if (img != null)
                {
                    img.sprite = null;
                    img.color = Color.clear;
                }

                Mask mask = viewport.GetComponent<Mask>();
                if (mask != null)
                {
                    mask.showMaskGraphic = false;
                }
            }
        }
    }


    /// <summary>
    /// SNS 컨테이너 초기화 (FullProfilePanel 로드 후)
    /// </summary>
    private IEnumerator InitializeSnsContainerDelayed()
    {
        yield return new WaitForSeconds(0.3f);

        // snsIconsContainer가 없으면 미리 생성
        if (snsIconsContainer == null && fullProfilePanel != null)
        {
            CreateSnsIconsContainer();
        }

        // 버튼들도 미리 생성 (비활성화 상태로)
        if (snsIconsContainer != null)
        {
            if (instagramButton == null)
            {
                instagramButton = CreateSnsIconButton("Instagram", new Color(0.88f, 0.19f, 0.42f), 0);
                if (instagramButton != null) instagramButton.gameObject.SetActive(false);
            }
            if (xButton == null)
            {
                xButton = CreateSnsIconButton("X", Color.black, 1);
                if (xButton != null) xButton.gameObject.SetActive(false);
            }
            if (facebookButton == null)
            {
                facebookButton = CreateSnsIconButton("Facebook", new Color(0.23f, 0.35f, 0.60f), 2);
                if (facebookButton != null) facebookButton.gameObject.SetActive(false);
            }
            if (linkedinButton == null)
            {
                linkedinButton = CreateSnsIconButton("LinkedIn", new Color(0.04f, 0.40f, 0.76f), 3);
                if (linkedinButton != null) linkedinButton.gameObject.SetActive(false);
            }

            // 컨테이너 숨김 (프로필 열 때 표시)
            snsIconsContainer.SetActive(false);
        }
    }

    /// <summary>
    /// P2PManager 초기화 대기 후 미니 프로필 아웃라인 설정
    /// </summary>
    private IEnumerator InitializeMiniProfileOutlineDelayed()
    {
        // P2PManager 초기화 대기
        yield return new WaitForSeconds(0.5f);

        RefreshMiniProfileOutline();
    }

    void OnDestroy()
    {
        R0926PetGate.Changed -= RefreshPet;
        if (LoginManager.Instance != null)
        {
            LoginManager.Instance.OnLoginStateChanged -= OnLoginStateChanged;
        }
    }

    // 반려동물 인증 — 인증한 사람은 아이디 오른쪽 노란 인장(누르면 반려동물 카드 · 12-03 대표님), 내 프로필이 인증 전이면 아이디 옆 「반려동물 인증」 (12-01 대표님)
    private void RefreshPet()
    {
        bool on = isMyProfile ? R0926PetGate.Verified : (currentProfile != null && currentProfile.pet_verified);
        if (petNameMark != null)
        {
            // 누구의 카드를 열지 — 내 프로필이면 비워 둔다 (「나의 반려동물」)
            if (isMyProfile || currentProfile == null) petNameMark.SetOwner(null, null);
            else petNameMark.SetOwner(currentProfile.id, currentProfile.username);
            petNameMark.SetShown(on);
        }
        if (petBadge != null) petBadge.SetActive(isMyProfile && !R0926PetGate.Allowed);
    }

    // 프로필 편집 페이지를 열었는지 추적
    private bool openedProfileEdit = false;

    /// <summary>
    /// 앱이 포그라운드로 돌아올 때 프로필 새로고침
    /// (프로필 편집 웹페이지에서 돌아온 경우에만 변경사항 반영)
    /// </summary>
    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && openedProfileEdit && LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn)
        {
            ClearAvatarCache();
            LoadMyProfile();
            openedProfileEdit = false;
        }
    }

    private void OnLoginStateChanged(bool isLoggedIn)
    {
        if (isLoggedIn)
        {
            // 다른 아이디로 들어왔다 — 앞 계정의 사진·이름이 남지 않게 먼저 비우고 새로 받는다 (10-21)
            var me = LoginManager.Instance?.CurrentUser;
            if (me != null && miniProfileUserId != me.id)
            {
                ClearMiniProfile();
                if (miniUsernameText != null) miniUsernameText.text = me.username;
            }
            LoadMyProfile();
        }
        else
        {
            ClearMiniProfile();
        }
    }

    #region My Profile

    /// <summary>
    /// 내 프로필 로드 (로그인 후 호출)
    /// </summary>
    public void LoadMyProfile()
    {
        if (LoginManager.Instance == null || LoginManager.Instance.CurrentUser == null)
            return;

        string userId = LoginManager.Instance.CurrentUser.id;

        StartCoroutine(FetchProfile(userId, (profile) =>
        {
            if (profile != null)
            {
                // 안전 가드: 서버에서 받은 프로필이 현재 로그인 유저와 일치하는지 확인
                string currentId = LoginManager.Instance?.CurrentUser?.id;
                if (currentId != null && currentId != profile.id)
                {
                    return;
                }
                mineCache = profile;
                UpdateMiniProfile(profile);
            }
        }));
    }

    // 미니 아바타 로딩 코루틴 추적 (race condition 방지)
    private Coroutine miniAvatarLoadCoroutine;
    // MiniProfile에 로드된 프로필의 user_id (OnMiniProfileClicked에서 사용)
    private string miniProfileUserId;
    // MiniProfile 아바타 Sprite 보관 (다른 로딩에 의해 덮어쓰기 방지용)
    private Sprite miniProfileAvatarSprite;

    private void UpdateMiniProfile(ProfileData profile)
    {
        // 안전 가드: 현재 로그인 유저의 프로필인지 최종 확인
        if (LoginManager.Instance != null && LoginManager.Instance.CurrentUser != null)
        {
            string currentId = LoginManager.Instance.CurrentUser.id;
            if (currentId != profile.id)
            {
                Debug.LogWarning($"[ProfileManager] MiniProfile ID 불일치! CurrentUser.id={currentId}, profile.id={profile.id} - 무시");
                return;
            }
        }

        // MiniProfile에 로드된 정확한 ID 저장
        miniProfileUserId = profile.id;

        if (miniUsernameText != null)
            miniUsernameText.text = profile.username;

        // 3D 모델로 보이게 했으면 하단 칸에도 모델 모습 (12-03 대표님 「3D모델일 경우 모델이 있고」) — 아니면 치워 사진이 보인다
        if (miniAvatarModel != null)
            miniAvatarModel.Show(profile.avatar_display == "glb" ? profile.avatar_glb_url : "");

        if (miniAvatarImage != null)
        {
            // 이전 아바타 로딩 코루틴 취소 (race condition 방지)
            if (miniAvatarLoadCoroutine != null)
            {
                StopCoroutine(miniAvatarLoadCoroutine);
                miniAvatarLoadCoroutine = null;
            }

            if (!string.IsNullOrEmpty(profile.avatar_url))
            {
                miniAvatarLoadCoroutine = StartCoroutine(LoadMiniAvatar(profile));
            }
            else
            {
                Sprite fallback = GenerateDefaultAvatarSprite(profile.username);
                miniAvatarImage.sprite = fallback;
                miniAvatarImage.color = Color.white;
                miniProfileAvatarSprite = fallback;
            }
        }

        if (miniProfilePanel != null)
            miniProfilePanel.SetActive(true);
    }

    // 받아 온 길(새로 받음·캐시·실패)과 상관없이 끝나면 지금 사진을 되돌릴 사진으로 — 예전엔 새로 받았을 때만 적어서,
    // 캐시에서 온 새 계정 사진 대신 앞 계정 사진이 프로필 창을 닫을 때마다 되살아났다 (10-21)
    private IEnumerator LoadMiniAvatar(ProfileData profile)
    {
        yield return LoadAvatarAsyncCoroutine(profile.id, profile.avatar_url, miniAvatarImage, profile.username, null);
        miniAvatarLoadCoroutine = null;
        if (miniProfileUserId == profile.id && miniAvatarImage != null && miniAvatarImage.sprite != null)
            miniProfileAvatarSprite = miniAvatarImage.sprite;
    }

    private void ClearMiniProfile()
    {
        miniProfileUserId = null;
        mineCache = null;

        if (miniUsernameText != null)
            miniUsernameText.text = "Login";  // 로그인 전 기본 텍스트 (번역 안 함)
        if (miniAvatarModel != null) miniAvatarModel.Show("");

        if (miniAvatarImage != null)
        {
            // 받는 중이던 앞 계정 사진이 늦게 와서 덮지 않게 — 그 요청을 끊고 버전을 넘긴다
            if (miniAvatarLoadCoroutine != null)
            {
                StopCoroutine(miniAvatarLoadCoroutine);
                miniAvatarLoadCoroutine = null;
            }
            int imageId = miniAvatarImage.GetInstanceID();
            StopShimmer(imageId);
            avatarRequestVersions[imageId] = (avatarRequestVersions.TryGetValue(imageId, out int v) ? v : 0) + 1;
            if (defaultAvatarSprite != null) miniAvatarImage.sprite = defaultAvatarSprite;
            miniAvatarImage.color = Color.white;
        }
        // 되돌릴 사진도 기본 그림으로 — 예전엔 앞 계정 사진을 그대로 들고 있어, 로그아웃하고 다른 아이디로 들어가도
        // 프로필 창을 닫을 때마다(RestoreMiniProfileAvatar) 그 사진이 우하단에 되살아났다 (10-21 대표님)
        miniProfileAvatarSprite = defaultAvatarSprite;

        // 미니 프로필 패널은 로그아웃 후에도 유지 (비활성화하지 않음)
        // 패널 내용만 초기화하고 UI 구조는 유지
    }

    /// <summary>
    /// MiniProfile 아바타가 다른 프로필 로딩에 의해 변경되었을 때 복원
    /// </summary>
    private void RestoreMiniProfileAvatar()
    {
        if (miniAvatarImage == null || miniProfileAvatarSprite == null) return;

        if (miniAvatarImage.sprite != miniProfileAvatarSprite)
        {
            miniAvatarImage.sprite = miniProfileAvatarSprite;
            miniAvatarImage.color = Color.white;
        }
    }

    #endregion

    #region Show Profile

    /// <summary>
    /// 프로필 패널 열기 (user_id로)
    /// </summary>
    public void ShowProfile(string userId)
    {
        StartCoroutine(FetchProfile(userId, (profile) =>
        {
            if (profile != null)
            {
                ShowProfilePanel(profile);
            }
        }));
    }

    /// <summary>
    /// 프로필을 받아 연다 — 열렸는지(받기 실패면 false)를 알려 준다.
    /// 부른 창은 프로필이 뜬 뒤에 자기를 숨긴다 (받기에 실패했을 때 아무 창도 없는 화면이 되지 않게)
    /// </summary>
    public void ShowProfile(string userId, Action<bool> onShown)
    {
        StartCoroutine(FetchProfile(userId, (profile) =>
        {
            if (profile != null)
                ShowProfilePanel(profile);
            onShown?.Invoke(profile != null);
        }));
    }

    /// <summary>팔로우 목록에서 팔로우·취소하고 돌아왔을 때 — 뒤에 떠 있던 프로필의 팔로워·팔로잉 숫자를 새로 받는다</summary>
    public void RefreshCurrentProfile()
    {
        if (currentProfile == null || string.IsNullOrEmpty(currentProfile.id)) return;
        string id = currentProfile.id;
        StartCoroutine(FetchProfile(id, (profile) =>
        {
            if (profile != null && currentProfile != null && currentProfile.id == id)
                ShowProfilePanel(profile);
        }));
    }

    /// <summary>
    /// 미니 프로필 클릭 시 (내 프로필 열기)
    /// </summary>
    private void OnMiniProfileClicked()
    {
        // 로그인 여부 확인
        if (LoginManager.Instance == null)
        {
            Debug.LogError("[ProfileManager] LoginManager.Instance가 NULL입니다!");
            return;
        }

        // 로그인되지 않았고 게스트도 아니면 로그인 팝업 표시
        if (!LoginManager.Instance.IsLoggedIn && !LoginManager.Instance.IsGuest)
        {
            LoginManager.Instance.ShowLoginRequirementPopup();
            return;
        }

        // 게스트 모드인 경우에도 로그인 팝업 표시 (프로필 기능은 로그인 필요)
        if (LoginManager.Instance.IsGuest)
        {
            LoginManager.Instance.ShowLoginRequirementPopup();
            return;
        }

        // 로그인된 경우 프로필 표시
        if (LoginManager.Instance.CurrentUser == null)
        {
            Debug.LogError("[ProfileManager] CurrentUser가 NULL입니다!");
            return;
        }

        OpenMine(null, null);
    }

    /// <summary>
    /// 내 프로필을 받아 연다 — 로그인 안내 없이 (로그인 전이면 false). 미니 프로필 · 하단 탭 옆으로 넘기기(R0926TabPager)가 쓴다.
    /// wanted 가 false 를 돌려주면 받아 와도 열지 않는다 (넘기다 되돌린 경우) · onShown 은 열었는지
    /// </summary>
    public bool OpenMine(Func<bool> wanted, Action<bool> onShown)
    {
        var lm = LoginManager.Instance;
        if (lm == null || !lm.IsLoggedIn || lm.CurrentUser == null) return false;

        // 항상 LoginManager의 CurrentUser.id 사용 (절대 다른 ID가 열리지 않도록)
        string myId = lm.CurrentUser.id;

        // MiniProfile에 로드된 ID와 불일치 감지 시 아바타 재로드
        if (!string.IsNullOrEmpty(miniProfileUserId) && miniProfileUserId != myId)
        {
            Debug.LogWarning($"[ProfileManager] MiniProfile ID 불일치! miniProfileUserId={miniProfileUserId}, CurrentUser.id={myId} → 아바타 재로드");
            ClearAvatarCache();
            LoadMyProfile();
        }

        // 받아 둔 내 프로필이 있으면 서버 답을 기다리지 않고 바로 연다 — 12-01 대표님 「하단탭 각 버튼 눌렀을 때 살짝 딜레이 있고나서 바뀌거든?」
        // (예전엔 누를 때마다 새로 받아(0.2~1초) 그동안 도크 칸이 멈춘 듯 보였다). 연 뒤 새로 받아 바뀐 게 있으면(팔로워 수 등) 떠 있는 창을 고쳐 그린다
        if (mineCache != null && mineCache.id == myId)
        {
            bool show = wanted == null || wanted();
            if (show) ShowProfilePanel(mineCache);
            onShown?.Invoke(show);
            if (!show) return true;
            Action<ProfileData> fresh = p => MineFetched(myId, p);
#if UNITY_EDITOR
            if (EditorMine != null) { StartCoroutine(EditorFetchMine(fresh)); return true; }
#endif
            StartCoroutine(FetchProfile(myId, fresh));
            return true;
        }

#if UNITY_EDITOR
        if (EditorMine != null) { StartCoroutine(EditorOpenMine(wanted, onShown)); return true; }
#endif
        StartCoroutine(FetchProfile(myId, (profile) =>
        {
            bool show = profile != null && (wanted == null || wanted());
            if (show) ShowProfilePanel(profile);
            onShown?.Invoke(show);
        }));
        return true;
    }

    // 내 프로필 — 도크 '프로필' 칸 · 옆으로 넘기기 · 미니 프로필이 바로 연다 (로그인 때 · 내 프로필을 열 때마다 새로 적는다 · 로그아웃 · 계정을 바꾸면 비운다)
    private ProfileData mineCache;

    // 바로 연 뒤 새로 받은 내 프로필 — 아직 내 프로필이 떠 있고 바뀐 게 있을 때만 다시 그린다 (같으면 사진 · 3D 모델을 다시 부르지 않게)
    private void MineFetched(string myId, ProfileData p)
    {
        if (p == null || p.id != myId || LoginManager.Instance?.CurrentUser?.id != myId) return;
        mineCache = p;
        bool showing = fullProfilePanel != null && fullProfilePanel.activeInHierarchy && currentProfile != null && currentProfile.id == myId;
        if (showing && JsonUtility.ToJson(currentProfile) != JsonUtility.ToJson(p)) ShowProfilePanel(p);
    }

    /// <summary>도크 '프로필' 칸으로 연 내 프로필이 떠 있다 — 팔로우 목록 · 대화방 · 다른 프로필에서 연 것은 아니다 (하단 탭 옆으로 넘기기 R0926TabPager 가 이 창만 넘긴다)</summary>
    public bool ShowingMineTab => isMyProfile && fullProfilePanel != null && fullProfilePanel.activeInHierarchy
                                  && !openedFromFollowPanel && onCloseCallback == null && profileToReturnTo == null;

#if UNITY_EDITOR
    // 플레이 시험 — 서버 없이 내 프로필 (받는 데 걸리는 시간 EditorMineDelay 초)
    public static Func<ProfileData> EditorMine;
    public static float EditorMineDelay;

    private IEnumerator EditorOpenMine(Func<bool> wanted, Action<bool> onShown)
    {
        if (EditorMineDelay > 0f) yield return new WaitForSecondsRealtime(EditorMineDelay);
        var p = EditorMine?.Invoke();
        bool show = p != null && (wanted == null || wanted());
        if (show) ShowProfilePanel(p);
        onShown?.Invoke(show);
    }

    private IEnumerator EditorFetchMine(Action<ProfileData> done)
    {
        if (EditorMineDelay > 0f) yield return new WaitForSecondsRealtime(EditorMineDelay);
        done(EditorMine?.Invoke());
    }

    /// <summary>플레이 시험 — 받아 둔 내 프로필을 잊는다 (늦게 받거나 못 받을 때를 볼 때)</summary>
    public void EditorForgetMine() => mineCache = null;

    /// <summary>플레이 시험 — 지금 떠 있는 프로필</summary>
    public ProfileData EditorShowing => currentProfile;
#endif

    private void ShowProfilePanel(ProfileData profile)
    {
        if (profile == null)
        {
            Debug.LogError("[ProfileManager] profile is NULL!");
            return;
        }

        currentProfile = profile;

        // 내 프로필인지 확인
        isMyProfile = LoginManager.Instance != null &&
                      LoginManager.Instance.CurrentUser != null &&
                      LoginManager.Instance.CurrentUser.id == profile.id;
        if (isMyProfile) mineCache = profile;

        // UI 업데이트
        if (usernameText != null) usernameText.text = profile.username;
        if (bioText != null) bioText.text = string.IsNullOrEmpty(profile.bio) ? "" : profile.bio;
        if (followersCountText != null)
            followersCountText.text = $"{profile.followers_count}\n{GetLocalizedText("followers_label")}";
        if (followingCountText != null)
            followingCountText.text = $"{profile.following_count}\n{GetLocalizedText("following_label")}";

        // 아바타 이미지 (miniAvatarImage와 동일 참조인지 확인 → 동일하면 건너뜀)
        if (avatarImage != null && avatarImage != miniAvatarImage)
        {
            if (!string.IsNullOrEmpty(profile.avatar_url))
            {
                StartCoroutine(LoadAvatarImage(profile.avatar_url, avatarImage));
            }
            else if (defaultAvatarSprite != null)
            {
                avatarImage.sprite = defaultAvatarSprite;
            }
            else
            {
                avatarImage.color = GetAvatarColorFromName(profile.username);
            }
        }

        if (avatarModel != null) avatarModel.Show(profile.avatar_display == "glb" ? profile.avatar_glb_url : "");

        // 조건부 버튼 상태 설정
        SetupConditionalUI();

        // 아바타 공개상태 UI 초기화
        InitializeVisibilityUI();

        // 패널 표시 (빌드에서 참조 손실 방지를 위한 fallback 추가)
        if (fullProfilePanel == null)
        {
            // 런타임에서 FullProfilePanel 찾기 시도
            fullProfilePanel = GameObject.Find("FullProfilePanel");
            if (fullProfilePanel == null)
            {
                // Canvas 아래에서 찾기
                Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
                foreach (var canvas in canvases)
                {
                    Transform found = canvas.transform.Find("FullProfilePanel");
                    if (found != null)
                    {
                        fullProfilePanel = found.gameObject;
                        break;
                    }
                }
            }
        }

        if (fullProfilePanel != null)
        {
            // 부모 오브젝트들도 활성화 확인
            Transform parent = fullProfilePanel.transform.parent;
            while (parent != null)
            {
                if (!parent.gameObject.activeSelf)
                {
                    parent.gameObject.SetActive(true);
                }
                parent = parent.parent;
            }

            HookClosers();
            fullProfilePanel.SetActive(true);

            // 목록 시트(지도·친구 목록·근처 사람)는 프로필보다 위 층 — 열린 채 띄우면 카드가 시트 뒤에 겹쳐 반쯤 가려졌다.
            // 도크 X 와 같은 길로 닫고 프로필을 닫을 때 다시 연다 (지도는 보던 자리 그대로 · 대화창 등 다른 화면으로 넘어가면 열지 않음)
            if (listSheetClose != null && listSheetClose.gameObject.activeInHierarchy)
            {
                listSheetClose.onClick.Invoke();
                reopenListSheet = true;
            }
        }
        else
        {
            Debug.LogError("[ProfileManager] fullProfilePanel을 찾을 수 없습니다!");
        }
    }

    /// <summary>
    /// 다른 화면(보물찾기 상세)으로 넘어갈 때 — 프로필을 닫되 열어 준 곳(팔로우 목록 · 대화창 · 앞 프로필)으로 되돌아가지 않는다
    /// (예전엔 닫히며 그 창이 되살아나 상세 위에 겹쳤다 — 10-13 대표님)
    /// </summary>
    public void CloseAway()
    {
        ForgetReturn();
        if (fullProfilePanel != null && fullProfilePanel.activeSelf) CloseFullProfile();
    }

    /// <summary>
    /// 닫을 때 되돌아갈 곳(팔로우 목록 · 대화창 · 앞 프로필 · 목록 시트)을 잊는다 — 닫지는 않는다.
    /// 다른 탭 창으로 넘어가 프로필이 도크의 디졸브로 닫힐 때 (R0926Regulars — 「ㅇㅇㅇ님의 단골가게」 · 12-04)
    /// </summary>
    public void ForgetReturn()
    {
        openedFromFollowPanel = false;
        FollowManager.returnToFollowPanel = false;
        onCloseCallback = null;
        profileToReturnTo = null;
        reopenListSheet = false;
    }

    /// <summary>프로필 창이 떠 있다 (내 것 · 남의 것)</summary>
    public bool Showing => fullProfilePanel != null && fullProfilePanel.activeInHierarchy;

    /// <summary>화면녹화 — 프로필을 닫고 녹화(카운트 3 · 2 · 1). 녹화 중이면 끝내고 저장 (12-10)</summary>
    private void OnScreenRecordClicked()
    {
        if (!R0926ScreenRecord.Recording) CloseFullProfile();
        R0926ScreenRecord.Toggle();
    }

    public void CloseFullProfile()
    {
        if (fullProfilePanel != null)
            fullProfilePanel.SetActive(false);

        currentProfile = null;

        // MiniProfile 아바타 복원 (다른 프로필 열람 후 변경되었을 수 있음)
        RestoreMiniProfileAvatar();

        // 프로필을 띄우며 닫은 목록 시트(지도)를 다시 연다 — 도크 '목록'과 같은 길.
        // 다른 탭 창(메세지 등)이 이미 열려 있으면 그 탭으로 옮겨 간 것 — 열지 않는다 (도크 칸 바꾸기 · 옆으로 넘기기 R0926TabPager. 예전엔 목록이 다시 열려 새 탭을 닫았다)
        if (reopenListSheet)
        {
            reopenListSheet = false;
            if (listSheetOpen != null && listSheetOpen.gameObject.activeInHierarchy && !R0926DockSlotSwap.AnyOpen) listSheetOpen.onClick.Invoke();
        }

        // FollowPanel에서 열렸으면 돌아가기
        if (openedFromFollowPanel)
        {
            openedFromFollowPanel = false;
            FollowManager.returnToFollowPanel = true;
        }

        // 등록된 닫기 콜백 호출 (ChatRoomPanel 복원 등)
        if (onCloseCallback != null)
        {
            onCloseCallback.Invoke();
            onCloseCallback = null;
        }
    }

    /// <summary>
    /// 프로필 패널이 닫힐 때 호출할 콜백 설정
    /// 일회용: 콜백 호출 후 자동 제거
    /// </summary>
    public void SetOnCloseCallback(Action callback)
    {
        onCloseCallback = callback;
    }

    #endregion

    #region Follow System

    private void UpdateFollowButtonState()
    {
        if (followButton == null || currentProfile == null) return;

        string myId = LoginManager.Instance?.CurrentUser?.id;
        if (string.IsNullOrEmpty(myId)) return;

        // 받는 동안 프로필을 닫거나 다른 사람 프로필로 바꾸면 늦게 온 답은 버린다 (닫힌 뒤엔 currentProfile 이 null)
        string theirId = currentProfile.id;
        // 내가 상대방을 팔로우하는지 확인
        StartCoroutine(CheckIsFollowing(myId, theirId, (iFollowThem) =>
        {
            if (currentProfile == null || currentProfile.id != theirId) return;
            // 상대방이 나를 팔로우하는지도 확인 (맞팔로우 여부)
            StartCoroutine(CheckIsFollowing(theirId, myId, (theyFollowMe) =>
            {
                if (currentProfile == null || currentProfile.id != theirId) return;
                UpdateFollowButtonUI(iFollowThem, theyFollowMe);
            }));
        }));
    }

    /// <summary>
    /// 팔로우 버튼 UI 업데이트
    /// </summary>
    /// <param name="iFollowThem">내가 상대방을 팔로우 중인지</param>
    /// <param name="theyFollowMe">상대방이 나를 팔로우 중인지</param>
    private void UpdateFollowButtonUI(bool iFollowThem, bool theyFollowMe)
    {
        if (shareLink != null) shareLink.SetFollow(iFollowThem);   // 오른쪽 위 팔로우 동그라미 (위치공개 중인 사람만 · 12-09)
        // 팔로우 중: followedButton 표시, followButton 숨김
        // 팔로우 전: followButton 표시, followedButton 숨김
        if (followButton != null)
            followButton.gameObject.SetActive(!iFollowThem);
        if (messageButton != null)
            messageButton.gameObject.SetActive(iFollowThem);

        if (followedButton != null)
        {
            followedButton.gameObject.SetActive(iFollowThem);

            // followedButton 클릭 이벤트 연결 (한 번만)
            followedButton.onClick.RemoveAllListeners();
            followedButton.onClick.AddListener(OnFollowButtonClicked);

            // 팔로우 중 텍스트 설정
            Text fldText = followedButtonText ?? followedButton.GetComponentInChildren<Text>();
            if (fldText != null)
            {
                fldText.text = GetLocalizedText("following");
            }
        }

        // followButton 텍스트 설정 (맞팔로우 여부에 따라)
        // 상대방이 나를 팔로우하면 "맞팔로우 하기", 아니면 "팔로우 하기"
        if (!iFollowThem && followButton != null)
        {
            Text btnText = followButtonText ?? followButton.GetComponentInChildren<Text>();
            if (btnText != null)
            {
                btnText.text = theyFollowMe ? GetLocalizedText("follow_back") : GetLocalizedText("follow");
            }
        }
    }

    /// <summary>오른쪽 위 팔로우 동그라미 (R0926ProfileShare.Follow) — 아래 팔로우 · 팔로잉 단추와 같은 길</summary>
    public void ToggleFollow() => OnFollowButtonClicked();

    private void OnFollowButtonClicked()
    {
        if (currentProfile == null || LoginManager.Instance?.CurrentUser == null) return;

        string myId = LoginManager.Instance.CurrentUser.id;
        string targetId = currentProfile.id;

        StartCoroutine(CheckIsFollowing(myId, targetId, (isFollowing) =>
        {
            if (isFollowing)
            {
                StartCoroutine(UnfollowUser(myId, targetId));
            }
            else
            {
                StartCoroutine(FollowUser(myId, targetId));
            }
        }));
    }

    private IEnumerator FollowUser(string followerId, string followingId)
    {
        string url = $"{BASE_URL}/api/follow";
        string json = $"{{\"follower_id\":\"{followerId}\",\"following_id\":\"{followingId}\"}}";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 카운트 업데이트
                if (currentProfile != null)
                {
                    currentProfile.followers_count++;
                    if (followersCountText != null)
                        followersCountText.text = $"{currentProfile.followers_count}\n{GetLocalizedText("followers_label")}";
                }
                UpdateFollowButtonState();
            }
        }
    }

    private IEnumerator UnfollowUser(string followerId, string followingId)
    {
        string url = $"{BASE_URL}/api/unfollow";
        string json = $"{{\"follower_id\":\"{followerId}\",\"following_id\":\"{followingId}\"}}";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 카운트 업데이트
                if (currentProfile != null)
                {
                    currentProfile.followers_count = Mathf.Max(0, currentProfile.followers_count - 1);
                    if (followersCountText != null)
                        followersCountText.text = $"{currentProfile.followers_count}\n{GetLocalizedText("followers_label")}";
                }
                UpdateFollowButtonState();
            }
        }
    }

    private IEnumerator CheckIsFollowing(string followerId, string followingId, Action<bool> callback)
    {
        string url = $"{BASE_URL}/api/is_following?follower_id={followerId}&following_id={followingId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            bool isFollowing = false;
            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<IsFollowingResponse>(request.downloadHandler.text);
                    isFollowing = response.is_following;
                }
                catch { }
            }

            callback?.Invoke(isFollowing);
        }
    }

    #endregion

    #region Follow List

    // 현재 표시 중인 탭 (true: 팔로워, false: 팔로잉)
    private bool isShowingFollowers = true;

    // 현재 로드된 목록 (검색 필터링용)
    private FollowUser[] currentFollowersList;
    private FollowUser[] currentFollowingList;

    // 팔로우 리스트에서 돌아갈 때 프로필 패널 다시 열기용
    private ProfileData profileToReturnTo;

    private void ShowFollowList(string type)
    {
        if (currentProfile == null) return;

        // 내 프로필에서만 팔로워/팔로잉 목록 볼 수 있음
        if (!isMyProfile)
        {
            return;
        }

        // FollowManager가 있으면 새 시스템 사용
        if (FollowManager.Instance != null)
        {
            // 프로필 패널 닫기
            profileToReturnTo = currentProfile;
            if (fullProfilePanel != null)
                fullProfilePanel.SetActive(false);

            // FollowManager로 열기
            if (type == "followers")
                FollowManager.Instance.ShowFollowers(currentProfile.id, currentProfile.username);
            else
                FollowManager.Instance.ShowFollowing(currentProfile.id, currentProfile.username);

            return;
        }

        // 기존 시스템 (FollowManager 없을 때 폴백)
        // 버튼 연결 확인 (런타임 초기화 안 됐을 수 있음)
        SetupFollowListButtonListeners();

        // 프로필 패널에서 팔로우 리스트로 이동 시 프로필 패널 닫기
        // 뒤로가기 버튼을 눌렀을 때 다시 열기 위해 저장
        profileToReturnTo = currentProfile;
        if (fullProfilePanel != null)
            fullProfilePanel.SetActive(false);

        // 타이틀을 사용자명으로 설정 (인스타그램 스타일)
        if (followListTitleText != null)
            followListTitleText.text = currentProfile.username;

        // 탭 텍스트에 숫자 표시
        UpdateFollowListTabTexts();

        bool showFollowers = (type == "followers");
        isShowingFollowers = showFollowers;

        // 탭 전환
        SwitchFollowListTab(showFollowers);

        // 데이터 로드
        if (showFollowers)
        {
            StartCoroutine(FetchFollowersNew(currentProfile.id));
        }
        else
        {
            StartCoroutine(FetchFollowingNew(currentProfile.id));
        }

        // 패널 표시
        if (followListPanel != null)
            followListPanel.SetActive(true);
    }

    /// <summary>
    /// 탭 텍스트 업데이트 (숫자 없이 레이블만)
    /// </summary>
    private void UpdateFollowListTabTexts()
    {
        // 숫자 없이 "팔로잉", "팔로워"만 표시
        if (followingTabText != null)
            followingTabText.text = GetLocalizedText("following_label");

        if (followersTabText != null)
            followersTabText.text = GetLocalizedText("followers_label");
    }

    /// <summary>
    /// 팔로워/팔로잉 탭 전환
    /// 탭 순서: 팔로잉(왼쪽/페이지0), 팔로워(오른쪽/페이지1)
    /// </summary>
    private void SwitchFollowListTab(bool showFollowers)
    {
        isShowingFollowers = showFollowers;

        // 스와이프 핸들러로 페이지 이동
        // 팔로워 = 페이지 1, 팔로잉 = 페이지 0
        if (swipePageHandler != null)
        {
            int targetPage = showFollowers ? 1 : 0;
            swipePageHandler.SetPage(targetPage, true);
        }

        // 탭 UI 업데이트
        UpdateFollowListTabUI(showFollowers);

        // 해당 탭의 데이터가 없으면 로드
        if (showFollowers && currentFollowersList == null && currentProfile != null)
        {
            StartCoroutine(FetchFollowersNew(currentProfile.id));
        }
        else if (!showFollowers && currentFollowingList == null && currentProfile != null)
        {
            StartCoroutine(FetchFollowingNew(currentProfile.id));
        }

    }

    /// <summary>
    /// 스와이프로 페이지 변경 시 호출
    /// 페이지 0 = 팔로잉, 페이지 1 = 팔로워
    /// </summary>
    private void OnSwipePageChanged(int pageIndex)
    {
        bool showFollowers = (pageIndex == 1);
        isShowingFollowers = showFollowers;

        // 탭 UI 업데이트
        UpdateFollowListTabUI(showFollowers);

        // 해당 탭의 데이터가 없으면 로드
        if (showFollowers && currentFollowersList == null && currentProfile != null)
        {
            StartCoroutine(FetchFollowersNew(currentProfile.id));
        }
        else if (!showFollowers && currentFollowingList == null && currentProfile != null)
        {
            StartCoroutine(FetchFollowingNew(currentProfile.id));
        }

    }

    /// <summary>
    /// 팔로우 리스트 탭 UI 업데이트 (인디케이터, 텍스트 스타일)
    /// </summary>
    private void UpdateFollowListTabUI(bool showFollowers)
    {
        // 탭 인디케이터 업데이트 (팔로잉=왼쪽, 팔로워=오른쪽)
        if (followingTabIndicator != null)
        {
            Image indicator = followingTabIndicator.GetComponent<Image>();
            if (indicator != null)
                indicator.color = showFollowers ? Color.clear : Color.white;
        }

        if (followersTabIndicator != null)
        {
            Image indicator = followersTabIndicator.GetComponent<Image>();
            if (indicator != null)
                indicator.color = showFollowers ? Color.white : Color.clear;
        }

        // 탭 텍스트 스타일 업데이트
        if (followingTabText != null)
        {
            followingTabText.fontStyle = showFollowers ? FontStyle.Normal : FontStyle.Bold;
            followingTabText.color = showFollowers ? new Color(0.6f, 0.6f, 0.6f) : Color.white;
        }

        if (followersTabText != null)
        {
            followersTabText.fontStyle = showFollowers ? FontStyle.Bold : FontStyle.Normal;
            followersTabText.color = showFollowers ? Color.white : new Color(0.6f, 0.6f, 0.6f);
        }
    }

    /// <summary>
    /// 검색어 변경 시 필터링
    /// </summary>
    private void OnFollowListSearchChanged(string searchText)
    {
        if (isShowingFollowers)
        {
            FilterAndDisplayFollowers(searchText);
        }
        else
        {
            FilterAndDisplayFollowing(searchText);
        }
    }

    /// <summary>
    /// 팔로워 목록 필터링 및 표시
    /// </summary>
    private void FilterAndDisplayFollowers(string searchText)
    {
        if (currentFollowersList == null) return;

        FollowUser[] filtered = currentFollowersList;

        if (!string.IsNullOrEmpty(searchText))
        {
            searchText = searchText.ToLower();
            filtered = System.Array.FindAll(currentFollowersList,
                u => u.username.ToLower().Contains(searchText));
        }

        PopulateFollowersList(filtered);
    }

    /// <summary>
    /// 팔로잉 목록 필터링 및 표시
    /// </summary>
    private void FilterAndDisplayFollowing(string searchText)
    {
        if (currentFollowingList == null) return;

        FollowUser[] filtered = currentFollowingList;

        if (!string.IsNullOrEmpty(searchText))
        {
            searchText = searchText.ToLower();
            filtered = System.Array.FindAll(currentFollowingList,
                u => u.username.ToLower().Contains(searchText));
        }

        PopulateFollowingList(filtered);
    }

    /// <summary>
    /// 팔로워 목록 API 호출 (새 UI용)
    /// </summary>
    private IEnumerator FetchFollowersNew(string userId)
    {
        string url = $"{BASE_URL}/api/followers?user_id={userId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<FollowListResponse>(request.downloadHandler.text);
                // 빈 응답이면 기존 데이터 유지
                if (response.followers != null && response.followers.Length > 0)
                {
                    currentFollowersList = response.followers;
                    PopulateFollowersList(response.followers);
                }
            }
        }
    }

    /// <summary>
    /// 팔로잉 목록 API 호출 (새 UI용)
    /// </summary>
    private IEnumerator FetchFollowingNew(string userId)
    {
        string url = $"{BASE_URL}/api/following?user_id={userId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<FollowListResponse>(request.downloadHandler.text);
                // 빈 응답이면 기존 데이터 유지
                if (response.following != null && response.following.Length > 0)
                {
                    currentFollowingList = response.following;
                    PopulateFollowingList(response.following);
                }
            }
        }
    }

    /// <summary>
    /// 팔로워 목록 UI 표시 (FollowerItem 프리팹 사용)
    /// </summary>
    private void PopulateFollowersList(FollowUser[] users)
    {
        // 기존 항목 제거
        if (followersListContent != null)
        {
            var children = new List<GameObject>();
            foreach (Transform child in followersListContent)
                children.Add(child.gameObject);
            foreach (var child in children)
                Destroy(child);
        }
        // 항목 추가
        if (users != null && followerItemPrefab != null && followersListContent != null)
        {
            foreach (var user in users)
            {
                GameObject item = Instantiate(followerItemPrefab, followersListContent);

                // RectTransform 앵커 수정 (레이아웃 그룹 호환)
                RectTransform itemRect = item.GetComponent<RectTransform>();
                if (itemRect != null)
                {
                    itemRect.anchorMin = new Vector2(0, 1);
                    itemRect.anchorMax = new Vector2(1, 1);
                    itemRect.pivot = new Vector2(0.5f, 1);
                    // 스트레치 앵커 사용 시 SizeDelta는 패딩을 의미
                    // x: 좌우 패딩 합계 (0 = 부모 너비에 맞춤)
                    // y: 높이 (80px)
                    itemRect.sizeDelta = new Vector2(0, 80);
                    itemRect.anchoredPosition = Vector2.zero;
                }

                // LayoutElement 추가 (없으면)
                var layoutElement = item.GetComponent<UnityEngine.UI.LayoutElement>();
                if (layoutElement == null)
                {
                    layoutElement = item.AddComponent<UnityEngine.UI.LayoutElement>();
                }
                layoutElement.minHeight = 80;
                layoutElement.preferredHeight = 80;
                layoutElement.flexibleWidth = 1;

                SetupFollowerItem(item, user);
            }

            // 레이아웃 강제 업데이트
            Canvas.ForceUpdateCanvases();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(followersListContent as RectTransform);
        }
    }

    /// <summary>
    /// 팔로잉 목록 UI 표시 (FollowingItem 프리팹 사용)
    /// </summary>
    private void PopulateFollowingList(FollowUser[] users)
    {
        // 기존 항목 제거
        if (followingListContent != null)
        {
            var children = new List<GameObject>();
            foreach (Transform child in followingListContent)
                children.Add(child.gameObject);
            foreach (var child in children)
                Destroy(child);
        }
        // 항목 추가
        if (users != null && followingItemPrefab != null && followingListContent != null)
        {
            foreach (var user in users)
            {
                GameObject item = Instantiate(followingItemPrefab, followingListContent);

                // RectTransform 앵커 수정 (레이아웃 그룹 호환)
                RectTransform itemRect = item.GetComponent<RectTransform>();
                if (itemRect != null)
                {
                    itemRect.anchorMin = new Vector2(0, 1);
                    itemRect.anchorMax = new Vector2(1, 1);
                    itemRect.pivot = new Vector2(0.5f, 1);
                    // 스트레치 앵커 사용 시 SizeDelta는 패딩을 의미
                    // x: 좌우 패딩 합계 (0 = 부모 너비에 맞춤)
                    // y: 높이 (80px)
                    itemRect.sizeDelta = new Vector2(0, 80);
                    itemRect.anchoredPosition = Vector2.zero;
                }

                // LayoutElement 추가 (없으면)
                var layoutElement = item.GetComponent<UnityEngine.UI.LayoutElement>();
                if (layoutElement == null)
                {
                    layoutElement = item.AddComponent<UnityEngine.UI.LayoutElement>();
                }
                layoutElement.minHeight = 80;
                layoutElement.preferredHeight = 80;
                layoutElement.flexibleWidth = 1;

                SetupFollowingItem(item, user);
            }

            // 레이아웃 강제 업데이트
            Canvas.ForceUpdateCanvases();
            UnityEngine.UI.LayoutRebuilder.ForceRebuildLayoutImmediate(followingListContent as RectTransform);
        }
    }

    /// <summary>
    /// 팔로워 아이템 설정 (맞팔로우 버튼 + X 버튼)
    /// </summary>
    private void SetupFollowerItem(GameObject item, FollowUser user)
    {
        // 아바타
        Transform avatarTr = item.transform.Find("Avatar");
        if (avatarTr != null)
        {
            Image avatar = avatarTr.GetComponent<Image>();
            if (avatar != null && !string.IsNullOrEmpty(user.avatar_url))
            {
                StartCoroutine(LoadAvatarImage(user.avatar_url, avatar));
            }
        }

        // 사용자명 (TextArea/Username 또는 직접 Username 경로 지원)
        Transform usernameTr = item.transform.Find("TextArea/Username");
        if (usernameTr == null)
            usernameTr = item.transform.Find("Username"); // 대체 경로
        if (usernameTr != null)
        {
            Text usernameText = usernameTr.GetComponent<Text>();
            if (usernameText != null)
                usernameText.text = user.username;
        }

        // 표시 이름 (지금은 사용자명과 동일하게)
        Transform displayNameTr = item.transform.Find("TextArea/DisplayName");
        if (displayNameTr == null)
            displayNameTr = item.transform.Find("DisplayName"); // 대체 경로
        if (displayNameTr != null)
        {
            Text displayNameText = displayNameTr.GetComponent<Text>();
            if (displayNameText != null)
                displayNameText.text = user.username;
        }

        // 전체 아이템 클릭 - 프로필 열기
        Button itemBtn = item.GetComponent<Button>();
        if (itemBtn != null)
        {
            string userId = user.id;
            string username = user.username;
            itemBtn.onClick.AddListener(() =>
            {
                CloseFollowList();
                ShowProfile(userId);
            });
        }

        // 팔로우/맞팔로우 버튼
        Transform followBtnTr = item.transform.Find("FollowButton");
        if (followBtnTr != null)
        {
            Button followBtn = followBtnTr.GetComponent<Button>();
            Text followBtnText = followBtnTr.Find("Text")?.GetComponent<Text>();

            if (followBtn != null)
            {
                string targetId = user.id;

                // 내가 상대방을 이미 팔로우하는지 + 상대방이 나를 팔로우하는지 양방향 확인
                string myId = LoginManager.Instance?.CurrentUser?.id;
                if (!string.IsNullOrEmpty(myId))
                {
                    StartCoroutine(CheckIsFollowing(myId, targetId, (iFollowThem) =>
                    {
                        StartCoroutine(CheckIsFollowing(targetId, myId, (theyFollowMe) =>
                        {
                            if (followBtnText != null)
                            {
                                if (iFollowThem)
                                    followBtnText.text = GetLocalizedText("following");
                                else if (theyFollowMe)
                                    followBtnText.text = GetLocalizedText("follow_back");
                                else
                                    followBtnText.text = GetLocalizedText("follow");
                            }

                            // 버튼 배경색 변경
                            Image btnBg = followBtnTr.GetComponent<Image>();
                            if (btnBg != null)
                            {
                                btnBg.color = iFollowThem ?
                                    new Color(0.25f, 0.25f, 0.28f, 1f) : // 팔로우 중: 회색
                                    new Color(0.35f, 0.45f, 0.95f, 1f);  // 팔로우 전: 파란색
                            }

                            followBtn.onClick.RemoveAllListeners();
                            followBtn.onClick.AddListener(() =>
                            {
                                OnFollowerItemFollowClicked(targetId, followBtnTr, iFollowThem);
                            });
                        }));
                    }));
                }
            }
        }

        // 삭제(X) 버튼 (팔로워 삭제)
        Transform removeBtnTr = item.transform.Find("RemoveButton");
        if (removeBtnTr != null)
        {
            Button removeBtn = removeBtnTr.GetComponent<Button>();
            if (removeBtn != null)
            {
                string targetId = user.id;
                removeBtn.onClick.AddListener(() =>
                {
                    OnRemoveFollowerClicked(targetId, item);
                });
            }
        }
    }

    /// <summary>
    /// 팔로잉 아이템 설정 (메시지 보내기 버튼)
    /// </summary>
    private void SetupFollowingItem(GameObject item, FollowUser user)
    {
        // 아바타
        Transform avatarTr = item.transform.Find("Avatar");
        if (avatarTr != null)
        {
            Image avatar = avatarTr.GetComponent<Image>();
            if (avatar != null && !string.IsNullOrEmpty(user.avatar_url))
            {
                StartCoroutine(LoadAvatarImage(user.avatar_url, avatar));
            }
        }

        // 사용자명 (TextArea/Username 또는 직접 Username 경로 지원)
        Transform usernameTr = item.transform.Find("TextArea/Username");
        if (usernameTr == null)
            usernameTr = item.transform.Find("Username"); // 대체 경로
        if (usernameTr != null)
        {
            Text usernameText = usernameTr.GetComponent<Text>();
            if (usernameText != null)
                usernameText.text = user.username;
        }

        // 표시 이름
        Transform displayNameTr = item.transform.Find("TextArea/DisplayName");
        if (displayNameTr == null)
            displayNameTr = item.transform.Find("DisplayName"); // 대체 경로
        if (displayNameTr != null)
        {
            Text displayNameText = displayNameTr.GetComponent<Text>();
            if (displayNameText != null)
                displayNameText.text = user.username;
        }

        // 전체 아이템 클릭 - 프로필 열기
        Button itemBtn = item.GetComponent<Button>();
        if (itemBtn != null)
        {
            string userId = user.id;
            itemBtn.onClick.AddListener(() =>
            {
                CloseFollowList();
                ShowProfile(userId);
            });
        }

        // 메시지 보내기 버튼
        Transform msgBtnTr = item.transform.Find("MessageButton");
        if (msgBtnTr != null)
        {
            Button msgBtn = msgBtnTr.GetComponent<Button>();
            if (msgBtn != null)
            {
                string oderId = user.id;
                string otherUsername = user.username;
                string otherAvatarUrl = user.avatar_url;

                msgBtn.onClick.AddListener(() =>
                {
                    if (oderId != "3" && !R0926PetGate.Check()) return;   // 반려동물 인증 전 — 메세지는 막고 안내 (우팡 고객센터는 그대로)
                    CloseFollowList();
                    CloseFullProfile();
                    OpenChatRoomWithUser(oderId, otherUsername, otherAvatarUrl);
                });
            }
        }

        // 더보기(...) 버튼
        Transform moreBtnTr = item.transform.Find("MoreButton");
        if (moreBtnTr != null)
        {
            Button moreBtn = moreBtnTr.GetComponent<Button>();
            if (moreBtn != null)
            {
                string targetId = user.id;
                moreBtn.onClick.AddListener(() =>
                {
                    OnFollowingMoreClicked(targetId, item);
                });
            }
        }
    }

    /// <summary>
    /// 팔로워 아이템에서 팔로우/언팔로우 버튼 클릭
    /// </summary>
    private void OnFollowerItemFollowClicked(string targetId, Transform buttonTr, bool wasFollowing)
    {
        string myId = LoginManager.Instance?.CurrentUser?.id;
        if (string.IsNullOrEmpty(myId)) return;

        if (wasFollowing)
        {
            // 언팔로우
            StartCoroutine(UnfollowAndUpdateButton(myId, targetId, buttonTr));
        }
        else
        {
            // 팔로우 (맞팔로우)
            StartCoroutine(FollowAndUpdateButton(myId, targetId, buttonTr));
        }
    }

    private IEnumerator FollowAndUpdateButton(string myId, string targetId, Transform buttonTr)
    {
        string url = $"{BASE_URL}/api/follow";
        string json = $"{{\"follower_id\":\"{myId}\",\"following_id\":\"{targetId}\"}}";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 버튼 UI 업데이트
                Text btnText = buttonTr.Find("Text")?.GetComponent<Text>();
                if (btnText != null)
                    btnText.text = GetLocalizedText("following");

                Image btnBg = buttonTr.GetComponent<Image>();
                if (btnBg != null)
                    btnBg.color = new Color(0.25f, 0.25f, 0.28f, 1f);

                Button btn = buttonTr.GetComponent<Button>();
                if (btn != null)
                {
                    btn.onClick.RemoveAllListeners();
                    btn.onClick.AddListener(() =>
                    {
                        OnFollowerItemFollowClicked(targetId, buttonTr, true);
                    });
                }

            }
        }
    }

    private IEnumerator UnfollowAndUpdateButton(string myId, string targetId, Transform buttonTr)
    {
        string url = $"{BASE_URL}/api/unfollow";
        string json = $"{{\"follower_id\":\"{myId}\",\"following_id\":\"{targetId}\"}}";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 상대방이 나를 팔로우하는지 확인 후 텍스트 결정
                StartCoroutine(CheckIsFollowing(targetId, myId, (theyFollowMe) =>
                {
                    Text btnText = buttonTr.Find("Text")?.GetComponent<Text>();
                    if (btnText != null)
                        btnText.text = theyFollowMe ? GetLocalizedText("follow_back") : GetLocalizedText("follow");

                    Image btnBg = buttonTr.GetComponent<Image>();
                    if (btnBg != null)
                        btnBg.color = new Color(0.35f, 0.45f, 0.95f, 1f);

                    Button btn = buttonTr.GetComponent<Button>();
                    if (btn != null)
                    {
                        btn.onClick.RemoveAllListeners();
                        btn.onClick.AddListener(() =>
                        {
                            OnFollowerItemFollowClicked(targetId, buttonTr, false);
                        });
                    }
                }));
            }
        }
    }

    /// <summary>
    /// 팔로워 삭제 (X 버튼)
    /// </summary>
    private void OnRemoveFollowerClicked(string followerId, GameObject itemObj)
    {
        // 팔로워 삭제 = 상대방이 나를 팔로우하는 것을 취소
        // 실제로는 서버 API가 필요하지만, 일단 UI에서만 제거

        // UI에서 제거
        Destroy(itemObj);

        // TODO: 서버 API 호출 (remove_follower 등)
    }

    /// <summary>
    /// 팔로잉 더보기(...) 버튼 클릭
    /// </summary>
    private void OnFollowingMoreClicked(string userId, GameObject itemObj)
    {
        // TODO: 팝업 메뉴 표시 (언팔로우, 프로필 보기 등)
    }

    /// <summary>
    /// 지정된 사용자와의 ChatRoom 열기
    /// </summary>
    private void OpenChatRoomWithUser(string oderId, string username, string avatarUrl)
    {
        if (MessagePanelManager.Instance != null)
        {
            MessagePanelManager.Instance.OpenChatRoom(oderId, username, avatarUrl);
        }
    }

    public void CloseFollowList()
    {
        if (followListPanel != null)
            followListPanel.SetActive(false);

        // 검색어 초기화
        if (followListSearchInput != null)
            followListSearchInput.text = "";

        // 캐시된 목록 초기화
        currentFollowersList = null;
        currentFollowingList = null;

        // 프로필 패널로 돌아가기 (저장된 프로필이 있으면)
        if (profileToReturnTo != null)
        {
            ShowProfilePanel(profileToReturnTo);
            profileToReturnTo = null;
        }
    }


    #endregion

    #region API Calls

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 없이 남의 프로필 (아이디 → 프로필, null 이면 받기 실패)</summary>
    public static Func<string, ProfileData> EditorProfile;
#endif

    private IEnumerator FetchProfile(string userId, Action<ProfileData> callback)
    {
#if UNITY_EDITOR
        if (EditorProfile != null) { yield return null; callback(EditorProfile(userId)); yield break; }
#endif
        // 캐시 방지를 위해 타임스탬프 추가
        string timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
        string url = $"{BASE_URL}/api/user/profile?user_id={userId}&_t={timestamp}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            ProfileData profile = null;

            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    string responseText = request.downloadHandler.text;
                    profile = JsonUtility.FromJson<ProfileData>(responseText);
                }
                catch (Exception e)
                {
                    Debug.LogError($"[ProfileManager] Parse error: {e.Message}");
                }
            }
            else
            {
                Debug.LogWarning($"[ProfileManager] FetchProfile 실패: error={request.error}");
            }

            callback?.Invoke(profile);
        }
    }

    /// <summary>
    /// 유저이름 기반으로 일관된 아바타 색상 생성
    /// </summary>
    private Color GetAvatarColorFromName(string username)
    {
        if (string.IsNullOrEmpty(username))
            return new Color(0.5f, 0.5f, 0.6f, 1f); // 기본 회색

        // 유저이름 해시값으로 색상 생성 (같은 이름은 항상 같은 색상)
        int hash = username.GetHashCode();

        // 파스텔 톤 색상 (채도 낮게, 밝기 높게)
        float hue = Mathf.Abs(hash % 360) / 360f;
        float saturation = 0.4f + (Mathf.Abs((hash >> 8) % 30) / 100f); // 0.4 ~ 0.7
        float value = 0.7f + (Mathf.Abs((hash >> 16) % 20) / 100f);      // 0.7 ~ 0.9

        return Color.HSVToRGB(hue, saturation, value);
    }

    private IEnumerator LoadAvatarImage(string url, Image targetImage)
    {
        // URL이 비어있거나 null이면 기본 아바타 사용
        if (string.IsNullOrEmpty(url) || targetImage == null)
        {
            if (targetImage != null && defaultAvatarSprite != null)
                targetImage.sprite = defaultAvatarSprite;
            yield break;
        }

        // 상대 경로를 절대 경로로 변환
        string fullUrl = url;
        if (!url.StartsWith("http"))
        {
            fullUrl = BASE_URL + (url.StartsWith("/") ? url : "/" + url);
        }

        // 캐시 확인
        if (avatarCache.TryGetValue(fullUrl, out Sprite cached))
        {
            if (targetImage != null)
            {
                targetImage.sprite = cached;
            }
            yield break;
        }

        using (UnityWebRequest request = AvatarRequest(fullUrl))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture != null && targetImage != null)
                {
                    Sprite sprite = Sprite.Create(texture,
                        new Rect(0, 0, texture.width, texture.height),
                        new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

                    avatarCache[fullUrl] = sprite;
                    targetImage.sprite = sprite;
                }
            }
            else
            {
                Debug.LogWarning($"[ProfileManager] 아바타 로드 실패: {request.error}");
                if (targetImage != null && defaultAvatarSprite != null)
                    targetImage.sprite = defaultAvatarSprite;
            }
        }
    }

    /// <summary>
    /// 아바타 캐시 클리어 (프로필 업데이트 후 새로고침용)
    /// </summary>
    public void ClearAvatarCache()
    {
        avatarCache.Clear();
        userAvatarCache.Clear();
    }

    /// <summary>
    /// 특정 유저의 아바타 캐시만 제거 (프로필 업데이트 후)
    /// </summary>
    public void ClearAvatarCacheForUser(string userId)
    {
        if (!string.IsNullOrEmpty(userId))
            userAvatarCache.Remove(userId);
    }

    // ============================================================
    // Public API - 모든 매니저에서 호출
    // ============================================================

    /// <summary>
    /// 중앙화된 아바타 로드 (모든 매니저에서 호출)
    /// - userId 기반 캐시 / 쉬머 로딩 효과 / 버전 카운터로 stale 결과 방지
    /// </summary>
    public static void LoadAvatarAsync(
        string userId,
        string avatarUrl,
        Image targetImage,
        string username = null,
        System.Action<Texture2D> onTextureLoaded = null)
    {
        if (Instance == null || targetImage == null) return;
        Instance.StartCoroutine(Instance.LoadAvatarAsyncCoroutine(
            userId, avatarUrl, targetImage, username, onTextureLoaded));
    }

    /// <summary>
    /// 원형 마스크 구조 + 아바타 로드 (DM, Follow 등에서 사용)
    /// </summary>
    public static void LoadAvatarWithMaskAsync(
        string userId,
        string avatarUrl,
        Transform avatarContainer,
        string username = null)
    {
        if (Instance == null || avatarContainer == null) return;

        Image targetImage = Instance.EnsureCircularAvatarStructure(avatarContainer);
        if (targetImage == null) return;

        LoadAvatarAsync(userId, avatarUrl, targetImage, username);
    }

    /// <summary>
    /// 정해진 그림을 원형 아바타로 — 우팡(WOOPANG) 공식 계정은 앱 아이콘 (12-07 대표님 「우팡앱의 경우 사진이 아예 발생않는데 이거 우팡앱 파비콘 사용하면 돼」).
    /// 줄을 다시 쓰는 목록에서 이 칸이 받던 다른 사람 사진이 늦게 와서 덮지 않게 받기 차례를 넘긴다. 그림에 빛이 이미 있어 왼쪽 위 빛은 끈다
    /// </summary>
    public static void ShowFixedAvatar(Transform avatarContainer, Sprite sprite)
    {
        if (Instance == null || avatarContainer == null || sprite == null) return;
        Image img = Instance.EnsureCircularAvatarStructure(avatarContainer);
        if (img == null) return;
        int id = img.GetInstanceID();
        var versions = Instance.avatarRequestVersions;
        versions[id] = (versions.TryGetValue(id, out int v) ? v : 0) + 1;
        Instance.StopShimmer(id);
        img.sprite = sprite;
        img.color = Color.white;
        R0926AvatarGloss.Put(img, false);
    }

    /// <summary>
    /// 유저네임 기반 그라데이션 원형 아바타 Sprite 생성 (중앙화)
    /// </summary>
    public static Sprite GenerateDefaultAvatarSprite(string username, int size = 128)
    {
        Texture2D tex = GenerateAvatarTextureInternal(username, size);
        return Sprite.Create(tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    /// <summary>
    /// 아바타를 밉맵과 함께 받는다 — 큰 사진을 프로필 원(333)처럼 작게 그릴 때 밉맵이 없으면 자글자글하게 깨져 보였다
    /// </summary>
    public static UnityWebRequest AvatarRequest(string url)
    {
        var p = DownloadedTextureParams.Default;
        p.mipmapChain = true;
        p.readable = false;
        return new UnityWebRequest(url, UnityWebRequest.kHttpVerbGET, new DownloadHandlerTexture(p), null);
    }

    // ============================================================
    // Internal Implementation
    // ============================================================

    private IEnumerator LoadAvatarAsyncCoroutine(
        string userId,
        string avatarUrl,
        Image targetImage,
        string username,
        System.Action<Texture2D> onTextureLoaded)
    {
        if (targetImage == null) yield break;
        R0926AvatarGloss.Put(targetImage);   // 왼쪽 위 빛 (12-06)

        int imageId = targetImage.GetInstanceID();

        // 1. 버전 카운터 증가 (이전 요청 무효화)
        if (!avatarRequestVersions.ContainsKey(imageId))
            avatarRequestVersions[imageId] = 0;
        int thisVersion = ++avatarRequestVersions[imageId];

        string fullUrl = ResolveFullUrl(avatarUrl);
        Sprite cached = null;

        // 2. 주소 없이 불렸으면 — 전에 받아 둔 그 사람 사진
        if (string.IsNullOrEmpty(fullUrl) && !string.IsNullOrEmpty(userId) && userAvatarCache.TryGetValue(userId, out cached) && cached != null)
        {
            ApplyAvatar(imageId, thisVersion, targetImage, cached);
            yield break;
        }

        // 3. URL 캐시 확인 (주소가 있으면 주소가 우선 — 사진을 바꾼 사람)
        if (!string.IsNullOrEmpty(fullUrl) && avatarCache.TryGetValue(fullUrl, out cached) && cached != null)
        {
            if (!string.IsNullOrEmpty(userId))
                userAvatarCache[userId] = cached;
            ApplyAvatar(imageId, thisVersion, targetImage, cached);
            yield break;
        }

        // 4. URL이 없으면 기본 아바타 (사진 칸에는 넣지 않는다)
        if (string.IsNullOrEmpty(fullUrl))
        {
            ApplyAvatar(imageId, thisVersion, targetImage, DefaultAvatarFor(username));
            yield break;
        }

        // 5. 쉬머 시작
        StartShimmer(imageId, targetImage);

        // 같은 사진을 이미 받는 중이면 그걸 기다려 같이 쓴다 (20초 넘게 안 끝나면 따로 받는다)
        while (avatarDownloading.TryGetValue(fullUrl, out float started) && Time.realtimeSinceStartup - started < 20f)
            yield return null;
        if (avatarCache.TryGetValue(fullUrl, out cached) && cached != null)
        {
            if (!string.IsNullOrEmpty(userId))
                userAvatarCache[userId] = cached;
            ApplyAvatar(imageId, thisVersion, targetImage, cached);
            yield break;
        }

        // 6. 다운로드
        avatarDownloading[fullUrl] = Time.realtimeSinceStartup;
        using (UnityWebRequest request = AvatarRequest(fullUrl))
        {
            yield return request.SendWebRequest();
            avatarDownloading.Remove(fullUrl);

            Texture2D texture = request.result == UnityWebRequest.Result.Success ? DownloadHandlerTexture.GetContent(request) : null;
            if (texture != null)
            {
                // 이 그림이 사라졌거나 다른 요청에 밀렸어도 받은 사진은 캐시에 둔다 (기다리던 다른 칸들이 쓴다)
                Sprite sprite = Sprite.Create(texture,
                    new Rect(0, 0, texture.width, texture.height),
                    new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);

                avatarCache[fullUrl] = sprite;
                if (!string.IsNullOrEmpty(userId))
                    userAvatarCache[userId] = sprite;

                if (IsCurrentVersion(imageId, thisVersion) && targetImage != null)
                {
                    StopShimmer(imageId);
                    targetImage.sprite = sprite;
                    targetImage.color = Color.white;
                    onTextureLoaded?.Invoke(texture);
                }
            }
            else
            {
                ApplyAvatar(imageId, thisVersion, targetImage, DefaultAvatarFor(username));
            }
        }
    }

    private void ApplyAvatar(int imageId, int version, Image targetImage, Sprite sprite)
    {
        if (!IsCurrentVersion(imageId, version) || targetImage == null) return;
        StopShimmer(imageId);
        if (sprite == null) return;
        targetImage.sprite = sprite;
        targetImage.color = Color.white;
    }

    /// <summary>이름으로 만든 기본 그림 — 이름마다 한 장만 만든다 (부를 때마다 새 텍스처를 만들면 목록을 열 때마다 쌓였다)</summary>
    private Sprite DefaultAvatarFor(string username)
    {
        if (string.IsNullOrEmpty(username)) return defaultAvatarSprite;
        if (!defaultAvatarByName.TryGetValue(username, out Sprite s) || s == null)
            defaultAvatarByName[username] = s = GenerateDefaultAvatarSprite(username);
        return s;
    }

    private bool IsCurrentVersion(int imageId, int version)
    {
        return avatarRequestVersions.TryGetValue(imageId, out int current) && current == version;
    }

    private string ResolveFullUrl(string url)
    {
        if (string.IsNullOrEmpty(url)) return null;
        if (url.StartsWith("http")) return url;
        return BASE_URL + (url.StartsWith("/") ? url : "/" + url);
    }

    // ============================================================
    // Shimmer System
    // ============================================================

    private void StartShimmer(int imageId, Image targetImage)
    {
        StopShimmer(imageId);
        targetImage.sprite = null;
        Coroutine shimmer = StartCoroutine(ShimmerCoroutine(imageId, targetImage));
        activeShimmerCoroutines[imageId] = shimmer;
    }

    private void StopShimmer(int imageId)
    {
        if (activeShimmerCoroutines.TryGetValue(imageId, out Coroutine coroutine))
        {
            if (coroutine != null)
                StopCoroutine(coroutine);
            activeShimmerCoroutines.Remove(imageId);
        }
    }

    private IEnumerator ShimmerCoroutine(int imageId, Image targetImage)
    {
        if (targetImage == null) yield break;

        float elapsed = 0f;

        while (targetImage != null)
        {
            elapsed += Time.deltaTime;
            float t = (Mathf.Sin(elapsed * Mathf.PI * 2f / shimmerCycleDuration) + 1f) / 2f;
            float alpha = Mathf.Lerp(shimmerMinAlpha, shimmerMaxAlpha, t);

            Color c = shimmerBaseColor;
            c.a = alpha;
            targetImage.color = c;

            yield return null;
        }
    }

    // ============================================================
    // Circular Avatar Structure (중앙화)
    // ============================================================

    /// <summary>
    /// 원형 마스크 구조 설정 (Mask + AvatarImage 자식)
    /// MessagePanelManager, FollowManager 공용
    /// </summary>
    public Image EnsureCircularAvatarStructure(Transform avatarContainer)
    {
        if (avatarContainer == null) return null;

        Image containerImage = avatarContainer.GetComponent<Image>();
        if (containerImage == null) containerImage = avatarContainer.gameObject.AddComponent<Image>();
        // 자르는 원 — 비었거나 Unity 기본 Knob 이면 큰 원 그림(avatarCircle)으로 바꾼다 (12-07 — 말풍선 · 알림 · 목록 사진이 계단졌다)
        if (containerImage.sprite == null || (avatarCircle != null && containerImage.sprite.name == "Knob"))
        {
            containerImage.sprite = avatarCircle != null ? avatarCircle : Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");
            containerImage.type = Image.Type.Simple;
            containerImage.preserveAspect = true;
        }

        Mask mask = avatarContainer.GetComponent<Mask>();
        if (mask == null)
        {
            mask = avatarContainer.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
        }

        Transform avatarImageTransform = avatarContainer.Find("AvatarImage");
        if (avatarImageTransform == null)
        {
            GameObject avatarImageObj = new GameObject("AvatarImage");
            avatarImageObj.transform.SetParent(avatarContainer, false);
            avatarImageObj.layer = 5;

            RectTransform avatarImageRect = avatarImageObj.AddComponent<RectTransform>();
            avatarImageRect.anchorMin = Vector2.zero;
            avatarImageRect.anchorMax = Vector2.one;
            avatarImageRect.offsetMin = Vector2.zero;
            avatarImageRect.offsetMax = Vector2.zero;

            Image avatarImage = avatarImageObj.AddComponent<Image>();
            avatarImage.color = Color.white;
            avatarImage.raycastTarget = false;

            return avatarImage;
        }

        Image existingImage = avatarImageTransform.GetComponent<Image>();
        if (existingImage == null)
        {
            existingImage = avatarImageTransform.gameObject.AddComponent<Image>();
            existingImage.raycastTarget = false;
        }

        return existingImage;
    }

    // ============================================================
    // Default Avatar Generation (중앙화)
    // ============================================================

    private static Texture2D GenerateAvatarTextureInternal(string username, int size)
    {
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Bilinear;

        int hash = string.IsNullOrEmpty(username) ? 0 : username.GetHashCode();
        float hue1 = Mathf.Abs(hash % 360) / 360f;
        float hue2 = (hue1 + 0.15f) % 1f;
        Color color1 = Color.HSVToRGB(hue1, 0.5f, 0.9f);
        Color color2 = Color.HSVToRGB(hue2, 0.4f, 0.75f);

        float center = size / 2f;
        float radius = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);

                if (dist <= radius)
                {
                    float t = ((float)x + y) / (size * 2f);
                    Color c = Color.Lerp(color1, color2, t);

                    if (dist > radius - 1.5f)
                        c.a = Mathf.Clamp01((radius - dist) / 1.5f);

                    tex.SetPixel(x, y, c);
                }
                else
                {
                    tex.SetPixel(x, y, Color.clear);
                }
            }
        }

        tex.Apply();
        return tex;
    }

    #endregion

    #region Conditional UI Setup

    /// <summary>
    /// 본인/타인 프로필 여부에 따른 조건부 UI 설정
    /// - 본인: 팔로우 버튼 숨김, SNS 아이콘 표시, "프로필 편집" 버튼
    /// - 타인: 팔로우 버튼 표시, SNS 아이콘 표시 (등록된 경우), "DM 보내기" 버튼
    /// </summary>
    private void SetupConditionalUI()
    {
        bool isGuest = LoginManager.Instance?.IsGuest ?? true;
        if (shareLink != null) shareLink.Refresh(isMyProfile, currentProfile != null ? currentProfile.id : null);   // 남의 프로필도 공유 · X 왼쪽 위 (12-09)
        RefreshPet();

        if (isMyProfile)
        {
            // === 내 프로필 ===
            // 팔로우 버튼 숨김
            if (followButton != null)
                followButton.gameObject.SetActive(false);
            if (followedButton != null)
                followedButton.gameObject.SetActive(false);
            if (messageButton != null)
                messageButton.gameObject.SetActive(false);

            // SNS 아이콘 표시 - 내 프로필: FollowButton 위치에 배치
            SetupSnsIcons(currentProfile, useFollowButtonPosition: true);

            // "프로필 편집" 버튼 표시
            if (editProfileButton != null)
            {
                editProfileButton.gameObject.SetActive(true);
                if (editProfileButtonText != null)
                    editProfileButtonText.text = GetLocalizedText("edit_profile");
            }

            // 로그아웃 버튼 표시 (내 프로필에서만) — 글자는 앱 언어로 (10-21 전엔 씬의 '로그아웃' 그대로)
            if (logoutButton != null)
            {
                logoutButton.gameObject.SetActive(true);
                Text logoutText = logoutButton.GetComponentInChildren<Text>(true);
                if (logoutText != null) logoutText.text = GetLocalizedText("logout");
            }
            if (screenRecordButton != null) screenRecordButton.gameObject.SetActive(true);
        }
        else
        {
            // === 다른 사람 프로필 ===
            // 팔로우 버튼은 UpdateFollowButtonState 가 팔로우 여부를 받은 뒤에 맞는 쪽만 켠다 (게스트는 계속 숨김)
            if (followButton != null)
            {
                // 받기 전엔 둘 다 숨김 — 예전엔 '팔로우'부터 보여 줘, 이미 팔로우한 사람 프로필도 '팔로우' → '팔로잉'으로 깜빡였고
                // 그 사이에 누르면 오히려 팔로우가 끊겼다 (누르면 서버 상태를 뒤집는다)
                followButton.gameObject.SetActive(false);
                if (followedButton != null)
                    followedButton.gameObject.SetActive(false);
                if (messageButton != null)
                    messageButton.gameObject.SetActive(false);

                if (!isGuest)
                {
                    UpdateFollowButtonState();
                }
            }

            // "프로필 편집" 버튼 숨김 (타인 프로필)
            if (editProfileButton != null)
                editProfileButton.gameObject.SetActive(false);

            // 로그아웃 · 화면녹화 버튼 숨김 (타인 프로필)
            if (logoutButton != null)
                logoutButton.gameObject.SetActive(false);
            if (screenRecordButton != null)
                screenRecordButton.gameObject.SetActive(false);

            // SNS 아이콘 표시 - 타인 프로필: EditProfileButton 위치에 배치
            SetupSnsIcons(currentProfile, useFollowButtonPosition: false);
        }
    }

    /// <summary>
    /// SNS 아이콘 설정 (등록된 SNS만 표시)
    /// Inspector에서 연결 안 되어 있으면 동적 생성
    /// </summary>
    /// <param name="profile">프로필 데이터</param>
    /// <param name="useFollowButtonPosition">true: FollowButton 위치 (내 프로필), false: EditProfileButton 위치 (타인 프로필)</param>
    private void SetupSnsIcons(ProfileData profile, bool useFollowButtonPosition = true)
    {
        if (profile == null) return;

        // 프로필 데이터에서 SNS 정보 확인
        string instagramId = profile.instagram_id;
        string xId = profile.x_id;
        string facebookId = profile.facebook_id;
        string linkedinId = profile.linkedin_id;

        bool hasInstagram = !string.IsNullOrEmpty(instagramId);
        bool hasX = !string.IsNullOrEmpty(xId);
        bool hasFacebook = !string.IsNullOrEmpty(facebookId);
        bool hasLinkedIn = !string.IsNullOrEmpty(linkedinId);

        bool hasAnySns = hasInstagram || hasX || hasFacebook || hasLinkedIn;

        if (!hasAnySns)
        {
            // SNS 없으면 컨테이너 숨기기
            if (snsIconsContainer != null)
                snsIconsContainer.SetActive(false);
            return;
        }

        // SNS 컨테이너가 없으면 동적 생성
        if (snsIconsContainer == null)
        {
            CreateSnsIconsContainer();
        }

        if (snsIconsContainer != null)
        {
            snsIconsContainer.SetActive(true);

            // SNS 컨테이너 위치 설정
            RectTransform containerRect = snsIconsContainer.GetComponent<RectTransform>();
            if (containerRect != null)
            {
                if (useFollowButtonPosition)
                {
                    // 내 프로필: FollowButton 위치 (y=-300)
                    if (followButton != null)
                    {
                        RectTransform followRect = followButton.GetComponent<RectTransform>();
                        if (followRect != null)
                            containerRect.anchoredPosition = followRect.anchoredPosition;
                    }
                    else
                    {
                        containerRect.anchoredPosition = new Vector2(0, -300f);
                    }
                }
                else
                {
                    // 타인 프로필: EditProfileButton 위치 (y=-440)
                    if (editProfileButton != null)
                    {
                        RectTransform editRect = editProfileButton.GetComponent<RectTransform>();
                        if (editRect != null)
                            containerRect.anchoredPosition = editRect.anchoredPosition;
                    }
                    else
                    {
                        containerRect.anchoredPosition = new Vector2(0, -440f);
                    }
                }
            }

            // Instagram 버튼
            if (instagramButton != null)
            {
                instagramButton.gameObject.SetActive(hasInstagram);
            }
            else if (hasInstagram)
            {
                instagramButton = CreateSnsIconButton("Instagram", new Color(0.88f, 0.19f, 0.42f), 0);
            }

            // X (Twitter) 버튼
            if (xButton != null)
            {
                xButton.gameObject.SetActive(hasX);
            }
            else if (hasX)
            {
                xButton = CreateSnsIconButton("X", Color.black, 1);
            }

            // Facebook 버튼
            if (facebookButton != null)
            {
                facebookButton.gameObject.SetActive(hasFacebook);
            }
            else if (hasFacebook)
            {
                facebookButton = CreateSnsIconButton("Facebook", new Color(0.23f, 0.35f, 0.60f), 2);
            }

            // LinkedIn 버튼
            if (linkedinButton != null)
            {
                linkedinButton.gameObject.SetActive(hasLinkedIn);
            }
            else if (hasLinkedIn)
            {
                linkedinButton = CreateSnsIconButton("LinkedIn", new Color(0.04f, 0.40f, 0.76f), 3);
            }
        }
    }

    /// <summary>
    /// SNS 아이콘 컨테이너 동적 생성
    /// FullProfilePanel > Content 아래에 생성
    /// </summary>
    private void CreateSnsIconsContainer()
    {
        // 참조할 부모 찾기 (FullProfilePanel > Content)
        Transform containerParent = GetSnsContainerParent();

        if (containerParent == null)
        {
            return;
        }

        // 기본 위치 (snsContainerYPositionMine과 snsContainerYPositionOther 사이)
        Vector2 referencePosition = new Vector2(0, (snsContainerYPositionMine + snsContainerYPositionOther) / 2f);

        // 컨테이너 생성
        GameObject containerObj = new GameObject("SnsIconsContainer");
        containerObj.transform.SetParent(containerParent, false);

        RectTransform containerRect = containerObj.AddComponent<RectTransform>();
        containerRect.anchorMin = new Vector2(0.5f, 0.5f);
        containerRect.anchorMax = new Vector2(0.5f, 0.5f);
        containerRect.pivot = new Vector2(0.5f, 0.5f);
        containerRect.sizeDelta = new Vector2(200f, snsIconSize.y + 10f);
        containerRect.anchoredPosition = referencePosition;

        // HorizontalLayoutGroup 추가
        HorizontalLayoutGroup hlg = containerObj.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = snsIconSpacing;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        snsIconsContainer = containerObj;
    }

    /// <summary>
    /// SNS 컨테이너 부모 찾기
    /// </summary>
    private Transform GetSnsContainerParent()
    {
        // 1. FullProfilePanel > Content 찾기
        if (fullProfilePanel != null)
        {
            Transform content = fullProfilePanel.transform.Find("Content");
            if (content != null)
            {
                return content;
            }
        }

        // 2. Content 못 찾으면 followButton/editProfileButton의 부모 사용
        if (followButton != null)
        {
            return followButton.transform.parent;
        }
        else if (editProfileButton != null)
        {
            return editProfileButton.transform.parent;
        }
        else if (fullProfilePanel != null)
        {
            return fullProfilePanel.transform;
        }

        return null;
    }

    /// <summary>
    /// SNS 아이콘 버튼 동적 생성
    /// Resources에서 아이콘 로드하여 생성
    /// </summary>
    private Button CreateSnsIconButton(string snsName, Color bgColor, int index)
    {
        if (snsIconsContainer == null) return null;

        // 동적 생성
        GameObject newBtnObj = new GameObject($"{snsName}Button");
        newBtnObj.transform.SetParent(snsIconsContainer.transform, false);

        RectTransform btnRect = newBtnObj.AddComponent<RectTransform>();
        btnRect.sizeDelta = snsIconSize;

        // LayoutElement 추가
        LayoutElement layout = newBtnObj.AddComponent<LayoutElement>();
        layout.preferredWidth = snsIconSize.x;
        layout.preferredHeight = snsIconSize.y;

        // 배경 이미지
        Image btnImage = newBtnObj.AddComponent<Image>();

        // Resources에서 아이콘 로드
        string iconPath = $"SNS/{snsName.ToLower()}_icon";
        Sprite iconSprite = Resources.Load<Sprite>(iconPath);

        if (iconSprite != null)
        {
            btnImage.sprite = iconSprite;
            btnImage.color = Color.white;
        }
        else
        {
            // 폴백: 색상 배경 + 텍스트
            btnImage.color = bgColor;
            CreateFallbackLabel(btnImage.transform, snsName);
        }

        // 버튼 컴포넌트
        Button newBtn = newBtnObj.AddComponent<Button>();
        newBtn.targetGraphic = btnImage;

        // 클릭 이벤트 연결
        switch (snsName)
        {
            case "Instagram":
                newBtn.onClick.AddListener(OnInstagramClicked);
                break;
            case "X":
                newBtn.onClick.AddListener(OnXClicked);
                break;
            case "Facebook":
                newBtn.onClick.AddListener(OnFacebookClicked);
                break;
            case "LinkedIn":
                newBtn.onClick.AddListener(OnLinkedInClicked);
                break;
        }

        return newBtn;
    }

    /// <summary>
    /// 아이콘 로드 실패 시 텍스트 라벨 생성
    /// </summary>
    private void CreateFallbackLabel(Transform parent, string snsName)
    {
        GameObject textObj = new GameObject("Label");
        textObj.transform.SetParent(parent, false);

        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        Text label = textObj.AddComponent<Text>();
        label.text = snsName == "Instagram" ? "IG" : snsName == "X" ? "X" : snsName == "LinkedIn" ? "in" : "FB";
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 18;
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        label.alignment = TextAnchor.MiddleCenter;
    }

    #endregion

    #region SNS Button Handlers

    private void OnInstagramClicked()
    {
        if (currentProfile == null || string.IsNullOrEmpty(currentProfile.instagram_id)) return;

        string instagramUrl = $"https://www.instagram.com/{currentProfile.instagram_id}";
        Application.OpenURL(instagramUrl);
    }

    private void OnXClicked()
    {
        if (currentProfile == null || string.IsNullOrEmpty(currentProfile.x_id)) return;

        string xUrl = $"https://x.com/{currentProfile.x_id}";
        Application.OpenURL(xUrl);
    }

    private void OnFacebookClicked()
    {
        if (currentProfile == null || string.IsNullOrEmpty(currentProfile.facebook_id)) return;

        string facebookUrl = $"https://www.facebook.com/{currentProfile.facebook_id}";
        Application.OpenURL(facebookUrl);
    }

    private void OnLinkedInClicked()
    {
        string handle = currentProfile != null ? LinkedInHandle(currentProfile.linkedin_id) : "";
        if (handle.Length == 0) return;
        Application.OpenURL(LinkedInUrl(handle));
    }

    private static readonly System.Text.RegularExpressions.Regex LinkedInPath =
        new System.Text.RegularExpressions.Regex(@"linkedin\.com/(?:in|pub)/([^/?#]*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    /// <summary>링크드인 칸 — 프로필 주소를 통째로 붙여 넣어도 linkedin.com/in/ 뒤의 아이디만 (서버 _linkedin_handle 과 같은 셈)</summary>
    public static string LinkedInHandle(string value)
    {
        string v = (value ?? "").Trim().TrimStart('@');
        var m = LinkedInPath.Match(v);
        if (m.Success) v = m.Groups[1].Value;
        return Uri.UnescapeDataString(v).Trim().Trim('/');
    }

    public static string LinkedInUrl(string handle) => "https://www.linkedin.com/in/" + Uri.EscapeDataString(handle);

    #endregion

    #region Avatar Visibility Toggle

    /// <summary>
    /// 아바타 클릭 시
    /// - 내 프로필: 공개상태 변경
    /// - 다른 사람 프로필: DM 열기
    /// </summary>
    private void OnAvatarClicked()
    {
        if (isMyProfile)
        {
            // 내 프로필: 공개상태 순환
            ToggleVisibilityMode();
        }
        else
        {
            // 다른 사람 프로필: DM 열기
            OpenDMWithUser();
        }
    }

    /// <summary>
    /// 공개상태 순환 변경 (전체 -> 팔로잉에게만 -> 비공개 -> 전체)
    /// </summary>
    private void ToggleVisibilityMode()
    {
        LocationVisibilityMode currentMode = LocationVisibilityMode.Public;
        if (P2PManager.Instance != null)
        {
            currentMode = P2PManager.Instance.GetLocationVisibility();
        }

        LocationVisibilityMode newMode;
        switch (currentMode)
        {
            case LocationVisibilityMode.Public:
                newMode = LocationVisibilityMode.FollowingOnly;
                break;
            case LocationVisibilityMode.FollowingOnly:
                newMode = LocationVisibilityMode.Private;
                break;
            default:
                newMode = LocationVisibilityMode.Public;
                break;
        }

        // P2PManager에 새 모드 설정
        if (P2PManager.Instance != null)
        {
            P2PManager.Instance.SetLocationVisibility(newMode);
        }

        // UI 업데이트
        UpdateVisibilityStatusText(newMode);
        UpdateAvatarOutlineColor(newMode);
    }

    /// <summary>
    /// 공개상태 텍스트 업데이트
    /// </summary>
    private void UpdateVisibilityStatusText(LocationVisibilityMode mode)
    {
        if (visibilityStatusText == null) return;

        string statusText;
        Color textColor;

        switch (mode)
        {
            case LocationVisibilityMode.Public:
                statusText = GetLocalizedVisibilityText("public");
                textColor = PUBLIC_OUTLINE_COLOR; // 핑크 (테두리 색상과 동일)
                break;
            case LocationVisibilityMode.FollowingOnly:
                statusText = GetLocalizedVisibilityText("followingonly");
                textColor = FOLLOWING_ONLY_OUTLINE_COLOR; // 노란색
                break;
            default: // Private
                statusText = GetLocalizedVisibilityText("private");
                textColor = PRIVATE_OUTLINE_COLOR; // 회색
                break;
        }

        visibilityStatusText.text = statusText;
        visibilityStatusText.color = textColor;
    }

    /// <summary>
    /// 아바타 테두리 색상 업데이트 (FullProfile + MiniProfile)
    /// </summary>
    private void UpdateAvatarOutlineColor(LocationVisibilityMode mode)
    {
        Color outlineColor;

        switch (mode)
        {
            case LocationVisibilityMode.Public:
                outlineColor = PUBLIC_OUTLINE_COLOR; // 핑크 #e95383
                break;
            case LocationVisibilityMode.FollowingOnly:
                outlineColor = FOLLOWING_ONLY_OUTLINE_COLOR; // 노란색 #FFD700
                break;
            default: // Private
                outlineColor = PRIVATE_OUTLINE_COLOR; // 회색 #808080
                break;
        }

        // FullProfile 아바타 테두리
        if (avatarOutlineImage != null)
        {
            avatarOutlineImage.color = outlineColor;
        }

        // MiniProfile 아바타 테두리
        if (miniAvatarOutlineImage != null)
        {
            miniAvatarOutlineImage.color = outlineColor;
        }
    }

    /// <summary>
    /// 공개상태 텍스트 다국어 지원
    /// </summary>
    private string GetLocalizedVisibilityText(string mode)
    {
        string lang = GetCurrentLanguageCode();

        switch (mode)
        {
            case "public":
                switch (lang)
                {
                    case "ko": return "내 위치공개 : 전체";
                    case "ja": return "位置公開 : 全員";
                    case "zh": return "位置公开 : 全部";
                    case "es": return "Mi Ubicación : Público";
                    default: return "My Location : Public";
                }
            case "followingonly":
                switch (lang)
                {
                    case "ko": return "내 위치공개 : 팔로잉에게만";
                    case "ja": return "位置公開 : フォロー中のみ";
                    case "zh": return "位置公开 : 仅关注者";
                    case "es": return "Mi Ubicación : Solo Siguiendo";
                    default: return "My Location : Following Only";
                }
            case "private":
                switch (lang)
                {
                    case "ko": return "내 위치공개 : 비공개";
                    case "ja": return "位置公開 : 非公開";
                    case "zh": return "位置公开 : 私密";
                    case "es": return "Mi Ubicación : Privado";
                    default: return "My Location : Private";
                }
            default:
                return mode;
        }
    }

    /// <summary>
    /// 프로필 패널 열 때 공개상태 UI 초기화
    /// </summary>
    private void InitializeVisibilityUI()
    {
        // 내 프로필일 때만 공개상태 텍스트 표시
        if (visibilityStatusText != null)
        {
            visibilityStatusText.gameObject.SetActive(isMyProfile);
        }

        if (isMyProfile && P2PManager.Instance != null)
        {
            LocationVisibilityMode currentMode = P2PManager.Instance.GetLocationVisibility();
            UpdateVisibilityStatusText(currentMode);
            UpdateAvatarOutlineColor(currentMode);
        }
    }

    /// <summary>
    /// 미니 프로필 초기화 시 아웃라인 색상도 업데이트
    /// </summary>
    public void RefreshMiniProfileOutline()
    {
        if (P2PManager.Instance != null && miniAvatarOutlineImage != null)
        {
            LocationVisibilityMode currentMode = P2PManager.Instance.GetLocationVisibility();
            UpdateAvatarOutlineColor(currentMode);
        }
    }

    #endregion

    #region DM Integration

    /// <summary>
    /// 현재 프로필 유저에게 DM 열기
    /// </summary>
    private void OpenDMWithUser()
    {
        if (currentProfile == null || isMyProfile) return;

        if (LoginManager.Instance == null) return;
        if (LoginManager.Instance.CurrentUser == null || LoginManager.Instance.IsGuest)
        {
            LoginManager.Instance.ShowLoginRequirementPopup();
            return;
        }
        if (currentProfile.id != "3" && !R0926PetGate.Check()) return;   // 반려동물 인증 전 — 프로필은 그대로 두고 안내만 (12-01)

        var mpm = MessagePanelManager.Instance;
        if (mpm == null) return;

        // 닫으면 currentProfile 이 비므로 먼저 적어 둔다 — 예전엔 닫은 뒤에 읽어 사진을 눌러도 대화창이 열리지 않고 프로필만 닫혔다
        string id = currentProfile.id, username = currentProfile.username, avatarUrl = currentProfile.avatar_url;

        // 그 사람과의 대화창에서 연 프로필이면 닫기만 — 숨겨 둔 그 대화창이 되살아난다
        if (mpm.IsChatBehindProfile(id))
        {
            CloseFullProfile();
            return;
        }

        // 열어 준 곳(팔로우 목록·목록 시트·메시지 목록)으로 되돌아가지 않고 닫는다 — 되살아난 창이 대화창 위·아래에 겹쳤다.
        // 다른 사람과의 대화창에서 건너온 프로필이면 숨겨 둔 그 대화창도 정리한다 (남겨 두면 나중에 그 사람 '메세지 보내기'가 닫기만 했다)
        CloseAway();
        mpm.CloseAway();
        mpm.OpenChatRoom(id, username, avatarUrl);
    }

    #endregion

    #region Edit Profile

    /// <summary>
    /// 편집/DM 버튼 클릭 핸들러
    /// - 내 프로필: 앱 안 프로필 편집 시트 (없으면 웹 편집 페이지)
    /// - 다른 사람 프로필: DM 보내기
    /// </summary>
    private void OpenEditProfileWeb()
    {
        if (isMyProfile)
        {
            // 내 프로필: 앱 안에서 고친다 — 웹은 안드로이드에서 사진을 '내 파일'로 골랐다 (2026-10-30 R0926ProfileEdit)
            var sheet = fullProfilePanel != null ? fullProfilePanel.GetComponentInChildren<R0926ProfileEdit>(true) : null;
            if (sheet != null) sheet.Open(currentProfile);
            else OpenEditProfileWebPage();
        }
        else
        {
            // 다른 사람 프로필: DM 보내기
            OpenDMWithUser();
        }
    }

    /// <summary>
    /// 프로필 편집 웹페이지 열기 (내 프로필에서만) — 앱 안 편집 시트의 '비밀번호 변경 · 계정 삭제'도 여기로
    /// </summary>
    public void OpenEditProfileWebPage()
    {
        if (LoginManager.Instance == null || LoginManager.Instance.CurrentUser == null) return;

        StartCoroutine(OpenEditProfileWithCode());
    }

    /// <summary>
    /// 편집 페이지는 서버가 발급한 일회용 코드(5분·1회용)로만 연다.
    /// 예전엔 ?token=<회원번호> 라 번호만 바꾸면 남의 프로필을 열어 수정·탈퇴까지 할 수 있었다.
    /// </summary>
    private IEnumerator OpenEditProfileWithCode()
    {
        string lang = GetCurrentLanguageCode();
        using (UnityWebRequest req = new UnityWebRequest($"{BASE_URL}/api/profile/edit-link?scope=account", "POST"))   // 웹은 비밀번호 변경·계정 삭제만 (11-02)
        {
            req.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(req);
            yield return req.SendWebRequest();

            if (req.result != UnityWebRequest.Result.Success)
            {
                Debug.LogWarning($"[ProfileManager] 편집 링크 발급 실패: {req.responseCode}");
                ToastManager.Instance?.ShowError(R0926LocalizedText.Say("다시 로그인한 뒤 시도해주세요", "Please sign in again and retry", "もう一度ログインしてからお試しください", "请重新登录后再试", "Vuelve a iniciar sesión e inténtalo de nuevo"));
                yield break;
            }

            EditLinkResponse res = JsonUtility.FromJson<EditLinkResponse>(req.downloadHandler.text);
            if (res == null || !res.success || string.IsNullOrEmpty(res.code)) yield break;

            // 프로필 편집 페이지를 열었음을 표시 (돌아올 때 새로고침하기 위해)
            openedProfileEdit = true;
            R0926Web.Open($"{BASE_URL}/profile/edit?code={res.code}&lang={lang}", false);   // 앱 안 브라우저
        }
    }

    [Serializable]
    private class EditLinkResponse
    {
        public bool success;
        public string code;
    }

    /// <summary>
    /// 현재 시스템 언어 코드 반환
    /// </summary>
    private string GetCurrentLanguageCode()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean: return "ko";
            case SystemLanguage.Japanese: return "ja";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional: return "zh";
            case SystemLanguage.Spanish: return "es";
            default: return "en";
        }
    }

    #endregion

    #region Localization

    private string GetLocalizedText(string key)
    {
        string lang = GetCurrentLanguageCode();

        switch (key)
        {
            case "follow":
                switch (lang)
                {
                    case "ko": return "팔로우 하기";
                    case "ja": return "フォローする";
                    case "zh": return "关注";
                    case "es": return "Seguir";
                    default: return "Follow";
                }
            case "follow_back":  // 맞팔로우 하기 (상대방이 나를 이미 팔로우 중)
                switch (lang)
                {
                    case "ko": return "맞팔로우 하기";
                    case "ja": return "フォローバック";
                    case "zh": return "回关";
                    case "es": return "Seguir de vuelta";
                    default: return "Follow Back";
                }
            case "following":  // 팔로우 중 상태
                switch (lang)
                {
                    case "ko": return "팔로우 중";
                    case "ja": return "フォロー中";
                    case "zh": return "已关注";
                    case "es": return "Siguiendo";
                    default: return "Following";
                }
            case "unfollow":
                switch (lang)
                {
                    case "ko": return "팔로우 취소";
                    case "ja": return "フォロー解除";
                    case "zh": return "取消关注";
                    case "es": return "Dejar de seguir";
                    default: return "Unfollow";
                }
            case "followers_title":
                switch (lang)
                {
                    case "ko": return "팔로워";
                    case "ja": return "フォロワー";
                    case "zh": return "粉丝";
                    case "es": return "Seguidores";
                    default: return "Followers";
                }
            case "followers_label":  // 팔로워 / 숫자 표시용
                switch (lang)
                {
                    case "ko": return "팔로워";
                    case "ja": return "フォロワー";
                    case "zh": return "粉丝";
                    case "es": return "Seguidores";
                    default: return "Followers";
                }
            case "following_label":  // 팔로잉 / 숫자 표시용
                switch (lang)
                {
                    case "ko": return "팔로잉";
                    case "ja": return "フォロー中";
                    case "zh": return "关注";
                    case "es": return "Siguiendo";
                    default: return "Following";
                }
            case "following_title":
                switch (lang)
                {
                    case "ko": return "팔로잉";
                    case "ja": return "フォロー中";
                    case "zh": return "关注";
                    case "es": return "Siguiendo";
                    default: return "Following";
                }
            case "edit_profile":
                switch (lang)
                {
                    case "ko": return "프로필 편집";
                    case "ja": return "プロフィール編集";
                    case "zh": return "编辑资料";
                    case "es": return "Editar perfil";
                    default: return "Edit Profile";
                }
            case "send_dm":
                switch (lang)
                {
                    case "ko": return "DM 보내기";
                    case "ja": return "DMを送る";
                    case "zh": return "发送私信";
                    case "es": return "Enviar DM";
                    default: return "Send DM";
                }
            case "like":
                switch (lang)
                {
                    case "ko": return "좋아요";
                    case "ja": return "いいね";
                    case "zh": return "点赞";
                    case "es": return "Me gusta";
                    default: return "Like";
                }
            case "liked":
                switch (lang)
                {
                    case "ko": return "좋아요 취소";
                    case "ja": return "いいね解除";
                    case "zh": return "取消点赞";
                    case "es": return "Ya no me gusta";
                    default: return "Unlike";
                }
            case "logout":
                switch (lang)
                {
                    case "ko": return "로그아웃";
                    case "ja": return "ログアウト";
                    case "zh": return "退出登录";
                    case "es": return "Cerrar sesión";
                    default: return "Logout";
                }
            default:
                return key;
        }
    }

    #endregion

    #region Logout

    /// <summary>
    /// 로그아웃 버튼 클릭 핸들러 - 확인 다이얼로그 표시
    /// </summary>
    private void OnLogoutButtonClicked()
    {
        ShowLogoutConfirmDialog();
    }

    /// <summary>
    /// 로그아웃 확인 다이얼로그 표시
    /// </summary>
    private void ShowLogoutConfirmDialog()
    {
        if (logoutConfirmDialog != null)
        {
            // 확인 메시지 설정 (다국어)
            if (logoutConfirmText != null)
            {
                logoutConfirmText.text = GetLocalizedLogoutMessage();
            }

            // 버튼 텍스트 다국어 설정
            ApplyLocalizedButtonTexts();

            logoutConfirmDialog.SetActive(true);
        }
        else
        {
            // 다이얼로그가 없으면 바로 로그아웃 (fallback)
            OnLogoutConfirmed();
        }
    }

    /// <summary>
    /// 로그아웃 다이얼로그 버튼 텍스트 다국어 적용
    /// </summary>
    private void ApplyLocalizedButtonTexts()
    {
        if (LocalizationManager.Instance == null) return;

        // 확인 버튼 텍스트
        if (logoutConfirmButton != null)
        {
            Text confirmText = logoutConfirmButton.GetComponentInChildren<Text>();
            if (confirmText != null)
            {
                confirmText.text = LocalizationManager.Instance.GetText("confirm");
            }
        }

        // 취소 버튼 텍스트
        if (logoutCancelButton != null)
        {
            Text cancelText = logoutCancelButton.GetComponentInChildren<Text>();
            if (cancelText != null)
            {
                cancelText.text = LocalizationManager.Instance.GetText("cancel");
            }
        }
    }

    /// <summary>
    /// 로그아웃 확인 다이얼로그 숨기기
    /// </summary>
    private void HideLogoutConfirmDialog()
    {
        if (logoutConfirmDialog != null)
        {
            logoutConfirmDialog.SetActive(false);
        }
    }

    /// <summary>
    /// 로그아웃 확인 버튼 클릭 - 실제 로그아웃 수행
    /// </summary>
    private void OnLogoutConfirmed()
    {
        HideLogoutConfirmDialog();

        if (LoginManager.Instance != null)
        {
            LoginManager.Instance.Logout();

            // 프로필 패널 닫기
            CloseFullProfile();

            // 미니 프로필 UI 초기화 (패널은 유지)
            if (miniUsernameText != null)
                miniUsernameText.text = "";
            if (miniAvatarImage != null && defaultAvatarSprite != null)
                miniAvatarImage.sprite = defaultAvatarSprite;
        }
    }

    /// <summary>
    /// 로그아웃 취소 버튼 클릭
    /// </summary>
    private void OnLogoutCancelled()
    {
        HideLogoutConfirmDialog();
    }

    /// <summary>
    /// 로그아웃 확인 메시지 가져오기 (다국어)
    /// </summary>
    private string GetLocalizedLogoutMessage()
    {
        // LocalizationManager 사용 (5개 언어 지원: en, ko, zh, ja, es)
        if (LocalizationManager.Instance != null)
        {
            return LocalizationManager.Instance.GetText("logout_confirm_message");
        }

        // Fallback: LocalizationManager가 없을 경우
        return R0926LocalizedText.Say("로그아웃 하시겠습니까?", "Are you sure you want to logout?", "ログアウトしますか？", "确定要退出登录吗？", "¿Seguro que quieres cerrar sesión?");
    }

    #endregion
}

#region Data Classes

[System.Serializable]
public class ProfileData
{
    public string id;
    public string username;
    public bool pet_verified;   // 반려동물 인증한 사람 — 아이디 오른쪽 노란 인장 (서버 /api/user/profile · 12-01 · 인장 12-03)
    public string email;
    public string avatar_url;
    public string avatar_glb_url;   // 올린 3D 모델 (없으면 빈 값)
    public string avatar_display;   // 'photo' · 'glb'
    public string bio;
    public string phone;
    public string instagram_id;
    public string facebook_id;
    public string x_id;
    public string linkedin_id;
    public int followers_count;
    public int following_count;
    public string created_at;
}

[System.Serializable]
public class IsFollowingResponse
{
    public bool is_following;
}

[System.Serializable]
public class FollowListResponse
{
    public FollowUser[] followers;
    public FollowUser[] following;
    public int count;
}

[System.Serializable]
public class FollowUser
{
    public string id;
    public string username;
    public string avatar_url;
}

#endregion
