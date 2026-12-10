using PixelPlay.OffScreenIndicator;
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

[DefaultExecutionOrder(-1)]
public class OffScreenIndicator : MonoBehaviour
{
    // 개발용 진단 로그 — WOOPANG_DEBUG 가 정의된 빌드에서만 호출이 남는다 (출시 빌드에서는 호출 자체가 빠짐)
    [System.Diagnostics.Conditional("WOOPANG_DEBUG")]
    private static void DbgLog(object message) => UnityEngine.Debug.Log(message);

    [Range(0.1f, 0.9f)]
    [Tooltip("Horizontal distance offset of the indicators from the center of the screen")]
    [SerializeField] private float screenBoundOffsetX = 0.9f;

    [Range(0.1f, 0.9f)]
    [Tooltip("Vertical distance offset of the indicators from the center of the screen")]
    [SerializeField] private float screenBoundOffsetY = 0.9f;

    // 추가: 상하좌우 추가 경계 값 (픽셀 단위)
    [Tooltip("Additional top boundary offset in pixels")]
    [SerializeField] private float additionalBoundOffsetTop = 0f;

    [Tooltip("Additional bottom boundary offset in pixels")]
    [SerializeField] private float additionalBoundOffsetBottom = 0f;

    [Tooltip("Additional left boundary offset in pixels")]
    [SerializeField] private float additionalBoundOffsetLeft = 0f;

    [Tooltip("Additional right boundary offset in pixels")]
    [SerializeField] private float additionalBoundOffsetRight = 0f;

    /// <summary>화살표 구역을 기기·방향에 맞춰 바꿀 때 (0926: 위는 노치 아래 · 아래는 도크 위 · 가로는 오른쪽 도크 왼쪽까지 — R0926IndicatorBounds)</summary>
    public float AdditionalBoundOffsetTop { get => additionalBoundOffsetTop; set => additionalBoundOffsetTop = value; }
    public float AdditionalBoundOffsetBottom { get => additionalBoundOffsetBottom; set => additionalBoundOffsetBottom = value; }
    public float AdditionalBoundOffsetLeft { get => additionalBoundOffsetLeft; set => additionalBoundOffsetLeft = value; }
    public float AdditionalBoundOffsetRight { get => additionalBoundOffsetRight; set => additionalBoundOffsetRight = value; }
    public float ScreenBoundOffsetX => screenBoundOffsetX;
    public float ScreenBoundOffsetY => screenBoundOffsetY;

    private Camera mainCamera;
    private Vector3 screenCentre;
    private int boundsW, boundsH;   // screenCentre 를 잰 화면 크기 — 가로 ↔ 세로로 바뀌면 다시 잰다

    // Canvas 좌표 변환용
    private Canvas parentCanvas;
    private RectTransform canvasRectTransform;
    private RectTransform panelRectTransform;

    private List<Target> targets = new List<Target>();
    private HashSet<Target> disabledFallbackTargets = new HashSet<Target>(); // fallback 중 비활성화된 타겟 보존

    public static Action<Target, bool> TargetStateChanged;

    /// <summary>필터·배분이 오브젝트를 끄는 동안 true (FilterManager) — 화살표 모드여도 그 화살표를 남기지 않는다.
    /// 화살표 모드는 AR 이 복구되는 동안 꺼진 오브젝트의 화살표를 붙들어 두는데, 필터로 뺀 곳·배분에서 빠진 곳까지 붙들면 오브젝트 없는 화살표가 남았다</summary>
    public static bool DropDisabledArrows;

    // ============================================================
    // Fallback Mode - AR 세션 미작동 시 화살표 분산 배치 + 펄스
    // ============================================================
    private bool isFallbackMode = false;
    public bool IsFallbackMode => isFallbackMode;
    public int GetActiveTargetCount() => targets.Count;

    // Fallback 진입 안내 — UX 개선 (지하철 이동 중 갑자기 오브젝트 사라지는 현상 안내)
    [Header("Fallback Notification")]
    [Tooltip("Fallback 진입 시 Toast 안내 사이 최소 간격 (초). 짧은 간격 반복 진입 시 toast 폭주 방지")]
    [SerializeField] private float fallbackToastCooldown = 30f;
    [Tooltip("Fallback 진입 시 Toast 안내 활성화")]
    [SerializeField] private bool emitFallbackToast = true;
    private float lastFallbackToastTime = -100f;

    // fallback 진입 전 일반 모드 인디케이터 억제 (앱 시작 시 화살표 뭉침 방지)
    private bool suppressNormalIndicators = false;
    private Dictionary<Target, FallbackData> fallbackDataMap = new Dictionary<Target, FallbackData>();
    private FallbackConfig currentFallbackConfig;
    private float fallbackStartTime = 0f; // fallback 모드 시작 시간 (realtimeSinceStartup)
    private float fallbackStartTimeScaled = 0f; // fallback 모드 시작 시간 (Time.time)
    private Vector2 fallbackCanvasSize;          // 분산 자리를 잡을 때의 캔버스 크기 — 화면이 돌면 다시 잡는다

    // ============================================================
    // Fallback → 정상 전환 애니메이션
    // ============================================================
    private bool isTransitioning = false;
    private float transitionStartTime = 0f;

    [Header("=== Fallback 전환 설정 ===")]
    [Tooltip("Fallback 최소 유지 시간 (초) — 이 시간 전에 해제 요청이 오면 대기")]
    [SerializeField] private float fallbackMinDuration = 2f;

    [Tooltip("Fallback 오프닝 애니메이션 시간 (초) — 중앙에서 모서리로 퍼져나감")]
    [SerializeField] private float fallbackOpeningDuration = 1f;

    [Tooltip("Fallback → 정상 전환 시 보간 시간 (초)")]
    [SerializeField] private float fallbackTransitionDuration = 0.6f;

    [Tooltip("Fallback → Box 전환 시 fade-out 시간 (초)")]
    [SerializeField] private float fallbackFadeOutDuration = 0.4f;

    // 전환 중 각 인디케이터의 시작 위치/스케일/회전 저장
    private class TransitionData
    {
        public Vector3 startPosition;
        public Vector3 startScale;
        public Quaternion startRotation;
    }
    private Dictionary<Target, TransitionData> transitionDataMap = new Dictionary<Target, TransitionData>();
    private HashSet<Target> fadeOutTargets = new HashSet<Target>(); // box 전환으로 fade-out 대상

    // 화살표 겹침 방지용 최소 간격 (Canvas 픽셀 단위)
    [Header("=== 화살표 겹침 방지 ===")]
    [Tooltip("화살표 간 최소 간격 (Canvas 픽셀)")]
    [SerializeField] private float arrowMinSpacing = 80f;

    [Header("=== 인디케이터 거리 제한 ===")]
    [Tooltip("이 거리(m) 이상의 오브젝트는 인디케이터 표시 안함 (0이면 제한 없음)")]
    [SerializeField] private float maxIndicatorDistance = 0f;

    [Header("거리별 투명도 (화살표+박스 공통)")]
    [Tooltip("이 거리(m) 이하는 완전 불투명 (오브젝트가 보이는 가까운 구간)")]
    [SerializeField] private float indicatorFadeNearDistance = 50f;
    [Tooltip("이 거리(m) 이상은 indicatorFarAlpha (가장 멀리 = 가장 흐림)")]
    [SerializeField] private float indicatorFadeFarDistance = 300f;
    [Tooltip("near 를 막 넘어선 지점(화살표 시작)의 투명도")]
    [Range(0f, 1f)]
    [SerializeField] private float indicatorFadeStartAlpha = 0.6f;
    [Tooltip("far 이상(최대거리)의 투명도")]
    [Range(0f, 1f)]
    [SerializeField] private float indicatorFarAlpha = 0.3f;
    [Tooltip("박스(화면 안 오브젝트)에도 거리 투명도를 적용할지")]
    [SerializeField] private bool fadeBoxToo = true;

    [Header("거리별 투명도 — 설정 '멀리 있는 오브젝트 흐리게' 강하게 (위 값은 약하게)")]
    [SerializeField] private float strongFadeNearDistance = 35f;
    [SerializeField] private float strongFadeFarDistance = 240f;
    [Range(0f, 1f)]
    [SerializeField] private float strongFadeStartAlpha = 0.45f;
    [Range(0f, 1f)]
    [SerializeField] private float strongFarAlpha = 0.12f;

