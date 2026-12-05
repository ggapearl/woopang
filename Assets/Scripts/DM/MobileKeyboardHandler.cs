using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// 모바일 키보드가 올라올 때 Background 패널 전체를 확장하여
/// 채팅/댓글 영역이 키보드 위에서 자연스럽게 보이도록 처리.
///
/// 핵심 동작:
/// 1. 키보드 활성화 시 패널 확장 (Background, InputArea, Viewport)
/// 2. 대화창 터치/스크롤 시 키보드 유지 (LateUpdate에서 강제 재포커스)
/// 3. 네이티브 키보드 dismiss 버튼 · 입력줄을 아래로 쓸어내리기(R0926KeyboardSwipe — 아이폰 기본 키보드엔 내리기 키가 없다)로만 키보드 닫기 허용
/// 4. 패널 비활성화(OnDisable) 시 즉시 원상 복구
///
/// ⚠ 키보드가 없을 때는 패널 위치를 건드리지 않는다 (2026-10-04).
///   예전엔 켜질 때 기억한 자리로 매 프레임 끌어당겨, 아래에서 올라오는 창(R0926SlideIn)이
///   화면 밖에 있던 순간을 '원래 자리'로 기억하면 그대로 화면 밖에 붙잡혔다 — 채팅방이 안 보이던 원인.
///   이제 키보드가 실제로 올라온 순간의 자리를 원래 자리로 기억하고, 키보드가 있는 동안·내려가는 동안만 움직인다.
/// ⚠ 키보드 위 위치는 패널의 부모 기준으로 바꿔 계산한다 — 0926 부터 대화창이 도크 윗선 틀(Clip0926) 안에 있다.
///
/// 상태 머신:
/// - keyboardLogicallyActive = true: 키보드가 열려있어야 하는 상태
///   → 패널 확장 유지, 포커스 손실 시 자동 재포커스
/// - keyboardLogicallyActive = false: 키보드 없는 상태
///   → 패널 원래 크기, 포커스 자유
/// </summary>
public class MobileKeyboardHandler : MonoBehaviour, IR0926KeyboardHost
{
    // ============================================================
    // Inspector Fields
    // ============================================================

    [Header("=== 대상 요소 ===")]
    [Tooltip("확장할 Background RectTransform (채팅/댓글 패널의 Background)")]
    public RectTransform backgroundRect;

    [Tooltip("메시지 스크롤뷰 (키보드 올라올 때 맨 아래로 스크롤)")]
    public ScrollRect chatScrollRect;

    [Tooltip("키보드 닫기 대상 InputField")]
    public InputField targetInputField;

    [Tooltip("InputArea RectTransform (참조용)")]
    public RectTransform inputAreaRect;

    [Tooltip("ScrollView RectTransform (참조용)")]
    public RectTransform scrollViewRect;

    [Header("=== 키보드 위치 설정 ===")]
    [Tooltip("키보드 위 추가 여백 (Canvas px)")]
    public float keyboardTopPadding = 0f;

    [Tooltip("패널 확장 애니메이션 속도")]
    public float lerpSpeed = 10f;

    [Header("=== 패널 확장 설정 ===")]
    [Tooltip("키보드 올라올 때 패널 확장 활성화")]
    public bool expandPanelOnKeyboard = true;

    [Tooltip("확장 시 상단 앵커 Y (0~1, 1=화면 최상단)")]
    public float expandedTopAnchorY = 1f;

    [Tooltip("확장 시 상단 오프셋 (음수=아래로, Inspector에서 조절)")]
    public float expandedTopOffset = 0f;

    [Tooltip("확장 시 좌우 오프셋 (0=화면 끝까지)")]
    public float expandedSideOffset = 0f;

    [Header("=== Viewport 패딩 설정 ===")]
    [Tooltip("ScrollView 내부 Viewport RectTransform (자동 연결)")]
    public RectTransform viewportRect;

    [Tooltip("키보드 확장 시 Viewport 상단 패딩")]
    public float expandedViewportTop = 160f;

    [Tooltip("키보드 확장 시 Viewport 하단 패딩")]
    public float expandedViewportBottom = 160f;

    [Header("=== InputArea 확장 설정 ===")]
    [Tooltip("키보드 올라올 때 InputArea 좌우 확장량 (양쪽 각각)")]
    public float inputAreaExpandX = 50f;

    [Header("=== 키보드 유지 설정 ===")]
    [Tooltip("키보드 높이 0 후 native dismiss 판단까지 대기 (초)")]
    public float dismissGracePeriod = 1.0f;

    [Tooltip("이 시간 이내에 Unity 터치가 있었으면 touch-caused로 판단 (초)")]
    public float touchRecencyThreshold = 0.3f;

    [Tooltip("키보드 재활성화 최대 시도 시간 (초) — 이 시간 초과 시 포기")]
    public float maxReactivateTime = 3.0f;

    // ============================================================
    // Original State (OnEnable 시점 저장)
    // ============================================================

    private Vector2 origBgAnchorMin, origBgAnchorMax;
    private Vector2 origBgOffsetMin, origBgOffsetMax;
    private Vector2 origViewportOffsetMin, origViewportOffsetMax;
    private Vector2 origInputAreaOffsetMin, origInputAreaOffsetMax;

    // ============================================================
    // Animation Targets
    // ============================================================

    private Vector2 targetAnchorMin, targetAnchorMax;
    private Vector2 targetOffsetMin, targetOffsetMax;
    private Vector2 targetViewportOffsetMin, targetViewportOffsetMax;
    private Vector2 targetInputAreaOffsetMin, targetInputAreaOffsetMax;

    // ============================================================
    // Core State
    // ============================================================

    private bool initialized;
    private Canvas parentCanvas;
    private RectTransform canvasRect;

