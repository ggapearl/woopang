using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-01 도크 칸이 빨리 바뀌는지 시험 (dockfast) — 대표님 「하단탭 각 버튼 눌렀을 때 살짝 딜레이 있고나서 바뀌거든?(창이 사라지고 나서 조금 후에 X표시가 사라진다거나)
    /// 해당 로직 살펴보고 버튼 눌렀을 때 적절히 좀 더 빠르게 버튼 바뀌도록 해야할 것 같아」.
    /// 창이 칸을 떠나며 닫히는 동안(X · 끌어 내리기 · 다른 칸으로 바꾸기) 프레임마다 도크 칸 버튼과 그 칸 X 의 투명도를 본다 —
    /// 창이 꺼지기 전부터 맞바꾸는지(합 1) · 시트는 다 내려가 안 보이면 바로 닫히는지 · 같은 칸으로 돌아가는 닫기(팔로우 목록에서 연 프로필)는 X 그대로인지 ·
    /// 내 프로필은 받아 둔 것으로 바로 열리고 새로 받은 것으로 고쳐 그리는지 · 다 닫힌 뒤 X 투명도가 1 로 돌아오는지.
    /// 운영 서버에 쓰지 않는다 — 메세지 · 프로필 · 팔로우는 닿지 않는 주소로, 내 프로필은 에디터 가짜(ProfileManager.EditorMine)로.
    /// 12-03 부터 하단 탭에 닫기 X 가 없다 (대표님 「'닫기' 버튼 말고 … 포커싱된 느낌」 — 열린 칸에 강조 알약 · 칸 다섯은 늘 그대로) —
    /// 같은 뜻을 강조로 본다: 창이 꺼지기 전부터 강조가 옅어지기(칸을 바꿀 땐 옮겨 가기) 시작하는지 · 끄는 동안 · 같은 칸으로 돌아가는 닫기는 강조 그대로인지 ·
    /// 다 닫힌 뒤 강조가 없고 칸을 누를 수 있는지. (강조 자체의 모양 · 움찔 · 밀어 고르기는 dockfocus)
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string DfListX = "ListPanel/DockMirror0926/XButton_List";
        private const string DfUpX = "UploadPage/DockMirror0926/XButton_Upload";
        private const string DfMsgX = "MessagePanel/DockMirror0926/CloseButton";
        private const string DfProfX = "FullProfilePanel/DockMirror0926/ProfileToggle0926";
        private static readonly string[] DfMarks = { DfListX, DfUpX, DfMsgX, "ChatRoomPanel/DockMirror0926/CloseButton", DfProfX, "FollowPanel/DockMirror0926/DockClose0926" };
        private static bool dfLogin;

        private static void PlanDockFast()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(1.0f);
            Do(() =>
            {
                SessionState.SetBool(LoginReadyKey, true);   // 플레이를 끄면 덜어 둔 로그인 저장값을 되돌린다
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                P2PManager.EditorBase = NmDeadStub;
                FirebaseNotification.EditorBase = NmDeadStub;
                R0926HuntApi.EditorBase = NmDeadStub;
                R0926Nearby.EditorBase = NmDeadStub;
                R0926FriendsMap.EditorBase = NmDeadStub;
                CommentManager.EditorBase = NmDeadStub;
                SfLogin(true);
                dfLogin = true;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ProfileManager.Instance?.EditorForgetMine();
                log.Add($"  준비: 열린 창 {OpenPanels()} · 도크 {DfDock()}");
            });
            Check(() => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn && LoginManager.Instance.CurrentUser.id == SfMe, "준비: 시험 아이디 (로그인 이벤트 없이 · 서버는 닿지 않는 주소)");
            DfLive(() => DfWired(out _), () => { DfWired(out string why); return "준비: 창들의 도크 닫기 칸 6개가 모두 칸에 이어져 있다 (" + why + ")"; });

            // 1) 목록 — 강조된 칸(창 쪽 닫기 칸)으로 닫기 (시트가 아래로 · 다 내려가 안 보이면 바로 닫힌다)
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.9f);
            DfRest("ListPanel", "Dock0926/List_Button", DfListX, "목록");
            DfClose("ListPanel", "Dock0926/List_Button", DfListX, () => DfProxy(DfListX)?.Run(), 0.2f, "목록 닫기 (강조된 칸)", "dockfast_list_x_mid");

            // 2) 목록 → 추가 칸 바꾸기 (제자리 디졸브 0.2초) — 강조는 꺼지지 않고 목록 칸에서 추가 칸으로 옮겨 간다
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.9f);
            DfClose("ListPanel", "Dock0926/List_Button", DfListX, () => Click("Dock0926/PlusButton"), 0.3f, "목록 → 추가 칸 바꾸기", "dockfast_switch_mid", true, 1);
            Sleep(0.4f);
            DfLive(() => Active("UploadPage") && FcDockIs(1) && DfA(DfUpX) == 0f,
                () => $"칸을 바꾼 뒤 — 추가 칸에 강조 ({FcDock()} · 창 쪽 닫기 {DfA(DfUpX):0.00})");
            Sleep(0.3f);

            // 3) 추가 · 보물찾기 — 창 쪽 닫기 칸 하나를 나눠 쓴다
            DfClose("UploadPage", "Dock0926/PlusButton", DfUpX, () => DfProxy(DfUpX)?.Run(), 0.25f, "추가 닫기 (강조된 칸)");
            Do(() => Click("Dock0926/Hunt_Button0926"));
            Sleep(0.9f);
            DfLive(() => Active("UploadPage") && DfCards() != null && DfCards().AloneShowing, () => "보물찾기 열림");
            DfRest("UploadPage", "Dock0926/Hunt_Button0926", DfUpX, "보물찾기");
            DfClose("UploadPage", "Dock0926/Hunt_Button0926", DfUpX, () => DfProxy(DfUpX)?.Run(), 0.25f, "보물찾기 닫기 (추가 칸과 나눠 쓰는 닫기 칸)");

            // 4) 메세지 — 강조된 칸으로 닫기 · 끌어 내려 닫기
            Do(() => Click("Dock0926/Message_Button"));
            Sleep(1.0f);
            DfRest("MessagePanel", "Dock0926/Message_Button", DfMsgX, "메세지");
            DfClose("MessagePanel", "Dock0926/Message_Button", DfMsgX, () => DfProxy(DfMsgX)?.Run(), 0.2f, "메세지 닫기 (강조된 칸)");
            Do(() => Click("Dock0926/Message_Button"));
            Sleep(1.0f);
            DfDrag("MessagePanel/Background", "MessagePanel", "Dock0926/Message_Button", DfMsgX, 0.45f, "메세지 끌어 내려 닫기", "dockfast_msg_drag_mid");

            // 5) 내 프로필 — 받아 둔 게 없으면 서버 답(여기선 가짜 0.6초)을 기다린다 · 한 번 연 뒤엔 누른 순간 열리고, 새로 받은 것으로 고쳐 그린다
            float pressed = 0f, firstOpen = -1f;
            Do(() => { ProfileManager.Instance?.EditorForgetMine(); ProfileManager.EditorMineDelay = 0.6f; });
            Do(() => { pressed = Time.unscaledTime; Click("Dock0926/MiniProfile"); });
            DfLive(() => !Active("FullProfilePanel"), () => "받아 둔 내 프로필이 없으면 — 누른 순간엔 아직 (서버 답을 기다린다)");
            Wait(() => Active("FullProfilePanel"), 3f, "처음 연 내 프로필");
            Do(() => { firstOpen = Time.unscaledTime - pressed; log.Add($"  처음 열기 {firstOpen:0.00}초 (가짜 서버 0.6초)"); });
            Sleep(0.6f);
            DfRest("FullProfilePanel", "Dock0926/MiniProfile", DfProfX, "내 프로필");
            DfClose("FullProfilePanel", "Dock0926/MiniProfile", DfProfX, () => DfProxy(DfProfX)?.Run(), 0.3f, "프로필 닫기 (강조된 칸 · 옅어지며)", "dockfast_profile_x_mid");
            Sleep(0.4f);
            Do(() => ProfileManager.EditorMine = () => new ProfileData { id = SfMe, username = SfMe, followers_count = 7 });
            Do(() => Click("Dock0926/MiniProfile"));
            DfLive(() => Active("FullProfilePanel"), () => "두 번째부터는 — 누른 순간 바로 열린다 (받아 둔 내 프로필 · 서버 답 0.6초를 기다리지 않음)");
            DfLive(() => DfShowingFollowers() == 0, () => $"  └ 처음엔 받아 둔 그대로 (팔로워 {DfShowingFollowers()})");
            Sleep(1.0f);
            DfLive(() => DfShowingFollowers() == 7 && DfFollowersShown().StartsWith("7"),
                () => $"  └ 새로 받은 것으로 고쳐 그린다 (팔로워 {DfShowingFollowers()} · 보이는 글 「{DfFollowersShown()}」)");
            Shot("dockfast_profile_fresh");

            // 6) 팔로우 목록에서 연 프로필 — 닫으면 팔로우 목록(같은 칸)으로 돌아가니 닫히는 동안 강조 그대로
            DfBackInSlot();
            Sleep(0.4f);

            // 끝 — 칸 버튼 1 · 창 쪽 닫기 칸은 안 보임(0) · 강조 없음 · 열린 창 없음
            DfLive(() => DfAllRest(out _), () => { DfAllRest(out string why); return "끝: 도크 칸 버튼 1 · 창 쪽 닫기 칸 0 · 강조 없음 · 열린 창 없음 (" + why + ")"; });
            Do(() =>
            {
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                if (dfLogin) { SfLogin(false); dfLogin = false; }
                log.Add("  끝: 열린 창 " + OpenPanels());
            });
        }

        // 창이 열린 채 — 다섯 칸 그대로 · 그 칸에 강조 (창 쪽 닫기 칸은 보이지 않는 누름 칸)
        private static void DfRest(string panel, string button, string mark, string label)
        {
            int tab = Array.IndexOf(TsSlots, button);
            DfLive(() => Active(panel) && FcDockIs(tab) && DfA(button) == 1f && DfA(mark) == 0f,
                () => $"{label} 열림 — 다섯 칸 그대로 · 그 칸에 강조 ({FcDock()} · 칸 버튼 {DfA(button):0.00} · 창 쪽 닫기 {DfA(mark):0.00})");
        }

        // act 로 닫기 시작 — 창이 꺼질 때까지 프레임마다 강조(알약)를 본다.
        //  · toTab < 0 그냥 닫기 — 강조가 창과 같이 옅어진다 (창이 꺼지기 전부터 · 다시 진해지지 않는다)
        //  · toTab >= 0 다른 칸으로 바꾸기 — 강조는 꺼지지 않고 그 칸으로 옮겨 간다 (옛 창이 꺼지기 전부터)
        // fromFirst = 닫힘 시간을 누른 뒤 첫 프레임부터 잰다 (칸 바꾸기 — 새 창을 처음 켜는 프레임이 무거우면 그만큼 늦게 시작하는 건 이 고침과 상관없다)
        private static void DfClose(string panel, string button, string mark, Action act, float maxClose, string name, string shot = null, bool fromFirst = false, int toTab = -1)
        {
            int tab = Array.IndexOf(TsSlots, button);
            int last = -1, frames = 0, early = 0, missing = 0, rises = 0;
            float t0 = 0f, tFirst = -1f, closedAt = -1f, firstAt = -1f, firstA = 0f, prev = 1f, minA = 1f;
            bool shotTaken = false;
            Do(() =>
            {
                frames = early = missing = rises = 0;
                closedAt = firstAt = tFirst = -1f;
                firstA = 0f;
                prev = FcPillAlpha();
                minA = 1f;
                shotTaken = false;
                last = Time.frameCount;
                t0 = Time.unscaledTime;
                act();
            });
            steps.Enqueue(() =>
            {
                if (Time.frameCount == last) return false;   // 한 프레임에 한 번 — 도크는 LateUpdate 에서 바꾼다
                last = Time.frameCount;
                float t = Time.unscaledTime - t0;
                if (tFirst < 0f) tFirst = t;
                if (!Active(panel)) { closedAt = t; return true; }
                frames++;
                if (!FcFive()) missing++;
                float a = FcPillAlpha();
                minA = Mathf.Min(minA, a);
                if (a > prev + 0.001f) rises++;
                prev = a;
                bool moved = toTab >= 0 ? FcPillTab() != tab : a < 0.95f;
                if (moved) { early++; if (firstAt < 0f) { firstAt = t; firstA = a; } }
                if (shot != null && !shotTaken && (toTab >= 0 ? FcPillTab() == -2 : a <= 0.7f)) { shotTaken = true; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "test_" + shot + ".png")); }
                if (t > 2f) { log.Add("  시간 초과: " + name); return true; }
                return false;
            });
            Func<float> took = () => closedAt - (fromFirst && tFirst > 0f ? tFirst : 0f);
            Do(() => log.Add($"  {name}: 창이 남은 프레임 {frames} · 그중 강조가 {(toTab >= 0 ? "옮겨 가기 시작한" : "옅어지기 시작한")} 프레임 {early} (처음 {firstAt:0.000}초에 {firstA:0.00}) · 가장 옅을 때 {minA:0.00} · 다시 진해진 프레임 {rises} · 칸이 빠진 프레임 {missing} · 닫힘 {closedAt:0.000}초 (누른 뒤 첫 프레임 {tFirst:0.000}초)"));
            if (toTab >= 0)
            {
                DfLive(() => early >= 1 || (frames == 0 && closedAt >= 0f), () => $"{name} — 옛 창이 꺼지기 전부터 강조가 새 칸으로 옮겨 가기 시작한다 ({early}/{frames} 프레임)");
                DfLive(() => minA >= 0.99f, () => $"{name} — 강조는 꺼지지 않고 옮겨 간다 (가장 옅을 때 {minA:0.00})");
            }
            else
            {
                DfLive(() => early >= 1 || (frames == 0 && closedAt >= 0f), () => $"{name} — 창이 꺼지기 전부터 강조가 옅어지기 시작한다 ({early}/{frames} 프레임{(frames == 0 ? " · 첫 프레임에 닫힘" : "")})");
                DfLive(() => rises == 0, () => $"{name} — 강조는 옅어지기만 한다 (다시 진해진 프레임 {rises})");
            }
            DfLive(() => missing == 0, () => $"{name} — 닫히는 동안 칸이 빠지는 프레임 없음 ({missing}/{frames})");
            DfLive(() => closedAt >= 0f && took() <= maxClose, () => $"{name} — {maxClose:0.00}초 안에 닫힌다 ({took():0.000}초{(fromFirst ? " · 누른 뒤 첫 프레임부터" : "")})");
            if (toTab < 0) Sleep(0.25f);   // 강조가 마저 꺼진다 (0.12초)
            DfLive(() => DfA(button) == 1f && DfA(mark) == 0f && DfTakes(button) && FcDrawn(tab) == 1 && (toTab >= 0 || FcDockIs(-1)),
                () => $"{name} — 닫힌 뒤 그 칸은 그대로 · 누를 수 있음{(toTab >= 0 ? "" : " · 강조 없음")} ({FcDock()} · 칸 {DfA(button):0.00} · 창 쪽 닫기 {DfA(mark):0.00})");
        }

        // 시트를 손가락으로 끌어 내려 놓는다 — 끄는 동안은 강조 그대로, 놓는 순간부터는 DfClose 와 같이 본다
        private static void DfDrag(string sheetPath, string panel, string button, string mark, float fraction, string name, string shot)
        {
            Vector2 from = default, to = default;
            int i = 0, frame = -1;
            bool skip = false;
            float aMin = 1f;
            int tab = Array.IndexOf(TsSlots, button);
            R0926SwipeDismiss sd = null;
            const int n = 10;
            steps.Enqueue(() =>
            {
                var rt = Find(sheetPath) as RectTransform;
                sd = rt != null ? rt.GetComponent<R0926SwipeDismiss>() : null;
                if (sd == null) { log.Add("  끌어 닫기 없음 " + sheetPath); skip = true; return true; }
                var c = new Vector3[4];
                rt.GetWorldCorners(c);   // 오버레이 캔버스 — 월드 좌표가 곧 화면 좌표
                float h = c[1].y - c[0].y;
                from = new Vector2((c[1].x + c[2].x) * 0.5f, c[1].y - Mathf.Min(70f, h * 0.05f));
                to = from - new Vector2(0f, h * fraction);
                aMin = 1f;
                i = 0;
                sd.EditorFeed(true, from);
                frame = Time.frameCount;
                return true;
            });
            steps.Enqueue(() =>
            {
                if (skip) return true;
                if (Time.frameCount == frame) return false;
                frame = Time.frameCount;
                aMin = Mathf.Min(aMin, FcPillTab() == tab ? FcPillAlpha() : 0f);
                if (++i > n) return true;
                sd.EditorFeed(true, Vector2.Lerp(from, to, (float)i / n));
                return false;
            });
            DfLive(() => !skip && aMin > 0.99f, () => $"{name} — 끄는 동안(손가락이 닿아 있는 동안)은 강조 그대로 (놓아야 닫힌다 · 강조 가장 옅을 때 {aMin:0.00})");
            DfClose(panel, button, mark, () => { if (!skip) sd.EditorFeed(false, to); }, 0.25f, name, shot);
            Do(() => { if (sd != null) sd.EditorFeedEnd(); });
        }

        // 팔로우 목록에서 연 프로필 (ProfileManager.openedFromFollowPanel) — 닫히는 동안 강조는 프로필 칸에 그대로 (같은 칸 팔로우 목록으로 돌아간다).
        // 반쯤 옅어졌을 때 표시를 거둬 그냥 닫히게 한다 (팔로우 목록이 시험 주소로 다시 열리지 않게)
        private static void DfBackInSlot()
        {
            int last = -1, frames = 0, bad = 0;
            float t0 = 0f, worstA = 1f;
            Do(() => Click("Dock0926/MiniProfile"));
            Sleep(0.5f);
            DfRest("FullProfilePanel", "Dock0926/MiniProfile", DfProfX, "다시 연 내 프로필");
            Do(() =>
            {
                frames = bad = 0;
                worstA = 1f;
                ProfileManager.openedFromFollowPanel = true;
                last = Time.frameCount;
                t0 = Time.unscaledTime;
                DfProxy(DfProfX)?.Run();
            });
            steps.Enqueue(() =>
            {
                if (Time.frameCount == last) return false;
                last = Time.frameCount;
                var g = Find("FullProfilePanel")?.GetComponent<CanvasGroup>();
                if (!Active("FullProfilePanel") || g == null || g.alpha <= 0.5f || Time.unscaledTime - t0 > 2f)
                {
                    ProfileManager.openedFromFollowPanel = false;
                    return true;
                }
                frames++;
                float a = FcPillTab() == 4 ? FcPillAlpha() : 0f;
                worstA = Mathf.Min(worstA, a);
                if (a < 0.99f || !FcFive()) bad++;
                return false;
            });
            Wait(() => !Active("FullProfilePanel"), 2f, "팔로우 목록에서 연 프로필 닫힘");
            Do(() => log.Add($"  팔로우 목록에서 연 프로필 닫기: 반쯤 옅어질 때까지 {frames}프레임 · 강조 가장 옅을 때 {worstA:0.00}"));
            DfLive(() => frames >= 1 && bad == 0, () => $"팔로우 목록에서 연 프로필을 닫는 동안 — 강조는 프로필 칸에 그대로 (같은 칸 팔로우 목록으로 돌아간다 · {frames}프레임 중 어긋남 {bad})");
            Sleep(0.3f);
            DfLive(() => !FollowManager.returnToFollowPanel && !Active("FollowPanel") && DfA("Dock0926/MiniProfile") == 1f && FcDockIs(-1),
                () => $"  └ 표시를 거둔 뒤엔 그냥 닫히고 강조도 꺼진다 ({FcDock()})");
        }

        // ── 조회 ─────────────────────────────────────────────────
        private static void DfLive(Func<bool> ok, Func<string> what) => Do(() => log.Add((ok() ? "PASS " : "FAIL ") + what()));
        private static float DfA(string path) { var g = Find(path)?.GetComponent<CanvasGroup>(); return g != null ? g.alpha : -1f; }
        private static bool DfTakes(string path) { var g = Find(path)?.GetComponent<CanvasGroup>(); return g != null && g.interactable && g.blocksRaycasts; }
        private static R0926CloseProxy DfProxy(string x)
        {
            var t = Find(x);
            if (t == null) return null;
            var p = t.GetComponent<R0926CloseProxy>();
            return p != null ? p : t.Find("ClosePx0926")?.GetComponent<R0926CloseProxy>();
        }
        private static SwipePanelController DfCards() => UnityEngine.Object.FindAnyObjectByType<SwipePanelController>(FindObjectsInactive.Include);
        private static int DfShowingFollowers() { var p = ProfileManager.Instance != null ? ProfileManager.Instance.EditorShowing : null; return p != null ? p.followers_count : -1; }
        // 팔로워 칸에 보이는 글 (프로필 카드가 굵기 · 크기 서식을 입힌다 — 서식은 빼고)
        private static string DfFollowersShown()
        {
            var t = ProfileManager.Instance != null ? ProfileManager.Instance.followersCountText : null;
            return t == null ? "" : System.Text.RegularExpressions.Regex.Replace(t.text, "<[^>]+>", "").Replace("\n", " ").Trim();
        }
        private static string DfDock()
        {
            var parts = new System.Collections.Generic.List<string>();
            foreach (var s in new[] { "List_Button", "PlusButton", "Hunt_Button0926", "Message_Button", "MiniProfile" }) parts.Add($"{s} {DfA("Dock0926/" + s):0.00}");
            return string.Join(" · ", parts);
        }

        // 창들의 도크 닫기 칸(보이지 않는 누름 칸)이 도크 칸(R0926DockSlotSwap.Slot.marks)에 이어졌는지
        private static bool DfWired(out string why)
        {
            var dock = UnityEngine.Object.FindAnyObjectByType<R0926DockSlotSwap>(FindObjectsInactive.Include);
            var f = typeof(R0926DockSlotSwap).GetField("slots", NPI);
            var slots = dock != null && f != null ? f.GetValue(dock) as R0926DockSlotSwap.Slot[] : null;
            if (slots == null) { why = "도크 칸 없음"; return false; }
            var missing = new System.Collections.Generic.List<string>();
            foreach (var m in DfMarks)
            {
                var g = Find(m)?.GetComponent<CanvasGroup>();
                bool wired = false;
                if (g != null) foreach (var s in slots) if (s?.marks != null && Array.IndexOf(s.marks, g) >= 0) { wired = true; break; }
                if (!wired) missing.Add(m.Substring(0, m.IndexOf('/')));
            }
            why = missing.Count == 0 ? "모두" : "빠짐 " + string.Join(", ", missing);
            return missing.Count == 0;
        }

        private static bool DfAllRest(out string why)
        {
            var off = new System.Collections.Generic.List<string>();
            foreach (var s in new[] { "List_Button", "PlusButton", "Hunt_Button0926", "Message_Button", "MiniProfile" })
                if (DfA("Dock0926/" + s) != 1f) off.Add($"{s} {DfA("Dock0926/" + s):0.00}");
            foreach (var m in DfMarks)
                if (DfA(m) != 0f) off.Add($"{m.Substring(0, m.IndexOf('/'))} 닫기 칸 {DfA(m):0.00}");
            if (!FcDockIs(-1)) off.Add("도크 " + FcDock());
            string open = OpenPanels();
            why = (off.Count == 0 ? "칸 1 · 닫기 칸 0 · 강조 없음" : string.Join(", ", off)) + " · 열린 창 " + open;
            return off.Count == 0 && open == "-";
        }
    }
}
