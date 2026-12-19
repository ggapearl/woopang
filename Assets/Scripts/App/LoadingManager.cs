using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Google.XR.ARCoreExtensions;
using System.Collections;
using System.Collections.Generic;

public class LoadingManager : MonoBehaviour
{
    [Header("UI 컴포넌트")]
    public GameObject loadingPanel;
    public Text loadingText;
    public Image loadingSpinner;
    
    [Header("기본 로딩 설정")]
    public bool enablePreemptiveLoading = true;
    public bool forceLoadingForAR = true;
    public bool detectHeavyOperations = true;
    public float fixedLoadingTime = 3f;
    public float loadingCooldown = 5f;
    public string[] heavyOperationKeywords = {"Instantiate", "AR", "Create", "Load", "Generate"};
    
    [Header("DataManager 감지 설정")]
    public bool enableDataManagerMonitoring = true;
    public DataManager targetDataManager;
    public float creationTime = 1f; // 시간 (초)
    public int creationCount = 5; // 생성 개수
    public bool enableImmediateDataManagerUI = true; // ✅ 즉시 UI 표시 옵션 추가
    
    [Header("AR 환경 감지 설정")]
    public bool enableAREnvironmentDetection = true;
    public float environmentCheckInterval = 2f;
    public float darkEnvironmentThreshold = 0.1f;
    public float trackingLostTimeout = 2f;
    public int sufficientObjectCount = 3; // 충분한 오브젝트 수 (환경감지 생략 기준)
    
    [Header("백그라운드 복구 감지 설정")]
    public bool enableBackgroundRecoveryDetection = true;
    public float backgroundRecoveryLoadingTime = 2f;

    [Tooltip("백그라운드 복귀 시 이 거리(m) 이상 이동했으면 데이터 전체 재로드")]
    public float backgroundRelocationThreshold = 200f;

    [Header("=== Fallback 화살표 설정 ===")]
    [Tooltip("화살표 기본 스케일 배수 (1.0 = 기본, 1.5 = 1.5배)")]
    public float fallbackBaseScaleMultiplier = 1.5f;

    [Tooltip("화살표 스케일 랜덤 범위 (최소)")]
    public float fallbackScaleRandomMin = 0.85f;

    [Tooltip("화살표 스케일 랜덤 범위 (최대)")]
    public float fallbackScaleRandomMax = 1.3f;

    [Tooltip("펄스 애니메이션 속도 (값이 클수록 빠름)")]
    public float fallbackPulseSpeed = 0.8f;

    [Tooltip("펄스 애니메이션 진폭 (0.15 = ±15%)")]
    public float fallbackPulseAmplitude = 0.15f;

    [Tooltip("화면 경계 마진 (상단, Canvas 논리적 크기 비율 0~0.5)")]
    [Range(0f, 0.5f)]
    public float fallbackMarginTop = 0.08f;

    [Tooltip("화면 경계 마진 (하단, Canvas 논리적 크기 비율 0~0.5)")]
    [Range(0f, 0.5f)]
    public float fallbackMarginBottom = 0.05f;

    [Tooltip("화면 경계 마진 (좌측, Canvas 논리적 크기 비율 0~0.5)")]
    [Range(0f, 0.5f)]
    public float fallbackMarginLeft = 0.05f;

    [Tooltip("화면 경계 마진 (우측, Canvas 논리적 크기 비율 0~0.5)")]
    [Range(0f, 0.5f)]
    public float fallbackMarginRight = 0.05f;

    [Tooltip("최대 화살표 표시 개수 (가까운 순으로 선택)")]
    [Range(1, 20)]
    public int fallbackMaxIndicatorCount = 10;

    // 다국어 메시지 데이터
    private Dictionary<string, Dictionary<SystemLanguage, string[]>> allMessages;
    private bool isLoading = false;
    
    // DataManager 모니터링 관련 변수
    private DataManager dataManager;
    private int lastObjectCount = 0;
    private float lastObjectCountChangeTime;
    private bool isMonitoringDataManager = false;
    
    // 쿨다운 관련 변수
    private float lastLoadingTime = 0f;
    
    // AR 환경 감지 관련 변수
    private ARSession arSession;
    private ARCameraManager arCameraManager;
    private Camera arCamera;
    private bool isCheckingAREnvironment = false;
    private float lastEnvironmentCheckTime = 0f;
    private float trackingLostStartTime = 0f;
    private bool hasShownEnvironmentGuidance = false;
    private TrackingState lastTrackingState = TrackingState.None;
    private string currentLanguage = "en";
    
    // 백그라운드 복구 관련 변수
    private bool wasInBackground = false;
    private bool isBackgroundRecovering = false; // HandleBackgroundRecovery 진행 중 플래그
    public bool IsBackgroundRecovering => isBackgroundRecovering;
    public float TimeSinceLastBackgroundRecovery => Time.realtimeSinceStartup - lastBackgroundRecoveryTime;
    private float lastBackgroundRecoveryTime = -10f; // 마지막 복구 완료 시각 (쿨다운용)
    private const float BACKGROUND_RECOVERY_COOLDOWN = 3f; // 복구 후 3초 이내 재실행 방지

    // 감속(SlowdownRefresh) 진행 중 플래그 — fallback ON + ARSession.Reset + VPS 안정 대기
    private bool isSlowdownRefreshing = false;
    public bool IsSlowdownRefreshing => isSlowdownRefreshing;
    private Coroutine slowdownRefreshCoroutine;
    private Coroutine dotAnimationCoroutine;
    private Coroutine spinnerCoroutine; // Spinner 중복 실행 방지
    private float? lastCameraBrightness = null; // ARCameraManager 밝기 캐시

    [Header("=== Fallback 타이밍 설정 ===")]
    [Tooltip("앱 시작 시 fallback 최소 유지 시간 (초)")]
    public float initialFallbackDuration = 2f;

    [Tooltip("백그라운드 복귀 시 fallback 최소 유지 시간 (초)")]
    public float backgroundFallbackDuration = 1.0f;

    [Tooltip("데이터 로드 완료 후 fallback 활성화 딜레이 (초)")]
    public float fallbackActivationDelay = 0.2f;

    private OffScreenIndicator cachedOSI; // OffScreenIndicator 캐시
    
    public enum AREnvironmentIssue
    {
        None,
        TooDark,           // 너무 어두움
        NoFeatures,        // 특징점 부족
        InsufficientLight, // 조명 부족
        TrackingLost,      // 트래킹 손실
        CameraCovered,     // 카메라 가림
        ExcessiveMotion,   // 과도한 움직임
        DataLoading,       // 데이터 로딩 중 (DataManager 통합)
        SessionPreparing,  // AR 세션 작동 준비 중 (세션 미초기화/완전 실패)
        GpsLoading         // GPS 신호 미획득 — 위치 기반 오브젝트가 아예 못 뜨는 단계
    }
    
    void Awake()
    {
        InitializeMessages();
    }

    void Start()
    {
        if (loadingPanel) loadingPanel.SetActive(false);

        InitializeLanguage();

        // DataManager 선행 로드 완료 이벤트 구독
        DataManager.OnPreFetchCompleted += OnDataPreFetchCompleted;

        if (enableDataManagerMonitoring)
        {
            StartCoroutine(InitializeDataManagerMonitoring());
        }

#if UNITY_EDITOR
        // 에디터에서는 AR 서브시스템이 없으므로 환경 감지 비활성화 (loadingPanel 차단 방지)
        enableAREnvironmentDetection = false;
#else
        if (enableAREnvironmentDetection)
        {
            InitializeARComponents();
            StartCoroutine(StartAREnvironmentMonitoring());
        }

#endif
    }
    
    void OnApplicationPause(bool pauseStatus)
    {
#if UNITY_EDITOR
        // 에디터에서는 포커스 변경 시마다 OnApplicationPause가 호출되므로 background recovery 건너뜀
        return;
#else
        if (pauseStatus)
        {
            wasInBackground = true;
        }
        else if (wasInBackground && enableBackgroundRecoveryDetection)
        {
            wasInBackground = false;
            // 이미 복구 진행 중이거나 최근 완료된 경우 중복 실행 방지
            if (!isBackgroundRecovering &&
                Time.realtimeSinceStartup - lastBackgroundRecoveryTime > BACKGROUND_RECOVERY_COOLDOWN)
            {
                StartCoroutine(HandleBackgroundRecovery());
            }
        }
#endif
    }
    
    IEnumerator HandleBackgroundRecovery()
    {
        isBackgroundRecovering = true;

        // 백그라운드 진입 중 끊긴 GPS 샘플로 인한 가짜 감속 트리거 방지
        FilterManager fm = UnityEngine.Object.FindFirstObjectByType<FilterManager>(FindObjectsInactive.Include);
        if (fm != null) fm.ResetSpeedTracking();

        // ============================================================
        // 0. GPS 위치 변동 체크 — 200m 이상 이동 시 전체 재로드 필요 판단
        // ============================================================
        bool needFullReload = false;
#if !UNITY_EDITOR
        if (dataManager != null && Input.location.status == LocationServiceStatus.Running)
        {
            Vector2 lastFetch = dataManager.GetLastFetchPosition();
            float currentLat = Input.location.lastData.latitude;
            float currentLon = Input.location.lastData.longitude;

            if (lastFetch.x != 0f || lastFetch.y != 0f)
            {
                float movedDistance = CalculateDistanceHaversine(lastFetch.x, lastFetch.y, currentLat, currentLon);
                if (movedDistance > backgroundRelocationThreshold)
                {
                    needFullReload = true;
                }
            }
        }

        // ============================================================
        // 0-1. 트래킹이 이미 정상이면 경량 복구 (앵커 재생성 불필요)
        //      단, DataManager 데이터 갱신은 반드시 실행 (백그라운드 중 위치 변동 반영)
        // ============================================================
        TrackingState currentTrackingState = arSession?.subsystem?.trackingState ?? TrackingState.None;
        if (!needFullReload && currentTrackingState == TrackingState.Tracking)
        {
            isBackgroundRecovering = false;
            lastBackgroundRecoveryTime = Time.realtimeSinceStartup;

            // 백그라운드 진입 직전 fallback/forceHide로 꺼진 Renderer/SetActive 복원
            // (경량복구 경로에서도 반드시 복원해야 풀 오브젝트가 보임)
            SetAllManagerRenderersVisible(true);
            RestoreAllManagerObjects();

            // 트래킹은 유지됐어도 ARSession 일시 중단 동안 anchor가 망가졌을 수 있음 — 실패한 것만 재시도
            ForceRetryAllAnchors();

            // fallback 모드 중이었다면 명시적 해제
            OffScreenIndicator osiLight = GetCachedOSI();
            if (osiLight != null && osiLight.IsFallbackMode)
            {
                osiLight.EnableFallbackMode(false, reason: "BgRecover_Light");
            }

            // DataManager 데이터 갱신 + 위치 모니터링 재시작
            if (dataManager != null)
            {
                dataManager.RestartFetchingAfterResume();
            }
            yield break;
        }
#endif

        // 1. 3D 렌더러 즉시 숨김 (앵커 미복구 상태에서 프리팹이 카메라 앞에 보이는 것 방지)
        SetAllManagerRenderersVisible(false);

        // 2. fallback 모드 활성화 (타겟이 살아있는 상태에서 fallbackDataMap 확보)
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null)
        {
            if (!needFullReload)
            {
                int targetCount = osi.GetActiveTargetCount();
                osi.SetFallbackMinDuration(backgroundFallbackDuration);
#if UNITY_EDITOR
                osi.EnableFallbackMode(true, GetFallbackConfig(), autoDisable: true, reason: "BgRecover_Editor");
#else
                osi.EnableFallbackMode(true, GetFallbackConfig(), autoDisable: false, reason: "BgRecover");
#endif
            }
            else
            {
            }
        }

