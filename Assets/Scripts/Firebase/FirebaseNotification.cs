using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections.Generic;
using System.Collections;
using System;
using System.Globalization;

#if UNITY_ANDROID
using Firebase.Messaging;
using Firebase.Extensions;
using UnityEngine.Android;
using Unity.Notifications.Android;
#endif

#if UNITY_IOS
using Unity.Notifications.iOS;
#endif

[System.Serializable]
public class MessageData
{
    public string title;
    public string body;
    public string message;
    public bool isRead;
    public string timestampString;
    public string messageId;
    public string receivedAtString;
    public float messageLat;
    public float messageLon;
    public float messageRadius;
    public string currentDistance;
}

[System.Serializable]
public class PendingMessagesWrapper
{
    public List<MessageData> messages;
}

[System.Serializable]
public class MessageDataList
{
    public List<MessageData> messages;
}

[System.Serializable]
public class AdminMessageResponse
{
    public bool success;
    public List<AdminMessageItem> messages;
}

[System.Serializable]
public class AdminMessageItem
{
    public int id;
    public string title;
    public string body;
    public string sender_id;
    public string sender_username;
    public string created_at;
    public float latitude;
    public float longitude;
    public float radius;
    public string image_url;   // 알림 사진 (uploads/admin_broadcasts/…) — 없으면 빈칸
}

[System.Serializable]
public class TokenResponse
{
    public string message;
    public bool location_processed;
    public int success_count;
    public int failure_count;
}

public class FirebaseNotification : MonoBehaviour
{
    public static FirebaseNotification Instance;

#if UNITY_EDITOR
    public static string EditorBase;   // 플레이 시험 — 로그인·로그아웃 때 푸시 토큰 등록·해제를 내 PC 시험 서버로 (운영 서버에 시험 아이디로 묻지 않게)
    private static string Api(string url) => string.IsNullOrEmpty(EditorBase) ? url : EditorBase + url.Substring(ApiConfig.MAIN_SERVER.Length);
#else
    private static string Api(string url) => url;
#endif

    [Header("UI References")]
    [Tooltip("안읽은 알림 인디케이터 (선택사항)")]
    public Image UnreadIndicatorIcon;

    [Header("=== 인앱 알림 배너 ===")]
    [Tooltip("알림 배너 패널 (자동 생성됨)")]
    public GameObject notificationBanner;
    public Text bannerTitleText;
    public Text bannerBodyText;
    public Button bannerButton;

    [Header("알림 배너 설정")]
    public float bannerDisplayDuration = 4f;
    public float bannerSlideSpeed = 800f;

    [Header("알림 권한 (안드로이드)")]
    [Tooltip("로그인 뒤 알림 권한을 묻기까지 기다리는 시간 (초) — 로그인 직후 화면 전환과 겹치지 않게")]
    public float notificationAskDelay = 2f;
    [Tooltip("로그인하지 않은 사용자: 첫 실행에서는 이만큼(초) 쓰고 난 뒤 알림 권한을 묻는다 (두 번째 실행부터는 시작화면·첫 안내가 끝나면)")]
    public float guestNotificationAskAfter = 180f;

    private RectTransform bannerRectTransform;

    // Cached font to avoid repeated Resources.Load calls
    private static Font _cachedFont;
    private static Font CachedFont => _cachedFont ?? (_cachedFont = Resources.Load<Font>("Fonts/AppleSDGothicNeoM"));
    private Coroutine bannerCoroutine;
    private float bannerHeight = 120f;

    // 알림 관리를 위한 변수들
    private const int MAX_ACTIVE_NOTIFICATIONS = 5;
    private List<int> activeNotificationIds = new List<int>();

    private string currentFCMToken = "";

    // 처리한 알림 번호 — 최근 것만 기억한다. 예전엔 끝없이 늘어 알림이 올 때마다 전부를 다시 저장했다.
    // 관리자 메시지는 since(마지막 받은 시각) 뒤의 것만 다시 받으므로 오래된 번호를 잊어도 다시 처리되지 않는다
    private const int MAX_PROCESSED_IDS = 500;
    private HashSet<string> processedMessageIds = new HashSet<string>();
    private readonly Queue<string> processedOrder = new Queue<string>();
#if UNITY_ANDROID
    private bool trayOpened;                       // 알림바의 FCM 알림을 눌러 들어온 메시지를 처리하는 중 — 그 알림은 이미 보였으니 다시 띄우지 않는다
    private int handledTapIntent = int.MinValue;   // 눌러서 앱을 연 보물찾기·새 팔로워 알림 — 인텐트가 남아 돌아올 때마다 다시 보인다 (한 번만 연다)
    // 상태바 알림 아이콘 — 흰 실루엣(Plugins/Android/WoopangNotify.androidlib · 앱이 꺼져 있을 때 FCM 알림과 같은 것).
    // 예전 "icon_0"·"icon_1" 은 어디에도 없는 이름이라 앱 아이콘(흰 바탕 네모)이 대신 떠 상태바에 흰 네모로 보였다
    private const string NotifIcon = "ic_stat_woopang";
#elif UNITY_IOS
    private string lastRespondedId;                // 마지막으로 누른 알림 — 바뀌었을 때만 본다
#endif
    private Dictionary<string, DateTime> recentMessageTracker = new Dictionary<string, DateTime>();
    private const int DuplicateMessageTimeWindow = 600;

    private bool isLocationServiceEnabled = false;
    private Vector2 currentUserLocation = Vector2.zero;

    // 클릭 시 열 대화 정보
    private string pendingOpenUserId;
    private bool tappedChat;   // 눌러서 앱을 켠 메시지 알림을 처리하는 중 — 곧 그 대화방이 열리니 배너를 띄우지 않는다
    private string pendingOpenUsername;

    public static FirebaseNotification GetInstance()
    {
        if (Instance == null)
        {
            Instance = GameObject.Find("FirebaseManager")?.GetComponent<FirebaseNotification>();
        }
        return Instance;
    }

    void Start()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else if (Instance != this)
        {
            string savedToken = PlayerPrefs.GetString("FCMToken", "");
            if (!string.IsNullOrEmpty(savedToken) && string.IsNullOrEmpty(Instance.currentFCMToken))
            {
                Instance.currentFCMToken = savedToken;
            }
            Destroy(gameObject);
            return;
        }

        Time.timeScale = 1f;
        InitializeLocationService();
        LoadProcessedMessageIds();
        InitializeBannerRect();

#if UNITY_ANDROID
        StartCoroutine(RequestNotificationPermissionWhenReady());
        InitializeAndroidNotificationChannel();
        StartNotificationCleanup();

        // Firebase는 Android 기기에서만 사용 — 에디터엔 FCM 이 없어 데스크톱 Firebase 가 'Database URL not set' 경고만 남겼다
#if !UNITY_EDITOR
        FirebaseMessaging.TokenReceived += OnTokenReceived;
        FirebaseMessaging.MessageReceived += OnMessageReceived;
        StartCoroutine(InitializeFirebaseCoroutine());
#endif
#elif UNITY_IOS
        // iOS는 네이티브 APNs 사용 (UnityAppController.mm에서 처리)
        // OnNativeTokenReceived와 OnNativeMessageReceived 콜백 사용
        LoadTokenFromPlayerPrefs();

        // iOS 앱 시작 시 배지 및 알림 센터 클리어
        Unity.Notifications.iOS.iOSNotificationCenter.RemoveAllDeliveredNotifications();
        Unity.Notifications.iOS.iOSNotificationCenter.ApplicationBadge = 0;

        // iOS 앱 실행 시 백그라운드 알림 처리
        var notification = Unity.Notifications.iOS.iOSNotificationCenter.GetLastRespondedNotification();
        if (notification != null) lastRespondedId = notification.Identifier;
        if (notification != null && R0926HuntPush.Open(notification.UserInfo)) notification = null;   // 보물찾기 알림을 눌러 켜졌으면 그 게임으로 (릴레이 알림이면 그 팀 릴레이 화면)
        else if (notification != null && R0926ShopLinks.Open(notification.UserInfo)) notification = null;   // 가게 알림(주문 · 진동벨 · 사장님)이면 그 주문 · 사장님 화면으로
        else if (notification != null && !R0926HuntPush.OpenFollow(notification.UserInfo)              // 새 팔로워 알림이면 내 팔로워 탭으로 (알림함에도 넣는다)
                 && R0926HuntPush.OpenChat(notification.UserInfo)) tappedChat = true;                  // 메시지·공지 알림이면 그 대화방으로 (대화 목록엔 넣고 배너는 띄우지 않는다)
        StartCoroutine(WatchResponded());
        if (notification != null)
        {
            string title = notification.Title;
            string body = notification.Body;
            float targetLat = 0f;
            float targetLon = 0f;
            float radius = 0f;

            string msgType = "";
            string senderId = "";
            string senderUsername = "";

            if (notification.UserInfo != null)
            {
                if (notification.UserInfo.ContainsKey("latitude"))
                    float.TryParse(notification.UserInfo["latitude"], out targetLat);
                if (notification.UserInfo.ContainsKey("longitude"))
                    float.TryParse(notification.UserInfo["longitude"], out targetLon);
                if (notification.UserInfo.ContainsKey("radius"))
                    float.TryParse(notification.UserInfo["radius"], out radius);

                if (notification.UserInfo.ContainsKey("msg_type"))
                    msgType = notification.UserInfo["msg_type"];
                else if (notification.UserInfo.ContainsKey("type"))
                    msgType = notification.UserInfo["type"];
                else if (notification.UserInfo.ContainsKey("notification_type"))
                    msgType = notification.UserInfo["notification_type"];

                if (notification.UserInfo.ContainsKey("sender_id"))
                    senderId = notification.UserInfo["sender_id"];

                if (notification.UserInfo.ContainsKey("sender_username"))
                    senderUsername = notification.UserInfo["sender_username"];
                else if (notification.UserInfo.ContainsKey("sender"))
                    senderUsername = notification.UserInfo["sender"];
                else if (notification.UserInfo.ContainsKey("from_username"))
                    senderUsername = notification.UserInfo["from_username"];
            }

            ProcessNativeMessage(title, body, targetLat, targetLon, radius, msgType, senderId, senderUsername);
            tappedChat = false;
        }
#endif

