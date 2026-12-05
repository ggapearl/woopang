using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

// 받는 방법 · 주문 확인 · 결제 · 주문 상태 · 받음 — 흐름 documents/woopang_next_flow.html B6 · B7 · B8 · B9 · B11.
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
            if (how == "table") return "매장 · " + (string.IsNullOrEmpty(tableLabel) ? "테이블" : tableLabel);
            string when = string.IsNullOrEmpty(pickup) ? "지금" : pickupLabel;
            return (how == "bell" ? "매장 · 진동벨" : "포장") + " · " + when;
        }
    }
}

/// <summary>B6 받는 방법 — 매장에서(진동벨) / 포장 · 지금 / 시간 정하기(시간 단위 바퀴) · 사장님께 한마디
/// (12-06 대표님 「기본적으로 '포장' 말고 매장에서 먹는 것이 먼저 나오도록 해주고, 예약시간에 있어서 … 그냥 대충 스크롤 해서 … 분단위 없애고 시간단위로만 하자」)</summary>
public class R0926ShopHowPage : R0926ShopPage
{
    private readonly R0926ShopMenuPage menuPage;
    private readonly R0926ShopOrderDraft draft;
    private readonly List<JSONNode> slots = new List<JSONNode>();
    private bool asked, loading, failed, pickTime;
    private bool nowOk = true;
    private int prepMin;
    private R0926ShopWheel wheel;
    private readonly List<JSONNode> hours = new List<JSONNode>();

    /// <summary>플레이 시험 — 고른 받는 방법 · 고른 시간 글 (시간 정하기가 아니면 null) · 시간 바퀴</summary>
    public string How => draft.how;
    public string PickLabel => pickTime ? draft.pickupLabel : null;
    public R0926ShopWheel Wheel => wheel;

    public R0926ShopHowPage(R0926ShopMenuPage menuPage)
    {
        this.menuPage = menuPage;
        var m = menuPage.Menu;
        draft = new R0926ShopOrderDraft { shopId = m.shopId, shopName = m.shopName, how = m.howBell ? "bell" : "takeout" };
        prepMin = m.prepMin;
        nowOk = m.state != "closed";
        pickTime = !nowOk;
    }

    public override string Title => "어떻게 받을까요?";