    /// <summary>패널 위치를 이 처리기가 움직이는 중 (키보드가 있거나 원래 자리로 돌아가는 중)</summary>
    private bool driving;
    /// <summary>원래 자리(orig*)를 이번에 기억했는지 — 키보드가 처음 올라올 때 잡는다</summary>
    private bool captured;
    /// <summary>키보드가 떠 있는 동안 꺼 두는 부모의 잘림 (도크 윗선 틀)</summary>
    private RectMask2D parentClip;
    private bool parentClipWasOn;
    private static readonly Vector3[] corners4 = new Vector3[4];
    /// <summary>이 처리기가 마지막으로 쓴 창 자리 (다른 스크립트가 옆으로 옮긴 몫은 뺀 값) — 그사이 옆으로만 옮겨졌는지 보려고</summary>
    private Vector2 ownOffsetMin, ownOffsetMax;
    private bool ownKnown;

    // ============================================================
    // Keyboard State Machine
    // ============================================================

    /// <summary>true = 키보드가 열려있어야 하는 상태 (패널 확장 유지)</summary>
    private bool keyboardLogicallyActive;

    /// <summary>마지막으로 키보드 높이 > 0이었던 시간</summary>
    private float lastKbHeightTime;

    /// <summary>마지막으로 감지된 키보드 높이 (canvas px)</summary>
    private float lastKbHeight;

    /// <summary>키보드 높이가 0이 된 시점</summary>
    private float kbGoneStartTime;

    /// <summary>마지막으로 Unity 터치가 활성이었던 시간</summary>
    private float lastTouchActiveTime;

    /// <summary>LateUpdate 재포커스 쿨다운</summary>
    private float refocusCooldown;

    /// <summary>키보드 최초 활성화 시 한 번만 스크롤 맨 아래로</summary>
    private bool needsScrollToBottom;

    /// <summary>현재 터치가 진행 중인지 (스크롤 보호용)</summary>
    private bool isTouchActive;

    /// <summary>KeyboardPersistentInputField 캐스트 (OnDeselect 차단용)</summary>
    private KeyboardPersistentInputField persistentInput;

    // ============================================================
    // Android Keyboard Height — Baseline 방식
    // ============================================================

    /// <summary>키보드 없을 때의 visibleFrame.bottom (네비게이션바 offset 제거용)</summary>
    private int baselineVisibleBottom = -1;

    /// <summary>마지막으로 본 화면 방향 (1 = 가로) — 돌면 키보드 기준·원래 자리를 다시 잡는다</summary>
    private int orientState = -1;

    private float lastJniErrorTime;
    private int updateCallCount;

    // ============================================================
    // 이모지 창 (N-U) — 키보드 자리에 R0926EmojiPanel 이 뜬 동안
    // ============================================================

    private const float AccessoryHandoff = 0.6f;   // 이모지 창 → 키보드: 키보드가 올라올 때까지 창을 그 높이로 들고 기다리는 시간

    private bool accessoryActive;
    private float accessoryHeight;
    private float accessoryHandoffUntil;
#if UNITY_EDITOR
    private float editorAccessoryPreviewH;   // 이모지 창을 열 때 떠 있던 에디터 미리보기 키보드 — 키보드로 돌아갈 때 다시 띄운다
#endif

    // ============================================================
    // Lifecycle
    // ============================================================

    void OnEnable()
    {
#if UNITY_EDITOR
        // 에디터 프리뷰 상태 리셋 — 패널 열 때마다 깨끗한 상태로 시작
        editorPreviewActive = false;
        editorPreviewKeyboardHeight = 0;
#endif

        expandLogCount = 0;
        keyboardLogicallyActive = false;
        accessoryActive = false;
        accessoryHandoffUntil = 0f;
        driving = false;
        captured = false;
        ownKnown = false;
        kbGoneStartTime = 0;
        needsScrollToBottom = false;
        TryInitialize();
    }

    void OnDisable()
    {
        if (!initialized || backgroundRect == null) return;

        // 즉시 원상 복구
        if (persistentInput != null) persistentInput.lockFocus = false;
        keyboardLogicallyActive = false;
        accessoryActive = false;
        accessoryHandoffUntil = 0f;
        kbGoneStartTime = 0;
        needsScrollToBottom = false;

        // 키보드 때문에 움직인 적이 있을 때만 원래 자리로 (아니면 다른 애니메이션의 자리를 건드리지 않는다)
        if (captured) RestoreOrig();
        RestoreParentClip();
        driving = false;
        captured = false;
        ownKnown = false;
    }

    /// <summary>키보드 때문에 움직인 것을 원래 자리로 바로 (애니메이션 없이)</summary>
    private void RestoreOrig()
    {
        SetCollapsedTargets();
        backgroundRect.anchorMin = origBgAnchorMin;
        backgroundRect.anchorMax = origBgAnchorMax;
        backgroundRect.offsetMin = origBgOffsetMin;
        backgroundRect.offsetMax = origBgOffsetMax;
        ownKnown = false;

        if (viewportRect != null)
        {
            viewportRect.offsetMin = origViewportOffsetMin;
            viewportRect.offsetMax = origViewportOffsetMax;
        }

        if (inputAreaRect != null)
        {
            // X만 복원 — Y는 AutoExpandInputField가 제어
            inputAreaRect.offsetMin = new Vector2(origInputAreaOffsetMin.x, inputAreaRect.offsetMin.y);
            inputAreaRect.offsetMax = new Vector2(origInputAreaOffsetMax.x, inputAreaRect.offsetMax.y);
        }
        RestoreParentClip();
    }

    private void CheckRotation()
    {
        int land = Screen.width > Screen.height ? 1 : 0;
        if (land == orientState) return;
        bool first = orientState < 0;
        orientState = land;
        if (!first) OnRotated();
    }

