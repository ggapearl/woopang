using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 하단 탭 강조 시험 (dockfocus) — 대표님 「하단탭에서 열려있는 탭이 있는 경우 하단탭에 '닫기' 버튼 말고 해당 창이 열려있는 다는 느낌이 들도록 적당히 포커싱된 느낌 …
    /// 해당 부분을 터치했을 때 하단탭 바 전체가 살짝 반응해서 애니메이션이 있도록 (살짝 움찔하는) … 첨부한 사진처럼 열려있는 부분에 적당히 하이라이트 …
    /// 이 하단버튼들 내에서도 스와이프를 통해서 해당 탭으로 이동」.
    /// 창이 열려도 다섯 칸이 그대로인지(꺼지는 목록 · 추가 칸은 대역) · 열린 칸에 알약이 서는지 · 강조된 칸을 누르면 닫히는지 · 닫히거나 칸을 바꾸는 동안 칸이 빠지는 프레임이 없는지 ·
    /// 누르는 순간 도크가 움찔하는지 · 탭 줄을 밀어 놓은 자리의 탭이 열리는지(처음 누른 칸은 안 눌림 · 열린 칸 · 멀리 벗어남 · 인증 전 칸) · 창을 옆으로 넘기면 알약이 따라가는지 · 가로 화면.
    /// 운영 서버에 쓰지 않는다 — 메세지 · 프로필 · 팔로우 · 보물 · 근처는 닿지 않는 주소로, 내 프로필은 에디터 가짜(ProfileManager.EditorMine)로.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static readonly string[] FcStands = { "Dock0926/ListStand0926", "Dock0926/AddStand0926", null, null, null };
        private static readonly string[] FcPanels = { "ListPanel", "UploadPage", "UploadPage", "MessagePanel", "FullProfilePanel" };
        private static readonly string[] FcOpenStarts = { "목록(", "추가(", "보물찾기", "메세지", "프로필" };
        private static readonly List<RaycastResult> fcHits = new List<RaycastResult>();
        private static bool fcLogin;
        private static Vector2 fcFingerAt;   // 가짜 손가락이 지금 닿아 있는 자리 (화면 좌표)

        private static void PlanDockFocus()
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
                fcLogin = true;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;   // 에디터 창이 뒤에 있어도
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
                tsCards = UnityEngine.Object.FindAnyObjectByType<SwipePanelController>(FindObjectsInactive.Include);
                tsModes = Find(TsList)?.GetComponentInChildren<R0926SheetModes>(true);
                tsModeWas = tsModes != null ? tsModes.Current : 0;
                log.Add($"  준비: 열린 창 {OpenPanels()} · 도크 {FcDock()}");
            });
            Check(() => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn && LoginManager.Instance.CurrentUser.id == SfMe, "준비: 시험 아이디 (로그인 이벤트 없이 · 서버는 닿지 않는 주소)");
            DfLive(() => FcWired(out _), () => { FcWired(out string why); return "준비: 도크 강조 부품 — 다섯 칸 · 알약(아이콘 뒤) · 대역 둘 · 도크 거울이 이어져 있다 (" + why + ")"; });
            DfLive(() => FcDockIs(-1) && FcMarksHidden(out _) && FcScale() == 1f, () => $"쉬는 중 — 다섯 칸 그대로 · 불빛 없음 · 도크 크기 1 ({FcDock()} · 크기 {FcScale():0.000})");
            DfLive(() => FcLightOff(out _), () => { FcLightOff(out string why); return "  └ 쉬는 중엔 테두리 불빛 · 칸 안 번짐을 그리지 않고 아이콘 · 이름은 제 색 (" + why + ")"; });
            Shot("dockfocus_rest");

            // 1) 칸마다 — 열면 그 칸에 강조 (칸은 그대로) · 강조된 칸을 누르면 닫힌다
            for (int n = 0; n < 5; n++)
            {
                int i = n;
                // 12-04 대표님 「네온불켜짐에 있어서 깜빡임 없이 그냥 바로 해당 색이 발생하도록」 — 누른 뒤부터 프레임마다: 켜진 첫 프레임부터 끝까지 다 켜진 색
                int litFrames = 0, firstOk = -1;
                float neonMin = 2f;
                string firstWhy = "";
                Do(() => Click(TsSlots[i]));
                TsWatchFor(1.2f, () =>
                {
                    var f = FcFocus();
                    if (f == null || f.LitTab != i) return;
                    litFrames++;
                    neonMin = Mathf.Min(neonMin, f.Neon);
                    if (firstOk < 0) firstOk = FcNeon(i, true, out firstWhy) ? 1 : 0;
                });
                Wait(() => Active(FcPanels[i]), 3f, TsSlotNames[i] + " 열림");
                DfLive(() => FcOpenIs(i) && FcDockIs(i), () => $"{TsSlotNames[i]} 열림 — 다섯 칸 그대로 · 그 칸에 강조 ({FcDock()} · 열린 창 {TsTabs()})");
                DfLive(() => FcPillPainted(i, out _), () => { FcPillPainted(i, out string why); return "  └ 테두리 불빛 · 칸 안 번짐이 그 칸 자리에(아이콘 뒤) · 아이콘 · 이름은 네온 색 (" + why + ")"; });
                DfLive(() => litFrames > 10 && neonMin >= 0.999f && firstOk == 1, () => $"  └ 네온은 켜지는 첫 프레임부터 바로 그 색 — 서서히 · 깜빡임 없음 (켜진 프레임 {litFrames} · 가장 옅을 때 {neonMin:0.00} · 첫 프레임: {firstWhy})");
                DfLive(() => FcMarksHidden(out _), () => { FcMarksHidden(out string why); return "  └ 창 쪽 닫기 표시(X · 「닫기」)는 보이지 않는다 (" + why + ")"; });
                DfLive(() => FcHitIsMirror(i, out _), () => { FcHitIsMirror(i, out string why); return "  └ 강조된 칸을 누르면 그 창의 닫기가 받는다 (" + why + ")"; });
                if (i < 2)
                    DfLive(() => !Active(TsSlots[i]) && Active(FcStands[i]) && FcStandSame(i, out _),
                        () => { FcStandSame(i, out string why); return $"  └ 스스로 꺼지는 {TsSlotNames[i]} 칸 자리에 같은 아이콘 · 이름(대역)이 선다 (칸 버튼 {(Active(TsSlots[i]) ? "켜짐" : "꺼짐")} · {why})"; });
                if (i == 2)
                    DfLive(() => Active(TsSlots[1]) && !Active(FcStands[1]), () => $"  └ 보물찾기만 열렸을 때 추가 칸은 원래 버튼 그대로 (버튼 {Active(TsSlots[1])} · 대역 {Active(FcStands[1])})");
                Shot("dockfocus_open_" + i);
                FcCloseByTap(i);
                Sleep(0.3f);
                DfLive(() => FcLightOff(out _), () => { FcLightOff(out string why); return "  └ 닫은 뒤 — 불빛 · 번짐 꺼짐 · 아이콘 · 이름 제 색 (" + why + ")"; });
            }

            // 2) 칸 바꾸기 — 알약이 새 칸으로 미끄러진다 (깜빡이지 않고 · 칸이 빠지지 않고)
            Do(() => Click(TsSlots[0]));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(0.9f);
            FcSwitch(0, 1, "dockfocus_slide_mid");
            FcSwitch(1, 2, null);
            FcSwitch(2, 3, null);
            FcSwitch(3, 4, null);
            FcSwitch(4, 0, "dockfocus_slide_far");
            Back();
            Sleep(0.8f);
            DfLive(() => OpenPanels() == "-" && FcDockIs(-1), () => $"뒤로가기로 닫은 뒤 — 알약 없음 · 다섯 칸 ({FcDock()} · 열린 창 {OpenPanels()})");

            // 3) 움찔 — 도크를 누르는 순간만. 도크 밖을 누르면 그대로
            // 3-1) 톡 · 꿀렁 (12-04 대표님 「살짝 눌러짐이 있는 느낌으로 이모지(살짝의 확대) 및 … 하단 메뉴 외곽선 > 쪼금 확대 및 꿀렁거림」) — 누르는 동안 · 뗀 뒤를 잰다
            float wobX = 0f, wobY = 0f, wobXMin = 0f, popMin = 9f, popMax = 0f;
            Do(() =>
            {
                wobX = wobY = wobXMin = 0f; popMin = 9f; popMax = 0f;
                fcPressExtra = () =>
                {
                    var f = FcFocus();
                    if (f == null) return;
                    Vector2 w = f.Wobble;
                    wobX = Mathf.Max(wobX, w.x); wobY = Mathf.Max(wobY, w.y); wobXMin = Mathf.Min(wobXMin, w.x);
                    popMin = Mathf.Min(popMin, f.Pop(2)); popMax = Mathf.Max(popMax, f.Pop(2));
                };
            });
            FcPress(() => FcTabPoint(2), 6, "닫힌 칸(보물찾기)을 누름", true, "dockfocus_flinch");
            Do(() => fcPressExtra = null);
            Wait(() => Active("UploadPage"), 2f, "보물찾기 열림 (손가락으로 누름)");
            Sleep(0.4f);
            DfLive(() => FcOpenIs(2) && FcDockIs(2) && FcScale() == 1f, () => $"  └ 눌린 칸은 그대로 열린다 · 도크 크기는 1 로 돌아온다 ({FcDock()} · 열린 창 {TsTabs()} · 크기 {FcScale():0.000})");
            DfLive(() => wobX > 0.01f && wobX < 0.04f && wobY > 0.006f && wobXMin < -0.002f,
                () => $"  └ 칸이 켜지면 도크가 살짝 커졌다 출렁이며 돌아온다 (가로 최대 +{wobX * 100f:0.0}% · 세로 +{wobY * 100f:0.0}% · 되돌아 {wobXMin * 100f:0.0}%)");
            DfLive(() => { var f = FcFocus(); return f != null && popMin < 0.997f && popMax > 1.075f && Mathf.Abs(f.Pop(2) - 1.07f) < 0.01f && Mathf.Abs(Find("Dock0926/Hunt_Button0926").localScale.x - f.Pop(2)) < 0.001f; },
                () => { var f = FcFocus(); return $"  └ 켜진 칸(보물찾기)은 살짝 눌렸다 톡 커진 채로 (가장 작을 때 {popMin:0.000} · 가장 클 때 {popMax:0.000} · 지금 {(f != null ? f.Pop(2) : 0f):0.000} · 칸 크기 {Find("Dock0926/Hunt_Button0926")?.localScale.x:0.000})"; });
            DfLive(() => { var f = FcFocus(); if (f == null) return false; for (int i = 0; i < 5; i++) if (i != 2 && f.Pop(i) != 1f) return false; return true; },
                () => { var f = FcFocus(); return $"  └ 다른 칸은 제 크기 ({(f != null ? $"{f.Pop(0):0.00} {f.Pop(1):0.00} {f.Pop(3):0.00} {f.Pop(4):0.00}" : "-")})"; });
            Back();
            Sleep(0.8f);
            DfLive(() => { var f = FcFocus(); return f != null && f.Pop(2) == 1f && Find("Dock0926/Hunt_Button0926").localScale == Vector3.one; },
                () => $"  └ 창을 닫으면 칸은 제 크기로 ({FcFocus()?.Pop(2):0.000} · 칸 크기 {Find("Dock0926/Hunt_Button0926")?.localScale.x:0.000})");
            FcPress(() => new Vector2(Screen.width * 0.5f, Screen.height * 0.62f), 4, "도크 밖(화면 가운데)을 누름", false, null);
            Sleep(0.5f);
            Do(() => { if (OpenPanels() != "-" || Active("UploadPage")) { log.Add("  (화면 가운데 누름으로 뜬 것 닫기: " + OpenPanels() + ")"); BackNow(); } });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Sleep(0.5f);

            // 4) 탭 줄에서 밀어 고르기
            // 4-1) 아무 창도 없을 때 — 목록 칸을 누른 채 메세지 칸까지 밀고 놓는다 → 메세지 (목록은 눌리지 않는다)
            FcScrub(new[] { 0, 3 }, 0f, 3, "메세지", "밀어 고르기: 목록 칸에서 메세지 칸까지", "dockfocus_scrub_mid", false);
            // 4-2) 창이 열려 있을 때 — 강조된 메세지 칸(창의 닫기 자리)에서 추가 칸까지 → 추가로 바뀐다 (닫히기만 하지 않는다)
            FcScrub(new[] { 3, 1 }, 0f, 1, "추가(", "밀어 고르기: 열린 메세지 칸에서 추가 칸까지", "dockfocus_scrub_open", true);
            // 4-3) 밀다가 열려 있는 칸으로 돌아와 놓으면 — 그대로
            FcScrub(new[] { 1, 2, 1 }, 0f, 1, "추가(", "밀어 고르기: 추가 → 보물찾기 → 다시 추가(열린 칸)에서 놓음", null, true);
            // 4-4) 탭 줄에서 멀리 벗어난 채 놓으면 — 고르지 않는다
            FcScrub(new[] { 1, 4 }, 2.4f, 1, "추가(", "밀어 고르기: 추가 → 프로필 → 탭 줄 밖으로 벗어나 놓음", "dockfocus_scrub_cancel", true);
            Back();
            Sleep(0.8f);
            DfLive(() => OpenPanels() == "-" && !Active("UploadPage") && FcDockIs(-1), () => $"  닫은 뒤 — 알약 없음 ({FcDock()})");
            // 4-5) 살짝 움직인 누름은 그냥 누름 — 그 칸이 열린다
            FcNudge(2, 18f);
            Back();
            Sleep(0.8f);
            // 4-6) 반려동물 인증 전 — 밀어서 막힌 칸(메세지)에 놓으면 창 대신 안내
            Do(() => { R0926PetGate.EditorOn = true; R0926PetGate.EditorSet(true, false); });
            Sleep(0.3f);
            Do(() => { if (Active(PgRoot)) PgModal()?.Close(); });
            Sleep(0.3f);
            FcScrub(new[] { 0, 3 }, 0f, -1, null, "밀어 고르기(인증 전): 목록 칸에서 메세지 칸까지", null, false);
            Wait(() => PgStep() == "Intro", 3f, "인증 안내 창");
            Sleep(0.4f);
            DfLive(() => PgStep() == "Intro" && !Active("MessagePanel") && !Active("ListPanel") && PgText("Intro0926/Card0926/Title0926")?.text == "반려동물 인증해야 사용 가능해요",
                () => $"밀어 고르기(인증 전) — 메세지는 열리지 않고 「반려동물 인증해야 사용 가능해요」 (단계 {PgStep()} · 열린 창 {OpenPanels()})");
            Shot("dockfocus_scrub_petlock");
            Do(() => { PgModal()?.Close(); R0926PetGate.EditorSet(false, false); R0926PetGate.EditorOn = false; });
            Sleep(0.6f);
            DfLive(() => !Active(PgRoot) && OpenPanels() == "-" && FcDockIs(-1), () => $"  └ 안내를 닫은 뒤 — 알약 없음 · 다섯 칸 ({FcDock()} · 열린 창 {OpenPanels()})");

            // 5) 창을 옆으로 넘기면 알약이 넘긴 만큼 따라간다
            Do(() => Click(TsSlots[3]));
            Wait(() => Active("MessagePanel"), 3f, "메세지 열림");
            Sleep(1.0f);
            FcPage(TsMsgSheet, -0.45f, 3, 4, "메세지 창을 왼쪽으로 넘김 → 프로필", "dockfocus_page_mid");
            FcPage(TsProfSheet, 0.45f, 4, 3, "프로필 창을 오른쪽으로 넘김 → 메세지", null);
            Back();
            Sleep(0.8f);

            // 5-2) 화면 모드 — 네온을 꺼도(물방울만 · 둘 다 끈 기본 모양) 열린 칸 표시는 같다. 끝나면 고르셨던 모드로 되돌린다
            bool wasNeon = true, wasDroplet = true;
            Do(() => { wasNeon = R0926MenuStyle.Neon; wasDroplet = R0926MenuStyle.Droplet; R0926MenuStyle.Neon = false; R0926MenuStyle.Droplet = true; });
            Do(() => Click(TsSlots[2]));
            Wait(() => Active("UploadPage"), 3f, "물방울 모드: 보물찾기 열림");
            Sleep(0.9f);
            DfLive(() => FcOpenIs(2) && FcPillPainted(2, out _), () => { FcPillPainted(2, out string why); return "물방울 모드(네온 끔) — 열린 칸 표시 그대로 (" + why + ")"; });
            Shot("dockfocus_mode_droplet");
            Do(() => R0926MenuStyle.Droplet = false);
            Sleep(0.6f);
            DfLive(() => FcOpenIs(2) && FcPillPainted(2, out _), () => { FcPillPainted(2, out string why); return "기본 모양(물방울 · 네온 끔) — 열린 칸 표시 그대로 (" + why + ")"; });
            Shot("dockfocus_mode_classic");
            Do(() => { R0926MenuStyle.Neon = wasNeon; R0926MenuStyle.Droplet = wasDroplet; });
            Back();
            Sleep(0.8f);
            DfLive(() => R0926MenuStyle.Neon == wasNeon && R0926MenuStyle.Droplet == wasDroplet && FcDockIs(-1), () => $"  └ 화면 모드를 되돌림 (네온 {R0926MenuStyle.Neon} · 물방울 {R0926MenuStyle.Droplet} · {FcDock()})");

            // 6) 가로 화면 — 오른쪽 세로 막대에서 위아래로
            Do(() => Rotate(true));
            Sleep(1.6f);
            DfLive(() => R0926Orientation.IsLandscape && FcDockIs(-1), () => $"가로 화면 쉬는 중 — 다섯 칸 · 알약 없음 ({FcDock()} · 가로 {R0926Orientation.IsLandscape})");
            Do(() => Click(TsSlots[3]));
            Wait(() => Active("MessagePanel"), 3f, "가로: 메세지 열림");
            Sleep(1.0f);
            DfLive(() => FcOpenIs(3) && FcDockIs(3) && FcPillPainted(3, out _), () => { FcPillPainted(3, out string why); return $"가로: 메세지 열림 — 그 칸에 강조 ({FcDock()} · {why})"; });
            Shot("dockfocus_land_open");
            FcScrub(new[] { 3, 0 }, 0f, 0, "목록(", "가로: 메세지 칸에서 목록 칸까지 위로 밀어 고르기", "dockfocus_land_scrub", true);
            DfLive(() => !Active(TsSlots[0]) && Active(FcStands[0]) && FcStandSame(0, out _), () => { FcStandSame(0, out string why); return "  └ 가로: 목록 칸 대역이 막대의 그 칸에 선다 (" + why + ")"; });
            DfLive(() => FcHitIsMirror(0, out _), () => { FcHitIsMirror(0, out string why); return "  └ 가로: 강조된 칸을 누르면 그 창의 닫기가 받는다 (" + why + ")"; });
            Shot("dockfocus_land_list");
            FcCloseByTap(0);
            Do(() => Rotate(false));
            Sleep(1.6f);
            DfLive(() => !R0926Orientation.IsLandscape && FcDockIs(-1) && FcScale() == 1f, () => $"세로로 돌아옴 — 다섯 칸 · 알약 없음 ({FcDock()})");

            // 끝 — 되돌리기
            Do(() =>
            {
                if (tsModes != null) tsModes.Show(tsModeWas);
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                R0926PetGate.EditorOn = false;
                if (fcLogin) { SfLogin(false); fcLogin = false; }
            });
            Back();
            Sleep(0.6f);
            Do(() =>
            {
                log.Add("  끝: 열린 창 " + OpenPanels());
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            });
        }

        // ── 움직임 ───────────────────────────────────────────────
        // 손가락 한 번 — pts 를 차례로 지난다 (구간마다 perLeg 프레임) · 끝에서 hold 프레임 머문 뒤 뗀다. 한 프레임에 한 걸음
        private static void FcFinger(Func<Vector2[]> path, int perLeg, int hold, Action watch, string shot = null)
        {
            Vector2[] pts = null;
            Vector2 p = default;
            int leg = 0, k = 0, held = 0, frame = -1;
            bool skip = false, shotTaken = false;
            steps.Enqueue(() =>
            {
                pts = path();
                skip = pts == null || pts.Length == 0 || ptTouch == null;
                if (skip) { log.Add("  손가락을 댈 자리가 없음 — 건너뜀"); return true; }
                p = fcFingerAt = pts[0];
                leg = 1; k = held = 0;
                shotTaken = false;
                InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Began, position = p });
                frame = Time.frameCount;
                return true;
            });
            steps.Enqueue(() =>
            {
                if (skip) return true;
                if (Time.frameCount == frame) return false;   // 한 프레임에 한 걸음 — 에디터 갱신이 게임 프레임보다 잦다
                frame = Time.frameCount;
                watch?.Invoke();
                if (leg < pts.Length)
                {
                    k++;
                    p = fcFingerAt = Vector2.Lerp(pts[leg - 1], pts[leg], (float)k / Mathf.Max(1, perLeg));
                    InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = p });
                    if (k >= perLeg) { leg++; k = 0; }
                    return false;
                }
                if (shot != null && !shotTaken && held >= hold / 2) { shotTaken = true; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "test_" + shot + ".png")); }
                return held++ >= hold;
            });
            steps.Enqueue(() => { if (skip || Time.frameCount > frame + 1) return true; watch?.Invoke(); return false; });
            Do(() => { if (!skip) InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = p }); });
        }

        // 강조된 칸을 손가락으로 눌러 닫는다 — 닫히는 동안 프레임마다 다섯 칸 · 알약 · 움찔
        private static void FcCloseByTap(int i)
        {
            int frames = 0, missing = 0;
            float prev = 0f, rose = 0f, dipMin = 0f, scaleMin = 1f;
            string firstMissing = null;
            Action watch = () =>
            {
                frames++;
                if (!FcFive()) { missing++; if (firstMissing == null) firstMissing = FcDock(); }
                float a = FcPillAlpha();
                rose = Mathf.Max(rose, a - prev);
                prev = a;
                dipMin = Mathf.Min(dipMin, FcDip());
                scaleMin = Mathf.Min(scaleMin, FcScale());
            };
            string name = TsSlotNames[i];
            Do(() => { frames = missing = 0; rose = dipMin = 0f; scaleMin = 1f; firstMissing = null; prev = FcPillAlpha(); });
            FcFinger(() => { var p = FcTabPoint(i); return p != null ? new[] { p.Value } : null; }, 1, 2, watch);
            TsUntil(() => !Active(FcPanels[i]), 2.5f, watch, name + " 닫힘");
            TsWatchFor(0.6f, watch);
            Do(() => log.Add($"  {name} 강조 칸 눌러 닫기: {frames}프레임 · 칸이 빠진 프레임 {missing}{(firstMissing != null ? " (처음 " + firstMissing + ")" : "")} · 알약이 다시 진해진 만큼 {rose:0.000} · 움찔 {dipMin * 100f:0.0}% (도크 크기 최소 {scaleMin:0.000})"));
            DfLive(() => !Active(FcPanels[i]), () => $"{name} — 강조된 칸을 누르면 창이 닫힌다 (열린 창 {TsTabs()})");
            DfLive(() => missing == 0, () => $"  └ 닫히는 동안에도 칸이 빠지는 프레임이 없다 ({missing}/{frames})");
            DfLive(() => rose <= 0.001f, () => $"  └ 강조는 창과 함께 옅어지기만 한다 (다시 진해진 만큼 {rose:0.000})");
            DfLive(() => dipMin < -0.005f && scaleMin < 0.995f, () => $"  └ 누르는 순간 도크가 움찔한다 ({dipMin * 100f:0.0}% · 도크 크기 최소 {scaleMin:0.000})");
            DfLive(() => FcDockIs(-1) && FcScale() == 1f, () => $"  └ 닫힌 뒤 — 알약 없음 · 다섯 칸 · 도크 크기 1 ({FcDock()} · 크기 {FcScale():0.000})");
        }

        // from 칸이 열린 채 to 칸을 누른다 (칸 바꾸기) — 알약이 미끄러지는 동안 프레임마다
        private static void FcSwitch(int from, int to, string shot)
        {
            int frames = 0, missing = 0, between = 0, clickFrame = -1;
            float minAlpha = 1f, away = 0f, prevDist = 0f;
            bool shotTaken = false;
            string firstMissing = null;
            string name = TsSlotNames[from] + " → " + TsSlotNames[to];
            Action watch = () =>
            {
                if (Time.frameCount == clickFrame) return;   // 시험이 버튼을 누른 프레임 — 도크가 아직 따라 그리기 전 (LateUpdate 뒤에야 화면에 나온다)
                frames++;
                if (!FcFive()) { missing++; if (firstMissing == null) firstMissing = FcDock(); }
                var f = FcFocus();
                if (f == null) return;
                minAlpha = Mathf.Min(minAlpha, f.Alpha);
                float d = (f.Position - f.TabCenter(to)).magnitude;
                away = Mathf.Max(away, d - prevDist);
                prevDist = d;
                if (FcPillTab() == -2)
                {
                    between++;
                    if (shot != null && !shotTaken && between >= 2) { shotTaken = true; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "test_" + shot + ".png")); }
                }
            };
            Do(() =>
            {
                frames = missing = between = 0;
                minAlpha = 1f; away = 0f;
                shotTaken = false; firstMissing = null;
                var f = FcFocus();
                prevDist = f != null ? (f.Position - f.TabCenter(to)).magnitude : 0f;
                clickFrame = Time.frameCount;
                Click(TsSlots[to]);
            });
            TsWatchFor(1.1f, watch);
            Do(() => log.Add($"  {name}: {frames}프레임 · 칸이 빠진 프레임 {missing}{(firstMissing != null ? " (처음 " + firstMissing + ")" : "")} · 알약이 칸 사이에 있던 프레임 {between} · 가장 옅을 때 {minAlpha:0.00} · 뒤로 간 만큼 {away:0.0}"));
            DfLive(() => FcOpenIs(to) && FcDockIs(to), () => $"{name} — 새 칸에 강조 ({FcDock()} · 열린 창 {TsTabs()})");
            DfLive(() => between >= 2 && away <= 0.5f, () => $"  └ 알약이 새 칸으로 미끄러진다 (칸 사이 {between}프레임 · 뒤로 간 만큼 {away:0.0})");
            DfLive(() => minAlpha >= 0.6f, () => $"  └ 바뀌는 동안 깜빡이지 않는다 (가장 옅을 때 {minAlpha:0.00})");
            DfLive(() => missing == 0, () => $"  └ 바뀌는 동안에도 칸이 빠지는 프레임이 없다 ({missing}/{frames})");
        }

        private static Action fcPressExtra;   // FcPress 가 누르는 동안 · 뗀 뒤 프레임마다 함께 부른다 (톡 · 꿀렁 재기)

        // 한 자리를 hold 프레임 눌렀다 뗀다 — 그동안 도크가 움찔하는지 (onDock = 도크 위를 누름)
        private static void FcPress(Func<Vector2?> at, int hold, string name, bool onDock, string shot)
        {
            float dipMin = 0f, scaleMin = 1f;
            string hit = "-";
            Action watch = () => { dipMin = Mathf.Min(dipMin, FcDip()); scaleMin = Mathf.Min(scaleMin, FcScale()); fcPressExtra?.Invoke(); };
            Do(() =>
            {
                dipMin = 0f; scaleMin = 1f;
                var p = at();
                var go = p != null ? FcTopAt(p.Value) : null;
                hit = go != null ? go.name : "-";
            });
            FcFinger(() => { var p = at(); return p != null ? new[] { p.Value } : null; }, 1, hold, watch, shot);
            TsWatchFor(0.7f, watch);
            Do(() => log.Add($"  {name}: 맞은 것 {hit} · 움찔 {dipMin * 100f:0.0}% (도크 크기 최소 {scaleMin:0.000})"));
            if (onDock) DfLive(() => dipMin < -0.005f && scaleMin < 0.995f, () => $"{name} — 도크 전체가 살짝 줄었다 돌아온다 ({dipMin * 100f:0.0}% · 크기 최소 {scaleMin:0.000} → 지금 {FcScale():0.000})");
            else DfLive(() => dipMin == 0f && scaleMin == 1f, () => $"{name} — 도크는 그대로 (움찔 {dipMin * 100f:0.0}% · 크기 최소 {scaleMin:0.000})");
            DfLive(() => FcScale() == 1f && FcDip() == 0f, () => $"  └ 끝난 뒤 도크 크기 1 ({FcScale():0.000})");
        }

        // 탭 줄을 따라 민다 — tabs[0] 칸을 누른 채 차례로 지나 마지막 칸에서 (offDock > 0 이면 탭 줄 두께의 그 배만큼 벗어나) 놓는다.
        // expectTab = 놓은 뒤 강조될 칸 (-1 = 아무 창도 없음) · expectOpen = 그때 열려 있을 창(TsTabs 앞머리 · null = 보지 않음) · wasOpen = 밀기 전에 창이 열려 있었다
        private static void FcScrub(int[] tabs, float offDock, int expectTab, string expectOpen, string name, string shot, bool wasOpen)
        {
            int frames = 0, scrubFrames = 0, changedWhileDown = 0, afterFrames = 0, missing = 0;
            float dipMin = 0f, endDev = -1f, endAlpha = 0f, endGrow = 1f, minAfter = 1f, endTint = -1f, minTint = 1f;
            bool down = false;
            string before = null, pressedOpened = null, firstChange = null;
            int first = tabs[0];
            Action watch = () =>
            {
                frames++;
                if (!FcFive()) missing++;
                dipMin = Mathf.Min(dipMin, FcDip());
                if (R0926DockFocus.Scrubbing) scrubFrames++;
                if (down && TsTabs() != before) { changedWhileDown++; if (firstChange == null) firstChange = TsTabs(); }
                if (!down)
                {
                    afterFrames++;
                    minAfter = Mathf.Min(minAfter, FcPillAlpha());
                    // 처음 누른 칸이 눌린 것으로 되면 그 칸의 창이 열린다
                    if (!wasOpen && first != expectTab && Active(FcPanels[first]) && FcOpenIs(first)) pressedOpened = TsTabs();
                }
            };
            Vector2[] pts = null;
            Do(() =>
            {
                frames = scrubFrames = changedWhileDown = afterFrames = missing = 0;
                dipMin = 0f; endDev = -1f; endAlpha = 0f; endGrow = 1f; minAfter = 1f; endTint = -1f; minTint = 1f;
                before = TsTabs(); pressedOpened = null; firstChange = null;
                down = true;
                var list = new List<Vector2>();
                foreach (int t in tabs) { var p = FcTabPoint(t); if (p != null) list.Add(p.Value); }
                if (offDock > 0f && list.Count > 0) list.Add(list[list.Count - 1] + FcOff(offDock));
                pts = list.Count == tabs.Length + (offDock > 0f ? 1 : 0) ? list.ToArray() : null;
            });
            FcFinger(() => pts, 14, 10, () =>
            {
                watch();
                // 머무는 동안의 마지막 값 — 알약이 손가락 아래에 와 있는지 (탭 줄 방향만 본다)
                var f = FcFocus();
                var d = Find("Dock0926") as RectTransform;
                if (f == null || d == null) return;
                Vector2 finger = FcLocal(d, fcFingerAt);
                bool land = d.rect.height > d.rect.width;
                endDev = Mathf.Abs(land ? f.Position.y - finger.y : f.Position.x - finger.x);
                endAlpha = f.Alpha;
                endGrow = f.Grown;
                endTint = FcTint(first);
                minTint = Mathf.Min(minTint, endTint);
            }, shot);
            Do(() => down = false);
            TsWatchFor(1.2f, watch);
            Do(() => log.Add($"  {name}: {frames}프레임 · 미는 중이던 프레임 {scrubFrames} · 누른 채 창이 바뀐 프레임 {changedWhileDown}{(firstChange != null ? " (" + firstChange + ")" : "")} · 놓기 직전 알약과 손가락 차 {endDev:0.0} · 진하기 {endAlpha:0.00} · 크기 {endGrow:0.00} · 움찔 {dipMin * 100f:0.0}% · 놓은 뒤 가장 옅을 때 {minAfter:0.00} · 칸 빠진 프레임 {missing}"));
            DfLive(() => scrubFrames >= 5 && endAlpha > 0.99f && endDev >= 0f && endDev <= 8f, () => $"{name} — 미는 동안 알약이 손가락을 따라간다 (미는 프레임 {scrubFrames} · 손가락과 차 {endDev:0.0} · 진하기 {endAlpha:0.00} · 크기 {endGrow:0.00})");
            DfLive(() => changedWhileDown == 0, () => $"  └ 누르고 미는 동안에는 창이 바뀌지 않는다 ({changedWhileDown}프레임{(firstChange != null ? " · " + firstChange : "")})");
            DfLive(() => endTint >= 0.9f, () => $"  └ 미는 동안 처음 누른 칸({TsSlotNames[first]})의 눌린 빛이 풀린다 (놓기 직전 밝기 {endTint:0.00} · 누른 동안 가장 어두울 때 {minTint:0.00})");
            DfLive(() => dipMin < -0.005f, () => $"  └ 처음 누를 때 움찔 ({dipMin * 100f:0.0}%)");
            if (expectOpen != null)
                DfLive(() => TsTabs().StartsWith(expectOpen) && FcDockIs(expectTab), () => $"  └ 놓으면 — {expectOpen.TrimEnd('(')} ({FcDock()} · 열린 창 {TsTabs()})");
            if (!wasOpen && expectOpen != null)
                DfLive(() => pressedOpened == null, () => $"  └ 처음 누른 칸({TsSlotNames[first]})은 눌린 것으로 되지 않는다{(pressedOpened != null ? " — 열렸다: " + pressedOpened : "")}");
            if (wasOpen && expectTab >= 0)
                DfLive(() => minAfter >= 0.6f, () => $"  └ 놓은 뒤 강조가 꺼졌다 켜지지 않는다 (가장 옅을 때 {minAfter:0.00})");
            DfLive(() => missing == 0, () => $"  └ 칸이 빠지는 프레임 없음 ({missing}/{frames})");
            DfLive(() => !R0926DockFocus.Scrubbing && FcScale() == 1f, () => $"  └ 끝난 뒤 — 밀기 풀림 · 도크 크기 1 ({FcScale():0.000})");
        }

        // 살짝(캔버스 단위 move 만큼)만 움직인 누름 — 밀기가 아니라 그냥 누름
        private static void FcNudge(int tab, float move)
        {
            int scrubFrames = 0;
            Action watch = () => { if (R0926DockFocus.Scrubbing) scrubFrames++; };
            Do(() => scrubFrames = 0);
            FcFinger(() =>
            {
                var p = FcTabPoint(tab);
                var d = Find("Dock0926") as RectTransform;
                if (p == null || d == null) return null;
                var c = d.GetComponentInParent<Canvas>();
                float px = move * (c != null ? c.rootCanvas.scaleFactor : 1f);
                bool land = d.rect.height > d.rect.width;
                return new[] { p.Value, p.Value + (land ? new Vector2(0f, px) : new Vector2(px, 0f)) };
            }, 4, 2, watch);
            Wait(() => Active(FcPanels[tab]), 2f, TsSlotNames[tab] + " 열림 (살짝 움직인 누름)");
            Sleep(0.7f);
            DfLive(() => scrubFrames == 0 && FcOpenIs(tab) && FcDockIs(tab), () => $"살짝({move:0}) 움직인 누름 — 밀기가 아니라 그냥 누름 · {TsSlotNames[tab]} 열림 (미는 프레임 {scrubFrames} · {FcDock()} · 열린 창 {TsTabs()})");
        }

        // 창을 옆으로 넘긴다 (R0926TabPager) — 넘기는 동안 알약이 넘긴 만큼 두 칸 사이에 있는지
        private static void FcPage(string sheet, float fx, int from, int to, string name, string shot)
        {
            int sliding = 0, missing = 0, frames = 0;
            float dev = 0f, minAlpha = 1f, tMax = 0f;
            Action watch = () =>
            {
                frames++;
                if (!FcFive()) missing++;
                var f = FcFocus();
                if (f == null) return;
                if (R0926TabPager.Sliding(out var a, out var b, out float t))
                {
                    sliding++;
                    tMax = Mathf.Max(tMax, t);
                    dev = Mathf.Max(dev, (f.Position - Vector2.Lerp(f.TabCenter((int)a), f.TabCenter((int)b), t)).magnitude);
                    minAlpha = Mathf.Min(minAlpha, f.Alpha);
                }
            };
            Do(() => { sliding = missing = frames = 0; dev = 0f; minAlpha = 1f; tMax = 0f; });
            TsSwipe(() => TsPoint(sheet, fx), fx, 12, 0, watch, shot);
            TsUntil(() => !R0926TabPager.Paging, 9f, watch, name + " — 자리 잡기");
            TsWatchFor(0.6f, watch);
            Do(() => log.Add($"  {name}: {frames}프레임 · 넘기는 중 {sliding}프레임 (가장 많이 {tMax:0.00}) · 알약 어긋남 최대 {dev:0.0} · 가장 옅을 때 {minAlpha:0.00} · 칸 빠진 프레임 {missing}"));
            DfLive(() => sliding >= 3 && dev <= 1f && minAlpha > 0.9f, () => $"{name} — 넘기는 동안 알약이 넘긴 만큼 두 칸 사이를 간다 ({sliding}프레임 · 어긋남 {dev:0.0} · 가장 옅을 때 {minAlpha:0.00})");
            DfLive(() => FcOpenIs(to) && FcDockIs(to), () => $"  └ 다 넘긴 뒤 — {TsSlotNames[to]} 칸에 강조 ({FcDock()} · 열린 창 {TsTabs()})");
            DfLive(() => missing == 0, () => $"  └ 칸이 빠지는 프레임 없음 ({missing}/{frames})");
        }

        // ── 조회 ─────────────────────────────────────────────────
        private static R0926DockFocus FcFocus() { var d = Find("Dock0926"); return d != null ? d.GetComponent<R0926DockFocus>() : null; }
        /// <summary>i 번째 칸 아이콘의 밝기 (버튼의 누름 빛 — 1 = 그대로, 0.78 = 눌린 채). 칸이 꺼져 대역이 서 있으면 1</summary>
        private static float FcTint(int i)
        {
            var t = Find(TsSlots[i]);
            var b = t != null ? t.GetComponent<Button>() : null;
            if (b == null) return -1f;
            if (!t.gameObject.activeInHierarchy || b.targetGraphic == null || b.transition != Selectable.Transition.ColorTint) return 1f;
            Color c = b.targetGraphic.canvasRenderer.GetColor();
            return Mathf.Min(c.r, Mathf.Min(c.g, c.b));
        }
        private static float FcPillAlpha() { var f = FcFocus(); return f != null ? f.Alpha : -1f; }
        private static float FcDip() { var f = FcFocus(); return f != null ? f.Dip : 0f; }
        private static float FcScale() { var d = Find("Dock0926"); return d != null ? d.localScale.x : -1f; }

        // i 번째 칸 자리에 그려진 것의 수 — 칸 버튼(켜짐 · 투명도 1) + 대역(켜짐)
        private static int FcDrawn(int i)
        {
            var b = Find(TsSlots[i]);
            int n = b != null && b.gameObject.activeInHierarchy && GroupAlpha(b) > 0.99f ? 1 : 0;
            if (FcStands[i] != null && Active(FcStands[i])) n++;
            return n;
        }
        // 다섯 칸이 모두 한 번씩 그려진다 (빠지거나 겹치지 않는다)
        private static bool FcFive()
        {
            for (int i = 0; i < 5; i++) if (FcDrawn(i) != 1) return false;
            return true;
        }
        // 알약이 선 칸 — 안 보이면 -1 · 칸 사이(움직이는 중)면 -2
        private static int FcPillTab()
        {
            var f = FcFocus();
            if (f == null || f.Alpha <= 0.002f) return -1;
            for (int i = 0; i < 5; i++) if ((f.Position - f.TabCenter(i)).magnitude <= 3f) return i;
            return -2;
        }
        // 다섯 칸이 그대로이고 알약이 open 칸에 다 보인다 (open -1 = 알약 없음)
        private static bool FcDockIs(int open)
        {
            if (!FcFive()) return false;
            if (open < 0) return FcPillTab() == -1;
            return FcPillTab() == open && FcPillAlpha() > 0.99f;
        }
        private static bool FcOpenIs(int i) => TsTabs().StartsWith(FcOpenStarts[i]);
        // 목록○ 추가◐ … — ○ 칸 버튼 · ◐ 대역 · ✕ 빠짐 · ◎ 겹침
        private static string FcDock()
        {
            var parts = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                int n = FcDrawn(i);
                bool stand = FcStands[i] != null && Active(FcStands[i]);
                parts.Add(TsSlotNames[i] + (n == 1 ? (stand ? "◐" : "○") : n == 0 ? "✕" : "◎"));
            }
            int p = FcPillTab();
            return string.Join(" ", parts) + " · 알약 " + (p >= 0 ? TsSlotNames[p] : p == -1 ? "없음" : "칸 사이") + $" {FcPillAlpha():0.00}";
        }

        // 화면에 그려지는 열린 칸 표시 — 테두리 불빛(색 테두리는 도크 자리 · 가림막은 그 칸 자리) · 칸 안 번짐 · 네온 아이콘 (프로필 칸은 불빛만). 다 아이콘 뒤
        private static bool FcPillPainted(int i, out string why)
        {
            var f = FcFocus();
            var dock = Find("Dock0926") as RectTransform;
            var clip = Find("Dock0926/Focus0926") as RectTransform;
            var mask = clip != null ? clip.GetComponent<RectMask2D>() : null;
            var line = Find("Dock0926/Focus0926/Rim0926/Line")?.GetComponent<Image>();
            var glow = Find("Dock0926/Focus0926/Rim0926/Glow")?.GetComponent<Image>();
            var shape = Find("Dock0926/Spill0926")?.GetComponent<Image>();
            var spill = Find("Dock0926/Spill0926/Glow")?.GetComponent<Image>();
            if (f == null || dock == null || mask == null || line == null || glow == null || shape == null || spill == null || Find(TsSlots[i]) == null) { why = "불빛 부품 없음"; return false; }
            bool land = dock.rect.height > dock.rect.width;
            Vector2 c = f.TabCenter(i);
            var rim = (RectTransform)line.transform.parent;
            float off = Mathf.Abs(land ? clip.anchoredPosition.y - c.y : clip.anchoredPosition.x - c.x);           // 가림막 — 탭 줄 방향으로 그 칸 가운데
            float side = land ? -clip.anchoredPosition.x : clip.anchoredPosition.y;                                 // 밝은 쪽(세로 = 위 · 가로 = 화면 안쪽)으로 치우침
            float rimOff = (clip.anchoredPosition + rim.anchoredPosition).magnitude;                                // 색 테두리 — 도크 가운데 그대로
            Vector2 rimOver = rim.sizeDelta - dock.rect.size;                                                       // 도크보다 번짐 여백만큼 크다
            var srt = spill.rectTransform;
            float spillOff = Mathf.Abs(land ? srt.anchoredPosition.y - c.y : srt.anchoredPosition.x - c.x);
            float spillEdge = land ? srt.anchoredPosition.x + dock.rect.width * 0.5f : srt.anchoredPosition.y - dock.rect.height * 0.5f;   // 밝은 쪽 테두리 위
            int back = Mathf.Max(clip.GetSiblingIndex(), shape.transform.GetSiblingIndex());
            bool behind = true;
            foreach (var p in TsSlots) { var t = Find(p); if (t != null && t.GetSiblingIndex() < back) behind = false; }
            foreach (var p in FcStands) { var t = p != null ? Find(p) : null; if (t != null && t.GetSiblingIndex() < back) behind = false; }
            bool on = line.enabled && glow.enabled && shape.enabled && spill.enabled && line.gameObject.activeInHierarchy && spill.gameObject.activeInHierarchy;
            bool neon = FcNeon(i, true, out string neonWhy);
            bool others = true;
            for (int k = 0; k < 4; k++) if (k != i && !FcNeon(k, false, out _)) others = false;
            float len = land ? clip.sizeDelta.y : clip.sizeDelta.x;
            why = $"가림막: 칸 가운데에서 {off:0.0} · 길이 {len:0} · 밝은 쪽으로 {side:0} · 색 테두리: 도크 가운데에서 {rimOff:0.0} · 도크보다 {rimOver.x:0}x{rimOver.y:0} 큼 · 선 {(line.enabled ? line.color.a.ToString("0.00") : "꺼짐")} · 번짐 {(glow.enabled ? glow.color.a.ToString("0.00") : "꺼짐")}"
                + $" · 칸 안 번짐: 칸에서 {spillOff:0.0} · 테두리에서 {spillEdge:0.0} · {(spill.enabled ? spill.color.a.ToString("0.00") : "꺼짐")} · {(behind ? "아이콘 뒤" : "아이콘 앞!")} · 네온: {neonWhy}{(others ? "" : " · 다른 칸도 켜짐!")}";
            return on && off <= 1f && side > 1f && len > 200f && rimOff <= 1f && rimOver.x > 40f && rimOver.y > 40f
                && line.color.a > 0.9f && glow.color.a > 0.9f && spillOff <= 1f && Mathf.Abs(spillEdge) <= 1f && spill.color.a > 0.3f
                && !line.raycastTarget && !glow.raycastTarget && !shape.raycastTarget && !spill.raycastTarget && behind && neon && others;
        }

        // 칸 i 의 네온 — 보이는 쪽(칸 버튼 · 꺼져 있으면 대역)의 아이콘 · 이름 색과 아이콘 뒤 번짐. on = 켜져 있어야 하는가 (프로필 칸은 사진뿐이라 늘 통과)
        private static bool FcNeon(int i, bool on, out string why)
        {
            why = "사진뿐";
            if (i >= 4) return true;
            var f = FcFocus();
            Color lit = f != null && typeof(R0926DockFocus).GetField("neonColor", NPI)?.GetValue(f) is Color c ? c : Color.white;
            string holder = FcStands[i] != null && Active(FcStands[i]) ? FcStands[i] : TsSlots[i];
            var icon = Find(holder + "/Icon0926")?.GetComponent<Image>();
            var label = Find(holder + "/Label0926")?.GetComponent<Text>();
            var glow = Find(holder + "/Glow0926")?.GetComponent<Image>();
            if (icon == null || label == null || glow == null) { why = TsSlotNames[i] + " 네온 부품 없음"; return false; }
            bool iconLit = FcSame(icon.color, lit), labelLit = FcSame(label.color, lit);
            bool behind = glow.transform.GetSiblingIndex() < icon.transform.GetSiblingIndex();
            why = $"{TsSlotNames[i]} 아이콘 {(iconLit ? "켜짐" : "꺼짐")} · 이름 {(labelLit ? "켜짐" : "꺼짐")} · 번짐 {(glow.enabled ? glow.color.a.ToString("0.00") : "꺼짐")}{(behind ? "" : " · 번짐이 아이콘 앞!")}";
            return on ? iconLit && labelLit && glow.enabled && glow.color.a > 0.5f && behind && !glow.raycastTarget
                      : !iconLit && !labelLit && !glow.enabled;
        }

        private static bool FcSame(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.02f && Mathf.Abs(a.g - b.g) < 0.02f && Mathf.Abs(a.b - b.b) < 0.02f && Mathf.Abs(a.a - b.a) < 0.02f;

        // 열린 칸이 없을 때 — 불빛 · 번짐은 그리지 않고 네 칸의 아이콘 · 이름은 제 색
        private static bool FcLightOff(out string why)
        {
            var bad = new List<string>();
            foreach (var p in new[] { "Dock0926/Focus0926/Rim0926/Line", "Dock0926/Focus0926/Rim0926/Glow", "Dock0926/Spill0926", "Dock0926/Spill0926/Glow" })
            {
                var im = Find(p)?.GetComponent<Image>();
                if (im == null) bad.Add(p + " 없음");
                else if (im.enabled) bad.Add(p + " 켜짐");
            }
            for (int k = 0; k < 4; k++) if (!FcNeon(k, false, out string w)) bad.Add(w);
            why = bad.Count == 0 ? "불빛 · 번짐 꺼짐 · 네 칸 제 색" : string.Join(", ", bad);
            return bad.Count == 0;
        }

        // 창 쪽 도크 닫기 표시(X · 「닫기」)는 늘 안 보인다 — 누름 자리로만 남는다
        private static bool FcMarksHidden(out string why)
        {
            var seen = new List<string>();
            foreach (var m in DfMarks)
            {
                var g = Find(m)?.GetComponent<CanvasGroup>();
                if (g == null) { seen.Add(m.Substring(0, m.IndexOf('/')) + " 없음"); continue; }
                if (g.alpha != 0f) seen.Add($"{m.Substring(0, m.IndexOf('/'))} {g.alpha:0.00}");
            }
            why = seen.Count == 0 ? "여섯 곳 모두 투명도 0" : string.Join(", ", seen);
            return seen.Count == 0;
        }

        // 강조된 칸 자리를 누르면 맨 위에 맞는 것 — 그 창의 도크 거울 안 (닫기)
        private static bool FcHitIsMirror(int i, out string why)
        {
            var p = FcTabPoint(i);
            var go = p != null ? FcTopAt(p.Value) : null;
            if (go == null) { why = "맞은 것 없음"; return false; }
            bool mirror = false, panel = false;
            for (var t = go.transform; t != null; t = t.parent)
            {
                if (t.name == "DockMirror0926") mirror = true;
                if (t.name == FcPanels[i]) panel = true;
            }
            var h = ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);
            why = $"맞은 것 {go.name}{(h != null ? " → " + h.name : " (누름 받는 것 없음)")}";
            return mirror && panel && h != null;
        }

        // 대역이 칸 버튼과 같은 자리 · 같은 아이콘 · 같은 이름
        private static bool FcStandSame(int i, out string why)
        {
            var st = Find(FcStands[i]) as RectTransform;
            var tab = Find(TsSlots[i]) as RectTransform;
            if (st == null || tab == null) { why = "대역 없음"; return false; }
            var si = st.Find("Icon0926")?.GetComponent<Image>();
            var ti = tab.Find("Icon0926")?.GetComponent<Image>();
            var sl = st.Find("Label0926")?.GetComponent<Text>();
            var tl = tab.Find("Label0926")?.GetComponent<Text>();
            bool place = st.anchorMin == tab.anchorMin && st.anchorMax == tab.anchorMax && st.anchoredPosition == tab.anchoredPosition && st.sizeDelta == tab.sizeDelta;
            bool icon = si != null && ti != null && si.sprite == ti.sprite && si.color == ti.color && si.rectTransform.sizeDelta == ti.rectTransform.sizeDelta && si.rectTransform.anchoredPosition == ti.rectTransform.anchoredPosition;
            bool label = sl != null && tl != null && sl.text == tl.text && sl.fontSize == tl.fontSize && sl.color == tl.color && sl.gameObject.activeSelf == tl.gameObject.activeSelf;
            why = $"자리 {(place ? "같음" : "다름")} · 아이콘 {(icon ? "같음" : "다름")}({(si != null && si.sprite != null ? si.sprite.name : "-")}) · 이름 {(label ? "같음" : "다름")}(「{(sl != null ? sl.text : "-")}」)";
            return place && icon && label;
        }

        private static bool FcWired(out string why)
        {
            var f = FcFocus();
            if (f == null) { why = "도크에 R0926DockFocus 없음"; return false; }
            var tabs = typeof(R0926DockFocus).GetField("tabs", NPI)?.GetValue(f) as RectTransform[];
            var stands = typeof(R0926DockFocus).GetField("stands", NPI)?.GetValue(f) as RectTransform[];
            var mirrors = typeof(R0926DockFocus).GetField("mirrors", NPI)?.GetValue(f) as RectTransform[];
            var pill = typeof(R0926DockFocus).GetField("pill", NPI)?.GetValue(f) as RectTransform;
            var bad = new List<string>();
            if (tabs == null || tabs.Length != 5) bad.Add("칸 " + (tabs != null ? tabs.Length : 0));
            else
                for (int i = 0; i < 5; i++)
                {
                    if (tabs[i] == null || "Dock0926/" + tabs[i].name != TsSlots[i]) bad.Add("칸 " + i + " " + (tabs[i] != null ? tabs[i].name : "없음"));
                    else if (tabs[i].GetComponent<Button>() == null) bad.Add(tabs[i].name + " 버튼 없음");
                }
            if (stands == null || stands.Length < 2 || stands[0] == null || stands[1] == null) bad.Add("대역 빠짐");
            int m = 0;
            if (mirrors != null) foreach (var x in mirrors) if (x != null) m++;
            if (m < 6) bad.Add("도크 거울 " + m);
            if (pill == null || pill.parent != f.transform) bad.Add("불빛 가림막 없음");
            foreach (var n in new[] { "lightClip", "lightRim", "lightLine", "lightGlow", "dockShape", "spillShape", "spill", "spillGraphic" })
                if (!(typeof(R0926DockFocus).GetField(n, NPI)?.GetValue(f) as UnityEngine.Object)) bad.Add(n + " 빔");
            var looks = typeof(R0926DockFocus).GetField("looks", NPI)?.GetValue(f) as R0926DockFocus.Look[];
            if (looks == null || looks.Length != 5) bad.Add("네온 칸 " + (looks != null ? looks.Length : 0));
            else
                for (int i = 0; i < 5; i++)
                {
                    int marks = looks[i] != null && looks[i].marks != null ? looks[i].marks.Length : 0, glows = looks[i] != null && looks[i].glows != null ? looks[i].glows.Length : 0;
                    int want = i >= 4 ? 0 : i < 2 ? 2 : 1;   // 목록 · 추가는 칸 + 대역 · 프로필은 사진뿐
                    if (marks != want * 2 || glows != want) bad.Add($"네온 {i}: 아이콘 · 이름 {marks} · 번짐 {glows}");
                }
            why = bad.Count == 0 ? $"칸 5 · 대역 2 · 도크 거울 {m}" : string.Join(", ", bad);
            return bad.Count == 0;
        }

        // i 번째 칸 가운데 (화면 좌표 — 오버레이 캔버스라 월드 좌표가 곧 화면 좌표)
        private static Vector2? FcTabPoint(int i)
        {
            var d = Find("Dock0926") as RectTransform;
            var f = FcFocus();
            if (d == null || f == null) return null;
            return (Vector2)d.TransformPoint(d.rect.center + f.TabCenter(i));
        }
        // 탭 줄에서 줄 두께의 k 배만큼 화면 안쪽으로 (세로 화면 = 위 · 가로 화면 = 왼쪽)
        private static Vector2 FcOff(float k)
        {
            var d = Find("Dock0926") as RectTransform;
            if (d == null) return Vector2.zero;
            var c = d.GetComponentInParent<Canvas>();
            float s = c != null ? c.rootCanvas.scaleFactor : 1f;
            bool land = d.rect.height > d.rect.width;
            return land ? new Vector2(-d.rect.width * k * s, 0f) : new Vector2(0f, d.rect.height * k * s);
        }
        // 화면 좌표 → 도크 가운데 기준 (R0926DockFocus.Position 과 같은 자)
        private static Vector2 FcLocal(RectTransform dock, Vector2 screen)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(dock, screen, null, out Vector2 local);
            return local - dock.rect.center;
        }
        private static GameObject FcTopAt(Vector2 p)
        {
            var es = EventSystem.current;
            if (es == null) return null;
            fcHits.Clear();
            es.RaycastAll(new PointerEventData(es) { position = p }, fcHits);
            return fcHits.Count > 0 ? fcHits[0].gameObject : null;
        }
    }
}
