using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;

// TLS 인증서 검증을 끄던 BypassCertificateHandler 는 삭제했다(2026-09-26).
// 무조건 true 를 돌려줘 중간자가 로그인 토큰·DM 을 가로챌 수 있었다. 다시 만들지 말 것.

/// <summary>
/// 메시지 패널 매니저 - 대화 목록, 검색, 스와이프 삭제 등
/// 모든 메시지 (DM, 시스템 알림, 관리자 공지)가 최신순으로 통합 정렬
/// </summary>
public class MessagePanelManager : MonoBehaviour
{
    public static MessagePanelManager Instance { get; private set; }

    [Header("=== 메인 패널 ===")]
    public GameObject messagePanel;
    public Button closeButton;
    public Transform conversationListContent;
    public GameObject conversationItemPrefab;
    public GameObject adminNoticePrefab;

    [Header("=== 검색 UI ===")]
    public InputField searchInput;
    public Button searchButton;
    [Tooltip("검색 모드일 때 표시할 X 아이콘 (Image)")]
    public GameObject searchCloseIcon;
    [Tooltip("기본 상태에서 표시할 검색 아이콘 (Image)")]
    public GameObject searchOpenIcon;
    public GameObject searchResultPanel;
    public Transform searchResultContent;
    public GameObject searchResultItemPrefab;

    [Header("=== 대화방 UI ===")]
    public GameObject chatRoomPanel;
    public Transform chatMessageContent;
    public GameObject myMessageBubblePrefab;
    public GameObject otherMessageBubblePrefab;
    public GameObject adminMessageBubblePrefab;
    [Tooltip("시스템 메시지 아바타 스프라이트 (WOOPANG 로고)")]
    public Sprite systemAvatarSprite;
    [Tooltip("대화 목록 WOOPANG 줄 사진 — 앱 아이콘 C안 (r0926_woopang_avatar · 12-07 대표님 「우팡앱 파비콘 사용하면 돼」). 비면 이름 색 원")]
    public Sprite woopangAvatarSprite;
    [Tooltip("대화 줄 사진 테두리 — 공개 범위를 모를 때(검색 결과 · 우팡 공식) 옅은 흰 테 (12-07)")]
    public Color avatarRingUnknown = new Color(1f, 1f, 1f, 0.5f);
    [Tooltip("가게 대화방 줄 이름 색 — 관리자 WOOPANG 줄 제목과 같은 노랑 (12-10 대표님)")]
    public Color shopNameColor = new Color(1f, 0.84f, 0f, 1f);
    public InputField chatInput;
    public Button sendButton;
    [Tooltip("시스템 알림에서 숨길 입력 영역 (전체 InputArea GameObject)")]
    public GameObject chatInputArea;
    public Text chatRoomTitle;
    public Image chatRoomAvatar;
    public Button chatRoomBackButton;
    [Tooltip("입력줄 앞 + 버튼 — 사진 보내기 (공지 방엔 없다)")]
    public R0926ChatPhoto chatPhoto;
    [Tooltip("말풍선 사진 크게 보기")]
    public R0926PhotoView photoView;

    [Header("=== 전송 버튼 아이콘 설정 ===")]
    [Tooltip("전송 버튼 아이콘 스프라이트 (WhiteArrow 등)")]
    public Sprite sendButtonIconSprite;
    [Tooltip("전송 버튼 아이콘 크기")]
    public Vector2 sendButtonIconSize = new Vector2(40f, 40f);
    [Tooltip("전송 버튼 아이콘 색상")]
    public Color sendButtonIconColor = Color.white;

    [Header("=== 네비게이션 버튼 연결 ===")]
    [Tooltip("하단 네비게이션의 Message_Button (뒤로가기 시 이 버튼 클릭 트리거)")]
    public Button navigationMessageButton;

    [Header("=== 스와이프 삭제 설정 ===")]
    public float swipeThreshold = 100f;
    public Color deleteButtonColor = new Color(0.91f, 0.33f, 0.63f, 1f); // 핑크색 #E854A1

    [Header("=== 좋아요 하트 ===")]
    public GameObject heartAnimationPrefab;
    public Color heartColor = new Color(1f, 0.4f, 0.6f, 1f);

    [Header("=== 빈 상태 UI ===")]
    [Tooltip("메시지가 없을 때 표시할 텍스트 (fallback)")]
    public string emptyInboxMessage = "아직 대화가 없습니다.\n근처에 있는 친구를 팔로우해서\n대화를 시작해보세요\u2665";
    public string emptySearchMessage = "검색 결과가 없습니다.";
    [Tooltip("채팅방에 대화가 없을 때 표시할 텍스트")]
    public string emptyChatMessage = "아직 대화가 없습니다.\n첫 메시지를 보내보세요!";

    [Tooltip("빈 상태 메시지 폰트 크기")]
    public int emptyStateFontSize = 42;

    [Tooltip("빈 상태 메시지 텍스트 색상")]
    public Color emptyStateTextColor = new Color(0.45f, 0.45f, 0.5f, 1f);

    [Header("=== 읽음 표시 색상 설정 ===")]
    [Tooltip("읽음 완료 표시 색상 (✓✓)")]
    public Color readIndicatorColorRead = new Color(0.3f, 0.7f, 1f, 1f);

    [Tooltip("전송 완료 표시 색상 (✓)")]
    public Color readIndicatorColorUnread = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("=== 하트 아이콘 설정 ===")]
    [Tooltip("하트 아이콘 크기 (픽셀)")]
    public Vector2 heartIconSize = new Vector2(24, 24);

    private GameObject emptyStateObject;
    private GameObject chatEmptyStateObject;


    [Header("=== 안읽음 인디케이터 ===")]
    public GameObject globalUnreadIndicator;
    private int totalUnreadCount = 0;

    // 읽음 처리 직후 서버 반영 전까지 로컬에서 강제 0 유지할 유저 ID
    private HashSet<string> recentlyMarkedReadUserIds = new HashSet<string>();

    [Header("=== 시스템 메시지 설정 ===")]
    [Tooltip("시스템 메시지 배경색 (어두운 색)")]
    public Color systemMessageBgColor = new Color(0.12f, 0.12f, 0.15f, 1f);
    [Tooltip("일반 DM 배경색")]
    public Color normalMessageBgColor = new Color(0.18f, 0.18f, 0.22f, 1f);
    private const string SystemNotificationKey = "SystemNotifications";

    [Header("=== 메시지 폴링 ===")]
    [Tooltip("포그라운드 폴링 간격 (초)")]
    public float pollIntervalForeground = 10f;
    [Tooltip("백그라운드 폴링 간격 (초)")]
    public float pollIntervalBackground = 60f;
    private Coroutine pollingCoroutine;
    private bool isAppFocused = true;
    [Tooltip("채팅방이 열려 있는 동안 새 메시지 확인 간격 (초) — 화면을 다시 그리지 않고 새 것만 붙인다")]
    public float chatPollInterval = 4f;
    private int chatLoadVersion;       // 불러오기가 겹치면 늦게 끝난 옛 요청은 버린다 (예전엔 말풍선이 두 번씩 붙었다)
    private bool chatLoading;
    // 받은 말풍선을 다 그린 뒤 맨 아래로 옮기기 전 한 프레임 — 맨 위(옛 말)가 한 번 비쳤다가 아래로 뛰었다
    // (12-05 밤 대표님 「'메세지창' 들어갔을 때 대화나눴던 사람의 '채팅창' 발생할 때 한번 뭔가 깜빡이는 듯한」). 그리는 동안 숨기고, 맨 아래에 자리 잡은 뒤 살짝 나타나게
    private CanvasGroup chatContentGroup;
    private Coroutine chatRevealCo;
    private const float ChatRevealTime = 0.14f;
    private int lastChatMessageId;
    private readonly HashSet<int> renderedMessageIds = new HashSet<int>();
    private Coroutine chatPollCoroutine;
    // 보내는 중인 내 말풍선 — 서버는 저장한 뒤 알림까지 보내고서야 답을 준다. 그 사이 새 메시지 확인이
    // 같은 말을 먼저 받아 와 말풍선이 둘 그려졌다 (2026-10-17 안드로이드 '내 메세지가 2개'). 그 말이면 있는 말풍선을 쓴다
    private class PendingSend { public string content; public GameObject bubble; public bool adopted; }
    private readonly List<PendingSend> pendingSends = new List<PendingSend>();

    [Header("=== 폰트 설정 ===")]
    [Tooltip("채팅용 커스텀 폰트 (AppleSDGothicNeoM) - 프리팹에 폰트 없을 때 사용")]
    public Font chatFont;

    [Header("=== 채팅 버블 최대 너비 설정 ===")]
    [Tooltip("화면 너비 대비 최대 버블 너비 비율 (0.5 ~ 1.0)")]
    [Range(0.5f, 1.0f)]
    public float maxBubbleWidthRatio = 0.82f;

    [Tooltip("버블 최대 너비 (픽셀) - 이 값과 화면비율 중 작은 값 적용")]
    public float maxBubbleWidthPixels = 800f;

    [Tooltip("버블 최소 너비 (픽셀)")]
    public float minBubbleWidth = 120f;

    [Tooltip("기본 화면 너비 (에디터에서 Screen.width가 0일 때 사용)")]
    public float defaultScreenWidth = 1080f;

    [Header("=== 대화 목록 설정 ===")]
    [Tooltip("대화 목록 아이템 높이")]
    public float conversationItemHeight = 140f;

    [Tooltip("대화 목록 아이템 간격 (픽셀)")]
    public float conversationListSpacing = 2f;

    [Header("=== 스켈레톤 로딩 설정 ===")]
    [Tooltip("스켈레톤 아이템 개수")]
    public int skeletonItemCount = 12;
    [Tooltip("스켈레톤 배경 색상")]
    public Color skeletonBgColor = new Color(0.15f, 0.15f, 0.18f, 0.078f);
    [Tooltip("스켈레톤 콘텐츠 색상 (텍스트/아바타 자리)")]
    public Color skeletonContentColor = new Color(0.22f, 0.22f, 0.26f, 0.078f);

    [Header("=== 채팅방 메시지 수신 효과음 ===")]
    [Tooltip("채팅방에서 메시지 수신 시 재생할 효과음 (바람소리 등)")]
    public AudioClip chatReceiveSfx;
    [Tooltip("효과음 볼륨")]
    [Range(0f, 1f)]
    public float chatReceiveSfxVolume = 0.5f;

    [Header("=== 채팅방 로딩 설정 ===")]
    [Tooltip("로딩 UI 프리팹 (직접 디자인 가능 - 연결하면 코드 생성 대신 이 프리팹 사용)")]
    public GameObject chatLoadingPrefab;
    [Tooltip("코드 생성 fallback - 스피너 크기 (px)")]
    public float chatSpinnerSize = 40f;
    [Tooltip("코드 생성 fallback - 스피너 색상")]
    public Color chatSpinnerColor = new Color(0.6f, 0.6f, 0.65f, 0.8f);
    [Tooltip("코드 생성 fallback - 스피너 회전 속도 (도/초)")]
    public float chatSpinnerSpeed = 200f;

    // 내부용 상수 (프리팹 값 유지, 너비 계산용)
    private const float DEFAULT_BUBBLE_PADDING = 24f;
    private const float DEFAULT_MIN_TEXT_WIDTH = 50f;
    private const float DEFAULT_BUBBLE_INNER_SPACING = 4f;
    private const bool TIME_INSIDE_BUBBLE = true;
    private const float TIME_INSIDE_MARGIN_RIGHT = 8f;
    private const float TIME_INSIDE_MARGIN_BOTTOM = 4f;
    private const float TIME_AREA_WIDTH = 150f;
    private const float TIME_AREA_MIN_WIDTH = 100f;
    // 날짜 구분선 fallback 기본값 (프리팹 없을 때만 사용)
    private const int DEFAULT_DATE_SEPARATOR_FONT_SIZE = 28;
    private const float DEFAULT_DATE_SEPARATOR_MARGIN = 20f;
    private static readonly Color DEFAULT_DATE_SEPARATOR_COLOR = new Color(0.6f, 0.6f, 0.6f, 1f);

    [Header("=== 날짜 구분선 설정 ===")]
    [Tooltip("날짜 구분선 사용 (24시간 기준)")]
    public bool useDateSeparator = true;

    [Tooltip("날짜 구분선 프리팹 (Text 컴포넌트 포함). 없으면 코드로 동적 생성")]
    public GameObject dateSeparatorPrefab;

    [Tooltip("날짜 구분선 사용 시 버블 내 시간 숨김")]
    public bool hideTimeInBubbleWhenSeparator = true;

    // 마지막 메시지 시간 (날짜 구분선용)
    private DateTime lastMessageTime = DateTime.MinValue;

    // 현재 대화 상대
    private string currentChatUserId;
    private string currentChatUsername;
    private string currentChatAvatarUrl;
    private bool isAdminChat;

    // 대화 목록 캐시
    private List<ConversationSummary> conversations = new List<ConversationSummary>();
    private List<AdminBroadcast> adminBroadcasts = new List<AdminBroadcast>();

    // WOOPANG(3) 이 서버에 남긴 안내 — 보물찾기 시작 소식(읽은 것으로 저장됨 · WOOPANG 을 연 시각으로 센다)·신고 안내(안 읽음으로 저장)
    private List<DMMessage> woopangNotes = new List<DMMessage>();
    private DMConversationItem woopangConv;   // 서버 대화 목록의 WOOPANG 줄 — 없으면 안내 글을 받으러 가지 않는다
    private int woopangServerUnread;          // 서버가 안 읽음으로 센 안내 — 전체 안 읽음(totalUnreadCount)에 이미 들어 있어 목록 줄에만 더한다

    // 스와이프 추적
    private Dictionary<GameObject, Vector2> swipeStartPositions = new Dictionary<GameObject, Vector2>();
    private Dictionary<GameObject, bool> isSwipingItem = new Dictionary<GameObject, bool>();

    // 현재 표시 중인 메시지 버블 목록 (실시간 반영용)
    private List<GameObject> displayedBubbles = new List<GameObject>();

#if UNITY_EDITOR
    /// <summary>
    /// Inspector에서 값 변경 시 실시간 반영
    /// </summary>
    private void OnValidate()
    {
        // Play 모드에서만 실시간 반영
        if (!Application.isPlaying) return;
        if (chatMessageContent == null) return;

        // 기존 버블들의 최대 너비 업데이트
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this == null || chatMessageContent == null) return;
            RefreshBubbleWidths();
        };
    }

    /// <summary>
    /// 모든 버블의 최대 너비 업데이트
    /// </summary>
    private void RefreshBubbleWidths()
    {
        float screenWidth = Screen.width > 0 ? Screen.width : defaultScreenWidth;
        float maxWidth = Mathf.Min(maxBubbleWidthPixels, screenWidth * maxBubbleWidthRatio);
        float maxTextWidth = maxWidth - (DEFAULT_BUBBLE_PADDING * 2);

        foreach (Transform child in chatMessageContent)
        {
            if (child == null) continue;

            // BubbleContainer 찾기
            Transform bubbleContainer = child.Find("BubbleContainer");
            if (bubbleContainer == null) bubbleContainer = child.Find("Bubble");
            if (bubbleContainer == null) continue;

            // ContentText의 LayoutElement 업데이트
            Text contentText = bubbleContainer.GetComponentInChildren<Text>();
            if (contentText == null) continue;

            LayoutElement textLE = contentText.GetComponent<LayoutElement>();
            if (textLE != null)
            {
                float actualTextWidth = contentText.preferredWidth;
                float finalTextWidth = Mathf.Clamp(actualTextWidth, DEFAULT_MIN_TEXT_WIDTH, maxTextWidth);
                textLE.preferredWidth = finalTextWidth;
            }
        }

        // 레이아웃 리빌드
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(chatMessageContent as RectTransform);
    }