    /// <summary>
    /// 화면이 돌았다 (2026-10-18 대표님: 가로에서 대화창이 안 뜨거나 위아래로 들썩임).
    /// - 안드로이드 키보드 기준(키보드 없을 때의 화면 아래 끝)을 새로 잡는다 — 세로에서 잡은 기준이 가로에서도 남아,
    ///   키보드가 없어도 화면보다 큰 키보드가 떠 있는 줄 알고 창을 화면 위로 밀어 올렸다.
    /// - 키보드 때문에 움직여 둔 창은 옛 방향 자리로 되돌린 뒤 새 방향 배치(R0926Orientation)를 얹고 그 자리를 원래 자리로 다시 잡는다
    ///   — 아니면 키보드가 내려갈 때 옛 방향 자리로 돌아가 가로 배치를 덮었다.
    /// </summary>
    private void OnRotated()
    {
        baselineVisibleBottom = -1;
        if (!captured) return;
        RestoreOrig();
        R0926Orientation.ReapplyNow();
        CaptureOrig();
        if (keyboardLogicallyActive) SetExpandedTargets(lastKbHeight);
        else if (accessoryActive) SetExpandedTargets(accessoryHeight);
        else SetCollapsedTargets();
    }

    /// <summary>지금 자리를 '원래 자리'로 기억한다 — 키보드가 처음 올라오는 순간(창이 다 열린 뒤)</summary>
    private void CaptureOrig()
    {
        origBgAnchorMin = backgroundRect.anchorMin;
        origBgAnchorMax = backgroundRect.anchorMax;
        origBgOffsetMin = backgroundRect.offsetMin;
        origBgOffsetMax = backgroundRect.offsetMax;
        if (viewportRect != null)
        {
            origViewportOffsetMin = viewportRect.offsetMin;
            origViewportOffsetMax = viewportRect.offsetMax;
        }
        if (inputAreaRect != null)
        {
            origInputAreaOffsetMin = inputAreaRect.offsetMin;
            origInputAreaOffsetMax = inputAreaRect.offsetMax;
        }
        captured = true;
        ownKnown = false;

        // 부모가 잘림 틀이면 키보드가 떠 있는 동안 끈다 (넓어진 창이 틀 밖으로 나가도 보이게)
        parentClip = backgroundRect.parent != null ? backgroundRect.parent.GetComponent<RectMask2D>() : null;
        parentClipWasOn = parentClip != null && parentClip.enabled;
        if (parentClipWasOn) parentClip.enabled = false;
    }

    private void RestoreParentClip()
    {
        if (parentClip != null && parentClipWasOn) parentClip.enabled = true;
        parentClip = null;
        parentClipWasOn = false;
    }

    /// <summary>캔버스 아래에서 잰 높이(캔버스 단위) → 패널 부모 기준 앵커 값</summary>
    private float ParentAnchorY(float canvasY)
    {
        float canvasHeight = canvasRect != null ? canvasRect.rect.height : Screen.height;
        var parent = backgroundRect.parent as RectTransform;
        if (parent == null || canvasRect == null) return canvasY / Mathf.Max(1f, canvasHeight);
        parent.GetWorldCorners(corners4);
        float bottom = canvasRect.InverseTransformPoint(corners4[0]).y - canvasRect.rect.yMin;
        float top = canvasRect.InverseTransformPoint(corners4[1]).y - canvasRect.rect.yMin;
        return (canvasY - bottom) / Mathf.Max(1f, top - bottom);
    }

    // ============================================================
    // Deferred Initialization
    // ============================================================

    private void TryInitialize()
    {
        if (initialized) return;
        if (backgroundRect == null) return;

        origBgAnchorMin = backgroundRect.anchorMin;
        origBgAnchorMax = backgroundRect.anchorMax;
        origBgOffsetMin = backgroundRect.offsetMin;
        origBgOffsetMax = backgroundRect.offsetMax;

        targetAnchorMin = origBgAnchorMin;
        targetAnchorMax = origBgAnchorMax;
        targetOffsetMin = origBgOffsetMin;
        targetOffsetMax = origBgOffsetMax;

        parentCanvas = backgroundRect.GetComponentInParent<Canvas>();
        if (parentCanvas != null)
            canvasRect = parentCanvas.GetComponent<RectTransform>();

        if (viewportRect != null)
        {
            origViewportOffsetMin = viewportRect.offsetMin;
            origViewportOffsetMax = viewportRect.offsetMax;
            targetViewportOffsetMin = origViewportOffsetMin;
            targetViewportOffsetMax = origViewportOffsetMax;
        }

        if (inputAreaRect != null)
        {
            origInputAreaOffsetMin = inputAreaRect.offsetMin;
            origInputAreaOffsetMax = inputAreaRect.offsetMax;
            targetInputAreaOffsetMin = origInputAreaOffsetMin;
            targetInputAreaOffsetMax = origInputAreaOffsetMax;
        }

        // ScrollRect 자동 탐색
        if (chatScrollRect == null)
        {
            chatScrollRect = GetComponentInChildren<ScrollRect>(true);
            if (chatScrollRect != null)
            {
                scrollViewRect = chatScrollRect.GetComponent<RectTransform>();
                if (viewportRect == null && chatScrollRect.viewport != null)
                    viewportRect = chatScrollRect.viewport;
            }
        }

        // KeyboardPersistentInputField 감지 (OnDeselect 차단 가능 여부)
        persistentInput = targetInputField as KeyboardPersistentInputField;

        initialized = true;
    }

    // ============================================================
    // Update Loop
    // ============================================================

    void Update()
    {
        if (!initialized) { TryInitialize(); if (!initialized) return; }
        if (backgroundRect == null) return;

        try
        {
            CheckRotation();
            TrackTouches();
            HandleKeyboardStateMachine();
            AnimatePanel();
        }
        catch (System.Exception e)
        {
            // [MKH] 태그로 출력 → 사용자 logcat 필터에서 보임
            if (updateCallCount <= 5)
                Debug.LogWarning($"[MKH] Update 오류: {e.GetType().Name}: {e.Message}");
        }

        if (refocusCooldown > 0)
            refocusCooldown -= Time.deltaTime;
    }

