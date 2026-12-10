using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-08 대표님 「사장님이 받은 경우에 '메세지' 창에 '우팡이네집' 으로 (내 가게 이름) 메세지가 오도록 … '내 가게' 버튼을 '프로필' 에서 '프로필 편집' 위에 …
        // 주문 들어오는 건 '메세지' 탭에서 '우팡이네' 로 해서 계속 메세지가 오도록 … '소리 켜기, 멈추기' 등을 설정할 수 있도록 … 가게 운영을 이 메세지창 하나로 …
        // 직원들도 … 동시에 푸시알림 … 주문을 받았을 지 거절할지에 대한 정보가 간략히 … 서로 공유해서 볼 수 있도록」 (shoproom)
        //  · 메세지 목록에 가게 줄 (받기 전 주문 수 = 안 읽음 · 받기 전 주문이 있으면 맨 위) · 하단 탭 안 읽음에도 더해진다
        //  · 누르면 가게 대화방 (메세지 창 위) — 오늘 주문이 들어온 차례로 · 누가 언제 무엇을 했는지 · 받기(준비 시간) · 거절(이유) · 준비 완료
        //  · 받기 전 주문이 있는 동안 소리 (끄면 멎는다) · 멈추기(PUT 설정 pause_min) · 새 주문 알림을 누르면 대화방 · 프로필 「프로필 편집」 위 「내 가게」
        //  서버 대신 R0926ShopApi.EditorFake (운영 서버 0번)
        private const string SrShop = "pl_t_room", SrName = "시험 우팡이네집";

        private static void PlanShopRoom()
        {
            KeyValuePair<long, string>? R(long code, string s) => new KeyValuePair<long, string>(code, s);
            string Iso(double minAgo) => System.DateTimeOffset.Now.AddMinutes(-minAgo).ToString("yyyy-MM-ddTHH:mm:sszzz");
            // 주문 (번호 → 상태 · 이력)
            var status = new Dictionary<string, string> { { "O-R0", "done" }, { "O-R1", "paid" }, { "O-R2", "accepted" } };
            var hist = new Dictionary<string, List<string>>
            {
                { "O-R0", new List<string> { H("paid", 40, "주문 들어옴 · 카운터 4,500원"), H("accepted", 39, "김직원님이 받았어요 · 15분"), H("ready", 30, "김직원님이 준비 완료"), H("done", 28, "손님이 받았어요") } },
                { "O-R1", new List<string> { H("paid", 2, "주문 들어옴 · 카운터 8,000원") } },
                { "O-R2", new List<string> { H("paid", 10, "주문 들어옴 · 카운터 5,500원"), H("accepted", 9, "김직원님이 받았어요 · 15분") } },
            };
            string H(string kind, double ago, string text) => "{\"kind\":\"" + kind + "\",\"at\":\"" + Iso(ago) + "\",\"text\":\"" + text + "\"}";
            var call = new Dictionary<string, string> { { "O-R0", "A-001" }, { "O-R1", "A-002" }, { "O-R2", "A-003" }, { "O-R3", "A-004" } };
            var paidAgo = new Dictionary<string, double> { { "O-R0", 40 }, { "O-R1", 2 }, { "O-R2", 10 }, { "O-R3", 0.2 } };
            string paused = null, acceptBody = null, rejectBody = null, pauseBody = null, linkTo = null;
            int ordersAsked = 0;
            bool open(string st) => st == "paid" || st == "accepted" || st == "ready";
            string Order(string no)
            {
                string st = status[no];
                bool counterDue = st != "done";
                return "{\"no\":\"" + no + "\",\"call_no\":\"" + call[no] + "\",\"status\":\"" + st + "\",\"how\":\"bell\",\"how_text\":\"매장 · 지금\",\"table\":\"\","
                    + "\"note\":\"" + (no == "O-R1" ? "얼음 적게 주세요" : "") + "\",\"items\":[{\"name\":\"아메리카노\",\"qty\":2,\"options\":[],\"total\":8000}],"
                    + "\"subtotal\":8000,\"coupon_off\":0,\"credit_used\":0,\"pay_amount\":8000,\"test\":true,\"prep_min\":15,"
                    + "\"ready_eta\":\"" + (st == "accepted" ? System.DateTimeOffset.Now.AddMinutes(6).ToString("yyyy-MM-ddTHH:mm:sszzz") : "") + "\","
                    + "\"created_at\":\"" + Iso(paidAgo[no]) + "\",\"paid_at\":\"" + Iso(paidAgo[no]) + "\",\"pay_at\":\"counter\",\"pay_first\":false,"
                    + "\"counter_paid\":" + (counterDue ? "false" : "true") + ",\"accept_left\":" + (st == "paid" ? 280 : 0) + ",\"reject_reason\":\"" + (st == "rejected" ? "재료가 떨어졌어요" : "") + "\","
                    + "\"can_refund\":" + (st == "accepted" || st == "ready" ? "true" : "false") + ",\"can_counter_paid\":" + (st == "accepted" ? "true" : "false") + ",\"can_noshow\":" + (st == "accepted" ? "true" : "false") + ","
                    + "\"history\":[" + string.Join(",", hist[no]) + "]}";
            }
            int NewCount() { int n = 0; foreach (var kv in status) if (kv.Value == "paid") n++; return n; }
            int OpenCount() { int n = 0; foreach (var kv in status) if (open(kv.Value)) n++; return n; }
            string Orders()
            {
                var a = new List<string>();
                var c = new List<string>();
                foreach (var kv in status) (open(kv.Value) ? a : c).Add(Order(kv.Key));
                return "{\"ok\":true,\"shop\":{\"id\":\"" + SrShop + "\",\"name\":\"" + SrName + "\",\"accept_order\":true,\"open_state\":\"open\",\"role\":\"owner\","
                    + "\"paused_until\":" + (paused != null ? "\"" + paused + "\"" : "null") + ",\"prep_min\":15},\"active\":[" + string.Join(",", a) + "],\"closed\":[" + string.Join(",", c) + "],"
                    + "\"today\":{\"count\":" + status.Count + ",\"sales\":" + (status.Count * 8000) + ",\"fee\":0,\"done\":1},"
                    + "\"reject_reasons\":[\"재료가 떨어졌어요\",\"지금 너무 바빠요\",\"곧 마감해요\"],\"prep_choices\":[10,15,20,30],\"server_time\":\"" + Iso(0) + "\"}";
            }
            string Inbox() => "{\"ok\":true,\"shops\":[{\"id\":\"" + SrShop + "\",\"name\":\"" + SrName + "\",\"role\":\"owner\",\"new\":" + NewCount() + ",\"open\":" + OpenCount()
                + ",\"last\":{\"text\":\"[시험] 새 주문 A-002 · 아메리카노 2\",\"at\":\"" + Iso(2) + "\",\"kind\":\"paid\"},\"accept_order\":true,\"paused_until\":" + (paused != null ? "\"" + paused + "\"" : "null") + "}]}";
            KeyValuePair<long, string>? Fake(string method, string path, string body)
            {
                string p = path;
                int q = p.IndexOf('?');
                if (q >= 0) p = p.Substring(0, q);
                if (method == "GET" && p == "/api/shop/me/inbox") return R(200, Inbox());
                if (method == "GET" && p == "/api/shop/me/orders" && path.Contains("shop=" + SrShop)) { ordersAsked++; return R(200, Orders()); }
                if (method == "POST" && p.StartsWith("/api/shop/me/orders/"))
                {
                    var bits = p.Substring("/api/shop/me/orders/".Length).Split('/');
                    string no = bits[0], act = bits.Length > 1 ? bits[1] : "";
                    if (!status.ContainsKey(no)) return R(404, "{\"ok\":false,\"error\":\"not_found\"}");
                    string b = (body ?? "").Replace(" ", "");
                    if (act == "accept") { acceptBody = b; status[no] = "accepted"; hist[no].Add(H("accepted", 0, "시험님이 받았어요 · " + (b.Contains("\"prep_min\":20") ? "20분" : "15분"))); }
                    else if (act == "reject") { rejectBody = b; status[no] = "rejected"; hist[no].Add(H("rejected", 0, "시험님이 거절했어요")); }
                    else if (act == "ready") { status[no] = "ready"; hist[no].Add(H("ready", 0, "시험님이 준비 완료")); }
                    else return R(400, "{\"ok\":false,\"error\":\"bad_state\",\"message\":\"시험은 받기 · 거절 · 준비 완료만\"}");
                    return R(200, "{\"ok\":true,\"order\":" + Order(no) + "}");
                }
                if (method == "PUT" && p == "/api/shop/me/settings")
                {
                    pauseBody = (body ?? "").Replace(" ", "");
                    paused = pauseBody.Contains("\"pause_min\":30") ? System.DateTimeOffset.Now.AddMinutes(30).ToString("yyyy-MM-ddTHH:mm:sszzz") : null;
                    return R(200, "{\"ok\":true,\"settings\":{\"paused_until\":" + (paused != null ? "\"" + paused + "\"" : "null") + "}}");
                }
                if (method == "POST" && p == "/api/shop/web-link")
                {
                    var m = System.Text.RegularExpressions.Regex.Match(body ?? "", "\"to\"\\s*:\\s*\"([^\"]*)\"");
                    linkTo = m.Success ? m.Groups[1].Value : "";
                    return R(200, "{\"ok\":true,\"url\":\"https://woopang.com/shop/enter?c=test&to=" + UnityEngine.Networking.UnityWebRequest.EscapeURL(linkTo) + "\"}");
                }
                return R(404, "{\"ok\":false,\"error\":\"not_found\"}");
            }

            R0926ShopRoomPage Room() => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926ShopRoomPage : null;
            GameObject Row() => GameObject.Find("ShopRow_" + SrShop);
            Transform CardOf(string no) => Room() != null ? Room().Body.Find("Order_" + no) : null;
            Button Btn(Transform t, string name)
            {
                if (t == null) return null;
                foreach (var b in t.GetComponentsInChildren<Button>(false)) if (b.name == name) return b;
                return null;
            }
            string TextsIn(Transform t)
            {
                if (t == null) return "";
                var parts = new List<string>();
                foreach (var x in t.GetComponentsInChildren<Text>(false)) if (!string.IsNullOrEmpty(x.text)) parts.Add(x.text);
                return string.Join(" | ", parts);
            }
            string Label(Button b) => b != null ? b.GetComponentInChildren<Text>()?.text ?? "" : "";

            // ── 준비 ──
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                shRun = true;
                R0926ShopApi.EditorFake = Fake;
                R0926ShopApi.EditorCalls.Clear();
                R0926Web.EditorQuiet = true;
                R0926Web.EditorLast = null;
                MessagePanelManager.EditorBase = "http://127.0.0.1:5099";   // 대화 목록은 내 PC 시험 서버로 (운영 서버에 시험 아이디로 묻지 않게)
                ProfileManager.EditorMine = () => new ProfileData { id = SfMe, username = SfMe };
                PlayerPrefs.DeleteKey("shop_ring_" + SrShop);
                SfLogin(true);
                R0926ShopInbox.EditorRings = 0;
                R0926ShopInbox.EditorAskNow();
            });
            Wait(() => R0926ShopInbox.Find(SrShop) != null, 5f, "가게 줄 받음");
            Check(() =>
            {
                var s = R0926ShopInbox.Find(SrShop);
                log.Add($"  가게 줄: {s?.name} · 새 주문 {s?.newCount} · 진행 중 {s?.openCount} · 사장님 {s?.Owner}");
                return s != null && s.name == SrName && s.newCount == 1 && s.openCount == 2 && s.Owner;
            }, "로그인하면 내 가게(사장님 · 직원)를 서버에 묻는다 — 받기 전 1 · 진행 중 2");

            // ── 1) 받기 전 주문이 있는 동안 소리 (앱을 보는 동안 4초마다) ──
            Sleep(4.6f);
            Check(() => { log.Add($"  울림 {R0926ShopInbox.EditorRings}번 (4.6초 동안)"); return R0926ShopInbox.EditorRings >= 2; }, "받기 전 주문이 있으면 4초마다 울린다 (소리 기본 켜짐)");

            // ── 2) 메세지 목록 — 가게 줄 · 안 읽음 · 하단 탭 숫자 ──
            Do(() => MessagePanelManager.Instance?.OpenMessagePanel());
            Wait(() => Row() != null, 6f, "메세지 목록 가게 줄");
            Sleep(0.6f);
            Shot("shoproom_list");
            Check(() =>
            {
                var row = Row();
                if (row == null) return false;
                var name = row.transform.Find("Content/UsernameText")?.GetComponent<Text>();
                var prev = row.transform.Find("Content/PreviewText")?.GetComponent<Text>();
                var badge = row.transform.Find("Content/UnreadBadge");
                var cnt = row.transform.Find("Content/UnreadBadge/UnreadCount")?.GetComponent<Text>();
                int idx = row.transform.GetSiblingIndex();
                int total = MessagePanelManager.Instance != null ? MessagePanelManager.Instance.GetUnreadCount() : -1;
                log.Add($"  가게 줄: 「{name?.text}」 · 「{prev?.text}」 · 안 읽음 {(badge != null && badge.gameObject.activeSelf ? cnt?.text : "없음")} · 자리 {idx} · 전체 안 읽음 {total}");
                return name != null && name.text == SrName && prev != null && prev.text.Contains("A-002") && badge != null && badge.gameObject.activeSelf && cnt != null && cnt.text == "1"
                    && idx == 0 && total >= 1;
            }, "메세지 목록 맨 위에 「시험 우팡이네집」 — 미리보기 「새 주문 A-002 …」 · 안 읽음 1 (받기 전 주문 수) · 하단 탭 안 읽음에도 더해짐");

            // ── 3) 가게 대화방 ──
            Do(() => { var b = Row()?.transform.Find("Content")?.GetComponent<Button>(); if (b != null) b.onClick.Invoke(); else log.Add("  가게 줄 단추 없음"); });
            Wait(() => Room() != null && Room().Data != null && CardOf("O-R1") != null && !R0926ShopSheet.Locked, 6f, "가게 대화방");
            Sleep(0.8f);
            Shot("shoproom_room");
            Check(() =>
            {
                var room = Room();
                var c0 = CardOf("O-R0"); var c1 = CardOf("O-R1"); var c2 = CardOf("O-R2");
                var canvas = room.Root.GetComponent<Canvas>();
                bool order = c0 != null && c1 != null && c2 != null && c0.GetSiblingIndex() < c2.GetSiblingIndex() && c2.GetSiblingIndex() < c1.GetSiblingIndex();
                var bar = room.Bottom.Find("RoomBar");
                log.Add($"  대화방: 제목 「{room.TitleLabel?.text}」 · 카드 차례(들어온 순) {order} · 층 {(canvas != null ? canvas.sortingOrder : 0)} · 아래 띠 「{TextsIn(bar)}」");
                log.Add($"  A-002: 「{TextsIn(c1)}」");
                log.Add($"  A-001: 「{TextsIn(c0)}」");
                return room.TitleLabel != null && room.TitleLabel.text == SrName && order && canvas != null && canvas.sortingOrder >= R0926ShopSheet.I.topSort
                    && Btn(c1, "Accept") != null && Label(Btn(c1, "Accept")) == "받기 · 15분" && Btn(c1, "Reject") != null
                    && TextsIn(c1).Contains("얼음 적게 주세요") && TextsIn(c1).Contains("카운터에서 받을 돈") && TextsIn(c1).Contains("남음")
                    && TextsIn(c0).Contains("김직원님이 받았어요 · 15분") && TextsIn(c0).Contains("손님이 받았어요") && Btn(c0, "Accept") == null
                    && Btn(c2, "Ready") != null && TextsIn(bar).Contains("소리 켜짐") && TextsIn(bar).Contains("멈추기") && TextsIn(bar).Contains("가게 관리");
            }, "가게 대화방 (메세지 창 위) — 오늘 주문이 들어온 차례로 · 새 주문 「받기 · 15분」 「거절」 · 한마디 · 받을 돈 · 남은 시간 · 누가 받았는지(직원 이름) · 만드는 중은 「준비 완료」 · 아래 띠 소리 · 멈추기 · 가게 관리");

            // ── 4) 소리 끄기 — 받기 전 주문이 있어도 멎는다 ──
            int ringsBefore = 0;
            Do(() => { Btn(Room().Bottom, "Sound")?.onClick.Invoke(); ringsBefore = R0926ShopInbox.EditorRings; });
            Sleep(4.6f);
            Check(() =>
            {
                log.Add($"  소리 끔 → 울림 {ringsBefore} → {R0926ShopInbox.EditorRings} · 아래 띠 「{TextsIn(Room().Bottom)}」 · 저장 {PlayerPrefs.GetInt("shop_ring_" + SrShop, 1)}");
                return R0926ShopInbox.EditorRings == ringsBefore && TextsIn(Room().Bottom).Contains("소리 꺼짐") && !R0926ShopInbox.SoundOn(SrShop);
            }, "「소리 켜짐」을 누르면 「소리 꺼짐」 — 받기 전 주문이 있어도 울리지 않는다 (이 휴대폰에 저장)");
            Do(() => Btn(Room().Bottom, "Sound")?.onClick.Invoke());
            Sleep(0.3f);

            // ── 5) 준비 시간 20분 → 받기 — 서버에 prep_min 20 · 카드가 「만드는 중」 · 누가 받았는지 · 안 읽음 0 ──
            Do(() => { foreach (var b in CardOf("O-R1").GetComponentsInChildren<Button>(false)) if (Label(b) == "20분") { b.onClick.Invoke(); break; } });
            Wait(() => Label(Btn(CardOf("O-R1"), "Accept")) == "받기 · 20분", 2f, "20분 고름");
            Do(() => Btn(CardOf("O-R1"), "Accept")?.onClick.Invoke());
            Wait(() => status["O-R1"] == "accepted" && Btn(CardOf("O-R1"), "Ready") != null, 6f, "받음");
            Sleep(0.5f);
            Shot("shoproom_accepted");
            Check(() =>
            {
                var c1 = CardOf("O-R1");
                var s = R0926ShopInbox.Find(SrShop);
                log.Add($"  받기: 보낸 것 {acceptBody} · 카드 「{TextsIn(c1)}」 · 가게 줄 새 주문 {s?.newCount}");
                return acceptBody != null && acceptBody.Contains("\"prep_min\":20") && TextsIn(c1).Contains("시험님이 받았어요 · 20분") && TextsIn(c1).Contains("만드는 중")
                    && Btn(c1, "Accept") == null && s != null && s.newCount == 0;
            }, "준비 시간 「20분」을 고르고 「받기」 — 서버에 prep_min 20 · 카드가 「만드는 중 · 준비 완료」로 · 「시험님이 받았어요 · 20분」 · 받기 전 주문 0 (울림 멎음)");

            // ── 6) 새 주문이 또 들어온다 → 맨 아래에 · 거절(이유) ──
            Do(() =>
            {
                status["O-R3"] = "paid";
                hist["O-R3"] = new List<string> { H("paid", 0.2, "주문 들어옴 · 카운터 8,000원") };
            });
            Wait(() => CardOf("O-R3") != null, 7f, "새 주문 A-004 (다시 묻기 4초)");
            Sleep(0.6f);
            Check(() =>
            {
                var c3 = CardOf("O-R3");
                int last = 0;
                foreach (Transform t in Room().Body) if (t.name.StartsWith("Order_")) last = Mathf.Max(last, t.GetSiblingIndex());
                log.Add($"  새 주문: A-004 자리 {c3.GetSiblingIndex()} / 마지막 카드 {last} · 맨 아래로 굴렀나 {(Room().Scroll != null ? Room().Scroll.verticalNormalizedPosition : -1f):0.00}");
                return c3.GetSiblingIndex() == last && Room().Scroll != null && Room().Scroll.verticalNormalizedPosition < 0.05f;
            }, "새 주문이 들어오면 맨 아래 카드로 · 대화방이 맨 아래로 굴러간다");
            Do(() => Btn(CardOf("O-R3"), "Reject")?.onClick.Invoke());
            Wait(() => R0926ShopSheet.I.ModalShowing && !R0926ShopSheet.Locked, 3f, "거절 이유 창");
            Sleep(0.4f);
            Shot("shoproom_reject");
            Do(() =>
            {
                Button chip = null, go = null;
                foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude))
                {
                    if (Label(b) == "지금 너무 바빠요") chip = b;
                    if (b.name == "RejectGo") go = b;
                }
                chip?.onClick.Invoke();
                go?.onClick.Invoke();
                if (chip == null || go == null) log.Add($"  거절 창 단추: 이유 {(chip != null)} · 거절하기 {(go != null)}");
            });
            Wait(() => status["O-R3"] == "rejected" && CardOf("O-R3") != null && Btn(CardOf("O-R3"), "Reject") == null, 6f, "거절됨");
            Sleep(0.4f);
            Check(() =>
            {
                log.Add($"  거절: 보낸 것 {rejectBody} · 카드 「{TextsIn(CardOf("O-R3"))}」");
                return rejectBody != null && rejectBody.Contains("지금너무바빠요") && TextsIn(CardOf("O-R3")).Contains("거절") && TextsIn(CardOf("O-R3")).Contains("시험님이 거절했어요");
            }, "「거절」 → 이유 고르기 창 → 「지금 너무 바빠요」 · 「거절하기」 — 서버에 이유 · 카드에 「거절 · 시험님이 거절했어요」");

            // ── 7) 멈추기 30분 ──
            Do(() => Btn(Room().Bottom, "Pause")?.onClick.Invoke());
            Wait(() => R0926ShopSheet.I.ModalShowing && !R0926ShopSheet.Locked, 3f, "멈추기 창");
            Do(() => { foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude)) if (Label(b) == "30분") { b.onClick.Invoke(); break; } });
            Wait(() => paused != null && TextsIn(Room().Bottom).Contains("까지 멈춤"), 6f, "멈춤");
            Sleep(0.4f);
            Shot("shoproom_paused");
            Check(() =>
            {
                log.Add($"  멈추기: 보낸 것 {pauseBody} · 위 띠 「{TextsIn(Room().TopBar)}」 · 아래 띠 「{TextsIn(Room().Bottom)}」");
                return pauseBody != null && pauseBody.Contains("\"pause_min\":30") && TextsIn(Room().TopBar).Contains("새 주문을 받지 않아요") && TextsIn(Room().Bottom).Contains("까지 멈춤");
            }, "「멈추기」 → 30분 — 서버에 pause_min 30 · 위에 「○○:○○까지 새 주문을 받지 않아요」 · 아래 「○○:○○까지 멈춤」");
            Do(() => Btn(Room().Bottom, "Pause")?.onClick.Invoke());
            Wait(() => R0926ShopSheet.I.ModalShowing && !R0926ShopSheet.Locked, 3f, "멈추기 창 (다시 받기)");
            Do(() => { foreach (var b in Object.FindObjectsByType<Button>(FindObjectsInactive.Exclude)) if (b.name == "Resume") { b.onClick.Invoke(); break; } });
            Wait(() => paused == null && TextsIn(Room().Bottom).Contains("멈추기"), 6f, "다시 받기");
            Check(() => pauseBody.Contains("\"pause_min\":0") && !TextsIn(Room().TopBar).Contains("받지 않아요"), "「다시 받기」 — pause_min 0 · 띠가 사라진다");

            // ── 7-1) 「가게 관리」 → 웹을 닫으면 가게 대화방 그대로 (12-10 대표님 「아예 '메세지'탭으로 이동하거든?」) ──
            int askedBefore = 0;
            Wait(() => !R0926ShopSheet.I.ModalShowing && !R0926ShopSheet.Locked, 3f, "멈추기 창 닫힘");
            Sleep(0.3f);
            Do(() => { R0926Web.EditorLast = null; linkTo = null; Btn(Room().Bottom, "Manage")?.onClick.Invoke(); });
            Wait(() => !string.IsNullOrEmpty(R0926Web.EditorLast), 4f, "가게 관리 열림");
            Check(() =>
            {
                log.Add($"  가게 관리: to={linkTo} · 연 주소 {R0926Web.EditorLast} · 대화방 {(Room() != null ? "그대로" : "닫힘")} · 메세지 창 {(MessagePanelManager.Instance.messagePanel.activeInHierarchy ? "열림" : "닫힘")}");
                return linkTo == "/shop" && R0926Web.EditorLast.Contains("/shop/enter") && Room() != null && R0926ShopSheet.Showing && MessagePanelManager.Instance.messagePanel.activeInHierarchy;
            }, "대화방 「가게 관리」 → 사장님 웹 /shop — 대화방은 닫지 않고 그대로 둔다");
            Do(() =>
            {
                askedBefore = ordersAsked;
                var f = typeof(R0926Web).GetField("Returned", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
                (f?.GetValue(null) as System.Action<string>)?.Invoke("");   // 아이폰 — 웹 창을 닫았다
            });
            Wait(() => ordersAsked > askedBefore, 4f, "돌아와 주문을 다시 물음");
            Sleep(0.4f);
            Check(() =>
            {
                log.Add($"  웹 닫음: 대화방 {(Room() != null ? Room().ShopId : "없음")} · 주문 다시 물음 {ordersAsked - askedBefore}번 · 메세지 창 {(MessagePanelManager.Instance.messagePanel.activeInHierarchy ? "열림" : "닫힘")}");
                return Room() != null && Room().ShopId == SrShop && R0926ShopSheet.Showing && MessagePanelManager.Instance.messagePanel.activeInHierarchy;
            }, "웹 창을 닫으면 — 원래 있던 가게 대화방 (메세지 목록으로 가지 않는다) · 주문을 새로 묻는다");

            // ── 8) ‹ → 메세지 목록 그대로 (안 읽음 없음) ──
            Do(() => R0926ShopSheet.I.Pop());
            Wait(() => !R0926ShopSheet.Showing, 3f, "대화방 닫힘");
            Sleep(0.5f);
            Check(() =>
            {
                var row = Row();
                var badge = row != null ? row.transform.Find("Content/UnreadBadge") : null;
                log.Add($"  돌아옴: 메세지 창 {(MessagePanelManager.Instance.messagePanel.activeInHierarchy ? "열림" : "닫힘")} · 가게 줄 안 읽음 {(badge != null && badge.gameObject.activeSelf ? "있음" : "없음")}");
                return MessagePanelManager.Instance.messagePanel.activeInHierarchy && row != null && badge != null && !badge.gameObject.activeSelf;
            }, "‹ 를 누르면 메세지 목록 그대로 — 가게 줄 안 읽음이 사라졌다 (받기 전 주문 없음)");

            // ── 9) 새 주문 알림을 누르면 가게 대화방 ──
            Do(() => R0926ShopLinks.Push(new Dictionary<string, string> { { "msg_type", "shop_order_new" }, { "shop_id", SrShop }, { "order_no", "O-R3" } }, true));
            Wait(() => Room() != null && Room().ShopId == SrShop && !R0926ShopSheet.Locked, 8f, "알림 → 대화방");
            Check(() => Room() != null && MessagePanelManager.Instance.messagePanel.activeInHierarchy, "새 주문 알림을 누르면 — 메세지 창 위에 그 가게 대화방 (예전엔 사장님 웹 주문 화면)");
            Do(() => R0926ShopSheet.I.CloseAll());
            Do(() => MessagePanelManager.Instance?.CloseMessagePanel());
            Sleep(0.6f);

            // ── 10) 프로필 「프로필 편집」 위 「내 가게」 ──
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active("FullProfilePanel") && GameObject.Find("MyShopButton0926") != null, 6f, "내 프로필 「내 가게」");
            Sleep(0.6f);
            Shot("shoproom_profile");
            Check(() =>
            {
                var mine = GameObject.Find("MyShopButton0926");
                var edit = ProfileManager.Instance.editProfileButton;
                if (mine == null || edit == null) return false;
                var a = (RectTransform)mine.transform; var e = (RectTransform)edit.transform;
                Vector3[] ca = new Vector3[4], ce = new Vector3[4];
                a.GetWorldCorners(ca); e.GetWorldCorners(ce);
                string t = mine.GetComponentInChildren<Text>()?.text;
                log.Add($"  내 가게: 「{t}」 · 위끝 {ca[1].y:0} 아래끝 {ca[0].y:0} / 프로필 편집 위끝 {ce[1].y:0} · 폭 {a.rect.width:0} / {e.rect.width:0}");
                return t == "내 가게" && ca[0].y > ce[1].y && Mathf.Abs(a.rect.width - e.rect.width) < 1f;
            }, "내 프로필 「프로필 편집」 바로 위에 같은 폭 「내 가게」 (내가 사장님 · 직원인 가게가 있을 때만)");
            Do(() => GameObject.Find("MyShopButton0926")?.GetComponent<Button>()?.onClick.Invoke());
            Wait(() => !string.IsNullOrEmpty(R0926Web.EditorLast), 4f, "가게 관리 열림");
            Check(() => { log.Add($"  가게 관리: to={linkTo} · 연 주소 {R0926Web.EditorLast}"); return linkTo == "/shop" && R0926Web.EditorLast.Contains("/shop/enter"); }, "「내 가게」 → 가게 관리(사장님 웹 /shop — 로그인 이어서)");
            Do(() => { if (ProfileManager.Instance != null && ProfileManager.Instance.closeButton != null) ProfileManager.Instance.closeButton.onClick.Invoke(); });
            Sleep(0.5f);

            // ── 11) 로그아웃하면 가게 줄 · 「내 가게」 없음 ──
            Do(() => SfLogin(false));
            Wait(() => R0926ShopInbox.Shops.Count == 0, 3f, "로그아웃 → 가게 줄 없음");
            Check(() => R0926ShopInbox.Shops.Count == 0 && R0926ShopInbox.TotalNew == 0, "로그아웃하면 가게 줄이 비고 안 읽음에서도 빠진다");
            Do(() =>
            {
                MessagePanelManager.EditorBase = null;
                ProfileManager.EditorMine = null;
                PlayerPrefs.DeleteKey("shop_ring_" + SrShop);
                log.Add("  가게 서버 부름: " + string.Join(", ", R0926ShopApi.EditorCalls.FindAll(c => !c.StartsWith("GET /api/shop/me/orders") && !c.StartsWith("GET /api/shop/me/inbox"))));
            });
        }
    }
}
