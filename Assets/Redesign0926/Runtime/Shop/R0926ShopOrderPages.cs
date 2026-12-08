using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

// 장바구니(= 주문 · 12-08 예전 B6 받는 방법 · B7 주문 확인을 합침) · 결제 · 주문 상태 · 받음 — 흐름 documents/woopang_next_flow.html B5 · B8 · B9 · B11.
// 앱은 「무엇을 몇 개 · 어떤 옵션」만 보내고 금액은 서버가 셈한다. 같은 주문을 두 번 눌러도 한 건 (주문 열쇠 idem).

/// <summary>주문 넣기 전에 모으는 것 — 받는 방법 · 시각 · 한마디 · 테이블</summary>
public class R0926ShopOrderDraft
{
    public string shopId, shopName;
    public string how = "bell";      // bell(매장 · 진동벨) · takeout · table — 12-06 매장이 먼저
    public string pickup;            // null = 지금 · 칸 시각(ISO)
    public string pickupLabel;       // 「14시」 · 「내일 9시」 (지금이면 「14:20」쯤)
    public string table, tableLabel, note;
    public readonly string idem = R0926ShopApi.Idem();

    public string HowText
    {
        get
        {
            if (how == "table") return L("매장", "Dine-in", "店内", "堂食", "En local") + " · " + (string.IsNullOrEmpty(tableLabel) ? L("테이블", "Table", "テーブル", "桌位", "Mesa") : tableLabel);
            string when = string.IsNullOrEmpty(pickup) ? L("지금", "Now", "今すぐ", "现在", "Ahora") : pickupLabel;
            return (how == "bell" ? L("매장 · 진동벨", "Dine-in · Buzzer", "店内 · 呼び出しベル", "堂食 · 取餐器", "En local · Avisador") : L("포장", "Takeout", "持ち帰り", "外带", "Para llevar")) + " · " + when;
        }
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>B5 장바구니 = 주문 — 개수 고치기(0 이면 빠짐 · 다 빠지면 메뉴로) · 매장주문(기본) / 포장주문(받을 시간) · 사장님께 한마디 · 결제 수단 · 단골 크레딧 · 쿠폰 · 합계 · 주문하기
/// (12-08 대표님 「'매장에서' 주문하는 경우 시간정할 필요 없잖아? '포장'일 경우에만 시간 체크하도록 하자. 그럴 경우 따로 뭐 '주문내용 / 취소규칙' 도 확인할 필요 없을 것 같거든?
///  방법 고르기 대신 바로 결제하도록 … 결국에는 '장바구니' 에서 바로 체크하고 결제하도록 하는거지. 여기서 마찬가지로 기본으로는 '매장주문' 으로 체크되어 있고
///  '포장주문' 을 체크할 경우에만 시간을 기입하도록」 — 예전 B6 받는 방법 · B7 주문 확인 두 화면을 이 한 화면으로 합쳤다. 테이블 QR 주문은 받는 방법 · 시간 없이 바로)</summary>
public class R0926ShopCartPage : R0926ShopPage
{
    private readonly R0926ShopMenuPage menuPage;
    private readonly R0926ShopOrderDraft draft;
    // 포장주문 받을 시간 — 서버의 10분 칸 가운데 정각만 바퀴로 (12-06 「분단위 없애고 시간단위로만」)
    private readonly List<JSONNode> slots = new List<JSONNode>();
    private readonly List<JSONNode> hours = new List<JSONNode>();
    private bool askedSlots, loading, failed, pickTime, nowOk = true;
    private int prepMin;
    private R0926ShopWheel wheel;
    // 결제 — 카운터에서 결제(12-06 기본) · 단골 크레딧 · 쿠폰
    private bool askedMine, mineLoaded, useCredit = true, sending;
    private string payAt;
    private long balance;
    private int couponId;
    private readonly List<JSONNode> coupons = new List<JSONNode>();

    /// <summary>플레이 시험 — 고른 받는 방법 · 고른 시간 글 (포장주문 · 시간 정하기가 아니면 null) · 시간 바퀴</summary>
    public string How => draft.how;
    public string PickLabel => draft.how == "takeout" && pickTime ? draft.pickupLabel : null;
    public R0926ShopWheel Wheel => wheel;

    public R0926ShopCartPage(R0926ShopMenuPage menuPage)
    {
        this.menuPage = menuPage;
        var m = menuPage != null ? menuPage.Menu : null;
        draft = new R0926ShopOrderDraft { shopId = m != null ? m.shopId : R0926ShopCart.Shop, shopName = m != null ? m.shopName : R0926ShopCart.ShopName };
        if (m != null && m.HasTable && m.tableOpen) { draft.how = "table"; draft.table = m.tableToken; draft.tableLabel = m.tableLabel; }
        else draft.how = m == null || m.howBell ? "bell" : "takeout";   // 매장주문이 기본
        prepMin = m != null ? m.prepMin : 15;
        nowOk = m == null || m.state != "closed";
        pickTime = !nowOk;
    }

    public override string Title => L("장바구니", "Cart", "カート", "购物车", "Carrito");
    public override string Right => R0926ShopCart.ShopName ?? "";

    private bool Table => draft.how == "table";

    protected override void Shown(bool first)
    {
        R0926ShopCart.Changed -= OnCart;
        R0926ShopCart.Changed += OnCart;
        if (!first) { if (!Table) LoadSlots(); OnCart(); }   // 결제 화면에서 돌아왔다 (그 칸이 찼다 · 영업이 끝났다)
    }

    protected override void Closing() => R0926ShopCart.Changed -= OnCart;

    private void OnCart()
    {
        if (Closed) return;
        if (R0926ShopCart.Count == 0) { Close(); return; }
        Rebuild();
    }

    protected override void Build()
    {
        if (R0926ShopCart.Count == 0) { Note(Body, L("장바구니가 비었어요", "Your cart is empty", "カートは空です", "购物车是空的", "Tu carrito está vacío")); return; }
        if (!askedSlots && !Table) { askedSlots = true; LoadSlots(); }
        if (!askedMine && R0926ShopApi.LoggedIn) { askedMine = true; LoadMine(null); }

        var card = R0926ShopUI.Card(Body, 0f);
        for (int i = 0; i < R0926ShopCart.Lines.Count; i++)
        {
            if (i > 0) R0926ShopUI.Divider(card);
            Line(card, i, R0926ShopCart.Lines[i]);
        }

        var m = menuPage != null ? menuPage.Menu : null;
        if (m == null) { Note(Body, R0926ShopApi.RetryText); return; }
        if (!HowPart(m)) return;   // 지금 이 가게에 넣을 수 있는 주문이 없다 — 까닭만 보이고 「주문하기」 없음

        Head(Body, L("사장님께 한마디 (선택)", "Note to the owner (optional)", "店主へひと言（任意）", "给店主留言（选填）", "Nota para el dueño (opcional)"));
        R0926ShopUI.Input(Body, L("얼음 적게 주세요", "Less ice, please", "氷少なめでお願いします", "请少放冰", "Poco hielo, por favor"), 50, draft.note, v => draft.note = v);

        PayPart(m, out long pay);
        bool counter = payAt == "counter";
        string label = pay > 0 && counter ? string.Format(R0926ShopOrderText.Ko("주문하기 · 카운터에서 {0}"), R0926ShopApi.Won(pay))
                     : pay > 0 ? string.Format(R0926ShopOrderText.PayFmt, R0926ShopApi.Won(pay)) : L("주문하기", "Place order", "注文する", "下单", "Pedir");
        R0926ShopUI.Cta(Bottom, label, S.pink, Color.white, Submit).name = "OrderCta";
    }

    private void Line(Transform parent, int index, R0926ShopLine ln)
    {
        var row = R0926ShopUI.Make("Line", parent);
        R0926ShopUI.Row(row, S.gap, 0f, S.rowGap, TextAnchor.MiddleLeft);
        var col = R0926ShopUI.Make("Text", row);
        R0926ShopUI.Column(col, 6f);
        R0926ShopUI.Flex(col);
        R0926ShopUI.Label(col, ln.name, S.bodySize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        if (ln.optNames.Count > 0) R0926ShopUI.Label(col, ln.OptText, S.smallSize, S.mute, TextAnchor.UpperLeft);
        R0926ShopUI.Label(col, R0926ShopApi.Comma(ln.unit) + " × " + ln.qty + "  =  " + R0926ShopApi.Won(ln.Total), S.smallSize, S.sub, TextAnchor.UpperLeft, false);
        int k = index;
        R0926ShopUI.Stepper(row, ln.qty, v => R0926ShopCart.SetQty(k, v), 0, 99);
    }

    // ── 받는 방법 — 매장주문(기본 · 시간 없음) / 포장주문(받을 시간) · 테이블 QR 은 그 테이블로 ──────────

    /// <summary>받는 방법 칸을 그린다 — 지금 넣을 수 있는 주문이 없으면 false (까닭은 그렸다)</summary>
    private bool HowPart(R0926ShopMenu m)
    {
        if (Table)
        {
            var t = R0926ShopUI.Card(Body);
            R0926ShopUI.Label(t, draft.HowText, S.bodySize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            Small(t, R0926ShopOrderText.Ko("자리로 가져다 드려요"));
            return true;
        }
        var hows = new List<string>();
        if (m.howBell) hows.Add("bell");
        if (m.howTakeout) hows.Add("takeout");
        if (hows.Count == 0) { Note(Body, L("지금은 앱으로 받는 방법이 없어요 — 가게에 직접 물어봐 주세요", "No way to receive in the app right now — please ask the store", "現在アプリで受け取る方法がありません — お店に直接お問い合わせください", "目前无法通过应用取餐 — 请直接询问店铺", "Ahora no hay opciones en la app — pregunta en la tienda")); return false; }
        if (!hows.Contains(draft.how)) draft.how = hows[0];

        string dine = R0926ShopOrderText.Ko("매장주문"), takeout = R0926ShopOrderText.Ko("포장주문");
        Head(Body, R0926ShopOrderText.Ko("받는 방법"));
        if (hows.Count > 1)
        {
            var labels = new string[hows.Count];
            for (int i = 0; i < hows.Count; i++) labels[i] = hows[i] == "takeout" ? takeout : dine;
            R0926ShopUI.Segment(Body, labels, hows.IndexOf(draft.how), k => { draft.how = hows[k]; Rebuild(); });
        }
        else R0926ShopUI.Label(R0926ShopUI.Card(Body), draft.how == "takeout" ? takeout : dine, S.bodySize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);

        if (draft.how == "bell")
        {
            if (!nowOk)
            {
                Small(Body, R0926ShopOrderText.Ko("지금은 영업 시간이 아니에요 — 매장주문은 영업 중에만 할 수 있어요"), S.pinkText);
                if (hows.Contains("takeout"))
                    Note(Body, R0926ShopOrderText.Ko("포장주문은 받을 시간을 정해 미리 주문할 수 있어요"), R0926ShopOrderText.Ko("포장주문으로"), () => { draft.how = "takeout"; Rebuild(); });
                return false;
            }
            Small(Body, L("진동벨 — 주문번호로 불러요", "Buzzer — we'll call your order number", "呼び出しベル — 注文番号でお呼びします", "取餐器 — 按订单号叫号", "Avisador — te llamamos por tu número"));
            if (hows.Contains("takeout") && Far())
                Note(Body, L("가게에서 먼 것 같아요. 포장으로 바꿀까요?", "You seem far from the store. Switch to takeout?", "お店から離れているようです。持ち帰りに変更しますか？", "您似乎离店铺较远。要改为外带吗？", "Pareces lejos de la tienda. ¿Cambiar a para llevar?"),
                    R0926ShopOrderText.Ko("포장주문으로"), () => { draft.how = "takeout"; Rebuild(); });
            return true;
        }

        // 포장주문 — 받을 시간 (지금 · 시간 정하기)
        Head(Body, R0926ShopOrderText.Ko("받을 시간"));
        if (nowOk)
        {
            var row = R0926ShopUI.Make("When", Body);
            var flow = row.gameObject.AddComponent<R0926ShopFlow>();
            flow.spacing = S.rowGap;
            R0926ShopUI.Chip(row, string.Format(L("지금 — {0}쯤", "Now — ~{0}", "今すぐ — {0}頃", "现在 — 约{0}", "Ahora — ~{0}"), Eta()), !pickTime, () => { pickTime = false; draft.pickup = null; Rebuild(); });
            R0926ShopUI.Chip(row, L("시간 정하기", "Pick a time", "時間を指定", "选择时间", "Elegir hora"), pickTime, () => { pickTime = true; Rebuild(); });
        }
        else Small(Body, L("지금은 영업 시간이 아니에요 — 받을 시간을 정해 주세요", "The store is closed now — pick a time", "現在は営業時間外です — 受け取る時間を選んでください", "现在不在营业时间 — 请选择取餐时间", "Ahora está cerrado — elige una hora"), S.pinkText);
        if (pickTime) Slots();
        return true;
    }

    private void LoadSlots()
    {
        loading = true;
        failed = false;
        Get("/api/shop/" + UnityWebRequest.EscapeURL(draft.shopId) + "/slots", (code, j) =>
        {
            loading = false;
            if (R0926ShopApi.Ok(code, j))
            {
                slots.Clear();
                foreach (JSONNode s in R0926ShopApi.Arr(j["slots"])) slots.Add(s);
                nowOk = j["now_ok"].AsBool;
                if (j["prep_min"].AsInt > 0) prepMin = j["prep_min"].AsInt;
                if (!nowOk) pickTime = true;
                if (!string.IsNullOrEmpty(draft.pickup) && !HasFreeSlot(draft.pickup)) draft.pickup = null;
            }
            else failed = true;
            if (!Closed) Rebuild();
        });
    }

    private bool HasFreeSlot(string at)
    {
        foreach (var s in slots) if (R0926ShopApi.Str(s["at"]) == at) return !s["full"].AsBool;
        return false;
    }

    private string Eta() => DateTime.Now.AddMinutes(Mathf.Max(5, prepMin)).ToString("HH:mm");

    // 받을 시간 — 위아래로 굴리는 바퀴 · 가운데 줄이 고른 시간. 서버의 10분 칸 가운데 「정각」만 (다 찬 시간은 뺀다)
    private void Slots()
    {
        wheel = null;
        if (loading && slots.Count == 0) { Small(Body, L("시간을 불러오는 중이에요", "Loading times…", "時間を読み込み中です", "正在加载时间", "Cargando horarios…")); return; }
        if (failed && slots.Count == 0) { Note(Body, L("시간을 불러오지 못했어요", "Couldn't load times", "時間を読み込めませんでした", "无法加载时间", "No se pudieron cargar los horarios"), L("다시 불러오기", "Reload", "再読み込み", "重新加载", "Recargar"), () => { LoadSlots(); Rebuild(); }); return; }
        hours.Clear();
        foreach (var s in slots)
            if (!s["full"].AsBool && Hour(s) >= 0 && R0926ShopApi.Str(s["label"]).EndsWith(":00")) hours.Add(s);
        if (hours.Count == 0) { Small(Body, L("오늘 · 내일 고를 수 있는 시간이 없어요", "No times available today or tomorrow", "今日・明日に選べる時間がありません", "今天和明天没有可选时间", "No hay horarios hoy ni mañana")); return; }

        float rowH = S.wheelRowH;
        int rows = hours.Count >= 5 ? 5 : 3;
        float viewH = rows * rowH, pad = (viewH - rowH) * 0.5f;
        var view = R0926ShopUI.Make("Wheel", Body);
        R0926ShopUI.Size(view, -1f, viewH);
        R0926ShopUI.Box(view, S.card, S.cardRadius, true);
        view.gameObject.AddComponent<RectMask2D>();
        var pick = R0926ShopUI.Make("Pick", view);   // 가운데 고른 줄
        pick.anchorMin = new Vector2(0f, 0.5f);
        pick.anchorMax = new Vector2(1f, 0.5f);
        pick.pivot = new Vector2(0.5f, 0.5f);
        pick.sizeDelta = new Vector2(-S.cardPad, rowH);
        pick.anchoredPosition = Vector2.zero;
        R0926ShopUI.Box(pick, S.chipLine, rowH * 0.5f);
        var content = R0926ShopUI.Make("Content", view);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(0f, (hours.Count - 1) * rowH + viewH);
        content.anchoredPosition = Vector2.zero;
        wheel = view.gameObject.AddComponent<R0926ShopWheel>();
        wheel.horizontal = false;
        wheel.vertical = true;
        wheel.viewport = view;
        wheel.content = content;
        wheel.movementType = ScrollRect.MovementType.Elastic;
        wheel.elasticity = 0.1f;
        wheel.inertia = true;
        wheel.decelerationRate = 0.12f;
        wheel.scrollSensitivity = rowH;
        wheel.rowH = rowH;
        wheel.onInk = S.ink;
        wheel.offInk = S.mute;
        for (int i = 0; i < hours.Count; i++)
        {
            int k = i;
            var row = R0926ShopUI.Make("Hour" + i, content);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(0f, rowH);
            row.anchoredPosition = new Vector2(0f, -(pad + i * rowH));
            var t = R0926ShopUI.Label(row, DayText(hours[i]) + "  " + HourText(Hour(hours[i])), S.bodySize, S.mute, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            R0926ShopUI.Stretch((RectTransform)t.transform);
            R0926ShopUI.Tap(row, () => wheel?.Go(k, false));
            wheel.labels.Add(t);
        }
        var list = hours;
        wheel.changed = k =>
        {
            if (k < 0 || k >= list.Count) return;
            draft.pickup = R0926ShopApi.Str(list[k]["at"]);
            draft.pickupLabel = (Day(list[k]) == "오늘" ? "" : DayText(list[k]) + " ") + HourText(Hour(list[k]));
        };
        int at = 0;
        for (int i = 0; i < hours.Count; i++) if (R0926ShopApi.Str(hours[i]["at"]) == draft.pickup) at = i;
        wheel.Go(at, true);
        Small(Body, L("위아래로 굴려 받을 시간을 골라 주세요", "Scroll up or down to pick a time", "上下にスクロールして時間を選んでください", "上下滑动选择取餐时间", "Desliza arriba o abajo para elegir la hora"));
    }

    private static string Day(JSONNode s) => R0926ShopApi.Str(s["day"]);

    /// <summary>서버가 주는 날(「오늘」 · 「내일」)을 기기 언어로 — 그 밖의 글은 그대로 (비교는 Day 로)</summary>
    private static string DayText(JSONNode s)
    {
        string d = Day(s);
        if (d == "오늘") return L("오늘", "Today", "今日", "今天", "Hoy");
        if (d == "내일") return L("내일", "Tomorrow", "明日", "明天", "Mañana");
        return d;
    }

    /// <summary>14 → 「14시」</summary>
    private static string HourText(int h) => string.Format(L("{0}시", "{0}:00", "{0}時", "{0}点", "{0}:00"), h);

    /// <summary>「14:00」 → 14 (읽지 못하면 -1)</summary>
    private static int Hour(JSONNode s)
    {
        string label = R0926ShopApi.Str(s["label"]);
        int c = label.IndexOf(':');
        return c > 0 && int.TryParse(label.Substring(0, c), out int h) ? h : -1;
    }

    /// <summary>가게에서 먼가 — 위치를 모르면 멀지 않다고 본다 (막지 않고 권하기만)</summary>
    private bool Far()
    {
        var place = R0926ShopWindow.Place(draft.shopId);
        if (place == null || (place.lat == 0 && place.lon == 0)) return false;
        if (Input.location.status != LocationServiceStatus.Running) return false;
        var here = Input.location.lastData;
        return R0926ShopWindow.Meters(here.latitude, here.longitude, place.lat, place.lon) > S.farMeters;
    }

    // ── 결제 — 결제 수단 · 단골 크레딧 · 쿠폰 · 합계 (12-08 「주문내용 / 취소규칙」 확인 칸은 없앴다 — 규칙은 작은 글로만) ──────────

    private void LoadMine(Action then)
    {
        Get("/api/prepaid/" + UnityWebRequest.EscapeURL(draft.shopId) + "/mine", (code, j) =>
        {
            mineLoaded = true;
            if (R0926ShopApi.Ok(code, j))   // 단골이 아니다 · 못 물었다 — 크레딧 · 쿠폰 없이
            {
                balance = j["balance"].AsLong;
                coupons.Clear();
                foreach (JSONNode c in R0926ShopApi.Arr(j["coupons"]))
                    if (c["usable"].AsBool && R0926ShopApi.Str(c["kind"]) == "coupon") coupons.Add(c);
                if (couponId != 0 && Coupon() == null) couponId = 0;
            }
            if (Closed) return;
            Rebuild();
            then?.Invoke();
        });
    }

    /// <summary>이 장바구니에 쓸 수 있는 첫 쿠폰 (쿠폰 메뉴가 담겨 있을 때만)</summary>
    private JSONNode Usable()
    {
        foreach (var c in coupons)
        {
            int item = c["item_id"].AsInt;
            foreach (var ln in R0926ShopCart.Lines) if (ln.id == item) return c;
        }
        return null;
    }

    private JSONNode Coupon()
    {
        foreach (var c in coupons) if (c["id"].AsInt == couponId) return c;
        return null;
    }

    private void Amounts(out long sub, out long off, out long credit, out long pay)
    {
        sub = R0926ShopCart.Total;
        off = 0;
        var c = couponId != 0 ? Coupon() : null;
        if (c != null)
            foreach (var ln in R0926ShopCart.Lines)
                if (ln.id == c["item_id"].AsInt) off = Math.Max(off, ln.basePrice);   // 그 메뉴 1개 값 — 옵션 추가금은 빼고
        off = Math.Min(off, sub);
        credit = useCredit ? Math.Max(0, Math.Min(balance, sub - off)) : 0;
        pay = sub - off - credit;
        if (payAt != "counter" && pay > 0 && pay < 100 && credit > 0)   // 카드 최소 결제 100원 — 서버와 같게(카운터 결제는 없음)
        {
            long back = Math.Min(credit, 100 - pay);
            credit -= back;
            pay += back;
        }
    }

    private void PayPart(R0926ShopMenu m, out long pay)
    {
        // 결제 수단 — 카운터에서 결제(12-06 대표님 「당분간은 이렇게 하자」)가 있으면 그게 먼저 · 둘 다 되는 가게만 고르는 칸
        bool canCounter = m.payCounter, canCard = !m.payKnown || m.payCard;
        if (payAt == null || (payAt == "counter" && !canCounter) || (payAt == "app" && !canCard && canCounter)) payAt = canCounter ? "counter" : "app";
        bool counter = payAt == "counter";

        Amounts(out long sub, out long off, out long credit, out pay);
        string cardText = L("카드 · 간편결제", "Card · Easy pay", "カード · 簡単決済", "银行卡 · 快捷支付", "Tarjeta · Pago fácil");
        Head(Body, L("결제 수단", "Payment method", "お支払い方法", "支付方式", "Método de pago"));
        if (canCounter && canCard)
            R0926ShopUI.Segment(Body, new[] { R0926ShopOrderText.Ko("카운터에서 결제"), cardText }, counter ? 0 : 1, k => { payAt = k == 0 ? "counter" : "app"; Rebuild(); }).name = "PaySegment";
        var how = R0926ShopUI.Card(Body);
        if (counter)
        {
            R0926ShopUI.Label(how, R0926ShopOrderText.Ko("카운터에서 결제"), S.bodySize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Small(how, m.payCounterFirst ? R0926ShopOrderText.Ko("주문은 지금 넣고, 가게 카운터에서 내면 사장님이 만들기 시작해요")
                                         : R0926ShopOrderText.Ko("주문은 지금 넣고, 돈은 받으러 가서 가게 카운터에서 내요"));
        }
        else
        {
            R0926ShopUI.Label(how, cardText, S.bodySize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
            Small(how, L("결제창에서 골라요", "Choose on the payment page", "決済画面で選びます", "在支付页面选择", "Elige en la página de pago"));
        }
        if (balance > 0)
            R0926ShopUI.CheckRow(Body, string.Format(L("단골 크레딧 {0} — 먼저 쓰기", "Use {0} store credit first", "常連クレジット {0} — 先に使う", "常去店铺余额 {0} — 优先使用", "Usar primero {0} de crédito"), R0926ShopApi.Won(balance)), useCredit, v => { useCredit = v; Rebuild(); });
        var cp = Usable();
        if (cp != null)
        {
            int id = cp["id"].AsInt;
            R0926ShopUI.CheckRow(Body, string.Format(L("쿠폰 {0} — 이 주문에 쓰기", "Use coupon {0} on this order", "クーポン {0} — この注文に使う", "优惠券 {0} — 用于本订单", "Usar cupón {0} en este pedido"), R0926ShopApi.Str(cp["title"])), couponId == id, v => { couponId = v ? id : 0; Rebuild(); });
        }

        var sum = R0926ShopUI.Card(Body);
        R0926ShopUI.Pair(sum, R0926ShopOrderText.Subtotal, R0926ShopApi.Won(sub), S.subSize, S.sub, S.ink);
        if (off > 0) R0926ShopUI.Pair(sum, R0926ShopOrderText.Coupon, "−" + R0926ShopApi.Won(off), S.subSize, S.sub, S.ink);
        if (credit > 0) R0926ShopUI.Pair(sum, R0926ShopOrderText.Credit, "−" + R0926ShopApi.Won(credit), S.subSize, S.sub, S.ink);
        R0926ShopUI.Pair(sum, L("수수료", "Fee", "手数料", "手续费", "Comisión"), R0926ShopApi.Won(0), S.subSize, S.sub, S.ink);
        R0926ShopUI.Divider(sum);
        R0926ShopUI.Pair(sum, counter ? R0926ShopOrderText.Ko("카운터에서 낼 돈") : L("결제할 돈", "Total to pay", "お支払い金額", "应付金额", "Total a pagar"), R0926ShopApi.Won(pay), S.bodySize, S.ink, S.ink, true);
        if (pay == 0) Small(Body, L("단골 크레딧 · 쿠폰으로 다 내요 — 결제창 없이 바로 주문돼요", "Fully covered by credit · coupon — ordered right away, no payment page", "常連クレジット · クーポンで全額支払い — 決済画面なしですぐ注文されます", "余额 · 优惠券全额抵扣 — 无需支付页面，直接下单", "Cubierto con crédito · cupón — se pide al instante, sin pago"));
        else if (credit > 0 && counter) Small(Body, R0926ShopOrderText.Ko("크레딧이 모자라면 나머지만 카운터에서"));
        else if (credit > 0) Small(Body, L("크레딧이 모자라면 나머지만 카드로", "If credit runs short, the rest goes on card", "クレジットが足りない分だけカードで", "余额不足部分用卡支付", "Si falta crédito, el resto con tarjeta"));

        if (counter)
            Small(Body, R0926ShopOrderText.Ko("사장님이 받기 전에는 언제든 취소할 수 있어요 · 카운터 결제 주문은 한 번에 하나만 돼요 · 받으러 오지 않으면 가게가 「안 오심」으로 닫아요 — 30일 안에 2번이면 카운터 결제를 쓸 수 없어요"));
        else
            Small(Body, L("사장님이 받기 전에는 취소하면 전액 돌려드려요 · 사장님이 정해진 시간 안에 받지 않거나 거절하면 자동으로 전액 돌려드려요 · 받은 뒤에는 가게에 직접 말씀해 주세요",
                "Full refund if you cancel before the owner accepts · Automatic full refund if the owner doesn't accept in time or declines · After that, please talk to the store directly",
                "店主が受け付ける前にキャンセルすると全額返金します · 店主が時間内に受け付けない、または断った場合は自動で全額返金します · 受け付け後はお店に直接お伝えください",
                "店主接单前取消可全额退款 · 店主未在规定时间内接单或拒单时自动全额退款 · 接单后请直接联系店铺",
                "Reembolso total si cancelas antes de que el dueño acepte · Reembolso automático si no acepta a tiempo o lo rechaza · Después, habla directamente con la tienda"));
    }

    // ── 주문하기 — 이 화면에서 바로 (같은 주문을 두 번 눌러도 한 건 · 주문 열쇠 idem) ──────────

    private void Submit()
    {
        if (sending || Host == null) return;
        string block = menuPage != null ? menuPage.Block : R0926ShopApi.RetryText;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        if (R0926ShopCart.Count == 0) { Host.PopTo(p => p == menuPage); return; }
        if (draft.how == "bell")
        {
            if (!nowOk) { R0926ShopApi.Toast(R0926ShopOrderText.Ko("지금은 영업 시간이 아니에요 — 매장주문은 영업 중에만 할 수 있어요")); return; }
            draft.pickup = null;   // 매장주문은 시간 없이 지금
            draft.pickupLabel = Eta();
        }
        else if (draft.how == "takeout")
        {
            if (pickTime && string.IsNullOrEmpty(draft.pickup)) { R0926ShopApi.Toast(L("받을 시간을 골라 주세요", "Please pick a time", "受け取る時間を選んでください", "请选择取餐时间", "Elige una hora")); return; }
            if (!pickTime) { draft.pickup = null; draft.pickupLabel = Eta(); }
        }
        draft.note = (draft.note ?? "").Trim();
        // 로그인하고 오면 단골 크레딧 · 쿠폰을 먼저 받아 본다 (「먼저 쓰기」가 기본)
        Host.NeedLogin(this, () => { if (mineLoaded) Send(); else { askedMine = true; LoadMine(Send); } });
    }

    private void Send()
    {
        if (sending || Closed || Host == null) return;
        string block = menuPage != null ? menuPage.Block : R0926ShopApi.RetryText;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        if (R0926ShopCart.Count == 0) { Host.PopTo(p => p == menuPage); return; }
        sending = true;
        var body = new JSONObject();
        body["shop"] = draft.shopId;
        body["how"] = draft.how;
        body["items"] = R0926ShopCart.ToOrder();
        body["idem"] = draft.idem;
        if (Table) body["table"] = draft.table ?? "";
        else body["pickup"] = string.IsNullOrEmpty(draft.pickup) ? "now" : draft.pickup;
        if (!string.IsNullOrEmpty(draft.note)) body["note"] = draft.note;
        if (couponId != 0) body["coupon"] = couponId;
        if (useCredit && balance > 0) body["use_credit"] = true;
        if (payAt == "counter") body["pay"] = "counter";
        Host.Busy(L("주문을 넣는 중이에요", "Placing your order…", "注文を送信中です", "正在下单", "Enviando tu pedido…"));
        Post("/api/shop/orders", body, (code, j) =>
        {
            sending = false;
            if (Host != null) Host.Unbusy();
            Done(code, j);
        }, true, 20);
    }

    private void Done(long code, JSONNode j)
    {
        if (R0926ShopApi.Ok(code, j))
        {
            var o = j["order"];
            R0926ShopOrders.Track(o);
            if (Closed || Host == null) return;   // 화면은 닫혔다 — 위 알약이 이어 받는다
            if (R0926ShopApi.Str(o["status"]) == "created")
            {
                string url = R0926ShopApi.Str(o["pay_url"]);
                if (string.IsNullOrEmpty(url)) { R0926ShopApi.Toast(R0926ShopApi.RetryText); return; }
                Host.Push(new R0926ShopPayPage(R0926ShopPayTarget.Order(o, url)));
                return;
            }
            R0926ShopCart.Clear();   // 카운터에서 낸다 · 크레딧 · 쿠폰으로 다 냈다 — 결제창 없이 바로 주문 상태로
            R0926ShopOrderPage.Show(Host, o);
            return;
        }
        if (Closed || Host == null) return;
        if (code == 401) { Host.NeedLogin(this, Submit); return; }
        if (R0926ShopApi.Preparing(code, j)) { R0926ShopApi.Toast(R0926ShopApi.PreparingText); return; }
        switch (R0926ShopApi.Error(j))
        {
            case "soldout":
                {
                    var gone = R0926ShopCart.RemoveSoldout(R0926ShopApi.Strings(j["items"]));
                    R0926ShopApi.Toast(string.Format(L("{0} — 방금 품절돼 장바구니에서 뺐어요", "{0} — just sold out, removed from your cart", "{0} — 売り切れたためカートから外しました", "{0} — 刚刚售罄，已从购物车移除", "{0} — se agotó y lo quitamos del carrito"),
                        gone.Count > 0 ? string.Join(", ", gone) : L("고른 메뉴", "Selected item", "選んだメニュー", "所选菜品", "Lo elegido")));
                    menuPage.Reload();
                    if (R0926ShopCart.Count == 0) Host.PopTo(p => p == menuPage);
                    else Rebuild();
                    return;
                }
            case "price_changed":
                R0926ShopCart.ApplyPrices(j["lines"]);
                menuPage.Reload();
                Rebuild();
                Host.Ask(L("가격이 바뀌었어요", "Prices changed", "価格が変わりました", "价格已变动", "Cambiaron los precios"),
                    L("새 금액으로 다시 셈했어요 — 확인하고 다시 눌러 주세요", "We recalculated with the new prices — check and tap again", "新しい金額で再計算しました — ご確認のうえもう一度押してください", "已按新价格重新计算 — 请确认后再次点击", "Recalculamos con los nuevos precios — revisa y toca de nuevo"),
                    L("확인", "OK", "OK", "确定", "Aceptar"), null, "");
                return;
            case "closed_now":
            case "slot_full":
            case "bad_pickup":
            case "how_off":
            case "not_for_how":   // 그사이 영업이 끝났다 · 그 칸이 찼다 · 그 방법을 껐다 — 이 화면에서 다시 고른다
                R0926ShopApi.Warn(code, j);
                menuPage.Reload();
                if (!Table) LoadSlots();
                Rebuild();
                return;
            case "not_accepting":
            case "shop_gone":
            case "paused":
            case "not_found":
                R0926ShopApi.Warn(code, j, L("지금은 주문을 받지 않는 가게예요", "This store isn't taking orders now", "現在このお店は注文を受け付けていません", "该店铺目前不接受订单", "Esta tienda no acepta pedidos ahora"));
                menuPage.Reload();
                Host.PopTo(p => p == menuPage);
                return;
            case "counter_off":   // 그사이 가게가 카운터 결제를 껐다 — 메뉴판을 새로 받아 결제 수단을 다시 고른다
                R0926ShopApi.Warn(code, j);
                payAt = null;
                menuPage.Reload();
                Rebuild();
                return;
            case "bad_table":
                R0926ShopApi.Warn(code, j);
                R0926ShopCart.ClearTable();
                menuPage.ForgetTable();
                Host.PopTo(p => p == menuPage);
                return;
            case "coupon_unusable":
            case "coupon_no_item":
                R0926ShopApi.Warn(code, j);
                couponId = 0;
                LoadMine(null);
                return;
            case "option_required":
            case "option_too_many":
            case "bad_items":
            case "bad_options":
                R0926ShopApi.Warn(code, j, L("메뉴를 다시 확인해 주세요", "Please check the menu again", "メニューをもう一度ご確認ください", "请重新确认菜单", "Revisa el menú de nuevo"));
                menuPage.Reload();
                Rebuild();
                return;
        }
        R0926ShopApi.Warn(code, j);
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>결제할 것 하나 — 주문 · 단골 선결제가 같은 결제 화면(B8)을 쓴다</summary>
public class R0926ShopPayTarget
{
    public string kind;      // order · prepaid
    public string no;        // 주문번호 · 선결제 번호
    public string payUrl;
    public string shopId, shopName;
    public long amount;
    /// <summary>결제가 끝났다 (서버 대답 그대로)</summary>
    public Action<R0926ShopSheet, JSONNode> paid;

    public string CheckPath => kind == "order"
        ? "/api/shop/orders/" + UnityWebRequest.EscapeURL(no)
        : "/api/prepaid/purchase/" + UnityWebRequest.EscapeURL(no);

    /// <summary>서버 대답에서 그 건 — 주문이면 order, 선결제면 purchase</summary>
    public JSONNode Pick(JSONNode j) => j == null ? null : (kind == "order" ? j["order"] : j["purchase"]);

    public static R0926ShopPayTarget Order(JSONNode o, string url) => new R0926ShopPayTarget
    {
        kind = "order",
        no = R0926ShopApi.Str(o["no"]),
        payUrl = url,
        shopId = R0926ShopApi.Str(o["shop"]["id"]),
        shopName = R0926ShopApi.Str(o["shop"]["name"]),
        amount = o["pay_amount"].AsLong,
        paid = (host, order) =>
        {
            R0926ShopCart.Clear();
            R0926ShopOrderPage.Show(host, order);
        },
    };
}

/// <summary>
/// B8 결제 — 서버가 준 결제 주소를 앱 안 브라우저(R0926Web)로 연다. 앱은 돌아온 주소를 믿지 않고 서버에 다시 묻는다.
/// 돌아왔는데 아직이면 「결제를 마치지 않았어요」 [주문 취소] [다시 결제].
/// </summary>
public class R0926ShopPayPage : R0926ShopPage
{
    private readonly R0926ShopPayTarget target;
    private bool opened, away, asking, finished, checking;
    private Coroutine poll;

    public R0926ShopPayPage(R0926ShopPayTarget target) { this.target = target; }

    public override string Title => L("결제", "Payment", "お支払い", "支付", "Pago");

    private string QuitText => target.kind == "order" ? R0926ShopOrderText.CancelOrder : L("그만두기", "Cancel", "やめる", "放弃", "Cancelar");

    protected override void Build()
    {
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(card, target.shopName, S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Label(card, R0926ShopApi.Won(target.amount), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        Small(card, L("결제창에서 결제를 마치면 앱으로 돌아와요 — 결제가 끝났는지는 서버에 다시 물어 확인해요", "After paying, you'll come back to the app — we'll confirm the payment with our server", "決済画面で支払いを終えるとアプリに戻ります — 支払いの完了はサーバーで確認します", "在支付页面完成付款后将返回应用 — 我们会向服务器确认付款结果", "Al pagar volverás a la app — confirmaremos el pago con el servidor"));
        R0926ShopUI.Cta(Bottom, L("결제창 열기", "Open payment", "決済画面を開く", "打开支付页面", "Abrir pago"), S.pink, Color.white, OpenPay);
        R0926ShopUI.Ghost(Bottom, QuitText, S.sub, AskCancel);
    }

    protected override void Shown(bool first)
    {
        R0926ShopLinks.PayReturned -= OnReturned;
        R0926ShopLinks.PayReturned += OnReturned;
        R0926ShopLinks.WebClosed -= OnWebClosed;
        R0926ShopLinks.WebClosed += OnWebClosed;
        if (first) OpenPay();
        if (poll == null) poll = Run(Poll());
    }

    protected override void Closing()
    {
        R0926ShopLinks.PayReturned -= OnReturned;
        R0926ShopLinks.WebClosed -= OnWebClosed;
    }

    protected override void Focus(bool on)
    {
        if (!on) { if (opened) away = true; return; }
        if (away) { away = false; Check(true); }
    }

    private void OnReturned(string kind, string no)
    {
        if (kind == target.kind && no == target.no) Check(true);
    }

    private void OnWebClosed()
    {
        if (opened) Check(true);   // 아이폰 — 결제 시트를 그냥 닫았다
    }

    private void OpenPay()
    {
        if (finished || string.IsNullOrEmpty(target.payUrl)) return;
        opened = true;
        R0926Web.Open(target.payUrl, false);
    }

    private IEnumerator Poll()
    {
        while (!Closed && !finished)
        {
            yield return new WaitForSecondsRealtime(Mathf.Max(1f, S.payCheckEvery));
            if (opened && Application.isFocused) Check(false);
        }
    }

    /// <param name="back">브라우저에서 막 돌아왔다 — 아직이면 묻는다</param>
    private void Check(bool back)
    {
        if (finished || checking) return;
        checking = true;
        Get(target.CheckPath, (code, j) =>
        {
            checking = false;
            if (finished || Closed) return;
            if (!R0926ShopApi.Ok(code, j))
            {
                if (back) R0926ShopApi.Warn(code, j, L("결제를 확인하지 못했어요 — 잠시 뒤 다시 확인해요", "Couldn't verify the payment — we'll check again shortly", "支払いを確認できませんでした — しばらくして再確認します", "无法确认付款 — 稍后将再次确认", "No pudimos verificar el pago — lo revisaremos pronto"));
                return;
            }
            var it = target.Pick(j);
            string st = R0926ShopApi.Str(it["status"]);
            if (target.kind == "order") R0926ShopOrders.Track(it);
            if (st != "created")
            {
                finished = true;
                if (st == "canceled" || st == "expired")
                {
                    R0926ShopApi.Toast(target.kind == "order"
                        ? L("결제 시간이 지나 주문이 닫혔어요 — 다시 주문해 주세요", "Payment time ran out and the order closed — please order again", "支払い時間が過ぎたため注文が終了しました — もう一度注文してください", "付款超时，订单已关闭 — 请重新下单", "Se acabó el tiempo de pago y el pedido se cerró — pide de nuevo")
                        : L("그사이 한도 · 모집이 차서 결제를 취소했어요 — 낸 돈은 돌려드려요", "The limit filled up meanwhile, so we canceled the payment — you'll be refunded", "その間に上限 · 募集が埋まったため決済をキャンセルしました — お支払い分は返金します", "期间名额已满，已取消付款 — 款项将退还", "Se llenó el cupo y cancelamos el pago — te devolvemos el dinero"));
                    Close();
                    return;
                }
                var host = Host;
                target.paid?.Invoke(host, j);
                return;
            }
            string url = R0926ShopApi.Str(j["pay_url"]);
            if (!string.IsNullOrEmpty(url)) target.payUrl = url;
            else
            {
                finished = true;
                R0926ShopApi.Toast(L("결제 시간이 지났어요 — 다시 해 주세요", "Payment time ran out — please try again", "支払い時間が過ぎました — もう一度お試しください", "付款已超时 — 请重试", "Se acabó el tiempo de pago — inténtalo de nuevo"));
                Close();
                return;
            }
            if (back) AskUnfinished();
        });
    }

    private void AskUnfinished()
    {
        if (asking || Host == null || Host.ModalShowing) return;
        asking = true;
        Host.Ask(L("결제를 마치지 않았어요", "Payment not finished", "支払いが完了していません", "付款未完成", "No terminaste el pago"),
            target.kind == "order"
                ? L("결제창을 다시 열거나 주문을 취소할 수 있어요", "You can reopen the payment page or cancel the order", "決済画面をもう一度開くか、注文をキャンセルできます", "可以重新打开支付页面或取消订单", "Puedes abrir el pago de nuevo o cancelar el pedido")
                : L("결제창을 다시 열거나 그만둘 수 있어요", "You can reopen the payment page or stop here", "決済画面をもう一度開くか、やめることができます", "可以重新打开支付页面或放弃", "Puedes abrir el pago de nuevo o dejarlo"),
            L("다시 결제", "Pay again", "再決済", "重新支付", "Pagar de nuevo"), () => { asking = false; OpenPay(); },
            QuitText, () => { asking = false; Cancel(); });
    }

    private void AskCancel()
    {
        if (Host == null) return;
        if (target.kind != "order") { Cancel(); return; }
        Host.Ask(R0926ShopOrderText.AskCancelTitle, L("결제 전이라 낸 돈은 없어요 — 장바구니는 그대로 남아요", "You haven't paid yet — your cart stays as is", "支払い前なので請求はありません — カートはそのまま残ります", "尚未付款，不会扣费 — 购物车会保留", "Aún no has pagado — tu carrito se queda igual"),
            R0926ShopOrderText.CancelOrder, Cancel, R0926ShopOrderText.Keep, null, true);
    }

    private void Cancel()
    {
        if (finished) return;
        if (target.kind != "order") { finished = true; Close(); return; }   // 선결제 결제창은 서버가 시간이 지나면 닫는다 — 새로 사면 그 자리에서 닫는다
        Post("/api/shop/orders/" + UnityWebRequest.EscapeURL(target.no) + "/cancel", null, (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j))
            {
                var o = j["order"];
                R0926ShopOrders.Track(o);
                string st = R0926ShopApi.Str(o["status"]);
                if (st != "canceled" && st != "expired" && st != "rejected")
                {
                    finished = true;   // 그사이 결제가 끝났다 — 주문 상태로
                    target.paid?.Invoke(Host, j);
                    return;
                }
                finished = true;
                R0926ShopApi.Info(R0926ShopOrderText.Canceled);
                Close();
                return;
            }
            R0926ShopApi.Warn(code, j);
        }, true);
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>B9 주문 상태 — 단계 · 메뉴 · 낸 돈 · 주문 취소(사장님이 받기 전까지) · 받았어요(준비 완료 뒤)</summary>
public class R0926ShopOrderPage : R0926ShopPage
{
    public string No { get; private set; }
    private JSONNode order;
    private bool asked, sending;

    public R0926ShopOrderPage(string no, JSONNode order = null)
    {
        No = no;
        this.order = order;
    }

    /// <summary>주문 상태로 — 메뉴판이 있으면 그 위에 (뒤로 = 메뉴판), 없으면 이 화면 한 장. 이미 보고 있으면 그 화면을 새로</summary>
    public static void Show(R0926ShopSheet host, JSONNode resp)
    {
        if (host == null) return;
        var o = resp != null && R0926ShopApi.Obj(resp["order"]) ? resp["order"] : resp;
        string no = R0926ShopApi.Str(o["no"]);
        if (string.IsNullOrEmpty(no)) return;
        var have = host.Find<R0926ShopOrderPage>();
        if (have != null && have.No == no && host.PopTo(p => p == have)) { have.Set(o); return; }
        string st = R0926ShopApi.Str(o["status"]);
        R0926ShopPage page = st == "done" ? new R0926ShopDonePage(o) : (R0926ShopPage)new R0926ShopOrderPage(no, o);
        string shop = R0926ShopApi.Str(o["shop"]["id"]);
        var menu = host.Find<R0926ShopMenuPage>();
        if (menu != null && menu.ShopId == shop && host.PopTo(p => p == menu)) host.Push(page);
        else host.ResetTo(page);
    }

    public override string Title => order != null ? (R0926ShopApi.Str(order["call_no"]) + " " + Short()) : L("주문", "Order", "注文", "订单", "Pedido");

    private string Short()
    {
        switch (R0926ShopApi.Str(order["status"]))
        {
            case "created": return L("결제 기다리는 중", "Awaiting payment", "お支払い待ち", "等待付款", "Esperando pago");
            case "paid": return L("확인 기다리는 중", "Awaiting confirmation", "確認待ち", "等待确认", "Esperando confirmación");
            case "accepted": return Making;
            case "ready": return L("준비 완료", "Ready", "準備完了", "已备好", "Listo");
            case "done": return R0926ShopOrderText.Received;
            default: return L("취소됨", "Canceled", "キャンセル済み", "已取消", "Cancelado");
        }
    }

    private static string Making => L("만드는 중", "Preparing", "調理中", "制作中", "Preparando");

    public void Set(JSONNode o)
    {
        if (o == null || R0926ShopApi.Str(o["no"]) != No) return;
        order = o;
        if (R0926ShopApi.Str(o["status"]) == "done" && Host != null && !Closed) { Host.Replace(new R0926ShopDonePage(o)); return; }
        Rebuild();
    }

    protected override void Shown(bool first)
    {
        R0926ShopOrders.OrderChanged -= Set;
        R0926ShopOrders.OrderChanged += Set;
        if (!first || order == null) Load();
    }

    protected override void Closing() => R0926ShopOrders.OrderChanged -= Set;

    protected override void Focus(bool on)
    {
        if (on) Load();
    }

    private void Load()
    {
        Get("/api/shop/orders/" + UnityWebRequest.EscapeURL(No), (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j)) { R0926ShopOrders.Track(j["order"]); Set(j["order"]); return; }
            if (order == null) { R0926ShopApi.Warn(code, j, L("주문을 불러오지 못했어요", "Couldn't load the order", "注文を読み込めませんでした", "无法加载订单", "No se pudo cargar el pedido")); if (code == 404) Close(); }
        });
    }

    protected override void Build()
    {
        if (!asked && order == null) { asked = true; Load(); }
        if (order == null) { Note(Body, L("주문을 불러오는 중이에요", "Loading the order…", "注文を読み込み中です", "正在加载订单", "Cargando el pedido…")); return; }
        string st = R0926ShopApi.Str(order["status"]);
        bool closedState = st == "rejected" || st == "expired" || st == "canceled";
        bool table = R0926ShopApi.Str(order["how"]) == "table";

        var head = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(head, string.Format(L("주문 {0}", "Order {0}", "注文 {0}", "订单 {0}", "Pedido {0}"), R0926ShopApi.Str(order["call_no"])), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        R0926ShopUI.Label(head, R0926ShopApi.Str(order["shop"]["name"]) + " · " + R0926ShopApi.Str(order["how_text"]), S.subSize, S.sub, TextAnchor.UpperLeft);
        Small(head, Lines() + " · " + R0926ShopApi.Won(order["subtotal"].AsLong));
        if (order["test"].AsBool) Small(head, L("시험 주문 — 실제 돈은 나가지 않아요", "Test order — no real money is charged", "テスト注文 — 実際の請求はありません", "测试订单 — 不会实际扣款", "Pedido de prueba — no se cobra dinero real"), S.pinkText);

        bool counterOrder = R0926ShopApi.Str(order["pay_at"]) == "counter";
        string payText = R0926ShopApi.Str(order["pay_text"]);
        if (!closedState && counterOrder && !string.IsNullOrEmpty(payText) && !order["counter_paid"].AsBool)
            Band(Body, payText, S.yellowBox, S.yellowInk);   // 「카운터에서 8,000원 내 주세요」
        // 계좌이체 — 사장님이 「주문할 때 계좌 보여 주기」를 켠 가게만 서버가 싣는다 (12-07 대표님 「계좌번호는 주문시 노출해서 이체도 가능할 수 있도록」)
        if (!closedState && R0926ShopApi.Obj(order["bank"])) BankCard(order["bank"]);

        if (closedState) ClosedBand();
        else Steps(st, table);

        Money();

        if (st == "created")
        {
            string url = R0926ShopApi.Str(order["pay_url"]);
            if (!string.IsNullOrEmpty(url))
                R0926ShopUI.Cta(Bottom, string.Format(R0926ShopOrderText.PayFmt, R0926ShopApi.Won(order["pay_amount"].AsLong)), S.pink, Color.white, () => Host?.Push(new R0926ShopPayPage(R0926ShopPayTarget.Order(order, url))));
        }
        if (st == "ready" && !table)
            R0926ShopUI.Cta(Bottom, L("받았어요", "Got it", "受け取りました", "已取餐", "Recibido"), S.pink, Color.white, Received);
        if (order["can_cancel"].AsBool)
            R0926ShopUI.Ghost(Bottom, R0926ShopOrderText.CancelOrder, S.sub, AskCancel);
        else if (st == "accepted" || st == "ready")
        {
            string tel = R0926ShopWindow.Tel(R0926ShopApi.Str(order["shop"]["id"]));
            if (!string.IsNullOrEmpty(tel)) R0926ShopUI.Ghost(Bottom, L("가게 전화", "Call store", "お店に電話", "致电店铺", "Llamar a la tienda"), S.sub, () => Application.OpenURL("tel:" + tel));
            else Small(Body, L("사장님이 이미 받았어요 — 바꾸거나 취소하려면 가게에 직접 말씀해 주세요", "The owner already accepted — to change or cancel, contact the store", "店主がすでに受け付けました — 変更 · キャンセルはお店に直接お伝えください", "店主已接单 — 如需更改或取消，请直接联系店铺", "El dueño ya lo aceptó — para cambiar o cancelar, habla con la tienda"));
        }
    }

    private string Lines()
    {
        var bits = new List<string>();
        foreach (JSONNode n in R0926ShopApi.Arr(order["items"])) bits.Add(R0926ShopApi.Str(n["name"]) + " " + n["qty"].AsInt);
        return string.Join(" · ", bits);
    }

    private void Steps(string st, bool table)
    {
        int at = st == "created" ? 0 : st == "paid" ? 1 : st == "accepted" ? 2 : st == "ready" ? 3 : 4;
        bool counter = R0926ShopApi.Str(order["pay_at"]) == "counter";
        string eta = R0926ShopApi.Hm(R0926ShopApi.Str(order["ready_eta"]));
        var steps = new[]
        {
            new KeyValuePair<string, string>(counter ? R0926ShopOrderText.Ko("주문 들어감") : L("결제 완료", "Paid", "支払い完了", "已付款", "Pagado"), R0926ShopApi.Hm(R0926ShopApi.Str(order["paid_at"]))),
            new KeyValuePair<string, string>(at <= 1
                ? (counter && order["pay_first"].AsBool && !order["counter_paid"].AsBool ? R0926ShopApi.Str(order["status_text"])
                   : L("사장님 확인 기다리는 중", "Waiting for the owner", "店主の確認待ち", "等待店主确认", "Esperando al dueño"))
                : L("사장님이 받았어요", "Owner accepted", "店主が受け付けました", "店主已接单", "El dueño aceptó"), R0926ShopApi.Hm(R0926ShopApi.Str(order["accepted_at"]))),
            new KeyValuePair<string, string>(!string.IsNullOrEmpty(eta)
                ? string.Format(L("만드는 중 — {0} 전에 준비돼요", "Preparing — ready by {0}", "調理中 — {0}までに準備できます", "制作中 — {0}前备好", "Preparando — listo antes de las {0}"), eta)
                : Making, ""),
            new KeyValuePair<string, string>(table
                ? L("준비 완료 — 곧 가져다 드려요", "Ready — on its way to you", "準備完了 — まもなくお持ちします", "已备好 — 马上送到", "Listo — va en camino")
                : L("준비 완료 — 진동벨이 울려요", "Ready — your buzzer will ring", "準備完了 — 呼び出しベルが鳴ります", "已备好 — 取餐器会响", "Listo — sonará tu avisador"), R0926ShopApi.Hm(R0926ShopApi.Str(order["ready_at"]))),
            new KeyValuePair<string, string>(R0926ShopOrderText.Received, R0926ShopApi.Hm(R0926ShopApi.Str(order["done_at"]))),
        };
        var card = R0926ShopUI.Card(Body, S.rowGap);
        if (st == "created") R0926ShopUI.Label(card, L("결제를 마치면 사장님께 주문이 가요", "Your order goes to the owner once you pay", "支払いが終わると店主に注文が届きます", "付款后订单将发送给店主", "Tu pedido llega al dueño al pagar"), S.subSize, S.pinkText, TextAnchor.UpperLeft, true, FontStyle.Bold);
        for (int i = 0; i < steps.Length; i++)
        {
            bool done = i < at || (i == at && i == 4);
            bool now = i == at;
            var row = R0926ShopUI.Make("Step", card);
            R0926ShopUI.Row(row, S.gap * 0.6f, 0f, 4f, TextAnchor.MiddleLeft);
            var dot = R0926ShopUI.Make("Dot", row);
            R0926ShopUI.Size(dot, 28f, 28f);
            R0926ShopUI.Box(dot, done ? S.ok : now ? S.violet : S.chipLine, 14f);
            var t = R0926ShopUI.Label(row, steps[i].Key, S.subSize, now ? S.ink : done ? S.sub : S.mute, TextAnchor.MiddleLeft, true, now ? FontStyle.Bold : FontStyle.Normal);
            R0926ShopUI.Flex(t);
            if (done && !string.IsNullOrEmpty(steps[i].Value)) R0926ShopUI.Label(row, steps[i].Value, S.smallSize, S.mute, TextAnchor.MiddleRight, false);
        }
        if (st == "paid" && counter)
            Small(Body, order["pay_first"].AsBool ? R0926ShopOrderText.Ko("카운터에서 결제하면 사장님이 받아 만들기 시작해요 — 30분 안에 결제하지 않으면 주문이 닫혀요")
                                                  : R0926ShopOrderText.Ko("사장님이 정해진 시간 안에 받지 않으면 자동으로 취소돼요"));
        else if (st == "paid") Small(Body, L("사장님이 정해진 시간 안에 받지 않으면 자동으로 취소되고 전액 돌려드려요", "If the owner doesn't accept in time, it's canceled and fully refunded", "店主が時間内に受け付けない場合は自動でキャンセルされ、全額返金します", "若店主未在规定时间内接单，将自动取消并全额退款", "Si el dueño no acepta a tiempo, se cancela y te devolvemos todo"));
    }

    private void BankCard(JSONNode bank)
    {
        string acc = R0926ShopApi.Str(bank["account"]);
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(card, R0926ShopOrderText.Ko("계좌이체로도 낼 수 있어요"), S.subSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        R0926ShopUI.Pair(card, R0926ShopApi.Str(bank["name"]), acc, S.subSize, S.sub, S.ink, true);
        R0926ShopUI.Pair(card, R0926ShopOrderText.Ko("예금주"), R0926ShopApi.Str(bank["holder"]), S.smallSize, S.sub, S.ink);
        R0926ShopUI.Pair(card, R0926ShopOrderText.Ko("보낼 돈"), R0926ShopApi.Won(bank["amount"].AsLong), S.smallSize, S.sub, S.ink);
        Small(card, R0926ShopOrderText.Ko("이체했으면 가게에서 주문 번호를 말해 주세요 — 사장님이 확인해요"));
        R0926ShopUI.Ghost(card, R0926ShopOrderText.Ko("계좌번호 복사"), S.ink, () =>
        {
            GUIUtility.systemCopyBuffer = acc;
            R0926ShopApi.Toast(R0926ShopOrderText.Ko("계좌번호를 복사했어요"));
        });
    }

    private void ClosedBand()
    {
        var band = Band(Body, R0926ShopApi.Str(order["status_text"]), S.yellowBox, S.yellowInk);
        string reason = R0926ShopApi.Str(order["reject_reason"]);
        if (!string.IsNullOrEmpty(reason)) R0926ShopUI.Label(band, reason, S.subSize, S.yellowInk, TextAnchor.UpperLeft);
        var r = order["refund"];
        if (!R0926ShopApi.Obj(r)) return;
        var card = R0926ShopUI.Card(Body);
        long amount = r["amount"].AsLong, credit = r["credit"].AsLong;
        if (amount > 0) R0926ShopUI.Label(card, string.Format(L("낸 돈 {0}은 자동으로 돌려드려요 — 카드사에 따라 3~5일 걸려요", "The {0} you paid will be refunded automatically — 3–5 days depending on your card", "お支払いの{0}は自動で返金されます — カード会社により3〜5日かかります", "已付的{0}将自动退还 — 视发卡机构需3~5天", "Te devolveremos {0} automáticamente — tarda 3 a 5 días según tu tarjeta"), R0926ShopApi.Won(amount)), S.subSize, S.ink, TextAnchor.UpperLeft);
        if (credit > 0) R0926ShopUI.Label(card, string.Format(L("단골 크레딧 {0}은 되돌려 놓았어요", "{0} store credit has been restored", "常連クレジット{0}を戻しました", "常去店铺余额{0}已退回", "Devolvimos {0} de crédito"), R0926ShopApi.Won(credit)), S.subSize, S.ink, TextAnchor.UpperLeft);
        if (r["coupon"].AsBool) R0926ShopUI.Label(card, L("쿠폰도 되돌려 놓았어요", "Your coupon was restored too", "クーポンも戻しました", "优惠券也已退回", "También devolvimos tu cupón"), S.subSize, S.ink, TextAnchor.UpperLeft);
    }

    private void Money()
    {
        long off = order["coupon_off"].AsLong, credit = order["credit_used"].AsLong, pay = order["pay_amount"].AsLong;
        if (off == 0 && credit == 0) return;
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Pair(card, R0926ShopOrderText.Subtotal, R0926ShopApi.Won(order["subtotal"].AsLong), S.smallSize, S.sub, S.ink);
        if (off > 0) R0926ShopUI.Pair(card, R0926ShopOrderText.Coupon, "−" + R0926ShopApi.Won(off), S.smallSize, S.sub, S.ink);
        if (credit > 0) R0926ShopUI.Pair(card, R0926ShopOrderText.Credit, "−" + R0926ShopApi.Won(credit), S.smallSize, S.sub, S.ink);
        string payLabel = R0926ShopApi.Str(order["pay_at"]) != "counter" ? L("카드로 낸 돈", "Paid by card", "カード払い", "刷卡金额", "Pagado con tarjeta")
                        : order["counter_paid"].AsBool ? R0926ShopOrderText.Ko("카운터에서 낸 돈") : R0926ShopOrderText.Ko("카운터에서 낼 돈");
        R0926ShopUI.Pair(card, payLabel, R0926ShopApi.Won(pay), S.subSize, S.ink, S.ink, true);
    }

    private void AskCancel()
    {
        Host?.Ask(R0926ShopOrderText.AskCancelTitle, R0926ShopApi.Str(order["pay_at"]) == "counter" ? R0926ShopOrderText.Ko("주문이 취소돼요 — 카운터에서 낼 돈도 없어요")
            : order["paid_at"].Value.Length > 0
                ? L("낸 돈은 전액 자동으로 돌려드려요", "You'll get a full refund automatically", "お支払い分は全額自動で返金します", "已付款项将全额自动退还", "Te devolvemos todo automáticamente")
                : L("결제 전이라 낸 돈은 없어요", "You haven't paid yet", "支払い前なので請求はありません", "尚未付款，不会扣费", "Aún no has pagado"),
            R0926ShopOrderText.CancelOrder, Cancel, R0926ShopOrderText.Keep, null, true);
    }

    private void Cancel()
    {
        if (sending) return;
        sending = true;
        Post("/api/shop/orders/" + UnityWebRequest.EscapeURL(No) + "/cancel", null, (code, j) =>
        {
            sending = false;
            if (R0926ShopApi.Ok(code, j))
            {
                R0926ShopOrders.Track(j["order"]);
                Set(j["order"]);
                if (!j["repeat"].AsBool && R0926ShopApi.Str(j["order"]["status"]) == "canceled") R0926ShopApi.Info(R0926ShopOrderText.Canceled);
                return;
            }
            R0926ShopApi.Warn(code, j);
            Load();
        }, true);
    }

    private void Received()
    {
        if (sending) return;
        sending = true;
        Post("/api/shop/orders/" + UnityWebRequest.EscapeURL(No) + "/received", null, (code, j) =>
        {
            sending = false;
            if (R0926ShopApi.Ok(code, j))
            {
                R0926ShopOrders.Track(j["order"]);
                R0926ShopBell.StopFor(No);
                Set(j["order"]);
                return;
            }
            R0926ShopApi.Warn(code, j);
            Load();
        }, true);
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>B11 받음 — 끝. 같은 걸로 다시 (같은 메뉴 · 옵션을 담고 장바구니로) · 단골 되기 (선결제를 켠 가게만)</summary>
public class R0926ShopDonePage : R0926ShopPage
{
    private readonly JSONNode order;
    private bool asked, prepaidOk;

    public R0926ShopDonePage(JSONNode order) { this.order = order; }

    public override string Title => L("주문 끝", "Order complete", "注文完了", "订单完成", "Pedido completo");

    private string ShopId => R0926ShopApi.Str(order["shop"]["id"]);
    private string ShopName => R0926ShopApi.Str(order["shop"]["name"]);

    protected override void Build()
    {
        if (!asked)
        {
            asked = true;
            Get("/api/shop/" + UnityWebRequest.EscapeURL(ShopId) + "/summary", (code, j) =>
            {
                if (!R0926ShopApi.Ok(code, j)) return;
                var s = R0926ShopSummary.Parse(j);
                R0926ShopWindow.Remember(s);
                prepaidOk = s.prepaidButton && s.prepaidOpen && !s.regular;
                if (prepaidOk) Rebuild();
            });
        }
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(card, L("주문을 받았어요", "You got your order", "注文を受け取りました", "已取餐", "Recibiste tu pedido"), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        string at = R0926ShopApi.Hm(R0926ShopApi.Str(order["done_at"]));
        R0926ShopUI.Label(card, R0926ShopApi.Str(order["call_no"]) + " · " + R0926ShopOrderText.Received + (string.IsNullOrEmpty(at) ? "" : " " + at), S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Divider(card);
        foreach (JSONNode n in R0926ShopApi.Arr(order["items"]))
            R0926ShopUI.Pair(card, R0926ShopApi.Str(n["name"]) + " " + n["qty"].AsInt, R0926ShopApi.Won(n["total"].AsLong), S.subSize, S.ink, S.ink);
        R0926ShopUI.Divider(card);
        R0926ShopUI.Pair(card, L("낸 돈", "Total paid", "支払額", "实付", "Total pagado"), R0926ShopApi.Won(order["pay_amount"].AsLong), S.bodySize, S.ink, S.ink, true);
        long credit = order["credit_used"].AsLong, off = order["coupon_off"].AsLong;
        if (credit > 0) Small(card, string.Format(L("단골 크레딧 {0} 씀", "Used {0} store credit", "常連クレジット {0} 使用", "使用余额 {0}", "Usaste {0} de crédito"), R0926ShopApi.Won(credit)));
        if (off > 0) Small(card, string.Format(L("쿠폰 {0} 씀", "Used a {0} coupon", "クーポン {0} 使用", "使用优惠券 {0}", "Usaste un cupón de {0}"), R0926ShopApi.Won(off)));

        var row = R0926ShopUI.Make("Buttons", Bottom);
        var h = R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
        h.childForceExpandWidth = true;
        R0926ShopUI.Ghost(row, L("같은 걸로 다시", "Order again", "同じものをもう一度", "再来一单", "Pedir lo mismo"), S.ink, Again, S.ctaH);
        if (prepaidOk) R0926ShopUI.Cta(row, L("단골 되기", "Become a regular", "常連になる", "成为常客", "Hazte habitual"), S.gold, S.goldInk, () => Host?.Push(new R0926ShopPrepaidPage(ShopId, ShopName)));
        if (prepaidOk) Small(Body, L("「단골 되기」는 선결제를 켠 가게에서만 보여요", "“Become a regular” only shows at stores with prepaid on", "「常連になる」は前払いを有効にしたお店にだけ表示されます", "「成为常客」仅在开启预付的店铺显示", "«Hazte habitual» solo aparece en tiendas con prepago"));
    }

    private void Again()
    {
        if (Host == null) return;
        R0926ShopCart.FromOrder(order);
        var menu = new R0926ShopMenuPage(ShopId, ShopName);
        Host.ResetTo(menu);
        Host.Push(new R0926ShopCartPage(menu));
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>주문 화면들이 같이 쓰는 문구 (기기 언어)</summary>
internal static class R0926ShopOrderText
{
    public static string Subtotal => L("메뉴 합계", "Subtotal", "メニュー合計", "菜单合计", "Subtotal");
    public static string Coupon => L("쿠폰", "Coupon", "クーポン", "优惠券", "Cupón");
    public static string Credit => L("단골 크레딧", "Store credit", "常連クレジット", "常去店铺余额", "Crédito");
    /// <summary>「12,600원 결제하기」 — {0} = 금액</summary>
    public static string PayFmt => L("{0} 결제하기", "Pay {0}", "{0} 支払う", "支付 {0}", "Pagar {0}");
    public static string CancelOrder => L("주문 취소", "Cancel order", "注文をキャンセル", "取消订单", "Cancelar pedido");
    public static string Keep => L("그대로 두기", "Keep it", "そのままにする", "保留", "Mantener");
    public static string AskCancelTitle => L("주문을 취소할까요?", "Cancel this order?", "注文をキャンセルしますか？", "要取消订单吗？", "¿Cancelar el pedido?");
    public static string Canceled => L("주문을 취소했어요", "Order canceled", "注文をキャンセルしました", "订单已取消", "Pedido cancelado");
    public static string Received => L("받음", "Received", "受け取り済み", "已取餐", "Recogido");
    /// <summary>12-06 이후 새 문구는 한국어만 — 번역은 대표님이 「번역해줘」 하실 때 (CLAUDE.md 2.0.7)</summary>
    public static string Ko(string ko) => ko;

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}

/// <summary>
/// 위아래로 굴려 고르는 바퀴 — 가운데 줄이 고른 것 · 놓으면 가장 가까운 줄로 붙는다 · 줄을 누르면 그 줄로 굴러간다
/// (12-06 대표님 「예약시간에 있어서 … 그냥 대충 스크롤 해서 시간 … 분단위 없애고 시간단위로만 하자」). 내용 위끝 = 첫 줄이 가운데 · 줄 하나 = rowH
/// </summary>
public class R0926ShopWheel : ScrollRect
{
    public float rowH = 120f;
    public Color onInk = Color.white, offInk = Color.gray;
    public readonly List<Text> labels = new List<Text>();
    public Action<int> changed;
    /// <summary>지금 가운데 줄</summary>
    public int At { get; private set; } = -1;

    private bool held;
    private float? snap;

    public override void OnBeginDrag(PointerEventData e)
    {
        base.OnBeginDrag(e);
        held = true;
        snap = null;
    }

    public override void OnEndDrag(PointerEventData e)
    {
        base.OnEndDrag(e);
        held = false;
    }

    /// <summary>k 번째 줄을 가운데로 — now 면 바로 (굴러가지 않고)</summary>
    public void Go(int k, bool now)
    {
        if (labels.Count == 0 || content == null) return;
        k = Mathf.Clamp(k, 0, labels.Count - 1);
        StopMovement();
        snap = k * rowH;
        if (!now) return;
        snap = null;
        content.anchoredPosition = new Vector2(content.anchoredPosition.x, k * rowH);
        Paint(k * rowH);
        Pick(k);
    }

    protected override void LateUpdate()
    {
        base.LateUpdate();
        if (!Application.isPlaying || content == null || labels.Count == 0) return;
        float y = content.anchoredPosition.y, max = (labels.Count - 1) * rowH;
        if (!held)
        {
            if (snap == null && Mathf.Abs(velocity.y) < rowH * 3f && y > -1f && y < max + 1f)
                snap = Mathf.Clamp(Mathf.Round(y / rowH), 0f, labels.Count - 1) * rowH;
            if (snap != null)
            {
                velocity = Vector2.zero;
                y = Mathf.Lerp(y, snap.Value, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
                if (Mathf.Abs(y - snap.Value) < 0.5f) y = snap.Value;
                content.anchoredPosition = new Vector2(content.anchoredPosition.x, y);
            }
        }
        Paint(y);
        Pick(Mathf.Clamp(Mathf.RoundToInt(y / rowH), 0, labels.Count - 1));
    }

    private void Pick(int k)
    {
        if (k == At) return;
        At = k;
        changed?.Invoke(k);
    }

    // 가운데 줄은 진하게 · 멀수록 옅고 조금 작게
    private void Paint(float y)
    {
        for (int i = 0; i < labels.Count; i++)
        {
            var t = labels[i];
            if (t == null) continue;
            float d = Mathf.Abs(i * rowH - y) / rowH;
            t.color = Color.Lerp(onInk, offInk, Mathf.Clamp01(d));
            float k = Mathf.Lerp(1f, 0.86f, Mathf.Clamp01(d * 0.5f));
            t.rectTransform.localScale = new Vector3(k, k, 1f);
        }
    }
}