    /// <summary>
    /// LateUpdate — EventSystem이 InputField를 deselect한 후 강제 재선택.
    /// 이것이 핵심: EventSystem.Update() 이후에 실행되므로 deselect를 즉시 되돌림.
    ///
    /// ⚠️ 핵심: 포커스 손실 시 즉시 재포커스 (터치 중에도!)
    ///   → ScrollRect 드래그는 pointer 이벤트로 동작하므로 selection 변경에 영향 없음
    ///   → 즉시 재포커스해야 네이티브 키보드가 닫히지 않음
    /// </summary>
    void LateUpdate()
    {
        if (!keyboardLogicallyActive) return;
        if (targetInputField == null) return;
        if (refocusCooldown > 0) return;
        if (OtherInputSelected()) return;   // 다른 입력칸으로 옮겨 갔다 — 다음 Update 에서 놓는다

        // 포커스 손실 시 즉시 재포커스 — 키보드 깜빡임 방지
        if (!targetInputField.isFocused)
        {
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(targetInputField.gameObject);
            targetInputField.ActivateInputField();
            refocusCooldown = 0.15f;

        }
    }

    // ============================================================
    // Touch Tracking
    // ============================================================

    private void TrackTouches()
    {
        bool touching = IsScreenBeingTouched();

        if (touching)
        {
            lastTouchActiveTime = Time.time;
            isTouchActive = true;
        }
        else
        {
            isTouchActive = false;
        }
    }

    /// <summary>
    /// 화면 터치 여부 감지 (New Input System + Legacy 호환)
    /// </summary>
    private bool IsScreenBeingTouched()
    {
#if ENABLE_INPUT_SYSTEM
        try
        {
            if (Touchscreen.current != null)
            {
                foreach (var touch in Touchscreen.current.touches)
                {
                    if (touch.press.isPressed)
                        return true;
                }
            }
            if (Mouse.current != null && Mouse.current.leftButton.isPressed)
                return true;
        }
        catch (System.Exception) { }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        try
        {
            if (Input.GetMouseButton(0) || Input.touchCount > 0)
                return true;
        }
        catch (System.Exception) { }
#endif

        return false;
    }

    // ============================================================
    // Keyboard State Machine — 핵심 로직
    //
    // keyboardLogicallyActive 가 true인 동안:
    //   - 패널은 확장 상태 유지 (절대 축소 안됨)
    //   - LateUpdate에서 포커스 손실 시 자동 재포커스
    //   - kbH가 0이 되어도 grace period 동안 대기
    //
    // keyboardLogicallyActive 가 false가 되는 조건:
    //   1. OnDisable (패널 닫힘)
    //   2. native dismiss (kbH=0 + 최근 Unity 터치 없음)
    //   3. timeout (maxReactivateTime 초과)
    //   4. 입력줄을 아래로 쓸어내림 (DismissBySwipe)
    // ============================================================

    private void HandleKeyboardStateMachine()
    {
        float kbH = GetKeyboardHeightInCanvasPixels();
        bool inputFocused = targetInputField != null && targetInputField.isFocused;

        // 다른 입력칸이 키보드를 쓰는 중 (보물찾기·장소 추가 입력줄 등) — 내 칸은 놓는다.
        // 예전엔 어느 칸의 키보드든 올라오면 내 것으로 알고 0.15초마다 이 칸을 다시 잡아,
        // 뒤에 열려 있던 대화창이 보물찾기 제목·힌트에 친 글을 가로챘다 (2026-10-14 안드로이드)
        if (OtherInputSelected())
        {
            if (keyboardLogicallyActive || accessoryActive || accessoryHandoffUntil > 0f) ReleaseToOtherInput();
            return;
        }

        // 이모지 창이 떠 있는 동안·키보드로 넘기는 동안 — 창은 이모지 창 위에 그대로 (N-U)
        bool fromAccessory = false;
        if (accessoryActive || accessoryHandoffUntil > 0f)
        {
            if (kbH > 0 && inputFocused)
            {
                accessoryActive = false;   // 키보드가 이어받았다 (칸을 눌렀거나 이모지 창의 키보드 단추)
                accessoryHandoffUntil = 0f;
                fromAccessory = true;
            }
            else if (accessoryActive || Time.time < accessoryHandoffUntil)
            {
                SetExpandedTargets(accessoryHeight);
                return;
            }
            else
            {
                accessoryHandoffUntil = 0f;   // 키보드가 오지 않았다 (외장 키보드 · 에디터)
                SetCollapsedTargets();
                return;
            }
        }

        // ── 키보드 높이 > 0 감지됨 ──
        if (kbH > 0)
        {
#if UNITY_EDITOR
            if (!keyboardLogicallyActive && !inputFocused && !editorPreviewActive) return;   // 내 칸이 연 키보드가 아니다
#else
            if (!keyboardLogicallyActive && !inputFocused) return;   // 내 칸이 연 키보드가 아니다
#endif
            lastKbHeight = kbH;
            lastKbHeightTime = Time.time;
            kbGoneStartTime = 0;

            if (!keyboardLogicallyActive)
            {
                if (!captured) CaptureOrig();
                keyboardLogicallyActive = true;
                needsScrollToBottom = !fromAccessory;   // 이모지 창에서 넘어오면 보던 자리 그대로
                if (persistentInput != null) persistentInput.lockFocus = true;
            }
            driving = true;

            SetExpandedTargets(kbH);
            return;
        }

        // ── 키보드 높이 == 0 ──

        if (!keyboardLogicallyActive)
            return;

        // kbH가 처음 0이 된 시점 기록
        if (kbGoneStartTime <= 0)
            kbGoneStartTime = Time.time;

        float timeSinceGone = Time.time - kbGoneStartTime;
        float timeSinceTouch = Time.time - lastTouchActiveTime;

        // ── 터치 활성 중 → 절대 dismiss하지 않음 (스크롤 중일 수 있음) ──
        if (isTouchActive)
        {
            SetExpandedTargets(lastKbHeight);
            kbGoneStartTime = Time.time;
            return;
        }

        // ── 터치 후 grace period ──
        if (timeSinceTouch < dismissGracePeriod)
        {
            SetExpandedTargets(lastKbHeight);
            return;
        }

        // ── InputField이 focused 상태 → 키보드가 돌아올 수 있으므로 대기 ──
        if (inputFocused)
        {
            SetExpandedTargets(lastKbHeight);
            kbGoneStartTime = Time.time;
            return;
        }

        // ── 터치 안 됨 + focused 아님 + grace 만료 → native dismiss ──
        DismissKeyboardCleanly();
    }