    [Header("=== 일반 모드 인디케이터 개수 제한 ===")]
    [Tooltip("일반 모드에서 인디케이터 최대 표시 개수 (0이면 제한 없음) — 화면 안 박스를 먼저 남기고 화살표는 가까운 순")]
    [SerializeField] private int maxNormalIndicatorCount = 12;

    [Header("=== 화살표 위치 스무딩 ===")]
    [Tooltip("화살표 위치 보간 속도 (높을수록 빠르게 이동, 0이면 즉시)")]
    [SerializeField] private float arrowSmoothSpeed = 8f;

    [Header("=== 목록에서 고른 장소 강조 ===")]
    [Tooltip("목록 줄을 누르면 그 장소의 박스·화살표 글자 뒤에 이 시간(초) 동안 분홍 스티커 (크기는 그대로)")]
    [SerializeField] private float focusDuration = 4f;
    private Target focusTarget;
    private float focusFrom = -1f, focusUntil = -1f;
    private Target holdTarget;   // 길안내 중인 장소 — 안내가 끝날 때까지 강조 (11-26 25번)

    // 각 타겟의 이전 프레임 스크린 위치/각도 캐시 (스무딩용)
    private Dictionary<Target, Vector3> previousArrowScreenPositions = new Dictionary<Target, Vector3>();
    private Dictionary<Target, float> previousArrowAngles = new Dictionary<Target, float>();

    private struct ArrowInfo
    {
        public Target target;
        public Vector3 screenPosition;
        public float angle;
        public float distanceFromCamera;
        public bool isArrow;
        public bool skipThisFrame;
    }

    /// <summary>
    /// 폴백 모드 설정값 (LoadingManager에서 전달)
    /// </summary>
    public class FallbackConfig
    {
        public float baseScaleMultiplier = 1.5f;      // 기본 스케일 배수
        public float scaleRandomMin = 0.85f;           // 스케일 랜덤 최소
        public float scaleRandomMax = 1.3f;            // 스케일 랜덤 최대
        public float pulseSpeed = 0.8f;                // 펄스 속도
        public float pulseAmplitude = 0.15f;           // 펄스 진폭
        public float marginTop = 0.08f;                // 상단 마진 (비율)
        public float marginBottom = 0.05f;             // 하단 마진
        public float marginLeft = 0.05f;               // 좌측 마진
        public float marginRight = 0.05f;              // 우측 마진
        public int maxIndicatorCount = 30;             // 최대 화살표 표시 개수 — 기본 10이었으나 우리 데이터는 18+ 타겟이라 부족
    }

    private class FallbackData
    {
        public Vector3 assignedPosition;    // 모서리 위의 Canvas 월드 좌표
        public float assignedAngle;         // 화살표 회전각
        public float baseScale;             // 기본 스케일 (랜덤)
        public float pulsePhaseOffset;      // 펄스 애니메이션 위상 오프셋
    }

    void Awake()
    {
        mainCamera = FindFirstObjectByType<ARCameraManager>()?.GetComponent<Camera>() ?? Camera.main;
        if (mainCamera == null)
        {
            Debug.LogError("[OSID] AR 카메라 또는 메인 카메라를 찾을 수 없습니다!");
            return;
        }

        RefreshScreenCentre();

        // Canvas 좌표 변환을 위해 부모 Canvas 캐싱
        parentCanvas = GetComponentInParent<Canvas>();
        if (parentCanvas != null)
            canvasRectTransform = parentCanvas.GetComponent<RectTransform>();

        // 자신의 RectTransform 캐싱
        panelRectTransform = GetComponent<RectTransform>();

        TargetStateChanged += HandleTargetStateChanged;

        // PlaceListManager의 거리 슬라이더 값과 동기화
        if (maxIndicatorDistance <= 0f)
        {
            maxIndicatorDistance = PlayerPrefs.GetFloat("MaxDisplayDistance", 5000f);
        }
    }

    /// <summary>
    /// 인디케이터 최대 표시 거리 설정 (PlaceListManager 거리 슬라이더 연동용)
    /// </summary>
    public void SetMaxIndicatorDistance(float distance)
    {
        maxIndicatorDistance = distance;
    }

    /// <summary>인디케이터 위치 계산에 쓰는 카메라 (AR 카메라)</summary>
    public Camera ViewCamera => mainCamera;

    /// <summary>
    /// 목록에서 고른 장소의 인디케이터(화면 안이면 박스, 밖이면 화살표)를 잠깐 강조한다 —
    /// 글자 뒤에 분홍 스티커를 붙이고(delay 초 뒤부터 — 목록 줄이 잠깐 밝혀지고 목록이 내려가는 동안),
    /// 거리 흐림·개수 제한·거리 제한을 받지 않고, 다른 인디케이터 위에 그린다.
    /// 지금 제자리에 보여 줄 수 없으면(AR 위치 미확정·화살표 분산 모드·인디케이터를 안 쓰는 대상) false.
    /// </summary>
    public bool Focus(Target target, float delay = 0f)
    {
        if (target == null || mainCamera == null || isFallbackMode || suppressNormalIndicators) return false;
        if (!targets.Contains(target) || !target.IsAnchorReady) return false;
        Vector3 sp = OffScreenIndicatorCore.GetScreenPosition(mainCamera, target.transform.position);
        if (OffScreenIndicatorCore.IsTargetVisible(sp) ? !target.NeedBoxIndicator : !target.NeedArrowIndicator) return false;
        focusTarget = target;
        focusFrom = Time.unscaledTime + Mathf.Max(0f, delay);
        focusUntil = focusFrom + focusDuration;
        return true;
    }

    /// <summary>
    /// 길안내 중인 장소 — 안내가 끝날 때까지 강조를 이어 간다 (11-26 대표님 25번 「방향안내할 때 강조해서 인디케이터 보이는 건 방향안내가 끝날 때까지 유지하도록 해줘」).
    /// 목록 강조(Focus)와 같은 모양 · 같은 예외(거리 흐림 · 개수 · 거리 제한 없음 · 다른 인디케이터 위). null 이면 놓는다 — R0926GuideArrow 가 잡고 놓는다
    /// </summary>
    public Target Held { get => holdTarget; set => holdTarget = value; }

    /// <summary>이 좌표에서 within m 안의 장소 — 이름이 같은 것 먼저, 그다음 가까운 것 (사람 · 보물 · 미리보기는 뺀다). 없으면 null</summary>
    public Target FindAt(double lat, double lon, float within, string name)
    {
        Target best = null;
        float bestM = float.MaxValue;
        bool bestSame = false;
        foreach (var t in targets)
        {
            if (t == null || !t.isActiveAndEnabled || t.Pinned || t.OnIndicatorTapped != null) continue;
            float m = t.GetGPSDistance(lat, lon);
            if (m < 0f || m > within) continue;
            bool same = !string.IsNullOrEmpty(name) && t.PlaceName == name;
            if (best == null || (same && !bestSame) || (same == bestSame && m < bestM)) { best = t; bestM = m; bestSame = same; }
        }
        return best;
    }

    // 그 자리(within m 안)에서 조건에 맞는 것 가운데 가장 가까운 것 — 길안내가 이름이 같은 것만 붙들 때 (R0926GuideArrow · 12-08)
    public Target FindAt(double lat, double lon, float within, System.Func<Target, bool> match)
    {
        Target best = null;
        float bestM = float.MaxValue;
        foreach (var t in targets)
        {
            if (t == null || !t.isActiveAndEnabled || t.Pinned || t.OnIndicatorTapped != null || !match(t)) continue;
            float m = t.GetGPSDistance(lat, lon);
            if (m < 0f || m > within || m >= bestM) continue;
            best = t; bestM = m;
        }
        return best;
    }

    private bool IsFocused(Target t) => t != null && (t.Pinned || t == holdTarget || (focusTarget != null && t == focusTarget && Time.unscaledTime < focusUntil));

    // 화면 가운데 — 예전엔 Awake 에서 한 번만 재서, 가로로 돌리면 세로 기준 가운데·경계로 화살표를 놓아 대부분 화면 밖에 놓였다
    private void RefreshScreenCentre()
    {
        if (Screen.width == boundsW && Screen.height == boundsH) return;
        bool rotated = boundsW > 0;
        boundsW = Screen.width;
        boundsH = Screen.height;
        screenCentre = new Vector3(boundsW, boundsH, 0) / 2;
        if (!rotated) return;
        previousArrowScreenPositions.Clear();   // 옛 방향 자리에서 미끄러져 오지 않게
        previousArrowAngles.Clear();
    }