#endif

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        // 커스텀 폰트 로드 (AppleSDGothicNeoM)
        if (chatFont == null)
        {
            chatFont = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
            if (chatFont == null)
            {
                chatFont = Resources.Load<Font>("AppleSDGothicNeoM");
            }
        }
    }

    void Start()
    {
        AutoConnectFields();
        SetupButtons();
        HideAllPanels();

        // 시스템 알림 로드
        LoadSystemNotifications();
        UpdateUnreadUI();
        R0926ShopInbox.Changed += OnShopInbox;   // 가게 대화방 줄 (12-08)

        // 입력창 자동 확장 설정
        if (chatInput != null)
        {
            AutoExpandInputField.Setup(chatInput, 0f, 290f);   // 글자 54 에서도 네 줄까지 (10-25 입력줄 키움)

            // 네이티브 모바일 입력바 숨기기 (iOS "완료/취소" 바 제거)
            chatInput.shouldHideMobileInput = true;
        }
    }

    /// <summary>
    /// Inspector에서 연결되지 않은 필드 자동 연결
    /// </summary>
    private void AutoConnectFields()
    {
        // AdminNoticeItem 프리팹 자동 로드
        if (adminNoticePrefab == null)
        {
            adminNoticePrefab = Resources.Load<GameObject>("Prefabs/DM/AdminNoticeItem");
            if (adminNoticePrefab == null)
            {
                // Assets/Prefabs/DM 폴더에서도 시도
                var prefabs = Resources.LoadAll<GameObject>("Prefabs");
                foreach (var p in prefabs)
                {
                    if (p.name == "AdminNoticeItem")
                    {
                        adminNoticePrefab = p;
                        break;
                    }
                }
            }
        }

        // AdminMessageBubble 프리팹 자동 로드
        if (adminMessageBubblePrefab == null)
        {
            adminMessageBubblePrefab = Resources.Load<GameObject>("Prefabs/DM/AdminMessageBubble");
            if (adminMessageBubblePrefab == null)
                adminMessageBubblePrefab = otherMessageBubblePrefab; // fallback
        }

        // DateSeparator 프리팹 자동 로드
        if (dateSeparatorPrefab == null)
        {
            dateSeparatorPrefab = Resources.Load<GameObject>("Prefabs/DM/DateSeparator");
        }

        // closeButton 자동 연결
        if (closeButton == null && messagePanel != null)
        {
            // 닫기 버튼 이름 패턴들을 찾아봄
            string[] closeButtonNames = { "CloseButton", "Close_Button", "X_Button", "BackButton", "Back_Button", "닫기" };
            foreach (string buttonName in closeButtonNames)
            {
                Transform found = messagePanel.transform.Find(buttonName);
                if (found != null)
                {
                    closeButton = found.GetComponent<Button>();
                    if (closeButton != null)
                    {
                        break;
                    }
                }
            }

            // 직접 자식에서 못 찾으면 재귀 검색
            if (closeButton == null)
            {
                closeButton = FindButtonInChildren(messagePanel.transform, closeButtonNames);
            }
        }

        // searchResultPanel 자동 연결
        if (searchResultPanel == null)
            searchResultPanel = transform.Find("SearchResultPanel")?.gameObject;

        // searchResultContent 자동 연결
        if (searchResultContent == null)
        {
            if (searchResultPanel != null)
                searchResultContent = searchResultPanel.transform.Find("Content");
        }

        // navigationMessageButton 자동 연결
        if (navigationMessageButton == null)
        {
            Transform navBtn = transform.Find("NavigationMessageButton");
            if (navBtn == null) navBtn = transform.parent?.Find("NavigationMessageButton");
            if (navBtn != null) navigationMessageButton = navBtn.GetComponent<Button>();
        }

        // globalUnreadIndicator 자동 연결 (Message_Button의 자식 UnreadMessageButtonImage)
        if (globalUnreadIndicator == null)
        {
            // Message_Button > UnreadMessageButtonImage 구조 탐색
            GameObject msgBtn = GameObject.Find("Message_Button");
            if (msgBtn != null)
            {
                Transform indicator = msgBtn.transform.Find("UnreadMessageButtonImage");
                if (indicator != null) globalUnreadIndicator = indicator.gameObject;
            }

            // fallback: 기존 이름으로도 검색
            if (globalUnreadIndicator == null)
            {
                Transform indicator = transform.Find("UnreadIndicator");
                if (indicator == null) indicator = transform.parent?.Find("GlobalUnreadIndicator");
                if (indicator != null) globalUnreadIndicator = indicator.gameObject;
            }
        }

        // chatRoomPanel이 null이면 자동으로 찾기
        if (chatRoomPanel == null)
        {
            GameObject chatPanelObj = GameObject.Find("ChatRoomPanel");
            if (chatPanelObj != null)
            {
                chatRoomPanel = chatPanelObj;
            }
        }

        // chatRoomPanel UI 자동 연결
        if (chatRoomPanel != null)
        {
            // chatRoomTitle 자동 연결
            // 실제 씬 구조: ChatRoomPanel > Background > Header > ChatTitle
            // ★ null이 아니어도 chatRoomPanel의 자식이 아니면 재연결 (잘못된 참조 수정)
            bool titleNeedsReconnect = (chatRoomTitle == null);
            if (!titleNeedsReconnect && chatRoomTitle != null)
            {
                titleNeedsReconnect = !chatRoomTitle.transform.IsChildOf(chatRoomPanel.transform);
            }

            if (titleNeedsReconnect)
            {
                Transform titleTr = chatRoomPanel.transform.Find("Background/Header/ChatTitle");
                if (titleTr == null)
                    titleTr = chatRoomPanel.transform.Find("Header/ChatTitle");
                if (titleTr == null)
                    titleTr = chatRoomPanel.transform.Find("Background/Header/TitleText");
                if (titleTr == null)
                    titleTr = FindChildByName(chatRoomPanel.transform, "ChatTitle");

                if (titleTr != null)
                {
                    chatRoomTitle = titleTr.GetComponent<Text>();
                }
            }

            // chatRoomBackButton 자동 연결 (비활성 자식도 포함)
            if (chatRoomBackButton == null)
            {
                string[] backBtnNames = { "CloseButton", "BackButton", "Close_Button", "Back_Button", "X_Button" };
                Transform[] allChildren = chatRoomPanel.GetComponentsInChildren<Transform>(true);
                foreach (Transform child in allChildren)
                {
                    foreach (string btnName in backBtnNames)
                    {
                        if (child.name == btnName)
                        {
                            chatRoomBackButton = child.GetComponent<Button>();
                            if (chatRoomBackButton == null)
                                chatRoomBackButton = child.gameObject.AddComponent<Button>();
                            break;
                        }
                    }
                    if (chatRoomBackButton != null) break;
                }
            }

            // chatInputArea 자동 연결
            // 실제 씬 구조: ChatRoomPanel > Background > InputArea
            if (chatInputArea == null)
            {
                Transform inputAreaTr = chatRoomPanel.transform.Find("Background/InputArea");
                if (inputAreaTr == null)
                    inputAreaTr = chatRoomPanel.transform.Find("InputArea");
                if (inputAreaTr == null)
                    inputAreaTr = FindChildByName(chatRoomPanel.transform, "InputArea");

                if (inputAreaTr != null)
                {
                    chatInputArea = inputAreaTr.gameObject;
                }
            }

            // MobileKeyboardHandler 자동 설정
            SetupMobileKeyboardHandler();
        }
    }

    /// <summary>
    /// MobileKeyboardHandler를 ChatRoomPanel에 자동 설정
    /// 키보드가 올라올 때 InputArea만 키보드 위로 이동 + ScrollView 하단 조정
    /// </summary>
    private void SetupMobileKeyboardHandler()
    {
        if (chatRoomPanel == null) return;

        Transform bgTransform = chatRoomPanel.transform.Find("Background")
                                ?? chatRoomPanel.transform.Find("Clip0926/Background");
        if (bgTransform == null) return;

        MobileKeyboardHandler handler = chatRoomPanel.GetComponent<MobileKeyboardHandler>();
        if (handler == null)
            handler = chatRoomPanel.AddComponent<MobileKeyboardHandler>();

        handler.backgroundRect = bgTransform.GetComponent<RectTransform>();

        // InputArea 연결
        if (chatInputArea != null)
            handler.inputAreaRect = chatInputArea.GetComponent<RectTransform>();
        else
        {
            Transform inputAreaTr = bgTransform.Find("InputArea");
            if (inputAreaTr != null)
                handler.inputAreaRect = inputAreaTr.GetComponent<RectTransform>();
        }

        // ScrollRect 및 ScrollView RectTransform 연결
        if (chatMessageContent != null)
        {
            ScrollRect sr = chatMessageContent.GetComponentInParent<ScrollRect>();
            if (sr != null)
            {
                handler.chatScrollRect = sr;
                handler.scrollViewRect = sr.GetComponent<RectTransform>();
            }
        }

        // 키보드 닫기 대상 InputField 연결
        handler.targetInputField = chatInput;
    }

    /// <summary>
    /// 이름으로 자식 Transform 찾기 (재귀)
    /// </summary>
    private Transform FindChildByName(Transform parent, string name)
    {
        foreach (Transform child in parent)
        {
            if (child.name == name)
                return child;

            Transform found = FindChildByName(child, name);
            if (found != null)
                return found;
        }
        return null;
    }

    private Button FindButtonInChildren(Transform parent, string[] names)
    {
        foreach (Transform child in parent)
        {
            foreach (string name in names)
            {
                if (child.name.Contains(name) || child.name.ToLower().Contains("close") || child.name.ToLower().Contains("back"))
                {
                    Button btn = child.GetComponent<Button>();
                    if (btn != null)
                    {
                        return btn;
                    }
                }
            }

            // 자식의 자식도 검색
            Button found = FindButtonInChildren(child, names);
            if (found != null) return found;
        }
        return null;
    }

    private void SetupButtons()
    {
        // 메시지 패널 닫기 버튼
        if (closeButton != null)
            closeButton.onClick.AddListener(CloseMessagePanel);

        if (sendButton != null)
            sendButton.onClick.AddListener(OnSendButtonClicked);

        if (chatRoomBackButton != null)
            chatRoomBackButton.onClick.AddListener(CloseChatRoom);

        if (searchButton != null)
            searchButton.onClick.AddListener(OnSearchButtonClicked);

        if (searchInput != null)
        {
            searchInput.onValueChanged.AddListener(OnSearchInputChanged);
            // 키패드 엔터(완료)로 바로 검색 — 예전 onEndEdit 은 포커스만 잃어도 불려 걸러 냈는데, 휴대폰 엔터도
            // 키보드가 닫힌 뒤에 와 같이 걸러졌다 → 돋보기를 다시 눌러야 했다 (2026-10-16)
            searchInput.onSubmit.AddListener(OnSearchSubmit);
        }
    }

    void OnDestroy()
    {
        StopPolling();
        R0926ShopInbox.Changed -= OnShopInbox;
    }

    // ── 가게 대화방 줄 (12-08 대표님 「주문 들어오는 건 '메세지' 탭에서 '우팡이네' 로 해서 계속 메세지가 오도록」) ──
    // 내가 사장님 · 직원인 가게마다 한 줄 (R0926ShopInbox) — 받기 전 주문 수가 안 읽음 · 받기 전 주문이 있으면 맨 위. 누르면 가게 대화방(R0926ShopRoomPage)
    private void OnShopInbox()
    {
        UpdateUnreadUI();
        if (messagePanel != null && messagePanel.activeInHierarchy) RefreshConversationUI();
    }

    private static List<ConversationSummary> ShopRows()
    {
        var list = new List<ConversationSummary>();
        foreach (var s in R0926ShopInbox.Shops)
            list.Add(new ConversationSummary
            {
                userId = "shop:" + s.id,
                username = s.name,
                lastMessage = string.IsNullOrEmpty(s.lastText) ? "주문이 들어오면 여기로 와요" : s.lastText,
                lastMessageTime = s.lastAt,
                unreadCount = s.newCount,
                avatarUrl = s.photo,
                isShop = true,
                shopId = s.id,
            });
        return list;
    }

    public static void OpenShopRoom(string shopId, string shopName)
    {
        var sheet = R0926ShopSheet.I;
        if (sheet == null || string.IsNullOrEmpty(shopId)) return;
        var have = sheet.Find<R0926ShopRoomPage>();
        if (have != null && have.ShopId == shopId && sheet.PopTo(p => p == have)) return;
        R0926ShopInbox.Poke();
        sheet.ResetTo(new R0926ShopRoomPage(shopId, shopName));
    }

    private void SetupShopItem(GameObject item, ConversationSummary conv)
    {
        SetupConversationItem(item, conv);
        // 가게 이름은 관리자 「WOOPANG」 줄처럼 노란 글 · 사진 자리는 가게 대표 사진 (12-10 대표님 「가게채팅의 경우 메인사진이 반영되어서 프로필 위치에 … 글자는 노란색으로」)
        Text usernameText = item.transform.Find("Content/UsernameText")?.GetComponent<Text>();
        if (usernameText != null) { R0926ChatTitle.Row(usernameText, false); usernameText.color = shopNameColor; }
        Transform avatarTransform = item.transform.Find("Content/Avatar");
        if (avatarTransform != null) ProfileManager.LoadAvatarWithMaskAsync(conv.userId, conv.avatarUrl, avatarTransform, conv.username);
        PaintAvatarRing(item, null);
        Transform contentArea = item.transform.Find("Content");
        Button btn = contentArea != null ? contentArea.GetComponent<Button>() : null;
        if (btn != null)
        {
            btn.onClick.RemoveAllListeners();
            string id = conv.shopId, name = conv.username;
            btn.onClick.AddListener(() => OpenShopRoom(id, name));
        }
        item.name = "ShopRow_" + conv.shopId;
    }

    void OnApplicationFocus(bool hasFocus)
    {
        isAppFocused = hasFocus;

        if (hasFocus)
        {
            // 앱이 포그라운드로 돌아왔을 때 시스템 알림 및 배지 클리어
            ClearSystemNotificationsAndBadge();

            // 앱이 포그라운드로 돌아왔을 때 데이터 갱신 (패널이 열려있을 때만, 로그인 팝업 오발 방지)
            if (LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn)
            {
                // 패널이 열려있으면 목록 새로고침
                if (messagePanel != null && messagePanel.activeInHierarchy)
                {
                    StartCoroutine(LoadConversationList());
                }

                // chatRoomPanel이 열려있으면 채팅방도 새로고침 (일반 DM 은 새 메시지만 붙인다 — 깜빡임 없음)
                if (chatRoomPanel != null && chatRoomPanel.activeInHierarchy && !string.IsNullOrEmpty(currentChatUserId))
                {
                    if (isAdminChat) StartCoroutine(LoadChatMessages(currentChatUserId, true));
                    else StartCoroutine(AppendNewChatMessages(currentChatUserId));
                }

                // 안읽음 카운트 갱신 (뱃지)
                StartCoroutine(FetchUnreadCount());
            }
        }
    }

    /// <summary>
    /// 시스템 알림 센터 및 앱 배지 클리어 (앱 포그라운드 복귀 시)
    /// </summary>
    private void ClearSystemNotificationsAndBadge()
    {
#if UNITY_IOS
        // iOS: 알림 센터 클리어 + 앱 아이콘 배지 리셋
        Unity.Notifications.iOS.iOSNotificationCenter.RemoveAllDeliveredNotifications();
        Unity.Notifications.iOS.iOSNotificationCenter.ApplicationBadge = 0;
#elif UNITY_ANDROID
        // Android: 상태바 알림 클리어
        Unity.Notifications.Android.AndroidNotificationCenter.CancelAllDisplayedNotifications();
#endif
    }

    void OnApplicationPause(bool pauseStatus)
    {
        isAppFocused = !pauseStatus;
    }

    #region Public Methods

    /// <summary>
    /// chatRoomPanel이 열려있고 해당 userId의 대화방인지 확인
    /// FirebaseNotification에서 푸시 알림 억제 판단에 사용
    /// </summary>
    public bool IsChatRoomOpenForUser(string userId)
    {
        if (string.IsNullOrEmpty(userId)) return false;
        return chatRoomPanel != null && chatRoomPanel.activeSelf && currentChatUserId == userId;
    }

    /// <summary>
    /// chatRoomPanel이 열려있고 해당 userId 대화방이면 리프레시
    /// FirebaseNotification에서 포그라운드 복귀 시 호출
    /// </summary>
    public void RefreshChatRoomIfNeeded(string userId)
    {
        if (chatRoomPanel != null && chatRoomPanel.activeInHierarchy && currentChatUserId == userId)
        {
            if (isAdminChat) StartCoroutine(LoadChatMessages(userId, true));
            else StartCoroutine(AppendNewChatMessages(userId));

            // 관리자 채팅방이 열려있으면 읽음 시간 갱신 (unread 0 유지)
            if (isAdminChat)
            {
                PlayerPrefs.SetString("AdminBroadcastLastReadTime", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                PlayerPrefs.Save();
            }
        }

        // messagePanel이 열려있으면 목록도 갱신
        if (messagePanel != null && messagePanel.activeInHierarchy)
        {
            RefreshConversationUI();
        }
    }

    /// <summary>
    /// 메시지 패널 열기
    /// </summary>
    public void OpenMessagePanel()
    {
        // 로그인 체크 - 로그인 안 되어 있으면 로그인 팝업 표시
        if (LoginManager.Instance == null || !LoginManager.Instance.IsLoggedIn)
        {
            if (LoginManager.Instance != null)
            {
                LoginManager.Instance.ShowLoginRequirementPopup();
            }
            return;
        }
        if (!R0926PetGate.Check()) return;   // 반려동물 인증 전 — 메세지는 막고 「인증 / 나중에」 (12-01)

        HideAllPanels();
        if (messagePanel != null)
        {
            messagePanel.SetActive(true);

            // CloseButton도 명시적으로 활성화
            if (closeButton != null)
            {
                closeButton.gameObject.SetActive(true);
            }
            else
            {
                Transform closeBtnTransform = messagePanel.transform.Find("CloseButton");
                if (closeBtnTransform != null)
                {
                    closeBtnTransform.gameObject.SetActive(true);
                }
            }
        }

        // 검색 상태 초기화
        isSearchMode = false;
        isServerSearchActive = false;
        if (searchInput != null)
        {
            searchInput.text = "";
            searchInput.gameObject.SetActive(true);

            // placeholder 다국어 설정
            if (searchInput.placeholder != null)
            {
                Text placeholderText = searchInput.placeholder.GetComponent<Text>();
                if (placeholderText != null)
                {
                    placeholderText.text = GetLocalizedSearchPlaceholder();
                }
            }
        }
        UpdateSearchButtonIcon(false);

        StartCoroutine(LoadConversationList());
        StartPolling();
    }

    /// <summary>
    /// 안 읽은 메시지 수 새로고침
    /// </summary>
    public void RefreshUnreadCount()
    {
        if (CheckLogin())
            StartCoroutine(FetchUnreadCount());
    }

    /// <summary>
    /// FCM 푸시 수신 시 대화 목록 새로고침 (외부 호출용)
    /// </summary>
    public void RefreshConversations()
    {
        if (!CheckLogin()) return;

        // 메시지 패널이 열려있으면 대화 목록 새로고침
        if (messagePanel != null && messagePanel.activeInHierarchy)
        {
            StartCoroutine(LoadConversationList());
        }

        // 안읽음 카운트 항상 업데이트
        StartCoroutine(FetchUnreadCount());
    }

    /// <summary>
    /// FCM 푸시로 수신된 DM을 즉시 대화 목록에 추가/업데이트
    /// </summary>
    /// <param name="senderId">발신자 ID</param>
    /// <param name="senderUsername">발신자 이름</param>
    /// <param name="messageContent">메시지 내용</param>
    /// <param name="avatarUrl">발신자 아바타 URL (선택)</param>
    public void AddOrUpdateConversationFromPush(string senderId, string senderUsername, string messageContent, string avatarUrl = null, bool suppressUnread = false)
    {

        if (string.IsNullOrEmpty(senderId) || string.IsNullOrEmpty(senderUsername))
            return;

        // 자신이 보낸 메시지는 무시
        if (LoginManager.Instance != null && senderId == LoginManager.Instance.CurrentUserId.ToString())
            return;

        // WOOPANG/관리자 메시지 확인 (sender_id=3 또는 username에 woopang 포함)
        bool isWoopangMessage = senderId == "3" ||
                                senderId.ToLower() == "woopang" ||
                                senderUsername.ToLower().Contains("woopang");
        

        // WOOPANG 메시지도 이제 대화 목록에 스레딩되도록 처리 (AddLocationNotificationFromPush로 보내지 않음)
        // 단, isSystemMessage 플래그를 true로 설정하여 스타일링 유지

        string currentTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        // 관리자 메시지는 서버 DB에 이미 저장됨 → 로컬 저장 불필요
        // 채팅방 진입 시 서버 API에서 조회

        // 기존 대화 찾기
        int existingIndex = -1;
        for (int i = 0; i < conversations.Count; i++)
        {
            if (conversations[i].userId == senderId)
            {
                existingIndex = i;
                break;
            }
        }

        // 채팅방이 열려있고 해당 대화방이면 unreadCount 증가 스킵
        bool isChatRoomOpen = IsChatRoomOpenForUser(senderId);

        if (existingIndex >= 0)
        {
            // 기존 대화 업데이트
            var existingConv = conversations[existingIndex];
            existingConv.lastMessage = messageContent;
            existingConv.lastMessageTime = currentTime;
            if (!isChatRoomOpen && !suppressUnread)
                existingConv.unreadCount++;
            if (isWoopangMessage)
            {
                existingConv.isSystemMessage = true;
                existingConv.isAdminBroadcast = true;
            }
            // suppressUnread일 때 기존 unread를 건드리지 않음 (이미 읽은 메시지 복구 시)
            if (suppressUnread)
            {
                existingConv.isRead = true;
            }
        }
        else
        {
            // 새 대화 추가
            var newConv = new ConversationSummary
            {
                userId = senderId,
                username = senderUsername,
                avatarUrl = avatarUrl ?? "",
                lastMessage = messageContent,
                lastMessageTime = currentTime,
                unreadCount = (isChatRoomOpen || suppressUnread) ? 0 : 1,
                isSystemMessage = isWoopangMessage,
                isAdminBroadcast = isWoopangMessage,
                isRead = suppressUnread
            };

            conversations.Add(newConv);
        }

        SortConversationsByTime();

        if (!isChatRoomOpen && !suppressUnread)
        {
            // 관리자 공지는 GetAdminBroadcastUnreadCount()로 별도 계산하므로 totalUnreadCount에 더하지 않음
            if (!isWoopangMessage)
            {
                totalUnreadCount++;
            }
            else
            {
            }
        }
        UpdateUnreadUI();

        // 채팅방이 열려있으면 즉시 메시지 버블 추가 + 읽음시간 갱신
        if (isChatRoomOpen)
        {

            // 관리자 메시지를 chatRoom에서 바로 보고 있으므로 읽음시간 즉시 갱신
            if (isWoopangMessage)
            {
                string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                PlayerPrefs.SetString("AdminBroadcastLastReadTime", nowStr);
                PlayerPrefs.Save();
            }

            if (isAdminChat)
            {
                // 관리자 채팅방: 최신 메시지를 하단에 추가
                AppendAdminMessageAtBottom("WOOPANG", messageContent, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
            }
            else
            {
                // 일반 DM: 새 메시지만 받아 아래에 붙인다 (효과음도 거기서 — 폴링과 겹쳐도 한 번만)
                StartCoroutine(AppendNewChatMessages(senderId));
            }
        }

        // 메시지 패널이 열려있으면 UI 즉시 갱신
        if (messagePanel != null && messagePanel.activeInHierarchy)
        {
            RefreshConversationUI();
        }
    }

    /// <summary>
    /// 대화 목록 UI 갱신 (conversations 리스트 기반)
    /// </summary>
    private void RefreshConversationUI()
    {
        if (conversationListContent == null || ShowingSearch) return;

        // 모든 기존 아이템 삭제 후 한 번만 그린다
        ClearContent(conversationListContent);
        RenderConversationList();
    }

    /// <summary>
    /// 현재 안읽음 카운트 반환
    /// </summary>
    public int GetUnreadCount()
    {
        return totalUnreadCount + GetAdminBroadcastUnreadCount() + GetUnreadLocationNotificationCount() + R0926ShopInbox.TotalNew;
    }

    /// <summary>
    /// 메시지 패널 닫기
    /// </summary>
    public void CloseMessagePanel()
    {
        HideAllPanels();
    }

    /// <summary>
    /// 다른 화면(보물찾기 상세)으로 넘어갈 때 — 대화방·메시지 목록을 움직임 없이 바로 닫는다.
    /// 뒤로가기로 닫으면 대화방이 옆으로 빠지는 사이 목록이 다시 켜져 상세 위에 남았다 (10-13 대표님).
    /// 프로필 뒤에 숨겨 둔 대화방도 정리해 프로필이 닫힐 때 되살아나지 않게 한다
    /// </summary>
    public void CloseAway()
    {
        if (profileOpenedFromChatRoom || (chatRoomPanel != null && chatRoomPanel.activeSelf)) LeaveChatRoom();
        if (messagePanel != null && messagePanel.activeSelf && closeButton != null) closeButton.onClick.Invoke();   // 도크 X 와 같은 길로 닫는다
    }

    #region System Notification (시스템 알림 - DM과 통합)

    /// <summary>
    /// FCM 푸시로 수신된 시스템 알림 추가 (DM 목록에 통합, 로그인 없이도 저장)
    /// </summary>
    public void AddLocationNotificationFromPush(string title, string body, string notificationId,
        float latitude = 0f, float longitude = 0f, float radius = 0f, string distance = "", string followFrom = null)
    {
        if (string.IsNullOrEmpty(notificationId))
        {
            notificationId = $"sys_{DateTime.Now.Ticks}";
        }

        // 중복 체크
        foreach (var existing in conversations)
        {
            if (existing.notificationId == notificationId)
            {
                return;
            }
        }

        string currentTime = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        bool seeing = IsChatRoomOpenForUser(WoopangId);   // WOOPANG 대화를 보고 있으면 바로 아래에 붙고 읽은 것으로

        // 시스템 메시지로 conversations에 추가
        var systemMessage = new ConversationSummary
        {
            userId = $"system_{notificationId}",
            username = title,
            avatarUrl = "",
            lastMessage = body,
            lastMessageTime = currentTime,
            unreadCount = seeing ? 0 : 1,
            isSystemMessage = true,
            isRead = seeing,
            notificationId = notificationId,
            latitude = latitude,
            longitude = longitude,
            radius = radius,
            distance = distance,
            followFrom = followFrom
        };

        conversations.Insert(0, systemMessage);
        SortConversationsByTime();
        SaveSystemNotifications();
        if (seeing && !chatLoading) AppendAdminMessageAtBottom("WOOPANG", NoticeText(systemMessage), currentTime, followFrom);   // 불러오는 중이면 그 불러오기가 함께 그린다

        // 메시지 패널이 열려있으면 UI 갱신
        if (messagePanel != null && messagePanel.activeInHierarchy)
        {
            RefreshConversationUI();
        }

        // 안읽음 카운트 업데이트
        UpdateUnreadUI();
    }

    /// <summary>
    /// 시스템 알림만 저장 (PlayerPrefs)
    /// </summary>
    private void SaveSystemNotifications()
    {
        try
        {
            var systemMessages = conversations.FindAll(IsDeviceNotice);   // 서버 공지 요약 줄(userId "3")은 서버에서 다시 받는다
            var list = new ConversationSummaryList { conversations = systemMessages };
            string json = JsonUtility.ToJson(list);
            PlayerPrefs.SetString(SystemNotificationKey, json);
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MessagePanel] 시스템 알림 저장 실패: {ex.Message}");
        }
    }

    /// <summary>
    /// 시스템 알림 로드 (PlayerPrefs)
    /// </summary>
    private void LoadSystemNotifications()
    {
        try
        {
            string json = PlayerPrefs.GetString(SystemNotificationKey, "");
            if (!string.IsNullOrEmpty(json))
            {
                var list = JsonUtility.FromJson<ConversationSummaryList>(json);
                if (list != null && list.conversations != null)
                {
                    // 기존 알림 제거 후 로드
                    conversations.RemoveAll(IsDeviceNotice);

                    foreach (var conv in list.conversations)
                    {
                        // 예전 저장본의 공지 요약 줄("3") · system_{id} 형태의 WOOPANG 대화방은 스킵 (중복 방지)
                        if (!IsDeviceNotice(conv)) continue;
                        if (conv.userId != null && conv.userId.StartsWith("system_") &&
                            (conv.username == "WOOPANG" || (conv.username != null && conv.username.Contains("WOOPANG"))))
                        {
                            continue;
                        }
                        conversations.Add(conv);
                    }

                    SortConversationsByTime();
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MessagePanel] 시스템 알림 로드 실패: {ex.Message}");
        }
    }

    /// <summary>
    /// 대화 목록을 시간순으로 정렬 (최신순)
    /// </summary>
    private void SortConversationsByTime()
    {
        conversations.Sort((a, b) =>
        {
            DateTime timeA, timeB;
            DateTime.TryParse(a.lastMessageTime, out timeA);
            DateTime.TryParse(b.lastMessageTime, out timeB);
            return timeB.CompareTo(timeA); // 최신순
        });
    }

    /// <summary>
    /// 시스템 알림 안읽음 개수
    /// </summary>
    public int GetUnreadLocationNotificationCount()
    {
        int count = 0;
        foreach (var c in conversations)
        {
            // 관리자 공지는 별도로 GetAdminBroadcastUnreadCount()에서 계산하므로 제외
            if (IsDeviceNotice(c) && !c.isRead) count++;
        }
        return count;
    }

    #endregion

    /// <summary>
    /// 특정 사용자와의 대화방 열기
    /// </summary>
    public void OpenChatRoom(string userId, string username, string avatarUrl = null, bool isAdmin = false)
    {
        if (!isAdmin && userId != WoopangId && !R0926PetGate.Check()) return;   // 반려동물 인증 전 — 우팡 고객센터 말고는 막는다 (12-01 · 여는 쪽들도 창을 닫기 전에 먼저 본다)
        currentChatUserId = userId;
        currentChatUsername = username;
        currentChatAvatarUrl = avatarUrl;
        isAdminChat = isAdmin;

        // 메시지 패널에서 채팅룸으로 이동 시 메시지 패널 닫기 — 목록에서 들어갈 땐 옆으로 넘긴 뒤에 닫는다 (R0926ChatNav)
        bool pushed = false;
        if (messagePanel != null && messagePanel.activeSelf)
        {
            pushed = R0926ChatNav.Instance != null && R0926ChatNav.Instance.TryPushFromList();
            if (!pushed) messagePanel.SetActive(false);
        }

        ActivateChatRoomPanel();
        if (pushed) R0926ChatNav.Instance.ChatShown();   // 켠 그 자리에서 대화방 그늘을 걷는다 — 목록 그늘과 겹쳐 한 번 어두워졌다 밝아지지 않게 (12-05)

        // chatRoomTitle 유효성 검증 + 재연결
        ValidateAndReconnectChatRoomTitle();

        if (chatRoomTitle != null)
        {
            chatRoomTitle.text = username;
            R0926ChatTitle.Paint(chatRoomTitle, isAdmin || R0926ChatTitle.Official(userId));   // 흰 글 + 공식 방은 체크 배지 — 프로필 · 검색 · 알림으로 연 woopang 방도 (12-03)
            Canvas.ForceUpdateCanvases();
        }

        // 채팅방 아바타 - 중앙 캐시 시스템 사용
        if (chatRoomAvatar != null)
        {
            ProfileManager.LoadAvatarWithMaskAsync(userId, avatarUrl, chatRoomAvatar.transform, username);
        }

        // 채팅방 아바타 터치 → 프로필 열기 (Admin이 아닌 경우만)
        if (chatRoomAvatar != null && !isAdmin)
        {
            // AvatarMask(부모) 또는 chatRoomAvatar 자체에 핸들러 추가
            GameObject targetObj = chatRoomAvatar.transform.parent != null
                ? chatRoomAvatar.transform.parent.gameObject
                : chatRoomAvatar.gameObject;

            // 부모에 Image 없으면 투명 Image 추가 (IPointerClickHandler에 필요)
            Image parentImg = targetObj.GetComponent<Image>();
            if (parentImg == null)
            {
                parentImg = targetObj.AddComponent<Image>();
                parentImg.color = new Color(0, 0, 0, 0);
            }
            parentImg.raycastTarget = true;

            // 기존 핸들러 제거 (이전 세션의 핸들러가 남지 않도록)
            AvatarTapHandler existingHandler = targetObj.GetComponent<AvatarTapHandler>();
            if (existingHandler != null)
                Destroy(existingHandler);

            AvatarTapHandler avatarHandler = targetObj.AddComponent<AvatarTapHandler>();
            avatarHandler.Initialize(userId, username, OpenProfileFromChatRoom);
        }

        // Admin/시스템 메시지인 경우 입력창 비활성화
        SetChatInputEnabled(!isAdmin);

        StartCoroutine(LoadChatMessages(userId, isAdmin));
        if (chatPollCoroutine != null) { StopCoroutine(chatPollCoroutine); chatPollCoroutine = null; }
        if (!isAdmin) chatPollCoroutine = StartCoroutine(ChatPollLoop(userId));

        // 읽음 처리 (WOOPANG 관리자 채팅방 포함)
        {
            // 로컬 unreadCount 즉시 0으로 설정 (UI 즉시 반영)
            var conv = conversations.Find(c => c.userId == userId);
            if (conv != null && conv.unreadCount > 0)
            {

                // 관리자 공지는 totalUnreadCount에 포함되지 않으므로 차감하지 않음
                // (GetAdminBroadcastUnreadCount()로 별도 계산)
                if (!conv.isAdminBroadcast)
                {
                    totalUnreadCount = Mathf.Max(0, totalUnreadCount - conv.unreadCount);
                }
                conv.unreadCount = 0;
                conv.isRead = true;
                UpdateUnreadUI();

                // 시스템 메시지면 로컬 저장도 업데이트
                if (conv.isSystemMessage && !conv.isAdminBroadcast)
                {
                    SaveSystemNotifications();
                }
            }

            if (isAdmin)
            {
                MarkDeviceNoticesRead();   // 이 기기 알림도 같은 WOOPANG 대화에 있다
                if (woopangServerUnread > 0)   // 서버가 안 읽음으로 센 WOOPANG 안내 — 대화방이 받아 와 서버에도 읽음 처리한다. 숫자는 지금 내린다
                {
                    totalUnreadCount = Mathf.Max(0, totalUnreadCount - woopangServerUnread);
                    woopangServerUnread = 0;
                    UpdateUnreadUI();
                }

                // 관리자 채팅방 읽음 시간 저장 (unread 카운트 계산용)
                PlayerPrefs.SetString("AdminBroadcastLastReadTime", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
                PlayerPrefs.Save();

                // conv가 없거나 unreadCount가 이미 0이더라도 UI 갱신 (관리자 unread 반영)
                if (conv != null && conv.unreadCount == 0)
                {
                    UpdateUnreadUI();
                }
            }
            else
            {
                // 서버 반영 전까지 이 유저의 unreadCount를 로컬에서 강제 0 유지
                recentlyMarkedReadUserIds.Add(userId);

                // 서버에도 읽음 처리 요청
                StartCoroutine(MarkMessagesAsRead(userId));
            }

            // 메시지 패널이 열려있으면 UI 갱신
            if (messagePanel != null && messagePanel.activeInHierarchy)
            {
                RefreshConversationUI();
            }
        }
    }

    /// <summary>
    /// chatRoomTitle이 chatRoomPanel의 자식인지 검증하고, 아니면 재연결
    /// </summary>
    private void ValidateAndReconnectChatRoomTitle()
    {
        if (chatRoomPanel == null) return;

        bool needsReconnect = (chatRoomTitle == null);
        if (!needsReconnect && chatRoomTitle != null)
        {
            needsReconnect = !chatRoomTitle.transform.IsChildOf(chatRoomPanel.transform);
        }

        if (needsReconnect)
        {
            Transform titleTr = chatRoomPanel.transform.Find("Background/Header/ChatTitle");
            if (titleTr == null) titleTr = chatRoomPanel.transform.Find("Header/ChatTitle");
            if (titleTr == null) titleTr = chatRoomPanel.transform.Find("Background/Header/TitleText");
            if (titleTr == null) titleTr = FindChildByName(chatRoomPanel.transform, "ChatTitle");
            if (titleTr != null)
            {
                chatRoomTitle = titleTr.GetComponent<Text>();
            }
        }
    }

    /// <summary>
    /// 채팅 입력창 활성화/비활성화
    /// Admin/WOOPANG: InputArea 표시 + 입력 비활성화 + placeholder 안내
    /// 일반 DM: InputArea 표시 + 입력 활성화 + "메시지 입력" placeholder
    /// </summary>
    private void SetChatInputEnabled(bool enabled)
    {
        // InputArea는 항상 표시 (레이아웃 유지, 비활성화만 처리)
        if (chatInputArea != null)
        {
            chatInputArea.SetActive(true);
        }
        if (chatPhoto != null) chatPhoto.Show(enabled);

        if (chatInput != null)
        {
            chatInput.interactable = enabled;
            if (!enabled) chatInput.text = "";

            // placeholder 설정 (다국어 지원)
            if (chatInput.placeholder != null)
            {
                Text placeholderText = chatInput.placeholder.GetComponent<Text>();
                if (placeholderText != null)
                {
                    if (enabled)
                    {
                        placeholderText.text = LocalizationManager.Instance != null
                            ? LocalizationManager.Instance.GetText("message_placeholder")
                            : R0926LocalizedText.Say("메시지 입력...", "Enter message...", "メッセージを入力...", "输入消息...", "Escribir mensaje...");
                    }
                    else
                    {
                        placeholderText.text = LocalizationManager.Instance != null
                            ? LocalizationManager.Instance.GetText("chat_readonly_placeholder")
                            : R0926LocalizedText.Say("대화를 할 수 없는 채팅방입니다", "This chat room is not available for conversation", "会話ができないチャットルームです", "此聊天室无法进行对话", "Esta sala de chat no está disponible para conversación");
                    }
                }
            }
        }

        if (sendButton != null)
        {
            sendButton.interactable = enabled;
        }
    }

    /// <summary>
    /// 대화방 닫기 (뒤로가기 - Message_Button 클릭 시뮬레이션)
    /// </summary>
    public void CloseChatRoom()
    {
        LeaveChatRoom();
        if (!R0926PetGate.Allowed) return;   // 인증 전 — 우팡 고객센터 대화에서 나오면 메세지 목록 대신 화면으로

        // Message_Button 클릭 트리거 (모든 관련 로직 실행)
        if (navigationMessageButton != null)
        {
            navigationMessageButton.onClick.Invoke();
        }
        else
        {
            // 폴백: 직접 메시지 패널 열기
            OpenMessagePanel();
        }
    }

    /// <summary>
    /// 대화방 정리 (읽음 시간 · 폴링 멈춤 · 아바타 · 입력창) — 메시지 목록은 열지 않는다
    /// </summary>
    private void LeaveChatRoom()
    {
        // 관리자 채팅방을 닫을 때 → 현재 시간으로 읽음시간 갱신
        // (서버 broadcast 시간과 푸시 수신 시간의 차이로 인한 false unread 방지)
        if (currentChatUserId == "3" || isAdminChat)
        {
            string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
            PlayerPrefs.SetString("AdminBroadcastLastReadTime", nowStr);
            PlayerPrefs.Save();
        }

        if (chatRoomPanel != null)
            chatRoomPanel.SetActive(false);
        if (chatPollCoroutine != null) { StopCoroutine(chatPollCoroutine); chatPollCoroutine = null; }
        chatLoadVersion++;   // 진행 중이던 불러오기 결과는 버린다
        EndChatSkeleton();

        // 채팅방 닫을 때 아바타 핸들러 정리
        if (chatRoomAvatar != null)
        {
            GameObject targetObj = chatRoomAvatar.transform.parent != null
                ? chatRoomAvatar.transform.parent.gameObject
                : chatRoomAvatar.gameObject;

            // AvatarTapHandler 제거
            AvatarTapHandler handler = targetObj.GetComponent<AvatarTapHandler>();
            if (handler != null)
            {
                Destroy(handler);
            }
        }

        // 채팅방 빈 상태 UI 정리
        ShowChatEmptyState(false);

        // 입력창 다시 활성화 (다음 대화를 위해)
        SetChatInputEnabled(true);

        currentChatUserId = null;
        currentChatUsername = null;
        currentChatAvatarUrl = null;
        isAdminChat = false;
        profileOpenedFromChatRoom = false;
    }

    // ============================================================
    // 아바타 탭 → 프로필 열기 & 패널 전환
    // ============================================================

    private bool profileOpenedFromChatRoom = false;
    private string savedChatUserId;
    private string savedChatUsername;

    /// <summary>이 사람과의 대화창을 숨기고 그 사람 프로필을 띄운 중인지 — 프로필의 '메세지 보내기'는 닫기만 하면 된다</summary>
    public bool IsChatBehindProfile(string userId) => profileOpenedFromChatRoom && !string.IsNullOrEmpty(userId) && savedChatUserId == userId;

    /// <summary>
    /// 채팅방에서 아바타 탭 시 프로필 열기
    /// ChatRoomPanel을 숨기고 FullProfilePanel을 표시
    /// </summary>
    public void OpenProfileFromChatRoom(string userId, string username)
    {
        if (ProfileManager.Instance == null) return;

        // 현재 채팅방 정보 저장 (나중에 돌아오기 위해)
        savedChatUserId = currentChatUserId;
        savedChatUsername = currentChatUsername;
        profileOpenedFromChatRoom = true;

        // ChatRoomPanel 숨기기
        if (chatRoomPanel != null)
            chatRoomPanel.SetActive(false);

        // API로 프로필 로드 시도 → 실패 시 더미 프로필 표시
        StartCoroutine(OpenProfileWithFallback(userId, username));
    }

    /// <summary>
    /// 채팅방에서 프로필 열기 (API 호출)
    /// </summary>
    private IEnumerator OpenProfileWithFallback(string userId, string username)
    {
        yield return null;

        if (ProfileManager.Instance != null)
        {
            ProfileManager.Instance.ShowProfile(userId);
            ProfileManager.Instance.SetOnCloseCallback(OnProfileClosedReturnToChatRoom);
        }
    }

    /// <summary>
    /// 프로필 패널이 닫힐 때 채팅방으로 돌아가기
    /// </summary>
    private void OnProfileClosedReturnToChatRoom()
    {
        if (!profileOpenedFromChatRoom) return;

        profileOpenedFromChatRoom = false;

        // ChatRoomPanel 다시 표시
        if (chatRoomPanel != null && !string.IsNullOrEmpty(savedChatUserId))
        {
            ActivateChatRoomPanel();
        }

        savedChatUserId = null;
        savedChatUsername = null;
    }

    /// <summary>
    /// 대화 삭제 (스와이프로 호출)
    /// </summary>
    public void DeleteConversation(string otherUserId)
    {
        StartCoroutine(DeleteConversationCoroutine(otherUserId));
    }

    /// <summary>
    /// 메시지에 좋아요 (더블터치)
    /// </summary>
    public void LikeMessage(int messageId, RectTransform messageRect)
    {
        StartCoroutine(LikeMessageCoroutine(messageId, messageRect, true));
    }

    /// <summary>
    /// 메시지 좋아요 토글 (하트 아이콘 탭)
    /// </summary>
    public void ToggleLikeMessage(int messageId, bool setLiked, HeartLikeButtonHandler handler)
    {
        StartCoroutine(ToggleLikeCoroutine(messageId, setLiked, handler));
    }

    #endregion

    #region Conversation List

    // 대화 목록 불러오기는 여러 곳(창 열기 · 안 읽음 수 변화 · 앱 복귀 · 푸시)에서 동시에 시작될 수 있다.
    // 예전엔 각자 끝날 때 목록 전체를 그려 같은 대화가 두 번씩 보였다 — 가장 마지막에 시작한 것만 그린다.
    private int convLoadVersion;
    private bool conversationsLoadedOnce;

    private IEnumerator LoadConversationList()
    {
        int myVersion = ++convLoadVersion;

        // 받아 둔 목록이 있으면 곧바로 보여 주고 뒤에서 새로 고친다 (스켈레톤은 처음 한 번만, 그것도 늦을 때만)
        bool search = ShowingSearch;
        bool showSkeleton = !search && (!conversationsLoadedOnce || conversations.Count == 0);
        EndListSkeleton();
        if (!search) ClearContent(conversationListContent);
        if (showSkeleton)
            listSkeletonWait = StartCoroutine(SkeletonIfSlow(false));
        else if (!search)
            RenderConversationList();
        ForceLayoutUpdate();

        // 1. 관리자 공지 로드
        yield return StartCoroutine(LoadAdminBroadcasts());
        if (myVersion != convLoadVersion) yield break;   // 새로 시작한 쪽이 스켈레톤을 정리한다

        // 관리자 공지를 conversations에 통합 (기존 항목 제거 후 재추가)
        MergeAdminBroadcastsIntoConversations();

        if (CheckLogin())
        {
            string userId = LoginManager.Instance.CurrentUser.id;
            string url = Api($"{ApiConfig.DM_CONVERSATIONS}?user_id={userId}");
            bool listOk = false;
            DMConversationItem woopangRow = null;

            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                LoginManager.ApplyAuth(request);
                yield return request.SendWebRequest();
                if (myVersion != convLoadVersion) yield break;

                if (request.result == UnityWebRequest.Result.Success)
                {
                    var response = JsonUtility.FromJson<DMConversationsResponse>(request.downloadHandler.text);

                    // 서버 응답에 있는 userId 목록 수집
                    var serverUserIds = new HashSet<string>();
                    if (response.conversations != null)
                        foreach (var conv in response.conversations)
                            serverUserIds.Add(conv.partner_id);

                    // 서버에 있는 DM만 제거 (로컬 전용 DM, 시스템 알림, 관리자 공지는 유지)
                    conversations.RemoveAll(c => !c.isSystemMessage && !c.isAdminBroadcast && serverUserIds.Contains(c.userId));

                    // 서버 대화 추가 — 같은 상대가 두 번 오면 하나만
                    int adjustedTotalUnread = 0;
                    if (response.conversations != null)
                    {
                        foreach (var conv in response.conversations)
                        {
                            if (conv.partner_id == WoopangId)
                            {
                                // WOOPANG(3) 이 남긴 안내는 WOOPANG 한 줄로 모은다 (아래 FoldWoopangNotes) — 예전엔 공지가 있으면 버려지고, 없으면 글만 보이고 열어도 없었다
                                woopangRow = conv;
                                if (!recentlyMarkedReadUserIds.Contains(WoopangId)) adjustedTotalUnread += conv.unread_count;
                                continue;
                            }
                            if (conversations.Exists(c => c.userId == conv.partner_id)) continue;
                            int unread = conv.unread_count;

                            // 최근 읽음 처리한 유저는 로컬에서 강제 0 유지 (서버 반영 지연 대응)
                            if (recentlyMarkedReadUserIds.Contains(conv.partner_id))
                                unread = 0;

                            conversations.Add(new ConversationSummary
                            {
                                userId = conv.partner_id,
                                username = conv.partner_username,
                                avatarUrl = conv.partner_avatar_url,
                                lastMessage = conv.last_message,
                                lastMessageTime = conv.last_message_time,
                                unreadCount = unread,
                                visibilityMode = conv.partner_visibility
                            });
                            adjustedTotalUnread += unread;
                        }
                    }

                    // 전체 안 읽음 수 업데이트 (로컬 강제 0 반영)
                    totalUnreadCount = recentlyMarkedReadUserIds.Count > 0 ? adjustedTotalUnread : response.total_unread;
                    UpdateUnreadUI();
                    conversationsLoadedOnce = true;
                    listOk = true;
                }
            }

            // WOOPANG 안내 — 서버 목록에 WOOPANG 줄이 있을 때만 글을 받으러 간다. 목록을 못 받았으면 지난번 것을 그대로 모은다
            if (listOk)
            {
                woopangConv = woopangRow;
                if (woopangRow == null) woopangNotes.Clear();
                else
                {
                    List<DMMessage> fresh = null;
                    yield return StartCoroutine(FetchWoopangNotes(n => fresh = n));
                    if (myVersion != convLoadVersion) yield break;
                    if (fresh != null) woopangNotes = fresh;
                }
                woopangServerUnread = woopangRow == null || recentlyMarkedReadUserIds.Contains(WoopangId) ? 0 : woopangRow.unread_count;
            }
            FoldWoopangNotes();
            UpdateUnreadUI();
        }

        EndListSkeleton();
        if (ShowingSearch) yield break;   // 그 사이 검색을 시작했으면 검색 결과를 그대로 둔다 (검색을 끝내면 받아 둔 목록을 그린다)
        ClearContent(conversationListContent);   // 그 사이 그려진 것(푸시 등)을 지우고 한 번만 그린다
        RenderConversationList();
        ForceLayoutUpdate();
    }

    /// <summary>시간순 정렬 후 DM + WOOPANG 한 줄을 그린다</summary>
    private void RenderConversationList()
    {
        var rows = ListRows();
        foreach (var conv in rows)
            CreateConversationItem(conv);
        ShowEmptyState(conversationListContent, GetLocalizedEmptyInboxMessage(), rows.Count == 0);
    }

    // ── WOOPANG 은 대화 하나 (10-21 대표님: 관리자 메세지가 같은 아이디로 두 줄 보였다) ──
    // 서버 공지(userId "3")와 이 기기에 온 알림(업로드 완료·위치·새 팔로워)이 예전엔 알림마다 'WOOPANG' 줄을 따로 그렸다.
    // 이제 목록엔 한 줄(가장 최근 것 · 안 읽음 합계)만, 누르면 둘을 시간순으로 모은 WOOPANG 대화방이 옆으로 열린다
    public const string WoopangId = "3";

    private struct WoopangLine { public DateTime at; public int seq; public string time, text, followFrom; public int huntId; public R0926ChatPhoto.Ref photo; }

    /// <summary>이 기기에 온 알림(업로드·위치·팔로우) — 서버 공지 요약 줄은 아니다</summary>
    private static bool IsDeviceNotice(ConversationSummary c) => c.isSystemMessage && !c.isAdminBroadcast && c.userId != WoopangId;

    private static bool IsWoopang(ConversationSummary c) => c.isSystemMessage || c.isAdminBroadcast || c.userId == WoopangId;

    /// <summary>알림 한 건의 말풍선 글 — 제목을 굵게 (팔로우 알림은 눌러서 팔로워 탭으로 가므로 › 를 붙인다)</summary>
    private static string NoticeText(ConversationSummary c)
    {
        string title = string.IsNullOrEmpty(c.username) ? "" : c.username.Replace("<", "＜");
        if (!string.IsNullOrEmpty(c.followFrom)) title += "  ›";
        return string.IsNullOrEmpty(title) ? c.lastMessage : "<b>" + title + "</b>\n" + c.lastMessage;
    }

    private static DateTime ParseTime(string s) => DateTime.TryParse(s, out var t) ? t : DateTime.MinValue;

    /// <summary>목록에 그릴 줄 — DM 은 상대마다 한 줄, WOOPANG(공지+알림)은 한 줄. 최신순</summary>
    private List<ConversationSummary> ListRows()
    {
        SortConversationsByTime();
        var rows = new List<ConversationSummary>();
        var seen = new HashSet<string>();
        ConversationSummary admin = null;
        ConversationSummary latestNotice = null;
        int noticeUnread = 0;
        foreach (var c in conversations)
        {
            if (IsDeviceNotice(c))
            {
                if (latestNotice == null) latestNotice = c;   // 이미 최신순
                if (!c.isRead) noticeUnread++;
                continue;
            }
            if (IsWoopang(c)) { if (admin == null) admin = c; continue; }
            if (seen.Add(c.userId)) rows.Add(c);   // 같은 상대가 목록에 두 번 들어가 있어도 한 줄만
        }

        if (admin != null || latestNotice != null)
        {
            bool noticeNewer = latestNotice != null && (admin == null || ParseTime(latestNotice.lastMessageTime) > ParseTime(admin.lastMessageTime));
            rows.Add(new ConversationSummary
            {
                userId = WoopangId,
                username = "WOOPANG",
                avatarUrl = "",
                lastMessage = noticeNewer ? NoticeText(latestNotice) : admin.lastMessage,
                lastMessageTime = noticeNewer ? latestNotice.lastMessageTime : admin.lastMessageTime,
                unreadCount = (admin != null ? admin.unreadCount : 0) + noticeUnread + woopangServerUnread,
                isAdminBroadcast = true,
                isSystemMessage = true
            });
            rows.Sort((a, b) => ParseTime(b.lastMessageTime).CompareTo(ParseTime(a.lastMessageTime)));
        }
        var shops = ShopRows();
        if (shops.Count > 0)
        {
            rows.AddRange(shops);
            rows.Sort((a, b) =>
            {
                bool an = a.isShop && a.unreadCount > 0, bn = b.isShop && b.unreadCount > 0;
                if (an != bn) return an ? -1 : 1;
                return ParseTime(b.lastMessageTime).CompareTo(ParseTime(a.lastMessageTime));
            });
        }
        return rows;
    }

    /// <summary>WOOPANG 대화방을 열면 이 기기 알림도 모두 읽은 것으로</summary>
    private void MarkDeviceNoticesRead()
    {
        bool changed = false;
        foreach (var c in conversations)
        {
            if (!IsDeviceNotice(c) || (c.isRead && c.unreadCount == 0)) continue;
            c.isRead = true;
            c.unreadCount = 0;
            changed = true;
        }
        if (!changed) return;
        SaveSystemNotifications();
        UpdateUnreadUI();
    }

    // ── WOOPANG(3) 이 서버에 남긴 안내 (11-09 대표님: 근처에 보물찾기가 열리면 'ㅇㅇ가 주최한 보물찾기가 시작되었습니다' 가 WOOPANG 으로 와서 참가할 수 있게) ──
    // 서버(hunts_server._notify_new)가 알림을 받은 사람마다 남긴다 — 첫 줄 '[보물찾기 · 제목]', 끝 줄 게임 주소. 앱은 주소를 숨기고 누르면 그 게임으로
    private const string HuntUrlHead = "https://woopang.com/hunt/";

    /// <summary>WOOPANG 과의 서버 대화 중 WOOPANG 이 보낸 것 — 못 받으면 null (지난번 것을 그대로 쓴다)</summary>
    private IEnumerator FetchWoopangNotes(Action<List<DMMessage>> done)
    {
        string me = LoginManager.Instance.CurrentUser.id;
        using (UnityWebRequest req = UnityWebRequest.Get(Api($"{ApiConfig.DM_CONVERSATION}?user_id={me}&other_id={WoopangId}&limit=30")))
        {
            LoginManager.ApplyAuth(req);
            req.timeout = 10;
            yield return req.SendWebRequest();
            List<DMMessage> notes = null;
            if (req.result == UnityWebRequest.Result.Success)
            {
                try
                {
                    var r = JsonUtility.FromJson<DMConversationResponse>(req.downloadHandler.text);
                    notes = r?.messages == null ? new List<DMMessage>() : r.messages.FindAll(m => m.sender_id == WoopangId);
                }
                catch (Exception e) { Debug.LogWarning("[MessagePanel] WOOPANG 안내 읽기 실패: " + e.Message); }
            }
            done(notes);
        }
    }

    /// <summary>안내를 WOOPANG 한 줄에 모은다 — 가장 최근 글 · WOOPANG 을 마지막으로 연 뒤 온 안내 수</summary>
    private void FoldWoopangNotes()
    {
        if (woopangConv == null) return;
        string lastText = woopangConv.last_message, lastTime = woopangConv.last_message_time;
        int unread = 0;
        if (woopangNotes.Count > 0)
        {
            var last = woopangNotes[woopangNotes.Count - 1];   // 서버는 오래된 것부터 준다
            lastText = last.content;
            lastTime = last.created_at;
            if (IsChatRoomOpenForUser(WoopangId))
            {
                PlayerPrefs.SetString("AdminBroadcastLastReadTime", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));   // 보고 있는 중에 온 것도 읽은 것
                PlayerPrefs.Save();
            }
            else
            {
                DateTime readAt = ParseTime(PlayerPrefs.GetString("AdminBroadcastLastReadTime", ""));
                foreach (var m in woopangNotes)
                    if (m.is_read && ParseTime(m.created_at) > readAt) unread++;   // 안 읽음으로 온 것은 서버 숫자(woopangServerUnread)로 센다
            }
        }
        var w = conversations.Find(c => c.isAdminBroadcast && c.userId == WoopangId);
        if (w == null)
        {
            w = new ConversationSummary { userId = WoopangId, username = "WOOPANG", avatarUrl = "", isAdminBroadcast = true, isSystemMessage = true };
            conversations.Add(w);
        }
        w.unreadCount += unread;
        if (string.IsNullOrEmpty(w.lastMessageTime) || ParseTime(lastTime) >= ParseTime(w.lastMessageTime))
        {
            w.lastMessage = NotePreview(lastText);
            w.lastMessageTime = lastTime;
        }
    }

    /// <summary>목록 미리보기 — 보물찾기 안내는 '보물찾기 · 제목' 을 굵게, 주소 줄은 뺀다</summary>
    private static string NotePreview(string content)
    {
        string title = SplitHuntHeader(content, out string body);
        if (title == null) return content;
        return "<b>" + R0926LocalizedText.Say("보물찾기", "Treasure hunt", "宝探し", "寻宝", "Búsqueda del tesoro") + " · " + title.Replace("<", "＜") + "</b>\n"
             + StripHuntUrl(body, out _);
    }

    /// <summary>끝 줄이 게임 주소면 떼고 그 번호를 준다 (아니면 글 그대로 · 0)</summary>
    private static string StripHuntUrl(string body, out int huntId)
    {
        huntId = 0;
        if (string.IsNullOrEmpty(body)) return body;
        int nl = body.LastIndexOf('\n');
        string last = (nl < 0 ? body : body.Substring(nl + 1)).Trim();
        if (!last.StartsWith(HuntUrlHead)) return body;
        string num = last.Substring(HuntUrlHead.Length);
        int cut = num.IndexOfAny(new[] { '?', '#', '/' });
        if (cut >= 0) num = num.Substring(0, cut);
        if (!int.TryParse(num, out huntId) || huntId <= 0) { huntId = 0; return body; }
        return nl < 0 ? "" : body.Substring(0, nl);
    }

    /// <summary>WOOPANG 대화방의 안내 한 줄 — 보물찾기 안내는 금색 머리, 누르면 그 게임</summary>
    private static WoopangLine NoteLine(DMMessage m, int seq)
    {
        string text = m.content;
        int huntId = 0;
        string title = SplitHuntHeader(m.content, out string body);
        if (title != null)
            text = HuntBubbleText(title, StripHuntUrl(body, out huntId).Replace("<", "＜"), false);
        return new WoopangLine { at = ParseTime(m.created_at), seq = seq, time = m.created_at, text = text, huntId = huntId };
    }

    // 새로 깐 앱은 읽음 시각이 비어 있어 지난 공지 전부(서버가 주는 최대 50개)가 안 읽음으로 잡혔다 (2026-10-17).
    // 처음 켤 때 일주일 전을 읽은 시각으로 둔다 — 그 뒤에 온 공지만 새 공지로 센다
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void SeedAdminBroadcastReadTime()
    {
        if (!string.IsNullOrEmpty(PlayerPrefs.GetString("AdminBroadcastLastReadTime", ""))) return;
        PlayerPrefs.SetString("AdminBroadcastLastReadTime", DateTime.Now.AddDays(-7).ToString("yyyy-MM-dd HH:mm:ss"));
        PlayerPrefs.Save();
    }

    /// <summary>
    /// 서버 관리자 공지를 'WOOPANG' 대화방 하나로 병합 (userId="3" 통일)
    /// </summary>
    private void MergeAdminBroadcastsIntoConversations()
    {
        // 기존 WOOPANG 관련 항목 모두 제거 (중복 방지, userId 통일)
        // 이 기기 알림은 남긴다 — 알림 제목이 'WOOPANG' 이어도 서버 공지 요약 줄로 착각해 지우지 않게
        conversations.RemoveAll(c => !IsDeviceNotice(c) && (
            c.isAdminBroadcast ||
            c.userId == "woopang" ||
            c.userId == "3" ||
            (c.username != null && c.username == "WOOPANG")));

        string latestContent = "";
        string latestTime = "";
        DateTime lastDateTime = DateTime.MinValue;
        int totalUnread = 0;

        // 서버 공지사항에서 최신 메시지 정보 추출
        int hiddenMaxId = PlayerPrefs.GetInt("HiddenAdminBroadcastMaxId", 0);


        if (adminBroadcasts != null)
        {
            foreach (var broadcast in adminBroadcasts)
            {
                if (broadcast.id <= hiddenMaxId) continue;

                DateTime dt;
                if (DateTime.TryParse(broadcast.created_at, out dt))
                {
                    totalUnread++;
                    if (dt > lastDateTime)
                    {
                        lastDateTime = dt;
                        // 제목+내용 합쳐서 표시 (미리보기에서 태그 자동 제거됨)
                        latestContent = !string.IsNullOrEmpty(broadcast.title)
                            ? $"<b>{broadcast.title}</b>\n{broadcast.content}"
                            : broadcast.content;
                        latestTime = broadcast.created_at;
                    }
                }
            }
        }

        // 표시할 메시지가 있다면 'WOOPANG' 대화방 생성 (userId="3" 통일)
        if (lastDateTime != DateTime.MinValue)
        {
            // chatRoomPanel에서 관리자 채팅방이 열려있으면 → 모든 메시지 읽음 처리
            bool isAdminChatRoomOpen = IsChatRoomOpenForUser("3");
            if (isAdminChatRoomOpen)
            {
                // 현재 시간을 읽음 시간으로 갱신 (새 메시지도 즉시 읽음 처리)
                string nowStr = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                PlayerPrefs.SetString("AdminBroadcastLastReadTime", nowStr);
                PlayerPrefs.Save();
            }

            // 마지막으로 읽은 시간 기반으로 unread 계산
            string lastReadTime = PlayerPrefs.GetString("AdminBroadcastLastReadTime", "");
            int unreadCount = 0;


            if (!string.IsNullOrEmpty(lastReadTime) && adminBroadcasts != null)
            {
                DateTime readDt;
                bool readParsed = DateTime.TryParse(lastReadTime, out readDt);

                foreach (var broadcast in adminBroadcasts)
                {
                    if (broadcast.id <= hiddenMaxId) continue;
                    DateTime dt;
                    if (DateTime.TryParse(broadcast.created_at, out dt))
                    {
                        bool isUnread = dt > readDt;
                        if (isUnread) unreadCount++;
                    }
                }
            }
            else if (string.IsNullOrEmpty(lastReadTime))
            {
                // 한번도 읽지 않은 경우 전체 unread
                unreadCount = totalUnread;
            }


            var summary = new ConversationSummary
            {
                userId = "3",
                username = "WOOPANG",
                avatarUrl = "",
                lastMessage = latestContent,
                lastMessageTime = latestTime,
                unreadCount = unreadCount,
                isAdminBroadcast = true,
                isSystemMessage = true
            };
            conversations.Add(summary);
        }
    }

    /// <summary>
    /// 레이아웃 강제 업데이트 - 동적으로 추가된 아이템이 즉시 표시되도록
    /// </summary>
    // ============================================================
    // 스켈레톤 로딩 UI
    // ============================================================

    /// <summary>
    /// 대화 목록 스켈레톤 아이템 생성 (쉬머 효과 포함)
    /// </summary>
    private static readonly float[] SkeletonNameW = { 0.34f, 0.46f, 0.28f, 0.40f, 0.52f, 0.31f, 0.44f, 0.37f, 0.49f };
    private static readonly float[] SkeletonMsgW = { 0.72f, 0.58f, 0.80f, 0.64f, 0.69f, 0.76f, 0.55f, 0.82f, 0.61f };

    private GameObject CreateSkeletonItem(Transform parent, int index = 0)
    {
        float itemHeight = conversationItemHeight > 0 ? conversationItemHeight : 140f;

        // 루트 컨테이너
        GameObject item = new GameObject("SkeletonItem");
        item.transform.SetParent(parent, false);

        RectTransform itemRect = item.AddComponent<RectTransform>();
        itemRect.sizeDelta = new Vector2(0, itemHeight);

        LayoutElement le = item.AddComponent<LayoutElement>();
        le.preferredHeight = itemHeight;
        le.minHeight = itemHeight;

        Image itemBg = item.AddComponent<Image>();
        itemBg.color = skeletonBgColor;
        itemBg.raycastTarget = false;

        // 아바타 플레이스홀더 (원형)
        float avatarSize = itemHeight * 0.62f;
        float padding = 20f;
        CreateSkeletonBlock(item.transform, "Avatar",
            new Vector2(padding + avatarSize * 0.5f, 0f),
            new Vector2(avatarSize, avatarSize),
            skeletonContentColor, true);

        // 이름/메시지 바는 앵커로 늘린다 (기기 폭과 상관없이). 줄마다 길이를 달리해 실제 목록처럼
        float textStartX = padding + avatarSize + padding;
        int k = Mathf.Abs(index) % SkeletonNameW.Length;
        CreateSkeletonBar(item.transform, "NameLine",
            textStartX, SkeletonNameW[k], itemHeight * 0.16f, 22f,
            skeletonContentColor);

        CreateSkeletonBar(item.transform, "MsgLine",
            textStartX, SkeletonMsgW[k], -itemHeight * 0.15f, 18f,
            new Color(skeletonContentColor.r, skeletonContentColor.g,
                      skeletonContentColor.b, skeletonContentColor.a * 0.6f));

        // 오른쪽 시간 자리
        GameObject time = CreateSkeletonBar(item.transform, "TimeLine", 0f, 1f, itemHeight * 0.16f, 16f,
            new Color(skeletonContentColor.r, skeletonContentColor.g, skeletonContentColor.b, skeletonContentColor.a * 0.5f));
        var trt = (RectTransform)time.transform;
        trt.anchorMin = trt.anchorMax = new Vector2(1f, 0.5f);
        trt.pivot = new Vector2(1f, 0.5f);
        trt.sizeDelta = new Vector2(90f, 16f);
        trt.anchoredPosition = new Vector2(-padding, itemHeight * 0.16f);

        // 쉬머 효과 (줄마다 위상이 어긋나 물결처럼 내려간다 — ShimmerEffect)
        item.AddComponent<ShimmerEffect>();

        return item;
    }

    /// <summary>
    /// 가로로 늘어나는 스켈레톤 바.
    /// leftInset 부터 시작해 행 너비의 widthRatio 만큼 차지한다(고정 px 아님).
    /// </summary>
    private GameObject CreateSkeletonBar(Transform parent, string name,
        float leftInset, float widthRatio, float y, float height, Color color)
    {
        GameObject bar = new GameObject(name);
        bar.transform.SetParent(parent, false);

        RectTransform rect = bar.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(Mathf.Clamp01(widthRatio), 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.offsetMin = new Vector2(leftInset, y - height * 0.5f);
        rect.offsetMax = new Vector2(0f, y + height * 0.5f);

        Image img = bar.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        img.sprite = SkeletonSprites.Rounded;
        img.type = Image.Type.Sliced;

        return bar;
    }

    /// <summary>
    /// 스켈레톤 블록 (사각형 또는 원형) 생성
    /// </summary>
    private GameObject CreateSkeletonBlock(Transform parent, string name, Vector2 position, Vector2 size, Color color, bool circle)
    {
        GameObject block = new GameObject(name);
        block.transform.SetParent(parent, false);

        RectTransform rect = block.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 0.5f);
        rect.anchorMax = new Vector2(0, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;

        Image img = block.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;

        // 예전엔 sprite 를 지정하지 않은 채 Type.Sliced 만 걸어서
        // 원형이라는 주석과 달리 실제로는 각진 사각형이 나왔다.
        if (circle)
        {
            img.sprite = SkeletonSprites.Circle;
            img.type = Image.Type.Simple;
        }
        else
        {
            img.sprite = SkeletonSprites.Rounded;
            img.type = Image.Type.Sliced;
        }

        return block;
    }

    /// <summary>
    /// 채팅방용 로딩 UI 생성
    /// chatLoadingPrefab이 연결되어 있으면 프리팹 사용, 없으면 코드로 스피너 생성
    /// </summary>
    private GameObject CreateChatLoadingSpinner(Transform parent)
    {
        // 프리팹이 연결되어 있으면 프리팹 인스턴스 사용
        if (chatLoadingPrefab != null)
        {
            GameObject instance = Instantiate(chatLoadingPrefab, parent, false);
            instance.name = "ChatLoadingSkeleton";
            return instance;
        }

        // fallback: 코드로 스피너 생성
        // 컨테이너 (화면 중앙 정렬)
        GameObject container = new GameObject("ChatLoadingSpinner");
        container.transform.SetParent(parent, false);

        RectTransform containerRect = container.AddComponent<RectTransform>();
        containerRect.anchorMin = new Vector2(0, 0);
        containerRect.anchorMax = new Vector2(1, 1);
        containerRect.offsetMin = Vector2.zero;
        containerRect.offsetMax = Vector2.zero;

        // 레이아웃에 영향 안 받도록 LayoutElement 무시
        LayoutElement containerLe = container.AddComponent<LayoutElement>();
        containerLe.ignoreLayout = true;

        // 스피너 이미지 (원형 arc)
        GameObject spinner = new GameObject("Spinner");
        spinner.transform.SetParent(container.transform, false);

        RectTransform spinnerRect = spinner.AddComponent<RectTransform>();
        float spinnerSize = chatSpinnerSize > 0 ? chatSpinnerSize : 40f;
        spinnerRect.sizeDelta = new Vector2(spinnerSize, spinnerSize);
        spinnerRect.anchorMin = new Vector2(0.5f, 0.5f);
        spinnerRect.anchorMax = new Vector2(0.5f, 0.5f);
        spinnerRect.pivot = new Vector2(0.5f, 0.5f);
        spinnerRect.anchoredPosition = Vector2.zero;

        Image spinnerImg = spinner.AddComponent<Image>();
        spinnerImg.color = chatSpinnerColor;
        spinnerImg.raycastTarget = false;
        spinnerImg.type = Image.Type.Filled;
        spinnerImg.fillMethod = Image.FillMethod.Radial360;
        spinnerImg.fillOrigin = 2; // Top
        spinnerImg.fillAmount = 0.75f;
        spinnerImg.fillClockwise = true;

        // 회전 컴포넌트 추가
        SpinnerRotator rotator = spinner.AddComponent<SpinnerRotator>();
        rotator.speed = chatSpinnerSpeed > 0 ? chatSpinnerSpeed : 200f;

        return container;
    }

    /// <summary>
    /// 스켈레톤 아이템 제거
    /// </summary>
    private void RemoveSkeletonItems(List<GameObject> skeletonItems)
    {
        foreach (var item in skeletonItems)
        {
            if (item != null)
                Destroy(item);
        }
        skeletonItems.Clear();
    }

    // ── 스켈레톤은 늦을 때만 (10-21 대표님: 빠르면 필요 없다) ──
    // 예전엔 대화창은 매번 1초, 목록은 0.4초를 채워 보여 줘서 이미 받아 온 대화도 그만큼 늦게 떴다.
    // 이제 0.35초 안에 오면 아무것도 띄우지 않고 바로 그리고, 그보다 늦을 때만 스켈레톤을 서서히 띄운다
    private const float SkeletonDelay = 0.35f, SkeletonFade = 0.2f;
    private Coroutine listSkeletonWait, chatSkeletonWait;
    private readonly List<GameObject> listSkeleton = new List<GameObject>();
    private GameObject chatSkeleton;

    private IEnumerator SkeletonIfSlow(bool chat)
    {
        yield return new WaitForSecondsRealtime(SkeletonDelay);
        Transform parent = chat ? chatMessageContent : conversationListContent;
        if (parent == null) yield break;

        var shown = new List<GameObject>();
        if (chat)
        {
            chatSkeleton = CreateChatLoadingSpinner(parent);
            shown.Add(chatSkeleton);
        }
        else
        {
            int n = Mathf.Clamp(skeletonItemCount, 6, 9);   // 한 화면에 보이는 만큼
            for (int i = 0; i < n; i++)
                listSkeleton.Add(CreateSkeletonItem(parent, i));
            shown.AddRange(listSkeleton);
            ForceLayoutUpdate();
        }

        var groups = new List<CanvasGroup>();
        foreach (var go in shown)
        {
            if (go == null) continue;
            if (!go.TryGetComponent(out CanvasGroup cg)) cg = go.AddComponent<CanvasGroup>();
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            groups.Add(cg);
        }
        for (float t = 0f; t < SkeletonFade; t += Time.unscaledDeltaTime)
        {
            foreach (var cg in groups) if (cg != null) cg.alpha = t / SkeletonFade;
            yield return null;
        }
        foreach (var cg in groups) if (cg != null) cg.alpha = 1f;
        if (chat) chatSkeletonWait = null; else listSkeletonWait = null;
    }

    private void EndListSkeleton()
    {
        if (listSkeletonWait != null) { StopCoroutine(listSkeletonWait); listSkeletonWait = null; }
        RemoveSkeletonItems(listSkeleton);
    }

    private void EndChatSkeleton()
    {
        if (chatSkeletonWait != null) { StopCoroutine(chatSkeletonWait); chatSkeletonWait = null; }
        if (chatSkeleton != null) { Destroy(chatSkeleton); chatSkeleton = null; }
    }

    private void ForceLayoutUpdate()
    {
        if (conversationListContent == null) return;

        // VerticalLayoutGroup 체크
        VerticalLayoutGroup vlg = conversationListContent.GetComponent<VerticalLayoutGroup>();
        if (vlg == null)
        {
            vlg = conversationListContent.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            vlg.spacing = conversationListSpacing; // Inspector에서 조절 가능
        }

        // ContentSizeFitter 체크
        ContentSizeFitter csf = conversationListContent.GetComponent<ContentSizeFitter>();
        if (csf == null)
        {
            csf = conversationListContent.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // 강제 레이아웃 리빌드
        Canvas.ForceUpdateCanvases();
        RectTransform contentRectTransform = conversationListContent as RectTransform;
        if (contentRectTransform != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(contentRectTransform);
        }
    }

    [Serializable]
    public class LocalAdminMessage
    {
        public string content;
        public string created_at;
    }

    [Serializable]
    public class LocalAdminMessageList
    {
        public List<LocalAdminMessage> messages = new List<LocalAdminMessage>();
    }

    private void SaveLocalAdminMessage(string content, string time)
    {
        try
        {
            string json = PlayerPrefs.GetString("LocalAdminMessages", "{\"messages\":[]}");
            var list = JsonUtility.FromJson<LocalAdminMessageList>(json) ?? new LocalAdminMessageList();
            
            // Check if message already exists to avoid duplicates (optional but good)
            bool exists = false;
            foreach(var msg in list.messages) {
                if (msg.content == content && msg.created_at == time) { exists = true; break; }
            }

            if (!exists) {
                list.messages.Add(new LocalAdminMessage { content = content, created_at = time });
            }

            // Limit history to 50
            if (list.messages.Count > 50) list.messages.RemoveAt(0);

            string newJson = JsonUtility.ToJson(list);
            PlayerPrefs.SetString("LocalAdminMessages", newJson);
            PlayerPrefs.Save();
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MessagePanel] Failed to save admin message: {ex.Message}");
        }
    }

    private List<DMMessage> LoadLocalAdminMessages()
    {
        var result = new List<DMMessage>();
        try
        {
            string json = PlayerPrefs.GetString("LocalAdminMessages", "{\"messages\":[]}");
            var list = JsonUtility.FromJson<LocalAdminMessageList>(json);

            if (list != null && list.messages != null)
            {
                string userId = LoginManager.Instance?.CurrentUser?.id ?? "0";
                foreach (var msg in list.messages)
                {
                    result.Add(new DMMessage
                    {
                        id = 0,
                        sender_id = "3",
                        recipient_id = userId,
                        content = msg.content,
                        created_at = msg.created_at,
                        is_read = true,
                        sender_username = "WOOPANG",
                        sender_avatar_url = "",
                        is_mine = false
                    });
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[MessagePanel] Failed to load admin messages: {ex.Message}");
        }
        return result;
    }

    private IEnumerator LoadAdminBroadcasts()
    {
        string spot = RoughSpot();
        string url = Api($"{ApiConfig.MAIN_SERVER}/api/broadcast/list?limit=5" + (spot != null ? "&" + spot : ""));

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<AdminBroadcastListResponse>(request.downloadHandler.text);
                adminBroadcasts = response.broadcasts ?? new List<AdminBroadcast>();
            }
            else
            {
                adminBroadcasts = new List<AdminBroadcast>();
            }
        }
    }

    private List<ConversationSummary> GroupMessagesByUser(List<DMMessage> messages)
    {
        var result = new List<ConversationSummary>();
        var userMap = new Dictionary<string, ConversationSummary>();
        string myUserId = LoginManager.Instance?.CurrentUser?.id ?? "";

        foreach (var msg in messages)
        {
            string otherUserId = msg.sender_id == myUserId ? msg.recipient_id : msg.sender_id;
            string otherUsername = msg.sender_id == myUserId ? msg.recipient_username : msg.sender_username;
            string otherAvatar = msg.sender_id == myUserId ? msg.recipient_avatar_url : msg.sender_avatar_url;

            if (!userMap.ContainsKey(otherUserId))
            {
                userMap[otherUserId] = new ConversationSummary
                {
                    userId = otherUserId,
                    username = otherUsername,
                    avatarUrl = otherAvatar,
                    lastMessage = msg.content,
                    lastMessageTime = msg.created_at,
                    unreadCount = 0
                };
            }

            // 안 읽은 메시지 카운트
            if (!msg.is_read && msg.sender_id != myUserId)
            {
                userMap[otherUserId].unreadCount++;
            }
        }

        result.AddRange(userMap.Values);
        return result;
    }

    /// <summary>
    /// 관리자 공지 아이템 설정 (ConversationSummary 기반, 통합 정렬용)
    /// </summary>
    private void SetupAdminBroadcastItem(GameObject item, ConversationSummary conv)
    {
        Transform content = item.transform.Find("Content");
        Transform searchRoot = content != null ? content : item.transform;

        Text titleText = searchRoot.Find("TitleText")?.GetComponent<Text>();
        if (titleText != null)
            titleText.text = "WOOPANG";

        // 사진 — 앱 아이콘 (12-07 대표님 「우팡앱의 경우 사진이 아예 발생않는데 이거 우팡앱 파비콘 사용하면 돼」 — 금색으로 칠한 로고가 올리브색 원으로 보였다) · 옅은 흰 테
        Transform avatar = searchRoot.Find("Avatar");
        if (avatar != null && woopangAvatarSprite != null) ProfileManager.ShowFixedAvatar(avatar, woopangAvatarSprite);
        PaintAvatarRing(item, null);

        Text previewText = searchRoot.Find("PreviewText")?.GetComponent<Text>();
        if (previewText != null)
        {
            string preview = R0926Emoji.ToDisplay(conv.lastMessage ?? "");
            // Rich text 태그 제거 + 줄바꿈을 공백으로 (미리보기용)
            preview = System.Text.RegularExpressions.Regex.Replace(preview, "<.*?>", "");
            preview = preview.Replace("\n", " ").Trim();
            if (preview.Length > 30)
                preview = preview.Substring(0, 30) + "...";
            previewText.text = preview;
        }

        Text timeText = searchRoot.Find("TimeText")?.GetComponent<Text>();
        if (timeText != null)
            timeText.text = GetRelativeTime(conv.lastMessageTime);

        // 안읽음 배지 표시
        GameObject unreadBadge = searchRoot.Find("UnreadBadge")?.gameObject;
        if (unreadBadge != null)
        {
            bool hasUnread = conv.unreadCount > 0;
            unreadBadge.SetActive(hasUnread);

            if (hasUnread)
            {
                Text countText = unreadBadge.GetComponentInChildren<Text>();
                if (countText != null)
                    countText.text = conv.unreadCount.ToString();
            }

        }
        else
        {
        }

        Transform clickTarget = content != null ? content : item.transform;
        Button btn = clickTarget.GetComponent<Button>();
        if (btn == null)
            btn = clickTarget.gameObject.AddComponent<Button>();

        // 터치 피드백 (소리+진동) 자동 추가
        if (clickTarget.GetComponent<UITouchForwarder>() == null)
            clickTarget.gameObject.AddComponent<UITouchForwarder>();

        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(() =>
        {
            OpenChatRoom("3", "WOOPANG", null, true);
        });
    }

    private void CreateConversationItem(ConversationSummary conv)
    {
        if (conversationListContent == null) return;

        // WOOPANG 한 줄 (서버 공지 + 이 기기 알림 — ListRows)
        if (IsWoopang(conv))
        {
            GameObject prefab = adminNoticePrefab != null ? adminNoticePrefab : conversationItemPrefab;
            if (prefab == null) return;
            GameObject item = Instantiate(prefab, conversationListContent);
            SetLayerRecursively(item, 5);
            if (adminNoticePrefab != null) SetupAdminBroadcastItem(item, conv);
            else SetupConversationItem(item, conv);
            SetupSwipeDeleteForAdminBroadcast(item);
            return;
        }

        // 일반 DM은 ConversationItem 프리팹 사용
        if (conversationItemPrefab == null) return;

        if (conv.isShop)   // 가게 대화방 (12-08) — 밀어서 지우기 없음
        {
            GameObject shopItem = Instantiate(conversationItemPrefab, conversationListContent);
            SetLayerRecursively(shopItem, 5);
            SetupShopItem(shopItem, conv);
            return;
        }

        GameObject dmItem = Instantiate(conversationItemPrefab, conversationListContent);
        SetLayerRecursively(dmItem, 5);
        SetupConversationItem(dmItem, conv);
        SetupSwipeDelete(dmItem, conv.userId);
    }

    private void SetupConversationItem(GameObject item, ConversationSummary conv)
    {
        // 아이템이 활성화 상태인지 확인
        if (!item.activeSelf)
        {
            item.SetActive(true);
        }

        // 아이템 높이 설정 - 프리팹에 LayoutElement가 있으면 그 값 존중
        LayoutElement itemLE = item.GetComponent<LayoutElement>();
        if (itemLE == null)
        {
            itemLE = item.AddComponent<LayoutElement>();
            itemLE.minHeight = conversationItemHeight;
            itemLE.preferredHeight = conversationItemHeight;
        }

        // 프리팹의 Image color를 그대로 사용 (하드코딩 제거)

        // 사용자명 (Content 아래에 있음)
        Text usernameText = item.transform.Find("Content/UsernameText")?.GetComponent<Text>();
        if (usernameText != null)
        {
            usernameText.text = conv.username ?? "Unknown";
            R0926ChatTitle.Row(usernameText, conv.isAdminBroadcast || R0926ChatTitle.Official(conv.userId));   // 대화방 제목과 같은 공식 배지 (12-03)
        }

        // 미리보기 - 영역 크기에 맞게 자동 ellipsis 처리 (Content 아래에 있음)
        Text previewText = item.transform.Find("Content/PreviewText")?.GetComponent<Text>();
        if (previewText != null)
        {
            SetTextWithEllipsis(previewText, R0926Emoji.ToDisplay(R0926ChatPhoto.Preview(conv.lastMessage)));
        }

        // 시간 (Content 아래에 있음)
        Text timeText = item.transform.Find("Content/TimeText")?.GetComponent<Text>();
        if (timeText != null)
        {
            timeText.text = GetRelativeTime(conv.lastMessageTime);
        }

        // 안 읽음 표시 (Content 아래에 있음)
        GameObject unreadBadge = item.transform.Find("Content/UnreadBadge")?.gameObject;
        Text unreadText = item.transform.Find("Content/UnreadBadge/UnreadCount")?.GetComponent<Text>();
        if (unreadBadge != null)
        {
            unreadBadge.SetActive(conv.unreadCount > 0);

            if (unreadText != null)
                unreadText.text = conv.unreadCount.ToString();
        }

        // 아바타 (Content 아래에 있음) - 중앙 캐시 시스템 사용
        // 우팡 공식 계정은 앱 아이콘 (12-07 — 사진이 없어 이름 색 원이 떴다) · 테두리는 도크 프로필처럼 그 사람의 위치 공개 범위 색
        bool official = IsWoopang(conv);
        Transform avatarTransform = item.transform.Find("Content/Avatar");
        if (avatarTransform != null)
        {
            if (official && woopangAvatarSprite != null) ProfileManager.ShowFixedAvatar(avatarTransform, woopangAvatarSprite);
            else ProfileManager.LoadAvatarWithMaskAsync(conv.userId, conv.avatarUrl, avatarTransform, conv.username);
        }
        PaintAvatarRing(item, official ? null : conv.visibilityMode);

        // 클릭 이벤트 (Content 영역에)
        Transform contentArea = item.transform.Find("Content");
        if (contentArea != null)
        {
            Button btn = contentArea.GetComponent<Button>();
            if (btn == null)
                btn = contentArea.gameObject.AddComponent<Button>();

            // 터치 피드백 (소리+진동) 자동 추가
            if (contentArea.GetComponent<UITouchForwarder>() == null)
                contentArea.gameObject.AddComponent<UITouchForwarder>();

            btn.onClick.RemoveAllListeners();
            // WOOPANG 이면 isAdmin=true (타이틀 색상 및 입력창 처리)
            btn.onClick.AddListener(() => OpenChatRoom(conv.userId, conv.username, conv.avatarUrl, IsWoopang(conv)));
        }
    }

    /// <summary>
    /// 대화 줄 사진 테두리 (Content/Ring0926 — 도크 프로필과 같은 얇은 선 + 옅은 빛, 12-07 대표님 「우측하단 동그라미 프로필 발생하는 것처럼」).
    /// 선이 사진 가장자리를 덮어 원을 자른 자리의 계단을 가린다. 색 = 상대방 위치 공개 범위(분홍 전체공개 · 금색 팔로잉 · 회색 비공개, 분홍이면 숨 — R0926AvatarPulse).
    /// 모르면(검색 결과 · 우팡 공식 · 알림으로 막 생긴 줄) 옅은 흰 테
    /// </summary>
    private void PaintAvatarRing(GameObject item, string visibilityMode)
    {
        var ring = item != null ? item.transform.Find("Content/Ring0926")?.GetComponent<R0926PulseRing>() : null;
        if (ring == null) return;
        ring.color = string.IsNullOrEmpty(visibilityMode) ? avatarRingUnknown : ProfileManager.OutlineColor(visibilityMode);
    }

    #endregion

    #region Swipe Delete

    private void SetupSwipeDelete(GameObject item, string userId)
    {
        SwipeToDeleteHandler handler = item.GetComponent<SwipeToDeleteHandler>();
        if (handler == null)
            handler = item.AddComponent<SwipeToDeleteHandler>();

        handler.Initialize(userId, swipeThreshold, () =>
        {
            DeleteConversation(userId);
        });
    }

    /// <summary>
    /// 관리자 공지 스와이프 삭제 설정 (로컬 숨김)
    /// </summary>
    private void SetupSwipeDeleteForAdminBroadcast(GameObject item)
    {
        SwipeToDeleteHandler handler = item.GetComponent<SwipeToDeleteHandler>();
        if (handler == null)
            handler = item.AddComponent<SwipeToDeleteHandler>();

        handler.Initialize("woopang_admin", swipeThreshold, () =>
        {
            DeleteAdminBroadcast(item);
        });
    }

    /// <summary>
    /// 관리자 공지 삭제 (로컬: conversations에서 제거 + 로컬 메시지 삭제 + 숨김 처리)
    /// </summary>
    private void DeleteAdminBroadcast(GameObject item)
    {
        // WOOPANG 한 줄 = 서버 공지 + 이 기기 알림 — 둘 다 지운다
        conversations.RemoveAll(IsWoopang);
        SaveSystemNotifications();

        // 로컬 저장된 관리자 메시지 삭제
        PlayerPrefs.DeleteKey("LocalAdminMessages");
        PlayerPrefs.Save();

        // 서버 공지 숨김 처리 (앱 재시작 시에도 숨김 유지)
        if (adminBroadcasts != null && adminBroadcasts.Count > 0)
        {
            // 최신 공지 ID를 기록 → 이 ID 이하의 공지는 숨김
            int latestId = 0;
            foreach (var b in adminBroadcasts)
            {
                if (b.id > latestId) latestId = b.id;
            }
            PlayerPrefs.SetInt("HiddenAdminBroadcastMaxId", latestId);
            PlayerPrefs.Save();
            adminBroadcasts.Clear();
        }

        // 관리자 메시지 읽음 시간도 현재로 갱신 (삭제 = 읽음)
        PlayerPrefs.SetString("AdminBroadcastLastReadTime", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        PlayerPrefs.Save();

        // UI에서 제거
        if (item != null)
            Destroy(item);

        UpdateUnreadUI();

        if (UIFeedbackManager.Instance != null)
            UIFeedbackManager.Instance.TriggerMediumHaptic();
    }

    /// <summary>
    /// 시스템 알림 로컬 삭제 (PlayerPrefs에서 제거)
    /// </summary>
    private void DeleteSystemNotification(string notificationId, GameObject item)
    {
        // conversations 리스트에서 해당 시스템 메시지 제거
        int removed = conversations.RemoveAll(c =>
            c.isSystemMessage && c.notificationId == notificationId);

        if (removed > 0)
        {
            // PlayerPrefs 업데이트
            SaveSystemNotifications();
        }

        // UI에서 제거
        if (item != null)
            Destroy(item);

        // 안읽음 카운트 업데이트
        UpdateUnreadUI();

        // 햅틱 피드백
        if (UIFeedbackManager.Instance != null)
            UIFeedbackManager.Instance.TriggerMediumHaptic();
    }

    private IEnumerator DeleteConversationCoroutine(string otherUserId)
    {
        if (!CheckLogin()) yield break;

        string userId = LoginManager.Instance.CurrentUser.id;
        string url = Api($"{ApiConfig.MAIN_SERVER}/api/dm/conversation?user_id={userId}&other_id={otherUserId}");

        using (UnityWebRequest request = UnityWebRequest.Delete(url))
        {
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();


            if (request.result == UnityWebRequest.Result.Success)
            {
                // conversations 리스트에서 제거 + unread 차감
                var conv = conversations.Find(c => c.userId == otherUserId);
                if (conv != null)
                {
                    if (conv.unreadCount > 0)
                    {
                        totalUnreadCount = Mathf.Max(0, totalUnreadCount - conv.unreadCount);
                    }
                    conversations.Remove(conv);
                }

                // UI에서 제거
                foreach (Transform child in conversationListContent)
                {
                    var handler = child.GetComponent<SwipeToDeleteHandler>();
                    if (handler != null && handler.userId == otherUserId)
                    {
                        Destroy(child.gameObject);
                        break;
                    }
                }

                // 안읽음 UI 업데이트
                UpdateUnreadUI();

                // 햅틱 피드백
                if (UIFeedbackManager.Instance != null)
                    UIFeedbackManager.Instance.TriggerMediumHaptic();
            }
        }
    }

    #endregion

    #region Chat Room

    /// <summary>
    /// 날짜 구분선 생성 (24시간 이상 차이날 때 표시)
    /// 형식: "11월 3일 오후 7:41"
    /// </summary>
    private void CreateDateSeparator(DateTime messageTime)
    {
        if (chatMessageContent == null || !useDateSeparator) return;

        string dateStr = FormatDateSeparator(messageTime);

        // 프리팹이 있으면 프리팹 사용 (프리팹에서 스타일 수정 가능)
        if (dateSeparatorPrefab != null)
        {
            GameObject separator = Instantiate(dateSeparatorPrefab, chatMessageContent);
            SetLayerRecursively(separator, 5);
            separator.name = "DateSeparator";

            // 프리팹 내 Text 컴포넌트 찾아서 텍스트만 설정
            Text dateText = separator.GetComponentInChildren<Text>();
            if (dateText != null)
                dateText.text = dateStr;

            return;
        }

        // Fallback: 프리팹 없을 때 동적 생성
        GameObject dynamicSeparator = new GameObject("DateSeparator");
        dynamicSeparator.transform.SetParent(chatMessageContent, false);
        SetLayerRecursively(dynamicSeparator, 5);

        RectTransform separatorRect = dynamicSeparator.AddComponent<RectTransform>();
        separatorRect.anchorMin = new Vector2(0, 1);
        separatorRect.anchorMax = new Vector2(1, 1);
        separatorRect.pivot = new Vector2(0.5f, 1);

        LayoutElement separatorLE = dynamicSeparator.AddComponent<LayoutElement>();
        separatorLE.flexibleWidth = 1;
        separatorLE.preferredHeight = DEFAULT_DATE_SEPARATOR_FONT_SIZE + (DEFAULT_DATE_SEPARATOR_MARGIN * 2);

        GameObject textObj = new GameObject("DateText");
        textObj.transform.SetParent(dynamicSeparator.transform, false);

        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        Text fallbackText = textObj.AddComponent<Text>();
        fallbackText.text = dateStr;
        fallbackText.fontSize = DEFAULT_DATE_SEPARATOR_FONT_SIZE;
        fallbackText.color = DEFAULT_DATE_SEPARATOR_COLOR;
        fallbackText.alignment = TextAnchor.MiddleCenter;
        if (chatFont != null)
            fallbackText.font = chatFont;
    }

    /// <summary>
    /// 날짜 구분선 형식 지정 - 디바이스 언어에 따라 다국어 지원
    /// 한국어: "11월 3일 오후 7:41"
    /// 영어: "Nov 3, 7:41 PM"
    /// 일본어: "11月3日 午後7:41"
    /// 중국어: "11月3日 下午7:41"
    /// 스페인어: "3 nov. 19:41"
    /// </summary>
    private string FormatDateSeparator(DateTime dateTime) => AppTimeText.MonthDayClock(dateTime);

    /// <summary>
    /// 24시간 이상 차이나는지 확인하고 필요시 날짜 구분선 생성
    /// </summary>
    private void CheckAndCreateDateSeparator(string timeStr)
    {
        if (!useDateSeparator) return;

        DateTime messageTime;
        if (!DateTime.TryParse(timeStr, out messageTime))
            messageTime = DateTime.Now;

        // 24시간 이상 차이나면 날짜 구분선 생성
        if (lastMessageTime == DateTime.MinValue ||
            (messageTime - lastMessageTime).TotalHours >= 24)
        {
            CreateDateSeparator(messageTime);
        }

        lastMessageTime = messageTime;
    }

    /// <summary>
    /// 채팅방 열 때 마지막 메시지 시간 초기화
    /// </summary>
    private void ResetDateSeparatorTracking()
    {
        lastMessageTime = DateTime.MinValue;
    }

    /// <summary>
    /// 관리자 메시지를 채팅방 상단에 즉시 삽입 (푸시 수신 시 실시간 표시용)
    /// </summary>
    /// <summary>
    /// 관리자 메시지를 채팅방 하단에 추가 (최신 메시지가 하단)
    /// </summary>
    private void AppendAdminMessageAtBottom(string senderName, string content, string time, string followFrom = null)
    {
        if (chatMessageContent == null) return;
        ShowChatEmptyState(false);

        // 날짜 구분선 체크
        if (useDateSeparator)
            CheckAndCreateDateSeparator(time);

        // 버블 생성 (기본적으로 마지막 자식으로 추가됨)
        WireFollowTap(CreateSystemMessageBubble(senderName, content, time), followFrom);

        // 레이아웃 강제 갱신
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(chatMessageContent as RectTransform);

        // 스크롤을 맨 아래로 (최신 메시지 보이도록)
        ScrollToBottom();

        // 메시지 수신 효과음 재생
        PlayChatReceiveSfx();

    }

    /// <summary>
    /// 채팅방에서 메시지 수신 시 효과음 재생
    /// </summary>
    private void PlayChatReceiveSfx()
    {
        if (chatReceiveSfx == null) return;

        // AudioSource가 없으면 임시 생성
        AudioSource audioSource = GetComponent<AudioSource>();
        if (audioSource == null)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.PlayOneShot(chatReceiveSfx, chatReceiveSfxVolume);
    }

    /// <summary>
    /// 시스템 메시지 버블 생성 (채팅방 내에서 AdminMessageBubble 프리팹 사용)
    /// </summary>
    /// <summary>새 팔로워 알림 말풍선 — 누르면 내 팔로워 탭 (그 사람을 맨 위에). 예전 목록의 알림 줄을 누르던 것과 같은 길</summary>
    private static void WireFollowTap(GameObject bubble, string followFrom)
    {
        if (string.IsNullOrEmpty(followFrom)) return;
        WireBubbleTap(bubble, () => R0926HuntPush.OpenFollowers(followFrom, true));
    }

    /// <summary>관리자 알림 사진 — 대화방 사진과 같은 말풍선 (크기는 이름의 가로x세로 · 화면 가까이 오면 받는다 · 누르면 크게)</summary>
    private void AttachWoopangPhoto(GameObject bubble, R0926ChatPhoto.Ref photo)
    {
        var box = bubble != null ? bubble.transform.Find("BubbleContainer") as RectTransform : null;
        var text = box != null ? box.Find("ContentText")?.GetComponent<Text>() : null;
        if (text == null || box.GetComponent<Image>() == null || box.GetComponent<VerticalLayoutGroup>() == null) return;
        var ui = R0926ChatPhotoBubble.Attach(bubble, box, text, photo, photoView);
        WireBubbleTap(bubble, ui.Tap);
        LayoutRebuilder.ForceRebuildLayoutImmediate(bubble.transform as RectTransform);
    }

    /// <summary>보물찾기 시작 안내 말풍선 — 누르면 알림을 누른 것과 같은 길로 그 게임 상세</summary>
    private static void WireHuntTap(GameObject bubble, int huntId)
    {
        if (huntId <= 0) return;
        WireBubbleTap(bubble, () => R0926HuntPush.OpenHunt(huntId));
    }

    private static void WireBubbleTap(GameObject bubble, UnityEngine.Events.UnityAction onTap)
    {
        if (bubble == null) return;
        Transform target = bubble.transform.Find("BubbleContainer");
        if (target == null) target = bubble.transform;
        var img = target.GetComponent<Image>();
        if (img != null) img.raycastTarget = true;
        var btn = target.GetComponent<Button>();
        if (btn == null) btn = target.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.RemoveAllListeners();
        btn.onClick.AddListener(onTap);
    }

    private GameObject CreateSystemMessageBubble(string senderName, string content, string time)
    {
        if (chatMessageContent == null) return null;

        // adminMessageBubblePrefab 사용
        GameObject prefab = adminMessageBubblePrefab ?? otherMessageBubblePrefab;
        if (prefab == null) return null;

        GameObject bubble = Instantiate(prefab, chatMessageContent);
        SetLayerRecursively(bubble, 5);

        // === 1. TimeArea 완전히 제거 (DateSeparator가 날짜/시간 표시하므로 불필요) ===
        Transform timeAreaTr = bubble.transform.Find("TimeArea");
        if (timeAreaTr != null)
        {
            timeAreaTr.gameObject.SetActive(false);
        }

        // === 2. 아바타 설정 (WOOPANG 로고) - 먼저 처리 ===
        Transform avatarTr = bubble.transform.Find("AvatarContainer");
        if (avatarTr == null)
            avatarTr = bubble.transform.Find("Avatar");
        if (avatarTr != null)
        {
            avatarTr.gameObject.SetActive(true);

            // AvatarContainer에 직접 이미지 설정 (간단한 구조)
            Image avatarImage = avatarTr.GetComponent<Image>();
            if (avatarImage == null)
                avatarImage = avatarTr.gameObject.AddComponent<Image>();

            // 프리팹에 스프라이트가 이미 설정되어 있으면 유지
            if (avatarImage.sprite == null)
            {
                // WOOPANG 로고 설정 (Inspector에서 설정 우선)
                Sprite logoSprite = systemAvatarSprite;

                // Inspector에 없으면 Resources에서 로드 시도
                if (logoSprite == null)
                    logoSprite = Resources.Load<Sprite>("Textures/woopang_logo");
                if (logoSprite == null)
                    logoSprite = Resources.Load<Sprite>("UI/woopang_logo");
                if (logoSprite == null)
                    logoSprite = Resources.Load<Sprite>("woopang_logo");

                if (logoSprite != null)
                {
                    avatarImage.sprite = logoSprite;
                    avatarImage.preserveAspect = true;
                    avatarImage.type = Image.Type.Simple;
                    avatarImage.color = Color.white;
                }
            }

            // 시스템 메시지 아바타: 프로필 열기 비활성화 (WOOPANG 시스템이므로)
            AvatarTapHandler avatarHandler = avatarTr.GetComponent<AvatarTapHandler>();
            if (avatarHandler != null)
                Destroy(avatarHandler);
        }

        // === 3. LabelText 비활성화 (ChatTitle로 대체됨) ===
        Transform labelText = bubble.transform.Find("BubbleContainer/LabelText");
        if (labelText != null)
            labelText.gameObject.SetActive(false);

        // === 4. BubbleContainer 레이아웃 설정 ===
        Transform bubbleContainerTr = bubble.transform.Find("BubbleContainer");
        if (bubbleContainerTr != null)
        {
            // 기존 LayoutElement의 고정값 초기화
            LayoutElement bubbleLE = bubbleContainerTr.GetComponent<LayoutElement>();
            if (bubbleLE != null)
            {
                bubbleLE.preferredWidth = -1;
                bubbleLE.minWidth = -1;
                bubbleLE.flexibleWidth = 0;
            }

            // VerticalLayoutGroup 설정 (프리팹에 없으면 추가, 있으면 프리팹 값 유지)
            VerticalLayoutGroup bubbleVLG = bubbleContainerTr.GetComponent<VerticalLayoutGroup>();
            if (bubbleVLG == null)
            {
                bubbleVLG = bubbleContainerTr.gameObject.AddComponent<VerticalLayoutGroup>();
                bubbleVLG.padding = new RectOffset((int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING);
                bubbleVLG.spacing = DEFAULT_BUBBLE_INNER_SPACING;
                bubbleVLG.childAlignment = TextAnchor.UpperLeft;
            }
            // childControl은 레이아웃 동작에 필수이므로 항상 설정
            bubbleVLG.childControlWidth = true;
            bubbleVLG.childControlHeight = true;
            bubbleVLG.childForceExpandWidth = false;
            bubbleVLG.childForceExpandHeight = false;

            // ContentSizeFitter - 가로/세로 모두 컨텐츠에 맞춤 (프리팹에 없으면 추가)
            ContentSizeFitter bubbleCSF = bubbleContainerTr.GetComponent<ContentSizeFitter>();
            if (bubbleCSF == null)
            {
                bubbleCSF = bubbleContainerTr.gameObject.AddComponent<ContentSizeFitter>();
                bubbleCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                bubbleCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }

        // === 5. 메시지 내용 설정 ===
        Text contentText = bubble.transform.Find("BubbleContainer/ContentText")?.GetComponent<Text>();
        if (contentText == null)
            contentText = bubble.GetComponentInChildren<Text>();
        if (contentText != null)
        {
            // 텍스트 설정 (폰트 크기/색상은 프리팹 값 유지)
            contentText.horizontalOverflow = HorizontalWrapMode.Wrap;
            contentText.verticalOverflow = VerticalWrapMode.Overflow;
            content = R0926Emoji.ToDisplay(content);
            contentText.text = content;
            // 공지 속 웹 주소도 그 글자를 누르면 브라우저로
            var links = R0926ChatLinks.Find(content);
            if (links.Count > 0)
            {
                contentText.text = R0926ChatLinks.Style(content, links, false);
                var bubbleImage = bubbleContainerTr != null ? bubbleContainerTr.GetComponent<Image>() : null;
                if (bubbleImage != null) bubbleImage.raycastTarget = true;
                var linkTap = bubble.AddComponent<DoubleTouchLikeHandler>();
                linkTap.SetSingleTap(() => OpenLinkAt(contentText, content, links, linkTap));
            }
            // 폰트만 설정 (프리팹에 없을 경우)
            if (chatFont != null && contentText.font == null)
                contentText.font = chatFont;

            // 강제 캔버스 업데이트
            Canvas.ForceUpdateCanvases();

            // 버블 최대/최소 너비 계산
            float screenWidth = Screen.width > 0 ? Screen.width : defaultScreenWidth;
            float maxWidth = Mathf.Min(maxBubbleWidthPixels, screenWidth * maxBubbleWidthRatio);
            float maxTextWidth = maxWidth - (DEFAULT_BUBBLE_PADDING * 2);
            float DEFAULT_MIN_TEXT_WIDTHCalc = Mathf.Max(DEFAULT_MIN_TEXT_WIDTH, minBubbleWidth - (DEFAULT_BUBBLE_PADDING * 2));

            // 실제 텍스트 너비 (줄바꿈 전)
            float actualTextWidth = contentText.preferredWidth;

            // 텍스트 너비 결정: 최소 ~ 최대 사이로 제한
            float finalTextWidth = Mathf.Clamp(actualTextWidth, DEFAULT_MIN_TEXT_WIDTHCalc, maxTextWidth);

            // LayoutElement - 최대 너비만 제한 (프리팹에 없으면만 추가)
            LayoutElement textLE = contentText.GetComponent<LayoutElement>();
            if (textLE == null)
                textLE = contentText.gameObject.AddComponent<LayoutElement>();
            textLE.preferredWidth = finalTextWidth;

            // ContentSizeFitter (프리팹에 없으면만 추가)
            ContentSizeFitter textCSF = contentText.GetComponent<ContentSizeFitter>();
            if (textCSF == null)
            {
                textCSF = contentText.gameObject.AddComponent<ContentSizeFitter>();
                textCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                textCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            // 레이아웃 강제 리빌드
            RectTransform textRect = contentText.GetComponent<RectTransform>();
            Canvas.ForceUpdateCanvases();
            if (textRect != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(textRect);
        }

        // === 6. 행 레이아웃 적용 ===
        ChatBubbleLayoutHelper.SetupMessageRow(bubble, false); // 시스템 메시지는 왼쪽 정렬

        // === 7. 최종 레이아웃 리빌드 ===
        Canvas.ForceUpdateCanvases();
        RectTransform bubbleRect = bubble.GetComponent<RectTransform>();
        if (bubbleRect != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleRect);
        return bubble;
    }

    private IEnumerator LoadChatMessages(string otherUserId, bool isAdmin)
    {
        int ver = ++chatLoadVersion;
        chatLoading = true;
        renderedMessageIds.Clear();
        pendingSends.Clear();   // 말풍선을 다 지우고 서버 것으로 다시 그린다
        lastChatMessageId = 0;
        ClearContent(chatMessageContent);
        ChatContentAlpha(1f);      // 앞 불러오기가 숨긴 채 끊겼어도 (빈 안내 · 스켈레톤이 보이게)
        ShowChatEmptyState(false); // 기존 빈 상태 제거
        ResetDateSeparatorTracking(); // 날짜 구분선 추적 초기화

        EndChatSkeleton();
        chatSkeletonWait = StartCoroutine(SkeletonIfSlow(true));

        if (isAdmin)
        {
            // 서버 DB에서 관리자 메시지 조회 (admin_broadcasts 테이블)
            string spot = RoughSpot();   // 지역 알림은 반경 안일 때만 (위치를 못 쓰면 전부)
            string adminUrl = Api($"{ApiConfig.MAIN_SERVER}/api/admin-messages/recent?limit=50" + (spot != null ? "&" + spot : ""));
            var lines = new List<WoopangLine>();
            int hiddenMaxId = PlayerPrefs.GetInt("HiddenAdminBroadcastMaxId", 0);

            // WOOPANG 이 남긴 안내(보물찾기 시작 소식 등)도 같이 — 공지와 나란히 받는다 (로그인했을 때만)
            bool withNotes = LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn;
            bool notesDone = !withNotes;
            List<DMMessage> freshNotes = null;
            if (withNotes) StartCoroutine(FetchWoopangNotes(n => { freshNotes = n; notesDone = true; }));

            using (UnityWebRequest adminRequest = UnityWebRequest.Get(adminUrl))
            {
                adminRequest.timeout = 10;
                yield return adminRequest.SendWebRequest();
                if (ver != chatLoadVersion) yield break;   // 그 사이 다른 불러오기가 시작됐다 (스켈레톤은 그쪽이 정리)
                EndChatSkeleton();

                if (adminRequest.result == UnityWebRequest.Result.Success)
                {
                    var response = JsonUtility.FromJson<AdminMessageResponse>(adminRequest.downloadHandler.text);

                    if (response != null && response.success && response.messages != null && response.messages.Count > 0)
                    {
                        // 현재 GPS 위치 가져오기 (거리 표시용)
                        float myLat = 0f, myLon = 0f;
                        bool hasGPS = Input.location.status == LocationServiceStatus.Running;
                        if (hasGPS)
                        {
                            myLat = Input.location.lastData.latitude;
                            myLon = Input.location.lastData.longitude;
                        }

                        // API는 DESC 순서(최신 먼저) → 역순으로 담아 오래된 것부터
                        for (int i = response.messages.Count - 1; i >= 0; i--)
                        {
                            var msg = response.messages[i];

                            // 사용자가 삭제(숨김)한 메시지는 스킵
                            if (msg.id > 0 && msg.id <= hiddenMaxId) continue;

                            // 제목에 거리 표시 (좌표가 있는 경우)
                            string titleWithDistance = msg.title ?? "";
                            if (hasGPS && msg.latitude != 0 && msg.longitude != 0)
                            {
                                float dist = CalculateDistanceMeters(myLat, myLon, msg.latitude, msg.longitude);
                                string distStr = dist < 1000f ? $"{Mathf.RoundToInt(dist)}m"
                                    : dist < 10000f ? $"{(dist / 1000f):F1}km"
                                    : $"{Mathf.RoundToInt(dist / 1000f)}km";
                                titleWithDistance = $"{titleWithDistance} - {distStr}";
                            }

                            // 제목+내용 합쳐서 표시
                            string displayContent = !string.IsNullOrEmpty(titleWithDistance)
                                ? $"<b>{titleWithDistance}</b>\n{msg.body}"
                                : msg.body;
                            // 사진이 있으면 사진 말풍선을 글 위에 먼저 (같은 시각 — 차례로 정렬된다)
                            var photo = R0926ChatPhoto.FromAdmin(msg.image_url);
                            if (photo != null)
                                lines.Add(new WoopangLine { at = ParseTime(msg.created_at), seq = lines.Count, time = msg.created_at, photo = photo });
                            lines.Add(new WoopangLine { at = ParseTime(msg.created_at), seq = lines.Count, time = msg.created_at, text = displayContent });
                        }
                    }
                }
                else
                {
                    Debug.LogWarning($"[WP_PUSH] 관리자 메시지 서버 조회 실패: {adminRequest.error}");
                }
            }

            // 서버 조회 실패/빈 경우 로컬 fallback
            if (lines.Count == 0)
                foreach (var msg in LoadLocalAdminMessages())
                    lines.Add(new WoopangLine { at = ParseTime(msg.created_at), seq = lines.Count, time = msg.created_at, text = msg.content });

            // 이 기기에 온 알림(업로드 완료·위치·새 팔로워)도 같은 WOOPANG 대화에 — 시간순으로 섞는다 (10-21)
            for (int i = conversations.Count - 1; i >= 0; i--)   // 목록은 최신순 — 거꾸로 담아 같은 초에 온 알림도 온 순서대로
            {
                var c = conversations[i];
                if (IsDeviceNotice(c))
                    lines.Add(new WoopangLine { at = ParseTime(c.lastMessageTime), seq = lines.Count, time = c.lastMessageTime, text = NoticeText(c), followFrom = c.followFrom });
            }

            if (withNotes)
            {
                float until = Time.realtimeSinceStartup + 12f;
                while (!notesDone && Time.realtimeSinceStartup < until) yield return null;
                if (ver != chatLoadVersion) yield break;
                if (freshNotes != null) woopangNotes = freshNotes;
                bool unreadOnServer = false;
                foreach (var m in woopangNotes)
                {
                    lines.Add(NoteLine(m, lines.Count));
                    if (!m.is_read) { m.is_read = true; unreadOnServer = true; }
                }
                if (unreadOnServer)   // 신고 안내처럼 안 읽음으로 온 것 — 보여 줬으니 서버에도 읽음
                {
                    recentlyMarkedReadUserIds.Add(WoopangId);
                    StartCoroutine(MarkMessagesAsRead(WoopangId));
                }
            }

            lines.Sort((x, y) => x.at != y.at ? x.at.CompareTo(y.at) : x.seq.CompareTo(y.seq));   // 최신이 하단
            if (lines.Count > 0) ChatContentAlpha(0f);   // 맨 아래로 옮길 때까지 숨긴다
            foreach (var line in lines)
            {
                if (useDateSeparator)
                    CheckAndCreateDateSeparator(line.time);
                var bubble = CreateSystemMessageBubble("WOOPANG", line.photo != null ? "" : line.text, line.time);
                if (line.photo != null) AttachWoopangPhoto(bubble, line.photo);
                else if (line.huntId > 0) WireHuntTap(bubble, line.huntId);
                else WireFollowTap(bubble, line.followFrom);
            }

            // 관리자 채팅방도 최신이 하단이므로 스크롤을 맨 아래로
            chatLoading = false;
            ShowChatEmptyState(lines.Count == 0);
            yield return null;
            ScrollToBottom();
            RevealChatContent();
            yield break;
        }

        if (!CheckLogin())
        {
            EndChatSkeleton();
            ShowChatEmptyState(true);
            chatLoading = false;
            yield break;
        }

        string userId = LoginManager.Instance.CurrentUser.id;
        string url = Api($"{ApiConfig.DM_CONVERSATION}?user_id={userId}&other_id={otherUserId}");

        bool hasMessages = false;

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();
            if (ver != chatLoadVersion) yield break;   // 그 사이 다른 불러오기가 시작됐다 — 옛 결과는 버린다
            EndChatSkeleton();

            if (request.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<DMConversationResponse>(request.downloadHandler.text);

                // 알림·팔로우 목록처럼 사진 주소 없이 연 방 — 서버가 같이 준 상대 사진으로 머리와 말풍선을 채운다
                var other = response.other_user;
                if (other != null && !string.IsNullOrEmpty(other.avatar_url) && other.avatar_url != currentChatAvatarUrl && otherUserId == currentChatUserId)
                {
                    currentChatAvatarUrl = other.avatar_url;
                    if (chatRoomAvatar != null)
                        ProfileManager.LoadAvatarWithMaskAsync(otherUserId, currentChatAvatarUrl, chatRoomAvatar.transform, currentChatUsername);
                }

                if (response.messages != null && response.messages.Count > 0)
                {
                    hasMessages = true;
                    ChatContentAlpha(0f);   // 맨 아래로 옮길 때까지 숨긴다
                    foreach (var msg in response.messages)
                    {
                        // 날짜 구분선 체크 (24시간 기준)
                        CheckAndCreateDateSeparator(msg.created_at);

                        bool isMine = msg.sender_id == userId || msg.is_mine;
                        CreateMessageBubble(msg, isMine);
                        renderedMessageIds.Add(msg.id);
                        if (msg.id > lastChatMessageId) lastChatMessageId = msg.id;
                    }
                }
                chatLoading = false;

                // 스크롤 맨 아래로
                yield return null;
                ScrollToBottom();
                RevealChatContent();
            }
        }
        if (ver == chatLoadVersion) chatLoading = false;   // 실패해도 이어서 새 메시지 확인은 되게

        // 메시지가 없으면 빈 상태 표시
        if (!hasMessages)
        {
            ShowChatEmptyState(true);
        }
    }

    /// <summary>
    /// 열린 채팅방에 새 메시지만 붙인다 — 화면을 지우지 않아 깜빡임·스피너·스크롤 튐이 없다.
    /// 위로 올려 옛 메시지를 읽는 중이면 스크롤을 끌어내리지 않는다.
    /// </summary>
    private IEnumerator AppendNewChatMessages(string otherUserId)
    {
        if (chatLoading || isAdminChat || string.IsNullOrEmpty(otherUserId) || chatMessageContent == null) yield break;
        if (LoginManager.Instance == null || !LoginManager.Instance.IsLoggedIn) yield break;

        int ver = chatLoadVersion;
        string userId = LoginManager.Instance.CurrentUser.id;
        string url = Api($"{ApiConfig.DM_CONVERSATION}?user_id={userId}&other_id={otherUserId}&after_id={lastChatMessageId}&limit=100");

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            LoginManager.ApplyAuth(request);
            request.timeout = 8;
            yield return request.SendWebRequest();
            if (ver != chatLoadVersion || chatLoading || currentChatUserId != otherUserId) yield break;
            if (request.result != UnityWebRequest.Result.Success) yield break;

            var response = JsonUtility.FromJson<DMConversationResponse>(request.downloadHandler.text);
            if (response == null || response.messages == null || response.messages.Count == 0) yield break;

            ScrollRect sr = chatMessageContent.GetComponentInParent<ScrollRect>();
            bool atBottom = sr == null || sr.verticalNormalizedPosition < 0.05f;
            bool added = false, fromOther = false;
            foreach (var msg in response.messages)
            {
                if (msg.id > lastChatMessageId) lastChatMessageId = msg.id;
                if (!renderedMessageIds.Add(msg.id)) continue;   // 이미 그린 것 (내가 방금 보낸 것 포함)
                bool isMine = msg.sender_id == userId || msg.is_mine;
                if (isMine && AdoptPendingSend(msg)) continue;   // 아직 답이 안 온 내 말 — 말풍선은 이미 있다
                CheckAndCreateDateSeparator(msg.created_at);
                CreateMessageBubble(msg, isMine);
                added = true;
                if (!isMine) fromOther = true;
            }
            if (!added) yield break;

            ShowChatEmptyState(false);
            yield return null;
            if (atBottom) ScrollToBottom();
            if (fromOther)
            {
                PlayChatReceiveSfx();
                StartCoroutine(MarkMessagesAsRead(otherUserId));
            }
        }
    }

    private IEnumerator ChatPollLoop(string otherUserId)
    {
        while (chatRoomPanel != null && currentChatUserId == otherUserId && !isAdminChat)
        {
            yield return new WaitForSeconds(chatPollInterval);
            if (isAppFocused && chatRoomPanel.activeInHierarchy)
                yield return AppendNewChatMessages(otherUserId);
        }
        chatPollCoroutine = null;
    }

    private bool AdoptPendingSend(DMMessage msg)
    {
        string content = (msg.content ?? "").Trim();
        foreach (var p in pendingSends)
        {
            if (p.adopted || p.bubble == null || p.content != content) continue;
            p.adopted = true;
            var readText = p.bubble.transform.Find("ReadText")?.GetComponent<Text>();
            if (readText != null) readText.text = "✓";
            return true;
        }
        return false;
    }

    // 보물찾기에서 나온 1:1 메세지 — 서버(hunts_server._hunt_dm)가 첫 줄에 '[보물찾기 · 제목]' 을 붙인다. 그 줄을 금색 머리로 바꿔 누르면 그 게임으로
    private const string HuntDmTag = "[보물찾기 · ";

    private static string SplitHuntHeader(string content, out string body)
    {
        body = content;
        if (string.IsNullOrEmpty(content) || !content.StartsWith(HuntDmTag)) return null;
        int nl = content.IndexOf('\n');
        string head = nl < 0 ? content : content.Substring(0, nl);
        if (!head.EndsWith("]") || head.Length <= HuntDmTag.Length + 1) return null;
        body = nl < 0 ? "" : content.Substring(nl + 1);
        return head.Substring(HuntDmTag.Length, head.Length - HuntDmTag.Length - 1);
    }

    private static string HuntBubbleText(string title, string body, bool isMine)
    {
        string head = "<size=40><b><color=" + (isMine ? "#FFE7A3" : "#FFCF5C") + ">"
                    + R0926LocalizedText.Say("보물찾기", "Treasure hunt", "宝探し", "寻宝", "Búsqueda del tesoro") + " · " + title.Replace("<", "＜") + "  ›</color></b></size>";
        return string.IsNullOrEmpty(body) ? head : head + "\n" + body;
    }

    // 그 대화 상대와 함께한(한쪽이 주최·한쪽이 참가) 그 제목의 게임 — 알림을 누른 것과 같은 길로 연다 (대화창·메세지창을 닫고 추가 창 보물찾기 상세)
    private IEnumerator OpenHuntFromChat(string title)
    {
        string with = currentChatUserId;
        if (string.IsNullOrEmpty(with) || isAdminChat) yield break;
        long code = 0;
        SimpleJSON.JSONNode j = null;
        yield return R0926HuntApi.Get("/api/hunts/lookup?title=" + UnityWebRequest.EscapeURL(title) + "&with=" + UnityWebRequest.EscapeURL(with), (c, r) => { code = c; j = r; });
        int id = code == 200 && j != null ? j["hunt_id"].AsInt : 0;
        if (id > 0) R0926HuntPush.OpenHunt(id);
        else if (ToastManager.Instance != null)
            ToastManager.Instance.ShowInfo(R0926LocalizedText.Say("이 보물찾기를 찾을 수 없어요", "Couldn't find this treasure hunt", "この宝探しが見つかりません", "找不到这个寻宝活动", "No se encontró esta búsqueda del tesoro"));
    }

    private void CreateMessageBubble(DMMessage msg, bool isMine)
    {
        GameObject prefab = isMine ? myMessageBubblePrefab : otherMessageBubblePrefab;
        if (prefab == null || chatMessageContent == null) return;

        GameObject item = Instantiate(prefab, chatMessageContent);
        SetupMessageBubble(item, msg, isMine);
    }

    private void SetupMessageBubble(GameObject item, DMMessage msg, bool isMine)
    {
        SetLayerRecursively(item, 5);
        string huntTitle = SplitHuntHeader(msg.content, out string huntBody);
        R0926ChatPhoto.Ref[] album = huntTitle == null ? R0926ChatPhoto.TryParseAlbum(msg.content) : null;   // 사진 한 장 · 묶음(11-09)
        R0926ChatPhoto.Ref photoRef = album != null && album.Length == 1 ? album[0] : null;
        if (photoRef != null) album = null;
        string shown = R0926Emoji.ToDisplay(msg.content);   // 진짜 이모지 → 우팡 이모지 글자 (말풍선 폭을 재기 전에)
        var links = huntTitle == null && photoRef == null && album == null ? R0926ChatLinks.Find(shown) : null;

        // BubbleContainer 또는 Bubble 찾기
        Transform bubbleContainerTr = item.transform.Find("BubbleContainer");
        if (bubbleContainerTr == null)
            bubbleContainerTr = item.transform.Find("Bubble");

        // BubbleContainer 레이아웃 설정
        if (bubbleContainerTr != null)
        {
            // 기존 LayoutElement 고정값 초기화
            LayoutElement existingLE = bubbleContainerTr.GetComponent<LayoutElement>();
            if (existingLE != null)
            {
                existingLE.preferredWidth = -1;
                existingLE.minWidth = -1;
                existingLE.flexibleWidth = 0;
            }

            // VerticalLayoutGroup 설정 (프리팹에 없으면 추가, 있으면 프리팹 값 유지)
            VerticalLayoutGroup bubbleVLG = bubbleContainerTr.GetComponent<VerticalLayoutGroup>();
            if (bubbleVLG == null)
            {
                bubbleVLG = bubbleContainerTr.gameObject.AddComponent<VerticalLayoutGroup>();
                bubbleVLG.padding = new RectOffset((int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING);
                bubbleVLG.spacing = DEFAULT_BUBBLE_INNER_SPACING;
                bubbleVLG.childAlignment = isMine ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
            }
            // childControl은 레이아웃 동작에 필수이므로 항상 설정
            bubbleVLG.childControlWidth = true;
            bubbleVLG.childControlHeight = true;
            bubbleVLG.childForceExpandWidth = false;
            bubbleVLG.childForceExpandHeight = false;

            // ContentSizeFitter - 가로/세로 모두 컨텐츠에 맞춤 (프리팹에 없으면 추가)
            ContentSizeFitter bubbleCSF = bubbleContainerTr.GetComponent<ContentSizeFitter>();
            if (bubbleCSF == null)
            {
                bubbleCSF = bubbleContainerTr.gameObject.AddComponent<ContentSizeFitter>();
                bubbleCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                bubbleCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

        }

        // 내용 설정
        Text contentText = item.transform.Find("ContentText")?.GetComponent<Text>();
        if (contentText == null)
            contentText = bubbleContainerTr?.Find("ContentText")?.GetComponent<Text>();
        if (contentText == null)
            contentText = item.GetComponentInChildren<Text>();

        if (contentText != null)
        {
            // 텍스트 설정 (폰트 크기/색상은 프리팹 값 유지)
            contentText.text = huntTitle != null ? HuntBubbleText(R0926Emoji.ToDisplay(huntTitle), R0926Emoji.ToDisplay(huntBody), isMine)
                : links != null && links.Count > 0 ? R0926ChatLinks.Style(shown, links, isMine)
                : shown;
            contentText.horizontalOverflow = HorizontalWrapMode.Wrap;
            contentText.verticalOverflow = VerticalWrapMode.Overflow;
            // 폰트만 설정 (프리팹에 없을 경우)
            if (chatFont != null && contentText.font == null)
                contentText.font = chatFont;

            // 캔버스 업데이트 후 버블 너비 계산
            Canvas.ForceUpdateCanvases();

            // 버블 최대 너비 계산 (최대 800 또는 화면의 maxBubbleWidthRatio)
            float screenWidth = Screen.width > 0 ? Screen.width : defaultScreenWidth;
            float maxWidth = Mathf.Min(maxBubbleWidthPixels, screenWidth * maxBubbleWidthRatio);
            float maxTextWidth = maxWidth - (DEFAULT_BUBBLE_PADDING * 2);
            float DEFAULT_MIN_TEXT_WIDTHCalc = Mathf.Max(DEFAULT_MIN_TEXT_WIDTH, minBubbleWidth - (DEFAULT_BUBBLE_PADDING * 2));

            // 실제 텍스트 너비
            float actualTextWidth = contentText.preferredWidth;

            // === 동적 버블 너비: min/max 범위 내에서 텍스트 양에 따라 조절 ===
            // 한 줄이면 텍스트 크기에 맞게, 여러 줄이면 최대 너비 사용
            float finalTextWidth = Mathf.Clamp(actualTextWidth, DEFAULT_MIN_TEXT_WIDTHCalc, maxTextWidth);

            // ContentSizeFitter 추가 - 텍스트 크기에 맞춤
            ContentSizeFitter textCSF = contentText.GetComponent<ContentSizeFitter>();
            if (textCSF == null)
                textCSF = contentText.gameObject.AddComponent<ContentSizeFitter>();
            textCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            textCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // LayoutElement 설정 - min/max 너비 모두 설정
            LayoutElement textLE = contentText.GetComponent<LayoutElement>();
            if (textLE == null)
                textLE = contentText.gameObject.AddComponent<LayoutElement>();
            textLE.preferredWidth = finalTextWidth;
            textLE.minWidth = DEFAULT_MIN_TEXT_WIDTHCalc;  // 최소 너비 설정
            textLE.flexibleWidth = 0;
            textLE.preferredHeight = -1;

            // RectTransform 설정 - 내 메시지는 우측 정렬, 상대방은 좌측 정렬
            RectTransform textRect = contentText.GetComponent<RectTransform>();
            if (textRect != null)
            {
                if (isMine)
                {
                    // 내 메시지: 우측 고정, 좌측으로 확장
                    textRect.anchorMin = new Vector2(1, 1);
                    textRect.anchorMax = new Vector2(1, 1);
                    textRect.pivot = new Vector2(1, 1);
                }
                else
                {
                    // 상대방 메시지: 좌측 고정, 우측으로 확장
                    textRect.anchorMin = new Vector2(0, 1);
                    textRect.anchorMax = new Vector2(0, 1);
                    textRect.pivot = new Vector2(0, 1);
                }
                textRect.sizeDelta = new Vector2(finalTextWidth, textRect.sizeDelta.y);
            }
        }

        // TimeArea 처리
        Transform timeAreaTr = item.transform.Find("TimeArea");
        Text timeText = timeAreaTr?.Find("TimeText")?.GetComponent<Text>();
        if (timeText == null)
            timeText = item.transform.Find("TimeText")?.GetComponent<Text>();

        // 날짜 구분선 사용 시 버블 내 시간 숨김
        if (useDateSeparator && hideTimeInBubbleWhenSeparator && timeAreaTr != null)
        {
            timeAreaTr.gameObject.SetActive(false);
        }
        else if (TIME_INSIDE_BUBBLE && timeAreaTr != null && bubbleContainerTr != null)
        {
            // === Instagram DM 스타일: TimeArea를 BubbleContainer 안으로 이동 ===
            timeAreaTr.SetParent(bubbleContainerTr, false);
            timeAreaTr.SetAsLastSibling();

            // 기존 VLG 제거
            VerticalLayoutGroup timeVLG = timeAreaTr.GetComponent<VerticalLayoutGroup>();
            if (timeVLG != null) DestroyImmediate(timeVLG);

            // ContentSizeFitter 제거 (버블 너비에 영향 주지 않도록)
            ContentSizeFitter timeAreaCSF = timeAreaTr.GetComponent<ContentSizeFitter>();
            if (timeAreaCSF != null) DestroyImmediate(timeAreaCSF);

            // LayoutElement 설정 - 버블 너비에 영향 없음
            LayoutElement timeLE = timeAreaTr.GetComponent<LayoutElement>();
            if (timeLE == null)
                timeLE = timeAreaTr.gameObject.AddComponent<LayoutElement>();
            timeLE.preferredWidth = -1;
            timeLE.minWidth = -1;
            timeLE.flexibleWidth = 0;

            // HorizontalLayoutGroup으로 오른쪽 정렬
            HorizontalLayoutGroup timeHLG = timeAreaTr.GetComponent<HorizontalLayoutGroup>();
            if (timeHLG == null)
                timeHLG = timeAreaTr.gameObject.AddComponent<HorizontalLayoutGroup>();
            timeHLG.childAlignment = TextAnchor.MiddleRight;
            timeHLG.padding = new RectOffset(0, (int)TIME_INSIDE_MARGIN_RIGHT, 0, (int)TIME_INSIDE_MARGIN_BOTTOM);
            timeHLG.childForceExpandWidth = false;
            timeHLG.childForceExpandHeight = false;

            // TimeText 설정 (폰트 크기/색상은 프리팹 값 유지)
            if (timeText != null)
            {
                timeText.text = GetShortTime(msg.created_at);
                timeText.alignment = TextAnchor.MiddleRight;
                if (chatFont != null && timeText.font == null)
                    timeText.font = chatFont;

                ContentSizeFitter timeCSF = timeText.GetComponent<ContentSizeFitter>();
                if (timeCSF == null)
                    timeCSF = timeText.gameObject.AddComponent<ContentSizeFitter>();
                timeCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                timeCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }
        else if (timeText != null)
        {
            // 기존 스타일: TimeArea 버블 옆에 위치 (폰트 크기/색상은 프리팹 값 유지)
            timeText.text = GetShortTime(msg.created_at);
            if (chatFont != null && timeText.font == null)
                timeText.font = chatFont;
        }

        // 사진 메시지 — 글 대신 사진을 넣는다 (크기는 주소에 적힌 가로·세로로 바로 정해진다)
        R0926ChatPhotoBubble photoBubble = null;
        R0926ChatAlbumBubble albumBubble = null;
        if (photoRef != null && contentText != null && bubbleContainerTr != null)
            photoBubble = R0926ChatPhotoBubble.Attach(item, bubbleContainerTr as RectTransform, contentText, photoRef, photoView);
        else if (album != null && contentText != null && bubbleContainerTr != null)
            albumBubble = R0926ChatAlbumBubble.Attach(item, bubbleContainerTr as RectTransform, contentText, album, photoView);

        // 레이아웃 리빌드
        if (bubbleContainerTr != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleContainerTr as RectTransform);
        }

        // 읽음 표시 (내 메시지) - 체크마크 스타일
        if (isMine)
        {
            Text readText = item.transform.Find("ReadText")?.GetComponent<Text>();
            if (readText != null)
            {
                // ✓ 단일 체크 = 전송됨, ✓✓ 더블 체크 = 읽음
                readText.text = msg.is_read ? "✓✓" : "✓";
                readText.color = msg.is_read ? readIndicatorColorRead : readIndicatorColorUnread;
            }
        }

        // 좋아요 하트 표시 및 핸들러 설정
        Transform heartIconTr = item.transform.Find("HeartIcon");
        if (heartIconTr != null)
        {
            heartIconTr.gameObject.SetActive(msg.is_liked);

            // 하트 아이콘에 클릭 핸들러 추가 (좋아요 취소용)
            if (msg.is_liked)
            {
                HeartLikeButtonHandler heartHandler = heartIconTr.GetComponent<HeartLikeButtonHandler>();
                if (heartHandler == null)
                    heartHandler = heartIconTr.gameObject.AddComponent<HeartLikeButtonHandler>();

                heartHandler.Initialize(msg.id, true, (msgId, newLiked) =>
                {
                    ToggleLikeMessage(msgId, newLiked, heartHandler);
                });
            }
        }

        // 더블터치 좋아요 핸들러 (메시지 버블 전체)
        DoubleTouchLikeHandler likeHandler = item.GetComponent<DoubleTouchLikeHandler>();
        if (likeHandler == null)
            likeHandler = item.AddComponent<DoubleTouchLikeHandler>();

        likeHandler.Initialize(msg.id, item.GetComponent<RectTransform>(), (messageId, rect) =>
        {
            LikeMessage(messageId, rect);
        });
        // 한 번 누름 — 보물찾기에서 온 1:1 메세지는 그 게임 상세로 · 사진은 크게 보기 · 글 속 주소는 브라우저로
        likeHandler.SetSingleTap(
            huntTitle != null ? () => StartCoroutine(OpenHuntFromChat(huntTitle))
            : photoBubble != null ? photoBubble.Tap
            : albumBubble != null ? albumBubble.Tap
            : links != null && links.Count > 0 ? () => OpenLinkAt(contentText, shown, links, likeHandler)
            : (Action)null);

        // 아바타 처리 (상대방 버블: 표시 + 프로필 열기 / 내 버블: 숨김)
        Transform avatarTr = item.transform.Find("AvatarContainer");
        if (avatarTr == null)
            avatarTr = item.transform.Find("Avatar");

        if (avatarTr != null)
        {
            if (!isMine)
            {
                // 상대방 메시지: 아바타 명시적 활성화 + 이미지 설정
                avatarTr.gameObject.SetActive(true);

                string senderId = msg.sender_id;
                string senderName = msg.sender_username ?? currentChatUsername;

                // 아바타 탭 핸들러 설정
                AvatarTapHandler avatarHandler = avatarTr.GetComponent<AvatarTapHandler>();
                if (avatarHandler == null)
                    avatarHandler = avatarTr.gameObject.AddComponent<AvatarTapHandler>();

                avatarHandler.Initialize(senderId, senderName, OpenProfileFromChatRoom);

                // 아바타 이미지 로드 - 중앙 캐시 시스템 사용
                string avatarUrl = msg.sender_avatar_url;
                if (string.IsNullOrEmpty(avatarUrl))
                    avatarUrl = currentChatAvatarUrl;

                ProfileManager.LoadAvatarWithMaskAsync(senderId, avatarUrl, avatarTr, senderName);
            }
            else
            {
                // 내 메시지: 아바타 숨김 (MyMessageBubble 프리팹에 없을 수도 있지만 안전 처리)
                avatarTr.gameObject.SetActive(false);
            }
        }
    }

    private void CreateAdminMessageBubble(AdminBroadcast broadcast)
    {
        GameObject prefab = adminMessageBubblePrefab ?? otherMessageBubblePrefab;
        if (prefab == null || chatMessageContent == null) return;

        GameObject item = Instantiate(prefab, chatMessageContent);
        SetLayerRecursively(item, 5);

        // LabelText 비활성화 (ChatTitle로 대체됨)
        Transform labelText = item.transform.Find("BubbleContainer/LabelText");
        if (labelText != null)
            labelText.gameObject.SetActive(false);

        // BubbleContainer 설정 (프리팹 값 유지, 없으면만 추가)
        Transform bubbleContainerTr = item.transform.Find("BubbleContainer");
        if (bubbleContainerTr != null)
        {
            // ContentSizeFitter (프리팹에 없으면만 추가)
            ContentSizeFitter bubbleCSF = bubbleContainerTr.GetComponent<ContentSizeFitter>();
            if (bubbleCSF == null)
            {
                bubbleCSF = bubbleContainerTr.gameObject.AddComponent<ContentSizeFitter>();
                bubbleCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                bubbleCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            // VerticalLayoutGroup (프리팹에 없으면만 추가, 있으면 프리팹 값 유지)
            VerticalLayoutGroup bubbleVLG = bubbleContainerTr.GetComponent<VerticalLayoutGroup>();
            if (bubbleVLG == null)
            {
                bubbleVLG = bubbleContainerTr.gameObject.AddComponent<VerticalLayoutGroup>();
                bubbleVLG.padding = new RectOffset((int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING, (int)DEFAULT_BUBBLE_PADDING);
                bubbleVLG.spacing = DEFAULT_BUBBLE_INNER_SPACING;
                bubbleVLG.childAlignment = TextAnchor.MiddleLeft;
            }
            // childControl은 레이아웃 동작에 필수이므로 항상 설정
            bubbleVLG.childControlWidth = true;
            bubbleVLG.childControlHeight = true;
            bubbleVLG.childForceExpandWidth = false;
            bubbleVLG.childForceExpandHeight = false;
        }

        // 내용 설정 (프리팹의 폰트/색상/크기 유지)
        Text contentText = item.transform.Find("ContentText")?.GetComponent<Text>();
        if (contentText == null)
            contentText = item.transform.Find("BubbleContainer/ContentText")?.GetComponent<Text>();
        if (contentText != null)
        {
            // 텍스트 내용만 설정 (폰트 크기/색상은 프리팹 값 유지)
            contentText.text = broadcast.content;
            contentText.horizontalOverflow = HorizontalWrapMode.Wrap;
            contentText.verticalOverflow = VerticalWrapMode.Overflow;
            // 폰트만 설정 (프리팹에 없을 경우)
            if (chatFont != null && contentText.font == null)
                contentText.font = chatFont;

            Canvas.ForceUpdateCanvases();

            // 버블 최대 너비 계산 (Inspector에서 조절 가능)
            // Admin 버블은 아바타 + HLG 패딩 + spacing 공간을 고려해야 함
            float screenWidth = Screen.width > 0 ? Screen.width : defaultScreenWidth;
            float avatarSpace = 80f + 32f + 8f; // 아바타(80) + HLG패딩(16*2) + spacing(8)
            float maxWidth = Mathf.Min(maxBubbleWidthPixels, screenWidth * maxBubbleWidthRatio) - avatarSpace;
            float maxTextWidth = maxWidth - (DEFAULT_BUBBLE_PADDING * 2);
            float DEFAULT_MIN_TEXT_WIDTHCalc = Mathf.Max(DEFAULT_MIN_TEXT_WIDTH, minBubbleWidth - (DEFAULT_BUBBLE_PADDING * 2));

            // 실제 텍스트 너비
            float actualTextWidth = contentText.preferredWidth;

            // 텍스트가 짧으면 텍스트 크기에 맞춤, 길면 최대 너비로 제한
            float finalTextWidth = Mathf.Clamp(actualTextWidth, DEFAULT_MIN_TEXT_WIDTHCalc, maxTextWidth);

            // ContentSizeFitter (프리팹에 없으면만 추가)
            ContentSizeFitter textCSF = contentText.GetComponent<ContentSizeFitter>();
            if (textCSF == null)
            {
                textCSF = contentText.gameObject.AddComponent<ContentSizeFitter>();
                textCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                textCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }

            // LayoutElement - 최대 너비 제한 (OtherMessageBubble과 동일하게)
            LayoutElement textLE = contentText.GetComponent<LayoutElement>();
            if (textLE == null)
                textLE = contentText.gameObject.AddComponent<LayoutElement>();
            textLE.preferredWidth = finalTextWidth;
            textLE.minWidth = DEFAULT_MIN_TEXT_WIDTHCalc;
            textLE.flexibleWidth = 0;
            textLE.preferredHeight = -1;

            // RectTransform 설정 - 좌측 정렬 (Admin 메시지는 항상 좌측)
            RectTransform textRect = contentText.GetComponent<RectTransform>();
            if (textRect != null)
            {
                textRect.anchorMin = new Vector2(0, 1);
                textRect.anchorMax = new Vector2(0, 1);
                textRect.pivot = new Vector2(0, 1);
                textRect.sizeDelta = new Vector2(finalTextWidth, textRect.sizeDelta.y);
            }
        }

        // TimeArea 처리
        Transform timeAreaTr = item.transform.Find("TimeArea");
        Text timeText = timeAreaTr?.Find("TimeText")?.GetComponent<Text>();
        if (timeText == null)
            timeText = item.transform.Find("TimeText")?.GetComponent<Text>();

        // 날짜 구분선 사용 시 버블 내 시간 숨김
        if (useDateSeparator && hideTimeInBubbleWhenSeparator && timeAreaTr != null)
        {
            timeAreaTr.gameObject.SetActive(false);
        }
        else if (TIME_INSIDE_BUBBLE && timeAreaTr != null && bubbleContainerTr != null)
        {
            // Instagram DM 스타일: TimeArea를 BubbleContainer 안으로 이동
            timeAreaTr.SetParent(bubbleContainerTr, false);
            timeAreaTr.SetAsLastSibling();

            // 기존 VLG 제거
            VerticalLayoutGroup timeVLG = timeAreaTr.GetComponent<VerticalLayoutGroup>();
            if (timeVLG != null) DestroyImmediate(timeVLG);

            // TimeArea ContentSizeFitter 제거 (버블 너비에 영향 주지 않도록!)
            ContentSizeFitter timeAreaCSF = timeAreaTr.GetComponent<ContentSizeFitter>();
            if (timeAreaCSF != null)
                DestroyImmediate(timeAreaCSF);

            // TimeArea LayoutElement 설정 - preferredWidth 없이, 버블 너비 계산에 영향 X
            LayoutElement timeLE = timeAreaTr.GetComponent<LayoutElement>();
            if (timeLE == null)
                timeLE = timeAreaTr.gameObject.AddComponent<LayoutElement>();
            timeLE.preferredWidth = -1;
            timeLE.minWidth = -1;
            timeLE.flexibleWidth = 0;
            timeLE.preferredHeight = -1;
            timeLE.minHeight = -1;

            // HorizontalLayoutGroup으로 오른쪽 정렬
            HorizontalLayoutGroup timeHLG = timeAreaTr.GetComponent<HorizontalLayoutGroup>();
            if (timeHLG == null)
                timeHLG = timeAreaTr.gameObject.AddComponent<HorizontalLayoutGroup>();
            timeHLG.childAlignment = TextAnchor.MiddleRight;
            timeHLG.padding = new RectOffset(0, (int)TIME_INSIDE_MARGIN_RIGHT, 0, (int)TIME_INSIDE_MARGIN_BOTTOM);
            timeHLG.childForceExpandWidth = false;
            timeHLG.childForceExpandHeight = false;
            timeHLG.childControlWidth = false;
            timeHLG.childControlHeight = false;

            // TimeText 설정 (폰트 크기/색상은 프리팹 값 유지)
            if (timeText != null)
            {
                timeText.text = GetShortTime(broadcast.created_at);
                timeText.alignment = TextAnchor.MiddleRight;
                if (chatFont != null && timeText.font == null)
                    timeText.font = chatFont;

                ContentSizeFitter timeCSF = timeText.GetComponent<ContentSizeFitter>();
                if (timeCSF == null)
                    timeCSF = timeText.gameObject.AddComponent<ContentSizeFitter>();
                timeCSF.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                timeCSF.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
        }
        else if (timeText != null)
        {
            // 기존 스타일 (폰트 크기/색상은 프리팹 값 유지)
            timeText.text = GetShortTime(broadcast.created_at);
            if (chatFont != null && timeText.font == null)
                timeText.font = chatFont;
        }

        // 행 레이아웃 적용
        ChatBubbleLayoutHelper.SetupMessageRow(item, false);

        // 레이아웃 강제 리빌드
        if (bubbleContainerTr != null)
        {
            Canvas.ForceUpdateCanvases();
            LayoutRebuilder.ForceRebuildLayoutImmediate(bubbleContainerTr as RectTransform);
        }

        // 아바타 설정 (프리팹 값 유지, Inspector의 systemAvatarSprite 있으면 적용)
        Transform avatarTr = item.transform.Find("AvatarContainer");
        if (avatarTr == null)
            avatarTr = item.transform.Find("Avatar");
        if (avatarTr != null)
        {
            // 프리팹에 스프라이트가 없고, systemAvatarSprite가 설정되어 있으면 적용
            Image avatarImage = avatarTr.GetComponent<Image>();
            if (avatarImage != null && avatarImage.sprite == null && systemAvatarSprite != null)
            {
                avatarImage.sprite = systemAvatarSprite;
                avatarImage.preserveAspect = true;
            }

            // 관리자 메시지 아바타: 프로필 열기 비활성화 (WOOPANG 시스템이므로)
            AvatarTapHandler avatarHandler = avatarTr.GetComponent<AvatarTapHandler>();
            if (avatarHandler != null)
                Destroy(avatarHandler);
        }
    }

    private void OnSendButtonClicked()
    {
        if (string.IsNullOrEmpty(currentChatUserId) || isAdminChat) return;

        string content = R0926Emoji.ToReal(chatInput?.text)?.Trim();   // 우팡 이모지 글자 → 진짜 이모지
        if (string.IsNullOrEmpty(content)) return;

        // 입력 초기화
        if (chatInput != null)
            chatInput.text = "";

        // 선처리: 즉시 내 메시지 버블 표시
        GameObject optimisticBubble = AddOptimisticMyBubble(content);
        if (optimisticBubble != null) pendingSends.Add(new PendingSend { content = content, bubble = optimisticBubble });

        StartCoroutine(SendMessageCoroutine(currentChatUserId, content, optimisticBubble));
    }

    /// <summary>
    /// 선처리: 즉시 내 메시지 버블을 화면에 표시 (서버 응답 전)
    /// </summary>
    private GameObject AddOptimisticMyBubble(string content)
    {
        if (myMessageBubblePrefab == null || chatMessageContent == null) return null;

        string userId = LoginManager.Instance?.CurrentUser?.id ?? "";
        ShowChatEmptyState(false);   // 첫 말 — 빈 대화 안내가 말풍선과 겹쳐 남지 않게

        // 임시 DMMessage 생성
        DMMessage tempMsg = new DMMessage
        {
            id = -1, // 임시 ID
            sender_id = userId,
            recipient_id = currentChatUserId,
            content = content,
            is_read = false,
            is_liked = false,
            is_mine = true,
            created_at = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        // 날짜 구분선 체크
        CheckAndCreateDateSeparator(tempMsg.created_at);

        // 버블 생성
        GameObject item = Instantiate(myMessageBubblePrefab, chatMessageContent);
        SetupMessageBubble(item, tempMsg, true);

        // 스크롤 최하단으로
        ScrollToBottom();

        // 햅틱 피드백
        if (UIFeedbackManager.Instance != null)
            UIFeedbackManager.Instance.TriggerLightHaptic();

        return item;
    }

    private static void OpenLinkAt(Text label, string plain, List<R0926ChatLinks.Link> links, DoubleTouchLikeHandler tap)
    {
        string url = R0926ChatLinks.At(label, plain, links, tap.LastTap);
        if (url != null) R0926ChatLinks.Open(url);
    }

    /// <summary>+ 버튼 — 사진을 보낼 상대. 로그인이 없으면 안내를 띄우고 null</summary>
    public string PhotoPeer()
    {
        if (string.IsNullOrEmpty(currentChatUserId) || isAdminChat) return null;
        return CheckLogin() ? currentChatUserId : null;
    }

    /// <summary>고른 사진을 내 말풍선으로 바로 그린다 — 이 사진(picked)은 말풍선이 가져간다</summary>
    public R0926ChatPhotoBubble AddPendingPhotoBubble(Texture2D picked)
    {
        GameObject item = AddOptimisticMyBubble(" ");
        Transform bubble = item != null ? item.transform.Find("BubbleContainer") ?? item.transform.Find("Bubble") : null;
        Text text = bubble != null ? bubble.Find("ContentText")?.GetComponent<Text>() : null;
        if (text == null)
        {
            if (item != null) Destroy(item);
            Destroy(picked);
            return null;
        }
        var ui = R0926ChatPhotoBubble.AttachLocal(item, bubble as RectTransform, text, picked, photoView);
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(bubble as RectTransform);
        ScrollToBottom();
        return ui;
    }

    /// <summary>올리기 끝 — 답보다 새 메시지 확인이 먼저 그 사진을 그렸으면 임시 말풍선을 지운다 (사진이 두 장이 되지 않게)</summary>
    public void FinishPendingPhoto(R0926ChatPhotoBubble ui, int messageId, R0926ChatPhoto.Ref sent)
    {
        if (ui == null) return;
        if (!renderedMessageIds.Add(messageId)) { Destroy(ui.gameObject); return; }
        ui.Sent(sent);
        PendingSent(ui, messageId, ui.Tap);
    }

    /// <summary>사진 여러 장(11-09 묶음) — 칸 N개짜리 내 말풍선을 바로 그린다. 칸은 R0926ChatPhoto 가 사진을 읽는 대로 채운다</summary>
    public R0926ChatAlbumBubble AddPendingAlbumBubble(int count)
    {
        GameObject item = AddOptimisticMyBubble(" ");
        Transform bubble = item != null ? item.transform.Find("BubbleContainer") ?? item.transform.Find("Bubble") : null;
        Text text = bubble != null ? bubble.Find("ContentText")?.GetComponent<Text>() : null;
        if (text == null)
        {
            if (item != null) Destroy(item);
            return null;
        }
        var ui = R0926ChatAlbumBubble.AttachPending(item, bubble as RectTransform, text, count, photoView);
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(bubble as RectTransform);
        ScrollToBottom();
        return ui;
    }

    /// <summary>묶음 올리기 끝 — FinishPendingPhoto 와 같다</summary>
    public void FinishPendingAlbum(R0926ChatAlbumBubble ui, int messageId, R0926ChatPhoto.Ref[] sent)
    {
        if (ui == null) return;
        if (!renderedMessageIds.Add(messageId)) { Destroy(ui.gameObject); return; }
        ui.Sent(sent);
        PendingSent(ui, messageId, ui.Tap);
    }

    private void PendingSent(Component ui, int messageId, Action tap)
    {
        Text readText = ui.transform.Find("ReadText")?.GetComponent<Text>();
        if (readText != null) readText.text = "✓";
        var likeHandler = ui.GetComponent<DoubleTouchLikeHandler>();
        if (likeHandler != null)
        {
            likeHandler.Initialize(messageId, ui.transform as RectTransform, (id, rect) => LikeMessage(id, rect));
            likeHandler.SetSingleTap(tap);
        }
    }

    private IEnumerator SendMessageCoroutine(string recipientId, string content, GameObject optimisticBubble = null)
    {
        if (!CheckLogin()) yield break;

        string userId = LoginManager.Instance.CurrentUser.id;

        var postData = new DMSendRequest
        {
            sender_id = userId,
            recipient_id = recipientId,
            content = content
        };

        string json = JsonUtility.ToJson(postData);

        using (UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.DM_SEND), "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(request);
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            int pi = optimisticBubble != null ? pendingSends.FindIndex(p => p.bubble == optimisticBubble) : -1;
            bool adopted = pi >= 0 && pendingSends[pi].adopted;   // 새 메시지 확인이 먼저 받아 왔다 = 서버엔 저장됐다
            if (pi >= 0) pendingSends.RemoveAt(pi);

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 서버가 붙인 번호를 기억해 새 메시지 확인 때 같은 말풍선이 또 붙지 않게.
                // (마지막 번호는 올리지 않는다 — 그 사이 상대가 보낸 더 작은 번호를 놓치면 안 된다)
                try
                {
                    var sent = JsonUtility.FromJson<DMSendResult>(request.downloadHandler.text);
                    if (sent != null && sent.message_id > 0) renderedMessageIds.Add(sent.message_id);
                }
                catch (Exception) { }

                // 선처리 버블이 이미 표시되어 있으므로 전체 새로고침 불필요
                // 읽음 표시만 업데이트 (서버에서 받은 실제 ID 반영)
                if (optimisticBubble != null)
                {
                    Text readText = optimisticBubble.transform.Find("ReadText")?.GetComponent<Text>();
                    if (readText != null)
                        readText.text = "✓";
                }
            }
            else
            {
                Debug.LogError($"[MessagePanel] Failed to send: {request.responseCode} {request.error}");

                // 전송 실패: 선처리 버블 제거 (답만 늦어 끊긴 것이고 이미 저장된 말이면 남긴다)
                if (optimisticBubble != null && !adopted)
                {
                    Destroy(optimisticBubble);
                    // 말풍선만 사라지면 안 간 줄도 모른다 — 이유를 알리고 쓴 말은 입력칸에 되돌린다
                    if (chatInput != null && string.IsNullOrEmpty(chatInput.text) && recipientId == currentChatUserId)
                        chatInput.text = content;
                    if (ToastManager.Instance != null)
                        ToastManager.Instance.ShowWarning(SendFailReason(request));
                }
            }
        }
    }

    public static string SendFailReason(UnityWebRequest request)
    {
        string body = request.downloadHandler != null ? request.downloadHandler.text ?? "" : "";
        if (request.responseCode == 401)
            return R0926LocalizedText.Say("로그인이 풀렸어요. 다시 로그인해 주세요", "Please sign in again", "ログインが切れました。もう一度ログインしてください", "登录已失效，请重新登录", "Vuelve a iniciar sesión");
        if (request.responseCode == 403 && body.Contains("blocked"))
            return R0926LocalizedText.Say("메시지를 보낼 수 없는 상대예요", "You can't message this user", "このユーザーにはメッセージを送れません", "无法给此用户发消息", "No puedes enviar mensajes a este usuario");
        if (request.responseCode == 403)
            return R0926LocalizedText.Say("팔로우한 사람에게만 메시지를 보낼 수 있어요", "You can only message people you follow", "フォローしている人にだけメッセージを送れます", "只能给你关注的人发消息", "Solo puedes enviar mensajes a quienes sigues");
        return R0926LocalizedText.Say("메시지를 보내지 못했어요. 다시 보내 주세요", "Message not sent. Please try again", "メッセージを送れませんでした。もう一度送ってください", "消息未发送，请重试", "No se envió el mensaje. Inténtalo de nuevo");
    }

    /// <summary>
    /// 외부에서 메시지 전송 (ChatPanelManager 등에서 사용)
    /// </summary>
    /// <param name="recipientId">수신자 ID</param>
    /// <param name="content">메시지 내용</param>
    /// <param name="callback">전송 결과 콜백 (성공/실패)</param>
    public void SendMessageToUser(string recipientId, string content, System.Action<bool> callback = null)
    {
        StartCoroutine(SendMessageWithCallbackCoroutine(recipientId, content, callback));
    }

    private IEnumerator SendMessageWithCallbackCoroutine(string recipientId, string content, System.Action<bool> callback)
    {
        if (!CheckLogin())
        {
            callback?.Invoke(false);
            yield break;
        }

        string userId = LoginManager.Instance.CurrentUser.id;

        var postData = new DMSendRequest
        {
            sender_id = userId,
            recipient_id = recipientId,
            content = content
        };

        string json = JsonUtility.ToJson(postData);

        using (UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.DM_SEND), "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(request);
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            bool success = request.result == UnityWebRequest.Result.Success;
            callback?.Invoke(success);
        }
    }

    private IEnumerator MarkMessagesAsRead(string senderId)
    {
        if (!CheckLogin()) yield break;

        string userId = LoginManager.Instance.CurrentUser.id;

        var postData = new DMReadAllRequest
        {
            user_id = userId,
            sender_id = senderId
        };

        string json = JsonUtility.ToJson(postData);

        using (UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.DM_READ_ALL), "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(request);
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 서버 읽음 처리 완료 → 로컬 강제 0 해제
                recentlyMarkedReadUserIds.Remove(senderId);

                // 서버에서 최신 안읽음 카운트 다시 조회
                yield return StartCoroutine(FetchUnreadCount());
            }
        }
    }

    #endregion

    #region Search

#if UNITY_EDITOR
    public static string EditorBase;   // 플레이 시험 — 아이디 검색·팔로우·대화를 내 PC 시험 서버로 (운영 서버에 시험 아이디로 묻지 않게)
    public static string SearchBase => string.IsNullOrEmpty(EditorBase) ? ApiConfig.MAIN_SERVER : EditorBase;
    private static string Api(string url) => string.IsNullOrEmpty(EditorBase) ? url : EditorBase + url.Substring(ApiConfig.MAIN_SERVER.Length);
#else
    public static string SearchBase => ApiConfig.MAIN_SERVER;
    private static string Api(string url) => url;
#endif

    /// <summary>지역 알림을 반경 안 기기에만 보이게 서버에 알려 줄 위치 — 소수 셋째 자리(약 100m)로 뭉갠다. 위치를 못 쓰면 null (서버가 전부 준다)</summary>
    public static string RoughSpot()
    {
        if (Input.location.status != LocationServiceStatus.Running) return null;
        var d = Input.location.lastData;
        return d.latitude == 0f && d.longitude == 0f ? null : RoughSpot(d.latitude, d.longitude);
    }

    public static string RoughSpot(double lat, double lon)
    {
        var ci = System.Globalization.CultureInfo.InvariantCulture;   // 기기 언어가 소수점을 쉼표로 써도 점으로
        return "lat=" + lat.ToString("0.000", ci) + "&lon=" + lon.ToString("0.000", ci);
    }

    private bool isSearchMode = false;
    private bool isServerSearchActive = false; // 서버 검색 결과 표시 중
    private Coroutine serverSearchCoroutine;

    // 검색 결과가 떠 있는 동안 — 새 메시지·알림이 와도 목록을 다시 그리지 않는다 (받은 것은 목록 데이터에만 두고, 검색을 끝내면 그린다).
    // 예전엔 아이디 검색 중 메시지가 오면 결과가 대화 목록으로 바뀌어 버렸다
    private bool ShowingSearch => isServerSearchActive || (isSearchMode && searchInput != null && !string.IsNullOrEmpty(searchInput.text));

    /// <summary>
    /// 검색 버튼 클릭
    /// - 돋보기 상태 + 텍스트 있음 → 서버 검색 실행 + X 아이콘 전환
    /// - 돋보기 상태 + 텍스트 없음 → InputField 포커스
    /// - X 상태 → 검색 취소 + 대화 목록 복원 + 돋보기 전환
    /// </summary>
    private void OnSearchButtonClicked()
    {
        if (isServerSearchActive)
        {
            // X 상태 → 검색 취소
            ExitSearchMode();
            return;
        }

        if (searchInput != null && !string.IsNullOrEmpty(searchInput.text))
        {
            // 돋보기 상태 + 텍스트 있음 → 서버 검색 실행
            if (serverSearchCoroutine != null)
            {
                StopCoroutine(serverSearchCoroutine);
                serverSearchCoroutine = null;
            }
            serverSearchCoroutine = StartCoroutine(SearchUsersFromServer(searchInput.text));
            UpdateSearchButtonIcon(true);
        }
        else
        {
            // 텍스트 없음 → InputField에 포커스
            EnterSearchMode();
        }
    }

    /// <summary>
    /// 검색 모드 진입 - InputField 표시/포커스 + X 아이콘
    /// </summary>
    private void EnterSearchMode()
    {
        isSearchMode = true;
        UpdateSearchButtonIcon(true);

        if (searchInput != null)
        {
            searchInput.ActivateInputField();
            searchInput.Select();
        }
    }

    /// <summary>
    /// 검색 모드 종료 - 대화 목록 복원 + 검색 아이콘
    /// </summary>
    private void ExitSearchMode()
    {
        ClearSearchInput();
        UpdateSearchButtonIcon(false);
    }

    /// <summary>
    /// 검색 버튼 아이콘 전환 (검색 아이콘 ↔ X 아이콘)
    /// </summary>
    private void UpdateSearchButtonIcon(bool showCloseIcon)
    {
        if (searchOpenIcon != null)
            searchOpenIcon.SetActive(!showCloseIcon);
        if (searchCloseIcon != null)
            searchCloseIcon.SetActive(showCloseIcon);
    }

    /// <summary>
    /// 검색 초기화 및 대화 목록 복원
    /// </summary>
    private void ClearSearchInput()
    {
        isServerSearchActive = false;

        if (serverSearchCoroutine != null)
        {
            StopCoroutine(serverSearchCoroutine);
            serverSearchCoroutine = null;
        }

        // searchInput.text 변경 시 onValueChanged가 트리거되므로 플래그로 보호
        if (searchInput != null && !string.IsNullOrEmpty(searchInput.text))
        {
            isSearchMode = false; // onValueChanged에서 RestoreConversationList 호출 방지
            searchInput.text = ""; // 이 시점에 onValueChanged("") 호출됨 → isSearchMode=false이므로 무시
        }

        if (isSearchMode)
        {
            isSearchMode = false;
            RestoreConversationList();
        }
        else
        {
            // isSearchMode가 이미 false여도 목록이 비었을 수 있으므로 복원
            RestoreConversationList();
        }
    }

    /// <summary>
    /// 캐시된 대화 목록을 다시 렌더링 (서버 재요청 없이)
    /// </summary>
    private void RestoreConversationList()
    {
        ClearContent(conversationListContent);
        RenderConversationList();   // 예전엔 여기서만 겹친 줄을 거르지 않아 같은 대화가 두 번 보이기도 했다
        ForceLayoutUpdate();
    }

    /// <summary>
    /// 입력 중 실시간 필터링 (대화 목록에서 매칭되는 아이디만 표시)
    /// </summary>
    private void OnSearchInputChanged(string text)
    {
        // 서버 검색 결과가 표시 중이면 실시간 필터링 무시
        if (isServerSearchActive) return;

        if (string.IsNullOrEmpty(text))
        {
            if (isSearchMode)
            {
                isSearchMode = false;
                UpdateSearchButtonIcon(false);
                RestoreConversationList();
            }
            return;
        }

        isSearchMode = true;
        string query = text.ToLower();

        ClearContent(conversationListContent);

        int matchCount = 0;
        foreach (var conv in ListRows())
        {
            if (conv.username != null && conv.username.ToLower().Contains(query))
            {
                CreateConversationItem(conv);
                matchCount++;
            }
        }

        if (matchCount == 0)
        {
            ShowEmptyState(conversationListContent, GetLocalizedFilterEmptyMessage(), true);
        }

        ForceLayoutUpdate();
    }

    /// <summary>
    /// Enter/Submit 시 서버 검색 (전체 유저 대상)
    /// onEndEdit은 포커스 손실 시에도 호출되므로 실제 Submit인지 확인
    /// </summary>
    private void OnSearchSubmit(string query)
    {
        if (searchInput != null && searchInput.wasCanceled)
            return;

        query = query?.Trim();
        if (string.IsNullOrEmpty(query))
            return;

        if (serverSearchCoroutine != null)
        {
            StopCoroutine(serverSearchCoroutine);
            serverSearchCoroutine = null;
        }

        serverSearchCoroutine = StartCoroutine(SearchUsersFromServer(query));
    }

    /// <summary>
    /// 서버에서 유저 검색 (팔로잉 여부 무관, 전체 유저 대상)
    /// </summary>
    private IEnumerator SearchUsersFromServer(string query)
    {
        if (!CheckLogin()) yield break;

        isSearchMode = true;
        isServerSearchActive = true;
        UpdateSearchButtonIcon(true);
        ClearContent(conversationListContent);

        string userId = LoginManager.Instance.CurrentUser.id;
        string url = $"{SearchBase}/api/users/search?q={UnityWebRequest.EscapeURL(query)}&user_id={userId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            LoginManager.ApplyAuth(request);   // 서버가 '나'를 토큰으로 안다 — 나를 차단한 사람을 빼고 팔로우 관계를 준다
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                string responseText = request.downloadHandler.text;

                var response = JsonUtility.FromJson<UserSearchResponse>(responseText);

                int displayCount = 0;
                if (response != null && response.users != null)
                {
                    foreach (var user in response.users)
                    {
                        CreateSearchResultItem(user, response.relations);
                        displayCount++;
                    }
                }

                if (displayCount == 0)
                {
                    ShowEmptyState(conversationListContent, GetLocalizedSearchEmptyMessage(), true);
                }
            }
            else
            {
                Debug.LogWarning($"[MessagePanel] 검색 실패: {request.error} / URL: {url}");
                ShowEmptyState(conversationListContent, GetLocalizedSearchEmptyMessage(), true);
            }
        }

        ForceLayoutUpdate();
        serverSearchCoroutine = null;
    }

    /// <summary>
    /// 서버 검색 결과를 대화 목록과 동일한 프리팹으로 표시
    /// 아바타 → 그 사람 프로필 · 오른쪽 끝 팔로우 알약 · 줄의 나머지 → 대화 시작 (2026-10-18 대표님: 대화가 없는 사람도 아이디로 찾아 팔로우)
    /// </summary>
    private void CreateSearchResultItem(SearchedUser user, bool relations)
    {
        if (conversationItemPrefab == null || conversationListContent == null) return;

        GameObject item = Instantiate(conversationItemPrefab, conversationListContent);
        SetLayerRecursively(item, 5);

        if (!item.activeSelf)
            item.SetActive(true);

        LayoutElement itemLE = item.GetComponent<LayoutElement>();
        if (itemLE == null)
        {
            itemLE = item.AddComponent<LayoutElement>();
            itemLE.minHeight = conversationItemHeight;
            itemLE.preferredHeight = conversationItemHeight;
        }

        // 사용자명
        Text usernameText = item.transform.Find("Content/UsernameText")?.GetComponent<Text>();
        if (usernameText != null)
        {
            usernameText.text = user.username;
            R0926ChatTitle.Row(usernameText, R0926ChatTitle.Official(user.id));
        }

        // 미리보기 — 팔로잉 상태 표시
        Text previewText = item.transform.Find("Content/PreviewText")?.GetComponent<Text>();
        if (previewText != null)
        {
            if (user.is_following)
            {
                previewText.text = GetLocalizedText("tap_to_chat");
            }
            else
            {
                previewText.text = GetLocalizedText("tap_to_follow_and_chat");
            }
            previewText.color = new Color(previewText.color.r, previewText.color.g, previewText.color.b, 0.5f);
        }

        // 시간 숨김
        Text timeText = item.transform.Find("Content/TimeText")?.GetComponent<Text>();
        if (timeText != null)
            timeText.text = "";

        // 안읽음 배지 숨김
        GameObject unreadBadge = item.transform.Find("Content/UnreadBadge")?.gameObject;
        if (unreadBadge != null)
            unreadBadge.SetActive(false);

        // 아바타 — 누르면 그 사람 프로필
        Transform avatarTransform = item.transform.Find("Content/Avatar");
        Transform pill = item.transform.Find("Content/" + R0926FollowPill.Name);
        PaintAvatarRing(item, null);   // 검색 결과는 공개 범위를 모른다 — 옅은 흰 테 (사진 가장자리만 매끈하게)
        if (avatarTransform != null)
        {
            ProfileManager.LoadAvatarWithMaskAsync(user.id, user.avatar_url, avatarTransform, user.username);
            Button avatarBtn = avatarTransform.GetComponent<Button>();
            if (avatarBtn == null)
                avatarBtn = avatarTransform.gameObject.AddComponent<Button>();
            avatarBtn.transition = Selectable.Transition.None;
            if (avatarTransform.GetComponent<UITouchForwarder>() == null)
                avatarTransform.gameObject.AddComponent<UITouchForwarder>();
            avatarBtn.onClick.RemoveAllListeners();
            avatarBtn.onClick.AddListener(() => OpenProfileFromSearch(user, pill));
        }

        // 오른쪽 끝 팔로우 알약 — 서버가 관계를 알려 줄 때만 (예전 서버면 감춘다) · 내가 차단한 사람은 없음
        if (pill != null)
        {
            bool showPill = relations && !user.blocked_by_me;
            pill.gameObject.SetActive(showPill);
            if (showPill)
            {
                R0926FollowPill.Paint(pill, user.is_following, user.follows_me);
                Button pillBtn = pill.GetComponent<Button>();
                if (pillBtn != null)
                {
                    pillBtn.onClick.RemoveAllListeners();
                    pillBtn.onClick.AddListener(() => OnSearchPillClicked(user, pill));
                }
                if (previewText != null)   // 미리보기 글이 알약 밑으로 들어가지 않게
                {
                    var pr = (RectTransform)pill;
                    previewText.rectTransform.offsetMax = new Vector2(pr.anchoredPosition.x - pr.sizeDelta.x - 24f, previewText.rectTransform.offsetMax.y);
                }
            }
        }

        // 클릭 이벤트
        Transform contentArea = item.transform.Find("Content");
        if (contentArea != null)
        {
            Button btn = contentArea.GetComponent<Button>();
            if (btn == null)
                btn = contentArea.gameObject.AddComponent<Button>();

            if (contentArea.GetComponent<UITouchForwarder>() == null)
                contentArea.gameObject.AddComponent<UITouchForwarder>();

            btn.onClick.RemoveAllListeners();
            btn.onClick.AddListener(() =>
            {
                OpenChatRoom(user.id, user.username, user.avatar_url);
            });
        }
    }

    // 팔로우 → 바로 팔로우 · 팔로잉 → 프로필 (취소는 프로필에서 — 목록에서 잘못 눌러 끊기지 않게)
    private void OnSearchPillClicked(SearchedUser user, Transform pill)
    {
        if (user.is_following) { OpenProfileFromSearch(user, pill); return; }
        StartCoroutine(FollowFromSearch(user, pill));
    }

    private IEnumerator FollowFromSearch(SearchedUser user, Transform pill)
    {
        string myId = LoginManager.Instance?.CurrentUser?.id;
        if (string.IsNullOrEmpty(myId) || pill == null) yield break;
        Button btn = pill.GetComponent<Button>();
        if (btn != null) btn.interactable = false;   // 보내는 동안 다시 눌리지 않게

        string json = $"{{\"follower_id\":\"{myId}\",\"following_id\":\"{user.id}\"}}";
        using (UnityWebRequest request = new UnityWebRequest(SearchBase + "/api/follow", "POST"))
        {
            request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();

            if (pill == null) yield break;
            if (btn != null) btn.interactable = true;
            if (request.result == UnityWebRequest.Result.Success)
            {
                user.is_following = true;
                R0926FollowPill.Paint(pill, true, user.follows_me);
            }
            else if (ToastManager.Instance != null)
            {
                ToastManager.Instance.ShowWarning(request.responseCode == 403
                    ? R0926LocalizedText.Say("팔로우할 수 없는 상대예요", "You can't follow this user", "このユーザーはフォローできません", "无法关注此用户", "No puedes seguir a este usuario")
                    : R0926LocalizedText.Say("잠시 후 다시 해 주세요", "Please try again in a moment", "しばらくしてからもう一度お試しください", "请稍后再试", "Inténtalo de nuevo en un momento"));
            }
        }
    }

    // 검색 줄 아바타 → 그 사람 프로필. 프로필은 메세지 창보다 아래 층이라, 프로필이 뜬 뒤에 창을 숨기고
    // 프로필을 닫으면 검색 결과 그대로 돌아온다 (프로필에서 팔로우·취소했으면 그 줄 알약도 맞춘다)
    private void OpenProfileFromSearch(SearchedUser user, Transform pill)
    {
        var pm = ProfileManager.Instance;
        if (pm == null || user == null || string.IsNullOrEmpty(user.id)) return;
        pm.ShowProfile(user.id, shown =>
        {
            if (!shown)
            {
                if (ToastManager.Instance != null)
                    ToastManager.Instance.ShowWarning(R0926LocalizedText.Say("프로필을 불러오지 못했어요", "Couldn't load the profile", "プロフィールを読み込めませんでした", "无法加载个人资料", "No se pudo cargar el perfil"));
                return;
            }
            if (messagePanel != null) messagePanel.SetActive(false);
            pm.SetOnCloseCallback(() =>
            {
                if (messagePanel != null) messagePanel.SetActive(true);
                if (pill != null && pill.gameObject.activeSelf) StartCoroutine(RecheckSearchFollow(user, pill));
            });
        });
    }

    private IEnumerator RecheckSearchFollow(SearchedUser user, Transform pill)
    {
        string myId = LoginManager.Instance?.CurrentUser?.id;
        if (string.IsNullOrEmpty(myId)) yield break;
        string url = $"{SearchBase}/api/is_following?follower_id={myId}&following_id={user.id}";
        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();
            if (pill == null || request.result != UnityWebRequest.Result.Success) yield break;
            var res = JsonUtility.FromJson<IsFollowingResponse>(request.downloadHandler.text);
            if (res == null) yield break;
            user.is_following = res.is_following;
            R0926FollowPill.Paint(pill, user.is_following, user.follows_me);
        }
    }

    private string GetLocalizedText(string key)
    {
        switch (key)
        {
            case "tap_to_chat":
            case "tap_to_follow_and_chat":
                switch (AppLanguage.AsSystemLanguage())
                {
                    case SystemLanguage.Korean: return "탭하여 대화 시작";
                    case SystemLanguage.Japanese: return "タップして会話を開始";
                    case SystemLanguage.Chinese:
                    case SystemLanguage.ChineseSimplified:
                    case SystemLanguage.ChineseTraditional: return "点击开始聊天";
                    case SystemLanguage.Spanish: return "Toca para iniciar chat";
                    default: return "Tap to start chat";
                }
            default:
                return key;
        }
    }

    /// <summary>
    /// 필터 결과 없음 메시지
    /// </summary>
    private string GetLocalizedFilterEmptyMessage()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "일치하는 대화가 없습니다.";
            case SystemLanguage.Japanese:
                return "一致する会話がありません。";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return "没有匹配的对话。";
            case SystemLanguage.Spanish:
                return "No hay conversaciones coincidentes.";
            default:
                return "No matching conversations.";
        }
    }

    /// <summary>
    /// 서버 검색 결과 없음 메시지
    /// </summary>
    private string GetLocalizedSearchEmptyMessage()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "검색 결과가 없습니다.";
            case SystemLanguage.Japanese:
                return "検索結果がありません。";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return "未找到搜索结果。";
            case SystemLanguage.Spanish:
                return "No se encontraron resultados.";
            default:
                return "No results found.";
        }
    }

    /// <summary>
    /// 검색 입력 placeholder 다국어
    /// </summary>
    private string GetLocalizedSearchPlaceholder()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "아이디 검색...";
            case SystemLanguage.Japanese:
                return "ID検索...";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return "搜索ID...";
            case SystemLanguage.Spanish:
                return "Buscar ID...";
            default:
                return "Search ID...";
        }
    }

    #endregion

    #region Like Message

    private IEnumerator LikeMessageCoroutine(int messageId, RectTransform messageRect, bool setLiked)
    {
        if (!CheckLogin()) yield break;

        string userId = LoginManager.Instance.CurrentUser.id;
        string url = Api($"{ApiConfig.MAIN_SERVER}/api/dm/{messageId}/like");

        var postData = new LikeRequest { user_id = userId, set_liked = setLiked };
        string json = JsonUtility.ToJson(postData);

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(request);
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                if (setLiked)
                {
                    // 하트 애니메이션 표시 (좋아요 할 때만)
                    ShowHeartAnimation(messageRect);

                    // 하트 아이콘 영구 표시
                    ShowPersistentHeart(messageRect, messageId);
                }
                else
                {
                    // 좋아요 취소 시 하트 아이콘 숨김
                    HidePersistentHeart(messageRect);
                }

                // 햅틱 피드백
                if (UIFeedbackManager.Instance != null)
                    UIFeedbackManager.Instance.TriggerLightHaptic();
            }
        }
    }

    private IEnumerator ToggleLikeCoroutine(int messageId, bool setLiked, HeartLikeButtonHandler handler)
    {
        if (!CheckLogin())
        {
            handler?.OnRequestComplete();
            yield break;
        }

        string userId = LoginManager.Instance.CurrentUser.id;
        string url = Api($"{ApiConfig.MAIN_SERVER}/api/dm/{messageId}/like");

        var postData = new LikeRequest { user_id = userId, set_liked = setLiked };
        string json = JsonUtility.ToJson(postData);

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(request);
            request.SetRequestHeader("Content-Type", "application/json");

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                // 핸들러 상태 업데이트
                handler?.UpdateLikedState(setLiked);

                // 하트 아이콘 표시/숨김
                Transform heartIcon = handler?.transform.parent?.Find("HeartIcon");
                if (heartIcon != null)
                {
                    heartIcon.gameObject.SetActive(setLiked);
                }
            }

            handler?.OnRequestComplete();
        }
    }

    private void ShowPersistentHeart(RectTransform messageRect, int messageId)
    {
        if (messageRect == null) return;

        // 기존 HeartIcon 찾기 또는 생성
        Transform existingHeart = messageRect.Find("HeartIcon");
        if (existingHeart != null)
        {
            existingHeart.gameObject.SetActive(true);
            return;
        }

        // 새 하트 아이콘 생성
        GameObject heartObj = new GameObject("HeartIcon");
        heartObj.transform.SetParent(messageRect, false);

        RectTransform heartRect = heartObj.AddComponent<RectTransform>();
        heartRect.anchorMin = new Vector2(1, 0);
        heartRect.anchorMax = new Vector2(1, 0);
        heartRect.pivot = new Vector2(1, 0);
        heartRect.sizeDelta = heartIconSize; // Inspector에서 조절 가능
        heartRect.anchoredPosition = new Vector2(-5, 5);

        Image heartImg = heartObj.AddComponent<Image>();
        heartImg.color = heartColor;

        // 하트 아이콘 버튼 핸들러 추가
        HeartLikeButtonHandler handler = heartObj.AddComponent<HeartLikeButtonHandler>();
        handler.Initialize(messageId, true, (msgId, newLiked) =>
        {
            ToggleLikeMessage(msgId, newLiked, handler);
        });
    }

    private void HidePersistentHeart(RectTransform messageRect)
    {
        if (messageRect == null) return;

        Transform existingHeart = messageRect.Find("HeartIcon");
        if (existingHeart != null)
        {
            existingHeart.gameObject.SetActive(false);
        }
    }

    private void ShowHeartAnimation(RectTransform targetRect)
    {
        if (heartAnimationPrefab == null || targetRect == null) return;

        GameObject heart = Instantiate(heartAnimationPrefab, targetRect);
        RectTransform heartRect = heart.GetComponent<RectTransform>();

        // 우측 하단에 배치
        heartRect.anchorMin = new Vector2(1, 0);
        heartRect.anchorMax = new Vector2(1, 0);
        heartRect.pivot = new Vector2(1, 0);
        heartRect.anchoredPosition = new Vector2(-5, 5);

        // 색상 설정
        Image heartImg = heart.GetComponent<Image>();
        if (heartImg != null)
            heartImg.color = heartColor;

        // 애니메이션 후 제거
        StartCoroutine(HeartAnimationCoroutine(heart));
    }

    private IEnumerator HeartAnimationCoroutine(GameObject heart)
    {
        if (heart == null) yield break;

        // 스케일 애니메이션
        Vector3 startScale = Vector3.zero;
        Vector3 endScale = Vector3.one;
        float duration = 0.3f;
        float elapsed = 0f;

        Transform heartTransform = heart.transform;
        heartTransform.localScale = startScale;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / duration;
            // Elastic ease out
            float p = 0.4f;
            heartTransform.localScale = Vector3.Lerp(startScale, endScale,
                Mathf.Pow(2, -10 * t) * Mathf.Sin((t - p / 4) * (2 * Mathf.PI) / p) + 1);
            yield return null;
        }

        heartTransform.localScale = endScale;

        // 잠시 유지
        yield return new WaitForSeconds(1f);

        // 페이드 아웃
        Image img = heart.GetComponent<Image>();
        if (img != null)
        {
            Color startColor = img.color;
            Color endColor = new Color(startColor.r, startColor.g, startColor.b, 0f);
            elapsed = 0f;
            duration = 0.3f;

            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                img.color = Color.Lerp(startColor, endColor, elapsed / duration);
                yield return null;
            }
        }

        Destroy(heart);
    }

    #endregion

    #region Helpers

    private bool CheckLogin()
    {
        if (LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn)
            return true;

        // 로그인 안 되어있으면 로그인 유도 팝업 표시
        if (LoginManager.Instance != null)
            LoginManager.Instance.ShowLoginRequirementPopup();
        return false;
    }

    private void HideAllPanels()
    {
        if (messagePanel != null) messagePanel.SetActive(false);
        if (chatRoomPanel != null) chatRoomPanel.SetActive(false);
        if (searchResultPanel != null) searchResultPanel.SetActive(false);
    }

    private void ClearContent(Transform content)
    {
        if (content == null) return;

        // 자식 목록을 먼저 수집 (반복 중 수정 방지)
        var children = new System.Collections.Generic.List<GameObject>();
        foreach (Transform child in content)
            children.Add(child.gameObject);

        foreach (var child in children)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
                DestroyImmediate(child);
            else
                Destroy(child);
#else
            Destroy(child);
#endif
        }
    }

    /// <summary>
    /// 모든 대화 목록 및 데이터 초기화 (빈 상태 테스트용)
    /// </summary>
    public void ClearAllConversations()
    {
        conversations.Clear();
        adminBroadcasts.Clear();
        woopangNotes.Clear();
        woopangConv = null;
        woopangServerUnread = 0;

        if (conversationListContent != null)
            ClearContent(conversationListContent);

        // 빈 상태 표시
        ShowEmptyState(conversationListContent, GetLocalizedEmptyInboxMessage(), true);
    }

    /// <summary>
    /// chatRoomPanel 활성화 시 CloseButton 등 자식 오브젝트도 함께 활성화
    /// </summary>
    private void ActivateChatRoomPanel()
    {
        if (chatRoomPanel == null) return;
        chatRoomPanel.SetActive(true);

        // 직속 자식 오브젝트 모두 활성화 (씬에서 개별 비활성된 경우 대비)
        // 신고 사유 시트는 빼고 — '···' › 신고하기가 열 때만 뜬다 (12-05: 같이 켜져 대화방을 열 때마다 시트가 입력줄을 덮고 있었다)
        foreach (Transform child in chatRoomPanel.transform)
        {
            if (!child.gameObject.activeSelf && child.GetComponent<R0926ChatReportSheet>() == null)
            {
                child.gameObject.SetActive(true);
            }
        }

        // chatRoomBackButton 연결 확인 및 활성화
        if (chatRoomBackButton != null)
        {
            chatRoomBackButton.gameObject.SetActive(true);
        }
        else
        {
            // 비활성 자식도 포함하여 CloseButton 검색
            string[] closeBtnNames = { "CloseButton", "BackButton", "Close_Button", "Back_Button" };
            Transform[] allChildren = chatRoomPanel.GetComponentsInChildren<Transform>(true);
            foreach (Transform child in allChildren)
            {
                foreach (string btnName in closeBtnNames)
                {
                    if (child.name == btnName)
                    {
                        child.gameObject.SetActive(true);
                        chatRoomBackButton = child.GetComponent<Button>();
                        if (chatRoomBackButton == null)
                            chatRoomBackButton = child.gameObject.AddComponent<Button>();
                        chatRoomBackButton.onClick.RemoveAllListeners();
                        chatRoomBackButton.onClick.AddListener(CloseChatRoom);
                        return;
                    }
                }
            }
        }
    }

    // 말풍선 칸 보이기 (0 숨김 · 1 보임) — 나타나는 중이면 멈추고 그 값으로
    private void ChatContentAlpha(float a)
    {
        if (chatMessageContent == null) return;
        if (chatContentGroup == null && !chatMessageContent.TryGetComponent(out chatContentGroup))
            chatContentGroup = chatMessageContent.gameObject.AddComponent<CanvasGroup>();
        if (chatRevealCo != null) { StopCoroutine(chatRevealCo); chatRevealCo = null; }
        chatContentGroup.alpha = a;
    }

    // 맨 아래에 자리 잡았다 — 살짝 나타난다
    private void RevealChatContent()
    {
        if (chatContentGroup == null || chatContentGroup.alpha >= 1f) return;
        if (chatRevealCo != null) StopCoroutine(chatRevealCo);
        chatRevealCo = StartCoroutine(FadeInChatContent());
    }

    private IEnumerator FadeInChatContent()
    {
        float from = chatContentGroup.alpha;
        for (float t = 0f; t < ChatRevealTime; t += Time.unscaledDeltaTime)
        {
            chatContentGroup.alpha = Mathf.Lerp(from, 1f, t / ChatRevealTime);
            yield return null;
        }
        chatContentGroup.alpha = 1f;
        chatRevealCo = null;
    }

    private void ScrollToBottom()
    {
        if (chatMessageContent == null) return;

        Canvas.ForceUpdateCanvases();

        ScrollRect scrollRect = chatMessageContent.GetComponentInParent<ScrollRect>();
        if (scrollRect != null)
            scrollRect.normalizedPosition = Vector2.zero;
    }

    private void ScrollToTop()
    {
        if (chatMessageContent == null) return;

        Canvas.ForceUpdateCanvases();

        ScrollRect scrollRect = chatMessageContent.GetComponentInParent<ScrollRect>();
        if (scrollRect != null)
            scrollRect.normalizedPosition = Vector2.one;
    }

    /// <summary>
    /// 빈 상태 UI 표시/숨김
    /// </summary>
    private void ShowEmptyState(Transform parent, string message, bool show)
    {
        // 기존 빈 상태 UI 제거
        if (emptyStateObject != null)
        {
            Destroy(emptyStateObject);
            emptyStateObject = null;
        }

        if (!show || parent == null) return;

        // 컨테이너 (LayoutGroup 자식으로 들어감)
        emptyStateObject = new GameObject("EmptyState");
        emptyStateObject.transform.SetParent(parent, false);

        RectTransform containerRect = emptyStateObject.AddComponent<RectTransform>();
        containerRect.anchorMin = new Vector2(0, 1);
        containerRect.anchorMax = new Vector2(1, 1);
        containerRect.pivot = new Vector2(0.5f, 1f);
        containerRect.sizeDelta = new Vector2(0, 200f);

        LayoutElement containerLe = emptyStateObject.AddComponent<LayoutElement>();
        containerLe.preferredHeight = 200f;
        containerLe.flexibleWidth = 1f;

        // 상단 여백용 spacer
        GameObject spacer = new GameObject("Spacer");
        spacer.transform.SetParent(emptyStateObject.transform, false);
        RectTransform spacerRect = spacer.AddComponent<RectTransform>();
        spacerRect.anchorMin = new Vector2(0, 1);
        spacerRect.anchorMax = new Vector2(1, 1);
        spacerRect.pivot = new Vector2(0.5f, 1f);
        spacerRect.anchoredPosition = Vector2.zero;
        spacerRect.sizeDelta = new Vector2(0, 100f);

        // 텍스트 (spacer 아래에 배치)
        GameObject textObj = new GameObject("EmptyText");
        textObj.transform.SetParent(emptyStateObject.transform, false);
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0, 1);
        textRect.anchorMax = new Vector2(1, 1);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = new Vector2(0, -100f);
        textRect.sizeDelta = new Vector2(-40, 80f);

        Text emptyText = textObj.AddComponent<Text>();
        emptyText.text = message;

        // AppleSDGothicNeoM 폰트 사용
        if (chatFont != null)
            emptyText.font = chatFont;
        else
            emptyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        emptyText.fontSize = emptyStateFontSize;
        emptyText.color = emptyStateTextColor;
        emptyText.alignment = TextAnchor.MiddleCenter;
        emptyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        emptyText.verticalOverflow = VerticalWrapMode.Overflow;
        emptyText.lineSpacing = 1.2f;
    }

    /// <summary>
    /// 다국어 빈 대화목록 메시지 가져오기
    /// </summary>
    private string GetLocalizedEmptyInboxMessage()
    {
        if (LocalizationManager.Instance != null)
        {
            string localizedMsg = LocalizationManager.Instance.GetText("empty_inbox_message");
            if (!string.IsNullOrEmpty(localizedMsg) && localizedMsg != "empty_inbox_message")
            {
                return localizedMsg;
            }
        }
        return R0926LocalizedText.Say(emptyInboxMessage, "No conversations yet.\nFollow friends nearby\nto start chatting\u2665",
            "まだ会話がありません。\n近くの友達をフォローして\n会話を始めましょう\u2665", "还没有对话。\n关注附近的朋友\n开始聊天吧\u2665",
            "Aún no hay conversaciones.\nSigue a amigos cercanos\npara empezar a chatear\u2665"); // fallback
    }

    /// <summary>
    /// 채팅방 빈 상태 UI 표시/숨김
    /// </summary>
    private void ShowChatEmptyState(bool show)
    {
        // 기존 빈 상태 UI 제거
        if (chatEmptyStateObject != null)
        {
            Destroy(chatEmptyStateObject);
            chatEmptyStateObject = null;
        }

        if (!show || chatMessageContent == null) return;

        // 다국어 메시지 가져오기
        string message = R0926LocalizedText.Say(emptyChatMessage, "No messages yet.\nSend your first message!",
            "まだメッセージがありません。\n最初のメッセージを送ってみましょう！", "暂无消息。\n发送您的第一条消息吧！", "Aún no hay mensajes.\n¡Envía tu primer mensaje!");
        if (LocalizationManager.Instance != null)
        {
            string localizedMsg = LocalizationManager.Instance.GetText("empty_chat_message");
            if (!string.IsNullOrEmpty(localizedMsg) && localizedMsg != "empty_chat_message")
                message = localizedMsg;
        }

        // 빈 상태 UI 생성
        chatEmptyStateObject = new GameObject("ChatEmptyState");
        chatEmptyStateObject.transform.SetParent(chatMessageContent, false);

        RectTransform rect = chatEmptyStateObject.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0, 0.5f);
        rect.anchorMax = new Vector2(1, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0, 50);
        rect.sizeDelta = new Vector2(-40, 120);

        Text emptyText = chatEmptyStateObject.AddComponent<Text>();
        emptyText.text = message;

        // AppleSDGothicNeoM 폰트 사용
        if (chatFont != null)
            emptyText.font = chatFont;
        else
            emptyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        emptyText.fontSize = emptyStateFontSize; // Inspector에서 조절 가능
        emptyText.color = emptyStateTextColor;   // Inspector에서 조절 가능
        emptyText.alignment = TextAnchor.MiddleCenter;
        emptyText.horizontalOverflow = HorizontalWrapMode.Wrap;
        emptyText.verticalOverflow = VerticalWrapMode.Overflow;
    }

    /// <summary>
    /// 아바타를 원형 마스크 구조로 설정하고 이미지를 로드할 Image 컴포넌트 반환
    /// FullProfilePanel 패턴 준수: AvatarMask(Mask+Knob) → AvatarImage(실제 이미지)
    /// </summary>
    private Image SetupCircularAvatarStructure(Transform avatarContainer)
    {
        if (avatarContainer == null) return null;

        // 1. 컨테이너 Image (프리팹에 없으면만 추가)
        Image containerImage = avatarContainer.GetComponent<Image>();
        bool containerImageWasNull = containerImage == null;
        if (containerImageWasNull)
        {
            containerImage = avatarContainer.gameObject.AddComponent<Image>();
            containerImage.sprite = ProfileManager.AvatarCircle != null ? ProfileManager.AvatarCircle : Resources.GetBuiltinResource<Sprite>("UI/Skin/Knob.psd");   // 큰 원 그림 (12-07)
            containerImage.type = Image.Type.Simple;
            containerImage.preserveAspect = true;
        }

        // 2. Mask 컴포넌트 추가 (없으면)
        Mask mask = avatarContainer.GetComponent<Mask>();
        if (mask == null)
        {
            mask = avatarContainer.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;
        }

        // 3. 자식 AvatarImage 찾기 또는 생성
        Transform avatarImageTransform = avatarContainer.Find("AvatarImage");
        if (avatarImageTransform == null)
        {
            // 프리팹에 AvatarImage 없으면 새로 생성
            GameObject avatarImageObj = new GameObject("AvatarImage");
            avatarImageObj.transform.SetParent(avatarContainer, false);
            avatarImageObj.layer = 5; // UI Layer

            RectTransform avatarImageRect = avatarImageObj.AddComponent<RectTransform>();
            avatarImageRect.anchorMin = Vector2.zero;
            avatarImageRect.anchorMax = Vector2.one;
            avatarImageRect.offsetMin = Vector2.zero;
            avatarImageRect.offsetMax = Vector2.zero;

            Image avatarImage = avatarImageObj.AddComponent<Image>();
            avatarImage.color = Color.white; // 투명하게 시작 (URL 로드 후 적용됨)
            avatarImage.raycastTarget = false;

            return avatarImage;
        }

        // 프리팹에 AvatarImage 있으면 그대로 반환 (색상/스프라이트 유지)
        Image existingImage = avatarImageTransform.GetComponent<Image>();
        if (existingImage == null)
        {
            existingImage = avatarImageTransform.gameObject.AddComponent<Image>();
            existingImage.raycastTarget = false;
        }

        return existingImage;
    }

    private IEnumerator LoadAvatar(string url, Image targetImage)
    {
        if (string.IsNullOrEmpty(url) || targetImage == null) yield break;

        string fullUrl = url.StartsWith("http") ? ApiConfig.Secure(url) : ApiConfig.MAIN_SERVER + "/" + url;

        using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(fullUrl))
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
                    targetImage.sprite = sprite;
                }
            }
        }
    }

    /// <summary>
    /// 아바타 URL이 없을 때 유저네임 기반 컬러 원형 아바타 텍스처 생성
    /// 실제 Texture2D → Sprite로 변환하여 기존 아바타 로드와 동일한 방식 적용
    /// </summary>
    private void SetDefaultAvatar(Transform avatarContainer, string username)
    {
        if (avatarContainer == null) return;

        // 기존 LoadAvatarWithMask와 동일한 원형 마스크 구조 설정
        Image targetImage = SetupCircularAvatarStructure(avatarContainer);
        if (targetImage == null) return;

        // 유저네임 기반 파스텔 컬러 텍스처 생성
        Texture2D tex = GenerateAvatarTexture(username, 128);
        Sprite sprite = Sprite.Create(tex,
            new Rect(0, 0, tex.width, tex.height),
            new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        targetImage.sprite = sprite;
        targetImage.color = Color.white;
    }

    /// <summary>
    /// 유저네임 기반 그라데이션 원형 아바타 텍스처 생성
    /// </summary>
    private Texture2D GenerateAvatarTexture(string username, int size)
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
                    // 대각선 그라데이션
                    float t = ((float)x + y) / (size * 2f);
                    Color c = Color.Lerp(color1, color2, t);

                    // 가장자리 안티앨리어싱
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

    /// <summary>
    /// 아바타를 원형 마스크 구조로 로드 (구조 설정 + 이미지 로드)
    /// </summary>
    private IEnumerator LoadAvatarWithMask(string url, Transform avatarContainer)
    {
        if (string.IsNullOrEmpty(url) || avatarContainer == null) yield break;

        // 원형 마스크 구조 설정 및 AvatarImage 가져오기
        Image targetImage = SetupCircularAvatarStructure(avatarContainer);
        if (targetImage == null) yield break;

        yield return LoadAvatar(url, targetImage);
    }

    private string GetRelativeTime(string dateStr)
    {
        if (string.IsNullOrEmpty(dateStr)) return "";
        if (!DateTime.TryParse(dateStr, out DateTime date)) return dateStr;

        return AppTimeText.Ago(date, DateTime.Now, 7);
    }

    private string GetShortTime(string dateStr)
    {
        if (string.IsNullOrEmpty(dateStr)) return "";
        if (!DateTime.TryParse(dateStr, out DateTime date)) return "";

        return AppTimeText.Clock(date);
    }

    /// <summary>
    /// 오브젝트와 모든 자식의 레이어를 재귀적으로 설정
    /// </summary>
    private void SetLayerRecursively(GameObject obj, int layer)
    {
        if (obj == null) return;
        obj.layer = layer;
        foreach (Transform child in obj.transform)
        {
            SetLayerRecursively(child.gameObject, layer);
        }
    }

    #endregion

    #region Polling (새 메시지 확인)

    private void StartPolling()
    {
        if (pollingCoroutine != null)
            StopCoroutine(pollingCoroutine);

        pollingCoroutine = StartCoroutine(PollForNewMessages());
    }

    private void StopPolling()
    {
        if (pollingCoroutine != null)
        {
            StopCoroutine(pollingCoroutine);
            pollingCoroutine = null;
        }
    }

    private IEnumerator PollForNewMessages()
    {
        while (true)
        {
            // 포그라운드/백그라운드에 따라 폴링 간격 조절
            float interval = isAppFocused ? pollIntervalForeground : pollIntervalBackground;
            yield return new WaitForSeconds(interval);

            if (LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn)
            {
                yield return FetchUnreadCount();
            }
        }
    }

    #endregion

    #region Unread Count (안읽음 카운트)

    private IEnumerator FetchUnreadCount()
    {
        if (LoginManager.Instance == null || !LoginManager.Instance.IsLoggedIn) yield break;

        string userId = LoginManager.Instance.CurrentUser.id;
        string url = Api($"{ApiConfig.DM_UNREAD_COUNT}?user_id={userId}");

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();
            ServerHealth.Report(request);   // 10초 주기 요청이라 서버 상태 판단에 같이 쓴다 (추가 요청 없음)

            if (request.result == UnityWebRequest.Result.Success)
            {
                var response = JsonUtility.FromJson<DMUnreadCountResponse>(request.downloadHandler.text);
                int previousCount = totalUnreadCount;
                totalUnreadCount = response.unread_count;
                UpdateUnreadUI();

                // 안읽음 수가 변경되었고, 메시지 패널이 열려있으면 대화 목록 갱신
                if (previousCount != totalUnreadCount && messagePanel != null && messagePanel.activeInHierarchy)
                {
                    yield return StartCoroutine(LoadConversationList());
                }
            }
        }
    }

    private void UpdateUnreadUI()
    {
        // DM 안읽음 + 위치 알림 안읽음 + 관리자 공지 안읽음 합산
        int locationUnread = GetUnreadLocationNotificationCount();
        int adminUnread = GetAdminBroadcastUnreadCount();
        int totalUnread = totalUnreadCount + locationUnread + adminUnread + R0926ShopInbox.TotalNew;   // 가게 받기 전 주문 (12-08)

        bool shouldShow = totalUnread > 0;

        if (globalUnreadIndicator != null)
        {
            globalUnreadIndicator.SetActive(shouldShow);
            // 숫자 칸(Count)이 있으면 개수까지 보인다 — 없으면 예전처럼 점만
            Text countText = globalUnreadIndicator.transform.Find("Count")?.GetComponent<Text>();
            if (countText != null && shouldShow)
            {
                countText.text = totalUnread > 99 ? "99+" : totalUnread.ToString();
                var rt = (RectTransform)globalUnreadIndicator.transform;
                float h = rt.sizeDelta.y;   // 높이는 씬에 정한 값 그대로, 자릿수만큼 옆으로 늘린다
                rt.sizeDelta = new Vector2(h * (totalUnread > 99 ? 1.62f : totalUnread > 9 ? 1.33f : 1f), h);
            }
        }

        // iOS 앱 배지 업데이트
        UpdateAppBadgeCount(totalUnread);
    }

    /// <summary>
    /// 관리자 공지 안읽음 카운트 (conversations 리스트 기반)
    /// </summary>
    private int GetAdminBroadcastUnreadCount()
    {
        foreach (var c in conversations)
        {
            if (c.isAdminBroadcast && c.unreadCount > 0)
                return c.unreadCount;
        }
        return 0;
    }

    /// <summary>
    /// 앱 아이콘 배지 카운트 업데이트 (iOS/Android)
    /// </summary>
    private void UpdateAppBadgeCount(int count)
    {
#if UNITY_IOS
        Unity.Notifications.iOS.iOSNotificationCenter.ApplicationBadge = count;
#elif UNITY_ANDROID
        // Android는 시스템 알림 Number로 배지 표시 (별도 API 없음)
        // 0이면 기존 알림 클리어
        if (count == 0)
        {
            Unity.Notifications.Android.AndroidNotificationCenter.CancelAllDisplayedNotifications();
        }
#endif
    }

    /// <summary>
    /// 두 GPS 좌표 간 거리 계산 (Haversine, 미터 단위)
    /// </summary>
    private float CalculateDistanceMeters(float lat1, float lon1, float lat2, float lon2)
    {
        const float R = 6371000f;
        float dLat = (lat2 - lat1) * Mathf.Deg2Rad;
        float dLon = (lon2 - lon1) * Mathf.Deg2Rad;
        float a = Mathf.Sin(dLat / 2) * Mathf.Sin(dLat / 2) +
                  Mathf.Cos(lat1 * Mathf.Deg2Rad) * Mathf.Cos(lat2 * Mathf.Deg2Rad) *
                  Mathf.Sin(dLon / 2) * Mathf.Sin(dLon / 2);
        float c = 2 * Mathf.Atan2(Mathf.Sqrt(a), Mathf.Sqrt(1 - a));
        return R * c;
    }

    #endregion

    #region Text Ellipsis

    /// <summary>
    /// 텍스트가 영역을 넘어가면 "..."으로 잘라서 표시
    /// </summary>
    private void SetTextWithEllipsis(Text textComponent, string fullText)
    {
        if (textComponent == null) return;

        textComponent.text = fullText ?? "";

        if (string.IsNullOrEmpty(fullText)) return;

        StartCoroutine(ApplyEllipsisNextFrame(textComponent, fullText));
    }

    private IEnumerator ApplyEllipsisNextFrame(Text textComponent, string fullText)
    {
        yield return null;

        if (textComponent == null) yield break;

        RectTransform rt = textComponent.rectTransform;
        float availableWidth = rt.rect.width;

        if (availableWidth <= 0) yield break;

        TextGenerator generator = textComponent.cachedTextGenerator;
        TextGenerationSettings settings = textComponent.GetGenerationSettings(rt.rect.size);

        float preferredWidth = generator.GetPreferredWidth(fullText, settings);

        if (preferredWidth <= availableWidth) yield break;

        // 이진 탐색으로 최적 길이 찾기
        string ellipsis = "..";
        int left = 0, right = fullText.Length;

        while (left < right)
        {
            int mid = (left + right + 1) / 2;
            string truncated = fullText.Substring(0, mid) + ellipsis;
            float truncatedWidth = generator.GetPreferredWidth(truncated, settings);

            if (truncatedWidth <= availableWidth)
                left = mid;
            else
                right = mid - 1;
        }

        textComponent.text = left > 0 ? fullText.Substring(0, left) + ellipsis : ellipsis;
    }

    #endregion

    /// <summary>
    /// 업로드 완료 안내를 WarningText로 표시하고 패널을 닫는 메서드 (런타임용)
    /// </summary>
    public void ShowUploadCompleteAndClose(string locationName = "")
    {
        string message = string.IsNullOrEmpty(locationName)
            ? R0926LocalizedText.Say("큐브가 승인되었습니다!", "Cube approved!", "キューブが承認されました！", "方块已通过审核！", "¡Cubo aprobado!")
            : string.Format(R0926LocalizedText.Say("'{0}' 큐브가 승인되었습니다!", "'{0}' cube approved!", "「{0}」のキューブが承認されました！", "“{0}”方块已通过审核！", "¡Cubo '{0}' aprobado!"), locationName);

        // CubeUploadManager의 WarningText로 토스트 표시
        var uploadManager = FindFirstObjectByType<CubeUploadManager>();
        if (uploadManager != null)
        {
            uploadManager.ShowWarning(message);
        }

        // 패널이 열려있으면 닫기
        if (messagePanel != null && messagePanel.activeInHierarchy)
        {
            StartCoroutine(CloseAfterDelay(1.5f));
        }
    }

    /// <summary>
    /// 지정 시간 후 메시지 패널 닫기
    /// </summary>
    private IEnumerator CloseAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        CloseMessagePanel();
    }
}

