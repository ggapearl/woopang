using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using System;
using UnityEngine.Networking;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

public class DoubleTap3D : MonoBehaviour
{
    // 개발용 진단 로그 — WOOPANG_DEBUG 가 정의된 빌드에서만 호출이 남는다 (출시 빌드에서는 호출 자체가 빠짐)
    [System.Diagnostics.Conditional("WOOPANG_DEBUG")]
    private static void DbgLog(object message) => UnityEngine.Debug.Log(message);

    public CanvasGroup fullscreenCanvasGroup;
    public GameObject guidePanel;
    public Image fullscreenImage;
    public Image nextFullscreenImage; // 슬라이드 전환용 두 번째 이미지
    public List<Sprite> imageSprites = new List<Sprite>();
    public Image infoImage1;
    public Image infoImage2;
    public Button instagramButton;
    public Button previousButton;
    public Button nextButton;
    public Button closeButton;
    public Text nameText;
    public Text descriptionTextUI;
    public Text createdByText;
    public GameObject placeInfoTextPanel;
    private Text placeInfoText;
    public float tapSpeed = 0.3f;
    public float swipeThreshold = 50f;
    public float fadeDuration = 0.3f;
    public float swipeSpeed = 15f;

    [Header("Slide Settings")]
    public float slideDuration = 0.25f;
    [Tooltip("슬라이드 시 이미지 간 간격 (px)")]
    public float slideImageGap = 200f;
    [Tooltip("다음/이전 이미지 페이드인/아웃 시간 (초)")]
    public float slideFadeDuration = 0.4f;

    [Header("Touch Block")]
    [Tooltip("더블탭 인식 후 추가 터치 차단 시간 (초). 패널 열린 직후 연속 터치로 인한 오작동 방지.")]
    public float touchBlockDuration = 2f;

    private float lastTapTime = 0f;
    private bool isFullscreen = false;
    private int currentIndex = 0;
    private int imageIndex = -1;
    private bool isPlaceInfoPage = true;
    private Vector2 touchStartPos;
    private bool isSwiping;
    private bool scrollTouch, scrollAtTop;   // 정보 글(넘칠 만큼 긴 글) 위에서 시작한 손가락 · 그때 글이 맨 위였는지 (InfoScrollOwns)
    private RectTransform currentImageRect;
    private RectTransform nextImageRect;
    private Vector2 imageTargetPos;
    private Vector2 imageBasePos; // Inspector에서 설정한 기본 위치 (Y=-200 등)
    private bool isDragging = false;
    private bool isSliding = false;
    private int dragDirection = 0; // -1: 왼쪽(다음), 1: 오른쪽(이전), 0: 없음
    private float nextImageFadeTime = 0f; // 다음 이미지 페이드인 시작 시간

    private Sprite infoSprite1;
    private Sprite infoSprite2;
    private bool petFriendly;
    private static readonly int PetGlowId = Shader.PropertyToID("_PetGlow");
    private Renderer petGlowRenderer;
    private bool separateRestroom;
    private string descriptionText;
    [SerializeField] private string placeName; // 인스펙터에서 설정 가능 (씬 배치 Cube용)
    private string instagramId;
    [SerializeField] private int id = -1; // 인스펙터에서 설정 가능 (씬 배치 Cube용)
    private string username;
    private string tel;
    private string address;
    private string overview;
    private string petInfo;
    private string intro;   // 관광공사 소개 — 운영 시간 · 쉬는 날 · 요금 · 주차 · 체크인 … 한 덩어리 (11-27 대표님 36번 · TourAPIManager)
    /// <summary>이 창에 채운 장소 자료 — 매니저가 ConfigureInfo 에서 넣고 ResetData 가 지운다. 창을 열 때(OnDoubleTapEvent) 그 매니저가 아직 안 받은 상세를 받아 다시 채운다 (11-27)</summary>
    public object InfoSource { get; set; }

    // 이미지 URL 저장
    private List<string> imageUrls = new List<string>();
    private ImageDisplayController imageDisplayController;

    // 상세 사진 — 오브젝트가 뜰 때는 주소만 받아 두고 상세를 열 때 내려받는다. 한 번에 한 장소 것만 메모리에 둔다
    // (2026-10-23 아이폰이 'AR 세션' 화면에서 꺼지던 것: 주변 장소마다 사진을 미리 다 받았고, 관광공사 오브젝트는 다시 쓰일 때마다 쌓였다)
    private static DoubleTap3D photoHolder;
    private readonly List<Sprite> ownedPhotos = new List<Sprite>();
    private bool serverPhotoFallback = true;   // 주소 목록이 비었을 때 우팡 서버(/locations/id)에서 찾아본다 — 관광공사 장소는 id 가 달라 끈다
    private bool photosLoading, photosLoaded;
    private int photoGeneration;
    private int expectedPhotos;   // 받는 중인 사진 수 — 아직 안 온 칸으로도 넘길 수 있게 (도착하면 뜬다)
    private int PhotoSlots => photosLoading ? Mathf.Max(imageSprites.Count, expectedPhotos) : imageSprites.Count;

    // 정보 글 쪽(전화 · 주소 · 소개 · 개요 · 반려견) — 칸이 있고 보여 줄 글이 있을 때만 한 장으로 친다. 글 없는 장소(우팡 장소를 대리 창으로 열 때)는
    // 첫 장이 빈 회색 칸이었다 (11-27 대표님 35번 「첫 사진(sub사진) 이 공백으로 발생하는 경우」)
    private bool HasInfoPage => !InfoHidden && placeInfoTextPanel != null
        && (!string.IsNullOrEmpty(tel) || !string.IsNullOrEmpty(address) || !string.IsNullOrEmpty(intro) || !string.IsNullOrEmpty(overview) || !string.IsNullOrEmpty(petInfo));
    // 가게 등록을 한 곳 — 정보 글 쪽 없이 사진부터 (가게 정보는 「메뉴」 창 맨 아래로 · R0926ShopWindow · 11-29 대표님 「사진이 먼저 발생은 해야해」).
    // 기본은 꺼져 있고 ResetData 가 끈다. 사진이 하나도 없으면 빼지 않는다 (지금처럼 정보 글만)
    private bool infoPageHidden;
    private bool InfoHidden => infoPageHidden && (imageUrls.Count > 0 || imageSprites.Count > 0);
    public bool InfoPageHidden => infoPageHidden;
    /// <summary>지금 받아 둔 상세 사진 주소 (R0926ShopWindow 가 등록한 가게 사진과 견준다)</summary>
    public IReadOnlyList<string> ImageUrls => imageUrls;

