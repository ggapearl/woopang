using System;
using System.Globalization;
using UnityEngine;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-04 지도 개선 3차 5 (maproute) — 대표님 「어 좋은데? 다 해」 (우팡_지도개선_제안_1204.html 의 5 · 1단계)
        //  · 목적지가 없으면 점선 · 알약 없음 → 꽂은 핀이 생기면 내 위치에서 핀까지 점선 + 「거리 · 걸어서 n분」
        //  · 길안내가 시작되면 그곳으로(과녁 점) · 끝나면 다시 꽂은 핀으로 · 꽂은 핀으로 안내하면 과녁 점 없이 핀까지
        //  · 화면 밖으로 나간 선은 지도 창 안쪽만 · 알약은 지도 창 안 · 30km 넘으면 거리만 · 핀을 지우면 없음
        //  장소 서버 대신 빈 대답(R0926FriendsMap.EditorPlacesGet) · 친구는 EditorTake 로 (운영 서버에 묻지 않는다)
        private static bool rtRun;
        private const double RtLat = 37.5665, RtLon = 126.9780;

        private static void RtFinish()
        {
            if (!rtRun) return;
            rtRun = false;
            R0926FriendsMap.EditorPlacesGet = null;
            ProfileManager.EditorBase = null;
            if (!Application.isPlaying) return;   // 플레이가 끝난 뒤엔 장면 원본을 건드리지 않는다
            try
            {
                R0926GuideArrow.Stop();
                var map = UnityEngine.Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include);
                if (map != null) { map.ClearDropPin(); map.EditorSetMe(0f, 0f); }
            }
            catch (Exception e) { log.Add("  길안내 시험 되돌림 실패 " + e.Message); }
        }

        private static double RtMeters(double lat1, double lon1, double lat2, double lon2)
        {
            double dLat = (lat2 - lat1) * Math.PI / 180, dLon = (lon2 - lon1) * Math.PI / 180;
            double h = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 6371000.0 * 2.0 * Math.Asin(Math.Min(1.0, Math.Sqrt(h)));
        }

        private static void PlanMapRoute()
        {
            R0926FriendsMap map = null;
            Vector2 v = Vector2.zero;
            const double DropLat = 37.5700, DropLon = 126.9860, GoLat = 37.5610, GoLon = 126.9720, FarLat = 35.1796, FarLon = 129.0756;
            double z1 = 6000;

            string Fr(string id, double lat, double lon) =>
                "{\"user_id\":\"" + id + "\",\"username\":\"" + id + "\",\"avatar_url\":\"\",\"visibility_mode\":\"friends\",\"lat\":" + lat.ToString("R", CultureInfo.InvariantCulture)
                + ",\"lon\":" + lon.ToString("R", CultureInfo.InvariantCulture) + ",\"ago\":60,\"precise\":true}";
            string friends = "{\"status\":\"ok\",\"sharing\":true,\"mutual\":1,\"friends\":[" + Fr("rt_f", 37.5540, 126.9600) + "]}";
            bool Inside(Vector2 p, float m) => p.x >= -m && p.y >= -m && p.x <= v.x + m && p.y <= v.y + m;
            bool LabelInside() { var r = map.EditorRouteLabel; return r.width > 10f && r.xMin >= 0f && r.yMin >= 0f && r.xMax <= v.x && r.yMax <= v.y; }
            bool LabelClear()   // 알약이 점선 위에 놓이지 않았다 — 선을 따라 4 단위마다 알약 안에 드는 점이 없고, 선 가운데에서 알약까지 멀지 않다(옆)
            {
                var r = map.EditorRouteLabel;
                Rect inner = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
                Vector2 f = map.EditorRouteFrom, to = map.EditorRouteTo, mid = (f + to) / 2f;
                int n = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(f, to) / 4f));
                for (int i = 0; i <= n; i++) if (inner.Contains(Vector2.Lerp(f, to, i / (float)n))) { log.Add($"  알약이 점선을 덮음 ({i}/{n})"); return false; }
                float gap = Vector2.Distance(r.center, mid);
                log.Add($"  알약 가운데 ~ 선 가운데 {gap:0}");
                return gap < r.width / 2f + 40f;
            }
            string State() => map == null ? "지도 없음" :
                $"점선 {(map.EditorRouteLine ? $"{map.EditorRouteFrom.x:0},{map.EditorRouteFrom.y:0} → {map.EditorRouteTo.x:0},{map.EditorRouteTo.y:0}" : "없음")} · 알약 '{map.EditorRouteText ?? "-"}' {map.EditorRouteLabel.x:0},{map.EditorRouteLabel.y:0} {map.EditorRouteLabel.width:0}x{map.EditorRouteLabel.height:0} · 과녁 {(map.EditorRouteEnd ? "보임" : "없음")} · 지도 {v.x:0}x{v.y:0}";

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
                rtRun = true;
                ProfileManager.EditorBase = "http://127.0.0.1:9";
                R0926FriendsMap.EditorPlacesGet = url => (200, "{\"status\":\"ok\",\"items\":[],\"hidden\":{}}");
                R0926GuideArrow.Stop();
            });
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(1.0f);
            Do(() => map = UnityEngine.Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include));
            Do(() => Modes()?.Show(1));
            Sleep(0.8f);
            Do(() =>
            {
                if (map == null) { log.Add("  지도 없음"); return; }
                map.ClearDropPin();
                map.EditorTake(friends);
                map.EditorSetMe((float)RtLat, (float)RtLon);
                z1 = Math.Min(z1, map.EditorMaxZoom * 0.5);
                map.EditorView(z1, RtLat, RtLon);
                v = ((RectTransform)map.transform).rect.size;
            });
            Sleep(0.3f);

            // 1) 목적지가 없으면 아무것도 없다
            Do(() => log.Add("  처음: " + State()));
            Check(() => map != null && !map.EditorRouteLine && map.EditorRouteText == null && !map.EditorRouteEnd, "목적지가 없으면 점선 · 거리 알약 · 과녁 점 없음");

            // 2) 거리 문구 — 곧은 거리 · 걸음 4.3km/h · 30km 넘으면 거리만
            Check(() =>
            {
                string[] got = { R0926FriendsMap.RouteText(320), R0926FriendsMap.RouteText(1200), R0926FriendsMap.RouteText(9000), R0926FriendsMap.RouteText(45000), R0926FriendsMap.RouteText(4), R0926FriendsMap.RouteText(996) };
                string[] want = { "320m · 걸어서 5분", "1.2km · 걸어서 17분", "9.0km · 걸어서 2시간 6분", "45km", "10m · 걸어서 1분", "1.0km · 걸어서 14분" };
                log.Add("  문구: " + string.Join(" | ", got));
                for (int i = 0; i < want.Length; i++) if (got[i] != want[i]) return false;
                return true;
            }, "거리 문구 — 「320m · 걸어서 5분」 · km 는 소수 한 자리(10km 부터 정수) · 1시간 넘으면 「2시간 6분」 · 30km 넘으면 거리만");

            // 3) 꽂은 핀 — 내 위치에서 핀까지
            Do(() => map?.EditorDrop(DropLat, DropLon));
            Sleep(0.3f);
            Do(() => log.Add("  핀: " + State()));
            Check(() =>
            {
                if (map == null || !map.EditorRouteLine) return false;
                Vector2 me = map.EditorViewPoint(RtLat, RtLon), pin = map.EditorViewPoint(DropLat, DropLon);
                float a = Vector2.Distance(map.EditorRouteFrom, me), b = Vector2.Distance(map.EditorRouteTo, pin);
                log.Add($"  내 위치 {me.x:0},{me.y:0} 에서 {a:0.0} · 핀 {pin.x:0},{pin.y:0} 까지 {b:0.0}");
                return Mathf.Abs(a - 34f) < 1.5f && Mathf.Abs(b - 6f) < 1.5f;
            }, "꽂은 핀 — 점선이 내 위치 점 둘레(34)에서 시작해 핀 끝 바로 앞(6)까지");
            Check(() => map != null && map.EditorRouteText == R0926FriendsMap.RouteText(RtMeters(RtLat, RtLon, DropLat, DropLon)) && !map.EditorRouteEnd,
                "꽂은 핀 — 알약은 그 곧은 거리 · 걸어서 걸리는 시간 · 과녁 점 없음 (핀이 그 자리)");
            Check(() => map != null && LabelInside() && LabelClear(), "알약은 보이는 선 가운데의 옆 — 점선을 덮지 않고 지도 창 안");
            Check(() =>
            {
                if (map == null) return false;
                Rect r = map.EditorRouteLabel, pinBox = map.EditorPinBox;
                Vector2 me = map.EditorViewPoint(RtLat, RtLon);
                Rect meBox = new Rect(me.x - 34f, me.y - 34f, 68f, 68f);
                log.Add($"  알약 {r} · 핀 {pinBox} · 내 위치 {meBox}");
                return pinBox.width > 0f && !r.Overlaps(pinBox) && !r.Overlaps(meBox);
            }, "알약은 꽂은 핀 · 내 위치 점과 겹치지 않는 쪽");
            Shot("maproute_drop");

            // 4) 길안내 — 그곳으로, 과녁 점
            Check(() => R0926GuideArrow.Guide((float)GoLat, (float)GoLon, null, "시험 장소"), "길안내 시작 (좌표로만 안내하는 곳)");
            Sleep(0.3f);
            Do(() => log.Add("  안내: " + State()));
            Check(() =>
            {
                if (map == null || !map.EditorRouteLine || !map.EditorRouteEnd) return false;
                Vector2 go = map.EditorViewPoint((float)GoLat, (float)GoLon);
                return Vector2.Distance(map.EditorRouteTo, go) < 27.5f && Vector2.Distance(map.EditorRouteTo, go) > 24.5f
                    && map.EditorRouteText == R0926FriendsMap.RouteText(RtMeters(RtLat, RtLon, (float)GoLat, (float)GoLon));
            }, "길안내 중 — 점선 · 알약이 안내하는 곳으로 바뀌고(꽂은 핀이 있어도) 그 자리에 과녁 점 · 점선은 과녁 둘레(26)까지");
            Check(() =>
            {
                if (map == null || !LabelInside() || !LabelClear()) return false;
                Vector2 go = map.EditorViewPoint((float)GoLat, (float)GoLon), me = map.EditorViewPoint(RtLat, RtLon);
                Rect r = map.EditorRouteLabel;
                return !r.Overlaps(new Rect(go.x - 26f, go.y - 26f, 52f, 52f)) && !r.Overlaps(new Rect(me.x - 34f, me.y - 34f, 68f, 68f));
            }, "길안내 중에도 알약은 점선 옆 · 지도 창 안 · 과녁 점 · 내 위치 점과 겹치지 않음");
            Shot("maproute_guide");

            // 5) 확대해서 목적지가 화면 밖 — 지도 창 안쪽만 그리고 알약도 창 안
            Do(() => { if (map != null) map.EditorView(Math.Min(map.EditorMaxZoom * 0.9, z1 * 5), RtLat, RtLon); });
            Sleep(0.3f);
            Do(() => log.Add("  확대 · 밀어 둠: " + State() + (map != null ? $" · 안내하는 곳 {map.EditorViewPoint((float)GoLat, (float)GoLon)}" : "")));
            Check(() =>
            {
                if (map == null) return false;
                Vector2 go = map.EditorViewPoint((float)GoLat, (float)GoLon);
                bool off = !Inside(go, 0f);
                return off && map.EditorRouteLine && Inside(map.EditorRouteFrom, 25f) && Inside(map.EditorRouteTo, 25f) && LabelInside() && !map.EditorRouteEnd;
            }, "목적지가 화면 밖 — 점선은 지도 창 둘레 안쪽만 · 알약은 창 안 · 과녁 점은 숨김");
            Shot("maproute_offscreen");
            // 5b) 나도 목적지도 화면 밖 · 선이 모서리에 조금만 걸치면 — 점선 · 알약 없음
            Do(() => { if (map != null) map.EditorView(Math.Min(map.EditorMaxZoom * 0.9, z1 * 5), RtLat + 0.004, RtLon + 0.006); });
            Sleep(0.3f);
            Do(() => log.Add("  모서리만: " + State() + (map != null ? $" · 내 위치 {map.EditorViewPoint(RtLat, RtLon)}" : "")));
            Check(() => map != null && !map.EditorRouteLine && map.EditorRouteText == null,
                "나도 목적지도 화면 밖이고 선이 모서리에 조금만 걸치면 — 점선 · 알약 없음");
            Do(() => { if (map != null) map.EditorView(z1, RtLat, RtLon); });
            Sleep(0.2f);

            // 6) 안내가 끝나면 다시 꽂은 핀으로
            Do(() => R0926GuideArrow.Stop());
            Sleep(0.3f);
            Check(() => map != null && map.EditorRouteLine && !map.EditorRouteEnd && map.EditorRouteText == R0926FriendsMap.RouteText(RtMeters(RtLat, RtLon, DropLat, DropLon)),
                "길안내가 끝나면 — 다시 꽂은 핀까지 · 과녁 점 없음");

            // 7) 꽂은 핀으로 안내 — 과녁 점 없이 핀까지
            Check(() => R0926GuideArrow.Guide((float)DropLat, (float)DropLon, null, "시험 핀"), "꽂은 핀으로 길안내 시작");
            Sleep(0.3f);
            Do(() => log.Add("  핀으로 안내: " + State()));
            Check(() =>
            {
                if (map == null || !map.EditorRouteLine || map.EditorRouteEnd) return false;
                return Vector2.Distance(map.EditorRouteTo, map.EditorViewPoint(DropLat, DropLon)) < 8f;
            }, "꽂은 핀으로 안내 중 — 과녁 점 없이 핀 끝까지 (핀이 그 자리를 보여 준다)");
            Do(() => R0926GuideArrow.Stop());

            // 8) 먼 곳 — 거리만
            Do(() => map?.EditorDrop(FarLat, FarLon));
            Sleep(0.3f);
            Do(() => log.Add("  먼 곳: " + State()));
            Check(() => map != null && map.EditorRouteLine && LabelInside() && map.EditorRouteText == R0926FriendsMap.RouteText(RtMeters(RtLat, RtLon, FarLat, FarLon))
                && map.EditorRouteText.EndsWith("km") && !map.EditorRouteText.Contains("걸어서"),
                "30km 넘는 곳(부산) — 알약은 거리만 · 점선은 화면 쪽으로 잘려서");
            Shot("maproute_far");

            // 10) 해외 검색 결과 (12-04 지도 개선 6) — 서버가 준 확대 단계(zoom)로 그 자리에 핀 · 이름 그대로 · 거리 알약은 거리만
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance;
            Check(() =>
            {
                var lv = typeof(R0926FriendsMap).GetMethod("PlaceLevel", F);
                if (lv == null) return false;
                double a = (double)lv.Invoke(null, new object[] { new R0926Geo.Place { title = "시부야구", kind = "place", zoom = 11 } });
                double b = (double)lv.Invoke(null, new object[] { new R0926Geo.Place { title = "에펠탑", kind = "place", zoom = 16 } });
                double c = (double)lv.Invoke(null, new object[] { new R0926Geo.Place { title = "서울특별시 종로구", kind = "district" } });
                log.Add($"  확대 단계: 시부야구 {a} · 에펠탑 {b} · 종로구(국내 · zoom 없음) {c}");
                return a == 11 && b == 16 && c == 12;
            }, "해외 검색 결과는 서버가 준 확대 단계(시 11 · 장소 16) · 국내 결과는 예전처럼 이름으로 정한다");
            Do(() =>
            {
                if (map == null) return;
                var go = typeof(R0926FriendsMap).GetMethod("GoToPlace", F);
                go?.Invoke(map, new object[] { new R0926Geo.Place { title = "에펠탑", address = "5, Avenue Anatole France, Paris", kind = "place", lat = 48.8584, lon = 2.2945, zoom = 16 } });
            });
            Wait(() => map != null && !map.EditorAnimating, 4f, "에펠탑으로 이동 끝");
            Sleep(0.3f);
            Do(() => log.Add("  에펠탑: " + State() + (map != null ? $" · 에펠탑 자리 {map.EditorViewPoint(48.8584, 2.2945)}" : "")));
            Check(() =>
            {
                if (map == null || !map.EditorHasDrop) return false;
                Vector2 at = map.EditorViewPoint(48.8584, 2.2945);
                var name = (typeof(R0926FriendsMap).GetField("dropName", F)?.GetValue(map) as UnityEngine.UI.Text)?.text;
                log.Add($"  핀 이름 '{name}'");
                return Vector2.Distance(at, v / 2f) < 4f && name == "에펠탑";
            }, "해외 검색 결과를 고르면 — 그 자리로 날아가 가운데에 핀 · 이름은 그대로");
            Check(() => map != null && map.EditorRouteText == R0926FriendsMap.RouteText(RtMeters(RtLat, RtLon, 48.8584, 2.2945)) && !map.EditorRouteText.Contains("걸어서"),
                "서울에서 에펠탑 — 거리 알약은 거리만 (점선은 화면 쪽으로 잘려서)");
            Shot("maproute_paris");

            // 9) 핀을 지우면 없음
            Do(() => map?.ClearDropPin());
            Sleep(0.3f);
            Check(() => map != null && !map.EditorRouteLine && map.EditorRouteText == null && !map.EditorRouteEnd, "꽂은 핀을 지우면 — 점선 · 알약 없음");

            Do(() => { RtFinish(); log.Add("  끝: 길안내 · 꽂은 핀 · 내 위치 되돌림"); });
        }
    }
}