    // ============================================================
    // Keyboard Dismiss — 깨끗한 정리
    // ============================================================

    private bool OtherInputSelected()
    {
        var es = EventSystem.current;
        var sel = es != null ? es.currentSelectedGameObject : null;
        if (sel == null || targetInputField == null || sel == targetInputField.gameObject) return false;
        return sel.GetComponent<InputField>() != null;
    }

    private void ReleaseToOtherInput()
    {
        if (persistentInput != null) persistentInput.lockFocus = false;
        keyboardLogicallyActive = false;
        accessoryActive = false;
        accessoryHandoffUntil = 0f;
        kbGoneStartTime = 0;
        needsScrollToBottom = false;
        if (targetInputField != null && targetInputField.isFocused) targetInputField.DeactivateInputField();
        SetCollapsedTargets();
    }

    private void DismissKeyboardCleanly()
    {
        if (persistentInput != null) persistentInput.lockFocus = false;
        keyboardLogicallyActive = false;
        accessoryActive = false;
        accessoryHandoffUntil = 0f;
        kbGoneStartTime = 0;
        needsScrollToBottom = false;

        if (targetInputField != null && targetInputField.isFocused)
            targetInputField.DeactivateInputField();

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == targetInputField?.gameObject)
            EventSystem.current.SetSelectedGameObject(null);

