using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using UnityEngine.EventSystems;
using System;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// 팔로우/팔로워 목록 관리 (독립 스크립트)
/// ProfileManager와 분리하여 단순하고 확실한 동작 보장
/// </summary>
public class FollowManager : MonoBehaviour
{
    public static FollowManager Instance { get; private set; }

    [Header("=== Main Panel ===")]
    public GameObject panel;
    public Text titleText;
    public Button closeButton;

    [Header("=== Tabs ===")]
    public Button followersTab;
    public Button followingTab;
    public Image followersTabLine;
    public Image followingTabLine;

    [Header("=== Search ===")]
    public InputField searchInput;
    public Button searchClearButton;

    [Header("=== Content ===")]
    public ScrollRect scrollRect;
    public Transform contentParent;

    [Header("=== Item Template ===")]
    public GameObject itemTemplate;

    [Header("=== Item Prefab (프리팹 수정 시 레이아웃 변경 가능) ===")]
    [Tooltip("Assets/Prefabs/FollowListItem 프리팹 - 에디터에서 수정 후 저장하면 레이아웃 반영")]
    public GameObject itemPrefab;

    [Header("=== Button Colors ===")]
    public Color followButtonColor = new Color(0.35f, 0.45f, 0.95f, 1f);
    public Color followingButtonColor = new Color(0.3f, 0.3f, 0.35f, 1f);
    public Color followTextColor = new Color(0.082f, 0.094f, 0.106f, 1f);   // 흰 '팔로우' 알약 위 글자
    public Color followingTextColor = Color.white;
    public Color newFollowerColor = new Color(1f, 1f, 1f, 0.10f);   // 새 팔로워 알림으로 열었을 때 그 줄을 잠깐 밝히는 색

    [Header("=== Font Sizes ===")]
    public int titleFontSize = 60;
    public int tabFontSize = 50;

    [Header("=== Font Settings ===")]
    [Tooltip("기본 폰트 (AppleSDGothicNeoM)")]
    public Font customFont;
    [Tooltip("기본 폰트 사이즈")]
    public int defaultFontSize = 60;

    [Header("=== Colors ===")]
    public Color activeTabColor = Color.white;
    public Color inactiveTabColor = new Color(0.5f, 0.5f, 0.5f, 1f);
    public Color activeLineColor = new Color(0.91f, 0.33f, 0.51f, 1f); // 핑크

    [Header("=== Unfollow Confirmation Dialog ===")]
    public GameObject unfollowConfirmDialog;
    public Text unfollowConfirmText;
    public Button unfollowConfirmButton;
    public Button unfollowCancelButton;

    // 언팔로우 확인 대기 중인 데이터
    private string pendingUnfollowUserId;
    private string pendingUnfollowUsername;
    private Button pendingUnfollowButton;

    // 현재 상태
    private bool showingFollowers = true;
    private string currentUserId;
    private string currentUsername;
    private string currentSearchQuery = "";

    // 데이터
    private List<FollowUserData> followersList = new List<FollowUserData>();
    private List<FollowUserData> followingList = new List<FollowUserData>();
    private bool tabSliding;     // 탭이 밀려 나가는 동안 받은 목록은 들어올 때 그린다
    private bool followChanged;  // 여기서 팔로우·취소했으면 뒤의 프로필 숫자를 새로 받는다
    private string pinUsername;  // 새 팔로워 알림으로 열었을 때 — 그 사람을 맨 위에 (프로필 보고 돌아와도)
    private bool pinFlash;       // 그 줄을 처음 그릴 때 한 번 밝힌다

    // 생성된 아이템들
    private List<GameObject> createdItems = new List<GameObject>();

    // 스와이프 핸들러
    private SwipeHandler swipeHandler;

    // 프로필에서 돌아올 때 FollowPanel 재표시를 위한 플래그
    public static bool returnToFollowPanel = false;
    private static bool wasShowingFollowers = true;
    private static string savedUserId;
    private static string savedUsername;

#if UNITY_EDITOR
    public static string EditorBase;   // 플레이 시험 — 목록을 내 PC 시험 서버에서 받는다 (운영 서버에 시험 아이디로 묻지 않게)
    private string BASE_URL => string.IsNullOrEmpty(EditorBase) ? ApiConfig.MAIN_SERVER : EditorBase;
#else
    private string BASE_URL => ApiConfig.MAIN_SERVER;
#endif

    void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        // 필드 자동 연결
        AutoConnectFields();

        // 커스텀 폰트 로드 (AppleSDGothicNeoM)
        if (customFont == null)
        {
            customFont = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
            if (customFont == null)
            {
                customFont = Resources.Load<Font>("AppleSDGothicNeoM");
            }
        }

        // 버튼 리스너
        if (closeButton != null)
            closeButton.onClick.AddListener(Close);
        if (followersTab != null)
            followersTab.onClick.AddListener(() => SwitchTab(true));
        if (followingTab != null)
            followingTab.onClick.AddListener(() => SwitchTab(false));

        // 검색창 리스너
        if (searchInput != null)
        {
            searchInput.onValueChanged.AddListener(OnSearchInputChanged);
        }
        if (searchClearButton != null)
        {
            searchClearButton.onClick.AddListener(ClearSearch);
        }

        // 초기 상태: 패널 숨김
        if (panel != null)
            panel.SetActive(false);

        // 템플릿 숨김
        if (itemTemplate != null)
            itemTemplate.SetActive(false);

        // 언팔로우 확인 다이얼로그 버튼 리스너
        if (unfollowConfirmButton != null)
            unfollowConfirmButton.onClick.AddListener(OnUnfollowConfirmed);
        if (unfollowCancelButton != null)
            unfollowCancelButton.onClick.AddListener(HideUnfollowConfirmDialog);

