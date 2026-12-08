using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 가게로 들어오는 길 — 결제창에서 돌아오기(woopang://pay) · 계산대 · 테이블 QR(woopang://table) · 직원 초대 QR(woopang://staff — 12-07) · 가게 알림(msg_type shop_*).
/// 돌아온 주소는 믿지 않는다 — 결제 화면 · 주문 상태가 서버에 다시 묻는다.
/// 안드로이드는 마지막 딥링크가 Application.absoluteURL 에 남아 있어 같은 주소를 10초 안에 두 번 받지 않는다 (R0926HuntPush 와 같은 방식).
/// </summary>
public class R0926ShopLinks : MonoBehaviour
{
    /// <summary>결제창이 앱으로 돌아왔다 — (order · prepaid, 번호)</summary>
    public static event Action<string, string> PayReturned;
    /// <summary>아이폰 결제 시트를 그냥 닫았다 (돌아온 주소 없이)</summary>
    public static event Action WebClosed;

    private static R0926ShopLinks instance;
    private static string lastKey;
    private static float lastAt = -99f;
    private static string pendingTable, pendingOrder, pendingPurchase, pendingOwner, pendingStaff, pendingRoom, pendingOrderShop;

    private FirstTimeGuide guide;
    private float readySince = -1f;
    private bool running;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        PayReturned = null;
        WebClosed = null;
        instance = null;
        lastKey = pendingTable = pendingOrder = pendingPurchase = pendingOwner = pendingStaff = pendingRoom = pendingOrderShop = null;
        lastAt = -99f;
    }

    private void Awake()
    {
        if (instance == null) instance = this;
    }

    private void OnEnable()
    {
        Application.deepLinkActivated += OnLink;
        R0926Web.Returned += OnWebReturned;
    }

    private void OnDisable()
    {
        Application.deepLinkActivated -= OnLink;
        R0926Web.Returned -= OnWebReturned;
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private void Start() => OnLink(Application.absoluteURL);

    private static void OnWebReturned(string url)
    {
        if (string.IsNullOrEmpty(url)) { WebClosed?.Invoke(); return; }
        OnLink(url);
    }

    // ============================================================
    // 딥링크
    // ============================================================

    public static void OnLink(string url)
    {
        if (string.IsNullOrEmpty(url)) return;
        bool pay = url.StartsWith("woopang://pay", StringComparison.OrdinalIgnoreCase);
        bool table = url.StartsWith("woopang://table", StringComparison.OrdinalIgnoreCase);
        bool staff = url.StartsWith("woopang://staff", StringComparison.OrdinalIgnoreCase);
        if (!pay && !table && !staff) return;
        if (url == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return;
        lastKey = url;
        lastAt = Time.realtimeSinceStartup;
        var q = Query(url);

        if (table)
        {
            q.TryGetValue("t", out var t);
            if (!string.IsNullOrEmpty(t)) pendingTable = t;
            return;
        }
        // 직원 초대 QR (woopang.com/staff/<코드> 의 「우팡 앱에서 열기」) — 로그인된 채 사장님 웹 /shop/join 이 가입하고 주문 화면으로 (12-07 대표님 「사장 권한 자체를 공유 … '직원' 으로」)
        if (staff)
        {
            q.TryGetValue("c", out var c);
            string code = "";
            foreach (char ch in (c ?? "").ToUpperInvariant()) if ((ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9')) code += ch;
            if (code.Length == 8) pendingStaff = code;
            return;
        }

        string kind = q.ContainsKey("order") ? "order" : (q.ContainsKey("prepaid") ? "prepaid" : null);
        if (kind == null) return;
        string no = q[kind];
        if (string.IsNullOrEmpty(no)) return;
        var sheet = R0926ShopSheet.I;
        bool waiting = sheet != null && sheet.Find<R0926ShopPayPage>() != null;
        if (waiting) { PayReturned?.Invoke(kind, no); return; }
        // 결제하는 사이 앱이 꺼졌다 — 결제 화면 없이 돌아왔으면 그 건을 연다 (서버가 상태를 알려 준다)
        if (kind == "order") pendingOrder = no;
        else pendingPurchase = no;
        R0926ShopOrders.Poke();
    }

    private static Dictionary<string, string> Query(string url)
    {
        var d = new Dictionary<string, string>();
        int at = url.IndexOf('?');
        if (at < 0) return d;
        string qs = url.Substring(at + 1);
        int hash = qs.IndexOf('#');
        if (hash >= 0) qs = qs.Substring(0, hash);
        foreach (var part in qs.Split('&'))
        {
            if (string.IsNullOrEmpty(part)) continue;
            int eq = part.IndexOf('=');
            string k = eq < 0 ? part : part.Substring(0, eq);
            string v = eq < 0 ? "" : part.Substring(eq + 1);
            try { d[UnityWebRequest.UnEscapeURL(k)] = UnityWebRequest.UnEscapeURL(v); }
            catch (Exception) { }
        }
        return d;
    }

    // ============================================================
    // 가게 알림 (FirebaseNotification · 아이폰 누른 알림)
    // ============================================================

    private static readonly HashSet<string> OwnerTypes = new HashSet<string>
    {
        "shop_order_new", "shop_order_soon", "shop_claim_ok", "shop_claim_no",
        "shop_prepaid_new", "shop_prepaid_refund", "shop_coupon_used", "shop_staff_join",
    };

    public static bool IsShop(string msgType) => !string.IsNullOrEmpty(msgType) && msgType.StartsWith("shop_", StringComparison.Ordinal);

    /// <summary>
    /// 가게 알림이 왔다. opened = 알림을 눌러 앱이 열렸다 → 그 화면으로. 앱을 보는 중 왔으면 주문 상태를 다시 묻고
    /// (준비 완료면 진동벨이 울린다) 그 밖은 짧은 알림 한 줄.
    /// </summary>
    public static void Push(IDictionary<string, string> data, bool opened, string title = null, string body = null)
    {
        if (data == null || !data.TryGetValue("msg_type", out var type) || !IsShop(type)) return;
        data.TryGetValue("order_no", out var no);
        data.TryGetValue("shop_id", out var shopId);
        bool owner = OwnerTypes.Contains(type);
        if (type.StartsWith("shop_order_", StringComparison.Ordinal)) { R0926ShopOrders.Poke(); R0926ShopInbox.Poke(); }

        if (opened)
        {
            // 안드로이드는 FCM 콜백 · 켜진 인텐트 두 길로 같은 알림이 온다 — 한 번만 연다
            string key = "push:" + type + ":" + no;
            if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return;
            lastKey = key;
            lastAt = Time.realtimeSinceStartup;
            // 새 주문 · 예약 30분 전 — 가게 대화방으로 (12-08 대표님 「주문 들어오는 건 '메세지' 탭에서 '우팡이네' 로 … 가게 운영을 이 메세지창 하나로」)
            if ((type == "shop_order_new" || type == "shop_order_soon") && !string.IsNullOrEmpty(shopId)) pendingRoom = shopId;
            else if (owner) pendingOwner = OwnerPath(type);
            else if (!string.IsNullOrEmpty(no)) { pendingOrder = no; pendingOrderShop = shopId; }
            return;
        }
        if (type == "shop_order_ready" && !owner) return;   // 진동벨이 받는다 (R0926ShopOrders)
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (type == "shop_order_new") Handheld.Vibrate();   // 사장님 — 보는 중이라 시스템 알림 소리가 나지 않는다
#endif
        if (!string.IsNullOrEmpty(title)) R0926ShopApi.Info(string.IsNullOrEmpty(body) ? title : title + " · " + body);
    }

    /// <summary>누른 알림이 가게 알림이면 그 화면으로 열고 true (아이폰 — 앱이 켜질 때 · 보는 중 배너를 눌렀을 때)</summary>
    public static bool Open(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("msg_type", out var type) || !IsShop(type)) return false;
        Push(data, true);
        return true;
    }

    private static string OwnerPath(string type)
    {
        switch (type)
        {
            case "shop_order_new":
            case "shop_order_soon": return "/shop/orders";
            case "shop_prepaid_new":
            case "shop_prepaid_refund":
            case "shop_coupon_used": return "/shop/prepaid";
            case "shop_staff_join": return "/shop/settings";   // 직원이 들어왔다 — 설정의 「직원」 (12-07)
            default: return "/shop";
        }
    }

    // ============================================================
    // 앱이 준비되면 연다
    // ============================================================

    private void Update()
    {
        if (running) return;
        if (pendingTable == null && pendingOrder == null && pendingPurchase == null && pendingOwner == null && pendingStaff == null && pendingRoom == null) return;
        if (!Ready()) { readySince = -1f; return; }
        if (readySince < 0f) readySince = Time.unscaledTime;
        if (Time.unscaledTime - readySince < 0.5f) return;   // 시작화면이 걷히는 중
        // 자동 로그인이 돌아오는 동안 조금 기다린다 (QR 메뉴는 로그인 없이도 본다)
        if (pendingTable == null && !R0926ShopApi.LoggedIn && Time.unscaledTime - readySince < 8f) return;
        StartCoroutine(Route());
    }

    private bool Ready()
    {
        if (R0926ShopSheet.I == null) return false;
        if (BootOverlay.Showing) return false;
        if (guide == null) guide = FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
        return guide == null || !guide.Showing;
    }

    private IEnumerator Route()
    {
        running = true;
        string table = pendingTable, order = pendingOrder, purchase = pendingPurchase, owner = pendingOwner, staff = pendingStaff, room = pendingRoom, orderShop = pendingOrderShop;
        pendingTable = pendingOrder = pendingPurchase = pendingOwner = pendingStaff = pendingRoom = pendingOrderShop = null;
        try
        {
            if (table != null) yield return OpenTable(table);
            else if (room != null) OpenRoom(room);
            else if (order != null) yield return OpenOrder(order, orderShop);
            else if (purchase != null) R0926ShopPrepaidResult.Show(purchase);
            else if (owner != null) R0926ShopWindow.OwnerWeb(owner);
            else if (staff != null) R0926ShopWindow.OwnerWeb("/shop/join?c=" + staff);   // 로그인 전이면 OwnerWeb 이 로그인을 묻는다
        }
        finally { running = false; }
    }

    private static IEnumerator OpenTable(string token)
    {
        long code = 0;
        JSONNode j = null;
        yield return R0926ShopApi.Get("/api/shop/table/" + UnityWebRequest.EscapeURL(token), (c, r) => { code = c; j = r; });
        if (!R0926ShopApi.Ok(code, j)) { R0926ShopApi.Warn(code, j, L("이 QR은 더 이상 쓰지 않아요", "This QR code is no longer in use", "このQRコードは現在使われていません", "此二维码已停用", "Este código QR ya no se usa")); yield break; }
        var sheet = R0926ShopSheet.I;
        if (sheet == null) yield break;
        DoubleTap3D.CloseShown();
        string shop = R0926ShopApi.Str(j["shop"]["id"]);
        string name = R0926ShopApi.Str(j["shop"]["name"]);
        sheet.ResetTo(new R0926ShopMenuPage(shop, name, R0926ShopApi.Str(j["token"])));
    }

    /// <summary>가게 대화방 — 메세지 창을 열고 그 위에 (‹ = 메세지 목록) · 12-08</summary>
    private static void OpenRoom(string shopId)
    {
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); return; }
        DoubleTap3D.CloseShown();
        var mp = MessagePanelManager.Instance;
        if (mp != null && mp.messagePanel != null && !mp.messagePanel.activeInHierarchy) mp.OpenMessagePanel();
        var s = R0926ShopInbox.Find(shopId);
        MessagePanelManager.OpenShopRoom(shopId, s != null ? s.name : "");
    }

    /// <summary>알림 · 결제 복귀로 그 주문 — 내 주문이 아니면(사장님 · 직원이 받은 취소 알림) 그 가게 대화방 (12-08 — 예전엔 사장님 웹 주문 화면)</summary>
    private static IEnumerator OpenOrder(string no, string shopId = null)
    {
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); yield break; }
        bool mine = R0926ShopOrders.IsMine(no);
        if (!mine)
        {
            bool done = false;
            R0926ShopOrders.Refresh(_ => done = true);
            float until = Time.realtimeSinceStartup + 15f;
            while (!done && Time.realtimeSinceStartup < until) yield return null;
            mine = R0926ShopOrders.IsMine(no);
        }
        if (!mine)
        {
            if (!string.IsNullOrEmpty(shopId)) OpenRoom(shopId);
            else R0926ShopWindow.OwnerWeb("/shop/orders");
            yield break;
        }
        long code = 0;
        JSONNode j = null;
        yield return R0926ShopApi.Get("/api/shop/orders/" + UnityWebRequest.EscapeURL(no), (c, r) => { code = c; j = r; });
        if (!R0926ShopApi.Ok(code, j)) { R0926ShopApi.Warn(code, j, L("주문을 불러오지 못했어요", "Couldn't load the order", "注文を読み込めませんでした", "无法加载订单", "No se pudo cargar el pedido")); yield break; }
        R0926ShopOrders.Track(j["order"]);
        var sheet = R0926ShopSheet.I;
        if (sheet == null) yield break;
        DoubleTap3D.CloseShown();
        R0926ShopOrderPage.Show(sheet, j);
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}
