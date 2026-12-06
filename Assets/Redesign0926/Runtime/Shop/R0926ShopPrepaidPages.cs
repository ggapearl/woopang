using System;
using System.Collections.Generic;
using System.Globalization;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using static R0926ShopPrepaid;

// 단골 선결제 — D1 소개 → D2 상품 고르기 → D3 확인 · 약관 → B8 결제(주문과 같은 결제 화면) → 결과.
// D4 가게 창 분홍 알약의 잔액 시트 · D6 가게별 크레딧 · 쿠폰 · 돌려받기 · 계산대 쿠폰 쓰기.
// 상품 · 금액 · 한도는 모두 서버가 정하고 다시 센다 (사장님이 정한 상품 · 1인 100만 원 · 모집 총액). 투자가 아니라 이 가게에서만 쓰는 선결제 크레딧이다.

/// <summary>단골 선결제 공통 — 글 모양 · 바뀜 알림 · 잔액 시트(D4)</summary>
public static class R0926ShopPrepaid
{
    /// <summary>선결제 · 환불 · 쿠폰 쓰기로 크레딧이 바뀌었다 (프로필 「단골」 칸 · 가게 창 알약이 다시 묻는다)</summary>
    public static event Action Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Changed = null;

    public static void Touch(string shopId)
    {
        R0926ShopWindow.Forget(shopId);
        try { Changed?.Invoke(); }
        catch (Exception e) { Debug.LogWarning("[Shop] 단골 바뀜: " + e.Message); }
    }

    private static R0926ShopStyle S => R0926ShopStyle.I;

    /// <summary>기기 언어 문구 (ko · en · ja · zh · es) — 가게 화면 파일들이 using static 으로 쓴다</summary>
    internal static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    /// <summary>345000 → 「34만 5천 원」 · 50000 → 「5만 원」 · 9000 → 「9,000원」 (한국어가 아니면 ₩345,000 처럼)</summary>
    public static string Man(long v)
    {
        if (R0926LocalizedText.Lang() != "ko") return string.Format(L("{0}원", "₩{0}", "{0}ウォン", "{0}韩元", "₩{0}"), R0926ShopApi.Comma(v));   // 「만 · 천」 읽기는 한국어만
        if (v < 10000) return R0926ShopApi.Won(v);
        long man = v / 10000, rest = v % 10000;
        string tail = rest == 0 ? "" : (rest % 1000 == 0 ? " " + (rest / 1000) + "천" : " " + R0926ShopApi.Comma(rest));
        return R0926ShopApi.Comma(man) + "만" + tail + " 원";
    }

    /// <summary>10 → 「+10%」 · 12.5 → 「+12.5%」</summary>
    public static string Pct(double p)
    {
        string n = Math.Abs(p - Math.Round(p)) < 0.05 ? Math.Round(p).ToString("0", CultureInfo.InvariantCulture) : p.ToString("0.0", CultureInfo.InvariantCulture);
        return "+" + n + "%";
    }

    /// <summary>D4 — 가게 창 분홍 알약 → 크레딧 · 쿠폰 · 자세히</summary>
    public static void Mini(R0926ShopSheet sheet, R0926ShopSummary s)
    {
        if (sheet == null || s == null) return;
        sheet.OpenSheet(m =>
        {
            R0926ShopUI.Label(m.Content, string.Format(L("{0} 단골", "Regular at {0}", "{0}の常連", "{0} 常客", "Habitual de {0}"), s.name), S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            R0926ShopUI.Pair(m.Content, L("크레딧", "Credit", "クレジット", "余额", "Crédito"), R0926ShopApi.Won(s.regularBalance), S.bodySize, S.sub, S.ink, true);
            R0926ShopUI.Pair(m.Content, L("쿠폰", "Coupons", "クーポン", "优惠券", "Cupones"), s.regularCoupons > 0 ? string.Format(L("{0}장", "{0}", "{0}枚", "{0}张", "{0}"), s.regularCoupons) : L("없음", "None", "なし", "无", "Ninguno"), S.bodySize, S.sub, S.ink, true);
            R0926ShopUI.Label(m.Content, L("앱으로 주문하면 결제할 때 크레딧 · 쿠폰을 먼저 쓸 수 있어요", "Order in the app to use credit and coupons first at checkout", "アプリで注文すると、支払い時にクレジット・クーポンを先に使えます", "在应用内下单时，可先使用余额和优惠券", "Pide en la app y usa primero tu crédito y cupones al pagar"), S.smallSize, S.mute, TextAnchor.UpperLeft);
            R0926ShopUI.Space(m.Content, S.rowGap);
            R0926ShopUI.Ghost(m.Content, L("자세히 · 쓴 내역 · 돌려받기 ›", "Details · History · Refund ›", "詳細・利用履歴・払い戻し ›", "详情 · 使用记录 · 退款 ›", "Detalles · Historial · Reembolso ›"), S.ink,
                () => sheet.CloseModal(m, () => sheet.ResetTo(new R0926ShopRegularPage(s.id, s.name))), S.ctaH);
            if (s.prepaidOpen && !s.Gone)
                R0926ShopUI.Cta(m.Content, L("더 넣기", "Add more", "追加する", "继续充值", "Añadir más"), S.gold, S.goldInk,
                    () => sheet.CloseModal(m, () => sheet.ResetTo(new R0926ShopPrepaidPage(s.id, s.name))));
        });
    }
}

/// <summary>D1 「단골 되기」 소개 — 사장님이 정한 상품(낼 돈 → 쓸 수 있는 크레딧 · 더해 주는 % · 혜택) · 모집 · 「투자가 아니에요」</summary>
public class R0926ShopPrepaidPage : R0926ShopPage
{
    public string ShopId { get; }
    public string ShopName { get; private set; }
    public JSONNode Data { get; private set; }
    private bool asked, failed;

    public R0926ShopPrepaidPage(string shopId, string shopName)
    {
        ShopId = shopId;
        ShopName = shopName;
    }

    public override string Title => string.Format(L("{0} 단골", "Regular at {0}", "{0}の常連", "{0} 常客", "Habitual de {0}"), ShopName);

