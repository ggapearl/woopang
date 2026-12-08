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
        // 12-05 저녁 대표님 — 분류마다 상자(이름 줄 + 메뉴) · 이름 줄 꾸욱 → 그 상자가 통째로 옅어져 손가락을 따라감 · 사진은 왼쪽 큼직하게 · 눌러 크게(실제 비율 · X · 바깥 누르면 닫힘) ·
        //  오른쪽 「담기」 = 그 자리에서 장바구니 · 휴대폰처럼 손가락이 조금 떨려도 꾸욱이 된다 (예전엔 10px 만 움직여도 굴리기로 넘어가 꾸욱이 안 됐다)
        // 12-06 대표님 — 메뉴 줄을 눌러도 화면을 옮기지 않는다(메뉴 상세 화면 없앰) · 옵션이 있으면 「담기」가 아래 창 · 메뉴 줄 꾸욱 + 끌기 = 그 분류 안 순서 ·
        //  받는 방법은 「매장에서」 먼저 · 시간은 시간 단위 바퀴 · 영업 시간이 아닐 때 노란 안내 띠 (글자 크게 · 아래 여백 없이)
        private const string OwShop = "st_t_own";
        private const string OwThumb = "https://test.invalid/owner_cold_t.jpg";   // 콜드브루 줄 사진 (정사각) — 시험이 그 화면 사진 모음에 미리 넣어 둔다 (받지 않는다)
        private const string OwBig = "https://test.invalid/owner_cold.jpg";       // 콜드브루 큰 사진 — 세로 2:3

        private static Texture2D OwTex(int w, int h, Color a, Color b)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) px[y * w + x] = Color.Lerp(a, b, (float)y / h);
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        private static void PlanShopOwner()
        {
            bool mine = true, closed = false;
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
                        + (id == 104 ? ",\"thumb\":\"" + OwThumb + "\",\"photos\":[\"" + OwBig + "\"]" : ",\"thumb\":\"\",\"photos\":[]")
                        + ",\"takeout\":true,\"dinein\":true,\"groups\":"
                        + (id == 303 ? "[{\"id\":1,\"name\":\"크기\",\"min\":1,\"max\":1,\"options\":[{\"id\":11,\"name\":\"작은 조각\",\"price\":0},{\"id\":12,\"name\":\"큰 조각\",\"price\":1000}]}]" : "[]") + "}");
                return "{\"ok\":true,\"ver\":" + (10 + menuGets) + ",\"same\":false,\"mine\":" + (mine ? "true" : "false") + ",\"state\":\"" + (closed ? "closed" : "open") + "\",\"byline\":\"" + (closed ? "영업 전" : "영업 중") + "\",\"hours\":\"매일 08:00 – 21:00\","
                    + "\"prep_min\":15,\"order_open\":true,\"table_open\":false,\"how\":{\"takeout\":true,\"bell\":true,\"table\":false},"
                    + "\"gates\":{\"menu\":true,\"order\":true,\"table_qr\":true,\"prepaid\":true},\"shop\":{\"id\":\"" + OwShop + "\",\"name\":\"시험 사장님 카페\"},"
                    + "\"cats\":[" + string.Join(",", cs) + "],\"items\":[" + string.Join(",", its) + "]}";
            }
            // 받을 시간 10분 칸 — 오늘 15:00~18:50 (16:00 은 다 참) · 내일 09:00~10:50
            string Slots()
            {
                var l = new List<string>();
                void Add(string day, int h, int mi, bool full) => l.Add("{\"at\":\"2026-12-0" + (day == "오늘" ? "6" : "7") + "T" + h.ToString("00") + ":" + mi.ToString("00") + ":00+09:00\",\"label\":\""
                    + h.ToString("00") + ":" + mi.ToString("00") + "\",\"day\":\"" + day + "\",\"full\":" + (full ? "true" : "false") + "}");
                for (int h = 15; h <= 18; h++) for (int mi = 0; mi < 60; mi += 10) Add("오늘", h, mi, h == 16 && mi == 0);
                for (int h = 9; h <= 10; h++) for (int mi = 0; mi < 60; mi += 10) Add("내일", h, mi, false);
                return "{\"ok\":true,\"now_ok\":true,\"prep_min\":15,\"slots\":[" + string.Join(",", l) + "]}";
            }
            KeyValuePair<long, string>? Fake(string method, string path, string body)
            {
                string p = path;
                int q = p.IndexOf('?');
                if (q >= 0) p = p.Substring(0, q);
                if (method == "GET" && p == "/api/shop/" + OwShop + "/menu") { menuGets++; return R(200, Menu()); }
                if (method == "GET" && p == "/api/shop/" + OwShop + "/slots") return R(200, Slots());
                if (method == "POST" && p == "/api/shop/me/menu/order")
                {
                    orderBody = (body ?? "").Replace(" ", "");
                    var m = System.Text.RegularExpressions.Regex.Match(orderBody, "\"cats\":\\[([0-9,]*)\\]");
                    if (m.Success) { cats.Clear(); foreach (var x in m.Groups[1].Value.Split(',')) if (int.TryParse(x, out var n)) cats.Add(n); }
                    var mi = System.Text.RegularExpressions.Regex.Match(orderBody, "\"items\":\\[([0-9,]*)\\]");
                    if (mi.Success) { items.Clear(); foreach (var x in mi.Groups[1].Value.Split(',')) if (int.TryParse(x, out var n)) items.Add(n); }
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
            // 분류 상자(Cat) 맨 위 이름 줄(CatHead/Head) — 몸통 순서대로 (끄는 중이면 빈자리 자리에 잡은 상자)
            List<RectTransform> Boxes()
            {
                var l = new List<RectTransform>();
                var b = Page() != null ? Page().Body : null;
                if (b == null) return l;
                foreach (Transform c in b) if (c.name == "Cat" && c.gameObject.activeSelf) l.Add((RectTransform)c);
                return l;
            }
            Text HeadIn(RectTransform box) { var h = box != null ? box.Find("CatHead/Head") : null; return h != null ? h.GetComponent<Text>() : null; }
            List<Text> Heads()
            {
                var l = new List<Text>();
                foreach (var bx in Boxes()) { var h = HeadIn(bx); if (h != null) l.Add(h); }
                return l;
            }
            RectTransform BoxOf(string name) { foreach (var bx in Boxes()) { var h = HeadIn(bx); if (h != null && h.text == name) return bx; } return null; }
            bool BoxHas(RectTransform box, string word) { if (box == null) return false; foreach (var t in box.GetComponentsInChildren<Text>(false)) if (t.text == word) return true; return false; }
            RectTransform AddOf(string name) { var r = RowOf(name); var a = r != null ? r.Find("Add") : null; return a as RectTransform; }
            RectTransform ThumbOf(string name) { var r = RowOf(name); var a = r != null ? r.Find("Thumb") : null; return a as RectTransform; }
            List<string> RowNames(RectTransform box)
            {
                var l = new List<string>();
                if (box == null) return l;
                foreach (Transform c in box)
                {
                    if (c.name != "Item" || !c.gameObject.activeSelf) continue;
                    var t = c.Find("Text")?.GetComponentInChildren<Text>();
                    if (t != null) l.Add(t.text);
                }
                return l;
            }
            Button ModalNamed(string name)
            {
                var s = Sheet();
                if (s == null) return null;
                foreach (var b in s.stack.GetComponentsInChildren<Button>(false)) if (b.name == name) return b;
                return null;
            }
            Button ModalChip(string start)
            {
                var s = Sheet();
                if (s == null) return null;
                foreach (var b in s.stack.GetComponentsInChildren<Button>(false))
                {
                    if (b.name != "Chip") continue;
                    var t = b.GetComponentInChildren<Text>(false);
                    if (t != null && t.text.StartsWith(start)) return b;
                }
                return null;
            }
            RectTransform PhotoModal() { var st = Sheet() != null ? Sheet().stack : null; var m = st != null ? st.Find("PhotoModal") : null; return m as RectTransform; }
            R0926ShopLine CartLine(int id) { foreach (var ln in R0926ShopCart.Lines) if (ln.id == id) return ln; return null; }

            // 손가락이 조금 떨리는 꾸욱 — 누르고 0.12초 뒤 jitter 만큼(끌기 문턱 10px 보다 크고 떨림 허용보다 작게) 움직인 채 total 초까지 누르고 뗀다
            void Jitter(System.Func<Vector2?> at, float total, Vector2 jitter)
            {
                Vector2 p = default;
                bool skip = false;
                double t0 = 0;
                int frame = -1;
                steps.Enqueue(() =>
                {
                    var a = at();
                    skip = a == null || ptTouch == null;
                    if (skip) { log.Add("  누를 곳 없음"); return true; }
                    p = a.Value;
                    InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Began, position = p });
                    t0 = EditorApplication.timeSinceStartup;
                    frame = Time.frameCount;
                    return true;
                });
                steps.Enqueue(() => skip || (EditorApplication.timeSinceStartup >= t0 + 0.12 && Time.frameCount > frame + 2));
                steps.Enqueue(() => { if (!skip) { InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = p + jitter * 0.5f }); frame = Time.frameCount; } return true; });
                steps.Enqueue(() => skip || Time.frameCount > frame + 1);
                steps.Enqueue(() => { if (!skip) { InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = p + jitter }); frame = Time.frameCount; } return true; });
                steps.Enqueue(() => skip || (EditorApplication.timeSinceStartup >= t0 + total && Time.frameCount > frame + 3));
                Do(() => { if (!skip) InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = p + jitter }); });
                Sleep(0.3f);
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

            // 손가락: 누르고 s 초 가만히 → frames 프레임 동안 화면 y = toY() 까지 곧게 → 거기서 until 이 맞거나 maxHold 초까지 버팀 → 뗌. 매 프레임 watch(손가락 화면 y)
            void DragHold(System.Func<Vector2?> at, float s, System.Func<float?> toY, int frames, System.Func<bool> until, float maxHold, System.Action<float> watch, string shot)
            {
                Vector2 p = default, from = default, to = default;
                bool skip = false, shotTaken = false;
                double t = -1;
                int k = 0, frame = -1;
                steps.Enqueue(() =>
                {
                    var a = at();
                    skip = a == null || ptTouch == null;
                    if (skip) { log.Add("  누를 곳 없음"); return true; }
                    p = from = a.Value;
                    k = 0;
                    shotTaken = false;
                    InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Began, position = p });
                    t = EditorApplication.timeSinceStartup + s;
                    frame = Time.frameCount;
                    return true;
                });
                steps.Enqueue(() => skip || (EditorApplication.timeSinceStartup >= t && Time.frameCount > frame + 3));
                steps.Enqueue(() =>
                {
                    if (skip) return true;
                    var y = toY();
                    to = new Vector2(from.x, y ?? from.y);
                    t = -1;
                    return true;
                });
                steps.Enqueue(() =>
                {
                    if (skip) return true;
                    if (Time.frameCount == frame) return false;
                    frame = Time.frameCount;
                    watch?.Invoke(p.y);
                    if (k < frames)
                    {
                        k++;
                        p = Vector2.Lerp(from, to, (float)k / frames);
                        InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = p });
                        return false;
                    }
                    if (t < 0) t = EditorApplication.timeSinceStartup;
                    if (!shotTaken && shot != null) { shotTaken = true; ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, "test_" + shot + ".png")); }
                    return until() || EditorApplication.timeSinceStartup - t > maxHold;
                });
                steps.Enqueue(() => { if (skip || Time.frameCount > frame + 2) return true; watch?.Invoke(p.y); return false; });
                Do(() => { if (!skip) InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = p }); });
                Sleep(0.3f);
            }

            // 메뉴판을 연다 — 콜드브루 사진은 받지 않고 그 화면 사진 모음에 미리 넣어 둔다
            void OpenMenu() => Do(() =>
            {
                var pg = new R0926ShopMenuPage(OwShop, "시험 사장님 카페");
                pg.Textures[OwThumb] = OwTex(200, 200, new Color(0.55f, 0.35f, 0.2f), new Color(0.95f, 0.85f, 0.7f));
                pg.Textures[OwBig] = OwTex(400, 600, new Color(0.2f, 0.4f, 0.7f), new Color(0.9f, 0.95f, 1f));
                Sheet()?.Push(pg);
            });
            R0926ShopCartPage CartPage() => Top() as R0926ShopCartPage;
            Vector2? ViewAt(R0926ShopPage pg, float fx, float fy)
            {
                var v = pg != null && pg.Scroll != null ? (RectTransform)pg.Scroll.transform : null;
                if (v == null) return null;
                var r = ScreenRect(v);
                return new Vector2(r.xMin + r.width * fx, r.yMin + r.height * fy);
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
                R0926ShopCart.Clear();
            });
            Sleep(0.5f);
            OpenMenu();
            Wait(Ready, 6f, "메뉴판 올라옴 (사장님)");
            Sleep(0.6f);
            Shot("shopowner_menu");
            Check(() =>
            {
                if (Page() == null) return false;
                var b = Page().Body;
                bool hint = false;
                foreach (var t in b.GetComponentsInChildren<Text>(false)) if (t.text.StartsWith("사장님만 보여요")) hint = true;
                int grips = 0;
                float gripW = 0f, barW = 0f;
                foreach (var bx in Boxes())
                {
                    var gp = bx.Find("CatHead/Grip") as RectTransform;
                    if (gp == null) continue;
                    grips++;
                    gripW = Mathf.Max(gripW, gp.rect.width);
                    foreach (RectTransform bar in gp) barW = Mathf.Max(barW, bar.rect.width);
                }
                float hs = R0926ShopStyle.I.headSize;
                log.Add($"  사장님 {(Page().Menu.mine ? "예" : "아니오")} · 안내 줄 {(hint ? "있음" : "없음")} · 분류 상자 「{HeadOrder()}」 · 잡는 자리 {grips} (폭 {gripW:0} · 줄 {barW:0} — 원함 {hs * 0.9f:0} · {hs * 0.7f:0}) · 꾸욱 부품 {Presses()}개 (메뉴 11 + 사진 있는 메뉴 사진 1 + 분류 3)");
                return Page().Menu.mine && hint && HeadOrder() == "커피 · 빵 · 디저트" && grips == 3 && Presses() == 15
                    && gripW <= hs * 0.9f + 1f && Mathf.Abs(barW - hs * 0.7f) < 1f;
            }, "사장님이 손님 메뉴판을 보면 — 안내 한 줄 · 분류 상자 3개(이름 줄 오른쪽 작은 잡는 자리 ≡ — 길게 늘어나지 않음) · 메뉴 11줄 · 꾸욱 누르기 (메뉴 없는 「계절 메뉴」는 안 보임)");
            Check(() =>
            {
                // 분류 상자 — 이름 줄이 상자 맨 위 · 그 분류 메뉴가 모두 그 상자 안
                var cof = BoxOf("커피");
                bool first = cof != null && cof.childCount > 0 && cof.GetChild(0).name == "CatHead";
                bool ok = first && BoxHas(cof, "아메리카노") && BoxHas(cof, "콜드브루") && !BoxHas(cof, "크루아상") && BoxHas(BoxOf("디저트"), "티라미수");
                log.Add($"  커피 상자: 맨 위 {(cof != null && cof.childCount > 0 ? cof.GetChild(0).name : "-")} · 아메리카노 {BoxHas(cof, "아메리카노")} · 콜드브루 {BoxHas(cof, "콜드브루")} · 크루아상(다른 분류) {BoxHas(cof, "크루아상")}");
                return ok;
            }, "분류마다 상자 하나 — 맨 위 분류 이름 줄 · 그 아래 그 분류 메뉴만 (12-05 저녁 「카테고리에 박스처리 … 그 안에 해당 카테고리의 메뉴」)");
            Check(() =>
            {
                var row = RowOf("바닐라라테");
                var th = row != null ? row.Find("Thumb") as RectTransform : null;
                var tx = row != null ? row.Find("Text") as RectTransform : null;
                var ad = row != null ? row.Find("Add") as RectTransform : null;
                if (th == null || tx == null || ad == null) { log.Add($"  줄 부품: 사진 {th != null} · 글 {tx != null} · 담기 {ad != null}"); return false; }
                Rect a = ScreenRect(th), b = ScreenRect(tx), c = ScreenRect(ad);
                float side = th.rect.width, rowH = row.rect.height, want = R0926ShopStyle.I.menuThumb, pad = R0926ShopStyle.I.menuRowPad;
                log.Add($"  바닐라라테 줄: 사진 x {a.xMin:0}~{a.xMax:0} · 글 x {b.xMin:0}~{b.xMax:0} · 담기 x {c.xMin:0}~{c.xMax:0} · 사진 한 변 {side:0} (원함 {want:0}) · 줄 높이 {rowH:0} (사진 + 위아래 {pad:0})");
                return a.xMax <= b.xMin + 1f && b.xMax <= c.xMin + 1f && Mathf.Abs(side - want) < 1f && Mathf.Abs(th.rect.height - want) < 1f && rowH <= want + pad * 2f + 1f;
            }, "메뉴 줄 — 사진은 왼쪽 큼직하게(줄을 거의 채움) · 이름 · 값 · 오른쪽 끝 「담기」");
            Check(() =>
            {
                var th = ThumbOf("콜드브루");
                var raw = th != null ? th.Find("Photo")?.GetComponent<RawImage>() : null;
                bool ok = raw != null && raw.enabled && raw.texture != null;
                log.Add($"  콜드브루 줄 사진: {(ok ? raw.texture.width + "x" + raw.texture.height + " · uv " + raw.uvRect : "없음")}");
                return ok && Mathf.Abs(raw.uvRect.width - 1f) < 0.01f && Mathf.Abs(raw.uvRect.height - 1f) < 0.01f;
            }, "사진이 있는 메뉴 — 줄 사진 칸을 꽉 채운다 (정사각 칸 · 정사각 사진은 자르지 않음)");

            // 0) 메뉴 줄 꾸욱 + 위로 끌기 — 「바닐라라테」를 같은 분류 「아메리카노」 위로 (12-06 대표님 「각 카테고리에 있는 메뉴(ex. 아메리카노) 의 경우 꾸욱 눌러서 스와이프해서 옮길 수 있도록」)
            bool itemHolder = false, linesHidden = true, inBox = true;
            float itemAlpha = 9f;
            DragHold(() => At(RowOf("바닐라라테")), 0.8f, () =>
            {
                var r = RowOf("아메리카노");
                return r != null ? ScreenRect(r).yMax + 30f : (float?)null;
            }, 18, () =>
            {
                var box = BoxOf("커피");
                var h = box != null ? box.Find("SortHolder") : null;
                var a = RowOf("아메리카노");
                return h != null && a != null && h.GetSiblingIndex() < a.GetSiblingIndex();
            }, 4f, fy =>
            {
                var box = BoxOf("커피");
                var h = box != null ? box.Find("SortHolder") : null;
                if (h == null) return;
                itemHolder = true;
                RectTransform dragged = null;
                foreach (Transform c in box) if (c.name == "Item" && c.Find("Text")?.GetComponentInChildren<Text>()?.text == "바닐라라테") dragged = (RectTransform)c;
                if (dragged == null) return;
                var g = dragged.GetComponent<CanvasGroup>();
                itemAlpha = Mathf.Min(itemAlpha, g != null ? g.alpha : 1f);
                foreach (Transform c in box) if (c.name == "Line" && c.gameObject.activeSelf) linesHidden = false;
                Rect b = ScreenRect(box), d = ScreenRect(dragged);
                if (d.center.y > b.yMax || d.center.y < b.yMin) inBox = false;
            }, "shopowner_item_drag");
            Wait(() => orderBody != null, 4f, "메뉴 순서 저장");
            Wait(Ready, 4f, "메뉴판 다시 그림");
            Sleep(0.6f);
            Shot("shopowner_item_sorted");
            Check(() =>
            {
                string names = string.Join(" · ", RowNames(BoxOf("커피")));
                bool modal = Sheet() != null && Sheet().ModalShowing;
                log.Add($"  끄는 동안: 빈자리 {(itemHolder ? "있음" : "없음")} · 진하기 {itemAlpha:0.00} · 줄 사이 선 숨김 {linesHidden} · 상자 안 {inBox} → 보낸 것 {orderBody} · 커피 상자 「{names}」 · 시트 {(modal ? "열림" : "없음")}");
                return itemHolder && Mathf.Abs(itemAlpha - R0926ShopStyle.I.sortAlpha) < 0.02f && linesHidden && inBox && !modal
                    && orderBody != null && orderBody.Contains("\"items\":[103,101,102,104,201,202,203,204,301,302,303]") && names == "바닐라라테 · 아메리카노 · 카페라테 · 콜드브루";
            }, "메뉴 줄 꾸욱 + 위로 끌기 → 그 줄이 옅어져 손가락을 따라가고(그 분류 상자 안) · 놓으면 「바닐라라테 · 아메리카노 · 카페라테 · 콜드브루」 · 저장 items (편집 시트는 안 뜸)");
            Do(() => orderBody = null);
            Sleep(0.3f);

            // 1) 짧게 누르면 아무 화면도 안 열린다 (메뉴 상세 화면 없음 · 12-06)
            HoldMove(() => At(RowOf("카페라테")), 0.05f, new Vector2[0], 1, null, null);
            Sleep(0.6f);
            Check(() =>
            {
                log.Add($"  카페라테 줄 짧게 → 맨 위 {Top()?.GetType().Name} · 시트 {(Sheet() != null && Sheet().ModalShowing ? "열림" : "없음")}");
                return Top() is R0926ShopMenuPage && !Sheet().ModalShowing;
            }, "메뉴 줄을 짧게 누르면 아무 화면도 안 열린다 (예전 메뉴 상세 화면은 없앰)");

            // 1-2) 「담기」 — 그 자리에서 장바구니에 하나 · 메뉴 상세로 가지 않는다 (12-05 저녁 「바로 우측에 … '담기' 버튼 … 해당 페이지로 이동할 필요 없어」)
            // 12-08 대표님 「'담기' 버튼 눌렀을 때 뭔가 버튼 색이 바뀌면서 애니메이션으로 완료됐다는 내용 … 해당 메뉴가 담기는 느낌의 애니메이션」 —
            //       단추가 초록 「✓ 담았어요」로 부드럽게 · 메뉴 사진이 아래 「담은 것」 띠로 날아가 작아지며 사라지고 띠가 한 번 부푼다 · 잠시 뒤 분홍 「담기」로
            bool flySeen = false, flyLow = false;
            float flyMin = 1f, watchTo = 0f, bandMax = 1f;
            HoldMove(() => At(AddOf("바닐라라테")), 0.05f, new Vector2[0], 1, null, null);
            Do(() => watchTo = Time.unscaledTime + 0.9f);
            Sleep(0.22f);
            Shot("shopowner_added_fly");
            steps.Enqueue(() =>
            {
                var f = Page() != null && Page().Root != null ? Page().Root.Find("AddFly") : null;
                var band = Page() != null && Page().Bottom != null ? Page().Bottom.Find("CartRow/CartBand") : null;
                if (f != null)
                {
                    flySeen = true;
                    flyMin = Mathf.Min(flyMin, f.localScale.x);
                    if (band != null && ScreenRect(f as RectTransform).center.y < ScreenRect(band as RectTransform).yMax + 40f) flyLow = true;   // 띠까지 내려왔다
                }
                if (band != null) bandMax = Mathf.Max(bandMax, band.localScale.x);
                return Time.unscaledTime >= watchTo;
            });
            Shot("shopowner_added");
            Check(() =>
            {
                var ln = CartLine(103);
                var add = AddOf("바닐라라테");
                var lab = add?.GetComponentInChildren<Text>();
                var img = add?.GetComponent<Image>();
                bool band = Page() != null && Page().Bottom != null && Page().Bottom.Find("CartRow/CartBand") != null;
                bool green = img != null && Vector4.Distance(img.color, R0926ShopStyle.I.addedBg) < 0.02f;
                bool gone = Page().Root.Find("AddFly") == null;
                log.Add($"  담은 것: 바닐라라테 {(ln != null ? ln.qty + "개 · " + ln.unit + "원" : "없음")} · 맨 위 {Top()?.GetType().Name} · 단추 글 「{lab?.text}」 색 {(img != null ? ColorUtility.ToHtmlStringRGB(img.color) : "-")} · 아래 「담은 것」 띠 {(band ? "있음" : "없음")} · 날아간 사진 {(flySeen ? "봄" : "못 봄")} (가장 작을 때 {flyMin:0.00} · 띠까지 {(flyLow ? "닿음" : "못 닿음")} · 지금 {(gone ? "사라짐" : "남음")}) · 띠 부풂 {bandMax:0.000}");
                return ln != null && ln.qty == 1 && ln.unit == 3000 + 103 * 10 && Top() is R0926ShopMenuPage && lab != null && lab.text == "✓ 담았어요" && green && band
                    && flySeen && flyLow && flyMin < 0.6f && gone && bandMax > 1.01f;
            }, "「담기」 → 그 자리에서 장바구니에 1개 (메뉴 상세로 안 감) · 단추가 초록 「✓ 담았어요」 · 메뉴 사진이 아래 띠로 날아가 작아지며 사라지고 띠가 한 번 부푼다");
            Sleep(1.3f);
            Check(() =>
            {
                var add = AddOf("바닐라라테");
                var lab = add?.GetComponentInChildren<Text>();
                var img = add?.GetComponent<Image>();
                var band = Page().Bottom.Find("CartRow/CartBand");
                log.Add($"  잠시 뒤: 단추 글 「{lab?.text}」 색 {(img != null ? ColorUtility.ToHtmlStringRGB(img.color) : "-")} · 띠 크기 {(band != null ? band.localScale.x : 0f):0.000}");
                return lab != null && lab.text == "담기" && img != null && Vector4.Distance(img.color, R0926ShopStyle.I.pink) < 0.02f && band != null && Mathf.Abs(band.localScale.x - 1f) < 0.001f;
            }, "잠시 뒤 단추는 다시 분홍 「담기」 · 띠는 원래 크기");
            HoldMove(() => At(AddOf("바닐라라테")), 0.05f, new Vector2[0], 1, null, null);
            Sleep(0.3f);
            Check(() =>
            {
                var ln = CartLine(103);
                var lab = AddOf("바닐라라테")?.GetComponentInChildren<Text>();
                log.Add($"  한 번 더: 바닐라라테 {(ln != null ? ln.qty + "개" : "없음")} · 장바구니 줄 {R0926ShopCart.Lines.Count}");
                return ln != null && ln.qty == 2 && R0926ShopCart.Lines.Count == 1;
            }, "「담기」를 한 번 더 — 같은 줄이 2개로");
            Do(() => { var r = RowOf("티라미수"); if (r != null) Page().ScrollTo(r, 400f); });
            Sleep(0.6f);
            HoldMove(() => At(AddOf("티라미수")), 0.05f, new Vector2[0], 1, null, null);
            Wait(() => ModalNamed("AddCta") != null && !R0926ShopSheet.Locked, 3f, "티라미수 옵션 창");
            Sleep(0.3f);
            Shot("shopowner_option_sheet");
            Check(() =>
            {
                var cta = ModalNamed("AddCta");
                string ct = cta != null ? cta.transform.Find("Label")?.GetComponent<Text>()?.text : null;
                log.Add($"  티라미수(크기 꼭 고르기) 「담기」 → 맨 위 {Top()?.GetType().Name} · 창 「{ct}」 · 작은 조각 {(ModalChip("작은 조각") != null)} · 큰 조각 {(ModalChip("큰 조각") != null)} · 장바구니에 티라미수 {(CartLine(303) != null ? "있음" : "없음")}");
                return Top() is R0926ShopMenuPage && ModalHas("티라미수") && ct == "크기를 골라 주세요" && ModalChip("큰 조각") != null && CartLine(303) == null;
            }, "옵션이 있는 메뉴의 「담기」 — 화면을 옮기지 않고 아래 창 (크기 · 「크기를 골라 주세요」 · 아직 안 담김)");
            Do(() => ModalNamed("AddCta")?.onClick.Invoke());
            Sleep(0.5f);
            Check(() => Sheet().ModalShowing && CartLine(303) == null, "다 고르지 않고 누르면 — 창 그대로 · 안 담김");
            Do(() => ModalChip("큰 조각")?.onClick.Invoke());
            Sleep(0.2f);
            Check(() =>
            {
                string ct = ModalNamed("AddCta")?.transform.Find("Label")?.GetComponent<Text>()?.text;
                log.Add($"  큰 조각 고름 → 「{ct}」");
                return ct == "담기 · " + R0926ShopApi.Won(3000 + 303 * 10 + 1000);
            }, "옵션을 고르면 「담기 · 값(옵션 더함)」");
            Do(() => ModalNamed("AddCta")?.onClick.Invoke());
            Wait(() => !Sheet().ModalShowing && !R0926ShopSheet.Locked, 3f, "옵션 창 닫힘");
            Check(() =>
            {
                var ln = CartLine(303);
                log.Add($"  담은 것: 티라미수 {(ln != null ? ln.qty + "개 · " + ln.unit + "원 · 옵션 " + string.Join(",", ln.opts) : "없음")} · 맨 위 {Top()?.GetType().Name}");
                return ln != null && ln.qty == 1 && ln.unit == 3000 + 303 * 10 + 1000 && ln.opts.Count == 1 && ln.opts[0] == 12 && Top() is R0926ShopMenuPage;
            }, "「담기 · 값」 → 옵션째 장바구니에 · 창이 닫히고 메뉴판 그대로");
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 0f); } });
            Sleep(0.4f);

            // 1-3) 사진을 누르면 크게 — 실제 비율 · 오른쪽 위 X · 바깥을 누르면 닫힘 · 사진 위를 누르면 그대로
            HoldMove(() => At(ThumbOf("콜드브루")), 0.05f, new Vector2[0], 1, null, null);
            Wait(() => PhotoModal() != null && !R0926ShopSheet.Locked, 3f, "사진 크게");
            Sleep(0.3f);
            Shot("shopowner_photo");
            Check(() =>
            {
                var m = PhotoModal();
                var hold = m != null ? m.Find("Photo") as RectTransform : null;
                var x = hold != null ? hold.Find("Close") as RectTransform : null;
                var raw = hold != null ? hold.GetComponentInChildren<RawImage>() : null;
                if (hold == null || x == null || raw == null) { log.Add($"  사진 창 {(m != null)} · 사진 {(hold != null)} · X {(x != null)}"); return false; }
                Rect h = ScreenRect(hold), c = ScreenRect(x);
                float ratio = h.width / Mathf.Max(1f, h.height);
                log.Add($"  사진 창: 칸 {h.width:0}x{h.height:0} (비율 {ratio:0.000} · 사진 400x600 = 0.667) · 사진 {(raw.enabled ? raw.texture?.width + "x" + raw.texture?.height : "안 뜸")} · X 자리 x {c.xMin:0}~{c.xMax:0} y {c.yMin:0}~{c.yMax:0} · 맨 위 {Top()?.GetType().Name}");
                return raw.enabled && raw.texture != null && raw.texture.height == 600 && Mathf.Abs(ratio - 400f / 600f) < 0.01f
                    && h.Contains(c.center) && c.center.x > h.center.x + h.width * 0.3f && c.center.y > h.center.y + h.height * 0.3f && Top() is R0926ShopMenuPage;
            }, "사진을 누르면 가운데 크게 — 실제 비율(세로 2:3) · 오른쪽 위 X · 메뉴 상세로는 안 감");
            HoldMove(() => { var m = PhotoModal(); var h = m != null ? m.Find("Photo") : null; return h != null ? At(h) : null; }, 0.05f, new Vector2[0], 1, null, null);
            Sleep(0.4f);
            Check(() => PhotoModal() != null && Sheet().ModalShowing, "사진 위를 누르면 그대로 떠 있다");
            HoldMove(() => new Vector2(Screen.width * 0.5f, Screen.height * 0.06f), 0.05f, new Vector2[0], 1, null, null);
            Wait(() => PhotoModal() == null, 2f, "바깥 누름 → 닫힘");
            Check(() => PhotoModal() == null && !Sheet().ModalShowing && Top() is R0926ShopMenuPage, "사진 바깥(어두운 곳)을 누르면 닫힌다");
            HoldMove(() => At(ThumbOf("콜드브루")), 0.05f, new Vector2[0], 1, null, null);
            Wait(() => PhotoModal() != null && !R0926ShopSheet.Locked, 3f, "사진 크게 (다시)");
            HoldMove(() => { var m = PhotoModal(); var x = m != null ? m.Find("Photo/Close") : null; return x != null ? At(x) : null; }, 0.05f, new Vector2[0], 1, null, null);
            Wait(() => PhotoModal() == null, 2f, "X → 닫힘");
            Check(() => PhotoModal() == null && !Sheet().ModalShowing, "오른쪽 위 X 를 누르면 닫힌다");
            Sleep(0.3f);

            // 1-4) 휴대폰처럼 손가락이 조금 떨려도 꾸욱 — 끌기 문턱(10px)보다 크게 움직여도 떨림 허용 안이면 「편집 · 삭제 · 취소」 (12-05 저녁 「각 메뉴는 아예 꾸욱 눌러도 해당 로직이 발생을 안해」)
            Jitter(() => At(RowOf("바닐라라테")), 0.85f, new Vector2(4f, 16f));
            Wait(() => ModalButton("편집") != null && !R0926ShopSheet.Locked, 3f, "떨린 꾸욱 → 시트");
            Check(() =>
            {
                bool sheet = ModalButton("편집") != null;
                log.Add($"  손가락 16px 떨림 (문턱 {(UnityEngine.EventSystems.EventSystem.current != null ? UnityEngine.EventSystems.EventSystem.current.pixelDragThreshold : 0)}px) → 시트 {(sheet ? "열림" : "안 열림")} · 맨 위 {Top()?.GetType().Name}");
                return sheet && ModalHas("바닐라라테") && Top() is R0926ShopMenuPage;
            }, "손가락이 조금 떨려도(16px) 꾸욱 → 「편집 · 삭제 · 취소」 (예전엔 10px 만 움직여도 굴리기로 넘어가 아무 일도 없었다)");
            Do(() => ModalButton("취소")?.onClick.Invoke());
            Wait(() => !Sheet().ModalShowing && !R0926ShopSheet.Locked, 3f, "시트 닫힘");
            Sleep(0.3f);

            // 1-5) 「주문하기」 오른쪽 「취소」 · 장바구니 · 메뉴 상세는 왼쪽→오른쪽으로 밀면 메뉴판으로 (덜 밀면 제자리 · 누르고 있던 단추는 안 눌림) ·
            //      메뉴판은 글이 맨 위일 때 아래로 끌면 닫힘 (12-05 저녁 대표님 「장바구니 … 좌측에서 우측으로 스와이프하면 이전페이지(메뉴 보이는) 이동하도록 …
            //      '주문하기' 우측에 '취소' 버튼도 하나 … 메뉴 나와있는 것에 있어서 하단으로 스와이프하면 당연히 이거 창도 사라져야」 — 앱 전체 규칙인데 가게 화면만 빠져 있었다)
            Check(() =>
            {
                var row = Page() != null && Page().Bottom != null ? Page().Bottom.Find("CartRow") : null;
                var band = row != null ? row.Find("CartBand") as RectTransform : null;
                var cancel = row != null ? row.Find("Cancel") as RectTransform : null;
                if (band == null || cancel == null) { log.Add($"  아래 줄: 띠 {(band != null)} · 취소 {(cancel != null)}"); return false; }
                Rect b = ScreenRect(band), c = ScreenRect(cancel);
                var ct = cancel.GetComponentInChildren<Text>();
                var bt = band.GetComponentsInChildren<Text>();
                float need = bt.Length > 0 ? bt[0].preferredWidth : 0f, have = bt.Length > 0 ? bt[0].rectTransform.rect.width : 0f;
                float cw = cancel.rect.width;
                log.Add($"  아래 줄: 띠 x {b.xMin:0}~{b.xMax:0} · 「{ct?.text}」 x {c.xMin:0}~{c.xMax:0} (폭 {cw:0} · 최소 {R0926ShopStyle.I.cartCancelW:0} · 글자 {(ct != null ? ct.fontSize : 0)}) · 높이 {b.height:0} / {c.height:0} · 띠 왼쪽 글 「{(bt.Length > 0 ? bt[0].text : "")}」 필요 {need:0} / 칸 {have:0}");
                return ct != null && ct.text == "취소" && c.xMin >= b.xMax - 1f && c.xMax <= Screen.width && Mathf.Abs(b.height - c.height) < 1f && Mathf.Abs(b.center.y - c.center.y) < 1f
                    && cw >= R0926ShopStyle.I.cartCancelW - 0.5f && ct.fontSize == R0926ShopStyle.I.cartCancelSize && need <= have + 1f;
            }, "「담은 것 … 주문하기 ›」 띠 오른쪽에 같은 높이 「취소」 — 12-08 더 크게(글자 「주문하기」만큼 · 폭 넓게) · 띠 글은 그대로 한 줄에 들어간다");
            HoldMove(() => { var b = Page() != null && Page().Bottom != null ? Page().Bottom.Find("CartRow/CartBand") : null; return b != null ? At(b) : null; }, 0.05f, new Vector2[0], 1, null, null);
            Wait(() => CartPage() != null && !R0926ShopSheet.Locked, 3f, "장바구니");
            Wait(() => CartPage() != null && CartPage().Bottom.Find("OrderCta") != null, 3f, "장바구니 「주문하기」");
            Sleep(0.3f);
            float cartX = float.NaN;
            bool menuSeen = false;
            HoldMove(() => { var c = CartPage() != null && CartPage().Bottom != null ? CartPage().Bottom.GetComponentInChildren<Button>() : null; return c != null ? At(c) : null; },
                0.05f, new[] { new Vector2(Screen.width * 0.2f, 0f), Vector2.zero }, 20, () =>
            {
                var cp = CartPage();
                if (cp != null && cp.Root != null) cartX = cp.Root.anchoredPosition.x;
                var menu = Sheet().Find<R0926ShopMenuPage>();
                if (menu != null && menu.Root != null && menu.Root.gameObject.activeInHierarchy) menuSeen = true;
            }, "shopowner_cart_half");
            Sleep(0.7f);
            Check(() =>
            {
                var cp = CartPage();
                var menu = Sheet().Find<R0926ShopMenuPage>();
                bool hidden = menu != null && menu.Root != null && !menu.Root.gameObject.activeSelf;
                bool posted = R0926ShopApi.EditorCalls.Contains("POST /api/shop/orders");
                log.Add($"  덜 민 동안: 장바구니 x {cartX:0} · 밑 메뉴판 보임 {menuSeen} → 놓은 뒤: 맨 위 {Top()?.GetType().Name} · x {(cp != null && cp.Root != null ? cp.Root.anchoredPosition.x : -1f):0} · 메뉴판 다시 숨김 {hidden} · 주문 보냄 {(posted ? "예" : "아니오")}");
                return cp != null && cartX > 100f && menuSeen && Mathf.Abs(cp.Root.anchoredPosition.x) < 0.5f && hidden && !posted;
            }, "장바구니를 오른쪽으로 덜 밀고 놓으면 — 손가락을 따라왔다가 제자리 · 밑에 메뉴판이 보였다가 다시 숨음 · 누르고 있던 「주문하기」는 안 눌림 (주문 안 감)");

            // 12-08 대표님 「'매장에서' 주문하는 경우 시간정할 필요 없잖아? '포장'일 경우에만 시간 체크 … '주문내용 / 취소규칙' 도 확인할 필요 없을 것 같거든? … '장바구니' 에서 바로 체크하고 결제 …
            //       기본으로는 '매장주문' 으로 체크되어 있고 '포장주문' 을 체크할 경우에만 시간을 기입」 — 받는 방법 · 주문 확인 화면 없이 장바구니 한 화면에서
            string Texts(Transform t)
            {
                if (t == null) return "";
                var parts = new List<string>();
                foreach (var x in t.GetComponentsInChildren<Text>(false)) if (!string.IsNullOrEmpty(x.text)) parts.Add(x.text);
                return string.Join(" | ", parts);
            }
            List<string> Seg() { var seg = CartPage()?.Body.Find("Segment"); var l = new List<string>(); if (seg != null) foreach (var t in seg.GetComponentsInChildren<Text>(false)) l.Add(t.text); return l; }
            Check(() =>
            {
                var cp = CartPage();
                string t = Texts(cp.Root);
                var cta = cp.Bottom.Find("OrderCta");
                var names = Seg();
                log.Add($"  장바구니: 받는 방법 「{string.Join(" · ", names)}」 · 고른 것 {cp.How} · 시간 칸 {(cp.Body.Find("When") != null ? "있음" : "없음")} · 바퀴 {(cp.Wheel != null ? "있음" : "없음")} · 아래 「{cta?.GetComponentInChildren<Text>()?.text}」 · 확인 칸 {(t.Contains("확인했어요") ? "있음" : "없음")}");
                return names.Count == 2 && names[0] == "매장주문" && names[1] == "포장주문" && cp.How == "bell" && cp.Body.Find("When") == null && cp.Wheel == null && !t.Contains("받을 시간")
                    && cta != null && !t.Contains("확인했어요") && !t.Contains("받는 방법 고르기") && t.Contains("메뉴 합계") && t.Contains("결제 수단");
            }, "장바구니 = 주문 화면 — 받는 방법 「매장주문 · 포장주문」(매장주문이 기본) · 매장주문은 받을 시간 없음 · 「주문 내용 · 취소 규칙」 확인 칸 없음 · 아래에 바로 결제(주문) 버튼");
            Shot("shopowner_cart_dine");
            Do(() => { var seg = CartPage()?.Body.Find("Segment"); foreach (var b in seg != null ? seg.GetComponentsInChildren<Button>(false) : new Button[0]) if (b.GetComponentInChildren<Text>(false)?.text == "포장주문") { b.onClick.Invoke(); break; } });
            Wait(() => CartPage() != null && CartPage().How == "takeout" && CartPage().Body.Find("When") != null, 3f, "포장주문 → 받을 시간");
            Sleep(0.3f);
            Check(() =>
            {
                var cp = CartPage();
                string t = Texts(cp.Body);
                log.Add($"  포장주문: 「받을 시간」 {(t.Contains("받을 시간") ? "있음" : "없음")} · 지금 칩 {(t.Contains("지금 — ") ? "있음" : "없음")} · 시간 정하기 {(t.Contains("시간 정하기") ? "있음" : "없음")} · 바퀴 {(cp.Wheel != null ? "있음" : "없음")}");
                return t.Contains("받을 시간") && t.Contains("지금 — ") && t.Contains("시간 정하기") && cp.Wheel == null && cp.PickLabel == null;
            }, "「포장주문」을 고르면 그때만 「받을 시간」 — 「지금 — ○○:○○쯤」(처음) · 「시간 정하기」");
            Shot("shopowner_cart_takeout");
            R0926ShopCartPage How() => CartPage();
            Do(() =>
            {
                foreach (var b in How().Body.GetComponentsInChildren<Button>(false))
                    if (b.GetComponentInChildren<Text>(false)?.text == "시간 정하기") { b.onClick.Invoke(); break; }
            });
            Wait(() => How() != null && How().Wheel != null && How().Wheel.labels.Count > 0, 3f, "시간 바퀴");
            Do(() => { var w = How().Wheel; if (w != null) How().ScrollTo((RectTransform)w.transform, 200f); });
            Sleep(0.6f);
            string[] wantHours = { "15시", "17시", "18시", "내일 9시", "내일 10시" };
            Check(() =>
            {
                var w = How().Wheel;
                var shown = new List<string>();
                foreach (var t in w.labels) shown.Add(t.text);
                log.Add($"  바퀴 줄 「{string.Join(" · ", shown)}」 · 가운데 {w.At} · 고른 시간 「{How().PickLabel}」");
                return shown.Count == 5 && shown[0] == "오늘  15시" && shown[1] == "오늘  17시" && shown[3] == "내일  9시" && w.At == 0 && How().PickLabel == "15시";
            }, "시간 정하기 → 굴리는 바퀴 · 정각만(10분 칸 없음 · 다 찬 16시는 빠짐) · 처음엔 맨 앞 시간이 골라져 있다");
            float wheelRow = 0f;
            Do(() => { var w = How().Wheel; wheelRow = w.labels.Count > 0 ? ScreenRect(w.labels[0].rectTransform.parent as RectTransform).height : 0f; });
            Do(() => log.Add($"  줄 높이(화면) {wheelRow:0}"));
            HoldMove(() => { var w = How()?.Wheel; return w != null ? At(w) : null; }, 0.05f, new[] { new Vector2(0f, 250f) }, 12, null, null);
            Sleep(1.2f);
            Shot("shopowner_how_wheel");
            Check(() =>
            {
                var w = How().Wheel;
                float y = w.content.anchoredPosition.y;
                string want = w.At >= 0 && w.At < wantHours.Length ? wantHours[w.At] : "?";
                log.Add($"  위로 굴림 → 가운데 {w.At} · 내용 y {y:0.0} (줄 {w.rowH:0} 배수여야) · 고른 시간 「{How().PickLabel}」 (원함 「{want}」)");
                return w.At >= 1 && Mathf.Abs(y - w.At * w.rowH) < 1f && How().PickLabel == want;
            }, "바퀴를 위로 굴리면 — 놓은 뒤 가장 가까운 줄에 딱 붙고 그 시간이 골라진다");
            int tapTo = 1;
            Do(() => { var w = How().Wheel; tapTo = w.At == 1 ? 4 : 1; var row = w.labels[tapTo].transform.parent.GetComponent<Button>(); row?.onClick.Invoke(); });
            Sleep(1.0f);
            Check(() =>
            {
                var w = How().Wheel;
                log.Add($"  {tapTo}번 줄 「{wantHours[tapTo]}」을 누름 → 가운데 {w.At} · 고른 시간 「{How().PickLabel}」 · 내용 y {w.content.anchoredPosition.y:0.0}");
                return w.At == tapTo && How().PickLabel == wantHours[tapTo] && Mathf.Abs(w.content.anchoredPosition.y - tapTo * w.rowH) < 1f;
            }, "바퀴 줄을 누르면 그 줄이 가운데로 굴러와 골라진다");
            Do(() => { var seg = CartPage()?.Body.Find("Segment"); foreach (var b in seg != null ? seg.GetComponentsInChildren<Button>(false) : new Button[0]) if (b.GetComponentInChildren<Text>(false)?.text == "매장주문") { b.onClick.Invoke(); break; } });
            Wait(() => CartPage() != null && CartPage().How == "bell", 3f, "매장주문으로 되돌림");
            Sleep(0.3f);
            Check(() => CartPage().Body.Find("When") == null && CartPage().Wheel == null && !Texts(CartPage().Body).Contains("받을 시간"), "다시 「매장주문」 — 받을 시간 칸이 사라진다");
            Do(() => { var s = CartPage()?.Scroll; if (s != null) { s.StopMovement(); s.verticalNormalizedPosition = 1f; } });
            Sleep(0.3f);
            HoldMove(() => ViewAt(CartPage(), 0.25f, 0.6f), 0.05f, new[] { new Vector2(Screen.width * 0.6f, 0f) }, 14, null, null);
            Wait(() => Top() is R0926ShopMenuPage && !R0926ShopSheet.Locked, 3f, "밀어서 메뉴판으로");
            Check(() =>
            {
                log.Add($"  다 밀고 놓음 → 맨 위 {Top()?.GetType().Name} · 장바구니 화면 {(Sheet().Find<R0926ShopCartPage>() != null ? "남음" : "닫힘")} · 담은 것 {R0926ShopCart.Count}");
                return Top() is R0926ShopMenuPage && Sheet().Find<R0926ShopCartPage>() == null && R0926ShopCart.Count == 3;
            }, "장바구니를 왼쪽→오른쪽으로 밀면 메뉴판으로 (‹ 와 같다 · 담은 것 그대로)");
            Sleep(0.3f);

            // 메뉴판 — 굴려 둔 채 아래로 밀면 글이 위로 굴러갈 뿐 · 글이 맨 위일 때 아래로 끌면 창이 따라 내려오다 닫힌다
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 900f); } });
            Sleep(0.4f);
            float frame0 = float.NaN, frameMove = 0f;
            Do(() => { var p = Page(); if (p != null && p.Frame != null) frame0 = p.Frame.anchoredPosition.y; });
            HoldMove(() => ViewAt(Page(), 0.5f, 0.5f), 0.05f, new[] { new Vector2(0f, -400f) }, 16, () =>
            {
                var p = Page();
                if (p != null && p.Frame != null && !float.IsNaN(frame0)) frameMove = Mathf.Max(frameMove, Mathf.Abs(p.Frame.anchoredPosition.y - frame0));
            }, null);
            Sleep(0.8f);
            Check(() =>
            {
                var p = Page();
                log.Add($"  굴린 뒤(y 900) 아래로 400 → 몸통 y {(p != null ? p.Body.anchoredPosition.y : -1f):0} · 창 움직임 {frameMove:0} · 맨 위 {Top()?.GetType().Name}");
                return p != null && p.Body.anchoredPosition.y < 850f && frameMove < 1f;
            }, "메뉴판을 굴려 둔 채 아래로 밀면 — 글이 위로 굴러갈 뿐 (창은 그대로)");
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 0f); } });
            Sleep(0.4f);
            float pullMax = 0f;
            Do(() => { var p = Page(); frame0 = p != null && p.Frame != null ? p.Frame.anchoredPosition.y : float.NaN; });
            HoldMove(() => ViewAt(Page(), 0.5f, 0.55f), 0.05f, new[] { new Vector2(0f, -Screen.height * 0.35f) }, 16, () =>
            {
                var p = Page();
                if (p != null && p.Frame != null && !float.IsNaN(frame0)) pullMax = Mathf.Max(pullMax, frame0 - p.Frame.anchoredPosition.y);
            }, "shopowner_menu_pull");
            Wait(() => Sheet().Find<R0926ShopMenuPage>() == null && !R0926ShopSheet.Locked, 3f, "메뉴판 닫힘");
            Check(() =>
            {
                log.Add($"  글이 맨 위일 때 아래로 끌기 → 창이 따라 내려옴 {pullMax:0} · 메뉴판 {(Sheet().Find<R0926ShopMenuPage>() != null ? "남음" : "닫힘")}");
                return pullMax > 200f && Sheet().Find<R0926ShopMenuPage>() == null;
            }, "메뉴판 글이 맨 위일 때 아래로 끌면 — 창이 손가락을 따라 내려오다 닫힌다");
            OpenMenu();
            Wait(Ready, 5f, "메뉴판 다시");
            Sleep(0.4f);
            HoldMove(() => { var c = Page() != null && Page().Bottom != null ? Page().Bottom.Find("CartRow/Cancel") : null; return c != null ? At(c) : null; }, 0.05f, new Vector2[0], 1, null, null);
            Wait(() => ModalButton("모두 빼기") != null && !R0926ShopSheet.Locked, 3f, "비우기 확인");
            Shot("shopowner_cancel_ask");
            Check(() => ModalHas("담은 메뉴를 모두 뺄까요?") && ModalButton("그대로 두기") != null && R0926ShopCart.Count == 3, "「취소」 → 「담은 메뉴를 모두 뺄까요?」 · 「그대로 두기 / 모두 빼기」 (아직 그대로)");
            Do(() => ModalButton("모두 빼기")?.onClick.Invoke());
            Wait(() => !Sheet().ModalShowing && !R0926ShopSheet.Locked, 3f, "확인 닫힘");
            Sleep(0.3f);
            Check(() =>
            {
                bool band = Page() != null && Page().Bottom != null && Page().Bottom.gameObject.activeSelf && Page().Bottom.Find("CartRow") != null;
                log.Add($"  「모두 빼기」 → 담은 것 {R0926ShopCart.Count} · 아래 띠 {(band ? "남음" : "사라짐")}");
                return R0926ShopCart.Count == 0 && !band;
            }, "「모두 빼기」 → 장바구니가 비고 아래 띠가 사라진다");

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

            // 6) 분류 이름 줄 꾸욱 + 위로 끌기 — 「디저트」 상자를 통째로 맨 위로. 상자가 메뉴째라 커서, 휴대폰에서 하듯 손가락을 보이는 칸 맨 위까지 올리고
            //    잠깐 버티면 몸통이 저절로 굴러 내려오며(SortEdge) 「커피」 상자 가운데가 손가락 아래로 지나간다
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 0f); } });
            Sleep(0.3f);
            Do(() => { var h = HeadOf("디저트"); if (h != null) Page().ScrollTo(h.rectTransform, 400f); });
            Sleep(0.6f);
            bool holder = false, whole = true, othersSolid = true;
            float dragAlpha = 9f, boxY0 = float.NaN, boxY1 = float.NaN, fingerY0 = float.NaN, fingerY1 = float.NaN;
            RectTransform dragged = null;
            DragHold(() => At(HeadOf("디저트")), 0.8f, () =>
            {
                var vp = Page() != null && Page().Scroll != null ? Page().Scroll.viewport : null;
                return vp != null ? ScreenRect(vp).yMax - 12f : (float?)null;
            }, 24, () =>
            {
                var p = Page();
                var h = p != null && p.Body != null ? p.Body.Find("SortHolder") : null;
                var cof = BoxOf("커피");
                return h != null && cof != null && h.GetSiblingIndex() < cof.GetSiblingIndex();
            }, 8f, fy =>
            {
                var p = Page();
                if (p == null || p.Body == null || p.Body.Find("SortHolder") == null) return;
                holder = true;
                if (dragged == null) foreach (Transform c in p.Body) if (c.name == "Cat" && HeadIn((RectTransform)c)?.text == "디저트") dragged = (RectTransform)c;
                if (dragged == null) return;
                var g = dragged.GetComponent<CanvasGroup>();
                dragAlpha = Mathf.Min(dragAlpha, g != null ? g.alpha : 1f);
                var firstItem = dragged.Find("Item");
                if (!BoxHas(dragged, "치즈케이크") || !BoxHas(dragged, "티라미수") || firstItem == null || !firstItem.gameObject.activeInHierarchy) whole = false;
                foreach (Transform c in p.Body)
                    if (c.name == "Cat" && c != dragged) { var og = c.GetComponent<CanvasGroup>(); if (og != null && og.alpha < 0.99f) othersSolid = false; }
                float y = ScreenRect(dragged).center.y;
                if (float.IsNaN(boxY0)) { boxY0 = y; fingerY0 = fy; }
                boxY1 = y;
                fingerY1 = fy;
            }, "shopowner_sort_drag");
            Wait(() => orderBody != null, 4f, "분류 순서 저장");
            Wait(Ready, 4f, "메뉴판 다시 그림");
            Sleep(0.8f);
            Shot("shopowner_sort_done");
            Check(() =>
            {
                float want = R0926ShopStyle.I.sortAlpha, dBox = boxY1 - boxY0, dFinger = fingerY1 - fingerY0;
                log.Add($"  끄는 동안: 빈자리 {(holder ? "있음" : "없음")} · 잡은 상자 진하기 {dragAlpha:0.00} (원함 {want:0.00}) · 상자째(메뉴 포함) {(whole ? "예" : "아니오")} · 다른 상자 그대로 {(othersSolid ? "예" : "아니오")} · 상자 화면 y +{dBox:0} · 손가락 +{dFinger:0}");
                return holder && Mathf.Abs(dragAlpha - want) < 0.02f && whole && othersSolid && dFinger > 150f && Mathf.Abs(dBox - dFinger) < 40f;
            }, "분류 이름 줄 꾸욱 → 그 상자(이름 + 메뉴)가 통째로 살짝 옅어져 손가락을 따라 올라간다 (맨 위에서 버티면 몸통이 굴러도 손가락 밑 그대로) · 그 자리엔 빈자리 · 다른 상자는 그대로");
            Check(() =>
            {
                log.Add($"  보낸 것 {orderBody} · 지금 분류 「{HeadOrder()}」");
                return orderBody != null && orderBody.Contains("\"cats\":[3,1,2,4]") && orderBody.Contains("\"shop\":\"" + OwShop + "\"") && HeadOrder() == "디저트 · 커피 · 빵";
            }, "놓으면 「디저트 · 커피 · 빵」 · 저장 cats [3,1,2,4] (메뉴 없는 「계절 메뉴」는 제자리)");
            Check(() =>
            {
                var boxes = Boxes();
                if (boxes.Count < 3) return false;
                bool cake = BoxHas(boxes[0], "치즈케이크") && BoxHas(boxes[0], "마카롱"), coffee = BoxHas(boxes[1], "콜드브루");
                var g = boxes[0].GetComponent<CanvasGroup>();
                log.Add($"  맨 위 상자 「{HeadIn(boxes[0])?.text}」: 치즈케이크 · 마카롱 {cake} · 둘째 상자 콜드브루 {coffee} · 진하기 {(g != null ? g.alpha : 1f):0.00}");
                return cake && coffee && (g == null || g.alpha > 0.99f);
            }, "메뉴는 분류를 따라간다 — 「디저트」 상자 안에 디저트 메뉴 · 다시 진하게");

            // 7) 꾸욱만 하고 그대로 놓으면 순서 그대로 · 저장 안 함
            Do(() => orderBody = null);
            HoldMove(() => At(HeadOf("커피")), 0.8f, new Vector2[0], 1, null, null);
            Sleep(0.6f);
            Check(() =>
            {
                if (Page() == null) return false;
                bool solid = true;
                foreach (var bx in Boxes()) { var g = bx.GetComponent<CanvasGroup>(); var le = bx.GetComponent<LayoutElement>(); if ((g != null && g.alpha < 0.99f) || (le != null && le.ignoreLayout)) solid = false; }
                log.Add($"  보낸 것 {(orderBody ?? "없음")} · 분류 「{HeadOrder()}」 · 빈자리 {(Page().Body.Find("SortHolder") != null ? "남음" : "없음")} · 상자 제자리 · 진하게 {solid}");
                return orderBody == null && HeadOrder() == "디저트 · 커피 · 빵" && Page().Body.Find("SortHolder") == null && solid;
            }, "분류를 꾸욱 누르고 움직이지 않고 놓으면 — 순서 그대로 · 저장 안 함 · 상자 제자리 · 진하게");

            // 8) 사장님이 아니면 — 안내 · 꾸욱 없음
            Do(() => { mine = false; Page()?.Reload(); });
            Wait(() => Ready() && !Page().Menu.mine, 4f, "손님으로 다시 받음");
            Sleep(0.4f);
            Check(() =>
            {
                if (Page() == null) return false;
                bool hint = false;
                foreach (var t in Page().Body.GetComponentsInChildren<Text>(false)) if (t.text.StartsWith("사장님만 보여요")) hint = true;
                int grips = 0;
                foreach (var bx in Boxes()) if (bx.Find("CatHead/Grip") != null) grips++;
                bool add = AddOf("콜드브루") != null;
                log.Add($"  손님: 안내 줄 {(hint ? "있음" : "없음")} · 꾸욱 부품 {Presses()}개 · 잡는 자리 {grips} · 「담기」 {(add ? "있음" : "없음")}");
                return !hint && Presses() == 0 && grips == 0 && add;
            }, "사장님이 아니면 — 안내 줄 · 꾸욱 누르기 · 잡는 자리 없음 (「담기」는 그대로)");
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

            // 9) 영업 시간이 아닐 때 — 맨 위 노란 안내 (12-06 대표님 「'지금은 영업 시간이 아니에요 - 예약 주문만 돼요' 이런 안내에 있어서 하단에 여백이 많잖아?」)
            Do(() => { closed = true; Page()?.Reload(); });
            Wait(() => Ready() && Page().Menu.state == "closed", 4f, "영업 전 메뉴판");
            Do(() => { var p = Page(); if (p != null) { p.Scroll.StopMovement(); p.Body.anchoredPosition = new Vector2(p.Body.anchoredPosition.x, 0f); } });
            Sleep(0.5f);
            Shot("shopowner_closed_band");
            Check(() =>
            {
                var p = Page();
                var band = p != null && p.TopBar != null ? p.TopBar.Find("BandWrap/Band") as RectTransform : null;
                var t = band != null ? band.GetComponentInChildren<Text>() : null;
                if (t == null) { log.Add("  노란 안내 없음"); return false; }
                Rect b = ScreenRect(band), r = ScreenRect(t.rectTransform);
                var v = band.GetComponent<VerticalLayoutGroup>();
                float want = v != null ? v.padding.top + v.padding.bottom + t.preferredHeight : -1f, scale = band.lossyScale.y > 0f ? ScreenRect(band).height / band.rect.height : 1f;
                log.Add($"  노란 안내 「{t.text}」 글자 {t.fontSize} · 띠 y {b.yMin:0}~{b.yMax:0} (높이 {b.height:0} · 캔버스 {band.rect.height:0} = 여백 위 {v?.padding.top} + 글 {t.preferredHeight:0} + 아래 {v?.padding.bottom} 이어야 {want:0}) · 글 칸 y {r.yMin:0}~{r.yMax:0} · 줄 수 {t.cachedTextGenerator.lineCount}");
                return t.text.StartsWith("지금은 영업 시간이 아니에요") && t.fontSize == R0926ShopStyle.I.bandSize && t.fontSize > R0926ShopStyle.I.subSize && v != null && v.padding.top < v.padding.bottom
                    && Mathf.Abs(band.rect.height - want) < 1f && band.rect.height < R0926ShopStyle.I.bandSize * 2.6f;
            }, "영업 시간이 아니면 맨 위 노란 안내 「지금은 영업 시간이 아니에요 — 예약 주문만 돼요」 — 글자 크게 · 띠 높이 = 여백 + 글 (바탕 그림이 띠를 늘리지 않음) · 글자가 띠 가운데 (12-06)");
            Check(() =>
            {
                string right = Page()?.Right;
                log.Add($"  머리줄 오른쪽 「{right}」");
                return right == "매장 · 포장";
            }, "메뉴판 머리줄 오른쪽 「매장 · 포장」 (매장이 먼저)");

            Do(() =>
            {
                Sheet()?.CloseAll();
                R0926ShopCart.Clear();
                try { System.IO.File.Delete(Cache()); } catch (System.Exception) { }
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            });
        }
    }
}
