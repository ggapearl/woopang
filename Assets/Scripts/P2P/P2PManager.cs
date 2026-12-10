/*
 * WOOPANG P2P User Tracking Manager
 * 실시간 사용자 위치 추적 및 AR 아바타 생성
 * REST API 기반 폴링 방식 (WebSocket 대체)
 *
 * Author: Claude (Anthropic AI)
 * Date: 2026-01-01
 */

using UnityEngine;
using UnityEngine.Networking;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Linq;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Google.XR.ARCoreExtensions;
using Google.XR.ARCoreExtensions.GeospatialCreator;

/// <summary>
/// 사용자 필터 모드
/// </summary>
public enum UserFilterMode
{
    All,            // 모든 사용자
    FollowingOnly,  // 내가 팔로우하는 사람만
    None            // 숨기기
}

/// <summary>
/// 내 위치 공개 모드
/// </summary>
public enum LocationVisibilityMode
{
    Public,         // 전체공개
    FollowingOnly,  // 내가 팔로우하는 사람들에게만 공개
    Private         // 비공개
}

[Serializable]
public class NearbyUserData
{
    public string user_id;
    public string username;
    public double latitude;
    public double longitude;
    public double altitude;
    public string avatar_url;
    public string avatar_glb_url;   // 프로필에서 3D 로 보이게 한 사람만 — 비면 사진 원
    public string bio;
    public float distance;
    public string visibility_mode;  // 그 사람의 공개 범위 "public" · "followingonly" — 목록 사진 테두리 색 (11-17 D2). 서버가 안 보내면 비어 있다 → 전체공개 색
}

[Serializable]
public class UserPositionUpdate
{
    public string user_id;
    public double latitude;
    public double longitude;
    public double altitude;
}

[Serializable]
public class UserRegistration
{
    public string user_id;
    public string username;
    public string avatar_url;
    public string bio;
}

public class P2PManager : MonoBehaviour
{
    // Singleton
    public static P2PManager Instance { get; private set; }

#if UNITY_EDITOR
    public static string EditorBase;   // 플레이 시험 — 위치 등록·팔로잉 목록을 내 PC 시험 서버로 (운영 서버에 시험 아이디로 묻지 않게)
    private static string Api(string url) => string.IsNullOrEmpty(EditorBase) ? url : EditorBase + url.Substring(ApiConfig.MAIN_SERVER.Length);
    private static bool EditorTesting => !string.IsNullOrEmpty(EditorBase);   // 에디터엔 위치 권한 알림이 없다 — 시험 서버로 돌릴 때만 권한을 기다리지 않는다
#else
    private static string Api(string url) => url;
    private const bool EditorTesting = false;
#endif

    [Header("Server Configuration")]
    [SerializeField] private float foregroundUpdateInterval = 5f;   // 포그라운드: 5초
    [SerializeField] private float backgroundUpdateInterval = 10f;  // 백그라운드: 10초
    [SerializeField] private bool autoConnect = true;               // 자동 연결

    [Header("User Avatar Settings")]
    [SerializeField] private GameObject userAvatarPrefab;        // P2P_User.prefab
    [SerializeField] private int maxVisibleUsers = 100;          // 최대 표시 사용자 수
    [SerializeField] private float maxTrackingDistance = 1000f;  // 1km
    [SerializeField] private int initialPoolSize = 10;           // 초기 풀 크기

    [Header("User Filter Settings")]
    [SerializeField] private UserFilterMode userFilterMode = UserFilterMode.All;  // 사용자 필터 모드

    [Header("Debug")]
    [SerializeField] private bool showDebugLogs = true;

    // User tracking
    private Dictionary<string, GameObject> activeUserAvatars = new Dictionary<string, GameObject>();
    private Dictionary<string, NearbyUserData> nearbyUsersData = new Dictionary<string, NearbyUserData>();
    private float nearbyAt;   // 근처 사람 목록을 마지막으로 받은 때 — 비공개로 바꿔 더 안 받으면 그 뒤로 남은 자리는 쓰지 않는다
    private Queue<GameObject> avatarPool = new Queue<GameObject>();
    private ARObjectZoomController zoomController;   // 핀치 줌 배율 — 새로 뜨는 사람 오브젝트도 지금 배율로

    // Current user data
    private string currentUserId;
    private string currentUsername;
    private double currentLatitude;
    private double currentLongitude;
    private double currentAltitude;

    // Geospatial tracking
    private AREarthManager earthManager;

    // Coroutines
    private Coroutine positionUpdateCoroutine;

    // State
    private bool isRegistered = false;
    private bool connectReady;   // 위치 준비까지 끝났다 — 그 뒤 로그인이 바뀌면 바로 다시 등록한다
    private bool isInBackground = false;
    private float currentUpdateInterval => isInBackground ? backgroundUpdateInterval : foregroundUpdateInterval;

    // Statistics
    public int NearbyUsersCount => activeUserAvatars.Count;
    /// <summary>띄운 사람 오브젝트 (키 user_id) — 가까이 모달(R0926NearModal)이 다섯 매니저의 것과 같이 본다</summary>
    public Dictionary<string, GameObject> GetActiveAvatars() => activeUserAvatars;
    public bool IsActive => isRegistered;

    void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        locationVisibilityMode = LoadVisibility();