    public void Reload()
    {
        Data = null;
        asked = false;
        failed = false;
        Rebuild();
    }

    private void Load()
    {
        asked = true;
        Get("/api/prepaid/" + UnityWebRequest.EscapeURL(ShopId) + "/products", (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j))
            {
                Data = j;
                string n = R0926ShopApi.Str(j["shop"]["name"]);
                if (!string.IsNullOrEmpty(n)) ShopName = n;
                Rebuild();
                return;
            }
            if (R0926ShopApi.Preparing(code, j) || code == 404) { R0926ShopApi.Warn(code, j); Close(); return; }
            failed = true;
            R0926ShopApi.Warn(code, j, L("상품을 불러오지 못했어요", "Couldn't load plans", "プランを読み込めませんでした", "无法加载套餐", "No se pudieron cargar los planes"));
            Rebuild();
        });
    }

    protected override void Shown(bool first)
    {
        if (!first && Data != null) Reload();   // 결제 뒤 돌아왔다 — 한도 · 모집이 바뀌었다
    }

    protected override void Build()
    {
        if (!asked) Load();
        if (Data == null)
        {
            if (failed) Note(Body, L("상품을 불러오지 못했어요", "Couldn't load plans", "プランを読み込めませんでした", "无法加载套餐", "No se pudieron cargar los planes"), L("다시", "Retry", "再試行", "重试", "Reintentar"), Reload);
            else Note(Body, L("상품을 불러오는 중이에요", "Loading plans…", "プランを読み込み中です", "正在加载套餐", "Cargando planes…"));
            return;
        }
        bool open = Data["open"].AsBool, full = Data["full"].AsBool;
        var ps = R0926ShopApi.Arr(Data["products"]);
        string closedText = L("지금은 단골 선결제를 받지 않아요", "Prepaid is closed right now", "現在、常連前払いは受け付けていません", "目前不接受常客预付", "El prepago está cerrado por ahora");
        string fullText = L("이번 모집이 끝났어요", "This round has closed", "今回の募集は終了しました", "本期招募已结束", "Esta ronda ha terminado");

        Head(Body, string.Format(L("{0} 단골 선결제", "{0} · Regular prepaid", "{0}・常連前払い", "{0} · 常客预付", "{0} · Prepago habitual"), ShopName));
        if (!open) Band(Body, closedText, S.yellowBox, S.yellowInk);
        else if (full) Band(Body, fullText, S.yellowBox, S.yellowInk);

        var card = R0926ShopUI.Card(Body);
        foreach (JSONNode p in ps) R0926ShopPrepaidRows.Product(card, p, false, false, null);
        if (ps.Count == 0) Small(card, L("사장님이 아직 상품을 올리지 않았어요", "The owner hasn't added plans yet", "オーナーはまだプランを登録していません", "店主还未上架套餐", "El dueño aún no ha añadido planes"));

        long goal = Data["goal"].AsLong;
        if (goal > 0) R0926ShopPrepaidRows.Meter(Body, L("이 가게 모집", "This store's round", "このお店の募集", "本店招募", "Ronda de la tienda"), Data["raised"].AsLong, goal);

        var notice = R0926ShopUI.Card(Body, -1f, S.yellowBox);
        R0926ShopUI.Label(notice, R0926ShopApi.Str(Data["notice"]), S.subSize, S.yellowInk, TextAnchor.UpperLeft, true, FontStyle.Bold);
        R0926ShopUI.Label(notice, string.Format(L("이자 · 수익은 없어요. 한 사람이 한 가게에 넣을 수 있는 돈은 모두 합쳐 {0}까지예요.",
            "No interest or returns. Each person can put in up to {0} per store in total.",
            "利息・収益はありません。1人が1店舗に入れられる金額は合計{0}までです。",
            "无利息、无收益。每人在每家店铺累计最多可存入{0}。",
            "Sin intereses ni ganancias. Cada persona puede poner hasta {0} en total por tienda."), R0926ShopPrepaid.Man(Data["person_cap"].AsLong)), S.smallSize, S.yellowInk, TextAnchor.UpperLeft);
        Small(Body, L("상품 · 숫자는 모두 사장님이 정한 값이에요", "Plans and numbers are all set by the owner", "プラン・数字はすべてオーナーが決めたものです", "套餐和数字均由店主设定", "Los planes y cifras los fija el dueño"));

        bool can = open && !full && ps.Count > 0;
        R0926ShopUI.Cta(Bottom, L("상품 고르기", "Choose a plan", "プランを選ぶ", "选择套餐", "Elegir plan"), can ? S.gold : S.chipLine, can ? S.goldInk : S.mute, () =>
        {
            if (!can) { R0926ShopApi.Toast(!open ? closedText : full ? fullText : L("고를 상품이 없어요", "No plans to choose", "選べるプランがありません", "没有可选套餐", "No hay planes para elegir")); return; }
            Host?.NeedLogin(this, () => Host?.Push(new R0926ShopPrepaidPickPage(this)));
        });
    }
}

/// <summary>상품 한 줄 · 모집 막대 — D1 · D2 가 같이 쓴다</summary>
public static class R0926ShopPrepaidRows
{
    private static R0926ShopStyle S => R0926ShopStyle.I;