    /// <summary>화살표가 놓이는 구역 (화면 픽셀, 왼쪽 아래 기준) — 가운데 비율 경계에서 상하좌우 추가값만큼 안쪽</summary>
    private Rect ArrowBounds()
    {
        float cx = screenCentre.x, cy = screenCentre.y;
        float left = cx * (1f - screenBoundOffsetX) + additionalBoundOffsetLeft;
        float right = cx * (1f + screenBoundOffsetX) - additionalBoundOffsetRight;
        float bottom = cy * (1f - screenBoundOffsetY) + additionalBoundOffsetBottom;
        float top = cy * (1f + screenBoundOffsetY) - additionalBoundOffsetTop;
        if (right < left) left = right = (left + right) * 0.5f;
        if (top < bottom) bottom = top = (bottom + top) * 0.5f;
        return Rect.MinMaxRect(left, bottom, right, top);
    }

    /// <summary>
    /// 화면 가운데에서 대상 쪽으로 그은 선이 구역 가장자리와 만나는 곳에 화살표를 둔다 —
    /// 구역이 가운데에 대해 치우쳐 있어도(노치·도크) 화살표가 대상 방향을 그대로 가리킨다.
    /// (예전: 가운데 대칭 경계에 놓은 뒤 추가값으로 잘라, 잘린 쪽에선 화살표 자리가 대상 방향에서 벗어났다)
    /// </summary>
    private static void PlaceArrow(ref Vector3 screenPosition, out float angle, Vector3 centre, Rect r)
    {
        Vector3 d = screenPosition - centre;
        if (d.z < 0) d *= -1;   // 카메라 뒤 — 화면 투영이 뒤집혀 나온다
        if (d.x * d.x + d.y * d.y < 1e-4f) d = new Vector3(0f, -1f, 0f);   // 바로 뒤 — 아래로
        angle = Mathf.Atan2(d.y, d.x);
        float ox = Mathf.Clamp(centre.x, r.xMin, r.xMax), oy = Mathf.Clamp(centre.y, r.yMin, r.yMax);
        float tx = d.x > 0f ? (r.xMax - ox) / d.x : d.x < 0f ? (r.xMin - ox) / d.x : float.PositiveInfinity;
        float ty = d.y > 0f ? (r.yMax - oy) / d.y : d.y < 0f ? (r.yMin - oy) / d.y : float.PositiveInfinity;
        float t = Mathf.Min(tx, ty);
        screenPosition = new Vector3(ox + d.x * t, oy + d.y * t, 0f);
    }

    // 화면 픽셀 → 캔버스 논리 좌표 (가운데 = 0,0)
    private Vector2 ScreenToCanvasLocal(Vector2 screenPos)
    {
        if (canvasRectTransform == null)
            return screenPos - new Vector2(Screen.width, Screen.height) * 0.5f;
        Camera cam = null;
        if (parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = parentCanvas.worldCamera ?? mainCamera;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRectTransform, screenPos, cam, out Vector2 local);
        return local;
    }

    /// <summary>
    /// Screen 픽셀 좌표를 Canvas 월드 좌표로 변환
    /// CanvasScaler가 있으면 Screen 좌표와 Canvas 좌표가 다를 수 있음
    /// </summary>
    private Vector3 ScreenToCanvasWorldPosition(Vector3 screenPos)
    {
        if (parentCanvas == null || canvasRectTransform == null)
            return screenPos;

        Camera cam = null;
        if (parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = parentCanvas.worldCamera ?? mainCamera;

        Vector2 localPoint;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRectTransform, new Vector2(screenPos.x, screenPos.y),
            cam, out localPoint);
        return canvasRectTransform.TransformPoint(localPoint);
    }

    /// <summary>
    /// Canvas의 논리적 크기를 반환 (CanvasScaler 적용됨, 예: 1440x3200)
    /// 폴백 모드에서 화면 경계 계산에 사용
    /// </summary>
    private Vector2 GetCanvasSize()
    {
        if (canvasRectTransform != null)
            return canvasRectTransform.rect.size;
        return new Vector2(Screen.width, Screen.height);
    }

    /// <summary>
    /// Canvas 논리적 좌표(anchoredPosition 기준)를 월드 좌표로 변환
    /// Canvas pivot(0.5, 0.5) 기준: (0,0) = 화면 중앙
    /// </summary>
    private Vector3 CanvasLocalToWorldPosition(Vector2 canvasLocalPos)
    {
        if (canvasRectTransform == null)
            return new Vector3(canvasLocalPos.x, canvasLocalPos.y, 0);
        return canvasRectTransform.TransformPoint(canvasLocalPos);
    }

    void LateUpdate()
    {
        DrawIndicators();
    }

