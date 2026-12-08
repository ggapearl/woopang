using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-29 우팡 다음(가게 · 단골 선결제) 앱 화면 — documents/woopang_next_flow.html
        //  · 가게 창 위 알약: 「메뉴 · 주문」(보라) · 「단골 되기」(금색) · 사장님 확인 줄 / 준비중 가게(503)는 알약 없음 · ⋯ 시트 「정보수정」 왼쪽 「가게등록」 칸
        //  · 단골 선결제: D1 소개 → D2 고르기(넘는 상품은 흐리게 + 남은 한도) → D3 확인 네 줄(다 눌러야 결제) → 결제 화면(앱 안 브라우저 · 열지 않음) →
        //    결제창에서 돌아옴(woopang://pay?prepaid=) → 서버에 다시 물어 「단골이 됐어요」 → 내 크레딧(D6) · 쿠폰 쓰기 · 돌려받기 → 「가게 창 열기」 → 분홍 알약 → 잔액 시트(D4)
        //  · 주문 알약(만드는 중) → 준비 완료 → 진동벨 → 「받았어요」 → 알약 사라짐
        //  · 내 프로필 「단골 가게 2곳 · 크레딧 …」 줄 → 단골 가게 목록 → 가게 크레딧
        //  서버 대신 R0926ShopApi.EditorFake 가 대답한다 (운영 서버 · 결제창에 닿지 않음). 시험 아이디로 로그인한 척만 한다. 끝나면 되돌린다
        private static bool shRun;
        private const string ShShop = "st_t_shop", ShPrep = "st_t_prep", ShShop2 = "st_t_shop2", ShName = "시험 단골 카페", ShPurchase = "PP-T1129";
        private const string MoreBtn = "FullScreenPanel/FullScreenGuide/TopUIPanel/FixButton";   // 장소 창 오른쪽 위 ⋯ (PlanPlaceEdit 과 같은 길)
        // 시험 사진 — 우팡 서버의 가게 아이콘 (그림 파일만 받는다 · 가게 API 는 시험 대답)
        private const string ShPhoto1 = "https://woopang.com/shop/icon-512.png", ShPhoto2 = "https://woopang.com/shop/icon-192.png", ShPhoto3 = "https://woopang.com/shop/apple-touch-icon.png";

        private static void ShFinish()
        {
            if (!shRun) return;
            shRun = false;
            R0926ShopApi.EditorFake = null;
            R0926Web.EditorQuiet = false;
            if (R0926ShopSheet.I != null) R0926ShopSheet.I.CloseAll();
            PlayerPrefs.DeleteKey("shop_orders_active_until");
            try { System.IO.File.Delete(System.IO.Path.Combine(Application.persistentDataPath, "shop_menu", ShShop + ".json")); } catch (System.Exception) { }
            SfLogin(false);
            ProfileManager.EditorBase = null;
            FollowManager.EditorBase = null;
            R0926FriendsMap.EditorBase = null;
            R0926Nearby.EditorBase = null;
            R0926HuntApi.EditorBase = null;
            MessagePanelManager.EditorBase = null;
        }

        private static void PlanShop()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            DoubleTap3D host = null;
            bool regular = false, refunded = false;
            string purchaseStatus = "created";
            string order = null;   // 지금 주문 (서버 대답 글)
            string counterBody = null, counterStatus = "paid";   // 12-06 카운터에서 결제 — 앱이 보낸 주문 글 · 그 주문 상태
            var store = new StoreData { id = ShShop, name = ShName, category = "cafe", upjong = "카페", floor = "1", addr = "서울 종로구 시험로 1", lat = 37.5759, lon = 126.9768, tel = "02-000-0000", source = "test" };
            var prep = new StoreData { id = ShPrep, name = "시험 준비중 가게", category = "food", upjong = "한식", addr = "서울 종로구 시험로 2", lat = 37.5760, lon = 126.9769, source = "test" };

            KeyValuePair<long, string>? R(long code, string s) => new KeyValuePair<long, string>(code, s);
            bool Has(string body, string kv) => body != null && body.Replace(" ", "").Contains(kv);
            string Iso(System.DateTime t) => t.ToString("yyyy-MM-dd'T'HH:mm:ss") + "+09:00";
            string ShopObj(string id, string name) => "{\"id\":\"" + id + "\",\"name\":\"" + name + "\"}";
            string Purchase() => "{\"no\":\"" + ShPurchase + "\",\"status\":\"" + purchaseStatus + "\",\"shop\":" + ShopObj(ShShop, ShName)
                + ",\"price\":300000,\"credit\":345000,\"bonus\":45000,\"pct\":15,\"benefit\":\"매달 아메리카노 쿠폰 1장 (6개월)\"}";
            string Summary(string id, string name) => "{\"ok\":true,\"shop\":{\"id\":\"" + id + "\",\"name\":\"" + name + "\",\"state\":\"open\",\"verified\":true,"
                + "\"byline\":\"영업 중\",\"prep_min\":15,\"menu_count\":6,\"menu_ver\":3,\"photos\":[\"" + ShPhoto1 + "\",\"" + ShPhoto2 + "\"]},"
                + "\"buttons\":{\"menu\":true,\"prepaid\":true},\"gates\":{\"menu\":true,\"order\":true,\"table_qr\":true,\"prepaid\":true,\"owner\":true},"
                + "\"order_open\":true,\"prepaid_open\":true,"
                + (regular && id == ShShop ? "\"regular\":{\"balance\":" + (refunded ? 0 : 462000) + ",\"coupons\":" + (refunded ? 0 : 1) + ",\"label\":\"단골 · 잔액 " + (refunded ? "0원" : "46.2만") + "\"}," : "\"regular\":null,")
                + "\"me\":{\"claim\":\"none\",\"owner\":false}}";
            string Products() => "{\"ok\":true,\"shop\":" + ShopObj(ShShop, ShName) + ",\"open\":true,\"full\":false,\"goal\":5000000,\"raised\":" + (purchaseStatus == "paid" ? 2150000 : 1850000) + ","
                + "\"person_cap\":1000000,\"my_paid\":" + (purchaseStatus == "paid" ? 450000 : 150000) + ",\"notice\":\"투자가 아니에요 — 이 가게에서만 쓰는 선결제 크레딧이에요\",\"products\":["
                + "{\"id\":1,\"price\":100000,\"credit\":110000,\"bonus\":10000,\"pct\":10,\"benefit\":\"\",\"available\":true},"
                + "{\"id\":2,\"price\":300000,\"credit\":345000,\"bonus\":45000,\"pct\":15,\"benefit\":\"매달 아메리카노 쿠폰 1장 (6개월)\",\"available\":true},"
                + "{\"id\":3,\"price\":1000000,\"credit\":1200000,\"bonus\":200000,\"pct\":20,\"benefit\":\"매달 브런치 세트 쿠폰 (12개월)\",\"available\":false,\"why\":\"한 가게에 넣을 수 있는 돈을 넘어요 — 남은 한도 85만 원\"}]}";
            string Mine() => "{\"ok\":true,\"shop\":" + ShopObj(ShShop, ShName) + (refunded
                ? ",\"balance\":0,\"paid_in\":450000,\"cap\":1000000,\"bonus\":55000,\"used\":288000,\"refund\":{\"kind\":\"none\",\"amount\":0,\"text\":\"돌려받을 돈이 없어요\"},\"coupons\":[],"
                : ",\"balance\":462000,\"paid_in\":450000,\"cap\":1000000,\"bonus\":55000,\"used\":288000,"
                  + "\"refund\":{\"kind\":\"balance\",\"amount\":162000,\"text\":\"낸 돈의 64%를 써서 남은 낸 돈을 돌려받을 수 있어요 (더해 준 크레딧 · 혜택은 빼고)\"},"
                  + "\"coupons\":[{\"id\":11,\"title\":\"아메리카노 1잔\",\"usable\":true},{\"id\":12,\"title\":\"아메리카노 1잔\",\"held\":true},"
                  + "{\"id\":13,\"title\":\"아메리카노 1잔\",\"usable\":false,\"from\":\"" + Iso(System.DateTime.Now.Date.AddMonths(1)) + "\"}],")
                + "\"history\":[{\"kind_text\":\"넣음\",\"memo\":\"30만 원 상품\",\"amount\":300000,\"at\":\"" + Iso(System.DateTime.Now.AddMinutes(-3)) + "\"},"
                + "{\"kind_text\":\"더함\",\"memo\":\"+15%\",\"amount\":45000,\"at\":\"" + Iso(System.DateTime.Now.AddMinutes(-3)) + "\"},"
                + "{\"kind_text\":\"씀\",\"memo\":\"주문 A-07\",\"amount\":-12600,\"at\":\"" + Iso(System.DateTime.Now.AddDays(-2)) + "\"}"
                + (refunded ? ",{\"kind_text\":\"돌려줌\",\"memo\":\"\",\"amount\":-162000,\"at\":\"" + Iso(System.DateTime.Now) + "\"}" : "") + "]}";
            string MineAll() => "{\"ok\":true,\"total\":" + (refunded ? 38000 : 500000) + ",\"count\":2,\"shops\":["
                + "{\"shop_id\":\"" + ShShop + "\",\"name\":\"" + ShName + "\",\"balance\":" + (refunded ? 0 : 462000) + ",\"paid_in\":450000,\"cap\":1000000,\"coupons\":" + (refunded ? 0 : 1) + ",\"coupon_titles\":" + (refunded ? "[]" : "[\"아메리카노 1잔\"]") + ",\"monthly_left\":" + (refunded ? 0 : 5) + "},"
                + "{\"shop_id\":\"" + ShShop2 + "\",\"name\":\"시험 동네 빵집\",\"balance\":38000,\"paid_in\":50000,\"cap\":1000000,\"coupons\":0,\"coupon_titles\":[],\"monthly_left\":0}]}";
            string Item(int id, int cat, string name, long price, string photo) => "{\"id\":" + id + ",\"cat\":" + cat + ",\"name\":\"" + name + "\",\"desc\":\"\",\"state\":\"on\",\"price\":" + price
                + ",\"thumb\":" + (photo != null ? "\"" + photo + "\"" : "\"\"") + ",\"photos\":" + (photo != null ? "[\"" + photo + "\"]" : "[]") + ",\"takeout\":true,\"dinein\":true,\"groups\":[]}";
            string MenuJson() => "{\"ok\":true,\"ver\":3,\"state\":\"open\",\"byline\":\"영업 중\",\"hours\":\"매일 08:00 – 21:00\",\"prep_min\":15,\"order_open\":true,\"table_open\":false,"
                + "\"how\":{\"takeout\":true,\"bell\":true,\"table\":false},\"gates\":{\"menu\":true,\"order\":true,\"table_qr\":true,\"prepaid\":true},\"shop\":" + ShopObj(ShShop, ShName) + ","
                + "\"pay\":{\"counter\":true,\"counter_first\":false,\"card\":true},"
                + "\"cats\":[{\"id\":1,\"name\":\"커피\"},{\"id\":2,\"name\":\"빵\"}],\"items\":["
                + Item(101, 1, "아메리카노", 4500, ShPhoto1) + "," + Item(102, 1, "카페라테", 5000, ShPhoto2) + "," + Item(103, 1, "바닐라라테", 5500, ShPhoto2) + ","
                + Item(201, 2, "크루아상", 3600, ShPhoto3) + "," + Item(202, 2, "소금빵", 3200, null) + "]}";
            string Order(string status) => "{\"no\":\"O-T1129\",\"call_no\":\"A-12\",\"how\":\"pickup\",\"status\":\"" + status + "\",\"shop\":" + ShopObj(ShShop, ShName)
                + ",\"items\":[{\"name\":\"아메리카노\",\"qty\":2},{\"name\":\"크루아상\",\"qty\":1}],\"pay_amount\":12600,\"calls\":0,"
                + "\"ready_eta\":\"" + Iso(System.DateTime.Now.AddMinutes(12)) + "\",\"ready_at\":\"" + (status == "ready" ? Iso(System.DateTime.Now) : "") + "\"}";
            string CounterOrder() => "{\"no\":\"O-T1206C\",\"call_no\":\"A-13\",\"how\":\"bell\",\"how_text\":\"매장 · 진동벨\",\"status\":\"" + counterStatus + "\",\"shop\":" + ShopObj(ShShop, ShName)
                + ",\"items\":[{\"name\":\"아메리카노\",\"qty\":2},{\"name\":\"크루아상\",\"qty\":1}],\"subtotal\":12600,\"pay_amount\":12600,\"calls\":0,\"paid_at\":\"" + Iso(System.DateTime.Now) + "\","
                + "\"pay_at\":\"counter\",\"pay_first\":false,\"counter_paid\":false,\"can_cancel\":" + (counterStatus == "paid" ? "true" : "false") + ","
                + "\"pay_text\":\"" + (counterStatus == "paid" ? "카운터에서 12,600원 내 주세요" : "") + "\",\"status_text\":\"" + (counterStatus == "paid" ? "사장님 확인 기다리는 중" : "주문을 취소했어요") + "\"}";

            // 사람이 올린 장소(pl_<장소번호>) — 등록 전이라 알약 없음 · can_claim 은 서버가 「올린 사람인가」로 정한다 (11-30)
            const string PlMine = "pl_990001", PlOther = "pl_990002";
            string PlSummary(string id, bool canClaim) => "{\"ok\":true,\"shop\":{\"id\":\"" + id + "\",\"name\":\"시험 장소\",\"state\":\"open\",\"verified\":false,\"byline\":\"\","
                + "\"prep_min\":15,\"menu_count\":0,\"menu_ver\":0,\"photos\":[]},\"buttons\":{\"menu\":false,\"prepaid\":false},"
                + "\"gates\":{\"menu\":true,\"order\":true,\"table_qr\":true,\"prepaid\":true,\"owner\":true},\"order_open\":false,\"prepaid_open\":false,\"regular\":null,"
                + "\"me\":{\"claim\":\"none\",\"owner\":false,\"can_claim\":" + (canClaim ? "true" : "false") + "}}";

            KeyValuePair<long, string>? Fake(string method, string path, string body)
            {
                string p = path;
                int q = p.IndexOf('?');
                if (q >= 0) p = p.Substring(0, q);
                if (method == "GET" && p == "/api/shop/" + ShShop + "/summary") return R(200, Summary(ShShop, ShName));
                if (method == "GET" && p == "/api/shop/" + ShPrep + "/summary") return R(503, "{\"ok\":false,\"error\":\"PREPARING\",\"message\":\"서비스 준비중입니다\"}");
                if (method == "GET" && p == "/api/shop/" + PlMine + "/summary") return R(200, PlSummary(PlMine, true));
                if (method == "GET" && p == "/api/shop/" + PlOther + "/summary") return R(200, PlSummary(PlOther, false));
                if (method == "GET" && p == "/api/prepaid/" + ShShop + "/products") return R(200, Products());
                if (method == "GET" && p == "/api/shop/" + ShShop + "/menu") return R(200, MenuJson());
                if (method == "POST" && p == "/api/prepaid/" + ShShop + "/quote")
                {
                    if (!Has(body, "\"product\":2")) return R(400, "{\"ok\":false,\"error\":\"unavailable\",\"message\":\"이 상품은 고를 수 없어요\"}");
                    return R(200, "{\"ok\":true,\"quote\":{\"shop\":" + ShopObj(ShShop, ShName) + ",\"product\":2,\"price\":300000,\"credit\":345000,\"bonus\":45000,\"pct\":15,"
                        + "\"benefit\":\"매달 아메리카노 쿠폰 1장 (6개월)\",\"test\":true,\"after\":{\"paid_in\":450000,\"cap\":1000000},"
                        + "\"notice\":\"투자가 아니에요 — 이 가게에서만 쓰는 선결제 크레딧이에요\",\"checks\":["
                        + "\"만 19세 이상만 할 수 있어요\",\"이 가게에서만 써요 — 다른 가게 · 현금으로 바꿀 수 없어요\","
                        + "\"산 뒤 7일 안에 쓰지 않았으면 전액 돌려받아요 · 그 뒤에는 낸 돈의 60% 이상 쓰면 남은 낸 돈을 돌려받아요 (더해 준 크레딧 · 혜택은 빼고)\","
                        + "\"가게가 문을 닫으면 쓴 만큼 빼고 낸 돈을 돌려받아요\"]}}");
                }
                if (method == "POST" && p == "/api/prepaid/" + ShShop)
                {
                    bool good = Has(body, "\"product\":2") && Has(body, "\"adult\":true") && Has(body, "\"agree\":true") && System.Text.RegularExpressions.Regex.IsMatch((body ?? "").Replace(" ", ""), "\"idem\":\"[0-9a-f]{8,}\"");
                    if (!good) return R(400, "{\"ok\":false,\"error\":\"bad\",\"message\":\"확인을 다시 해 주세요\"}");
                    return R(201, "{\"ok\":true,\"purchase\":" + Purchase() + ",\"pay_url\":\"https://woopang.com/shop/pay/test-" + ShPurchase + "\"}");
                }
                if (method == "GET" && p == "/api/prepaid/purchase/" + ShPurchase) return R(200, "{\"ok\":true,\"purchase\":" + Purchase() + (purchaseStatus == "created" ? ",\"pay_url\":\"https://woopang.com/shop/pay/test-" + ShPurchase + "\"" : "") + "}");
                if (method == "GET" && p == "/api/prepaid/" + ShShop + "/mine") return R(200, Mine());
                if (method == "POST" && p == "/api/prepaid/" + ShShop + "/coupons/11/use") return R(200, "{\"ok\":true,\"used_at\":\"" + Iso(System.DateTime.Now) + "\"}");
                if (method == "POST" && p == "/api/prepaid/" + ShShop + "/refund")
                {
                    if (!Has(body, "\"amount\":162000")) return R(409, "{\"ok\":false,\"error\":\"changed\",\"message\":\"돌려받을 돈이 바뀌었어요\"}");
                    refunded = true;
                    return R(200, "{\"ok\":true,\"message\":\"162,000원을 돌려드렸어요 — 카드 취소는 3~5일 걸릴 수 있어요\"}");
                }
                if (method == "GET" && p == "/api/prepaid/mine") return R(200, MineAll());
                if (method == "GET" && p == "/api/prepaid/" + ShShop2 + "/mine")
                    return R(200, "{\"ok\":true,\"shop\":" + ShopObj(ShShop2, "시험 동네 빵집") + ",\"balance\":38000,\"paid_in\":50000,\"cap\":1000000,\"bonus\":5000,\"used\":17000,"
                        + "\"refund\":{\"kind\":\"none\",\"amount\":0,\"text\":\"낸 돈의 60% 이상 쓰면 남은 낸 돈을 돌려받을 수 있어요 (지금 34%)\"},\"coupons\":[],\"history\":[]}");
                if (method == "POST" && p == "/api/shop/orders")
                {
                    counterBody = body;
                    if (!Has(body, "\"pay\":\"counter\"")) return R(400, "{\"ok\":false,\"error\":\"bad\",\"message\":\"시험은 카운터 결제만 받아요\"}");
                    counterStatus = "paid";
                    return R(201, "{\"ok\":true,\"order\":" + CounterOrder() + "}");
                }
                if (method == "GET" && p == "/api/shop/orders/O-T1206C") return R(200, "{\"ok\":true,\"order\":" + CounterOrder() + "}");
                if (method == "POST" && p == "/api/shop/orders/O-T1206C/cancel") { counterStatus = "canceled"; return R(200, "{\"ok\":true,\"order\":" + CounterOrder() + "}"); }
                if (method == "GET" && p == "/api/shop/orders/mine")
                    return R(200, order == null ? "{\"ok\":true,\"active\":[],\"recent\":[]}" : "{\"ok\":true,\"active\":" + (!order.Contains("\"status\":\"done\"") ? "[" + order + "]" : "[]") + ",\"recent\":[" + order + "]}");
                if (method == "POST" && p == "/api/shop/orders/O-T1129/received") { order = Order("done"); return R(200, "{\"ok\":true,\"order\":" + order + "}"); }
                if (method == "GET" && p == "/api/shop/orders/O-T1129") return R(200, "{\"ok\":true,\"order\":" + (order ?? Order("accepted")) + "}");
                return R(404, "{\"ok\":false,\"error\":\"not_found\",\"message\":\"시험 서버에 없는 주소예요\"}");   // 진짜 서버로 가지 않게
            }

            // ── 도우미 ──
            R0926ShopSheet Sheet() => R0926ShopSheet.I;
            R0926ShopPage Top() => Sheet() != null ? Sheet().Top : null;
            string TopName() => Top() == null ? "-" : Top().GetType().Name.Replace("R0926Shop", "");
            string Texts(Transform t)
            {
                if (t == null) return "";
                var parts = new List<string>();
                foreach (var x in t.GetComponentsInChildren<Text>(false)) if (!string.IsNullOrEmpty(x.text)) parts.Add(x.text);
                return string.Join(" | ", parts);
            }
            bool TopHas(string s) => Top() != null && Texts(Top().Root).Contains(s);
            Button ButtonWith(Transform root, string label)
            {
                if (root == null) return null;
                foreach (var b in root.GetComponentsInChildren<Button>(false))
                    foreach (var x in b.GetComponentsInChildren<Text>(false))
                        if (x.text == label || x.text.StartsWith(label)) return b;
                return null;
            }
            // 화면 안 = UI 바탕(루트 캔버스) 좌우 안 — 시험 중 에디터 창이 잠깐 바뀌면 Screen.width 가 흔들려서 캔버스로 잰다
            bool InCanvas(RectTransform rt)
            {
                if (rt == null) return false;
                var cv = rt.GetComponentInParent<Canvas>();
                if (cv == null) return false;
                var root = cv.rootCanvas.transform as RectTransform;
                var a = new Vector3[4]; var b = new Vector3[4];
                rt.GetWorldCorners(a); root.GetWorldCorners(b);
                return a[0].x >= b[0].x - 1f && a[2].x <= b[2].x + 1f;
            }
            void Press(string label)
            {
                var b = ButtonWith(Top() != null ? Top().Root : null, label);
                if (b == null) { log.Add("  누를 버튼 없음 「" + label + "」 (지금 " + TopName() + ")"); return; }
                if (R0926ShopSheet.Locked) log.Add("  「" + label + "」 — 화면이 움직이는 중이라 앱이 누름을 버림");
                b.onClick.Invoke();
            }
            List<Button> Named(Transform root, string name)
            {
                var list = new List<Button>();
                if (root == null) return list;
                foreach (var b in root.GetComponentsInChildren<Button>(false)) if (b.name == name) list.Add(b);
                return list;
            }
            R0926ShopModal Modal()
            {
                var s = Sheet();
                if (s == null) return null;
                var f = typeof(R0926ShopSheet).GetField("modals", F);
                var list = f != null ? f.GetValue(s) as System.Collections.IList : null;
                return list != null && list.Count > 0 ? list[list.Count - 1] as R0926ShopModal : null;
            }
            bool WinOpen() => host != null && host.fullscreenCanvasGroup != null && host.fullscreenCanvasGroup.gameObject.activeSelf && DoubleTap3D.Shown == host;
            bool WinClosed() => host == null || host.fullscreenCanvasGroup == null || !host.fullscreenCanvasGroup.gameObject.activeSelf;
            var win = R0926ShopWindow.I;
            string PillText(Button b) => b != null && b.gameObject.activeInHierarchy ? b.GetComponentInChildren<Text>(true)?.text ?? "" : "(안 보임)";
            bool PillsShown() => win != null && win.pills != null && win.pills.gameObject.activeInHierarchy && win.pillsGroup != null && win.pillsGroup.alpha > 0.95f;
            void OpenStore(StoreData s) { host = R0926PlaceInfo.Host(); if (host != null && host.IsReady && R0926PlaceInfo.Fill(host, s)) host.OpenInfo(); }
            var orders = R0926ShopOrders.I;
            bool OrderPillShown() => orders != null && orders.pill != null && orders.pill.gameObject.activeInHierarchy && orders.pillGroup != null && orders.pillGroup.alpha > 0.95f;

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
                R0926Web.EditorQuiet = true;   // 결제창은 열지 않는다 (주소만 본다)
                ProfileManager.EditorBase = FollowManager.EditorBase = R0926FriendsMap.EditorBase = "http://127.0.0.1:9";
                R0926Nearby.EditorBase = R0926HuntApi.EditorBase = "http://127.0.0.1:9";
                SfLogin(true);
                win = R0926ShopWindow.I;
                orders = R0926ShopOrders.I;
                host = R0926PlaceInfo.Host();
            });
            Wait(() => host != null && host.IsReady, 10f, "대리 정보 창 준비");
            Check(() =>
            {
                log.Add($"  가게 화면 {(Sheet() != null ? "있음" : "없음")} · 가게 창 {(win != null ? "있음" : "없음")} · 주문 {(orders != null ? "있음" : "없음")} · 알약 {(win != null && win.menuPill != null && win.prepaidPill != null ? "둘 다 이어짐" : "빠짐")} · 주문 알약 {(orders != null && orders.pill != null ? "이어짐" : "빠짐")}");
                return Sheet() != null && win != null && orders != null && win.menuPill != null && win.prepaidPill != null && win.createdBy != null && orders.pill != null && R0926ShopStyle.I != null;
            }, "장면에 가게 부품이 붙어 있다 (Shop0926 · 창 알약 · 주문 알약 · 글 모양)");

            // ── 0) 목록 위 분류 칩 「전체」 — 꽉 찬 흰 바탕 + 어두운 글자 (11-30 대표님 「배경은 흰색으로 해줘야 글자가 보여」) ──
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(1.2f);
            Shot("shop_cat_all_chip");
            Check(() =>
            {
                R0926FilterChip chip = null;
                foreach (var x in Object.FindObjectsByType<R0926FilterChip>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                    if (x.name == "CategoryToggle" && x.transform.parent != null && x.transform.parent.name == "FilterButtonPanel") chip = x;
                var fm = Object.FindAnyObjectByType<FilterManager>();
                bool all = fm != null && (int)fm.CategoryState == 0;
                var img = chip != null ? chip.GetComponent<Image>() : null;
                var label = chip != null ? typeof(R0926FilterChip).GetField("label", F)?.GetValue(chip) as Text : null;
                int fills = chip != null ? chip.GetComponentsInChildren<R0926WindowFill>(true).Length : -1;
                log.Add($"  분류 칩 「{(label != null ? label.text : "-")}」 — 바탕 {(img != null ? "#" + ColorUtility.ToHtmlStringRGBA(img.color) : "없음")} · 글자 {(label != null ? "#" + ColorUtility.ToHtmlStringRGB(label.color) : "-")} · 물방울 {R0926MenuStyle.Droplet} · 창 바탕 맞춤 {fills}개");
                return !all || (chip != null && img != null && img.color == Color.white && label != null && label.color == R0926FilterChip.InkOnWhite
                    && chip.GetComponent<R0926SkinIgnore>() != null && fills == 0);
            }, "분류 칩 「전체」 — 물방울 창에서도 꽉 찬 흰 바탕 · 어두운 글자 (창 바탕 맞춤에서 빠짐)");
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            Wait(() => !Active("ListPanel"), 3f, "목록 닫힘");
            Sleep(0.5f);

            // ── 1) 준비중 가게 — 알약 없음 ──
            Do(() => OpenStore(prep));
            Wait(WinOpen, 5f, "준비중 가게 창 열림");
            Sleep(1.2f);
            Check(() =>
            {
                float a = win.createdByGroup != null ? win.createdByGroup.alpha : -1f;
                log.Add($"  준비중 가게: 알약 {(PillsShown() ? "보임" : "없음")} · 만든 사람 줄 「{(win.createdBy != null ? win.createdBy.text : "-")}」 (투명도 {a:0.00})");
                return !PillsShown() && win.createdBy != null && win.createdBy.text == "Created by WOOPANG" && a > 0.99f;
            }, "준비중(503) 가게 창은 지금 그대로 — 알약 없음 · 「Created by WOOPANG」 줄이 보인다");
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "창 닫힘");

            // ── 2) 메뉴 · 단골을 켠 가게 — 알약 두 개 · 사장님 확인 줄 ──
            Do(() => OpenStore(store));
            Wait(WinOpen, 5f, "가게 창 열림");
            Wait(PillsShown, 4f, "알약 나타남");
            Sleep(0.6f);
            Shot("shop_window_pills");
            Check(() =>
            {
                float a = win.createdByGroup != null ? win.createdByGroup.alpha : -1f;
                log.Add($"  알약 「{PillText(win.menuPill)}」 · 「{PillText(win.prepaidPill)}」 · 줄 「{win.createdBy.text}」 (줄 투명도 {a:0.00})");
                var mb = win.menuPill.GetComponent<Image>();
                log.Add($"  「메뉴 · 주문」 바탕 {(mb != null ? "#" + ColorUtility.ToHtmlStringRGB(mb.color) : "-")} (분홍 #{ColorUtility.ToHtmlStringRGB(R0926ShopStyle.I.pink)})");
                return PillsShown() && PillText(win.menuPill) == "메뉴 · 주문" && PillText(win.prepaidPill) == "단골 되기"
                    && !win.createdBy.text.Contains("준비 약") && a >= 0f && a < 0.05f && mb != null && mb.color == R0926ShopStyle.I.pink;
            }, "가게 창: 「메뉴 · 주문」(앱 강조 분홍) · 「단골 되기」 알약이 만든 사람 줄 자리에 — 줄 글자는 사라지고 「준비 약 15분」 없음 (12-05)");
            Check(() =>
            {
                // 12-05 대표님 「사진을 가리니까 '메뉴 / 주문' 이 그 위치에」 — 알약은 만든 사람 줄 칸 안에 들고, 아래끝이 사진 위끝보다 위 · 위끝이 이름 글 아래끝보다 아래
                var cb = win.createdBy.rectTransform;
                var menuRt = (RectTransform)win.menuPill.transform;
                var c1 = new Vector3[4]; var c3 = new Vector3[4]; var c4 = new Vector3[4];
                cb.GetWorldCorners(c1);
                menuRt.GetWorldCorners(c3);
                float scale = Mathf.Max(0.0001f, cb.lossyScale.y);
                float pillMid = (c3[0].y + c3[1].y) * 0.5f;
                bool inLine = pillMid <= c1[1].y + 1f && pillMid >= c1[0].y - 1f;
                float photoGap = 9999f;
                if (win.photo != null && win.photo.gameObject.activeInHierarchy)
                {
                    win.photo.GetWorldCorners(c4);
                    float pillX = (c3[0].x + c3[2].x) * 0.5f;
                    if (pillX > c4[0].x && pillX < c4[2].x) photoGap = (c3[0].y - c4[1].y) / scale;
                }
                float nameGap = 9999f;
                var nt = host.nameText;
                if (nt != null && nt.gameObject.activeInHierarchy)
                {
                    var c5 = new Vector3[4];
                    nt.rectTransform.GetWorldCorners(c5);
                    float h = nt.preferredHeight * nt.rectTransform.lossyScale.y, box = c5[1].y - c5[0].y;
                    float nameBottom = c5[1].y - (box + h) * 0.5f;   // 이름은 가운데 맞춤
                    nameGap = (nameBottom - c3[1].y) / scale;
                }
                log.Add($"  알약 가운데가 줄 칸 안 {(inLine ? "예" : "아니오")} · 알약 아래끝 → 사진 위끝 {photoGap:0} · 이름 글 아래끝 → 알약 위끝 {nameGap:0} (캔버스 단위) · 알약 {menuRt.rect.width:0}x{menuRt.rect.height:0} · 화면 폭 안 {(InCanvas(menuRt) ? "예" : "아니오")}");
                return InCanvas(menuRt) && inLine && photoGap >= 12f && nameGap >= 12f;
            }, "알약은 만든 사람 줄 자리 — 사진 위끝보다 12 이상 위(사진을 가리지 않음) · 이름 글과도 12 이상 떨어짐 · 화면 안");
            // 12-06 대표님 「사진 넘길 때마다 위아래로 버튼이 살짝 움직이거든?」 — 넘기는 동안(사진이 옆으로 밀려남) 알약 높이 그대로 · 글자 48
            float pillY0 = 0f, photoX0 = 0f, pillYMid = 0f;
            var slidingField = typeof(DoubleTap3D).GetField("isSliding", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            Do(() =>
            {
                pillY0 = ((RectTransform)win.menuPill.transform).position.y;
                photoX0 = win.photo.anchoredPosition.x;
                slidingField?.SetValue(host, true);
                win.photo.anchoredPosition = new Vector2(photoX0 + Screen.width * 0.6f, win.photo.anchoredPosition.y);
            });
            Sleep(0.3f);
            Do(() => pillYMid = ((RectTransform)win.menuPill.transform).position.y);
            Do(() =>
            {
                win.photo.anchoredPosition = new Vector2(photoX0, win.photo.anchoredPosition.y);
                slidingField?.SetValue(host, false);
            });
            Sleep(0.3f);
            Check(() =>
            {
                float y1 = ((RectTransform)win.menuPill.transform).position.y;
                var label = win.menuPill.GetComponentInChildren<Text>();
                log.Add($"  알약 높이(세계 y) 넘기기 전 {pillY0:0.0} · 넘기는 중 {pillYMid:0.0} · 끝난 뒤 {y1:0.0} · 글자 {(label != null ? label.fontSize : 0)}");
                return slidingField != null && Mathf.Abs(pillYMid - pillY0) < 0.5f && Mathf.Abs(y1 - pillY0) < 0.5f && label != null && label.fontSize == R0926ShopStyle.I.windowPillFont && label.fontSize >= 48;
            }, "사진을 넘기는 동안에도 「메뉴 · 주문」 알약이 제자리 (위아래로 안 움직임) · 글자 48 (12-06)");
            Check(() =>
            {
                var urls = host.ImageUrls;
                bool infoOff = host.placeInfoTextPanel == null || !host.placeInfoTextPanel.activeInHierarchy;
                log.Add($"  창 사진 {urls.Count}장 [{string.Join(", ", urls)}] · 글 쪽 숨김 {(host.InfoPageHidden ? "예" : "아니오")} · 글 판 {(infoOff ? "안 보임" : "보임")}");
                return host.InfoPageHidden && urls.Count == 2 && urls[0] == ShPhoto1 && urls[1] == ShPhoto2 && infoOff;
            }, "등록한 가게 창: 메뉴 대표 사진(서브 사진)이 먼저 · 글 쪽 없음");

            // 12-05 대표님 「'메뉴, 주문' 버튼이 아예 눌리지를 않는데?」 — onClick 을 바로 부르면 가린 것이 있어도 통과해서 몰랐다. 실제로 그 자리를 누르면 알약이 맞는지
            HitCheck(() => (RectTransform)win.menuPill.transform, false, "「메뉴 · 주문」 알약 자리를 누르면 알약이 맞는다 (위에 가리는 것 없음)");
            // 「메뉴 · 주문」 → 아래에서 메뉴판이 올라온다 (맨 위 사진 띠 · 메뉴 · 맨 아래 가게 정보)
            Do(() => win.menuPill.onClick.Invoke());
            Wait(() => Top() is R0926ShopMenuPage mp && mp.Menu != null && !R0926ShopSheet.Locked, 5f, "메뉴판 올라옴");
            Wait(() => { var hero = Top() != null && Top().Body != null ? Top().Body.Find("Hero") : null; if (hero == null) return false; int on = 0; foreach (var r in hero.GetComponentsInChildren<RawImage>(false)) if (r.enabled) on++; return on >= 3; }, 10f, "메뉴판 사진 받음");
            Sleep(0.6f);
            Shot("shop_menu_sheet");
            Check(() =>
            {
                var p = Top();
                if (!(p is R0926ShopMenuPage) || p.Frame == null) return false;
                var a = new Vector3[4]; var b = new Vector3[4];
                p.Frame.GetWorldCorners(a);
                p.Root.GetWorldCorners(b);
                float scale = p.Root.lossyScale.y;
                float gapTop = (b[1].y - a[1].y) / scale, gapBottom = (a[0].y - b[0].y) / scale;
                var hero = p.Body.Find("Hero");
                int n = hero != null ? hero.GetComponentsInChildren<RawImage>(true).Length : 0;
                var icon = p.Frame.Find("Header/Back/Icon");
                float rot = icon != null ? icon.localEulerAngles.z : -1f;
                if (icon == null) foreach (var x in p.Frame.Find("Header/Back")?.GetComponentsInChildren<Text>(true) ?? new Text[0]) rot = x.transform.localEulerAngles.z;
                log.Add($"  메뉴판: 위 틈 {gapTop:0} · 아래 {gapBottom:0} · 뒤 어둡게 {(p.Shade != null ? p.Shade.alpha.ToString("0.00") : "-")} · 사진 {n}장 · 닫기 꺾쇠 {rot:0}° · 가게 창 뒤에 {(WinOpen() ? "열림" : "닫힘")}");
                return p.Frame != p.Root && p.Shade != null && p.Shade.alpha > 0.99f && gapTop >= R0926ShopStyle.I.risePageTop - 1f && Mathf.Abs(gapBottom) < 1f
                    && n == 3 && Mathf.Abs(rot - 90f) < 1f && WinOpen();
            }, "메뉴판은 장소 창 위로 아래에서 올라온다 — 위에 틈 · 뒤는 어둡게 · 맨 위 사진 3장(메뉴 대표 사진) · 닫기는 아래 꺾쇠");
            Check(() =>
            {
                var t = Texts(Top().Body);
                return t.Contains("1/3") && t.Contains("아메리카노 · 4,500원") && t.Contains("커피") && t.Contains("소금빵");
            }, "메뉴판 사진 띠: 「1/3」 · 사진마다 「이름 · 값」 · 아래로 메뉴 줄");
            Do(() => { var s = Top().Scroll; if (s != null) { s.StopMovement(); s.verticalNormalizedPosition = 0f; } });
            Sleep(0.5f);
            Shot("shop_menu_info");
            Check(() =>
            {
                var box = Top().Body.Find("StoreInfo");
                string t = box != null ? Texts(box) : "";
                log.Add("  가게 정보: " + t.Replace("\n", " / "));
                return t.Contains("가게 정보") && t.Contains("영업 시간  매일 08:00 – 21:00") && t.Contains("주소  서울 종로구 시험로 1") && t.Contains("전화  02-000-0000") && t.Contains("카페 · 1층") && t.Contains("출처");
            }, "메뉴판 맨 아래 작게 「가게 정보」 — 영업 시간 · 주소 · 전화 · 업종 · 층 · 출처");

            // ── 2-1) 카운터에서 결제 (12-06 대표님 「카운트에서 결제하는 식으로 하는 게 좋을 것 같아. 당분간은 이렇게 하자」) ──
            //        12-08 — 받는 방법 · 주문 확인 화면 없이 장바구니 한 화면에서 (매장주문 기본 · 「주문 내용 · 취소 규칙」 확인 칸 없음)
            Do(() =>
            {
                R0926ShopCart.Clear();
                R0926ShopCart.Add(ShShop, ShName, new R0926ShopLine { id = 101, name = "아메리카노", basePrice = 4500, unit = 4500, qty = 2 });
                R0926ShopCart.Add(ShShop, ShName, new R0926ShopLine { id = 201, name = "크루아상", basePrice = 3600, unit = 3600, qty = 1 });
                if (Top() is R0926ShopMenuPage mp) Sheet().Push(new R0926ShopCartPage(mp));
                else log.Add("  메뉴판이 맨 위가 아님 (" + TopName() + ")");
            });
            Wait(() => Top() is R0926ShopCartPage && !R0926ShopSheet.Locked && TopHas("단골 크레딧"), 5f, "장바구니 (크레딧 받음)");
            Do(() => Press("단골 크레딧"));   // 크레딧을 끄면 카운터에서 낼 돈이 그대로 보인다
            Wait(() => TopHas("주문하기 · 카운터에서 12,600원"), 2f, "크레딧 끔");
            Sleep(0.4f);
            Shot("shop_counter_confirm");
            Check(() =>
            {
                var seg = Top().Body.Find("PaySegment");
                var cells = seg != null ? seg.GetComponentsInChildren<Text>(false) : new Text[0];
                string t = Texts(Top().Root);
                log.Add("  장바구니(주문): " + t.Replace("\n", " / "));
                return cells.Length == 2 && cells[0].text == "카운터에서 결제" && cells[0].color == R0926ShopStyle.I.chipOnInk && cells[1].text == "카드 · 간편결제"
                    && t.Contains("매장주문") && t.Contains("포장주문") && !t.Contains("받을 시간")
                    && t.Contains("주문은 지금 넣고, 돈은 받으러 가서 가게 카운터에서 내요") && t.Contains("카운터에서 낼 돈") && t.Contains("12,600원")
                    && t.Contains("카운터 결제 주문은 한 번에 하나만") && !t.Contains("확인했어요") && !t.Contains("결제할 돈");
            }, "장바구니 = 주문: 매장주문(기본 · 받을 시간 없음) · 결제 수단은 「카운터에서 결제」가 먼저 · 「카운터에서 낼 돈」 · 취소 규칙은 작은 글로만(확인 칸 없음) · 「주문하기 · 카운터에서 12,600원」");
            Do(() => Press("카드 · 간편결제"));
            Wait(() => TopHas("결제창에서 골라요"), 2f, "카드로 바꿈");
            Check(() => TopHas("결제할 돈") && !TopHas("카운터에서 낼 돈") && TopHas("전액 돌려드려요") && !TopHas("확인했어요"), "「카드 · 간편결제」를 고르면 결제창 · 환불 규칙 문구로 바뀐다 (확인 칸 없음)");
            Do(() => Press("카운터에서 결제"));
            Wait(() => TopHas("카운터에서 낼 돈"), 2f, "카운터로 되돌림");
            Do(() => Press("주문하기 · 카운터에서"));
            Wait(() => Top() is R0926ShopOrderPage && !R0926ShopSheet.Locked && TopHas("카운터에서 12,600원 내 주세요"), 5f, "카운터 주문 들어감");
            Sleep(0.5f);
            Shot("shop_counter_order");
            Check(() =>
            {
                log.Add("  보낸 주문: " + counterBody);
                return Has(counterBody, "\"pay\":\"counter\"") && Has(counterBody, "\"how\":\"bell\"") && Has(counterBody, "\"pickup\":\"now\"") && !Has(counterBody, "use_credit") && R0926ShopCart.Count == 0
                    && Sheet().Find<R0926ShopCartPage>() == null;
            }, "장바구니에서 바로 주문 — 서버에 「매장(bell) · 지금 · pay: counter」를 보낸다 · 크레딧을 끄면 쓰지 않는다 · 장바구니는 비우고 화면도 닫는다 (결제창 없음)");
            Check(() =>
            {
                string t = Texts(Top().Root);
                log.Add("  주문 화면: " + t.Replace("\n", " / "));
                return t.Contains("카운터에서 12,600원 내 주세요") && t.Contains("주문 들어감") && t.Contains("받지 않으면 자동으로 취소돼요") && !t.Contains("돌려드려요") && !t.Contains("카드로 낸 돈") && !t.Contains("결제 완료");
            }, "주문 화면: 노란 띠 「카운터에서 12,600원 내 주세요」 · 단계 「주문 들어감」 · 환불 · 카드 문구 없음 (할인 없는 주문은 금액 칸 없이 띠가 금액)");
            Do(() => Press("주문 취소"));
            Wait(() => Modal() != null && !R0926ShopSheet.Locked, 2f, "취소 확인");
            Check(() => { var m = Modal(); string t = m != null ? Texts(m.Root) : ""; log.Add("  취소 확인: " + t); return t.Contains("카운터에서 낼 돈도 없어요"); }, "취소 확인: 「주문이 취소돼요 — 카운터에서 낼 돈도 없어요」");
            Do(() => { var m = Modal(); var b = m != null ? ButtonWith(m.Root, "주문 취소") : null; if (b != null) b.onClick.Invoke(); else log.Add("  확인 창에 「주문 취소」 없음"); });
            Wait(() => counterStatus == "canceled" && Top() is R0926ShopOrderPage && !TopHas("내 주세요"), 5f, "카운터 주문 취소");
            Check(() => R0926ShopApi.EditorCalls.Contains("POST /api/shop/orders/O-T1206C/cancel") && !TopHas("카운터에서 12,600원 내 주세요") && TopHas("주문을 취소했어요"), "취소하면 노란 띠는 사라지고 「주문을 취소했어요」");
            Do(() => Sheet().PopTo(p => p is R0926ShopMenuPage));
            Wait(() => Top() is R0926ShopMenuPage && !R0926ShopSheet.Locked, 3f, "메뉴판으로 돌아옴");
            Sleep(1.5f);   // 「취소했어요」 알림 한 줄이 지나가게
            Do(() => { var b = Top().Frame.Find("Header/Back")?.GetComponent<Button>(); if (b != null) b.onClick.Invoke(); else log.Add("  닫기 버튼 없음"); });
            Wait(() => !R0926ShopSheet.Showing, 3f, "메뉴판 내려감");
            Sleep(0.3f);
            Check(() => WinOpen() && PillsShown() && host.InfoPageHidden, "메뉴판을 닫으면 사진이 먼저인 가게 창 그대로");

            // ⋯ 시트 「가게등록」 칸 (11-30 — 「정보수정」 왼쪽 · 같은 모양)
            Do(() => { if (Active(MoreBtn)) Click(MoreBtn); else log.Add("  ⋯ 버튼 없음"); });
            Wait(() => win.ownerTile != null && win.ownerTile.gameObject.activeInHierarchy, 3f, "⋯ 시트 「가게등록」 칸");
            Sleep(0.6f);
            Shot("shop_more_owner");
            Check(() =>
            {
                log.Add($"  ⋯ 시트 「{(win.ownerText != null ? win.ownerText.text : "-")}」");
                return win.ownerTile != null && win.ownerTile.gameObject.activeInHierarchy && win.ownerText != null && win.ownerText.text == "가게등록" && MoreTilesOk(win, true, true);
            }, "⋯ 시트 — 「가게등록」 · 「단골등록」 칸이 「정보수정」 왼쪽 (같은 모양 여섯 칸 · 한 줄 같은 폭 · 시트 낮게)");
            Do(() => { if (win.moreCancel != null) win.moreCancel.onClick.Invoke(); });
            Sleep(0.6f);

            // ── 3) 단골 되기 → D1 소개 ──
            Do(() => win.prepaidPill.onClick.Invoke());
            Wait(() => Top() is R0926ShopPrepaidPage && TopHas("단골 선결제"), 4f, "D1 소개 받음");
            Sleep(0.8f);
            Shot("shop_d1_intro");
            Check(() =>
            {
                log.Add("  D1: " + Texts(Top().Root).Substring(0, Mathf.Min(220, Texts(Top().Root).Length)));
                return TopHas("10만 원 → 11만 원") && TopHas("+15%") && TopHas("매달 아메리카노") && TopHas("이자 · 수익은 없어요") && TopHas("100만 원까지") && TopHas("185만 원 / 500만 원") && ButtonWith(Top().Root, "상품 고르기") != null;
            }, "D1: 사장님이 정한 상품 3개(낼 돈 → 크레딧 · % · 혜택) · 모집 185만/500만 · 「이자 · 수익은 없어요 … 100만 원까지」 · 「상품 고르기」");

            // ── D2 고르기 ──
            Do(() => Press("상품 고르기"));
            Wait(() => Top() is R0926ShopPrepaidPickPage, 3f, "D2 고르기");
            Sleep(0.6f);
            Check(() =>
            {
                var cta = ButtonWith(Top().Bottom, "다음");
                var img = cta != null ? cta.GetComponent<Image>() : null;
                log.Add($"  고르기 전 「다음」 색 {(img != null ? ColorUtility.ToHtmlStringRGB(img.color) : "-")} (금색 {ColorUtility.ToHtmlStringRGB(R0926ShopStyle.I.gold)})");
                return cta != null && img != null && img.color != R0926ShopStyle.I.gold && TopHas("남은 한도 85만 원");
            }, "D2: 고르기 전 「다음」은 흐림 · 넘는 상품에 「남은 한도 85만 원」");
            Do(() => { var rows = Named(Top().Body, "Product"); if (rows.Count >= 3) rows[2].onClick.Invoke(); else log.Add("  상품 줄 " + rows.Count + "개"); });
            Sleep(0.4f);
            Check(() => !TopHas("을 내면"), "D2: 넘는 상품(100만 원)을 눌러도 골라지지 않는다");
            Do(() => { var rows = Named(Top().Body, "Product"); if (rows.Count >= 2) rows[1].onClick.Invoke(); });
            Sleep(0.6f);
            Shot("shop_d2_pick");
            Check(() =>
            {
                log.Add("  D2 노란 칸: " + (TopHas("30만 원을 내면 34만 5천 원 어치 쓸 수 있어요") ? "맞음" : Texts(Top().Body)));
                var cta = ButtonWith(Top().Bottom, "다음");
                return TopHas("30만 원을 내면 34만 5천 원 어치 쓸 수 있어요 · +15% (4만 5천 원 더)") && TopHas("15만 원 / 100만 원") && cta != null && cta.GetComponent<Image>().color == R0926ShopStyle.I.gold;
            }, "D2: 30만 원을 고르면 「30만 원을 내면 34만 5천 원 어치 … +15% (4만 5천 원 더)」 · 넣은 돈 15만/100만 · 「다음」 금색");

            // ── D3 확인 ──
            Do(() => Press("다음"));
            Wait(() => Top() is R0926ShopPrepaidConfirmPage, 4f, "D3 확인");
            Sleep(0.6f);
            Shot("shop_d3_confirm");
            Check(() =>
            {
                var checks = Named(Top().Body, "Check");
                var cta = ButtonWith(Top().Bottom, "300,000원 결제하기");
                log.Add($"  D3: 확인 줄 {checks.Count}개 · 결제 버튼 {(cta != null ? ColorUtility.ToHtmlStringRGB(cta.GetComponent<Image>().color) : "없음")} · 「시험 결제」 {(TopHas("시험 결제") ? "보임" : "없음")}");
                return checks.Count == 4 && cta != null && cta.GetComponent<Image>().color != R0926ShopStyle.I.pink && TopHas("345,000원 (+15%)") && TopHas("45만 원 / 100만 원") && TopHas("카드 수수료는 사장님이 내요");
            }, "D3: 확인 네 줄 · 다 누르기 전 결제 버튼 흐림 · 크레딧 345,000원(+15%) · 결제하면 넣은 돈 45만/100만 · 카드 수수료는 사장님");
            Do(() => Press("300,000원 결제하기"));
            Sleep(0.3f);
            Check(() => Top() is R0926ShopPrepaidConfirmPage && !R0926ShopApi.EditorCalls.Contains("POST /api/prepaid/" + ShShop), "D3: 다 누르기 전에는 결제를 보내지 않는다");
            for (int i = 0; i < 4; i++)
            {
                int k = i;   // 한 줄 누를 때마다 화면을 다시 그린다 — 다음 프레임의 새 줄을 누른다
                Do(() => { var c = Named(Top().Body, "Check"); if (c.Count == 4) c[k].onClick.Invoke(); else log.Add("  확인 줄 " + c.Count + "개"); });
                Sleep(0.15f);
            }
            Sleep(0.3f);
            Check(() => { var cta = ButtonWith(Top().Bottom, "300,000원 결제하기"); return cta != null && cta.GetComponent<Image>().color == R0926ShopStyle.I.pink; }, "D3: 네 줄을 모두 누르면 결제 버튼이 분홍");
            Shot("shop_d3_checked");
            Do(() => { R0926Web.EditorCount = 0; Press("300,000원 결제하기"); });
            Wait(() => Top() is R0926ShopPayPage, 4f, "결제 화면");
            Sleep(0.6f);
            Shot("shop_pay");
            Check(() =>
            {
                log.Add($"  결제 화면: 앱 안 브라우저 {R0926Web.EditorCount}번 · 주소 {(R0926Web.EditorLast ?? "-").Replace("https://woopang.com", "")}");
                return R0926Web.EditorCount == 1 && R0926Web.EditorLast == "https://woopang.com/shop/pay/test-" + ShPurchase && TopHas("300,000원");
            }, "결제 화면: 서버가 준 결제 주소를 앱 안 브라우저로 한 번 연다 (시험이라 실제로는 안 엶)");

            // 결제창에서 돌아옴 — 앱은 돌아온 주소를 믿지 않고 서버에 다시 묻는다
            Do(() => { purchaseStatus = "paid"; regular = true; R0926ShopLinks.OnLink("woopang://pay?prepaid=" + ShPurchase + "&ok=1"); });
            Wait(() => Top() is R0926ShopPrepaidResult && TopHas("단골이 됐어요"), 5f, "결과 화면");
            Sleep(0.6f);
            Shot("shop_result_paid");
            Check(() =>
            {
                var pages = new List<string>();
                foreach (var p in Sheet().Pages) pages.Add(p.GetType().Name.Replace("R0926Shop", ""));
                log.Add("  쌓인 화면: " + string.Join(" › ", pages));
                return R0926ShopApi.EditorCalls.Contains("GET /api/prepaid/purchase/" + ShPurchase) && TopHas(ShName + "에서 345,000원을 쓸 수 있어요")
                    && Sheet().Find<R0926ShopPayPage>() == null && Sheet().Find<R0926ShopPrepaidConfirmPage>() == null;
            }, "돌아오면 서버에 다시 물어 「단골이 됐어요 · 345,000원」 — 고르기 · 확인 · 결제 화면은 걷힌다");

            // ── D6 내 크레딧 ──
            Do(() => Press("내 크레딧 보기"));
            Wait(() => Top() is R0926ShopRegularPage && TopHas("쓸 수 있는 크레딧"), 4f, "D6 크레딧");
            Sleep(0.6f);
            Shot("shop_d6_credit");
            Check(() =>
            {
                log.Add($"  D6: 쿠폰 쓰기 {(ButtonWith(Top().Body, "가게에서 쓰기") != null ? "있음" : "없음")} · 「주문에 쓰는 중」 {(TopHas("주문에 쓰는 중") ? "보임" : "없음")} · 다음 달 {(TopHas("부터") ? "보임" : "없음")} · 가게 창 열기 {(ButtonWith(Top().Bottom, "가게 창 열기") != null ? "있음" : "없음")}");
                return TopHas("462,000원") && TopHas("450,000 / 1,000,000") && TopHas("주문에 쓰는 중") && TopHas("부터") && ButtonWith(Top().Body, "가게에서 쓰기") != null
                    && TopHas("162,000") && ButtonWith(Top().Bottom, "가게 창 열기") != null && ButtonWith(Top().Bottom, "돌려받기") != null;
            }, "D6: 크레딧 462,000원 · 낸 돈 450,000/1,000,000 · 쿠폰(쓰기 · 주문에 쓰는 중 · 다음 달부터) · 돌려받을 돈 162,000 · 「가게 창 열기」 · 「돌려받기」");

            // 계산대 쿠폰 쓰기
            Do(() => { var b = ButtonWith(Top().Body, "가게에서 쓰기"); if (b != null) b.onClick.Invoke(); });
            Wait(() => Top() is R0926ShopCouponPage, 3f, "쿠폰 화면");
            Sleep(0.6f);
            Shot("shop_coupon");
            Check(() => TopHas("직원에게 보여 주세요") && TopHas("아메리카노 1잔") && Top().Root.GetComponentInChildren<R0926ShopHold>() != null, "쿠폰: 화면 가득 쿠폰 · 「직원에게 보여 주세요」 · 길게 눌러 쓰기");
            Do(() => Top().Root.GetComponentInChildren<R0926ShopHold>().done());
            Wait(() => TopHas("사용했어요"), 3f, "쿠폰 사용");
            Sleep(0.5f);
            Shot("shop_coupon_used");
            Check(() => TopHas("사용했어요 · " + System.DateTime.Now.ToString("HH:")) && ButtonWith(Top().Root, "닫기") != null, "쿠폰을 쓰면 「사용했어요 · 시각」 · 「닫기」");
            Do(() => Press("닫기"));
            Wait(() => Top() is R0926ShopRegularPage && TopHas("쓸 수 있는 크레딧"), 3f, "크레딧으로 돌아옴");

            // 돌려받기 — 화면이 미끄러지는 동안(시트 잠금)은 앱이 누름을 일부러 버린다 · 돌아오며 다시 불러오는 것도 기다린다
            Wait(() => !R0926ShopSheet.Locked, 2f, "화면 멈춤");
            Sleep(0.4f);
            Do(() => Press("돌려받기"));
            Wait(() => Modal() != null, 2f, "돌려받기 확인");
            Sleep(0.5f);
            Shot("shop_refund_ask");
            Check(() =>
            {
                var m = Modal();
                string t = m != null ? Texts(m.Root) : "";
                log.Add("  확인: " + t);
                return t.Contains("162,000원을 돌려받을까요?") && t.Contains("크레딧 · 쿠폰은 모두 없어져요") && ButtonWith(m.Root, "그대로 두기") != null;
            }, "돌려받기: 「162,000원을 돌려받을까요?」 · 크레딧 · 쿠폰이 없어진다는 안내 · 「그대로 두기」");
            Wait(() => !R0926ShopSheet.Locked, 2f, "확인 창 멈춤");
            Do(() => { var m = Modal(); var b = m != null ? ButtonWith(m.Root, "돌려받기") : null; if (b != null) b.onClick.Invoke(); });
            Wait(() => refunded && Top() is R0926ShopRegularPage && TopHas("돌려받을 돈이 없어요"), 5f, "돌려받음");
            Sleep(0.6f);
            Shot("shop_refunded");
            Check(() => TopHas("0원") && TopHas("돌려줌") && !TopHas("주문에 쓰는 중"), "돌려받은 뒤: 크레딧 0원 · 내역에 「돌려줌」 · 쿠폰 없음");

            // 가게 창 다시 열기 → 분홍 알약 → 잔액 시트(D4)
            Do(() => Press("가게 창 열기"));
            Wait(() => !R0926ShopSheet.Showing && WinOpen(), 4f, "가게 창 다시 열림");
            Wait(() => PillsShown() && PillText(win.prepaidPill).StartsWith("단골"), 4f, "분홍 알약");
            Sleep(0.6f);
            Shot("shop_window_regular");
            Check(() =>
            {
                var img = win.prepaidPill.GetComponent<Image>();
                log.Add($"  다시 연 창: 「{PillText(win.prepaidPill)}」 · 색 {ColorUtility.ToHtmlStringRGB(img.color)}");
                return PillText(win.prepaidPill) == "단골 · 잔액 0원" && img.color == R0926ShopStyle.I.pink;
            }, "「가게 창 열기」 — 가게 창이 다시 열리고 단골 알약은 분홍 「단골 · 잔액 …」");
            Do(() => win.prepaidPill.onClick.Invoke());
            Wait(() => Modal() != null, 2f, "잔액 시트");
            Sleep(0.6f);
            Shot("shop_d4_mini");
            Check(() => { var t = Texts(Modal().Root); log.Add("  D4: " + t); return t.Contains("단골") && t.Contains("크레딧") && t.Contains("자세히 · 쓴 내역 · 돌려받기") && t.Contains("더 넣기"); },
                "D4: 분홍 알약 → 크레딧 · 쿠폰 · 「자세히 · 쓴 내역 · 돌려받기 ›」 · 「더 넣기」");
            Do(() => { var m = Modal(); if (m != null) m.Dismiss(); });
            Sleep(0.5f);
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "창 닫힘");

            // ── 4) 주문 알약 → 진동벨 ──
            Do(() => { order = Order("accepted"); R0926ShopOrders.EditorTrack(order); });
            Wait(OrderPillShown, 8f, "주문 알약");   // 앞의 알림 한 줄(돌려드렸어요)이 떠 있는 동안은 숨는다
            Sleep(0.5f);
            Shot("shop_order_pill");
            Check(() =>
            {
                string t = orders.pillText != null ? orders.pillText.text : "";
                log.Add($"  주문 알약 「{t}」 · 색 {ColorUtility.ToHtmlStringRGB(orders.pillBg.color)}");
                return t.StartsWith("A-12 만드는 중 · ") && t.EndsWith("쯤 ›") && orders.pillBg.color == R0926ShopStyle.I.violet;
            }, "주문 알약: 「A-12 만드는 중 · HH:mm쯤 ›」 보라");
            Do(() => { order = Order("ready"); R0926ShopOrders.EditorTrack(order); });
            Wait(() => R0926ShopBell.Showing, 3f, "진동벨");
            Sleep(0.6f);
            Shot("shop_bell");
            Check(() => Top() is R0926ShopBell && TopHas("준비됐어요!") && TopHas("A-12") && TopHas("아메리카노 외 2개") && ButtonWith(Top().Root, "받았어요") != null && ButtonWith(Top().Root, "잠깐 멈추기") != null,
                "진동벨: 「준비됐어요!」 · 큰 번호 A-12 · 「아메리카노 외 2개」 · 받았어요 · 잠깐 멈추기");
            Do(() => Press("받았어요"));
            Wait(() => !R0926ShopBell.Showing, 3f, "진동벨 닫힘");
            Sleep(0.6f);
            Check(() => !OrderPillShown() && R0926ShopApi.EditorCalls.Contains("POST /api/shop/orders/O-T1129/received"), "「받았어요」 — 서버에 알리고 진동벨 · 주문 알약이 사라진다");

            // ── 5) 내 프로필 「단골」 줄 → 목록 → 가게 크레딧 ──
            Do(() =>
            {
                refunded = false;
                var pm = ProfileManager.Instance;
                typeof(ProfileManager).GetMethod("ShowProfilePanel", F).Invoke(pm, new object[] { new ProfileData { id = LoginManager.Instance.CurrentUser.id, username = "hunt_test_sfme", bio = "", followers_count = 3, following_count = 5 } });
            });
            Wait(() => Active("FullProfilePanel"), 3f, "내 프로필");
            Wait(() => { var r = Object.FindAnyObjectByType<R0926ShopProfile>(FindObjectsInactive.Include); var row = Find("FullProfilePanel/Content/BottomPanel/ShopRow0926"); return r != null && row != null && row.gameObject.activeInHierarchy; }, 4f, "단골 줄");
            Sleep(0.8f);
            Shot("shop_profile_row");
            Check(() =>
            {
                var row = Find("FullProfilePanel/Content/BottomPanel/ShopRow0926");
                string t = row != null ? Texts(row) : "";
                var rt = row as RectTransform;
                var c = new Vector3[4];
                if (rt != null) rt.GetWorldCorners(c);
                log.Add($"  프로필 줄 「{t}」 · {(rt != null ? $"{rt.rect.width:0}x{rt.rect.height:0}" : "-")} · 화면 안 {(InCanvas(rt) ? "예" : "아니오")}");
                return t.Contains("단골 가게 2곳") && t.Contains("크레딧 50만 원 ›") && InCanvas(rt);
            }, "내 프로필: 「단골 가게 2곳 · 크레딧 50만 원 ›」 줄 (화면 안)");
            Do(() => { var b = Find("FullProfilePanel/Content/BottomPanel/ShopRow0926")?.GetComponent<Button>(); if (b != null) b.onClick.Invoke(); else log.Add("  단골 줄 버튼 없음"); });
            Wait(() => Top() is R0926ShopRegularListPage && TopHas("단골 크레딧 합계"), 3f, "단골 가게 목록");
            Sleep(0.6f);
            Shot("shop_profile_list");
            Check(() => TopHas("500,000원") && TopHas(ShName) && TopHas("462,000원 ›") && TopHas("쿠폰 1장 · 아메리카노 1잔 · 다음 달부터 5장 더") && TopHas("시험 동네 빵집") && TopHas("쿠폰 없음"),
                "단골 가게 목록: 합계 500,000원 · 가게마다 잔액 › · 「쿠폰 1장 · 아메리카노 1잔 · 다음 달부터 5장 더」");
            Do(() => { var rows = Named(Top().Body, "Shop"); if (rows.Count >= 2) rows[1].onClick.Invoke(); else log.Add("  가게 줄 " + rows.Count + "개"); });
            Wait(() => Top() is R0926ShopRegularPage && TopHas("38,000원"), 3f, "빵집 크레딧");
            Sleep(0.5f);
            Check(() =>
            {
                var cta = ButtonWith(Top().Bottom, "돌려받기");
                log.Add($"  빵집: 가게 창 열기 {(ButtonWith(Top().Bottom, "가게 창 열기") != null ? "있음" : "없음")} · 돌려받기 색 {(cta != null ? ColorUtility.ToHtmlStringRGB(cta.GetComponent<Image>().color) : "-")}");
                return ButtonWith(Top().Bottom, "가게 창 열기") == null && cta != null && cta.GetComponent<Image>().color != R0926ShopStyle.I.pink && TopHas("지금 34%");
            }, "창으로 연 적 없는 가게는 「가게 창 열기」 없음 · 돌려받을 돈이 없으면 「돌려받기」 흐림 + 이유");
            Do(() => Sheet().CloseAll());
            Sleep(0.5f);
            Do(() => Click("FullProfilePanel/DockMirror0926/ProfileToggle0926"));
            Wait(() => !Active("FullProfilePanel"), 2f, "프로필 닫힘");

            // ── 6) 사람이 올린 장소 — 내가 올린 곳만 ⋯ 시트 맨 위 「가게등록」 · 남이 올린 곳은 없음 (11-30 대표님 「내가 올린 오브젝트임에도 … 없던데?」) ──
            var placeMine = new PlaceData { id = 990001, name = "시험 내가 올린 장소", username = SfMe, latitude = 37.5761, longitude = 126.9770, category = "cafe", sub_photos = new List<List<string>>() };
            var placeOther = new PlaceData { id = 990002, name = "시험 남이 올린 장소", username = "someone_else_t", latitude = 37.5762, longitude = 126.9771, category = "cafe", sub_photos = new List<List<string>>() };
            foreach (var (pl, mineRow) in new[] { (placeMine, true), (placeOther, false) })
            {
                Do(() => { host = R0926PlaceInfo.Host(); if (host != null && host.IsReady && R0926PlaceInfo.Fill(host, pl)) host.OpenInfo(); });
                Wait(WinOpen, 5f, pl.name + " 창 열림");
                Wait(() => R0926ShopApi.EditorCalls.Contains("GET /api/shop/pl_" + pl.id + "/summary"), 3f, pl.name + " 요약 물음");
                Sleep(0.6f);
                Do(() => { if (Active(MoreBtn)) Click(MoreBtn); else log.Add("  ⋯ 버튼 없음"); });
                Sleep(1.0f);
                if (mineRow) Shot("shop_place_mine_more");
                Check(() =>
                {
                    bool shown = win.ownerTile != null && win.ownerTile.gameObject.activeInHierarchy;
                    log.Add($"  {pl.name}: 알약 {(PillsShown() ? "보임" : "없음")} · ⋯ 시트 {(shown ? "「" + win.ownerText.text + "」 칸" : "「가게등록」 없음")}");
                    return !PillsShown() && (mineRow ? shown && win.ownerText.text == "가게등록" : !shown) && MoreTilesOk(win, mineRow, true, !mineRow);
                }, mineRow ? "내가 올린 장소 — ⋯ 시트 「단골등록」 · 「가게등록」 · 「정보수정」 … 「신고」 없음 (12-05 올린 사람도 단골등록 · 알약은 등록 전이라 없음)" : "남이 올린 장소 — ⋯ 시트에 「가게등록」 없음 · 맨 왼쪽 「단골등록」 (다섯 칸)");
                Do(() => { if (win.moreCancel != null) win.moreCancel.onClick.Invoke(); });
                Sleep(0.5f);
                Do(() => DoubleTap3D.CloseShown());
                Wait(WinClosed, 5f, "창 닫힘");
            }

            Do(() => log.Add("  가게 서버 부름 " + R0926ShopApi.EditorCalls.Count + "번 (모두 시험 대답 · 운영 서버 0번)"));
            Do(ShFinish);
        }

        // ⋯ 시트 칸 — 「단골등록」(regular · 12-03)이 맨 왼쪽 · 「가게등록」(owner)이 그다음으로 앞에 더해진다 (단골등록 → 가게등록 → 정보수정 … · 12-05 하트는 늘 같은 자리) ·
        // 「신고」(report)는 내가 올린 장소 · 내 가게에서 빠진다 (12-05) · 한 줄 같은 폭 · 「정보수정」 · 시트 높이 낮게 (11-30: 칸 250 + 안쪽 여백) ·
        // 글자는 모두 흰색 — 취소만 회색 (12-05 대표님 「빨간색 버튼과 글자로 발생하는 거 없이 그냥 다 흰색으로」)
        private static bool MoreTilesOk(R0926ShopWindow win, bool owner, bool regular = false, bool report = true)
        {
            var tiles = win.moreTiles;
            if (tiles == null || win.moreSheet == null) return false;
            Canvas.ForceUpdateCanvases();
            var on = new List<RectTransform>();
            foreach (Transform c in tiles) if (c.gameObject.activeInHierarchy) on.Add((RectTransform)c);
            var fix = tiles.Find("FixPlaceButton");
            var fixLabel = fix != null ? fix.Find("Label0926") : null;
            string fixText = fixLabel != null ? fixLabel.GetComponent<Text>().text : null;
            log.Add($"  ⋯ 칸 {on.Count}: {string.Join(" ", on.ConvertAll(r => r.name + "(" + r.rect.width.ToString("0") + ")"))} · 칸 높이 {(on.Count > 0 ? on[0].rect.height : 0):0} · 시트 높이 {win.moreSheet.rect.height:0} · 「{fixText}」");
            int lead = (owner ? 1 : 0) + (regular ? 1 : 0);
            if (on.Count != 3 + (report ? 1 : 0) + lead) return false;
            if (regular && on[0] != win.regularTile) return false;
            if (owner && on[regular ? 1 : 0] != win.ownerTile) return false;
            if (on[lead] != fix) return false;
            var rep = tiles.Find("ReportButton0926");
            if ((rep != null && rep.gameObject.activeInHierarchy) != report) return false;
            // 글자 색 — 취소 칸 말고는 흰 글 (빨강 · 금색 · 분홍 없이) · 「등록된 가게」는 흐린 글
            var ink = R0926ShopStyle.I != null ? R0926ShopStyle.I.ink : Color.white;
            foreach (var r in on)
            {
                if (r.name == "MoreCancel0926") continue;
                var lb = r.Find("Label0926")?.GetComponent<Text>();
                if (lb == null || lb.text == "등록된 가게") continue;
                bool white = Mathf.Abs(lb.color.r - ink.r) < 0.02f && Mathf.Abs(lb.color.g - ink.g) < 0.02f && Mathf.Abs(lb.color.b - ink.b) < 0.02f
                    || lb.color.r > 0.9f && lb.color.g > 0.9f && lb.color.b > 0.9f;
                if (!white) { log.Add($"  ⋯ 칸 글자 색이 흰색이 아님 — {r.name} 「{lb.text}」 {ColorUtility.ToHtmlStringRGB(lb.color)}"); return false; }
            }
            float w = on[0].rect.width;
            for (int i = 0; i < on.Count; i++)
            {
                if (Mathf.Abs(on[i].rect.width - w) > 1f) return false;
                if (i > 0 && on[i].position.x <= on[i - 1].position.x) return false;
            }
            return fixText == "정보수정" && Mathf.Abs(on[0].rect.height - 250f) < 1f;
        }
    }
}
