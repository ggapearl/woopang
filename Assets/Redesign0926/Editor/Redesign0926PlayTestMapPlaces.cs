using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-04 지도 개선 2차 (mapplaces) — 대표님 「어 좋은데? 다 해」 (우팡_지도개선_제안_1204.html 의 4)
        //  · 칩 줄 — 친구 · 우팡 장소 · 가게 · 공공데이터 · 공공기관 · 교통 · 보물찾기 (처음엔 친구 · 우팡 장소 · 공공데이터 · 보물찾기)
        //  · 화면 범위의 장소를 /api/map/places 에서 — 지도가 멈춘 뒤 한 번 · 칩을 끄기만 하면 다시 묻지 않는다 · 넓게 보면 「더 확대하면 …」
        //  · 핀 — 칩 색 테 · 분류 그림 · 묶음 「+N」 → 확대 · 한 건물에 겹친 곳은 고르는 창 (네 곳씩 + 다음 곳 보기)
        //  · 핀 · 고르는 줄 → 「두 번 누른 창」 (AR 에 없어도)
        //  서버 대신 R0926FriendsMap.EditorPlacesGet · R0926PlaceLink.EditorGet (운영 서버에 묻지 않는다). 끝나면 칩 설정을 되돌린다
        private static bool mpRun, mpHadChips;
        private static int mpChipsWas, mpWindowWas = -1, mpCalls;
        private static string mpLastUrl;
        private static readonly List<string> mpUrls = new List<string>();
        private const double MpLat = 37.5665, MpLon = 126.9785;

        private static void MpFinish()
        {
            if (!mpRun) return;
            mpRun = false;
            R0926FriendsMap.EditorPlacesGet = null;
            R0926PlaceLink.EditorGet = null;
            if (mpHadChips) PlayerPrefs.SetInt("R0926Map.Chips", mpChipsWas); else PlayerPrefs.DeleteKey("R0926Map.Chips");
            var map = Application.isPlaying ? UnityEngine.Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include) : null;   // 플레이가 끝난 뒤엔 장면 원본을 건드리지 않는다
            if (map != null)
            {
                try { map.EditorSetChips(PlayerPrefs.GetInt("R0926Map.Chips", 75)); map.EditorPlacesReset(); }
                catch (Exception e) { log.Add("  칩 되돌림 실패 " + e.Message); }
            }
            if (mpWindowWas >= 0) R0926PeopleSettings.Window = mpWindowWas;
            mpWindowWas = -1;
            ProfileManager.EditorBase = null;
        }

        // 가짜 장소 — 서울시청 둘레
        private static readonly (string k, string id, string n, double la, double lo, string c, int pub, string t)[] MpItems =
        {
            ("pl", "9001", "우팡 시험 카페", 37.5672, 126.9772, "cafe", 0, ""),
            ("pl", "9004", "우팡 시험 빵집", 37.5672, 126.9776, "food", 0, ""),          // 9001 과 약 35m — 도시 배율에선 한 묶음, 끝까지 확대하면 나뉜다
            ("pl", "9002", "시청 민원실", 37.5652, 126.9748, "gov", 1, ""),               // 기관 자료 · 관공서 → 공공기관
            ("pl", "9003", "서울광장 화장실", 37.5661, 126.9810, "toilet", 1, ""),        // 기관 자료 · 화장실 → 공공데이터
            ("tour", "T77", "덕수궁 반려견 산책", 37.5640, 126.9752, "12", 0, ""),       // 관광공사 → 공공데이터
            ("st", "st_101", "시험빌딩 가게 1", 37.5684, 126.9812, "food", 0, ""),       // 한 건물 여섯 가게 (같은 자리)
            ("st", "st_102", "시험빌딩 가게 2", 37.5684, 126.9812, "cafe", 0, ""),
            ("st", "st_103", "시험빌딩 가게 3", 37.5684, 126.9812, "shop", 0, ""),
            ("st", "st_104", "시험빌딩 가게 4", 37.5684, 126.9812, "food", 0, ""),
            ("st", "st_105", "시험빌딩 가게 5", 37.5684, 126.9812, "food", 0, ""),
            ("st", "st_106", "시험빌딩 가게 6", 37.5684, 126.9812, "cafe", 0, ""),
            ("fac", "subway:시청", "시청", 37.5646, 126.9790, "", 0, "subway"),
        };

        private static double MpQ(string url, string key)
        {
            int i = url.IndexOf("&" + key + "=", StringComparison.Ordinal);
            if (i < 0) i = url.IndexOf("?" + key + "=", StringComparison.Ordinal);
            if (i < 0) return double.NaN;
            int a = i + key.Length + 2, b = url.IndexOf('&', a);
            return double.Parse(b < 0 ? url.Substring(a) : url.Substring(a, b - a), CultureInfo.InvariantCulture);
        }

        // 가짜 /api/map/places — 서버와 같은 넓이 기준 (가게 0.06 · 나머지 0.5)
        private static (long, string) MpGet(string url)
        {
            mpCalls++;
            mpLastUrl = url;
            mpUrls.Add(url);
            double s = MpQ(url, "s"), w = MpQ(url, "w"), n = MpQ(url, "n"), e = MpQ(url, "e");
            int ki = url.IndexOf("kinds=", StringComparison.Ordinal);
            var kinds = new List<string>(ki >= 0 ? url.Substring(ki + 6).Split('&')[0].Split(',') : new string[0]);
            double span = Math.Max(n - s, (e - w) * Math.Max(0.1, Math.Cos((s + n) / 2 * Math.PI / 180)));
            var items = new List<string>();
            var hidden = new List<string>();
            foreach (var k in kinds)
            {
                double lim = k == "st" ? 0.06 : 0.5;
                if (span > lim) { hidden.Add("\"" + k + "\":\"zoom_in\""); continue; }
                foreach (var x in MpItems)
                {
                    if (x.k != k || x.la < s || x.la > n || x.lo < w || x.lo > e) continue;
                    string it = "{\"k\":\"" + x.k + "\",\"id\":\"" + x.id + "\",\"n\":\"" + x.n + "\",\"la\":" + x.la.ToString("R", CultureInfo.InvariantCulture)
                                + ",\"lo\":" + x.lo.ToString("R", CultureInfo.InvariantCulture) + ",\"c\":\"" + x.c + "\"";
                    if (x.pub == 1) it += ",\"pub\":1";
                    if (x.t != "") it += ",\"t\":\"" + x.t + "\"";
                    if (x.k == "tour") it += ",\"svc\":\"pet\",\"ph\":\"\"";
                    items.Add(it + "}");
                }
            }
            return (200, "{\"status\":\"ok\",\"items\":[" + string.Join(",", items) + "],\"hidden\":{" + string.Join(",", hidden) + "}}");
        }

        // 가짜 장소 자료 — 핀을 눌러 여는 창
        private static (long, string) MpLinkGet(string url)
        {
            if (url.StartsWith(ApiConfig.LOCATIONS_DETAIL, StringComparison.Ordinal) && url.Contains("ids=9001"))
                return (200, "[{\"id\":9001,\"name\":\"우팡 시험 카페\",\"latitude\":37.5672,\"longitude\":126.9772,\"altitude\":0,\"category\":\"cafe\",\"model_type\":\"cube\",\"color\":\"#FF6F9C\",\"username\":\"시험\"}]");
            if (url.StartsWith(ApiConfig.STORES_NEAR, StringComparison.Ordinal))
                return (200, "{\"items\":[{\"id\":\"st_103\",\"name\":\"시험빌딩 가게 3\",\"lat\":37.5684,\"lon\":126.9812,\"addr\":\"서울 중구 시험로 1\",\"category\":\"shop\",\"upjong\":\"잡화\",\"floor\":\"1\",\"tel\":\"\",\"source\":\"test\"}]}");
            return (404, "");
        }

        private static void PlanMapPlaces()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            var T = typeof(R0926FriendsMap);
            R0926FriendsMap map = null;
            int callsBefore = 0;
            double zoomBefore = 0, Z1 = 6000;

            Func<RectTransform> layer = () => T.GetField("placeLayer", F)?.GetValue(map) as RectTransform;
            Func<string, Transform> pin = key =>
            {
                var l = layer();
                if (l == null) return null;
                foreach (Transform c in l) if (c.name == "Place_" + key && c.gameObject.activeSelf) return c;
                return null;
            };
            Func<Transform, string> more = t =>
            {
                var m = t != null ? t.Find("More") : null;
                return m != null && m.gameObject.activeSelf ? m.GetComponentInChildren<Text>(true)?.text ?? "?" : "";
            };
            Func<string> pinsText = () =>
            {
                var l = new List<string>();
                var ly = layer();
                if (ly != null) foreach (Transform c in ly) if (c.gameObject.activeSelf && c.name.StartsWith("Place_")) l.Add(c.name.Substring(6) + more(c));
                l.Sort(StringComparer.Ordinal);
                return string.Join(" ", l);
            };
            Func<string, bool> labelOn = key => pin(key)?.Find("Name")?.gameObject.activeSelf == true;
            Func<Transform> rail = () => map != null ? map.transform.Find("PlaceChips0926") : null;
            Func<int, Transform> chip = i => rail()?.Find("Content/MapChip" + i);
            Func<Transform> pick = () => map != null ? map.transform.Find("ClusterPick0926") : null;
            Func<bool> pickShown = () => pick() != null && pick().gameObject.activeSelf;
            Func<List<string>> pickIds = () =>
            {
                var l = new List<string>();
                var lst = pick()?.Find("List");
                if (lst != null) foreach (Transform c in lst) if (c.gameObject.activeSelf) l.Add(c.name);
                return l;
            };
            Func<string, Transform> pickRow = path =>   // 켜진 줄만 — 「다음 곳 보기」 직후엔 꺼진 옛 줄이 프레임 끝까지 남아 있다
            {
                var lst = pick()?.Find("List");
                if (lst == null) return null;
                string head = path.Contains("/") ? path.Substring(0, path.IndexOf('/')) : path, rest = path.Contains("/") ? path.Substring(path.IndexOf('/') + 1) : null;
                foreach (Transform c in lst) if (c.gameObject.activeSelf && c.name == head) return rest == null ? c : c.Find(rest);
                return null;
            };
            Func<string> pickTitle = () => pick()?.Find("Head/Title")?.GetComponent<Text>()?.text ?? "";
            Func<bool> consent = () => (T.GetField("consentCard", F)?.GetValue(map) as GameObject)?.activeSelf == true;
            Action refresh = () => T.GetMethod("Refresh", F).Invoke(map, null);
            Action<string> tap = key =>
            {
                var b = pin(key)?.GetComponent<Button>();
                if (b == null) { log.Add("  누를 핀 없음 " + key); return; }
                b.onClick.Invoke();
            };
            bool WinOpen() { var d = DoubleTap3D.Shown; return d != null && d.fullscreenCanvasGroup != null && d.fullscreenCanvasGroup.gameObject.activeSelf; }
            string ShownName() => DoubleTap3D.Shown != null ? DoubleTap3D.Shown.GetName() : "-";
            Color RingOf(string key) => pin(key)?.Find("Ring")?.GetComponent<Image>()?.color ?? Color.clear;
            bool Near(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f;
            string KindsOf(string url) { int i = url != null ? url.IndexOf("kinds=", StringComparison.Ordinal) : -1; return i < 0 ? "-" : url.Substring(i + 6); }
            string Fr(string id, double lat, double lon) =>
                "{\"user_id\":\"" + id + "\",\"username\":\"" + id + "\",\"avatar_url\":\"\",\"visibility_mode\":\"friends\",\"lat\":" + lat.ToString("R", CultureInfo.InvariantCulture)
                + ",\"lon\":" + lon.ToString("R", CultureInfo.InvariantCulture) + ",\"ago\":60,\"precise\":true}";
            string friends = "{\"status\":\"ok\",\"sharing\":true,\"mutual\":3,\"friends\":[" + Fr("mp_f", 37.5600, 126.9650) + "]}";

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Do(() =>
            {
                mpRun = true;
                mpHadChips = PlayerPrefs.HasKey("R0926Map.Chips");
                mpChipsWas = PlayerPrefs.GetInt("R0926Map.Chips", 75);
                PlayerPrefs.DeleteKey("R0926Map.Chips");
                mpWindowWas = R0926PeopleSettings.Window;
                R0926PeopleSettings.Window = 3;
                ProfileManager.EditorBase = "http://127.0.0.1:9";
                mpCalls = 0; mpUrls.Clear(); mpLastUrl = null;
                R0926FriendsMap.EditorPlacesGet = MpGet;
                R0926PlaceLink.EditorGet = MpLinkGet;
            });
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(1.0f);
            Do(() =>
            {
                map = UnityEngine.Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include);
                if (map == null) { log.Add("  지도 없음"); return; }
            });
            Do(() => Modes()?.Show(1));
            Sleep(0.8f);
            Do(() =>
            {
                if (map == null) return;
                map.EditorPlacesReset();
                map.EditorSetChips(PlayerPrefs.GetInt("R0926Map.Chips", 75));   // 저장한 것이 없으면 기본 (지도 탭이 열린 뒤에)
            });
            Do(() =>
            {
                if (map == null) return;
                mpCalls = 0; mpUrls.Clear();
                map.EditorTake(friends);
                Z1 = Math.Min(Z1, map.EditorMaxZoom * 0.5);
                map.EditorView(Z1, MpLat, MpLon);
            });
            Wait(() => mpCalls > 0 && !map.EditorPlaceBusy, 4f, "장소 받음");
            Sleep(0.4f);
            Shot("mapplaces_pins");

            // ── 1) 칩 줄 ──
            Check(() =>
            {
                var words = new List<string>();
                var bad = new List<string>();
                int mask = map.ChipMask;
                for (int i = 0; i < 7; i++)
                {
                    var c = chip(i);
                    string w = c?.Find("Label")?.GetComponent<Text>()?.text ?? "?";
                    words.Add(w + ((mask & (1 << i)) != 0 ? "(켜짐)" : ""));
                    if (c == null || c.GetComponent<Button>() == null || c.Find("Icon")?.GetComponent<Image>()?.sprite == null) bad.Add(w);
                }
                var r = rail() as RectTransform;
                var friendChip = map.transform.Find("Chip0926") as RectTransform;
                var search = map.transform.Find("Search0926") as RectTransform;
                Rect rr = r != null ? PsRect(r) : default, fc = friendChip != null ? PsRect(friendChip) : default, sb = search != null ? PsRect(search) : default;
                bool below = friendChip != null && friendChip.gameObject.activeInHierarchy ? rr.yMax <= fc.yMin + 0.5f : true;
                bool clearOfSearch = search == null || rr.xMax <= sb.xMin + 0.5f || rr.yMax <= sb.yMin + 0.5f;
                log.Add($"  칩 {string.Join(" · ", words)} · 그림 없는 칩 {bad.Count} · 친구 수 칩 {(below ? "아래" : "겹침")} · 돋보기 {(clearOfSearch ? "비켜 감" : "겹침")} · 줄 {(r != null && r.gameObject.activeInHierarchy ? "보임" : "숨김")}");
                return string.Join(",", words) == "친구(켜짐),우팡 장소(켜짐),가게,공공데이터(켜짐),공공기관,교통,보물찾기(켜짐)" && bad.Count == 0 && below && clearOfSearch
                       && r != null && r.gameObject.activeInHierarchy;
            }, "지도 위 칩 7개 — 친구 · 우팡 장소 · 가게 · 공공데이터 · 공공기관 · 교통 · 보물찾기 (처음엔 친구 · 우팡 장소 · 공공데이터 · 보물찾기) · 친구 수 칩 아래 · 돋보기와 안 겹침");

            // ── 2) 처음 받은 장소 · 핀 ──
            Check(() =>
            {
                log.Add($"  물은 횟수 {mpCalls} · 종류 {KindsOf(mpLastUrl)} · 장소 {map.EditorPlaceCount} · 핀 {pinsText()} · 배율 {map.EditorZoom:0} (끝 {map.EditorMaxZoom:0})");
                return mpCalls == 1 && KindsOf(mpLastUrl) == "pl,tour" && pin("pl:9003") != null && pin("tour:T77") != null
                       && (pin("pl:9001") != null || pin("pl:9004") != null) && pin("pl:9002") == null && !pinsText().Contains("st:") && !pinsText().Contains("fac:");
            }, "지도가 멈추면 한 번 묻는다 (우팡 장소 · 공공데이터 → pl,tour) — 우팡 장소 · 공공데이터 핀만 (공공기관 · 가게 · 교통은 꺼져 있어 없다)");
            Check(() =>
            {
                var cols = new[] { new Color(1f, 0.624f, 0.263f), new Color(0.49f, 0.863f, 0.329f) };
                string pl = pin("pl:9001") != null ? "pl:9001" : "pl:9004";
                bool ringOk = Near(RingOf(pl), cols[0]) && Near(RingOf("pl:9003"), cols[1]) && Near(RingOf("tour:T77"), cols[1]);
                var icon = pin("pl:9003")?.Find("Ring/Face/Icon")?.GetComponent<Image>()?.sprite;
                var tourIcon = pin("tour:T77")?.Find("Ring/Face/Icon")?.GetComponent<Image>()?.sprite;
                log.Add($"  테 색 {(ringOk ? "칩 색" : "틀림")} · 화장실 그림 {icon?.name} · 관광 그림 {tourIcon?.name} · 이름표 화장실 {labelOn("pl:9003")} · 우팡 묶음 {more(pin(pl))}");
                return ringOk && icon != null && icon.name == "r0926_c_toilet" && tourIcon != null && tourIcon.name == "r0926_c_tour" && labelOn("pl:9003") && more(pin(pl)) == "+1";
            }, "핀 — 테는 칩 색(우팡 장소 주황 · 공공데이터 초록) · 그림은 목록 줄과 같은 분류 그림 · 한 곳짜리는 이름표 · 35m 떨어진 우팡 두 곳은 「+1」 묶음");

            // ── 3) 동의 카드 — 위치를 공유하지 않아도 장소 칩이 켜져 있으면 지도를 가리지 않는다 ──
            Check(() =>
            {
                T.GetField("sharing", F).SetValue(map, false);
                refresh();
                bool open = !consent();
                map.EditorSetChips(1 << 0);   // 친구만
                refresh();
                bool cover = consent();
                map.EditorSetChips(75);
                T.GetField("sharing", F).SetValue(map, true);
                refresh();
                log.Add($"  공유 꺼짐 + 장소 칩 → 동의 카드 {(open ? "없음" : "덮음")} · 친구 칩만 → {(cover ? "덮음" : "없음")} · 되돌림 {(consent() ? "덮음" : "없음")}");
                return open && cover && !consent();
            }, "내 위치 공유를 꺼도 장소 칩이 켜져 있으면 동의 카드가 지도를 가리지 않는다 (장소 칩을 다 끄면 예전처럼 덮는다)");
            Sleep(0.3f);

            // ── 4) 칩 켜기 · 끄기 ──
            Do(() => { callsBefore = mpCalls; map.OnChip(2); });   // 가게
            Wait(() => mpCalls > callsBefore && !map.EditorPlaceBusy, 4f, "가게 받음");
            Sleep(0.2f);
            Check(() =>
            {
                log.Add($"  가게 켬: 물은 횟수 {callsBefore} → {mpCalls} · 종류 {KindsOf(mpLastUrl)} · 핀 {pinsText()} · 저장 {PlayerPrefs.GetInt("R0926Map.Chips", -1)}");
                return mpCalls == callsBefore + 1 && KindsOf(mpLastUrl) == "pl,st,tour" && more(pin("st:st_101")) == "+5" && PlayerPrefs.GetInt("R0926Map.Chips", -1) == (75 | 4);
            }, "「가게」 칩을 켜면 가게까지 다시 묻는다 — 한 건물 여섯 가게는 핀 하나 「+5」 · 칩 상태는 기기에 저장");
            Do(() => { callsBefore = mpCalls; map.OnChip(4); });   // 공공기관 — pl 은 이미 받았다
            Sleep(0.9f);
            Check(() =>
            {
                log.Add($"  공공기관 켬: 물은 횟수 {callsBefore} → {mpCalls} · 민원실 핀 {(pin("pl:9002") != null ? "보임" : "없음")} · 색 {(Near(RingOf("pl:9002"), new Color(0.349f, 0.718f, 1f)) ? "파랑" : "틀림")}");
                return mpCalls == callsBefore && pin("pl:9002") != null && Near(RingOf("pl:9002"), new Color(0.349f, 0.718f, 1f));
            }, "「공공기관」 칩 — 이미 받은 자료에서 바로 (다시 묻지 않는다) · 관공서는 파란 테");
            Do(() => { callsBefore = mpCalls; map.OnChip(5); });   // 교통
            Wait(() => mpCalls > callsBefore && !map.EditorPlaceBusy, 4f, "교통 받음");
            Sleep(0.2f);
            Check(() =>
            {
                var icon = pin("fac:subway:시청")?.Find("Ring/Face/Icon")?.GetComponent<Image>()?.sprite;
                log.Add($"  교통 켬: 종류 {KindsOf(mpLastUrl)} · 시청역 핀 {(icon != null ? icon.name : "없음")}");
                return KindsOf(mpLastUrl) == "pl,st,tour,fac" && icon != null && icon.name == "r0926_c_subway";
            }, "「교통」 칩 — 지하철역 핀 (지하철 그림)");
            Do(() => { callsBefore = mpCalls; map.OnChip(5); map.OnChip(2); });   // 교통 · 가게 끔
            Sleep(0.9f);
            Check(() =>
            {
                log.Add($"  교통 · 가게 끔: 물은 횟수 {callsBefore} → {mpCalls} · 핀 {pinsText()}");
                return mpCalls == callsBefore && !pinsText().Contains("st:") && !pinsText().Contains("fac:");
            }, "칩을 끄기만 하면 다시 묻지 않고 그 핀만 숨긴다");
            Do(() => map.OnChip(0));   // 친구 끔
            Check(() =>
            {
                bool gone = true;
                var pins = T.GetField("pinLayer", F)?.GetValue(map) as RectTransform;
                if (pins != null) foreach (Transform c in pins) if (c.gameObject.activeSelf && c.name.StartsWith("Pin_")) gone = false;
                map.OnChip(0);
                bool back = false;
                if (pins != null) foreach (Transform c in pins) if (c.gameObject.activeSelf && c.name == "Pin_mp_f") back = true;
                log.Add($"  친구 칩 끔 → 친구 핀 {(gone ? "숨음" : "남음")} · 다시 켬 → {(back ? "보임" : "없음")}");
                return gone && back;
            }, "「친구」 칩 — 끄면 친구 핀이 숨고 켜면 돌아온다");

            // ── 5) 묶음 → 확대해 나뉜다 ──
            Do(() =>
            {
                zoomBefore = map.EditorZoom;
                tap(pin("pl:9001") != null ? "pl:9001" : "pl:9004");
            });
            Wait(() => !map.EditorAnimating, 3f, "확대 끝");
            Sleep(0.3f);
            Check(() =>
            {
                log.Add($"  묶음 누름: 배율 {zoomBefore:0} → {map.EditorZoom:0} · 핀 {pinsText()} · 고르는 창 {(pickShown() ? "열림" : "닫힘")}");
                return map.EditorZoom > zoomBefore * 2.5 && pin("pl:9001") != null && pin("pl:9004") != null && more(pin("pl:9001")) == "" && !pickShown();
            }, "우팡 장소 묶음(+1)을 누르면 그 자리로 확대해 두 곳으로 나뉜다");
            Do(() => map.EditorView(Z1, MpLat, MpLon));
            Sleep(0.3f);

            // ── 6) 한 건물 여섯 가게 → 고르는 창 ──
            Do(() => map.OnChip(2));
            Sleep(0.9f);
            Do(() => { zoomBefore = map.EditorZoom; tap("st:st_101"); });
            Sleep(0.4f);
            Shot("mapplaces_pick");
            Check(() =>
            {
                var ids = pickIds();
                var sub = pickRow("PickPlaceMore/Sub")?.GetComponent<Text>()?.text;
                var ring = pickRow("PickPlace_st:st_101/RegularIcon/Ring")?.GetComponent<Image>();
                log.Add($"  고르는 창 {(pickShown() ? "열림" : "닫힘")} · 제목 「{pickTitle()}」 · 줄 {string.Join(" ", ids)} · 더 보기 「{sub}」 · 배율 {zoomBefore:0} → {map.EditorZoom:0}");
                return pickShown() && pickTitle() == "여기 모인 장소 6곳" && string.Join(",", ids) == "PickPlace_st:st_101,PickPlace_st:st_102,PickPlace_st:st_103,PickPlace_st:st_104,PickPlaceMore"
                       && sub == "1–4 / 6" && ring != null && Near(ring.color, new Color(0.624f, 0.482f, 1f)) && Math.Abs(map.EditorZoom - zoomBefore) < 1;
            }, "한 건물(같은 자리) 여섯 가게 — 확대하지 않고 「여기 모인 장소 6곳」 고르는 창 · 네 곳 + 「다음 곳 보기」 · 줄 그림은 가게 보라 테");
            Do(() => pickRow("PickPlaceMore")?.GetComponent<Button>()?.onClick.Invoke());
            Check(() =>
            {
                var ids = pickIds();
                log.Add($"  다음: {string.Join(" ", ids)}");
                return string.Join(",", ids) == "PickPlace_st:st_105,PickPlace_st:st_106,PickPlaceMore" && pickRow("PickPlaceMore/Sub")?.GetComponent<Text>()?.text == "5–6 / 6";
            }, "「다음 곳 보기」 — 나머지 두 곳 (5–6 / 6)");
            Do(() => pickRow("PickPlaceMore")?.GetComponent<Button>()?.onClick.Invoke());
            Check(() => pickIds().Count == 5 && pickIds()[0] == "PickPlace_st:st_101", "한 번 더 누르면 처음 네 곳으로 돌아간다");

            // ── 7) 고르는 줄 → 「두 번 누른 창」 ──
            Do(() => pickRow("PickPlace_st:st_103")?.GetComponent<Button>()?.onClick.Invoke());
            Wait(WinOpen, 6f, "가게 창");
            Sleep(0.3f);
            Check(() =>
            {
                log.Add($"  가게 줄 누름: 창 {(WinOpen() ? "열림" : "없음")} · 이름 「{ShownName()}」 · 대리 창 {R0926PlaceInfo.IsHost(DoubleTap3D.Shown)} · 고르는 창 {(pickShown() ? "열림" : "닫힘")}");
                return WinOpen() && ShownName() == "시험빌딩 가게 3" && !pickShown();
            }, "고르는 창의 가게 줄을 누르면 그 가게의 「두 번 누른 창」 (AR 에 없어도)");
            Do(() => DoubleTap3D.CloseShown());
            Wait(() => DoubleTap3D.Shown == null, 5f, "창 닫힘");
            Sleep(0.8f);

            // ── 8) 핀 하나 → 「두 번 누른 창」 ──
            Do(() => map.EditorView(map.EditorMaxZoom * 0.9, 37.5672, 126.9774));
            Sleep(0.3f);
            Do(() => tap("pl:9001"));
            Wait(WinOpen, 6f, "장소 창");
            Sleep(0.3f);
            Check(() =>
            {
                log.Add($"  우팡 핀 누름: 창 {(WinOpen() ? "열림" : "없음")} · 이름 「{ShownName()}」");
                return WinOpen() && ShownName() == "우팡 시험 카페";
            }, "우팡 장소 핀을 누르면 그 장소의 「두 번 누른 창」");
            Do(() => DoubleTap3D.CloseShown());
            Wait(() => DoubleTap3D.Shown == null, 5f, "창 닫힘");
            Sleep(0.8f);
            Do(() => { if (!Active("ListPanel")) Click("Dock0926/List_Button"); });
            Sleep(0.6f);
            Do(() => { if (Modes() != null) Modes().Show(1); });
            Sleep(0.4f);

            // ── 9) 넓게 보면 「더 확대하면 …」 ──
            Do(() => { callsBefore = mpCalls; map.EditorView(360 / 0.2 / 0.79, MpLat, MpLon); });   // 화면 폭 약 0.2°
            Wait(() => mpCalls > callsBefore && !map.EditorPlaceBusy, 4f, "넓게 받음");
            Sleep(0.3f);
            Shot("mapplaces_hint");
            Check(() =>
            {
                log.Add($"  넓게(배율 {map.EditorZoom:0}): 안내 「{map.EditorPlaceHint}」 · 핀 {pinsText()}");
                return map.EditorPlaceHint == "더 확대하면 가게도 보여요" && !pinsText().Contains("st:") && pin("pl:9003") != null;
            }, "동네보다 넓게 보면 가게는 오지 않고 「더 확대하면 가게도 보여요」 (다른 장소 핀은 그대로)");
            Do(() => { callsBefore = mpCalls; map.EditorView(360 / 1.5 / 0.79, MpLat, MpLon); });   // 화면 폭 약 1.5°
            Wait(() => mpCalls > callsBefore && !map.EditorPlaceBusy, 4f, "더 넓게 받음");
            Sleep(0.3f);
            Check(() =>
            {
                log.Add($"  더 넓게(배율 {map.EditorZoom:0}): 안내 「{map.EditorPlaceHint}」 · 핀 「{pinsText()}」");
                return map.EditorPlaceHint == "더 확대하면 장소가 보여요" && pinsText() == "";
            }, "도시보다 넓게 보면 장소 핀이 없고 「더 확대하면 장소가 보여요」");
            Do(() => { callsBefore = mpCalls; map.EditorView(Z1, MpLat, MpLon); });
            Wait(() => mpCalls > callsBefore && !map.EditorPlaceBusy, 4f, "다시 받음");
            Sleep(0.3f);
            Check(() =>
            {
                log.Add($"  다시 확대: 물은 횟수 {callsBefore} → {mpCalls} · 안내 「{map.EditorPlaceHint}」 · 핀 {pinsText()}");
                return mpCalls == callsBefore + 1 && map.EditorPlaceHint == null && more(pin("st:st_101")) == "+5" && pin("pl:9003") != null;
            }, "다시 확대하면 다시 물어 가게까지 돌아오고 안내가 사라진다");

            // ── 10) 받은 범위 안에서 조금 끌면 다시 묻지 않는다 ──
            Do(() => { callsBefore = mpCalls; map.OnDrag(new PointerEventData(EventSystem.current) { delta = new Vector2(30f, -20f) }); });
            Sleep(1.0f);
            Check(() => { log.Add($"  조금 끎: 물은 횟수 {callsBefore} → {mpCalls}"); return mpCalls == callsBefore; }, "받아 둔 범위 안에서 조금 끌면 다시 묻지 않는다");

            Do(() => { MpFinish(); log.Add("  끝: 칩 설정 되돌림 " + PlayerPrefs.GetInt("R0926Map.Chips", -1)); });
        }
    }
}