#region Data Classes

[Serializable]
public class ConversationSummary
{
    public string userId;
    public string username;
    public string avatarUrl;
    public string lastMessage;
    public string lastMessageTime;
    public int unreadCount;
    public string visibilityMode;   // 상대방 위치 공개 범위 public · followingonly · private — 사진 테두리 색 (12-07). 비었으면 모름

    // 시스템 메시지 (위치 알림, 관리자 메시지 등) 구분용
    public bool isSystemMessage;    // true면 어두운 배경
    public bool isRead;             // 읽음 여부
    public string notificationId;   // 시스템 알림용 고유 ID
    public bool isAdminBroadcast;   // 관리자 공지 (broadcast API)

    // 위치 정보 (위치 알림용)
    public float latitude;
    public float longitude;
    public float radius;
    public string distance;

    public string followFrom;       // 새 팔로워 알림 — 누르면 내 팔로워 탭 (이 사람을 맨 위에)

    public bool isShop;             // 가게 대화방 줄 (12-08 — R0926ShopInbox) · userId 는 「shop:가게번호」
    public string shopId;
}

[Serializable]
public class ConversationSummaryList
{
    public List<ConversationSummary> conversations;
}

[Serializable]
public class AdminBroadcast
{
    public int id;
    public string title;
    public string content;
    public string created_at;
    public string broadcast_type;
}

