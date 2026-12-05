using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 하단 탭 창을 옆으로 밀어 이웃 탭으로 — 11-30 대표님 「하단각 탭에 있어서 발생한 후에 좌우측으로 스와이프하면 해당 하단탭이 이어서 슬라이드로 발생할 수 있도록 …
/// 프로필창이 열린후에 좌측으로 스와이프하면 '메세지' 탭이 열리도록」 · 「우측 끝(프로필) 에서는 더이상 우측스와이프가 작동하지 않도록 하고 (왼쪽으로는 가능)
/// 마찬가지로 '목록'탭이 열려있는 상태에서는 좌측으로 스와이프를 해도 더이상 창이 이동하지 않는거지」.
/// 도크 순서대로 한 줄 — 목록[목록|지도|설정] · 추가[장소|3D모델] · 보물찾기 · 메세지 · 프로필. 창이 손가락을 따라 옆으로 가고 이웃 창이 반대쪽에서 붙어 들어온다.
///  · 목록은 마지막 쪽(설정)에서만, 추가는 첫 장(장소)에서만 이웃 탭으로 — 안쪽은 원래 넘기기(R0926SheetModes · SwipePanelController)가 넘긴다.
///    3D모델 ↔ 보물찾기는 같은 창이라 카드 넘기기가 잇는다 (SwipePanelController)
///  · 이웃 창은 그 칸 버튼의 여는 길 그대로 열고(프로필은 ProfileManager.OpenMine), 다 넘기면 옛 창을 그 원래 닫기 버튼으로 닫는다.
///    도크 칸 바꾸기(R0926DockSlotSwap 디졸브)는 이때 끼지 않는다 (Quiet)
///  · 뒤 그늘은 한 겹 그대로 — 밀려 들어오는 창 그늘은 걷어 두었다가 옛 창이 닫힐 때 넘겨받는다
///  · 프로필은 받아 온 뒤 열린다 — 넘기는 동안 오면 옆에 붙어 들어오고, 다 넘긴 뒤에 오면 그 자리에서 옅게 뜬다 (못 받으면 옛 창이 돌아온다)
///  · 로그인 전엔 메세지 · 프로필 쪽으로 살짝만 끌리고, 손을 떼면 로그인 안내
///  · 메세지 줄 위에서 왼쪽으로 밀기는 예전처럼 '삭제' — 프로필로는 줄 밖(제목 · 빈 곳)에서 민다
///  · 설정 위에 장(개인정보처리방침 · 오픈소스 라이센스)이 떠 있으면 오른쪽 밀기는 그 장의 '뒤로'(R0926PrivacyPage · 11-30), 왼쪽 밀기는 '추가'로 —
///    12-03 대표님 「'설정'탭에서 상세페이지 들어갔을 때도 … 우측에서 좌측으로 스와이프하는 경우에는 '추가'탭으로 이동하도록」.
///    보물찾기 안의 장(주최수칙 · 숨기기 · 보물 정보)도 같다 — 오른쪽은 그 장의 '뒤로'(R0926SubPages), 왼쪽은 '메세지'.
/// </summary>
public class R0926TabPager : MonoBehaviour
{
    public enum Kind { List, Add, Hunt, Message, Profile }

    [Serializable]
    public class Page
    {
        public Kind kind;
        [Tooltip("이웃으로 열 때 누르는 도크 칸 버튼 (여는 로직 그대로) — 프로필은 비워 둔다 (ProfileManager.OpenMine)")]
        public Button open;
        [Tooltip("창 뿌리 — 켜져 있으면 열린 것 (추가 · 보물찾기는 같은 창 — 카드로 가른다)")]
        public GameObject root;
        [Tooltip("옆으로 밀 시트 (끌어 닫기 R0926SwipeDismiss) — 옛 창은 그 원래 닫기 버튼으로 닫는다")]
        public R0926SwipeDismiss sheet;
        [Tooltip("떠 있으면 넘기지 않는 창 (대화방 · 팔로우 목록 · 정보 수정)")]
        public GameObject[] blockers = new GameObject[0];
        [Tooltip("로그인해야 열리는 창 (메세지 · 프로필)")]
        public bool needsLogin;
        [Tooltip("반려동물 인증해야 열리는 창 (추가 · 보물찾기 · 메세지 — R0926PetGate)")]
        public bool needsPet;
    }