    public static RectTransform Product(Transform parent, JSONNode p, bool pickable, bool picked, Action onTap)
    {
        bool ok = p["available"].AsBool;
        var row = R0926ShopUI.Make("Product", parent);
        R0926ShopUI.Column(row, 6f, pickable ? S.cardPad * 0.6f : 0f, pickable ? S.cardPad * 0.5f : 6f, pickable ? S.cardPad * 0.5f : 6f);
        if (pickable)
        {
            var bg = picked ? Color.Lerp(S.card, S.violet, 0.45f) : S.card;
            R0926ShopUI.Box(row, bg, S.cardRadius * 0.7f, true);
        }
        var line = R0926ShopUI.Make("Line", row);
        R0926ShopUI.Row(line, 16f, 0f, 0f, TextAnchor.MiddleLeft);
        Color ink = ok || !pickable ? S.ink : S.mute;
        var amount = R0926ShopUI.Label(line, R0926ShopPrepaid.Man(p["price"].AsLong) + " → " + R0926ShopPrepaid.Man(p["credit"].AsLong), S.bodySize, ink, TextAnchor.MiddleLeft, true, FontStyle.Bold);
        R0926ShopUI.Flex(amount);
        R0926ShopUI.Label(line, R0926ShopPrepaid.Pct(p["pct"].AsDouble), S.subSize, ok || !pickable ? S.gold : S.mute, TextAnchor.MiddleRight, false, FontStyle.Bold);
        string benefit = R0926ShopApi.Str(p["benefit"]);
        if (!string.IsNullOrEmpty(benefit)) R0926ShopUI.Label(row, string.Format(L("+ 혜택 · {0}", "+ Perk · {0}", "+ 特典・{0}", "+ 福利 · {0}", "+ Ventaja · {0}"), benefit), S.subSize, ok || !pickable ? S.pinkText : S.mute, TextAnchor.UpperLeft);
        if (pickable && !ok) R0926ShopUI.Label(row, R0926ShopApi.Str(p["why"]), S.smallSize, S.no, TextAnchor.UpperLeft);
        if (onTap != null) R0926ShopUI.Tap(row, onTap);
        return row;
    }

    public static void Meter(Transform parent, string label, long have, long of)
    {
        var card = R0926ShopUI.Card(parent);
        R0926ShopUI.Pair(card, label, R0926ShopPrepaid.Man(have) + " / " + R0926ShopPrepaid.Man(of), S.subSize, S.sub, S.ink, true);
        var bar = R0926ShopUI.Make("Bar", card);
        R0926ShopUI.Size(bar, -1f, 18f);
        R0926ShopUI.Box(bar, S.line, 9f);
        var fill = R0926ShopUI.Make("Fill", bar);
        float k = of > 0 ? Mathf.Clamp01(have / (float)of) : 0f;
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(k, 1f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        R0926ShopUI.Box(fill, S.gold, 9f);
        fill.gameObject.SetActive(k > 0f);
    }
}

/// <summary>D2 상품 고르기 — 누르는 즉시 아래 노란 칸이 바뀐다 (서버를 기다리지 않는다). 넘는 상품은 흐리게 + 남은 한도</summary>
public class R0926ShopPrepaidPickPage : R0926ShopPage
{
    private readonly R0926ShopPrepaidPage intro;
    private int picked;
    private bool sending;

    public R0926ShopPrepaidPickPage(R0926ShopPrepaidPage intro) { this.intro = intro; }

    public override string Title => L("어떤 상품으로 할까요?", "Which plan?", "どのプランにしますか？", "选择哪个套餐？", "¿Qué plan quieres?");
    public override string Right => intro.ShopName;

    private JSONNode Pick()
    {
        foreach (JSONNode p in R0926ShopApi.Arr(intro.Data?["products"])) if (p["id"].AsInt == picked) return p;
        return null;
    }

    protected override void Shown(bool first)
    {
        if (!first) Rebuild();
    }

    protected override void Build()
    {
        var data = intro.Data;
        if (data == null) { Note(Body, L("상품을 불러오는 중이에요", "Loading plans…", "プランを読み込み中です", "正在加载套餐", "Cargando planes…")); return; }
        foreach (JSONNode p in R0926ShopApi.Arr(data["products"]))
        {
            int id = p["id"].AsInt;
            bool ok = p["available"].AsBool;
            R0926ShopPrepaidRows.Product(Body, p, true, id == picked, () =>
            {
                if (!ok) { R0926ShopApi.Toast(R0926ShopApi.Str(p["why"])); return; }
                picked = id;
                Rebuild();
            });
        }

        var pick = Pick();
        if (pick != null)
        {
            var box = R0926ShopUI.Card(Body, -1f, S.yellowBox);
            long price = pick["price"].AsLong, credit = pick["credit"].AsLong, bonus = pick["bonus"].AsLong;
            string more = bonus > 0 ? string.Format(L(" · {0} ({1} 더)", " · {0} (+{1})", " · {0}（{1}お得）", " · {0}（多{1}）", " · {0} (+{1})"), R0926ShopPrepaid.Pct(pick["pct"].AsDouble), R0926ShopPrepaid.Man(bonus)) : "";
            R0926ShopUI.Label(box, string.Format(L("{0}을 내면 {1} 어치 쓸 수 있어요{2}", "Pay {0}, spend {1}{2}", "{0}払うと{1}分使えます{2}", "支付{0}，可消费{1}{2}", "Paga {0} y gasta {1}{2}"), R0926ShopPrepaid.Man(price), R0926ShopPrepaid.Man(credit), more), S.bodySize, S.yellowInk, TextAnchor.UpperLeft, true, FontStyle.Bold);
            string benefit = R0926ShopApi.Str(pick["benefit"]);
            if (!string.IsNullOrEmpty(benefit)) R0926ShopUI.Label(box, string.Format(L("혜택 · {0}", "Perk · {0}", "特典・{0}", "福利 · {0}", "Ventaja · {0}"), benefit), S.subSize, S.yellowInk, TextAnchor.UpperLeft);
        }
        R0926ShopPrepaidRows.Meter(Body, L("이 가게에 넣은 돈", "Paid in at this store", "このお店に入れた金額", "在本店已存入", "Pagado en esta tienda"), data["my_paid"].AsLong, data["person_cap"].AsLong);
        Small(Body, string.Format(L("「넣은 돈」은 지금 잔액이 아니라 지금까지 낸 돈을 모두 합친 것이에요 — 쓰고 다시 넣어도 한 가게에 {0}을 넘지 않아요",
            "\"Paid in\" is the total you've paid so far, not your balance — even if you spend and top up, it can't go over {0} per store",
            "「入れた金額」は今の残高ではなく、これまでに払った合計です — 使ってまた入れても1店舗{0}を超えません",
            "「已存入」不是当前余额，而是至今支付的总额 — 即使用完再充，每家店也不超过{0}",
            "«Pagado» es el total que has pagado hasta ahora, no tu saldo — aunque gastes y recargues, no puede pasar de {0} por tienda"), R0926ShopPrepaid.Man(data["person_cap"].AsLong)));

        bool can = pick != null && !sending;
        R0926ShopUI.Cta(Bottom, L("다음", "Next", "次へ", "下一步", "Siguiente"), can ? S.gold : S.chipLine, can ? S.goldInk : S.mute, Next);
    }