        // Initialize pool
        InitializeAvatarPool();
    }

    void Start()
    {
        earthManager = FindFirstObjectByType<AREarthManager>();

        // 지도 친구 (11-17 D1) — 목록처럼 AR 에도. 친구 자리가 새로 오거나 유효시간을 바꾸면 바로 다시 맞춘다
        R0926FriendsMap.SharedChanged += RefreshMapFriends;
        R0926PeopleSettings.Changed += RefreshMapFriends;
        StartCoroutine(MapFriendsLoop());
        StartRevalidate();

        if (autoConnect)
        {
            StartCoroutine(AutoConnectWhenReady());
        }
    }

    /// <summary>
    /// 초기 아바타 풀 생성
    /// </summary>
    private void InitializeAvatarPool()
    {
        if (userAvatarPrefab == null)
        {
            LogWarning("User avatar prefab not assigned!");
            return;
        }

        for (int i = 0; i < initialPoolSize; i++)
        {
            GameObject avatar = Instantiate(userAvatarPrefab, Vector3.zero, Quaternion.identity);

            avatar.SetActive(false);
            avatar.transform.SetParent(transform);
            avatarPool.Enqueue(avatar);
        }

        Log($"Initialized avatar pool with {initialPoolSize} avatars");
    }

    /// <summary>
    /// GPS 준비되면 자동 연결
    /// </summary>
    private IEnumerator AutoConnectWhenReady()
    {
        // Wait for LoginManager to be ready
        LoginManager loginManager = null;
        while (loginManager == null)
        {
            loginManager = FindFirstObjectByType<LoginManager>();
            yield return new WaitForSeconds(0.5f);
        }

        // 로그인이 바뀌면 그 계정으로 다시 — 예전엔 아래에서 한 번 받은 아이디를 끝까지 써서, 로그아웃하고 다른 아이디로
        // 들어가도 위치·팔로잉 목록이 처음 아이디로 오갔다 (10-21 대표님 「다른 아이디로 로그인했는데 서로 멀리 보이고 보물찾기 메시지도 안 온다」)
        loginManager.OnLoginStateChanged -= OnLoginStateChanged;
        loginManager.OnLoginStateChanged += OnLoginStateChanged;
        loginManager.OnLoggingOut -= OnLoggingOut;
        loginManager.OnLoggingOut += OnLoggingOut;

        // Wait for user login
        while (loginManager.CurrentUser == null || string.IsNullOrEmpty(loginManager.CurrentUser.id))
        {
            yield return new WaitForSeconds(0.5f);
        }

        // 기다리는 사이 로그인했으면 OnLoginStateChanged 가 이미 그 계정으로 맞춰 두었다 (팔로잉 목록도 그때 받는다)
        // 사람 칩이 로그인보다 먼저 '팔로잉'을 정해 두면 그땐 내 아이디가 없어 팔로잉 목록을 못 받았다 — 앱을 켤 때마다 '팔로잉'이 비어 있었다
        if (currentUserId != loginManager.CurrentUser.id) SwitchUser(loginManager.CurrentUser.id, loginManager.CurrentUser.username);

        Log($"User info loaded: {currentUsername} ({currentUserId})");

        // 위치 권한이 없으면 DataManager의 이벤트를 기다린 후 진행
        if (!Input.location.isEnabledByUser)
        {
            Log("위치 권한 없음 - DataManager.OnLocationPermissionGranted 대기 중...");
            bool permissionGranted = false;
            System.Action onGranted = () => permissionGranted = true;
            DataManager.OnLocationPermissionGranted += onGranted;
            yield return new WaitUntil(() => permissionGranted || EditorTesting);
            DataManager.OnLocationPermissionGranted -= onGranted;
            Log("위치 권한 획득 - P2P 연결 재개");
        }

        // Input.location 직접 시작 (다른 스크립트에서 아직 시작 안 했을 수 있음)
        if (Input.location.status == LocationServiceStatus.Stopped)
        {
            Log("Starting Input.location service for P2P...");
            Input.location.Start(10f, 1f);
        }

        // Wait for GPS to be ready (AREarthManager 또는 Input.location 둘 중 하나)
        float gpsWaitTime = 0f;
        float gpsMaxWait = 15f; // AREarthManager 대기
        float absoluteMaxWait = 30f; // 절대 최대 대기 시간
        bool gpsReady = false;

        while (!gpsReady)
        {
            // AREarthManager 트래킹 확인
            if (earthManager == null) earthManager = FindFirstObjectByType<AREarthManager>();
            if (earthManager != null && earthManager.EarthTrackingState == UnityEngine.XR.ARSubsystems.TrackingState.Tracking)
            {
                Log("AREarthManager GPS tracking ready");
                gpsReady = true;
                break;
            }

            // Fallback: Input.location이 작동 중이면 15초 후 진행
            if (gpsWaitTime >= gpsMaxWait && Input.location.status == LocationServiceStatus.Running)
            {
                Log($"AREarthManager not tracking after {gpsMaxWait}s, using Input.location fallback for P2P");
                gpsReady = true;
                break;
            }

            // 절대 타임아웃: GPS 없이도 등록 진행 (위치 업데이트는 나중에)
            if (gpsWaitTime >= absoluteMaxWait)
            {
                Log($"GPS not available after {absoluteMaxWait}s, proceeding with registration anyway (location status: {Input.location.status})");
                gpsReady = true;
                break;
            }

            gpsWaitTime += 1f;
            yield return new WaitForSeconds(1f);
        }

        Log("GPS ready, registering user...");
        connectReady = true;
        StartTracking();
    }

    /// <summary>
    /// P2P 추적 시작
    /// </summary>
    public void StartTracking()
    {
        if (string.IsNullOrEmpty(currentUserId))
        {
            LogWarning("User ID not set. Cannot start tracking.");
            return;
        }

        StartCoroutine(RegisterUser());
    }

    /// <summary>
    /// P2P 추적 중지
    /// </summary>
    public void StopTracking()
    {
        if (positionUpdateCoroutine != null)
        {
            StopCoroutine(positionUpdateCoroutine);
            positionUpdateCoroutine = null;
        }

        // Remove all avatars
        foreach (var kvp in activeUserAvatars.ToList())
        {
            RemoveUserAvatar(kvp.Key);
        }
        nearbyUsersData.Clear();   // 더 받지 않으니 근처 사람 목록도 비운다

        isRegistered = false;
        Log("P2P tracking stopped");
    }

    // 로그아웃하는 순간 — 토큰이 아직 있을 때 이 휴대폰이 보내던 그 계정의 위치를 서버에서 내리고 보내기를 멈춘다
    private void OnLoggingOut()
    {
        if (string.IsNullOrEmpty(currentUserId)) return;
        if (isRegistered) StartCoroutine(SendUnregisterRequest());   // 요청은 지금 토큰을 붙여 만든다 (보내는 건 그 뒤)
        SwitchUser(null, null);
    }

    // 로그인이 바뀌었다 — 새 아이디로 다시 등록해 위치·근처 사람·팔로잉 목록이 그 계정으로 오가게
    private void OnLoginStateChanged(bool loggedIn)
    {
        var user = loggedIn && LoginManager.Instance != null ? LoginManager.Instance.CurrentUser : null;
        string id = user != null && !string.IsNullOrEmpty(user.id) ? user.id : null;
        if (id == currentUserId) return;
        SwitchUser(id, user?.username);
        if (id != null && connectReady) StartTracking();
    }

    private void SwitchUser(string id, string username)
    {
        StopTracking();
        followingUserIds.Clear();
        lastFollowingCacheTime = -FOLLOWING_CACHE_DURATION;
        currentUserId = id;
        currentUsername = username;
        if (id != null && userFilterMode == UserFilterMode.FollowingOnly) StartCoroutine(RefreshFollowingList());
        UserFilterChanged?.Invoke();
    }

    /// <summary>
    /// 사용자 등록
    /// </summary>
    private IEnumerator RegisterUser()
    {
        UserRegistration reg = new UserRegistration
        {
            user_id = currentUserId,
            username = currentUsername,
            avatar_url = "",
            bio = ""
        };

        string json = JsonConvert.SerializeObject(reg);
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

        UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.P2P_REGISTER), "POST");
        LoginManager.ApplyAuth(request);   // P2P 서버가 토큰으로 사용자를 확인한다 (2026-09-27)
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        string forUser = currentUserId;
        yield return request.SendWebRequest();

        if (forUser != currentUserId)
        {
            request.Dispose();   // 그새 로그아웃·다른 아이디 — 앞 계정으로 위치를 보내기 시작하지 않는다
            yield break;
        }
        if (request.result == UnityWebRequest.Result.Success)
        {
            Log($"User registered successfully");
            isRegistered = true;

            // Start position updates
            if (positionUpdateCoroutine == null)
            {
                positionUpdateCoroutine = StartCoroutine(SendPositionUpdates());
            }
        }
        else
        {
            LogError($"Registration failed: {request.error}");
        }

        request.Dispose();
    }

    /// <summary>
    /// 주기적으로 위치 업데이트 전송 및 근처 사용자 조회
    /// </summary>
    private IEnumerator SendPositionUpdates()
    {
        while (isRegistered)
        {
            bool positionUpdated = false;
            var loc = Input.location.lastData;
            bool gps = Input.location.status == LocationServiceStatus.Running && UsableFix(loc);

            // AR(Geospatial) 값은 정확하고 휴대폰 GPS 와 어긋나지 않을 때만 — 지도에 보이는 내 자리가 GPS 라 남에게도 그 자리를 보낸다.
            // 실내·VPS 전에는 수백 m 틀어지고 AR 이 멈춘 사이엔 옛 자리에 머문다 (2026-10-21 두 휴대폰이 서로를 약 500m 떨어진 곳에 봤다)
            if (earthManager != null && earthManager.EarthTrackingState == UnityEngine.XR.ARSubsystems.TrackingState.Tracking)
            {
                var pose = earthManager.CameraGeospatialPose;
                if (pose.HorizontalAccuracy > 0 && pose.HorizontalAccuracy <= MaxGeoAccuracy
                    && (!gps || Meters(pose.Latitude, pose.Longitude, loc.latitude, loc.longitude) <= Mathf.Max(60f, loc.horizontalAccuracy * 2f)))
                {
                    currentLatitude = pose.Latitude;
                    currentLongitude = pose.Longitude;
                    currentAltitude = pose.Altitude;
                    positionUpdated = true;
                }
            }
            // GPS (AR 값이 흐리거나 AREarthManager가 작동 안할 때 - 포그라운드/백그라운드 모두)
            if (!positionUpdated && gps)
            {
                currentLatitude = loc.latitude;
                currentLongitude = loc.longitude;
                // iOS는 WGS84 타원체 고도 → MSL 보정 필요 (Android는 그대로)
                currentAltitude = GeoidHelper.NormalizeAltitude(loc.altitude, loc.latitude, loc.longitude);
                positionUpdated = true;
            }

            if (positionUpdated)
            {
                yield return StartCoroutine(UpdatePosition());
            }

            // 팔로잉만 보기 — 그새 팔로우·언팔로우했을 수 있다 (1분마다 다시 받는다)
            if (userFilterMode == UserFilterMode.FollowingOnly && Time.time - lastFollowingCacheTime > FOLLOWING_CACHE_DURATION)
                StartCoroutine(RefreshFollowingList());

            // 포그라운드/백그라운드에 따라 다른 간격 사용
            yield return new WaitForSeconds(currentUpdateInterval);
        }
    }

    // 앱을 켜거나 돌아온 직후의 GPS 값은 휴대폰에 남아 있던 예전 측정값일 수 있다 — 잠깐 켰다 끄면 그 옛 자리가
    // '방금'으로 저장돼 친구 지도에 24시간 남았다 (2026-10-11). 새 측정값을 본 뒤부터 보낸다.
    private const float MaxFixAccuracy = 500f;   // 이보다 흐린 값(대략 위치 권한·기지국 측위, 수 km)은 보내지 않는다
    private const float MaxGeoAccuracy = 20f;    // AR(Geospatial) 값은 이 안으로 정확할 때만 쓴다
    private bool fixTrusted;
    private double fixFirstStamp;
    private float fixWaitFrom = -1f;

    private void ResetFixGate()
    {
        fixTrusted = false;
        fixWaitFrom = -1f;
    }

    private bool UsableFix(LocationInfo loc)
    {
        if (loc.latitude == 0f && loc.longitude == 0f) return false;   // 첫 측정 전
        if (loc.horizontalAccuracy <= 0f || loc.horizontalAccuracy > MaxFixAccuracy) return false;
        if (fixTrusted) return true;
        if (fixWaitFrom < 0f) { fixWaitFrom = Time.realtimeSinceStartup; fixFirstStamp = loc.timestamp; }
        double age = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds - loc.timestamp;
        // 처음 본 뒤 새 측정값이 왔거나 · 2분 안에 잰 값이거나 · 30초를 기다려도 새 값이 없으면(가만히 있어 휴대폰이 새로 안 잰다) 믿는다
        fixTrusted = loc.timestamp != fixFirstStamp || (age > -60.0 && age < 120.0) || Time.realtimeSinceStartup - fixWaitFrom > 30f;
        return fixTrusted;
    }

    private static float Meters(double lat1, double lon1, double lat2, double lon2)
    {
        double x = (lon2 - lon1) * Math.Cos((lat1 + lat2) * 0.5 * Math.PI / 180.0), y = lat2 - lat1;
        return (float)(Math.Sqrt(x * x + y * y) * 111320.0);
    }

    /// <summary>
    /// 위치 업데이트 전송
    /// </summary>
    private IEnumerator UpdatePosition()
    {
        // 비공개 모드면 위치 업데이트 전송 안함
        if (locationVisibilityMode == LocationVisibilityMode.Private)
        {
            yield break;
        }

        // visibility_mode 포함하여 전송
        JObject posUpdate = new JObject
        {
            ["user_id"] = currentUserId,
            ["latitude"] = currentLatitude,
            ["longitude"] = currentLongitude,
            ["altitude"] = currentAltitude,
            ["visibility_mode"] = locationVisibilityMode.ToString().ToLower()
        };

        string json = posUpdate.ToString();
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

        UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.P2P_UPDATE_POSITION), "POST");
        LoginManager.ApplyAuth(request);   // P2P 서버가 토큰으로 사용자를 확인한다 (2026-09-27)
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();
        ServerHealth.Report(request);   // 5초 주기 요청 — 서버 응답 여부 판단에 같이 쓴다

        if (request.result == UnityWebRequest.Result.Success)
        {
            string responseText = request.downloadHandler.text;
            ProcessNearbyUsers(responseText);
        }
        else
        {
            LogWarning($"Position update failed: {request.error}");
        }

        request.Dispose();
    }

    /// <summary>
    /// 근처 사용자 목록 처리
    /// </summary>
    private void ProcessNearbyUsers(string jsonResponse)
    {
        try
        {
            JObject response = JObject.Parse(jsonResponse);
            JArray usersArray = (JArray)response["users"];

            if (usersArray == null) return;
            nearbyAt = Time.realtimeSinceStartup;

            List<string> currentNearbyUserIds = new List<string>();
            var inResponse = new HashSet<string>();

            foreach (JObject userObj in usersArray)
            {
                NearbyUserData userData = new NearbyUserData
                {
                    user_id = userObj["user_id"]?.ToString(),
                    username = userObj["username"]?.ToString(),
                    latitude = (double)(userObj["latitude"] ?? 0),
                    longitude = (double)(userObj["longitude"] ?? 0),
                    altitude = (double)(userObj["altitude"] ?? 0),
                    avatar_url = userObj["avatar_url"]?.ToString() ?? "",
                    avatar_glb_url = userObj["avatar_glb_url"]?.ToString() ?? "",
                    bio = userObj["bio"]?.ToString() ?? "",
                    distance = (float)(userObj["distance"] ?? 0),
                    visibility_mode = userObj["visibility_mode"]?.ToString() ?? ""
                };
                inResponse.Add(userData.user_id);
                // 목록 자료는 늘 남긴다 — 아바타를 띄우지 못해도(풀 · 최대 인원) 목록에는 보이게 (11-14)
                nearbyUsersData[userData.user_id] = userData;

                // 거리 및 필터 조건 확인 — 거리는 목록 거리 슬라이더와 같게 (11-17 D1)
                if (userData.distance <= PeopleRange && ShouldShowUser(userData.user_id))
                {
                    currentNearbyUserIds.Add(userData.user_id);
                    staleIds.Remove(userData.user_id);   // 지도 친구(마지막 자리)로 띄워 둔 사람이 앱을 켰다 — 이제 지금 자리

                    if (activeUserAvatars.ContainsKey(userData.user_id))
                    {
                        // Update existing avatar
                        UpdateUserAvatar(userData);
                    }
                    else if (activeUserAvatars.Count < maxVisibleUsers)
                    {
                        // Create new avatar
                        CreateUserAvatar(userData);
                    }
                }
            }

            // 지도 친구 — 지금 근처 사람에 없는 친구는 마지막 자리로 (목록과 같은 조건 · 11-17 D1). 내 자리를 모르면 띄워 둔 그대로
            var keep = new HashSet<string>(currentNearbyUserIds);
            if (!SyncMapFriends(keep)) keep.UnionWith(staleIds);

            // Remove avatars that are no longer nearby
            var usersToRemove = activeUserAvatars.Keys
                .Where(id => !keep.Contains(id))
                .ToList();

            foreach (string userId in usersToRemove)
            {
                RemoveUserAvatar(userId);
            }

            // 더 이상 근처에 없는 사람만 목록 자료에서 뺀다 (필터로 가린 사람은 남겨 둬야 필터를 바꾸면 바로 다시 보인다)
            foreach (string userId in nearbyUsersData.Keys.Where(id => !inResponse.Contains(id)).ToList())
                nearbyUsersData.Remove(userId);

            Log($"Nearby users: {activeUserAvatars.Count}");
        }
        catch (Exception e)
        {
            LogError($"Failed to process nearby users: {e.Message}");
        }
    }

    /// <summary>
    /// 사용자 아바타 생성
    /// </summary>
    private void CreateUserAvatar(NearbyUserData userData)
    {
        GameObject avatarObj = GetAvatarFromPool();
        if (avatarObj == null)
        {
            LogWarning("Failed to get avatar from pool");
            return;
        }

        // Setup geospatial anchor (Editor only - runtime uses ARCore Geospatial API)
#if UNITY_EDITOR
        var anchor = avatarObj.GetComponent<ARGeospatialCreatorAnchor>();
        if (anchor != null)
        {
            anchor.Latitude = userData.latitude;
            anchor.Longitude = userData.longitude;
            anchor.Altitude = userData.altitude;
            anchor.AltitudeType = AnchorAltitudeType.WGS84;
        }
#endif

        // Setup user info component
        P2PUserInfo userInfo = avatarObj.GetComponentInChildren<P2PUserInfo>(true);
        if (userInfo != null)
        {
            userInfo.Initialize(
                userData.user_id,
                userData.username,
                userData.avatar_url,
                userData.bio,
                userData.distance
            );
            userInfo.SetAvatarModel(userData.avatar_glb_url);
        }

#if UNITY_EDITOR
        // 에디터에서는 transform.position 직접 설정
        UpdateAvatarPositionInEditor(avatarObj, userData);
#endif

        avatarObj.transform.localScale = AvatarScale(CurrentZoom());   // 핀치 줌 그대로 (풀에서 다시 꺼낸 것도)
        // 사람 칩 '숨기기' 동안 숨긴 채 풀로 돌아간 것도 다시 보이게 — 예전엔 '숨기기' → '전체'로 바꾼 뒤 그 오브젝트를 다시 쓰면 안 보였다
        if (userFilterMode != UserFilterMode.None) SetAvatarCompletelyHidden(avatarObj, false);
        avatarObj.SetActive(true);
        Placer(avatarObj).Place(userData.latitude, userData.longitude, MyAltitude());   // 기기 — 그 사람 자리에 앵커 (켠 뒤에 — 앵커 재시도가 코루틴)
        activeUserAvatars[userData.user_id] = avatarObj;
        // 근처 사람 자료(nearbyUsersData)는 부른 쪽이 이미 넣었다 — 지도 친구(SyncMapFriends)는 넣지 않는다 (목록 · 친구 지도가 '지금 켠 사람'으로 쓰는 자료)

        Log($"Created avatar for user: {userData.username} ({userData.distance:F1}m away)");
    }

    /// <summary>
    /// 사용자 아바타 업데이트
    /// </summary>
    private void UpdateUserAvatar(NearbyUserData userData)
    {
        if (!activeUserAvatars.TryGetValue(userData.user_id, out GameObject avatarObj))
            return;

        // Update position (Editor only - runtime uses ARCore Geospatial API)
#if UNITY_EDITOR
        var anchor = avatarObj.GetComponent<ARGeospatialCreatorAnchor>();
        if (anchor != null)
        {
            anchor.Latitude = userData.latitude;
            anchor.Longitude = userData.longitude;
            anchor.Altitude = userData.altitude;
        }
        // 에디터에서는 transform.position 직접 업데이트 (ARGeospatialCreatorAnchor가 작동 안함)
        UpdateAvatarPositionInEditor(avatarObj, userData);
#endif

        // Update user info
        P2PUserInfo userInfo = avatarObj.GetComponentInChildren<P2PUserInfo>(true);
        if (userInfo != null)
        {
            userInfo.UpdateDistance(userData.distance);
            userInfo.UpdateAvatarUrl(userData.avatar_url);
            userInfo.SetAvatarModel(userData.avatar_glb_url);
        }

        Placer(avatarObj).Place(userData.latitude, userData.longitude, MyAltitude());   // 기기 — 걸어 움직인 만큼 원을 옮긴다
    }

