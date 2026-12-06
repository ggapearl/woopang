using System;
using UnityEngine;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-06 대표님 「화살표 방향은 온전히 유지하고 그게 그 화살표와 오브젝트 방향이 다를 때는 한번 적당히 그 오브젝트를 제대로 방향이 맞도록 유도,
        //  다시 그 오브젝트만 gps 호출하거나 할 수는 없나?」
        //  realign : 안내하는 오브젝트가 좌표 방향과 30° 어긋나 있으면(놓던 순간 방위가 틀린 앵커처럼) 2초 뒤 그 오브젝트만 좌표 자리로 다시 놓는다
        //            · 2초 안에는 그대로 · 다른 오브젝트는 그대로 · 화살표 셈은 그대로 · 30초 쉬기 · 10° 는 그대로 · 30m 안은 그대로 · 한 안내에 3번까지
        //            · 좌표로만 안내(지도 핀)해도 그 자리에서 찾은 오브젝트를 다시 놓는다
        //  에디터에는 AR 앵커가 없어 다시 놓기(CustomARGeospatialCreatorAnchor.Realign)는 「방위가 맞는 앵커가 놓일 자리」(가상 위치 · 월드 +z 북쪽)로 바로 옮긴다
        private static bool raRun;
        private static CustomARGeospatialCreatorAnchor raA;
        private static Target raT;
        private static double raLat0, raLon0, raAlt0, raTLat0, raTLon0;
        private static float? raHeading0;

        private static void RaFinish()
        {
            if (!raRun) return;
            raRun = false;
            R0926GuideArrow.Stop();
            R0926Notch.EditorHeading = raHeading0;
            if (raT != null) { raT.gpsLatitude = raTLat0; raT.gpsLongitude = raTLon0; }
            if (raA != null) raA.SetCoordinatesAndCreateAnchor(raLat0, raLon0, raAlt0);
            raA = null;
            raT = null;
        }

        private static void PlanRealign()
        {
            GameObject a = null, b = null;
            Target ta = null;
            CustomARGeospatialCreatorAnchor an = null;
            R0926GuideArrow ga = null;
            double tLat = 0, tLon = 0;
            float brg = 0f;
            int n0 = 0;
            Vector3 bPos = default;
            string name = "";

            // 카메라가 보는 쪽(세워 들면 렌즈 · 눕히면 화면 위 — R0926GuideArrow.CamFlat 과 같게)의 방위 (월드 +z 북 · +x 동)
            float CamYaw()
            {
                var c = Camera.main.transform;
                Vector3 f = c.forward, u = c.up;
                var v = new Vector3(f.x + u.x, 0f, f.z + u.z);
                if (v.sqrMagnitude < 0.01f) v = new Vector3(f.x, 0f, f.z);
                return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            }
            // 카메라 방위에서 오른쪽으로 deg 도 · d 미터 — 이 오브젝트의 좌표로 정한다 (장소 좌표 · 인디케이터 좌표 같이)
            void Spot(float deg, float d)
            {
                var here = VirtualLocation.Instance;
                brg = CamYaw() + deg;
                double north = d * Math.Cos(brg * Math.PI / 180.0), east = d * Math.Sin(brg * Math.PI / 180.0);
                tLat = here.Latitude + north / 111320.0;
                tLon = here.Longitude + east / (111320.0 * Math.Cos(here.Latitude * Math.PI / 180.0));
                an.SetCoordinatesAndCreateAnchor(tLat, tLon, raAlt0);
                ta.gpsLatitude = tLat;
                ta.gpsLongitude = tLon;
            }
            // 좌표 방향에서 off 도 돌아간 자리에 둔다 — 놓던 순간 방위가 off 도 틀렸던 앵커처럼 (거리 · 높이는 그대로)
            void Skew(float off)
            {
                var cam = Camera.main.transform;
                Vector3 v = a.transform.position - cam.position;
                float y = v.y;
                v.y = 0f;
                float d = v.magnitude;
                Vector3 dir = Quaternion.Euler(0f, brg + off, 0f) * Vector3.forward;
                a.transform.position = cam.position + dir * d + Vector3.up * y;
            }
            // 오브젝트가 좌표 방향에서 몇 도 돌아가 있나 (오른쪽 +)
            float Off()
            {
                Vector3 v = a.transform.position - Camera.main.transform.position;
                return Mathf.DeltaAngle(brg, Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg);
            }
            float Gps() => (float)GeoHere.Meters(VirtualLocation.Instance.Latitude, VirtualLocation.Instance.Longitude, tLat, tLon);
            string St() => $"어긋남 {Off():0.0}° · 다시 놓음 {an.Realigned - n0}번 · 이번 안내 {ga.EditorAlignCount}번 · 화살표 셈 어긋남 {ga.EditorAlignOff:0.0}° · 좌표 {Gps():0}m · 안내 {(ga.EditorGuiding ? "중" : "끝")}";

            NmBoot(false);   // 가까이 카드는 조용히 — 이어 받기로 안내가 끝나지 않게
            NmWaitPlaces(2, true);
            Do(() =>
            {
                if (nmPicked.Count < 2) throw new Exception("AR 에 보이는 우팡 큐브가 2개 없다");
                a = nmPicked[0];
                b = nmPicked[1];
                ta = a.GetComponentInChildren<Target>(true);
                an = a.GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true) ?? a.GetComponentInParent<CustomARGeospatialCreatorAnchor>();
                if (ta == null || an == null) throw new Exception("큐브에 Target · 앵커가 없다");
                raRun = true;
                raA = an;
                raT = ta;
                raLat0 = an.Latitude; raLon0 = an.Longitude; raAlt0 = an.Altitude;
                raTLat0 = ta.gpsLatitude; raTLon0 = ta.gpsLongitude;
                raHeading0 = R0926Notch.EditorHeading;
                R0926Notch.EditorHeading = null;   // 방위 = 카메라 방향 (월드 +z 북) — 다시 놓은 자리와 같은 기준
                NmClearAround();
                NmPut(b, 12f, -25f);
                bPos = b.transform.position;
                ga = R0926GuideArrow.Instance;
                name = NmName(a);
                n0 = an.Realigned;
                NmPut(a, 50f, 10f);
                Spot(10f, 50f);
                a.transform.position = Camera.main.transform.position + Quaternion.Euler(0f, brg, 0f) * Vector3.forward * 50f + Vector3.up * -0.6f;
                Skew(30f);
            });
            Sleep(0.5f);
            Check(() => { log.Add("  준비: " + St()); return ga != null && an.CanRealign && Mathf.Abs(Off() - 30f) < 1f && Gps() > 45f && !ga.EditorGuiding && a.activeInHierarchy && ta.isActiveAndEnabled; },
                "준비: 큐브 A 의 좌표는 50m 앞 오른쪽 10° · 보이는 자리는 거기서 30° 더 돌아감 (놓던 순간 방위가 틀린 앵커처럼) · 큐브 B 는 12m 앞");
            Shot("ra_before");

            // 1) 목록에서 고른 것처럼 — 안내하는 오브젝트를 안다
            Do(() => R0926GuideArrow.Guide((float)tLat, (float)tLon, ta, name));
            Sleep(1.0f);
            Check(() => { log.Add("  1초: " + St()); return an.Realigned == n0 && Mathf.Abs(ga.EditorAlignOff - 30f) < 2f; },
                "1초 — 화살표 셈도 30° 어긋남을 본다 · 아직 그대로 (2초 넘게 어긋나야)");
            Sleep(2.0f);
            Check(() => { log.Add("  3초: " + St()); return an.Realigned == n0 + 1 && ga.EditorAlignCount == 1 && Mathf.Abs(Off()) < 2f && ga.EditorGuiding; },
                "3초 — 그 오브젝트만 좌표 자리로 다시 놓음 (어긋남 0° 가까이) · 안내는 그대로");
            Check(() => { float m = (b.transform.position - bPos).magnitude; log.Add($"  큐브 B 움직임 {m:0.00}m"); return m < 0.01f; }, "다른 오브젝트(B)는 그대로");
            Shot("ra_after");

            // 2) 30초 쉬기 — 바로 다시 어긋나도 그대로
            Do(() => Skew(-30f));
            Sleep(3.0f);
            Check(() => { log.Add("  다시 어긋남 3초: " + St()); return an.Realigned == n0 + 1 && Mathf.Abs(Off() + 30f) < 1f; },
                "한 번 고친 뒤 30초 안에는 다시 어긋나도 그대로 (이리저리 튀지 않게)");
            Do(() => ga.EditorAlignNow());
            Sleep(2.8f);
            Check(() => { log.Add("  30초 지난 셈 2.8초: " + St()); return an.Realigned == n0 + 2 && Mathf.Abs(Off()) < 2f; }, "30초가 지나면 다시 고친다");

            // 3) 조금(10°) 어긋난 것은 그대로
            Do(() => { ga.EditorAlignNow(); Skew(10f); });
            Sleep(3.0f);
            Check(() => { log.Add("  10° 3초: " + St()); return an.Realigned == n0 + 2 && Mathf.Abs(Off() - 10f) < 1f; }, "15° 안쪽(10°)은 그대로");

            // 4) 한 안내에 3번까지
            Do(() => { ga.EditorAlignNow(); Skew(30f); });
            Sleep(2.8f);
            Check(() => { log.Add("  세 번째: " + St()); return an.Realigned == n0 + 3 && ga.EditorAlignCount == 3; }, "세 번째도 고친다");
            Do(() => { ga.EditorAlignNow(); Skew(30f); });
            Sleep(3.0f);
            Check(() => { log.Add("  네 번째 시도 3초: " + St()); return an.Realigned == n0 + 3 && Mathf.Abs(Off() - 30f) < 1f; }, "한 안내에 3번까지 — 네 번째는 그대로");

            // 5) 좌표로만 안내(지도 핀 · 고를 때 AR 에 없던 곳) — 그 자리에서 찾은 오브젝트를 다시 놓는다 (새 안내는 횟수 새로)
            Do(() => { R0926GuideArrow.Stop(); R0926GuideArrow.Guide((float)tLat, (float)tLon, null, name); });
            Sleep(3.5f);
            Check(() => { log.Add("  좌표 안내 3.5초: " + St()); return an.Realigned == n0 + 4 && ga.EditorAlignCount == 1 && Mathf.Abs(Off()) < 2f; },
                "좌표로만 안내해도 그 자리에 뜬 오브젝트를 다시 놓는다 · 새 안내는 횟수 새로");

            // 6) 30m 안은 그대로 — GPS 가 흔들려 화살표 쪽이 더 틀릴 수 있다
            Do(() =>
            {
                R0926GuideArrow.Stop();
                Spot(10f, 22f);
                a.transform.position = Camera.main.transform.position + Quaternion.Euler(0f, brg, 0f) * Vector3.forward * 22f + Vector3.up * -0.6f;
                Skew(30f);
                R0926GuideArrow.Guide((float)tLat, (float)tLon, ta, name);
            });
            Sleep(3.0f);
            Check(() => { log.Add("  22m 3초: " + St()); return an.Realigned == n0 + 4 && Mathf.Abs(Off() - 30f) < 1f && ga.EditorGuiding; }, "30m 안은 다시 놓지 않는다");

            // 7) 안내가 끝나면 다시 놓지 않는다
            Do(() => { R0926GuideArrow.Stop(); Spot(10f, 50f); a.transform.position = Camera.main.transform.position + Quaternion.Euler(0f, brg, 0f) * Vector3.forward * 50f + Vector3.up * -0.6f; Skew(30f); });
            Sleep(3.0f);
            Check(() => { log.Add("  안내 없음 3초: " + St()); return an.Realigned == n0 + 4 && !ga.EditorGuiding; }, "안내 중이 아니면 다시 놓지 않는다");

            // 되돌리기
            Do(RaFinish);
            Check(() => !raRun && an.Latitude == raLat0 && an.Longitude == raLon0 && ta.gpsLatitude == raTLat0 && !ga.EditorGuiding, "되돌림 — A 좌표 처음대로 · 안내 없음");
        }
    }
}