    protected override void Shown(bool first)
    {
        if (!first) LoadSlots();   // 주문 확인에서 돌아왔다 (그 칸이 찼다 · 영업이 끝났다)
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
            Rebuild();
        });
    }

    private bool HasFreeSlot(string at)
    {
        foreach (var s in slots) if (R0926ShopApi.Str(s["at"]) == at) return !s["full"].AsBool;
        return false;
    }

    private string Eta() => DateTime.Now.AddMinutes(Mathf.Max(5, prepMin)).ToString("HH:mm");

    protected override void Build()
    {
        if (!asked) { asked = true; LoadSlots(); }
        var m = menuPage.Menu;
        var hows = new List<string>();
        if (m.howBell) hows.Add("bell");         // 매장에서 먼저 (12-06)
        if (m.howTakeout) hows.Add("takeout");
        if (hows.Count == 0) { Note(Body, "지금은 앱으로 받는 방법이 없어요 — 가게에 직접 물어봐 주세요"); return; }
        if (!hows.Contains(draft.how)) draft.how = hows[0];

        if (hows.Count > 1)
        {
            var labels = new string[hows.Count];
            for (int i = 0; i < hows.Count; i++) labels[i] = hows[i] == "takeout" ? "포장" : "매장에서";
            R0926ShopUI.Segment(Body, labels, hows.IndexOf(draft.how), k => { draft.how = hows[k]; Rebuild(); });
        }
        else Head(Body, draft.how == "takeout" ? "포장" : "매장에서");

        if (draft.how == "bell")
        {
            var card = R0926ShopUI.Card(Body);
            R0926ShopUI.Label(card, "진동벨 — 주문번호로 불러요", S.bodySize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            Small(card, "자리로 가져다 주는 테이블 주문은 테이블에 있는 QR을 찍어 주세요");
            if (hows.Contains("takeout") && Far())
                Note(Body, "가게에서 먼 것 같아요. 포장으로 바꿀까요?", "포장으로", () => { draft.how = "takeout"; Rebuild(); });
        }

        Head(Body, "언제");
        if (nowOk)
        {
            var row = R0926ShopUI.Make("When", Body);
            var flow = row.gameObject.AddComponent<R0926ShopFlow>();
            flow.spacing = S.rowGap;
            R0926ShopUI.Chip(row, "지금 — " + Eta() + "쯤", !pickTime, () => { pickTime = false; draft.pickup = null; Rebuild(); });
            R0926ShopUI.Chip(row, "시간 정하기", pickTime, () => { pickTime = true; Rebuild(); });
        }
        else Small(Body, "지금은 영업 시간이 아니에요 — 받을 시간을 정해 주세요", S.pinkText);
        if (pickTime) Slots();

        Head(Body, "사장님께 한마디 (선택)");
        R0926ShopUI.Input(Body, "얼음 적게 주세요", 50, draft.note, v => draft.note = v);
        Small(Body, "50자까지");

        R0926ShopUI.Cta(Bottom, "다음", S.pink, Color.white, Next);
    }

    // 받을 시간 — 위아래로 굴리는 바퀴 · 가운데 줄이 고른 시간. 서버의 10분 칸 가운데 「정각」만 (다 찬 시간은 뺀다)
    private void Slots()
    {
        wheel = null;
        if (loading && slots.Count == 0) { Small(Body, "시간을 불러오는 중이에요"); return; }
        if (failed && slots.Count == 0) { Note(Body, "시간을 불러오지 못했어요", "다시 불러오기", () => { LoadSlots(); Rebuild(); }); return; }
        hours.Clear();
        foreach (var s in slots)
            if (!s["full"].AsBool && Hour(s) >= 0 && R0926ShopApi.Str(s["label"]).EndsWith(":00")) hours.Add(s);
        if (hours.Count == 0) { Small(Body, "오늘 · 내일 고를 수 있는 시간이 없어요"); return; }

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
            var t = R0926ShopUI.Label(row, Day(hours[i]) + "  " + Hour(hours[i]) + "시", S.bodySize, S.mute, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            R0926ShopUI.Stretch((RectTransform)t.transform);
            R0926ShopUI.Tap(row, () => wheel?.Go(k, false));
            wheel.labels.Add(t);
        }
        var list = hours;
        wheel.changed = k =>
        {
            if (k < 0 || k >= list.Count) return;
            draft.pickup = R0926ShopApi.Str(list[k]["at"]);
            draft.pickupLabel = (Day(list[k]) == "오늘" ? "" : Day(list[k]) + " ") + Hour(list[k]) + "시";
        };
        int at = 0;
        for (int i = 0; i < hours.Count; i++) if (R0926ShopApi.Str(hours[i]["at"]) == draft.pickup) at = i;
        wheel.Go(at, true);
        Small(Body, "위아래로 굴려 받을 시간을 골라 주세요");
    }

    private static string Day(JSONNode s) => R0926ShopApi.Str(s["day"]);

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

    private void Next()
    {
        string block = menuPage.Block;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        if (R0926ShopCart.Count == 0) { Host.PopTo(p => p == menuPage); return; }
        if (pickTime && string.IsNullOrEmpty(draft.pickup)) { R0926ShopApi.Toast("받을 시간을 골라 주세요"); return; }
        if (!pickTime) { draft.pickup = null; draft.pickupLabel = Eta(); }
        draft.note = (draft.note ?? "").Trim();
        Host.NeedLogin(this, () => Host.Push(new R0926ShopConfirmPage(menuPage, draft)));
    }
}

/// <summary>B7 주문 확인 — 받는 방법 · 메뉴 · 결제 수단(카드 · 단골 크레딧 · 쿠폰) · 환불 규칙 확인 · 결제하기</summary>
public class R0926ShopConfirmPage : R0926ShopPage
{
    private readonly R0926ShopMenuPage menuPage;
    private readonly R0926ShopOrderDraft draft;
    private bool askedMine, useCredit = true, agree, sending;
    private long balance;
    private int couponId;
    private readonly List<JSONNode> coupons = new List<JSONNode>();

    public R0926ShopConfirmPage(R0926ShopMenuPage menuPage, R0926ShopOrderDraft draft)
    {
        this.menuPage = menuPage;
        this.draft = draft;
    }

    public override string Title => "주문 확인";