    [Tooltip("도크 순서 — 목록 · 추가 · 보물찾기 · 메세지 · 프로필")]
    [SerializeField] private Page[] pages = new Page[0];
    [Tooltip("목록 시트 '목록 | 지도 | 설정' — 마지막 쪽(설정)에서만 '추가'로 넘어가고, '추가'에서 넘어오면 설정 쪽으로 연다")]
    [SerializeField] private R0926SheetModes listModes;
    [Tooltip("추가 창 카드 넘기기 — 첫 장(장소)에서만 '목록'으로 · 보물찾기 한 장인지")]
    [SerializeField] private SwipePanelController cards;

    [Header("움직임 (캔버스 단위 · 초)")]
    [Tooltip("두 창 사이 띄움")]
    [SerializeField] private float gap = 40f;
    [Tooltip("이만큼(화면 폭 비율) 넘기고 놓으면 넘어간다")]
    [SerializeField] private float commitAt = 0.18f;
    [Tooltip("이보다 빠르게 튕기면 짧게 밀어도 넘어간다")]
    [SerializeField] private float flickSpeed = 1400f;
    [Tooltip("손을 뗀 뒤 자리 잡는 빠르기")]
    [SerializeField] private float settleRate = 15f;
    [Tooltip("못 넘어가는 쪽(로그인 전)으로는 이만큼만 끌린다")]
    [SerializeField] private float rubber = 0.3f;
    [Tooltip("다 넘긴 뒤 프로필을 받아 오기를 기다리는 끝 (초) — 넘으면 옛 창이 돌아온다")]
    [SerializeField] private float profileWait = 6f;

    private const float DecidePx = 14f;   // 다른 끌기들(R0926SwipeDismiss · R0926SheetModes · SwipePanelController)과 같은 순간에 방향을 정한다

    private enum Phase { Idle, Pending, Ignored, Dragging, Settling, Waiting, Handoff }

    private Phase phase;
    private Pointer tracked;
    private Vector2 startPos, lastPos;
    private float lastTime, velocity;
    private int cur = -1, next = -1, dir;   // dir +1 = 오른쪽 이웃 (손가락은 왼쪽으로)
    private float offset, target;           // 옛 창을 옆으로 민 만큼 (캔버스 단위 · 오른쪽 +)
    private bool commit, neighborOpen, rubberOnly, profileFailed, rowsUnder;
    private int listModeWas = -1;           // 목록을 설정 쪽으로 열기 전 쪽 — 넘기다 말면 되돌린다
    private int request;                    // 프로필 받기 번호 — 되돌리면 늘려 늦게 온 답을 버린다
    private float waitUntil;
    private ScrollRect scroll, frozen;
    private Canvas root;

    private static R0926TabPager live;
    private static readonly List<RaycastResult> hits = new List<RaycastResult>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => live = null;

    /// <summary>창을 옆으로 넘기는 중 (손가락 · 자리 잡기 · 프로필 기다리기)</summary>
    public static bool Paging => live != null && live.phase >= Phase.Dragging;

    /// <summary>
    /// 옆으로 넘기는 중이면 어느 탭에서 어느 탭으로 얼마나 (0 ~ 1) — 도크의 열린 탭 강조가 넘긴 만큼 따라 움직인다 (R0926DockFocus · 12-03).
    /// 못 넘어가는 쪽(로그인 · 인증 전)으로는 살짝만 끌린 만큼
    /// </summary>
    public static bool Sliding(out Kind from, out Kind to, out float t)
    {
        from = to = Kind.List;
        t = 0f;
        var p = live;
        if (p == null || p.phase < Phase.Dragging || p.cur < 0 || p.next < 0 || p.cur >= p.pages.Length || p.next >= p.pages.Length) return false;
        from = p.pages[p.cur].kind;
        to = p.pages[p.next].kind;
        float step = p.Step;
        t = step > 0f ? Mathf.Clamp01(-p.offset * p.dir / step) : 0f;
        return true;
    }