#if UNITY_EDITOR
    /// <summary>
    /// 에디터에서 GPS 좌표를 월드 좌표로 변환하여 아바타 위치 업데이트
    /// </summary>
    private void UpdateAvatarPositionInEditor(GameObject avatarObj, NearbyUserData userData)
    {
        // VirtualLocation 기준으로 상대 위치 계산
        double baseLat = currentLatitude;
        double baseLon = currentLongitude;

        if (VirtualLocation.Instance != null)
        {
            baseLat = VirtualLocation.Instance.Latitude;
            baseLon = VirtualLocation.Instance.Longitude;
        }

        // GPS 좌표 차이를 미터로 변환
        Vector3 relativePos = GpsToLocalPosition(baseLat, baseLon, userData.latitude, userData.longitude);

        // 카메라 기준 위치 계산
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            Vector3 worldPos = mainCamera.transform.position + relativePos;
            worldPos.y = mainCamera.transform.position.y; // 같은 높이 유지

            avatarObj.transform.position = worldPos;
        }
    }

    /// <summary>
    /// GPS 좌표 차이를 로컬 미터 단위로 변환
    /// </summary>
    private Vector3 GpsToLocalPosition(double baseLat, double baseLon, double targetLat, double targetLon)
    {
        // 위도 1도 = 약 111,320m
        // 경도 1도 = 약 111,320m * cos(위도)
        const double metersPerDegreeLat = 111320.0;
        double metersPerDegreeLon = 111320.0 * Math.Cos(baseLat * Math.PI / 180.0);

        double deltaLat = targetLat - baseLat;
        double deltaLon = targetLon - baseLon;

        float x = (float)(deltaLon * metersPerDegreeLon); // 동서 방향
        float z = (float)(deltaLat * metersPerDegreeLat); // 남북 방향

        return new Vector3(x, 0, z);
    }
