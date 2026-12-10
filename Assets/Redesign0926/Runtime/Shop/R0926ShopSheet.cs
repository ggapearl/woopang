using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 가게 화면 쌓기 — 메뉴판(B3)부터 진동벨(B10) · 단골(D1~D6)까지 한 장씩 오른쪽에서 밀려 들어오고, ‹ · 뒤로가기 키 · 왼쪽→오른쪽 밀기로 한 장씩 빠진다
/// (아래에서 올라온 메뉴판은 글이 맨 위일 때 아래로 끌어 닫는다 — 아래 「손가락」).
/// 화면은 코드가 R0926ShopUI 부품으로 그린다 — 장면에는 Shop0926/Stack0926 자리만 있다 (Redesign0926 적용이 만든다).
/// 아래에서 올라오는 확인 창(Ask) · 작은 시트(OpenSheet) · 로그인하고 돌아오면 하던 일 이어 하기(NeedLogin)도 여기.
/// </summary>
public class R0926ShopSheet : MonoBehaviour
{
    public static R0926ShopSheet I { get; private set; }

    /// <summary>가게 화면이 하나라도 떠 있다 (주문 알약이 비켜 선다)</summary>
    public static bool Showing => I != null && I.pages.Count > 0;

    /// <summary>화면이 밀려 들어오거나 나가는 중 — 그동안의 누름은 받지 않는다 (두 번 눌러 두 장이 뜨지 않게)</summary>
    public static bool Locked => I != null && I.moving.Count > 0;

    [Tooltip("화면이 쌓이는 자리 (Shop0926/Stack0926) — 화면이 있을 때만 켠다")]
    public RectTransform stack;
    [Tooltip("진동벨처럼 다른 창보다 위에 뜨는 화면의 정렬 순서 — 알림(9500) · 노치(9600) 보다 아래")]
    public int topSort = 9400;
    [Tooltip("로그인하고 돌아오면 하던 일을 이어 하는 시간(초)")]
    public float loginWait = 300f;

    private readonly List<R0926ShopPage> pages = new List<R0926ShopPage>();
    private readonly List<R0926ShopModal> modals = new List<R0926ShopModal>();
    private readonly List<Move> moving = new List<Move>();
    private R0926Busy busy;

    private Action loginThen;
    private R0926ShopPage loginPage;
    private float loginAt;
    private LoginManager loginHooked;

    private static R0926ShopStyle S => R0926ShopStyle.I;

    public R0926ShopPage Top => pages.Count > 0 ? pages[pages.Count - 1] : null;
    public IReadOnlyList<R0926ShopPage> Pages => pages;