    /// <summary>결제 직전에 서버에 한 번 더 — 그사이 상품이 바뀌었거나 한도가 찼으면 새 값으로 다시 고른다</summary>
    private void Next()
    {
        if (sending) return;
        if (Pick() == null) { R0926ShopApi.Toast(L("상품을 골라 주세요", "Choose a plan", "プランを選んでください", "请选择套餐", "Elige un plan")); return; }
        sending = true;
        var body = new JSONObject();
        body["product"] = picked;
        Post("/api/prepaid/" + UnityWebRequest.EscapeURL(intro.ShopId) + "/quote", body, (code, j) =>
        {
            sending = false;
            if (R0926ShopApi.Ok(code, j))
            {
                Host?.Push(new R0926ShopPrepaidConfirmPage(intro, j["quote"], picked));
                return;
            }
            if (code == 401) { Host?.NeedLogin(this, Next); return; }
            R0926ShopApi.Warn(code, j);
            string e = R0926ShopApi.Error(j);
            if (e == "no_product" || e == "unavailable" || e == "not_open") { picked = 0; Host?.PopTo(p => p == intro); return; }   // 소개 화면이 돌아오며 새 상품을 다시 묻는다
            Rebuild();
        });
    }
}

/// <summary>D3 확인 · 약관 — 네 가지를 모두 눌러야 결제 버튼이 켜진다 (첫째 = 만 19세 이상). 같은 결제를 두 번 눌러도 한 건 (idem)</summary>
public class R0926ShopPrepaidConfirmPage : R0926ShopPage
{
    private readonly R0926ShopPrepaidPage intro;
    private readonly JSONNode quote;
    private readonly int product;
    private readonly string idem = R0926ShopApi.Idem();
    private readonly List<bool> checks = new List<bool>();
    private bool sending;

    public R0926ShopPrepaidConfirmPage(R0926ShopPrepaidPage intro, JSONNode quote, int product)
    {
        this.intro = intro;
        this.quote = quote;
        this.product = product;
        foreach (JSONNode _ in R0926ShopApi.Arr(quote["checks"])) checks.Add(false);
    }

    public override string Title => L("확인해 주세요", "Please confirm", "ご確認ください", "请确认", "Confirma");

    private bool AllChecked
    {
        get
        {
            foreach (var c in checks) if (!c) return false;
            return true;
        }
    }

    protected override void Build()
    {
        long price = quote["price"].AsLong, credit = quote["credit"].AsLong;
        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(card, intro.ShopName, S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Pair(card, L("선결제", "Prepaid", "前払い", "预付", "Prepago"), R0926ShopApi.Won(price), S.bodySize, S.sub, S.ink, true);
        R0926ShopUI.Pair(card, L("쓸 수 있는 크레딧", "Usable credit", "使えるクレジット", "可用余额", "Crédito disponible"), R0926ShopApi.Won(credit) + (credit > price ? " (" + R0926ShopPrepaid.Pct(quote["pct"].AsDouble) + ")" : ""), S.bodySize, S.sub, S.gold, true);
        string benefit = R0926ShopApi.Str(quote["benefit"]);
        if (!string.IsNullOrEmpty(benefit)) R0926ShopUI.Pair(card, L("혜택", "Perk", "特典", "福利", "Ventaja"), benefit, S.subSize, S.sub, S.pinkText);
        var after = quote["after"];
        if (R0926ShopApi.Obj(after))
            Small(card, string.Format(L("결제하면 이 가게에 넣은 돈 {0} / {1}", "After paying: paid in at this store {0} / {1}", "決済後、このお店に入れた金額 {0} / {1}", "支付后在本店已存入 {0} / {1}", "Tras pagar: pagado en esta tienda {0} / {1}"),
                R0926ShopPrepaid.Man(after["paid_in"].AsLong), R0926ShopPrepaid.Man(after["cap"].AsLong)));
        if (R0926ShopApi.Str(quote["shop"]["id"]).Length > 0 && quote["test"].AsBool) Small(card, L("시험 결제 — 실제 돈은 나가지 않아요", "Test payment — no real money is charged", "テスト決済 — 実際のお金はかかりません", "测试支付 — 不会实际扣款", "Pago de prueba — no se cobra dinero real"), S.pinkText);

        var rules = R0926ShopUI.Card(Body);
        var arr = R0926ShopApi.Arr(quote["checks"]);
        for (int i = 0; i < arr.Count; i++)
        {
            int k = i;
            R0926ShopUI.CheckRow(rules, R0926ShopApi.Str(arr[i]), checks[k], v => { checks[k] = v; Rebuild(); });
        }
        Small(Body, R0926ShopApi.Str(quote["notice"]));
        Small(Body, L("카드 수수료는 사장님이 내요 — 손님이 내는 돈은 선결제 금액 그대로예요", "The owner pays the card fee — you pay just the prepaid amount", "カード手数料はオーナーが負担します — お支払いは前払い金額のみです", "刷卡手续费由店主承担 — 你只需支付预付金额", "La comisión de tarjeta la paga el dueño — tú pagas solo el prepago"));

        bool can = AllChecked && !sending;
        R0926ShopUI.Cta(Bottom, string.Format(L("{0} 결제하기", "Pay {0}", "{0}を支払う", "支付{0}", "Pagar {0}"), R0926ShopApi.Won(price)), can ? S.pink : S.chipLine, can ? Color.white : S.mute, Submit);
    }

    private void Submit()
    {
        if (sending) return;
        if (!AllChecked) { R0926ShopApi.Toast(L("네 가지를 모두 확인해 주세요", "Please check all four items", "4つすべてを確認してください", "请确认全部四项", "Marca las cuatro casillas")); return; }
        sending = true;
        var body = new JSONObject();
        body["product"] = product;
        body["adult"] = true;
        body["agree"] = true;
        body["idem"] = idem;
        Host.Busy(L("결제를 준비하는 중이에요", "Preparing payment…", "決済を準備しています", "正在准备支付", "Preparando el pago…"));
        Post("/api/prepaid/" + UnityWebRequest.EscapeURL(intro.ShopId), body, (code, j) =>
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
            var pur = j["purchase"];
            if (Closed || Host == null) return;
            string st = R0926ShopApi.Str(pur["status"]);
            if (st == "created")
            {
                string url = R0926ShopApi.Str(j["pay_url"]);
                if (string.IsNullOrEmpty(url)) { R0926ShopApi.Toast(R0926ShopApi.RetryText); return; }
                Host.Push(new R0926ShopPayPage(R0926ShopPrepaidResult.Target(pur, url)));
                return;
            }
            R0926ShopPrepaidResult.ShowFrom(Host, pur);
            return;
        }
        if (code == 401) { Host?.NeedLogin(this, Submit); return; }
        R0926ShopApi.Warn(code, j);
        string e = R0926ShopApi.Error(j);
        if (e == "no_product" || e == "unavailable" || e == "not_open") Host?.PopTo(p => p == intro);   // 소개 화면이 돌아오며 새 상품을 다시 묻는다
        else Rebuild();
    }
}

/// <summary>선결제 결과 — 단골이 됐어요 · 아직 결제 전 · 결제가 취소됐어요 (결제창에서 돌아왔을 때 · 알림 · 앱이 꺼졌다 켜졌을 때)</summary>
public class R0926ShopPrepaidResult : R0926ShopPage
{
    private readonly string no;
    private JSONNode purchase;
    private string payUrl;
    private bool asked;

