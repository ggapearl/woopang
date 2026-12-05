using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 도크 칸과 그 칸의 창 — 어느 칸이 열렸는지 · 열린 칸 누름 · 다른 칸으로 바꾸기.
/// 12-03 대표님 「하단탭에서 열려있는 탭이 있는 경우 하단탭에 '닫기' 버튼 말고 해당 창이 열려있는 다는 느낌이 들도록 … 열려있는 부분에 적당히 하이라이트」 —
/// 창이 열려도 칸은 아이콘 · 이름 · 배지 그대로 보이고, 열린 칸은 R0926DockFocus 의 옅은 알약이 강조한다 (여기서 칸마다 「열린 만큼」을 알려 준다 — Shown).
/// 창 쪽 도크 거울의 버튼(예전 X '닫기')은 보이지 않는 누름 자리로 남는다 — 열린 칸을 다시 누르면 그 창이 닫힌다.
/// 열리면 스스로 꺼지는 칸(목록 · 추가 — 버튼의 옛 OnClick)은 도크 안 대역이 같은 아이콘 · 이름을 그 자리에 그린다 (R0926DockFocus).
/// (11-08 ~ 12-01 에는 열린 칸 버튼을 투명하게 감추고 그 자리에 창 쪽 X '닫기'만 보였다.)
/// 열린 칸은 손가락을 받지 않는다 (그 자리는 창 쪽 버튼이 받는다) — 끄지는 않는다 (MessagePanelManager 가 이름으로 버튼을 찾고 배지를 칠한다).
///
/// 창이 열린 채로 도크의 다른 칸을 누르면 — 두 창 모두 움직이지 않고 제자리에서 디졸브 (0.2초): 열려 있던 창은 옅어져 닫히고 새 창은 진해진다.
/// 대표님 11-08 「추가창이 열린 상태에서 -> 목록버튼 터치 … 기존창이 사라지고 해당 창이 발생」
///  + 11-18 H2 「그냥 자연스럽게 페이드인아웃(디졸브) 로 넘어가도록 … (너무 느리거나 잔상이 심하지 않게 / 슬라이드 없이)
///    슬라이드가 안에 조금 남아있어서 그런지 오히려 화면 좀 튀는 듯한 느낌」 — 예전(11-08)엔 새 창이 56 아래에서 올라오고 옛 창은 48 내려갔다.
/// 위에 그려지는 창만 0.2초 내내 바뀌고 아래 창은 위 창이 거의 덮은 동안에만 바뀐다 — 둘이 같이 반투명이면 그 사이로 AR 화면이 비쳐 깜박인다.
/// 뒤 어두운 바탕은 맨 아래 창 것 하나만 깐다 — 두 겹이 되면 바꾸는 동안 화면이 더 어두워졌다 밝아진다 (R0926Closer).
/// 예전엔 새 창이 열린 창 뒤(형제 순서가 아래)에서 올라와 안 보이거나, 위에 겹쳐 열려 닫아도 옛 창이 남았다.
/// '추가'와 '보물찾기' 칸은 추가 창 하나를 나눠 쓴다(보물찾기 = 세 번째 카드 한 장) — 열린 칸은 카드로 가린다 (11-09).
/// 더블탭 정보 창이 떠 있는 동안은 도크 칸이 손가락을 받지 않는다 — 도크 바탕이 받아 아무 일도 없다 (11-16 대표님 「하단 메뉴가 터치되면 안되는데」).
/// 추가 창이 사진 자르기 · AR 미리보기에 가 있는 동안도 같다 (R0926DockKeep.Away · 11-30).
/// 창이 칸을 떠나며 닫히는 동안(열린 칸 다시 누르기 · 끌어 내리기 · 뒤로가기 · 다른 칸으로 바꾸기)은 창이 남은 만큼 강조가 옅어진다 —
/// 12-01 대표님 「창이 사라지고 나서 조금 후에 X표시가 사라진다거나 … 좀 더 빠르게 버튼 바뀌도록」 (예전엔 창이 다 꺼진 뒤에 바뀌었다).
/// 탭 줄 위에서 밀어 고르는 동안(R0926DockFocus.Scrubbing)은 칸 · 창 쪽 버튼 모두 손가락을 받지 않는다 — 놓을 때 처음 누른 칸이 눌리지 않게.
/// </summary>
public class R0926DockSlotSwap : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        public CanvasGroup button;
        public GameObject[] panels;
        [Tooltip("추가 창처럼 두 칸이 한 창을 나눠 쓰면 — 그 창의 카드 넘기기. alone 이면 세 번째 카드 한 장(보물찾기)일 때만 이 칸의 창이 열린 것")]
        public SwipePanelController swipe;
        public bool alone;
        [Tooltip("그 칸 창들의 도크 거울 버튼 (DockMirror0926 바로 아래) — 보이지 않는 누름 자리 (12-03 · 예전엔 X '닫기')")]
        public CanvasGroup[] marks;

        [NonSerialized] public List<R0926Closer> closers;   // 그 칸 창들의 닫기 (처음 볼 때 한 번 모은다)
        [NonSerialized] public HashSet<Button> exits;        // 칸을 떠나는 닫기 — 창들의 도크 X 와 그 X 가 누르는 원래 닫기
        [NonSerialized] public float shown;                  // 창이 보이는 만큼 — 닫힘 0 · 열림 1 · 칸을 떠나며 닫히는 중이면 남은 만큼
        [NonSerialized] public float since;                  // 열린 때 (가장 늦게 열린 칸이 강조를 받는다)
        [NonSerialized] public bool wasOpen;
    }

    [SerializeField] private Slot[] slots;

    private Slot switchTo;       // 다른 창이 열린 채로 누른 칸 — 그 창이 열리면 바꾼다
    private float switchUntil;   // 프로필처럼 받아 온 뒤 열리는 창을 기다리는 끝 (로그인 안내로 안 열리면 그냥 둔다)
    private static R0926DockSlotSwap live;

    /// <summary>하단 탭 옆으로 넘기기(R0926TabPager)가 이웃 탭 버튼을 대신 누르는 동안 — 디졸브 바꾸기로 알아듣지 않는다 (옛 창은 넘기기가 닫는다)</summary>
    public static bool Quiet;

    /// <summary>칸을 눌러 바꾸는 중 (새 창이 열리기를 기다리거나 디졸브 중) — 옆으로 넘기지 않는다</summary>
    public static bool Switching => live != null && live.switchTo != null;

    /// <summary>
    /// 화면의 그 점에 손가락이 닿을 도크 칸(누를 수 있는 칸)이 있는지 — 창의 어두운 바탕이 그 자리만 통과시킨다 (R0926DockPassThrough).
    /// 열린 창 자기 칸은 손가락을 받지 않아 여기 안 든다 — 그 자리는 창 쪽 도크 거울 버튼이 받는다.
    /// </summary>
    public static bool SlotAt(Vector2 screen, Camera cam)
    {
        if (live == null || live.slots == null || !live.isActiveAndEnabled) return false;
        foreach (var s in live.slots)
        {
            var hit = s != null && s.button != null ? s.button.GetComponent<Graphic>() : null;
            if (hit == null || !hit.raycastTarget || !hit.isActiveAndEnabled) continue;
            if (RectTransformUtility.RectangleContainsScreenPoint(hit.rectTransform, screen, cam) && hit.Raycast(screen, cam)) return true;
        }
        return false;
    }

    /// <summary>
    /// 그 칸(도크 버튼)의 창이 보이는 만큼 — 닫혀 있으면 0 · 열려 있으면 1 · 칸을 떠나며 닫히는 중이면 남은 만큼. since = 열린 때.
    /// 열린 칸 강조(R0926DockFocus)가 읽는다
    /// </summary>
    public static float Shown(Transform button, out float since)
    {
        since = 0f;
        if (live == null || live.slots == null || button == null) return 0f;
        foreach (var s in live.slots)
        {
            if (s == null || s.button == null || s.button.transform != button) continue;
            since = s.since;
            return s.shown;
        }
        return 0f;
    }

    /// <summary>도크 칸의 창(목록 · 추가 · 보물찾기 · 메세지 · 프로필)이 하나라도 열려 있는지</summary>
    public static bool AnyOpen
    {
        get
        {
            if (live == null || live.slots == null) return false;
            foreach (var s in live.slots) if (IsOpen(s)) return true;
            return false;
        }
    }

    private void OnDestroy()
    {
        if (live == this) live = null;
    }

    private void Awake()
    {
        live = this;
        if (slots == null) return;
        foreach (var s in slots)
        {
            var b = s != null && s.button != null ? s.button.GetComponent<Button>() : null;
            if (b == null) continue;
            var slot = s;
            b.onClick.AddListener(() => Tapped(slot));
        }
    }

    private void Tapped(Slot to)
    {
        if (Quiet) return;
        switchTo = OthersOpen(to) ? to : null;
        switchUntil = Time.unscaledTime + 2f;
    }

    private void LateUpdate()
    {
        if (slots == null) return;
        if (switchTo != null)
        {
            if (!OthersOpen(switchTo) || Time.unscaledTime > switchUntil) switchTo = null;
            else if (IsOpen(switchTo)) { Switch(switchTo); switchTo = null; }
        }
        bool locked = DoubleTap3D.Shown != null || R0926DockKeep.Away;   // 추가 창이 자르기 · AR 미리보기에 가 있는 동안도 (11-30)
        bool scrub = R0926DockFocus.Scrubbing;   // 탭 줄 위에서 밀어 고르는 중 — 놓을 때 처음 누른 칸이 눌리지 않게 (12-03)
        foreach (var s in slots)
        {
            if (s == null || s.button == null || s.panels == null) continue;
            bool open = IsOpen(s);
            // 창이 칸을 떠나며 닫히는 동안 — 창이 남은 만큼 강조가 옅어진다 (12-01 대표님 「창이 사라지고 나서 조금 후에 X표시가 사라진다거나 …
            //   좀 더 빠르게 버튼 바뀌도록」 — 예전엔 창이 다 꺼진 뒤(시트 약 0.33초 · 바꿀 때 0.2초 · 프로필 0.18초)에야 바뀌었다)
            float left = open ? Left(s) : -1f;
            if (open && !s.wasOpen) s.since = Time.unscaledTime;
            s.wasOpen = open;
            s.shown = !open ? 0f : left >= 0f ? left : 1f;
            // 12-03: 창이 열려도 칸은 그대로 보인다 (아이콘 · 이름 · 배지) — 예전엔 투명하게 감추고 창 쪽 X '닫기'만 보였다
            if (s.button.alpha != 1f) s.button.alpha = 1f;
            if (!s.button.interactable) s.button.interactable = true;
            bool hit = !open && !locked && !scrub;   // 열린 칸 자리는 창 쪽 버튼이 받는다 (다시 누르면 닫힌다) — 맞힘만 끈다
            if (s.button.blocksRaycasts != hit) s.button.blocksRaycasts = hit;
            if (s.marks == null) continue;
            // 창 쪽 버튼은 보이지 않는 누름 자리 — 칸의 모습은 도크가 그린다 (스스로 꺼진 칸은 도크 안 대역이 · R0926DockFocus)
            foreach (var m in s.marks)
            {
                if (m == null) continue;
                if (m.alpha != 0f) m.alpha = 0f;
                if (m.blocksRaycasts == scrub) m.blocksRaycasts = !scrub;
            }
        }
    }

    // 그 칸 창이 칸을 떠나는 닫기(도크 X · 그 X 가 누르는 원래 닫기)로 닫히는 중이면 남아 보이는 만큼 (1 → 0) · 아니면 -1.
    // 같은 칸 다른 창으로 가는 닫기(대화방 ← → 메세지 목록 · 팔로우 ‹ → 프로필 · 팔로우 목록에서 연 프로필 닫기)는 X 그대로
    private static float Left(Slot s)
    {
        if (s.closers == null) Collect(s);
        float left = -1f;
        foreach (var c in s.closers)
        {
            if (c == null || !c.isActiveAndEnabled) continue;
            float v = c.Leaving(out Button then);
            if (v >= 0f && then != null && s.exits.Contains(then)) left = Mathf.Max(left, v);
        }
        return left;
    }

    private static void Collect(Slot s)
    {
        s.closers = new List<R0926Closer>();
        s.exits = new HashSet<Button>();
        foreach (var p in s.panels)
        {
            if (p == null) continue;
            foreach (var c in p.GetComponentsInChildren<R0926Closer>(true))
                if (!s.closers.Contains(c)) s.closers.Add(c);
            var mirror = p.transform.Find("DockMirror0926");
            if (mirror == null) continue;
            for (int i = 0; i < mirror.childCount; i++)
            {
                var b = mirror.GetChild(i).GetComponent<Button>();
                if (b != null) s.exits.Add(b);
            }
            foreach (var x in mirror.GetComponentsInChildren<R0926CloseProxy>(true))
                if (x.Real != null) s.exits.Add(x.Real);
        }
    }

    // 같은 프레임 안 (그리기 전) — 새 창은 올라오지 않고 제자리에 서서 옅게 → 진하게, 열려 있던 창은 그 칸의 닫기(X)를 눌러 준다 (옅어진 뒤).
    // 닫는 로직은 각 창의 원래 닫기 버튼 그대로 (R0926CloseProxy → DissolveClose → 원래 버튼).
    private void Switch(Slot to)
    {
        var olds = new List<GameObject>();
        foreach (var s in slots)
        {
            if (s == null || s == to || s.panels == null || !IsOpen(s)) continue;
            foreach (var p in s.panels)
                if (p != null && p.activeInHierarchy && Array.IndexOf(to.panels, p) < 0 && !olds.Contains(p)) olds.Add(p);   // 같은 창을 나눠 쓰는 칸(추가 ↔ 보물찾기) — 창은 그대로, 카드만 바뀐다 (SwipePanelController)
        }
        var news = new List<GameObject>();
        foreach (var p in to.panels)
            if (p != null && p.activeInHierarchy && !news.Contains(p)) news.Add(p);
        if (olds.Count == 0 || news.Count == 0) return;

        var topOld = Top(olds).transform;
        var topNew = Top(news).transform;
        GameObject bottom = null;   // 뒤 그늘을 깔아 둘 창 — 맨 아래
        foreach (var p in olds) if (bottom == null || R0926Closer.DrawsAbove(bottom.transform, p.transform)) bottom = p;
        foreach (var p in news) if (R0926Closer.DrawsAbove(bottom.transform, p.transform)) bottom = p;

        foreach (var p in news)
        {
            foreach (var r in p.GetComponentsInChildren<R0926SlideIn>()) r.Stand();
            var dim = p == bottom ? R0926Closer.Dim.Keep : R0926Closer.Dim.Hide;
            bool top = R0926Closer.DrawsAbove(p.transform, topOld);
            foreach (var c in Closers(p)) c.DissolveIn(top, dim);
        }
        foreach (var p in olds)
        {
            var mirror = p.transform.Find("DockMirror0926");
            if (mirror == null) continue;
            var dim = p == bottom ? R0926Closer.Dim.Keep : R0926Closer.Dim.Hide;
            bool top = R0926Closer.DrawsAbove(p.transform, topNew);
            foreach (var c in mirror.GetComponentsInChildren<R0926CloseProxy>()) c.Dissolve(top, dim);
        }
    }

    private static GameObject Top(List<GameObject> panels)
    {
        GameObject t = null;
        foreach (var p in panels) if (t == null || R0926Closer.DrawsAbove(p.transform, t.transform)) t = p;
        return t;
    }

    // 창의 도크 거울 X 들이 닫는 시트 · 창 (같은 것은 한 번)
    private static List<R0926Closer> Closers(GameObject panel)
    {
        var list = new List<R0926Closer>();
        var mirror = panel.transform.Find("DockMirror0926");
        if (mirror == null) return list;
        foreach (var c in mirror.GetComponentsInChildren<R0926CloseProxy>(true))
            if (c.Sheet != null && !list.Contains(c.Sheet)) list.Add(c.Sheet);
        return list;
    }

    private bool OthersOpen(Slot except)
    {
        foreach (var s in slots)
            if (s != null && s != except && IsOpen(s)) return true;
        return false;
    }

    private static bool IsOpen(Slot s)
    {
        if (s?.panels == null) return false;
        if (s.swipe != null && s.swipe.AloneShowing != s.alone) return false;
        foreach (var p in s.panels)
            if (p != null && p.activeInHierarchy) return true;
        return false;
    }
}
