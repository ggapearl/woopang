using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using UnityEngine;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「친구의 경우 10m 거리에 있는데 '하늘보기' 상태에서 해당 친구가 1km 로 발생하는데 의도한건가? 그냥 실제로 '근처장소' 에서 위치하는
        //  친구목록에 따른 거리가 발생하도록 하면 될 것 같거든?」 — 하늘 친구 장 · 노치의 거리가 목록(근처 장소)의 친구 줄과 같은지.
        //  예전엔 서버가 정확한 자리(precise)를 줘도 하늘 장이 받지 않아, 근처 사람 목록에 없는 친구는 1km 아래를 모두 '1km' 로 썼다.
        //  시험 서버 없이 — 친구 자리는 하늘 장과 목록(지도 친구)에 같은 값을 넣고, 지금 앱을 켠 친구는 근처 사람으로 넣는다
        private static void PlanSkyFriend()
        {
            const string Dead = "http://127.0.0.1:9";
            const string ModeKey = "P2PUserFilterMode";
            const string Near = "sf_near", Live = "sf_live", Grid = "sf_grid", Far = "sf_far";
            const BindingFlags S = BindingFlags.NonPublic | BindingFlags.Static;
            const BindingFlags I = BindingFlags.NonPublic | BindingFlags.Instance;
            var inv = CultureInfo.InvariantCulture;
            R0926SkyPages pg = null;
            R0926SkyWeather sky = null;
            P2PUserFilterPanel Panel() => UnityEngine.Object.FindAnyObjectByType<P2PUserFilterPanel>(FindObjectsInactive.Include);
            var modeWas = UserFilterMode.All;
            int prefWas = 1;
            double lat0 = 0, lon0 = 0;
            var listDist = new Dictionary<string, string>();
            var skyDist = new Dictionary<string, string>();

            // 내 자리에서 북쪽 n m · 동쪽 e m
            double Lat(double n) => lat0 + n / 111320.0;
            double Lon(double e) => lon0 + e / (111320.0 * Math.Cos(lat0 * Math.PI / 180.0));
            double NowUnix() => (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;

            // 하늘 친구 장 — 서버(/api/p2p/friends_map)가 준 것처럼. 지금 앱을 켠 친구(Live)의 서버 자리는 일부러 500m 남쪽(지난 자리)
            void PutSky(bool on)
            {
                var list = typeof(R0926SkyPages).GetField("friends", I).GetValue(pg) as IList;
                list.Clear();
                if (on)
                {
                    var rt = typeof(R0926SkyPages).GetNestedType("FriendsResp", BindingFlags.NonPublic);
                    string Fr(string id, double la, double lo, int ago, bool precise) =>
                        "{\"user_id\":\"" + id + "\",\"username\":\"" + id + "_one\",\"avatar_url\":\"\",\"lat\":" + la.ToString("F7", inv) + ",\"lon\":" + lo.ToString("F7", inv)
                        + ",\"ago\":" + ago + ",\"precise\":" + (precise ? "true" : "false") + "}";
                    var resp = JsonUtility.FromJson("{\"status\":\"ok\",\"sharing\":true,\"friends\":["
                        + Fr(Near, Lat(10.4), Lon(0), 60, true) + "," + Fr(Live, Lat(-500), Lon(0), 90, true) + ","
                        + Fr(Grid, Lat(-300), Lon(0), 100, false) + "," + Fr(Far, Lat(0), Lon(1430), 120, true) + "]}", rt);
                    foreach (var o in (Array)rt.GetField("friends").GetValue(resp)) list.Add(o);
                }
                var fv = typeof(R0926SkyPages).GetField("friendsVersion", I);
                fv.SetValue(pg, (int)fv.GetValue(pg) + 1);
                typeof(R0926SkyPages).GetField("nextFriends", I).SetValue(pg, on ? float.MaxValue : 0f);
            }
            // 목록의 지도 친구 (R0926FriendsMap.Shared) — 같은 자리 (예전 서버식 1km 칸 친구 Grid 는 하늘 장에만)
            void PutShared(bool on)
            {
                var shared = typeof(R0926FriendsMap).GetField("shared", S).GetValue(null) as List<R0926FriendsMap.SharedFriend>;
                shared.Clear();
                if (on)
                {
                    double now = NowUnix();
                    shared.Add(new R0926FriendsMap.SharedFriend { id = Near, name = Near + "_one", avatar = "", lat = Lat(10.4), lon = Lon(0), seenAt = now - 60 });
                    shared.Add(new R0926FriendsMap.SharedFriend { id = Live, name = Live + "_one", avatar = "", lat = Lat(-500), lon = Lon(0), seenAt = now - 90 });
                    shared.Add(new R0926FriendsMap.SharedFriend { id = Far, name = Far + "_one", avatar = "", lat = Lat(0), lon = Lon(1430), seenAt = now - 120 });
                }
                typeof(R0926FriendsMap).GetField("sharedUser", S).SetValue(null, on ? LoginManager.Instance?.CurrentUser?.id : null);
                typeof(R0926FriendsMap).GetField("sharedAt", S).SetValue(null, on ? float.MaxValue : float.NegativeInfinity);
                (typeof(R0926FriendsMap).GetField("SharedChanged", S)?.GetValue(null) as Action)?.Invoke();
            }
            // 지금 앱을 켠 친구 — 근처 사람으로 북쪽 25.4m (30초가 지나면 하늘 장이 근처 사람 자료를 믿지 않아 읽기 전마다 다시 넣는다)
            void PutLive()
            {
                string la = Lat(25.4).ToString("R", inv), lo = Lon(0).ToString("R", inv);
                P2PManager.Instance.InjectTestUsersData("{\"users\":[{\"user_id\":\"" + Live + "\",\"username\":\"" + Live + "_one\",\"latitude\":" + la + ",\"longitude\":" + lo + ",\"altitude\":0,\"distance\":25}]}");
            }
            // 목록 줄에 보이는 거리 글 — 지도 친구는 '1분 전 · 10m' 의 뒤, 지금 앱을 켠 사람은 줄 글의 숫자(m 아래 버림) 그대로 (R0926PlaceRows.FormatDistance)
            string ListText(string id)
            {
                var pl = Plm();
                if (pl == null) return null;
                foreach (var e in pl.ShownEntries)
                {
                    if (e.kind != PlaceListManager.EntryKind.Person || e.id != id) continue;
                    if (!string.IsNullOrEmpty(e.distanceText))
                    {
                        int k = e.distanceText.LastIndexOf(" · ", StringComparison.Ordinal);
                        return k >= 0 ? e.distanceText.Substring(k + 3) : e.distanceText;
                    }
                    int m = Mathf.FloorToInt(e.distance);
                    return m >= 1000 ? (m / 1000f).ToString("0.0") + "km" : m + "m";
                }
                return null;
            }
            string SkyText(string id)
            {
                if (pg == null) return null;
                for (int i = 0; i < 8; i++)
                {
                    string fid = pg.EditorFriendId(i);
                    if (fid == null) break;
                    if (fid == id) return pg.EditorFriendDist(i);
                }
                return null;
            }
            float Meters(string t)
            {
                if (string.IsNullOrEmpty(t)) return -1f;
                if (t.EndsWith("km") && float.TryParse(t.Substring(0, t.Length - 2), NumberStyles.Float, inv, out float km)) return km * 1000f;
                if (t.EndsWith("m") && float.TryParse(t.Substring(0, t.Length - 1), NumberStyles.Float, inv, out float m)) return m;
                return -1f;
            }
            string Show(Dictionary<string, string> d) => string.Join(" · ", new[] { Near, Live, Grid, Far }.Select(k => k + " '" + (d.TryGetValue(k, out var v) ? v : "-") + "'"));

            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Sleep(0.4f);
            Do(InputSystemRelease);
            Wait(() => P2PManager.Instance != null && Plm() != null && Panel() != null && VirtualLocation.Instance != null
                       && UnityEngine.Object.FindAnyObjectByType<R0926SkyPages>(FindObjectsInactive.Include) != null, 20f, "근처 사람 · 목록 · 하늘 판 준비");
            Do(() =>
            {
                P2PManager.EditorBase = Dead;
                R0926FriendsMap.EditorBase = Dead;
                R0926HuntApi.EditorBase = Dead;
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                SfLogin(true, "sf_me");
                pg = UnityEngine.Object.FindAnyObjectByType<R0926SkyPages>(FindObjectsInactive.Include);
                sky = UnityEngine.Object.FindAnyObjectByType<R0926SkyWeather>(FindObjectsInactive.Include);
                modeWas = Panel().GetCurrentFilterMode();
                prefWas = PlayerPrefs.GetInt(ModeKey, 1);
                Panel().SetFilterModeExternal(UserFilterMode.All);
                lat0 = VirtualLocation.Instance.Latitude;
                lon0 = VirtualLocation.Instance.Longitude;
                PutSky(true);
                PutShared(true);
                PutLive();
            });
            Check(() => pg != null && sky != null, "준비: 하늘 판 · 친구 넷(10.4m · 지금 앱을 켠 친구 · 예전 서버식 1km 칸 · 1.43km)");

            // 1) 목록(근처 장소) — 친구 줄의 거리
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.2f);
            Do(() => { PutLive(); Plm()?.UpdateUI(); });
            Sleep(1.2f);
            Do(() =>
            {
                listDist.Clear();
                foreach (var id in new[] { Near, Live, Far }) { var t = ListText(id); if (t != null) listDist[id] = t; }
                log.Add("  목록: " + Show(listDist));
            });
            Shot("skyfriend_list");
            Check(() => listDist.ContainsKey(Near) && listDist.ContainsKey(Live), "목록에 10.4m 친구 · 지금 앱을 켠 친구 줄");
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            Wait(() => !Active("ListPanel"), 4f, "목록 닫힘");

            // 2) 하늘을 본다 — 친구 장
            Do(() =>
            {
                typeof(R0926SkyWeather).GetField("collapsed", I)?.SetValue(sky, false);
                PutLive();
                AimCamera(-45f, 0f);
            });
            Wait(() => SkyText(Near) != null && SkyText(Live) != null && SkyText(Far) != null && SkyText(Grid) != null, 15f, "하늘 판 · 친구 장 넷");
            Do(() => pg.EditorGo(R0926SkyPages.Kind.Friends));
            Sleep(1.2f);
            Do(PutLive);
            Sleep(1.2f);   // 하늘 장은 1초마다 다시 센다
            Do(() =>
            {
                skyDist.Clear();
                foreach (var id in new[] { Near, Live, Grid, Far }) { var t = SkyText(id); if (t != null) skyDist[id] = t; }
                var r0 = SkyRow(pg, R0926SkyPages.Kind.Friends, 0);
                var ni = R0926SkyPages.NotchItems.Find(i => i.kind == R0926SkyPages.Kind.Friends);
                log.Add("  하늘: " + Show(skyDist) + " · 첫 줄 '" + (r0?.title != null ? r0.title.text : "-") + "' '" + (r0?.right != null ? r0.right.text : "-") + "' · 노치 친구 장 '" + ni.text + "'");
            });
            Shot("skyfriend_board");

            Check(() => skyDist.TryGetValue(Near, out var t) && t != "1km" && Mathf.Abs(Meters(t) - 10.4f) <= 1.5f,
                "10.4m 앞 친구 (근처 사람 목록에 없음 · 서버가 준 정확한 자리) — 하늘 친구 장 '10m' (예전 '1km')");
            Check(() => skyDist.TryGetValue(Near, out var s) && listDist.TryGetValue(Near, out var l) && s == l, "그 친구 — 하늘 거리 = 목록(근처 장소) 친구 줄 거리");
            Check(() => skyDist.TryGetValue(Live, out var t) && Mathf.Abs(Meters(t) - 25.4f) <= 2f,
                "지금 앱을 켠 친구 — 하늘도 지금 자리(약 25m · AR 에 떠 있으면 카메라 거리) — 서버의 지난 자리(500m)가 아님");
            Check(() => skyDist.TryGetValue(Live, out var s) && listDist.TryGetValue(Live, out var l) && s == l, "지금 앱을 켠 친구 — 하늘 거리 = 목록 거리");
            Check(() => skyDist.TryGetValue(Far, out var s) && s == "1.4km" && (!listDist.TryGetValue(Far, out var l) || l == s),
                "1.43km 친구 — 하늘 '1.4km' (목록처럼 소수 한 자리 · 목록 거리 칸 안이면 목록과 같음)");
            Check(() => skyDist.TryGetValue(Grid, out var s) && s == "1km", "예전 서버식 약 1km 칸 자리(정확한 자리 아님) — 친구 지도처럼 '1km'");
            Check(() =>
            {
                var r0 = SkyRow(pg, R0926SkyPages.Kind.Friends, 0);
                var ni = R0926SkyPages.NotchItems.Find(i => i.kind == R0926SkyPages.Kind.Friends);
                string first = pg.EditorFriendDist(0);
                return first != null && r0?.right != null && r0.right.text == first && ni.text == first && pg.EditorFriendId(0) == Near;
            }, "판의 첫 줄(마지막 접속이 가장 가까운 친구) · 노치의 친구 장 거리 글도 같은 값");

            // 정리
            Do(() =>
            {
                PutShared(false);
                PutSky(false);
                P2PManager.Instance.RemoveTestUserAvatar(Live);
                Panel().SetFilterModeExternal(modeWas);
                PlayerPrefs.SetInt(ModeKey, prefWas);
                PlayerPrefs.Save();
                SfLogin(false);
                P2PManager.EditorBase = null;
                R0926FriendsMap.EditorBase = null;
                R0926HuntApi.EditorBase = null;
                AimCamera(0f, 0f);
                Plm()?.UpdateUI();
            });
            Sleep(1.2f);
            Check(() => SkyText(Near) == null && SkyText(Live) == null && ListText(Near) == null && ListText(Live) == null, "정리 — 시험 친구가 하늘 장 · 목록에 남지 않는다");
        }
    }
}