        // 3. 모든 매니저 오브젝트 비활성화 (렌더러는 이미 숨김 상태)
        HideAllManagerObjects();

        // 4. 다국어 복구 메시지 + 점 애니메이션 표시
        string baseMessage = GetSessionRecoveringMessage();
        if (loadingPanel) loadingPanel.SetActive(true);
        StartSpinner();
        StartDotAnimation(baseMessage);

        // 5. AR 세션이 안정화될 때까지 대기
        yield return new WaitForSeconds(backgroundRecoveryLoadingTime);

        // 6. AR 환경 감지가 활성화되어 있다면 즉시 환경 체크
        if (enableAREnvironmentDetection)
        {
            if (arSession == null)
                InitializeARComponents();

            trackingLostStartTime = 0f;
            lastTrackingState = TrackingState.None;
            hasShownEnvironmentGuidance = false;

            isCheckingAREnvironment = true;
            yield return new WaitForSeconds(0.5f);
            CheckAREnvironment();

            // 트래킹 복구되면 앵커 재생성 → 개별 표시 → fallback 해제
            yield return StartCoroutine(WaitForTrackingRecoveryAndCleanup(osi, needFullReload));
        }
        else
        {
            StopDotAnimation();
            HideLoadingUI();
            // 환경 감지 비활성 경로 — Renderer 강제 복원 (영구 숨김 방지)
            SetAllManagerRenderersVisible(true);
            isBackgroundRecovering = false;
            lastBackgroundRecoveryTime = Time.realtimeSinceStartup;
            if (dataManager != null) dataManager.RestartFetchingAfterResume();
        }
    }

    /// <summary>
    /// Haversine 공식으로 두 GPS 좌표 간 거리(m) 계산
    /// </summary>
    private float CalculateDistanceHaversine(float lat1, float lon1, float lat2, float lon2)
    {
        const float R = 6371000f;
        float dLat = Mathf.Deg2Rad * (lat2 - lat1);
        float dLon = Mathf.Deg2Rad * (lon2 - lon1);
        float a = Mathf.Sin(dLat / 2f) * Mathf.Sin(dLat / 2f)
                + Mathf.Cos(Mathf.Deg2Rad * lat1) * Mathf.Cos(Mathf.Deg2Rad * lat2)
                * Mathf.Sin(dLon / 2f) * Mathf.Sin(dLon / 2f);
        float c = 2f * Mathf.Atan2(Mathf.Sqrt(a), Mathf.Sqrt(1f - a));
        return R * c;
    }

    /// <summary>
    /// 백그라운드 복구 후 트래킹 정상화 → 로딩 패널 숨기기 → fallback 해제
    /// 앵커 재생성은 FilterManager.AllocationLoop의 RetryFailedAnchors(매 2초)가 자동 처리
    /// </summary>
    IEnumerator WaitForTrackingRecoveryAndCleanup(OffScreenIndicator osi, bool needFullReload = false)
    {
        float maxWait = 15f;
        float waited = 0f;

        while (waited < maxWait)
        {
            TrackingState ts = arSession?.subsystem?.trackingState ?? TrackingState.None;

            if (ts == TrackingState.Tracking)
            {
                // 로딩 패널 숨기기
                StopDotAnimation();
                if (loadingPanel) loadingPanel.SetActive(false);
                StopSpinner();

                // ★ 순서 중요: 먼저 GameObject를 SetActive(true)로 활성화해야 Renderer를 켤 수 있음
                //   HideAllManagerObjects()로 SetActive(false)된 상태에서 SetVisible(true)만 하면
                //   Renderer는 켜지지만 GameObject가 비활성이라 화면에 안 보임 (실제 발생한 버그)
                RestoreAllManagerObjects();

                // ★ Tracking 정상화 → 백그라운드 진입 시 강제로 끈 Renderer/forceHide 해제
                //   (이게 빠져 있으면 풀 오브젝트의 Renderer가 영원히 꺼진 상태로 남음)
                SetAllManagerRenderersVisible(true);

                // ★ anchor 재시도 즉시 트리거 (iOS는 ARSession 재시작 후 currentAnchor가 망가져 있음)
                //   FilterManager.AllocationLoop가 10초 주기라 그동안 풀 오브젝트가 안 보이는 문제 해결
                ForceRetryAllAnchors();

                if (needFullReload)
                {
                    // 위치 대폭 변동 → 기존 오브젝트 전부 제거 + 새 위치 기준 데이터 재로드
                    if (dataManager != null)
                        dataManager.FullRefreshFromNewLocation();
                }

                // fallback 명시적 해제 (autoDisable=false이므로 수동 해제 필요)
                if (osi != null)
                {
                    osi.EnableFallbackMode(false, reason: "BgRecover_Complete");
                }
                isBackgroundRecovering = false;
                lastBackgroundRecoveryTime = Time.realtimeSinceStartup;

                // DataManager 데이터 갱신 + 위치 모니터링 재시작
                if (dataManager != null)
                {
                    dataManager.RestartFetchingAfterResume();
                }
                yield break;
            }

            waited += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        // 타임아웃 시에도 처리 (무한 숨김 방지)
        StopDotAnimation();
        if (loadingPanel) loadingPanel.SetActive(false);
        StopSpinner();

        // ★ 순서 중요: 먼저 GameObject 활성화, 그 다음 Renderer 켜기
        RestoreAllManagerObjects();

        // ★ 타임아웃이어도 Renderer 해제 — 영구 숨김 방지
        SetAllManagerRenderersVisible(true);

        // ★ 타임아웃이어도 anchor 재시도 (트래킹 복구 가능성 살림)
        ForceRetryAllAnchors();

        if (needFullReload && dataManager != null)
        {
            dataManager.FullRefreshFromNewLocation();
        }

        // 타임아웃이어도 fallback 해제 (CheckAREnvironment가 이어서 환경 감지)
        if (osi != null && !hasShownEnvironmentGuidance)
        {
            osi.EnableFallbackMode(false, reason: "BgRecover_Timeout");
        }
        else if (osi != null && hasShownEnvironmentGuidance)
        {
        }
        isBackgroundRecovering = false;
        lastBackgroundRecoveryTime = Time.realtimeSinceStartup;

        // 타임아웃 경로에서도 DataManager 데이터 갱신 재시작
        if (dataManager != null)
        {
            dataManager.RestartFetchingAfterResume();
        }
    }

    // ============================================================
    // SlowdownRefresh — FilterManager가 25km/h+ → <5km/h 감속 감지 시 호출
    //
    // 흐름 (사용자 화면을 가리지 않고 fallback 화살표만 표시):
    //   1. fallback ON (autoDisable=false) → cube/렌더러 숨기고 화살표 표시
    //   2. ARSession.Reset() → VIO drift 누적 제거
    //   3. WaitForVpsStable → EarthTrackingState=Tracking + HorizontalAccuracy 안정 대기
    //   4. ForceRetryAllAnchors → 새 좌표계에서 anchor 재생성
    //   5. RestoreObjects + RestartFetchingAfterResume
    //   6. fallback OFF → cube가 정상 위치에 자연스럽게 등장
    // ============================================================
    public void StartSlowdownRefresh()
    {
        if (isSlowdownRefreshing) return;
        if (isBackgroundRecovering) return;
        slowdownRefreshCoroutine = StartCoroutine(HandleSlowdownRefresh());
    }

    IEnumerator HandleSlowdownRefresh()
    {
        isSlowdownRefreshing = true;

        // 1. fallback + 다국어 'AR 세션 복구 중' 안내 패널 동시 표시
        //    (이전엔 패널 미표시로 UX 끊김 없음을 우선했지만, 사용자가
        //     "지금 뭐 하는 중인지" 모르는 케이스 보강 차원으로 패널을 함께 표시)
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null) osi.SetFallbackMinDuration(0.5f);
#if UNITY_EDITOR
        EnterFallbackWithGuidance(reason: "SlowdownRefresh_Editor", autoDisable: true);
#else
        EnterFallbackWithGuidance(reason: "SlowdownRefresh");
#endif
        // 모든 cube/indicator의 Renderer 숨김 (drift된 위치 표시 방지)
        SetAllManagerRenderersVisible(false);

        // 2. ARSession.Reset — drift 누적 제거 (Editor에서는 스킵)
#if !UNITY_EDITOR
        if (arSession == null) InitializeARComponents();
        if (arSession != null)
        {
            arSession.Reset();
        }
        // ARSession 재초기화 시간 보장
        yield return new WaitForSeconds(1.0f);
#else
        yield return null;
#endif

        // 3. VPS 측위 안정 대기
        yield return StartCoroutine(WaitForVpsStable(maxWait: 10f, accuracyThreshold: 10f, stableDuration: 1f));

        // 4. 새 좌표계에서 anchor 재생성
        RestoreAllManagerObjects();
        SetAllManagerRenderersVisible(true);
        ForceRetryAllAnchors();

        // 5. DataManager 갱신
        if (dataManager != null) dataManager.RestartFetchingAfterResume();

        // 6. fallback OFF + 안내 패널 숨김 — cube가 정상 위치에 등장
        ExitFallbackWithGuidance(reason: "SlowdownRefresh_Complete");

        isSlowdownRefreshing = false;
        slowdownRefreshCoroutine = null;
    }

    /// <summary>
    /// EarthManager가 보고하는 위치 정확도가 threshold 이하로 stableDuration초 연속 유지될 때까지 대기.
    /// maxWait 초과하면 그대로 진행 (영구 대기 방지).
    /// </summary>
    IEnumerator WaitForVpsStable(float maxWait, float accuracyThreshold, float stableDuration)
    {
#if UNITY_EDITOR
        yield return new WaitForSeconds(0.2f);
        yield break;
#else
        AREarthManager earthMgr = FindFirstObjectByType<AREarthManager>();
        float waited = 0f;
        float stableSince = -1f;
        const float TICK = 0.25f;

        while (waited < maxWait)
        {
            if (earthMgr == null)
            {
                earthMgr = FindFirstObjectByType<AREarthManager>();
            }

            bool sessionTracking = ARSession.state == ARSessionState.SessionTracking;
            bool earthTracking = earthMgr != null && earthMgr.EarthTrackingState == TrackingState.Tracking;

            double horizAcc = double.MaxValue;
            if (earthTracking)
            {
                var pose = earthMgr.CameraGeospatialPose;
                horizAcc = pose.HorizontalAccuracy;
            }

            bool stableNow = sessionTracking && earthTracking && horizAcc <= accuracyThreshold;

            if (stableNow)
            {
                if (stableSince < 0f) stableSince = waited;
                if (waited - stableSince >= stableDuration)
                {
                    yield break;
                }
            }
            else
            {
                stableSince = -1f;
            }

            waited += TICK;
            yield return new WaitForSeconds(TICK);
        }
#endif
    }

    void Update()
    {
        if (isMonitoringDataManager && dataManager != null && !isLoading)
        {
            CheckARObjectChanges();
        }

        if (isCheckingAREnvironment && enableAREnvironmentDetection)
        {
            // 나침반 모드(어둠 속 자동 — R0926CompassMode)가 맡고 있는 동안은 어둠 안내·fallback 을 띄우지 않는다
            if (R0926CompassMode.Engaged) { SyncWhileCompass(); return; }

            // 매 프레임: 트래킹 상태 변화 즉시 감지 (오브젝트 뭉침/복구)
            CheckTrackingStateChange();

            // 매 프레임: Earth tracking 손실 감지 (이동 중 신호 손실 → fallback+안내)
            CheckEarthTrackingChange();

            // 2초 간격: 환경 분석 (어둡다/특징점 부족 등)
            if (Time.realtimeSinceStartup - lastEnvironmentCheckTime >= environmentCheckInterval)
            {
                CheckAREnvironment();
                lastEnvironmentCheckTime = Time.realtimeSinceStartup;
            }
        }
    }

    /// <summary>
    /// 매 프레임 트래킹 상태 변화 감지 — fallback 진입/해제만 관리
    /// Tracking↔Limited 빠른 전환 시 디바운스 적용 (글리치 필터링)
    /// iOS ARKit 차량 이동 시 Limited로 자주 떨어지는 현상 대응
    /// </summary>
    private TrackingState lastFrameTrackingState = TrackingState.None;
    private float trackingDropStartTime = -1f;     // Limited/None 진입 시각 (디바운스 기준)
    private bool pendingFallbackEntry = false;     // 디바운스 대기 중 플래그

    // Earth tracking 손실 감지 상태 (이동 중 신호 손실 → fallback+안내)
    private AREarthManager cachedEarthManager;
    private float earthDropStartTime = -1f;     // Earth tracking 손실 디바운스 시작 시각
    private float earthRecoverStartTime = -1f;  // Earth tracking 복귀 디바운스 시작 시각
    private bool earthFallbackActive = false;   // Earth 손실로 fallback이 켜진 상태인지

    [Header("=== Tracking Fallback 디바운스 ===")]
    [Tooltip("트래킹 손실 후 fallback 활성화까지 대기 시간 (초) — 순간 글리치 무시")]
    public float trackingLossDebounceTime = 2.0f;
    [Tooltip("차량 이동 판정 속도 (km/h) — 이 이상 시 fallback 완전 차단")]
    public float vehicleSpeedThreshold = 15f;
    [Tooltip("Earth tracking 손실 후 fallback 활성화까지 대기 (초)")]
    public float earthLossDebounce = 3f;
    [Tooltip("Earth tracking 복귀 후 fallback 해제까지 대기 (초)")]
    public float earthRecoverDebounce = 1.5f;

    /// <summary>
    /// 나침반 모드 동안 — 추적 상태를 지금 값으로 맞춰 둔다. 나침반 모드가 끝난 뒤 묵은 「추적 끊김」 디바운스로
    /// fallback(화살표)·「AR 세션 복구 중」 이 뒤늦게 켜지지 않게.
    /// </summary>
    private void SyncWhileCompass()
    {
        if (arSession != null && arSession.subsystem != null) lastFrameTrackingState = arSession.subsystem.trackingState;
        pendingFallbackEntry = false;
        earthDropStartTime = -1f;
        earthRecoverStartTime = -1f;
        lastEnvironmentCheckTime = Time.realtimeSinceStartup;
    }

    /// <summary>나침반 모드가 켜졌다 — 띄워 둔 어둠 안내·fallback 을 거두고 오브젝트를 보이게 (자리는 나침반 모드가)</summary>
    public void YieldToCompass()
    {
        SyncWhileCompass();
        earthFallbackActive = false;
        hasShownEnvironmentGuidance = false;   // 어둠 안내 코루틴(AutoRetry·지연 안내)이 스스로 멈춘다
        SetAllManagerRenderersVisible(true);
        if (!isBackgroundRecovering) ExitFallbackWithGuidance(reason: "Compass", forceDisable: true);
    }

    /// <summary>나침반 모드가 끝났다 (위치 추적 복귀) — 거리 필터 → 렌더러 → 앵커 다시 (ar-object-spawn.md 순서)</summary>
    public void OnCompassExit()
    {
        SyncWhileCompass();
        RestoreAllManagerObjects();
        SetAllManagerRenderersVisible(true);
        ForceRetryAllAnchors();
    }

    void CheckTrackingStateChange()
    {
        if (arSession == null || arSession.subsystem == null) return;
        if (isBackgroundRecovering) return;

        TrackingState current = arSession.subsystem.trackingState;
        NotTrackingReason reason = arSession.subsystem.notTrackingReason;
        TrackingState previous = lastFrameTrackingState;

        // --- 디바운스 대기 중 처리 (상태 변화 없어도 매 프레임 체크) ---
        if (pendingFallbackEntry && current != TrackingState.Tracking)
        {
            float elapsed = Time.realtimeSinceStartup - trackingDropStartTime;
            if (elapsed >= trackingLossDebounceTime)
            {
                // 디바운스 경과 — 속도 체크 후 fallback 활성화 결정
                float speedKmh = GetCurrentSpeedKmh();
                if (speedKmh < vehicleSpeedThreshold)
                {
                    OffScreenIndicator osi = GetCachedOSI();
                    if (osi == null || !osi.IsFallbackMode)
                    {
                        SetAllManagerRenderersVisible(false);
                        EnterFallbackWithGuidance(reason: $"TrackLost_Debounced_{reason}");
                    }
                }
                pendingFallbackEntry = false;
            }
        }

        if (current == lastFrameTrackingState) return;
        lastFrameTrackingState = current;

        // --- Tracking → Limited/None: 디바운스 시작 ---
        if (previous == TrackingState.Tracking && current != TrackingState.Tracking)
        {
            // ExcessiveMotion은 즉시 제외 (차량 이동 중 기본 무시)
            if (reason == NotTrackingReason.ExcessiveMotion) return;

            // 차량 속도면 즉시 제외 (디바운스조차 시작 안 함)
            float speedKmh = GetCurrentSpeedKmh();
            if (speedKmh >= vehicleSpeedThreshold) return;

            // 디바운스 타이머 시작 (N초 지속 시 fallback 활성화)
            trackingDropStartTime = Time.realtimeSinceStartup;
            pendingFallbackEntry = true;
        }
        // --- Limited/None → Tracking: 앵커 재생성 + fallback 해제 ---
        else if (current == TrackingState.Tracking && previous != TrackingState.Tracking)
        {
            // 디바운스 대기 중이었다면 취소 (글리치였음 — 복구)
            if (pendingFallbackEntry)
            {
                pendingFallbackEntry = false;
                return; // fallback 들어간 적 없음 → 복원 작업 불필요
            }

            if (hasShownEnvironmentGuidance)
            {
                HideARGuidance();
                hasShownEnvironmentGuidance = false;
            }
            else
            {
                // ★ fallback 진입 시 SetForceHideRenderers(true)로 박힌 상태를 명시적으로 해제
                //   (이게 빠지면 트래킹 복구 후에도 풀 오브젝트가 영원히 숨겨진 채로 남음)
                SetAllManagerRenderersVisible(true);
                RestoreAllManagerObjects();
                // 앵커 재생성은 FilterManager.AllocationLoop의 RetryFailedAnchors(매 2초)가 자동 처리
                ExitFallbackWithGuidance(reason: "TrackRecovered", forceDisable: true);
            }
        }
    }

    /// <summary>
    /// Earth tracking(ARCore Geospatial) 손실 감지 — 이동 중 신호 손실 시 fallback+안내.
    /// VIO trackingState(CheckTrackingStateChange)와 별개로 동작:
    /// 차량 이동 중 VIO Limited는 정상이지만, EarthTrackingState 손실은 오브젝트 배치
    /// 자체가 불가능한 진짜 신호 손실이므로 속도와 무관하게 fallback로 안내한다.
    /// 지하철·터널 등 GPS 음영 구간도 이 경로로 커버.
    /// </summary>
    void CheckEarthTrackingChange()
    {
        // 다른 복구 흐름이 fallback을 제어 중이면 간섭하지 않음
        if (isBackgroundRecovering || isSlowdownRefreshing) return;

        if (cachedEarthManager == null)
            cachedEarthManager = FindFirstObjectByType<AREarthManager>();
        if (cachedEarthManager == null) return;

        OffScreenIndicator osi = GetCachedOSI();

        // 상태 동기화 — 우리가 켰다고 기록했지만 실제 fallback이 꺼져 있으면
        // (SlowdownRefresh 등 다른 흐름이 끈 경우) 플래그를 내려 손실 재감지를 허용
        if (earthFallbackActive && osi != null && !osi.IsFallbackMode)
            earthFallbackActive = false;

        TrackingState earth = cachedEarthManager.EarthTrackingState;
        float now = Time.realtimeSinceStartup;

        if (earth == TrackingState.Tracking)
        {
            earthDropStartTime = -1f; // 손실 디바운스 취소

            if (earthFallbackActive)
            {
                // 복귀 디바운스 — earthRecoverDebounce 지속 시 fallback 해제 + 앵커 재시도
                if (earthRecoverStartTime < 0f)
                {
                    earthRecoverStartTime = now;
                }
                else if (now - earthRecoverStartTime >= earthRecoverDebounce)
                {
                    RestoreAllManagerObjects();
                    SetAllManagerRenderersVisible(true);
                    ForceRetryAllAnchors();

                    ExitFallbackWithGuidance(reason: "EarthRecovered", forceDisable: true);

                    earthFallbackActive = false;
                    earthRecoverStartTime = -1f;
                }
            }
        }
        else // Limited / None — 신호 손실
        {
            earthRecoverStartTime = -1f; // 복귀 디바운스 취소

            if (!earthFallbackActive)
            {
                // 손실 디바운스 — earthLossDebounce 지속 시 fallback 활성화
                if (earthDropStartTime < 0f)
                {
                    earthDropStartTime = now;
                }
                else if (now - earthDropStartTime >= earthLossDebounce)
                {
                    if (osi == null || !osi.IsFallbackMode)
                    {
                        SetAllManagerRenderersVisible(false);
                        EnterFallbackWithGuidance(reason: $"EarthLost_{earth}");
                    }
                    earthFallbackActive = true;
                    earthDropStartTime = -1f;
                }
            }
        }
    }

    /// <summary>
    /// FilterManager의 최근 GPS 속도 조회 (차량 이동 판정용)
    /// </summary>
    private FilterManager cachedFilterManager;
    private float GetCurrentSpeedKmh()
    {
        if (cachedFilterManager == null)
            cachedFilterManager = UnityEngine.Object.FindFirstObjectByType<FilterManager>();
        if (cachedFilterManager == null) return -1f;
        return cachedFilterManager.CurrentSpeedKmh;
    }

    public void ShowLoading(System.Action heavyWork, string category = "General")
    {
        if (isLoading) return;
        
        if (forceLoadingForAR || ShouldForceLoading(category))
        {
            StartCoroutine(ForcedLoadingProcess(heavyWork, category));
        }
        else if (detectHeavyOperations)
        {
            StartCoroutine(LoadingProcessWithPreload(heavyWork, category));
        }
        else
        {
            StartCoroutine(LoadingProcess(heavyWork, category));
        }
    }
    
    public void ShowARLoading(System.Action arWork, string message = "")
    {
        string displayMessage = string.IsNullOrEmpty(message)
            ? L("AR 오브젝트 처리 중..", "Processing AR objects..", "ARオブジェクト処理中..", "正在处理AR对象..", "Procesando objetos AR..")
            : message;

        if (enableAREnvironmentDetection)
        {
            AREnvironmentIssue issue = GetCurrentEnvironmentIssue();
            if (issue != AREnvironmentIssue.None)
            {
                HandleEnvironmentIssue(issue);
                return;
            }
        }

        StartCoroutine(ARSpecificLoading(arWork, displayMessage));
    }
    
    void InitializeLanguage()
    {
        currentLanguage = AppLanguage.Code;
        
    }

    void InitializeARComponents()
    {
        arSession = FindFirstObjectByType<ARSession>();
        if (arSession == null)
        {
            enableAREnvironmentDetection = false;
            return;
        }

        arCameraManager = FindFirstObjectByType<ARCameraManager>();
        arCamera = Camera.main ?? FindFirstObjectByType<Camera>();

        // ARCameraManager 밝기 이벤트 구독
        if (arCameraManager != null)
        {
            arCameraManager.frameReceived += OnCameraFrameReceived;
        }

    }

    void OnDestroy()
    {
        DataManager.OnPreFetchCompleted -= OnDataPreFetchCompleted;
        if (arCameraManager != null)
        {
            arCameraManager.frameReceived -= OnCameraFrameReceived;
        }
    }

    void OnCameraFrameReceived(ARCameraFrameEventArgs args)
    {
        if (args.lightEstimation.averageBrightness.HasValue)
        {
            lastCameraBrightness = args.lightEstimation.averageBrightness.Value;
        }
        else if (args.lightEstimation.averageIntensityInLumens.HasValue)
        {
            // lumen 기반 추정 (1000 lumen = 밝음 ≈ 1.0)
            lastCameraBrightness = Mathf.Clamp01(args.lightEstimation.averageIntensityInLumens.Value / 1000f);
        }
    }
    
    /// <summary>
    /// DataManager 선행 데이터 로드 완료 시 호출 → 0.2초 딜레이 후 fallback 활성화
    /// </summary>
    private bool hasInitialFallbackActivated = false;

    private void OnDataPreFetchCompleted()
    {
        // 최초 데이터 로드 시에만 fallback 활성화
        // RefreshData(업로드 후 새로고침 등)에서는 fallback을 다시 켜지 않음
        if (!hasInitialFallbackActivated)
        {
            hasInitialFallbackActivated = true;

            // fallback 진입 전까지 일반 모드 인디케이터 억제 (화살표 뭉침 방지)
            OffScreenIndicator osi = GetCachedOSI();
            if (osi != null) osi.SetSuppressNormalIndicators(true);

            StartCoroutine(ActivateFallbackAfterDelay(fallbackActivationDelay, initialFallbackDuration));
        }
        else
        {
        }
    }

    /// <summary>
    /// 딜레이 후 fallback 모드 활성화
    /// </summary>
    private IEnumerator ActivateFallbackAfterDelay(float delay, float minDuration)
    {
        yield return new WaitForSeconds(delay);

        OffScreenIndicator osi = GetCachedOSI();
        if (osi == null)
        {
            yield break;
        }
        if (R0926CompassMode.Engaged)
        {
            osi.SetSuppressNormalIndicators(false); // 나침반 모드가 자리를 잡는다 — fallback 없이
            yield break;
        }

#if !UNITY_EDITOR
        // 첫 설치 시 AR 세션이 아직 준비 안 됐으면 fallback 건너뜀
        // (카메라/위치 권한 승인 대기 중 → subsystem이 null이거나 트래킹 불가)
        // 권한 승인 후 정상 트래킹이 시작되면 fallback 없이 바로 정상 모드로 진입
        bool arReady = arSession != null &&
                       arSession.subsystem != null &&
                       arSession.subsystem.trackingState == TrackingState.Tracking;
        if (!arReady)
        {
            osi.SetSuppressNormalIndicators(false); // 억제 해제
            yield break;
        }
#endif

        // 오브젝트가 아직 스폰 안 됐으면 최대 3초간 대기 (SpawnPreFetchedObjects 진행 중일 수 있음)
        int objCount = dataManager != null ? dataManager.GetSpawnedObjectsCount() : 0;
        if (objCount == 0)
        {
            float waited = 0f;
            while (waited < 3f)
            {
                yield return new WaitForSeconds(0.3f);
                waited += 0.3f;
                objCount = dataManager != null ? dataManager.GetSpawnedObjectsCount() : 0;
                if (objCount > 0) break;
            }
        }

        if (objCount > 0)
        {
            // EnableFallbackMode(true) 내부에서 suppressNormalIndicators = false 처리됨
            osi.SetFallbackMinDuration(minDuration);
            osi.EnableFallbackMode(true, GetFallbackConfig(), autoDisable: true, reason: $"DataLoaded_objCount={objCount}");
        }
        else
        {
            osi.SetSuppressNormalIndicators(false); // 오브젝트 없으면 억제 해제
        }
    }

    private OffScreenIndicator GetCachedOSI()
    {
        if (cachedOSI == null)
            cachedOSI = FindFirstObjectByType<OffScreenIndicator>();
        return cachedOSI;
    }

    IEnumerator StartAREnvironmentMonitoring()
    {
        // fallback은 OnDataPreFetchCompleted에서 데이터 로드 후 활성화됨
        // 여기서는 AR 환경 모니터링만 시작

        // AR 서브시스템 준비 대기 (최대 15초)
        // 첫 설치 시 카메라 권한 승인까지 서브시스템이 null일 수 있음
        float waitTime = 0f;
        float maxSubsystemWait = 15f;
        while (waitTime < maxSubsystemWait)
        {
            if (arSession != null && arSession.subsystem != null)
            {
                if (arSession.subsystem.trackingState == TrackingState.Tracking)
                    break;
            }

            waitTime += 0.5f;
            yield return new WaitForSeconds(0.5f);
        }

        isCheckingAREnvironment = true;
        CheckAREnvironment();
        StartCoroutine(ForceEnvironmentCheckAfterDelay());

        // 오브젝트가 생성될 때까지 fallback 유지 (tracking 확립 후에도)
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null && enableDataManagerMonitoring)
        {
            yield return StartCoroutine(WaitForFirstObjectsAndDisableFallback(osi));
        }
    }

    /// <summary>
    /// 오브젝트 로드 상태를 모니터링 (fallback 해제는 OffScreenIndicator 자동 타이머에 위임)
    /// </summary>
    IEnumerator WaitForFirstObjectsAndDisableFallback(OffScreenIndicator osi)
    {
        float maxWait = 60f;
        float waited = 0f;

        while (waited < maxWait)
        {
            // 백그라운드 복귀 중이면 이 코루틴은 간섭하지 않음
            if (isBackgroundRecovering)
            {
                yield return new WaitForSeconds(1f);
                waited += 1f;
                continue;
            }

            int objCount = dataManager != null ? dataManager.GetSpawnedObjectsCount() : 0;
            bool isTracking = arSession?.subsystem?.trackingState == TrackingState.Tracking;
            bool isFB = osi != null && osi.IsFallbackMode;

            // 오브젝트 존재 + AR 트래킹 정상 → fallback 해제
            if (objCount > 0)
            {
#if UNITY_EDITOR
                // 에디터에서는 AR 서브시스템이 없으므로 오브젝트만 있으면 해제
                if (osi != null)
                {
                    if (osi.IsFallbackMode)
                    {
                        osi.EnableFallbackMode(false, forceDisable: true, reason: "FirstObjs_Editor");
                        yield break;
                    }
                }
#else
                if (isTracking)
                {
                    if (osi != null)
                    {
                        if (osi.IsFallbackMode)
                        {
                            // fallback ON 상태 → 즉시 해제
                            osi.EnableFallbackMode(false, reason: "FirstObjs_Tracking");
                            yield break;
                        }
                        else
                        {
                            // 레이스 컨디션: 조건 충족이지만 fallback 아직 활성화 안 됨
                            // ActivateFallbackAfterDelay가 아직 실행 안 됐을 수 있음 → 대기
                            float extraWait = 0f;
                            while (extraWait < 3f)
                            {
                                yield return new WaitForSeconds(0.2f);
                                extraWait += 0.2f;
                                waited += 0.2f;
                                if (osi.IsFallbackMode)
                                {
                                    osi.EnableFallbackMode(false, reason: "FirstObjs_RaceResolve");
                                    yield break;
                                }
                            }
                            // 3초 대기해도 fallback 안 켜짐 → autoDisable 타이머에 위임
                            yield break;
                        }
                    }
                    yield break;
                }
                else
                {
                }
                // 트래킹 아직 안 됨 → fallback 유지하면서 계속 대기
#endif
            }

            if (hasShownEnvironmentGuidance)
            {
                while (hasShownEnvironmentGuidance && waited < maxWait)
                {
                    waited += 1f;
                    yield return new WaitForSeconds(1f);
                }
                if (osi != null && osi.IsFallbackMode)
                {
                    osi.EnableFallbackMode(false, forceDisable: true, reason: "EnvGuidance_End");
                }
                yield break;
            }

            waited += 1f;
            yield return new WaitForSeconds(1f);
        }

        if (osi != null)
        {
            osi.EnableFallbackMode(false, forceDisable: true, reason: "FirstObjs_Timeout");
        }
    }

    IEnumerator ForceEnvironmentCheckAfterDelay()
    {
        yield return new WaitForSeconds(5f);
        
        if (!isCheckingAREnvironment)
        {
            isCheckingAREnvironment = true;
        }
    }
    
    // 트래킹 Lost → 즉시 fallback 진입 시 사용하는 플래그
    // hasShownEnvironmentGuidance 없이 fallback에 진입한 경우를 추적
    private bool isFallbackWithoutGuidance = false;
    private float lastFallbackDisableTime = 0f; // fallback 해제 시점 (재진입 쿨다운용)


    void CheckAREnvironment()
    {
        if (arSession == null || arSession.subsystem == null)
        {
            // 세션 미초기화 시 fallback 진입하지 않음 (첫 설치 시 권한 대기 중에 fallback 영구 유지 방지)
            return;
        }

        TrackingState currentTrackingState = arSession.subsystem.trackingState;
        AREnvironmentIssue issue = DetermineEnvironmentIssue(currentTrackingState);

        // 트래킹 Lost/Recovery는 CheckTrackingStateChange()에서 매 프레임 처리
        // 여기서는 환경 분석(어둡다/특징점 부족 등)만 담당

        if (issue != AREnvironmentIssue.None)
        {
            HandleEnvironmentIssue(issue);
        }
        else if (hasShownEnvironmentGuidance)
        {
            StopDotAnimation();
            HideARGuidance();
            hasShownEnvironmentGuidance = false;
        }

        lastTrackingState = currentTrackingState;
    }
    
    /// <summary>
    /// GPS 신호(위치 서비스)가 사용 가능한 상태인지 — 위치 기반 오브젝트 스폰 전제 조건.
    /// Running이면 준비됨. Initializing/Stopped(아직 잡는 중)이면 미준비 → "GPS 신호 로딩 중" 안내.
    /// Failed(권한 거부 등)는 준비된 것으로 간주(true)해서 무한 안내를 피하고 다른 경로에 위임.
    /// </summary>
    bool IsGpsReady()
    {
#if UNITY_EDITOR
        return true; // 에디터는 GPS 시뮬레이션이 없으므로 항상 준비됨 처리
#else
        LocationServiceStatus status = Input.location.status;
        if (status == LocationServiceStatus.Running) return true;
        if (status == LocationServiceStatus.Failed) return true; // 권한 거부 등 — GPS 안내 대신 다른 처리에 위임
        return false; // Initializing / Stopped — 아직 신호 잡는 중
#endif
    }

    AREnvironmentIssue DetermineEnvironmentIssue(TrackingState trackingState)
    {
        // 0-1. GPS 신호 미획득 — 최우선. 위치가 없으면 위치 기반 데이터 페치/지오스페이셜
        //      앵커 자체가 불가능 → 오브젝트가 "아예" 안 뜨는 단계이므로 GPS 안내를 먼저 띄움.
        //      (권한 거부 등 Failed 상태는 제외 — 무한 안내 방지, 다른 경로가 처리)
        if (!IsGpsReady())
        {
            return AREnvironmentIssue.GpsLoading;
        }

        // 0. ExcessiveMotion(이동 중 흔들림)은 환경 문제가 아니므로 항상 무시
        // 빠른 이동 모드 여부와 무관하게 ExcessiveMotion 시 오브젝트/데이터 로드 유지
        {
            NotTrackingReason reason = NotTrackingReason.None;
            if (arSession?.subsystem != null)
                reason = arSession.subsystem.notTrackingReason;

            if (reason == NotTrackingReason.ExcessiveMotion)
            {
                // 어두움/카메라 가림 같은 진짜 환경 문제만 감지
                if (IsEnvironmentTooDark()) return AREnvironmentIssue.TooDark;
                if (IsCameraCovered()) return AREnvironmentIssue.CameraCovered;
                return AREnvironmentIssue.None;
            }
        }

        // 1. DataManager 상태 먼저 체크 (최우선순위)
        if (enableDataManagerMonitoring && dataManager != null && IsDataManagerHeavyLoading())
        {
            return AREnvironmentIssue.DataLoading;
        }

        // 2. 어두운 환경 체크 (트래킹 상태와 무관하게 우선 체크)
        if (IsEnvironmentTooDark())
        {
            return AREnvironmentIssue.TooDark;
        }

        // 3. 트래킹이 정상이고 환경도 밝으면 문제 없음
        if (trackingState == TrackingState.Tracking)
        {
            trackingLostStartTime = 0f;
            return AREnvironmentIssue.None;
        }

        // 4. DataManager 작업 중이면 환경 감지 지연 (트래킹 정상일 때만 — Limited/None이면 즉시 분석)
        if (enableDataManagerMonitoring && dataManager != null && IsDataManagerRecentlyActive())
        {
            return AREnvironmentIssue.None;
        }

        // 5. 트래킹에 문제가 있으면 환경 분석 (오브젝트 수와 무관)
        if (trackingState == TrackingState.None || trackingState == TrackingState.Limited)
        {
            // 트래킹 손실 시작 시점 기록
            if (lastTrackingState == TrackingState.Tracking || trackingLostStartTime == 0f)
            {
                trackingLostStartTime = Time.realtimeSinceStartup;
            }

            float elapsed = Time.realtimeSinceStartup - trackingLostStartTime;
            if (elapsed > trackingLostTimeout)
            {
                return AnalyzeTrackingIssue();
            }
        }

        return AREnvironmentIssue.None;
    }
    
    AREnvironmentIssue AnalyzeTrackingIssue()
    {
        // NotTrackingReason 활용 (ARFoundation 제공)
        NotTrackingReason reason = NotTrackingReason.None;
        if (arSession?.subsystem != null)
        {
            reason = arSession.subsystem.notTrackingReason;
        }

        // NotTrackingReason 기반 판단
        // ExcessiveMotion은 이동 중 흔들림이므로 환경 문제로 취급하지 않음 (None 반환)
        switch (reason)
        {
            case NotTrackingReason.InsufficientLight:
                return AREnvironmentIssue.TooDark;
            case NotTrackingReason.ExcessiveMotion:
                return AREnvironmentIssue.None; // 이동 중 흔들림은 환경 문제 아님
            case NotTrackingReason.InsufficientFeatures:
                return AREnvironmentIssue.NoFeatures;
            case NotTrackingReason.Unsupported:
                return AREnvironmentIssue.SessionPreparing;
        }

        // NotTrackingReason이 None이거나 Initializing인 경우 밝기/특징점 기반 판단
        if (IsCameraCovered())
        {
            return AREnvironmentIssue.CameraCovered;
        }

        if (IsEnvironmentTooDark())
        {
            return AREnvironmentIssue.TooDark;
        }

        return AREnvironmentIssue.InsufficientLight;
    }
    
    bool IsDataManagerHeavyLoading()
    {
        if (dataManager == null || !isMonitoringDataManager) return false;
        
        int currentObjectCount = dataManager.GetSpawnedObjectsCount();
        int objectIncrease = currentObjectCount - lastObjectCount; // 증가량만 계산
        float timeSinceLastChange = Time.realtimeSinceStartup - lastObjectCountChangeTime;
        
        // 오브젝트가 생성되는 경우만 체크 (삭제는 무시)
        if (objectIncrease <= 0) return false;
        
        // Creation Time 안에 Creation Count 이상 생성된 경우 감지
        return (timeSinceLastChange <= creationTime && objectIncrease >= creationCount);
    }
    
    bool IsDataManagerRecentlyActive()
    {
        if (dataManager == null || !isMonitoringDataManager) return false;
        
        float timeSinceLastChange = Time.realtimeSinceStartup - lastObjectCountChangeTime;
        
        // DataManager 작업 완료 후 1초 동안은 환경 감지 보류
        return timeSinceLastChange <= 1f;
    }
    
    bool HasSufficientObjects()
    {
        if (dataManager == null || !isMonitoringDataManager) return false;
        
        int currentObjectCount = dataManager.GetSpawnedObjectsCount();
        return currentObjectCount >= sufficientObjectCount;
    }
    
    bool IsEnvironmentTooDark()
    {
        float averageBrightness = GetAverageBrightness();
        return averageBrightness < darkEnvironmentThreshold;
    }
    
    float GetAverageBrightness()
    {
        // 실제 ARCameraManager 밝기 사용
        if (lastCameraBrightness.HasValue)
        {
            return lastCameraBrightness.Value;
        }

        // fallback: 밝기 데이터 없을 때 트래킹 상태로 추정
        if (arSession?.subsystem?.trackingState == TrackingState.Tracking)
        {
            return 0.7f;
        }

        return 0.3f; // 밝기 데이터 없고 트래킹도 안 되면 어둡다고 판단
    }

    bool IsCameraCovered()
    {
        float brightness = GetAverageBrightness();
        return brightness < 0.01f;
    }
    
    void HandleEnvironmentIssue(AREnvironmentIssue issue)
    {
        if (R0926CompassMode.Engaged) return;   // 나침반 모드가 맡고 있다
        if (hasShownEnvironmentGuidance)
        {
            return;
        }

        hasShownEnvironmentGuidance = true;
        isFallbackWithoutGuidance = false; // 환경안내가 fallback 관리를 인계

        // 즉시 vs 디바운스 분기. 이전엔 fallback ON이 항상 즉시였고 패널만 2.5초 지연됐는데,
        // 그 사이 "fallback 있는데 안내 없는" 갭이 생겼음. 이제 두 가지를 같은 타이밍에 묶음:
        // - SessionPreparing: 즉시 fallback + 패널 + 점 애니메이션 (loading 느낌)
        // - DataLoading + immediate flag: fallback 없이 패널만 (오브젝트 자체가 아직 없음)
        // - 그 외: 2.5초 디바운스 후 fallback + 패널 동시 (정적 메시지 — 사용자 액션 안내)
        if (issue == AREnvironmentIssue.SessionPreparing)
        {
            string envMsg = GetEnvironmentGuidanceMessage(issue);
            EnterFallbackWithGuidance(reason: $"EnvIssue_{issue}", customMessage: envMsg, animateDots: true);
            StartCoroutine(AutoRetryEnvironmentCheck(issue));
        }
        else if (issue == AREnvironmentIssue.GpsLoading)
        {
            // GPS 미획득 — 오브젝트 자체가 아직 없음. fallback(화살표) 없이 패널 + 점 애니메이션만.
            // ShowAREnvironmentGuidance가 GpsLoading은 점 애니메이션 + AutoRetry 자체 시작.
            string guidanceMessage = GetEnvironmentGuidanceMessage(issue);
            ShowAREnvironmentGuidance(guidanceMessage, issue);
        }
        else if (issue == AREnvironmentIssue.DataLoading && enableImmediateDataManagerUI)
        {
            // DataLoading은 fallback 진입 안 함 — 패널만 (ShowAREnvironmentGuidance 자체적으로 AutoRetry 시작)
            string guidanceMessage = GetEnvironmentGuidanceMessage(issue);
            ShowAREnvironmentGuidance(guidanceMessage, issue);
        }
        else
        {
            StartCoroutine(ShowDelayedEnvironmentGuidance(issue));
        }
    }

    IEnumerator ShowDelayedEnvironmentGuidance(AREnvironmentIssue issue)
    {
        yield return new WaitForSeconds(2.5f);
        if (R0926CompassMode.Engaged) { hasShownEnvironmentGuidance = false; yield break; }   // 그사이 나침반 모드가 켜졌다

        AREnvironmentIssue currentIssue = DetermineEnvironmentIssue(
            arSession?.subsystem?.trackingState ?? TrackingState.None);

        if (currentIssue == issue && hasShownEnvironmentGuidance)
        {
            string guidanceMessage = GetEnvironmentGuidanceMessage(issue);
            if (issue == AREnvironmentIssue.DataLoading)
            {
                // DataLoading은 fallback 없이 패널만
                ShowAREnvironmentGuidance(guidanceMessage, issue);
            }
            else
            {
                // fallback + 다국어 안내 패널 동시 진입 (정적 메시지 — 점 애니메이션 없음)
                EnterFallbackWithGuidance(reason: $"EnvIssue_{issue}", customMessage: guidanceMessage, animateDots: false);
                StartCoroutine(AutoRetryEnvironmentCheck(issue));
            }
        }
        else if (currentIssue == AREnvironmentIssue.None)
        {
            hasShownEnvironmentGuidance = false;
        }
    }
    
    string GetEnvironmentGuidanceMessage(AREnvironmentIssue issue)
    {
        Dictionary<AREnvironmentIssue, Dictionary<string, string>> messages = 
            new Dictionary<AREnvironmentIssue, Dictionary<string, string>>
        {
            [AREnvironmentIssue.TooDark] = new Dictionary<string, string>
            {
                ["ko"] = "환경이 너무 어둡습니다.\n조명을 켜시거나 밝은 곳으로 이동해주세요.",
                ["en"] = "The environment is too dark.\nPlease turn on lights or move to a brighter area.",
                ["zh"] = "环境太暗了。\n请打开灯光或移动到明亮的地方。",
                ["ja"] = "環境が暗すぎます。\nライトをつけるか、明るい場所に移動してください。",
                ["es"] = "El ambiente está muy oscuro.\nPor favor, enciende las luces o muévete a un lugar más brillante."
            },
            [AREnvironmentIssue.NoFeatures] = new Dictionary<string, string>
            {
                ["ko"] = "특징점이 부족합니다.\n패턴이나 텍스처가 있는 표면을 비춰주세요.",
                ["en"] = "Insufficient visual features.\nPlease point camera at surfaces with patterns or textures.",
                ["zh"] = "视觉特征不足。\n请将相机对准有图案或纹理的表面。",
                ["ja"] = "視覚的特徴が不足しています。\nパターンやテクスチャのある表面にカメラを向けてください。",
                ["es"] = "Características visuales insuficientes.\nPor favor, apunta la cámara a superficies con patrones o texturas."
            },
            [AREnvironmentIssue.InsufficientLight] = new Dictionary<string, string>
            {
                ["ko"] = "조명이 부족합니다.\n더 밝은 환경에서 사용해주세요.",
                ["en"] = "Insufficient lighting.\nPlease use in a brighter environment.",
                ["zh"] = "光线不足。\n请在更明亮的环境中使用。",
                ["ja"] = "照明が不足しています。\nより明るい環境でご使用ください。",
                ["es"] = "Iluminación insuficiente.\nPor favor, úsalo en un ambiente más brillante."
            },
            [AREnvironmentIssue.CameraCovered] = new Dictionary<string, string>
            {
                ["ko"] = "카메라가 가려져 있습니다.\n손가락이나 물체를 치워주세요.",
                ["en"] = "Camera appears to be covered.\nPlease remove fingers or objects from camera.",
                ["zh"] = "相机似乎被遮挡了。\n请移开手指或物体。",
                ["ja"] = "カメラが覆われているようです。\n指や物体をカメラから取り除いてください。",
                ["es"] = "La cámara parece estar cubierta.\nPor favor, retira los dedos u objetos de la cámara."
            },
            [AREnvironmentIssue.ExcessiveMotion] = new Dictionary<string, string>
            {
                ["ko"] = "기기를 너무 빠르게 움직이고 있습니다.\n천천히 움직여주세요.",
                ["en"] = "Moving too fast.\nPlease move the device slowly.",
                ["zh"] = "设备移动过快。\n请缓慢移动。",
                ["ja"] = "デバイスの動きが速すぎます。\nゆっくり動かしてください。",
                ["es"] = "Movimiento demasiado rápido.\nPor favor, mueve el dispositivo lentamente."
            },
            [AREnvironmentIssue.DataLoading] = new Dictionary<string, string>
            {
                ["ko"] = "AR 오브젝트 처리 중입니다.\n잠시만 기다려주세요.",
                ["en"] = "Processing AR objects.\nPlease wait a moment.",
                ["zh"] = "正在处理AR对象。\n请稍等片刻。",
                ["ja"] = "ARオブジェクトを処理中です。\n少々お待ちください。",
                ["es"] = "Procesando objetos AR.\nPor favor, espera un momento."
            },
            [AREnvironmentIssue.SessionPreparing] = new Dictionary<string, string>
            {
                ["ko"] = "AR 세션 작동 준비 중",
                ["en"] = "Preparing AR session",
                ["zh"] = "正在准备AR会话",
                ["ja"] = "ARセッション準備中",
                ["es"] = "Preparando sesión AR"
            },
            [AREnvironmentIssue.GpsLoading] = new Dictionary<string, string>
            {
                ["ko"] = "GPS 신호 로딩 중",
                ["en"] = "Loading GPS signal",
                ["zh"] = "正在加载GPS信号",
                ["ja"] = "GPS信号を読み込み中",
                ["es"] = "Cargando señal GPS"
            }
        };
        
        if (messages.ContainsKey(issue) && messages[issue].ContainsKey(currentLanguage))
        {
            return messages[issue][currentLanguage];
        }
        
        if (messages.ContainsKey(issue))
        {
            return messages[issue]["en"];
        }
        
        return L("AR 환경을 확인해주세요.", "Please check your AR environment.", "AR環境を確認してください。", "请检查AR环境。", "Revisa tu entorno AR.");
    }
    
    void ShowAREnvironmentGuidance(string message, AREnvironmentIssue issue)
    {
        // 기존 로딩 UI만 사용 (스피너 포함)
        if (loadingPanel) loadingPanel.SetActive(true);
        StartSpinner();

        // SessionPreparing/DataLoading/GpsLoading은 점 애니메이션 적용 (글자 고정, 점만 하나씩)
        if (issue == AREnvironmentIssue.SessionPreparing || issue == AREnvironmentIssue.DataLoading
            || issue == AREnvironmentIssue.GpsLoading)
        {
            StartDotAnimation(message);
        }
        else
        {
            UpdateMessage(message);
        }

        // DataLoading이 아닌 경우에만 AutoRetry 시작 (이미 시작된 경우 중복 방지)
        if (issue != AREnvironmentIssue.DataLoading)
        {
            StartCoroutine(AutoRetryEnvironmentCheck(issue));
        }
    }
    
    IEnumerator AutoRetryEnvironmentCheck(AREnvironmentIssue issue)
    {
        // 환경 복구(None)될 때까지 계속 모니터링 — 타임아웃으로 리셋하지 않음
        // 안내 텍스트만 일정 시간 후 숨기고, fallback 모드는 환경 복구까지 유지
        float textDisplayTime = 10f;
        float elapsed = 0f;
        bool textHidden = false;

        while (hasShownEnvironmentGuidance)
        {
            yield return new WaitForSeconds(1f);
            if (R0926CompassMode.Active) yield break;   // 나침반 모드가 안내를 거뒀다
            elapsed += 1f;

            AREnvironmentIssue currentIssue = DetermineEnvironmentIssue(
                arSession?.subsystem?.trackingState ?? TrackingState.None);

            if (currentIssue == AREnvironmentIssue.None)
            {
                // 환경 복구 → 안내 숨기고 fallback 해제
                HideARGuidance();
                hasShownEnvironmentGuidance = false;
                break;
            }
            else if (currentIssue != issue)
            {
                // 환경 이슈 종류 변경 → 안내 텍스트 업데이트
                string newGuidanceMessage = GetEnvironmentGuidanceMessage(currentIssue);
                UpdateMessage(newGuidanceMessage);
                issue = currentIssue;
                // 텍스트 타이머 리셋
                elapsed = 0f;
                textHidden = false;
                if (loadingPanel) loadingPanel.SetActive(true);
            }

            // 안내 텍스트만 일정 시간 후 숨김 (fallback 모드는 유지)
            if (!textHidden && elapsed >= textDisplayTime)
            {
                StopDotAnimation();
                StopSpinner();
                if (loadingPanel) loadingPanel.SetActive(false);
                textHidden = true;
            }
        }
    }
    
    /// <summary>
    /// fallback 해제 시 모든 매니저의 오브젝트에 거리 필터 적용
    /// 200m 밖 오브젝트를 SetActive(false)로 비활성화
    /// </summary>
    /// <summary>
    /// 모든 매니저의 3D 렌더러만 on/off (SetActive 건드리지 않음 → Target 유지)
    /// fallback 진입 시 숨기고, 해제 시 복원
    /// </summary>
    /// <summary>
    /// 모든 매니저의 오브젝트를 SetActive(false)로 숨김 (백그라운드 복구 시 사용)
    /// </summary>
    private void HideAllManagerObjects()
    {
        if (dataManager != null) dataManager.SetAllObjectsVisible(false);
        if (TourAPIManager.Instance != null) TourAPIManager.Instance.SetAllObjectsVisible(false);
        if (SubwayManager.Instance != null) SubwayManager.Instance.SetAllObjectsVisible(false);
        if (TerminalManager.Instance != null) TerminalManager.Instance.SetAllObjectsVisible(false);
        if (TrainStationManager.Instance != null) TrainStationManager.Instance.SetAllObjectsVisible(false);
        if (StoreManager.Instance != null) StoreManager.Instance.SetAllObjectsVisible(false);
        if (WorldManager.Instance != null) WorldManager.Instance.SetAllObjectsVisible(false);
        R0926HuntTreasure.SetObjectsActive(false);   // 보물찾기 AR 보물 (매니저는 아니지만 같은 앵커·같은 복구)
    }

    private void SetAllManagerRenderersVisible(bool visible)
    {
        if (dataManager != null) dataManager.SetAllRenderersVisible(visible);
        if (TourAPIManager.Instance != null) TourAPIManager.Instance.SetAllRenderersVisible(visible);
        if (SubwayManager.Instance != null) SubwayManager.Instance.SetAllRenderersVisible(visible);
        if (TerminalManager.Instance != null) TerminalManager.Instance.SetAllRenderersVisible(visible);
        if (TrainStationManager.Instance != null) TrainStationManager.Instance.SetAllRenderersVisible(visible);
        if (StoreManager.Instance != null) StoreManager.Instance.SetAllRenderersVisible(visible);
        if (WorldManager.Instance != null) WorldManager.Instance.SetAllRenderersVisible(visible);
        R0926HuntTreasure.SetRenderersVisible(visible);
    }

    private void RestoreAllManagerObjects()
    {
        float maxDist = PlayerPrefs.GetFloat("MaxDisplayDistance", 5000f);
        float lat = 0f, lon = 0f;
#if UNITY_EDITOR
        if (VirtualLocation.Instance != null) { lat = VirtualLocation.Instance.Latitude; lon = VirtualLocation.Instance.Longitude; }
#else
        if (Input.location.status == LocationServiceStatus.Running) { lat = Input.location.lastData.latitude; lon = Input.location.lastData.longitude; }
#endif
        // GPS 미획득 시 DataManager의 마지막 GPS 위치를 fallback으로 사용
        if (lat == 0f && lon == 0f && dataManager != null)
        {
            Vector2 lastPos = dataManager.GetLastFetchPosition();
            lat = lastPos.x;
            lon = lastPos.y;
        }
        if (dataManager != null) dataManager.UpdateDistanceFilter(maxDist, lat, lon);
        if (TourAPIManager.Instance != null) TourAPIManager.Instance.UpdateDistanceFilter(maxDist, lat, lon);
        if (SubwayManager.Instance != null) SubwayManager.Instance.UpdateDistanceFilter(maxDist, lat, lon);
        if (TerminalManager.Instance != null) TerminalManager.Instance.UpdateDistanceFilter(maxDist, lat, lon);
        if (TrainStationManager.Instance != null) TrainStationManager.Instance.UpdateDistanceFilter(maxDist, lat, lon);
        if (StoreManager.Instance != null) StoreManager.Instance.UpdateDistanceFilter(maxDist, lat, lon);
        if (WorldManager.Instance != null) WorldManager.Instance.UpdateDistanceFilter(maxDist, lat, lon);
        R0926HuntTreasure.SetObjectsActive(true);   // 보이는 거리 안일 때만 띄워 두므로 거리 필터 없이 다시 켠다
    }

    /// <summary>
    /// 백그라운드 복귀 시 ARSession 재시작으로 망가진 anchor를 즉시 재시도.
    /// AllocationLoop(10초 주기)를 기다리지 않고 트래킹 복구 직후 호출하여 풀 오브젝트
    /// 표시 지연 최소화.
    /// </summary>
    private void ForceRetryAllAnchors()
    {
        if (dataManager != null) dataManager.RetryFailedAnchors();
        if (TourAPIManager.Instance != null) TourAPIManager.Instance.RetryFailedAnchors();
        if (SubwayManager.Instance != null) SubwayManager.Instance.RetryFailedAnchors();
        if (TerminalManager.Instance != null) TerminalManager.Instance.RetryFailedAnchors();
        if (TrainStationManager.Instance != null) TrainStationManager.Instance.RetryFailedAnchors();
        if (StoreManager.Instance != null) StoreManager.Instance.RetryFailedAnchors();
        if (WorldManager.Instance != null) WorldManager.Instance.RetryFailedAnchors();
        R0926HuntTreasure.RetryFailedAnchors();
    }

    void HideARGuidance()
    {
        StopDotAnimation();
        StopSpinner();
        if (loadingPanel) loadingPanel.SetActive(false);

        // 거리 + 카테고리 필터 먼저 적용 → 범위 밖 오브젝트 비활성화
        RestoreAllManagerObjects();
        // 앵커 재생성은 FilterManager.AllocationLoop의 RetryFailedAnchors(매 2초)가 자동 처리

        // fallback 모드 해제
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null && osi.IsFallbackMode)
        {
            osi.EnableFallbackMode(false, forceDisable: true, reason: "HideGuidance");
        }
    }

    public AREnvironmentIssue GetCurrentEnvironmentIssue()
    {
        if (!enableAREnvironmentDetection || arSession?.subsystem == null)
        {
            return AREnvironmentIssue.None;
        }
        
        return DetermineEnvironmentIssue(arSession.subsystem.trackingState);
    }
    
    IEnumerator InitializeDataManagerMonitoring()
    {
        if (targetDataManager != null)
        {
            dataManager = targetDataManager;
        }
        else
        {
            // ⭐ Singleton 패턴 사용으로 최적화 (FindObjectOfType 제거)
            dataManager = DataManager.Instance;

            // Instance가 아직 없으면 잠시 대기
            int maxWait = 10;
            while (dataManager == null && maxWait > 0)
            {
                yield return new WaitForSeconds(0.5f);
                dataManager = DataManager.Instance;
                maxWait--;
            }
        }

        if (dataManager != null)
        {
            lastObjectCount = dataManager.GetSpawnedObjectsCount();
            lastObjectCountChangeTime = Time.realtimeSinceStartup;
            isMonitoringDataManager = true;
        }
    }
    
    // 임계값 만족시 즉시 UI 표시
    void CheckARObjectChanges()
    {
        int currentObjectCount = dataManager.GetSpawnedObjectsCount();

        if (currentObjectCount != lastObjectCount)
        {
            int objectChange = currentObjectCount - lastObjectCount;
            float timeSinceLastChange = Time.realtimeSinceStartup - lastObjectCountChangeTime;

            if (objectChange > 0)
            {
                // 임계값 조건 만족시 즉시 UI 표시
                if (enableImmediateDataManagerUI &&
                    timeSinceLastChange <= creationTime &&
                    objectChange >= creationCount)
                {
                    if (!hasShownEnvironmentGuidance && !isLoading)
                    {
                        hasShownEnvironmentGuidance = true;
                        string message = GetEnvironmentGuidanceMessage(AREnvironmentIssue.DataLoading);
                        ShowAREnvironmentGuidance(message, AREnvironmentIssue.DataLoading);
                        StartCoroutine(AutoRetryEnvironmentCheck(AREnvironmentIssue.DataLoading));
                    }
                }
            }

            lastObjectCount = currentObjectCount;
            lastObjectCountChangeTime = Time.realtimeSinceStartup;
        }
    }
    
    void TriggerARObjectLoading(string customMessage, int objectCount)
    {
        if (isLoading || !enableDataManagerMonitoring) return;
        
        if (Time.realtimeSinceStartup - lastLoadingTime < loadingCooldown)
        {
            return;
        }

        lastLoadingTime = Time.realtimeSinceStartup;

        ShowARLoading(() => { }, customMessage);
    }
    
    IEnumerator ARSpecificLoading(System.Action arWork, string customMessage)
    {
        isLoading = true;
        
        ShowLoadingUI();
        UpdateMessage(customMessage);
        
        float startTime = Time.realtimeSinceStartup;
        
        yield return new WaitForEndOfFrame();
        yield return new WaitForEndOfFrame();
        
        try
        {
            arWork?.Invoke();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"AR 작업 중 오류: {e.Message}");
        }
        
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(fixedLoadingTime);
        
        HideLoadingUI();
        isLoading = false;
    }
    
    IEnumerator ForcedLoadingProcess(System.Action heavyWork, string category)
    {
        isLoading = true;
        
        ShowLoadingUI();
        string[] messages = GetMessages(category);
        UpdateMessage(messages[0]);
        
        yield return new WaitForEndOfFrame();
        
        try
        {
            heavyWork?.Invoke();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"강제 로딩 작업 중 오류: {e.Message}");
        }
        
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(fixedLoadingTime);
        
        HideLoadingUI();
        isLoading = false;
    }
    
    IEnumerator LoadingProcessWithPreload(System.Action heavyWork, string category)
    {
        isLoading = true;
        
        ShowLoadingUI();
        string[] categoryMessages = GetMessages(category);
        UpdateMessage(categoryMessages[0]);
        
        yield return new WaitForEndOfFrame();
        
        try
        {
            heavyWork?.Invoke();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"로딩 작업 중 오류: {e.Message}");
        }
        
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(fixedLoadingTime);
        
        HideLoadingUI();
        isLoading = false;
    }
    
    IEnumerator LoadingProcess(System.Action heavyWork, string category)
    {
        isLoading = true;
        
        ShowLoadingUI();
        string[] categoryMessages = GetMessages(category);
        UpdateMessage(categoryMessages[0]);
        
        yield return new WaitForEndOfFrame();
        
        try
        {
            heavyWork?.Invoke();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"로딩 작업 중 오류: {e.Message}");
        }
        
        yield return new WaitForEndOfFrame();
        yield return new WaitForSeconds(fixedLoadingTime);
        
        HideLoadingUI();
        isLoading = false;
    }
    
    void ShowLoadingUI()
    {
        if (loadingPanel) loadingPanel.SetActive(true);
        StartSpinner();
    }

    void HideLoadingUI()
    {
        if (loadingPanel) loadingPanel.SetActive(false);
        StopSpinner();
        StopDotAnimation();
        // StopAllCoroutines 사용 금지 — HandleBackgroundRecovery, CheckAREnvironment 등이 중단됨
    }

    /// <summary>
    /// fallback 모드 진입 + 다국어 안내 패널을 함께 표시.
    /// 사용자에게 "지금 복구 중"을 명확히 알리기 위한 통합 헬퍼 — 화살표만으로는
    /// 오브젝트/타겟이 0개일 때 사용자가 헤매는 문제를 방지.
    ///
    /// 메시지 기본값은 다국어 'AR 세션 복구 중'. customMessage로 env-issue별
    /// 구체 안내(예: "어둡습니다, 조명이 있는 곳으로...", "특징점 부족, 카메라를 움직이세요")
    /// 전달 가능. animateDots=false면 점 애니메이션 없이 정적 메시지(사용자 액션 안내용).
    ///
    /// HandleBackgroundRecovery처럼 자체 패널 흐름을 가진 곳은 이 헬퍼 대신 직접
    /// osi.EnableFallbackMode + 패널을 따로 제어 (BG 복구는 데이터 재로드까지 묶음).
    /// </summary>
    private void EnterFallbackWithGuidance(string reason, OffScreenIndicator.FallbackConfig config = null, bool autoDisable = false, string customMessage = null, bool animateDots = true)
    {
        if (R0926CompassMode.Engaged) return;   // 나침반 모드가 자리를 잡고 있다 — 화살표·안내 없이
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null)
        {
            osi.EnableFallbackMode(true, config ?? GetFallbackConfig(), autoDisable, reason: reason);
        }

        string baseMessage = customMessage ?? GetSessionRecoveringMessage();
        if (loadingPanel) loadingPanel.SetActive(true);
        StartSpinner();
        if (animateDots)
        {
            StartDotAnimation(baseMessage);
        }
        else
        {
            // 정적 메시지 — 점 애니메이션 정리 후 메시지만 표시 (사용자 액션 안내용)
            StopDotAnimation();
            UpdateMessage(baseMessage);
        }
    }

    /// <summary>
    /// EnterFallbackWithGuidance와 쌍 — fallback 해제 + 안내 패널 숨김 동시 처리.
    /// BG 복구 진행 중이면 패널은 BG 복구가 직접 관리 중이므로 건드리지 않음.
    /// </summary>
    private void ExitFallbackWithGuidance(string reason, bool forceDisable = false)
    {
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null && osi.IsFallbackMode)
        {
            osi.EnableFallbackMode(false, forceDisable: forceDisable, reason: reason);
        }

        // BG 복구 중이면 패널은 BG 복구가 관리 — 끄지 않음
        if (isBackgroundRecovering) return;

        StopDotAnimation();
        if (loadingPanel) loadingPanel.SetActive(false);
        StopSpinner();
    }
    
    void UpdateMessage(string message)
    {
        if (loadingText) loadingText.text = message;
    }
    
    void StartSpinner()
    {
        if (spinnerCoroutine != null) return; // 중복 방지
        if (loadingSpinner) spinnerCoroutine = StartCoroutine(SpinnerAnimation());
    }

    void StopSpinner()
    {
        if (spinnerCoroutine != null)
        {
            StopCoroutine(spinnerCoroutine);
            spinnerCoroutine = null;
        }
    }

    IEnumerator SpinnerAnimation()
    {
        while (loadingPanel && loadingPanel.activeInHierarchy && loadingSpinner)
        {
            loadingSpinner.transform.Rotate(0, 0, -90 * Time.deltaTime);
            yield return null;
        }
        spinnerCoroutine = null; // 자연 종료 시 정리
    }

    /// <summary>
    /// 점(.) 하나씩 추가되는 애니메이션 (위치 고정: 보이는 점 + 투명 점으로 총 3자리 유지)
    /// </summary>
    IEnumerator DotAnimation(string baseMessage)
    {
        int dotCount = 0;
        while (true)
        {
            dotCount = (dotCount % 3) + 1;
            string visibleDots = new string('.', dotCount);
            // 나머지 점은 투명 색상으로 채워서 전체 폭 고정 (텍스트 흔들림 방지)
            int invisibleCount = 3 - dotCount;
            string invisibleDots = invisibleCount > 0
                ? $"<color=#00000000>{new string('.', invisibleCount)}</color>"
                : "";
            UpdateMessage(baseMessage + visibleDots + invisibleDots);
            yield return new WaitForSeconds(0.6f);
        }
    }

    void StartDotAnimation(string baseMessage)
    {
        StopDotAnimation();
        dotAnimationCoroutine = StartCoroutine(DotAnimation(baseMessage));
    }

    void StopDotAnimation()
    {
        if (dotAnimationCoroutine != null)
        {
            StopCoroutine(dotAnimationCoroutine);
            dotAnimationCoroutine = null;
        }
    }

    /// <summary>
    /// "AR 세션 복구 중" 다국어 메시지
    /// </summary>
    string GetSessionRecoveringMessage()
    {
        switch (currentLanguage)
        {
            case "ko": return "AR 세션 복구 중";
            case "ja": return "ARセッション復旧中";
            case "zh": return "AR会话恢复中";
            case "es": return "Recuperando sesión AR";
            default:   return "Recovering AR session";
        }
    }
    
    bool ShouldForceLoading(string category)
    {
        if (!enablePreemptiveLoading) return false;
        
        string[] forceCategories = { "Data", "AR", "Model", "Heavy", "Network" };
        foreach (string forceCategory in forceCategories)
        {
            if (category.Contains(forceCategory))
            {
                return true;
            }
        }
        
        return false;
    }
    
    string GetCurrentLanguageName()
    {
        SystemLanguage lang = AppLanguage.AsSystemLanguage();
        switch (lang)
        {
            case SystemLanguage.Korean: return "한국어";
            case SystemLanguage.Japanese: return "日本語";
            case SystemLanguage.Chinese: return "中文";
            case SystemLanguage.Spanish: return "Español";
            default: return "English";
        }
    }
    
    void InitializeMessages()
    {
        allMessages = new Dictionary<string, Dictionary<SystemLanguage, string[]>>();
        
        allMessages["General"] = new Dictionary<SystemLanguage, string[]>
        {
            [SystemLanguage.English] = new string[] { "Loading.." },
            [SystemLanguage.Korean] = new string[] { "로딩 중.." },
            [SystemLanguage.Japanese] = new string[] { "ロード中.." },
            [SystemLanguage.Chinese] = new string[] { "正在加载.." },
            [SystemLanguage.Spanish] = new string[] { "Cargando.." }
        };
        
        allMessages["Data"] = new Dictionary<SystemLanguage, string[]>
        {
            [SystemLanguage.English] = new string[] { "Loading data.." },
            [SystemLanguage.Korean] = new string[] { "데이터 로딩 중.." },
            [SystemLanguage.Japanese] = new string[] { "データロード中.." },
            [SystemLanguage.Chinese] = new string[] { "正在加载数据.." },
            [SystemLanguage.Spanish] = new string[] { "Cargando datos.." }
        };
        
        allMessages["Network"] = new Dictionary<SystemLanguage, string[]>
        {
            [SystemLanguage.English] = new string[] { "Connecting.." },
            [SystemLanguage.Korean] = new string[] { "연결 중.." },
            [SystemLanguage.Japanese] = new string[] { "接続中.." },
            [SystemLanguage.Chinese] = new string[] { "正在连接.." },
            [SystemLanguage.Spanish] = new string[] { "Conectando.." }
        };
        
        allMessages["Optimization"] = new Dictionary<SystemLanguage, string[]>
        {
            [SystemLanguage.English] = new string[] { "Optimizing.." },
            [SystemLanguage.Korean] = new string[] { "최적화 중.." },
            [SystemLanguage.Japanese] = new string[] { "最適化中.." },
            [SystemLanguage.Chinese] = new string[] { "正在优化.." },
            [SystemLanguage.Spanish] = new string[] { "Optimizando.." }
        };
    }
    
    string[] GetMessages(string category)
    {
        // 중국어 기기는 ChineseSimplified 로 오는데 표는 Chinese 키라 영어가 나오던 문제 → AppLanguage 로 통일
        SystemLanguage currentLanguage = AppLanguage.AsSystemLanguage();
        
        if (!allMessages.ContainsKey(category))
        {
            category = "General";
        }
        
        var categoryMessages = allMessages[category];
        
        if (categoryMessages.ContainsKey(currentLanguage))
        {
            return categoryMessages[currentLanguage];
        }
        
        return categoryMessages[SystemLanguage.English];
    }
    
    public void ShowDataLoading(System.Action action) 
    { 
        ShowLoading(action, "Data"); 
    }
    
    public void ShowNetworkLoading(System.Action action) 
    { 
        ShowLoading(action, "Network"); 
    }
    
    public void LoadARObject(System.Action action) 
    { 
        ShowARLoading(action, L("AR 오브젝트 로딩 중..", "Loading AR objects..", "ARオブジェクト読み込み中..", "正在加载AR对象..", "Cargando objetos AR..")); 
    }
    
    public void PlaceARModel(System.Action action) 
    { 
        ShowARLoading(action, L("AR 모델 배치 중..", "Placing AR model..", "ARモデル配置中..", "正在放置AR模型..", "Colocando modelo AR..")); 
    }
    
    public void CreateARAnchors(System.Action action) 
    { 
        ShowARLoading(action, L("AR 앵커 생성 중..", "Creating AR anchors..", "ARアンカー作成中..", "正在创建AR锚点..", "Creando anclas AR..")); 
    }
    
    public bool IsDataManagerLoading()
    {
        return dataManager != null && !dataManager.IsDataLoaded();
    }
    
    public void ShowDataManagerLoading(string operation = null)
    {
        if (dataManager == null) return;
        operation ??= L("데이터 처리 중..", "Processing data..", "データ処理中..", "正在处理数据..", "Procesando datos..");

        ShowARLoading(() => { }, operation);
    }
    
    public bool IsLoading => isLoading;
    
    public void CheckAREnvironmentManually()
    {
        if (enableAREnvironmentDetection)
        {
            CheckAREnvironment();
        }
    }
    
    public void SetAREnvironmentDetection(bool enabled)
    {
        enableAREnvironmentDetection = enabled;
        isCheckingAREnvironment = enabled;
        
        if (!enabled)
        {
            HideARGuidance();
            hasShownEnvironmentGuidance = false;
        }
    }
    
    public void ForceResolveEnvironmentIssue()
    {
        if (hasShownEnvironmentGuidance)
        {
            HideARGuidance();
            hasShownEnvironmentGuidance = false;
        }
    }
    
    // ✅ 추가된 공개 메서드들
    
    /// <summary>
    /// DataManager 즉시 UI 표시 옵션 설정
    /// </summary>
    public void SetImmediateDataManagerUI(bool enabled)
    {
        enableImmediateDataManagerUI = enabled;
    }
    
    /// <summary>
    /// DataManager 임계값 설정 (Creation Time과 Creation Count)
    /// </summary>
    public void SetDataManagerThreshold(float time, int count)
    {
        creationTime = time;
        creationCount = count;
    }
    
    /// <summary>
    /// 현재 DataManager 임계값 조건 확인
    /// </summary>
    public bool IsDataManagerThresholdMet()
    {
        if (dataManager == null || !isMonitoringDataManager) return false;
        
        int currentObjectCount = dataManager.GetSpawnedObjectsCount();
        int objectIncrease = currentObjectCount - lastObjectCount;
        float timeSinceLastChange = Time.realtimeSinceStartup - lastObjectCountChangeTime;
        
        return (objectIncrease > 0 && timeSinceLastChange <= creationTime && objectIncrease >= creationCount);
    }
    

    // ============================================================
    // 에디터 테스트용 public 메서드 (Inspector ContextMenu + Custom Editor 버튼)
    // ============================================================

    /// <summary>
    /// 테스트: AR 세션 준비 중 (폴백 모드 + 점 애니메이션)
    /// </summary>
    [ContextMenu("Test: Session Preparing (폴백모드)")]
    public void DebugSessionPreparing()
    {
        hasShownEnvironmentGuidance = false;
        HandleEnvironmentIssue(AREnvironmentIssue.SessionPreparing);
    }

    [ContextMenu("Test: Fallback ON")]
    public void DebugFallbackOn()
    {
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null) osi.EnableFallbackMode(true, GetFallbackConfig(), reason: "Debug_Manual");
    }

    [ContextMenu("Test: Fallback OFF")]
    public void DebugFallbackOff()
    {
        OffScreenIndicator osi = GetCachedOSI();
        if (osi != null) osi.EnableFallbackMode(false, forceDisable: true, reason: "Debug_Manual");
    }

    /// <summary>
    /// Inspector 설정값으로 FallbackConfig 생성
    /// </summary>
    private OffScreenIndicator.FallbackConfig GetFallbackConfig()
    {
        return new OffScreenIndicator.FallbackConfig
        {
            baseScaleMultiplier = fallbackBaseScaleMultiplier,
            scaleRandomMin = fallbackScaleRandomMin,
            scaleRandomMax = fallbackScaleRandomMax,
            pulseSpeed = fallbackPulseSpeed,
            pulseAmplitude = fallbackPulseAmplitude,
            marginTop = fallbackMarginTop,
            marginBottom = fallbackMarginBottom,
            marginLeft = fallbackMarginLeft,
            marginRight = fallbackMarginRight,
            maxIndicatorCount = fallbackMaxIndicatorCount
        };
    }

    [ContextMenu("Test: Hide Guidance (복구)")]
    public void DebugHideGuidance()
    {
        HideARGuidance();
        hasShownEnvironmentGuidance = false;
    }

    [ContextMenu("Test: Dark Environment")]
    public void DebugDarkEnvironment()
    {
        hasShownEnvironmentGuidance = false;
        HandleEnvironmentIssue(AREnvironmentIssue.TooDark);
    }

    [ContextMenu("Test: No Features")]
    public void DebugNoFeatures()
    {
        hasShownEnvironmentGuidance = false;
        HandleEnvironmentIssue(AREnvironmentIssue.NoFeatures);
    }

    [ContextMenu("Test: Camera Covered")]
    public void DebugCameraCovered()
    {
        hasShownEnvironmentGuidance = false;
        HandleEnvironmentIssue(AREnvironmentIssue.CameraCovered);
    }

    [ContextMenu("Test: Data Loading")]
    public void DebugDataLoading()
    {
        hasShownEnvironmentGuidance = false;
        HandleEnvironmentIssue(AREnvironmentIssue.DataLoading);
    }

    [ContextMenu("Test: Background Recovery")]
    public void DebugBackgroundRecovery()
    {
        StartCoroutine(HandleBackgroundRecovery());
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}