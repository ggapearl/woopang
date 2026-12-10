using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 가게 대화방 — 메세지 탭의 「우팡이네집」 줄 · 주문 알림을 누르면 (12-08 대표님 「가게 운영을 이 메세지창 하나로 하면 될 것 같거든? …
/// 주문을 받았을 지 거절할지에 대한 정보가 간략히 지금 '주문' 페이지에서 있는 것처럼 발생해서 서로 공유해서 볼 수 있도록 … '소리 켜기, 멈추기' 등을 설정할 수 있도록」).
///  · 오늘 주문 + 아직 안 끝난 주문을 대화처럼 위에서 아래로 (들어온 차례 · 맨 아래가 새것). 주문마다 카드 한 장 — 번호 · 받는 방법 · 메뉴 · 한마디 · 받을 돈 ·
///    누가 언제 무엇을 했는지(「김영훈님이 받았어요 · 15분」 — 사장님 · 직원이 같은 것을 본다) · 지금 할 일 단추(받기 · 거절 · 준비 완료 · 전달 완료 …).
///  · 아래 띠 — 소리(이 휴대폰 · 기본 켜짐) · 멈추기(15분~2시간 · 다시 받기) · 가게 관리(사장님 웹).
///  · 주문 받기 화면(사장님 웹 /shop/orders)과 같은 서버(GET /api/shop/me/orders · POST …/orders/번호/할 일)를 쓴다 — 보는 동안 pollEvery 초마다.
///  · 메세지 창 위에 뜬다 (OnTop) — 가게 화면 판은 메세지 창보다 아래 층이라.
/// 새 글은 한국어만 (CLAUDE.md 2.0.7).
/// </summary>
public class R0926ShopRoomPage : R0926ShopPage
{
    private readonly string shopId;
    private string shopName;
    private JSONNode data;
    private string sig;
    private bool loading, failed, acting, webHooked;
    private float fetchedAt;
    private readonly Dictionary<string, int> prep = new Dictionary<string, int>();
    private readonly List<KeyValuePair<Text, JSONNode>> clocks = new List<KeyValuePair<Text, JSONNode>>();
    private HashSet<string> seenNew;

    /// <summary>보는 동안 다시 묻는 간격(초) — 사장님 웹 주문 화면과 같은 4초</summary>
    public static float pollEvery = 4f;

    public string ShopId => shopId;
    public JSONNode Data => data;

    public R0926ShopRoomPage(string shopId, string shopName)
    {
        this.shopId = shopId;
        this.shopName = shopName ?? "";
    }

    public override string Title => string.IsNullOrEmpty(shopName) ? "내 가게" : shopName;
    public override string Right => Role == "staff" ? "직원" : "";
    public override bool OnTop => true;     // 메세지 창 위에
    public override bool Fades => false;    // 그래도 옆에서 밀려 들어온다 (진동벨처럼 떠오르지 않게)

    private string Role => data != null ? R0926ShopApi.Str(data["shop"]["role"]) : (R0926ShopInbox.Find(shopId)?.role ?? "");
    private bool IsOwner => Role != "staff";

    protected override void Shown(bool first)
    {
        if (first) Run(Poll());
        else Load(true);
    }

    protected override void Focus(bool on)
    {
        if (on) Load(true);
    }

    protected override void Closing()
    {
        if (webHooked) { R0926Web.Returned -= OnWebBack; webHooked = false; }
    }

    private IEnumerator Poll()
    {
        while (!Closed)
        {
            Load(false);
            float until = Time.unscaledTime + Mathf.Max(1f, pollEvery);
            while (!Closed && Time.unscaledTime < until)
            {
                Tick();
                yield return new WaitForSecondsRealtime(0.5f);
            }
        }
    }

    private void Load(bool force)
    {
        if (loading || Host == null) return;
        loading = true;
        Get("/api/shop/me/orders?shop=" + UnityWebRequest.EscapeURL(shopId), (code, j) =>
        {
            loading = false;
            if (!R0926ShopApi.Ok(code, j))
            {
                if (code == 401) { Host?.NeedLogin(this, () => Load(true)); return; }
                if (code == 403) { R0926ShopApi.Toast("이 가게의 사장님 · 직원만 볼 수 있어요"); Close(); return; }
                if (data == null) { failed = true; Rebuild(); }
                return;
            }
            failed = false;
            fetchedAt = Time.unscaledTime;
            string s2 = j["active"].ToString() + j["closed"].ToString() + j["shop"].ToString() + j["today"].ToString();
            var nowNew = new HashSet<string>();
            int nNew = 0, nOpen = 0;
            foreach (JSONNode o in R0926ShopApi.Arr(j["active"]))
            {
                nOpen++;
                if (R0926ShopApi.Str(o["status"]) == "paid") { nNew++; nowNew.Add(R0926ShopApi.Str(o["no"])); }
            }
            bool arrived = false;
            if (seenNew != null) foreach (var n in nowNew) if (!seenNew.Contains(n)) { arrived = true; break; }
            seenNew = nowNew;
            string nm = R0926ShopApi.Str(j["shop"]["name"]);
            if (!string.IsNullOrEmpty(nm) && nm != shopName) { shopName = nm; RefreshHead(); }
            R0926ShopInbox.Patch(shopId, nNew, nOpen, R0926ShopApi.Str(j["shop"]["paused_until"]), j["shop"]["accept_order"].AsBool);
            data = j;
            if (s2 == sig && !force) return;
            bool first = sig == null;
            sig = s2;
            bool atEnd = AtEnd();
            Rebuild();
            if (first || arrived || atEnd) Run(ToEnd());
        });
    }

    private bool AtEnd()
    {
        if (Scroll == null || Body == null) return true;
        float max = Mathf.Max(0f, Body.rect.height - Scroll.viewport.rect.height);
        return Body.anchoredPosition.y >= max - 24f;
    }

    private IEnumerator ToEnd()
    {
        yield return null;
        if (Closed || Scroll == null) yield break;
        Canvas.ForceUpdateCanvases();
        Scroll.StopMovement();
        Scroll.verticalNormalizedPosition = 0f;   // 맨 아래 (새 주문)
    }

    private void RefreshHead()
    {
        if (TitleLabel != null) TitleLabel.text = Title;
        if (RightLabel != null) { RightLabel.text = Right; RightLabel.gameObject.SetActive(!string.IsNullOrEmpty(Right)); }
    }

    // ── 그리기 ──────────────────────────────────────────

    protected override void Build()
    {
        clocks.Clear();
        BuildBar();
        if (data == null)
        {
            if (failed) Note(Body, "주문을 불러오지 못했어요", "다시 불러오기", () => { failed = false; Load(true); Rebuild(); });
            else Small(Body, "주문을 불러오는 중이에요");
            return;
        }
        var sp = data["shop"];
        if (!sp["accept_order"].AsBool)
            TopBand(IsOwner ? "주문 받기가 꺼져 있어요 — 손님이 앱으로 주문할 수 없어요 · 아래 「가게 관리」에서 켜요" : "주문 받기가 꺼져 있어요 — 사장님이 켜면 주문이 들어와요", S.yellowBox, S.yellowInk);
        string paused = R0926ShopApi.Str(sp["paused_until"]);
        if (!string.IsNullOrEmpty(paused))
            TopBand(R0926ShopApi.Hm(paused) + "까지 새 주문을 받지 않아요 — 「다시 받기」로 풀어요", S.yellowBox, S.yellowInk);

        var t = data["today"];
        string today = "오늘 " + t["count"].AsInt + "건 · " + R0926ShopPrepaid.Man(t["sales"].AsLong) + (t["done"].AsInt > 0 ? " · 전달 " + t["done"].AsInt + "건" : "");
        var head = R0926ShopUI.Label(Body, today, S.smallSize, S.mute, TextAnchor.MiddleCenter, false);
        head.name = "Today";

        var all = new List<JSONNode>();
        foreach (JSONNode o in R0926ShopApi.Arr(data["closed"])) all.Add(o);
        foreach (JSONNode o in R0926ShopApi.Arr(data["active"])) all.Add(o);
        all.Sort((a, b) => string.CompareOrdinal(At(a), At(b)));   // 들어온 차례 — 맨 아래가 새것
        if (all.Count == 0)
        {
            Note(Body, sp["accept_order"].AsBool ? "들어온 주문이 없어요 — 주문이 들어오면 소리와 함께 여기에 와요" : "들어온 주문이 없어요");
            return;
        }
        foreach (var o in all) Card(o);
    }

    private static string At(JSONNode o)
    {
        string a = R0926ShopApi.Str(o["paid_at"]);
        return string.IsNullOrEmpty(a) ? R0926ShopApi.Str(o["created_at"]) : a;
    }

    private void TopBand(string text, Color bg, Color fg)
    {
        var wrap = R0926ShopUI.Make("BandWrap", TopBar);
        R0926ShopUI.Column(wrap, 0f, S.side);
        Band(wrap, text, bg, fg);
    }

    // 아래 띠 — 소리 · 멈추기 · 가게 관리
    private void BuildBar()
    {
        var row = R0926ShopUI.Make("RoomBar", Bottom);
        R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
        R0926ShopUI.Size(row, -1f, S.buttonH);
        bool on = R0926ShopInbox.SoundOn(shopId);
        var snd = R0926ShopUI.Ghost(row, on ? "소리 켜짐" : "소리 꺼짐", on ? S.pinkText : S.mute, ToggleSound);
        snd.name = "Sound";
        string paused = data != null ? R0926ShopApi.Str(data["shop"]["paused_until"]) : "";
        var pz = R0926ShopUI.Ghost(row, string.IsNullOrEmpty(paused) ? "멈추기" : R0926ShopApi.Hm(paused) + "까지 멈춤", string.IsNullOrEmpty(paused) ? S.sub : S.yellowInk, PauseSheet);
        pz.name = "Pause";
        var mg = R0926ShopUI.Ghost(row, "가게 관리 ›", S.sub, Manage);
        mg.name = "Manage";
    }

    private void ToggleSound()
    {
        bool on = !R0926ShopInbox.SoundOn(shopId);
        R0926ShopInbox.SetSound(shopId, on);
        R0926ShopApi.Info(on ? "새 주문이 오면 이 휴대폰이 울려요 (앱을 보는 동안)" : "소리를 껐어요 — 알림은 그대로 와요");
        Rebuild();
    }

    private void PauseSheet()
    {
        if (Host == null || Host.ModalShowing || data == null) return;
        bool paused = !string.IsNullOrEmpty(R0926ShopApi.Str(data["shop"]["paused_until"]));
        R0926ShopModal sheet = null;
        sheet = Host.OpenSheet(m =>
        {
            R0926ShopUI.Label(m.Content, "멈추기", S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            Small(m.Content, "바쁠 때 새 주문만 잠깐 막아요 — 그동안 손님 화면에 「잠시 주문을 받지 않아요」가 보여요");
            var chips = R0926ShopUI.Make("PauseChips", m.Content);
            chips.gameObject.AddComponent<R0926ShopFlow>().spacing = S.rowGap;
            foreach (var kv in new[] { new KeyValuePair<int, string>(15, "15분"), new KeyValuePair<int, string>(30, "30분"), new KeyValuePair<int, string>(60, "1시간"), new KeyValuePair<int, string>(120, "2시간") })
            {
                int min = kv.Key;
                R0926ShopUI.Chip(chips, kv.Value, false, () => Host.CloseModal(sheet, () => SetPause(min)));
            }
            if (paused) R0926ShopUI.Cta(m.Content, "다시 받기", S.pink, Color.white, () => Host.CloseModal(sheet, () => SetPause(0))).name = "Resume";
        });
    }

    private void SetPause(int min)
    {
        if (Closed || Host == null) return;
        var body = new JSONObject();
        body["shop"] = shopId;
        body["pause_min"] = min;
        Host.Busy(min > 0 ? "멈추는 중이에요" : "다시 받는 중이에요");
        Host.StartCoroutine(R0926ShopApi.Put("/api/shop/me/settings", body, (code, j) =>
        {
            if (Host != null) Host.Unbusy();
            if (Closed) return;
            if (R0926ShopApi.Ok(code, j))
            {
                string until = R0926ShopApi.Str(j["settings"]["paused_until"]);
                R0926ShopApi.Info(min > 0 && !string.IsNullOrEmpty(until) ? R0926ShopApi.Hm(until) + "까지 새 주문을 받지 않아요" : "다시 주문을 받아요");
                R0926ShopInbox.Poke();
            }
            else R0926ShopApi.Warn(code, j);
            Load(true);
        }));
    }

    // 가게 관리(사장님 웹)는 앱 위에 뜨는 창이라 대화방을 닫지 않고 연다 — 닫으면 이 대화방 그대로, 설정이 바뀌었을 수 있어 새로 묻는다
    // (12-10 대표님 「'가게 관리' 들어가고 나서 해당 창을 닫았을 때 원래 있던 '가게 채팅방 메세지' 창으로 이동해야 하는데 아예 '메세지'탭으로 이동」 — 전에는 대화방을 먼저 닫았다)
    private void Manage()
    {
        if (Host == null) return;
        if (!webHooked) { R0926Web.Returned += OnWebBack; webHooked = true; }   // 아이폰 — 창이 닫혔다 (안드로이드는 앱이 앞으로 오면 Focus 가 새로 묻는다)
        R0926ShopWindow.OwnerWeb("/shop");
    }

    private void OnWebBack(string _)
    {
        R0926Web.Returned -= OnWebBack;
        webHooked = false;
        if (Closed) return;
        R0926ShopInbox.Poke();
        Load(true);
    }

    // ── 주문 카드 ───────────────────────────────────────

    private static bool CounterDue(JSONNode o) => R0926ShopApi.Str(o["pay_at"]) == "counter" && !o["counter_paid"].AsBool && o["pay_amount"].AsLong > 0;

    private void Card(JSONNode o)
    {
        string no = R0926ShopApi.Str(o["no"]), st = R0926ShopApi.Str(o["status"]);
        bool open = st == "paid" || st == "accepted" || st == "ready";

        // 들어온 시각 — 대화 줄처럼 카드 위에 작게
        var when = R0926ShopUI.Label(Body, R0926ShopApi.Hm(At(o)), S.smallSize - 4, S.mute, TextAnchor.MiddleLeft, false);
        when.name = "When";

        var card = R0926ShopUI.Card(Body, S.rowGap, st == "paid" ? new Color(S.pink.r * 0.32f, S.pink.g * 0.18f, S.pink.b * 0.30f, 1f) : (Color?)null);
        card.name = "Order_" + no;
        if (!open) card.gameObject.AddComponent<CanvasGroup>().alpha = 0.62f;

        // 머리 — 번호 · 받는 방법 · 상태
        var hd = R0926ShopUI.Make("Head", card);
        R0926ShopUI.Row(hd, S.rowGap, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Label(hd, R0926ShopApi.Str(o["call_no"]), S.titleSize, S.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        var how = R0926ShopUI.Label(hd, R0926ShopApi.Str(o["how_text"]), S.smallSize, S.sub, TextAnchor.MiddleLeft, false);
        R0926ShopUI.Flex(how);
        StatusChip(hd, o, st);

        if (o["test"].AsBool) Small(card, "시험 주문 — 실제 돈은 오가지 않아요", S.pinkText);

        // 메뉴
        foreach (JSONNode ln in R0926ShopApi.Arr(o["items"]))
        {
            var opts = new List<string>();
            foreach (JSONNode x in R0926ShopApi.Arr(ln["options"])) opts.Add(R0926ShopApi.Str(x["name"]));
            string left = R0926ShopApi.Str(ln["name"]) + " " + ln["qty"].AsInt + (opts.Count > 0 ? "  (" + string.Join(" · ", opts) + ")" : "");
            R0926ShopUI.Pair(card, left, R0926ShopApi.Comma(ln["total"].AsLong), S.subSize, S.ink, S.sub);
        }
        string note = R0926ShopApi.Str(o["note"]);
        if (!string.IsNullOrEmpty(note)) R0926ShopUI.Label(card, "「" + note + "」", S.subSize, S.yellowInk, TextAnchor.UpperLeft);

        // 돈
        long due = o["subtotal"].AsLong - o["coupon_off"].AsLong;
        string money = CounterDue(o) ? "카운터에서 받을 돈" : R0926ShopApi.Str(o["pay_at"]) == "counter" && o["pay_amount"].AsLong > 0 ? "카운터에서 받음" : "결제 완료";
        R0926ShopUI.Pair(card, money, R0926ShopApi.Won(due), S.subSize, CounterDue(o) ? S.yellowInk : S.sub, S.ink, true);

        // 누가 언제 무엇을 (사장님 · 직원 같이 본다)
        var hist = R0926ShopApi.Arr(o["history"]);
        if (hist.Count > 0)
        {
            var hb = R0926ShopUI.Make("History", card);
            R0926ShopUI.Column(hb, 4f);
            foreach (JSONNode h in hist)
                R0926ShopUI.Label(hb, R0926ShopApi.Hm(R0926ShopApi.Str(h["at"])) + "  " + R0926ShopApi.Str(h["text"]), S.smallSize - 2, S.mute, TextAnchor.UpperLeft);
        }
        string reason = R0926ShopApi.Str(o["reject_reason"]);
        if (!open && !string.IsNullOrEmpty(reason) && st != "done") Small(card, reason);

        Actions(card, o, no, st);
    }

    private void StatusChip(Transform parent, JSONNode o, string st)
    {
        Color bg, fg = Color.white;
        string text;
        switch (st)
        {
            case "paid": text = "새 주문"; bg = S.pink; break;
            case "accepted": text = "만드는 중"; bg = S.violet; break;
            case "ready": text = R0926ShopApi.Str(o["how"]) == "table" ? "가져다 드리는 중" : "진동벨 울림"; bg = S.gold; fg = S.goldInk; break;
            case "done": text = "전달 완료"; bg = S.chipLine; break;
            case "rejected": text = "거절"; bg = S.chipLine; fg = S.no; break;
            case "expired": text = "자동 취소"; bg = S.chipLine; fg = S.no; break;
            default: text = "취소"; bg = S.chipLine; fg = S.no; break;
        }
        var chip = R0926ShopUI.Pill(parent, text, bg, fg, S.chipH * 0.72f, 24f, S.smallSize - 2, null);
        chip.name = "Status";
    }

    private void Actions(RectTransform card, JSONNode o, string no, string st)
    {
        bool counterDue = CounterDue(o);
        bool table = R0926ShopApi.Str(o["how"]) == "table";
        if (st == "paid")
        {
            bool payFirst = o["pay_first"].AsBool && counterDue;
            var clock = Small(card, "", S.pinkText);
            clock.name = "Left";
            clocks.Add(new KeyValuePair<Text, JSONNode>(clock, o));
            PaintClock(clock, o);
            int pm = PrepOf(no);
            var chips = R0926ShopUI.Make("Prep", card);
            chips.gameObject.AddComponent<R0926ShopFlow>().spacing = S.rowGap;
            var choices = new List<int>();
            foreach (JSONNode c in R0926ShopApi.Arr(data["prep_choices"])) choices.Add(c.AsInt);
            if (choices.Count == 0) choices.AddRange(new[] { 10, 15, 20, 30 });
            if (!choices.Contains(pm)) choices.Add(pm);
            choices.Sort();
            foreach (int c in choices)
            {
                int v = c;
                R0926ShopUI.Chip(chips, v + "분", v == pm, () => { prep[no] = v; Rebuild(); });
            }
            var row = R0926ShopUI.Make("Btns", card);
            R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
            if (payFirst)
            {
                R0926ShopUI.Cta(row, "결제 확인하고 받기 · " + pm + "분", S.pink, Color.white, () => Act(o, "accept")).name = "Accept";
                var r2 = R0926ShopUI.Make("Btns2", card);
                R0926ShopUI.Row(r2, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
                R0926ShopUI.Ghost(r2, "안 오심", S.sub, () => Act(o, "noshow")).name = "NoShow";
                R0926ShopUI.Ghost(r2, "거절", S.no, () => Act(o, "reject")).name = "Reject";
            }
            else
            {
                R0926ShopUI.Ghost(row, "거절", S.no, () => Act(o, "reject"), S.ctaH).name = "Reject";
                R0926ShopUI.Cta(row, "받기 · " + pm + "분", S.pink, Color.white, () => Act(o, "accept")).name = "Accept";
            }
            return;
        }
        if (st == "accepted")
        {
            var eta = Small(card, "", S.sub);
            eta.name = "Eta";
            clocks.Add(new KeyValuePair<Text, JSONNode>(eta, o));
            PaintClock(eta, o);
            CounterBtns(card, o, false);
            // 「주문 취소」와 「준비 완료 → 진동벨」을 한 줄에 (12-10 대표님) — 취소는 왼쪽 작게 · 준비 완료는 오른쪽 넓게
            var row = R0926ShopUI.Make("Btns", card);
            R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
            if (o["can_refund"].AsBool)
                R0926ShopUI.Fit(R0926ShopUI.Ghost(row, R0926ShopApi.Str(o["pay_at"]) == "counter" ? "주문 취소" : "환불", S.no, () => Act(o, "refund"), S.ctaH), 1f).name = "Refund";
            R0926ShopUI.Fit(R0926ShopUI.Cta(row, table ? "준비 완료 → 가져다주기" : "준비 완료 → 진동벨", S.pink, Color.white, () => Act(o, "ready")), 2f).name = "Ready";
            return;
        }
        if (st == "ready")
        {
            if (R0926ShopApi.Str(o["pay_at"]) == "counter") CounterBtns(card, o, true);
            var row = R0926ShopUI.Make("Btns", card);
            R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
            if (!table) R0926ShopUI.Ghost(row, "다시 부르기", S.sub, () => Act(o, "recall"), S.ctaH).name = "Recall";
            R0926ShopUI.Cta(row, counterDue ? "결제 받고 전달 완료" : "전달 완료", S.pink, Color.white, () => Act(o, "done")).name = "Done";
            RefundLink(card, o);
            return;
        }
        // 끝난 주문 — 늦게 받은 카운터 결제 · 취소(환불)만
        if (o["can_counter_paid"].AsBool || o["can_refund"].AsBool)
        {
            var row = R0926ShopUI.Make("Btns", card);
            R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
            if (o["can_counter_paid"].AsBool) R0926ShopUI.Ghost(row, "카운터 결제 확인", S.sub, () => Act(o, "counter_paid")).name = "CounterPaid";
            if (o["can_refund"].AsBool) R0926ShopUI.Ghost(row, R0926ShopApi.Str(o["pay_at"]) == "counter" ? "취소" : "환불", S.no, () => Act(o, "refund")).name = "Refund";
        }
    }

    private void CounterBtns(RectTransform card, JSONNode o, bool ready)
    {
        bool np = o["can_noshow"].AsBool, cp = o["can_counter_paid"].AsBool && !ready;
        if (!np && !cp) return;
        var row = R0926ShopUI.Make("Counter", card);
        R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
        if (np) R0926ShopUI.Ghost(row, "안 오심", S.sub, () => Act(o, "noshow")).name = "NoShow";
        if (cp) R0926ShopUI.Ghost(row, "결제 확인", S.sub, () => Act(o, "counter_paid")).name = "CounterPaid";
    }

    private void RefundLink(RectTransform card, JSONNode o)
    {
        if (!o["can_refund"].AsBool) return;
        var b = R0926ShopUI.Ghost(card, R0926ShopApi.Str(o["pay_at"]) == "counter" ? "주문 취소" : "환불", S.no, () => Act(o, "refund"));
        b.name = "Refund";
    }

    private int PrepOf(string no)
    {
        if (prep.TryGetValue(no, out int v)) return v;
        int d = data != null ? data["shop"]["prep_min"].AsInt : 15;
        return d > 0 ? d : 15;
    }

    // 남은 시간 · 다 될 시간 — 다시 그리지 않고 글만 (0.5초마다)
    private void Tick()
    {
        for (int i = clocks.Count - 1; i >= 0; i--)
        {
            var kv = clocks[i];
            if (kv.Key == null) { clocks.RemoveAt(i); continue; }
            PaintClock(kv.Key, kv.Value);
        }
    }

    private void PaintClock(Text t, JSONNode o)
    {
        string st = R0926ShopApi.Str(o["status"]);
        if (st == "paid")
        {
            int left = Mathf.Max(0, o["accept_left"].AsInt - Mathf.FloorToInt(Time.unscaledTime - fetchedAt));
            bool payFirst = o["pay_first"].AsBool && CounterDue(o);
            string mmss = (left / 60) + ":" + (left % 60).ToString("00");
            t.text = payFirst ? "손님이 카운터에서 " + R0926ShopApi.Won(o["pay_amount"].AsLong) + " 내면 받아 주세요 · " + mmss + " 남음"
                              : "새 주문 — 받거나 거절해 주세요 · " + mmss + " 남음 (지나면 자동 취소)";
            return;
        }
        if (st == "accepted")
        {
            var eta = R0926ShopApi.Time(R0926ShopApi.Str(o["ready_eta"]));
            if (!eta.HasValue) { t.text = "만드는 중"; return; }
            int m = Mathf.RoundToInt((float)(eta.Value - DateTime.Now).TotalMinutes);
            t.text = m >= 0 ? "만드는 중 · " + m + "분 남음" : "만드는 중 · " + (-m) + "분 지났어요";
            t.color = m >= 0 ? S.sub : S.no;
        }
    }

    // ── 할 일 ───────────────────────────────────────────

    private static readonly Dictionary<string, string> Done = new Dictionary<string, string>
    {
        { "accept", "받았어요 — 손님에게 알렸어요" }, { "ready", "준비 완료 — 손님을 불렀어요" }, { "recall", "다시 불렀어요" },
        { "counter_paid", "카운터 결제를 확인했어요" }, { "noshow", "안 오심으로 닫았어요" },
    };

    private void Act(JSONNode o, string act)
    {
        if (acting || Host == null || Host.ModalShowing || data == null) return;
        string no = R0926ShopApi.Str(o["no"]), call = R0926ShopApi.Str(o["call_no"]);
        bool counter = R0926ShopApi.Str(o["pay_at"]) == "counter";
        var body = new JSONObject();
        switch (act)
        {
            case "accept":
                body["prep_min"] = PrepOf(no);
                if (o["pay_first"].AsBool && CounterDue(o))
                {
                    Host.Ask(call + " 카운터에서 " + R0926ShopApi.Won(o["pay_amount"].AsLong) + " 받으셨나요?", "받기를 누르면 결제 확인과 함께 만들기 시작해요", "받았어요 · 만들기", () => Send(no, act, body, o));
                    return;
                }
                break;
            case "reject":
                RejectSheet(o);
                return;
            case "refund":
                if (counter) Host.Ask(call + " 주문을 취소할까요?", "카운터에서 받은 돈은 가게에서 직접 돌려주세요 · 크레딧 · 쿠폰은 되돌려요", "취소하기", () => Send(no, act, body, o), "그만두기", null, true);
                else Host.Ask(call + " 주문을 환불할까요?", R0926ShopApi.Won(o["subtotal"].AsLong - o["coupon_off"].AsLong) + " 전액 환불 · 크레딧 · 쿠폰도 되돌려요", "환불하기", () => Send(no, act, body, o), "그만두기", null, true);
                return;
            case "noshow":
                Host.Ask(call + " 손님이 안 오셨나요?", "주문을 취소하고 기록해요 — 30일 안에 2번이면 그 손님은 카운터 결제를 쓸 수 없어요", "안 오심으로 닫기", () => Send(no, act, body, o), "그만두기", null, true);
                return;
        }
        Send(no, act, body, o);
    }

    private void RejectSheet(JSONNode o)
    {
        string no = R0926ShopApi.Str(o["no"]), call = R0926ShopApi.Str(o["call_no"]);
        bool counter = R0926ShopApi.Str(o["pay_at"]) == "counter";
        string picked = null, typed = "";
        var chips = new List<KeyValuePair<string, Button>>();
        R0926ShopModal sheet = null;
        sheet = Host.OpenSheet(m =>
        {
            R0926ShopUI.Label(m.Content, call + " 거절", S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            Small(m.Content, counter ? "손님에게 이유가 보여요 · 크레딧 · 쿠폰은 되돌려요" : "손님에게 이유가 보이고 · 전액 자동 환불돼요");
            var flow = R0926ShopUI.Make("Why", m.Content);
            flow.gameObject.AddComponent<R0926ShopFlow>().spacing = S.rowGap;
            foreach (JSONNode r in R0926ShopApi.Arr(data["reject_reasons"]))
            {
                string why = R0926ShopApi.Str(r);
                Button b = null;
                b = R0926ShopUI.Chip(flow, why, false, () =>
                {
                    picked = why;
                    foreach (var kv in chips) R0926ShopUI.SetChip(kv.Value, kv.Key == why);
                });
                chips.Add(new KeyValuePair<string, Button>(why, b));
            }
            R0926ShopUI.Input(m.Content, "직접 쓰기 — 예: 오늘 일찍 마감해요", 40, "", v => typed = v ?? "");
            R0926ShopUI.Cta(m.Content, "거절하기", S.no, Color.white, () =>
            {
                string reason = !string.IsNullOrEmpty(typed.Trim()) ? typed.Trim() : picked;
                if (string.IsNullOrEmpty(reason)) { R0926ShopApi.Toast("이유를 골라 주세요"); return; }
                var body = new JSONObject();
                body["reason"] = reason;
                Host.CloseModal(sheet, () => Send(no, "reject", body, o));
            }).name = "RejectGo";
        });
    }

    private void Send(string no, string act, JSONNode body, JSONNode o)
    {
        if (acting || Closed || Host == null) return;
        acting = true;
        bool counter = R0926ShopApi.Str(o["pay_at"]) == "counter";
        bool due = CounterDue(o);
        Host.Busy("보내는 중이에요");
        Host.StartCoroutine(R0926ShopApi.Post("/api/shop/me/orders/" + UnityWebRequest.EscapeURL(no) + "/" + act, body, (code, j) =>
        {
            acting = false;
            if (Host != null) Host.Unbusy();
            if (Closed) return;
            if (R0926ShopApi.Ok(code, j))
            {
                string msg;
                if (act == "reject") msg = counter ? "거절했어요 — 손님에게 알렸어요" : "거절했어요 — 자동으로 환불돼요";
                else if (act == "done") msg = due ? "결제 받고 전달 완료" : "전달 완료";
                else if (act == "refund") msg = counter ? "주문을 취소했어요" : "환불했어요";
                else msg = Done.TryGetValue(act, out var d) ? d : "됐어요";
                R0926ShopApi.Info(msg);
                prep.Remove(no);
                R0926ShopInbox.Poke();   // 받기 전 주문이 줄었다 — 울림을 멈춘다
            }
            else R0926ShopApi.Warn(code, j);
            Load(true);
        }));
    }
}