        StartCoroutine(CheckBackgroundNotificationOnStartup());
    }

    private void LoadTokenFromPlayerPrefs()
    {
        string savedToken = PlayerPrefs.GetString("FCMToken", "");
        if (!string.IsNullOrEmpty(savedToken))
        {
            currentFCMToken = savedToken;
        }

        // APNs 토큰도 확인
        string apnsToken = PlayerPrefs.GetString("APNSDeviceToken", "");
        if (!string.IsNullOrEmpty(apnsToken))
        {
            currentFCMToken = apnsToken;
        }
    }


    private void InitializeLocationService()
    {
        if (Input.location.isEnabledByUser)
        {
            isLocationServiceEnabled = true;
            Input.location.Start(10f, 1f);
            StartCoroutine(UpdateLocationPeriodically());
        }
        else
        {
            isLocationServiceEnabled = false;
        }
    }

    private IEnumerator UpdateLocationPeriodically()
    {
        while (isLocationServiceEnabled)
        {
            if (Input.location.status == LocationServiceStatus.Running)
            {
                currentUserLocation = new Vector2(
                    Input.location.lastData.latitude,
                    Input.location.lastData.longitude
                );
                SaveLocationToAndroidPrefs(currentUserLocation.x, currentUserLocation.y);
            }
            yield return new WaitForSeconds(30f);
        }
    }

    private void SaveLocationToAndroidPrefs(float latitude, float longitude)
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject sharedPrefs = currentActivity.Call<AndroidJavaObject>("getSharedPreferences", "firebase_messages", 0))
            using (AndroidJavaObject editor = sharedPrefs.Call<AndroidJavaObject>("edit"))
            {
                editor.Call<AndroidJavaObject>("putString", "last_latitude", GeoHere.Save(latitude));
                editor.Call<AndroidJavaObject>("putString", "last_longitude", GeoHere.Save(longitude));
                editor.Call("apply");
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Failed to save location to Android prefs: {ex.Message}");
        }
#endif
    }

    private IEnumerator InitializeFirebaseCoroutine()
    {
#if UNITY_ANDROID
        bool initializationComplete = false;
        Firebase.DependencyStatus dependencyStatus = Firebase.DependencyStatus.UnavailableOther;

        Firebase.FirebaseApp.CheckAndFixDependenciesAsync().ContinueWith(task => {
            dependencyStatus = task.Result;
            initializationComplete = true;
        });

        float timeout = 30f;
        while (!initializationComplete && timeout > 0)
        {
            yield return new WaitForSeconds(1f);
            timeout -= 1f;
        }

        if (initializationComplete && dependencyStatus == Firebase.DependencyStatus.Available)
        {
            // 이벤트 핸들러는 Start()에서 이미 등록됨 - 중복 등록 제거
            StartCoroutine(CheckBackgroundNotification());
        }
#else
        yield break;
#endif
    }

    private string DateTimeToString(DateTime dateTime)
    {
        return dateTime.ToString("yyyy-MM-dd HH:mm:ss");
    }

    private DateTime StringToDateTime(string timeString)
    {
        if (string.IsNullOrEmpty(timeString))
            return DateTime.Now;
            
        if (DateTime.TryParse(timeString, out DateTime result))
            return result;
            
        return DateTime.Now;
    }

    private void LoadProcessedMessageIds()
    {
        processedMessageIds.Clear();
        processedOrder.Clear();
        string processedIds = PlayerPrefs.GetString("ProcessedMessageIds", "");
        if (string.IsNullOrEmpty(processedIds)) return;

        // 저장 순서 = 처리한 순서 — 넘치면 앞(오래된 것)부터 빠진다
        foreach (string id in processedIds.Split('|'))
        {
            if (!string.IsNullOrEmpty(id)) RememberProcessed(id);
        }
    }

    private void RememberProcessed(string id)
    {
        if (!processedMessageIds.Add(id)) return;
        processedOrder.Enqueue(id);
        while (processedOrder.Count > MAX_PROCESSED_IDS) processedMessageIds.Remove(processedOrder.Dequeue());
    }

    private void SaveProcessedMessageIds()
    {
        try
        {
            string processedIds = string.Join("|", processedOrder);
            PlayerPrefs.SetString("ProcessedMessageIds", processedIds);
            PlayerPrefs.Save();
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Failed to save processed message IDs: {ex.Message}");
        }
    }

    private string GenerateMessageId(string title, string body, DateTime timestamp)
    {
        string combined = $"{title}_{body}_{timestamp:yyyyMMddHHmmss}";
        return combined.GetHashCode().ToString();
    }

#if UNITY_ANDROID
    private DateTime ParseServerTimestamp(Firebase.Messaging.FirebaseMessage message)
    {
        DateTime serverTime = DateTime.Now;
        
        if (message.Data != null)
        {
            string[] timestampKeys = { "timestamp", "sent_time", "server_time", "created_at" };
            
            foreach (string key in timestampKeys)
            {
                if (message.Data.ContainsKey(key))
                {
                    string timestampStr = message.Data[key];
                    
                    if (long.TryParse(timestampStr, out long unixTimestamp))
                    {
                        try
                        {
                            serverTime = DateTimeOffset.FromUnixTimeSeconds(unixTimestamp).DateTime;
                            return serverTime;
                        }
                        catch
                        {
                            try
                            {
                                serverTime = DateTimeOffset.FromUnixTimeMilliseconds(unixTimestamp).DateTime;
                                return serverTime;
                            }
                            catch { }
                        }
                    }
                    
                    if (DateTime.TryParse(timestampStr, out DateTime parsedTime))
                    {
                        serverTime = parsedTime;
                        return serverTime;
                    }
                }
            }
        }
        
        return serverTime;
    }
#endif

    /// <summary>
    /// 메시지 ID를 처리됨으로 표시 (중복 방지)
    /// </summary>
    private bool MarkMessageAsProcessed(string messageId, string title, string body, DateTime serverTimestamp)
    {
        if (string.IsNullOrEmpty(messageId))
        {
            messageId = GenerateMessageId(title, body, serverTimestamp);
        }

        if (processedMessageIds.Contains(messageId))
        {
            return false;
        }

        RememberProcessed(messageId);
        SaveProcessedMessageIds();

        return true;
    }


    private void LoadTokenFromAndroidPrefs()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject sharedPrefs = currentActivity.Call<AndroidJavaObject>("getSharedPreferences", "firebase_messages", 0))
            {
                string token = sharedPrefs.Call<string>("getString", "FCMToken", "");

                if (!string.IsNullOrEmpty(token))
                {
                    currentFCMToken = token;

                    PlayerPrefs.SetString("FCMToken", token);
                    PlayerPrefs.Save();
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Failed to load token from Android: {ex.Message}");
        }
#endif
    }

    // 토큰 줄에 함께 적는 위치 — 서버는 이걸로 '근처 보물찾기' 알림 받을 사람을 고른다. 측정값 없이 보내면 위치 동의가 0 으로
    // 내려가 알림 대상에서 빠진다 (2026-10-21 아이디를 바꾼 휴대폰이 보물찾기 알림을 못 받았다) — 위치 서비스가 켜지길 잠깐 기다린다.
    // 위치 서비스는 지도·근처 사람·AR 이 같이 쓴다. 여기서 끄지 않는다 (예전엔 앱으로 돌아올 때마다 꺼서 길게는 1분 위치가 멎었다)
    private static IEnumerator WaitForTokenLocation()
    {
        if (!Input.location.isEnabledByUser || Input.location.status == LocationServiceStatus.Running) yield break;
        Input.location.Start(10f, 1f);
        for (int wait = 20; Input.location.status == LocationServiceStatus.Initializing && wait > 0; wait--)
            yield return new WaitForSeconds(1);
    }

    private static void AddTokenLocation(WWWForm form)
    {
        var d = Input.location.lastData;
        if (Input.location.status == LocationServiceStatus.Running && d.latitude != 0f && d.longitude != 0f)
        {
            form.AddField("latitude", GeoHere.Save(d.latitude));    // float 그대로 F6 이면 경도가 4자리만 남는다
            form.AddField("longitude", GeoHere.Save(d.longitude));
            form.AddField("location_consent", "true");
        }
        else
        {
            form.AddField("location_consent", "false");
        }
    }

    private IEnumerator SendTokenToServer(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            yield break;
        }

        yield return WaitForTokenLocation();
        
        WWWForm form = new WWWForm();
        form.AddField("token", token);
        form.AddField("device_id", SystemInfo.deviceUniqueIdentifier);
        form.AddField("device_name", SystemInfo.deviceName);
        form.AddField("device_model", SystemInfo.deviceModel);
        form.AddField("os_version", SystemInfo.operatingSystem);
        form.AddField("app_version", Application.version);

        // user_id 추가 (로그인된 경우)
        if (LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn)
        {
            string userId = LoginManager.Instance.CurrentUserId.ToString();
            if (!string.IsNullOrEmpty(userId) && userId != "0")
            {
                form.AddField("user_id", userId);
            }
        }

#if UNITY_IOS
        form.AddField("platform", "ios");
#elif UNITY_ANDROID
        form.AddField("platform", "android");
#else
        form.AddField("platform", "unknown");
#endif
        
        AddTokenLocation(form);
        
        UnityWebRequest request = UnityWebRequest.Post(ApiConfig.REGISTER_TOKEN, form);
        request.timeout = 10;
        
        yield return request.SendWebRequest();
    }

    void OnApplicationPause(bool pauseStatus)
    {
        if (!pauseStatus)
        {
            StartCoroutine(CheckBackgroundNotification());
        }
    }

    void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus)
        {
            StartCoroutine(CheckBackgroundNotification());

            // 포그라운드 복귀 시 서버에서 놓친 관리자 메시지 복구
            StartCoroutine(RecoverAdminMessagesFromServer());

            // [FIX] 포그라운드 복귀 시 위치 정보 즉시 업데이트
            if (!string.IsNullOrEmpty(currentFCMToken))
            {
                StartCoroutine(SendTokenToServer(currentFCMToken));
            }
        }
    }