        // 언팔로우 확인 다이얼로그 숨김
        if (unfollowConfirmDialog != null)
            unfollowConfirmDialog.SetActive(false);
    }

    /// <summary>
    /// Inspector에서 연결 안 된 필드들을 자동으로 찾아서 연결
    /// </summary>
    private void AutoConnectFields()
    {
        // Panel 찾기 - 씬 전체에서 검색
        if (panel == null)
        {
            // 이름으로 찾기
            GameObject found = GameObject.Find("FollowPanel");
            if (found != null)
                panel = found;
        }

        if (panel == null)
        {
            Debug.LogError("[FollowManager] FollowPanel을 찾을 수 없습니다.");
            return;
        }

        // 재귀적으로 자식 찾기 헬퍼
        Transform FindChildRecursive(Transform parent, string name)
        {
            Transform found = parent.Find(name);
            if (found != null) return found;

            foreach (Transform child in parent)
            {
                found = FindChildRecursive(child, name);
                if (found != null) return found;
            }
            return null;
        }

        // Header 관련 - 재귀 검색
        if (closeButton == null)
        {
            Transform closeBtn = FindChildRecursive(panel.transform, "CloseButton");
            if (closeBtn != null)
                closeButton = closeBtn.GetComponent<Button>();
        }

        if (titleText == null)
        {
            Transform title = FindChildRecursive(panel.transform, "Title");
            if (title != null)
                titleText = title.GetComponent<Text>();
        }

        // TabBar 관련 - 재귀 검색
        if (followersTab == null)
        {
            Transform tab = FindChildRecursive(panel.transform, "FollowersTab");
            if (tab != null)
                followersTab = tab.GetComponent<Button>();
        }

        if (followingTab == null)
        {
            Transform tab = FindChildRecursive(panel.transform, "FollowingTab");
            if (tab != null)
                followingTab = tab.GetComponent<Button>();
        }

        if (followersTabLine == null && followersTab != null)
        {
            Transform line = followersTab.transform.Find("Line");
            if (line != null)
                followersTabLine = line.GetComponent<Image>();
        }

        if (followingTabLine == null && followingTab != null)
        {
            Transform line = followingTab.transform.Find("Line");
            if (line != null)
                followingTabLine = line.GetComponent<Image>();
        }

        // SearchInput 찾기
        if (searchInput == null)
        {
            Transform searchTr = FindChildRecursive(panel.transform, "SearchInput");
            if (searchTr != null)
                searchInput = searchTr.GetComponent<InputField>();
        }

        // SearchClearButton 찾기
        if (searchClearButton == null)
        {
            Transform clearBtn = FindChildRecursive(panel.transform, "SearchClearButton");
            if (clearBtn != null)
                searchClearButton = clearBtn.GetComponent<Button>();
        }

        // ScrollRect 찾기
        if (scrollRect == null)
        {
            Transform scrollArea = FindChildRecursive(panel.transform, "ScrollArea");
            if (scrollArea != null)
                scrollRect = scrollArea.GetComponent<ScrollRect>();
        }

        // Content 찾기
        if (contentParent == null)
        {
            Transform content = FindChildRecursive(panel.transform, "Content");
            if (content != null)
                contentParent = content;
        }

        // ItemTemplate 찾기
        if (itemTemplate == null)
        {
            Transform template = FindChildRecursive(panel.transform, "ItemTemplate");
            if (template != null)
                itemTemplate = template.gameObject;
        }

        // 언팔로우 확인 다이얼로그 찾기
        if (unfollowConfirmDialog == null)
        {
            Transform dialog = FindChildRecursive(panel.transform, "UnfollowConfirmDialog");
            if (dialog != null)
                unfollowConfirmDialog = dialog.gameObject;
        }

        if (unfollowConfirmDialog != null)
        {
            if (unfollowConfirmText == null)
            {
                Transform txt = FindChildRecursive(unfollowConfirmDialog.transform, "ConfirmText");
                if (txt != null)
                    unfollowConfirmText = txt.GetComponent<Text>();
            }

            if (unfollowConfirmButton == null)
            {
                Transform btn = FindChildRecursive(unfollowConfirmDialog.transform, "ConfirmButton");
                if (btn != null)
                    unfollowConfirmButton = btn.GetComponent<Button>();
            }

            if (unfollowCancelButton == null)
            {
                Transform btn = FindChildRecursive(unfollowConfirmDialog.transform, "CancelButton");
                if (btn != null)
                    unfollowCancelButton = btn.GetComponent<Button>();
            }
        }
    }

    void Start()
    {
        // 초기화 코드 (필요시 추가)
    }

    void Update()
    {
        // 프로필에서 돌아올 때 FollowPanel 재표시
        if (returnToFollowPanel)
        {
            returnToFollowPanel = false;

            string pin = pinUsername;
            if (wasShowingFollowers)
                ShowFollowers(savedUserId, savedUsername);
            else
                ShowFollowing(savedUserId, savedUsername);
            pinUsername = pin;
        }
    }

    /// <summary>
    /// 스와이프 핸들러 초기화
    /// </summary>
    private void SetupSwipeHandler()
    {
        if (scrollRect == null) return;

        // 기존 핸들러 제거
        swipeHandler = scrollRect.GetComponent<SwipeHandler>();
        if (swipeHandler == null)
        {
            swipeHandler = scrollRect.gameObject.AddComponent<SwipeHandler>();
        }

        // 이벤트 연결
        swipeHandler.OnSwipeLeft -= OnSwipeLeft;
        swipeHandler.OnSwipeRight -= OnSwipeRight;
        swipeHandler.OnSwipeLeft += OnSwipeLeft;
        swipeHandler.OnSwipeRight += OnSwipeRight;
    }

    private void OnSwipeLeft()
    {
        // 왼쪽 스와이프: 팔로잉(왼쪽) → 팔로워(오른쪽)
        if (!showingFollowers)
        {
            SwitchTab(true);
        }
    }

    private void OnSwipeRight()
    {
        // 오른쪽 스와이프: 팔로워(오른쪽) → 팔로잉(왼쪽). 첫 칸(팔로잉)에서는 앞 화면(프로필)으로 — 머리 줄 ‹ 를 누른 것과 같은 길
        // (12-05 대표님 「'팔로잉 / 팔로워' 탭에 있어서도 좌측에서 우측으로 스와이프하면 이전페이지로」 — 목록 창 첫 쪽에서 오른쪽으로 밀면 앞 쪽으로 가는 것과 같다)
        if (showingFollowers) SwitchTab(false);
        else Back();
    }

    // ‹ 와 같은 길 — 창이 내려가며 닫히고 프로필이 돌아온다 (덮개 R0926CloseProxy 가 없으면 바로)
    private void Back()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        if (unfollowConfirmDialog != null && unfollowConfirmDialog.activeInHierarchy) return;
        foreach (var px in panel.GetComponentsInChildren<R0926CloseProxy>(true))
            if (px.Real != null && (px.Real == closeButton || px.Real.name == "BackButton")) { px.Run(); return; }   // 도크 X(메인으로) 덮개는 빼고
        Close();
    }

    /// <summary>
    /// 패널의 모든 폰트를 커스텀 폰트로 변경
    /// </summary>
    private void ApplyCustomFonts()
    {
        if (panel == null) return;

        // 패널 내 모든 Text 컴포넌트 찾아서 폰트 적용
        if (customFont != null)
        {
            Text[] allTexts = panel.GetComponentsInChildren<Text>(true);
            foreach (Text txt in allTexts)
            {
                txt.font = customFont;
            }
        }

        // 타이틀 폰트 크기
        if (titleText != null)
        {
            if (customFont != null) titleText.font = customFont;
            titleText.fontSize = titleFontSize;
        }

        // 탭 텍스트 폰트 크기
        if (followersTab != null)
        {
            Text txt = followersTab.GetComponentInChildren<Text>();
            if (txt != null)
            {
                if (customFont != null) txt.font = customFont;
                txt.fontSize = tabFontSize;
            }
        }
        if (followingTab != null)
        {
            Text txt = followingTab.GetComponentInChildren<Text>();
            if (txt != null)
            {
                if (customFont != null) txt.font = customFont;
                txt.fontSize = tabFontSize;
            }
        }

        // 프리팹 사용 시에는 프리팹의 레이아웃을 유지 (하드코딩 사이즈 변경 없음)
    }

    /// <summary>
    /// 버튼 텍스트 다국어 지원
    /// </summary>
    private string GetLocalizedText(string key, string fallbackKo)
    {
        if (LocalizationManager.Instance != null)
        {
            string text = LocalizationManager.Instance.GetText(key);
            if (!string.IsNullOrEmpty(text) && text != key)
                return text;
        }

        string langCode = AppLanguage.AsSystemLanguage() switch
        {
            SystemLanguage.Korean => "ko",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Chinese or SystemLanguage.ChineseSimplified or SystemLanguage.ChineseTraditional => "zh",
            SystemLanguage.Spanish => "es",
            _ => "en"
        };

        return key switch
        {
            "follow_btn" => langCode switch { "ko" => "팔로우", "ja" => "フォロー", "zh" => "关注", "es" => "Seguir", _ => "Follow" },
            "following_btn" => langCode switch { "ko" => "팔로잉", "ja" => "フォロー中", "zh" => "已关注", "es" => "Siguiendo", _ => "Following" },
            "message_btn" => langCode switch { "ko" => "메시지", "ja" => "メッセージ", "zh" => "消息", "es" => "Mensaje", _ => "Message" },
            "dm_btn" => langCode switch { "ko" => "메시지", "ja" => "メッセージ", "zh" => "消息", "es" => "Mensaje", _ => "Message" },
            _ => fallbackKo
        };
    }

    /// <summary>
    /// 팔로워 목록 열기
    /// </summary>
    public void ShowFollowers(string userId, string username)
    {
        pinUsername = null;
        pinFlash = false;
        currentUserId = userId;
        currentUsername = username;
        showingFollowers = true;
        currentSearchQuery = ""; // 검색어 초기화

        // 프로필에서 돌아올 때를 위해 상태 저장
        savedUserId = userId;
        savedUsername = username;
        wasShowingFollowers = true;

        if (titleText != null)
            titleText.text = username;

        if (panel != null)
            panel.SetActive(true);

        // 검색창 초기화 + 다국어 플레이스홀더 적용
        if (searchInput != null)
        {
            searchInput.text = "";
            ApplySearchPlaceholderLocalization();
        }

        // 커스텀 폰트 적용
        ApplyCustomFonts();

        // 스와이프 핸들러 설정
        SetupSwipeHandler();

        UpdateTabUI();
        LoadData();
    }

    /// <summary>새 팔로워 알림을 누름 — 내 팔로워 탭을 열고 그 사람을 맨 위에 두고 잠깐 밝힌다</summary>
    public void ShowNewFollower(string userId, string username, string followerUsername)
    {
        ShowFollowers(userId, username);
        pinUsername = string.IsNullOrEmpty(followerUsername) ? null : followerUsername;
        pinFlash = pinUsername != null;
    }

    /// <summary>
    /// 팔로잉 목록 열기
    /// </summary>
    public void ShowFollowing(string userId, string username)
    {
        pinUsername = null;
        pinFlash = false;
        currentUserId = userId;
        currentUsername = username;
        showingFollowers = false;
        currentSearchQuery = ""; // 검색어 초기화

        // 프로필에서 돌아올 때를 위해 상태 저장
        savedUserId = userId;
        savedUsername = username;
        wasShowingFollowers = false;

        if (titleText != null)
            titleText.text = username;

        if (panel != null)
            panel.SetActive(true);

        // 검색창 초기화 + 다국어 플레이스홀더 적용
        if (searchInput != null)
        {
            searchInput.text = "";
            ApplySearchPlaceholderLocalization();
        }

        // 커스텀 폰트 적용
        ApplyCustomFonts();

        // 스와이프 핸들러 설정
        SetupSwipeHandler();

        UpdateTabUI();
        LoadData();
    }

    /// <summary>
    /// 검색 플레이스홀더에 다국어 적용
    /// </summary>
    private void ApplySearchPlaceholderLocalization()
    {
        if (searchInput != null && searchInput.placeholder != null)
        {
            Text placeholderText = searchInput.placeholder as Text;
            if (placeholderText != null && LocalizationManager.Instance != null)
            {
                placeholderText.text = LocalizationManager.Instance.GetText("search_id_placeholder");
            }
        }
    }

    /// <summary>
    /// 패널 닫기 (프로필 패널로 돌아가기)
    /// </summary>
    public void Close()
    {
        if (panel != null)
            panel.SetActive(false);

        ClearItems();

        // 프로필 패널로 돌아가기
        ReturnToProfile();
    }

    /// <summary>
    /// 프로필 패널로 돌아가기
    /// </summary>
    private void ReturnToProfile()
    {
        // ProfileManager의 fullProfilePanel 표시
        var pm = ProfileManager.Instance;
        if (pm != null && pm.fullProfilePanel != null)
        {
            // 알림으로 바로 연 목록 — 뒤에 프로필이 없다(예전엔 지난번 프로필 화면이 그대로 떴다)
            if (pm.CurrentProfileId != currentUserId)
                pm.ShowProfile(currentUserId);
            else
            {
                pm.fullProfilePanel.SetActive(true);
                if (followChanged) pm.RefreshCurrentProfile();
            }
        }
        followChanged = false;
    }

    /// <summary>
    /// 탭 전환
    /// </summary>
    private void SwitchTab(bool followers)
    {
        if (showingFollowers == followers) return;

        // 슬라이드 방향 결정:
        // - 팔로워(오른쪽 탭)로 가면 → 새 콘텐츠가 오른쪽에서 들어옴 (slideFromLeft = false)
        // - 팔로잉(왼쪽 탭)으로 가면 → 새 콘텐츠가 왼쪽에서 들어옴 (slideFromLeft = true)
        bool slideFromLeft = !followers;

        showingFollowers = followers;
        UpdateTabUI();

        // 탭을 바꿀 때마다 새로 받는다 — 예전엔 처음 연 탭만 받아 맞팔한 사람이 '팔로잉'에 안 떴다
        LoadData();

        // 슬라이드 애니메이션과 함께 탭 전환
        StartCoroutine(SwitchTabWithSlide(slideFromLeft));
    }

    /// <summary>
    /// 슬라이드 애니메이션과 함께 탭 전환
    /// </summary>
    private IEnumerator SwitchTabWithSlide(bool slideFromLeft)
    {
        if (contentParent == null) yield break;

        RectTransform contentRect = contentParent.GetComponent<RectTransform>();
        if (contentRect == null) yield break;

        float duration = 0.2f;
        float slideDistance = 300f;

        // 현재 위치 저장
        Vector2 originalPos = contentRect.anchoredPosition;

        // 1. 슬라이드 아웃 (현재 방향 반대로)
        float elapsed = 0f;
        Vector2 outTarget = originalPos + new Vector2(slideFromLeft ? slideDistance : -slideDistance, 0);

        tabSliding = true;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            t = t * t * (3f - 2f * t); // SmoothStep
            contentRect.anchoredPosition = Vector2.Lerp(originalPos, outTarget, t);
            yield return null;
        }

        // 2. 데이터 변경
        tabSliding = false;
        DisplayCurrentList();

        // 3. 반대쪽에서 시작
        Vector2 inStart = originalPos + new Vector2(slideFromLeft ? -slideDistance : slideDistance, 0);
        contentRect.anchoredPosition = inStart;

        // 4. 슬라이드 인
        elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            t = t * t * (3f - 2f * t); // SmoothStep
            contentRect.anchoredPosition = Vector2.Lerp(inStart, originalPos, t);
            yield return null;
        }

        contentRect.anchoredPosition = originalPos;
    }

    #region Search

    /// <summary>
    /// 검색어 변경 시 호출
    /// </summary>
    private void OnSearchInputChanged(string query)
    {
        if (searchClearButton != null)
            searchClearButton.gameObject.SetActive(!string.IsNullOrEmpty(query));
        currentSearchQuery = query.Trim().ToLower();
        DisplayCurrentList();
    }

    /// <summary>
    /// 검색 초기화
    /// </summary>
    private void ClearSearch()
    {
        if (searchInput != null)
            searchInput.text = "";
        currentSearchQuery = "";
        DisplayCurrentList();
    }

    #endregion

    /// <summary>
    /// 탭 UI 업데이트
    /// </summary>
    private void UpdateTabUI()
    {
        // 팔로워 탭
        if (followersTab != null)
        {
            Text txt = followersTab.GetComponentInChildren<Text>();
            if (txt != null)
                txt.color = showingFollowers ? activeTabColor : inactiveTabColor;
        }
        if (followersTabLine != null)
            followersTabLine.color = showingFollowers ? activeLineColor : Color.clear;

        // 팔로잉 탭
        if (followingTab != null)
        {
            Text txt = followingTab.GetComponentInChildren<Text>();
            if (txt != null)
                txt.color = !showingFollowers ? activeTabColor : inactiveTabColor;
        }
        if (followingTabLine != null)
            followingTabLine.color = !showingFollowers ? activeLineColor : Color.clear;
    }

    /// <summary>
    /// 데이터 로드
    /// </summary>
    private void LoadData()
    {
        if (showingFollowers)
            StartCoroutine(FetchFollowers());
        else
            StartCoroutine(FetchFollowing());
    }

    /// <summary>
    /// 현재 목록 표시 (검색 필터링 + 정렬 적용)
    /// </summary>
    private void DisplayCurrentList()
    {
        ClearItems();

        List<FollowUserData> dataList = showingFollowers ? followersList : followingList;
        string listType = showingFollowers ? "팔로워" : "팔로잉";

        // 1. 검색 필터링
        List<FollowUserData> filteredList = FilterList(dataList, currentSearchQuery);

        // 2. 정렬 (내가 팔로우하는 유저 우선 → 팔로워 많은 순)
        List<FollowUserData> sortedList = SortList(filteredList);

        // 3. 새 팔로워 알림으로 열었으면 그 사람을 맨 위로
        int pinAt = showingFollowers && pinUsername != null
            ? sortedList.FindIndex(u => string.Equals(u.username, pinUsername, StringComparison.OrdinalIgnoreCase))
            : -1;
        if (pinAt > 0)
        {
            var pinned = sortedList[pinAt];
            sortedList.RemoveAt(pinAt);
            sortedList.Insert(0, pinned);
        }

        if (contentParent == null)
        {
            Debug.LogError("[FollowManager] contentParent가 null입니다!");
            return;
        }

        // 프리팹 우선, 없으면 씬 템플릿 사용
        GameObject template = itemPrefab != null ? itemPrefab : itemTemplate;
        if (template == null)
        {
            Debug.LogError("[FollowManager] itemPrefab/itemTemplate이 null입니다!");
            return;
        }

        foreach (var user in sortedList)
        {
            GameObject item = Instantiate(template, contentParent);
            item.SetActive(true);
            item.name = $"Item_{user.username}";

            // 아이템 설정
            SetupItem(item, user);
            createdItems.Add(item);
        }

        if (pinAt >= 0 && pinFlash && createdItems.Count > 0)
        {
            pinFlash = false;
            var bg = createdItems[0].GetComponent<Image>();
            if (bg != null) StartCoroutine(FlashRow(bg));
        }

        // 스크롤 맨 위로
        if (scrollRect != null)
            scrollRect.verticalNormalizedPosition = 1f;
    }

    /// <summary>
    /// 리스트 검색 필터링
    /// </summary>
    private List<FollowUserData> FilterList(List<FollowUserData> list, string query)
    {
        if (string.IsNullOrEmpty(query))
            return new List<FollowUserData>(list);

        return list.FindAll(user =>
            user.username != null && user.username.ToLower().Contains(query)
        );
    }

    /// <summary>
    /// 리스트 정렬
    /// 1순위: 내가 팔로우하는 유저 우선 (isFollowing = true)
    /// 2순위: 팔로워 수가 많은 순 (followerCount DESC)
    /// </summary>
    private List<FollowUserData> SortList(List<FollowUserData> list)
    {
        List<FollowUserData> sorted = new List<FollowUserData>(list);
        sorted.Sort((a, b) =>
        {
            // 1순위: isFollowing (true가 먼저)
            if (a.isFollowing != b.isFollowing)
                return b.isFollowing.CompareTo(a.isFollowing); // true > false

            // 2순위: followerCount (높은 순)
            return b.followerCount.CompareTo(a.followerCount);
        });
        return sorted;
    }

    /// <summary>
    /// 아이템 설정
    /// </summary>
    private void SetupItem(GameObject item, FollowUserData user)
    {
        // Avatar 설정 - 중앙 캐시 시스템 사용
        Transform avatarTr = item.transform.Find("Avatar");
        if (avatarTr != null)
        {
            ProfileManager.LoadAvatarWithMaskAsync(user.userId, user.avatarUrl, avatarTr, user.username);
        }

        // Username 설정
        Transform usernameTr = item.transform.Find("Username");
        if (usernameTr != null)
        {
            Text usernameText = usernameTr.GetComponent<Text>();
            if (usernameText != null)
            {
                usernameText.text = user.username;
                if (customFont != null) usernameText.font = customFont;
            }
        }

        // ActionButton 설정
        Transform actionBtnTr = item.transform.Find("ActionButton");
        Transform msgBtnTr = item.transform.Find("MessageButton");
        if (actionBtnTr != null)
        {
            Button actionBtn = actionBtnTr.GetComponent<Button>();
            Text actionText = actionBtnTr.GetComponentInChildren<Text>();
            Image actionBtnImg = actionBtnTr.GetComponent<Image>();
            RectTransform actionRect = actionBtnTr as RectTransform;

            if (showingFollowers)
            {
                // 팔로워 탭: 팔로우/언팔로우 버튼 (원래 위치 유지)
                if (actionText != null)
                {
                    actionText.text = user.isFollowing
                        ? GetLocalizedText("following_btn", "팔로잉")
                        : GetLocalizedText("follow_btn", "팔로우");
                    if (customFont != null) actionText.font = customFont;
                }
                if (actionText != null)
                    actionText.color = user.isFollowing ? followingTextColor : followTextColor;
                if (actionBtnImg != null)
                    actionBtnImg.color = user.isFollowing ? followingButtonColor : followButtonColor;

                if (actionBtn != null)
                {
                    actionBtn.onClick.RemoveAllListeners();
                    string cUserId = user.userId;
                    string cUsername = user.username;
                    bool cIsFollowing = user.isFollowing;
                    actionBtn.onClick.AddListener(() => OnFollowButtonClicked(cUserId, cUsername, cIsFollowing, actionBtn));
                }
            }
            else
            {
                // 팔로잉 탭: 메시지 버튼 역할 → MessageButton 위치(우측 끝)로 이동
                if (actionRect != null && msgBtnTr != null)
                {
                    RectTransform msgRect = msgBtnTr as RectTransform;
                    if (msgRect != null)
                        actionRect.anchoredPosition = msgRect.anchoredPosition;
                }

                if (actionText != null)
                {
                    actionText.text = GetLocalizedText("message_btn", "메시지");
                    if (customFont != null) actionText.font = customFont;
                }
                // 색상도 프리팹 MessageButton의 색상을 그대로 사용
                if (actionBtnImg != null && msgBtnTr != null)
                {
                    Image msgImg = msgBtnTr.GetComponent<Image>();
                    if (msgImg != null)
                        actionBtnImg.color = msgImg.color;
                    Text msgLabel = msgBtnTr.GetComponentInChildren<Text>(true);
                    if (actionText != null && msgLabel != null)
                        actionText.color = msgLabel.color;
                }

                if (actionBtn != null)
                {
                    actionBtn.onClick.RemoveAllListeners();
                    string cUserId = user.userId;
                    string cUsername = user.username;
                    actionBtn.onClick.AddListener(() => OnMessageButtonClicked(cUserId, cUsername));
                }
            }
        }

        // MessageButton 설정 (프리팹에 포함, 팔로워 탭에서만 표시)
        if (msgBtnTr != null)
        {
            if (showingFollowers)
            {
                msgBtnTr.gameObject.SetActive(true);

                Text msgText = msgBtnTr.GetComponentInChildren<Text>();
                if (msgText != null)
                {
                    msgText.text = GetLocalizedText("message_btn", "메시지");
                    if (customFont != null) msgText.font = customFont;
                }

                // 색상은 프리팹에서 설정한 값 그대로 사용

                Button msgBtn = msgBtnTr.GetComponent<Button>();
                if (msgBtn != null)
                {
                    msgBtn.onClick.RemoveAllListeners();
                    string cUserId = user.userId;
                    string cUsername = user.username;
                    msgBtn.onClick.AddListener(() => OnMessageButtonClicked(cUserId, cUsername));
                }
            }
            else
            {
                // 팔로잉 탭에서는 MessageButton 숨김
                msgBtnTr.gameObject.SetActive(false);
            }
        }

        FitUsername(item.transform, actionBtnTr as RectTransform);

        // 아이템 클릭 시 프로필 열기
        Button btn = item.GetComponent<Button>();
        if (btn != null)
        {
            string capturedUserId = user.userId;
            string capturedUsername = user.username;
            btn.onClick.AddListener(() => OnItemClicked(capturedUserId, capturedUsername));
        }
    }

    // 새 팔로워 줄 — 바탕(평소 투명)을 잠깐 밝혔다가 천천히 끈다
    private IEnumerator FlashRow(Image bg)
    {
        Color c = newFollowerColor;
        const float rise = 0.25f, hold = 1.6f, fall = 1.2f;
        for (float t = 0f; t < rise + hold + fall; t += Time.unscaledDeltaTime)
        {
            if (bg == null) yield break;
            float k = t < rise ? t / rise : t < rise + hold ? 1f : 1f - (t - rise - hold) / fall;
            bg.color = new Color(c.r, c.g, c.b, c.a * k);
            yield return null;
        }
        if (bg != null) bg.color = new Color(c.r, c.g, c.b, 0f);
    }

    // 아이디 칸 오른쪽 끝을 버튼 왼쪽 끝 24 앞으로 — 버튼 밑으로 글자가 들어가지 않게
    private static void FitUsername(Transform item, RectTransform leftmostButton)
    {
        var name = item.Find("Username") as RectTransform;
        if (name == null || leftmostButton == null || name.anchorMax.x < 1f || leftmostButton.anchorMin.x < 1f) return;
        float left = leftmostButton.anchoredPosition.x - leftmostButton.pivot.x * leftmostButton.sizeDelta.x;
        name.offsetMax = new Vector2(left - 24f, name.offsetMax.y);
    }

    /// <summary>
    /// 아이템 클릭
    /// </summary>
    private void OnItemClicked(string userId, string username)
    {
        // FollowPanel 숨기기 (Close 대신 hide만)
        if (panel != null)
            panel.SetActive(false);

        // ProfileManager에게 FollowPanel에서 왔다고 알림
        ProfileManager.openedFromFollowPanel = true;

        // ProfileManager를 통해 프로필 열기
        if (ProfileManager.Instance != null)
        {
            ProfileManager.Instance.ShowProfile(userId);
        }
    }

    /// <summary>
    /// 팔로우 버튼 클릭 (팔로워 목록에서)
    /// </summary>
    private void OnFollowButtonClicked(string userId, string username, bool isCurrentlyFollowing, Button button)
    {
        if (isCurrentlyFollowing)
        {
            // 언팔로우 - 확인 다이얼로그 표시
            ShowUnfollowConfirmDialog(userId, username, button);
        }
        else
        {
            // 팔로우 - 바로 실행
            StartCoroutine(FollowUser(userId, button));
        }
    }

    /// <summary>
    /// 언팔로우 확인 다이얼로그 표시
    /// </summary>
    private void ShowUnfollowConfirmDialog(string userId, string username, Button button)
    {
        pendingUnfollowUserId = userId;
        pendingUnfollowUsername = username;
        pendingUnfollowButton = button;

        if (unfollowConfirmDialog != null)
        {
            // 다이얼로그 텍스트 설정
            if (unfollowConfirmText != null)
            {
                string confirmMessage = GetUnfollowConfirmMessage();
                unfollowConfirmText.text = $"{username}\n{confirmMessage}";
            }

            unfollowConfirmDialog.SetActive(true);
        }
        else
        {
            // 다이얼로그가 없으면 바로 언팔로우 실행
            StartCoroutine(UnfollowUser(userId, button));
        }
    }

    /// <summary>
    /// 언팔로우 확인 메시지 (다국어)
    /// </summary>
    private string GetUnfollowConfirmMessage()
    {
        string langCode = AppLanguage.AsSystemLanguage() switch
        {
            SystemLanguage.Korean => "ko",
            SystemLanguage.Japanese => "ja",
            SystemLanguage.Chinese => "zh",
            SystemLanguage.ChineseSimplified => "zh",
            SystemLanguage.ChineseTraditional => "zh",
            SystemLanguage.Spanish => "es",
            _ => "en"
        };

        return langCode switch
        {
            "ko" => "팔로우를 취소하시겠습니까?",
            "ja" => "フォローを解除しますか？",
            "zh" => "确定取消关注吗？",
            "es" => "¿Dejar de seguir?",
            _ => "Unfollow this user?"
        };
    }

    /// <summary>
    /// 언팔로우 확인 다이얼로그 숨기기
    /// </summary>
    private void HideUnfollowConfirmDialog()
    {
        if (unfollowConfirmDialog != null)
            unfollowConfirmDialog.SetActive(false);

        pendingUnfollowUserId = null;
        pendingUnfollowUsername = null;
        pendingUnfollowButton = null;
    }

    /// <summary>
    /// 언팔로우 확인 버튼 클릭
    /// </summary>
    private void OnUnfollowConfirmed()
    {
        if (!string.IsNullOrEmpty(pendingUnfollowUserId) && pendingUnfollowButton != null)
        {
            StartCoroutine(UnfollowUser(pendingUnfollowUserId, pendingUnfollowButton));
        }

        HideUnfollowConfirmDialog();
    }

    /// <summary>
    /// 메시지 버튼 클릭 (팔로잉 목록에서)
    /// </summary>
    private void OnMessageButtonClicked(string userId, string username)
    {
        if (userId != "3" && !R0926PetGate.Check()) return;   // 반려동물 인증 전 — 목록 · 프로필은 그대로 두고 안내만 (12-01)

        // 뒤에 있는 FullProfilePanel 닫기
        if (ProfileManager.Instance != null && ProfileManager.Instance.fullProfilePanel != null)
        {
            ProfileManager.Instance.fullProfilePanel.SetActive(false);
        }

        // MessagePanelManager를 통해 대화방 열기
        if (MessagePanelManager.Instance != null)
        {
            MessagePanelManager.Instance.OpenChatRoom(userId, username);
        }

        // 팔로우 패널만 닫기 (프로필 패널로 돌아가지 않음)
        CloseWithoutReturnToProfile();
    }

    /// <summary>
    /// 다른 화면(보물찾기 상세)으로 넘어갈 때 — 목록만 닫고 프로필로 돌아가지 않는다.
    /// 목록에서 연 프로필이 닫히며 목록이 되살아나는 표시도 지운다 (상세 위에 목록이 겹쳤다 — 10-13 대표님)
    /// </summary>
    public void CloseAway()
    {
        returnToFollowPanel = false;
        ProfileManager.openedFromFollowPanel = false;
        if (panel != null && panel.activeSelf) CloseWithoutReturnToProfile();
    }

    /// <summary>
    /// 팔로우 패널만 닫기 (프로필 패널로 돌아가지 않음)
    /// DM 버튼 클릭 등 다른 화면으로 이동할 때 사용
    /// </summary>
    private void CloseWithoutReturnToProfile()
    {
        if (panel != null)
            panel.SetActive(false);

        ClearItems();
    }

    /// <summary>
    /// 팔로우 API 호출
    /// </summary>
    private IEnumerator FollowUser(string userId, Button button)
    {
        yield return PostFollow(ApiConfig.FOLLOW, userId, button, true);
    }

    /// <summary>
    /// 언팔로우 API 호출
    /// </summary>
    private IEnumerator UnfollowUser(string userId, Button button)
    {
        yield return PostFollow(ApiConfig.UNFOLLOW, userId, button, false);
    }

    /// <summary>
    /// 팔로우·취소 — 프로필 화면과 같은 주소·본문. (예전엔 서버에 없는 /api/users/{id}/follow 를 불러 늘 실패했다)
    /// </summary>
    private IEnumerator PostFollow(string url, string userId, Button button, bool follow)
    {
        string myId = LoginManager.Instance?.CurrentUser?.id;
        if (string.IsNullOrEmpty(myId)) yield break;

        string json = $"{{\"follower_id\":\"{myId}\",\"following_id\":\"{userId}\"}}";
        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                followChanged = true;
                UpdateFollowButton(button, userId, follow);
            }
            else
            {
                Debug.LogError($"[FollowManager] {(follow ? "팔로우" : "언팔로우")} 실패: {request.responseCode} {request.error}");
                if (ToastManager.Instance != null)
                {
                    ToastManager.Instance.ShowWarning(request.responseCode == 403
                        ? R0926LocalizedText.Say("팔로우할 수 없는 상대예요", "You can't follow this user", "このユーザーはフォローできません", "无法关注此用户", "No puedes seguir a este usuario")
                        : R0926LocalizedText.Say("잠시 후 다시 해 주세요", "Please try again in a moment", "しばらくしてからもう一度お試しください", "请稍后再试", "Inténtalo de nuevo en un momento"));
                }
            }
        }
    }

    /// <summary>
    /// 팔로우 버튼 UI 업데이트 + 리스너 재등록
    /// </summary>
    private void UpdateFollowButton(Button button, string userId, bool isFollowing)
    {
        if (button == null) return;

        Text btnText = button.GetComponentInChildren<Text>();
        Image btnImage = button.GetComponent<Image>();

        if (btnText != null)
        {
            btnText.text = isFollowing
                ? GetLocalizedText("following_btn", "팔로잉")
                : GetLocalizedText("follow_btn", "팔로우");
            btnText.color = isFollowing ? followingTextColor : followTextColor;
        }

        if (btnImage != null)
        {
            btnImage.color = isFollowing ? followingButtonColor : followButtonColor;
        }

        // 로컬 데이터도 업데이트 (두 목록 모두 — 탭을 바꿔도 같은 상태로 보이게)
        var userData = followersList.Find(u => u.userId == userId);
        if (userData != null)
            userData.isFollowing = isFollowing;
        var followingData = followingList.Find(u => u.userId == userId);
        if (followingData != null)
            followingData.isFollowing = isFollowing;
        if (userData == null) userData = followingData;

        // 버튼 클릭 리스너 업데이트 (OnFollowButtonClicked 경유 → 언팔로우 확인 다이얼로그 보장)
        button.onClick.RemoveAllListeners();
        string capturedUserId = userId;
        string capturedUsername = userData?.username ?? "";
        bool capturedIsFollowing = isFollowing;
        button.onClick.AddListener(() => OnFollowButtonClicked(capturedUserId, capturedUsername, capturedIsFollowing, button));
    }

    /// <summary>
    /// 생성된 아이템 모두 삭제
    /// </summary>
    private void ClearItems()
    {
        foreach (var item in createdItems)
        {
            if (item != null)
                Destroy(item);
        }
        createdItems.Clear();
    }

    #region API Calls

    private IEnumerator FetchFollowers()
    {
        string ownerId = currentUserId;
        string requesterId = LoginManager.Instance?.CurrentUser?.id ?? currentUserId;
        string url = $"{BASE_URL}/api/followers?user_id={ownerId}&requester_id={requesterId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {

            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (ownerId != currentUserId) yield break;   // 그 사이 다른 사람 목록을 열었다

            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<FollowListResponse>(request.downloadHandler.text);
                    followersList.Clear();

                    if (response.followers != null)
                    {
                        foreach (var f in response.followers)
                        {
                            followersList.Add(new FollowUserData
                            {
                                userId = f.user_id,
                                username = f.username,
                                avatarUrl = f.avatar_url,
                                isFollowing = f.is_following,
                                followerCount = f.follower_count
                            });
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[FollowManager] 팔로워 파싱 오류: {e.Message}");
                }
            }
            else
            {
                Debug.LogError($"[FollowManager] FetchFollowers 실패: {request.error}");
            }

            if (showingFollowers && !tabSliding) DisplayCurrentList();
        }
    }

    private IEnumerator FetchFollowing()
    {
        string ownerId = currentUserId;
        string requesterId = LoginManager.Instance?.CurrentUser?.id ?? currentUserId;
        bool mine = ownerId == requesterId;
        string url = $"{BASE_URL}/api/following?user_id={ownerId}&requester_id={requesterId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {

            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (ownerId != currentUserId) yield break;   // 그 사이 다른 사람 목록을 열었다

            if (request.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var response = JsonUtility.FromJson<FollowingListResponse>(request.downloadHandler.text);
                    followingList.Clear();

                    if (response.following != null)
                    {
                        foreach (var f in response.following)
                        {
                            followingList.Add(new FollowUserData
                            {
                                userId = f.user_id,
                                username = f.username,
                                avatarUrl = f.avatar_url,
                                isFollowing = mine || f.is_following,   // 남의 팔로잉 목록이면 내가 팔로우하는 사람만
                                followerCount = f.follower_count
                            });
                        }
                    }
                }
                catch (Exception e)
                {
                    Debug.LogError($"[FollowManager] 팔로잉 파싱 오류: {e.Message}");
                }
            }
            else
            {
                Debug.LogError($"[FollowManager] FetchFollowing 실패: {request.error}");
            }

            if (!showingFollowers && !tabSliding) DisplayCurrentList();
        }
    }

    #endregion

    #region Data Classes

    [Serializable]
    public class FollowUserData
    {
        public string userId;
        public string username;
        public string avatarUrl;
        public bool isFollowing; // 내가 이 유저를 팔로우하고 있는지
        public int followerCount; // 이 유저의 팔로워 수 (정렬용)
    }

    [Serializable]
    private class FollowListResponse
    {
        public List<FollowerData> followers;
    }

    [Serializable]
    private class FollowingListResponse
    {
        public List<FollowingData> following;
    }

    [Serializable]
    private class FollowerData
    {
        public string user_id;
        public string username;
        public string avatar_url;
        public bool is_following; // 내가 이 팔로워를 팔로우하고 있는지 (맞팔 여부)
        public int follower_count; // 이 유저의 팔로워 수
    }

    [Serializable]
    private class FollowingData
    {
        public string user_id;
        public string username;
        public string avatar_url;
        public bool is_following; // 요청자가 이 유저를 팔로우하고 있는지
        public int follower_count; // 이 유저의 팔로워 수
    }

    #endregion
}