    public T Find<T>() where T : R0926ShopPage
    {
        for (int i = pages.Count - 1; i >= 0; i--) if (pages[i] is T t) return t;
        return null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => I = null;

    private void Awake()
    {
        if (I == null) I = this;
        if (stack == null)
        {
            var found = transform.Find("Stack0926") as RectTransform;
            if (found == null)
            {
                found = R0926ShopUI.Make("Stack0926", transform);
                R0926ShopUI.Stretch(found);
            }
            stack = found;
        }
        stack.gameObject.SetActive(false);
    }

    private void Start() => HookLogin();

    private void OnDisable() => HandLost();

    private void OnDestroy()
    {
        if (loginHooked != null) loginHooked.OnLoginStateChanged -= OnLogin;
        if (I == this) I = null;
    }

    private void OnApplicationFocus(bool focus)
    {
        var t = Top;
        if (t != null && !t.Closed) t.FireFocus(focus);
    }

    // ============================================================
    // 쌓기
    // ============================================================

    /// <summary>새 화면을 위에 — 오른쪽에서 밀려 들어오고, 다 들어오면 아래 화면은 꺼 둔다</summary>
    public T Push<T>(T page) where T : R0926ShopPage
    {
        if (page == null) return null;
        FinishMoves();
        var below = Top;
        Mount(page);
        pages.Add(page);
        Enter(page, () =>
        {
            if (below != null && !below.Closed && Top != below) below.SetVisible(false);
            page.FireShown(true);
        });
        return page;
    }

    /// <summary>맨 위 화면을 빼고 아래 화면으로</summary>
    public void Pop()
    {
        FinishMoves();
        var top = Top;
        if (top == null) return;
        pages.RemoveAt(pages.Count - 1);
        var below = Top;
        if (below != null) below.SetVisible(true);
        top.BeginClose();
        Exit(top, () => Finish(top));
        if (below != null) below.FireShown(false);
    }

    /// <summary>맨 위 화면을 바꾼다 (주문 확인 → 결제처럼 돌아갈 일이 없는 다음 장)</summary>
    public T Replace<T>(T page) where T : R0926ShopPage
    {
        if (page == null) return null;
        FinishMoves();
        var old = Top;
        if (old == null) return Push(page);
        pages.RemoveAt(pages.Count - 1);
        old.BeginClose();
        Mount(page);
        pages.Add(page);
        Enter(page, () => { Finish(old); page.FireShown(true); });
        return page;
    }

    /// <summary>쌓인 화면을 모두 빼고 이 화면 한 장만 (주문 완료 → 주문 화면 · 테이블 QR → 메뉴판)</summary>
    public T ResetTo<T>(T page) where T : R0926ShopPage
    {
        if (page == null) return null;
        FinishMoves();
        var old = new List<R0926ShopPage>(pages);
        pages.Clear();
        var visible = old.Count > 0 ? old[old.Count - 1] : null;
        foreach (var p in old)
        {
            p.BeginClose();
            if (p != visible) p.Destroy();
        }
        Mount(page);
        pages.Add(page);
        Enter(page, () => { if (visible != null) Finish(visible); page.FireShown(true); });
        return page;
    }

    /// <summary>위에서부터 빼며 match 가 맞는 화면까지 돌아간다 — 없으면 아무것도 하지 않고 false</summary>
    public bool PopTo(Func<R0926ShopPage, bool> match)
    {
        if (match == null) return false;
        FinishMoves();
        int j = -1;
        for (int i = pages.Count - 1; i >= 0; i--) if (match(pages[i])) { j = i; break; }
        if (j < 0) return false;
        if (j == pages.Count - 1) return true;
        var top = Top;
        for (int i = pages.Count - 2; i > j; i--)
        {
            pages[i].BeginClose();
            pages[i].Destroy();
        }
        pages.RemoveRange(j + 1, pages.Count - j - 1);
        var target = pages[j];
        target.SetVisible(true);
        top.BeginClose();
        Exit(top, () => Finish(top));
        target.FireShown(false);
        return true;
    }

    /// <summary>이 화면을 뺀다 — 맨 위면 밀려 나가고, 아래에 깔린 것이면 조용히</summary>
    public void Remove(R0926ShopPage page)
    {
        if (page == null || !pages.Contains(page)) return;
        if (page == Top) { Pop(); return; }
        pages.Remove(page);
        page.BeginClose();
        page.Destroy();
    }

    /// <summary>가게 화면을 모두 닫는다 (확인 창 포함)</summary>
    public void CloseAll()
    {
        FinishMoves();
        foreach (var m in new List<R0926ShopModal>(modals)) CloseModal(m, null, true);
        if (pages.Count == 0) { HideIfEmpty(); return; }
        var top = Top;
        var old = new List<R0926ShopPage>(pages);
        pages.Clear();
        foreach (var p in old)
        {
            p.BeginClose();
            if (p != top) p.Destroy();
        }
        Exit(top, () => Finish(top));
    }

    private void Mount(R0926ShopPage p)
    {
        ShowStack();
        p.Mount(this, stack);
        foreach (var m in modals) if (m.Root != null) m.Root.SetAsLastSibling();   // 확인 창은 늘 화면 위
    }

    private void Finish(R0926ShopPage p)
    {
        p.Destroy();
        HideIfEmpty();
    }

    private void ShowStack()
    {
        if (stack != null && !stack.gameObject.activeSelf) stack.gameObject.SetActive(true);
    }

    private void HideIfEmpty()
    {
        if (pages.Count == 0 && modals.Count == 0 && moving.Count == 0 && stack != null && stack.gameObject.activeSelf)
            stack.gameObject.SetActive(false);
    }

    // ============================================================
    // 움직임 — 밀려 들어오기 · 나가기 · 아래 시트 올라오기 (중간에 다음 움직임이 오면 앞의 것을 끝 모양으로 바로 맞춘다)
    // ============================================================

    private class Move
    {
        public RectTransform rt;
        public Vector2 from, to;
        public CanvasGroup cg;
        public float a0, a1, t, time;
        public Action done;
    }

    private float Width => stack != null && stack.rect.width > 1f ? stack.rect.width : 1440f;
    private float Height => stack != null && stack.rect.height > 1f ? stack.rect.height : 3200f;

    private void Enter(R0926ShopPage p, Action done)
    {
        if (p.Fades) StartMove(p.Root, new Vector2(0f, -60f), Vector2.zero, p.Group, 0f, 1f, done);
        else if (p.Rising) StartMove(p.Frame, p.FrameRest + new Vector2(0f, -Height), p.FrameRest, p.Shade, 0f, 1f, done);   // 아래에서 올라온다 · 뒤는 서서히 어둡게
        else StartMove(p.Root, new Vector2(Width, 0f), Vector2.zero, null, 0f, 0f, done);
    }

    private void Exit(R0926ShopPage p, Action done)
    {
        if (p.Root == null) { done?.Invoke(); return; }
        if (p.Fades) StartMove(p.Root, p.Root.anchoredPosition, new Vector2(0f, -60f), p.Group, p.Group != null ? p.Group.alpha : 1f, 0f, done);
        else if (p.Rising) StartMove(p.Frame, p.Frame.anchoredPosition, p.FrameRest + new Vector2(0f, -Height), p.Shade, p.Shade != null ? p.Shade.alpha : 1f, 0f, done);
        else StartMove(p.Root, p.Root.anchoredPosition, new Vector2(Width, 0f), null, 0f, 0f, done);
    }

    private void StartMove(RectTransform rt, Vector2 from, Vector2 to, CanvasGroup cg, float a0, float a1, Action done)
    {
        var m = new Move { rt = rt, from = from, to = to, cg = cg, a0 = a0, a1 = a1, time = Mathf.Max(0.01f, S.slideTime), done = done };
        Apply(m, 0f);
        moving.Add(m);
    }

    private static void Apply(Move m, float k)
    {
        if (m.rt != null) m.rt.anchoredPosition = Vector2.LerpUnclamped(m.from, m.to, k);
        if (m.cg != null) m.cg.alpha = Mathf.LerpUnclamped(m.a0, m.a1, k);
    }

    private void Update()
    {
        Hands();
        if (moving.Count == 0) return;
        float dt = Time.unscaledDeltaTime;
        List<Move> ended = null;
        foreach (var m in moving)
        {
            m.t += dt;
            Apply(m, R0926ShopUI.EaseOut(m.t / m.time));
            if (m.t >= m.time) (ended ??= new List<Move>()).Add(m);
        }
        if (ended == null) return;
        foreach (var m in ended) moving.Remove(m);
        foreach (var m in ended) Done(m);
    }

    private void FinishMoves()
    {
        while (moving.Count > 0)
        {
            var list = new List<Move>(moving);
            moving.Clear();
            foreach (var m in list) Apply(m, 1f);
            foreach (var m in list) Done(m);
        }
    }

    private static void Done(Move m)
    {
        try { m.done?.Invoke(); }
        catch (Exception e) { Debug.LogWarning("[Shop] 화면 전환: " + e.Message); }
    }

    // ============================================================
    // 손가락 — 옆에서 들어온 화면(장바구니 · 메뉴 상세 · 주문 …)은 왼쪽→오른쪽으로 밀면 ‹ 와 같이 뒤로 · 아래에서 올라온 메뉴판은 글이 맨 위일 때 아래로 끌면 닫힌다.
    // 앱 전체 규칙(docs/claude/unity-app.md 「창 안의 아래 쪽(상세 페이지)은 한 가지 방식으로」 4번)인데 가게 화면은 따로 만들어져 빠져 있었다
    // (12-05 저녁 대표님 「장바구니 … 좌측에서 우측으로 스와이프하면 이전페이지 … 메뉴 나와있는 것에 있어서 하단으로 스와이프하면 당연히 이거 창도 사라져야」).
    // 다른 창의 손가락 일(R0926SubPages · R0926TabPager)과 같은 방식 — 누른 곳이 맨 위 화면이고 가로 사진 칸 · 입력칸 위가 아니면 14px 움직였을 때 방향을 정한다.
    // 화면이 손가락을 따라가고, 덜 밀고 놓으면 제자리. 미는 동안 누르고 있던 단추 · 꾸욱은 손을 떼도 눌리지 않는다.
    // ============================================================

    [Header("손가락")]
    [Tooltip("옆 화면 — 이만큼(화면 폭 비율) 오른쪽으로 밀고 놓으면 뒤로")] [Range(0.1f, 0.9f)] public float backAt = 0.3f;
    [Tooltip("옆 화면 — 이보다 빠르게(캔버스 단위/초) 오른쪽으로 튕기면 짧게 밀어도 뒤로")] public float backFlick = 1000f;
    [Tooltip("메뉴판 — 이만큼(시트 높이 비율) 끌어내리고 놓으면 닫는다")] [Range(0.05f, 0.9f)] public float pullAt = 0.22f;
    [Tooltip("메뉴판 — 이보다 빠르게(캔버스 단위/초) 끌어내리면 조금만 내려도 닫는다")] public float pullFlick = 1800f;

    private const float DecidePx = 14f;   // R0926SubPages · R0926TabPager 와 같은 순간에 방향을 정한다
    private enum Hand { Idle, Pending, Ignored, Back, Pull }
    private Hand hand;
    private Pointer handDevice;
    private Vector2 downScreen, fromLocal, lastLocal;
    private float lastT, speed;
    private bool mayBack, mayPull, pullFree;
    private R0926ShopPage handPage, handBelow;
    private ScrollRect frozen;
    private R0926ShopPress handPress;
    private Button pressedButton, heldButton;
    private int heldButtonUntil;
    private Canvas rootCanvas;
    private static readonly List<RaycastResult> handHits = new List<RaycastResult>();

    /// <summary>손가락이 가게 화면을 옆으로 밀거나 메뉴판을 끌어내리는 중</summary>
    public static bool Swiping => I != null && (I.hand == Hand.Back || I.hand == Hand.Pull);

    private void Hands()
    {
        if (heldButton != null && hand != Hand.Back && hand != Hand.Pull && Time.frameCount >= heldButtonUntil) LetButtonGo();
        if (hand == Hand.Idle)
        {
            var top = Top;
            if (top == null || top.Closed || top.Root == null || modals.Count > 0 || moving.Count > 0) return;
            handDevice = null;
            foreach (var d in InputSystem.devices)
                if (d is Pointer p && d.enabled && p.press.wasPressedThisFrame) { handDevice = p; break; }
            if (handDevice != null) HandDown(top, handDevice.position.ReadValue());
            return;
        }
        if (handDevice == null || !handDevice.added || !handDevice.press.isPressed)
        {
            if (hand == Hand.Back || hand == Hand.Pull) HandUp();
            hand = Hand.Idle;
            return;
        }
        if (hand == Hand.Ignored) return;
        if (handPage == null || handPage.Closed || handPage.Root == null || handPage != Top)
        {
            if (hand == Hand.Back || hand == Hand.Pull) HandLost();
            hand = Hand.Ignored;
            return;
        }
        Vector2 screen = handDevice.position.ReadValue();
        if (hand == Hand.Pending)
        {
            Vector2 d = screen - downScreen;
            if (d.magnitude < DecidePx) return;
            if (modals.Count > 0 || moving.Count > 0 || (handPress != null && handPress.IsHeld)) { hand = Hand.Ignored; return; }   // 확인 창 · 꾸욱(분류 끌기) 중
            if (mayBack && d.x > 0f && d.x >= Mathf.Abs(d.y) * 1.3f) HandStart(Hand.Back, screen);
            else if (mayPull && d.y < 0f && -d.y >= Mathf.Abs(d.x) * 1.3f && (pullFree || AtTop(handPage))) HandStart(Hand.Pull, screen);
            else { hand = Hand.Ignored; return; }
        }
        Vector2 local = Local(screen);
        float dt = Time.unscaledTime - lastT;
        if (hand == Hand.Back)
        {
            if (dt > 0.0001f) speed = Mathf.Lerp(speed, (local.x - lastLocal.x) / dt, 0.5f);
            handPage.Root.anchoredPosition = new Vector2(Mathf.Clamp(local.x - fromLocal.x, 0f, Width), 0f);
        }
        else
        {
            if (dt > 0.0001f) speed = Mathf.Lerp(speed, (local.y - lastLocal.y) / dt, 0.5f);
            PutFrame(handPage, Mathf.Min(0f, local.y - fromLocal.y));
        }
        lastLocal = local;
        lastT = Time.unscaledTime;
    }

    // 눌렀다 — 맨 위 화면 위이고 그쪽이 먼저 받을 끌기(가로 사진 칸 · 입력칸)가 아니면 기다린다
    private void HandDown(R0926ShopPage top, Vector2 at)
    {
        hand = Hand.Ignored;
        bool back = top.Swipes && !top.Bare && !top.Fades && !top.Rising;
        bool pull = top.Swipes && top.Rising && top.Scroll != null;
        if ((!back && !pull) || R0926KeyboardSwipe.Claims(at)) return;
        var es = EventSystem.current;
        if (es == null) return;
        handHits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = at }, handHits);
        if (handHits.Count == 0 || !handHits[0].gameObject.transform.IsChildOf(top.Root)) return;   // 화면 위가 아니거나 다른 창에 가려짐
        var hit = handHits[0].gameObject;
        // 메뉴판은 글 위 · 분류 칩 줄(TopBar)에서 (머리줄은 R0926ShopRiseDrag · 아래 띠는 단추).
        // 칩 줄은 글이 어디까지 내려가 있든 끌어내리면 닫힌다 (12-10 대표님 「위에 카테고리 있는 부분 … 스와이프가 안되는데」)
        bool onBar = pull && top.TopBar != null && top.TopBar.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(top.TopBar, at, Cam());
        if (pull && !onBar && !hit.transform.IsChildOf(top.Scroll.transform)) pull = false;
        var drag = ExecuteEvents.GetEventHandler<IDragHandler>(hit);
        if (drag != null && drag.transform.IsChildOf(top.Root) && drag.GetComponent<R0926ShopPress>() == null)
        {
            var sr = drag.GetComponent<ScrollRect>();
            if (sr == null) return;             // 입력칸 · 끌어 고르기 — 그쪽 끌기
            if (sr.horizontal) back = false;    // 가로 사진 칸 — 옆으로는 사진을 넘긴다 (세로로 끌면 바깥이 구른다)
        }
        if (!back && !pull) return;
        mayBack = back;
        mayPull = pull;
        pullFree = onBar;
        handPage = top;
        handPress = hit.GetComponentInParent<R0926ShopPress>();
        if (handPress != null && !handPress.transform.IsChildOf(top.Root)) handPress = null;
        var click = ExecuteEvents.GetEventHandler<IPointerClickHandler>(hit);
        pressedButton = click != null && click.transform.IsChildOf(top.Root) ? click.GetComponent<Button>() : null;
        downScreen = at;
        hand = Hand.Pending;
    }

    private void HandStart(Hand kind, Vector2 screen)
    {
        hand = kind;
        fromLocal = lastLocal = Local(screen);
        lastT = Time.unscaledTime;
        speed = 0f;
        frozen = handPage.Scroll;
        if (frozen != null)
        {
            frozen.StopMovement();
            var body = handPage.Body;
            if (kind == Hand.Pull && body != null && body.anchoredPosition.y < 0f) body.anchoredPosition = new Vector2(body.anchoredPosition.x, 0f);   // 맨 위에서 살짝 늘어난 것 되돌림
            frozen.enabled = false;   // 미는 동안 글이 위아래로 흔들리지 않게
        }
        if (handPress != null) handPress.Cancel();   // 꾸욱 · 짧은 누름은 없던 일
        LetButtonGo();
        if (pressedButton != null && pressedButton.enabled)
        {
            pressedButton.enabled = false;   // 손을 뗄 때 누르고 있던 단추가 눌리지 않게 (손 뗌을 UI 가 처리한 뒤 되살린다)
            heldButton = pressedButton;
            heldButtonUntil = int.MaxValue;
        }
        if (kind == Hand.Back)
        {
            handBelow = pages.Count >= 2 ? pages[pages.Count - 2] : null;
            if (handBelow != null && !handBelow.Closed) handBelow.SetVisible(true);   // 밀려 나가는 화면 밑으로 앞 화면이 보인다
        }
    }

    // 놓았다 — 충분히 밀었거나(빠르게 튕겼거나) 끌어내렸으면 ‹ 와 같이 뒤로, 모자라면 제자리로
    private void HandUp()
    {
        var page = handPage;
        var kind = hand;
        var below = handBelow;
        Unfreeze();
        heldButtonUntil = Time.frameCount + 2;
        if (page == null || page.Closed || page.Root == null) return;
        if (kind == Hand.Back)
        {
            float gone = page.Root.anchoredPosition.x / Mathf.Max(1f, Width);
            if (speed > -backFlick && (gone > backAt || speed > backFlick)) { page.SwipedBack(); if (page.Closed) return; }
            StartMove(page.Root, page.Root.anchoredPosition, Vector2.zero, null, 0f, 0f, () =>
            {
                if (below != null && !below.Closed && Top == page) below.SetVisible(false);
            });
        }
        else if (kind == Hand.Pull && page.Frame != null)
        {
            float down = page.FrameRest.y - page.Frame.anchoredPosition.y;
            if (down > page.Frame.rect.height * pullAt || (speed < -pullFlick && down > 40f)) { page.SwipedBack(); if (page.Closed) return; }
            StartMove(page.Frame, page.Frame.anchoredPosition, page.FrameRest, page.Shade, page.Shade != null ? page.Shade.alpha : 1f, 1f, null);
        }
    }

    // 미는 중에 화면이 바뀌었다(다른 화면이 올라옴 · 닫힘) — 제자리로
    private void HandLost()
    {
        var page = handPage;
        var kind = hand;
        var below = handBelow;
        hand = Hand.Idle;
        Unfreeze();
        heldButtonUntil = Time.frameCount + 2;
        if (page == null || page.Closed || page.Root == null) return;
        if (kind == Hand.Back)
        {
            page.Root.anchoredPosition = Vector2.zero;
            if (below != null && !below.Closed && Top != below) below.SetVisible(false);
        }
        else if (kind == Hand.Pull && page.Frame != null) PutFrame(page, 0f);
    }

    private void Unfreeze()
    {
        if (frozen != null) frozen.enabled = true;
        frozen = null;
    }

    private void LetButtonGo()
    {
        if (heldButton != null) heldButton.enabled = true;
        heldButton = null;
    }

    private static bool AtTop(R0926ShopPage p) => p.Body != null && p.Body.anchoredPosition.y <= 2f;

    private static void PutFrame(R0926ShopPage p, float dy)
    {
        p.Frame.anchoredPosition = p.FrameRest + new Vector2(0f, dy);
        if (p.Shade != null) p.Shade.alpha = 1f - Mathf.Clamp01(-dy / Mathf.Max(1f, p.Frame.rect.height));
    }

    private Vector2 Local(Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(stack, screen, Cam(), out var lp);
        return lp;
    }

    private Camera Cam()
    {
        if (rootCanvas == null && stack != null)
        {
            var c = stack.GetComponentInParent<Canvas>(true);
            rootCanvas = c != null ? c.rootCanvas : null;
        }
        return rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
    }

    // ============================================================
    // 아래에서 올라오는 시트 · 확인 창
    // ============================================================

    /// <summary>아래 시트 — build 가 Content(세로 묶음)를 채운다. 바깥(어두운 곳) · 뒤로가기 = onDismiss</summary>
    public R0926ShopModal OpenSheet(Action<R0926ShopModal> build, Action onDismiss = null)
    {
        FinishMoves();
        ShowStack();
        var m = new R0926ShopModal();
        m.Root = R0926ShopUI.Make("Modal", stack);
        R0926ShopUI.Stretch(m.Root);
        m.Group = m.Root.gameObject.AddComponent<CanvasGroup>();
        var top = Top;
        if (top != null && top.OnTop)
        {
            var c = m.Root.gameObject.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = topSort + 1;
            m.Root.gameObject.AddComponent<GraphicRaycaster>();
        }

        var dim = R0926ShopUI.Make("Dim", m.Root);   // 이름 「Dim」 — 누름 소리를 내지 않는 바깥 (UIFeedbackManager)
        R0926ShopUI.Stretch(dim);
        R0926ShopUI.Box(dim, S.dim, 0f, true);
        m.Dim = dim.gameObject.AddComponent<CanvasGroup>();
        m.dismiss = () => CloseModal(m, onDismiss);
        R0926ShopUI.Tap(dim, () => m.dismiss());
        dim.gameObject.AddComponent<ClickButtonOnBack>();

        float r = S.cardRadius * 1.5f;   // 아래 모서리는 화면 밖으로 — 위만 둥글게 보인다
        R0926ShopUI.SafeInsets(stack, out _, out float bottom);
        var sheet = R0926ShopUI.Make("Sheet", m.Root);
        sheet.anchorMin = new Vector2(0f, 0f);
        sheet.anchorMax = new Vector2(1f, 0f);
        sheet.pivot = new Vector2(0.5f, 0f);
        sheet.sizeDelta = Vector2.zero;
        R0926ShopUI.Box(sheet, Opaque(S.bg), r, true);
        R0926ShopUI.Column(sheet, S.rowGap, S.side, S.side * 0.6f, S.bottomPad + bottom + r);
        sheet.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var grab = R0926ShopUI.Make("Grab", sheet);
        R0926ShopUI.Row(grab, 0f, 0f, 0f, TextAnchor.MiddleCenter);
        R0926ShopUI.Size(grab, -1f, 24f);
        var bar = R0926ShopUI.Make("Bar", grab);
        R0926ShopUI.Size(bar, 120f, 12f);
        R0926ShopUI.Box(bar, S.chipLine, 6f);
        m.Sheet = sheet;
        m.Content = sheet;
        m.radius = r;
        try { build?.Invoke(m); }
        catch (Exception e) { Debug.LogWarning("[Shop] 시트: " + e.Message); }
        modals.Add(m);
        LayoutRebuilder.ForceRebuildLayoutImmediate(sheet);
        StartMove(sheet, new Vector2(0f, -sheet.rect.height), new Vector2(0f, -r), m.Dim, 0f, 1f, null);
        return m;
    }

    /// <summary>확인 창 — [cancel][ok]. cancel 이 비면 단추 하나. 바깥 · 뒤로가기 = 취소</summary>
    public R0926ShopModal Ask(string title, string body, string ok, Action onOk, string cancel = "취소", Action onCancel = null, bool danger = false)
    {
        if (cancel == "취소") cancel = L("취소", "Cancel", "キャンセル", "取消", "Cancelar");   // 기본값은 상수여야 해서 여기서 기기 언어로
        return OpenSheet(m =>
        {
            R0926ShopUI.Space(m.Content, S.rowGap);
            R0926ShopUI.Label(m.Content, title, S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            if (!string.IsNullOrEmpty(body)) R0926ShopUI.Label(m.Content, body, S.subSize, S.sub, TextAnchor.UpperLeft);
            R0926ShopUI.Space(m.Content, S.gap * 0.5f);
            var row = R0926ShopUI.Make("Buttons", m.Content);
            var h = R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
            h.childForceExpandWidth = true;
            if (!string.IsNullOrEmpty(cancel)) R0926ShopUI.Ghost(row, cancel, S.sub, () => CloseModal(m, onCancel), S.ctaH);
            R0926ShopUI.Cta(row, ok, danger ? S.no : S.pink, danger ? S.chipOnInk : Color.white, () => CloseModal(m, onOk));
        }, onCancel);
    }

    /// <summary>
    /// 사진 크게 — 화면 가운데에 실제 비율로 뜬다 · 오른쪽 위 X · 바깥(어두운 곳)을 누르거나 뒤로가기면 닫힌다
    /// (12-05 저녁 대표님 「사진을 클릭하면 확대되어서 모달이 발생, 크게 보일 수 있도록 하고 다른 데 터치하면 사라지도록 … 우측위에 x버튼 …
    /// 목록에서는 1:1 비율로 보이는데 눌러서 크게 볼 때는 실제 비율로」). 사진은 textures(그 화면의 사진 모음)에서 꺼내거나 받아 온다.
    /// </summary>
    public R0926ShopModal ShowPhoto(string url, Dictionary<string, Texture2D> textures, string caption = null)
    {
        if (string.IsNullOrEmpty(url)) return null;
        FinishMoves();
        ShowStack();
        var m = new R0926ShopModal();
        m.Root = R0926ShopUI.Make("PhotoModal", stack);
        R0926ShopUI.Stretch(m.Root);
        m.Group = m.Root.gameObject.AddComponent<CanvasGroup>();
        var top = Top;
        if (top != null && top.OnTop)
        {
            var c = m.Root.gameObject.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = topSort + 1;
            m.Root.gameObject.AddComponent<GraphicRaycaster>();
        }
        var dim = R0926ShopUI.Make("Dim", m.Root);   // 이름 「Dim」 — 누름 소리를 내지 않는 바깥 (UIFeedbackManager)
        R0926ShopUI.Stretch(dim);
        var dc = S.dim; dc.a = Mathf.Max(dc.a, 0.8f);
        R0926ShopUI.Box(dim, dc, 0f, true);
        m.dismiss = () => CloseModal(m, null);
        R0926ShopUI.Tap(dim, () => m.dismiss());
        dim.gameObject.AddComponent<ClickButtonOnBack>();

        // 사진 칸 — 받기 전엔 4:3 자리 (받으면 실제 비율로 맞춘다). 사진 위를 눌러도 닫히지 않는다 (바깥만)
        float maxW = Mathf.Max(100f, stack.rect.width - S.photoModalSide * 2f), maxH = Mathf.Max(100f, stack.rect.height * S.photoModalMaxH);
        var holder = R0926ShopUI.Make("Photo", m.Root);
        holder.anchorMin = holder.anchorMax = holder.pivot = new Vector2(0.5f, 0.5f);
        holder.sizeDelta = new Vector2(maxW, Mathf.Min(maxH, maxW * 0.75f));
        var frame = R0926ShopUI.Make("Frame", holder);
        R0926ShopUI.Stretch(frame);
        R0926ShopUI.Box(frame, Opaque(S.card), S.cardRadius, true);
        frame.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var wait = R0926ShopUI.Label(frame, L("사진을 불러오는 중…", "Loading photo…", "写真を読み込み中…", "正在加载照片…", "Cargando foto…"), S.subSize, S.sub, TextAnchor.MiddleCenter, false);
        R0926ShopUI.Stretch((RectTransform)wait.transform);
        var pic = R0926ShopUI.Make("Pic", frame);
        R0926ShopUI.Stretch(pic);
        var raw = pic.gameObject.AddComponent<RawImage>();
        raw.raycastTarget = false;
        raw.enabled = false;
        if (!string.IsNullOrEmpty(caption))
        {
            var cap = R0926ShopUI.Make("Caption", holder);
            cap.anchorMin = new Vector2(0f, 0f);
            cap.anchorMax = new Vector2(1f, 0f);
            cap.pivot = new Vector2(0.5f, 1f);
            cap.sizeDelta = new Vector2(0f, S.buttonH);
            cap.anchoredPosition = new Vector2(0f, -S.rowGap);
            var ct = R0926ShopUI.Label(cap, caption, S.subSize, Color.white, TextAnchor.UpperCenter, true, FontStyle.Bold);
            R0926ShopUI.Stretch((RectTransform)ct.transform);
            ct.raycastTarget = false;
        }
        // 오른쪽 위 X — 사진 모서리 안쪽에 둥근 어두운 단추 (메뉴 상세 사진 크게 보기와 같은 모양)
        float xs = S.photoCloseSize, inset = xs * 0.22f;
        var close = R0926ShopUI.Make("Close", holder);
        close.anchorMin = close.anchorMax = close.pivot = new Vector2(1f, 1f);
        close.sizeDelta = new Vector2(xs, xs);
        close.anchoredPosition = new Vector2(-inset, -inset);
        R0926ShopUI.Box(close, new Color(0f, 0f, 0f, 0.55f), xs * 0.5f, true);
        if (S.close != null)
        {
            var ic = R0926ShopUI.Make("Icon", close);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 0.5f);
            ic.sizeDelta = new Vector2(xs * 0.42f, xs * 0.42f);
            var img = ic.gameObject.AddComponent<Image>();
            img.sprite = S.close;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }
        else
        {
            var t = R0926ShopUI.Label(close, "✕", S.headSize, Color.white, TextAnchor.MiddleCenter, false);
            R0926ShopUI.Stretch((RectTransform)t.transform);
        }
        R0926ShopUI.Tap(close, () => m.dismiss());

        m.Sheet = holder;
        m.closeTo = new Vector2(0f, -S.side);   // 닫힐 때 살짝 내려가며 옅어진다
        modals.Add(m);
        StartMove(holder, new Vector2(0f, -S.side), Vector2.zero, m.Group, 0f, 1f, null);
        StartCoroutine(PhotoFit(holder, raw, wait, url, textures, maxW, maxH));
        return m;
    }

    private IEnumerator PhotoFit(RectTransform holder, RawImage raw, Text wait, string url, Dictionary<string, Texture2D> textures, float maxW, float maxH)
    {
        Texture2D tex = null;
        yield return R0926ShopUI.Load(url, textures, t => tex = t);
        if (holder == null || raw == null) yield break;
        if (tex == null) { if (wait != null) wait.text = L("사진을 불러오지 못했어요", "Couldn't load the photo", "写真を読み込めませんでした", "无法加载照片", "No se pudo cargar la foto"); yield break; }
        float aspect = tex.height > 0 ? tex.width / (float)tex.height : 1f;
        float w = maxW, h = w / aspect;
        if (h > maxH) { h = maxH; w = h * aspect; }
        holder.sizeDelta = new Vector2(w, h);
        raw.texture = tex;
        raw.uvRect = new Rect(0f, 0f, 1f, 1f);
        raw.enabled = true;
        if (wait != null) wait.gameObject.SetActive(false);
    }

    /// <summary>시트를 닫는다 — after 는 바로 (내려가는 동안 다음 화면이 들어와도 된다)</summary>
    public void CloseModal(R0926ShopModal m, Action after, bool instant = false)
    {
        if (m == null || m.Closed) return;
        m.Closed = true;
        modals.Remove(m);
        if (m.Group != null) m.Group.blocksRaycasts = false;
        var back = m.Root != null ? m.Root.GetComponentInChildren<ClickButtonOnBack>() : null;
        if (back != null) back.enabled = false;   // 뒤로가기는 이제 아래 화면이 받는다
        void Gone()
        {
            if (m.Root != null) Destroy(m.Root.gameObject);
            m.Root = null;
            HideIfEmpty();
        }
        if (instant || m.Sheet == null) Gone();
        else if (m.closeTo.HasValue) StartMove(m.Sheet, m.Sheet.anchoredPosition, m.closeTo.Value, m.Group, m.Group != null ? m.Group.alpha : 1f, 0f, Gone);   // 사진 크게 — 제자리에서 옅어진다
        else StartMove(m.Sheet, m.Sheet.anchoredPosition, new Vector2(0f, -m.Sheet.rect.height - m.radius), m.Dim, m.Dim != null ? m.Dim.alpha : 1f, 0f, Gone);
        try { after?.Invoke(); }
        catch (Exception e) { Debug.LogWarning("[Shop] 확인 창: " + e.Message); }
    }

    public bool ModalShowing => modals.Count > 0;

    private static Color Opaque(Color c) { c.a = 1f; return c; }

    // ============================================================
    // 로그인 뒤 이어 하기 · 처리 중
    // ============================================================

    /// <summary>로그인이 필요한 일 — 로그인돼 있으면 바로, 아니면 로그인 안내를 띄우고 돌아오면(5분 안 · 그 화면이 아직 있으면) 이어서</summary>
    public void NeedLogin(R0926ShopPage page, Action then)
    {
        if (then == null) return;
        if (R0926ShopApi.LoggedIn) { then(); return; }
        HookLogin();
        loginThen = then;
        loginPage = page;
        loginAt = Time.realtimeSinceStartup;
        R0926ShopApi.AskLogin();
    }

    private void HookLogin()
    {
        var lm = LoginManager.Instance;
        if (lm == null || lm == loginHooked) return;
        if (loginHooked != null) loginHooked.OnLoginStateChanged -= OnLogin;
        loginHooked = lm;
        lm.OnLoginStateChanged += OnLogin;
    }

    private void OnLogin(bool on)
    {
        var then = loginThen;
        var page = loginPage;
        loginThen = null;
        loginPage = null;
        if (!on || then == null) return;
        if (Time.realtimeSinceStartup - loginAt > loginWait) return;
        if (page != null && (page.Closed || !pages.Contains(page))) return;
        try { then(); }
        catch (Exception e) { Debug.LogWarning("[Shop] 로그인 뒤 이어 하기: " + e.Message); }
    }

    /// <summary>화면 가운데 「처리 중」 카드 (뒤를 덮어 두 번 눌리지 않게) — 주문 넣기 · 결제 확인</summary>
    public void Busy(string text)
    {
        if (busy == null) busy = FindAnyObjectByType<R0926Busy>(FindObjectsInactive.Include);
        if (busy != null) busy.Show(text);
    }

    public void Unbusy()
    {
        if (busy != null) busy.Hide();
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>아래 시트 하나 — Content 에 채운다</summary>
public class R0926ShopModal
{
    public RectTransform Root, Sheet, Content;
    public CanvasGroup Group, Dim;
    public bool Closed;
    internal Action dismiss;
    internal float radius;
    internal Vector2? closeTo;   // 닫힐 때 가는 자리 (사진 크게 — 아래로 다 내려가지 않고 옅어진다)

    /// <summary>바깥을 누른 것처럼 닫는다</summary>
    public void Dismiss() => dismiss?.Invoke();
}

/// <summary>
/// 가게 화면 한 장 — 머리줄(‹ 제목 · 오른쪽 글) · 붙어 있는 띠(TopBar) · 스크롤 몸통(Body) · 아래 띠(Bottom).
/// Build 가 채우고, 바뀌면 Rebuild (스크롤 자리는 그대로). Bare 는 머리줄 · 스크롤 없이 Body 하나 (진동벨 · 쿠폰 쓰기).
/// 서버 호출은 Get · Post — 화면이 닫힌 뒤 온 대답은 버린다. 되풀이 · 움직임은 Run — 닫으면 멈춘다.
/// </summary>
public abstract class R0926ShopPage
{
    protected static R0926ShopStyle S => R0926ShopStyle.I;

    public R0926ShopSheet Host { get; private set; }
    public RectTransform Root { get; private set; }
    /// <summary>머리줄 · 몸통 · 아래 띠가 든 판 — 보통은 Root, 아래에서 올라오는 화면(Rises)은 위에 틈을 둔 시트</summary>
    public RectTransform Frame { get; private set; }
    /// <summary>아래에서 올라오는 화면 뒤의 어두운 곳 (누르면 닫힌다) — 그 밖의 화면은 null</summary>
    public CanvasGroup Shade { get; private set; }
    internal Vector2 FrameRest { get; private set; }
    internal bool Rising => Shade != null && Frame != null && Frame != Root;
    public RectTransform Body { get; private set; }
    public RectTransform TopBar { get; private set; }
    public RectTransform Bottom { get; private set; }
    public ScrollRect Scroll { get; private set; }
    public CanvasGroup Group { get; private set; }
    public Text TitleLabel { get; private set; }
    public Text RightLabel { get; private set; }
    public bool Closed { get; private set; }
    public readonly Dictionary<string, Texture2D> Textures = new Dictionary<string, Texture2D>();

    private readonly List<Coroutine> runs = new List<Coroutine>();
    private float safeBottom;

    public virtual string Title => "";
    public virtual string Right => "";
    /// <summary>머리줄 · 스크롤 없이 Body 하나 (Body = 화면 전체)</summary>
    public virtual bool Bare => false;
    /// <summary>다른 창(채팅 · 프로필)보다 위 — 진동벨</summary>
    public virtual bool OnTop => false;
    /// <summary>밀려 들어오지 않고 살짝 떠오른다</summary>
    public virtual bool Fades => OnTop;
    /// <summary>아래에서 올라오는 시트 — 위에 틈(뒤 창이 어둡게 보인다) · 머리줄을 아래로 끌거나 틈을 누르면 닫힌다 (메뉴판 · 11-29 대표님)</summary>
    public virtual bool Rises => false;
    /// <summary>몸통 좌우 여백 (사진이 꽉 차야 하는 화면은 0)</summary>
    protected virtual float BodyPad => S.side;

    protected abstract void Build();
    /// <summary>다 들어왔다(first) · 위 화면이 빠져 다시 맨 위가 됐다</summary>
    protected virtual void Shown(bool first) { }
    /// <summary>닫히기 직전 (되풀이는 이미 멈췄다)</summary>
    protected virtual void Closing() { }
    /// <summary>‹ · 뒤로가기 — true 면 화면이 직접 처리했다 (빼지 않는다)</summary>
    public virtual bool Back() => false;
    /// <summary>손가락으로 뒤로 — 옆 화면은 왼쪽→오른쪽 밀기 · 올라온 메뉴판은 아래로 끌기 (false 면 ‹ · 뒤로가기 키로만)</summary>
    public virtual bool Swipes => true;
    /// <summary>앱으로 돌아왔다 · 떠났다 (맨 위 화면만)</summary>
    protected virtual void Focus(bool on) { }

    // ── 사는 동안 ───────────────────────────────────────

    internal void Mount(R0926ShopSheet host, RectTransform parent)
    {
        Host = host;
        Root = R0926ShopUI.Make(GetType().Name, parent);
        R0926ShopUI.Stretch(Root);
        Group = Root.gameObject.AddComponent<CanvasGroup>();
        if (OnTop)
        {
            var c = Root.gameObject.AddComponent<Canvas>();
            c.overrideSorting = true;
            c.sortingOrder = host.topSort;
            Root.gameObject.AddComponent<GraphicRaycaster>();
        }
        R0926ShopUI.SafeInsets(Root, out float top, out safeBottom);
        Frame = Root;
        Shade = null;
        bool rises = Rises && !Bare && !Fades;
        if (rises)
        {
            R0926ShopUI.Box(Root, new Color(0f, 0f, 0f, 0f), 0f, true);   // 아래(창 · 하늘)가 눌리지 않게 — 위 틈은 어둡게만
            var dim = R0926ShopUI.Make("Dim", Root);   // 이름 「Dim」 — 누름 소리를 내지 않는 바깥 (UIFeedbackManager)
            R0926ShopUI.Stretch(dim);
            R0926ShopUI.Box(dim, S.dim, 0f, true);
            Shade = dim.gameObject.AddComponent<CanvasGroup>();
            R0926ShopUI.Tap(dim, OnBackKey);
            float r = S.cardRadius * 1.5f;
            Frame = R0926ShopUI.Make("Sheet", Root);
            R0926ShopUI.Stretch(Frame, 0f, 0f, 0f, top + S.risePageTop);
            var fill = R0926ShopUI.Make("Fill", Frame);   // 아래 모서리는 화면 밖으로 — 위만 둥글게 보인다
            R0926ShopUI.Stretch(fill, 0f, -r, 0f, 0f);
            R0926ShopUI.Box(fill, S.bg, r, true);
            R0926ShopUI.Size(fill).ignoreLayout = true;
            FrameRest = Frame.anchoredPosition;
            top = S.rowGap * 1.5f;   // 위 안전영역은 틈이 이미 비켜 섰다 — 손잡이 자리만
        }
        else
        {
            R0926ShopUI.Box(Root, S.bg, 0f, true);   // 아래(창 · 하늘)가 눌리지 않게
            FrameRest = Vector2.zero;
        }

        if (Bare)
        {
            Body = R0926ShopUI.Make("Body", Root);
            R0926ShopUI.Stretch(Body);
            var key = R0926ShopUI.Make("BackKey", Root);   // 보이지 않는 뒤로가기 받이
            key.sizeDelta = Vector2.zero;
            R0926ShopUI.Tap(key, OnBackKey);
            key.gameObject.AddComponent<ClickButtonOnBack>();
            SafeBuild();
            return;
        }

        R0926ShopUI.Column(Frame, 0f);

        var head = R0926ShopUI.Make("Header", Frame);
        R0926ShopUI.Size(head, -1f, S.headerH + top);
        var hr = R0926ShopUI.Row(head, 8f, 0f, 0f, TextAnchor.MiddleLeft);
        hr.padding = new RectOffset(Mathf.RoundToInt(S.side * 0.35f), Mathf.RoundToInt(S.side), Mathf.RoundToInt(top), 0);
        var back = R0926ShopUI.Make("Back", head);
        R0926ShopUI.Size(back, S.backSize, S.backSize);
        BackIcon(back);
        R0926ShopUI.Tap(back, OnBackKey);
        back.gameObject.AddComponent<ClickButtonOnBack>();
        TitleLabel = R0926ShopUI.Label(head, Title, S.titleSize, S.ink, TextAnchor.MiddleLeft, true, FontStyle.Bold);
        TitleLabel.resizeTextForBestFit = true;
        TitleLabel.resizeTextMinSize = S.subSize;
        TitleLabel.resizeTextMaxSize = S.titleSize;
        TitleLabel.verticalOverflow = VerticalWrapMode.Truncate;
        R0926ShopUI.Flex(TitleLabel);
        R0926ShopUI.Size(TitleLabel, -1f, S.headerH * 0.8f);
        RightLabel = R0926ShopUI.Label(head, Right, S.subSize, S.mute, TextAnchor.MiddleRight, false);
        if (rises)
        {
            var grab = R0926ShopUI.Make("Grab", head);
            R0926ShopUI.Size(grab).ignoreLayout = true;
            grab.anchorMin = grab.anchorMax = new Vector2(0.5f, 1f);
            grab.pivot = new Vector2(0.5f, 1f);
            grab.anchoredPosition = new Vector2(0f, -S.rowGap);
            grab.sizeDelta = new Vector2(120f, 12f);
            R0926ShopUI.Box(grab, S.chipLine, 6f);
            // 머리줄 전체(가게 이름 글 · 빈 곳)가 끌기를 받는다 — 전에는 손잡이(작은 막대)만 받아 이름 위에서 끌면 시트 바탕으로 샜다 (12-10 대표님)
            R0926ShopUI.Box(head, new Color(0f, 0f, 0f, 0f), 0f, true);
            head.gameObject.AddComponent<R0926ShopRiseDrag>().page = this;
        }

        TopBar = R0926ShopUI.Make("TopBar", Frame);
        R0926ShopUI.Column(TopBar, S.rowGap, 0f, 0f, S.rowGap);

        var view = R0926ShopUI.Make("Viewport", Frame);
        var le = R0926ShopUI.Size(view, -1f, -1f, -1f, 1f);
        le.minHeight = 0f;
        view.gameObject.AddComponent<RectMask2D>();
        var hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = true;
        Body = R0926ShopUI.Make("Body", view);
        Body.anchorMin = new Vector2(0f, 1f);
        Body.anchorMax = new Vector2(1f, 1f);
        Body.pivot = new Vector2(0.5f, 1f);
        Body.offsetMin = Vector2.zero;
        Body.offsetMax = Vector2.zero;
        R0926ShopUI.Column(Body, S.gap, BodyPad, S.rowGap, S.gap * 2f);
        Body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Scroll = view.gameObject.AddComponent<ScrollRect>();
        Scroll.horizontal = false;
        Scroll.vertical = true;
        Scroll.viewport = view;
        Scroll.content = Body;
        Scroll.movementType = ScrollRect.MovementType.Elastic;
        Scroll.elasticity = 0.1f;
        Scroll.inertia = true;
        Scroll.decelerationRate = 0.135f;
        Scroll.scrollSensitivity = 60f;

        Bottom = R0926ShopUI.Make("Bottom", Frame);
        var bc = S.bg;
        bc.a = 1f;
        R0926ShopUI.Box(Bottom, bc, 0f, true);
        R0926ShopUI.Column(Bottom, S.rowGap, S.side, S.rowGap * 1.5f, S.bottomPad + safeBottom);

        SafeBuild();
    }

    private void SafeBuild()
    {
        try { Build(); }
        catch (Exception e) { Debug.LogWarning("[Shop] " + GetType().Name + " 그리기: " + e); }
        Settle();
    }

    private void Settle()
    {
        if (Bare) return;
        TopBar.gameObject.SetActive(TopBar.childCount > 0);
        bool hasBottom = Bottom.childCount > 0;
        Bottom.gameObject.SetActive(hasBottom);
        var v = Body.GetComponent<VerticalLayoutGroup>();
        int pad = Mathf.RoundToInt(BodyPad);
        v.padding = new RectOffset(pad, pad, Mathf.RoundToInt(S.rowGap), Mathf.RoundToInt(S.gap * 2f + (hasBottom ? 0f : safeBottom + S.bottomPad)));
        if (TitleLabel != null) TitleLabel.text = Title;
        if (RightLabel != null)
        {
            RightLabel.text = Right;
            RightLabel.gameObject.SetActive(!string.IsNullOrEmpty(Right));
        }
    }

    /// <summary>다시 그린다 — 스크롤 자리 · 받아 둔 사진은 그대로</summary>
    public void Rebuild()
    {
        if (Closed || Root == null) return;
        float y = Body != null ? Body.anchoredPosition.y : 0f;
        Clear(Body);
        if (!Bare) { Clear(TopBar); Clear(Bottom); }
        SafeBuild();
        if (Bare || Scroll == null || !Root.gameObject.activeInHierarchy) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(Root);
        float max = Mathf.Max(0f, Body.rect.height - Scroll.viewport.rect.height);
        Scroll.StopMovement();
        Body.anchoredPosition = new Vector2(Body.anchoredPosition.x, Mathf.Clamp(y, 0f, max));
    }

    /// <summary>자식을 모두 지운다 — 같은 프레임의 레이아웃에서 바로 빠지게 먼저 떼어 낸다</summary>
    protected static void Clear(RectTransform rt)
    {
        if (rt == null) return;
        for (int i = rt.childCount - 1; i >= 0; i--)
        {
            var c = rt.GetChild(i).gameObject;
            c.SetActive(false);
            c.transform.SetParent(null, false);
            UnityEngine.Object.Destroy(c);
        }
    }

    internal void SetVisible(bool on)
    {
        if (Root != null && Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
    }

    internal void FireShown(bool first)
    {
        if (Closed) return;
        try { Shown(first); }
        catch (Exception e) { Debug.LogWarning("[Shop] " + GetType().Name + " 보임: " + e.Message); }
    }

    internal void FireFocus(bool on)
    {
        if (Closed) return;
        try { Focus(on); }
        catch (Exception e) { Debug.LogWarning("[Shop] " + GetType().Name + " 돌아옴: " + e.Message); }
    }

    internal void BeginClose()
    {
        if (Closed) return;
        Closed = true;
        if (Host != null) foreach (var c in runs) if (c != null) Host.StopCoroutine(c);
        runs.Clear();
        if (Group != null) Group.blocksRaycasts = false;   // 나가는 동안 눌리지 않게
        try { Closing(); }
        catch (Exception e) { Debug.LogWarning("[Shop] " + GetType().Name + " 닫기: " + e.Message); }
    }

    internal void Destroy()
    {
        if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
        Root = null;
        R0926ShopUI.Release(Textures);
    }

    private void OnBackKey()
    {
        if (Closed || Host == null) return;
        if (Back()) return;
        Host.Remove(this);
    }

    /// <summary>이 화면을 닫는다</summary>
    public void Close() => Host?.Remove(this);

    /// <summary>손가락으로 밀어(끌어) 뒤로 — ‹ 와 같다</summary>
    internal void SwipedBack() => OnBackKey();

    // ── 일 시키기 ───────────────────────────────────────

    /// <summary>되풀이 · 움직임 — 화면을 닫으면 멈춘다</summary>
    public Coroutine Run(IEnumerator routine)
    {
        if (Closed || Host == null || routine == null) return null;
        var c = Host.StartCoroutine(routine);
        if (c != null) runs.Add(c);
        return c;
    }

    /// <summary>서버에 묻기 — 닫힌 뒤 온 대답은 버린다 (always: 닫혀도 done 을 부른다 — 주문처럼 결과를 놓치면 안 되는 것)</summary>
    protected void Get(string path, Action<long, JSONNode> done, bool always = false, int timeout = 15)
    {
        if (Host == null) return;
        Host.StartCoroutine(R0926ShopApi.Get(path, (c, j) => { if (always || !Closed) done?.Invoke(c, j); }, timeout));
    }

    protected void Post(string path, JSONNode body, Action<long, JSONNode> done, bool always = false, int timeout = 15)
    {
        if (Host == null) return;
        Host.StartCoroutine(R0926ShopApi.Post(path, body, (c, j) => { if (always || !Closed) done?.Invoke(c, j); }, timeout));
    }

    /// <summary>사진 칸에 사진 — 자리가 잡힌 뒤 가운데를 잘라 채운다</summary>
    protected void Photo(RawImage img, string url)
    {
        if (img == null || string.IsNullOrEmpty(url)) return;
        Run(PhotoRun(img, url));
    }

    private IEnumerator PhotoRun(RawImage img, string url)
    {
        Texture2D tex = null;
        yield return R0926ShopUI.Load(url, Textures, t => tex = t);
        if (tex == null || img == null) yield break;
        yield return null;
        if (img != null) R0926ShopUI.Cover(img, tex);
    }

    /// <summary>몸통을 부드럽게 굴려 target 의 위를 화면 위에 맞춘다</summary>
    public void ScrollTo(RectTransform target, float margin = 0f)
    {
        if (Scroll == null || target == null || Body == null) return;
        LayoutRebuilder.ForceRebuildLayoutImmediate(Root);
        var corners = new Vector3[4];
        target.GetWorldCorners(corners);
        float topLocal = Body.InverseTransformPoint(corners[1]).y;
        float max = Mathf.Max(0f, Body.rect.height - Scroll.viewport.rect.height);
        float to = Mathf.Clamp(-topLocal - margin, 0f, max);
        Scroll.StopMovement();
        Run(ScrollRun(to));
    }

    private IEnumerator ScrollRun(float to)
    {
        float from = Body.anchoredPosition.y, t = 0f, time = 0.3f;
        while (t < time && Body != null)
        {
            t += Time.unscaledDeltaTime;
            Body.anchoredPosition = new Vector2(Body.anchoredPosition.x, Mathf.Lerp(from, to, R0926ShopUI.EaseOut(t / time)));
            yield return null;
        }
    }

    // ── 자주 쓰는 줄 ────────────────────────────────────

    /// <summary>묶음 제목</summary>
    protected Text Head(Transform parent, string text)
    {
        var t = R0926ShopUI.Label(parent, text, S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        t.name = "Head";
        return t;
    }

    /// <summary>작은 설명 글</summary>
    protected Text Small(Transform parent, string text, Color? color = null)
    {
        return R0926ShopUI.Label(parent, text, S.smallSize, color ?? S.mute, TextAnchor.UpperLeft);
    }

    /// <summary>색 띠 (테이블 · 영업 안 함 · 준비중) — 12-06 대표님 「'지금은 영업 시간이 아니에요 - 예약 주문만 돼요' 이런 안내에 있어서 하단에 여백이 많잖아?
    /// 그런 것들 여백없도록 글자 좀 키우고」: 둥근 바탕 그림(9조각)이 제 높이(약 125)를 레이아웃에 내서 띠가 글보다 컸고, 글은 위에 붙어 아래가 비었다 (위 25px · 아래 40px).
    /// 바탕은 레이아웃에서 빼 띠 높이 = 여백 + 글 · 글자는 키우고 · 글자가 줄 칸 가운데보다 살짝 아래에 그려지니 위 여백을 그만큼 덜고 아래에 더해 가운데로</summary>
    protected RectTransform Band(Transform parent, string text, Color bg, Color fg)
    {
        var rt = R0926ShopUI.Make("Band", parent);
        var back = R0926ShopUI.Make("Back", rt);
        R0926ShopUI.Stretch(back);
        R0926ShopUI.Box(back, bg, S.cardRadius * 0.7f);
        back.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        float pad = S.cardPad * S.bandPadK, ink = S.bandSize * S.bandInkK;
        R0926ShopUI.Column(rt, 0f, S.cardPad, Mathf.Max(0f, pad - ink), pad + ink);
        R0926ShopUI.Label(rt, text, S.bandSize, fg, TextAnchor.MiddleLeft, true, FontStyle.Bold);
        return rt;
    }

    /// <summary>가운데 안내 (불러오는 중 · 못 불러옴) — 다시 하기 단추를 줄 수 있다</summary>
    protected RectTransform Note(Transform parent, string text, string action = null, Action onAction = null)
    {
        var box = R0926ShopUI.Make("Note", parent);
        R0926ShopUI.Column(box, S.gap, 0f, S.gap * 4f, S.gap * 2f, TextAnchor.UpperCenter);
        R0926ShopUI.Label(box, text, S.bodySize, S.mute, TextAnchor.MiddleCenter);
        if (!string.IsNullOrEmpty(action) && onAction != null) R0926ShopUI.Ghost(box, action, S.sub, onAction);
        return box;
    }

    private void BackIcon(RectTransform back)
    {
        if (S.back != null)
        {
            var ic = R0926ShopUI.Make("Icon", back);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 0.5f);
            ic.sizeDelta = new Vector2(S.backSize * 0.42f, S.backSize * 0.42f);
            var img = ic.gameObject.AddComponent<Image>();
            img.sprite = S.back;
            img.color = S.sub;
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (Shade != null) ic.localEulerAngles = new Vector3(0f, 0f, 90f);   // 올라온 시트는 ‹ 대신 아래 꺾쇠 (내려서 닫는다)
            return;
        }
        var t = R0926ShopUI.Label(back, "‹", S.titleSize + 30, S.sub, TextAnchor.MiddleCenter, false);
        R0926ShopUI.Stretch((RectTransform)t.transform);
        if (Shade != null) t.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
    }
}

/// <summary>아래에서 올라온 시트(R0926ShopPage.Rises) — 머리줄을 아래로 끌면 따라 내려오고, 충분히 내리거나 빠르게 내리면 닫힌다. 모자라면 제자리로</summary>
public class R0926ShopRiseDrag : MonoBehaviour, IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    internal R0926ShopPage page;
    [Tooltip("이만큼(시트 높이 비율) 내리면 닫는다")] public float closeAt = 0.22f;
    [Tooltip("이보다 빠르게(캔버스 단위/초) 내리면 조금만 내려도 닫는다")] public float flick = 1800f;
    private float grabY, startY, lastY, lastT, speed;
    private bool dragging, settling;

    private RectTransform Frame => page != null ? page.Frame : null;

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = true;

    public void OnBeginDrag(PointerEventData e)
    {
        dragging = page != null && !page.Closed && page.Rising && !R0926ShopSheet.Locked;
        if (!dragging) return;
        settling = false;
        grabY = lastY = Local(e);
        startY = Frame.anchoredPosition.y;
        lastT = Time.unscaledTime;
        speed = 0f;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!dragging || page.Closed) return;
        float y = Local(e), now = Time.unscaledTime;
        speed = Mathf.Lerp(speed, (y - lastY) / Mathf.Max(0.001f, now - lastT), 0.5f);
        lastY = y;
        lastT = now;
        Put(Mathf.Min(page.FrameRest.y, startY + (y - grabY)));
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!dragging) return;
        dragging = false;
        if (page.Closed) return;
        float down = page.FrameRest.y - Frame.anchoredPosition.y;
        if (down > Frame.rect.height * closeAt || (speed < -flick && down > 40f)) page.Close();
        else settling = true;
    }

    private void Update()
    {
        if (!settling) return;
        if (page == null || page.Closed || Frame == null) { settling = false; return; }
        float y = Mathf.Lerp(Frame.anchoredPosition.y, page.FrameRest.y, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 16f));
        if (Mathf.Abs(y - page.FrameRest.y) < 0.5f) { y = page.FrameRest.y; settling = false; }
        Put(y);
    }

    private void Put(float y)
    {
        Frame.anchoredPosition = new Vector2(page.FrameRest.x, y);
        if (page.Shade != null) page.Shade.alpha = 1f - Mathf.Clamp01((page.FrameRest.y - y) / Mathf.Max(1f, Frame.rect.height));
    }

    private float Local(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(page.Root, e.position, e.pressEventCamera, out var lp);
        return lp.y;
    }
}