    void DrawIndicators()
    {
        // 안전장치: null/Destroyed 타겟 + orphan 인디케이터 정리
        CleanupNullTargets();
        if (Time.frameCount % 10 == 0)
            CleanupOrphanIndicators();
        RefreshScreenCentre();

        if (isFallbackMode)
        {
            DrawFallbackIndicators();
            return;
        }

        // fallback 대기 중: 일반 모드 인디케이터 억제 (앱 시작 시 화살표 뭉침 방지)
        if (suppressNormalIndicators)
            return;

        // 전환 중 진행률 계산
        float transitionT = 1f;
        if (isTransitioning)
        {
            transitionT = Mathf.Clamp01((Time.time - transitionStartTime) / fallbackTransitionDuration);
            // EaseInOutCubic 커브로 부드러운 전환
            transitionT = transitionT < 0.5f
                ? 4f * transitionT * transitionT * transitionT
                : 1f - Mathf.Pow(-2f * transitionT + 2f, 3f) / 2f;

            if (transitionT >= 1f)
            {
                isTransitioning = false;
                transitionDataMap.Clear();
                fadeOutTargets.Clear();
            }
        }

        // ── Pass 1: 각 타겟의 스크린 위치/각도/타입 수집 ──
        List<ArrowInfo> arrowInfos = new List<ArrowInfo>();
        Rect arrowBounds = ArrowBounds();

        foreach (Target target in targets)
        {
            // 앵커가 아직 생성되지 않은 오브젝트는 위치가 원점(0,0,0)이므로 표시 생략
            if (!target.IsAnchorReady)
            {
                // fallback에서 전환 후 앵커 미생성 타겟의 잔류 인디케이터 정리
                ReleaseIndicator(target);
                continue;
            }

            Vector3 screenPosition = OffScreenIndicatorCore.GetScreenPosition(mainCamera, target.transform.position);
            bool isTargetVisible = OffScreenIndicatorCore.IsTargetVisible(screenPosition);
            float distanceFromCamera = target.GetDistanceFromCamera(mainCamera.transform.position);

            // 거리 필터: maxIndicatorDistance 밖의 타겟은 인디케이터 표시 안 함 (목록에서 고른 장소는 강조 동안 예외)
            // 카메라 거리 + GPS 거리 이중 체크 (트래킹 Lost 시 카메라 거리가 부정확할 수 있음)
            if (maxIndicatorDistance > 0f && !IsFocused(target))
            {
                bool outOfRange = distanceFromCamera > maxIndicatorDistance;
                // GPS 거리도 체크 (GPS가 유효한 경우)
                if (!outOfRange && Input.location.status == LocationServiceStatus.Running)
                {
                    float gpsDist = target.GetGPSDistance(Input.location.lastData.latitude, Input.location.lastData.longitude);
                    if (gpsDist >= 0f && gpsDist > maxIndicatorDistance) outOfRange = true;
                }
                if (outOfRange)
                {
                    ReleaseIndicator(target, false);
                    continue;
                }
            }

            if (!target.NeedDistanceText)
                distanceFromCamera = float.MinValue;

            // 전환 중 fade-out 대상 (화살표→box 전환): 기존 화살표를 fade-out
            if (isTransitioning && fadeOutTargets.Contains(target))
            {
                if (target.indicator != null && target.indicator.ownerTarget != target)
                {
                    target.indicator = null;   // 그새 다른 타겟에게 넘어간 칸 — 손대지 않는다 (11-26 18 · 33번)
                    fadeOutTargets.Remove(target);
                }
                if (target.indicator != null)
                {
                    float fadeT = Mathf.Clamp01((Time.time - transitionStartTime) / fallbackFadeOutDuration);
                    target.indicator.SetAlpha(1f - fadeT);

                    if (fadeT >= 1f)
                    {
                        target.indicator.SetAlpha(1f);
                        ReleaseIndicator(target);
                        fadeOutTargets.Remove(target);
                    }
                    else
                    {
                        // 흐려지는 동안에도 갱신한 것으로 — 10프레임 정리가 이 칸을 꺼 다른 타겟에게 내주지 않게
                        target.indicator.lastUpdatedFrame = Time.frameCount;
                        arrowInfos.Add(new ArrowInfo { target = target, skipThisFrame = true });
                        continue;
                    }
                }
            }

#if !UNITY_EDITOR
            // 가까운 오브젝트(집/구수한농장/충청남도교육청기록원) 진단 로그 — 5프레임마다 1회
            string tname = target.gameObject.name;
            bool focusLog = (tname.Contains("Place_1_") || tname.Contains("Place_98_") || tname.Contains("Place_665_"))
                            && Time.frameCount % 60 == 0;
            if (focusLog)
            {
                Debug.Log($"[BG-iOS-DBG-OSI] {tname} visible={isTargetVisible} needBox={target.NeedBoxIndicator} needArrow={target.NeedArrowIndicator} dist={distanceFromCamera:F1} screenPos={screenPosition}");
            }
#endif

            if (target.NeedBoxIndicator && isTargetVisible)
            {
                screenPosition.z = 0;
                arrowInfos.Add(new ArrowInfo
                {
                    target = target, screenPosition = screenPosition, angle = 0f,
                    distanceFromCamera = distanceFromCamera, isArrow = false, skipThisFrame = false
                });
            }
            else if (target.NeedArrowIndicator && !isTargetVisible)
            {
                PlaceArrow(ref screenPosition, out float angle, screenCentre, arrowBounds);

                arrowInfos.Add(new ArrowInfo
                {
                    target = target, screenPosition = screenPosition, angle = angle,
                    distanceFromCamera = distanceFromCamera, isArrow = true, skipThisFrame = false
                });
            }
        }

        // ── Pass 1.4: 일반 모드 개수 제한 (가까운 순으로 maxNormalIndicatorCount개만 유지) ──
        if (maxNormalIndicatorCount > 0 && arrowInfos.Count > maxNormalIndicatorCount)
        {
            // 가까운 순, skipThisFrame은 뒤로, 목록에서 고른 장소는 맨 앞 (잘리지 않게).
            // 화면 안 박스(지금 보고 있는 것)는 화면 밖 화살표보다 먼저 남긴다 — 화살표가 많으면 눈앞에 보이는 3D 의 박스가
            // 더 가까운 화살표들에 밀려 잘려 '3D 만 떠 있던' 것 (11-18 H3)
            arrowInfos.Sort((a, b) =>
            {
                if (a.skipThisFrame != b.skipThisFrame)
                    return a.skipThisFrame ? 1 : -1;
                bool fa = IsFocused(a.target), fb = IsFocused(b.target);
                if (fa != fb)
                    return fa ? -1 : 1;
                if (a.isArrow != b.isArrow)
                    return a.isArrow ? 1 : -1;
                return a.distanceFromCamera.CompareTo(b.distanceFromCamera);
            });

            // 초과분의 인디케이터 비활성화 후 제거
            for (int i = maxNormalIndicatorCount; i < arrowInfos.Count; i++)
                ReleaseIndicator(arrowInfos[i].target, false);
            arrowInfos.RemoveRange(maxNormalIndicatorCount, arrowInfos.Count - maxNormalIndicatorCount);
        }

        // ── Pass 1.5: 화살표 겹침 해소 ──
        ResolveArrowOverlap(arrowInfos);

        // ── Pass 1.7: 화살표 위치/각도 스무딩 (진동/텔레포트 방지) ──
        if (arrowSmoothSpeed > 0f)
        {
            float lerpT = Mathf.Clamp01(Time.deltaTime * arrowSmoothSpeed);
            HashSet<Target> activeArrowTargets = new HashSet<Target>();
            for (int i = 0; i < arrowInfos.Count; i++)
            {
                ArrowInfo info = arrowInfos[i];
                if (info.skipThisFrame || !info.isArrow) continue;

                activeArrowTargets.Add(info.target);

                // 위치 스무딩
                if (previousArrowScreenPositions.TryGetValue(info.target, out Vector3 prevPos))
                {
                    info.screenPosition = Vector3.Lerp(prevPos, info.screenPosition, lerpT);
                }
                previousArrowScreenPositions[info.target] = info.screenPosition;

                // 각도 스무딩 (라디안 → 도 변환 후 LerpAngle → 라디안 복원)
                if (previousArrowAngles.TryGetValue(info.target, out float prevAngle))
                {
                    float prevDeg = prevAngle * Mathf.Rad2Deg;
                    float curDeg = info.angle * Mathf.Rad2Deg;
                    info.angle = Mathf.LerpAngle(prevDeg, curDeg, lerpT) * Mathf.Deg2Rad;
                }
                previousArrowAngles[info.target] = info.angle;

                arrowInfos[i] = info;
            }
            // 더 이상 화살표가 아닌 타겟은 캐시에서 제거
            var keysToRemove = new List<Target>();
            foreach (var kvp in previousArrowScreenPositions)
            {
                if (!activeArrowTargets.Contains(kvp.Key))
                    keysToRemove.Add(kvp.Key);
            }
            foreach (var key in keysToRemove)
            {
                previousArrowScreenPositions.Remove(key);
                previousArrowAngles.Remove(key);
            }
        }

        // ── Pass 2: 인디케이터 생성/업데이트 ──
        for (int i = 0; i < arrowInfos.Count; i++)
        {
            ArrowInfo info = arrowInfos[i];
            if (info.skipThisFrame) continue;

            Target target = info.target;
            Indicator indicator = null;

            if (!info.isArrow)
            {
                indicator = GetIndicator(ref target.indicator, IndicatorType.BOX, target, info.screenPosition);
            }
            else
            {
                indicator = GetIndicator(ref target.indicator, IndicatorType.ARROW, target, info.screenPosition);
                indicator.transform.rotation = Quaternion.Euler(0, 0, info.angle * Mathf.Rad2Deg);
            }

            if (indicator)
            {
                indicator.SetImageColor(target.TargetColor);
                bool focused = IsFocused(target);
                indicator.SetFocus(focused && (target.Pinned || target != focusTarget || Time.unscaledTime >= focusFrom));   // 목록에서 고른 것만 목록이 내려간 뒤에 (길안내로 붙든 것은 바로)

                // 거리가 멀수록 인디케이터를 흐리게. 화살표(화면 밖)는 항상 적용,
                // 박스(화면 안)는 fadeBoxToo 가 켜져 있을 때만 적용. 목록에서 고른 장소는 또렷하게, 다른 인디케이터 위에.
                if (focused)
                {
                    indicator.SetDistanceAlpha(1f);
                    Transform it = indicator.transform;
                    if (it.parent != null && it.GetSiblingIndex() < it.parent.childCount - 1) it.SetAsLastSibling();
                }
                else if (info.isArrow || fadeBoxToo)
                {
                    indicator.SetDistanceAlpha(ComputeDistanceAlpha(info.distanceFromCamera));
                }
                else
                {
                    indicator.SetDistanceAlpha(1f);
                }

                if (target.NeedDistanceText)
                {
                    indicator.SetDistanceText(info.distanceFromCamera, target.DistanceTextColor, target.PlaceName);
                }
                else
                {
                    indicator.SetDistanceText(float.MinValue, Color.clear, "");
                }

                Vector3 targetPosition = ScreenToCanvasWorldPosition(info.screenPosition);
                indicator.SetTextRotation(Quaternion.identity);

                float size;
                if (indicator.Type == IndicatorType.BOX)
                {
                    if (info.distanceFromCamera <= target.MinDistance)
                        size = target.MaxBoxSize;
                    else if (info.distanceFromCamera >= target.MaxDistance)
                        size = target.DefaultBoxSize;
                    else
                    {
                        float t = (target.MaxDistance - info.distanceFromCamera) / (target.MaxDistance - target.MinDistance);
                        size = Mathf.Lerp(target.DefaultBoxSize, target.MaxBoxSize, t);
                    }
                    indicator.SetScale(new Vector3(size, size, size));
                }
                else
                {
                    if (info.distanceFromCamera <= target.MinDistance)
                        size = target.MaxArrowSize;
                    else if (info.distanceFromCamera >= target.MaxDistance)
                        size = target.DefaultArrowSize;
                    else
                    {
                        float t = (target.MaxDistance - info.distanceFromCamera) / (target.MaxDistance - target.MinDistance);
                        size = Mathf.Lerp(target.DefaultArrowSize, target.MaxArrowSize, t);
                    }
                    indicator.SetScale(new Vector3(size, size, 1f));
                }

                // 전환 중: fallback 위치에서 실제 위치로 보간
                if (isTransitioning && transitionDataMap.ContainsKey(target) && indicator.Type == IndicatorType.ARROW)
                {
                    TransitionData td = transitionDataMap[target];
                    Vector3 targetScale = indicator.transform.localScale;
                    Quaternion targetRotation = indicator.transform.rotation;

                    indicator.transform.position = Vector3.Lerp(td.startPosition, targetPosition, transitionT);
                    indicator.transform.localScale = Vector3.Lerp(td.startScale, targetScale, transitionT);
                    indicator.transform.rotation = Quaternion.Slerp(td.startRotation, targetRotation, transitionT);
                }
                else
                {
                    indicator.transform.position = targetPosition;
                }
            }
        }
    }