[Serializable]
public class AdminBroadcastListResponse
{
    public List<AdminBroadcast> broadcasts;
    public int count;
}

[Serializable]
public class SearchedUser
{
    public string id;
    public string username;
    public string avatar_url;
    public bool is_following;
    public bool follows_me;      // 상대가 나를 팔로우 — 알약이 '맞팔로우'
    public bool blocked_by_me;   // 내가 차단한 사람 — 알약 없음 (나를 차단한 사람은 서버가 아예 빼고 준다)
}

[Serializable]
public class UserSearchResponse
{
    public List<SearchedUser> users;
    public int count;
    public bool relations;       // 서버가 위 관계 값을 채워 줬는지 — 예전 서버는 없다(알약을 감춘다)
}

[Serializable]
public class LikeRequest
{
    public string user_id;
    public bool set_liked;
}

[Serializable]
public class DMUnreadCountResponse
{
    public int unread_count;
}

[Serializable]
public class DMMessage
{
    public int id;
    public string sender_id;
    public string recipient_id;
    public string content;
    public bool is_read;
    public bool is_liked;
    public string created_at;
    public string sender_username;
    public string sender_avatar_url;
    public string recipient_username;
    public string recipient_avatar_url;
    public bool is_mine;
}

[Serializable]
public class DMInboxResponse
{
    public List<DMMessage> messages;
    public int unread_count;
    public int count;
}

