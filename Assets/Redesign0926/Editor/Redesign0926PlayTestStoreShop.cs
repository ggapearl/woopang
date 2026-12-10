using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 스토어 사진 — 가게 쪽 (12-08 대표님 「이래저래 업데이트된 사항이 많은데 마케팅, 홍보요소(앱스토어, 구글스토어 들어갔을 때의 사진) 잘 정리해서 최신 레이아웃으로」) — storeshop
        //  · 시작화면(새 로고) · 우팡이네집 실제 메뉴판(운영 서버에서 읽기만 — 사진 · 값 그대로) · 담은 뒤 메뉴판 · 장바구니 바로 주문(매장 · 포장) · 가게 대화방(사장님 — 가짜 주문, 시험 표시 없음)
        //  주문은 넣지 않는다 (장바구니에서 「주문하기」를 누르지 않는다). 가게 대화방 주문은 R0926ShopApi.EditorFake 가 그 길만 대답한다(메뉴는 운영 서버 그대로)
        private const string SsShop = "pl_1", SsShopName = "우팡이네집";

        private static void PlanStoreShop()
        {
            string Iso(double minAgo) => System.DateTimeOffset.Now.AddMinutes(-minAgo).ToString("yyyy-MM-ddTHH:mm:sszzz");
            string H(string kind, double ago, string text) => "{\"kind\":\"" + kind + "\",\"at\":\"" + Iso(ago) + "\",\"text\":\"" + text + "\"}";
            string O(string no, string call, string st, double ago, string items, long sum, string note, string hist, bool counterPaid, int left = 0, double etaMin = 0)
                => "{\"no\":\"" + no + "\",\"call_no\":\"" + call + "\",\"status\":\"" + st + "\",\"how\":\"bell\",\"how_text\":\"매장 · 지금\",\"table\":\"\",\"note\":\"" + note + "\","
                 + "\"items\":[" + items + "],\"subtotal\":" + sum + ",\"coupon_off\":0,\"credit_used\":0,\"pay_amount\":" + sum + ",\"test\":false,\"prep_min\":15,"
                 + "\"ready_eta\":\"" + (st == "accepted" ? System.DateTimeOffset.Now.AddMinutes(etaMin).ToString("yyyy-MM-ddTHH:mm:sszzz") : "") + "\","
                 + "\"created_at\":\"" + Iso(ago) + "\",\"paid_at\":\"" + Iso(ago) + "\",\"pay_at\":\"counter\",\"pay_first\":false,\"counter_paid\":" + (counterPaid ? "true" : "false") + ","
                 + "\"accept_left\":" + left + ",\"reject_reason\":\"\",\"can_refund\":" + (st == "accepted" ? "true" : "false") + ",\"can_counter_paid\":" + (st == "accepted" ? "true" : "false") + ","
                 + "\"can_noshow\":" + (st == "accepted" ? "true" : "false") + ",\"history\":[" + hist + "]}";
            string It(string name, int qty, long total) => "{\"name\":\"" + name + "\",\"qty\":" + qty + ",\"options\":[],\"total\":" + total + "}";
            string Orders() => "{\"ok\":true,\"shop\":{\"id\":\"" + SsShop + "\",\"name\":\"" + SsShopName + "\",\"accept_order\":true,\"open_state\":\"open\",\"role\":\"owner\",\"paused_until\":null,\"prep_min\":15},"
                + "\"active\":["
                + O("O-S2", "A-012", "accepted", 9, It("바닐라라테", 1, 5000) + "," + It("크루아상", 2, 7000), 12000, "",
                    H("paid", 9, "주문 들어옴 · 카운터 12,000원") + "," + H("accepted", 8, "이도윤님이 받았어요 · 15분"), false, 0, 6) + ","
                + O("O-S3", "A-013", "paid", 0.6, It("아메리카노", 2, 9000), 9000, "얼음 적게 주세요", H("paid", 0.6, "주문 들어옴 · 카운터 9,000원"), false, 262)
                + "],\"closed\":["
                + O("O-S1", "A-011", "done", 31, It("카페라테", 2, 10000), 10000, "",
                    H("paid", 31, "주문 들어옴 · 카운터 10,000원") + "," + H("accepted", 30, "김민지님이 받았어요 · 10분") + "," + H("ready", 21, "김민지님이 준비 완료") + "," + H("done", 19, "손님이 받았어요"), true)
                + "],\"today\":{\"count\":3,\"sales\":31000,\"fee\":0,\"done\":1},\"reject_reasons\":[\"재료가 떨어졌어요\",\"지금 너무 바빠요\",\"곧 마감해요\"],\"prep_choices\":[10,15,20,30],\"server_time\":\"" + Iso(0) + "\"}";

            R0926ShopMenuPage Menu() => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926ShopMenuPage : null;
            R0926ShopCartPage Cart() => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926ShopCartPage : null;

            // 1) 시작화면 — 새 로고(4C)가 다 떠오른 때
            Sleep(2.4f);
            Shot("ss_splash");
            Sleep(0.8f);
            Shot("ss_splash_b");
            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                R0926ShopCart.Clear();
                shRun = true;   // 끝나면 ShFinish 가 가게 화면 · 가짜 대답을 정리
            });
            Sleep(1.0f);

            // 2) 우팡이네집 메뉴판 (운영 서버 — 읽기만)
            Do(() => R0926ShopSheet.I?.Push(new R0926ShopMenuPage(SsShop, SsShopName)));
            Wait(() => Menu() != null && Menu().Menu != null && !R0926ShopSheet.Locked, 12f, "메뉴판");
            Sleep(3.5f);   // 사진을 받을 틈
            Shot("ss_menu");
            Do(() =>
            {
                var m = Menu()?.Menu;
                int n = 0;
                if (m != null)
                    foreach (var it in m.items)
                    {
                        if (it.groups.Count > 0 || it.Soldout || n >= 2) continue;
                        R0926ShopCart.Add(SsShop, SsShopName, new R0926ShopLine { id = it.id, name = it.name, photo = it.thumb, basePrice = it.price, unit = it.price, qty = n == 0 ? 2 : 1 });
                        n++;
                    }
                log.Add($"  메뉴 {(m != null ? m.items.Count : 0)}개 · 담은 줄 {n} · 장바구니 {R0926ShopCart.Count}개 · {R0926ShopApi.Won(R0926ShopCart.Total)}");
            });
            Sleep(1.2f);
            Shot("ss_menu_cart");

            // 3) 장바구니 = 주문 (매장주문 기본 · 포장주문은 받을 시간)
            Do(() => Menu()?.OpenCart());
            Wait(() => Cart() != null && !R0926ShopSheet.Locked, 5f, "장바구니");
            Sleep(2.0f);
            Shot("ss_cart");
            Do(() =>
            {
                var seg = Cart()?.Body.Find("Segment");
                foreach (var b in seg != null ? seg.GetComponentsInChildren<Button>(false) : new Button[0])
                    if (b.GetComponentInChildren<Text>(false)?.text == "포장주문") { b.onClick.Invoke(); break; }
            });
            Sleep(1.5f);
            Shot("ss_cart_takeout");
            Do(() => { R0926ShopSheet.I?.CloseAll(); R0926ShopCart.Clear(); });
            Sleep(1.0f);

            // 4) 가게 대화방 — 사장님 (가짜 주문 · 시험 표시 없음)
            Do(() =>
            {
                R0926ShopApi.EditorFake = (method, path, body) =>
                {
                    if (method == "GET" && path.StartsWith("/api/shop/me/orders") && path.Contains("shop=" + SsShop)) return new KeyValuePair<long, string>(200, Orders());
                    return null;   // 그 밖은 운영 서버 그대로 (읽기만)
                };
                R0926ShopSheet.I?.ResetTo(new R0926ShopRoomPage(SsShop, SsShopName));
            });
            Wait(() => R0926ShopSheet.I != null && R0926ShopSheet.I.Top is R0926ShopRoomPage r && r.Data != null && !R0926ShopSheet.Locked, 8f, "가게 대화방");
            Sleep(1.6f);
            Shot("ss_room");
            Do(() => { R0926ShopSheet.I?.CloseAll(); R0926ShopApi.EditorFake = null; });
            Sleep(0.6f);
        }
    }
}