#endif

    /// <summary>
    /// 사용자 아바타 제거
    /// </summary>
    private void RemoveUserAvatar(string userId)
    {
        if (!activeUserAvatars.TryGetValue(userId, out GameObject avatarObj))
            return;
        staleIds.Remove(userId);
        if (avatarObj == null) { activeUserAvatars.Remove(userId); return; }   // 기기에선 앵커 밑(씬)에 있어 매니저보다 먼저 지워질 수 있다

        Placer(avatarObj).Release(transform);   // 앵커를 지우고 매니저 밑으로 (앵커가 따로 남지 않게)
        avatarObj.SetActive(false);
        avatarPool.Enqueue(avatarObj);

        // 자료(nearbyUsersData)는 둔다 — 예전엔 같이 지워서, 사람 칩을 '팔로잉만'으로 바꾸는 순간(팔로잉 목록이 오기 전) 가려진
        // 사람들의 자료가 사라져 목록이 오고 나서도 다음 위치 갱신까지 아무도 안 나왔다 (10-21)
        activeUserAvatars.Remove(userId);

        Log($"Removed avatar for user: {userId}");
    }

    /// <summary>
    /// 핀치 줌 — 사람 오브젝트도 다섯 매니저·보물처럼 확대·축소한다 (ARObjectZoomController 가 부른다)
    /// </summary>
    public void ApplyZoom(float zoom)
    {
        Vector3 scale = AvatarScale(zoom);
        foreach (var avatarObj in activeUserAvatars.Values)
        {
            if (avatarObj != null) avatarObj.transform.localScale = scale;
        }
    }

    private static P2PAvatarPlacer Placer(GameObject avatarObj)
    {
        if (!avatarObj.TryGetComponent(out P2PAvatarPlacer p)) p = avatarObj.AddComponent<P2PAvatarPlacer>();
        return p;
    }

    // 지금 내 높이 — 사람 오브젝트를 내 눈높이에 둔다 (P2PAvatarPlacer)
    private static double MyAltitude() => GeoHere.TryGet(out _, out _, out double alt) ? alt : double.NaN;

    // 사람 오브젝트 크기 — 사진 원 지름이 템플릿 Inspector 의 m 값(P2PUserInfo 'discM')이 되게 뿌리 크기를 맞추고 핀치 줌을 곱한다
    // (11-30 대표님 「친구 보이는 동그라미 오브젝트 지금 만약 2m 지름의 원이라면 1m 로 사이즈를 줄여줘」 — 예전엔 템플릿 크기 2 를 그대로 곱해 약 2.16m)
    private Vector3 AvatarScale(float zoom) => Vector3.one * (AvatarBase() * zoom);

    // 원이 discM m 가 되는 뿌리 크기 — 템플릿의 원 지름을 뿌리 좌표로 재어 나눈다. 못 재면 예전처럼 템플릿 크기
    private float AvatarBase()
    {
        if (userAvatarPrefab == null) return 1f;
        Transform root = userAvatarPrefab.transform;
        var info = userAvatarPrefab.GetComponentInChildren<P2PUserInfo>(true);
        if (info == null) return root.localScale.x;
        float d = info.DiscLocal;
        for (Transform t = info.transform; t != null && t != root; t = t.parent) d *= t.localScale.x;
        return d > 1e-4f ? info.DiscM / d : root.localScale.x;
    }

    private float CurrentZoom()
    {
        if (zoomController == null) zoomController = FindFirstObjectByType<ARObjectZoomController>();
        return zoomController != null ? zoomController.GetZoomLevel() : 1f;
    }

    /// <summary>
    /// 풀에서 아바타 가져오기
    /// </summary>
    private GameObject GetAvatarFromPool()
    {
        if (avatarPool.Count > 0)
        {
            return avatarPool.Dequeue();
        }

        // Pool is empty, create new avatar
        if (userAvatarPrefab != null)
        {
            GameObject newAvatar = Instantiate(userAvatarPrefab, Vector3.zero, Quaternion.identity);
            newAvatar.transform.SetParent(transform);

            return newAvatar;
        }

        return null;
    }

    /// <summary>
    /// 제스처 전송 (향후 구현)
    /// </summary>
    public void SendGesture(string targetUserId, string gestureType)
    {
        StartCoroutine(SendGestureRequest(targetUserId, gestureType));
    }

    private IEnumerator SendGestureRequest(string targetUserId, string gestureType)
    {
        JObject gestureData = new JObject
        {
            ["from_user_id"] = currentUserId,
            ["from_username"] = currentUsername,
            ["target_user_id"] = targetUserId,
            ["gesture_type"] = gestureType
        };

        string json = gestureData.ToString();
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

        UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.P2P_SEND_GESTURE), "POST");
        LoginManager.ApplyAuth(request);   // P2P 서버가 토큰으로 사용자를 확인한다 (2026-09-27)
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Log($"Gesture '{gestureType}' sent to {targetUserId}");
        }
        else
        {
            LogWarning($"Failed to send gesture: {request.error}");
        }

        request.Dispose();
    }

    /// <summary>
    /// 최대 추적 거리 설정 (P2PUserListPanel에서 호출)
    /// </summary>
    public void SetMaxTrackingDistance(float distance)
    {
        maxTrackingDistance = distance;
        Log($"Max tracking distance set to: {distance}m");

        // 200m 이상 아바타 숨김 처리
        UpdateVisibleAvatars();
    }

    /// <summary>
    /// 프라이버시 설정 업데이트
    /// </summary>
    public void UpdatePrivacySettings(string visibilityMode, int shareRadius)
    {
        StartCoroutine(SendPrivacyUpdate(visibilityMode, shareRadius));
    }

    // 현재 위치 공개 모드 — 저장해 둔다. 예전엔 앱을 다시 켜면 '비공개'로 둔 사람도 전체공개로 돌아갔다.
    private const string VisibilityPrefKey = "P2P_LocationVisibility";
    private LocationVisibilityMode locationVisibilityMode = LocationVisibilityMode.Public;   // Awake 에서 저장값으로 교체

    private static LocationVisibilityMode LoadVisibility()
    {
        int v = PlayerPrefs.GetInt(VisibilityPrefKey, (int)LocationVisibilityMode.Public);
        return Enum.IsDefined(typeof(LocationVisibilityMode), v) ? (LocationVisibilityMode)v : LocationVisibilityMode.Public;
    }

    /// <summary>
    /// 내 위치 공개 모드 설정 (P2POpenFilterPanel에서 호출)
    /// </summary>
    public void SetLocationVisibility(LocationVisibilityMode mode)
    {
        locationVisibilityMode = mode;
        PlayerPrefs.SetInt(VisibilityPrefKey, (int)mode);
        PlayerPrefs.Save();
        Log($"Location visibility set to: {mode}");

        // 서버에 공개 설정 전송
        string visibilityString = mode.ToString().ToLower();
        StartCoroutine(SendPrivacyUpdate(visibilityString, (int)maxTrackingDistance));

        // 비공개 모드면 위치 업데이트 중지
        if (mode == LocationVisibilityMode.Private)
        {
            if (positionUpdateCoroutine != null)
            {
                StopCoroutine(positionUpdateCoroutine);
                positionUpdateCoroutine = null;
            }
            // 서버에서 자신의 위치 데이터 삭제 요청
            StartCoroutine(SendUnregisterRequest());
        }
        else if (isRegistered && positionUpdateCoroutine == null)
        {
            // 공개 모드로 변경 시 위치 업데이트 재개
            positionUpdateCoroutine = StartCoroutine(SendPositionUpdates());
        }
    }

    /// <summary>
    /// 현재 위치 공개 모드 가져오기
    /// </summary>
    public LocationVisibilityMode GetLocationVisibility()
    {
        return locationVisibilityMode;
    }

    /// <summary>
    /// 서버에서 자신의 위치 데이터 삭제 요청
    /// </summary>
    private IEnumerator SendUnregisterRequest()
    {
        JObject unregData = new JObject
        {
            ["user_id"] = currentUserId
        };

        string json = unregData.ToString();
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

        UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.P2P_UNREGISTER), "POST");
        LoginManager.ApplyAuth(request);   // P2P 서버가 토큰으로 사용자를 확인한다 (2026-09-27)
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Log("User location unregistered (private mode)");
        }
        else
        {
            LogWarning($"Failed to unregister: {request.error}");
        }

        request.Dispose();
    }

    private IEnumerator SendPrivacyUpdate(string visibilityMode, int shareRadius)
    {
        JObject privacyData = new JObject
        {
            ["user_id"] = currentUserId,
            ["visibility_mode"] = visibilityMode,
            ["share_radius"] = shareRadius
        };

        string json = privacyData.ToString();
        byte[] bodyRaw = Encoding.UTF8.GetBytes(json);

        UnityWebRequest request = new UnityWebRequest(Api(ApiConfig.P2P_UPDATE_PRIVACY), "POST");
        LoginManager.ApplyAuth(request);   // P2P 서버가 토큰으로 사용자를 확인한다 (2026-09-27)
        request.uploadHandler = new UploadHandlerRaw(bodyRaw);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");

        yield return request.SendWebRequest();

        if (request.result == UnityWebRequest.Result.Success)
        {
            Log($"Privacy settings updated: {visibilityMode}, {shareRadius}m");
        }
        else
        {
            LogWarning($"Failed to update privacy settings: {request.error}");
        }

        request.Dispose();
    }

    /// <summary>
    /// 거리 및 필터에 따라 아바타 표시/숨김 처리
    /// </summary>
    private void UpdateVisibleAvatars()
    {
        // 필터 모드가 None이면 모든 아바타 완전히 숨김 (인디케이터 포함)
        if (userFilterMode == UserFilterMode.None)
        {
            // 사본으로 돈다 — 숨기는 중에 아바타가 들어오고 나가면 원본이 바뀌어 'Collection was modified' 로 꺼졌다 (2026-10-17 오류 보고)
            foreach (var avatarObj in activeUserAvatars.Values.ToList())
            {
                if (avatarObj != null) SetAvatarCompletelyHidden(avatarObj, true);
            }
            RefreshMapFriends();   // 지도 친구는 바로 내린다 (근처 사람은 다음 위치 갱신 때)
            Log("P2P filter set to None - all avatars hidden completely");
            return;
        }

        // 필터 모드가 None에서 변경된 경우, 완전 숨김 해제 먼저 수행
        foreach (var avatarObj in activeUserAvatars.Values.ToList())
        {
            if (avatarObj != null) SetAvatarCompletelyHidden(avatarObj, false);
        }

        // 필터에 맞지 않는 아바타 제거 (지도 친구는 목록처럼 '숨기기'만 본다 — 아래 RefreshMapFriends)
        var usersToRemove = activeUserAvatars.Keys
            .Where(id => !staleIds.Contains(id) && !ShouldShowUser(id))
            .ToList();

        foreach (string userId in usersToRemove)
        {
            RemoveUserAvatar(userId);
        }

        // 기존 아바타 가시성 업데이트 (3D 렌더러만 - 거리 기준)
        foreach (var kvp in activeUserAvatars.ToList())
        {
            string userId = kvp.Key;
            GameObject avatarObj = kvp.Value;

            if (avatarObj != null && nearbyUsersData.ContainsKey(userId))
            {
                NearbyUserData userData = nearbyUsersData[userId];

                // 200m 이상은 3D 오브젝트 숨김, 거리 설정 밖도 숨김
                // (오프스크린 인디케이터는 계속 표시)
                bool shouldShowMesh = userData.distance <= 200f &&
                                      userData.distance <= PeopleRange;

                SetAvatarVisible(avatarObj, shouldShowMesh);
            }
        }

        // 필터 모드 변경으로 새로 보여야 할 사용자 추가
        foreach (var kvp in nearbyUsersData.ToList())
        {
            string userId = kvp.Key;
            NearbyUserData userData = kvp.Value;

            if (!activeUserAvatars.ContainsKey(userId) &&
                ShouldShowUser(userId) &&
                userData.distance <= PeopleRange &&
                activeUserAvatars.Count < maxVisibleUsers)
            {
                CreateUserAvatar(userData);
            }
        }
        RefreshMapFriends();

        Log($"P2P avatars updated - filter: {userFilterMode}, active: {activeUserAvatars.Count}");
    }

    /// <summary>
    /// 아바타 가시성 설정 (3D 렌더러만)
    /// </summary>
    private void SetAvatarVisible(GameObject avatarObj, bool visible)
    {
        MeshRenderer[] renderers = avatarObj.GetComponentsInChildren<MeshRenderer>();
        foreach (var renderer in renderers)
        {
            renderer.enabled = visible;
        }
    }

    /// <summary>
    /// 아바타 완전 숨김/표시 (오프스크린 인디케이터 포함)
    /// </summary>
    private void SetAvatarCompletelyHidden(GameObject avatarObj, bool hidden)
    {
        P2PUserInfo userInfo = avatarObj.GetComponentInChildren<P2PUserInfo>(true);
        if (userInfo != null)
        {
            if (hidden)
            {
                userInfo.HideCompletely();
            }
            else
            {
                userInfo.ShowAgain();
            }
        }
    }

    /// <summary>
    /// 근처 사용자 데이터 가져오기 (필터 적용 안됨 - 전체 목록)
    /// </summary>
    public List<NearbyUserData> GetNearbyUsers()
    {
        return nearbyUsersData.Values.ToList();
    }

    /// <summary>
    /// 근처 사람 한 명의 정확한 자리 (서버가 공유 반경 안이라 AR 로 보내 주는 사람) — 목록을 30초 넘게 못 받았으면 없는 셈. 친구 지도가 쓴다
    /// </summary>
    public bool TryGetNearbyUser(string userId, out NearbyUserData data)
    {
        data = null;
        return userId != null && Time.realtimeSinceStartup - nearbyAt < 30f && nearbyUsersData.TryGetValue(userId, out data);
    }

    /// <summary>
    /// 그 사람의 AR 원 — 지금 앱을 켠 근처 사람만 (마지막 자리로 띄운 지도 친구 · 꺼진 것은 null). 사람 길안내가 그 원을 따라간다 (R0926GuideArrow.GuidePerson · 12-09)
    /// </summary>
    public GameObject AvatarOf(string userId)
    {
        if (userId == null || staleIds.Contains(userId) || !activeUserAvatars.TryGetValue(userId, out var go)) return null;
        return go != null && go.activeInHierarchy ? go : null;
    }

    /// <summary>
    /// 필터가 적용된 근처 사용자 데이터 가져오기 (PlaceListManager용)
    /// None: 빈 리스트, All: 전체, FollowingOnly: 팔로잉만
    /// </summary>
    public List<NearbyUserData> GetFilteredNearbyUsers()
    {
        if (userFilterMode == UserFilterMode.None)
        {
            return new List<NearbyUserData>();
        }

        return nearbyUsersData.Values
            .Where(user => ShouldShowUser(user.user_id))
            .ToList();
    }

    #region 지도 친구 (11-17 D1)

    // 앱을 꺼 둬 근처 사람(P2P)에서 빠진 친구(맞팔 · 둘 다 지도 공유 — R0926FriendsMap.Shared)도 목록처럼 AR 에 마지막 자리로.
    // 11-16 대표님 「목록에서 보이는 건 'AR화면' 내에서도 보이도록 … 해당 값에 따라 AR화면, 목록리스트가 동일하게 발생하도록 (필터링에 부합하는 데로)」 —
    // 목록(PlaceListManager.AddMapFriends)과 같은 조건: 사람 칩 '숨기기'가 아니고 · 거리 슬라이더 안 · 마지막 접속이 '사용자 오브젝트 유효시간' 안
    private readonly HashSet<string> staleIds = new HashSet<string>();
    private const float MapFriendsEvery = 15f;   // 유효시간을 넘긴 친구를 빼고 거리를 다시 (시간이 흐르면 '50분 전'이 1시간을 넘는다)
    private const float SharedEveryAR = 180f;    // 목록 · 지도가 닫혀 있을 때 친구 자리를 다시 받는 간격 (열려 있으면 그쪽이 1분마다)

    // 사람을 띄우는 거리 — 목록 거리 슬라이더와 같은 값 (예전엔 1km 고정이라 목록의 1km 밖 사람이 AR 엔 없었다)
    private static float PeopleRange => PlayerPrefs.GetFloat("MaxDisplayDistance", 5000f);

    /// <summary>앱을 꺼 둔 지도 친구를 마지막 자리에 띄운 것 — 가까이 모달은 지금 여기 있는 사람만 띄운다</summary>
    public bool IsStale(string userId) => userId != null && staleIds.Contains(userId);

    /// <summary>목록에 보일 지도 친구를 띄우고 keep 에 넣는다 (keep 에 이미 있는 사람 = 지금 자리로 띄운 근처 사람은 건너뛴다). 내 자리를 모르면 false</summary>
    private bool SyncMapFriends(HashSet<string> keep)
    {
        var list = R0926FriendsMap.Shared;
        if (userFilterMode == UserFilterMode.None || list.Count == 0 || string.IsNullOrEmpty(currentUserId) || R0926FriendsMap.SharedOwner != currentUserId) return true;
        if (!HereTrusted(out double myLat, out double myLon)) return false;
        double now = R0926FriendsMap.NowUnix();
        float range = PeopleRange;
        foreach (var f in list)
        {
            if (f == null || string.IsNullOrEmpty(f.id) || string.IsNullOrEmpty(f.name) || f.id == currentUserId || keep.Contains(f.id)) continue;
            if (!R0926PeopleSettings.Fresh(f.seenAt, now)) continue;
            float d = (float)GeoHere.Meters(myLat, myLon, f.lat, f.lon);
            if (d > range) continue;
            var data = new NearbyUserData { user_id = f.id, username = f.name, latitude = f.lat, longitude = f.lon, avatar_url = f.avatar ?? "", avatar_glb_url = "", bio = "", distance = d, visibility_mode = f.vis };
            if (activeUserAvatars.ContainsKey(f.id)) UpdateUserAvatar(data);
            else if (activeUserAvatars.Count < maxVisibleUsers) CreateUserAvatar(data);
            else continue;
            keep.Add(f.id);
            staleIds.Add(f.id);
        }
        return true;
    }

    /// <summary>지도 친구만 다시 맞춘다 — 친구 자리가 새로 왔을 때 · 유효시간을 바꿨을 때 · 사람 칩을 바꿨을 때 · 15초마다</summary>
    private void RefreshMapFriends()
    {
        var keep = new HashSet<string>();
        foreach (var id in activeUserAvatars.Keys) if (!staleIds.Contains(id)) keep.Add(id);
        if (!SyncMapFriends(keep)) return;
        foreach (var id in staleIds.ToList()) if (!keep.Contains(id)) RemoveUserAvatar(id);
    }

    private IEnumerator MapFriendsLoop()
    {
        var wait = new WaitForSeconds(MapFriendsEvery);
        while (true)
        {
            yield return wait;
            if (isInBackground) continue;
            if (userFilterMode != UserFilterMode.None)
            {
                var fetch = R0926FriendsMap.SharedIfDue(SharedEveryAR);
                if (fetch != null) StartCoroutine(fetch);
            }
            RefreshMapFriends();
        }
    }

    // ── 앱을 켜거나 돌아온 직후 (12-05) ──
    // 대표님 「새로고침이나 해당 값을 불러오는 데에 있어서 한번 딜레이를 주고 정확한 DB를 불러올 수 있도록」 — 켜자마자 친구를 맞추면
    // 내 자리가 휴대폰에 남아 있던 옛 측정값일 수 있다. 내 자리를 믿을 수 있을 때까지(아래 HereTrusted · 로그인도) 기다리고, 잠깐 더 둔 뒤
    // 친구 자리를 서버에서 새로 받아 다시 맞춘다. 기다려도 안 되면 30초에 그대로 진행 (그 뒤는 15초마다 도는 MapFriendsLoop)
    private const float RevalidateMaxWait = 30f;
    private const float RevalidateDelay = 2f;
    private Coroutine revalidateCo;

