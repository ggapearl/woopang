using System;
using System.Globalization;
using UnityEngine;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-08 · 12-09 대표님 사람 길안내
        //  · 「사용자 길안내 하는 경우에 인디케이터 하이라이트 되는 게 다른 오브젝트이름으로 하이라이트가 되는 경우가 있는데 … 오브젝트 보이는 부분으로 안내할 수 있도록」
        //  · 「실제 이용하고 있는 사람일 경우에는 해당 프로필의 디바이스 위치를 실시간으로 반영 … 사람을 접했을 때는 'ㅇㅇㅇ님을 만났어요' … 10m 이내면 도착한 것으로」
        //  → 지금 앱을 켠 사람은 아이디로 따라간다(R0926GuideArrow.GuidePerson — 자리가 바뀌면 안내도 · 강조는 그 사람 원만) · 10m 에서 「ㅇㅇㅇ님을 만났어요」
        //    앱을 꺼 둔 친구는 마지막 자리로 · 「도착했어요」 · 좌표로만 안내할 땐 이름이 같은 것만 강조. 「발견한 장소」 카드도 사람은 10m · 「만난 사람」 (시험 서버 없이)
        private static bool pgRun, pgMoved;
        private static Target pgCube;
        private static double pgLat0, pgLon0;
        private static UserFilterMode pgFilterWas = UserFilterMode.All;

        private static void PgFinish()
        {
            if (!pgRun) return;
            pgRun = false;
            R0926GuideArrow.Stop();
            R0926GuideArrow.EditorForceAr = false;
            R0926Notch.EditorHeading = null;
            if (pgMoved && pgCube != null) { pgCube.gpsLatitude = pgLat0; pgCube.gpsLongitude = pgLon0; }
            pgMoved = false;
            pgCube = null;
            var pm = P2PManager.Instance;
            if (pm != null)
            {
                pm.RemoveTestUserAvatar("pg1");
                pm.RemoveTestUserAvatar("pg2");
                if (pm.GetUserFilterMode() != pgFilterWas) pm.SetUserFilterMode(pgFilterWas);
            }
            P2PManager.EditorBase = null;
            R0926FriendsMap.EditorBase = null;
            R0926HuntApi.EditorBase = null;
        }

        private static void PlanPersonGuide()
        {
            const string Dead = "http://127.0.0.1:9";
            var inv = CultureInfo.InvariantCulture;
            P2PManager pm = null;
            OffScreenIndicator ind = null;
            R0926GuideArrow ga = null;
            GameObject cube = null, av1 = null, av2 = null;
            Target t1 = null, t2 = null;

            // 가상 위치에서 북쪽 · 동쪽으로 몇 m
            void At(double north, double east, out double lat, out double lon)
            {
                var v = VirtualLocation.Instance;
                lat = v.Latitude + north / 111320.0;
                lon = v.Longitude + east / (111320.0 * Math.Cos(v.Latitude * Math.PI / 180.0));
            }
            // 근처 사람 목록이 새로 온 것처럼 (5초마다 오는 그것) — 한 번에 온 사람만 남는다
            void Users(params (string id, double north, double east)[] us)
            {
                var sb = new System.Text.StringBuilder("{\"users\":[");
                for (int i = 0; i < us.Length; i++)
                {
                    At(us[i].north, us[i].east, out double la, out double lo);
                    double d = Math.Sqrt(us[i].north * us[i].north + us[i].east * us[i].east);
                    if (i > 0) sb.Append(',');
                    sb.Append(string.Format(inv,
                        "{{\"user_id\":\"{0}\",\"username\":\"{0}\",\"latitude\":{1:0.0000000},\"longitude\":{2:0.0000000},\"altitude\":0,\"avatar_url\":\"\",\"avatar_glb_url\":\"\",\"distance\":{3:0.0},\"visibility_mode\":\"public\"}}",
                        us[i].id, la, lo, d));
                }
                pm.InjectTestUsersData(sb.Append("]}").ToString());
            }
            GameObject Avatar(string id) => pm.GetActiveAvatars().TryGetValue(id, out var go) && go != null && go.activeInHierarchy ? go : null;
            string Held() => ind == null || ind.Held == null ? "없음" : ind.Held == t1 ? "pg1 원" : ind.Held == t2 ? "pg2 원" : ind.Held == pgCube ? "큐브(" + pgCube.PlaceName + ")" : "다른 것(" + ind.Held.PlaceName + ")";
            string Label() => System.Text.RegularExpressions.Regex.Replace(ga != null ? ga.EditorLabel ?? "" : "", "<[^>]+>", "");
            string St() => $"안내 {(ga.EditorGuiding ? "중" : "끝")} · 따라가는 사람 {ga.EditorPerson ?? "없음"} · 대상 {(ga.EditorTarget == null ? "없음" : ga.EditorTarget == t1 ? "pg1 원" : ga.EditorTarget.PlaceName)} · 강조 {Held()} · {ga.EditorMeters:0.0}m · 방향 {ga.EditorYaw:0}° · 글 「{Label()}」";

            NmBoot(true);
            NmWaitPlaces(1, true);
            Wait(() => P2PManager.Instance != null && VirtualLocation.Instance != null && Camera.main != null && R0926GuideArrow.Instance != null, 20f, "근처 사람 · 가상 위치 · 카메라 · 길안내");
            Do(() =>
            {
                pgRun = true;
                pm = P2PManager.Instance;
                P2PManager.EditorBase = Dead;   // 운영 서버에 시험 아이디로 묻지 않게 (5초마다 오는 목록은 시험이 대신)
                R0926FriendsMap.EditorBase = Dead;
                R0926HuntApi.EditorBase = Dead;
                pgFilterWas = pm.GetUserFilterMode();
                if (pgFilterWas != UserFilterMode.All) pm.SetUserFilterMode(UserFilterMode.All);   // 플레이 동안만 (저장값은 그대로)
                R0926Notch.EditorHeading = 0f;   // 북쪽을 보고 있다
                ind = UnityEngine.Object.FindAnyObjectByType<OffScreenIndicator>();
                ga = R0926GuideArrow.Instance;
                if (nmPicked.Count < 1) throw new Exception("AR 에 보이는 우팡 큐브가 없다");
                cube = nmPicked[0];
                pgCube = cube.GetComponentInChildren<Target>(true);
                Users(("pg1", 30, 0));
            });
            Sleep(0.8f);
            Do(() =>
            {
                av1 = Avatar("pg1");
                t1 = av1 != null ? av1.GetComponentInChildren<Target>(true) : null;
                // 이름이 다른 큐브를 그 사람 자리 1.4m 옆으로 (좌표만) — 「다른 오브젝트이름으로 하이라이트」를 재현하는 자리
                pgLat0 = pgCube.gpsLatitude; pgLon0 = pgCube.gpsLongitude; pgMoved = true;
                At(31, 1, out double la, out double lo);
                pgCube.gpsLatitude = la; pgCube.gpsLongitude = lo;
                log.Add($"  pg1 원 {(av1 != null ? "있음" : "없음")} · 원의 Target 이름 「{t1?.PlaceName}」 아이디 「{t1?.placeId}」 · 옆 큐브 「{pgCube.PlaceName}」");
            });
            Check(() => av1 != null && t1 != null && ind != null && ga != null && pgCube != null, "준비: 30m 북쪽에 지금 앱을 켠 사람 pg1 · 그 옆 1.4m 에 이름이 다른 큐브");
            Check(() => R0926GuideArrow.IsLive("pg1") && !R0926GuideArrow.IsLive("pg_off"), "지금 앱을 켠 사람(pg1)과 꺼 둔 친구(pg_off)를 가린다");

            // 1) 지금 앱을 켠 사람 — 아이디로 따라간다 · 강조는 그 사람 원
            Do(() =>
            {
                At(30, 0, out double la, out double lo);
                log.Add("  안내 시작 " + R0926GuideArrow.GuidePerson("pg1", (float)la, (float)lo, "@pg1"));
            });
            Sleep(1.2f);
            Check(() => { log.Add("  " + St()); return ga.EditorGuiding && ga.EditorPerson == "pg1" && ga.EditorTarget == t1; }, "사람 길안내 — 그 사람(pg1)을 따라가고, 대상은 그 사람의 AR 원");
            Check(() => ind.Held == t1, "강조는 그 사람 원만 — 1.4m 옆의 이름이 다른 큐브가 아님 (12-08)");
            Check(() => Mathf.Abs(ga.EditorMeters - 30f) < 2f && Mathf.Abs(Mathf.DeltaAngle(ga.EditorYaw, 0f)) < 12f, "거리 30m · 방향 앞(북쪽)");
            Shot("pg_start");

            // 2) 그 사람이 움직였다 (다음 목록에 새 자리) — 안내도 그 자리로
            Do(() => Users(("pg1", 0, 30)));
            Sleep(1.2f);
            Check(() =>
            {
                At(0, 30, out double la, out double lo);
                log.Add("  움직인 뒤: " + St() + $" · 안내 좌표 차이 {Math.Abs(ga.EditorLat - la) * 111320:0.0}m/{Math.Abs(ga.EditorLon - lo) * 88000:0.0}m");
                return Math.Abs(ga.EditorLat - la) < 2e-5 && Math.Abs(ga.EditorLon - lo) < 2e-5 && Mathf.Abs(ga.EditorMeters - 30f) < 2f;
            }, "그 사람이 움직이면 안내도 지금 자리로 (실시간 · 12-09)");
            Check(() => Mathf.Abs(Mathf.DeltaAngle(ga.EditorYaw, 90f)) < 15f && ga.EditorTarget == t1 && ind.Held == t1, "방향이 오른쪽(동쪽)으로 바뀌고 · 강조는 그대로 그 사람 원");
            Shot("pg_follow");

            // 3) 10m 안 — 「pg1님을 만났어요」 (장소의 「도착했어요」 대신) · 「발견한 장소」 카드가 같은 사람을 또 띄우지 않게
            Do(() => Users(("pg1", 7, 0)));
            Wait(() => ga.EditorArrived, 4f, "10m 안 — 만남");
            Check(() => { log.Add("  만남: " + St()); return ga.EditorArrived && Label() == "pg1님을 만났어요"; }, "10m 안(7m)이면 도착 — 「pg1님을 만났어요」 (@ 없이 · 장소의 「도착했어요」 아님 · 12-09)");
            Check(() => nmModal.EditorDismissed(av1), "만난 사람은 「발견한 장소」 카드로 다시 띄우지 않는다 (만남은 한 번)");
            Shot("pg_met");
            Do(() => R0926GuideArrow.Stop());
            Sleep(0.4f);

            // 4) 앱을 꺼 둔 친구(지도의 마지막 자리) — 따라가지 않고 그 자리로 · 옆 큐브를 강조하지 않는다 · 「도착했어요」
            Do(() =>
            {
                At(32, 0, out double la, out double lo);   // 큐브 1.4m 옆
                R0926GuideArrow.GuidePerson("pg_off", (float)la, (float)lo, "@pg_off");
            });
            Sleep(1.4f);
            Check(() => { log.Add("  꺼 둔 친구: " + St()); return ga.EditorGuiding && ga.EditorPerson == null && ind.Held == null; }, "앱을 꺼 둔 친구 — 마지막 자리로만 (따라가지 않음) · 옆의 이름이 다른 큐브를 강조하지 않음");
            Do(() =>
            {
                R0926GuideArrow.Stop();
                At(3, 0, out double la, out double lo);
                R0926GuideArrow.GuidePerson("pg_off", (float)la, (float)lo, "@pg_off");
            });
            Wait(() => ga.EditorArrived, 4f, "마지막 자리 도착");
            Check(() => { log.Add("  꺼 둔 친구 도착: " + St()); return ga.EditorArrived && Label().StartsWith("도착했어요") && Label().Contains("@pg_off"); }, "앱을 꺼 둔 친구의 마지막 자리는 「도착했어요 @pg_off」 (만난 게 아니다)");
            Do(() => R0926GuideArrow.Stop());
            Sleep(0.4f);

            // 5) 좌표로만 안내(지도 핀) — 이름이 같은 것만 강조
            Do(() => R0926GuideArrow.Guide((float)pgCube.gpsLatitude, (float)pgCube.gpsLongitude, null, "지도 핀"));
            Sleep(1.4f);
            Check(() => { log.Add("  지도 핀: " + St()); return ga.EditorGuiding && ind.Held == null; }, "지도 핀(이름이 다른 곳)으로 안내 — 그 자리의 큐브를 강조하지 않는다 (12-08)");
            Do(() =>
            {
                R0926GuideArrow.Stop();
                R0926GuideArrow.Guide((float)pgCube.gpsLatitude, (float)pgCube.gpsLongitude, null, " " + pgCube.PlaceName + " ");
            });
            Wait(() => ind.Held == pgCube, 2.5f, "이름이 같은 곳 강조");
            Check(() => { log.Add("  같은 이름: " + St()); return ind.Held == pgCube; }, "이름이 같은 곳(띄어쓰기만 다름)으로 좌표 안내 — 그 큐브를 강조");
            Do(() => R0926GuideArrow.Stop());
            Sleep(0.4f);

            // 5-1) 좌표로 안내하다 그 자리에서 찾은 같은 이름의 오브젝트가 AR 에 보이면 — 화살표 · 거리는 그 오브젝트 쪽 (나침반 방위가 틀려도)
            //      12-10 효딩쓰 전달 사진 9106 「홍대입구3번출구 160m 마커는 화면 가운데 앞쪽에 있는데 핑크 화살표는 왼쪽 위」
            Do(() =>
            {
                At(25, -10, out double la, out double lo);   // 좌표로는 왼쪽 앞 (약 -22°) · 27m
                pgCube.gpsLatitude = la; pgCube.gpsLongitude = lo;
                NmPut(cube, 6f, 40f);                          // AR 에선 오른쪽 40° · 6m 에 보인다
                R0926GuideArrow.EditorForceAr = true;
                R0926GuideArrow.Guide((float)la, (float)lo, null, pgCube.PlaceName);
            });
            Wait(() => ind.Held == pgCube && Mathf.Abs(Mathf.DeltaAngle(ga.EditorYaw, 40f)) < 5f, 3f, "보이는 오브젝트 쪽");
            Check(() => { log.Add("  보이는 쪽: " + St()); return ind.Held == pgCube && Mathf.Abs(Mathf.DeltaAngle(ga.EditorYaw, 40f)) < 5f && Mathf.Abs(ga.EditorMeters - 6f) < 0.6f; },
                "좌표 안내라도 그 자리의 같은 이름 오브젝트가 AR 에 보이면 화살표 · 거리는 그 오브젝트 쪽 (40° · 6m — 좌표 방위 -22° · 27m 가 아님)");
            Shot("pg_visible");
            Do(() => { R0926GuideArrow.Stop(); R0926GuideArrow.EditorForceAr = false; NmPut(cube, 40f); });
            Sleep(0.4f);

            // 6) 「발견한 장소」 카드 — 사람은 10m 안이면 「만난 사람 · pg2님을 만났어요」 (장소는 그대로 4m)
            Do(() =>
            {
                pm.RemoveTestUserAvatar("pg1");
                if (pgMoved && pgCube != null) { pgCube.gpsLatitude = pgLat0; pgCube.gpsLongitude = pgLon0; pgMoved = false; }
                nmModal.EditorForget();
                NmClearAround();   // 카드 깨우기 · 처음부터 6m 안에 있던 것은 멀리
                Users(("pg2", 10.8, 0));
            });
            Sleep(0.8f);
            Do(() => { av2 = Avatar("pg2"); t2 = av2 != null ? av2.GetComponentInChildren<Target>(true) : null; });
            Sleep(1.5f);
            Check(() => { log.Add($"  pg2 10.8m: 카드 {nmModal.EditorCount}개 · {nmModal.EditorMode}"); return av2 != null && nmModal.EditorCount == 0; }, "사람이 10m 밖(10.8m)이면 카드 없음");
            Do(() => Users(("pg2", 8, 0)));
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == av2, 4f, "사람 8m — 카드");
            Do(() => { if (nmModal.EditorCurrent != av2) log.Add("  카드가 안 뜬 까닭: " + NmWhy(av2)); });
            Sleep(0.6f);
            Check(() =>
            {
                log.Add($"  카드: 꼬리표 「{nmModal.EditorDistance}」 · 제목 「{nmModal.EditorTitle.Replace("\n", " / ")}」");
                return nmModal.EditorMode == "Found" && nmModal.EditorDistance.StartsWith("만난 사람 · ") && System.Text.RegularExpressions.Regex.Replace(nmModal.EditorTitle, "<[^>]+>", "") == "pg2님을\n만났어요";
            }, "사람 10m 안(8m) — 「만난 사람 · 8.0m」 · 「pg2님을 / 만났어요」 (예전엔 4m · 「바로 근처에 있습니다」)");
            Shot("pg_card");
            Do(() => pm.RemoveTestUserAvatar("pg2"));
            Wait(() => nmModal.EditorCount == 0, 1.5f, "사람 사라짐");

            Do(PgFinish);
            Check(() => !pgRun && P2PManager.EditorBase == null && !ga.EditorGuiding && R0926Notch.EditorHeading == null, "되돌림 — 시험 사람 · 큐브 좌표 · 방위 · 시험 서버 주소");
        }
    }
}