    public R0926ShopPrepaidResult(string no, JSONNode purchase = null)
    {
        this.no = no;
        this.purchase = purchase;
    }

    public override string Title => L("단골 선결제", "Regular prepaid", "常連前払い", "常客预付", "Prepago habitual");

    /// <summary>결제 화면이 쓸 결제할 것</summary>
    public static R0926ShopPayTarget Target(JSONNode pur, string url) => new R0926ShopPayTarget
    {
        kind = "prepaid",
        no = R0926ShopApi.Str(pur["no"]),
        payUrl = url,
        shopId = R0926ShopApi.Str(pur["shop"]["id"]),
        shopName = R0926ShopApi.Str(pur["shop"]["name"]),
        amount = pur["price"].AsLong,
        paid = (host, j) => ShowFrom(host, j != null && R0926ShopApi.Obj(j["purchase"]) ? j["purchase"] : j),
    };

    /// <summary>번호만 안다 (결제하는 사이 앱이 꺼졌다 켜졌다)</summary>
    public static void Show(string no)
    {
        var sheet = R0926ShopSheet.I;
        if (sheet == null || string.IsNullOrEmpty(no)) return;
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); return; }
        DoubleTap3D.CloseShown();
        sheet.ResetTo(new R0926ShopPrepaidResult(no));
    }

    public static void ShowFrom(R0926ShopSheet host, JSONNode pur)
    {
        if (host == null || pur == null) return;
        string no = R0926ShopApi.Str(pur["no"]);
        if (R0926ShopApi.Str(pur["status"]) == "paid") R0926ShopPrepaid.Touch(R0926ShopApi.Str(pur["shop"]["id"]));
        var page = new R0926ShopPrepaidResult(no, pur);
        var intro = host.Find<R0926ShopPrepaidPage>();
        if (intro != null && host.PopTo(p => p == intro)) host.Replace(page);
        else host.ResetTo(page);
    }

    private void Load()
    {
        asked = true;
        Get("/api/prepaid/purchase/" + UnityWebRequest.EscapeURL(no), (code, j) =>
        {
            if (!R0926ShopApi.Ok(code, j)) { R0926ShopApi.Warn(code, j, L("선결제를 불러오지 못했어요", "Couldn't load the prepayment", "前払いを読み込めませんでした", "无法加载预付信息", "No se pudo cargar el prepago")); if (purchase == null) Close(); return; }
            bool was = purchase != null && R0926ShopApi.Str(purchase["status"]) == "paid";
            purchase = j["purchase"];
            payUrl = R0926ShopApi.Str(j["pay_url"]);
            if (!was && R0926ShopApi.Str(purchase["status"]) == "paid") R0926ShopPrepaid.Touch(R0926ShopApi.Str(purchase["shop"]["id"]));
            Rebuild();
        });
    }