    /// <summary>
    /// 화살표 간 최소 간격을 유지하도록 겹치는 화살표를 화면 가장자리를 따라 분산
    /// </summary>
    void ResolveArrowOverlap(List<ArrowInfo> infos)
    {
        if (arrowMinSpacing <= 0f) return;

        // 화살표만 필터링 (index 유지)
        List<int> arrowIndices = new List<int>();
        for (int i = 0; i < infos.Count; i++)
        {
            if (infos[i].isArrow && !infos[i].skipThisFrame)
                arrowIndices.Add(i);
        }

        if (arrowIndices.Count < 2) return;

        float spacingSq = arrowMinSpacing * arrowMinSpacing;
        Rect bounds = ArrowBounds();
        float limitLeft = bounds.xMin, limitRight = bounds.xMax, limitBottom = bounds.yMin, limitTop = bounds.yMax;

        // 반복적으로 겹침 해소 (최대 3회)
        for (int pass = 0; pass < 3; pass++)
        {
            bool anyMoved = false;

            for (int a = 0; a < arrowIndices.Count; a++)
            {
                for (int b = a + 1; b < arrowIndices.Count; b++)
                {
                    ArrowInfo infoA = infos[arrowIndices[a]];
                    ArrowInfo infoB = infos[arrowIndices[b]];

                    float dx = infoA.screenPosition.x - infoB.screenPosition.x;
                    float dy = infoA.screenPosition.y - infoB.screenPosition.y;
                    float distSq = dx * dx + dy * dy;

                    if (distSq < spacingSq)
                    {
                        // 겹침 발생 — 화면 가장자리를 따라 분산
                        float dist = Mathf.Sqrt(distSq);
                        float overlap = arrowMinSpacing - dist;
                        float halfPush = overlap * 0.5f + 1f;

                        // 방향 벡터 (동일 위치면 임의 방향)
                        Vector2 dir;
                        if (dist < 0.1f)
                        {
                            float randAngle = (a * 137.5f + b * 59.3f) % 360f * Mathf.Deg2Rad;
                            dir = new Vector2(Mathf.Cos(randAngle), Mathf.Sin(randAngle));
                        }
                        else
                        {
                            dir = new Vector2(dx / dist, dy / dist);
                        }

                        // 화면 가장자리에 가까운 축을 따라 분산
                        Vector3 posA = infoA.screenPosition;
                        Vector3 posB = infoB.screenPosition;

                        // 가장자리에 붙어있는 축을 판별하여 해당 축의 반대 축으로 분산
                        bool onLeftRight = Mathf.Abs(posA.x - limitLeft) < 5f || Mathf.Abs(posA.x - limitRight) < 5f;
                        bool onTopBottom = Mathf.Abs(posA.y - limitBottom) < 5f || Mathf.Abs(posA.y - limitTop) < 5f;

                        if (onLeftRight && !onTopBottom)
                        {
                            // 좌/우 가장자리에 있으면 Y축으로 분산
                            posA.y = Mathf.Clamp(posA.y + halfPush, limitBottom, limitTop);
                            posB.y = Mathf.Clamp(posB.y - halfPush, limitBottom, limitTop);
                        }
                        else if (onTopBottom && !onLeftRight)
                        {
                            // 상/하 가장자리에 있으면 X축으로 분산
                            posA.x = Mathf.Clamp(posA.x + halfPush, limitLeft, limitRight);
                            posB.x = Mathf.Clamp(posB.x - halfPush, limitLeft, limitRight);
                        }
                        else
                        {
                            // 모서리이거나 판별 불가 — 양방향으로 분산
                            posA.x = Mathf.Clamp(posA.x + dir.x * halfPush, limitLeft, limitRight);
                            posA.y = Mathf.Clamp(posA.y + dir.y * halfPush, limitBottom, limitTop);
                            posB.x = Mathf.Clamp(posB.x - dir.x * halfPush, limitLeft, limitRight);
                            posB.y = Mathf.Clamp(posB.y - dir.y * halfPush, limitBottom, limitTop);
                        }

                        infoA.screenPosition = posA;
                        infoB.screenPosition = posB;
                        infos[arrowIndices[a]] = infoA;
                        infos[arrowIndices[b]] = infoB;
                        anyMoved = true;
                    }
                }
            }

            if (!anyMoved) break;
        }
    }

    // ============================================================
    // Fallback Mode: 모서리에 화살표 랜덤 분산 + 느린 펄스 애니메이션
    // ============================================================

    /// <summary>
    /// 폴백 모드 ON/OFF (LoadingManager에서 호출)
    /// config가 null이면 기본값 사용
    /// </summary>
    private Coroutine delayedDisableCoroutine;
    private Coroutine autoDisableCoroutine;

    /// <summary>
    /// fallback 최소 유지 시간을 동적으로 설정 (LoadingManager에서 호출)
    /// </summary>
    public void SetFallbackMinDuration(float duration)
    {
        fallbackMinDuration = duration;
    }

    /// <summary>
    /// 일반 모드 인디케이터 억제 (fallback 진입 전 화살표 뭉침 방지)
    /// LoadingManager에서 fallback 활성화 대기 중에 호출
    /// </summary>
    public void SetSuppressNormalIndicators(bool suppress)
    {
        suppressNormalIndicators = suppress;
    }

    /// <summary>
    /// fallback 모드 활성화/비활성화
    /// autoDisable=true: 타이머 후 자동 해제 (앱 시작, 백그라운드 복귀 용)
    /// autoDisable=false: 수동 해제 전까지 유지 (환경 문제 감지 용)
    /// forceDisable=true: fallbackMinDuration 무시하고 즉시 해제 (트래킹 복구 시)
    /// </summary>
    public void EnableFallbackMode(bool enable, FallbackConfig config = null, bool autoDisable = true, bool forceDisable = false, string reason = null)
    {
        if (enable)
        {
            // 기존 타이머 모두 취소
            if (delayedDisableCoroutine != null)
            {
                StopCoroutine(delayedDisableCoroutine);
                delayedDisableCoroutine = null;
            }
            if (autoDisableCoroutine != null)
            {
                StopCoroutine(autoDisableCoroutine);
                autoDisableCoroutine = null;
            }

            if (isFallbackMode)
            {
                // 이미 fallback 중이면 autoDisable 타이머만 재시작 (영구 유지 방지)
                if (autoDisable)
                {
                    autoDisableCoroutine = StartCoroutine(AutoDisableFallback(fallbackMinDuration));
                }
                return;
            }
            isFallbackMode = true;
            isTransitioning = false;
            suppressNormalIndicators = false; // fallback 진입 시 억제 해제
            disabledFallbackTargets.Clear();
            currentFallbackConfig = config ?? new FallbackConfig();
            fallbackStartTime = Time.realtimeSinceStartup;
            fallbackStartTimeScaled = Time.time;
            AssignFallbackPositions();
            NotifyFallbackEntered(reason);
            if (autoDisable)
            {
                autoDisableCoroutine = StartCoroutine(AutoDisableFallback(fallbackMinDuration));
            }
        }
        else
        {
            // 자동 해제 타이머 취소 (수동 해제가 우선)
            if (autoDisableCoroutine != null)
            {
                StopCoroutine(autoDisableCoroutine);
                autoDisableCoroutine = null;
            }

            if (!isFallbackMode && !isTransitioning) return;

            // 최소 유지 시간 체크 (forceDisable이면 무시)
            if (!forceDisable)
            {
                float elapsed = Time.realtimeSinceStartup - fallbackStartTime;
                if (elapsed < fallbackMinDuration)
                {
                    if (delayedDisableCoroutine == null)
                    {
                        float delay = fallbackMinDuration - elapsed;
                        delayedDisableCoroutine = StartCoroutine(DelayedDisableFallback(delay));
                    }
                    return;
                }
            }
            else
            {
                // forceDisable 시 지연 해제 코루틴도 취소
                if (delayedDisableCoroutine != null)
                {
                    StopCoroutine(delayedDisableCoroutine);
                    delayedDisableCoroutine = null;
                }
            }

            StartFallbackTransition();
        }
    }