#if UNITY_ANDROID
    private const string NotificationPermissionAskedKey = "NotificationPermissionAsked_V1";
    private const string NotificationAskLaunchesKey = "NotificationAskLaunches_V1";
    private FirstTimeGuide firstTimeGuide;

    /// <summary>
    /// 알림 권한은 한 번만, 첫 실행의 카메라·위치 권한 창·시작화면·첫 안내와 겹치지 않을 때 묻는다.
    ///  · 로그인한 사용자: 로그인 뒤 (메시지를 받을 수 있게 된 뒤)
    ///  · 로그인하지 않은 사용자: 두 번째 실행부터, 또는 첫 실행에서 guestNotificationAskAfter 초 쓴 뒤 —
    ///    관리자 알림·근처 새 장소 알림은 로그인 없이도 온다. 예전엔 로그인할 때까지 기다려 한 번도 묻지 않았다
    /// </summary>
    private IEnumerator RequestNotificationPermissionWhenReady()
    {
        if (PlayerPrefs.GetInt(NotificationPermissionAskedKey, 0) == 1) yield break;
        if (Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS")) yield break;

        int launches = PlayerPrefs.GetInt(NotificationAskLaunchesKey, 0) + 1;
        PlayerPrefs.SetInt(NotificationAskLaunchesKey, launches);
        PlayerPrefs.Save();

        var wait = new WaitForSeconds(1f);
        while (!ReadyToAskNotification(launches)) yield return wait;
        yield return new WaitForSeconds(notificationAskDelay);
        while (!Application.isFocused || BootOverlay.Showing || FirstGuideShowing()) yield return wait;   // 기다리는 사이 안내가 떴으면

        PlayerPrefs.SetInt(NotificationPermissionAskedKey, 1);
        PlayerPrefs.Save();
        RequestNotificationPermission();
    }

    private bool ReadyToAskNotification(int launches)
    {
        // 시스템 권한 창(카메라·위치)이 떠 있으면 앱이 포커스를 잃는다
        if (!Application.isFocused || BootOverlay.Showing || FirstGuideShowing()) return false;
        if (LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn) return true;
        return launches >= 2 || Time.realtimeSinceStartup >= guestNotificationAskAfter;
    }

    // 첫 안내가 아직 시작 전이거나 떠 있는 동안 (안내가 없거나 꺼져 있으면 기다리지 않는다)
    private bool FirstGuideShowing()
    {
        if (firstTimeGuide == null) firstTimeGuide = FindFirstObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
        if (firstTimeGuide == null || !firstTimeGuide.isActiveAndEnabled) return false;
        return firstTimeGuide.Showing || PlayerPrefs.GetInt(FirstTimeGuide.FirstTimeKey, 0) == 0;
    }

    void RequestNotificationPermission()
    {
        if (!Permission.HasUserAuthorizedPermission("android.permission.POST_NOTIFICATIONS"))
        {
            Permission.RequestUserPermission("android.permission.POST_NOTIFICATIONS");
            StartCoroutine(CheckPermissionStatus());
        }
    }

    private IEnumerator CheckPermissionStatus()
    {
        yield return new WaitForSeconds(1);
    }

    void InitializeAndroidNotificationChannel()
    {
        var channel = new AndroidNotificationChannel()
        {
            Id = "woopang_channel_high",
            Name = "Default Channel",
            Importance = Importance.High,
            Description = "Generic notifications",
        };
        AndroidNotificationCenter.RegisterNotificationChannel(channel);

        // 가게 주문 호출 — 진동벨(준비 완료) · 사장님 새 주문. 서버가 이 채널로 보낸다 (server/shop push CALL_CHANNEL)
        AndroidNotificationCenter.RegisterNotificationChannel(new AndroidNotificationChannel()
        {
            Id = "woopang_order_call",
            Name = R0926LocalizedText.Say("주문 호출", "Order calls", "注文の呼び出し", "订单呼叫", "Avisos de pedido"),
            Importance = Importance.High,
            Description = R0926LocalizedText.Say("주문한 음식이 준비됐을 때 · 새 주문이 들어왔을 때", "When your order is ready · when a new order comes in",
                "注文した料理ができた時 · 新しい注文が入った時", "所点餐品备好时 · 有新订单时", "Cuando tu pedido esté listo · cuando llegue un pedido nuevo"),
            EnableVibration = true,
            VibrationPattern = new long[] { 0, 800, 400, 800, 400, 800 },
        });
    }
#endif

#if UNITY_ANDROID
    void OnTokenReceived(object sender, TokenReceivedEventArgs token)
    {
        if (Instance == null || Instance != this)
        {
            Instance = this;
        }

        if (string.IsNullOrEmpty(token.Token))
        {
            return;
        }

        StartCoroutine(UpdateFirebaseStatusOnMainThread(token.Token));

        PlayerPrefs.SetString("FCMToken", token.Token);
        PlayerPrefs.Save();

        // [FIX] 'all' 주제 구독 (전체 알림 수신용)
        FirebaseMessaging.SubscribeAsync("all");

        StartCoroutine(SendTokenToServer(token.Token));
    }

    private IEnumerator UpdateFirebaseStatusOnMainThread(string token)
    {
        yield return null;

        currentFCMToken = token;
    }
#endif

#if UNITY_ANDROID
    void OnMessageReceived(object sender, MessageReceivedEventArgs e)
    {
        string title = "";
        string body = "";

        // 디버깅: 수신된 FCM 메시지 정보
        string dataKeys = (e.Message.Data != null) ? string.Join(",", e.Message.Data.Keys) : "none";
        string msgType = "";
        string dbgTitle = "";
        if (e.Message.Data != null)
        {
            if (e.Message.Data.ContainsKey("type")) msgType = e.Message.Data["type"];
            if (e.Message.Data.ContainsKey("title")) dbgTitle = e.Message.Data["title"];
        }

        if (e.Message.Notification != null)
        {
            title = e.Message.Notification.Title ?? "";
            body = e.Message.Notification.Body ?? "";
        }

        if (e.Message.Data != null)
        {
            if (string.IsNullOrEmpty(title) && e.Message.Data.ContainsKey("title"))
                title = e.Message.Data["title"];
            if (string.IsNullOrEmpty(body) && e.Message.Data.ContainsKey("body"))
                body = e.Message.Data["body"];
        }

        if (string.IsNullOrEmpty(title)) title = R0926LocalizedText.Say("알림", "Notification", "お知らせ", "通知", "Notificación");
        if (string.IsNullOrEmpty(body)) body = R0926LocalizedText.Say("새 메시지가 도착했습니다.", "You have a new message.", "新しいメッセージが届きました。", "收到一条新消息。", "Tienes un mensaje nuevo.");

        string originalTitle = title;
        string distanceString = CalculateMessageDistance(e.Message);
        if (!string.IsNullOrEmpty(distanceString))
        {
            title = $"{originalTitle} - {distanceString}";
        }

        DateTime serverTimestamp = ParseServerTimestamp(e.Message);

        string messageId = null;
        if (e.Message.Data != null && e.Message.Data.ContainsKey("message_id"))
        {
            messageId = e.Message.Data["message_id"];
        }
        else
        {
            messageId = GenerateMessageId(originalTitle, body, serverTimestamp);
        }

        // 중복 메시지 스킵
        if (processedMessageIds.Contains(messageId))
        {
            return;
        }

        // 보물찾기 — 알림을 눌러 열렸으면 그 게임으로. 앱을 보는 중에 왔으면(시스템은 앞에 있는 앱의 FCM 알림을 띄우지 않는다) 앱이 띄운다 — 그 게임 상세를 보고 있으면 다시 받기만
        if (e.Message.Data != null && e.Message.Data.TryGetValue("msg_type", out var huntType) && R0926HuntPush.Is(huntType))
        {
            MarkMessageAsProcessed(messageId, originalTitle, body, serverTimestamp);
            if (e.Message.NotificationOpened) R0926HuntPush.Open(e.Message.Data);
            else if (!R0926HuntPush.RefreshShowing(e.Message.Data)) PostHuntNotification(originalTitle, body, e.Message.Data);
            return;
        }

        // 릴레이 보물찾기 — 팀원 도착 · 통과 · 완주 · 경쟁팀 소식. 눌러 열렸으면 그 팀 릴레이 화면으로, 보는 중 왔으면 그 팀 화면을 보고 있으면 다시 받기만 · 아니면 앱이 띄운다 (12-18)
        if (e.Message.Data != null && e.Message.Data.TryGetValue("msg_type", out var relayType) && R0926HuntPush.IsRelay(relayType))
        {
            MarkMessageAsProcessed(messageId, originalTitle, body, serverTimestamp);
            if (e.Message.NotificationOpened) R0926HuntPush.OpenRelay(e.Message.Data);
            else if (!R0926HuntPush.RefreshRelay(e.Message.Data)) PostRelayNotification(originalTitle, body, e.Message.Data);
            return;
        }

        // 가게 — 주문 · 진동벨 · 사장님 알림. 눌러 열렸으면 그 주문 · 사장님 화면으로, 보는 중이면 주문 상태를 다시 묻는다 (준비 완료면 진동벨이 울린다)
        if (e.Message.Data != null && e.Message.Data.TryGetValue("msg_type", out var shopType) && R0926ShopLinks.IsShop(shopType))
        {
            MarkMessageAsProcessed(messageId, originalTitle, body, serverTimestamp);
            R0926ShopLinks.Push(e.Message.Data, e.Message.NotificationOpened, originalTitle, body);
            return;
        }

        // 새 팔로워·메시지 — 알림바에서 눌러 열렸으면 내 팔로워 탭 / 그 대화방으로 (메세지 탭에 넣는 일은 아래에서 그대로)
        if (e.Message.NotificationOpened && !R0926HuntPush.OpenFollow(e.Message.Data)) R0926HuntPush.OpenChat(e.Message.Data);

        trayOpened = e.Message.NotificationOpened;
        try
        {
            if (Application.isFocused)
            {
                HandleForegroundMessage(title, body, serverTimestamp, messageId, e);
            }
            else
            {
                // 백그라운드에서는 코루틴이 돌지 않으므로 직접 호출 (void로 변경 예정)
                HandleBackgroundMessage(title, body, serverTimestamp, messageId, e);
            }
        }
        finally
        {
            trayOpened = false;
        }
    }

    // 새 팔로워 알림이면 그 사람 아이디 — 메세지 탭 알림 줄 · 앱이 띄운 알림을 누르면 내 팔로워 탭으로
    private static string FollowFrom(MessageReceivedEventArgs e) =>
        e.Message.Data != null && e.Message.Data.TryGetValue("notification_type", out var t) && t == "follow"
            && e.Message.Data.TryGetValue("from_username", out var from) ? from : null;

    private void PostLocal(AndroidNotification notification)
    {
        if (!trayOpened) AndroidNotificationCenter.SendNotification(notification, "woopang_channel_high");
    }

    // 누르면 CheckBackgroundNotification 이 IntentData 로 그 게임을 연다
    private void PostHuntNotification(string title, string body, IDictionary<string, string> data)
    {
        data.TryGetValue("hunt_id", out var hunt);
        data.TryGetValue("host_id", out var host);
        data.TryGetValue("review", out var review);
        var notification = new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = DateTime.Now,
            SmallIcon = NotifIcon,
            ShouldAutoCancel = true,
            Group = "woopang_hunt",
            IntentData = "hunt|" + hunt + "|" + host + "|" + review
        };
        AndroidNotificationCenter.SendNotification(notification, "woopang_channel_high");
    }

    // 누르면 CheckBackgroundNotification 이 IntentData 로 그 팀 릴레이 화면을 연다
    private void PostRelayNotification(string title, string body, IDictionary<string, string> data)
    {
        data.TryGetValue("team_id", out var team);
        var notification = new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = DateTime.Now,
            SmallIcon = NotifIcon,
            ShouldAutoCancel = true,
            Group = "woopang_relay",
            IntentData = "relay|" + team
        };
        AndroidNotificationCenter.SendNotification(notification, "woopang_channel_high");
    }
