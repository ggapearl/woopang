using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

/// <summary>
/// 추가 창 카드 넘기기 (장소 · 3D모델 · 보물찾기).
/// 3D모델 ↔ 보물찾기는 손가락을 따라 이어서 넘어간다 — 11-30 대표님 「'3D모델 추가' 창에서 우측으로 스와이프하면 '보물찾기' 탭으로 이동하도록」 (도크 칸으로 바꿀 때는 예전처럼 제자리 디졸브).
/// 장소(첫 장)에서 오른쪽 · 보물찾기에서 왼쪽으로 미는 손가락은 이웃 탭 넘기기(R0926TabPager)가 가져간다.
/// </summary>
public class SwipePanelController : MonoBehaviour
{
    public RectTransform panel1;
    public RectTransform panel2;
    [Tooltip("세 번째 카드(보물찾기) — 비어 있으면 두 장")]
    public RectTransform panel3;

    private int PanelCount => panel3 != null ? 3 : 2;

    [Tooltip("세 번째 카드는 따로 — 도크 '보물찾기' 칸이 이 카드 한 장으로 연다. 추가 창은 두 장만 넘긴다 (2026-11-09)")]
    public bool panel3Alone;

    /// <summary>세 번째 카드 한 장으로 열려 있다 (도크 '보물찾기')</summary>
    public bool AloneShowing => panel3Alone && panel3 != null && currentPanel == 2;

    /// <summary>3D모델 ↔ 보물찾기로 넘어가는 중 (손가락 · 자리 잡기) — 이웃 탭 넘기기(R0926TabPager)는 이때 시작하지 않는다</summary>
    public bool EdgeMoving => edgeT >= 0f;

    /// <summary>창이 켜질 때 돌아갈 카드 — 보물찾기 칸으로 열면 2. 창이 닫히면 0 으로 (R0926HuntDock — 이 컴포넌트는 늘 켜진 SwipePanel 에 있다)</summary>
    [System.NonSerialized] public int HomePanel;

    private int LastSwipePanel => panel3Alone ? 1 : PanelCount - 1;
    private const float Away = 100000f;   // 따로 쓰는 카드를 치워 두는 자리 (화면 밖 · 틀이 잘라 낸다)

    // 추가 두 장 ↔ 보물찾기 한 장 — 옆으로 밀지 않고 제자리 디졸브 (11-18 대표님 H2 「페이드인아웃(디졸브) 로 … 슬라이드 없이」).
    // 사라지는 쪽은 있던 자리에서 옅어지고 나타나는 쪽은 제 자리에서 진해진다 (곡선은 R0926Closer — 위에 그려지는 카드만 내내)
    private float jumpAt = -1f;   // 시작한 때 (-1 = 아님)
    private float jumpFromX;      // 사라지는 쪽 카드들이 있던 자리
    private CanvasGroup[] jumpGroups;
    private bool[] jumpBlocks;

    private Vector2 startPos;
    private float dragStartPosX;
    private bool isDragging = false;
    private float swipeThreshold = 50f;
    private float moveSpeed = 15f;

    private int currentPanel = 0;
    private bool dirDecided, horizontal;
    private float panelWidth;

    /// <summary>키보드 위 입력줄이 떠 있는 동안 밀기만 막는다 (컴포넌트를 끄고 켜면 OnEnable 이 첫 카드로 되돌려
    /// 3D모델에 이름을 쓰고 나면 '장소' 탭으로 넘어갔다)</summary>
    [System.NonSerialized] public bool locked;
    private float panelDistance;
    private float currentAnchoredX;

    // 3D모델 ↔ 보물찾기 이어 넘기기 — 보물찾기 카드가 두 번째 카드 오른쪽에 화면 폭만큼 떨어져 붙어 따라온다
    private const float EdgeGap = 40f, EdgeCommit = 0.18f, EdgeFlick = 1400f;
    private bool edgeDrag, edgeFromHunt;
    private float edgeT = -1f;          // 0 = 3D모델 · 1 = 보물찾기 (-1 = 아님)
    private float edgeTarget, edgeVel, edgeLastX, edgeLastTime;
    private Canvas rootCanvas;
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    private float Scale => rootCanvas != null ? rootCanvas.scaleFactor : 1f;
    private float EdgeStep => edgeWidth + EdgeGap;
    private float edgeWidth;   // 이어 넘길 때 보물찾기 카드가 떨어져 붙는 폭 (세로 = 시트 폭 · 가로 = 화면 폭)