    /// <summary>
    /// Fallback 진입 시 사용자에게 Toast로 상황 안내.
    /// 짧은 간격 반복 진입 시 toast 폭주 방지 — fallbackToastCooldown 이내면 skip.
    /// 지하철·터널 등 GPS/AR 트래킹 끊김 환경에서 오브젝트·인디케이터가 갑자기 사라지는 UX 개선.
    /// </summary>
    private void NotifyFallbackEntered(string reason)
    {
        if (!emitFallbackToast) return;
        // 앱을 켜고 장소를 받은 직후의 화살표 모드는 복구가 아니다 — 'N곳을 찾았어요' 바로 밑에 'AR 세션 복구 중' 이 겹쳐 떴다 (11-05 대표님)
        if (reason != null && reason.StartsWith("DataLoaded")) return;
        if (Time.realtimeSinceStartup - lastFallbackToastTime < fallbackToastCooldown) return;
        lastFallbackToastTime = Time.realtimeSinceStartup;
        if (isActiveAndEnabled) StartCoroutine(FallbackToastUnlessPill());
    }

    // 노치 아래 알약이 이미 같은 말('AR 세션 복구 중…')을 하고 있으면 그 밑 토스트로 또 하지 않는다 — 로딩 패널은 이 호출 바로 뒤에 켜지므로 한 프레임 뒤에 본다
    private IEnumerator FallbackToastUnlessPill()
    {
        yield return null;
        if (R0926StatusPill.AnyShowing) yield break;
        if (ToastManager.Instance != null)
        {
            ToastManager.Instance.ShowWarning(R0926LocalizedText.Say("AR 세션 복구 중...", "Recovering AR session...", "ARセッションを復旧中...", "正在恢复 AR 会话...", "Recuperando la sesión de AR..."));
        }
    }

    private IEnumerator AutoDisableFallback(float duration)
    {
        yield return new WaitForSeconds(duration);
        autoDisableCoroutine = null;

        if (isFallbackMode)
        {
            StartFallbackTransition();
        }
        else
        {
        }
    }

    private IEnumerator DelayedDisableFallback(float delay)
    {
        yield return new WaitForSeconds(delay);
        delayedDisableCoroutine = null;

        if (isFallbackMode)
        {
            StartFallbackTransition();
        }
        else
        {
        }
    }

    /// <summary>
    /// fallback → 정상 모드 전환 애니메이션 시작
    /// 화살표→화살표: 위치/스케일/회전 보간
    /// 화살표→box 또는 타겟 사라짐: fade-out
    /// </summary>
    private void StartFallbackTransition()
    {
        isFallbackMode = false;
        isTransitioning = true;
        suppressNormalIndicators = false; // 전환 시작 시 억제 해제
        transitionStartTime = Time.time;
        transitionDataMap.Clear();
        fadeOutTargets.Clear();
        previousArrowScreenPositions.Clear(); // 스무딩 캐시 초기화 (fallback 위치 잔류 방지)
        previousArrowAngles.Clear();

        // 캐시된 비활성 타겟의 indicator 정리 (오브젝트가 비활성이므로 전환 불가 → 즉시 해제)
        foreach (Target target in disabledFallbackTargets)
        {
            if (target != null && target.indicator != null)
            {
                ReleaseIndicator(target);
            }
        }
        disabledFallbackTargets.Clear();

        foreach (Target target in targets)
        {
            if (target.indicator != null)
            {
                // 앵커 미생성 타겟: 정상 모드에서 표시할 위치가 없으므로 즉시 해제
                if (!target.IsAnchorReady)
                {
                    ReleaseIndicator(target);
                    continue;
                }

                transitionDataMap[target] = new TransitionData
                {
                    startPosition = target.indicator.transform.position,
                    startScale = target.indicator.transform.localScale,
                    startRotation = target.indicator.transform.rotation
                };

                Vector3 screenPos = OffScreenIndicatorCore.GetScreenPosition(mainCamera, target.transform.position);
                bool isVisible = OffScreenIndicatorCore.IsTargetVisible(screenPos);
                if (target.NeedBoxIndicator && isVisible)
                {
                    fadeOutTargets.Add(target);
                }
            }
        }

        fallbackDataMap.Clear();
    }