#endif

#if UNITY_ANDROID
    private void HandleForegroundMessage(string title, string body, DateTime serverTimestamp, string messageId, MessageReceivedEventArgs e)
    {
        // 메시지 타입 확인 (type 또는 notification_type 키 모두 확인)
        string messageType = "";
        if (e.Message.Data != null)
        {
            if (e.Message.Data.ContainsKey("type"))
                messageType = e.Message.Data["type"];
            else if (e.Message.Data.ContainsKey("notification_type"))
                messageType = e.Message.Data["notification_type"];
        }


        // === 업로드 완료/승인 알림 처리 ===
        if (messageType == "upload_complete" || messageType == "upload_approved")
        {
            string contentName = "AR 콘텐츠";
            if (e.Message.Data != null && e.Message.Data.ContainsKey("content_name"))
            {
                contentName = e.Message.Data["content_name"];
            }

            // MessagePanelManager에 시스템 알림으로 추가
            var manager = GetMessagePanelManager();
            if (manager != null)
            {
                manager.AddLocationNotificationFromPush(title, body, messageId);
            }

            // 중복 방지용 메시지 ID 저장
            MarkMessageAsProcessed(messageId, title, body, serverTimestamp);

#if UNITY_ANDROID
            var uploadNotif = new AndroidNotification
            {
                Title = title,
                Text = body,
                FireTime = System.DateTime.Now,
                SmallIcon = NotifIcon,
                ShouldAutoCancel = true
            };
            PostLocal(uploadNotif);
#endif

            return;
        }

        // === DM 메시지 처리 ===
        bool isDMMessage = false;
        if (e.Message.Data != null)
        {
            if (messageType == "dm")
                isDMMessage = true;
            if (e.Message.Data.ContainsKey("msg_type") && e.Message.Data["msg_type"] == "dm")
                isDMMessage = true;
        }

        // DM 메시지면 MessagePanelManager에 즉시 추가
        if (isDMMessage)
        {
            // FCM 데이터에서 발신자 정보 추출
            string senderId = "";
            string senderUsername = "";
            string messageContent = body;

            if (e.Message.Data != null)
            {
                if (e.Message.Data.ContainsKey("sender_id"))
                    senderId = e.Message.Data["sender_id"];
                if (e.Message.Data.ContainsKey("sender_username"))
                    senderUsername = e.Message.Data["sender_username"];
                else if (e.Message.Data.ContainsKey("sender"))
                    senderUsername = e.Message.Data["sender"];

                // body에서 "username: " 접두사 제거
                if (!string.IsNullOrEmpty(senderUsername) && messageContent.StartsWith(senderUsername + ": "))
                {
                    messageContent = messageContent.Substring(senderUsername.Length + 2);
                }
            }

            // MessagePanelManager를 안전하게 찾기
            var manager = GetMessagePanelManager();

            if (manager != null && !string.IsNullOrEmpty(senderId))
            {
                try
                {
                    manager.AddOrUpdateConversationFromPush(senderId, senderUsername, messageContent);
                }
                catch (System.Exception)
                {
                    // 예외 무시 - DM 추가 실패해도 앱 동작에 영향 없음
                }
            }

            // chatRoomPanel에서 해당 상대와 대화 중이면 시스템 알림 억제
            bool isChatOpen = manager != null && manager.IsChatRoomOpenForUser(senderId);
            if (!isChatOpen)
            {
#if UNITY_ANDROID
                try
                {
                    var channel = new AndroidNotificationChannel()
                    {
                        Id = "woopang_channel_high",
                        Name = "Default Channel",
                        Importance = Importance.High,
                        Description = "Generic notifications",
                    };
                    AndroidNotificationCenter.RegisterNotificationChannel(channel);

                    var dmNotification = new AndroidNotification
                    {
                        Title = title,
                        Text = body,
                        FireTime = System.DateTime.Now.AddSeconds(0.5f),
                        SmallIcon = NotifIcon,
                        ShouldAutoCancel = true,
                        Group = "woopang_dm",
                        IntentData = "dm|" + senderId + "|" + senderUsername   // 누르면 CheckBackgroundNotification 이 그 대화방으로
                    };

                    int dmNotificationId = (int)(System.DateTime.Now.Ticks % int.MaxValue);
                    PostLocal(dmNotification);
                    activeNotificationIds.Add(dmNotificationId);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[FirebaseNotification] Failed to send foreground notification: {ex.Message}");
                }
#endif
            }
            else
            {
            }

            return; // DM은 위치 기반 알림 저장 안 함
        }

        // === 관리자 브로드캐스트 메시지 처리 (DM 대화방 형태로 통합) ===
        if (messageType == "admin_broadcast")
        {
            string adminSenderId = "3";
            string adminSenderName = "WOOPANG";

            if (e.Message.Data != null)
            {
                if (e.Message.Data.ContainsKey("sender_id"))
                    adminSenderId = e.Message.Data["sender_id"];
                if (e.Message.Data.ContainsKey("sender_username"))
                    adminSenderName = e.Message.Data["sender_username"];
            }

            // 제목과 내용을 합쳐서 전달 (채팅방에서 제목+내용 모두 표시)
            string combinedMessage = !string.IsNullOrEmpty(title) ? $"<b>{title}</b>\n{body}" : body;


            var manager = GetMessagePanelManager();
            if (manager != null)
            {
                try
                {
                    manager.AddOrUpdateConversationFromPush(adminSenderId, adminSenderName, combinedMessage);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[WP_PUSH] AddOrUpdateConversation 예외: {ex.Message}");
                }
            }
            else
            {
                Debug.LogWarning("[WP_PUSH] MessagePanelManager를 찾을 수 없음!");
            }

            MarkMessageAsProcessed(messageId, title, body, serverTimestamp);

            // 관리자 채팅방이 열려있으면 시스템 알림 억제
            bool isAdminChatOpen = manager != null && manager.IsChatRoomOpenForUser(adminSenderId);
            if (!isAdminChatOpen)
            {
#if UNITY_ANDROID
                var adminNotif = new AndroidNotification
                {
                    Title = title,
                    Text = body,
                    FireTime = System.DateTime.Now,
                    SmallIcon = NotifIcon,
                    ShouldAutoCancel = true,
                    Group = "woopang_admin",
                    IntentData = "admin_broadcast|" + adminSenderId + "|WOOPANG"
                };
                int adminNotifId = (int)(System.DateTime.Now.Ticks % int.MaxValue);
                PostLocal(adminNotif);
                activeNotificationIds.Add(adminNotifId);
#endif
            }
            else
            {
            }
            return;
        }

        // 위치 기반 알림 처리 (type이 없는 기존 알림)

        float targetLat = 0f, targetLon = 0f, radius = 0f;
        string currentDistance = "";

        if (e.Message.Data != null)
        {
            if (e.Message.Data.ContainsKey("latitude"))
                float.TryParse(e.Message.Data["latitude"], out targetLat);
            if (e.Message.Data.ContainsKey("longitude"))
                float.TryParse(e.Message.Data["longitude"], out targetLon);
            if (e.Message.Data.ContainsKey("radius"))
                float.TryParse(e.Message.Data["radius"], out radius);
        }

        currentDistance = ExtractDistanceFromTitle(title);

        // MessagePanelManager에 위치 알림 추가 (로그인 없이도 저장됨)
        if (MessagePanelManager.Instance != null)
        {
            MessagePanelManager.Instance.AddLocationNotificationFromPush(
                title, body, messageId,
                targetLat, targetLon, radius, currentDistance, FollowFrom(e)
            );
        }

        // 중복 방지용 메시지 ID 저장
        MarkMessageAsProcessed(messageId, title, body, serverTimestamp);

        // 스마트 알림 관리
        ManageActiveNotifications();

#if UNITY_ANDROID
        // Android 시스템 알림 (잠금화면/상태바용)
        int badgeCount = MessagePanelManager.Instance != null ? MessagePanelManager.Instance.GetUnreadCount() : 1;
        string followFrom = FollowFrom(e);
        var notification = new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = System.DateTime.Now,
            SmallIcon = NotifIcon,
            ShouldAutoCancel = true,
            Number = badgeCount,
            IntentData = followFrom != null ? "follow|" + followFrom : null   // 누르면 CheckBackgroundNotification 이 내 팔로워 탭으로
        };

        int newNotificationId = (int)System.DateTime.Now.Ticks;
        PostLocal(notification);

        // 활성 알림 ID 추가
        activeNotificationIds.Add(newNotificationId);
#endif
    }
#endif