    /// <summary>
    /// 옆으로 미는 손가락을 이웃 탭 넘기기가 가져가는지 — 목록 '목록|지도|설정' · 추가 카드 넘기기가 방향을 정할 때(14px) 묻는다.
    /// true 면 그쪽은 이 손가락을 놓는다. 넘기는 중이면 늘 true
    /// </summary>
    public static bool Claims(Vector2 d)
    {
        if (live == null || !live.isActiveAndEnabled) return false;
        if (live.phase >= Phase.Dragging) return true;
        return live.phase == Phase.Pending && live.TryTake(d);
    }

    private void Awake()
    {
        live = this;
        var c = GetComponentInParent<Canvas>(true);
        root = c != null ? c.rootCanvas : null;
    }

    private void OnEnable() => live = this;

    private void OnDisable()
    {
        if (phase >= Phase.Dragging) Abandon();
        Unfreeze();
        phase = Phase.Idle;
    }

    private void OnDestroy()
    {
        if (live == this) live = null;
    }

    private void Update()
    {
        if (frozen != null && phase != Phase.Dragging) Unfreeze();
        switch (phase)
        {
            case Phase.Idle: Watch(); break;
            case Phase.Pending:
            case Phase.Ignored:
            case Phase.Dragging: Track(); break;
            case Phase.Settling: Settle(); break;
            case Phase.Waiting: Wait(); break;
            case Phase.Handoff: Handoff(); break;
        }
    }

    // ── 손가락 ──
    private void Watch()
    {
        tracked = null;
        foreach (var d in InputSystem.devices)
            if (d is Pointer p && d.enabled && p.press.wasPressedThisFrame) { tracked = p; break; }
        if (tracked != null) Begin(tracked.position.ReadValue());
    }

    private void Track()
    {
        if (tracked == null || !tracked.added || !tracked.press.isPressed)
        {
            if (phase == Phase.Dragging) Release();
            else phase = Phase.Idle;
            return;
        }
        Vector2 now = tracked.position.ReadValue();
        if (phase == Phase.Pending)
        {
            Vector2 d = now - startPos;
            if (d.magnitude < DecidePx) return;
            if (!TryTake(d)) { phase = Phase.Ignored; return; }
        }
        if (phase != Phase.Dragging) return;
        if (!Open(cur)) { Abandon(); phase = Phase.Ignored; return; }   // 끄는 도중 창이 다른 길(뒤로가기 등)로 닫혔다
        Follow(now);
    }

    private void Begin(Vector2 pos)
    {
        phase = Phase.Ignored;
        cur = Current();
        if (cur < 0) return;
        var sheet = pages[cur].sheet;
        if (sheet == null || !sheet.isActiveAndEnabled || sheet.Busy || Blocked()) return;
        if ((pages[cur].kind == Kind.Add || pages[cur].kind == Kind.Hunt) && cards != null && (cards.locked || cards.EdgeMoving)) return;   // 키보드 위 입력줄이 떠 있다 · 3D모델 ↔ 보물찾기로 넘어가는 중
        if (R0926KeyboardSwipe.Claims(pos) || R0926PhotoStrip.Covers(pos)) return;
        var es = EventSystem.current;
        if (es == null) return;
        hits.Clear();
        es.RaycastAll(new PointerEventData(es) { position = pos }, hits);
        if (hits.Count == 0 || !hits[0].gameObject.transform.IsChildOf(sheet.transform)) return;   // 시트 위가 아니거나 다른 창에 가려짐
        scroll = null;
        rowsUnder = false;
        var handler = ExecuteEvents.GetEventHandler<IDragHandler>(hits[0].gameObject);
        if (handler != null && handler.transform.IsChildOf(sheet.transform))
        {
            var sr = handler.GetComponent<ScrollRect>();
            if (sr == null && handler.GetComponent<SwipeToDeleteHandler>() != null)
            {
                rowsUnder = true;   // 메세지 줄 — 왼쪽으로 밀기는 '삭제' 몫
                sr = handler.GetComponentInParent<ScrollRect>();
            }
            else if (sr == null || sr.horizontal) return;   // 지도 · 슬라이더 · 입력창 · 가로 목록 — 그쪽 끌기
            scroll = sr;
        }
        startPos = pos;
        phase = Phase.Pending;
    }