    /// <summary>
    /// 각 타겟에 모서리 위 랜덤 위치/스케일/위상 할당
    /// Canvas 논리적 크기(CanvasScaler 적용된 크기) 기준으로 계산
    /// LoadingManager에서 전달된 설정값(currentFallbackConfig)으로 경계/스케일 결정
    /// </summary>
    private void AssignFallbackPositions()
    {
        if (targets.Count == 0)
        {
            fallbackDataMap.Clear();
            return;
        }

        // Canvas의 논리적 크기 사용 (CanvasScaler 기준 해상도 반영됨)
        Vector2 canvasSize = GetCanvasSize();
        float cw = canvasSize.x;
        float ch = canvasSize.y;

        // canvasSize가 0이면 (레이아웃 미완료) 기존 위치 유지 — 다음 프레임에 재시도
        if (cw <= 0f || ch <= 0f)
        {
            return;
        }

        fallbackDataMap.Clear();

        FallbackConfig cfg = currentFallbackConfig ?? new FallbackConfig();

        // GPS 기반으로 가까운 순 정렬 → 거리 필터 + 이름 필터 → maxIndicatorCount개만 선택
        // (transform.position은 트래킹 Lost 시 부정확하므로 GPS 좌표 사용)
        List<Target> sortedTargets = new List<Target>(targets);
        float userLat = 0f, userLon = 0f;
        bool hasGPS = Input.location.status == LocationServiceStatus.Running;
        if (hasGPS)
        {
            userLat = Input.location.lastData.latitude;
            userLon = Input.location.lastData.longitude;
            sortedTargets.Sort((a, b) =>
                a.GetGPSDistance(userLat, userLon).CompareTo(b.GetGPSDistance(userLat, userLon)));
        }
        else if (mainCamera != null)
        {
            // GPS 없으면 카메라 거리 fallback
            Vector3 camPos = mainCamera.transform.position;
            sortedTargets.Sort((a, b) =>
                a.GetDistanceFromCamera(camPos).CompareTo(b.GetDistanceFromCamera(camPos)));
        }

        // 거리 필터: maxIndicatorDistance 밖의 타겟 제거 + 이름 없는 타겟 제거
        if (maxIndicatorDistance > 0f && hasGPS)
        {
            sortedTargets.RemoveAll(t =>
            {
                float gpsDist = t.GetGPSDistance(userLat, userLon);
                return gpsDist < 0f || gpsDist > maxIndicatorDistance;
            });
        }
        sortedTargets.RemoveAll(t => string.IsNullOrEmpty(t.PlaceName));

        int displayCount = Mathf.Min(sortedTargets.Count, cfg.maxIndicatorCount);

        // Canvas pivot(0.5, 0.5) 기준: LoadingManager에서 설정한 마진 적용
        float left   = -cw / 2f + cw * cfg.marginLeft;
        float right  =  cw / 2f - cw * cfg.marginRight;
        float bottom = -ch / 2f + ch * cfg.marginBottom;
        float top    =  ch / 2f - ch * cfg.marginTop;

        // 도크·노치 자리는 피한다 — 일반 화살표와 같은 구역 안으로 (세로: 아래 도크 위 · 가로: 오른쪽 도크 왼쪽)
        RefreshScreenCentre();
        Rect ab = ArrowBounds();
        Vector2 lo = ScreenToCanvasLocal(ab.min), hi = ScreenToCanvasLocal(ab.max);
        float l2 = Mathf.Max(left, lo.x), r2 = Mathf.Min(right, hi.x), b2 = Mathf.Max(bottom, lo.y), t2 = Mathf.Min(top, hi.y);
        if (r2 - l2 > 1f && t2 - b2 > 1f) { left = l2; right = r2; bottom = b2; top = t2; }
        fallbackCanvasSize = canvasSize;

        // 4변 둘레를 따라 균등 분배 + 약간의 랜덤 오프셋
        float w = right - left;
        float h = top - bottom;
        float perimeter = 2f * w + 2f * h;
        float spacing = perimeter / Mathf.Max(displayCount, 1);

        for (int i = 0; i < displayCount; i++)
        {
            // 균등 위치 + 랜덤 오프셋 (간격의 ±30%)
            float pos = (spacing * i + UnityEngine.Random.Range(-spacing * 0.3f, spacing * 0.3f) + perimeter) % perimeter;

            Vector2 canvasLocalPos;
            float angle;
            GetPositionOnPerimeter(pos, left, right, bottom, top, out canvasLocalPos, out angle);

            FallbackData data = new FallbackData
            {
                assignedPosition = CanvasLocalToWorldPosition(canvasLocalPos),
                assignedAngle = angle,
                baseScale = cfg.baseScaleMultiplier * UnityEngine.Random.Range(cfg.scaleRandomMin, cfg.scaleRandomMax),
                pulsePhaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f)
            };

            fallbackDataMap[sortedTargets[i]] = data;
        }
    }

    /// <summary>
    /// 둘레 위 거리 값으로 Canvas 로컬 좌표 + 바깥쪽 방향 각도 계산
    /// 화살표는 화면 모서리(바깥) 쪽을 향함
    /// </summary>
    private void GetPositionOnPerimeter(float dist, float left, float right, float bottom, float top, out Vector2 pos, out float angle)
    {
        float w = right - left;
        float h = top - bottom;

        pos = Vector2.zero;
        angle = 0f;

        if (dist < w) // 하단 변
        {
            pos = new Vector2(left + dist, bottom);
            angle = -90f; // 아래(바깥)를 향함
        }
        else if (dist < w + h) // 우측 변
        {
            pos = new Vector2(right, bottom + (dist - w));
            angle = 0f; // 오른쪽(바깥)을 향함
        }
        else if (dist < 2f * w + h) // 상단 변
        {
            pos = new Vector2(right - (dist - w - h), top);
            angle = 90f; // 위(바깥)를 향함
        }
        else // 좌측 변
        {
            pos = new Vector2(left, top - (dist - 2f * w - h));
            angle = 180f; // 왼쪽(바깥)을 향함
        }

        // 약간의 랜덤 각도 변동 (±10도)
        angle += UnityEngine.Random.Range(-10f, 10f);
    }

    /// <summary>
    /// 폴백 모드에서의 인디케이터 렌더링
    /// </summary>
    private void DrawFallbackIndicators()
    {
        // 활성 타겟 + 캐시된 비활성 타겟을 합쳐서 렌더링 대상 구성
        int totalAvailable = targets.Count + disabledFallbackTargets.Count;

        // 새로 추가된 타겟이 있으면 위치 재할당 (활성 타겟 기준)
        FallbackConfig checkCfg = currentFallbackConfig ?? new FallbackConfig();
        int mappedCount = 0;
        foreach (Target target in targets)
        {
            if (fallbackDataMap.ContainsKey(target))
                mappedCount++;
        }
        // 캐시된 비활성 타겟의 매핑 수도 카운트
        foreach (Target target in disabledFallbackTargets)
        {
            if (fallbackDataMap.ContainsKey(target))
                mappedCount++;
        }
        int expectedDisplay = Mathf.Min(totalAvailable, checkCfg.maxIndicatorCount);
        bool needsReassign = targets.Count > 0 && (mappedCount < expectedDisplay || GetCanvasSize() != fallbackCanvasSize);
        if (needsReassign)
        {
            AssignFallbackPositions();
        }

        float time = Time.time;

        // 오프닝 애니메이션 진행률 (0→1, 1초간)
        float openingT = Mathf.Clamp01((time - fallbackStartTimeScaled) / fallbackOpeningDuration);
        float openingEased = 1f + 2.70158f * Mathf.Pow(openingT - 1f, 3f) + 1.70158f * Mathf.Pow(openingT - 1f, 2f);
        openingEased = Mathf.Clamp01(openingEased);

        Vector3 centerWorld = CanvasLocalToWorldPosition(Vector2.zero);

        int renderedCount = 0;
        int skippedNoArrow = 0;
        int skippedNoFallback = 0;

        // 활성 타겟 + 캐시된 비활성 타겟 모두 렌더링
        RenderFallbackTarget(targets, ref renderedCount, ref skippedNoArrow, ref skippedNoFallback, time, openingT, openingEased, centerWorld);
        RenderFallbackTarget(disabledFallbackTargets, ref renderedCount, ref skippedNoArrow, ref skippedNoFallback, time, openingT, openingEased, centerWorld);

    }

    private void RenderFallbackTarget(IEnumerable<Target> targetList, ref int renderedCount, ref int skippedNoArrow, ref int skippedNoFallback, float time, float openingT, float openingEased, Vector3 centerWorld)
    {
        foreach (Target target in targetList)
        {
            if (target == null) continue;
            if (!target.NeedArrowIndicator) { skippedNoArrow++; continue; }
            if (!fallbackDataMap.ContainsKey(target)) { skippedNoFallback++; continue; }

            FallbackData data = fallbackDataMap[target];

            Indicator indicator = GetIndicator(ref target.indicator, IndicatorType.ARROW, target, data.assignedPosition);

            if (indicator)
            {
                indicator.SetImageColor(target.TargetColor);
                indicator.SetFocus(false);

                // fallback 모드: GPS 좌표 기반 거리 계산 (활성/비활성 타겟 모두 동일)
                if (target.NeedDistanceText)
                {
                    float gpsDistance = -1f;
                    if (Input.location.status == LocationServiceStatus.Running)
                    {
                        float userLat = Input.location.lastData.latitude;
                        float userLon = Input.location.lastData.longitude;
                        gpsDistance = target.GetGPSDistance(userLat, userLon);
                    }

                    if (gpsDistance >= 0f)
                    {
                        indicator.SetDistanceText(gpsDistance, target.DistanceTextColor, target.PlaceName);
                    }
                    else
                    {
                        indicator.SetDistanceText(float.MinValue, target.DistanceTextColor, target.PlaceName);
                    }
                }
                else
                {
                    indicator.SetDistanceText(float.MinValue, Color.clear, "");
                }

                if (openingT < 1f)
                {
                    indicator.transform.position = Vector3.Lerp(centerWorld, data.assignedPosition, openingEased);
                }
                else
                {
                    indicator.transform.position = data.assignedPosition;
                }
                indicator.transform.rotation = Quaternion.Euler(0, 0, data.assignedAngle);
                indicator.SetTextRotation(Quaternion.identity);

                FallbackConfig cfg = currentFallbackConfig ?? new FallbackConfig();
                float pulse = Mathf.Sin(time * cfg.pulseSpeed + data.pulsePhaseOffset) * cfg.pulseAmplitude;
                float size = data.baseScale * target.DefaultArrowSize * (1f + pulse);

                if (openingT < 1f)
                {
                    size *= openingEased;
                }

                indicator.SetScale(new Vector3(size, size, 1f));
                renderedCount++;
            }
        }
    }

    /// <summary>
    /// 안전장치: 매 프레임 null/Destroyed 타겟과 잔류 인디케이터 정리
    /// Destroy 타이밍으로 HandleTargetStateChanged가 미호출되는 엣지 케이스 대비
    /// </summary>
    private void CleanupNullTargets()
    {
        // targets 리스트에서 null 제거
        for (int i = targets.Count - 1; i >= 0; i--)
        {
            if (targets[i] == null)
            {
                targets.RemoveAt(i);
            }
        }

        // disabledFallbackTargets에서 null/Destroyed 타겟 정리 + 인디케이터 해제
        if (disabledFallbackTargets.Count > 0)
        {
            var toRemove = new List<Target>();
            foreach (var target in disabledFallbackTargets)
            {
                if (target == null)
                {
                    toRemove.Add(target);
                    continue;
                }
                // Destroy 후 다음 프레임에 null이 되기 전: gameObject 체크
                if (target.gameObject == null)
                {
                    if (target.indicator != null)
                    {
                        ReleaseIndicator(target);
                    }
                    toRemove.Add(target);
                }
            }
            foreach (var t in toRemove)
            {
                disabledFallbackTargets.Remove(t);
                fallbackDataMap.Remove(t);
            }
        }

        // transitionDataMap/fadeOutTargets에서 null 제거
        if (isTransitioning)
        {
            var nullTransTargets = new List<Target>();
            foreach (var kvp in transitionDataMap)
                if (kvp.Key == null) nullTransTargets.Add(kvp.Key);
            foreach (var t in nullTransTargets)
                transitionDataMap.Remove(t);

            fadeOutTargets.RemoveWhere(t => t == null);
        }
    }

    private void HandleTargetStateChanged(Target target, bool active)
    {
        string tn = target != null ? target.PlaceName : "<null>";
        int beforeTargets = targets.Count;
        int beforeFb = disabledFallbackTargets.Count;

        if (active)
        {
            if (!targets.Contains(target))
                targets.Add(target);
            disabledFallbackTargets.Remove(target);
            DbgLog($"[dbg-OSI] +ADD '{tn}' targets={targets.Count}(was {beforeTargets}) fb={disabledFallbackTargets.Count} fallbackMode={isFallbackMode}");
        }
        else
        {
            if (target == focusTarget) focusTarget = null;

            // fallback 모드 중(전환 아닌 상태): disabledFallbackTargets에 보관하여 화살표 유지
            if (isFallbackMode && !isTransitioning && !DropDisabledArrows && fallbackDataMap.ContainsKey(target))
            {
                targets.Remove(target);
                disabledFallbackTargets.Add(target);
                DbgLog($"[dbg-OSI] →FB '{tn}' targets={targets.Count}(was {beforeTargets}) fb={disabledFallbackTargets.Count}");
                return;
            }

            // 인디케이터 즉시 해제
            ReleaseIndicator(target);
            targets.Remove(target);
            disabledFallbackTargets.Remove(target);
            fallbackDataMap.Remove(target);
            transitionDataMap.Remove(target);
            fadeOutTargets.Remove(target);
            DbgLog($"[dbg-OSI] -REM '{tn}' targets={targets.Count}(was {beforeTargets}) fb={disabledFallbackTargets.Count} fallbackMode={isFallbackMode}");
        }
    }

    /// <summary>
    /// 거리 → 투명도 곡선.
    ///   near 이하           : 1.0 (오브젝트가 보이는 가까운 구간, 선명)
    ///   near ~ far          : fadeStartAlpha(0.6) → farAlpha(0.3) 선형 보간
    ///   far 이상(최대거리)  : farAlpha (가장 흐림)
    /// near 를 넘는 순간(오브젝트가 화면 밖으로 나가 화살표만 남는 지점)부터
    /// 0.6 에서 시작해 멀어질수록 0.3 까지 떨어진다.
    /// 설정 '멀리 있는 오브젝트 흐리게'(R0926PlaceSettings.FarFade)를 따른다 — 끄기면 늘 1, 약하게는 위 값, 강하게는 strong* 값
    /// (1.2.58 까지는 설정과 상관없이 늘 위 값이라, 단계를 바꿔도 화면에서 가장 잘 보이는 박스·화살표는 그대로였다)
    /// </summary>
    private float ComputeDistanceAlpha(float distance)
    {
        int lv = R0926PlaceSettings.FarFade;
        if (lv <= 0)
            return 1f;
        bool strong = lv >= 2;
        float near = strong ? strongFadeNearDistance : indicatorFadeNearDistance;
        if (distance <= near)
            return 1f;
        float t = Mathf.InverseLerp(near, strong ? strongFadeFarDistance : indicatorFadeFarDistance, distance);
        return strong ? Mathf.Lerp(strongFadeStartAlpha, strongFarAlpha, t) : Mathf.Lerp(indicatorFadeStartAlpha, indicatorFarAlpha, t);
    }

    /// <summary>
    /// 타겟이 쥔 인디케이터 칸을 돌려준다 — 칸이 아직 이 타겟 것일 때만 끄고(정리 뒤 다른 타겟에게 넘어간 칸은 그대로), 참조는 늘 비운다.
    /// 남의 칸을 끄면 그 타겟의 인디케이터(주로 화살표)가 사라졌다 (11-26 대표님 18 · 33번). reset=false 는 예전처럼 끄기만.
    /// </summary>
    private static void ReleaseIndicator(Target target, bool reset = true)
    {
        Indicator ind = target.indicator;
        target.indicator = null;
        if (ind == null || ind.ownerTarget != target) return;
        if (reset) ind.ResetForPool();
        ind.Activate(false);
    }

    /// <summary>오래 갱신 안 된 칸을 돌려줄 때 주인의 참조도 비운다 — 남으면 풀이 이 칸을 다른 타겟에게 내준 뒤 두 타겟이 한 칸을 나눠 썼다 (18 · 33번).</summary>
    private static void ReleaseStale(Indicator ind)
    {
        Target owner = ind.ownerTarget;
        if (owner != null && owner.indicator == ind) owner.indicator = null;
        ind.ResetForPool();
        ind.Activate(false);
    }

    private Indicator GetIndicator(ref Indicator indicator, IndicatorType type, Target target, Vector3 finalScreenPosition)
    {
        bool isNewlyActivated = false;

        // 꺼졌거나(정리로 반납) 다른 타겟에게 넘어간 칸은 내 것이 아니다 — 꺼진 칸을 그대로 쓰면 다시 켜지지 않아 인디케이터가 안 떴고,
        // 남의 칸을 쓰면 두 타겟이 한 칸을 나눠 써 한쪽(주로 화살표)이 사라졌다. 새 칸을 뽑는다 (11-26 대표님 18 · 33번)
        if (indicator != null && (!indicator.gameObject.activeSelf || indicator.ownerTarget != target))
        {
            if (indicator.ownerTarget == target) indicator.ResetForPool();
            indicator = null;
        }

        if (indicator != null)
        {
            if (indicator.Type != type)
            {
                indicator.ResetForPool(); // Pool 반환 전 완전히 리셋
                indicator.Activate(false);
                indicator = type == IndicatorType.BOX ? BoxObjectPool.current.GetPooledObject() : ArrowObjectPool.current.GetPooledObject();
                indicator.ownerTarget = target;
                indicator.Activate(true);
                isNewlyActivated = true;
            }
        }
        else
        {
            indicator = type == IndicatorType.BOX ? BoxObjectPool.current.GetPooledObject() : ArrowObjectPool.current.GetPooledObject();
            indicator.ownerTarget = target;
            indicator.Activate(true);
            isNewlyActivated = true;
        }

        indicator.lastUpdatedFrame = Time.frameCount;
        return indicator;
    }

    /// <summary>
    /// 활성 인디케이터 풀에서 orphan(2프레임 이상 미업데이트) 인디케이터 자동 해제
    /// Target이 Destroy되면서 인디케이터 해제를 놓친 경우의 안전장치
    /// </summary>
    private void CleanupOrphanIndicators()
    {
        int currentFrame = Time.frameCount;
        int staleThreshold = 3; // 3프레임 이상 미업데이트면 orphan

        // Arrow pool
        if (ArrowObjectPool.current != null)
        {
            foreach (var indicator in ArrowObjectPool.current.GetAllActiveIndicators())
            {
                if (indicator != null && indicator.Active && currentFrame - indicator.lastUpdatedFrame > staleThreshold)
                    ReleaseStale(indicator);
            }
        }

        // Box pool
        if (BoxObjectPool.current != null)
        {
            foreach (var indicator in BoxObjectPool.current.GetAllActiveIndicators())
            {
                if (indicator != null && indicator.Active && currentFrame - indicator.lastUpdatedFrame > staleThreshold)
                    ReleaseStale(indicator);
            }
        }
    }

    private void OnDestroy()
    {
        TargetStateChanged -= HandleTargetStateChanged;
    }
}