#if UNITY_ANDROID
    private void HandleBackgroundMessage(string title, string body, DateTime serverTimestamp, string messageId, MessageReceivedEventArgs e)
    {
        // 메시지 타입 확인 (type 또는 notification_type 키 모두 확인)
        string messageType = "";
        if (e.Message.Data != null)
        {
            if (e.Message.Data.ContainsKey("type"))
                messageType = e.Message.Data["type"];
            else if (e.Message.Data.ContainsKey("notification_type"))
                messageType = e.Message.Data["notification_type"];
        }

        // === 업로드 완료/승인 알림 처리 ===
        if (messageType == "upload_complete" || messageType == "upload_approved")
        {
            string contentName = "AR 콘텐츠";
            if (e.Message.Data != null && e.Message.Data.ContainsKey("content_name"))
            {
                contentName = e.Message.Data["content_name"];
            }

            // MessagePanelManager에 시스템 알림으로 추가
            var manager = GetMessagePanelManager();
            if (manager != null)
            {
                manager.AddLocationNotificationFromPush(title, body, messageId);
            }

            // 중복 방지용 메시지 ID 저장
            MarkMessageAsProcessed(messageId, title, body, serverTimestamp);

#if UNITY_ANDROID
            var uploadNotif = new AndroidNotification
            {
                Title = title,
                Text = body,
                FireTime = System.DateTime.Now.AddSeconds(0.5f),
                SmallIcon = NotifIcon,
                ShouldAutoCancel = true,
                Group = "woopang_system"
            };
            int uploadNotifId = (int)(System.DateTime.Now.Ticks % int.MaxValue);
            PostLocal(uploadNotif);
            activeNotificationIds.Add(uploadNotifId);
#endif

            return;
        }

        // === DM 메시지 처리 ===
        bool isDMMessage = false;
        if (e.Message.Data != null)
        {
            if (messageType == "dm")
                isDMMessage = true;
            if (e.Message.Data.ContainsKey("msg_type") && e.Message.Data["msg_type"] == "dm")
                isDMMessage = true;
        }

        // DM 메시지면 MessagePanelManager에 즉시 추가
        if (isDMMessage)
        {
            // FCM 데이터에서 발신자 정보 추출
            string senderId = "";
            string senderUsername = "";
            string messageContent = body;

            if (e.Message.Data != null)
            {
                if (e.Message.Data.ContainsKey("sender_id"))
                    senderId = e.Message.Data["sender_id"];
                if (e.Message.Data.ContainsKey("sender_username"))
                    senderUsername = e.Message.Data["sender_username"];
                else if (e.Message.Data.ContainsKey("sender"))
                    senderUsername = e.Message.Data["sender"];

                // body에서 "username: " 접두사 제거
                if (!string.IsNullOrEmpty(senderUsername) && messageContent.StartsWith(senderUsername + ": "))
                {
                    messageContent = messageContent.Substring(senderUsername.Length + 2);
                }
            }

            // MessagePanelManager를 안전하게 찾기
            var manager = GetMessagePanelManager();

            if (manager != null && !string.IsNullOrEmpty(senderId))
            {
                try
                {
                    manager.AddOrUpdateConversationFromPush(senderId, senderUsername, messageContent);
                }
                catch (System.Exception)
                {
                    // 예외 무시
                }
            }

            // chatRoomPanel에서 해당 상대와 대화 중이면 알림 억제
            bool bgDmChatOpen = manager != null && manager.IsChatRoomOpenForUser(senderId);
            if (!bgDmChatOpen)
            {
#if UNITY_ANDROID
                try
                {
                    var channel = new AndroidNotificationChannel()
                    {
                        Id = "woopang_channel_high",
                        Name = "Default Channel",
                        Importance = Importance.High,
                        Description = "Generic notifications",
                    };
                    AndroidNotificationCenter.RegisterNotificationChannel(channel);

                    var dmNotification = new AndroidNotification
                    {
                        Title = title,
                        Text = body,
                        FireTime = System.DateTime.Now.AddSeconds(0.5f),
                        SmallIcon = NotifIcon,
                        ShouldAutoCancel = true,
                        Group = "woopang_dm",
                        IntentData = "dm|" + senderId + "|" + senderUsername   // 누르면 CheckBackgroundNotification 이 그 대화방으로
                    };

                    int dmNotificationId = (int)(System.DateTime.Now.Ticks % int.MaxValue);
                    PostLocal(dmNotification);
                    activeNotificationIds.Add(dmNotificationId);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[FirebaseNotification] Failed to send background notification: {ex.Message}");
                }
#endif
            }
            else
            {
            }

            return; // DM은 위치 기반 알림 저장 안 함
        }

        // === 관리자 브로드캐스트 메시지 처리 (DM 대화방 형태로 통합) ===
        if (messageType == "admin_broadcast")
        {
            string adminSenderId = "3";
            string adminSenderName = "WOOPANG";

            if (e.Message.Data != null)
            {
                if (e.Message.Data.ContainsKey("sender_id"))
                    adminSenderId = e.Message.Data["sender_id"];
                if (e.Message.Data.ContainsKey("sender_username"))
                    adminSenderName = e.Message.Data["sender_username"];
            }

            // 제목과 내용을 합쳐서 전달
            string bgCombinedMessage = !string.IsNullOrEmpty(title) ? $"<b>{title}</b>\n{body}" : body;

            var manager = GetMessagePanelManager();
            if (manager != null)
            {
                try
                {
                    manager.AddOrUpdateConversationFromPush(adminSenderId, adminSenderName, bgCombinedMessage);
                }
                catch (System.Exception) { }
            }

            MarkMessageAsProcessed(messageId, title, body, serverTimestamp);

            // 서버가 notification 필드를 포함하므로 Android가 자동으로 알림바 표시
            // AndroidNotificationCenter.SendNotification 호출하면 중복 알림 발생하므로 생략

            return;
        }

        // 위치 기반 알림 처리 (백그라운드, type이 없는 기존 알림)

        float targetLat = 0f, targetLon = 0f, radius = 0f;
        string currentDistance = "";

        if (e.Message.Data != null)
        {
            if (e.Message.Data.ContainsKey("latitude"))
                float.TryParse(e.Message.Data["latitude"], out targetLat);
            if (e.Message.Data.ContainsKey("longitude"))
                float.TryParse(e.Message.Data["longitude"], out targetLon);
            if (e.Message.Data.ContainsKey("radius"))
                float.TryParse(e.Message.Data["radius"], out radius);
        }

        currentDistance = ExtractDistanceFromTitle(title);

        // MessagePanelManager에 위치 알림 추가 (로그인 없이도 저장됨)
        if (MessagePanelManager.Instance != null)
        {
            MessagePanelManager.Instance.AddLocationNotificationFromPush(
                title, body, messageId,
                targetLat, targetLon, radius, currentDistance, FollowFrom(e)
            );
        }

        // 중복 방지용 메시지 ID 저장
        MarkMessageAsProcessed(messageId, title, body, serverTimestamp);

        // 스마트 알림 관리
        ManageActiveNotifications();

#if UNITY_ANDROID
        // Android 시스템 알림 (잠금화면/상태바용)
        int badgeCount = MessagePanelManager.Instance != null ? MessagePanelManager.Instance.GetUnreadCount() : 1;
        string followFrom = FollowFrom(e);
        var notification = new AndroidNotification
        {
            Title = title,
            Text = body,
            FireTime = System.DateTime.Now.AddSeconds(0.5f),
            SmallIcon = NotifIcon,
            ShouldAutoCancel = true,
            Number = badgeCount,
            Group = "woopang_messages",
            IntentData = followFrom != null ? "follow|" + followFrom : null
        };

        int newNotificationId = (int)System.DateTime.Now.Ticks;
        PostLocal(notification);

        // 활성 알림 ID 추가
        activeNotificationIds.Add(newNotificationId);
#endif
    }