    protected override void Build()
    {
        if (!asked) Load();
        if (purchase == null) { Note(Body, L("선결제를 불러오는 중이에요", "Loading prepayment…", "前払いを読み込み中です", "正在加载预付信息", "Cargando prepago…")); return; }
        string st = R0926ShopApi.Str(purchase["status"]);
        string shopId = R0926ShopApi.Str(purchase["shop"]["id"]), shopName = R0926ShopApi.Str(purchase["shop"]["name"]);
        long price = purchase["price"].AsLong, credit = purchase["credit"].AsLong;
        string close = L("닫기", "Close", "閉じる", "关闭", "Cerrar");
        var card = R0926ShopUI.Card(Body);
        switch (st)
        {
            case "paid":
                R0926ShopUI.Label(card, L("단골이 됐어요", "You're a regular now", "常連になりました", "你已成为常客", "¡Ya eres habitual!"), S.titleSize, S.gold, TextAnchor.UpperLeft, false, FontStyle.Bold);
                R0926ShopUI.Label(card, string.Format(L("{0}에서 {1}을 쓸 수 있어요", "You can spend {1} at {0}", "{0}で{1}使えます", "可在{0}消费{1}", "Puedes gastar {1} en {0}"), shopName, R0926ShopApi.Won(credit)), S.bodySize, S.ink, TextAnchor.UpperLeft);
                R0926ShopUI.Pair(card, L("낸 돈", "Paid", "支払額", "已付", "Pagado"), R0926ShopApi.Won(price), S.subSize, S.sub, S.ink);
                string benefit = R0926ShopApi.Str(purchase["benefit"]);
                if (!string.IsNullOrEmpty(benefit)) R0926ShopUI.Pair(card, L("혜택", "Perk", "特典", "福利", "Ventaja"), benefit, S.subSize, S.sub, S.pinkText);
                Small(Body, L("앱으로 주문하면 결제할 때 크레딧을 먼저 쓸 수 있어요 · 쿠폰은 계산대에서 「가게에서 쓰기」로 보여 주세요",
                    "Order in the app to use credit first at checkout · Show coupons at the counter with \"Use in store\"",
                    "アプリで注文すると支払い時にクレジットを先に使えます・クーポンはレジで「お店で使う」から見せてください",
                    "在应用内下单时可先使用余额 · 优惠券请在收银台通过「到店使用」出示",
                    "Pide en la app para usar primero tu crédito · Muestra los cupones en caja con «Usar en tienda»"));
                R0926ShopUI.Cta(Bottom, L("내 크레딧 보기", "View my credit", "マイクレジットを見る", "查看我的余额", "Ver mi crédito"), S.pink, Color.white, () => Host?.ResetTo(new R0926ShopRegularPage(shopId, shopName)));
                R0926ShopUI.Ghost(Bottom, close, S.sub, Close);
                break;
            case "created":
                R0926ShopUI.Label(card, L("아직 결제 전이에요", "Not paid yet", "まだお支払い前です", "尚未支付", "Aún sin pagar"), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
                R0926ShopUI.Pair(card, string.Format(L("{0} 선결제", "{0} prepaid", "{0} 前払い", "{0} 预付", "Prepago {0}"), shopName), R0926ShopApi.Won(price), S.subSize, S.sub, S.ink);
                if (!string.IsNullOrEmpty(payUrl))
                    R0926ShopUI.Cta(Bottom, string.Format(L("{0} 결제하기", "Pay {0}", "{0}を支払う", "支付{0}", "Pagar {0}"), R0926ShopApi.Won(price)), S.pink, Color.white, () => Host?.Push(new R0926ShopPayPage(Target(purchase, payUrl))));
                else Small(Body, L("결제 시간이 지났어요 — 다시 골라 주세요", "Payment time ran out — please choose again", "決済の時間が過ぎました — もう一度選んでください", "支付已超时 — 请重新选择", "Se acabó el tiempo de pago — elige de nuevo"));
                R0926ShopUI.Ghost(Bottom, close, S.sub, Close);
                break;
            default:
                R0926ShopUI.Label(card, L("결제가 취소됐어요", "Payment canceled", "決済がキャンセルされました", "支付已取消", "Pago cancelado"), S.titleSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
                R0926ShopUI.Label(card, L("낸 돈은 돌려드려요 — 카드 취소는 3~5일 걸릴 수 있어요", "We'll refund what you paid — card cancellation may take 3–5 days", "お支払い分は返金します — カードの取消には3〜5日かかる場合があります", "已付款项将退还 — 银行卡撤销可能需要3~5天", "Te devolvemos lo pagado — la anulación con tarjeta puede tardar 3–5 días"), S.subSize, S.sub, TextAnchor.UpperLeft);
                R0926ShopUI.Ghost(Bottom, close, S.sub, Close);
                break;
        }
    }
}

/// <summary>D6 가게별 크레딧 · 쿠폰 · 돌려받기 — 잔액은 원장(넣음 · 더함 · 씀 · 되돌림 · 돌려줌)의 합. 돌려받을 수 있는 돈은 서버가 센다</summary>
public class R0926ShopRegularPage : R0926ShopPage
{
    private readonly string shopId;
    private string shopName;
    private JSONNode data;
    private bool asked, sending;

    public R0926ShopRegularPage(string shopId, string shopName)
    {
        this.shopId = shopId;
        this.shopName = shopName;
    }

    public override string Title => shopName;

    private void Load()
    {
        asked = true;
        Get("/api/prepaid/" + UnityWebRequest.EscapeURL(shopId) + "/mine", (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j))
            {
                data = j;
                string n = R0926ShopApi.Str(j["shop"]["name"]);
                if (!string.IsNullOrEmpty(n)) shopName = n;
                Rebuild();
                return;
            }
            if (code == 401) { Host?.NeedLogin(this, Load); return; }
            R0926ShopApi.Warn(code, j, L("크레딧을 불러오지 못했어요", "Couldn't load credit", "クレジットを読み込めませんでした", "无法加载余额", "No se pudo cargar el crédito"));
            if (data == null) Close();
        });
    }

    protected override void Shown(bool first)
    {
        if (!first) Load();   // 쿠폰을 쓰고 돌아왔다
    }

