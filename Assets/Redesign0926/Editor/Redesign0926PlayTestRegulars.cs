using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-03 단골가게 (regulars) — 대표님 「같은 위치에 '단골등록' 버튼을 만들어서 단골등록이 되도록 하고 등록을 하면 지도에서 이 가게가 보이도록 …
        // '등록해제' 버튼 … 프로필에서 '단골가게' 를 공개할 건지 … 'ㅇㅇㅇ님의 단골가게' 라고 리스트가 쭉 나오고 지도에서도 그 때는 그 리스트만 …
        // 상단에 적당히 'ㅇㅇㅇ님의 단골가게' 라고 발생해서 '돌아가기' 버튼」
        //  · ⋯ 시트 「단골등록」 ↔ 「등록해제」 칸 (가게 st_ = 「가게등록」 다음 여섯 칸 · 남이 올린 장소 = 맨 왼쪽 다섯 칸 · 내가 올린 장소에는 없음 · 로그인 전에는 로그인 안내)
        //  · 내 프로필 「단골가게  N곳 · 나만 보기 ›」 → 「나의 단골가게」 목록 (돌아가기 줄 · 「팔로워에게 공개」 스위치 · 거리 슬라이더 · 종류 칩 숨김)
        //  · 지도 — 그 목록만: 분홍 테 사진 핀 · 가까운 곳은 「+N」 · 핀 = 정보 창 · 줄 = 그 자리로 · 줄 사진 = 정보 창
        //  · 돌아가기 줄 → 그 사람 프로필 · 시트를 닫으면 보기도 끝 · 평소 지도에는 내 단골가게(「단골가게 N」 제목)
        //  · 남의 프로필 — 볼 수 있을 때만 줄 · 「ㅇㅇㅇ님의 단골가게」(스위치 없음) · 공개하지 않은 회원은 안내만
        //  서버 대신 R0926ShopApi.EditorFake 가 대답한다 (운영 서버에 쓰지 않는다 · 가게 사진 한 장만 받는다). 시험 아이디로 로그인한 척만 한다. 끝나면 되돌린다
        private static bool rgRun, rgPreview;
        private const string RgSt = "st_t_rg1", RgTour = "tr_990077", RgPlOther = "pl_990021", RgPlMine = "pl_990011";
        private const string RgOther = "rg_other_user", RgOtherName = "단골친구", RgPrivate = "rg_private_user";
        private const string RgRow = "FullProfilePanel/Content/BottomPanel/RegularRow0926";   // 예전 줄 — 12-05 숫자 칸으로 옮겨 가 없어야 한다
        private const string RgStats = "FullProfilePanel/Content/BottomPanel/FollowStats";
        private const string RgPlaces = RgStats + "/PlacesStat0926", RgRegular = RgStats + "/RegularStat0926";
        private const string RgBack = "ListPanel/Sheet0926/RegularBack0926";

        private static void RgFinish()
        {
            if (!rgRun) return;
            rgRun = false;
            R0926ShopApi.EditorFake = null;
            R0926Web.EditorQuiet = false;
            ProfileManager.EditorMine = null;
            ProfileManager.EditorProfile = null;
            SfLogin(false);
            ProfileManager.EditorBase = null;
            FollowManager.EditorBase = null;
            R0926FriendsMap.EditorBase = null;
            R0926Nearby.EditorBase = null;
            R0926HuntApi.EditorBase = null;
            MessagePanelManager.EditorBase = null;
            if (rgPreview && Application.isPlaying)
            {
                var map = Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include);
                if (map != null) map.EditorPreviewClear();
            }
            rgPreview = false;
        }

        private static void PlanRegulars()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            DoubleTap3D host = null;
            R0926ShopWindow win = null;
            R0926FriendsMap map = null;
            R0926RegularView view = null;
            var mineKeys = new List<string>();
            bool pub = false, placesPub = false, startedOut = false;
            string lastAdd = null;
            double zoomBefore = 0;

            var store = new StoreData { id = RgSt, name = "시험 단골 빵집", category = "cafe", upjong = "빵집", floor = "1", addr = "서울 종로구 시험로 1", lat = 37.5759, lon = 126.9768, photo = ShPhoto1, source = "test" };
            var placeOther = new PlaceData { id = 990021, name = "시험 남이 올린 장소", username = "someone_else_t", latitude = 37.5762, longitude = 126.9771, category = "cafe", sub_photos = new List<List<string>>() };
            var placeMine = new PlaceData { id = 990011, name = "시험 내가 올린 장소", username = SfMe, latitude = 35.1587, longitude = 129.1604, category = "cafe", sub_photos = new List<List<string>>() };
            var tour = new TourPlaceData { contentid = "990077", contenttypeid = "12", title = "시험 관광지", mapx = 126.5312, mapy = 33.4996, color = "4FC3F7", addr1 = "제주 시험로", imageUrls = new List<string>() };

            // ── 시험 서버 대답 ──
            string N(double v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            string B(bool v) => v ? "true" : "false";
            KeyValuePair<long, string>? R(long code, string s) => new KeyValuePair<long, string>(code, s);
            string StoreJson(string key, string name, double lat, double lon, string photo) =>
                "{\"id\":\"" + key + "\",\"name\":\"" + name + "\",\"category\":\"cafe\",\"upjong\":\"빵집\",\"floor\":\"1\",\"addr\":\"시험 주소\",\"lat\":" + N(lat) + ",\"lon\":" + N(lon)
                + ",\"photo\":\"" + photo + "\",\"photo_credit\":\"\",\"owner\":false,\"tel\":\"\",\"source\":\"test\"}";
            string PlaceJson(int id, string name, string user, double lat, double lon) =>
                "{\"id\":" + id + ",\"name\":\"" + name + "\",\"main_photo\":\"\",\"sub_photos\":[],\"pet_friendly\":true,\"latitude\":" + N(lat) + ",\"longitude\":" + N(lon)
                + ",\"altitude\":0,\"color\":\"FF5C93\",\"username\":\"" + user + "\",\"model_type\":\"cube\",\"category\":\"cafe\"}";
            string TourJson(string cid, string title, double lat, double lon) =>
                "{\"contentid\":\"" + cid + "\",\"contenttypeid\":\"12\",\"title\":\"" + title + "\",\"mapx\":" + N(lon) + ",\"mapy\":" + N(lat)
                + ",\"firstimage\":\"\",\"firstimage2\":\"\",\"color\":\"4FC3F7\",\"imageUrls\":[],\"tel\":\"\",\"addr1\":\"제주 시험로\",\"addr2\":\"\",\"overview\":\"\",\"petInfo\":\"\",\"stayOnly\":false}";
            string Item(string key, string kind, string name, double lat, double lon, bool mine, string data) =>
                "{\"key\":\"" + key + "\",\"kind\":\"" + kind + "\",\"name\":\"" + name + "\",\"lat\":" + N(lat) + ",\"lon\":" + N(lon) + ",\"photo\":\"\",\"mine\":" + B(mine) + ",\"data\":" + data + "}";
            var catalog = new Dictionary<string, string>
            {
                [RgSt] = Item(RgSt, "store", store.name, store.lat, store.lon, false, StoreJson(RgSt, store.name, store.lat, store.lon, ShPhoto1)),
                [RgPlOther] = Item(RgPlOther, "place", placeOther.name, placeOther.latitude, placeOther.longitude, false, PlaceJson(placeOther.id, placeOther.name, placeOther.username, placeOther.latitude, placeOther.longitude)),
                [RgTour] = Item(RgTour, "tour", tour.title, tour.mapy, tour.mapx, false, TourJson(tour.contentid, tour.title, tour.mapy, tour.mapx)),
            };
            string upload = Item(RgPlMine, "place", placeMine.name, placeMine.latitude, placeMine.longitude, true, PlaceJson(placeMine.id, placeMine.name, SfMe, placeMine.latitude, placeMine.longitude));
            string otherPlaces = "[" + Item("pl_990031", "place", "친구가 올린 장소", 35.1595, 126.8526, true, PlaceJson(990031, "친구가 올린 장소", RgOtherName, 35.1595, 126.8526)) + "]";
            string otherRegulars = "[" + Item("st_t_o1", "store", "친구 단골 식당", 36.3504, 127.3845, false, StoreJson("st_t_o1", "친구 단골 식당", 36.3504, 127.3845, "")) + "]";
            string lastPublic = null;
            string MineItems() => "[" + string.Join(",", mineKeys.ConvertAll(k => catalog[k])) + "]";
            // 단골 수 — 다른 회원들이 등록한 수 + 내가 등록했으면 1 (12-05 배지 · 서버가 등록 · 해제 대답에 count 를 준다)
            var others = new Dictionary<string, int> { [RgSt] = 4, [RgPlOther] = 11, [RgPlMine] = 2 };
            int CountOf(string k) => (others.TryGetValue(k, out int n) ? n : 0) + (mineKeys.Contains(k) ? 1 : 0);
            string CountsJson(string body)
            {
                var parts = new List<string>();
                foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(body ?? "", "\"((?:pl|st|tr)_[^\"]+)\""))
                {
                    int n = CountOf(m.Groups[1].Value);
                    if (n > 0) parts.Add("\"" + m.Groups[1].Value + "\":" + n);
                }
                return "{\"ok\":true,\"counts\":{" + string.Join(",", parts) + "}}";
            }
            string KeyOf(string body)
            {
                var m = System.Text.RegularExpressions.Regex.Match(body ?? "", "\"key\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : "";
            }

            KeyValuePair<long, string>? Fake(string method, string path, string body)
            {
                string p = path, query = "";
                int q = p.IndexOf('?');
                if (q >= 0) { query = p.Substring(q + 1); p = p.Substring(0, q); }
                if (method == "GET" && p == "/api/regulars") return R(200, "{\"ok\":true,\"public\":" + B(pub) + ",\"items\":" + MineItems() + "}");
                if (method == "POST" && p == "/api/regulars/add")
                {
                    string key = KeyOf(body);
                    lastAdd = body;
                    if (!catalog.ContainsKey(key)) return R(400, "{\"ok\":false,\"error\":\"key\"}");
                    if (!mineKeys.Contains(key)) mineKeys.Add(key);
                    return R(200, "{\"ok\":true,\"items\":" + MineItems() + ",\"key\":\"" + key + "\",\"count\":" + CountOf(key) + "}");
                }
                if (method == "POST" && p == "/api/regulars/remove")
                {
                    string key = KeyOf(body);
                    mineKeys.Remove(key);
                    return R(200, "{\"ok\":true,\"items\":" + MineItems() + ",\"key\":\"" + key + "\",\"count\":" + CountOf(key) + "}");
                }
                if (method == "POST" && p == "/api/regulars/counts") return R(200, CountsJson(body));
                if (method == "POST" && p == "/api/regulars/public")
                {
                    string b = body != null ? body.Replace(" ", "") : "";
                    bool on = b.Contains("\"public\":true"), places = b.Contains("\"what\":\"places\"");
                    lastPublic = b;
                    if (places) placesPub = on; else pub = on;
                    return R(200, "{\"ok\":true,\"public\":" + B(on) + ",\"what\":\"" + (places ? "places" : "regulars") + "\"}");
                }
                if (method == "GET" && p == "/api/regulars/peek")
                {
                    // 12-05 — 단골가게(겉 칸) · 등록장소(places) 따로
                    string who = query.StartsWith("user_id=") ? UnityEngine.Networking.UnityWebRequest.UnEscapeURL(query.Substring(8)) : "";
                    string Part(bool v, int n, bool pb, string why) => "\"visible\":" + B(v) + ",\"count\":" + n + ",\"public\":" + B(pb) + (v ? "" : ",\"why\":\"" + why + "\"");
                    if (who == SfMe) return R(200, "{\"ok\":true," + Part(true, mineKeys.Count, pub, "") + ",\"places\":{" + Part(true, 1, placesPub, "") + "}}");
                    if (who == RgOther) return R(200, "{\"ok\":true," + Part(true, 1, true, "") + ",\"places\":{" + Part(true, 1, true, "") + "}}");
                    return R(200, "{\"ok\":true," + Part(false, 0, false, "private") + ",\"places\":{" + Part(false, 0, false, "private") + "}}");
                }
                bool placesKind = query.Contains("kind=places");
                if (method == "GET" && p == "/api/regulars/user/" + SfMe)
                    return R(200, "{\"ok\":true,\"user_id\":\"" + SfMe + "\",\"username\":\"" + SfMe + "\",\"mine\":true,\"public\":" + B(placesKind ? placesPub : pub) + ",\"items\":"
                        + (placesKind ? "[" + upload + "]" : MineItems()) + "}");
                if (method == "GET" && p == "/api/regulars/user/" + RgOther)
                    return R(200, "{\"ok\":true,\"user_id\":\"" + RgOther + "\",\"username\":\"" + RgOtherName + "\",\"mine\":false,\"public\":true,\"items\":"
                        + (placesKind ? otherPlaces : otherRegulars) + "}");
                if (method == "GET" && p == "/api/regulars/user/" + RgPrivate) return R(403, "{\"ok\":false,\"error\":\"private\"}");
                return R(404, "{\"ok\":false,\"error\":\"not_found\",\"message\":\"시험 서버에 없는 주소예요\"}");   // 가게 요약 등 — 진짜 서버로 가지 않게
            }

            // ── 도우미 ──
            int Calls(string s) { int n = 0; foreach (var c in R0926ShopApi.EditorCalls) if (c == s || c.StartsWith(s + "?")) n++; return n; }
            bool WinOpen() { var d = DoubleTap3D.Shown; return d != null && d.fullscreenCanvasGroup != null && d.fullscreenCanvasGroup.gameObject.activeSelf; }
            bool WinClosed() => DoubleTap3D.Shown == null;
            void OpenData(object d) { host = R0926PlaceInfo.Host(); if (host != null && host.IsReady && R0926PlaceInfo.Fill(host, d)) host.OpenInfo(); else log.Add("  대리 정보 창을 못 열었음"); }
            void OpenMore() { if (Active(MoreBtn)) Click(MoreBtn); else log.Add("  ⋯ 버튼 없음"); }
            bool TileOn() => win != null && win.regularTile != null && win.regularTile.gameObject.activeInHierarchy;
            void TapTile() { var b = win.regularTile.GetComponent<Button>(); if (b != null && TileOn()) b.onClick.Invoke(); else log.Add("  「단골등록」 칸이 안 보임"); }
            void CloseMore() { if (win.moreSheet != null && win.moreSheet.gameObject.activeInHierarchy && win.moreCancel != null) win.moreCancel.onClick.Invoke(); }
            Rect World(RectTransform rt)
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            }
            T MapField<T>(string name) where T : class => map != null ? typeof(R0926FriendsMap).GetField(name, F)?.GetValue(map) as T : null;
            T ViewField<T>(string name) where T : class => view != null ? typeof(R0926RegularView).GetField(name, F)?.GetValue(view) as T : null;
            double Zoom() => map != null ? (double)typeof(R0926FriendsMap).GetField("zoom", F).GetValue(map) : 0;
            List<Transform> Under(Transform parent, string prefix)
            {
                var l = new List<Transform>();
                if (parent != null) foreach (Transform t in parent) if (t.gameObject.activeSelf && t.name.StartsWith(prefix)) l.Add(t);
                return l;
            }
            List<Transform> RegPins() => Under(MapField<RectTransform>("pinLayer"), "Reg_");
            List<Transform> MapRows(string prefix) => Under(MapField<RectTransform>("listContent"), prefix);
            string Names(List<Transform> l) => l.Count == 0 ? "-" : string.Join(" ", l.ConvertAll(t => t.name));
            Transform Pin(string key) { foreach (var t in RegPins()) if (t.name == "Reg_" + key) return t; return null; }
            Transform MapRow(string key) { foreach (var t in MapRows("RegRow_")) if (t.name == "RegRow_" + key) return t; return null; }
            bool PinPhoto(string key)
            {
                var pin = Pin(key);
                var ph = pin != null ? pin.Find("Ring/Face/Photo")?.GetComponent<RawImage>() : null;
                return ph != null && ph.enabled && ph.texture != null;
            }
            string SummaryText()
            {
                var pr = Object.FindAnyObjectByType<R0926PlaceRows>();
                var t = pr != null ? typeof(R0926PlaceRows).GetField("summaryText", F)?.GetValue(pr) as Text : null;
                return t != null ? t.text : "";
            }
            string SheetTitle()
            {
                var h = Find("ListPanel/Sheet0926/Header0926");
                var t = h != null ? h.Find("Title")?.GetComponent<Text>() : null;
                var c = h != null ? h.Find("Count0926")?.GetComponent<Text>() : null;
                return (t != null ? t.text : "-") + " " + (c != null ? c.text : "-");
            }
            string StatText(string path)
            {
                var c = Find(path);
                var t = c != null ? c.Find("Text")?.GetComponent<Text>() : null;
                return t != null ? t.text : "";
            }
            bool StatIs(string path, string num, string word) { string t = StatText(path); return t.Contains("<b>" + num + "</b>") && t.Contains(word); }
            string ChildText(Transform row, string child)
            {
                var t = row != null ? row.Find(child)?.GetComponent<Text>() : null;
                return t != null ? t.text : "";
            }
            bool MapHidden(string field) { var g = MapField<GameObject>(field); return g == null || !g.activeInHierarchy; }
            string SwitchName()
            {
                var sw = Find(RgBack + "/Public0926/Switch");
                var img = sw != null ? sw.GetComponent<Image>() : null;
                return img != null && img.sprite != null ? img.sprite.name : "-";
            }
            void CloseProfile() { if (Active("FullProfilePanel")) Click("FullProfilePanel/DockMirror0926/ProfileToggle0926"); }
            void Tap(Transform t, string what)
            {
                var b = t != null ? t.GetComponent<Button>() : null;
                if (b != null) b.onClick.Invoke(); else log.Add("  누를 것 없음 — " + what);
            }

            // ── 준비 ──
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                rgRun = true;
                R0926ShopApi.EditorFake = Fake;
                R0926ShopApi.EditorCalls.Clear();
                R0926Web.EditorQuiet = true;
                ProfileManager.EditorBase = FollowManager.EditorBase = R0926FriendsMap.EditorBase = NmDeadStub;
                R0926Nearby.EditorBase = R0926HuntApi.EditorBase = MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ProfileManager.Instance?.EditorForgetMine();
                ProfileManager.EditorProfile = id => id == RgOther ? new ProfileData { id = RgOther, username = RgOtherName }
                                                  : id == RgPrivate ? new ProfileData { id = RgPrivate, username = "비공개친구" } : null;
                win = R0926ShopWindow.I;
                host = R0926PlaceInfo.Host();
                map = Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include);
                var sheet = Find("ListPanel/Sheet0926");
                view = sheet != null ? sheet.GetComponent<R0926RegularView>() : null;
            });
            Sleep(0.8f);
            Wait(() => host != null && host.IsReady, 10f, "대리 정보 창 준비");
            Check(() =>
            {
                var rg = R0926Regulars.I;
                var pinTpl = MapField<GameObject>("regularPinTemplate");
                log.Add($"  단골가게 관리 {(rg != null ? "있음" : "없음")} · 칸 {(win != null && win.regularTile != null ? "있음" : "없음")} · 보기 모양 {(view != null ? "있음" : "없음")} · 핀 틀 {(pinTpl != null ? "있음" : "없음")}"
                    + $" · 숫자 칸 등록장소 {(Find(RgPlaces) != null ? "있음" : "없음")} · 단골가게 {(Find(RgRegular) != null ? "있음" : "없음")} · 예전 줄 {(Find(RgRow) != null ? "남음" : "없음")} · 돌아가기 줄 {(Find(RgBack) != null ? "있음" : "없음")}");
                return rg != null && rg.listPanel != null && rg.modes != null && rg.rows != null && win != null && win.regularTile != null && win.regularText != null && win.regularIcon != null
                    && win.regularOffSprite != null && win.regularOnSprite != null && view != null && pinTpl != null && Find(RgPlaces) != null && Find(RgRegular) != null && Find(RgRow) == null && Find(RgBack) != null
                    && ViewField<GameObject>("slider") != null && ViewField<CanvasGroup>("filters") != null && ViewField<RectTransform>("summary") != null;
            }, "장면에 단골가게 부품이 붙어 있다 (칸 · 핀 틀 · 돌아가기 줄 · 프로필 숫자 칸 등록장소 · 단골가게 · 목록 시트 연결 · 예전 줄 없음)");

            // ── 1) 로그인 전 — 칸은 보이고, 누르면 로그인 안내 (서버에 보내지 않는다) ──
            Do(() => { startedOut = !R0926ShopApi.LoggedIn; if (startedOut) OpenData(store); else log.Add("  편집기에 로그인이 남아 있어 로그인 전 확인은 건너뜀"); });
            Wait(() => !startedOut || WinOpen(), 5f, "로그인 전: 가게 창");
            Sleep(0.8f);
            Do(() => { if (startedOut) OpenMore(); });
            Wait(() => !startedOut || TileOn(), 3f, "로그인 전: 「단골등록」 칸");
            Sleep(0.5f);
            Do(() => { if (startedOut) TapTile(); });
            Sleep(0.8f);
            Check(() =>
            {
                if (!startedOut) return true;
                bool prompt = Active("LoginPromptPanel");
                log.Add($"  로그인 전 「단골등록」: 로그인 안내 {(prompt ? "뜸" : "없음")} · 등록 부름 {Calls("POST /api/regulars/add")}번");
                return prompt && Calls("POST /api/regulars/add") == 0;
            }, "로그인 전에 「단골등록」을 누르면 로그인 안내 — 서버에 보내지 않는다");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Sleep(0.8f);
            Do(() => { CloseMore(); if (WinOpen()) DoubleTap3D.CloseShown(); });
            Wait(WinClosed, 5f, "창 닫힘");
            Sleep(0.4f);

            // ── 2) 로그인 — 내 단골가게를 받는다 ──
            Do(() => { SfLogin(true); R0926ShopApi.EditorCalls.Clear(); });
            Wait(() => R0926Regulars.MineLoaded, 5f, "내 단골가게 목록 받음");
            Check(() => Calls("GET /api/regulars") >= 1 && R0926Regulars.Mine.Count == 0 && !R0926Regulars.Public, "로그인하면 내 단골가게를 받는다 (GET /api/regulars) — 처음엔 0곳 · 공개 꺼짐");

            // ── 3) 가게(st_) — 맨 왼쪽 「단골등록」 → 누르면 시트가 그대로인 채 「등록해제」 · 빨간 하트 (12-05) ──
            Do(() => OpenData(store));
            Wait(WinOpen, 5f, "가게 창 열림");
            Sleep(1.0f);
            Do(OpenMore);
            Wait(TileOn, 3f, "⋯ 시트 「단골등록」 칸");
            Sleep(0.6f);
            Shot("regulars_more_off");
            Check(() =>
            {
                log.Add($"  칸 「{win.regularText.text}」 · 그림 {(win.regularIcon.sprite != null ? win.regularIcon.sprite.name : "-")}");
                bool white = win.regularIcon.color.r > 0.9f && win.regularIcon.color.g > 0.9f && win.regularIcon.color.b > 0.9f;
                return win.regularText.text == "단골등록" && win.regularIcon.sprite == win.regularOffSprite && white && MoreTilesOk(win, true, true);
            }, "가게(st_) ⋯ 시트 — 맨 왼쪽 「단골등록」 (흰 선 하트) · 「가게등록」 · … 여섯 칸 한 줄 같은 폭 · 글자 모두 흰색");
            Do(TapTile);
            Wait(() => R0926Regulars.Has(RgSt) && R0926Regulars.Mine.Count == 1, 3f, "가게 등록됨 (서버 대답까지)");
            Sleep(0.8f);
            Shot("regulars_more_on");
            Check(() =>
            {
                bool sheetOn = win.moreSheet != null && win.moreSheet.gameObject.activeInHierarchy;
                bool toast = PsToast("단골가게로 등록했어요");
                var c = win.regularIcon.color;
                bool red = c.r > 0.9f && c.g < 0.4f && c.b < 0.5f;
                log.Add($"  등록 부름 {Calls("POST /api/regulars/add")}번 · 보낸 것 {lastAdd} · 시트 {(sheetOn ? "그대로" : "닫힘")} · 안내 {(toast ? "뜸" : "없음")} · 칸 「{win.regularText.text}」 · 하트 {ColorUtility.ToHtmlStringRGB(c)} · 내 단골가게 {R0926Regulars.Mine.Count}곳 · 단골 수 {R0926RegularCounts.Get(RgSt)}");
                return Calls("POST /api/regulars/add") == 1 && lastAdd != null && lastAdd.Contains(RgSt) && !lastAdd.Contains("\"data\"") && sheetOn && !toast
                    && win.regularText.text == "등록해제" && win.regularIcon.sprite == win.regularOnSprite && red && MoreTilesOk(win, true, true)
                    && R0926Regulars.Mine.Count == 1 && R0926RegularCounts.Get(RgSt) == 5 && WinOpen();
            }, "「단골등록」 → 시트는 그대로 · 그 자리에서 「등록해제」 · 하트만 빨갛게 채워짐 · 알림 없음 · 서버에 등록 (가게는 열쇠만) · 단골 수 4 → 5");
            Do(CloseMore);
            Sleep(0.6f);
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "가게 창 닫힘");
            Sleep(0.4f);

            // ── 4) 남이 올린 장소 — 「가게등록」 자리에 「단골등록」 · 내가 올린 장소 — 없음 ──
            Do(() => OpenData(placeOther));
            Wait(WinOpen, 5f, "남이 올린 장소 창");
            Sleep(0.8f);
            Do(OpenMore);
            Wait(TileOn, 3f, "남이 올린 장소의 「단골등록」 칸");
            Sleep(0.6f);
            Shot("regulars_more_place");
            Check(() => win.regularText.text == "단골등록" && MoreTilesOk(win, false, true), "남이 올린 장소 — 「가게등록」 자리에 「단골등록」 (다섯 칸 · 맨 왼쪽)");
            Do(TapTile);
            Wait(() => R0926Regulars.Has(RgPlOther) && R0926Regulars.Mine.Count == 2, 3f, "장소 등록됨 (서버 대답까지)");
            Sleep(0.6f);
            Do(CloseMore);
            Sleep(0.5f);
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "장소 창 닫힘");
            Sleep(0.4f);
            Do(() => OpenData(placeMine));
            Wait(WinOpen, 5f, "내가 올린 장소 창");
            Sleep(0.8f);
            Do(OpenMore);
            Sleep(1.0f);
            Check(() =>
            {
                bool owner = win.ownerTile != null && win.ownerTile.gameObject.activeInHierarchy;
                log.Add($"  내가 올린 장소: 「단골등록」 {(TileOn() ? "「" + win.regularText.text + "」" : "없음")} · 「가게등록」 {(owner ? "보임" : "없음")}");
                return TileOn() && win.regularText.text == "단골등록" && owner && MoreTilesOk(win, true, true, false);
            }, "내가 올린 장소 — 맨 왼쪽 「단골등록」 · 「가게등록」 · 「신고」 없음 (12-05 대표님 「올린 사람도 '단골등록' 이 가능하도록」)");
            Do(CloseMore);
            Sleep(0.6f);
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "내 장소 창 닫힘");
            Sleep(0.4f);
            // 관광공사 장소 — 서버에 없는 곳이라 창에 뜬 자료를 같이 보낸다 (창은 관광공사 서버를 불러서 열지 않고 등록만)
            Do(() => R0926Regulars.I.Toggle(new R0926RegularPlace { key = RgTour, kind = "tour", name = tour.title, lat = tour.mapy, lon = tour.mapx, data = tour }));
            Wait(() => R0926Regulars.Has(RgTour) && R0926Regulars.Mine.Count == 3, 3f, "관광 장소 등록됨 (서버 대답까지)");
            Check(() =>
            {
                log.Add("  관광 장소 보낸 것: " + (lastAdd != null && lastAdd.Length > 140 ? lastAdd.Substring(0, 140) + "…" : lastAdd));
                return lastAdd != null && lastAdd.Contains("\"data\"") && lastAdd.Contains("\"contentid\":\"990077\"") && lastAdd.Contains("\"mapy\"") && R0926Regulars.Mine.Count == 3;
            }, "관광공사 장소는 창에 뜬 자료(이름 · 자리 · 사진 주소)를 같이 보낸다 · 내 단골가게 3곳");
            Sleep(2.6f);   // 안내가 사라질 때까지

            // ── 5) 내 프로필 숫자 줄 — 팔로잉 · 팔로워 · 등록장소 · 단골가게 · 보물찾기 (12-05) ──
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active("FullProfilePanel"), 4f, "내 프로필 열림");
            Wait(() => StatIs(RgPlaces, "1", "등록장소") && StatIs(RgRegular, "3", "단골가게"), 4f, "프로필 숫자 칸 「등록장소 1」 · 「단골가게 3」");
            Sleep(0.8f);
            Shot("regulars_profile_mine");
            Check(() =>
            {
                var stats = Find(RgStats) as RectTransform;
                if (stats == null) { log.Add("  숫자 줄 없음"); return false; }
                Canvas.ForceUpdateCanvases();
                var names = new[] { "FollowingBtn", "FollowersBtn", "PlacesStat0926", "RegularStat0926", "HuntStat0926" };
                var rects = new List<Rect>();
                var order = new List<string>();
                foreach (Transform c in stats) if (c.gameObject.activeInHierarchy) order.Add(c.name);
                foreach (var n in names) { var c = stats.Find(n) as RectTransform; if (c != null && c.gameObject.activeInHierarchy) rects.Add(World(c)); }
                var card = World((RectTransform)stats.GetComponentInParent<R0926ProfileLayout>().transform);
                bool five = rects.Count == 5 && string.Join(",", order) == string.Join(",", names), line = true, apart = true, same = true, inside = true;
                for (int i = 0; i < rects.Count; i++)
                {
                    if (Mathf.Abs(rects[i].center.y - rects[0].center.y) > 1f) line = false;
                    if (Mathf.Abs(rects[i].width - rects[0].width) > 1f) same = false;
                    if (i > 0 && rects[i].xMin < rects[i - 1].xMax - 1f) apart = false;
                    if (rects[i].xMin < card.xMin || rects[i].xMax > card.xMax) inside = false;
                }
                var huntMain = Find(RgStats + "/HuntStat0926/Main")?.GetComponent<Text>();
                bool huntOk = huntMain != null && huntMain.text.Contains("보물찾기") && !huntMain.text.Contains("주최");
                log.Add($"  칸 차례 {string.Join(" · ", order)} · 한 줄 {(line ? "예" : "아니오")} · 같은 폭 {(same ? "예" : "아니오")} · 겹침 {(apart ? "없음" : "있음")} · 카드 안 {(inside ? "예" : "아니오")} · 보물찾기 칸 {(huntOk ? "「보물찾기」" : huntMain != null ? huntMain.text : "-")}");
                return five && line && same && apart && inside && huntOk && Find(RgRow) == null;
            }, "내 프로필 숫자 줄 — 팔로잉 · 팔로워 · 등록장소 1 · 단골가게 3 · 보물찾기 다섯 칸이 한 줄에 같은 폭 · 겹치지 않음 · 카드 안 (예전 「단골가게 N곳 ›」 줄 없음)");

            // ── 5b) 「등록장소」 → 「나의 등록장소」 — 올린 장소만 · 등록장소 공개 스위치 따로 · 핀 → 정보 창 ──
            Do(() => { R0926ShopApi.EditorCalls.Clear(); Click(RgPlaces); });
            Wait(() => R0926Regulars.Viewing && R0926Regulars.ViewPlaces && Active("ListPanel") && !Active("FullProfilePanel"), 5f, "나의 등록장소 보기");
            Wait(() => Active(RgBack + "/Public0926") && ListRows().Count == 1, 4f, "돌아가기 줄 · 공개 스위치 · 목록 1줄");
            Sleep(1.0f);
            Shot("regulars_places_mine");
            Check(() =>
            {
                var label = Find(RgBack)?.Find("Label")?.GetComponent<Text>();
                log.Add($"  창 제목 「{SheetTitle()}」 · 줄 「{(label != null ? label.text : "-")}」 · 스위치 {SwitchName()} · 목록 {ListRows().Count}줄 · 부름 {Calls("GET /api/regulars/user/" + SfMe + "?kind=places")}번");
                var box = Find(RgBack + "/Public0926");
                bool switchOnly = box != null && box.GetComponent<Button>() == null && box.GetComponent<R0926ClickSink>() != null
                    && box.Find("Switch")?.GetComponent<Button>() != null;
                log.Add($"  스위치만 버튼 {(switchOnly ? "예" : "아니오")} (칸 전체 버튼 없음 · 칸은 누름을 받아 버림)");
                return label != null && label.text == "나의 등록장소" && SheetTitle() == "등록장소 1" && SwitchName() == "r0926_sw_off" && ListRows().Count == 1
                    && Calls("GET /api/regulars/user/" + SfMe + "?kind=places") == 1 && switchOnly;
            }, "「나의 등록장소」 — 내가 올린 장소만 1줄 · 창 제목 「등록장소 1」 · 등록장소 공개 스위치(꺼짐) · 스위치만 버튼(12-06)");
            Do(() => Click(RgBack + "/Public0926/Switch"));
            Wait(() => placesPub, 3f, "등록장소 공개 켜짐");
            Sleep(0.6f);
            Check(() =>
            {
                bool toast = PsToast("팔로워가 내 등록장소를 볼 수 있어요");
                log.Add($"  보낸 것 {lastPublic} · 스위치 {SwitchName()} · 단골가게 공개 {(pub ? "켜짐" : "꺼짐")} · 안내 {(toast ? "뜸" : "없음")}");
                return placesPub && !pub && lastPublic != null && lastPublic.Contains("\"what\":\"places\"") && SwitchName() == "r0926_sw_on" && toast;
            }, "등록장소 공개 스위치 — 서버에 what:places 로 · 단골가게 공개는 그대로 꺼짐 · 「팔로워가 내 등록장소를 볼 수 있어요」");
            Do(() => Modes()?.Show(1));
            Wait(() => map != null && map.RegularFocus && Pin(RgPlMine) != null, 5f, "지도에 등록장소 핀");
            Sleep(1.0f);
            Do(() => Tap(Pin(RgPlMine), "내 장소 핀"));
            Wait(WinOpen, 5f, "핀으로 정보 창 열림");
            Sleep(1.0f);
            Shot("regulars_pin_detail");
            Check(() =>
            {
                var d = DoubleTap3D.Shown;
                var place = d != null && DataManager.Instance != null ? DataManager.Instance.PlaceOf(d) : null;
                log.Add($"  핀으로 연 창: {(place != null ? place.name + " #" + place.id : "-")} · 보기 {(R0926Regulars.Viewing ? "그대로" : "끝남")}");
                return WinOpen() && place != null && place.id == placeMine.id && R0926Regulars.Viewing;
            }, "등록장소 핀을 누르면 그 장소의 정보 창 (두 번 누른 것과 같은 창 · 보기는 그대로)");
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "정보 창 닫힘");
            Sleep(0.8f);
            Do(() => Modes()?.Show(0));
            Sleep(0.8f);
            Do(() => Click(RgBack));
            Wait(() => Active("FullProfilePanel") && !R0926Regulars.Viewing, 5f, "돌아가기 — 내 프로필");
            Sleep(0.8f);

            // ── 6) 「단골가게」 → 「나의 단골가게」 목록 (단골로 등록한 곳만) ──
            Do(() => { R0926ShopApi.EditorCalls.Clear(); Click(RgRegular); });
            Wait(() => R0926Regulars.Viewing && Active("ListPanel"), 4f, "단골가게 보기 시작 · 목록 시트 열림");
            Wait(() => !Active("FullProfilePanel"), 4f, "프로필 닫힘");
            Wait(() => Active(RgBack + "/Public0926") && ListRows().Count == 3, 4f, "돌아가기 줄 · 공개 스위치 · 목록 3줄");
            Sleep(1.0f);
            Shot("regulars_list_mine");
            Check(() =>
            {
                var back = Find(RgBack) as RectTransform;
                var label = back != null ? back.Find("Label")?.GetComponent<Text>() : null;
                var box = back != null ? back.Find("Public0926") as RectTransform : null;
                var slider = ViewField<GameObject>("slider");
                var filters = ViewField<CanvasGroup>("filters");
                var summary = ViewField<RectTransform>("summary");
                if (back == null || label == null || box == null || slider == null || filters == null || summary == null) { log.Add("  돌아가기 줄 부품 없음"); return false; }
                Canvas.ForceUpdateCanvases();
                var rows = ListRows();
                float backBottom = World(back).yMin, rowsTop = float.NegativeInfinity;
                foreach (var r in rows) rowsTop = Mathf.Max(rowsTop, World((RectTransform)r).yMax);
                bool apart = World(label.rectTransform).xMax <= World(box).xMin + 1f;
                bool stacked = World(summary).yMax <= backBottom + 1f && rowsTop <= World(summary).yMin + 1f;
                log.Add($"  창 제목 「{SheetTitle()}」 · 줄 「{label.text}」 · 스위치 {(box.gameObject.activeInHierarchy ? SwitchName() : "없음")} · 슬라이더 {(slider.activeSelf ? "보임" : "숨김")} · 칩 {filters.alpha:0.00} · 목록 {rows.Count}줄 · 요약 「{SummaryText()}」"
                    + $" · 쪽 {Modes()?.Current} · 제목과 스위치 {(apart ? "안 겹침" : "겹침")} · 줄 → 요약 → 목록 {(stacked ? "차례대로" : "겹침")} · 목록 부름 {Calls("GET /api/regulars/user/" + SfMe)}번");
                return view.Focus && back.gameObject.activeInHierarchy && label.text == "나의 단골가게" && box.gameObject.activeInHierarchy && SwitchName() == "r0926_sw_off"
                    && !slider.activeSelf && filters.alpha < 0.01f && !filters.blocksRaycasts && rows.Count == 3 && SheetTitle() == "단골가게 3" && SummaryText() == "가까운 순" && Modes()?.Current == 0
                    && apart && stacked && Calls("GET /api/regulars/user/" + SfMe) == 1;
            }, "「나의 단골가게」 — 돌아가기 줄 + 「팔로워에게 공개」(꺼짐) · 거리 슬라이더 · 종류 칩 숨김 · 창 제목 「단골가게 3」 · 목록 3줄(올린 장소는 등록장소 쪽) · 요약 「가까운 순」 · 서로 겹치지 않음");

            // 공개 스위치 — 안내 알약이 보이는 동안 자리·크기가 한 프레임도 바뀌지 않아야 한다 (12-05 「알림푸시가 덜덜 떨면서 발생하거든?」)
            var tqMoves = new List<string>();
            int tqFrames = 0;
            float tqEnd = -1f;
            Vector3[] tqPrev = null;
            Do(() => { tqMoves.Clear(); tqFrames = 0; tqEnd = -1f; tqPrev = null; });
            Do(() => Click(RgBack + "/Public0926/Switch"));
            Wait(() =>
            {
                if (tqEnd < 0f) tqEnd = Time.unscaledTime + 1.6f;
                var tm = ToastManager.Instance;
                var stack = tm != null ? tm.transform.Find("Stack") : null;
                if (stack != null)
                    foreach (Transform c in stack)
                    {
                        if (c.name != "Toast" || !c.gameObject.activeInHierarchy) continue;
                        var cg = c.GetComponent<CanvasGroup>();
                        var tx = c.Find("Text")?.GetComponent<Text>();
                        if (cg == null || cg.alpha < 0.02f || tx == null || !tx.text.Contains("팔로워가")) continue;
                        var w = new Vector3[4];
                        ((RectTransform)c).GetWorldCorners(w);
                        tqFrames++;
                        if (tqPrev != null && (Vector3.Distance(w[0], tqPrev[0]) > 0.5f || Vector3.Distance(w[2], tqPrev[2]) > 0.5f) && tqMoves.Count < 4)
                            tqMoves.Add($"{tqFrames}번째 프레임 {tqPrev[0]}~{tqPrev[2]} → {w[0]}~{w[2]}");
                        tqPrev = w;
                    }
                return Time.unscaledTime >= tqEnd;
            }, 4f, "안내 알약 1.6초 지켜보기");
            Check(() =>
            {
                log.Add($"  안내 알약 {tqFrames}프레임 · 움직임 {tqMoves.Count}번" + (tqMoves.Count > 0 ? " — " + string.Join(" / ", tqMoves) : ""));
                return tqFrames >= 10 && tqMoves.Count == 0;
            }, "공개 안내 알약 — 나타나는 동안 떨리지 않는다 (자리·크기 그대로)");
            Wait(() => R0926Regulars.Public, 3f, "공개 켜짐");
            Sleep(0.6f);
            Shot("regulars_list_public");
            Check(() =>
            {
                bool toast = PsToast("팔로워가 내 단골가게를 볼 수 있어요");
                log.Add($"  스위치 {SwitchName()} · 공개 부름 {Calls("POST /api/regulars/public")}번 · 안내 {(toast ? "뜸" : "없음")}");
                return SwitchName() == "r0926_sw_on" && Calls("POST /api/regulars/public") == 1 && toast && pub && lastPublic != null && lastPublic.Contains("\"what\":\"regulars\"");
            }, "「팔로워에게 공개」를 켜면 서버에 저장 · 스위치 켜짐 · 「팔로워가 내 단골가게를 볼 수 있어요」");

            // ── 7) 지도 — 그 목록만 · 사진 핀 · 「+N」 ──
            Do(() => Modes()?.Show(1));
            Wait(() => map != null && map.RegularFocus && RegPins().Count > 0, 5f, "지도에 단골가게 핀");
            Wait(() => PinPhoto(RgSt), 12f, "가게 핀 사진 받음");
            Sleep(1.0f);
            Shot("regulars_map_mine");
            Check(() =>
            {
                var pins = RegPins();
                var stPin = Pin(RgSt);
                var more = stPin != null ? stPin.Find("More") : null;
                string plus = more != null && more.gameObject.activeSelf ? more.GetComponentInChildren<Text>(true)?.text ?? "" : "";
                var hint = MapField<Text>("listHint");
                log.Add($"  핀 {pins.Count}: {Names(pins)} · 묶음 「{plus}」 · 사진 {(PinPhoto(RgSt) ? "올라감" : "없음")} · 줄 {Names(MapRows("RegRow_"))} · 제목 줄 {MapRows("RegularSection").Count} · 안내 「{(hint != null ? hint.text : "-")}」"
                    + $" · 가림막 {(MapHidden("dim") && MapHidden("consentCard") ? "없음" : "있음")}");
                return map.RegularFocus && pins.Count == 2 && stPin != null && Pin(RgTour) != null && Pin(RgPlMine) == null && plus == "+1" && PinPhoto(RgSt)
                    && MapRows("RegRow_").Count == 3 && MapRows("RegularSection").Count == 0 && MapHidden("dim") && MapHidden("consentCard")
                    && hint != null && hint.text.StartsWith("3곳");
            }, "지도 — 내 단골가게만: 분홍 테 핀 2개(가까운 두 곳은 「+1」로 묶음) · 가게 핀에 대표 사진 · 아래 줄 3개(올린 장소 없음) · 친구 지도 안내가 가리지 않음");

            // 줄 → 그 자리로 (지도만 옮긴다) · 줄 사진 → 정보 창 → 「등록해제」
            Do(() => { zoomBefore = Zoom(); Tap(MapRow(RgTour), "관광 장소 줄"); });
            Sleep(1.6f);
            Check(() =>
            {
                var row = MapRow(RgTour);
                var sel = row != null ? row.Find("Sel") : null;
                log.Add($"  줄을 누름: 확대 {zoomBefore:0.0} → {Zoom():0.0} · 고른 줄 표시 {(sel != null && sel.gameObject.activeSelf ? "켜짐" : "꺼짐")} · 창 {(WinOpen() ? "열림" : "없음")}");
                return Zoom() > zoomBefore * 1.5 && sel != null && sel.gameObject.activeSelf && !WinOpen() && Pin(RgTour) != null;
            }, "지도 아래 줄을 누르면 그 자리로 옮겨 확대만 (정보 창은 열지 않는다) · 고른 줄 표시");
            Shot("regulars_map_focus_row");
            Do(() => { var row = MapRow(RgSt); Tap(row != null ? row.Find("RegularIcon") : null, "가게 줄 사진"); });
            Wait(WinOpen, 5f, "줄 사진으로 가게 창 열림");
            Sleep(1.0f);
            Do(OpenMore);
            Wait(TileOn, 3f, "가게 창 ⋯ 시트");
            Sleep(0.5f);
            Check(() => win.regularText.text == "등록해제", "줄 사진으로 연 가게 창 — 칸은 「등록해제」");
            Do(() => { R0926ShopApi.EditorCalls.Clear(); TapTile(); });
            Wait(() => !R0926Regulars.Has(RgSt), 3f, "등록해제됨");
            Sleep(0.8f);
            Check(() =>
            {
                bool toast = PsToast("단골가게에서 뺐어요");
                bool sheetOn = win.moreSheet != null && win.moreSheet.gameObject.activeInHierarchy;
                int n = R0926Regulars.View != null && R0926Regulars.View.items != null ? R0926Regulars.View.items.Count : -1;
                log.Add($"  해제 부름 {Calls("POST /api/regulars/remove")}번 · 시트 {(sheetOn ? "그대로" : "닫힘")} · 칸 「{win.regularText.text}」 · 안내 {(toast ? "뜸" : "없음")} · 내 단골가게 {R0926Regulars.Mine.Count}곳 · 보는 목록 {n}곳 (다시 받음 {Calls("GET /api/regulars/user/" + SfMe)}번) · 단골 수 {R0926RegularCounts.Get(RgSt)}");
                return Calls("POST /api/regulars/remove") == 1 && !toast && sheetOn && win.regularText.text == "단골등록" && win.regularIcon.sprite == win.regularOffSprite
                    && R0926Regulars.Mine.Count == 2 && n == 2 && Calls("GET /api/regulars/user/" + SfMe) == 1 && R0926RegularCounts.Get(RgSt) == 4;
            }, "「등록해제」 → 시트는 그대로 · 그 자리에서 「단골등록」 · 흰 선 하트 (알림 없음) · 서버에서 빼고 단골 수 5 → 4 · 보던 「나의 단골가게」도 새로 받아 2곳");
            Do(CloseMore);
            Sleep(0.4f);
            Do(() => DoubleTap3D.CloseShown());
            Wait(WinClosed, 5f, "가게 창 닫힘");
            Sleep(1.0f);
            Check(() =>
            {
                log.Add($"  해제 뒤 지도: 핀 {Names(RegPins())} · 줄 {Names(MapRows("RegRow_"))}");
                return MapRows("RegRow_").Count == 2 && MapRow(RgSt) == null && Pin(RgSt) == null;
            }, "해제한 가게는 지도 핀 · 줄에서 바로 빠진다");

            // ── 8) 돌아가기 줄 → 내 프로필 (보기 끝) ──
            Do(() => Modes()?.Show(0));
            Sleep(1.0f);
            Do(() => Click(RgBack));
            Wait(() => Active("FullProfilePanel") && !R0926Regulars.Viewing, 5f, "돌아가기 — 내 프로필 · 보기 끝");
            Wait(() => StatIs(RgRegular, "2", "단골가게"), 4f, "프로필 숫자 칸 새로");
            Sleep(1.0f);
            Shot("regulars_back_profile");
            Check(() =>
            {
                log.Add($"  돌아온 프로필 칸 등록장소 「{StatText(RgPlaces).Replace("\n", " ")}」 · 단골가게 「{StatText(RgRegular).Replace("\n", " ")}」 · 목록 시트 {(Active("ListPanel") ? "열림" : "닫힘")} · 열린 창 {OpenPanels()}");
                return Active("FullProfilePanel") && !Active("ListPanel") && !R0926Regulars.Viewing && StatIs(RgRegular, "2", "단골가게") && StatIs(RgPlaces, "1", "등록장소");
            }, "「‹ 나의 단골가게」를 누르면 내 프로필로 (목록 시트는 닫힘 · 보기 끝) · 숫자 칸 단골가게 2 · 등록장소 1");
            Do(CloseProfile);
            Wait(() => !Active("FullProfilePanel"), 3f, "프로필 닫힘");
            Sleep(0.6f);
            Check(() => OpenPanels() == "-", "프로필을 닫으면 목록이 되살아나지 않는다 (메인 화면)");

            // ── 9) 평소 목록 · 평소 지도 — 돌아가기 줄 없음 · 내 단골가게는 지도에 그대로 ──
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(1.2f);
            Check(() =>
            {
                var slider = ViewField<GameObject>("slider");
                var filters = ViewField<CanvasGroup>("filters");
                log.Add($"  평소 목록: 돌아가기 줄 {(Active(RgBack) ? "보임" : "없음")} · 슬라이더 {(slider != null && slider.activeSelf ? "보임" : "숨김")} · 칩 {(filters != null ? filters.alpha : -1f):0.00} · 쪽 {Modes()?.Current} · 요약 「{SummaryText()}」");
                log.Add($"  평소 창 제목 「{SheetTitle()}」");
                return !view.Focus && !Active(RgBack) && slider != null && slider.activeSelf && filters != null && filters.alpha > 0.99f && filters.blocksRaycasts && !SummaryText().Contains("단골가게")
                    && SheetTitle().StartsWith("근처 장소 ");
            }, "보기가 끝난 뒤의 목록은 평소대로 (창 제목 「근처 장소 N」 · 돌아가기 줄 없음 · 거리 슬라이더 · 종류 칩 되살아남)");
            Do(() => Modes()?.Show(1));
            Sleep(1.2f);
            Do(() => { rgPreview = true; map.EditorPreview(true, 100f, 37.5665f, 126.978f); });   // 친구 지도 답(시험 친구 5명) — 서울을 100배로
            Sleep(1.5f);
            Shot("regulars_map_normal");
            Check(() =>
            {
                var head = MapRows("RegularSection");
                string title = head.Count > 0 ? head[0].GetComponentInChildren<Text>(true)?.text ?? "" : "";
                var rows = MapRows("RegRow_");
                var content = MapField<RectTransform>("listContent");
                int allRows = content != null ? content.childCount : 0;
                string sub = ChildText(MapRow(RgPlOther), "Sub");
                log.Add($"  평소 지도: 핀 {Names(RegPins())} · 제목 「{title}」 · 줄 {Names(rows)} · 줄 아래 글 「{sub}」 · 목록 줄 모두 {allRows} · 가림막 {(MapHidden("dim") ? "없음" : "있음")}");
                return !map.RegularFocus && title == "단골가게 2" && rows.Count == 2 && MapRow(RgPlOther) != null && MapRow(RgTour) != null && Pin(RgPlOther) != null && Pin(RgPlMine) == null
                    && !sub.Contains("직접 올린 장소") && MapHidden("dim") && allRows > 3;
            }, "평소 지도 — 친구 줄 아래 「단골가게 2」 제목과 내가 등록한 두 곳 · 화면 안의 핀 (올린 장소는 등록한 곳이 아니라 없음)");
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            Wait(() => !Active("ListPanel"), 3f, "목록 닫힘");
            Sleep(0.6f);

            // ── 10) 남의 프로필 — 볼 수 있을 때만 줄 · 「ㅇㅇㅇ님의 단골가게」 ──
            Do(() => ProfileManager.Instance.ShowProfile(RgOther));
            Wait(() => Active("FullProfilePanel") && StatIs(RgRegular, "1", "단골가게") && StatIs(RgPlaces, "1", "등록장소"), 5f, "친구 프로필 숫자 칸");
            Sleep(0.8f);
            Shot("regulars_profile_other");
            Check(() => StatIs(RgRegular, "1", "단골가게") && StatIs(RgPlaces, "1", "등록장소"), "남의 프로필 — 공개한 목록은 숫자 (등록장소 1 · 단골가게 1)");
            Do(() => { R0926ShopApi.EditorCalls.Clear(); Click(RgRegular); });
            Wait(() => R0926Regulars.Viewing && Active("ListPanel") && ListRows().Count == 1, 5f, "친구의 단골가게 목록");
            Wait(() => !Active("FullProfilePanel"), 4f, "친구 프로필 닫힘");
            Sleep(1.0f);
            Shot("regulars_list_other");
            Check(() =>
            {
                var back = Find(RgBack);
                var label = back != null ? back.Find("Label")?.GetComponent<Text>() : null;
                log.Add($"  창 제목 「{SheetTitle()}」 · 줄 「{(label != null ? label.text : "-")}」 · 스위치 {(Active(RgBack + "/Public0926") ? "보임" : "없음")} · 목록 {ListRows().Count}줄 · 요약 「{SummaryText()}」 · 쪽 {Modes()?.Current}");
                return view.Focus && label != null && label.text == RgOtherName + "님의 단골가게" && !Active(RgBack + "/Public0926") && ListRows().Count == 1 && SheetTitle() == "단골가게 1" && Modes()?.Current == 0;
            }, "「단골친구님의 단골가게」 — 공개 스위치 없음 · 단골가게만 1줄 · 목록 쪽에서 시작 (보던 지도 쪽이 아니라)");
            Do(() => Modes()?.Show(1));
            Sleep(2.0f);
            Shot("regulars_map_other");
            Check(() =>
            {
                log.Add($"  친구 목록의 지도: 핀 {Names(RegPins())} · 줄 {Names(MapRows("RegRow_"))} · 제목 줄 {MapRows("RegularSection").Count}");
                return map.RegularFocus && RegPins().Count == 1 && Pin("pl_990031") == null && Pin("st_t_o1") != null && Pin(RgPlOther) == null && Pin(RgTour) == null
                    && MapRows("RegRow_").Count == 1 && MapRows("RegularSection").Count == 0 && MapHidden("dim");
            }, "친구의 단골가게를 보는 동안 지도에는 그 목록만 (내 단골가게 · 친구 핀 줄 없음)");
            // 시트를 닫으면 보기도 끝난다
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            Wait(() => !Active("ListPanel") && !R0926Regulars.Viewing, 4f, "시트를 닫으면 보기 끝");
            Sleep(0.6f);
            Check(() => !R0926Regulars.Viewing && OpenPanels() == "-" && Modes()?.Current == 1, "목록 시트를 닫으면 단골가게 보기도 끝난다 (프로필이 되살아나지 않음 · 다음에 열면 보던 지도 쪽)");
            // 다시 들어가 돌아가기 줄 → 그 사람 프로필
            Do(() => ProfileManager.Instance.ShowProfile(RgOther));
            Wait(() => Active("FullProfilePanel") && StatIs(RgPlaces, "1", "등록장소"), 5f, "친구 프로필 다시");
            Sleep(0.6f);
            Do(() => Click(RgPlaces));
            Wait(() => R0926Regulars.Viewing && R0926Regulars.ViewPlaces && Active("ListPanel") && !Active("FullProfilePanel") && ListRows().Count == 1, 5f, "친구의 등록장소");
            Sleep(1.0f);
            Shot("regulars_places_other");
            Check(() =>
            {
                var label = Find(RgBack)?.Find("Label")?.GetComponent<Text>();
                return label != null && label.text == RgOtherName + "님의 등록장소" && !Active(RgBack + "/Public0926") && SheetTitle() == "등록장소 1";
            }, "「단골친구님의 등록장소」 — 그 사람이 올린 장소만 · 공개 스위치 없음");
            Sleep(1.0f);
            Do(() => Click(RgBack));
            Wait(() => Active("FullProfilePanel") && !R0926Regulars.Viewing, 5f, "돌아가기 — 친구 프로필");
            Sleep(0.8f);
            Check(() =>
            {
                var shown = ProfileManager.Instance.EditorShowing;
                log.Add($"  돌아온 프로필 {(shown != null ? shown.id : "-")} · 목록 시트 {(Active("ListPanel") ? "열림" : "닫힘")}");
                return shown != null && shown.id == RgOther && !Active("ListPanel") && !R0926Regulars.Viewing;
            }, "「‹ 단골친구님의 등록장소」를 누르면 그 사람 프로필로 돌아간다");
            Do(CloseProfile);
            Wait(() => !Active("FullProfilePanel"), 3f, "친구 프로필 닫힘");
            Sleep(0.6f);

            // ── 11) 공개하지 않은 회원 — 줄이 없고, 주소로 물어도 안내만 ──
            Do(() => ProfileManager.Instance.ShowProfile(RgPrivate));
            Wait(() => Active("FullProfilePanel"), 5f, "비공개 회원 프로필");
            Sleep(1.2f);
            Check(() => StatIs(RgRegular, "-", "단골가게") && StatIs(RgPlaces, "-", "등록장소"), "공개하지 않은 회원의 프로필 — 등록장소 · 단골가게 칸은 「-」");
            Do(() => Click(RgRegular));
            Sleep(0.6f);
            Check(() => PsToast("단골가게를 공개하지 않았어요") && !R0926Regulars.Viewing, "「-」 칸을 누르면 목록 대신 「단골가게를 공개하지 않았어요」");
            Do(() => R0926Regulars.I.Open(RgPrivate, "비공개친구"));
            Sleep(1.0f);
            Check(() =>
            {
                bool toast = PsToast("단골가게를 공개하지 않은 회원이에요");
                log.Add($"  비공개 회원 목록을 물음: 안내 {(toast ? "뜸" : "없음")} · 보기 {(R0926Regulars.Viewing ? "시작됨" : "없음")}");
                return toast && !R0926Regulars.Viewing && Active("FullProfilePanel") && !Active("ListPanel");
            }, "서버가 거절(403 private)하면 「단골가게를 공개하지 않은 회원이에요」 — 보던 화면 그대로");
            Do(CloseProfile);
            Wait(() => !Active("FullProfilePanel"), 3f, "프로필 닫힘");
            Sleep(0.5f);

            // ── 12) 로그아웃 — 앞 사람의 단골가게를 버린다 ──
            Do(() => SfLogin(false));
            Sleep(0.6f);
            Check(() =>
            {
                bool outNow = !R0926ShopApi.LoggedIn;
                log.Add($"  로그아웃 뒤: 로그인 {(outNow ? "아님" : "남아 있음(편집기 저장값)")} · 내 단골가게 {R0926Regulars.Mine.Count}곳 · 받음 {(R0926Regulars.MineLoaded ? "예" : "아니오")}");
                return !outNow || (R0926Regulars.Mine.Count == 0 && !R0926Regulars.Has(RgPlOther) && !R0926Regulars.MineLoaded && !R0926Regulars.Public);
            }, "로그아웃하면 앞 사람의 단골가게 · 공개 값을 버린다");

            Do(() => log.Add("  서버 부름 — 모두 시험 대답 (운영 서버에 쓴 것 0번)"));
            Do(RgFinish);
        }
    }
}