    [Header("Settings")]
    [Tooltip("다음 패널 미리보기 간격 (픽셀 단위).")]
    public float panelPreviewAmount = 80f;

    [Tooltip("두 카드를 함께 옆으로 미는 기본 위치 — 첫 카드를 왼쪽에 붙이고 오른쪽 끝에 다음 카드를 살짝 보이게 할 때")]
    public float baseOffsetX = 0f;

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();
        StartCoroutine(ResetToFirstPanelDelayed());
    }

    void OnDisable()
    {
        EnhancedTouchSupport.Disable();
        EndJump();
        StopEdge();
        HomePanel = 0;
    }

    private IEnumerator ResetToFirstPanelDelayed()
    {
        currentPanel = Home;
        CalculateDimensions();
        currentAnchoredX = TargetX(currentPanel);
        UpdatePanelPositions();

        yield return null;
        ResetToFirstPanel();
    }

    private int Home => panel3Alone && panel3 != null && HomePanel == 2 ? 2 : 0;

    public void ResetToFirstPanel()
    {
        currentPanel = Home;
        CalculateDimensions();
        currentAnchoredX = TargetX(currentPanel);
        UpdatePanelPositions();
    }

    void Start()
    {
        rootCanvas = FindCanvas();
        CalculateDimensions();
        currentAnchoredX = TargetX(currentPanel);
    }

    // 첫 카드는 baseOffsetX 자리(왼쪽에 붙이고 다음 카드를 오른쪽에 살짝), 두 번째부터는 가운데 —
    // 옆 카드가 양쪽에(마지막 카드는 왼쪽에) 살짝 보인다 (2026-10-13 대표님)
    private float TargetX(int panel) => -panel * panelDistance - (panel > 0 ? OffsetX : 0f);

    private void CalculateDimensions()
    {
        if (panel1 == null) return;
        
        RectTransform parentRect = panel1.parent as RectTransform;
        if (parentRect != null)
        {
            panelWidth = parentRect.rect.width;
        }
        else
        {
            panelWidth = Screen.width;
        }

        if (panelWidth <= 0) panelWidth = Screen.width;
        panelDistance = panelWidth - panelPreviewAmount;
        edgeWidth = panelWidth;

        // 가로 화면 — 시트가 왼쪽 카드 폭으로 좁아지면 옆 카드가 화면 가운데에 통째로 보이고 도크를 가렸다.
        // 화면(캔버스)이 시트보다 넓으면 화면 폭만큼 띄워 옆 카드를 화면 밖에 둔다 (세로는 시트 = 화면 폭이라 그대로)
        if (rootCanvas == null) rootCanvas = FindCanvas();
        float screenW = rootCanvas != null ? ((RectTransform)rootCanvas.transform).rect.width : 0f;
        wide = R0926Orientation.IsLandscape && screenW > panelWidth + 1f;
        if (wide)
        {
            panelDistance = screenW;
            edgeWidth = screenW;
        }
    }

    // 가로에선 옆 카드가 보이지 않으니 첫 카드를 왼쪽으로 미는 자리도 쓰지 않는다 — 세 카드가 같은 자리
    private bool wide;
    private float OffsetX => wide ? 0f : baseOffsetX;

    // 이 컴포넌트는 장면 맨 위(캔버스 밖) 오브젝트에 붙어 있다 — 카드 쪽 캔버스를 쓴다.
    // (예전엔 못 찾아 배율이 늘 1 → 캔버스 배율이 1 이 아닌 화면 · 가로에선 카드가 손가락과 다르게 끌렸다)
    private Canvas FindCanvas()
    {
        var c = GetComponentInParent<Canvas>(true);
        if (c == null && panel1 != null) c = panel1.GetComponentInParent<Canvas>(true);
        return c != null ? c.rootCanvas : null;
    }

    void Update()
    {
        // 업로드 화면이 닫혀 있을 땐 다른 화면의 가로 끌기(지도·분류 칩 등)를 받지 않는다
        if (panel1 == null || !panel1.gameObject.activeInHierarchy || locked)
        {
            if (edgeDrag) ReleaseEdge();
            isDragging = false;
            return;
        }

        // 입력 처리는 Update에서 수행
        if (Touch.activeTouches.Count > 0)
        {
            Touch touch = Touch.activeTouches[0];
            bool alone = AloneShowing;

            if (touch.phase == UnityEngine.InputSystem.TouchPhase.Began)
            {
                if (edgeDrag) ReleaseEdge();   // 앞 손가락이 끝나는 걸 못 봤다
                startPos = touch.screenPosition;
                dragStartPosX = currentAnchoredX;
                isDragging = !R0926PhotoStrip.Covers(touch.screenPosition) && edgeT < 0f;   // 옆으로 밀리는 추가 사진 줄 위 — 그 줄 몫 · 3D모델 ↔ 보물찾기로 넘어가는 중
                dirDecided = false;
            }
            else if (touch.phase == UnityEngine.InputSystem.TouchPhase.Moved && isDragging)
            {
                Vector2 d = touch.screenPosition - startPos;
                if (!dirDecided)
                {
                    // 목록 '목록|지도|설정'(R0926SheetModes)과 같은 방향 잠금 — 14px 움직이면 정하고, 옆으로 1.3배 넘게 갈 때만 카드를 민다.
                    // 아래로 끄는 손가락은 시트 밀어 닫기(R0926SwipeDismiss) 몫 — 같은 순간 같은 기준으로 정해 둘이 함께 움직이지 않는다
                    if (d.magnitude < 14f) return;
                    dirDecided = true;
                    horizontal = Mathf.Abs(d.x) >= Mathf.Abs(d.y) * 1.3f && !R0926SwipeDismiss.AnyDragging && !R0926PhotoReorder.Holding && !R0926HuntCard.Reviewing;   // 꾹 눌러 든 사진을 옮기는 손가락 · 보물 숨기기 확인 카드
                    if (horizontal && R0926TabPager.Claims(d)) horizontal = false;   // 장소(첫 장)에서 오른쪽 · 보물찾기에서 왼쪽 → 이웃 탭 (하단 탭 넘기기)
                    if (horizontal && alone && d.x < 0f) horizontal = false;        // 보물찾기 한 장 — 오른쪽에 카드가 없다
                    if (horizontal && alone && d.x > 0f && R0926SubPages.ShowingIn(panel3)) horizontal = false;   // 보물찾기 안의 장(주최수칙 · 숨기기 · 보물 정보) 위 오른쪽 밀기 — 그 장의 '뒤로' (R0926SubPages · 12-03)
                    if (horizontal && panel3Alone && panel3 != null && (alone ? d.x > 0f : currentPanel == LastSwipePanel && d.x < 0f))
                    {
                        if (SideDragAt(startPos)) horizontal = false;   // 가로 목록 · 슬라이더 · 입력창 위 — 그쪽 끌기
                        else BeginEdge(alone, touch.screenPosition);
                    }
                    if (!horizontal) { isDragging = false; return; }
                }
                if (edgeDrag) FollowEdge(touch.screenPosition);
                else currentAnchoredX = dragStartPosX + d.x / Scale;   // 손가락과 같은 만큼 (화면 픽셀 → 캔버스 단위)
            }
            else if ((touch.phase == UnityEngine.InputSystem.TouchPhase.Ended || touch.phase == UnityEngine.InputSystem.TouchPhase.Canceled) && isDragging)
            {
                isDragging = false;
                if (!dirDecided || !horizontal) return;
                if (edgeDrag) { ReleaseEdge(); return; }
                float swipeDistance = touch.screenPosition.x - startPos.x;

                if (Mathf.Abs(swipeDistance) > swipeThreshold)
                {
                    if (swipeDistance < 0 && currentPanel < LastSwipePanel) SwitchToPanel(currentPanel + 1);
                    else if (swipeDistance > 0 && currentPanel > 0) SwitchToPanel(currentPanel - 1);
                }
            }
        }
        else if (edgeDrag)
        {
            isDragging = false;
            ReleaseEdge();   // 손가락이 끝나는 걸 못 봤다
        }
    }

    void LateUpdate()
    {
        if (panel1 == null || !panel1.gameObject.activeInHierarchy) { EndJump(); StopEdge(); return; }   // 닫혀 있는 동안은 계산하지 않는다
        StepJump();

        // 실시간 거리 갱신 (화면 회전이나 크기 변경 대응)
        CalculateDimensions();

        if (edgeT >= 0f && !edgeDrag)
        {
            edgeT = Mathf.Lerp(edgeT, edgeTarget, 1f - Mathf.Exp(-moveSpeed * Time.unscaledDeltaTime));
            if (Mathf.Abs(edgeT - edgeTarget) * EdgeStep < 1.5f) LandEdge(edgeTarget >= 0.5f);
        }

        if (!isDragging)
        {
            // 드래그 중이 아닐 때만 목표 위치로 보간
            float targetX = TargetX(currentPanel);
            currentAnchoredX = Mathf.Lerp(currentAnchoredX, targetX, Time.deltaTime * moveSpeed);

            if (Mathf.Abs(currentAnchoredX - targetX) < 0.1f)
                currentAnchoredX = targetX;
        }

        UpdatePanelPositions();
    }

    private void UpdatePanelPositions()
    {
        if (panel1 != null && edgeT >= 0f)
        {
            // 3D모델 ↔ 보물찾기 이어 넘기기 — 두 번째 카드가 가운데(0)에서 왼쪽으로 가고, 보물찾기 카드가 화면 폭 + 간격만큼 오른쪽에서 붙어 따라온다
            float s = EdgeStep, x2 = -edgeT * s;
            panel1.anchoredPosition = new Vector2(x2 - panelDistance, 0);
            if (panel2 != null) panel2.anchoredPosition = new Vector2(x2, 0);
            if (panel3 != null) panel3.anchoredPosition = new Vector2(x2 + s, 0);
            return;
        }
        if (panel1 != null)
        {
            // 세 번째 카드를 따로 쓰면 — 그 카드가 보일 땐 앞 두 장을, 앞 두 장이 보일 땐 그 카드를 화면 밖으로 (옆에 살짝 보이지 않게).
            // 바꾸는 디졸브 동안은 사라지는 쪽을 있던 자리에 둔다
            bool alone = AloneShowing;
            bool fading = jumpAt >= 0f;
            bool away12 = alone && !fading;
            bool aside = panel3Alone && !alone && !fading;
            float x12 = alone && fading ? jumpFromX : currentAnchoredX;
            float x3 = !alone && fading ? jumpFromX : currentAnchoredX;
            panel1.anchoredPosition = new Vector2(away12 ? -Away : x12 + OffsetX, 0);

            if (panel2 != null)
            {
                // panel2는 항상 panel1 기준의 상대 위치를 유지 (동기화)
                panel2.anchoredPosition = new Vector2(away12 ? -Away : x12 + OffsetX + panelDistance, 0);
            }
            if (panel3 != null) panel3.anchoredPosition = new Vector2(aside ? Away : x3 + OffsetX + panelDistance * 2f, 0);
        }
    }

    public void SwitchToPanel(int panelIndex)
    {
        int to = Mathf.Clamp(panelIndex, 0, PanelCount - 1);
        bool jump = panel3Alone && panel3 != null && (to == 2) != (currentPanel == 2);
        currentPanel = to;
        if (panel3Alone) HomePanel = to == 2 ? 2 : 0;   // 열린 동안 첫 장으로 되돌리는 곳이 있어도 지금 쓰는 쪽(추가 / 보물찾기)에 머문다
        if (!jump) return;
        // 추가 두 장 ↔ 보물찾기 한 장은 옆으로 밀지 않고 제자리에서 디졸브
        EndJump();
        float fromX = currentAnchoredX;
        isDragging = false;
        CalculateDimensions();
        currentAnchoredX = TargetX(currentPanel);
        if (panel1 != null && panel1.gameObject.activeInHierarchy) BeginJump(fromX);
        UpdatePanelPositions();
    }

    private void BeginJump(float fromX)
    {
        var cards = new[] { panel1, panel2, panel3 };
        if (jumpGroups == null) { jumpGroups = new CanvasGroup[3]; jumpBlocks = new bool[3]; }
        for (int i = 0; i < 3; i++)
        {
            if (cards[i] == null) { jumpGroups[i] = null; continue; }
            var g = cards[i].GetComponent<CanvasGroup>();
            if (g == null) g = cards[i].gameObject.AddComponent<CanvasGroup>();
            jumpGroups[i] = g;
            jumpBlocks[i] = g.blocksRaycasts;
        }
        jumpFromX = fromX;
        jumpAt = Time.unscaledTime;
        StepJump();
    }

    private void StepJump()
    {
        if (jumpAt < 0f || jumpGroups == null) return;
        float p = Mathf.Clamp01((Time.unscaledTime - jumpAt) / R0926Closer.DissolveTime);
        bool alone = AloneShowing;
        bool threeTop = R0926Closer.DrawsAbove(panel3, panel1);
        float a12 = alone ? R0926Closer.OutAlpha(p, !threeTop) : R0926Closer.InAlpha(p, !threeTop);
        float a3 = alone ? R0926Closer.InAlpha(p, threeTop) : R0926Closer.OutAlpha(p, threeTop);
        for (int i = 0; i < 3; i++)
        {
            var g = jumpGroups[i];
            if (g == null) continue;
            bool leaving = (i == 2) != alone;
            g.alpha = i == 2 ? a3 : a12;
            g.blocksRaycasts = !leaving && jumpBlocks[i];   // 사라지는 카드는 누름을 받지 않는다
        }
        if (p >= 1f) EndJump();
    }

    private void EndJump()
    {
        if (jumpAt < 0f) return;
        jumpAt = -1f;
        if (jumpGroups != null)
            for (int i = 0; i < 3; i++)
            {
                var g = jumpGroups[i];
                if (g == null) continue;
                g.alpha = 1f;
                g.blocksRaycasts = jumpBlocks[i];
            }
        UpdatePanelPositions();
    }

    // ── 3D모델 ↔ 보물찾기 이어 넘기기 ──

    // 손가락이 닿은 곳이 스스로 옆으로 끄는 것(가로 목록 · 슬라이더 · 입력창)이면 그쪽 몫 — 세로 목록이나 빈 곳이면 넘긴다
    private static bool SideDragAt(Vector2 at)
    {
        var es = EventSystem.current;
        if (es == null) return false;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, hits);
        if (hits.Count == 0) return false;
        var handler = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
        if (handler == null) return false;
        var sr = handler.GetComponent<ScrollRect>();
        return sr == null || sr.horizontal;
    }

    private void BeginEdge(bool fromHunt, Vector2 now)
    {
        EndJump();
        CalculateDimensions();
        edgeDrag = true;
        edgeFromHunt = fromHunt;
        edgeT = edgeTarget = fromHunt ? 1f : 0f;
        edgeVel = 0f;
        edgeLastX = now.x;
        edgeLastTime = Time.unscaledTime;
        startPos = now;
    }

    private void FollowEdge(Vector2 now)
    {
        float from = edgeFromHunt ? 1f : 0f;
        edgeT = edgeTarget = Mathf.Clamp01(from - (now.x - startPos.x) / Scale / EdgeStep);
        float dt = Time.unscaledTime - edgeLastTime;
        if (dt > 0.0001f) edgeVel = Mathf.Lerp(edgeVel, (now.x - edgeLastX) / Scale / dt, 0.5f);
        edgeLastX = now.x;
        edgeLastTime = Time.unscaledTime;
    }

    // 손을 뗌 — 18% 넘게 밀었거나 넘어가는 쪽으로 튕겼으면 넘어가고, 아니면 제자리로
    private void ReleaseEdge()
    {
        if (!edgeDrag) return;
        edgeDrag = false;
        if (Time.unscaledTime - edgeLastTime > 0.1f) edgeVel = 0f;   // 멈췄다 뗐다 — 튕김이 아니다
        float from = edgeFromHunt ? 1f : 0f;
        float moved = Mathf.Abs(edgeT - from);
        float toward = edgeFromHunt ? edgeVel : -edgeVel;   // 넘어가는 쪽으로의 손가락 빠르기
        bool go = toward > -EdgeFlick && (moved > EdgeCommit || toward > EdgeFlick);
        edgeTarget = go ? 1f - from : from;
    }

    // 창이 닫히거나 꺼짐 — 끌던 중이면 온 쪽에, 넘어가던 중이면 가던 쪽에 내려놓는다
    private void StopEdge()
    {
        if (edgeT < 0f) { edgeDrag = false; return; }
        LandEdge(edgeDrag ? edgeFromHunt : edgeTarget >= 0.5f);
    }

    // 다 넘어감 — 보통 카드 자리로 (보물찾기면 세 번째 카드 한 장 · 도크 X 는 R0926HuntDock 이 그 칸으로)
    private void LandEdge(bool hunt)
    {
        edgeDrag = false;
        edgeT = -1f;
        currentPanel = hunt ? 2 : LastSwipePanel;
        if (panel3Alone) HomePanel = hunt ? 2 : 0;
        CalculateDimensions();
        currentAnchoredX = TargetX(currentPanel);
        UpdatePanelPositions();
    }

    public int GetCurrentPanel()
    {
        return currentPanel;
    }

    public void SetCurrentPanel(int panelIndex)
    {
        SwitchToPanel(panelIndex);
    }
}