#endif

    private IEnumerator CheckBackgroundNotification()
    {
#if UNITY_ANDROID
        var notificationIntent = AndroidNotificationCenter.GetLastNotificationIntent();
        // 앱이 띄운 보물찾기·릴레이·새 팔로워·메시지 알림을 눌러 들어왔으면 그 게임 / 그 팀 릴레이 화면 / 내 팔로워 탭 / 그 대화방으로 (알림함엔 넣지 않는다 — 받을 때 넣었다)
        string tapIntent = notificationIntent?.Notification.IntentData;
        if (tapIntent != null && (tapIntent.StartsWith("hunt|") || tapIntent.StartsWith("relay|") || tapIntent.StartsWith("follow|") || tapIntent.StartsWith("dm|") || tapIntent.StartsWith("admin_broadcast|")))
        {
            if (notificationIntent.Id != handledTapIntent)
            {
                handledTapIntent = notificationIntent.Id;
                var p = tapIntent.Split('|');
                if (p[0] == "relay") { if (p.Length >= 2 && int.TryParse(p[1], out int relayTeam)) R0926HuntPush.OpenRelay(relayTeam); }
                else if (p[0] == "follow") R0926HuntPush.OpenFollowers(tapIntent.Substring("follow|".Length), false);
                else if (R0926HuntPush.IsChat(p[0])) { if (p.Length >= 3) R0926HuntPush.OpenChat(p[0], p[1], tapIntent.Substring(p[0].Length + p[1].Length + 2)); }
                else if (p.Length >= 4) R0926HuntPush.Open(p[1], p[2], p[3] == "1");
            }
            yield break;
        }
#if !UNITY_EDITOR
        CheckLaunchIntent();
#endif
        if (notificationIntent != null)
        {
            string title = notificationIntent.Notification.Title ?? R0926LocalizedText.Say("알림", "Notification", "お知らせ", "通知", "Notificación");
            string body = notificationIntent.Notification.Text ?? "";

            if (IsDuplicateMessage(title, body))
            {
                yield break;
            }

            DateTime timestamp = DateTime.Now;
            string messageId = GenerateMessageId(title, body, timestamp);

            // MessagePanelManager에 시스템 알림 추가
            if (MessagePanelManager.Instance != null)
            {
                MessagePanelManager.Instance.AddLocationNotificationFromPush(title, body, messageId);
            }

            // 중복 방지용 메시지 ID 저장
            MarkMessageAsProcessed(messageId, title, body, timestamp);
        }
#elif UNITY_IOS
        // iOS는 시스템 알림 센터가 백그라운드 알림을 자동 처리
        // 앱 활성화 시 FCM OnMessageReceived로 처리됨
        CheckResponded();
#endif
        yield break;
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    // 서버 FCM 알림을 알림바에서 눌러 앱이 열리면 그 알림 내용(msg_type·hunt_id … / notification_type·from_username / type·sender_id·sender_username)이 인텐트에 실려 온다 —
    // FCM 콜백(NotificationOpened)이 늦거나 오지 않아도 그 게임 / 내 팔로워 탭 / 그 대화방으로 (두 길로 와도 R0926HuntPush 가 한 번만 연다)
    private static void CheckLaunchIntent()
    {
        try
        {
            using (AndroidJavaClass unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject currentActivity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            using (AndroidJavaObject intent = currentActivity.Call<AndroidJavaObject>("getIntent"))
            {
                if (intent == null) return;
                if (R0926HuntPush.Is(intent.Call<string>("getStringExtra", "msg_type")))
                {
                    R0926HuntPush.Open(intent.Call<string>("getStringExtra", "hunt_id"), intent.Call<string>("getStringExtra", "host_id"), intent.Call<string>("getStringExtra", "review") == "1");
                    intent.Call("removeExtra", "msg_type");   // 돌아올 때마다 다시 열지 않게
                }
                else if (R0926HuntPush.IsRelay(intent.Call<string>("getStringExtra", "msg_type")))
                {
                    if (int.TryParse(intent.Call<string>("getStringExtra", "team_id"), out int relayTeam)) R0926HuntPush.OpenRelay(relayTeam);   // 그 팀 릴레이 화면으로 (FCM 콜백과 두 길로 와도 한 번만)
                    intent.Call("removeExtra", "msg_type");
                }
                else if (R0926ShopLinks.IsShop(intent.Call<string>("getStringExtra", "msg_type")))
                {
                    var data = new Dictionary<string, string>();
                    foreach (var k in new[] { "msg_type", "order_no", "status", "shop_id" })
                    {
                        string v = intent.Call<string>("getStringExtra", k);
                        if (v != null) data[k] = v;
                    }
                    R0926ShopLinks.Push(data, true);   // 그 주문 · 사장님 화면으로 (FCM 콜백과 두 길로 와도 한 번만)
                    intent.Call("removeExtra", "msg_type");
                }
                else if (intent.Call<string>("getStringExtra", "notification_type") == "follow")
                {
                    R0926HuntPush.OpenFollowers(intent.Call<string>("getStringExtra", "from_username"), false);
                    intent.Call("removeExtra", "notification_type");
                }
                else if (R0926HuntPush.IsChat(intent.Call<string>("getStringExtra", "type")))
                {
                    R0926HuntPush.OpenChat(intent.Call<string>("getStringExtra", "type"), intent.Call<string>("getStringExtra", "sender_id"), intent.Call<string>("getStringExtra", "sender_username"));
                    intent.Call("removeExtra", "type");
                }
            }
        }
        catch (Exception ex)
        {
            Debug.LogError($"[FirebaseNotification] launch intent: {ex.Message}");
        }
    }
#endif

#if UNITY_IOS
    // 누른 알림이 바뀌었으면 — 보물찾기면 그 게임으로, 새 팔로워면 내 팔로워 탭으로. 앱을 보는 중 뜬 배너를 누른 것도 여기서만 안다
    // (받는 콜백(OnRemoteNotificationReceived)을 달면 보는 중 배너가 아예 안 뜬다)
    private void CheckResponded()
    {
        var notification = Unity.Notifications.iOS.iOSNotificationCenter.GetLastRespondedNotification();
        if (notification == null || notification.Identifier == lastRespondedId) return;
        lastRespondedId = notification.Identifier;
        if (!R0926HuntPush.Open(notification.UserInfo) && !R0926ShopLinks.Open(notification.UserInfo)
            && !R0926HuntPush.OpenFollow(notification.UserInfo)) R0926HuntPush.OpenChat(notification.UserInfo);
    }

    private IEnumerator WatchResponded()
    {
        var wait = new WaitForSecondsRealtime(1.5f);
        while (true)
        {
            yield return wait;
            if (Application.isFocused) CheckResponded();
        }
    }
#endif

    /// <summary>
    /// 포그라운드 복귀 시 서버에서 놓친 관리자 메시지 복구
    /// 백그라운드에서 OnMessageReceived가 호출되지 않아 메시지 저장이 안 된 경우 보완
    /// </summary>
    private IEnumerator RecoverAdminMessagesFromServer()
    {
        // 약간의 딜레이 (다른 초기화가 끝난 후 실행)
        yield return new WaitForSeconds(1.5f);

        var manager = GetMessagePanelManager();
        if (manager == null) yield break;

        // 마지막 관리자 메시지 수신 시간 (PlayerPrefs에 저장)
        // LastAdminMsgRecoveryTime과 AdminBroadcastLastReadTime 중 더 최신 값 사용
        // → 이미 읽은 오래된 메시지를 서버에서 가져오지 않음
        string lastRecoveryTime = PlayerPrefs.GetString("LastAdminMsgRecoveryTime", "");
        string lastReadTime2 = PlayerPrefs.GetString("AdminBroadcastLastReadTime", "");
        string lastAdminMsgTime = lastRecoveryTime;
        if (!string.IsNullOrEmpty(lastReadTime2))
        {
            if (string.IsNullOrEmpty(lastAdminMsgTime) || string.Compare(lastReadTime2, lastAdminMsgTime) > 0)
            {
                lastAdminMsgTime = lastReadTime2;
            }
        }
        string url = $"{ApiConfig.MAIN_SERVER}/api/admin-messages/recent";
        string query = string.IsNullOrEmpty(lastAdminMsgTime) ? "" : "since=" + UnityWebRequest.EscapeURL(lastAdminMsgTime);
        string spot = MessagePanelManager.RoughSpot();   // 지역 알림은 반경 안 기기에서만 되살린다
        if (spot != null) query = query.Length > 0 ? query + "&" + spot : spot;
        if (query.Length > 0) url += "?" + query;


        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                string responseText = request.downloadHandler.text;
                var response = JsonUtility.FromJson<AdminMessageResponse>(responseText);

                if (response != null && response.success && response.messages != null && response.messages.Count > 0)
                {
                    int recoveredCount = 0;
                    string latestTime = lastAdminMsgTime;

                    // 숨김 처리된 메시지 ID 확인 (삭제한 관리자 메시지 재복구 방지)
                    int hiddenMaxId = PlayerPrefs.GetInt("HiddenAdminBroadcastMaxId", 0);

                    // 이미 읽은 메시지 시간 확인 (읽음 표시된 메시지 재복구 시 unread 방지)
                    string lastReadTimeStr = PlayerPrefs.GetString("AdminBroadcastLastReadTime", "");
                    DateTime lastReadTime = DateTime.MinValue;
                    if (!string.IsNullOrEmpty(lastReadTimeStr))
                    {
                        DateTime.TryParse(lastReadTimeStr, out lastReadTime);
                    }

                    // 오래된 순서로 처리 (리스트는 DESC로 오므로 역순으로)
                    for (int i = response.messages.Count - 1; i >= 0; i--)
                    {
                        var msg = response.messages[i];

                        // 숨김 처리된 메시지는 스킵 (사용자가 삭제한 관리자 메시지)
                        if (msg.id > 0 && msg.id <= hiddenMaxId)
                        {
                            continue;
                        }

                        string senderId = msg.sender_id ?? "3";
                        string senderName = msg.sender_username ?? "WOOPANG";
                        string msgTitle = msg.title ?? "";
                        string msgBody = msg.body ?? "";
                        string createdAt = msg.created_at ?? "";

                        // 이미 읽은 메시지인지 확인 (created_at <= AdminBroadcastLastReadTime)
                        bool isAlreadyRead = false;
                        if (lastReadTime > DateTime.MinValue && !string.IsNullOrEmpty(createdAt))
                        {
                            DateTime msgTime;
                            if (DateTime.TryParse(createdAt, out msgTime))
                            {
                                isAlreadyRead = msgTime <= lastReadTime;
                            }
                        }

                        // 제목+내용 합치기
                        string combinedMsg = !string.IsNullOrEmpty(msgTitle) ? $"<b>{msgTitle}</b>\n{msgBody}" : msgBody;

                        // 이미 처리된 메시지인지 중복 체크 (내용+시간 기반)
                        string dupKey = $"admin_{msgBody}_{createdAt}";
                        if (processedMessageIds.Contains(dupKey)) continue;
                        RememberProcessed(dupKey);

                        // 대화 목록에 추가/업데이트
                        try
                        {
                            if (isAlreadyRead)
                            {
                                // 이미 읽은 메시지: 대화 목록에는 추가하되 unread 증가 없이
                                manager.AddOrUpdateConversationFromPush(senderId, senderName, combinedMsg, null, true);
                            }
                            else
                            {
                                manager.AddOrUpdateConversationFromPush(senderId, senderName, combinedMsg);
                            }
                            recoveredCount++;
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning($"[WP_PUSH] RecoverAdmin 메시지 추가 실패: {ex.Message}");
                        }

                        // 가장 최근 시간 추적
                        if (string.Compare(createdAt, latestTime) > 0)
                            latestTime = createdAt;
                    }

                    // 마지막 복구 시간 저장
                    if (!string.IsNullOrEmpty(latestTime))
                    {
                        PlayerPrefs.SetString("LastAdminMsgRecoveryTime", latestTime);
                        PlayerPrefs.Save();
                    }

                    if (recoveredCount > 0)
                    {
                    }
                }
            }
            else
            {
                Debug.LogWarning($"[WP_PUSH] RecoverAdmin API 실패: {request.error}");
            }
        }

        // chatRoomPanel이 열려있고 WOOPANG 채팅방이면 리프레시
        if (manager != null)
        {
            manager.RefreshChatRoomIfNeeded("3");
        }
    }

    // 활성 알림 스마트 관리
    private void ManageActiveNotifications()
    {
#if UNITY_ANDROID
        // 만료된 알림 ID 정리
        CleanExpiredNotificationIds();

        // 최대 개수 초과 시 오래된 알림 삭제
        while (activeNotificationIds.Count >= MAX_ACTIVE_NOTIFICATIONS)
        {
            int oldestId = activeNotificationIds[0];
            AndroidNotificationCenter.CancelNotification(oldestId);
            activeNotificationIds.RemoveAt(0);
        }
#endif
    }

    // 만료된 알림 ID 정리
    private void CleanExpiredNotificationIds()
    {
        // Android에서 이미 만료된 알림들은 자동으로 사라지므로
        // 너무 오래된 ID들은 리스트에서 제거
        if (activeNotificationIds.Count > MAX_ACTIVE_NOTIFICATIONS * 2)
        {
            // 절반만 남기고 나머지 제거
            int removeCount = activeNotificationIds.Count - MAX_ACTIVE_NOTIFICATIONS;
            activeNotificationIds.RemoveRange(0, removeCount);
        }
    }

    // 모든 알림 정리 (앱 종료 시 호출)
    public void ClearAllNotifications()
    {
#if UNITY_ANDROID
        foreach (int notificationId in activeNotificationIds)
        {
            AndroidNotificationCenter.CancelNotification(notificationId);
        }
#endif
        activeNotificationIds.Clear();
    }

#if UNITY_ANDROID
    // 자동 알림 정리 시스템 (시간 기반)
    private void StartNotificationCleanup()
    {
        StartCoroutine(NotificationCleanupLoop());
    }

    private IEnumerator NotificationCleanupLoop()
    {
        while (true)
        {
            yield return new WaitForSeconds(180); // 3분마다 정리

            // 오래된 알림들 자동 삭제 (포그라운드: 5분, 백그라운드: 3분)
            AutoCleanOldNotifications();
        }
    }

    // 시간 기반 알림 자동 정리
    private void AutoCleanOldNotifications()
    {
        if (activeNotificationIds.Count > 0)
        {
            // 가장 오래된 알림부터 삭제 (새로운 알림을 위한 공간 확보)
            int notificationsToRemove = Mathf.Max(0, activeNotificationIds.Count - MAX_ACTIVE_NOTIFICATIONS + 1);

            for (int i = 0; i < notificationsToRemove; i++)
            {
                if (activeNotificationIds.Count > 0)
                {
                    int oldestId = activeNotificationIds[0];
                    AndroidNotificationCenter.CancelNotification(oldestId);
                    activeNotificationIds.RemoveAt(0);
                }
            }
        }
    }