        SetCollapsedTargets();
    }

    /// <summary>키보드(또는 이모지 창)가 떠 있어 창이 그 위로 올라가 있다 (R0926KeyboardSwipe 가 입력줄을 아래로 쓸어내리는지 볼 때)</summary>
    public bool KeyboardUp => keyboardLogicallyActive || accessoryActive;

    /// <summary>이모지 창을 들고 있다 — 떠 있거나 키보드로 넘기는 중. 아니면 이모지 창(R0926EmojiPanel)은 스스로 내려간다</summary>
    public bool AccessoryHolding => accessoryActive || (accessoryHandoffUntil > 0f && Time.time < accessoryHandoffUntil);

    /// <summary>마지막으로 본 키보드 높이 (캔버스 단위) — 이모지 창을 키보드와 같은 높이로</summary>
    public float LastKeyboardHeight => lastKbHeight;

    /// <summary>
    /// 키보드 자리에 이모지 창을 띄운다 (N-U · 10-26 대표님 「이모지버튼을 누르면 키패드가 사라지고 … 키패드 전체를 채우는 식으로」).
    /// 키보드는 내리고 창은 이모지 창(높이 h, 캔버스 단위) 위에 그대로 둔다 — 키보드가 없을 때 누르면 그 높이로 올린다.
    /// </summary>
    public void ShowAccessory(float h)
    {
        TryInitialize();
        if (!initialized || backgroundRect == null) return;
        if (!captured) CaptureOrig();
        if (persistentInput != null) persistentInput.lockFocus = false;
        needsScrollToBottom = !driving;   // 키보드 없이 바로 열었을 때만 맨 아래로 (키보드에서 넘어오면 보던 자리 그대로)
        keyboardLogicallyActive = false;
        kbGoneStartTime = 0;
        accessoryActive = true;
        accessoryHeight = h;
        accessoryHandoffUntil = 0f;
        if (targetInputField != null && targetInputField.isFocused) targetInputField.DeactivateInputField();
        var es = EventSystem.current;
        if (es != null && targetInputField != null && es.currentSelectedGameObject == targetInputField.gameObject) es.SetSelectedGameObject(null);
#if UNITY_EDITOR
        editorAccessoryPreviewH = editorPreviewActive ? editorPreviewKeyboardHeight : 0f;
        if (editorPreviewActive) EditorResetPreview();
#endif
        driving = true;
        SetExpandedTargets(h);
    }

    /// <summary>이모지 창 높이가 바뀌었다 (끌어내리는 중 · 화면이 돌았다) — snap 이면 창을 바로 그 자리에 (손가락을 따라가게)</summary>
    public void SetAccessoryHeight(float h, bool snap = false)
    {
        if (!accessoryActive) return;
        accessoryHeight = h;
        SetExpandedTargets(h);
        if (snap) SnapToTargets();
    }

    /// <summary>이모지 창을 내린다 — toKeyboard 면 키보드를 다시 올린다(올라올 때까지 창은 그 높이 그대로), 아니면 창도 제자리로</summary>
    public void HideAccessory(bool toKeyboard)
    {
        if (!accessoryActive) return;
        accessoryActive = false;
        if (toKeyboard && targetInputField != null && targetInputField.isActiveAndEnabled)
        {
            accessoryHandoffUntil = Time.time + AccessoryHandoff;
            var es = EventSystem.current;
            if (es != null) es.SetSelectedGameObject(targetInputField.gameObject);
            targetInputField.ActivateInputField();
#if UNITY_EDITOR
            if (editorAccessoryPreviewH > 0f) EditorPreviewKeyboard(editorAccessoryPreviewH);
#endif
        }
        else
        {
            accessoryHandoffUntil = 0f;
            SetCollapsedTargets();
        }
    }

    /// <summary>
    /// 이 처리기가 지난번에 쓴 뒤 다른 스크립트가 창을 옆으로만 옮긴 만큼 (양쪽 끝이 같은 만큼 움직였을 때만 · 아니면 0).
    /// 키패드가 뜬 채 ‹ 를 누르면 대화방이 오른쪽으로 빠지는데(R0926ChatNav) 이 처리기가 매 프레임 가로 자리를 제 자리로 당겨,
    /// 빠지다가 왼쪽으로 살짝 되돌아오는 듯 보였다 (11-30 대표님 「우측으로 갔다가 다시 살짝 왼쪽으로 이동하는 느낌이 있다가 사라지거든?」)
    /// — 그 몫은 그대로 두고 키보드 몫(높이 · 양옆 넓힘)만 맞춘다.
    /// </summary>
    private float OuterShiftX()
    {
        if (!ownKnown) return 0f;
        float a = backgroundRect.offsetMin.x - ownOffsetMin.x, b = backgroundRect.offsetMax.x - ownOffsetMax.x;
        float s = (a + b) * 0.5f;
        return Mathf.Abs(a - b) < 0.5f && Mathf.Abs(s) > 0.01f ? s : 0f;
    }

    /// <summary>창 자리를 쓴다 — 옆으로 옮겨진 몫(shiftX)은 얹어 두고, 내 몫은 기억한다</summary>
    private void WriteOffsets(Vector2 min, Vector2 max, float shiftX)
    {
        var s = new Vector2(shiftX, 0f);
        backgroundRect.offsetMin = min + s;
        backgroundRect.offsetMax = max + s;
        ownOffsetMin = min;
        ownOffsetMax = max;
        ownKnown = true;
    }

    private void SnapToTargets()
    {
        backgroundRect.anchorMin = targetAnchorMin;
        backgroundRect.anchorMax = targetAnchorMax;
        WriteOffsets(targetOffsetMin, targetOffsetMax, OuterShiftX());
        if (viewportRect != null)
        {
            viewportRect.offsetMin = targetViewportOffsetMin;
            viewportRect.offsetMax = targetViewportOffsetMax;
        }
        if (inputAreaRect != null)
        {
            inputAreaRect.offsetMin = new Vector2(targetInputAreaOffsetMin.x, inputAreaRect.offsetMin.y);
            inputAreaRect.offsetMax = new Vector2(targetInputAreaOffsetMax.x, inputAreaRect.offsetMax.y);
        }
    }

    /// <summary>입력줄을 아래로 쓸어내렸다 (R0926KeyboardSwipe) · 키패드가 뜬 채 대화방에서 뒤로 (R0926ChatNav) — 기기 키보드를 내린 것과 같게 키보드를 내리고 창은 제자리로</summary>
    public void DismissBySwipe()
    {
#if UNITY_EDITOR
        if (editorPreviewActive) EditorResetPreview();
#endif
        DismissKeyboardCleanly();
    }

    /// <summary>
    /// 키보드만 dismiss (패널은 유지) — 댓글 전송 후 호출용.
    /// 키보드 레이아웃만 collapsed로 되돌리되 패널 자체는 열린 상태 유지.
    /// </summary>
    /// <summary>
    /// 키보드만 닫고 패널 확장 상태는 유지.
    /// keepExpanded=true 이면 SetCollapsedTargets를 호출하지 않음.
    /// </summary>
    public void DismissKeyboardOnly(bool keepExpanded = false)
    {
        if (persistentInput != null) persistentInput.lockFocus = false;
        keyboardLogicallyActive = false;
        accessoryActive = false;
        accessoryHandoffUntil = 0f;
        kbGoneStartTime = 0;
        needsScrollToBottom = false;

#if UNITY_EDITOR
        editorPreviewActive = false;
        editorPreviewKeyboardHeight = 0;
#endif

        if (!keepExpanded)
        {
            SetCollapsedTargets();
        }
        else
        {
            // 패널은 확장 유지하되, 키보드 영역만 제거 — bottom anchor를 0으로
            if (expandPanelOnKeyboard && backgroundRect != null)
            {
                if (!captured) CaptureOrig();
                float canvasHeight = canvasRect != null ? canvasRect.rect.height : Screen.height;
                targetAnchorMin = new Vector2(0, 0);
                targetAnchorMax = new Vector2(1, ParentAnchorY(expandedTopAnchorY * canvasHeight));
                targetOffsetMin = new Vector2(expandedSideOffset, 0);
                targetOffsetMax = new Vector2(-expandedSideOffset, expandedTopOffset);
                driving = true;
            }
        }
    }

    // ============================================================
    // Expansion Targets
    // ============================================================

    private int expandLogCount; // 디버깅용

    private void SetExpandedTargets(float kbH)
    {
        if (!expandPanelOnKeyboard) return;

        float canvasHeight = canvasRect != null ? canvasRect.rect.height : Screen.height;
        float bottomAnchor = ParentAnchorY(kbH + keyboardTopPadding + UploadInputMirror.KeyboardLift);   // 키보드 위로 2pt 더 (11-14)
        // 가로에서 왼쪽 열에 놓인 창(대화창) — 열 그대로 두고 아래 끝만 키보드 위로. 세로처럼 양옆 끝까지·위 350 으로 펴면
        // 오른쪽 도크 막대 밑까지 넓어지고 창은 280 남짓으로 납작해져 말풍선이 제목줄·입력칸을 덮었다 (화면 폭 전체인 댓글 창은 예전대로)
        bool column = Screen.width > Screen.height && origBgAnchorMax.x - origBgAnchorMin.x < 0.99f;

        if (column)
        {
            targetAnchorMin = new Vector2(origBgAnchorMin.x, bottomAnchor);
            targetAnchorMax = origBgAnchorMax;
            targetOffsetMin = new Vector2(origBgOffsetMin.x, 0);
            targetOffsetMax = origBgOffsetMax;
        }
        else
        {
            float topAnchor = ParentAnchorY(expandedTopAnchorY * canvasHeight);
            targetAnchorMin = new Vector2(0, bottomAnchor);
            targetAnchorMax = new Vector2(1, topAnchor);
            targetOffsetMin = new Vector2(expandedSideOffset, 0);
            targetOffsetMax = new Vector2(-expandedSideOffset, expandedTopOffset);
        }

        if (viewportRect != null)
        {
            targetViewportOffsetMin = new Vector2(origViewportOffsetMin.x, expandedViewportBottom);
            targetViewportOffsetMax = new Vector2(origViewportOffsetMax.x, -expandedViewportTop);
        }

        if (inputAreaRect != null)
        {
            float ex = column ? 0f : Mathf.Max(0f, inputAreaExpandX);   // 열 창은 폭 그대로
            float minX = origInputAreaOffsetMin.x - ex, maxX = origInputAreaOffsetMax.x + ex;
            if (!column)
            {
                // 창을 화면 양옆 밖까지 펴도(expandedSideOffset < 0) 입력줄은 화면 안에 — 대화창은 창이 30 · 입력줄이 15 더 나가
                // 오른쪽 보내기 · 왼쪽 + 단추가 화면 끝에 잘려 보였다 (12-05 입력줄을 키우며 고침)
                float edge = -Mathf.Min(0f, expandedSideOffset);
                minX = Mathf.Max(minX, edge);
                maxX = Mathf.Min(maxX, -edge);
            }
            targetInputAreaOffsetMin = new Vector2(minX, origInputAreaOffsetMin.y);
            targetInputAreaOffsetMax = new Vector2(maxX, origInputAreaOffsetMax.y);
        }
    }

    private void SetCollapsedTargets()
    {
        targetAnchorMin = origBgAnchorMin;
        targetAnchorMax = origBgAnchorMax;
        targetOffsetMin = origBgOffsetMin;
        targetOffsetMax = origBgOffsetMax;

        if (viewportRect != null)
        {
            targetViewportOffsetMin = origViewportOffsetMin;
            targetViewportOffsetMax = origViewportOffsetMax;
        }

        if (inputAreaRect != null)
        {
            targetInputAreaOffsetMin = origInputAreaOffsetMin;
            targetInputAreaOffsetMax = origInputAreaOffsetMax;
        }
    }

    // ============================================================
    // Panel Animation
    // ============================================================

    private void AnimatePanel()
    {
        if (backgroundRect == null || !driving) return;

        // 다른 스크립트가 옆으로 옮겨 둔 몫(대화방이 옆으로 빠지는 중)은 빼고 내 몫만 본다 (OuterShiftX · 11-30)
        float sx = OuterShiftX();
        var shift = new Vector2(sx, 0f);
        Vector2 curMin = backgroundRect.offsetMin - shift, curMax = backgroundRect.offsetMax - shift;

        // 키보드가 내려가 원래 자리에 거의 닿으면 정확히 맞추고 손을 뗀다
        if (!keyboardLogicallyActive && captured &&
            (curMin - targetOffsetMin).sqrMagnitude < 1f &&
            (curMax - targetOffsetMax).sqrMagnitude < 1f &&
            (backgroundRect.anchorMin - targetAnchorMin).sqrMagnitude < 1e-6f &&
            (backgroundRect.anchorMax - targetAnchorMax).sqrMagnitude < 1e-6f)
        {
            backgroundRect.anchorMin = targetAnchorMin;
            backgroundRect.anchorMax = targetAnchorMax;
            WriteOffsets(targetOffsetMin, targetOffsetMax, sx);
            if (targetAnchorMin == origBgAnchorMin && targetOffsetMin == origBgOffsetMin)
            {
                if (viewportRect != null)
                {
                    viewportRect.offsetMin = origViewportOffsetMin;
                    viewportRect.offsetMax = origViewportOffsetMax;
                }
                if (inputAreaRect != null)
                {
                    inputAreaRect.offsetMin = new Vector2(origInputAreaOffsetMin.x, inputAreaRect.offsetMin.y);
                    inputAreaRect.offsetMax = new Vector2(origInputAreaOffsetMax.x, inputAreaRect.offsetMax.y);
                }
                driving = false;
                captured = false;   // 다음 키보드 때 그때 자리로 다시 잡는다
                ownKnown = false;
                RestoreParentClip();
            }
            return;
        }

        float dt = Time.deltaTime * lerpSpeed;

        backgroundRect.anchorMin = Vector2.Lerp(backgroundRect.anchorMin, targetAnchorMin, dt);
        backgroundRect.anchorMax = Vector2.Lerp(backgroundRect.anchorMax, targetAnchorMax, dt);
        WriteOffsets(Vector2.Lerp(curMin, targetOffsetMin, dt), Vector2.Lerp(curMax, targetOffsetMax, dt), sx);

        if (viewportRect != null)
        {
            viewportRect.offsetMin = Vector2.Lerp(viewportRect.offsetMin, targetViewportOffsetMin, dt);
            viewportRect.offsetMax = Vector2.Lerp(viewportRect.offsetMax, targetViewportOffsetMax, dt);
        }

        if (inputAreaRect != null)
        {
            // X만 lerp (inputAreaExpandX 확장/축소용)
            // Y는 AutoExpandInputField가 제어하므로 건드리지 않음
            float newMinX = Mathf.Lerp(inputAreaRect.offsetMin.x, targetInputAreaOffsetMin.x, dt);
            float newMaxX = Mathf.Lerp(inputAreaRect.offsetMax.x, targetInputAreaOffsetMax.x, dt);
            inputAreaRect.offsetMin = new Vector2(newMinX, inputAreaRect.offsetMin.y);
            inputAreaRect.offsetMax = new Vector2(newMaxX, inputAreaRect.offsetMax.y);
        }

        // 키보드 최초 활성화 시 한 번만 스크롤을 맨 아래로 이동
        // ⚠️ 매 프레임 강제하면 사용자가 스크롤할 수 없음!
        if (needsScrollToBottom && chatScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            chatScrollRect.normalizedPosition = Vector2.zero;
            needsScrollToBottom = false;
        }
    }

    // ============================================================
    // Keyboard Height Calculation
    // ============================================================

    private float GetKeyboardHeightInCanvasPixels()
    {
#if UNITY_EDITOR
        // 에디터 프리뷰: 이미 캔버스 픽셀 단위이므로 변환 불필요
        if (editorPreviewActive && editorPreviewKeyboardHeight > 0)
            return editorPreviewKeyboardHeight;
#endif

        float screenHeight = Screen.height;
        if (screenHeight <= 0) return 0;

        float keyboardScreenHeight = GetNativeKeyboardHeight();
        if (keyboardScreenHeight <= 0) return 0;

        if (canvasRect != null)
        {
            float canvasHeight = canvasRect.rect.height;
            float scaleFactor = canvasHeight / screenHeight;
            return keyboardScreenHeight * scaleFactor;
        }

        return keyboardScreenHeight;
    }

    private float GetNativeKeyboardHeight()
    {
#if UNITY_EDITOR
        // 에디터 프리뷰 활성 시 프리뷰 키보드 높이 반환
        // → HandleKeyboardStateMachine이 expanded targets를 설정하여
        //   AnimatePanel과 정상적으로 연동됨
        if (editorPreviewActive && editorPreviewKeyboardHeight > 0)
            return editorPreviewKeyboardHeight;
#endif
#if UNITY_IOS
        return GetKeyboardHeightIOS();
#elif UNITY_ANDROID
        return GetKeyboardHeightAndroid();
#else
        return 0;
#endif
    }

    // ============================================================
    // Editor Preview
    // ============================================================