    protected override void Build()
    {
        if (!asked) Load();
        if (data == null) { Note(Body, L("크레딧을 불러오는 중이에요", "Loading credit…", "クレジットを読み込み中です", "正在加载余额", "Cargando crédito…")); return; }

        var card = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(card, L("쓸 수 있는 크레딧", "Usable credit", "使えるクレジット", "可用余额", "Crédito disponible"), S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Label(card, R0926ShopApi.Won(data["balance"].AsLong), S.titleSize, S.gold, TextAnchor.UpperLeft, false, FontStyle.Bold);
        R0926ShopUI.Divider(card);
        R0926ShopUI.Pair(card, L("낸 돈 (누적)", "Paid in (total)", "支払額（累計）", "已付（累计）", "Pagado (total)"), R0926ShopApi.Comma(data["paid_in"].AsLong) + " / " + R0926ShopApi.Comma(data["cap"].AsLong), S.subSize, S.sub, S.ink);
        R0926ShopUI.Pair(card, L("더해 받은 금액", "Bonus received", "ボーナス額", "获赠金额", "Bono recibido"), R0926ShopApi.Comma(data["bonus"].AsLong), S.subSize, S.sub, S.ink);
        R0926ShopUI.Pair(card, L("쓴 금액", "Spent", "利用額", "已消费", "Gastado"), R0926ShopApi.Comma(data["used"].AsLong), S.subSize, S.sub, S.ink);

        var coupons = R0926ShopApi.Arr(data["coupons"]);
        if (coupons.Count > 0)
        {
            Head(Body, L("쿠폰", "Coupons", "クーポン", "优惠券", "Cupones"));
            var cc = R0926ShopUI.Card(Body);
            foreach (JSONNode c in coupons) Coupon(cc, c);
            Small(Body, L("앱으로 주문하면 그 메뉴에 쿠폰이 저절로 붙어요 · 「가게에서 쓰기」는 계산대에서 직원에게 보여 줄 때",
                "Order in the app and coupons apply to that item automatically · \"Use in store\" is for showing staff at the counter",
                "アプリで注文するとそのメニューにクーポンが自動で付きます・「お店で使う」はレジでスタッフに見せるときに",
                "在应用内下单时优惠券会自动用于该菜品 · 「到店使用」用于在收银台向店员出示",
                "Al pedir en la app, el cupón se aplica solo a ese plato · «Usar en tienda» es para mostrarlo en caja"));
        }

        var refund = data["refund"];
        long amount = refund["amount"].AsLong;
        bool canRefund = R0926ShopApi.Str(refund["kind"]) != "none" && amount > 0;
        var rc = R0926ShopUI.Card(Body);
        R0926ShopUI.Pair(rc, L("돌려받을 수 있는 돈", "Refundable", "払い戻し可能額", "可退金额", "Reembolsable"), R0926ShopApi.Comma(amount), S.bodySize, S.sub, canRefund ? S.ink : S.mute, true);
        R0926ShopUI.Label(rc, R0926ShopApi.Str(refund["text"]), S.smallSize, S.mute, TextAnchor.UpperLeft);

        var hist = R0926ShopApi.Arr(data["history"]);
        if (hist.Count > 0)
        {
            Head(Body, L("내역", "History", "履歴", "记录", "Historial"));
            var hc = R0926ShopUI.Card(Body);
            foreach (JSONNode h in hist)
            {
                long a = h["amount"].AsLong;
                string when = R0926ShopApi.Time(R0926ShopApi.Str(h["at"]))?.ToString("M/d HH:mm", CultureInfo.InvariantCulture) ?? "";
                string memo = R0926ShopApi.Str(h["memo"]);
                R0926ShopUI.Pair(hc, R0926ShopApi.Str(h["kind_text"]) + (string.IsNullOrEmpty(memo) ? "" : " · " + memo) + "  " + when,
                    (a > 0 ? "+" : "") + R0926ShopApi.Comma(a), S.smallSize, S.sub, a >= 0 ? S.ink : S.no);
            }
        }

        var row = R0926ShopUI.Make("Buttons", Bottom);
        var hg = R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
        hg.childForceExpandWidth = true;
        if (R0926ShopWindow.CanOpen(shopId)) R0926ShopUI.Ghost(row, L("가게 창 열기", "Open store", "お店を開く", "打开店铺", "Abrir tienda"), S.ink, () => R0926ShopWindow.OpenWindow(shopId), S.ctaH);
        R0926ShopUI.Cta(row, L("돌려받기", "Refund", "払い戻し", "退款", "Reembolsar"), canRefund ? S.pink : S.chipLine, canRefund ? Color.white : S.mute, () =>
        {
            if (!canRefund) { R0926ShopApi.Toast(R0926ShopApi.Str(refund["text"])); return; }
            AskRefund(amount, R0926ShopApi.Str(refund["text"]));
        });
    }

    private void Coupon(Transform parent, JSONNode c)
    {
        var line = R0926ShopUI.Make("Coupon", parent);
        R0926ShopUI.Row(line, 16f, 0f, 6f, TextAnchor.MiddleLeft);
        var t = R0926ShopUI.Label(line, R0926ShopApi.Str(c["title"]), S.bodySize, S.ink, TextAnchor.MiddleLeft);
        R0926ShopUI.Flex(t);
        if (c["held"].AsBool) { R0926ShopUI.Label(line, L("주문에 쓰는 중", "In an order", "注文で使用中", "订单使用中", "En un pedido"), S.smallSize, S.mute, TextAnchor.MiddleRight, false); return; }
        if (!c["usable"].AsBool)
        {
            var from = R0926ShopApi.Time(R0926ShopApi.Str(c["from"]));
            R0926ShopUI.Label(line, from.HasValue ? string.Format(L("{0}부터", "From {0}", "{0}から", "{0}起", "Desde {0}"), from.Value.ToString("M/d", CultureInfo.InvariantCulture)) : L("곧", "Soon", "まもなく", "即将", "Pronto"), S.smallSize, S.mute, TextAnchor.MiddleRight, false);
            return;
        }
        R0926ShopUI.Pill(line, L("가게에서 쓰기 ›", "Use in store ›", "お店で使う ›", "到店使用 ›", "Usar en tienda ›"), S.violet, Color.white, S.buttonH * 0.8f, S.chipPad, S.subSize,
            () => Host?.Push(new R0926ShopCouponPage(shopId, shopName, c)));
    }

    private void AskRefund(long amount, string why)
    {
        if (Host == null || sending) return;
        Host.Ask(string.Format(L("{0}을 돌려받을까요?", "Refund {0}?", "{0}を払い戻しますか？", "要退还{0}吗？", "¿Reembolsar {0}?"), R0926ShopApi.Won(amount)),
            string.Format(L("{0}\n돌려받으면 이 가게 크레딧 · 쿠폰은 모두 없어져요 · 카드 취소는 3~5일 걸릴 수 있어요",
                "{0}\nRefunding removes all credit and coupons at this store · Card cancellation may take 3–5 days",
                "{0}\n払い戻すと、このお店のクレジット・クーポンはすべてなくなります・カードの取消には3〜5日かかる場合があります",
                "{0}\n退款后本店的余额和优惠券将全部清空 · 银行卡撤销可能需要3~5天",
                "{0}\nSi reembolsas, pierdes todo el crédito y cupones de esta tienda · La anulación con tarjeta puede tardar 3–5 días"), why),
            L("돌려받기", "Refund", "払い戻し", "退款", "Reembolsar"), () => Refund(amount), L("그대로 두기", "Keep it", "そのままにする", "保持不变", "Dejarlo así"), null, true);
    }

    private void Refund(long amount)
    {
        if (sending) return;
        sending = true;
        var body = new JSONObject();
        body["amount"] = amount;
        Host.Busy(L("돌려받는 중이에요", "Refunding…", "払い戻し中です", "正在退款", "Reembolsando…"));
        Post("/api/prepaid/" + UnityWebRequest.EscapeURL(shopId) + "/refund", body, (code, j) =>
        {
            sending = false;
            if (Host != null) Host.Unbusy();
            if (R0926ShopApi.Ok(code, j))
            {
                R0926ShopApi.Info(R0926ShopApi.Str(j["message"]));
                R0926ShopPrepaid.Touch(shopId);
                Load();
                return;
            }
            R0926ShopApi.Warn(code, j);
            Load();   // 돌려받을 돈이 바뀌었으면 새 값으로
        }, true, 20);
    }
}

/// <summary>계산대 쿠폰 — 화면 가득 쿠폰 + 「직원에게 보여 주세요」 → 직원 앞에서 길게 눌러 쓴다 (사장님 웹에 기록)</summary>
public class R0926ShopCouponPage : R0926ShopPage
{
    private readonly string shopId, shopName;
    private readonly JSONNode coupon;
    private bool used, sending;
    private string usedAt;
    private Image fill;