/// <summary>가로로 넘기는 사진 칸 — 세로로 끌면 바깥 화면이 구른다. 손을 떼면 가까운 장(빠르게 밀면 다음 장)으로 맞춘다</summary>
public class R0926ShopNestedScroll : ScrollRect
{
    public int pageCount = 1;
    public Action<int> changed;
    private ScrollRect outer;
    private bool toOuter, dragging;
    private int page;

    public int Page => page;

    private ScrollRect Outer
    {
        get
        {
            if (outer == null && transform.parent != null) outer = transform.parent.GetComponentInParent<ScrollRect>();
            return outer;
        }
    }

    public override void OnInitializePotentialDrag(PointerEventData e)
    {
        if (Outer != null) Outer.OnInitializePotentialDrag(e);
        base.OnInitializePotentialDrag(e);
    }

    public override void OnBeginDrag(PointerEventData e)
    {
        toOuter = Mathf.Abs(e.delta.y) > Mathf.Abs(e.delta.x);
        if (toOuter) { if (Outer != null) Outer.OnBeginDrag(e); return; }
        dragging = true;
        base.OnBeginDrag(e);
    }

    public override void OnDrag(PointerEventData e)
    {
        if (toOuter) { if (Outer != null) Outer.OnDrag(e); return; }
        base.OnDrag(e);
    }