[Serializable]
public class DMSendResult
{
    public bool success;
    public int message_id;
}

[Serializable]
public class DMConversationResponse
{
    public List<DMMessage> messages;
    public int count;
    public DMOtherUser other_user;
}

[Serializable]
public class DMOtherUser
{
    public string id;
    public string username;
    public string avatar_url;
}

[Serializable]
public class DMConversationsResponse
{
    public List<DMConversationItem> conversations;
    public int count;
    public int total_unread;
}

[Serializable]
public class DMConversationItem
{
    public string partner_id;
    public int message_id;
    public string sender_id;
    public string recipient_id;
    public string last_message;
    public bool is_read;
    public string last_message_time;
    public string partner_username;
    public string partner_avatar_url;
    public int unread_count;
    public string partner_visibility;   // 12-07 — 서버 user_sessions.visibility_mode (없으면 private)
}

[Serializable]
public class DMSendRequest
{
    public string sender_id;
    public string recipient_id;
    public string content;
}

[Serializable]
public class DMReadAllRequest
{
    public string user_id;
    public string sender_id;
}

[Serializable]
public class LocationNotification
{
    public string id;
    public string title;
    public string body;
    public string receivedAt;
    public bool isRead;
    public float latitude;
    public float longitude;
    public float radius;
    public string currentDistance;
}

[Serializable]
public class LocationNotificationList
{
    public List<LocationNotification> notifications;
}

#endregion