#endif

    private float CalculateDistance(float lat1, float lon1, float lat2, float lon2)
    {
        const float R = 6371000;
        float dLat = (lat2 - lat1) * Mathf.Deg2Rad;
        float dLon = (lon2 - lon1) * Mathf.Deg2Rad;
        float a = Mathf.Sin(dLat / 2) * Mathf.Sin(dLat / 2) +
                  Mathf.Cos(lat1 * Mathf.Deg2Rad) * Mathf.Cos(lat2 * Mathf.Deg2Rad) *
                  Mathf.Sin(dLon / 2) * Mathf.Sin(dLon / 2);
        float c = 2 * Mathf.Atan2(Mathf.Sqrt(a), Mathf.Sqrt(1 - a));
        return R * c;
    }

    [Serializable]
    private class NativeMessageData
    {
        public string title;
        public string body;
        public string latitude;
        public string longitude;
        public string radius;
        public string msg_type;
        public string type;
        public string sender_id;
        public string sender_username;
        public string sender;
    }

    public void OnNativeMessageReceived(string message)
    {
        if (string.IsNullOrEmpty(message)) return;

        string title = "";
        string body = "";
        float targetLat = 0f;
        float targetLon = 0f;
        float radius = 0f;
        string msgType = "";
        string senderId = "";
        string senderUsername = "";

        // 1. Try JSON parsing
        if (message.Trim().StartsWith("{"))
        {
            try
            {
                var data = JsonUtility.FromJson<NativeMessageData>(message);
                if (data != null)
                {
                    title = data.title;
                    body = data.body;
                    float.TryParse(data.latitude, out targetLat);
                    float.TryParse(data.longitude, out targetLon);
                    float.TryParse(data.radius, out radius);
                    
                    msgType = !string.IsNullOrEmpty(data.msg_type) ? data.msg_type : data.type;
                    senderId = data.sender_id;
                    senderUsername = !string.IsNullOrEmpty(data.sender_username) ? data.sender_username : data.sender;

                    ProcessNativeMessage(title, body, targetLat, targetLon, radius, msgType, senderId, senderUsername);
                    return;
                }
            }
            catch (Exception ex)
            {
                Debug.LogError($"[FirebaseNotification] JSON parse error: {ex.Message}");
            }
        }

        // 2. Try Pipe-separated parsing (Legacy)
        if (message.Contains("|"))
        {
            string[] parts = message.Split('|');
            if (parts.Length >= 2)
            {
                title = parts[0];
                body = parts[1];

                if (parts.Length >= 5)
                {
                    if (float.TryParse(parts[2], out targetLat) &&
                        float.TryParse(parts[3], out targetLon))
                    {
                        float.TryParse(parts[4], out radius);
                    }
                }
                
                ProcessNativeMessage(title, body, targetLat, targetLon, radius);
            }
        }
    }

    private void ProcessNativeMessage(string title, string body, float targetLat, float targetLon, float radius, string msgType = "", string senderId = "", string senderUsername = "")
    {

        // DM Handling
        if (msgType == "dm" || msgType == "DM")
        {
            var manager = FindFirstObjectByType<MessagePanelManager>();
            if (manager != null && !string.IsNullOrEmpty(senderId))
            {
                string messageContent = body;
                if (!string.IsNullOrEmpty(senderUsername) && messageContent.StartsWith(senderUsername + ": "))
                {
                    messageContent = messageContent.Substring(senderUsername.Length + 2);
                }

                manager.AddOrUpdateConversationFromPush(senderId, senderUsername, messageContent);

                // chatRoomPanel에서 해당 상대와 대화 중이면 인앱 배너 억제
                if (!tappedChat && !manager.IsChatRoomOpenForUser(senderId))
                {
                    ShowInAppNotification(title, body, senderId, senderUsername);
                }
                else
                {
                }
            }
            return;
        }

        // === 관리자 브로드캐스트 처리 (iOS) ===
        if (msgType == "admin_broadcast")
        {
            string adminSenderId = !string.IsNullOrEmpty(senderId) ? senderId : "3";
            string adminSenderName = !string.IsNullOrEmpty(senderUsername) ? senderUsername : "WOOPANG";

            // 제목+내용 합쳐서 전달
            string iosCombinedMsg = !string.IsNullOrEmpty(title) ? $"<b>{title}</b>\n{body}" : body;


            var manager = FindFirstObjectByType<MessagePanelManager>();
            if (manager != null)
            {
                try
                {
                    manager.AddOrUpdateConversationFromPush(adminSenderId, adminSenderName, iosCombinedMsg);
                }
                catch (Exception ex)
                {
                    Debug.LogWarning($"[WP_PUSH] iOS admin_broadcast 저장 실패: {ex.Message}");
                }
            }

            // iOS 포그라운드에서 인앱 배너 표시 (관리자 채팅방 열려있으면 억제)
            if (Application.isFocused)
            {
                if (!tappedChat && (manager == null || !manager.IsChatRoomOpenForUser(adminSenderId)))
                {
                    ShowInAppNotification(title, body, adminSenderId, adminSenderName);
                }
                else
                {
                }
            }

            DateTime ts = DateTime.Now;
            string msgId = GenerateMessageId(title, body, ts);
            MarkMessageAsProcessed(msgId, title, body, ts);
            return;
        }

        // === 업로드 완료/승인 알림 처리 (iOS) ===
        if (msgType == "upload_complete" || msgType == "upload_approved")
        {
            var manager = FindFirstObjectByType<MessagePanelManager>();
            if (manager != null)
            {
                DateTime ts = DateTime.Now;
                string msgId = GenerateMessageId(title, body, ts);
                manager.AddLocationNotificationFromPush(title, body, msgId);
                MarkMessageAsProcessed(msgId, title, body, ts);
            }
            return;
        }

        string distanceString = "";

        if (targetLat != 0 && targetLon != 0)
        {
            bool alreadyHasDistance = title.Contains(" - ") && (title.EndsWith("m") || title.EndsWith("km"));

            if (alreadyHasDistance)
            {
                int lastDashIndex = title.LastIndexOf(" - ");
                if (lastDashIndex > 0)
                {
                    distanceString = title.Substring(lastDashIndex + 3);
                }
            }
            else
            {
                if (isLocationServiceEnabled && currentUserLocation != Vector2.zero)
                {
                    float distance = CalculateDistanceInMeters(
                        currentUserLocation.x, currentUserLocation.y,
                        targetLat, targetLon
                    );

                    distanceString = FormatDistance(distance);
                    title = $"{title} - {distanceString}";
                }
            }
        }

        DateTime timestamp = DateTime.Now;
        string messageId = GenerateMessageId(title, body, timestamp);

        // MessagePanelManager에 시스템 알림 추가
        if (MessagePanelManager.Instance != null)
        {
            MessagePanelManager.Instance.AddLocationNotificationFromPush(
                title, body, messageId, targetLat, targetLon, radius, distanceString, msgType == "follow" ? senderUsername : null);
        }

        // 중복 방지용 메시지 ID 저장
        MarkMessageAsProcessed(messageId, title, body, timestamp);
    }

    public void OnNativeTokenReceived(string token)
    {
        currentFCMToken = token;

        PlayerPrefs.SetString("FCMToken", token);
        PlayerPrefs.Save();
    
        StartCoroutine(SendTokenToServer(token));
    }

    private IEnumerator CheckBackgroundNotificationOnStartup()
    {
        yield return new WaitForSeconds(3f);
        yield return StartCoroutine(CheckBackgroundNotification());
    }

    private bool IsDuplicateMessage(string title, string body)
    {
        string messageKey = $"{title}_{body}";
        DateTime currentTime = DateTime.Now;

        var expiredKeys = new List<string>();
        foreach (var kvp in recentMessageTracker)
        {
            if ((currentTime - kvp.Value).TotalSeconds > DuplicateMessageTimeWindow)
            {
                expiredKeys.Add(kvp.Key);
            }
        }
        foreach (var key in expiredKeys)
        {
            recentMessageTracker.Remove(key);
        }

        if (recentMessageTracker.ContainsKey(messageKey))
        {
            return true;
        }

        recentMessageTracker[messageKey] = currentTime;
        return false;
    }

    private string GetCurrentDistance(float messageLat, float messageLon)
    {
        if (!Input.location.isEnabledByUser || !isLocationServiceEnabled)
        {
            return R0926LocalizedText.Say("위치 꺼짐", "Location off", "位置情報オフ", "定位已关闭", "Ubicación desactivada");
        }

        if (messageLat == 0f && messageLon == 0f)
        {
            return "";
        }

        if (currentUserLocation == Vector2.zero)
        {
            return "";
        }

        float distance = CalculateDistanceInMeters(
            currentUserLocation.x, currentUserLocation.y,
            messageLat, messageLon
        );

        return FormatDistance(distance);
    }

    private float CalculateDistanceInMeters(float lat1, float lon1, float lat2, float lon2)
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

    private string FormatDistance(float distanceInMeters)
    {
        if (distanceInMeters < 1000f)
        {
            return $"{Mathf.RoundToInt(distanceInMeters)}m";
        }
        else if (distanceInMeters < 10000f)
        {
            return $"{(distanceInMeters / 1000f):F1}km";
        }
        else
        {
            return $"{Mathf.RoundToInt(distanceInMeters / 1000f)}km";
        }
    }

    private string ExtractDistanceFromTitle(string title)
    {
        if (string.IsNullOrEmpty(title)) return "";
    
        int dashIndex = title.LastIndexOf(" - ");
        if (dashIndex > 0 && dashIndex < title.Length - 3)
        {
            return title.Substring(dashIndex + 3);
        }
    
        return "";
    }


    /// <summary>
    /// 로그인 시 토큰에 user_id 연결하여 재등록
    /// </summary>
    public void RegisterTokenWithUserId(string userId)
    {
        if (string.IsNullOrEmpty(currentFCMToken))
        {
            string savedToken = PlayerPrefs.GetString("FCMToken", "");
            if (!string.IsNullOrEmpty(savedToken))
            {
                currentFCMToken = savedToken;
            }
        }

        if (!string.IsNullOrEmpty(currentFCMToken))
        {
            StartCoroutine(SendTokenToServerWithUserId(currentFCMToken, userId));
        }
    }

    /// <summary>
    /// 로그아웃 시 토큰에서 user_id 제거
    /// </summary>
    public void UnregisterUserFromToken(string userId = null)
    {
        StartCoroutine(UnregisterUserFromTokenCoroutine(userId));
    }

    private IEnumerator SendTokenToServerWithUserId(string token, string userId)
    {
        if (string.IsNullOrEmpty(token))
        {
            yield break;
        }

        yield return WaitForTokenLocation();
        // 기다리는 사이 로그아웃했거나 다른 아이디로 들어왔으면 이 계정으로 잇지 않는다 (새 로그인이 따로 잇는다)
        if (LoginManager.Instance != null && LoginManager.Instance.CurrentUser?.id != userId) yield break;

        WWWForm form = new WWWForm();
        form.AddField("token", token);
        form.AddField("device_id", SystemInfo.deviceUniqueIdentifier);
        form.AddField("device_name", SystemInfo.deviceName);
        form.AddField("device_model", SystemInfo.deviceModel);
        form.AddField("os_version", SystemInfo.operatingSystem);
        form.AddField("app_version", Application.version);

        if (!string.IsNullOrEmpty(userId) && userId != "0")
        {
            form.AddField("user_id", userId);
        }

#if UNITY_IOS
        form.AddField("platform", "ios");
#elif UNITY_ANDROID
        form.AddField("platform", "android");
#else
        form.AddField("platform", "unknown");
#endif

        AddTokenLocation(form);

        UnityWebRequest request = UnityWebRequest.Post(Api(ApiConfig.REGISTER_TOKEN), form);
        request.timeout = 10;

        yield return request.SendWebRequest();

    }

    private IEnumerator UnregisterUserFromTokenCoroutine(string userId)
    {
        WWWForm form = new WWWForm();
        form.AddField("device_id", SystemInfo.deviceUniqueIdentifier);

        if (!string.IsNullOrEmpty(userId))
        {
            form.AddField("user_id", userId);
        }

        string unregisterUrl = Api(ApiConfig.MAIN_SERVER + "/unregister-user-token");
        UnityWebRequest request = UnityWebRequest.Post(unregisterUrl, form);
        request.timeout = 10;

        yield return request.SendWebRequest();
    }