#if UNITY_EDITOR
    /// <summary>시험용 (Redesign0926PlayTest friendfix) — 켜면 에디터도 기기처럼 다시 맞춘다. 기본은 기기에서만:
    /// 에디터는 창을 오갈 때마다 앱이 돌아온 것으로 불려, 플레이 시험이 넣어 둔 친구 자료를 서버 것으로 덮는다</summary>
    public static bool EditorRevalidate;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetEditorRevalidate() => EditorRevalidate = false;
#endif

    private void StartRevalidate()
    {
#if UNITY_EDITOR
        if (!EditorRevalidate) return;
#endif
        if (revalidateCo != null) StopCoroutine(revalidateCo);
        revalidateCo = StartCoroutine(RevalidateFriends());
    }

    private IEnumerator RevalidateFriends()
    {
        float until = Time.realtimeSinceStartup + RevalidateMaxWait;
        var poll = new WaitForSecondsRealtime(0.5f);
        while ((string.IsNullOrEmpty(currentUserId) || !HereTrusted(out _, out _)) && Time.realtimeSinceStartup < until) yield return poll;
        yield return new WaitForSecondsRealtime(RevalidateDelay);
        if (userFilterMode != UserFilterMode.None)
        {
            var fetch = R0926FriendsMap.SharedNow();
            if (fetch != null) yield return StartCoroutine(fetch);   // 받으면 SharedChanged 로도 다시 맞춘다
        }
        RefreshMapFriends();
        revalidateCo = null;
    }

    /// <summary>
    /// 친구를 맞출 때 쓰는 내 자리 — 믿을 수 있을 때만: AR(Geospatial)이 정확하거나(20m 안) 휴대폰 GPS 가 새로 잰 값(UsableFix — 위치 보내기와 같은 문).
    /// 예전엔 GeoHere 로 휴대폰에 남은 마지막 측정값(앱을 켜거나 돌아온 직후엔 옛 자리일 수 있다)까지 썼다 (12-05). 에디터는 가상 위치
    /// </summary>
    private bool HereTrusted(out double lat, out double lon)
    {
#if UNITY_EDITOR
        return GeoHere.TryGet(out lat, out lon, out _);
#else
        if (earthManager == null) earthManager = FindFirstObjectByType<AREarthManager>();
        if (earthManager != null && earthManager.EarthTrackingState == UnityEngine.XR.ARSubsystems.TrackingState.Tracking)
        {
            var pose = earthManager.CameraGeospatialPose;
            if (pose.HorizontalAccuracy > 0 && pose.HorizontalAccuracy <= MaxGeoAccuracy) { lat = pose.Latitude; lon = pose.Longitude; return true; }
        }
        var loc = Input.location.lastData;
        if (Input.location.status == LocationServiceStatus.Running && UsableFix(loc)) { lat = loc.latitude; lon = loc.longitude; return true; }
        lat = lon = 0;
        return false;
#endif
    }

    #endregion

    /// <summary>
    /// 특정 사용자에게 카메라 포커스 (P2PUserListPanel에서 호출)
    /// </summary>
    public void FocusOnUser(string userId)
    {
        if (!activeUserAvatars.ContainsKey(userId))
        {
            LogWarning($"User avatar not found: {userId}");
            return;
        }

        GameObject avatarObj = activeUserAvatars[userId];
        if (avatarObj == null) return;

        // 카메라를 해당 아바타 방향으로 회전
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
        {
            Vector3 direction = (avatarObj.transform.position - mainCamera.transform.position).normalized;
            Quaternion lookRotation = Quaternion.LookRotation(direction);

            // 부드러운 회전 (향후 Coroutine으로 개선 가능)
            mainCamera.transform.rotation = Quaternion.Slerp(
                mainCamera.transform.rotation,
                lookRotation,
                Time.deltaTime * 2f
            );
        }

        Log($"Focusing on user: {userId}");
    }

    #region User Filter Mode

    // 팔로잉 목록 캐시
    private HashSet<string> followingUserIds = new HashSet<string>();
    private float lastFollowingCacheTime = 0f;
    private const float FOLLOWING_CACHE_DURATION = 60f; // 60초마다 갱신

    /// <summary>사람 필터가 바뀌었거나 팔로잉 목록이 새로 왔다 — 장소 목록(PlaceListManager)이 바로 다시 그린다</summary>
    public event Action UserFilterChanged;

    /// <summary>
    /// 사용자 필터 모드 설정 (ListPanel에서 호출)
    /// </summary>
    public void SetUserFilterMode(UserFilterMode mode)
    {
        userFilterMode = mode;
        Log($"User filter mode set to: {mode}");

        if (mode == UserFilterMode.FollowingOnly)
        {
            // 팔로잉 목록 새로고침
            StartCoroutine(RefreshFollowingList());
        }

        UpdateVisibleAvatars();
        UserFilterChanged?.Invoke();
    }

    /// <summary>
    /// 현재 필터 모드 가져오기
    /// </summary>
    public UserFilterMode GetUserFilterMode()
    {
        return userFilterMode;
    }

    /// <summary>
    /// 팔로잉 목록 새로고침
    /// </summary>
    private IEnumerator RefreshFollowingList()
    {
        if (string.IsNullOrEmpty(currentUserId)) yield break;
        lastFollowingCacheTime = Time.time;   // 실패해도 1분 안엔 다시 묻지 않는다 (위치 보내기 주기마다 묻게 되지 않게)
        string forUser = currentUserId;

        string url = $"{Api(ApiConfig.FOLLOWING)}?user_id={currentUserId}";

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();
            if (forUser != currentUserId) yield break;   // 그새 로그인이 바뀌었다 — 앞 계정의 목록

            if (request.result == UnityWebRequest.Result.Success)
            {
                var before = new HashSet<string>(followingUserIds);
                try
                {
                    JObject response = JObject.Parse(request.downloadHandler.text);
                    JArray followingArray = (JArray)response["following"];

                    followingUserIds.Clear();
                    if (followingArray != null)
                    {
                        foreach (JObject user in followingArray)
                        {
                            // 서버는 user_id 로 준다 — 예전엔 id 를 읽어 목록이 늘 비어 '팔로잉'에 아무도 안 나왔다 (10-21)
                            string id = (user["user_id"] ?? user["id"])?.ToString();
                            if (!string.IsNullOrEmpty(id))
                            {
                                followingUserIds.Add(id);
                            }
                        }
                    }

                    lastFollowingCacheTime = Time.time;
                    Log($"Following list refreshed: {followingUserIds.Count} users");
                }
                catch (Exception e)
                {
                    LogError($"Failed to parse following list: {e.Message}");
                }
                // 팔로잉만 보기 — 목록이 오기 전엔 아무도 안 맞아 비어 있었다. 바뀌었으면 아바타·장소 목록을 다시
                if (userFilterMode == UserFilterMode.FollowingOnly && !before.SetEquals(followingUserIds))
                {
                    UpdateVisibleAvatars();
                    UserFilterChanged?.Invoke();
                }
            }
        }
    }

    /// <summary>
    /// 사용자가 필터에 맞는지 확인
    /// </summary>
    private bool ShouldShowUser(string userId)
    {
        switch (userFilterMode)
        {
            case UserFilterMode.None:
                return false;

            case UserFilterMode.FollowingOnly:
                return followingUserIds.Contains(userId);

            case UserFilterMode.All:
            default:
                return true;
        }
    }

    #endregion

    // Logging helpers
    private void Log(string message)
    {
    }

    private void LogWarning(string message)
    {
        if (showDebugLogs)
            Debug.LogWarning($"[P2PManager] {message}");
    }

    private void LogError(string message)
    {
        Debug.LogError($"[P2PManager] {message}");
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        isInBackground = pauseStatus;

        if (pauseStatus)
        {
            // 백그라운드 진입
            Log("Entering background mode");
            // Private 모드면 추적 중지
            if (locationVisibilityMode == LocationVisibilityMode.Private)
            {
                if (positionUpdateCoroutine != null)
                {
                    StopCoroutine(positionUpdateCoroutine);
                    positionUpdateCoroutine = null;
                }
            }
            // Public/FollowingOnly: SendPositionUpdates 코루틴이 계속 실행되며
            // 다음 루프에서 backgroundUpdateInterval(60초) 대기
        }
        else
        {
            // 포그라운드 복귀
            Log("Returning to foreground");
            ResetFixGate();
            StartRevalidate();
            if (isRegistered && positionUpdateCoroutine == null &&
                locationVisibilityMode != LocationVisibilityMode.Private)
            {
                positionUpdateCoroutine = StartCoroutine(SendPositionUpdates());
            }
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        // Android에서 OnApplicationPause와 함께 호출될 수 있음
        if (!hasFocus && !isInBackground)
        {
            isInBackground = true;
        }
        else if (hasFocus && isInBackground)
        {
            isInBackground = false;
            if (isRegistered && positionUpdateCoroutine == null &&
                locationVisibilityMode != LocationVisibilityMode.Private)
            {
                positionUpdateCoroutine = StartCoroutine(SendPositionUpdates());
            }
        }
    }

    void OnDestroy()
    {
        if (Instance == this && LoginManager.Instance != null)
        {
            LoginManager.Instance.OnLoginStateChanged -= OnLoginStateChanged;
            LoginManager.Instance.OnLoggingOut -= OnLoggingOut;
        }
        R0926FriendsMap.SharedChanged -= RefreshMapFriends;
        R0926PeopleSettings.Changed -= RefreshMapFriends;
        StopTracking();
    }

    #region Test Methods (Virtual Users)

    /// <summary>
    /// 테스트용: 가상 사용자 데이터 직접 주입
    /// P2PVirtualUserTester에서 호출
    /// </summary>
    public void InjectTestUsersData(string jsonResponse)
    {
        ProcessNearbyUsers(jsonResponse);
    }

    /// <summary>
    /// 테스트용: 특정 가상 사용자 아바타 제거
    /// </summary>
    public void RemoveTestUserAvatar(string userId)
    {
        RemoveUserAvatar(userId);
        nearbyUsersData.Remove(userId);
    }

    /// <summary>
    /// 테스트용: 현재 위치 수동 설정 (에디터에서 GPS 없이 테스트)
    /// </summary>
    public void SetTestPosition(double latitude, double longitude, double altitude)
    {
        currentLatitude = latitude;
        currentLongitude = longitude;
        currentAltitude = altitude;
        Log($"Test position set: ({latitude}, {longitude}, {altitude})");
    }

    /// <summary>
    /// 테스트용: 사용자 ID 수동 설정
    /// </summary>
    public void SetTestUserId(string userId, string username)
    {
        currentUserId = userId;
        currentUsername = username;
        Log($"Test user set: {username} ({userId})");
    }

    #endregion
}