#if UNITY_EDITOR
    // ★ NonSerialized: 씬 저장 시 true 상태로 남아 다른 패널에서 오동작 방지
    [System.NonSerialized] public bool editorPreviewActive;
    [System.NonSerialized] public float editorPreviewKeyboardHeight;
    [System.NonSerialized] public GameObject editorKeyboardPreviewObj;

    public void EditorPreviewKeyboard(float canvasKeyboardHeight)
    {
        if (backgroundRect == null) return;

        if (!initialized)
        {
            TryInitialize();
            if (!initialized) return;
        }

        editorPreviewActive = true;
        editorPreviewKeyboardHeight = canvasKeyboardHeight;

        // 상태 머신이 expanded targets를 설정하도록 유도
        // → AnimatePanel이 자연스럽게 lerp하여 확장
        // GetNativeKeyboardHeight()가 editorPreviewKeyboardHeight를 반환하므로
        // HandleKeyboardStateMachine → SetExpandedTargets 경로로 동작

        float canvasHeight = canvasRect != null ? canvasRect.rect.height : Screen.height;
        CreateEditorKeyboardPreview(canvasKeyboardHeight, canvasHeight);

        needsScrollToBottom = true;
    }

    public void EditorResetPreview()
    {
        editorPreviewActive = false;
        editorPreviewKeyboardHeight = 0;

        // GetNativeKeyboardHeight()가 0을 반환하게 되므로
        // HandleKeyboardStateMachine → DismissKeyboardCleanly → SetCollapsedTargets
        // → AnimatePanel이 자연스럽게 lerp하여 축소

        DestroyEditorKeyboardPreview();
    }

    private void CreateEditorKeyboardPreview(float keyboardHeight, float canvasHeight)
    {
        DestroyEditorKeyboardPreview();
        if (canvasRect == null) return;

        editorKeyboardPreviewObj = new GameObject("_EditorKeyboardPreview");
        editorKeyboardPreviewObj.transform.SetParent(canvasRect.transform, false);
        editorKeyboardPreviewObj.hideFlags = HideFlags.DontSave;

        RectTransform rect = editorKeyboardPreviewObj.AddComponent<RectTransform>();
        float anchorHeight = keyboardHeight / canvasHeight;
        rect.anchorMin = new Vector2(0, 0);
        rect.anchorMax = new Vector2(1, anchorHeight);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image bg = editorKeyboardPreviewObj.AddComponent<Image>();
        bg.color = new Color(0.15f, 0.15f, 0.18f, 0.95f);
        bg.raycastTarget = false;

        GameObject textObj = new GameObject("Label");
        textObj.transform.SetParent(editorKeyboardPreviewObj.transform, false);
        textObj.hideFlags = HideFlags.DontSave;
        RectTransform textRect = textObj.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;
        Text label = textObj.AddComponent<Text>();
        label.text = "Virtual Keyboard Preview";
        label.alignment = TextAnchor.MiddleCenter;
        label.fontSize = 36;
        label.color = new Color(1f, 1f, 1f, 0.4f);
        label.raycastTarget = false;

        Font font = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
        if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 36);
        label.font = font;

        rect.SetAsLastSibling();
    }

    private void DestroyEditorKeyboardPreview()
    {
        if (editorKeyboardPreviewObj != null)
        {
            DestroyImmediate(editorKeyboardPreviewObj);
            editorKeyboardPreviewObj = null;
        }
    }