#if UNITY_ANDROID
    private string CalculateMessageDistance(Firebase.Messaging.FirebaseMessage message)
    {
        try
        {
            if (!Input.location.isEnabledByUser || !isLocationServiceEnabled)
            {
                return "";
            }

            if (currentUserLocation == Vector2.zero)
            {
                return "";
            }

            if (message.Data == null)
            {
                return "";
            }

            if (!message.Data.ContainsKey("latitude") || !message.Data.ContainsKey("longitude"))
            {
                return "";
            }

            string latStr = message.Data["latitude"];
            string lonStr = message.Data["longitude"];

            if (!float.TryParse(latStr, out float targetLat) || !float.TryParse(lonStr, out float targetLon))
            {
                return "";
            }

            if (targetLat == 0f && targetLon == 0f)
            {
                return "";
            }

            float distance = CalculateDistanceInMeters(
                currentUserLocation.x, currentUserLocation.y,
                targetLat, targetLon
            );

            string formattedDistance = FormatDistance(distance);
            return formattedDistance;
        }
        catch (System.Exception)
        {
            return "";
        }
    }
#endif

    #region 인앱 알림 배너

    /// <summary>
    /// MessagePanelManager 인스턴스를 안전하게 가져옴
    /// </summary>
    private MessagePanelManager GetMessagePanelManager()
    {
        if (MessagePanelManager.Instance != null)
            return MessagePanelManager.Instance;

        // Instance가 null이면 FindFirstObjectByType으로 찾기
        return FindFirstObjectByType<MessagePanelManager>();
    }

    /// <summary>
    /// 인앱 알림 배너 표시 (iOS만 - Android는 시스템 알림으로 충분)
    /// </summary>
    public void ShowInAppNotification(string title, string body, string userId = "", string username = "")
    {
#if UNITY_IOS
        // iOS만 인앱 배너 표시 (Android는 포그라운드에서도 시스템 상단 알림이 표시되므로 불필요)
        if (notificationBanner == null)
        {
            CreateNotificationBannerUI();
        }

        if (notificationBanner == null)
        {
            return;
        }

        // 클릭 시 열 대화 정보 저장
        pendingOpenUserId = userId;
        pendingOpenUsername = username;

        // 텍스트 설정
        if (bannerTitleText != null)
            bannerTitleText.text = title;
        if (bannerBodyText != null)
            bannerBodyText.text = body;

        // 기존 코루틴 중지
        if (bannerCoroutine != null)
        {
            StopCoroutine(bannerCoroutine);
        }

        // 배너 표시 코루틴 시작
        bannerCoroutine = StartCoroutine(ShowBannerCoroutine());
#endif
    }

    private IEnumerator ShowBannerCoroutine()
    {
        if (notificationBanner == null || bannerRectTransform == null)
            yield break;

        // 배너 활성화 및 초기 위치 (화면 위로 숨김)
        notificationBanner.SetActive(true);
        bannerRectTransform.anchoredPosition = new Vector2(0, bannerHeight);

        // 슬라이드 다운
        float targetY = 0f;
        while (bannerRectTransform.anchoredPosition.y > targetY + 1f)
        {
            float newY = Mathf.MoveTowards(bannerRectTransform.anchoredPosition.y, targetY, bannerSlideSpeed * Time.deltaTime);
            bannerRectTransform.anchoredPosition = new Vector2(0, newY);
            yield return null;
        }
        bannerRectTransform.anchoredPosition = new Vector2(0, targetY);

        // 표시 유지
        yield return new WaitForSeconds(bannerDisplayDuration);

        // 슬라이드 업
        float hideY = bannerHeight;
        while (bannerRectTransform.anchoredPosition.y < hideY - 1f)
        {
            float newY = Mathf.MoveTowards(bannerRectTransform.anchoredPosition.y, hideY, bannerSlideSpeed * Time.deltaTime);
            bannerRectTransform.anchoredPosition = new Vector2(0, newY);
            yield return null;
        }

        notificationBanner.SetActive(false);
    }

    /// <summary>
    /// 배너 클릭 시 호출
    /// </summary>
    public void OnNotificationBannerClicked()
    {
        // 배너 숨기기
        if (bannerCoroutine != null)
        {
            StopCoroutine(bannerCoroutine);
        }
        if (notificationBanner != null)
        {
            notificationBanner.SetActive(false);
        }

        // MessagePanel 열기
        var manager = GetMessagePanelManager();
        if (manager != null)
        {
            if (!string.IsNullOrEmpty(pendingOpenUserId))
            {
                // 특정 대화방 열기
                manager.OpenChatRoom(pendingOpenUserId, pendingOpenUsername);
            }
            else
            {
                // MessagePanel 열기
                manager.OpenMessagePanel();
            }
        }
    }

    /// <summary>
    /// 알림 배너 UI 동적 생성
    /// </summary>
    private void CreateNotificationBannerUI()
    {
        // Canvas 찾기
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            return;
        }

        // 배너 패널 생성
        notificationBanner = new GameObject("NotificationBanner");
        notificationBanner.transform.SetParent(canvas.transform, false);

        // RectTransform 설정 (화면 상단)
        bannerRectTransform = notificationBanner.AddComponent<RectTransform>();
        bannerRectTransform.anchorMin = new Vector2(0, 1);
        bannerRectTransform.anchorMax = new Vector2(1, 1);
        bannerRectTransform.pivot = new Vector2(0.5f, 1);
        bannerRectTransform.anchoredPosition = new Vector2(0, bannerHeight);
        bannerRectTransform.sizeDelta = new Vector2(0, bannerHeight);

        // 배경 이미지
        Image bgImage = notificationBanner.AddComponent<Image>();
        bgImage.color = new Color(0.15f, 0.15f, 0.2f, 0.95f);

        // 버튼 추가 (클릭 영역)
        bannerButton = notificationBanner.AddComponent<Button>();
        bannerButton.onClick.AddListener(OnNotificationBannerClicked);

        // 제목 텍스트
        GameObject titleObj = new GameObject("TitleText");
        titleObj.transform.SetParent(notificationBanner.transform, false);
        bannerTitleText = titleObj.AddComponent<Text>();
        bannerTitleText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bannerTitleText.fontSize = 32;
        bannerTitleText.fontStyle = FontStyle.Bold;
        bannerTitleText.color = Color.white;
        bannerTitleText.alignment = TextAnchor.MiddleLeft;

        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0, 0.5f);
        titleRect.anchorMax = new Vector2(1, 1);
        titleRect.offsetMin = new Vector2(20, 10);
        titleRect.offsetMax = new Vector2(-20, -10);

        // 내용 텍스트
        GameObject bodyObj = new GameObject("BodyText");
        bodyObj.transform.SetParent(notificationBanner.transform, false);
        bannerBodyText = bodyObj.AddComponent<Text>();
        bannerBodyText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        bannerBodyText.fontSize = 26;
        bannerBodyText.color = new Color(0.8f, 0.8f, 0.8f, 1f);
        bannerBodyText.alignment = TextAnchor.MiddleLeft;

        RectTransform bodyRect = bodyObj.GetComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0, 0);
        bodyRect.anchorMax = new Vector2(1, 0.5f);
        bodyRect.offsetMin = new Vector2(20, 10);
        bodyRect.offsetMax = new Vector2(-20, -5);

        // 폰트 로드 시도 (AppleSDGothicNeoM) - cached static field
        Font customFont = CachedFont;
        if (customFont != null)
        {
            bannerTitleText.font = customFont;
            bannerBodyText.font = customFont;
        }

        // 초기에는 숨김
        notificationBanner.SetActive(false);

        // 가장 앞에 표시
        notificationBanner.transform.SetAsLastSibling();
    }

    /// <summary>
    /// 배너 RectTransform 초기화
    /// </summary>
    private void InitializeBannerRect()
    {
        if (notificationBanner != null && bannerRectTransform == null)
        {
            bannerRectTransform = notificationBanner.GetComponent<RectTransform>();
        }
    }

    #endregion

    void OnDestroy()
    {
        Input.location.Stop();

        // 모든 활성 알림 정리
        ClearAllNotifications();

#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            FirebaseMessaging.TokenReceived -= OnTokenReceived;
            FirebaseMessaging.MessageReceived -= OnMessageReceived;
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Error unregistering Firebase events: {ex.Message}");
        }
#endif
    }
}