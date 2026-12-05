using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-05 대표님 「가게등록한 사람이 '사용자 보는 시점' 에 있어서도 꾸욱 눌러서 버튼발생하면 삭제하거나 편집할 수 있도록 …
        // '메뉴카테고리' 에 있어서는 꾸욱 누른 채로 스와이프하면 위아래 보이는 바의 목록을 메뉴랑 같이 다 바꿀 수 있도록」
        //  · 사장님(mine)이 손님 메뉴판을 보면 안내 한 줄 · 메뉴 꾸욱 → 「편집 · 삭제 · 취소」 시트 (짧게 누르면 메뉴 상세 그대로 · 누른 채 움직이면 굴리기 그대로)
        //  · 편집 → 사장님 웹 /shop/menu/<번호>?shop= · 삭제 → 확인 → DELETE · 주문된 적 있는 메뉴(409) → 숨기기
        //  · 분류 이름 꾸욱 + 위로 끌기 → 메뉴 칸이 접히고 이름만 · 놓으면 그 순서로 펼쳐짐 · POST order {cats} (메뉴 없는 분류는 제자리)
        //  · 사장님이 아니면 아무것도 없다. 서버 대신 R0926ShopApi.EditorFake (운영 서버 0번)
        private const string OwShop = "st_t_own";

        private static void PlanShopOwner()
        {
            bool mine = true;
            var cats = new List<int> { 1, 2, 3, 4 };
            var names = new Dictionary<int, string> { { 1, "커피" }, { 2, "빵" }, { 3, "디저트" }, { 4, "계절 메뉴" } };
            var items = new List<int> { 101, 102, 103, 104, 201, 202, 203, 204, 301, 302, 303 };
            string orderBody = null, deleteCall = null, stateBody = null, linkTo = null;
            int menuGets = 0;

            KeyValuePair<long, string>? R(long code, string s) => new KeyValuePair<long, string>(code, s);
            string ItemName(int id) => id switch
            {
                101 => "아메리카노", 102 => "카페라테", 103 => "바닐라라테", 104 => "콜드브루",
                201 => "크루아상", 202 => "소금빵", 203 => "바게트", 204 => "식빵",
                301 => "치즈케이크", 302 => "마카롱", _ => "티라미수",
            };
            string Menu()
            {
                var cs = new List<string>();
                foreach (var c in cats) cs.Add("{\"id\":" + c + ",\"name\":\"" + names[c] + "\"}");
                var its = new List<string>();
                foreach (var id in items)
                    its.Add("{\"id\":" + id + ",\"cat\":" + (id / 100) + ",\"name\":\"" + ItemName(id) + "\",\"desc\":\"\",\"state\":\"on\",\"price\":" + (3000 + id * 10)
                        + ",\"thumb\":\"\",\"photos\":[],\"takeout\":true,\"dinein\":true,\"groups\":[]}");
                return "{\"ok\":true,\"ver\":" + (10 + menuGets) + ",\"same\":false,\"mine\":" + (mine ? "true" : "false") + ",\"state\":\"open\",\"byline\":\"영업 중\",\"hours\":\"매일 08:00 – 21:00\","
                    + "\"prep_min\":15,\"order_open\":true,\"table_open\":false,\"how\":{\"takeout\":true,\"bell\":true,\"table\":false},"
                    + "\"gates\":{\"menu\":true,\"order\":true,\"table_qr\":true,\"prepaid\":true},\"shop\":{\"id\":\"" + OwShop + "\",\"name\":\"시험 사장님 카페\"},"
                    + "\"cats\":[" + string.Join(",", cs) + "],\"items\":[" + string.Join(",", its) + "]}";
            }
            KeyValuePair<long, string>? Fake(string method, string path, string body)
            {
                string p = path;
                int q = p.IndexOf('?');
                if (q >= 0) p = p.Substring(0, q);
                if (method == "GET" && p == "/api/shop/" + OwShop + "/menu") { menuGets++; return R(200, Menu()); }
                if (method == "POST" && p == "/api/shop/me/menu/order")
                {
                    orderBody = (body ?? "").Replace(" ", "");
                    var m = System.Text.RegularExpressions.Regex.Match(orderBody, "\"cats\":\\[([0-9,]*)\\]");
                    if (m.Success) { cats.Clear(); foreach (var x in m.Groups[1].Value.Split(',')) if (int.TryParse(x, out var n)) cats.Add(n); }
                    return R(200, "{\"ok\":true,\"menu_ver\":30,\"message\":\"순서를 바꿨어요\"}");
                }
                if (method == "DELETE" && p.StartsWith("/api/shop/me/menu/"))
                {
                    deleteCall = path;
                    int id = int.Parse(p.Substring("/api/shop/me/menu/".Length));
                    if (id == 101) return R(409, "{\"ok\":false,\"error\":\"ordered\",\"message\":\"주문된 적이 있는 메뉴는 지울 수 없어요 — 「숨김」으로 바꿔 주세요\"}");
                    items.Remove(id);
                    return R(200, "{\"ok\":true,\"menu_ver\":31,\"message\":\"지웠어요\"}");
                }
                if (method == "POST" && p == "/api/shop/me/menu/101/state")
                {
                    stateBody = (body ?? "").Replace(" ", "");
                    items.Remove(101);
                    return R(200, "{\"ok\":true,\"menu_ver\":32,\"message\":\"숨겼어요 — 손님에게 안 보여요\"}");
                }
                if (method == "POST" && p == "/api/shop/web-link")
                {
                    var m = System.Text.RegularExpressions.Regex.Match(body ?? "", "\"to\"\\s*:\\s*\"([^\"]*)\"");
                    linkTo = m.Success ? m.Groups[1].Value : "";
                    return R(200, "{\"ok\":true,\"url\":\"https://woopang.com/shop/enter?c=test&to=" + UnityEngine.Networking.UnityWebRequest.EscapeURL(linkTo) + "\"}");
                }
                return R(404, "{\"ok\":false,\"error\":\"not_found\"}");
            }

            R0926ShopSheet Sheet() => R0926ShopSheet.I;
            R0926ShopPage Top() => Sheet() != null ? Sheet().Top : null;
            R0926ShopMenuPage Page() => Top() as R0926ShopMenuPage;
            bool Ready() => Page() != null && Page().Menu != null && !R0926ShopSheet.Locked;
            List<Text> Heads()
            {
                var l = new List<Text>();
                var b = Page() != null ? Page().Body : null;
                if (b == null) return l;
                foreach (Transform c in b) if (c.name == "Head" && c.gameObject.activeSelf) l.Add(c.GetComponent<Text>());
                return l;
            }
            string HeadOrder()
            {
                var l = new List<string>();
                foreach (var h in Heads()) l.Add(h.text);
                return string.Join(" · ", l);
            }
            Text HeadOf(string name) { foreach (var h in Heads()) if (h.text == name) return h; return null; }
            RectTransform RowOf(string name)
            {
                var b = Page() != null ? Page().Body : null;
                if (b == null) return null;
                foreach (var t in b.GetComponentsInChildren<Text>(false))
                    if (t.text == name) { var row = t.transform.parent != null ? t.transform.parent.parent as RectTransform : null; if (row != null && row.name == "Item") return row; }
                return null;
            }
            bool ModalHas(string word)
            {
                var s = Sheet();
                if (s == null || !s.ModalShowing) return false;
                foreach (var t in s.stack.GetComponentsInChildren<Text>(false))
                {
                    if (!t.text.Contains(word)) continue;
                    var m = t.transform;
                    while (m != null && m.name != "Modal") m = m.parent;
                    if (m != null) return true;
                }
                return false;
            }
            Button ModalButton(string word)
            {
                var s = Sheet();
                if (s == null) return null;
                foreach (var b in s.stack.GetComponentsInChildren<Button>(false))
                {
                    var m = b.transform;
                    while (m != null && m.name != "Modal") m = m.parent;
                    if (m == null) continue;
                    var t = b.GetComponentInChildren<Text>(false);
                    if (t != null && t.text == word) return b;
                }
                return null;
            }
            int Presses() => Page() != null && Page().Root != null ? Page().Root.GetComponentsInChildren<R0926ShopPress>(true).Length : 0;
            string Cache() => System.IO.Path.Combine(Application.persistentDataPath, "shop_menu", OwShop + ".json");
            Vector2? At(Component c) => Center(c);

            // 손가락: 누르고 s 초 가만히 → legs 대로 움직임(한 프레임 한 걸음) → 뗌. 움직이는 동안 watch
            void HoldMove(System.Func<Vector2?> at, float s, Vector2[] legs, int perLeg, System.Action watch, string shot)
            {
                Vector2 p = default;
                bool skip = false;
                double until = -1;
                int leg = 0, k = 0, frame = -1;
                steps.Enqueue(() =>
                {
                    var a = at();
                    skip = a == null || ptTouch == null;
                    if (skip) { log.Add("  누를 곳 없음"); return true; }
                    p = a.Value;
                    leg = 0; k = 0;
                    InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Began, position = p });
                    until = EditorApplication.timeSinceStartup + s;
                    frame = Time.frameCount;
                    return true;
                });
                steps.Enqueue(() => skip || (EditorApplication.timeSinceStartup >= until && Time.frameCount > frame + 3));
                steps.Enqueue(() =>
                {
                    if (skip) return true;
                    if (Time.frameCount == frame) return false;
                    frame = Time.frameCount;
                    watch?.Invoke();
                    if (leg >= legs.Length) return true;
                    p += legs[leg] / perLeg;
                    InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = p });
                    if (++k < perLeg) return false;
                    k = 0;
                    leg++;
                    if (leg == legs.Length && shot != null) ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "test_" + shot + ".png"));
                    return false;
                });
                steps.Enqueue(() => { if (skip || Time.frameCount > frame + 2) return true; watch?.Invoke(); return false; });
                Do(() => { if (!skip) InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = p }); });
                Sleep(0.3f);
            }

            // ── 준비 ──
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                try { System.IO.File.Delete(Cache()); } catch (System.Exception) { }
                shRun = true;
                R0926ShopApi.EditorFake = Fake;
                R0926ShopApi.EditorCalls.Clear();
                R0926Web.EditorQuiet = true;
                R0926Web.EditorLast = null;
                SfLogin(true);
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
            });
            Sleep(0.5f);
            Do(() => Sheet()?.Push(new R0926ShopMenuPage(OwShop, "시험 사장님 카페")));
            Wait(Ready, 6f, "메뉴판 올라옴 (사장님)");
            Sleep(0.6f);
            Shot("shopowner_menu");
            Check(() =>
            {
                if (Page() == null) return false;
                var b = Page().Body;
                bool hint = false;
                foreach (var t in b.GetComponentsInChildren<Text>(false)) if (t.text.StartsWith("사장님만 보여요")) hint = true;
                log.Add($"  사장님 {(Page().Menu.mine ? "예" : "아니오")} · 안내 줄 {(hint ? "있음" : "없음")} · 분류 「{HeadOrder()}」 · 꾸욱 부품 {Presses()}개 (메뉴 11 + 분류 3)");
                return Page().Menu.mine && hint && HeadOrder() == "커피 · 빵 · 디저트" && Presses() == 14;
            }, "사장님이 손님 메뉴판을 보면 — 안내 한 줄 · 메뉴 11줄 · 분류 이름 3개에 꾸욱 누르기 (메뉴 없는 「계절 메뉴」는 안 보임)");

            // 1) 짧게 누르면 그대로 메뉴 상세
            HoldMove(() => At(RowOf("카페라테")), 0.05f, new Vector2[0], 1, null, null);
            Wait(() => Top() is R0926ShopItemPage && !R0926ShopSheet.Locked, 3f, "메뉴 상세 열림");
            Check(() => Top() is R0926ShopItemPage && (Sheet() == null || !Sheet().ModalShowing), "짧게 누르면 예전처럼 메뉴 상세 (시트 없음)");
            Do(() => Sheet()?.Pop());
            Wait(Ready, 3f, "메뉴판으로 돌아옴");
            Sleep(0.4f);

            // 2) 누른 채 바로 움직이면 몸통이 굴러간다 (꾸욱 아님)
            float y0 = 0f;
            Do(() => { y0 = Page() != null ? Page().Body.anchoredPosition.y : -1f; log.Add($"  밀기 전 맨 위 {Top()?.GetType().Name} · 콜드브루 줄 {(RowOf("콜드브루") != null ? "있음" : "없음")}"); });
            HoldMove(() => At(RowOf("콜드브루")), 0.02f, new[] { new Vector2(0f, 360f) }, 8, null, null);
            Sleep(0.4f);
            Check(() =>
            {
                if (Page() == null) { log.Add($"  맨 위 {Top()?.GetType().Name}"); return false; }
                float y1 = Page().Body.anchoredPosition.y;
                bool modal = Sheet() != null && Sheet().ModalShowing;
                log.Add($"  굴림 {y0:0} → {y1:0} · 시트 {(modal ? "열림" : "없음")} · 맨 위 {Top()?.GetType().Name}");
                return y1 > y0 + 100f && !modal && Top() is R0926ShopMenuPage;
            }, "메뉴 줄을 누른 채 바로 밀면 메뉴판이 굴러간다 — 꾸욱 시트 · 상세 안 열림");
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 0f); } });
            Sleep(0.3f);

            // 3) 꾸욱 → 「편집 · 삭제 · 취소」 · 손을 떼도 상세는 안 열림
            HoldMove(() => At(RowOf("카페라테")), 0.8f, new Vector2[0], 1, null, null);
            Wait(() => ModalButton("편집") != null && !R0926ShopSheet.Locked, 3f, "꾸욱 시트 열림");
            Shot("shopowner_item_sheet");
            Check(() =>
            {
                bool e = ModalButton("편집") != null, d = ModalButton("삭제") != null, c = ModalButton("취소") != null;
                log.Add($"  시트: 편집 {e} · 삭제 {d} · 취소 {c} · 이름 줄 {ModalHas("카페라테")} · 맨 위 {Top()?.GetType().Name}");
                return e && d && c && ModalHas("카페라테") && Top() is R0926ShopMenuPage;
            }, "메뉴 꾸욱 → 메뉴 이름 + 「편집 · 삭제 · 취소」 시트 · 손을 뗄 때 메뉴 상세가 같이 열리지 않음");
            Do(() => ModalButton("편집")?.onClick.Invoke());
            Wait(() => R0926Web.EditorLast != null, 3f, "사장님 웹 열림");
            Check(() =>
            {
                log.Add($"  보낸 to 「{linkTo}」 · 연 주소 {R0926Web.EditorLast} · 도구줄 없는 화면(OpenPage) {R0926Web.EditorLastPage}");
                return linkTo == "/shop/menu/102?shop=" + OwShop && R0926Web.EditorLast != null && R0926Web.EditorLast.Contains("/shop/enter?c=") && R0926Web.EditorLastPage;
            }, "「편집」 → 사장님 웹의 그 메뉴 칸 (/shop/menu/102?shop=가게) — 앱 로그인을 이어 가는 일회용 주소 · 아이폰은 아래 도구줄 없는 화면");
            Sleep(0.5f);

            // 4) 삭제 → 확인 → 지움
            HoldMove(() => At(RowOf("카페라테")), 0.8f, new Vector2[0], 1, null, null);
            Wait(() => ModalButton("삭제") != null && !R0926ShopSheet.Locked, 3f, "꾸욱 시트 열림");
            Do(() => ModalButton("삭제")?.onClick.Invoke());
            Wait(() => ModalButton("지우기") != null && !R0926ShopSheet.Locked, 3f, "지울까요 확인");
            Shot("shopowner_delete_ask");
            Check(() => ModalHas("「카페라테」 메뉴를 지울까요?"), "「삭제」 → 「「카페라테」 메뉴를 지울까요?」 확인");
            Do(() => ModalButton("지우기")?.onClick.Invoke());
            Wait(() => deleteCall != null && RowOf("카페라테") == null, 4f, "카페라테 빠짐");
            Check(() =>
            {
                log.Add($"  부름 {deleteCall} · 카페라테 줄 {(RowOf("카페라테") != null ? "있음" : "없음")}");
                return deleteCall == "/api/shop/me/menu/102?shop=" + OwShop && RowOf("카페라테") == null && RowOf("아메리카노") != null;
            }, "「지우기」 → DELETE /api/shop/me/menu/102 · 메뉴판에서 바로 빠짐");
            Sleep(0.6f);

            // 5) 주문된 적 있는 메뉴 → 숨기기
            HoldMove(() => At(RowOf("아메리카노")), 0.8f, new Vector2[0], 1, null, null);
            Wait(() => ModalButton("삭제") != null && !R0926ShopSheet.Locked, 3f, "꾸욱 시트 열림");
            Do(() => ModalButton("삭제")?.onClick.Invoke());
            Wait(() => ModalButton("지우기") != null && !R0926ShopSheet.Locked, 3f, "지울까요 확인");
            Do(() => ModalButton("지우기")?.onClick.Invoke());
            Wait(() => ModalButton("숨기기") != null && !R0926ShopSheet.Locked, 4f, "숨길까요");
            Shot("shopowner_hide_ask");
            Check(() => ModalHas("주문된 적이 있는 메뉴라 지울 수 없어요"), "주문된 적 있는 메뉴(409) → 「주문된 적이 있는 메뉴라 지울 수 없어요」 · 「숨기기」");
            Do(() => ModalButton("숨기기")?.onClick.Invoke());
            Wait(() => stateBody != null && RowOf("아메리카노") == null, 4f, "아메리카노 숨김");
            Check(() =>
            {
                log.Add($"  보낸 것 {stateBody}");
                return stateBody != null && stateBody.Contains("\"state\":\"hidden\"") && stateBody.Contains("\"shop\":\"" + OwShop + "\"") && RowOf("아메리카노") == null;
            }, "「숨기기」 → POST state hidden · 메뉴판에서 빠짐");
            Sleep(0.6f);

            // 6) 분류 이름 꾸욱 + 위로 끌기 — 「디저트」를 맨 위로
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 0f); } });
            Sleep(0.3f);
            Do(() => { var h = HeadOf("디저트"); if (h != null) Page().ScrollTo(h.rectTransform, 400f); });
            Sleep(0.6f);
            bool collapsed = false, holder = false;
            float liftGap = 9999f;
            HoldMove(() => At(HeadOf("디저트")), 0.8f, new[] { new Vector2(0f, 900f) }, 24, () =>
            {
                var p = Page();
                if (p == null || p.Body == null) return;
                bool anyCard = false;
                foreach (Transform c in p.Body) if (c.gameObject.activeSelf && c.name == "Card") anyCard = true;
                if (p.Body.Find("SortHolder") != null) { holder = true; if (!anyCard) collapsed = true; }
            }, "shopowner_sort_drag");
            Wait(() => orderBody != null, 4f, "분류 순서 저장");
            Wait(Ready, 4f, "메뉴판 다시 그림");
            Sleep(0.8f);
            Shot("shopowner_sort_done");
            Check(() =>
            {
                log.Add($"  끄는 동안 빈자리 {(holder ? "있음" : "없음")} · 메뉴 칸 접힘 {(collapsed ? "예" : "아니오")} · 보낸 것 {orderBody} · 지금 분류 「{HeadOrder()}」");
                return holder && collapsed && orderBody != null && orderBody.Contains("\"cats\":[3,1,2,4]") && orderBody.Contains("\"shop\":\"" + OwShop + "\"") && HeadOrder() == "디저트 · 커피 · 빵";
            }, "분류 「디저트」를 꾸욱 누른 채 위로 → 메뉴 칸이 접히고 이름만 · 놓으면 「디저트 · 커피 · 빵」 · 저장 cats [3,1,2,4] (메뉴 없는 「계절 메뉴」는 제자리)");
            Check(() =>
            {
                if (Page() == null) return false;
                var b = Page().Body;
                var heads = Heads();
                if (heads.Count < 3) return false;
                int hi = heads[0].transform.GetSiblingIndex();
                var next = b.GetChild(hi + 1);
                bool cakeUnder = false;
                foreach (var t in next.GetComponentsInChildren<Text>(false)) if (t.text == "치즈케이크") cakeUnder = true;
                log.Add($"  맨 위 분류 「{heads[0].text}」 바로 아래 칸에 치즈케이크 {(cakeUnder ? "있음" : "없음")}");
                return cakeUnder;
            }, "메뉴는 분류를 따라간다 — 「디저트」 바로 아래에 디저트 메뉴");

            // 7) 꾸욱만 하고 그대로 놓으면 순서 그대로 · 저장 안 함
            Do(() => orderBody = null);
            HoldMove(() => At(HeadOf("커피")), 0.8f, new Vector2[0], 1, null, null);
            Sleep(0.6f);
            Check(() =>
            {
                if (Page() == null) return false;
                log.Add($"  보낸 것 {(orderBody ?? "없음")} · 분류 「{HeadOrder()}」 · 메뉴 칸 {(Page().Body.Find("Card") != null ? "펼쳐짐" : "접힘")}");
                return orderBody == null && HeadOrder() == "디저트 · 커피 · 빵" && Page().Body.Find("SortHolder") == null && Page().Body.Find("Card") != null;
            }, "분류를 꾸욱 누르고 움직이지 않고 놓으면 — 순서 그대로 · 저장 안 함 · 다시 펼쳐짐");

            // 8) 사장님이 아니면 — 안내 · 꾸욱 없음
            Do(() => { mine = false; Page()?.Reload(); });
            Wait(() => Ready() && !Page().Menu.mine, 4f, "손님으로 다시 받음");
            Sleep(0.4f);
            Check(() =>
            {
                if (Page() == null) return false;
                bool hint = false;
                foreach (var t in Page().Body.GetComponentsInChildren<Text>(false)) if (t.text.StartsWith("사장님만 보여요")) hint = true;
                log.Add($"  손님: 안내 줄 {(hint ? "있음" : "없음")} · 꾸욱 부품 {Presses()}개");
                return !hint && Presses() == 0;
            }, "사장님이 아니면 — 안내 줄 · 꾸욱 누르기 없음 (손님 메뉴판 그대로)");
            Check(() =>
            {
                // 시험 대답(Fake)이 모든 부름을 받는다 — 모르는 주소는 404. 쓰기(POST · DELETE)는 이 시험이 부른 것만
                var writes = new List<string>();
                foreach (var c in R0926ShopApi.EditorCalls) if (!c.StartsWith("GET ")) writes.Add(c);
                log.Add($"  쓰기 부름 {writes.Count}번: {string.Join(" | ", writes)}");
                bool ok = true;
                foreach (var w in writes)
                    if (!(w.StartsWith("POST /api/regulars/counts") || w.StartsWith("POST /api/shop/web-link") || w.StartsWith("DELETE /api/shop/me/menu/") || w.StartsWith("POST /api/shop/me/menu/101/state") || w.StartsWith("POST /api/shop/me/menu/order"))) ok = false;
                return ok && R0926ShopApi.EditorFake != null;
            }, "서버 부름은 모두 시험 대답 — 쓰기는 (단골 수 묻기 ·) 편집 링크 · 지우기 · 숨기기 · 분류 순서뿐 (운영 서버 0번)");

            Do(() =>
            {
                Sheet()?.CloseAll();
                try { System.IO.File.Delete(Cache()); } catch (System.Exception) { }
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            });
        }
    }
}