#endif

    // ============================================================
    // Platform-Specific Keyboard Height
    // ============================================================

#if UNITY_IOS
    private float GetKeyboardHeightIOS()
    {
        Rect keyboardArea = TouchScreenKeyboard.area;
        if (keyboardArea.height > 0)
            return keyboardArea.height;

        if (targetInputField != null && targetInputField.touchScreenKeyboard != null)
        {
            Rect area = TouchScreenKeyboard.area;
            if (area.height > 0)
                return area.height;
        }

        return 0;
    }
#endif

#if UNITY_ANDROID
    /// <summary>
    /// Android 키보드 높이를 Baseline 방식으로 측정.
    /// getRealSize 대신 visibleFrame.bottom의 변화량을 사용하여
    /// 네비게이션 바 높이가 포함되지 않도록 함.
    /// → 입력필드가 키보드 바로 위에 딱 붙게 됨.
    /// </summary>
    private float GetKeyboardHeightAndroid()
    {
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                if (activity == null) return 0;

                using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                {
                    if (window == null) return 0;

                    using (var decorView = window.Call<AndroidJavaObject>("getDecorView"))
                    {
                        if (decorView == null) return 0;

                        using (var rect = new AndroidJavaObject("android.graphics.Rect"))
                        {
                            decorView.Call("getWindowVisibleDisplayFrame", rect);
                            int visibleBottom = rect.Get<int>("bottom");

                            if (baselineVisibleBottom < 0)
                                baselineVisibleBottom = visibleBottom;

                            int keyboardHeight = baselineVisibleBottom - visibleBottom;

                            if (keyboardHeight > baselineVisibleBottom * 0.15f)
                                return keyboardHeight;

                            if (keyboardHeight <= 0)
                                baselineVisibleBottom = visibleBottom;
                        }
                    }
                }
            }
        }
        catch (System.Exception e)
        {
            if (Time.time - lastJniErrorTime > 5f)
            {
                Debug.LogWarning($"[MKH] JNI 오류: {e.GetType().Name}: {e.Message}");
                lastJniErrorTime = Time.time;
            }
        }
        return 0;
    }
#endif
}
