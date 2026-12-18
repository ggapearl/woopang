using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-18 릴레이 보물찾기 시연 (relay · relayvideo) — 대표님 「해당 내용 플레이하는 모습 캡쳐해서 … 제안서에 추가 · 해당 게임하는 모습 화면 영상으로」.
    /// 시험 서버(5099, RELAY_DEMO=1)에 미리 넣은 예산 코스(자유 순서 · 미션 · 팀 2~4명, 4번째 줄 JSON)로
    /// 코드 입력 → 환영 안내 · 규칙 · 상품 → 팀 만들기(플레이 시간 안내) → 팀원 둘 참가 요청 · 수락 → 출발 → 지도(팀원 위치 · 인증 상태)
    /// → 추사고택 AR 보물 두 번 톡톡 → 주관식 문제(서연이 먼저 맞힘 → 나 → 지호) → 통과 → 이동 중 잠금 → 마지막 구수한 농장 → 완주 카드(스위트룸)
    /// → 운영자 화면(코스 · 팀 현황 · 상품)까지. 나는 hunt_test_r1(민준, 이 기기), 팀원은 시험 서버에 직접(서로 다른 기기 번호).
    /// 편집기는 AR 앵커를 고정 기준점으로 놓으므로 상자는 카메라 앞으로 옮겨 찍는다. relayvideo 는 30프레임 고정으로 매 프레임 저장(PvTick).
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string RlDev = "http://127.0.0.1:5099";
        private const string RlMe = "hunt_test_r1", RlR2 = "hunt_test_r2", RlR3 = "hunt_test_r3", RlAdmin = "hunt_test_admin";
        private static string relaySeedPath;
        private static bool relayRun, rlVideo;
        private static RlSeed rlSeed;

        // 편집기 쪽에선 SimpleJSON 형식 이름을 쓰지 않는다 — TextMateSharp 에도 같은 이름이 있어 모호하다 (CS0433)
        [Serializable] private class RlSeedPoint { public int id; public string name; public double lat, lon; public string answer; }
        [Serializable] private class RlSeed { public int course_id; public string code; public RlSeedPoint[] points; }
        [Serializable] private class RlReply { public bool ok; public string result, error, point_state; }
        [Serializable] private class RlTeamRef { public int id; public string code; }
        [Serializable] private class RlTeamReply { public bool ok; public string error; public RlTeamRef team; }

        private static R0926Relay Rl() => R0926Relay.I;
        private static string RlView() => R0926Relay.I != null && R0926Relay.I.isActiveAndEnabled ? R0926Relay.I.EditorView : "";
        private static T RlF<T>(object o, string f) where T : class => o == null ? null : o.GetType().GetField(f, NPI)?.GetValue(o) as T;
        private static int RlPid(int i) => rlSeed.points[i].id;
        private static string RlDevice(string u) => u == RlMe ? SystemInfo.deviceUniqueIdentifier : "demo-" + u;
        private static string RlNum(double v) => v.ToString("0.0000000", System.Globalization.CultureInfo.InvariantCulture);
        private static string RlStr(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        // 그 지점에서 북쪽 n m · 동쪽 e m
        private static void RlAt(int i, float n, float e, out double lat, out double lon)
        {
            var p = rlSeed.points[i];
            lat = p.lat + n / 111320.0;
            lon = p.lon + e / (111320.0 * Math.Cos(p.lat * Math.PI / 180.0));
        }

        private static void RlGo(int i, float n, float e)
        {
            RlAt(i, n, e, out double lat, out double lon);
            VirtualLocation.Instance.SetCoordinates((float)lat, (float)lon);
        }

        private static RlReply RlApi(string user, string path, string body = null)
        {
            string r = DevSend(user, path, body);
            if (string.IsNullOrEmpty(r)) return null;
            try { return JsonUtility.FromJson<RlReply>(r); } catch { log.Add("  시험 서버 대답 못 읽음 " + path); return null; }
        }
        private static string RlCode(RlReply r) => r == null ? "-" : !string.IsNullOrEmpty(r.result) ? r.result : !string.IsNullOrEmpty(r.error) ? r.error : r.ok ? "ok" : "?";

        private static string RlTeamPath(string tail) => "/api/relay/team/" + R0926RelaySession.TeamId + tail;

        private static void RlPos(string u, int i, float n, float e)
        {
            RlAt(i, n, e, out double lat, out double lon);
            RlApi(u, RlTeamPath("/pos"), "{\"lat\":" + RlNum(lat) + ",\"lon\":" + RlNum(lon) + ",\"acc\":6,\"speed_kmh\":3}");
        }

        // 그 팀원이 지점 i 에 서서 AR 보물을 열고 정답을 넣는다
        private static string RlSolve(string u, int i, bool answer = true)
        {
            RlAt(i, 2f, -1f, out double lat, out double lon);
            var ar = RlApi(u, RlTeamPath("/ar"), "{\"point_id\":" + RlPid(i) + ",\"lat\":" + RlNum(lat) + ",\"lon\":" + RlNum(lon)
                                                + ",\"acc\":5,\"mock\":false,\"device_id\":" + RlStr(RlDevice(u)) + ",\"speed_kmh\":0}");
            string res = RlCode(ar);
            if (!answer) return res;
            var an = RlApi(u, RlTeamPath("/answer"), "{\"point_id\":" + RlPid(i) + ",\"answer\":" + RlStr(rlSeed.points[i].answer)
                                                    + ",\"device_id\":" + RlStr(RlDevice(u)) + ",\"speed_kmh\":0}");
            return res + "/" + RlCode(an) + (an != null && !string.IsNullOrEmpty(an.point_state) ? ":" + an.point_state : "");
        }

        private static int RlMembers(string status)
        {
            var t = R0926RelaySession.Team;
            int n = 0;
            if (t != null) foreach (var m in t["members"].Children) if (m["status"] == status) n++;
            return n;
        }

        private static string RlPointState(int i)
        {
            var p = rlSeed != null ? R0926RelaySession.Point(RlPid(i)) : null;
            return p != null ? (string)p["state"] : "";
        }

        // 한 글자씩 — 글은 시험이 돌 때 정해진다 (코드 · 정답)
        private static void RlType(Action<string> set, Func<string> text, int every)
        {
            int k = -1, last = 0; string s = "";
            steps.Enqueue(() =>
            {
                if (k < 0) { k = 0; s = text() ?? ""; last = Time.frameCount - every; }
                if (Time.frameCount - last < every) return false;
                last = Time.frameCount;
                k++;
                set(s.Substring(0, Math.Min(k, s.Length)));
                if (k < s.Length) return false;
                k = -1;
                return true;
            });
        }

        private static void RlScroll(Func<ScrollRect> sr, float to, int frames) => RlScroll(sr, () => to, frames);

        private static void RlScroll(Func<ScrollRect> sr, Func<float> target, int frames)
        {
            float from = 1f, to = 0f; int start = -1;
            steps.Enqueue(() =>
            {
                var r = sr();
                if (r == null) return true;
                if (start < 0) { start = Time.frameCount; from = r.verticalNormalizedPosition; Canvas.ForceUpdateCanvases(); to = target(); }
                float k = frames <= 0 ? 1f : Mathf.Clamp01((Time.frameCount - start) / (float)frames);
                r.verticalNormalizedPosition = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
                if (k < 1f) return false;
                start = -1;
                return true;
            });
        }

        private static ScrollRect RlScrollRect() => RlF<ScrollRect>(Rl(), "scroll");

        // 편집기의 AR 앵커는 고정 기준점 자리 — 상자를 카메라 앞 dist m 로 옮기고 다른 AR 오브젝트는 숨긴다
        private static void RlPin(int pid, float dist, float side = 0f)
        {
            var go = R0926RelayTreasure.I != null ? R0926RelayTreasure.I.EditorObject(pid) : null;
            var cam = Camera.main;
            if (go == null || cam == null) { log.Add("  릴레이 상자 없음 " + pid); return; }
            Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
            go.transform.position = cam.transform.position + f * dist + cam.transform.right * side + Vector3.down * Mathf.Lerp(0.55f, 0.9f, Mathf.InverseLerp(4.2f, 9.5f, dist));
        }

        // 릴레이 상자 말고는 끈다 — 개인 장소(엄빠집 등) · 공공데이터 이름 · 가장자리 화살표가 촬영에 섞이지 않게.
        // 자리를 크게 옮기면 매니저가 근처 장소를 다시 띄우므로 촬영 내내 0.3초마다 (화살표 모드가 꺼진 곳 화살표를 붙들지 않게 DropDisabledArrows)
        private static int rlHideFrame;
        private static bool RlIsRelay(Transform t)
        {
            for (; t != null; t = t.parent) if (t.name.StartsWith("RelayTreasure_")) return true;
            return false;
        }

        private static void RlHideOthers()
        {
            bool was = OffScreenIndicator.DropDisabledArrows;
            OffScreenIndicator.DropDisabledArrows = true;
            try
            {
                foreach (var a in UnityEngine.Object.FindObjectsByType<CustomARGeospatialCreatorAnchor>(FindObjectsInactive.Exclude))
                    if (!RlIsRelay(a.transform)) a.gameObject.SetActive(false);
                foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude))
                    if (!RlIsRelay(t.transform)) t.gameObject.SetActive(false);
            }
            finally { OffScreenIndicator.DropDisabledArrows = was; }
        }

        private static void RlHideTick()
        {
            if (!relayRun || !EditorApplication.isPlaying) { EditorApplication.update -= RlHideTick; return; }
            if (Time.frameCount - rlHideFrame < 9) return;
            rlHideFrame = Time.frameCount;
            RlHideOthers();
            var addr = Find("LocationManagerPanel");   // 편집기 주소줄은 고정 기준점 동네(대흥면)라 틀린 주소 — 촬영 땐 끈다
            if (addr != null && addr.gameObject.activeSelf) addr.gameObject.SetActive(false);
        }

        private static void RlShot(string name) { if (!rlVideo) Shot(name); }

        // 시험 서버 — 출발 시각을 m 분 앞당긴다(걸린 시간이 실제처럼) · 그 지점 첫 인증을 pm 분 앞당긴다(10분 규칙)
        private static void RlBack(int m, int pointIdx = -1, int pm = 0)
        {
            string body = "{\"team_id\":" + R0926RelaySession.TeamId + ",\"minutes\":" + m
                        + (pointIdx >= 0 ? ",\"point_id\":" + RlPid(pointIdx) + ",\"point_minutes\":" + pm : "") + "}";
            log.Add("  시각 앞당김 " + m + "분" + (pointIdx >= 0 ? " · " + rlSeed.points[pointIdx].name + " 첫 인증 " + pm + "분 전" : "") + " " + RlCode(RlApi(RlMe, "/api/dev/relay_backdate", body)));
        }

        private static Button RlPointAction(int i)
        {
            var list = RlF<RectTransform>(Rl(), "pPoints");
            if (list == null) return null;
            foreach (Transform r in list)
            {
                if (!r.gameObject.activeSelf) continue;
                var n = r.Find("Top/Texts/Name")?.GetComponent<Text>();
                var a = r.Find("Action");
                if (n != null && n.text == rlSeed.points[i].name && a != null && a.gameObject.activeSelf) return a.GetComponent<Button>();
            }
            return null;
        }

        private static string RlActionLabel(int i)
        {
            var b = RlPointAction(i);
            return b != null ? b.transform.Find("Label")?.GetComponent<Text>()?.text ?? "" : "";
        }

        // t 가 화면 위에서 at 쯤 오게 하는 스크롤 위치(0~1)
        private static float RlPosOf(ScrollRect sr, Transform t, float at)
        {
            if (sr == null || t == null || sr.content == null) return 0.5f;
            Canvas.ForceUpdateCanvases();
            float ch = sr.content.rect.height, vh = sr.viewport != null ? sr.viewport.rect.height : ((RectTransform)sr.transform).rect.height;
            if (ch <= vh) return 1f;
            float y = -sr.content.InverseTransformPoint(t.position).y;   // 내용 위에서 아래로
            return Mathf.Clamp01(1f - (y - vh * at) / (ch - vh));
        }

        // 그 지점 줄이 화면 가운데쯤
        private static float RlRowPos(int i)
        {
            var list = RlF<RectTransform>(Rl(), "pPoints");
            if (list != null)
                foreach (Transform r in list)
                {
                    var n = r.Find("Top/Texts/Name")?.GetComponent<Text>();
                    if (n != null && n.text == rlSeed.points[i].name) return RlPosOf(RlScrollRect(), r, 0.45f);
                }
            return 0.5f;
        }

        private static R0926RelayHost RlHost() => UnityEngine.Object.FindAnyObjectByType<R0926RelayHost>(FindObjectsInactive.Include);

        private static void RelayFinish()
        {
            relayRun = false;
            EditorApplication.update -= RlHideTick;
            R0926RelaySession.EditorSpeedKmh = -1f;
            R0926HuntApi.EditorBase = null;
            R0926HuntApi.EditorTestUser = null;
            PlayerPrefs.DeleteKey("r0926_relay_team");
            if (rlSeed != null) PlayerPrefs.DeleteKey("r0926_relay_notice_" + rlSeed.course_id);
            PlayerPrefs.Save();
            pvRec = false;
            EditorApplication.update -= PvTick;
            Time.captureFramerate = 0;
        }

        private static void PlanRelay(bool video)
        {
            rlVideo = video;
            int Sec(float s) => Mathf.RoundToInt(s * 30f);
            Do(() =>
            {
                relayRun = true;
                rlSeed = JsonUtility.FromJson<RlSeed>(File.ReadAllText(relaySeedPath, System.Text.Encoding.UTF8));
                log.Add("  코스 " + rlSeed.course_id + " · 코드 " + rlSeed.code + " · 지점 " + rlSeed.points.Length);
                SessionState.SetBool(LoginReadyKey, true);   // 플레이를 끄면 덜어 둔 로그인 저장값을 되돌린다
                PlayerPrefs.DeleteKey("r0926_relay_team");
                R0926HuntApi.EditorBase = RlDev;
                R0926HuntApi.EditorTestUser = RlMe;
                R0926RelaySession.EditorSpeedKmh = 0f;
                R0926RelaySession.Forget();
                Backdrop("bg_yesan.png");
                DeviceFov();
                RlGo(0, -260f, -40f);   // 추사고택 남쪽 260m 주차장에서
                if (video) { pvDir = Path.Combine(dir, "frames"); Directory.CreateDirectory(pvDir); }
            });
            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Do(() => UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState()));
            Sleep(6f);
            Do(() =>
            {
                HidePrivatePlaces();
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                P2PManager.Instance?.RemoveTestUserAvatar("3");
                AimCamera(-3f, 0f);
                EditorApplication.update -= RlHideTick;
                EditorApplication.update += RlHideTick;
            });
            if (video) PromoRec(true);

            // ── 1. 보물찾기 → 릴레이 보물찾기 → 코드 → 환영 안내
            Do(() => R0926HuntDock.Instance?.Open());
            Wait(() => Rl() != null && Rl().isActiveAndEnabled, 10f, "보물찾기 카드");
            Sleep(1.4f);
            RlShot("relay_01_hub");
            Do(() => RlF<Button>(Rl(), "entryButton")?.onClick.Invoke());
            Wait(() => Rl().PageShowing && RlView() == "Entry", 6f, "릴레이 처음 쪽");
            Sleep(1.2f);
            RlShot("relay_02_entry");
            RlType(s => { var f = RlF<InputField>(Rl(), "codeInput"); if (f != null) f.text = s; }, () => rlSeed.code, 5);
            Sleep(0.6f);
            RlShot("relay_02b_code");
            Do(() => RlF<Button>(Rl(), "codeButton")?.onClick.Invoke());
            Wait(() => RlView() == "Welcome", 8f, "환영 안내");
            Sleep(1.6f);
            Check(() => RlView() == "Welcome" && (RlF<Text>(Rl(), "wTitle")?.text ?? "").Contains("예산") && (RlF<Text>(Rl(), "wWelcome")?.text ?? "").Contains("환영"),
                "코스 코드 → 환영 인사 · 제목(예산) · 규칙");
            RlShot("relay_03_welcome");
            RlScroll(RlScrollRect, 0.66f, Sec(1.4f));
            Sleep(1.8f);
            RlShot("relay_04_rules");
            RlScroll(RlScrollRect, 0.30f, Sec(1.4f));
            Sleep(1.8f);
            RlShot("relay_05_prize");
            RlScroll(RlScrollRect, 0f, Sec(1.2f));
            Sleep(1.4f);
            RlShot("relay_06_points");

            // ── 2. 팀 만들기 — 처음 한 번 플레이 가능 시간 안내
            RlType(s => Rl().EditorTeamName(s), () => "예산 탐험대", 4);
            Sleep(0.6f);
            Do(() => Rl().EditorPrimary());
            Wait(() => Rl().EditorNoticeShowing, 6f, "플레이 가능 시간 안내");
            Sleep(1.6f);
            Check(() => Rl().EditorNoticeShowing && (RlF<Text>(Rl(), "nHours")?.text ?? "").Contains("09:00"), "처음 시작 전 — 플레이 가능 시간 안내 (09:00~18:00)");
            RlShot("relay_07_notice");
            Do(() => Rl().EditorNoticeOk());
            Wait(() => RlView() == "Lobby", 8f, "대기실");
            Sleep(1.8f);
            RlShot("relay_08_lobby");
            Do(() => RlF<Button>(Rl(), "lCopy")?.onClick.Invoke());
            Sleep(1.6f);

            // ── 3. 팀원 둘이 팀 코드로 참가 요청 → 팀장 수락
            Do(() =>
            {
                string code = R0926RelaySession.Team["code"];
                RlApi(RlR2, "/api/relay/code", "{\"code\":" + RlStr(code) + "}");
                log.Add("  서연 참가 요청 " + RlCode(RlApi(RlR2, "/api/relay/join", "{\"code\":" + RlStr(code) + ",\"device_id\":" + RlStr(RlDevice(RlR2)) + "}")));
                R0926RelaySession.PollSoon();
            });
            Sleep(1.4f);
            Do(() =>
            {
                string code = R0926RelaySession.Team["code"];
                log.Add("  지호 참가 요청 " + RlCode(RlApi(RlR3, "/api/relay/join", "{\"code\":" + RlStr(code) + ",\"device_id\":" + RlStr(RlDevice(RlR3)) + "}")));
                R0926RelaySession.PollSoon();
            });
            Wait(() => RlMembers("pending") == 2, 14f, "참가 요청 둘");
            Sleep(1.4f);
            Check(() => RlMembers("pending") == 2, "팀 코드로 참가 요청 둘 — 팀장 화면에 수락 · 거절");
            RlShot("relay_09_requests");
            Do(() => Rl().EditorAccept(RlR2));
            Sleep(1.6f);
            Do(() => Rl().EditorAccept(RlR3));
            Wait(() => RlMembers("in") == 3, 8f, "팀원 셋");
            Sleep(1.6f);
            RlShot("relay_10_team");

            // ── 4. 출발 → 팀 지도
            Do(() => Rl().EditorStart());
            Wait(() => RlView() == "Play", 8f, "출발 — 진행 화면");
            Do(() =>
            {
                RlPos(RlR2, 0, -175f, 55f);
                RlPos(RlR3, 0, -120f, -75f);   // 추사고택 핀 · 이름과 겹치지 않게
                R0926RelaySession.PollSoon();
            });
            Sleep(1.0f);
            Do(R0926RelaySession.PollSoon);
            Wait(() =>
            {
                var t = R0926RelaySession.Team;
                int n = 0;
                if (t != null) foreach (var m in t["members"].Children) if (m.HasKey("dist_text")) n++;
                return n >= 3;
            }, 14f, "팀원 셋 위치 · 거리");
            Sleep(3.0f);   // 지도 타일
            Check(() => RlView() == "Play" && RlMembers("in") == 3, "출발 — 진행 화면(지도 · 팀원 위치 · 대략 거리)");
            RlShot("relay_11_play_map");
            // 지도 가까이 — 팀원 셋이 주차장에서 추사고택으로 (위치 · 인증 상태 · 이름)
            Do(() => { RlAt(0, -130f, 0f, out double la, out double lo); RlF<R0926RelayMap>(Rl(), "map")?.EditorFocus(la, lo, 17.4); });
            Sleep(2.6f);   // 지도 타일
            RlShot("relay_11b_map_near");
            Do(() => RlF<Button>(RlF<R0926RelayMap>(Rl(), "map"), "fitButton")?.onClick.Invoke());
            Sleep(1.2f);
            RlScroll(RlScrollRect, 0.42f, Sec(1.4f));
            Sleep(1.8f);
            RlShot("relay_12_points");
            RlScroll(RlScrollRect, 0f, Sec(1.2f));
            Sleep(1.6f);
            RlShot("relay_13_members");
            RlScroll(RlScrollRect, 1f, Sec(0.8f));

            // ── 5. 추사고택 도착 → AR 보물 → 문제 (서연이 먼저 맞힘 → 나 → 지호)
            Do(() => { RlBack(17); RlGo(0, -6f, 3f); R0926RelaySession.PollSoon(); });   // 주차장에서 걸어 온 17분
            Sleep(1.2f);
            Do(() => RlF<Button>(Rl(), "pAr")?.onClick.Invoke());   // 「AR 화면으로」
            Do(R0926RelaySession.PollSoon);
            Wait(() => R0926RelayTreasure.I != null && R0926RelayTreasure.I.Showing(RlPid(0)) && !Active("UploadPage"), 15f, "추사고택 보물상자");
            Do(() => { RlHideOthers(); RlPin(RlPid(0), 9.5f, 0.5f); });
            if (video) PromoTween(Sec(1.8f), k => RlPin(RlPid(0), Mathf.Lerp(9.5f, 4.2f, k), Mathf.Lerp(0.5f, 0f, k)));
            else Do(() => RlPin(RlPid(0), 4.2f));
            Sleep(1.4f);
            Check(() => R0926RelayTreasure.I.Showing(RlPid(0)), "열린 지점 30m 안 — AR 보물상자");
            RlShot("relay_14_ar_chest");
            Do(() => log.Add("  서연 " + RlSolve(RlR2, 0)));
            Do(() => R0926RelayTreasure.I.EditorDoubleTap(RlPid(0)));
            Wait(() => R0926RelayQuiz.Showing, 8f, "문제 창");
            Sleep(1.4f);
            Check(() => R0926RelayQuiz.Showing && R0926RelayQuiz.I.EditorNote.Contains("서연님이 맞혔어요"), "AR 을 열면 주관식 문제 — 먼저 맞힌 팀원 · 같은 답을 넣으라는 안내");
            RlShot("relay_15_quiz");
            RlType(s => R0926RelayQuiz.I.EditorType(s), () => rlSeed.points[0].answer, 6);
            Sleep(0.8f);
            RlShot("relay_16_quiz_typed");
            Do(() => R0926RelayQuiz.I.EditorSubmit());
            Wait(() => R0926RelayQuiz.I.EditorNote.StartsWith("정답!"), 8f, "내 정답");
            Sleep(1.8f);
            Check(() => R0926RelayQuiz.I.EditorNote.Contains("2/3") && RlPointState(0) == "open", "나도 정답 — 팀원 정답 2/3 · 아직 통과 아님(모두 넣어야)");
            RlShot("relay_17_quiz_ok");
            Do(() => { log.Add("  지호 " + RlSolve(RlR3, 0)); R0926RelaySession.PollSoon(); });
            Wait(() => RlPointState(0) == "done", 12f, "추사고택 통과");
            Sleep(0.9f);
            Check(() => RlPointState(0) == "done", "팀원 모두 정답 → 추사고택 통과");
            RlShot("relay_18_passed");
            Sleep(1.6f);
            Do(() => R0926RelayQuiz.I.Close());
            Sleep(0.8f);

            // ── 6. 차로 다음 지점 — 시속 25km 면 게임 화면만 잠금
            Do(() => StartCoroutineEditor(R0926RelayQuiz.I.ToRelay()));
            Wait(() => RlView() == "Play" && Rl().PageShowing, 8f, "릴레이 화면 다시");
            Sleep(0.8f);
            Do(() => { R0926RelaySession.EditorSpeedKmh = 25f; RlGo(1, -2400f, 1800f); R0926RelaySession.PollSoon(); });
            Wait(() => Rl().EditorLocked, 10f, "이동 중 잠금");
            Sleep(1.6f);
            Check(() => Rl().EditorLocked, "시속 25km — 게임 화면만 잠김 (앱은 그대로)");
            RlShot("relay_19_speed_lock");
            Do(() => { R0926RelaySession.EditorSpeedKmh = 0f; R0926RelaySession.PollSoon(); });
            Wait(() => !Rl().EditorLocked, 10f, "멈추면 풀림");
            Sleep(0.8f);

            // ── 7. 충의사(셋 다) → 수덕사(지호가 늦음 — 첫 인증 10분 뒤 팀장이 빼고 넘어가기) → 예당호 출렁다리 → 마지막 구수한 농장 앞
            Do(() =>
            {
                RlBack(38);
                RlGo(1, 2f, -1f);
                foreach (var u in new[] { RlMe, RlR2, RlR3 }) log.Add("  " + rlSeed.points[1].name + " " + u.Substring(10) + " " + RlSolve(u, 1));
                RlGo(2, 2f, -1f);
                foreach (var u in new[] { RlMe, RlR2 }) log.Add("  " + rlSeed.points[2].name + " " + u.Substring(10) + " " + RlSolve(u, 2));
                RlPos(RlR2, 2, 3f, 2f);
                RlPos(RlR3, 2, -1650f, 900f);   // 지호는 아직 오는 중
                RlBack(14, 2, 11);
                R0926RelaySession.PollSoon();
            });
            Wait(() => RlPointState(1) == "done" && RlActionLabel(2).Contains("빼고"), 14f, "수덕사 — 빼고 넘어가기 단추");
            RlScroll(RlScrollRect, () => RlRowPos(2), Sec(1.2f));
            Sleep(3.6f);   // 위의 「충의사 통과」 알림이 사라진 뒤
            Check(() => RlActionLabel(2).Contains("빼고") && RlPointState(2) == "open", "첫 인증 10분 뒤 — 팀장에게만 「안 온 팀원 빼고 넘어가기」");
            RlShot("relay_20a_skip_ready");
            Do(() => RlPointAction(2)?.onClick.Invoke());
            Wait(() => RlPointState(2) == "done", 10f, "수덕사 빼고 통과");
            Sleep(1.4f);
            Check(() => RlPointState(2) == "done", "팀장이 빼고 넘어가기 → 수덕사 통과 (팀원 2/3)");
            RlShot("relay_20b_skipped");
            Do(() =>
            {
                RlBack(31);
                RlGo(3, 2f, -1f);
                foreach (var u in new[] { RlMe, RlR2, RlR3 }) log.Add("  " + rlSeed.points[3].name + " " + u.Substring(10) + " " + RlSolve(u, 3));
                RlGo(4, -230f, -60f);
                RlPos(RlR2, 4, -40f, 10f);
                RlPos(RlR3, 4, -15f, -6f);
                R0926RelaySession.PollSoon();
            });
            Wait(() => RlPointState(3) == "done", 12f, "지점 넷 통과");
            Sleep(1.0f);
            Do(R0926RelaySession.PollSoon);
            RlScroll(RlScrollRect, 1f, Sec(0.8f));
            Sleep(2.0f);
            Check(() => RlPointState(1) == "done" && RlPointState(2) == "done" && RlPointState(3) == "done" && RlPointState(4) == "open", "넷 통과 · 구수한 농장만 남음");
            RlShot("relay_20c_progress");
            RlScroll(RlScrollRect, 0.42f, Sec(1.2f));
            Sleep(1.4f);
            RlShot("relay_20d_progress_points");
            RlScroll(RlScrollRect, 1f, Sec(0.6f));

            // ── 8. 구수한 농장 — 팀원 둘이 먼저 · 내가 마지막 정답 → 완주 카드
            Do(() =>
            {
                log.Add("  농장 서연 " + RlSolve(RlR2, 4));
                log.Add("  농장 지호 " + RlSolve(RlR3, 4));
                RlGo(4, -5f, 2f);
                R0926RelaySession.PollSoon();
            });
            Sleep(1.0f);
            Do(() => RlF<Button>(Rl(), "pAr")?.onClick.Invoke());
            Do(R0926RelaySession.PollSoon);
            Wait(() => R0926RelayTreasure.I.Showing(RlPid(4)) && !Active("UploadPage"), 15f, "구수한 농장 보물상자");
            Do(() => { RlHideOthers(); RlPin(RlPid(4), 9.5f, -0.5f); });
            if (video) PromoTween(Sec(1.6f), k => RlPin(RlPid(4), Mathf.Lerp(9.5f, 4.2f, k), Mathf.Lerp(-0.5f, 0f, k)));
            else Do(() => RlPin(RlPid(4), 4.2f));
            Sleep(1.2f);
            RlShot("relay_21_ar_farm");
            Do(() => R0926RelayTreasure.I.EditorDoubleTap(RlPid(4)));
            Wait(() => R0926RelayQuiz.Showing, 8f, "농장 문제");
            Sleep(1.4f);
            RlShot("relay_22_quiz_farm");
            RlType(s => R0926RelayQuiz.I.EditorType(s), () => rlSeed.points[4].answer, 6);
            Sleep(0.6f);
            Do(() => { RlBack(34); R0926RelayQuiz.I.EditorSubmit(); });   // 걸린 시간 2시간 14분쯤
            Wait(() => R0926HuntCelebrate.EditorPhase == "Open" || R0926HuntCelebrate.EditorPhase == "Done", 14f, "완주 — 상자 열림");
            Sleep(0.6f);
            RlShot("relay_23_open");
            Wait(() => R0926HuntCelebrate.EditorPhase == "Done", 12f, "완주 카드");
            Sleep(1.2f);
            Check(() => R0926HuntCelebrate.Showing && R0926RelaySession.Status == "done", "마지막 정답 → 완주 · 금박 카드");
            RlShot("relay_24_card");
            Sleep(0.8f);
            RlShot("relay_24b_card");
            Sleep(2.0f);
            Do(() => RlF<Button>(UnityEngine.Object.FindAnyObjectByType<R0926HuntCelebrate>(FindObjectsInactive.Include), "okButton")?.onClick.Invoke());
            Wait(() => RlView() == "Done" && Rl().PageShowing, 10f, "완주 쪽");
            Sleep(1.8f);
            Check(() => RlView() == "Done" && (RlF<Text>(Rl(), "dTitle")?.text ?? "").Contains("통과"), "확인 → 릴레이 화면 완주 쪽 (상품 카드)");
            RlShot("relay_25_done");
            if (video) { Sleep(2.0f); PromoRec(false); }

            // ── 9. 운영자 화면 — 코스 · 팀 현황 · 상품 (앱 안의 관리자)
            if (!video)
            {
                Do(() =>
                {
                    R0926HuntApi.EditorTestUser = RlAdmin;
                    R0926RelaySession.Forget();
                    Rl().OpenPage(true);
                });
                Sleep(1.6f);
                Do(() => RlF<Button>(Rl(), "hostButton")?.onClick.Invoke());
                Sleep(2.2f);
                RlShot("relay_26_host_list");
                Do(() => { var h = UnityEngine.Object.FindAnyObjectByType<R0926RelayHost>(FindObjectsInactive.Include); h?.EditorOpenCourse(rlSeed.course_id); });
                Sleep(2.4f);
                RlShot("relay_27_host_detail");
                RlScroll(() => RlF<ScrollRect>(UnityEngine.Object.FindAnyObjectByType<R0926RelayHost>(FindObjectsInactive.Include), "scroll"), 0.5f, 0);
                Sleep(1.0f);
                RlShot("relay_28_host_teams");
                RlScroll(() => RlF<ScrollRect>(UnityEngine.Object.FindAnyObjectByType<R0926RelayHost>(FindObjectsInactive.Include), "scroll"), 0f, 0);
                Sleep(1.0f);
                RlShot("relay_29_host_points");
                Do(() => UnityEngine.Object.FindAnyObjectByType<R0926RelayHost>(FindObjectsInactive.Include)?.EditorForm(true));
                Sleep(1.6f);
                RlShot("relay_30_host_form");
                // 통과 조건 — 팀원 모두 / 최소 인원 (12-18 대표님 「게임 시작 전에 설정」)
                RlScroll(() => RlF<ScrollRect>(RlHost(), "scroll"), () => RlPosOf(RlF<ScrollRect>(RlHost(), "scroll"), RlF<GameObject>(RlHost(), "formBox")?.transform.Find("LTeam"), 0.12f), 0);
                Sleep(1.0f);
                Check(() => { var r = RlF<GameObject>(RlHost(), "passMinRow"); var f = RlF<InputField>(RlHost(), "fPassMin"); return r != null && r.activeInHierarchy && f != null && f.text == "2"; },
                      "주최하기 — 통과 조건 「최소 인원 2명」 (팀원 모두 / 최소 인원)");
                RlShot("relay_30b_host_pass");
            }
            Do(RelayFinish);
        }

        // 12-18 릴레이 알림 (relaypush) — 대표님 「팀원들과 함께 공유 … 실시간 … 경쟁팀은 팀장들끼리만」 「경쟁알림 … 게임 시작 전에 관리자가 선택」.
        // 시험 서버에 팀(나 · 서연 · 지호)을 만들어 출발시킨 뒤, 앱은 그 팀을 모르는 채 AR 화면에서 릴레이 알림을 누른다 →
        // 보물찾기 카드 → 릴레이 쪽 → 그 팀 진행 화면. 보는 중 같은 팀 알림은 다시 받기만. 주최하기 「경쟁팀 소식 알림」 보냄 / 안 보냄 · 진행 중이면 저장 막힘
        private static int rlPushTeam;
        private static bool RlRivalOn() => RlHost() != null && (bool)(typeof(R0926RelayHost).GetField("rivalPush", NPI)?.GetValue(RlHost()) ?? false);

        private static void PlanRelayPush()
        {
            rlVideo = false;
            Do(() =>
            {
                relayRun = true;
                rlSeed = JsonUtility.FromJson<RlSeed>(File.ReadAllText(relaySeedPath, System.Text.Encoding.UTF8));
                log.Add("  코스 " + rlSeed.course_id + " · 코드 " + rlSeed.code);
                SessionState.SetBool(LoginReadyKey, true);
                PlayerPrefs.DeleteKey("r0926_relay_team");
                R0926HuntApi.EditorBase = RlDev;
                R0926HuntApi.EditorTestUser = RlMe;
                R0926RelaySession.EditorSpeedKmh = 0f;
                R0926RelaySession.Forget();
                Backdrop("bg_yesan.png");
                DeviceFov();
                RlGo(0, -260f, -40f);
            });
            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(6f);
            Do(() =>
            {
                HidePrivatePlaces();
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                P2PManager.Instance?.RemoveTestUserAvatar("3");
                AimCamera(-3f, 0f);
                EditorApplication.update -= RlHideTick;
                EditorApplication.update += RlHideTick;
                // 팀 — 서버에서 바로 (앱은 이 팀을 모른다)
                RlTeamReply t = null;
                try { t = JsonUtility.FromJson<RlTeamReply>(DevSend(RlMe, "/api/relay/courses/" + rlSeed.course_id + "/team",
                        "{\"code\":" + RlStr(rlSeed.code) + ",\"name\":\"예산 탐험대\",\"device_id\":" + RlStr(RlDevice(RlMe)) + "}")); } catch { }
                rlPushTeam = t != null && t.team != null ? t.team.id : 0;
                if (rlPushTeam == 0) { log.Add("  팀 못 만듦"); return; }
                foreach (var u in new[] { RlR2, RlR3 })
                {
                    RlApi(u, "/api/relay/join", "{\"code\":" + RlStr(t.team.code) + ",\"device_id\":" + RlStr(RlDevice(u)) + "}");
                    RlApi(RlMe, "/api/relay/team/" + rlPushTeam + "/member", "{\"user_id\":" + RlStr(u) + ",\"action\":\"accept\"}");
                }
                log.Add("  팀 " + rlPushTeam + " 출발 " + RlCode(RlApi(RlMe, "/api/relay/team/" + rlPushTeam + "/start", "{}")));
                R0926RelaySession.Forget();
            });
            Sleep(1.0f);
            Check(() => rlPushTeam > 0 && R0926RelaySession.TeamId == 0 && !Active("UploadPage"), "시험 서버에 팀 출발 · 앱은 AR 화면 (그 팀을 모름)");
            RlShot("relay_p0_main");

            // ── 1. 릴레이 알림을 누름 → 그 팀 진행 화면
            Do(() => R0926HuntPush.Open(new Dictionary<string, string> { { "msg_type", "relay_team" }, { "team_id", rlPushTeam.ToString() }, { "kind", "arrive" } }));
            Wait(() => Rl() != null && Rl().PageShowing && RlView() == "Play" && R0926RelaySession.TeamId == rlPushTeam, 20f, "알림 → 그 팀 릴레이 화면");
            Sleep(3.0f);   // 지도 타일
            Check(() => Rl().PageShowing && RlView() == "Play" && R0926RelaySession.TeamId == rlPushTeam, "알림을 누름 → 보물찾기 카드 · 릴레이 쪽 · 그 팀 진행 화면");
            RlShot("relay_p1_push_open");
            Check(() => R0926HuntPush.RefreshRelay(new Dictionary<string, string> { { "team_id", rlPushTeam.ToString() } })
                        && !R0926HuntPush.RefreshRelay(new Dictionary<string, string> { { "team_id", (rlPushTeam + 999).ToString() } }),
                  "그 팀 화면을 보는 중 같은 팀 알림 → 다시 받기만 (다른 팀이면 알림을 띄운다)");
            // 같은 알림이 두 길로 와도(FCM 콜백 · 인텐트) 한 번만 — 10초 안 같은 팀은 무시
            Do(() => R0926HuntPush.OpenRelay(rlPushTeam));
            Sleep(1.0f);
            Check(() => Rl().PageShowing && RlView() == "Play", "같은 알림 두 번 → 그대로");

            // ── 2. 주최하기 — 경쟁팀 소식 알림 보냄 / 안 보냄 · 진행 중 팀이 있어 저장 막힘
            Do(() =>
            {
                R0926HuntApi.EditorTestUser = RlAdmin;
                R0926RelaySession.Forget();
                Rl().OpenPage(true);
            });
            Sleep(1.6f);
            Do(() => RlF<Button>(Rl(), "hostButton")?.onClick.Invoke());
            Sleep(2.2f);
            Do(() => RlHost()?.EditorOpenCourse(rlSeed.course_id));
            Sleep(2.4f);
            Do(() => RlHost()?.EditorForm(true));
            Sleep(1.6f);
            RlScroll(() => RlF<ScrollRect>(RlHost(), "scroll"), () => RlPosOf(RlF<ScrollRect>(RlHost(), "scroll"), RlF<GameObject>(RlHost(), "formBox")?.transform.Find("LPass"), 0.10f), 0);
            Sleep(1.0f);
            Check(() => RlRivalOn() && RlF<Button>(RlHost(), "rivalOn") != null && RlF<Button>(RlHost(), "rivalOn").gameObject.activeInHierarchy,
                  "주최하기 — 「경쟁팀 소식 알림」 보냄으로 열림");
            RlShot("relay_p2_host_rival_on");
            Do(() => RlF<Button>(RlHost(), "rivalOff")?.onClick.Invoke());
            Sleep(0.8f);
            Check(() => !RlRivalOn(), "「안 보냄」을 누르면 안 보냄");
            RlShot("relay_p3_host_rival_off");
            Do(() => RlF<Button>(RlHost(), "save")?.onClick.Invoke());
            Wait(() => (RlF<Text>(RlHost(), "toast")?.text ?? "").Contains("경쟁팀 알림"), 8f, "진행 중 — 저장 막힘");
            Sleep(0.6f);
            Check(() => (RlF<Text>(RlHost(), "toast")?.text ?? "").Contains("경쟁팀 알림은 바꿀 수 없어요"), "진행 중인 팀이 있어 저장 막힘 (서버 in_play)");
            RlShot("relay_p4_host_in_play");
            Do(RelayFinish);
        }

        // 편집기 쪽에서 코루틴 — 늘 켜져 있는 문제 창에 맡긴다
        private static void StartCoroutineEditor(System.Collections.IEnumerator co)
        {
            if (R0926RelayQuiz.I != null) R0926RelayQuiz.I.StartCoroutine(co);
        }
    }
}
