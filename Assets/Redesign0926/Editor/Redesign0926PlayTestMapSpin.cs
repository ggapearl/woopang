using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-04 지도 개선 3차 7 (mapspin) — 대표님 「어 좋은데? 다 해」 (우팡_지도개선_제안_1204.html 의 7)
        //  · 「내 위치」 → 내 자리가 가운데 · 한 번 더 → 내가 보는 방향이 위(분홍 화살표 버튼) · 또 누르면 북쪽이 위
        //  · 돌린 지도에서도 핀 · 점선 · 바탕이 같은 자리 · 바탕이 지도 창 모서리를 비우지 않는다
        //  · 걸으면 따라가고 · + 는 방향 보기 그대로 · 손으로 끌거나 다른 곳으로 가면 북쪽으로 · 방향을 못 읽으면 돌지 않는다 · 지도를 닫았다 열면 북쪽
        //  나침반 대신 미리보기 각도(R0926FriendsMap.EditorSetHeading) · 장소 서버 대신 빈 대답 · 친구는 EditorTake 로 (운영 서버에 묻지 않는다)
        private static bool msRun;
        private const double MsLat = 37.5665, MsLon = 126.9780;

        private static void MsFinish()
        {
            if (!msRun) return;
            msRun = false;
            R0926FriendsMap.EditorSetHeading(-1f);
            R0926FriendsMap.EditorPlacesGet = null;
            ProfileManager.EditorBase = null;
            if (!Application.isPlaying) return;   // 플레이가 끝난 뒤엔 장면 원본을 건드리지 않는다
            try
            {
                R0926GuideArrow.Stop();
                var map = UnityEngine.Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include);
                if (map != null) { map.ClearDropPin(); map.EditorSetMe(0f, 0f); }
            }
            catch (Exception e) { log.Add("  방향 보기 시험 되돌림 실패 " + e.Message); }
        }

        private static void PlanMapSpin()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            R0926FriendsMap map = null;
            Vector2 v = Vector2.zero, before = Vector2.zero, after = Vector2.zero;
            const double FrLat = 37.5765, FrLon = 126.9780, EastLat = 37.5665, EastLon = 126.9880, AwayLat = 37.5865, AwayLon = 127.0080;
            double z1 = 6000, zBefore = 0;
            float dNorth = 0f, dEast = 0f;

            string friends = "{\"status\":\"ok\",\"sharing\":true,\"mutual\":1,\"friends\":[{\"user_id\":\"ms_f\",\"username\":\"ms_f\",\"avatar_url\":\"\",\"visibility_mode\":\"friends\",\"lat\":"
                + FrLat.ToString("R", CultureInfo.InvariantCulture) + ",\"lon\":" + FrLon.ToString("R", CultureInfo.InvariantCulture) + ",\"ago\":60,\"precise\":true}]}";
            Vector2 C() => v / 2f;
            Vector2 Me() => map.EditorScreenPoint(MsLat, MsLon);
            bool Near(float a, float b, float tol) => Mathf.Abs(Mathf.DeltaAngle(a, b)) < tol;
            RectTransform TilesLayer() => map.transform.Find("Tiles0926") as RectTransform;
            RawImage World() => typeof(R0926FriendsMap).GetField("worldImage", F)?.GetValue(map) as RawImage;
            // 그 레이어(돌린 바탕)가 지도 창 네 모서리를 다 덮는다
            bool Covers(RectTransform layer, string what)
            {
                if (layer == null) { log.Add($"  {what} 없음"); return false; }
                var vp = (RectTransform)map.transform;
                Rect vr = vp.rect;
                foreach (var corner in new[] { new Vector2(vr.xMin, vr.yMin), new Vector2(vr.xMin, vr.yMax), new Vector2(vr.xMax, vr.yMin), new Vector2(vr.xMax, vr.yMax) })
                {
                    Vector3 l = layer.InverseTransformPoint(vp.TransformPoint(corner));
                    if (!layer.rect.Contains(l)) { log.Add($"  {what}: 지도 창 모서리 {corner} 가 {layer.rect} 밖 ({l.x:0},{l.y:0})"); return false; }
                }
                return true;
            }
            // 세계 그림 위 그 위경도의 실제 화면 자리(돌린 바탕을 거쳐) ~ 핀을 놓는 셈의 자리
            float BgError(double lat, double lon)
            {
                var img = World();
                if (img == null || !img.enabled) return 999f;
                var rt = img.rectTransform;
                Rect r = rt.rect, uv = img.uvRect;
                Vector2 n = R0926FriendsMap.Norm((float)lat, (float)lon);
                float fx = (n.x - uv.x) / uv.width, fy = ((1f - n.y) - uv.y) / uv.height;
                var vp = (RectTransform)map.transform;
                Vector3 l = vp.InverseTransformPoint(rt.TransformPoint(new Vector3(r.xMin + fx * r.width, r.yMin + fy * r.height, 0f)));
                Rect vr = vp.rect;
                return Vector2.Distance(new Vector2(l.x - vr.xMin, vr.yMax - l.y), map.EditorScreenPoint(lat, lon));
            }
            Vector2 PinAt()
            {
                var pin = map.transform.Find("Pins0926/Pin_ms_f") as RectTransform;
                return pin != null && pin.gameObject.activeInHierarchy ? new Vector2(pin.anchoredPosition.x, -pin.anchoredPosition.y) : new Vector2(-9999f, -9999f);
            }
            string State() => map == null ? "지도 없음" :
                $"방향 보기 {(map.EditorHeadingUp ? "켬" : "끔")} · 회전 {map.EditorSpin:0.0}° · 바탕 {map.EditorContent.localEulerAngles.z:0.0}° {map.EditorContent.rect.size} · 내 자리 {Me().x:0},{Me().y:0} (가운데 {C().x:0},{C().y:0}) · 배율 {map.EditorZoom:0} · 버튼 그림 {(map.EditorLocateIcon != null && map.EditorLocateIcon.sprite != null ? map.EditorLocateIcon.sprite.name : "-")}";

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
                msRun = true;
                ProfileManager.EditorBase = "http://127.0.0.1:9";
                R0926FriendsMap.EditorPlacesGet = url => (200, "{\"status\":\"ok\",\"items\":[],\"hidden\":{}}");
                R0926GuideArrow.Stop();
                R0926FriendsMap.EditorSetHeading(90f);   // 동쪽을 보고 있다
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
                map.EditorSetMe((float)MsLat, (float)MsLon);
                z1 = Math.Min(z1, map.EditorMaxZoom * 0.5);
                map.EditorView(z1, AwayLat, AwayLon);   // 내 자리에서 조금 떨어진 곳을 보고 있다
                v = ((RectTransform)map.transform).rect.size;
            });
            Sleep(0.3f);

            // 1) 처음 — 북쪽이 위 · 버튼은 핀 그림
            Do(() => log.Add("  처음: " + State()));
            Check(() => map != null && !map.EditorHeadingUp && map.EditorSpin == 0f && map.EditorLocateIcon != null && map.EditorLocateIcon.sprite != null && map.EditorLocateIcon.sprite.name == "r0926_i_pin",
                "처음엔 북쪽이 위 · 「내 위치」 버튼은 핀 그림 (버튼 그림이 이어져 있다)");

            // 2) 「내 위치」 한 번 — 내 자리로 (돌지 않는다)
            Do(() => map?.LocateMe());
            Wait(() => map != null && !map.EditorAnimating, 4f, "내 자리로 이동 끝");
            Sleep(0.3f);
            Do(() =>
            {
                log.Add("  한 번: " + State());
                dNorth = C().y - map.EditorScreenPoint(FrLat, FrLon).y;   // 북쪽 친구가 북쪽이 위일 때 내 자리 위로 얼마나
                dEast = map.EditorScreenPoint(EastLat, EastLon).x - C().x;
                log.Add($"  북쪽 친구는 위로 {dNorth:0} · 동쪽 자리는 오른쪽으로 {dEast:0}");
            });
            Check(() => map != null && !map.EditorHeadingUp && map.EditorSpin == 0f && Vector2.Distance(Me(), C()) < 2f && dNorth > 60f && dEast > 60f,
                "「내 위치」 한 번 — 내 자리가 가운데로 · 지도는 그대로 북쪽이 위");

            // 3) 한 번 더 — 내가 보는 방향(동쪽)이 위
            Do(() => map?.LocateMe());
            Sleep(1.6f);
            Do(() => log.Add("  두 번: " + State()));
            Check(() => map != null && map.EditorHeadingUp && Near(map.EditorSpin, 90f, 1f) && Near(map.EditorContent.localEulerAngles.z, 90f, 1f),
                "한 번 더 누르면 — 지도가 내가 보는 방향(동쪽 90°)만큼 돈다");
            Check(() =>
            {
                var ic = map?.EditorLocateIcon;
                bool pink = ic != null && Mathf.Abs(ic.color.r - 0.914f) < 0.01f && Mathf.Abs(ic.color.g - 0.325f) < 0.01f;
                log.Add($"  버튼: {(ic != null && ic.sprite != null ? ic.sprite.name : "-")} · 색 {(ic != null ? ic.color : Color.clear)}");
                return ic != null && ic.sprite == map.EditorHeadingSprite && ic.sprite != null && ic.sprite.name == "r0926_i_navarrow" && pink;
            }, "방향 보기 중 「내 위치」 버튼은 분홍 화살표");
            Check(() =>
            {
                var h = map != null ? map.transform.Find("Pins0926/Me0926/Heading0926") : null;
                log.Add($"  ▲ {(h == null ? "없음" : h.gameObject.activeInHierarchy ? "보임" : "숨음")} · 회전 {(h != null ? h.localEulerAngles.z : 0f):0.0}°");
                return h != null && h.gameObject.activeInHierarchy && Near(h.localEulerAngles.z, 0f, 2f);
            }, "내 방향 ▲ 은 위를 가리킨다 (보는 쪽이 위)");
            Check(() =>
            {
                Vector2 fr = map.EditorScreenPoint(FrLat, FrLon), ea = map.EditorScreenPoint(EastLat, EastLon);
                log.Add($"  북쪽 친구 {fr.x:0},{fr.y:0} · 동쪽 자리 {ea.x:0},{ea.y:0} · 가운데 {C().x:0},{C().y:0}");
                return Vector2.Distance(fr, C() + new Vector2(-dNorth, 0f)) < 3f && Vector2.Distance(ea, C() + new Vector2(0f, -dEast)) < 3f;
            }, "돌린 지도 — 동쪽이 위 · 북쪽은 왼쪽 (같은 거리)");
            Check(() =>
            {
                Vector2 pin = PinAt(), want = map.EditorScreenPoint(FrLat, FrLon);
                log.Add($"  친구 핀 {pin.x:0},{pin.y:0} · 셈 {want.x:0},{want.y:0}");
                return Vector2.Distance(pin, want) < 2f;
            }, "친구 핀이 돌린 자리에 (핀은 똑바로 선 채)");
            Check(() =>
            {
                Vector2 back = map.EditorLatLonAt(map.EditorScreenPoint(FrLat, FrLon));
                log.Add($"  화면 → 위경도: {back.x:F5},{back.y:F5}");
                return Math.Abs(back.x - FrLat) < 1e-4 && Math.Abs(back.y - FrLon) < 1e-4;
            }, "돌린 화면에서 누른 자리 → 위경도가 그대로 (꾹 눌러 핀 · 확대 기준)");
            Check(() =>
            {
                float a = BgError(FrLat, FrLon), b = BgError(EastLat, EastLon), c = BgError(MsLat, MsLon);
                log.Add($"  바탕 그림과 핀 자리 차이: 북쪽 친구 {a:0.0} · 동쪽 {b:0.0} · 내 자리 {c:0.0}");
                return a < 3f && b < 3f && c < 3f;
            }, "돌린 바탕(세계 그림)과 핀 자리가 같은 곳");
            Check(() =>
            {
                var tl = TilesLayer();
                log.Add($"  타일 층 회전 {(tl != null ? tl.localEulerAngles.z : -1f):0.0}° · 칸 {(tl != null ? tl.rect.size : Vector2.zero)}");
                return Covers(map.EditorContent, "바탕") && Covers(World()?.rectTransform, "세계 그림") && Covers(tl, "타일 층") && tl != null && Near(tl.localEulerAngles.z, 90f, 1f);
            }, "돌린 바탕 · 세계 그림 · 타일 층이 지도 창 네 모서리를 다 덮는다 (빈 모서리 없음)");

            // 4) 꽂은 핀까지 점선 — 돌린 지도에서도 핀 쪽으로
            Do(() => map?.EditorDrop(EastLat, EastLon));
            Sleep(0.3f);
            Check(() =>
            {
                if (map == null || !map.EditorRouteLine) return false;
                Vector2 me = Me(), pin = map.EditorScreenPoint(EastLat, EastLon), f = map.EditorRouteFrom, t = map.EditorRouteTo;
                log.Add($"  점선 {f.x:0},{f.y:0} → {t.x:0},{t.y:0} · 내 자리 {me.x:0},{me.y:0} · 핀 {pin.x:0},{pin.y:0}");
                return Mathf.Abs(Vector2.Distance(f, me) - 34f) < 1.5f && Mathf.Abs(Vector2.Distance(t, pin) - 6f) < 1.5f && t.y < f.y && Mathf.Abs(t.x - f.x) < 2f;
            }, "돌린 지도의 점선 — 내 자리에서 위쪽(동쪽) 핀까지");
            Shot("mapspin_heading");

            // 5) 걸으면 따라간다 · 방향이 바뀌면 따라 돈다
            Do(() => { map?.EditorSetMe((float)(MsLat + 0.0006), (float)MsLon); R0926FriendsMap.EditorSetHeading(180f); });
            Sleep(1.6f);
            Do(() => log.Add("  걸음 · 남쪽: " + State()));
            Check(() => map != null && map.EditorHeadingUp && Vector2.Distance(map.EditorScreenPoint(MsLat + 0.0006, MsLon), C()) < 2f && Near(map.EditorSpin, 180f, 1f),
                "걸으면 내 자리를 따라가고 · 남쪽을 보면 남쪽이 위");
            Do(() => { map?.EditorSetMe((float)MsLat, (float)MsLon); R0926FriendsMap.EditorSetHeading(90f); });
            Sleep(1.6f);

            // 6) + 는 방향 보기 그대로 (내 자리를 붙잡고)
            Do(() => { zBefore = map.EditorZoom; map.ZoomIn(); });
            Wait(() => map != null && !map.EditorAnimating, 3f, "확대 끝");
            Sleep(0.3f);
            Do(() => log.Add("  + : " + State()));
            Check(() => map != null && map.EditorHeadingUp && map.EditorZoom > zBefore * 1.3 && Vector2.Distance(Me(), C()) < 2f && Near(map.EditorSpin, 90f, 1f),
                "방향 보기 중 + — 그대로 돈 채 내 자리를 붙잡고 확대");
            Do(() => map?.ZoomOut());
            Wait(() => map != null && !map.EditorAnimating, 3f, "축소 끝");

            // 7) 손으로 끌면 — 끈 쪽으로 움직이고 방향 보기 끝 · 북쪽으로 천천히
            Do(() =>
            {
                before = map.EditorScreenPoint(FrLat, FrLon);
                map.EditorDragBy(new Vector2(120f, 0f));
                after = map.EditorScreenPoint(FrLat, FrLon);
                log.Add($"  끌기: 친구 {before.x:0},{before.y:0} → {after.x:0},{after.y:0}");
            });
            Check(() => map != null && !map.EditorHeadingUp && Vector2.Distance(after - before, new Vector2(120f, 0f)) < 1.5f,
                "돌린 지도를 오른쪽으로 끌면 지도가 화면 오른쪽으로 · 방향 보기 끝");
            Sleep(1.6f);
            Do(() => log.Add("  끈 뒤: " + State()));
            Check(() =>
            {
                var tl = TilesLayer();
                return map != null && map.EditorSpin == 0f && map.EditorContent.localRotation == Quaternion.identity && map.EditorContent.rect.size == v
                    && tl != null && tl.localRotation == Quaternion.identity && tl.offsetMin == Vector2.zero && tl.offsetMax == Vector2.zero
                    && map.EditorLocateIcon.sprite != null && map.EditorLocateIcon.sprite.name == "r0926_i_pin";
            }, "끈 뒤 — 북쪽으로 돌아와 바탕 · 타일 층이 예전 그대로(돌지 않은 지도 창 크기) · 버튼은 핀 그림");
            Shot("mapspin_north");

            // 8) 다시 내 자리 → 방향 보기 → 또 누르면 북쪽
            Do(() => map?.LocateMe());
            Wait(() => map != null && !map.EditorAnimating, 4f, "내 자리로 이동 끝");
            Do(() => map?.LocateMe());
            Sleep(0.2f);
            Check(() => map != null && map.EditorHeadingUp, "끈 뒤에도 「내 위치」 두 번이면 다시 방향 보기");
            Do(() => map?.LocateMe());
            Sleep(1.6f);
            Do(() => log.Add("  세 번: " + State()));
            Check(() => map != null && !map.EditorHeadingUp && map.EditorSpin == 0f && Vector2.Distance(Me(), C()) < 2f, "방향 보기 중 「내 위치」 — 북쪽이 위로 (내 자리는 가운데 그대로)");

            // 9) 다른 곳으로 가면 방향 보기 끝
            Do(() => map?.LocateMe());
            Sleep(0.3f);
            Do(() =>
            {
                var go = typeof(R0926FriendsMap).GetMethod("GoToPlace", F);
                go?.Invoke(map, new object[] { new R0926Geo.Place { title = "시험 장소", address = "서울", kind = "place", lat = AwayLat, lon = AwayLon } });
            });
            Wait(() => map != null && !map.EditorAnimating, 4f, "장소로 이동 끝");
            Sleep(1.6f);
            Do(() => log.Add("  장소로: " + State()));
            Check(() => map != null && !map.EditorHeadingUp && map.EditorSpin == 0f && Vector2.Distance(map.EditorScreenPoint(AwayLat, AwayLon), C()) < 3f,
                "방향 보기 중 검색한 장소로 가면 — 방향 보기 끝 · 북쪽이 위 · 그 장소가 가운데");
            Do(() => map?.ClearDropPin());

            // 10) 방향을 못 읽는 기기 — 돌지 않는다
            Do(() => map?.LocateMe());
            Wait(() => map != null && !map.EditorAnimating, 4f, "내 자리로 이동 끝");
            Do(() => R0926FriendsMap.EditorSetHeading(-1f));
            Sleep(0.3f);
            Do(() => map?.LocateMe());
            Sleep(0.5f);
            Do(() => log.Add("  방향 없음: " + State()));
            Check(() => map != null && !map.EditorHeadingUp && map.EditorSpin == 0f, "방향을 못 읽는 기기에선 「내 위치」를 또 눌러도 돌지 않는다 (안내만)");

            // 11) 지도를 닫았다 열면 북쪽이 위
            Do(() => R0926FriendsMap.EditorSetHeading(90f));
            Sleep(0.3f);
            Do(() => map?.LocateMe());
            Sleep(1.2f);
            Check(() => map != null && map.EditorHeadingUp && Near(map.EditorSpin, 90f, 2f), "다시 방향 보기 (닫기 전)");
            Do(() => Modes()?.Show(0));
            Sleep(0.6f);
            Do(() => Modes()?.Show(1));
            Sleep(0.6f);
            Do(() => log.Add("  닫았다 열기: " + State() + $" · 지도 켜짐 {(map != null && map.isActiveAndEnabled)}"));
            Check(() => map != null && !map.EditorHeadingUp && map.EditorSpin == 0f && map.EditorContent.localRotation == Quaternion.identity
                && TilesLayer() != null && TilesLayer().localRotation == Quaternion.identity && map.EditorLocateIcon.sprite.name == "r0926_i_pin",
                "지도를 닫았다 열면 — 북쪽이 위 · 버튼은 핀 그림");

            Do(() => { MsFinish(); log.Add("  끝: 미리보기 각도 · 꽂은 핀 · 내 위치 되돌림"); });
        }
    }
}