    public override void OnEndDrag(PointerEventData e)
    {
        if (toOuter)
        {
            if (Outer != null) Outer.OnEndDrag(e);
            toOuter = false;
            return;
        }
        base.OnEndDrag(e);
        dragging = false;
        int n = Mathf.Max(1, pageCount);
        if (n <= 1) return;
        float pos = horizontalNormalizedPosition * (n - 1);
        int to = Mathf.RoundToInt(pos);
        float v = velocity.x;
        if (v < -400f) to = Mathf.CeilToInt(pos);
        else if (v > 400f) to = Mathf.FloorToInt(pos);
        StopMovement();
        Go(to);
    }

    public override void OnScroll(PointerEventData data)
    {
        if (Outer != null) Outer.OnScroll(data);   // 마우스 휠은 바깥 화면을 굴린다
    }

    public void Go(int p, bool instant = false)
    {
        int n = Mathf.Max(1, pageCount);
        p = Mathf.Clamp(p, 0, n - 1);
        bool moved = p != page;
        page = p;
        if (instant && n > 1) horizontalNormalizedPosition = (float)page / (n - 1);
        if (moved) changed?.Invoke(page);
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (!Application.isPlaying || dragging || toOuter || pageCount <= 1) return;
        float want = (float)page / (pageCount - 1);
        float cur = horizontalNormalizedPosition;
        if (Mathf.Abs(cur - want) < 0.0005f) return;
        horizontalNormalizedPosition = Mathf.Lerp(cur, want, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f));
    }
}