    public R0926ShopCouponPage(string shopId, string shopName, JSONNode coupon)
    {
        this.shopId = shopId;
        this.shopName = shopName;
        this.coupon = coupon;
    }

    public override bool Bare => true;

    protected override void Build()
    {
        R0926ShopUI.SafeInsets(Root, out float top, out float bottom);
        var col = R0926ShopUI.Column(Body, S.gap, S.side, top + S.gap, bottom + S.bottomPad, TextAnchor.MiddleCenter);
        col.childForceExpandHeight = false;

        R0926ShopUI.Flex(R0926ShopUI.Space(Body, 0f));
        R0926ShopUI.Label(Body, shopName, S.headSize, S.sub, TextAnchor.MiddleCenter);
        var card = R0926ShopUI.Card(Body, S.rowGap, used ? S.card : S.gold);
        card.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.MiddleCenter;
        R0926ShopUI.Label(card, L("단골 쿠폰", "Regular coupon", "常連クーポン", "常客优惠券", "Cupón habitual"), S.subSize, used ? S.mute : S.goldInk, TextAnchor.MiddleCenter);
        R0926ShopUI.Label(card, R0926ShopApi.Str(coupon["title"]), S.bellTitleSize, used ? S.mute : S.goldInk, TextAnchor.MiddleCenter, true, FontStyle.Bold);
        R0926ShopUI.Label(Body, used ? L("사용했어요", "Used", "使用済みです", "已使用", "Usado") + (string.IsNullOrEmpty(usedAt) ? "" : " · " + usedAt) : L("직원에게 보여 주세요", "Show this to staff", "スタッフに見せてください", "请出示给店员", "Muéstralo al personal"),
            S.headSize, used ? S.ok : S.ink, TextAnchor.MiddleCenter, true, FontStyle.Bold);
        if (!used) R0926ShopUI.Label(Body, L("직원 앞에서 아래 버튼을 길게 누르면 쿠폰이 쓰여요 — 한 번 쓰면 되돌릴 수 없어요",
            "In front of staff, press and hold the button below to use the coupon — this can't be undone",
            "スタッフの前で下のボタンを長押しするとクーポンが使われます — 一度使うと元に戻せません",
            "在店员面前长按下方按钮即可使用优惠券 — 使用后无法撤销",
            "Delante del personal, mantén pulsado el botón de abajo para usar el cupón — no se puede deshacer"), S.subSize, S.sub, TextAnchor.MiddleCenter);
        R0926ShopUI.Flex(R0926ShopUI.Space(Body, 0f));

        if (!used)
        {
            var hold = R0926ShopUI.Make("Hold", Body);
            R0926ShopUI.Size(hold, -1f, S.ctaH);
            R0926ShopUI.Box(hold, S.chipLine, S.ctaRadius, true);
            var f = R0926ShopUI.Make("Fill", hold);
            f.anchorMin = Vector2.zero;
            f.anchorMax = new Vector2(0f, 1f);
            f.offsetMin = f.offsetMax = Vector2.zero;
            fill = R0926ShopUI.Box(f, S.pink, S.ctaRadius);
            var t = R0926ShopUI.Label(hold, L("길게 눌러 쓰기", "Hold to use", "長押しで使う", "长按使用", "Mantén para usar"), S.ctaSize, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            R0926ShopUI.Stretch((RectTransform)t.transform);
            t.raycastTarget = false;
            var h = hold.gameObject.AddComponent<R0926ShopHold>();
            h.progress = k => { if (fill != null) ((RectTransform)fill.transform).anchorMax = new Vector2(k, 1f); };
            h.done = Use;
        }
        R0926ShopUI.Ghost(Body, used ? L("닫기", "Close", "閉じる", "关闭", "Cerrar") : L("그만두기", "Cancel", "やめる", "取消", "Cancelar"), S.sub, Close);
    }

    private void Use()
    {
        if (used || sending) return;
        sending = true;
        Post("/api/prepaid/" + UnityWebRequest.EscapeURL(shopId) + "/coupons/" + coupon["id"].AsInt + "/use", null, (code, j) =>
        {
            sending = false;
            if (R0926ShopApi.Ok(code, j))
            {
                used = true;
                usedAt = R0926ShopApi.Hm(R0926ShopApi.Str(j["used_at"]));
                R0926ShopPrepaid.Touch(shopId);
                Rebuild();
                return;
            }
            R0926ShopApi.Warn(code, j);
            if (fill != null) ((RectTransform)fill.transform).anchorMax = new Vector2(0f, 1f);
        }, true);
    }
}