    private bool TryTake(Vector2 d)
    {
        if (d.magnitude < DecidePx || Mathf.Abs(d.x) < Mathf.Abs(d.y) * 1.3f) return false;
        int to = d.x < 0f ? 1 : -1;   // 손가락이 왼쪽으로 → 오른쪽 이웃이 들어온다
        if (!Wants(to) || Blocked()) return false;
        StartDrag(to);
        return true;
    }

    private void StartDrag(int to)
    {
        dir = to;
        next = cur + to;
        phase = Phase.Dragging;
        if (tracked != null) startPos = tracked.position.ReadValue();   // 여기서부터 따라간다 (판단 거리만큼 튀지 않게)
        lastPos = startPos;
        lastTime = Time.unscaledTime;
        velocity = offset = 0f;
        commit = neighborOpen = rubberOnly = profileFailed = false;
        listModeWas = -1;
        pages[cur].sheet.HoldClicks();   // 손을 뗄 때 밑에 있던 버튼이 눌리지 않게
        if (scroll != null) { frozen = scroll; frozen.enabled = false; }
        OpenNeighbor();
    }

    private void Follow(Vector2 now)
    {
        float scale = root != null ? root.scaleFactor : 1f;
        float step = Step;
        float x = (now.x - startPos.x) / scale;
        x = dir > 0 ? Mathf.Clamp(x, -step, 0f) : Mathf.Clamp(x, 0f, step);   // 넘기는 쪽으로만
        if (rubberOnly) x *= rubber;
        float dt = Time.unscaledTime - lastTime;
        if (dt > 0.0001f) velocity = Mathf.Lerp(velocity, (now.x - lastPos.x) / scale / dt, 0.5f);
        lastPos = now;
        lastTime = Time.unscaledTime;
        offset = x;
        Place();
    }