    private void LoadMine()
    {
        Get("/api/prepaid/" + UnityWebRequest.EscapeURL(draft.shopId) + "/mine", (code, j) =>
        {
            if (!R0926ShopApi.Ok(code, j)) return;   // 단골이 아니다 · 못 물었다 — 카드로만
            balance = j["balance"].AsLong;
            coupons.Clear();
            foreach (JSONNode c in R0926ShopApi.Arr(j["coupons"]))
                if (c["usable"].AsBool && R0926ShopApi.Str(c["kind"]) == "coupon") coupons.Add(c);
            if (couponId != 0 && Coupon() == null) couponId = 0;
            Rebuild();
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
        if (pay > 0 && pay < 100 && credit > 0)   // 카드 최소 결제 100원 — 서버와 같게
        {
            long back = Math.Min(credit, 100 - pay);
            credit -= back;
            pay += back;
        }
    }

    protected override void Build()
    {
        if (!askedMine) { askedMine = true; LoadMine(); }
        if (R0926ShopCart.Count == 0) { Note(Body, "장바구니가 비었어요"); return; }

        var head = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(head, draft.shopName + " · " + draft.HowText, S.bodySize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        if (!string.IsNullOrEmpty(draft.note)) Small(head, "사장님께 — " + draft.note);
        R0926ShopUI.Divider(head);
        foreach (var ln in R0926ShopCart.Lines)
        {
            R0926ShopUI.Pair(head, ln.name + " " + ln.qty, R0926ShopApi.Won(ln.Total), S.subSize, S.ink, S.ink);
            if (ln.optNames.Count > 0) Small(head, ln.OptText);
        }

        Amounts(out long sub, out long off, out long credit, out long pay);

        Head(Body, "결제 수단");
        var how = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(how, "카드 · 간편결제", S.bodySize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        Small(how, "결제창에서 골라요");
        if (balance > 0)
            R0926ShopUI.CheckRow(Body, "단골 크레딧 " + R0926ShopApi.Won(balance) + " — 먼저 쓰기", useCredit, v => { useCredit = v; Rebuild(); });
        var cp = Usable();
        if (cp != null)
        {
            int id = cp["id"].AsInt;
            R0926ShopUI.CheckRow(Body, "쿠폰 " + R0926ShopApi.Str(cp["title"]) + " — 이 주문에 쓰기", couponId == id, v => { couponId = v ? id : 0; Rebuild(); });
        }

        var sum = R0926ShopUI.Card(Body);
        R0926ShopUI.Pair(sum, "메뉴 합계", R0926ShopApi.Won(sub), S.subSize, S.sub, S.ink);
        if (off > 0) R0926ShopUI.Pair(sum, "쿠폰", "−" + R0926ShopApi.Won(off), S.subSize, S.sub, S.ink);
        if (credit > 0) R0926ShopUI.Pair(sum, "단골 크레딧", "−" + R0926ShopApi.Won(credit), S.subSize, S.sub, S.ink);
        R0926ShopUI.Divider(sum);
        R0926ShopUI.Pair(sum, "결제할 돈", R0926ShopApi.Won(pay), S.bodySize, S.ink, S.ink, true);
        if (pay == 0) Small(Body, "단골 크레딧 · 쿠폰으로 다 내요 — 결제창 없이 바로 주문돼요");
        else if (credit > 0) Small(Body, "크레딧이 모자라면 나머지만 카드로");

        Small(Body, "사장님이 받기 전에는 취소하면 전액 돌려드려요 · 사장님이 정해진 시간 안에 받지 않거나 거절하면 자동으로 전액 돌려드려요 · 받은 뒤에는 가게에 직접 말씀해 주세요");
        R0926ShopUI.CheckRow(Body, "주문 내용 · 환불 규칙을 확인했어요", agree, v => { agree = v; Rebuild(); });

        string label = pay > 0 ? R0926ShopApi.Won(pay) + " 결제하기" : "주문하기";
        R0926ShopUI.Cta(Bottom, label, agree ? S.pink : S.chipLine, agree ? Color.white : S.mute, Submit);
    }

    private void Submit()
    {
        if (sending) return;
        if (!agree) { R0926ShopApi.Toast("주문 내용 · 환불 규칙을 확인해 주세요"); return; }
        string block = menuPage.Block;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        if (R0926ShopCart.Count == 0) { Host.PopTo(p => p == menuPage); return; }
        sending = true;
        var body = new JSONObject();
        body["shop"] = draft.shopId;
        body["how"] = draft.how;
        body["items"] = R0926ShopCart.ToOrder();
        body["idem"] = draft.idem;
        if (draft.how == "table") body["table"] = draft.table ?? "";
        else body["pickup"] = string.IsNullOrEmpty(draft.pickup) ? "now" : draft.pickup;
        if (!string.IsNullOrEmpty(draft.note)) body["note"] = draft.note;
        if (couponId != 0) body["coupon"] = couponId;
        if (useCredit && balance > 0) body["use_credit"] = true;
        Host.Busy("주문을 넣는 중이에요");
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
            R0926ShopCart.Clear();   // 크레딧 · 쿠폰으로 다 냈다 — 결제창 없이 바로 주문 상태로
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
                    R0926ShopApi.Toast((gone.Count > 0 ? string.Join(", ", gone) : "고른 메뉴") + " — 방금 품절돼 장바구니에서 뺐어요");
                    menuPage.Reload();
                    if (R0926ShopCart.Count == 0) Host.PopTo(p => p == menuPage);
                    else Rebuild();
                    return;
                }
            case "price_changed":
                R0926ShopCart.ApplyPrices(j["lines"]);
                menuPage.Reload();
                Rebuild();
                Host.Ask("가격이 바뀌었어요", "새 금액으로 다시 셈했어요 — 확인하고 다시 눌러 주세요", "확인", null, "");
                return;
            case "closed_now":
            case "slot_full":
            case "bad_pickup":
            case "how_off":
            case "not_for_how":
                R0926ShopApi.Warn(code, j);
                if (!Host.PopTo(p => p is R0926ShopHowPage)) { menuPage.Reload(); Host.PopTo(p => p == menuPage); }
                return;
            case "not_accepting":
            case "shop_gone":
            case "paused":
            case "not_found":
                R0926ShopApi.Warn(code, j, "지금은 주문을 받지 않는 가게예요");
                menuPage.Reload();
                Host.PopTo(p => p == menuPage);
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
                askedMine = false;
                Rebuild();
                return;
            case "option_required":
            case "option_too_many":
            case "bad_items":
            case "bad_options":
                R0926ShopApi.Warn(code, j, "메뉴를 다시 확인해 주세요");
                menuPage.Reload();
                Host.PopTo(p => p is R0926ShopCartPage);
                return;
        }
        R0926ShopApi.Warn(code, j);
    }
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

    public override string Title => "결제";

    protected override void Build()
    {
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(card, target.shopName, S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Label(card, R0926ShopApi.Won(target.amount), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        Small(card, "결제창에서 결제를 마치면 앱으로 돌아와요 — 결제가 끝났는지는 서버에 다시 물어 확인해요");
        R0926ShopUI.Cta(Bottom, "결제창 열기", S.pink, Color.white, OpenPay);
        R0926ShopUI.Ghost(Bottom, target.kind == "order" ? "주문 취소" : "그만두기", S.sub, AskCancel);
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
                if (back) R0926ShopApi.Warn(code, j, "결제를 확인하지 못했어요 — 잠시 뒤 다시 확인해요");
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
                    R0926ShopApi.Toast(target.kind == "order" ? "결제 시간이 지나 주문이 닫혔어요 — 다시 주문해 주세요" : "그사이 한도 · 모집이 차서 결제를 취소했어요 — 낸 돈은 돌려드려요");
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
                R0926ShopApi.Toast("결제 시간이 지났어요 — 다시 해 주세요");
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
        Host.Ask("결제를 마치지 않았어요", "결제창을 다시 열거나 " + (target.kind == "order" ? "주문을 취소할 수 있어요" : "그만둘 수 있어요"),
            "다시 결제", () => { asking = false; OpenPay(); },
            target.kind == "order" ? "주문 취소" : "그만두기", () => { asking = false; Cancel(); });
    }

    private void AskCancel()
    {
        if (Host == null) return;
        if (target.kind != "order") { Cancel(); return; }
        Host.Ask("주문을 취소할까요?", "결제 전이라 낸 돈은 없어요 — 장바구니는 그대로 남아요", "주문 취소", Cancel, "그대로 두기", null, true);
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
                R0926ShopApi.Info("주문을 취소했어요");
                Close();
                return;
            }
            R0926ShopApi.Warn(code, j);
        }, true);
    }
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

    public override string Title => order != null ? (R0926ShopApi.Str(order["call_no"]) + " " + Short()) : "주문";

    private string Short()
    {
        switch (R0926ShopApi.Str(order["status"]))
        {
            case "created": return "결제 기다리는 중";
            case "paid": return "확인 기다리는 중";
            case "accepted": return "만드는 중";
            case "ready": return "준비 완료";
            case "done": return "받음";
            default: return "취소됨";
        }
    }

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
            if (order == null) { R0926ShopApi.Warn(code, j, "주문을 불러오지 못했어요"); if (code == 404) Close(); }
        });
    }

    protected override void Build()
    {
        if (!asked && order == null) { asked = true; Load(); }
        if (order == null) { Note(Body, "주문을 불러오는 중이에요"); return; }
        string st = R0926ShopApi.Str(order["status"]);
        bool closedState = st == "rejected" || st == "expired" || st == "canceled";
        bool table = R0926ShopApi.Str(order["how"]) == "table";

        var head = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(head, "주문 " + R0926ShopApi.Str(order["call_no"]), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        R0926ShopUI.Label(head, R0926ShopApi.Str(order["shop"]["name"]) + " · " + R0926ShopApi.Str(order["how_text"]), S.subSize, S.sub, TextAnchor.UpperLeft);
        Small(head, Lines() + " · " + R0926ShopApi.Won(order["subtotal"].AsLong));
        if (order["test"].AsBool) Small(head, "시험 주문 — 실제 돈은 나가지 않아요", S.pinkText);

        if (closedState) ClosedBand();
        else Steps(st, table);

        Money();

        if (st == "created")
        {
            string url = R0926ShopApi.Str(order["pay_url"]);
            if (!string.IsNullOrEmpty(url))
                R0926ShopUI.Cta(Bottom, R0926ShopApi.Won(order["pay_amount"].AsLong) + " 결제하기", S.pink, Color.white, () => Host?.Push(new R0926ShopPayPage(R0926ShopPayTarget.Order(order, url))));
        }
        if (st == "ready" && !table)
            R0926ShopUI.Cta(Bottom, "받았어요", S.pink, Color.white, Received);
        if (order["can_cancel"].AsBool)
            R0926ShopUI.Ghost(Bottom, "주문 취소", S.sub, AskCancel);
        else if (st == "accepted" || st == "ready")
        {
            string tel = R0926ShopWindow.Tel(R0926ShopApi.Str(order["shop"]["id"]));
            if (!string.IsNullOrEmpty(tel)) R0926ShopUI.Ghost(Bottom, "가게 전화", S.sub, () => Application.OpenURL("tel:" + tel));
            else Small(Body, "사장님이 이미 받았어요 — 바꾸거나 취소하려면 가게에 직접 말씀해 주세요");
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
        string eta = R0926ShopApi.Hm(R0926ShopApi.Str(order["ready_eta"]));
        var steps = new[]
        {
            new KeyValuePair<string, string>("결제 완료", R0926ShopApi.Hm(R0926ShopApi.Str(order["paid_at"]))),
            new KeyValuePair<string, string>(at <= 1 ? "사장님 확인 기다리는 중" : "사장님이 받았어요", R0926ShopApi.Hm(R0926ShopApi.Str(order["accepted_at"]))),
            new KeyValuePair<string, string>("만드는 중" + (!string.IsNullOrEmpty(eta) ? " — " + eta + " 전에 준비돼요" : ""), ""),
            new KeyValuePair<string, string>(table ? "준비 완료 — 곧 가져다 드려요" : "준비 완료 — 진동벨이 울려요", R0926ShopApi.Hm(R0926ShopApi.Str(order["ready_at"]))),
            new KeyValuePair<string, string>("받음", R0926ShopApi.Hm(R0926ShopApi.Str(order["done_at"]))),
        };
        var card = R0926ShopUI.Card(Body, S.rowGap);
        if (st == "created") R0926ShopUI.Label(card, "결제를 마치면 사장님께 주문이 가요", S.subSize, S.pinkText, TextAnchor.UpperLeft, true, FontStyle.Bold);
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
        if (st == "paid") Small(Body, "사장님이 정해진 시간 안에 받지 않으면 자동으로 취소되고 전액 돌려드려요");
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
        if (amount > 0) R0926ShopUI.Label(card, "낸 돈 " + R0926ShopApi.Won(amount) + "은 자동으로 돌려드려요 — 카드사에 따라 3~5일 걸려요", S.subSize, S.ink, TextAnchor.UpperLeft);
        if (credit > 0) R0926ShopUI.Label(card, "단골 크레딧 " + R0926ShopApi.Won(credit) + "은 되돌려 놓았어요", S.subSize, S.ink, TextAnchor.UpperLeft);
        if (r["coupon"].AsBool) R0926ShopUI.Label(card, "쿠폰도 되돌려 놓았어요", S.subSize, S.ink, TextAnchor.UpperLeft);
    }

    private void Money()
    {
        long off = order["coupon_off"].AsLong, credit = order["credit_used"].AsLong, pay = order["pay_amount"].AsLong;
        if (off == 0 && credit == 0) return;
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Pair(card, "메뉴 합계", R0926ShopApi.Won(order["subtotal"].AsLong), S.smallSize, S.sub, S.ink);
        if (off > 0) R0926ShopUI.Pair(card, "쿠폰", "−" + R0926ShopApi.Won(off), S.smallSize, S.sub, S.ink);
        if (credit > 0) R0926ShopUI.Pair(card, "단골 크레딧", "−" + R0926ShopApi.Won(credit), S.smallSize, S.sub, S.ink);
        R0926ShopUI.Pair(card, "카드로 낸 돈", R0926ShopApi.Won(pay), S.subSize, S.ink, S.ink, true);
    }

    private void AskCancel()
    {
        Host?.Ask("주문을 취소할까요?", order["paid_at"].Value.Length > 0 ? "낸 돈은 전액 자동으로 돌려드려요" : "결제 전이라 낸 돈은 없어요",
            "주문 취소", Cancel, "그대로 두기", null, true);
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
                if (!j["repeat"].AsBool && R0926ShopApi.Str(j["order"]["status"]) == "canceled") R0926ShopApi.Info("주문을 취소했어요");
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
}

/// <summary>B11 받음 — 끝. 같은 걸로 다시 (같은 메뉴 · 옵션을 담고 장바구니로) · 단골 되기 (선결제를 켠 가게만)</summary>
public class R0926ShopDonePage : R0926ShopPage
{
    private readonly JSONNode order;
    private bool asked, prepaidOk;

    public R0926ShopDonePage(JSONNode order) { this.order = order; }

    public override string Title => "주문 끝";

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
        R0926ShopUI.Label(card, "주문을 받았어요", S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        string at = R0926ShopApi.Hm(R0926ShopApi.Str(order["done_at"]));
        R0926ShopUI.Label(card, R0926ShopApi.Str(order["call_no"]) + " · 받음" + (string.IsNullOrEmpty(at) ? "" : " " + at), S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Divider(card);
        foreach (JSONNode n in R0926ShopApi.Arr(order["items"]))
            R0926ShopUI.Pair(card, R0926ShopApi.Str(n["name"]) + " " + n["qty"].AsInt, R0926ShopApi.Won(n["total"].AsLong), S.subSize, S.ink, S.ink);
        R0926ShopUI.Divider(card);
        R0926ShopUI.Pair(card, "낸 돈", R0926ShopApi.Won(order["pay_amount"].AsLong), S.bodySize, S.ink, S.ink, true);
        long credit = order["credit_used"].AsLong, off = order["coupon_off"].AsLong;
        if (credit > 0) Small(card, "단골 크레딧 " + R0926ShopApi.Won(credit) + " 씀");
        if (off > 0) Small(card, "쿠폰 " + R0926ShopApi.Won(off) + " 씀");

        var row = R0926ShopUI.Make("Buttons", Bottom);
        var h = R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
        h.childForceExpandWidth = true;
        R0926ShopUI.Ghost(row, "같은 걸로 다시", S.ink, Again, S.ctaH);
        if (prepaidOk) R0926ShopUI.Cta(row, "단골 되기", S.gold, S.goldInk, () => Host?.Push(new R0926ShopPrepaidPage(ShopId, ShopName)));
        if (prepaidOk) Small(Body, "「단골 되기」는 선결제를 켠 가게에서만 보여요");
    }

    private void Again()
    {
        if (Host == null) return;
        R0926ShopCart.FromOrder(order);
        var menu = new R0926ShopMenuPage(ShopId, ShopName);
        Host.ResetTo(menu);
        Host.Push(new R0926ShopCartPage(menu));
    }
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