    /// <summary>정보 글 쪽을 뺀다 · 되살린다 — 정보 글을 보고 있으면 바로 첫 사진으로 (사진이 없으면 그대로)</summary>
    public void HideInfoPage(bool on)
    {
        if (infoPageHidden == on) return;
        infoPageHidden = on;
        if (!on || !isFullscreen || !isPlaceInfoPage || !InfoHidden) return;
        StopSlide();
        isPlaceInfoPage = false;
        imageIndex = 0;
        currentIndex = 0;
        ShowImage(0);
        UpdatePlaceInfoVisibility();
    }
    // 11-17 B9 — 사진은 디스크 캐시(SubPhotoCache)로: 가까운 것의 첫 장을 미리 받아 두고(메모리에는 풀지 않는다) 열 때 디스크에서 바로 푼다
    private static readonly HashSet<DoubleTap3D> live = new HashSet<DoubleTap3D>();
    private bool infoHost;   // 목록 사진용 빈 오브젝트 (CreateInfoHost) — AR 에 없으니 미리 받지 않는다
    /// <summary>켜져 있는 오브젝트들 — 가까운 것의 첫 장을 미리 받는다 (SubPhotoCache)</summary>
    internal static IReadOnlyCollection<DoubleTap3D> Live => live;
    /// <summary>미리 받을 첫 장 — 정보 창용 빈 오브젝트 · 이미 받아 둔 것 · 사진 없는 것은 null (춤 모델도 이제 두 번 누르면 정보 창이라 같이 받는다 — 11-19 L6)</summary>
    internal string PrefetchSrc
    {
        get
        {
            if (infoHost || photosLoading || photosLoaded || imageUrls.Count == 0) return null;
            return imageUrls[0];
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetLive() => live.Clear();
    private bool isCooldown = false; // 더블탭 쿨다운
    private bool canClose = true; // 닫기 방지 쿨다운
    private bool isFadingOut = false; // FadeOut 코루틴 중복 실행 방지
    private Coroutine imageFade;      // 늦게 도착한 사진을 서서히 띄우는 중
    // 정보 창(FullScreenPanel)은 모든 장소가 함께 쓴다 — 목록 사진(R0926PlaceInfo)으로 다른 장소를 열면 그 장소가 넘겨받는다
    private static DoubleTap3D shown;
    private Coroutine slideRoutine;   // 사진 넘기는 중 — 창을 닫거나 넘겨주거나 꺼질 때 멈추고 표시를 푼다 (StopSlide · 11-27)
    private Coroutine fadeRoutine;    // 창 페이드 — 넘겨줄 때 멈춘다 (앞 장소의 페이드아웃이 새 창을 닫지 않게)
    /// <summary>Start 를 마쳐 정보 창을 열 수 있다 (목록 사진 — R0926PlaceInfo)</summary>
    public bool IsReady { get; private set; }
    /// <summary>지금 정보 창을 쓰고 있는 장소 (닫혀 있으면 null) — 상세 위 「길안내」(R0926DetailGuide)가 그 장소로 안내한다</summary>
    public static DoubleTap3D Shown => shown != null && shown.isFullscreen ? shown : null;
    /// <summary>창 사진을 끌거나 넘기는 중 — 사진이 옆으로 밀려나 있다 (가게 「메뉴 · 주문」 알약이 이때 자리를 다시 재지 않게 · 12-06)</summary>
    public bool PhotoMoving => isDragging || isSliding;
    /// <summary>떠 있는 정보 창을 X 와 같이 닫는다 (상세 위 「길안내」를 누른 뒤)</summary>
    public static void CloseShown()
    {
        var s = Shown;
        if (s != null) s.CloseFullscreen();
    }
    private const float PhotoWait = 0.35f;   // 첫 장 사진이 곧 오면 이만큼 기다렸다 창과 함께 띄운다
    private const float MaxFadeStep = 1f / 30f;   // 무거운 프레임 하나가 페이드를 통째로 먹지 않게 한 프레임에 세는 시간 상한

    [Header("Comment Preview")]
    public GameObject commentPreviewPanel;
    public Text previewText;
    public Text previewLikeCount;
    public Image previewLikeIcon; // 좋아요 아이콘 이미지
    public Sprite likedSprite;    // 좋아요 있을 때 (채워진 하트)
    public Sprite likeIcon;       // 좋아요 없을 때 (빈 하트)

    private Dictionary<string, string> noCommentTranslations = new Dictionary<string, string>
    {
        { "en", "No comments yet. Be the first to comment!" },
        { "ko", "아직 댓글이 없습니다. 첫 댓글을 남겨보세요!" },
        { "ja", "コメントはまだありません。最初の一言をどうぞ！" },
        { "zh", "暂无评论。快来抢沙发吧！" },
        { "es", "Aún no hay comentarios. ¡Sé el primero en comentar!" }
    };

    public static event Action<DoubleTap3D> OnDoubleTapEvent;

#if UNITY_IOS
    private static bool savedFullscreenState = false;
    private static int savedObjectId = -1;
    private static int savedImageIndex = -1;
    private static bool savedIsPlaceInfoPage = true;
#endif

    /// <summary>
    /// 프리팹에서 Instantiate된 경우 UI 참조가 null → 씬에서 이름으로 자동 검색
    /// </summary>
    private void AutoConnectFullscreenUI()
    {
        if (fullscreenCanvasGroup != null) return; // 이미 연결됨

        // GameObject.Find()는 비활성 오브젝트를 못 찾음
        // FullScreenPanel은 비활성 상태(m_IsActive:0)이므로 Canvas에서 재귀 검색
        GameObject panel = GameObject.Find("FullScreenPanel");
        if (panel == null)
        {
            // 비활성 오브젝트 검색: 모든 Canvas에서 자식 중 "FullScreenPanel" 찾기
            foreach (Canvas canvas in Resources.FindObjectsOfTypeAll<Canvas>())
            {
                if (canvas.gameObject.scene.name == null) continue; // 프리팹 에셋 제외
                Transform found = FindChildRecursive(canvas.transform, "FullScreenPanel");
                if (found != null)
                {
                    panel = found.gameObject;
                    break;
                }
            }
        }
        if (panel == null) return;

        fullscreenCanvasGroup = panel.GetComponent<CanvasGroup>();

        Transform panelT = panel.transform;
        Transform guideT = panelT.Find("GuidePanel");
        if (guideT != null) guidePanel = guideT.gameObject;

        // FullScreenPanel 하위 재귀 검색 헬퍼
        System.Func<string, Transform> findChild = null;
        findChild = (string name) => {
            Transform found = panelT.Find(name);
            if (found != null) return found;
            // 재귀 검색
            foreach (Transform child in panelT.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == name) return child;
            }
            return null;
        };

        Transform t;
        t = findChild("FullScreenImage");
        if (t != null) fullscreenImage = t.GetComponent<Image>();

        t = findChild("NextFullscreenImage");
        if (t != null) nextFullscreenImage = t.GetComponent<Image>();

        t = findChild("InfoImage1");
        if (t != null) infoImage1 = t.GetComponent<Image>();

        t = findChild("InfoImage2");
        if (t != null) infoImage2 = t.GetComponent<Image>();

        t = findChild("InstagramButton");
        if (t != null) instagramButton = t.GetComponent<Button>();

        t = findChild("PreviousButton");
        if (t != null) previousButton = t.GetComponent<Button>();
        if (previousButton == null)
        {
            t = findChild("Button_Previous");
            if (t != null) previousButton = t.GetComponent<Button>();
        }

        t = findChild("NextButton");
        if (t != null) nextButton = t.GetComponent<Button>();
        if (nextButton == null)
        {
            t = findChild("Button_Next");
            if (t != null) nextButton = t.GetComponent<Button>();
        }

        t = findChild("CloseButton");
        if (t != null) closeButton = t.GetComponent<Button>();

        t = findChild("NameText");
        if (t != null) nameText = t.GetComponent<Text>();

        t = findChild("DescriptionText");
        if (t != null) descriptionTextUI = t.GetComponent<Text>();

        t = findChild("CreatedByText");
        if (t != null) createdByText = t.GetComponent<Text>();

        t = findChild("PlaceInfoTextPanel");
        if (t != null) placeInfoTextPanel = t.gameObject;
    }

    /// <summary>
    /// 비활성 오브젝트 포함 재귀 검색
    /// </summary>
    private static Transform FindChildRecursive(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name) return child;
            Transform found = FindChildRecursive(child, name);
            if (found != null) return found;
        }
        return null;
    }

    void Start()
    {
        // 프리팹에서 Instantiate된 경우 UI 참조가 null이므로 씬에서 자동 검색
        AutoConnectFullscreenUI();

        if (fullscreenCanvasGroup == null || fullscreenImage == null || guidePanel == null ||
            infoImage1 == null || infoImage2 == null || instagramButton == null ||
            previousButton == null || nextButton == null || closeButton == null || nameText == null)
        {
            enabled = false;
            return;
        }

        // 코멘트 프리뷰 UI: fullscreenCanvasGroup 안에 하나만 존재해야 함
        if (fullscreenCanvasGroup != null)
        {
            // 기존에 생성된 패널이 있는지 확인
            Transform existingPanel = fullscreenCanvasGroup.transform.Find("CommentPreviewPanel");
            if (existingPanel != null)
            {
                // 기존 패널 사용
                commentPreviewPanel = existingPanel.gameObject;
            }

            // 패널이 없으면 새로 생성
            if (commentPreviewPanel == null)
            {
                CreateCommentPreviewUI();
            }

            // 패널 참조 연결
            if (commentPreviewPanel != null)
            {
                if (previewText == null)
                    previewText = commentPreviewPanel.transform.Find("PreviewText")?.GetComponent<Text>();
                if (previewLikeIcon == null)
                    previewLikeIcon = commentPreviewPanel.transform.Find("PreviewLikeIcon")?.GetComponent<Image>();
                if (previewLikeCount == null)
                    previewLikeCount = commentPreviewPanel.transform.Find("PreviewLike")?.GetComponent<Text>();

                // 버튼 클릭 리스너 — 공유 UI이므로 모든 리스너 제거 후 현재 인스턴스만 등록
                Button panelBtn = commentPreviewPanel.GetComponent<Button>();
                if (panelBtn == null)
                {
                    panelBtn = commentPreviewPanel.AddComponent<Button>();
                    panelBtn.transition = Selectable.Transition.None;
                }
                panelBtn.onClick.RemoveAllListeners();
                panelBtn.onClick.AddListener(OnCommentPreviewClicked);
            }
        }

        currentImageRect = fullscreenImage.GetComponent<RectTransform>();

        // Inspector에서 설정한 기본 위치 저장 (Y=-200 등)
        imageBasePos = currentImageRect.anchoredPosition;
        imageTargetPos = imageBasePos;

        // Inspector에서 이전 값이 남아있을 수 있으므로 최소 200px 보장
        if (slideImageGap < 200f) slideImageGap = 200f;
        if (slideFadeDuration <= 0f) slideFadeDuration = 0.4f;

        fullscreenImage.preserveAspect = true;
        fullscreenImage.type = Image.Type.Simple;

        // nextFullscreenImage: 같은 부모에 이미 존재하면 재사용
        if (nextFullscreenImage == null)
        {
            Transform existingNext = fullscreenImage.transform.parent.Find("NextFullscreenImage");
            if (existingNext != null)
            {
                nextFullscreenImage = existingNext.GetComponent<Image>();
            }
            else
            {
                GameObject nextImgObj = new GameObject("NextFullscreenImage");
                nextImgObj.transform.SetParent(fullscreenImage.transform.parent, false);
                nextFullscreenImage = nextImgObj.AddComponent<Image>();
            }
        }

        // nextFullscreenImage 설정 (fullscreenImage와 동일)
        nextFullscreenImage.preserveAspect = true;
        nextFullscreenImage.type = Image.Type.Simple;
        // Material 복사 (fullscreenImage에 설정된 UI Material 적용)
        if (fullscreenImage.material != null)
        {
            nextFullscreenImage.material = fullscreenImage.material;
        }

        // RectTransform 동기화
        RectTransform srcRect = currentImageRect;
        nextImageRect = nextFullscreenImage.GetComponent<RectTransform>();
        nextImageRect.anchorMin = srcRect.anchorMin;
        nextImageRect.anchorMax = srcRect.anchorMax;
        nextImageRect.pivot = srcRect.pivot;
        nextImageRect.sizeDelta = srcRect.sizeDelta;
        nextImageRect.anchoredPosition = new Vector2(Screen.width + slideImageGap, imageBasePos.y);

        nextFullscreenImage.enabled = false;

        // fullscreenImage를 형제들 중 가장 먼저 그려지도록 (UI상 가장 뒤에 배치)
        fullscreenImage.transform.SetAsFirstSibling();
        nextFullscreenImage.transform.SetAsFirstSibling();

        imageDisplayController = GetComponentInParent<ImageDisplayController>();
        if (imageDisplayController == null)
        {
            imageDisplayController = GetComponentInChildren<ImageDisplayController>();
        }

        // 씬 배치 Cube의 경우: id가 설정되지 않았으면 부모 이름에서 추출 시도
        // 예: "0005_Cube_Train" -> 부모/조상 오브젝트에서 숫자 id를 찾음
        if (id == -1)
        {
            TryParseIdFromHierarchy();
        }

        // 정보 창은 모든 장소가 함께 쓴다 — 다른 장소가 띄워 둔 창이면 닫지도, 그 버튼에 손대지도 않는다
        // (11-15: 장소가 한 프레임에 하나씩 생기면서, 창을 연 사이에 새로 생긴 큐브가 창을 페이드 없이 닫았다)
        bool windowInUse = shown != null && shown != this && fullscreenCanvasGroup.gameObject.activeSelf;

        if (placeInfoTextPanel != null)
        {
            placeInfoText = placeInfoTextPanel.GetComponentInChildren<Text>();
            if (!windowInUse) placeInfoTextPanel.SetActive(false);
        }

        if (!windowInUse)
        {
            fullscreenCanvasGroup.gameObject.SetActive(false);
            guidePanel.SetActive(false);
            fullscreenCanvasGroup.alpha = 0f;

            if (descriptionTextUI != null)
            {
                descriptionTextUI.gameObject.SetActive(false);
            }
        }

        // Created by (username) 텍스트 UI 연결
        // ⚠️ 동적 생성 대신 FullScreenGuide 자식에 미리 배치된 오브젝트 사용
        // 에디터에서 WOOPANG > Setup > Add CreatedByText to FullScreenGuide 실행
        if (createdByText == null && guidePanel != null)
        {
            Transform existingCreatedBy = guidePanel.transform.Find("CreatedByText");
            if (existingCreatedBy != null)
            {
                createdByText = existingCreatedBy.GetComponent<Text>();
            }
        }
        if (createdByText != null && !windowInUse)
        {
            createdByText.gameObject.SetActive(false);
        }

        if (!windowInUse)   // 창을 여는 쪽(OpenFullscreen · iOS 복귀)이 버튼을 자기 것으로 다시 건다
        {
            instagramButton.onClick.AddListener(OnInstagramButtonClick);
            nextButton.onClick.AddListener(ShowNextImage);
            previousButton.onClick.AddListener(ShowPreviousImage);
            closeButton.onClick.AddListener(CloseFullscreen);
        }

#if UNITY_IOS
        if (fullscreenCanvasGroup != null)
        {
            Canvas canvas = fullscreenCanvasGroup.GetComponent<Canvas>();
            if (canvas != null)
            {
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 100;
            }
        }
#endif

        StartCoroutine(IgnoreInitialTouch(2f));
        IsReady = true;

#if UNITY_IOS
        if (savedFullscreenState && savedObjectId == this.id && this.id != -1)
        {
            StartCoroutine(RestoreFullscreenForiOS());
        }
#endif
    }

    IEnumerator IgnoreInitialTouch(float duration)
    {
        yield return new WaitForSeconds(duration);
    }