    private void Release()
    {
        float step = Step;
        float p = -offset * dir / step;              // 넘어간 만큼 (0 ~ 1)
        if (rubberOnly && rubber > 0f) p /= rubber;  // 살짝만 끌렸어도 손가락은 그만큼 갔다
        float toward = -velocity * dir;              // 넘기는 쪽 빠르기 (+)
        bool go = toward > -flickSpeed && (p > commitAt || toward > flickSpeed);
        if (rubberOnly)
        {
            if (go && pages[next].needsLogin && !LoggedIn && LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            else if (go && pages[next].needsPet && !R0926PetGate.Allowed) R0926PetGate.Prompt(R0926PetGate.Reason.Blocked);   // 인증 전 — 넘어가지 않고 안내만
            go = false;
        }
        if (profileFailed) go = false;
        commit = go;
        if (!commit)
        {
            request++;   // 받는 중이던 프로필은 와도 열지 않는다
            pages[cur].sheet.ReleaseClicks();
        }
        target = commit ? -dir * step : 0f;
        phase = Phase.Settling;
    }

    // ── 이웃 창 ──
    private void OpenNeighbor()
    {
        var n = pages[next];
        if (n.needsLogin && !LoggedIn) { rubberOnly = true; return; }
        if (n.needsPet && !R0926PetGate.Allowed) { rubberOnly = true; return; }
        if (n.kind == Kind.Profile)
        {
            int req = ++request;
            var pm = ProfileManager.Instance;
            if (pm == null || !pm.OpenMine(() => req == request, ok => ProfileShown(req, ok))) rubberOnly = true;
            return;
        }
        if (n.open == null) { rubberOnly = true; return; }
        if (n.kind == Kind.List && listModes != null)
        {
            listModeWas = listModes.Current;
            listModes.Show(listModes.Last);   // 줄이 이어지게 — '추가' 옆은 설정 쪽
        }
        R0926DockSlotSwap.Quiet = true;
        try { n.open.onClick.Invoke(); }
        finally { R0926DockSlotSwap.Quiet = false; }
        if (!Open(cur)) { neighborOpen = Open(next); Abandon(); phase = Phase.Ignored; return; }   // 여는 길이 옛 창을 닫았다 — 그냥 바뀐 것으로
        if (!Open(next)) { rubberOnly = true; return; }   // 안 열렸다 (로그인 안내 등)
        Arrive();
    }

    // 이웃 창이 열렸다 — 아래에서 올라오거나 옅게 뜨지 않고 옆에 붙는다 · 그늘은 옛 창 것 한 겹
    private void Arrive()
    {
        var n = pages[next];
        foreach (var s in n.root.GetComponentsInChildren<R0926SlideIn>()) s.Stand();
        var fade = n.root.GetComponent<R0926FadePanel>();
        if (fade != null) fade.Stand();
        if (n.sheet != null) n.sheet.HideDim(true);
        neighborOpen = true;
        Place();
    }

    private void ProfileShown(int req, bool ok)
    {
        if (req != request) return;   // 되돌렸다 — 열지 않았다
        if (!ok)
        {
            profileFailed = true;
            if (phase == Phase.Waiting) GoBack();
            return;
        }
        if (phase == Phase.Waiting)
        {
            // 다 넘긴 뒤에 왔다 — 제자리에서 옅게 뜬다. 그동안 그늘은 화면 밖 옛 창 것
            neighborOpen = true;
            if (pages[next].sheet != null) pages[next].sheet.HideDim(true);
            phase = Phase.Handoff;
            return;
        }
        if (phase == Phase.Dragging || phase == Phase.Settling) Arrive();
    }

    // ── 손을 뗀 뒤 ──
    private void Settle()
    {
        if (!Open(cur) || (neighborOpen && !Open(next))) { Abandon(); return; }   // 그새 다른 길로 닫혔다
        offset = Mathf.Lerp(offset, target, 1f - Mathf.Exp(-settleRate * Time.unscaledDeltaTime));
        if (Mathf.Abs(offset - target) < 1.5f) offset = target;
        Place();
        if (offset != target) return;
        if (!commit) Cancel();
        else if (neighborOpen) Finish();
        else
        {
            phase = Phase.Waiting;   // 프로필을 아직 받는 중
            waitUntil = Time.unscaledTime + profileWait;
        }
    }

    private void Wait()
    {
        if (!Open(cur) || OtherOpened()) { Abandon(); return; }
        if (Time.unscaledTime >= waitUntil) GoBack();
    }

    private void Handoff()
    {
        if (!Open(cur) || !Open(next)) { Abandon(); return; }
        var fade = pages[next].root.GetComponent<R0926FadePanel>();
        if (fade != null && fade.Opening) return;
        Finish();
    }

    // 넘어가지 못한다 — 옛 창이 제자리로 돌아온다
    private void GoBack()
    {
        request++;
        commit = false;
        target = 0f;
        pages[cur].sheet.ReleaseClicks();
        phase = Phase.Settling;
    }

    // 다 넘어왔다 — 새 창이 그늘을 넘겨받고, 옛 창은 원래 닫기 버튼으로 닫는다 (화면 밖이라 그냥)
    private void Finish()
    {
        var s = pages[next].sheet;
        if (s != null) { s.HideDim(false); s.SlideX(0f); }
        CloseQuiet(cur);
        End();
    }

    // 넘기다 말았다 — 미리 연 이웃 창을 닫고 옛 창은 제자리
    private void Cancel()
    {
        if (neighborOpen) CloseQuiet(next);
        if (listModeWas >= 0 && listModes != null) listModes.Show(listModeWas);
        pages[cur].sheet.SlideX(0f);
        End();
    }

    // 그새 창이 다른 길로 닫혔다 — 남은 창을 제자리로
    private void Abandon()
    {
        if (cur >= 0 && pages[cur].sheet != null) { pages[cur].sheet.SlideX(0f); pages[cur].sheet.ReleaseClicks(); }
        if (next >= 0 && pages[next].sheet != null) { pages[next].sheet.SlideX(0f); pages[next].sheet.HideDim(false); }
        End();
    }

    private void CloseQuiet(int i)
    {
        if (!Open(i)) return;
        var p = pages[i];
        var s = p.sheet;
        if (s != null) s.HideDim(true);   // 그늘이 한 프레임도 두 겹이 되지 않게
        var b = s != null ? s.CloseButton : null;
        R0926DockSlotSwap.Quiet = true;
        try
        {
            if (b != null) b.onClick.Invoke();
            else p.root.SetActive(false);
        }
        finally { R0926DockSlotSwap.Quiet = false; }
    }

    private void End()
    {
        request++;
        phase = Phase.Idle;
        cur = next = -1;
        dir = 0;
        offset = target = 0f;
        commit = neighborOpen = rubberOnly = profileFailed = rowsUnder = false;
        listModeWas = -1;
        scroll = null;
    }

    // ── 자리 ──
    private float Step => (root != null ? ((RectTransform)root.transform).rect.width : 1440f) + gap;

    private void Place()
    {
        if (cur >= 0 && pages[cur].sheet != null) pages[cur].sheet.SlideX(offset);
        if (neighborOpen && pages[next].sheet != null) pages[next].sheet.SlideX(offset + dir * Step);
    }

    private void Unfreeze()
    {
        if (frozen != null) frozen.enabled = true;
        frozen = null;
    }

    // ── 고르기 ──
    // 지금 넘길 수 있는 창 하나 (없거나 둘이면 -1)
    private int Current()
    {
        int found = -1;
        for (int i = 0; i < pages.Length; i++)
        {
            if (!Open(i)) continue;
            var p = pages[i];
            if (p.blockers != null)
                foreach (var b in p.blockers)
                    if (b != null && b.activeInHierarchy) return -1;
            if (p.kind == Kind.Profile && (ProfileManager.Instance == null || !ProfileManager.Instance.ShowingMineTab)) return -1;   // 다른 사람 프로필 · 팔로우 목록이나 대화방에서 연 프로필
            if (found >= 0) return -1;
            found = i;
        }
        return found;
    }

    // 그 칸의 창이 열려 있다 — 추가 · 보물찾기는 같은 창을 카드로 가른다
    private bool Open(int i)
    {
        if (pages == null || i < 0 || i >= pages.Length) return false;
        var p = pages[i];
        if (p == null || p.root == null || !p.root.activeInHierarchy) return false;
        if (p.kind == Kind.Add) return cards == null || !cards.AloneShowing;
        if (p.kind == Kind.Hunt) return cards != null && cards.AloneShowing;
        return true;
    }

    // to 쪽(+1 오른쪽 · -1 왼쪽) 이웃 탭으로 넘길 수 있나 — 안쪽 쪽 · 카드가 남아 있으면 그쪽 넘기기 몫
    private bool Wants(int to)
    {
        int n = cur + to;
        if (cur < 0 || n < 0 || n >= pages.Length || pages[n] == null || pages[n].root == null) return false;
        if (rowsUnder && to > 0) return false;   // 메세지 줄 위 왼쪽 밀기 = 삭제
        if (to < 0 && pages[cur].root != null && R0926SubPages.ShowingIn(pages[cur].root.transform)) return false;   // 창 안의 아래 쪽(프로필 › 보물찾기 등) 위 오른쪽 밀기 — 그 쪽의 뒤로
        switch (pages[cur].kind)
        {
            case Kind.List: return R0926PrivacyPage.Showing ? to > 0 : (to < 0 || listModes == null || listModes.Current == listModes.Last);   // 설정 위에 장이 떠 있으면 왼쪽 밀기만 '추가'로 (오른쪽은 장의 뒤로)
            case Kind.Add: return to < 0 && (cards == null || cards.GetCurrentPanel() == 0);
            case Kind.Hunt: return to > 0;
        }
        return true;
    }

    // 넘기는 두 창 말고 다른 탭 창이 열렸다 (도크 칸을 눌렀다)
    private bool OtherOpened()
    {
        for (int i = 0; i < pages.Length; i++)
        {
            if (i == cur || i == next || pages[i] == null || pages[i].root == null) continue;
            if (pages[i].root == pages[cur].root || pages[i].root == pages[next].root) continue;
            if (pages[i].root.activeInHierarchy) return true;
        }
        return false;
    }

    // 다른 손가락 일 · 떠 있는 것 — 넘기지 않는다
    private static bool Blocked() =>
        R0926DockSlotSwap.Switching || SwipeToDeleteHandler.AnyOpen || R0926SwipeDismiss.AnyDragging || R0926PhotoReorder.Holding
        || R0926HuntCard.Reviewing || DoubleTap3D.Shown != null || R0926DockKeep.Away;

    private static bool LoggedIn => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn;
}
