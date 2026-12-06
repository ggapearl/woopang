using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 진행 중 주문 — 어디서든 보이는 주문 알약(OrderPill0926 · B9)과 상태가 바뀔 때 할 일(준비 완료 → 진동벨 B10).
/// 진행 중 주문이 있을 때만, 앱을 보는 동안만 서버에 묻는다 (pollEvery). 없으면 묻지 않는다 — 주문하거나 가게 알림이 올 때 다시 본다.
/// 앱이 꺼졌다 켜져도 이어 보도록 「진행 중일 수 있는 시각」을 기기에 남긴다 (shop_orders_active_until).
/// Redesign0926 적용이 Shop0926 에 붙이고 알약을 잇는다 — 비어 있으면 이름(OrderPill0926)으로 찾는다.
/// </summary>
public class R0926ShopOrders : MonoBehaviour
{
    public static R0926ShopOrders I { get; private set; }

    /// <summary>주문 하나가 바뀌었다 (서버 대답 그대로 · 같은 내용이면 부르지 않는다)</summary>
    public static event Action<JSONNode> OrderChanged;
    /// <summary>진행 중 주문 목록이 바뀌었다 (알약 · 프로필)</summary>
    public static event Action Changed;

    private const string ActiveKey = "shop_orders_active_until";
    private const double ActiveHours = 3;

    private static readonly Dictionary<string, JSONNode> known = new Dictionary<string, JSONNode>();
    private static readonly Dictionary<string, string> seen = new Dictionary<string, string>();
    private static readonly Dictionary<string, float> rungAt = new Dictionary<string, float>();
    private static bool poked;

    [Header("주문 알약 (노치 아래 · 하늘 칩 자리)")]
    public RectTransform pill;
    public Image pillBg;
    public Text pillText;
    public CanvasGroup pillGroup;
    [Tooltip("이것들이 떠 있는 동안 알약은 숨는다 — 확대/축소 표시 · 장소 상세(FullScreenPanel)")]
    public GameObject[] hideWhen;
    [Tooltip("알약이 나타나고 사라지는 시간(초)")]
    public float pillFade = 0.25f;

    private FirstTimeGuide guide;
    private JSONNode pillOrder;
    private bool refreshing;
    private float lastRefresh = -99f;