#if UNITY_IOS
    void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && isFullscreen && this.id != -1)
        {
            savedFullscreenState = true;
            savedObjectId = this.id;
            savedImageIndex = imageIndex;
            savedIsPlaceInfoPage = isPlaceInfoPage;
        }
        else if (!pauseStatus && savedFullscreenState && savedObjectId == this.id)
        {
            StartCoroutine(RestoreFullscreenForiOS());
        }
    }

    private IEnumerator RestoreFullscreenForiOS()
    {
        yield return new WaitForSeconds(0.5f);

        if (shown != null && shown != this) shown.YieldFullscreen();
        shown = this;
        isFullscreen = true;
        EnsurePhotos();   // 그사이 놓아줬으면 다시 받는다
        imageIndex = savedImageIndex;
        isPlaceInfoPage = savedIsPlaceInfoPage;
        currentIndex = imageIndex >= 0 ? imageIndex : 0;

        fullscreenCanvasGroup.gameObject.SetActive(true);
        guidePanel.SetActive(true);
        fullscreenCanvasGroup.alpha = 1f;

        ShowImage(savedImageIndex);
        UpdateInfoImages();

        instagramButton.onClick.RemoveAllListeners();
        instagramButton.onClick.AddListener(OnInstagramButtonClick);
        nextButton.onClick.RemoveAllListeners();
        nextButton.onClick.AddListener(ShowNextImage);
        previousButton.onClick.RemoveAllListeners();
        previousButton.onClick.AddListener(ShowPreviousImage);
        closeButton.onClick.RemoveAllListeners();
        closeButton.onClick.AddListener(CloseFullscreen);

        savedFullscreenState = false;
        savedObjectId = -1;
        savedImageIndex = -1;
        savedIsPlaceInfoPage = true;
    }