    private static R0926ShopStyle S => R0926ShopStyle.I;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        I = null;
        OrderChanged = null;
        Changed = null;
        known.Clear();
        seen.Clear();
        rungAt.Clear();
        poked = false;
    }

    // ============================================================
    // 밖에서 부르는 것
    // ============================================================

    /// <summary>서버가 준 주문 하나를 안다 — 주문 넣기 · 결제 확인 · 주문 상태 화면이 부른다</summary>
    public static void Track(JSONNode o)
    {
        if (o == null || !R0926ShopApi.Obj(o)) return;
        string no = R0926ShopApi.Str(o["no"]);
        if (string.IsNullOrEmpty(no)) return;
        known.TryGetValue(no, out var prev);
        string text = o.ToString();
        bool same = seen.TryGetValue(no, out var before) && before == text;
        known[no] = o;
        seen[no] = text;
        if (Open(o)) MarkActive();
        if (same) return;
        Transition(prev, o);
        try { OrderChanged?.Invoke(o); }
        catch (Exception e) { Debug.LogWarning("[Shop] 주문 바뀜: " + e.Message); }
        try { Changed?.Invoke(); }
        catch (Exception e) { Debug.LogWarning("[Shop] 주문 목록: " + e.Message); }
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 대답 글로 주문 하나를 안다 (에디터 쪽은 JSONNode 타입 이름을 쓰지 못한다)</summary>
    public static void EditorTrack(string json) => Track(JSON.Parse(json));
#endif

    /// <summary>주문했거나 가게 알림이 왔다 — 곧 다시 묻는다</summary>
    public static void Poke()
    {
        poked = true;
        MarkActive();
    }

    /// <summary>내 주문인가 (알고 있는 것 중에서)</summary>
    public static bool IsMine(string no) => !string.IsNullOrEmpty(no) && known.ContainsKey(no);

    /// <summary>진행 중 주문 (결제 기다림 · 확인 기다림 · 만드는 중 · 준비 완료)</summary>
    public static List<JSONNode> Active
    {
        get
        {
            var list = new List<JSONNode>();
            foreach (var o in known.Values) if (Open(o)) list.Add(o);
            return list;
        }
    }

    /// <summary>지금 서버에 묻는다 — done(성공)</summary>
    public static void Refresh(Action<bool> done = null)
    {
        if (I == null || !R0926ShopApi.LoggedIn) { done?.Invoke(false); return; }
        I.StartCoroutine(I.Fetch(done));
    }

    public static bool Open(JSONNode o)
    {
        switch (R0926ShopApi.Str(o["status"]))
        {
            case "created":
            case "paid":
            case "accepted":
            case "ready": return true;
            default: return false;
        }
    }

    private static void MarkActive()
    {
        try { PlayerPrefs.SetString(ActiveKey, DateTime.UtcNow.AddHours(ActiveHours).ToString("o")); }
        catch (Exception) { }
    }

    private static bool MaybeActive
    {
        get
        {
            foreach (var o in known.Values) if (Open(o)) return true;
            string s = PlayerPrefs.GetString(ActiveKey, "");
            return !string.IsNullOrEmpty(s) && DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && t > DateTime.UtcNow;
        }
    }

    // ============================================================
    // 상태가 바뀔 때
    // ============================================================

    private static void Transition(JSONNode prev, JSONNode o)
    {
        string st = R0926ShopApi.Str(o["status"]);
        string was = prev != null ? R0926ShopApi.Str(prev["status"]) : null;
        string no = R0926ShopApi.Str(o["no"]);
        string call = R0926ShopApi.Str(o["call_no"]);
        bool table = R0926ShopApi.Str(o["how"]) == "table";

        if (st == "ready")
        {
            int calls = o["calls"].AsInt, before = prev != null ? prev["calls"].AsInt : 0;
            bool fresh = was != "ready" && (prev != null || Recent(o["ready_at"], S.bellAgainAfter));
            bool again = was == "ready" && calls > before;
            if (!fresh && !again) return;
            if (table) { R0926ShopApi.Info(string.Format(L("{0} 곧 가져다 드려요", "{0} On its way to you", "{0} まもなくお持ちします", "{0} 马上为您送到", "{0} Ya va en camino"), call)); return; }
            Ring(no, o);
            return;
        }
        if (prev == null) return;   // 처음 알게 된 주문 — 지난 일은 알리지 않는다
        if (st == was) return;
        switch (st)
        {
            case "accepted":
                R0926ShopApi.Info(string.Format(L("{0} 사장님이 주문을 받았어요", "{0} The owner accepted your order", "{0} 店主が注文を受け付けました", "{0} 店主已接单", "{0} El dueño aceptó tu pedido"), call));
                break;
            case "rejected":
            case "expired":
                string why = R0926ShopApi.Str(o["reject_reason"]);
                R0926ShopApi.Toast(string.Format(L("{0} 주문이 취소됐어요", "{0} Your order was canceled", "{0} 注文がキャンセルされました", "{0} 订单已取消", "{0} Tu pedido fue cancelado"), call) + (string.IsNullOrEmpty(why) ? "" : " — " + why));
                R0926ShopBell.StopFor(no);
                break;
            case "done":
            case "canceled":
                R0926ShopBell.StopFor(no);
                break;
        }
    }

    private static bool Recent(JSONNode iso, float seconds)
    {
        var t = R0926ShopApi.Time(R0926ShopApi.Str(iso));
        return t.HasValue && (DateTime.Now - t.Value).TotalSeconds < seconds;
    }

    private static void Ring(string no, JSONNode o)
    {
        float now = Time.realtimeSinceStartup;
        if (rungAt.TryGetValue(no, out var at) && now - at < 20f) return;   // 알림과 다시 묻기가 같이 와도 한 번
        rungAt[no] = now;
        R0926ShopBell.Ring(o);
    }

    /// <summary>진동벨을 잠깐 멈췄다 — bellAgainAfter 뒤에 다시 울린다</summary>
    public static void Snoozed(string no)
    {
        if (!string.IsNullOrEmpty(no)) rungAt[no] = Time.realtimeSinceStartup;
    }

    // ============================================================
    // 사는 동안
    // ============================================================

    private void Awake()
    {
        if (I == null) I = this;
        AutoConnect();
        if (pill != null) pill.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private void OnEnable()
    {
        Changed += RefreshPill;
        refreshing = false;   // 꺼질 때 멈춘 묻기는 끝난 것으로
        StartCoroutine(Loop());
    }

    private void OnDisable() => Changed -= RefreshPill;

    private void OnApplicationFocus(bool focus)
    {
        if (focus && MaybeActive) poked = true;
    }

    private void AutoConnect()
    {
        if (pill == null)
        {
            var canvas = GetComponentInParent<Canvas>();
            var root = canvas != null ? canvas.rootCanvas.transform : null;
            if (root != null)
                foreach (var t in root.GetComponentsInChildren<RectTransform>(true))
                    if (t.name == "OrderPill0926") { pill = t; break; }
        }
        if (pill == null) return;
        if (pillBg == null) pillBg = pill.GetComponent<Image>();
        if (pillText == null) pillText = pill.GetComponentInChildren<Text>(true);
        if (pillGroup == null) pillGroup = pill.GetComponent<CanvasGroup>();
        var b = pill.GetComponent<Button>();
        if (b != null)
        {
            b.onClick.RemoveListener(OnPill);
            b.onClick.AddListener(OnPill);
        }
    }

    private IEnumerator Loop()
    {
        // 앱이 켜질 때 — 진행 중일 수 있으면 로그인이 돌아오기를 조금 기다렸다 한 번 묻는다
        float until = Time.realtimeSinceStartup + 10f;
        while (!R0926ShopApi.LoggedIn && Time.realtimeSinceStartup < until) yield return null;
        if (MaybeActive) poked = true;
        while (true)
        {
            yield return null;
            if (!Application.isFocused || refreshing || !R0926ShopApi.LoggedIn) continue;
            bool active = false;
            foreach (var o in known.Values) if (Open(o)) { active = true; break; }
            float every = active ? S.pollEvery : S.idlePollEvery;
            bool due = poked || (every > 0f && Time.realtimeSinceStartup - lastRefresh >= every);
            if (!due) { AgainBell(); continue; }
            poked = false;
            yield return Fetch(null);
        }
    }

    private IEnumerator Fetch(Action<bool> done)
    {
        if (refreshing)
        {
            float wait = Time.realtimeSinceStartup + 20f;
            while (refreshing && Time.realtimeSinceStartup < wait) yield return null;
            done?.Invoke(!refreshing);
            yield break;
        }
        refreshing = true;
        lastRefresh = Time.realtimeSinceStartup;
        long code = 0;
        JSONNode j = null;
        yield return R0926ShopApi.Get("/api/shop/orders/mine", (c, r) => { code = c; j = r; });
        refreshing = false;
        lastRefresh = Time.realtimeSinceStartup;
        if (!R0926ShopApi.Ok(code, j))
        {
            // 준비중 · 로그인 없음 — 더 묻지 않는다 (알림이 오거나 주문하면 다시)
            if (R0926ShopApi.Preparing(code, j) || code == 401) PlayerPrefs.DeleteKey(ActiveKey);
            done?.Invoke(false);
            yield break;
        }
        foreach (JSONNode o in R0926ShopApi.Arr(j["recent"])) Track(o);
        if (R0926ShopApi.Arr(j["active"]).Count == 0) PlayerPrefs.DeleteKey(ActiveKey);
        RefreshPill();
        done?.Invoke(true);
    }

    /// <summary>준비 완료인데 「받았어요」가 없다 — bellAgainAfter 마다 다시 울린다</summary>
    private void AgainBell()
    {
        if (R0926ShopBell.Showing) return;
        float now = Time.realtimeSinceStartup;
        foreach (var o in known.Values)
        {
            if (R0926ShopApi.Str(o["status"]) != "ready" || R0926ShopApi.Str(o["how"]) == "table") continue;
            string no = R0926ShopApi.Str(o["no"]);
            if (!rungAt.TryGetValue(no, out var at)) continue;   // 앱이 켜지기 전에 준비된 주문은 알약으로만
            if (now - at < S.bellAgainAfter) continue;
            Ring(no, o);
            return;
        }
    }

    // ============================================================
    // 주문 알약
    // ============================================================

    private static int Rank(JSONNode o)
    {
        switch (R0926ShopApi.Str(o["status"]))
        {
            case "ready": return 4;
            case "accepted": return 3;
            case "paid": return 2;
            case "created": return string.IsNullOrEmpty(R0926ShopApi.Str(o["pay_url"])) ? 0 : 1;
            default: return 0;
        }
    }

    private void RefreshPill()
    {
        JSONNode best = null;
        int bestRank = 0;
        foreach (var o in known.Values)
        {
            int r = Rank(o);
            if (r > bestRank) { best = o; bestRank = r; }
        }
        pillOrder = best;
        if (pill == null || pillText == null || best == null) return;
        bool ready = R0926ShopApi.Str(best["status"]) == "ready";
        pillText.font = S.font != null ? S.font : pillText.font;
        pillText.fontSize = S.orderPillFont;
        pillText.text = R0926ShopApi.Str(best["call_no"]) + " " + Short(best) + " ›";
        pillText.color = ready ? Color.white : S.ink;
        if (pillBg != null) pillBg.color = ready ? S.pink : S.violet;
        pill.sizeDelta = new Vector2(Mathf.Ceil(pillText.preferredWidth) + S.orderPillPad * 2f, S.orderPillH);
    }

    private static string Short(JSONNode o)
    {
        switch (R0926ShopApi.Str(o["status"]))
        {
            case "created": return L("결제 기다리는 중", "Awaiting payment", "お支払い待ち", "等待付款", "Esperando pago");
            case "paid": return L("확인 기다리는 중", "Awaiting confirmation", "確認待ち", "等待确认", "Esperando confirmación");
            case "accepted":
                string eta = R0926ShopApi.Hm(R0926ShopApi.Str(o["ready_eta"]));
                return string.IsNullOrEmpty(eta)
                    ? L("만드는 중", "Preparing", "調理中", "制作中", "Preparando")
                    : string.Format(L("만드는 중 · {0}쯤", "Preparing · ~{0}", "調理中 · {0}頃", "制作中 · 约{0}", "Preparando · ~{0}"), eta);
            case "ready": return R0926ShopApi.Str(o["how"]) == "table"
                    ? L("곧 가져다 드려요", "On its way", "まもなくお持ちします", "马上送到", "En camino")
                    : L("다 됐어요", "Ready", "できあがりました", "已做好", "Listo");
            default: return "";
        }
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    private bool PillHidden()
    {
        if (pillOrder == null) return true;
        if (R0926ShopSheet.Showing || R0926StatusPill.AnyShowing || BootOverlay.Showing) return true;
        if (guide == null) guide = FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
        if (guide != null && guide.Showing) return true;
        if (hideWhen != null) foreach (var g in hideWhen) if (g != null && g.activeInHierarchy) return true;
        return false;
    }

    private void LateUpdate()
    {
        if (pill == null) return;
        bool show = !PillHidden();
        if (pillGroup == null)
        {
            if (pill.gameObject.activeSelf != show) pill.gameObject.SetActive(show);
            return;
        }
        if (show && !pill.gameObject.activeSelf)
        {
            RefreshPill();
            pillGroup.alpha = 0f;
            pill.gameObject.SetActive(true);
        }
        if (!pill.gameObject.activeSelf) return;
        float step = pillFade > 0f ? Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / pillFade : 1f;
        pillGroup.alpha = Mathf.MoveTowards(pillGroup.alpha, show ? 1f : 0f, step);
        pillGroup.blocksRaycasts = pillGroup.interactable = show;
        if (!show && pillGroup.alpha <= 0f) pill.gameObject.SetActive(false);
    }

    private void OnPill()
    {
        if (pillOrder == null || R0926ShopSheet.I == null) return;
        R0926ShopOrderPage.Show(R0926ShopSheet.I, pillOrder);
    }
}