#endif

    // 댓글을 쓰거나 지우거나 신고하면 사진 아래 미리보기도 바로 바꾼다 (예전엔 사진을 열 때 한 번만 채워 — 10-24 미르네집)
    private void OnCommentsChanged(int locationId)
    {
        if (isFullscreen && locationId == id) RefreshCommentPreview(true);
    }

    /// <param name="animate">같은 장소의 댓글이 바뀌었을 때 (좋아요 → 하트가 살짝 올라가며 수가 나타난다). 창을 새로 열 때는 바로 그 모습 — 미리보기 칸은 장소마다 같이 쓴다</param>
    private void RefreshCommentPreview(bool animate = false)
    {
        if (CommentManager.Instance == null) return;
        CommentManager.Instance.GetBestComment(this.id, (data) =>
        {
            if (!isFullscreen || previewText == null) return;   // 그사이 닫았다 — 미리보기 칸은 사진마다 함께 써서 다른 장소 것을 덮으면 안 된다
            if (data != null)
            {
                string content = data.content;
                if (content.Length > 40)
                {
                    content = content.Substring(0, 40) + "... " + R0926LocalizedText.Say("더보기", "more", "もっと見る", "更多", "más");
                }
                // 콜론 제거, 띄어쓰기 추가
                previewText.text = $"<b>{data.username}</b>  {content}";

                // 좋아요 아이콘/숫자 처리
                if (previewLikeIcon != null)
                {
                    previewLikeIcon.gameObject.SetActive(true);
                    // 현재 사용자가 좋아요를 눌렀으면 채워진 하트, 아니면 빈 하트
                    previewLikeIcon.sprite = data.is_liked ? likedSprite : likeIcon;
                    previewLikeIcon.color = Color.white;
                }

                // 좋아요 0이면 숫자 없이 하트가 글 줄 가운데 · 있으면 하트가 살짝 올라가고 그 아래 수 (12-05 · R0926LikeLift)
                PreviewLikeCount(data.like_count > 0 ? data.like_count.ToString() : "", animate);
            }
            else
            {
                // 앱 언어로 ('더보기'와 같은 기준 — 예전엔 이 줄만 기기 언어였다)
                previewText.text = R0926LocalizedText.Say(noCommentTranslations["ko"], noCommentTranslations["en"],
                    noCommentTranslations["ja"], noCommentTranslations["zh"], noCommentTranslations["es"]);
                // 12-05 대표님 「이 안내에는 하트를 남길 게 없는데 … 우측에 하트가 있을 필요가 없고」 — 댓글이 없으면 하트도 수도 없다
                PreviewLikeCount("", false);
                if (previewLikeIcon != null) previewLikeIcon.gameObject.SetActive(false);
            }
        });
    }

    private void PreviewLikeCount(string text, bool animate)
    {
        var lift = commentPreviewPanel != null ? commentPreviewPanel.GetComponent<R0926LikeLift>() : null;
        if (lift != null) lift.Set(text, animate);
        else if (previewLikeCount != null) previewLikeCount.text = text;
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        CommentManager.CommentsChanged += OnCommentsChanged;
        live.Add(this);
        ResumeOpenWindow();
    }

    void OnDisable()
    {
        EnhancedTouchSupport.Disable();
        CommentManager.CommentsChanged -= OnCommentsChanged;
        live.Remove(this);
        if (photosLoading) ReleasePhotos();
        // 꺼지면 코루틴이 다 멈춘다 — 그 코루틴이 풀어 주던 표시를 여기서 푼다 (11-27 · 안 풀면 다시 켜져도 두 번 눌러 안 열리거나 첫 사진이 안 떴다)
        StopSlide();
        isCooldown = false;   // ResetCooldown 이 멈췄다
        canClose = true;      // EnableCloseAfterDelay 가 멈췄다
        if (isFadingOut) FinishClose();   // 닫히는 중이었다 — 반쯤 투명한 창이 화면을 덮고 남지 않게 마저 닫는다

        // 버튼 리스너 개별 제거 (다른 컴포넌트의 리스너 보호)
        if (instagramButton != null)
            instagramButton.onClick.RemoveListener(OnInstagramButtonClick);
        if (nextButton != null)
            nextButton.onClick.RemoveListener(ShowNextImage);
        if (previousButton != null)
            previousButton.onClick.RemoveListener(ShowPreviousImage);
        if (closeButton != null)
            closeButton.onClick.RemoveListener(CloseFullscreen);
    }

    // 창을 연 채로 꺼졌다 다시 켜졌다 (백그라운드 복구 · 거리 · 필터가 오브젝트를 잠깐 끔) — 꺼질 때 뗀 버튼을 다시 잇고, 그사이 놓아준 사진은 다시 받는다.
    // 예전엔 창은 떠 있는데 닫기 · 넘기기 버튼이 안 먹고, 받던 첫 사진도 다시 안 받아 빈 칸으로 남았다 (11-27 대표님 「더블터치 후 첫 장 사진이 안 뜸」)
    private void ResumeOpenWindow()
    {
        if (!IsReady || !isFullscreen || isFadingOut || shown != this || fullscreenCanvasGroup == null || !fullscreenCanvasGroup.gameObject.activeSelf) return;
        fadeRoutine = null;
        fullscreenCanvasGroup.alpha = 1f;   // 켜지는(페이드인) 중에 꺼졌으면 반쯤 투명하게 남았다
        WireButtons();
        EnsurePhotos();
        ShowImage(imageIndex);   // 받아 둔 칸이면 바로, 아니면 도착할 때 Update 가 띄운다
    }

    private void WireButtons()
    {
        if (instagramButton != null) { instagramButton.onClick.RemoveAllListeners(); instagramButton.onClick.AddListener(OnInstagramButtonClick); }
        if (nextButton != null) { nextButton.onClick.RemoveAllListeners(); nextButton.onClick.AddListener(ShowNextImage); }
        if (previousButton != null) { previousButton.onClick.RemoveAllListeners(); previousButton.onClick.AddListener(ShowPreviousImage); }
        if (closeButton != null) { closeButton.onClick.RemoveAllListeners(); closeButton.onClick.AddListener(CloseFullscreen); }
    }

    // 넘기기 · 끌기 표시를 푼다 — 넘기던 코루틴이 중간에 멈추면(창 닫기 · 다른 장소가 창을 넘겨받음 · 오브젝트 꺼짐 · 풀 재활용) isSliding 이 남아
    // 다음에 열 때 도착한 첫 사진을 띄우지 않았고(Update) 넘기기도 막혔다 (11-27)
    private void StopSlide()
    {
        if (slideRoutine != null) { StopCoroutine(slideRoutine); slideRoutine = null; }
        isSliding = false;
        isDragging = false;
        isSwiping = false;
        dragDirection = 0;
    }

    // 창을 다 닫은 상태로 — FadeOutCanvas 의 끝 · 닫히는 중에 오브젝트가 꺼졌을 때 (코루틴이 멈춰 반쯤 투명한 창이 남았다)
    private void FinishClose()
    {
        if (shown == this || shown == null)
        {
            if (fullscreenCanvasGroup != null)
            {
                fullscreenCanvasGroup.alpha = 0f;
                fullscreenCanvasGroup.gameObject.SetActive(false);
            }
            if (guidePanel != null) guidePanel.SetActive(false);
            if (descriptionTextUI != null) descriptionTextUI.gameObject.SetActive(false);
            if (placeInfoTextPanel != null) placeInfoTextPanel.SetActive(false);
        }
        isFullscreen = false;
        isFadingOut = false;
        fadeRoutine = null;
        if (shown == this) shown = null;
    }

    void Update()
    {
        // ★ 상태 일관성 자동 복구: isFadingOut 아닌데 실제 state가 다르면 강제 동기화
        // FadeOut이 완료된 후 이상 상태 방지
        if (!isFadingOut && fullscreenCanvasGroup != null)
        {
            bool actual = fullscreenCanvasGroup.gameObject.activeSelf;
            if (isFullscreen && !actual)
            {
                isFullscreen = false;
            }
        }

        // 지금 보고 있는 칸 사진이 막 도착했으면 띄운다 (넘기는 중에 도착한 것도)
        if (isFullscreen && !isSliding && !isDragging && fullscreenImage != null && !fullscreenImage.enabled
            && imageIndex >= 0 && imageIndex < imageSprites.Count && imageSprites[imageIndex] != null)
        {
            ShowImage(imageIndex, fullscreenCanvasGroup != null && fullscreenCanvasGroup.alpha > 0.5f);   // 창이 이미 떠 있으면 사진만 서서히 (11-05 '띡' 하고 뜨던 것)
        }

        // 댓글 패널이 열려있으면 모든 터치 입력 무시 (댓글 패널이 최상위 UI)
        if (CommentManager.Instance != null && CommentManager.Instance.IsPanelOpen)
            return;

        // 첫 사용 안내 중에는 오브젝트를 누르지 않는다 — 안내가 끝난 뒤부터
        if (R0926GuideOverlay.BlocksWorld)
            return;

#if UNITY_EDITOR
        // 에디터 마우스 디버깅
        if (UnityEngine.InputSystem.Mouse.current != null && UnityEngine.InputSystem.Mouse.current.leftButton.wasPressedThisFrame && Time.timeSinceLevelLoad > 2f)
        {
            Vector2 mousePos = UnityEngine.InputSystem.Mouse.current.position.ReadValue();

            if (isFullscreen) { /* 풀스크린 모드는 스와이프로만 닫기 — 더블탭 닫기 방지 */ }
            else if (WorldTouch.Free(mousePos))   // 덮은 UI(메뉴 · 시트 · 다른 창) 밑이면 받지 않는다
            {
                Collider top = WorldTouch.FirstHit(mousePos);   // 맨 앞 (숨긴 장소는 건너뜀 · 11-26)
                if (top != null && top.gameObject == gameObject)
                {
                    float timeSinceLastTap = Time.time - lastTapTime;
                    if (timeSinceLastTap < tapSpeed && timeSinceLastTap > 0.1f)
                    {
                        OnDoubleTapCube();
                    }
                    else
                    {
                        OnSingleTap();   // 두 번 누르기의 첫 번째일 수 있다 — 사진을 먼저 받기 시작 · 3D 모델이면 움직임 (L7)
                    }
                    lastTapTime = Time.time;
                }
            }
        }
#endif

        int touchCount = Touch.activeTouches.Count;
        if (touchCount == 1 && Time.timeSinceLevelLoad > 2f)
        {
            var touch = Touch.activeTouches[0];

            if (touch.phase == TouchPhase.Began)
            {
                touchStartPos = touch.screenPosition;

                // 풀스크린: 이 창 위에서 시작한 손가락만 넘기기 · 올려 댓글 · 내려 닫기로 받는다 — 창 위에 뜬 시트 · 다른 창이나
                // 도크에서 시작한 건 그쪽 몫 (11-18 N2: 설정 시트에서 위로 밀었더니 뒤의 정보 창이 댓글을 열었다). 3D 더블탭으로 닫지는 않는다
                if (isFullscreen)
                {
                    isSwiping = OwnsTouch(touch.screenPosition);
                    scrollTouch = isSwiping && InfoScrollOwns(touch.screenPosition, out scrollAtTop);
                    return;
                }

                // 비풀스크린: 덮은 UI 밑이면 3D 오브젝트 터치 무시
                isSwiping = WorldTouch.Free(touch.screenPosition);
                if (!isSwiping) return;

                // 손가락 아래 맨 앞이 이 오브젝트일 때만 — 숨긴(자리 못 잡은) 장소의 상자는 가로채지 않는다 (WorldTouch.FirstHit · 11-26 대표님 12 · 19번)
                Collider top = WorldTouch.FirstHit(touch.screenPosition);
                if (top != null && top.gameObject == gameObject)
                {
                    float timeSinceLastTap = Time.time - lastTapTime;
                    if (timeSinceLastTap < tapSpeed && timeSinceLastTap > 0.1f)
                    {
                        OnDoubleTapCube();
                    }
                    else
                    {
                        OnSingleTap();   // 두 번 누르기의 첫 번째일 수 있다 — 사진을 먼저 받기 시작 · 3D 모델이면 움직임 (L7)
                    }
                    lastTapTime = Time.time;
                }
            }
            else if (touch.phase == TouchPhase.Moved && isSwiping && isFullscreen && !isSliding)
            {
                Vector2 swipeDelta = touch.screenPosition - touchStartPos;

                // 드래그 중: 이미지를 실시간으로 이동
                if (Mathf.Abs(swipeDelta.x) > Mathf.Abs(swipeDelta.y))
                {
                    isDragging = true;
                    if (currentImageRect != null)
                    {
                        float dragX = swipeDelta.x;

                        // 경계 체크
                        bool isAtStart = (!HasInfoPage || !isPlaceInfoPage) && imageIndex == 0;
                        bool isAtEnd = imageIndex >= PhotoSlots - 1 && !isPlaceInfoPage;

                        if (isAtStart && dragX > 0)
                            dragX *= 0.3f;
                        if (isAtEnd && dragX < 0)
                            dragX *= 0.3f;

                        // 현재 이미지 이동 (Y는 기본 위치 유지)
                        currentImageRect.anchoredPosition = new Vector2(imageTargetPos.x + dragX, imageBasePos.y);

                        // 다음/이전 이미지 미리보기
                        float screenW = Screen.width;
                        int newDir = dragX < 0 ? -1 : (dragX > 0 ? 1 : 0);

                        if (newDir != 0 && newDir != dragDirection)
                        {
                            dragDirection = newDir;
                            PrepareNextImage(dragDirection);
                        }

                        if (nextFullscreenImage != null && nextFullscreenImage.enabled && nextImageRect != null)
                        {
                            // 간격 포함하여 다음 이미지 위치 계산
                            float nextBaseX = (dragDirection == -1) ? (screenW + slideImageGap) : -(screenW + slideImageGap);
                            nextImageRect.anchoredPosition = new Vector2(nextBaseX + dragX, imageBasePos.y);

                            // 페이드인: 드래그 시작 후 slideFadeDuration 동안 알파 0→1
                            float fadeElapsed = Time.time - nextImageFadeTime;
                            float fadeAlpha = (slideFadeDuration > 0f) ? Mathf.Clamp01(fadeElapsed / slideFadeDuration) : 1f;
                            nextFullscreenImage.color = new Color(1f, 1f, 1f, fadeAlpha);
                        }
                    }
                }
                else if (scrollTouch)
                {
                    // 긴 정보 글을 읽으려 위아래로 미는 손가락은 글 몫 — 위로 밀어도 댓글이 열리지 않는다 (12-10 효딩쓰 전달: 글 위로 댓글 창이 겹쳐 떴다).
                    // 댓글은 아래 미리보기 줄을 누르거나 글 바깥에서 위로 민다. 글이 맨 위일 때 아래로 내리면 예전처럼 닫힌다
                    if (swipeDelta.y < -swipeThreshold && scrollAtTop)
                    {
                        CloseFullscreen();
                        isSwiping = false;
                        isDragging = false;
                        return;
                    }
                }
                else
                {
                    if (swipeDelta.y > swipeThreshold)
                    {
                        if (CommentManager.Instance != null)
                        {
                            CommentManager.Instance.OpenCommentPanel(this.id, this.placeName);
                        }
                        else
                        {
                            Debug.LogWarning("[DoubleTap3D] CommentManager.Instance is null");
                        }
                        isSwiping = false;
                        isDragging = false;
                        return; // 이 터치의 후속 처리 중단
                    }
                    else if (swipeDelta.y < -swipeThreshold)
                    {
                        CloseFullscreen();
                        isSwiping = false;
                        isDragging = false;
                        return; // 이 터치의 후속 처리 중단
                    }
                }
            }
            else if (touch.phase == TouchPhase.Ended && isFullscreen)
            {
                if (isDragging && !isSliding)
                {
                    Vector2 swipeDelta = touch.screenPosition - touchStartPos;

                    if (Mathf.Abs(swipeDelta.x) > swipeThreshold)
                    {
                        if (swipeDelta.x > 0)
                            ShowPreviousImage();
                        else
                            ShowNextImage();
                    }
                    else
                    {
                        ResetImagePosition();
                    }
                    isDragging = false;
                }
                isSwiping = false;
                dragDirection = 0;
            }
            else if (touch.phase == TouchPhase.Canceled || touch.phase == TouchPhase.Ended)
            {
                // 손가락을 시스템이 가져갔거나(전화 · 제어 센터 · 홈 막대) 그사이 창이 닫혔다 — 끌기 표시를 풀면 아래 제자리 돌리기가 사진을 되돌린다
                // (예전엔 끌기 표시가 남아 다음에 열 때 도착한 첫 사진을 안 띄웠고 제자리 돌리기도 멈췄다 · 11-27)
                isDragging = false;
                isSwiping = false;
                dragDirection = 0;
            }
        }

        // 드래그 중이 아니고 슬라이드 중이 아닐 때: 위치 스냅백
        if (!isDragging && !isSliding && isFullscreen && currentImageRect != null)
        {
            currentImageRect.anchoredPosition = Vector2.Lerp(
                currentImageRect.anchoredPosition,
                imageTargetPos,
                Time.deltaTime * swipeSpeed
            );
            if (nextFullscreenImage != null && nextFullscreenImage.enabled && nextImageRect != null)
            {
                float snapX = (dragDirection == -1) ? (Screen.width + slideImageGap) : -(Screen.width + slideImageGap);
                nextImageRect.anchoredPosition = Vector2.Lerp(
                    nextImageRect.anchoredPosition,
                    new Vector2(snapX, imageBasePos.y),
                    Time.deltaTime * swipeSpeed
                );

                // 스냅백 시 페이드아웃
                float curAlpha = nextFullscreenImage.color.a;
                float newAlpha = Mathf.MoveTowards(curAlpha, 0f, Time.deltaTime / Mathf.Max(slideFadeDuration, 0.01f));
                nextFullscreenImage.color = new Color(1f, 1f, 1f, newAlpha);
                if (newAlpha <= 0f)
                    nextFullscreenImage.enabled = false;
            }
        }
    }

    private ScrollRect InfoScroll() => placeInfoTextPanel != null ? placeInfoTextPanel.GetComponentInChildren<ScrollRect>(true) : null;

    /// <summary>정보 글 쪽이 떠 있고 글이 판보다 길어 내려 읽어야 하며, pos 가 그 판 위인지 — atTop: 지금 글이 맨 위</summary>
    public bool InfoScrollOwns(Vector2 pos, out bool atTop)
    {
        atTop = true;
        if (!isPlaceInfoPage || placeInfoTextPanel == null || !placeInfoTextPanel.activeInHierarchy) return false;
        var sr = InfoScroll();
        if (sr == null || sr.content == null || sr.viewport == null) return false;
        if (sr.content.rect.height <= sr.viewport.rect.height + 1f) return false;   // 한눈에 다 보이는 글 — 위로 밀면 예전처럼 댓글
        var canvas = placeInfoTextPanel.GetComponentInParent<Canvas>();
        Camera cam = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        if (!RectTransformUtility.RectangleContainsScreenPoint((RectTransform)placeInfoTextPanel.transform, pos, cam)) return false;
        atTop = sr.verticalNormalizedPosition >= 0.995f;
        return true;
    }

    // 손가락이 닿은 자리 맨 위 UI 가 이 창(또는 안내 판) 안이거나 UI 가 없으면 이 창의 손가락
    private bool OwnsTouch(Vector2 pos)
    {
        var top = WorldTouch.TopUI(pos);
        if (top == null) return true;
        var t = top.transform;
        return (fullscreenCanvasGroup != null && t.IsChildOf(fullscreenCanvasGroup.transform)) || (guidePanel != null && t.IsChildOf(guidePanel.transform));
    }

    // CreateCreatedByUI() 제거됨 - FullScreenGuide 자식으로 미리 배치
    // 에디터에서 WOOPANG > Setup > Add CreatedByText to FullScreenGuide 실행

    /// <summary>해외 장소(Overture)의 올린 이 — 상세 「Created by」 자리에 「Presented by Overture Maps Foundation」 (12-19 대표님)</summary>
    public const string OvertureBy = "Overture Maps Foundation";

    /// <summary>상세의 만든 사람 줄 — 해외 장소는 「Presented by …」, 그 밖은 「Created by 이름」</summary>
    public static string CreatedByLine(string username)
        => username == OvertureBy ? "Presented by " + OvertureBy : "Created by " + username;

    private static readonly Dictionary<int, int> lineBaseSize = new Dictionary<int, int>();

    /// <summary>
    /// 한 줄 글 칸 — 글이 칸보다 길면 글자를 줄여 한 줄에 맞춘다 (12-19 대표님 「글자가 너무 많아서 잘리지 않을까 … 폰트 사이즈 좀 줄여서라도 한줄에」).
    /// 처음 본 글자 크기를 기억해 두고 매번 거기서 시작한다 (여러 오브젝트가 같은 글 칸을 같이 쓴다)
    /// </summary>
    public static void FitOneLine(Text t, int minSize = 28)
    {
        if (t == null) return;
        int id = t.GetInstanceID();
        if (!lineBaseSize.TryGetValue(id, out int baseSize)) lineBaseSize[id] = baseSize = t.fontSize;
        t.fontSize = baseSize;
        float width = t.rectTransform.rect.width;
        if (width <= 0f) return;
        while (t.fontSize > minSize && t.preferredWidth > width) t.fontSize -= 2;
    }

    private void CreateCommentPreviewUI()
    {
        // Panel
        GameObject panelObj = new GameObject("CommentPreviewPanel");
        panelObj.transform.SetParent(fullscreenCanvasGroup.transform, false);
        commentPreviewPanel = panelObj;
        
        RectTransform panelRect = panelObj.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0, 0); // Bottom stretch
        panelRect.anchorMax = new Vector2(1, 0);
        panelRect.pivot = new Vector2(0.5f, 0);
        panelRect.sizeDelta = new Vector2(0, 80);
        panelRect.anchoredPosition = new Vector2(0, 100); // Slightly above bottom (above close button)

        Image panelImg = panelObj.AddComponent<Image>();
        panelImg.color = new Color(0, 0, 0, 0.5f); // Semi-transparent black

        // Button for click interaction
        Button panelBtn = panelObj.AddComponent<Button>();
        panelBtn.transition = Selectable.Transition.None; // 터치 피드백 제거
        panelBtn.onClick.AddListener(OnCommentPreviewClicked);

        // Text
        GameObject textObj = new GameObject("PreviewText");
        textObj.transform.SetParent(panelObj.transform, false);
        previewText = textObj.AddComponent<Text>();
        previewText.font = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
        if (previewText.font == null)
            previewText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        previewText.fontSize = 24; // Larger text
        previewText.color = Color.white;
        previewText.alignment = TextAnchor.MiddleLeft;
        previewText.resizeTextForBestFit = true;
        
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(20, 0);
        textRect.offsetMax = new Vector2(-80, 0); // Space for likes

        // Like Icon (하트 아이콘 Image)
        GameObject likeIconObj = new GameObject("PreviewLikeIcon");
        likeIconObj.transform.SetParent(panelObj.transform, false);
        previewLikeIcon = likeIconObj.AddComponent<Image>();
        previewLikeIcon.preserveAspect = true;
        previewLikeIcon.raycastTarget = false;
        if (likeIcon != null) previewLikeIcon.sprite = likeIcon;
        previewLikeIcon.color = Color.white;

        RectTransform likeIconRect = likeIconObj.GetComponent<RectTransform>();
        likeIconRect.anchorMin = new Vector2(1, 0.5f);
        likeIconRect.anchorMax = new Vector2(1, 0.5f);
        likeIconRect.pivot = new Vector2(1, 0.5f);
        likeIconRect.sizeDelta = new Vector2(28, 28);
        likeIconRect.anchoredPosition = new Vector2(-52, 0);

        // Like Count (좋아요 숫자)
        GameObject likeObj = new GameObject("PreviewLike");
        likeObj.transform.SetParent(panelObj.transform, false);
        previewLikeCount = likeObj.AddComponent<Text>();
        previewLikeCount.font = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
        if (previewLikeCount.font == null)
            previewLikeCount.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        previewLikeCount.fontSize = 20;
        previewLikeCount.color = Color.white;
        previewLikeCount.alignment = TextAnchor.MiddleRight;

        RectTransform likeRect = likeObj.GetComponent<RectTransform>();
        likeRect.anchorMin = new Vector2(1, 0);
        likeRect.anchorMax = new Vector2(1, 1);
        likeRect.offsetMin = new Vector2(-45, 0);
        likeRect.offsetMax = new Vector2(-10, 0);
    }

    private void OnDoubleTapCube()
    {
        if (isCooldown)
        {
            return;
        }

        // 춤 모델(분류 anim)도 다른 장소처럼 정보 창 — 11-19 L6 「다운로드 단계 없이」 처음부터 3D 로 뜬다
        // (예전엔 큐브를 두 번 누르면 받기 창 DanceAnimController → GLB)

        // ★ 상태 일관성 검증: isFullscreen과 실제 GameObject 상태가 다른 경우 수정
        bool actualState = fullscreenCanvasGroup != null && fullscreenCanvasGroup.gameObject.activeSelf;
        if (isFullscreen != actualState)
        {
            isFullscreen = actualState;
        }

        isCooldown = true;
        StartCoroutine(ResetCooldown());

        OnDoubleTapEvent?.Invoke(this);

        // 열기/닫기 결정 (토글 전 상태 기준)
        bool shouldOpen = !isFullscreen;

        if (shouldOpen)
        {
            // 더블탭 확정 사운드 + 햅틱 (Object3DTouchHaptic 연동)
            Object3DTouchHaptic haptic = GetComponentInChildren<Object3DTouchHaptic>(true);
            if (haptic == null) haptic = GetComponent<Object3DTouchHaptic>();
            if (haptic != null)
            {
                haptic.PlayDoubleTapFeedback();
            }

            OpenFullscreen();
        }
        else
        {
            // 닫기 시도: 쿨다운 중이면 닫지 않음
            if (!canClose)
            {
                return;
            }
            CloseFullscreen();
        }
    }

    /// <summary>가까이 모달(R0926NearModal)에서 두 번 톡톡 눌렀을 때 — AR 에서 두 번 누른 것과 똑같이</summary>
    public void DoubleTapFromModal() => OnDoubleTapCube();

    /// <summary>
    /// 목록 줄의 사진을 눌렀을 때 (R0926PlaceInfo) — 이 장소를 두 번 누른 것과 같은 정보 창을 연다.
    /// 춤 모델도 다운로드 창이 아니라 정보 창으로. 다른 장소가 창을 쓰고 있으면 넘겨받는다
    /// </summary>
    public bool OpenInfo()
    {
        if (!IsReady || !isActiveAndEnabled || fullscreenCanvasGroup == null) return false;
        if (shown == this && isFullscreen && !isFadingOut && fullscreenCanvasGroup.gameObject.activeSelf) return true;   // 이미 이 장소가 떠 있다
        OnDoubleTapEvent?.Invoke(this);
        OpenFullscreen();
        return true;
    }

    // 다른 장소가 창을 넘겨받았다 — 창은 그대로 두고 이 장소만 손을 뗀다 (페이드도 멈춘다)
    private void YieldFullscreen()
    {
        if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }
        if (imageFade != null) { StopCoroutine(imageFade); imageFade = null; }
        StopSlide();   // 넘기던 것이 넘겨준 창의 사진을 바꾸지 않게 (11-27)
        isFullscreen = false;
        isFadingOut = false;
    }

    /// <summary>
    /// AR 에 아직 없는 장소의 정보 창 (목록 사진 — R0926PlaceInfo) — 장면에서 정보 창 연결을 가진 것에서 연결을 그대로 받는다.
    /// 화면 밖 빈 오브젝트라 두 번 누를 수는 없고, 창을 열고 넘기는 일만 한다. 연결을 가진 것이 없으면 null
    /// </summary>
    public static DoubleTap3D CreateInfoHost(string name)
    {
        DoubleTap3D src = null;
        foreach (var d in Resources.FindObjectsOfTypeAll<DoubleTap3D>())
        {
            if (d == null || !d.gameObject.scene.IsValid()) continue;   // 프리팹 에셋 제외
            if (d.fullscreenCanvasGroup != null && d.guidePanel != null && d.fullscreenImage != null && d.closeButton != null
                && d.infoImage1 != null && d.infoImage2 != null && d.instagramButton != null && d.previousButton != null
                && d.nextButton != null && d.nameText != null) { src = d; break; }
        }
        if (src == null) return null;
        var go = new GameObject(name);
        go.SetActive(false);   // 연결을 다 넣은 뒤에 켠다 (Start 가 그 연결로 준비)
        var dt = go.AddComponent<DoubleTap3D>();
        dt.fullscreenCanvasGroup = src.fullscreenCanvasGroup;
        dt.guidePanel = src.guidePanel;
        dt.fullscreenImage = src.fullscreenImage;
        dt.nextFullscreenImage = src.nextFullscreenImage;
        dt.infoImage1 = src.infoImage1;
        dt.infoImage2 = src.infoImage2;
        dt.instagramButton = src.instagramButton;
        dt.previousButton = src.previousButton;
        dt.nextButton = src.nextButton;
        dt.closeButton = src.closeButton;
        dt.nameText = src.nameText;
        dt.descriptionTextUI = src.descriptionTextUI;
        dt.createdByText = src.createdByText;
        dt.placeInfoTextPanel = src.placeInfoTextPanel;
        dt.commentPreviewPanel = src.commentPreviewPanel;
        dt.previewText = src.previewText;
        dt.previewLikeCount = src.previewLikeCount;
        dt.previewLikeIcon = src.previewLikeIcon;
        dt.likedSprite = src.likedSprite;
        dt.likeIcon = src.likeIcon;
        dt.tapSpeed = src.tapSpeed;
        dt.swipeThreshold = src.swipeThreshold;
        dt.fadeDuration = src.fadeDuration;
        dt.swipeSpeed = src.swipeSpeed;
        dt.slideDuration = src.slideDuration;
        dt.slideImageGap = src.slideImageGap;
        dt.slideFadeDuration = src.slideFadeDuration;
        dt.touchBlockDuration = src.touchBlockDuration;
        // 정보 글 칸은 고른 원본과 상관없이 — 원본이 우팡 큐브면 비어 있어 관광공사 장소의 주소 · 개요가 빠지고, 관광공사 큐브면 있었다
        // (장면에서 어느 쪽이 먼저 잡히느냐에 따라 달랐다). 글이 없는 장소는 HasInfoPage 가 이 칸을 건너뛴다 (11-27 35번)
        if (dt.placeInfoTextPanel == null && src.fullscreenCanvasGroup != null)
        {
            Transform pt = FindChildRecursive(src.fullscreenCanvasGroup.transform, "PlaceInfoTextPanel");
            if (pt != null) dt.placeInfoTextPanel = pt.gameObject;
        }
        dt.infoHost = true;
        go.SetActive(true);
        return dt;
    }

    // 정보 창 열기 — 두 번 누르기(OnDoubleTapCube)와 목록 사진(OpenInfo)이 함께 쓴다
    private void OpenFullscreen()
    {
        if (shown != null && shown != this) shown.YieldFullscreen();
        shown = this;
        isFullscreen = true;

        // 열릴 때 닫기 방지 쿨다운 시작
        canClose = false;
        StartCoroutine(EnableCloseAfterDelay());

        StopSlide();   // 앞서 넘기던 · 끌던 표시가 남아 있으면 도착한 첫 사진을 안 띄운다 (11-27)
        currentIndex = 0;
        isPlaceInfoPage = HasInfoPage;   // 보여 줄 정보 글이 없으면 첫 장은 첫 상세 사진 (35번)
        imageIndex = isPlaceInfoPage ? -1 : 0;

        ShowImage(imageIndex);
        UpdateInfoImages();

        // 진행 중이던 FadeOut 코루틴만 멈추고 열기 — 예전엔 코루틴을 다 멈춰 두 번 누르기 쿨다운(ResetCooldown) · 닫기 방지(EnableCloseAfterDelay)가
        // 안 풀려 그 장소를 다시 두 번 눌러도 안 열렸다 (11-27). 받던 사진은 그대로 받는다
        if (isFadingOut)
        {
            if (fadeRoutine != null) { StopCoroutine(fadeRoutine); fadeRoutine = null; }
            isFadingOut = false;
        }
        EnsurePhotos();

        fullscreenCanvasGroup.gameObject.SetActive(true);
        guidePanel.SetActive(true);

        instagramButton.onClick.RemoveAllListeners();
        instagramButton.onClick.AddListener(OnInstagramButtonClick);

        nextButton.onClick.RemoveAllListeners();
        nextButton.onClick.AddListener(ShowNextImage);
        previousButton.onClick.RemoveAllListeners();
        previousButton.onClick.AddListener(ShowPreviousImage);
        closeButton.onClick.RemoveAllListeners();
        closeButton.onClick.AddListener(CloseFullscreen);

        fadeRoutine = StartCoroutine(FadeInCanvas(fadeDuration));

        // ⭐ 코멘트 프리뷰 업데이트 + 버튼 리스너 재등록 (공유 UI — 현재 fullscreen 인스턴스로)
        if (CommentManager.Instance != null)
        {
            if (commentPreviewPanel != null)
            {
                commentPreviewPanel.SetActive(true);
                Button panelBtn = commentPreviewPanel.GetComponent<Button>();
                if (panelBtn != null)
                {
                    panelBtn.onClick.RemoveAllListeners();
                    panelBtn.onClick.AddListener(OnCommentPreviewClicked);
                }
            }
            
            RefreshCommentPreview();
        }
    }

    IEnumerator ResetCooldown()
    {
        yield return new WaitForSeconds(touchBlockDuration);
        isCooldown = false;
    }

    IEnumerator EnableCloseAfterDelay()
    {
        yield return new WaitForSeconds(1f); // 1초 동안 닫기 방지
        canClose = true;
    }

    public void ShowNextImage()
    {
        if (PhotoSlots == 0 || isSliding) return;

        // PlaceInfo 페이지에서 첫 이미지로 이동
        if (placeInfoTextPanel != null && isPlaceInfoPage)
        {
            int targetIdx = 0;
            isPlaceInfoPage = false;
            imageIndex = targetIdx;
            currentIndex++;
            slideRoutine = StartCoroutine(SlideToImage(-1, targetIdx));
            UpdatePlaceInfoVisibility();
        }
        else if (imageIndex < PhotoSlots - 1)
        {
            int targetIdx = imageIndex + 1;
            imageIndex = targetIdx;
            currentIndex++;
            slideRoutine = StartCoroutine(SlideToImage(-1, targetIdx));
        }
        else
        {
            ResetImagePosition();
        }
    }

    public void ShowPreviousImage()
    {
        if (PhotoSlots == 0 || isSliding) return;

        if (HasInfoPage && !isPlaceInfoPage && imageIndex == 0)
        {
            isPlaceInfoPage = true;
            imageIndex = -1;
            currentIndex--;
            if (currentIndex < 0) currentIndex = 0;
            slideRoutine = StartCoroutine(SlideToImage(1, -1));
            UpdatePlaceInfoVisibility();
        }
        else if (imageIndex > 0)
        {
            int targetIdx = imageIndex - 1;
            imageIndex = targetIdx;
            currentIndex--;
            if (currentIndex < 0) currentIndex = 0;
            slideRoutine = StartCoroutine(SlideToImage(1, targetIdx));
        }
        else
        {
            ResetImagePosition();
        }
    }

    private void UpdatePlaceInfoVisibility()
    {
        if (placeInfoTextPanel != null)
        {
            placeInfoTextPanel.SetActive(isPlaceInfoPage && isFullscreen);
        }
    }

    private void ShowImage(int index, bool fade = false)
    {
        if (imageFade != null) { StopCoroutine(imageFade); imageFade = null; }
        if (index == -1)
        {
            fullscreenImage.enabled = false;
        }
        else if (index >= 0 && index < imageSprites.Count)
        {
            Sprite sprite = imageSprites[index];
            // 유효하지 않은 스프라이트(null 또는 검정 텍스처)면 이미지 숨김 — 서버 로드 완료 시 갱신됨
            if (sprite == null || sprite.texture == null || sprite.texture == Texture2D.blackTexture)
            {
                fullscreenImage.enabled = false;
            }
            else
            {
                fullscreenImage.enabled = true;
                fullscreenImage.sprite = sprite;
                fullscreenImage.color = fade ? new Color(1f, 1f, 1f, 0f) : Color.white;
                if (fade && isActiveAndEnabled) imageFade = StartCoroutine(FadeImageIn(fadeDuration));

                // fullscreenImage가 guidePanel(FullScreenGuide) 뒤에 위치하도록 설정
                fullscreenImage.transform.SetAsFirstSibling();
            }
        }
        else
        {
            // imageSprites 범위 밖 (아직 로드 중) — 이미지 숨김
            fullscreenImage.enabled = false;
        }
        ResetImagePosition();
    }

    /// <summary>
    /// 드래그 방향에 따라 nextFullscreenImage에 다음/이전 이미지를 준비
    /// </summary>
    private void PrepareNextImage(int direction)
    {
        if (nextFullscreenImage == null) return;

        int targetIndex = -999;
        if (direction == -1) // 왼쪽 드래그 → 다음 이미지
        {
            if (isPlaceInfoPage && placeInfoTextPanel != null)
                targetIndex = 0;
            else if (imageIndex < PhotoSlots - 1)
                targetIndex = imageIndex + 1;
        }
        else if (direction == 1) // 오른쪽 드래그 → 이전 이미지
        {
            if (!isPlaceInfoPage && imageIndex == 0 && HasInfoPage)
                targetIndex = -1; // PlaceInfo 페이지
            else if (imageIndex > 0)
                targetIndex = imageIndex - 1;
        }

        if (targetIndex == -999)
        {
            nextFullscreenImage.enabled = false;
            return;
        }

        if (targetIndex == -1)
        {
            // PlaceInfo 페이지 (이미지 없음)
            nextFullscreenImage.enabled = false;
        }
        else if (targetIndex >= 0 && targetIndex < imageSprites.Count)
        {
            nextFullscreenImage.sprite = imageSprites[targetIndex];
            nextFullscreenImage.color = new Color(1f, 1f, 1f, 0f); // 페이드인 시작: 투명
            nextFullscreenImage.enabled = true;
            nextImageFadeTime = Time.time;

            float screenW = Screen.width;
            float posX = (direction == -1) ? (screenW + slideImageGap) : -(screenW + slideImageGap);
            if (nextImageRect != null)
                nextImageRect.anchoredPosition = new Vector2(posX, imageBasePos.y);
        }
        else
        {
            nextFullscreenImage.enabled = false;   // 아직 안 온 칸 — 비워 둔다
        }
    }

    /// <summary>
    /// 슬라이드 애니메이션으로 이미지 전환
    /// </summary>
    private IEnumerator SlideToImage(int direction, int targetIndex)
    {
        // direction: -1 = 다음(왼쪽 슬라이드), 1 = 이전(오른쪽 슬라이드)
        isSliding = true;
        float screenW = Screen.width;
        float baseY = imageBasePos.y;

        // 현재 이미지: direction 방향으로 밀려남 (간격 포함)
        Vector2 currentStart = currentImageRect.anchoredPosition;
        Vector2 currentEnd = new Vector2(direction * (screenW + slideImageGap) + imageBasePos.x, baseY);

        // 다음 이미지: 반대편에서 중앙으로 (간격 포함)
        Vector2 nextStart = (nextImageRect != null && nextFullscreenImage.enabled)
            ? nextImageRect.anchoredPosition
            : new Vector2(-direction * (screenW + slideImageGap) + imageBasePos.x, baseY);
        Vector2 nextEnd = imageBasePos;

        // targetIndex == -1은 PlaceInfo 페이지 (이미지 숨김)
        bool showNext = targetIndex >= 0 && targetIndex < imageSprites.Count;

        if (showNext && nextFullscreenImage != null)
        {
            nextFullscreenImage.sprite = imageSprites[targetIndex];
            nextFullscreenImage.enabled = true;
            if (nextImageRect != null)
                nextImageRect.anchoredPosition = nextStart;
        }

        // 슬라이드 시작 시 nextImage 알파 = 드래그 중 페이드인된 값 유지 → slideDuration 동안 1로 보간
        float nextAlphaStart = (showNext && nextFullscreenImage != null) ? nextFullscreenImage.color.a : 1f;

        float elapsed = 0f;
        while (elapsed < slideDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.SmoothStep(0f, 1f, elapsed / slideDuration);

            currentImageRect.anchoredPosition = Vector2.Lerp(currentStart, currentEnd, t);
            if (showNext && nextImageRect != null)
            {
                nextImageRect.anchoredPosition = Vector2.Lerp(nextStart, nextEnd, t);
                // 슬라이드 중 알파 보간 (현재값 → 1)
                float a = Mathf.Lerp(nextAlphaStart, 1f, t);
                nextFullscreenImage.color = new Color(1f, 1f, 1f, a);
            }

            yield return null;
        }

        // 슬라이드 완료
        if (showNext)
        {
            // nextImage가 중앙에 도착 — 위치 확정
            if (nextImageRect != null)
                nextImageRect.anchoredPosition = imageBasePos;

            // fullscreenImage를 새 스프라이트로 교체 (nextImage 뒤에 있어 보이지 않음)
            fullscreenImage.sprite = imageSprites[targetIndex];
            fullscreenImage.color = Color.white;
            fullscreenImage.enabled = true;
            currentImageRect.anchoredPosition = imageBasePos;

            // 한 프레임 대기 — fullscreenImage 렌더링 후 nextImage 숨김 (깜빡임 방지)
            yield return null;

            if (nextFullscreenImage != null)
            {
                nextFullscreenImage.enabled = false;
                if (nextImageRect != null)
                    nextImageRect.anchoredPosition = new Vector2(screenW + slideImageGap, baseY);
            }
        }
        else
        {
            // PlaceInfo 전환 — 화면 밖으로 완전히 나간 후 비활성화
            currentImageRect.anchoredPosition = currentEnd;
            yield return null;
            fullscreenImage.enabled = false;
            currentImageRect.anchoredPosition = imageBasePos;
        }

        imageTargetPos = imageBasePos;

        fullscreenImage.transform.SetAsFirstSibling();
        if (nextFullscreenImage != null)
            nextFullscreenImage.transform.SetAsFirstSibling();

        isSliding = false;
        dragDirection = 0;
        slideRoutine = null;
    }

    private void ResetImagePosition()
    {
        imageTargetPos = imageBasePos;
        if (currentImageRect != null)
        {
            currentImageRect.anchoredPosition = imageBasePos;
        }
        if (nextFullscreenImage != null)
        {
            nextFullscreenImage.enabled = false;
            if (nextImageRect != null)
                nextImageRect.anchoredPosition = new Vector2(Screen.width + slideImageGap, imageBasePos.y);
        }
        dragDirection = 0;
    }

    public void SetInfoImages(Sprite sprite1, Sprite sprite2, bool petFriendly, bool separateRestroom, string description, string name, int id = -1, string username = null, string instagramId = null, string tel = null, string address = null, string overview = null, string petInfo = null, string intro = null)
    {
        infoSprite1 = sprite1;
        infoSprite2 = sprite2;
        this.petFriendly = petFriendly;
        ApplyPetGlow(petFriendly);
        this.separateRestroom = separateRestroom;
        this.descriptionText = description;
        this.placeName = name;
        this.id = id;
        this.username = username;
        this.instagramId = instagramId;
        this.tel = tel;
        this.address = address;
        this.overview = overview;
        this.petInfo = petInfo;
        this.intro = intro;

        if (isFullscreen)
        {
            UpdateInfoImages();
        }
    }

    private void UpdateInfoImages()
    {
        infoImage1.gameObject.SetActive(petFriendly && infoSprite1 != null);
        if (petFriendly && infoSprite1 != null) infoImage1.sprite = infoSprite1;

        infoImage2.gameObject.SetActive(separateRestroom && infoSprite2 != null);
        if (separateRestroom && infoSprite2 != null) infoImage2.sprite = infoSprite2;

        instagramButton.gameObject.SetActive(!string.IsNullOrEmpty(instagramId));

        nameText.gameObject.SetActive(!string.IsNullOrEmpty(placeName) && isFullscreen);
        if (!string.IsNullOrEmpty(placeName)) R0926EmojiText.Set(nameText, placeName);   // 이름 속 이모지는 우팡 이모지 그림으로

        // Created by (username) 표시
        if (createdByText != null)
        {
            bool showCreatedBy = !string.IsNullOrEmpty(username) && isFullscreen;
            createdByText.gameObject.SetActive(showCreatedBy);
            if (showCreatedBy)
            {
                createdByText.text = CreatedByLine(username);
                FitOneLine(createdByText);
            }
        }

        if (descriptionTextUI != null)
        {
            descriptionTextUI.gameObject.SetActive(!string.IsNullOrEmpty(descriptionText) && isFullscreen);
            if (!string.IsNullOrEmpty(descriptionText)) descriptionTextUI.text = descriptionText;
        }

        if (placeInfoTextPanel != null)
        {
            placeInfoTextPanel.SetActive(isPlaceInfoPage && isFullscreen);
            if (isPlaceInfoPage && isFullscreen && placeInfoText != null)
            {
                // 항목 이름(작은 회색) 아래 값 — 12-10 효딩쓰 전달 (R0926InfoText)
                string s = R0926InfoText.Build(tel, address, intro, overview, petInfo);
                if (placeInfoText.text != s)
                {
                    placeInfoText.text = s;
                    var sr = InfoScroll();
                    if (sr != null && sr.content != null)   // 다른 장소 글은 맨 위부터 (예전엔 앞 장소에서 내린 만큼 내려간 채 열렸다)
                    {
                        sr.StopMovement();
                        sr.content.anchoredPosition = new Vector2(sr.content.anchoredPosition.x, 0f);
                    }
                }
            }
        }
    }

    private void OnInstagramButtonClick()
    {
        if (!string.IsNullOrEmpty(instagramId))
        {
            string url = $"https://www.instagram.com/{instagramId}/";
            Application.OpenURL(url);
        }
    }

    /// <summary>상세 사진 주소 — 사진은 상세를 열 때 받는다. serverFallback=false 면 목록이 비어도 우팡 서버에서 찾지 않는다 (관광공사)</summary>
    public void SetImageUrls(List<string> urls, bool serverFallback = true)
    {
        serverPhotoFallback = serverFallback;
        if (urls == null) urls = new List<string>();
        if (SameUrls(urls)) return;   // 같은 장소 정보를 다시 받은 것 — 받아 둔 사진은 그대로
        ReleasePhotos();
        imageUrls = new List<string>(urls);
        if (isFullscreen) EnsurePhotos();
    }

    private bool SameUrls(List<string> urls)
    {
        if (urls.Count != imageUrls.Count) return false;
        for (int i = 0; i < urls.Count; i++)
            if (urls[i] != imageUrls[i]) return false;
        return true;
    }

    private void EnsurePhotos()
    {
        if (photoHolder != this)
        {
            if (photoHolder != null) photoHolder.ReleasePhotos();   // 앞서 연 장소 사진은 놓아준다
            photoHolder = this;
        }
        if (photosLoading || photosLoaded) return;
        if (imageSprites.Count > 0) { photosLoaded = true; return; }   // 인스펙터에 넣어 둔 사진 (씬에 놓은 큐브)

        if (imageUrls.Count > 0) { photosLoading = true; LoadSubPhotos(imageUrls); }
        else if (serverPhotoFallback && id > 0) { photosLoading = true; StartCoroutine(FetchSubPhotosFromServer(id)); }
    }

    /// <summary>내려받은 상세 사진을 지운다 — 다시 열면 새로 받는다</summary>
    public void ReleasePhotos()
    {
        photoGeneration++;   // 받던 코루틴은 돌아와서 스스로 그만둔다
        photosLoading = photosLoaded = false;
        if (photoHolder == this) photoHolder = null;
        if (ownedPhotos.Count == 0) return;

        foreach (var s in ownedPhotos)
        {
            if (s == null) continue;
            if (s.texture != null) Destroy(s.texture);
            Destroy(s);
        }
        ownedPhotos.Clear();
        imageSprites = new List<Sprite>();
        if (isFullscreen && fullscreenImage != null) ShowImage(imageIndex);
    }

    void OnDestroy()
    {
        ReleasePhotos();
        if (shown == this) shown = null;
    }

    private void CloseFullscreen()
    {
        // 이미 FadeOut 진행 중이면 중복 실행 방지
        if (isFadingOut)
        {
            return;
        }

#if UNITY_IOS
        if (savedObjectId == this.id)
        {
            savedFullscreenState = false;
            savedObjectId = -1;
            savedImageIndex = -1;
            savedIsPlaceInfoPage = true;
        }
#endif
        isFadingOut = true;
        fadeRoutine = StartCoroutine(FadeOutCanvas(fadeDuration));
    }

    // 11-05 대표님 — 더블탭하면 가끔 페이드 없이 '띡' 하고 뜬다.
    // 여는 프레임은 무겁다(창 켜기·사진 받기 시작·진동·소리) → 다음 프레임의 deltaTime 이 0.3초를 넘으면 페이드가 한 번에 끝났다.
    // 한 프레임 쉬고 시작 · 한 프레임에 1/30초까지만 센다 · 첫 장 사진이 곧 오면 살짝(0.35초까지) 기다렸다 함께 띄운다
    IEnumerator FadeInCanvas(float duration)
    {
        // FadeOut이 진행 중이었다면 취소 상태로 간주하고 isFadingOut 리셋
        isFadingOut = false;
        fullscreenCanvasGroup.alpha = 0f;
        yield return null;

        for (float w = 0f; w < PhotoWait && photosLoading && imageIndex >= 0 && fullscreenImage != null && !fullscreenImage.enabled; w += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep))
            yield return null;

        for (float t = 0f; t < duration; t += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep))
        {
            float k = Mathf.Clamp01(t / duration);
            fullscreenCanvasGroup.alpha = k * k * (3f - 2f * k);
            yield return null;
        }

        fullscreenCanvasGroup.alpha = 1f;
    }

    // 창이 뜬 뒤에 도착한 사진 — 갑자기 나타나지 않게 서서히
    IEnumerator FadeImageIn(float duration)
    {
        for (float t = 0f; t < duration; t += Mathf.Min(Time.unscaledDeltaTime, MaxFadeStep))
        {
            float k = Mathf.Clamp01(t / duration);
            fullscreenImage.color = new Color(1f, 1f, 1f, k * k * (3f - 2f * k));
            yield return null;
        }
        fullscreenImage.color = Color.white;
        imageFade = null;
    }

    IEnumerator FadeOutCanvas(float duration)
    {
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            fullscreenCanvasGroup.alpha = Mathf.Lerp(1f, 0f, elapsed / duration);
            yield return null;
        }

        FinishClose();
    }

    public int GetId()
    {
        return id;
    }
    public string GetUsername() => username;
    public string GetName() => placeName;

    /// <summary>
    /// 애견 동반 장소 — 큐브(T5EdgeLine) 모서리를 노란 파스텔 빛으로 (2026-11-09).
    /// 재질 사본은 켤 때만 만든다 — 끌 때 원본 재질이면 그대로 둔다. GLB 처럼 _PetGlow 가 없는 재질은 건너뛴다.
    /// </summary>
    private void ApplyPetGlow(bool on)
    {
        if (petGlowRenderer == null) petGlowRenderer = GetComponent<Renderer>();
        Material shared = petGlowRenderer != null ? petGlowRenderer.sharedMaterial : null;
        if (shared == null || !shared.HasProperty(PetGlowId)) return;
        float want = on ? 1f : 0f;
        if (Mathf.Approximately(shared.GetFloat(PetGlowId), want)) return;
        petGlowRenderer.material.SetFloat(PetGlowId, want);
    }

    public void ResetData()
    {
        // 진행 중인 이미지 로딩 코루틴 중단 (이전 장소 사진이 새 오브젝트에 표시되는 것 방지)
        StopAllCoroutines();
        StopSlide();          // 멈춘 코루틴이 풀어 주던 표시 — 풀로 돌려 다른 장소가 쓸 때 남지 않게 (11-27)
        isCooldown = false;
        canClose = true;

        fadeRoutine = null;
        imageFade = null;
        // fullscreen 열려있으면 닫기
        if (isFullscreen)
        {
            isFullscreen = false;
            isFadingOut = false;
            if (fullscreenCanvasGroup != null)
                fullscreenCanvasGroup.gameObject.SetActive(false);
        }
        if (shown == this) shown = null;

        infoSprite1 = null;
        infoSprite2 = null;
        petFriendly = false;
        ApplyPetGlow(false);
        separateRestroom = false;
        descriptionText = null;
        placeName = null;
        id = -1;
        username = null;
        instagramId = null;
        tel = null;
        address = null;
        overview = null;
        petInfo = null;
        intro = null;
        InfoSource = null;
        infoPageHidden = false;
        ReleasePhotos();
        imageUrls.Clear();
        serverPhotoFallback = true;
    }

    /// <summary>
    /// 씬 배치 Cube용: 부모/조상 오브젝트 이름에서 id 파싱 시도
    /// 패턴: "0132_Cube_집" -> id=132, placeName="집"
    /// </summary>
    private void TryParseIdFromHierarchy()
    {
        Transform current = transform;

        // 자신과 부모들의 이름 확인
        while (current != null)
        {
            string objName = current.gameObject.name;

            // "0132_Cube_집" 또는 "Place_132_cube" 패턴 파싱
            if (TryParseNamePattern(objName))
            {
                return;
            }

            current = current.parent;
        }
    }

    /// <summary>
    /// 오브젝트 이름에서 id와 placeName 파싱
    /// </summary>
    private bool TryParseNamePattern(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;

        // 패턴 1: "0132_Cube_집" 또는 "132_Cube_집" (숫자 + _Cube_ + 이름)
        var match1 = System.Text.RegularExpressions.Regex.Match(name, @"^(\d+)_Cube_(.+)$");
        if (match1.Success)
        {
            if (int.TryParse(match1.Groups[1].Value, out int parsedId) && parsedId > 0)
            {
                id = parsedId;
                if (string.IsNullOrEmpty(placeName))
                {
                    placeName = match1.Groups[2].Value;
                }
                return true;
            }
        }

        // 패턴 2: "Place_132_cube" (DataManager 생성 패턴)
        var match2 = System.Text.RegularExpressions.Regex.Match(name, @"Place_(\d+)_");
        if (match2.Success)
        {
            if (int.TryParse(match2.Groups[1].Value, out int parsedId))
            {
                id = parsedId;
                return true;
            }
        }

        // 패턴 3: 이름에 숫자만 있는 경우 (예: "132")
        if (int.TryParse(name, out int directId) && directId > 0)
        {
            id = directId;
            return true;
        }

        return false;
    }

    private void OnCommentPreviewClicked()
    {

        if (!isFullscreen)
        {
            return;
        }

        if (CommentManager.Instance != null && this.id != -1)
        {
            CommentManager.Instance.OpenCommentPanel(this.id, this.placeName);
        }
    }

    private IEnumerator FetchSubPhotosFromServer(int locationId)
    {
        int gen = photoGeneration;
        List<string> allSubPhotos = null;

        using (UnityWebRequest request = UnityWebRequest.Get($"{ApiConfig.MAIN_SERVER}/locations/{locationId}"))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();

            if (gen != photoGeneration) yield break;   // 그사이 놓아줬거나 다른 장소가 됐다 (풀 재활용)
            if (request.result == UnityWebRequest.Result.Success)
                allSubPhotos = ParseSubPhotosFromJson(request.downloadHandler.text);
        }

        if (allSubPhotos != null && allSubPhotos.Count > 0)
            LoadSubPhotos(allSubPhotos);
        else
            photosLoading = false;   // 없거나 못 받았다 — 다음에 열 때 다시 본다
    }

    private List<string> ParseSubPhotosFromJson(string json)
    {
        List<string> photos = new List<string>();

        try
        {
            int startIndex = json.IndexOf("\"sub_photos\":");
            if (startIndex == -1) return photos;

            int bracketStart = json.IndexOf('[', startIndex);
            if (bracketStart == -1) return photos;

            int depth = 0;
            int bracketEnd = bracketStart;
            for (int i = bracketStart; i < json.Length; i++)
            {
                if (json[i] == '[') depth++;
                else if (json[i] == ']') depth--;

                if (depth == 0)
                {
                    bracketEnd = i;
                    break;
                }
            }

            string subPhotosStr = json.Substring(bracketStart, bracketEnd - bracketStart + 1);

            int pos = 0;
            while (pos < subPhotosStr.Length)
            {
                int quoteStart = subPhotosStr.IndexOf('"', pos);
                if (quoteStart == -1) break;

                int quoteEnd = subPhotosStr.IndexOf('"', quoteStart + 1);
                if (quoteEnd == -1) break;

                string photoUrl = subPhotosStr.Substring(quoteStart + 1, quoteEnd - quoteStart - 1);
                if (!string.IsNullOrEmpty(photoUrl) && (photoUrl.Contains("uploads/") || photoUrl.StartsWith("http")))
                {
                    photos.Add(photoUrl);
                }

                pos = quoteEnd + 1;
            }
        }
        catch (System.Exception)
        {
            // JSON 파싱 실패 시 무시 (빈 리스트 반환)
        }

        return photos;
    }

    // 한 번 받기 — 칸마다 따로 도착하지만 붙이기는 차례대로 (못 받은 칸은 건너뛴다)
    private sealed class PhotoBatch
    {
        public int gen, next;
        public Texture2D[] got;
        public bool[] arrived;
    }

    // 디스크 캐시(SubPhotoCache)에서 — 첫 장이 혼자 먼저, 나머지는 함께. 도착은 캐시 쪽이 알려 준다
    // (이 오브젝트의 코루틴이 아니라서, 꺼지거나 풀로 돌아간 뒤에 늦게 온 사진도 놓치지 않고 지운다)
    private void LoadSubPhotos(List<string> photoUrls)
    {
        var urls = new List<string>(photoUrls);
        expectedPhotos = urls.Count;
        if (urls.Count == 0) { photosLoading = false; return; }
        var b = new PhotoBatch { gen = photoGeneration, got = new Texture2D[urls.Count], arrived = new bool[urls.Count] };
        for (int i = 0; i < urls.Count; i++)
        {
            int k = i;
            SubPhotoCache.Load(urls[k], k == 0 ? SubPhotoCache.Prio.First : SubPhotoCache.Prio.Normal, tex => OnPhotoArrived(b, k, tex));
        }
    }

    private void OnPhotoArrived(PhotoBatch b, int k, Texture2D tex)
    {
        b.got[k] = tex;
        b.arrived[k] = true;
        if (b.gen != photoGeneration)   // 그사이 놓아줬거나(다른 장소를 엶) 다른 장소가 됐다(풀 재활용) — 아직 안 붙인 것은 지운다
        {
            for (int i = b.next; i < b.got.Length; i++)
                if (b.got[i] != null) { Destroy(b.got[i]); b.got[i] = null; }
            return;
        }
        for (; b.next < b.got.Length && b.arrived[b.next]; b.next++)
        {
            Texture2D texture = b.got[b.next];
            b.got[b.next] = null;
            if (texture == null) continue;
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            ownedPhotos.Add(sprite);
            imageSprites.Add(sprite);   // 보고 있는 칸이면 Update 가 바로 띄운다
        }
        if (b.next < b.got.Length) return;
        photosLoading = false;
        photosLoaded = imageSprites.Count > 0;   // 하나도 못 받았으면 다음에 열 때 다시
    }

    // 두 번 누르기의 첫 번째일 수 있다 — 앞 사진 세 장을 디스크로 먼저 받기 시작 (한 번만 누르고 말면 1시간 뒤 지워진다)
    private void PrefetchOnTap()
    {
        if (infoHost || photosLoading || photosLoaded) return;
        for (int i = 0; i < imageUrls.Count && i < 3; i++)
            SubPhotoCache.Prefetch(imageUrls[i], i == 0 ? SubPhotoCache.Prio.First : SubPhotoCache.Prio.Normal);
    }

    // 한 번 누르기 (두 번 누르기의 첫 번째일 수도) — 사진을 먼저 받기 시작 · 올린 3D 모델이면 그 모델의 움직임 10초 정도
    // (11-19 대표님 L7 「기본은 움직임 없이(멈춤) · 누르면 그 모델이 가진 움직임을 10초 정도 하고 멈춤」 — 두 번 누르기는 기다리지 않고 그대로 바로 연다)
    private void OnSingleTap()
    {
        PrefetchOnTap();
        // 3D 프리팹은 이 칸(GLBContainer)에도 쉬는 로더가 하나 있고 받기는 DataManager 가 루트에 붙인 로더가 한다 — 위로 있는 로더 모두에게 (켜 둔 것만 움직인다)
        foreach (GLBModelLoader glb in GetComponentsInParent<GLBModelLoader>()) glb.PlayMotion();
    }

}
