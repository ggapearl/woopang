using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 11-30 하단 탭 옆으로 넘기기 시험 (tabswipe) — R0926TabPager · 추가 창 카드 끝 넘기기(SwipePanelController 3D모델 ↔ 보물찾기).
    /// 대표님 「하단각 탭에 있어서 발생한 후에 좌우측으로 스와이프하면 해당 하단탭이 이어서 슬라이드로 발생할 수 있도록 … 우측 끝(프로필) 에서는 더이상 우측스와이프가
    /// 작동하지 않도록 하고 (왼쪽으로는 가능) 마찬가지로 '목록'탭이 열려있는 상태에서는 좌측으로 스와이프를 해도 더이상 창이 이동하지 않는거지 …
    /// '추가탭' 에서 2번째에 있는 '3D모델 추가' 창에서 우측으로 스와이프하면 '보물찾기' 탭으로 이동하도록」.
    /// 가상 손가락으로 목록(설정) → 추가 → 3D모델 → 보물찾기 → 메세지 → 프로필을 오가며 — 프레임마다 두 창이 한 칸(화면 폭 + 40) 떨어져 나란히 가는지 ·
    /// 다른 움직임이 창 자리를 다투지 않는지 · 뒤 그늘이 한 겹 그대로인지 · 다 넘긴 뒤 탭과 도크 칸 · 끝(목록 첫 쪽 · 프로필)에서 더 안 넘어가는지 ·
    /// 덜 밀면 되돌아오는지 · 프로필을 늦게 받거나 못 받을 때 · 로그인 전(살짝만 끌리고 로그인 안내)을 본다.
    /// 운영 서버에 쓰지 않는다 — 메세지 · 프로필 · 팔로우 · 보물 · 근처는 닿지 않는 주소로, 내 프로필은 에디터 가짜(ProfileManager.EditorMine)로.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string TsList = "ListPanel", TsListSheet = "ListPanel/Clip0926/Sheet0926";
        private const string TsUp = "UploadPage", TsUpSheet = "UploadPage/Clip0926/UploadSheet0926";
        private const string TsMsg = "MessagePanel", TsMsgSheet = "MessagePanel/Clip0926/Background";
        private const string TsProf = "FullProfilePanel", TsProfSheet = "FullProfilePanel/Content";
        private static readonly string[] TsSheets = { TsListSheet, TsUpSheet, TsMsgSheet, TsProfSheet };
        private static readonly string[] TsSlots = { "Dock0926/List_Button", "Dock0926/PlusButton", "Dock0926/Hunt_Button0926", "Dock0926/Message_Button", "Dock0926/MiniProfile" };
        private static readonly string[] TsSlotNames = { "목록", "추가", "보물찾기", "메세지", "프로필" };
        private static readonly float[] TsFy = { 0.45f, 0.35f, 0.55f, 0.25f, 0.65f, 0.15f, 0.75f };
        private static readonly List<RaycastResult> tsHits = new List<RaycastResult>();
        private static readonly Dictionary<string, float> tsRest = new Dictionary<string, float>();
        private static readonly FieldInfo TsAppliedX = typeof(R0926SwipeDismiss).GetField("appliedX", BindingFlags.NonPublic | BindingFlags.Instance);
        private static readonly FieldInfo TsLive = typeof(R0926TabPager).GetField("live", BindingFlags.NonPublic | BindingFlags.Static);
        private static readonly FieldInfo TsPhaseField = typeof(R0926TabPager).GetField("phase", BindingFlags.NonPublic | BindingFlags.Instance);
        private static SwipePanelController tsCards;
        private static R0926SheetModes tsModes;
        private static int tsModeWas;
        private static bool tsLogin;
        // 마지막 손가락 한 번의 기록 — 부르는 쪽이 따로 볼 때
        private static float tsMaxX;
        private static bool tsPaged;
        private static readonly List<string> tsSeen = new List<string>();
        private static readonly HashSet<string> tsPhases = new HashSet<string>();

        private static void PlanTabSwipe()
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
                tsLogin = true;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;   // 에디터 창이 뒤에 있어도
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
                tsCards = UnityEngine.Object.FindAnyObjectByType<SwipePanelController>(FindObjectsInactive.Include);
                tsModes = Find(TsList)?.GetComponentInChildren<R0926SheetModes>(true);
                tsModeWas = tsModes != null ? tsModes.Current : 0;
                tsRest.Clear();
                foreach (var s in TsSheets)
                {
                    var rt = Find(s) as RectTransform;
                    if (rt != null) tsRest[s] = rt.anchoredPosition.x - TsX(s);
                }
                var pager = UnityEngine.Object.FindAnyObjectByType<R0926TabPager>(FindObjectsInactive.Include);
                log.Add($"  준비: 탭 넘기기 {(pager != null ? pager.isActiveAndEnabled.ToString() : "없음")} · 카드 {(tsCards != null)} · 목록 쪽 {(tsModes != null ? tsModes.Current + "/" + tsModes.Last : "없음")} · 한 칸 {TsStep():0} · 화면 {Screen.width}x{Screen.height} · 열린 창 {OpenPanels()}");
            });
            Check(() => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn && LoginManager.Instance.CurrentUser.id == SfMe, "준비: 시험 아이디 (로그인 이벤트 없이 · 서버는 닿지 않는 주소)");
            Check(() => UnityEngine.Object.FindAnyObjectByType<R0926TabPager>() != null && tsCards != null && tsModes != null, "준비: 도크에 하단 탭 넘기기 · 카드 넘기기 · 목록 쪽 넘기기");

            // 1) 목록을 설정 쪽으로 — '목록|지도|설정' 마지막 쪽에서만 '추가'로 넘어간다
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.8f);
            Do(() => { if (tsModes != null) tsModes.Show(tsModes.Last); });
            Sleep(0.8f);
            Shot("tabswipe_list_settings");
            TsCheck(() => TsTabs() == "목록(설정)", () => $"시작: 목록 설정 쪽 (지금 {TsTabs()})");
            Do(() => { var l = Find(TsListSheet) as RectTransform; tsListRect = l != null ? ScreenRect(l) : default; log.Add("  목록 창 " + TsRect(tsListRect)); });

            // 1-1) 설정 위에 뜬 장 — 오른쪽으로 밀면 뒤로 · 왼쪽으로 밀면 다음 탭 '추가'로, 돌아오면 장은 그대로
            //      (12-03 대표님 「'설정'탭에서 상세페이지 들어갔을 때도 … 우측에서 좌측으로 스와이프하는 경우에는 '추가'탭으로 이동하도록」 · 11-30 엔 넘어가지 않았다)
            Do(() => { var v = Find(TsSetVp) as RectTransform; tsVpBase = v != null ? v.anchoredPosition.x : 0f; });
            Do(() => Click(SetPath + "Viewport/Content/GroupInfo/RowLicenses"));
            Sleep(0.7f);
            TsCheck(() => TsPageOpen(TsLic) && TsVpHidden(), () => $"오픈소스 라이센스 장 열림 (장 x {TsPageX(TsLic):0} · 설정 목록 {TsVp()})");
            TsPage(TsListSheet, TsUpSheet, -0.45f, "추가(장소)", 1, "라이센스 장 위에서 왼쪽으로 → 다음 탭 '추가' (12-03)", "tabswipe_detail_left");
            TsPage(TsUpSheet, TsListSheet, 0.45f, "목록(설정)", 0, "추가에서 오른쪽으로 → 목록(설정)");
            TsCheck(() => TsPageOpen(TsLic) && TsVpHidden(), () => $"  └ 보던 라이센스 장이 그대로 떠 있다 (장 x {TsPageX(TsLic):0} · 설정 목록 {TsVp()})");
            TsDetail(TsLic, 0.08f, 24, 6, false, "라이센스 장 위에서 오른쪽으로 조금만 밀고 멈췄다 뗌 — 장이 제자리로");
            TsDetail(TsLic, 0.45f, 12, 0, true, "라이센스 장 위에서 오른쪽으로 — 뒤로 (장 닫힘)", "tabswipe_detail_back_mid");
            Do(() => Click(SetPath + "Viewport/Content/GroupInfo/RowPrivacy"));
            Sleep(0.7f);
            TsCheck(() => TsPageOpen(TsPriv) && TsVpHidden(), () => $"개인정보처리방침 장 열림 (장 x {TsPageX(TsPriv):0} · 설정 목록 {TsVp()})");
            TsPage(TsListSheet, TsUpSheet, -0.45f, "추가(장소)", 1, "개인정보처리방침 위에서 왼쪽으로 → '추가'");
            TsPage(TsUpSheet, TsListSheet, 0.45f, "목록(설정)", 0, "추가 → 목록(설정) (한 번 더)");
            TsCheck(() => TsPageOpen(TsPriv) && TsVpHidden(), () => $"  └ 개인정보처리방침 장이 그대로 떠 있다 (장 x {TsPageX(TsPriv):0} · 설정 목록 {TsVp()})");
            TsDetail(TsPriv, 0.45f, 12, 0, true, "개인정보처리방침 위에서 오른쪽으로 — 뒤로 (장 닫힘)");
            Shot("tabswipe_detail_closed");
            TsCheck(() => TsTabs() == "목록(설정)" && TsVpRest() && !Active(TsLic) && !Active(TsPriv), () => $"장을 닫은 뒤 목록(설정) · 설정 목록 제자리 (지금 {TsTabs()} · {TsVp()})");

            // 2) 목록(설정) ↔ 추가 (장소)
            TsPage(TsListSheet, TsUpSheet, -0.45f, "추가(장소)", 1, "목록(설정)에서 왼쪽으로 → 추가", "tabswipe_list_add_mid");
            TsPage(TsUpSheet, TsListSheet, 0.45f, "목록(설정)", 0, "추가(장소)에서 오른쪽으로 → 목록 설정 쪽", "tabswipe_add_list_mid");
            TsPage(TsListSheet, TsUpSheet, -0.45f, "추가(장소)", 1, "목록(설정) → 추가 (한 번 더)");

            // 3) 장소 → 3D모델 (원래 카드 넘기기) → 3D모델 ↔ 보물찾기 (카드 끝 — 같은 창)
            TsCard(-0.45f, "추가(3D모델)", "추가 장소 카드에서 왼쪽으로 → 3D모델 카드");
            TsEdge(-0.45f, true, "3D모델에서 왼쪽으로 → 보물찾기", "tabswipe_3d_hunt_mid");
            Shot("tabswipe_hunt");
            TsSameAsList(TsUpSheet + "/HuntUploadPage", "보물찾기 카드");   // 12-01 대표님 「'보물찾기 / 메세지' 탭의 배경 전체 창이 … '목록'창과 동일하게」
            TsEdge(0.45f, false, "보물찾기에서 오른쪽으로 → 3D모델");
            TsEdge(-0.45f, true, "3D모델 → 보물찾기 (한 번 더)");

            // 4) 보물찾기 ↔ 메세지
            TsPage(TsUpSheet, TsMsgSheet, -0.45f, "메세지", 3, "보물찾기에서 왼쪽으로 → 메세지", "tabswipe_hunt_msg_mid");
            Shot("tabswipe_msg");
            TsSameAsList(TsMsgSheet, "메세지 창");
            TsPage(TsMsgSheet, TsUpSheet, 0.45f, "보물찾기", 2, "메세지에서 오른쪽으로 → 보물찾기");
            TsPage(TsUpSheet, TsMsgSheet, -0.45f, "메세지", 3, "보물찾기 → 메세지 (한 번 더)");

            // 5) 메세지 ↔ 프로필 · 프로필이 오른쪽 끝
            TsPage(TsMsgSheet, TsProfSheet, -0.45f, "프로필", 4, "메세지에서 왼쪽으로 → 내 프로필", "tabswipe_msg_prof_mid");
            TsCheck(() => ProfileManager.Instance != null && ProfileManager.Instance.ShowingMineTab, () => "내 프로필 — 도크 프로필 칸으로 연 것과 같다 (ShowingMineTab)");
            Shot("tabswipe_profile");
            TsStay(TsProfSheet, -0.45f, 12, 0, "프로필", "프로필(오른쪽 끝)에서 왼쪽으로 — 더 넘어가지 않는다", false);
            TsCheck(() => tsMaxX < 1f, () => $"  └ 프로필 창은 옆으로 끌리지도 않는다 (가장 많이 {tsMaxX:0.0})");
            TsPage(TsProfSheet, TsMsgSheet, 0.45f, "메세지", 3, "프로필에서 오른쪽으로 → 메세지");

            // 6) 덜 밀면 제자리 — 미리 연 보물찾기는 닫히고 메세지만
            TsStay(TsMsgSheet, 0.08f, 24, 6, "메세지", "메세지에서 오른쪽으로 조금만 밀고 멈췄다 뗌 — 되돌아온다", true);
            TsCheck(() => tsSeen.Contains("보물찾기 + 메세지") && !Active(TsUp), () => $"  └ 옆에 붙었던 보물찾기는 다시 닫힌다 (지나간 모습 {string.Join(" → ", tsSeen)})");

            // 7) 프로필을 늦게 받음 — 다 넘긴 뒤 와서 그 자리에서 뜬다 (받아 둔 내 프로필이 없을 때 — 있으면 바로 열린다 · 12-01)
            Do(() => { ProfileManager.EditorMineDelay = 1.5f; ProfileManager.Instance?.EditorForgetMine(); });
            TsPage(TsMsgSheet, TsProfSheet, -0.45f, "프로필", 4, "메세지 → 프로필 (1.5초 늦게 받음)");
            TsCheck(() => tsPhases.Contains("Waiting") && tsPhases.Contains("Handoff"), () => $"  └ 다 넘긴 뒤 기다렸다가 그 자리에서 뜬다 (단계 {string.Join("/", tsPhases)})");
            Do(() => ProfileManager.EditorMineDelay = 0f);
            TsPage(TsProfSheet, TsMsgSheet, 0.45f, "메세지", 3, "프로필 → 메세지 (한 번 더)");

            // 8) 프로필을 못 받음 — 메세지가 돌아온다 (받아 둔 것도 없을 때)
            Do(() => { ProfileManager.EditorMine = () => null; ProfileManager.Instance?.EditorForgetMine(); });
            TsStay(TsMsgSheet, -0.45f, 12, 0, "메세지", "프로필을 못 받음 — 메세지가 제자리로 돌아온다", true);
            TsCheck(() => !tsSeen.Exists(s => s.Contains("프로필")), () => $"  └ 프로필은 뜨지 않는다 (지나간 모습 {string.Join(" → ", tsSeen)})");
            Do(() => ProfileManager.EditorMine = TsMine);

            // 9) 메세지 → 보물찾기 → 3D모델 → 장소
            TsPage(TsMsgSheet, TsUpSheet, 0.45f, "보물찾기", 2, "메세지 → 보물찾기 (한 번 더)");
            TsEdge(0.45f, false, "보물찾기 → 3D모델 (한 번 더)");
            TsCard(0.45f, "추가(장소)", "3D모델 카드에서 오른쪽으로 → 장소 카드");

            // 10) 추가에서 목록으로 덜 밀기 — 설정 쪽으로 열었던 목록은 닫히고 쪽도 원래대로
            Do(() => { if (tsModes != null) tsModes.Show(0); });
            TsStay(TsUpSheet, 0.08f, 24, 6, "추가(장소)", "추가에서 오른쪽으로 조금만 — 되돌아온다", true);
            TsCheck(() => tsSeen.Exists(s => s.StartsWith("목록(설정)")) && tsModes != null && tsModes.Current == 0 && !Active(TsList),
                () => $"  └ 옆에 붙었던 목록(설정 쪽)은 닫히고 목록 쪽도 원래(목록)로 (지금 {(tsModes != null ? tsModes.Current : -1)} · 지나간 모습 {string.Join(" → ", tsSeen)})");

            // 11) 로그인 전 — 보물찾기에서 메세지 쪽으로 살짝만 끌리고 로그인 안내
            Do(() => Click("Dock0926/Hunt_Button0926"));
            Sleep(0.8f);
            TsCheck(() => TsTabs() == "보물찾기", () => $"도크 보물찾기 칸 → 보물찾기 (지금 {TsTabs()})");
            Do(() => { SfLogin(false); tsLogin = false; });
            TsStay(TsUpSheet, -0.45f, 12, 0, "보물찾기 + 로그인 안내", "로그인 전 보물찾기에서 왼쪽으로 — 살짝만 끌리고 로그인 안내", true, false, "tabswipe_login_rubber");
            TsCheck(() => tsMaxX > 5f && tsMaxX < TsStep() * 0.2f && !tsSeen.Exists(s => s.Contains("메세지")),
                () => $"  └ 메세지는 열지 않고 살짝만 (가장 많이 {tsMaxX:0} · 한 칸 {TsStep():0})");
            Back();
            Sleep(0.6f);
            TsCheck(() => TsTabs() == "보물찾기", () => $"  └ 로그인 안내를 닫으면 보물찾기 그대로 (지금 {TsTabs()})");

            // 12) 목록 첫 쪽이 왼쪽 끝 — 오른쪽으로는 더 없고, 왼쪽으로는 원래 쪽 넘기기(지도)
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.0f);
            TsCheck(() => TsTabs() == "목록(목록)", () => $"도크 목록 칸 → 목록 첫 쪽 (지금 {TsTabs()})");
            TsStay(TsListSheet, 0.45f, 12, 0, "목록(목록)", "목록(왼쪽 끝)에서 오른쪽으로 — 더 넘어가지 않는다", false);
            TsCheck(() => tsMaxX < 1f, () => $"  └ 목록 창은 옆으로 끌리지 않는다 (가장 많이 {tsMaxX:0.0})");
            TsStay(TsListSheet, -0.45f, 12, 0, "목록(지도)", "목록 첫 쪽에서 왼쪽으로 — 탭이 아니라 지도 쪽 (원래 넘기기)", false);

            // 끝 — 되돌리기
            Do(() =>
            {
                if (tsModes != null) tsModes.Show(tsModeWas);
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                if (tsLogin) { SfLogin(false); tsLogin = false; }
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

        private static ProfileData TsMine() => new ProfileData { id = SfMe, username = SfMe };

        // ── 손가락 한 번 ─────────────────────────────────────────
        // 열린 창(from)을 옆으로 밀어 이웃 탭(to)으로 — 프레임마다 본다. dock = 다 넘긴 뒤 강조가 서 있어야 할 도크 칸 (0 목록 · 1 추가 · 2 보물찾기 · 3 메세지 · 4 프로필)
        private static void TsPage(string from, string to, float fx, string expect, int dock, string name, string shot = null)
        {
            float dim0 = 0f, dimDev = 0f, adjDev = 0f, fight = 0f, step = 0f;
            int both = 0;
            Action watch = () =>
            {
                if (R0926TabPager.Paging) tsPaged = true;
                tsPhases.Add(TsPhase());
                dimDev = Mathf.Max(dimDev, Mathf.Abs(TsDim() - dim0));
                if (Active(from)) fight = Mathf.Max(fight, Mathf.Abs(TsVX(from) - TsX(from)));
                if (Active(to)) fight = Mathf.Max(fight, Mathf.Abs(TsVX(to) - TsX(to)));
                if (Active(from) && Active(to))
                {
                    both++;
                    adjDev = Mathf.Max(adjDev, Mathf.Abs(Mathf.Abs(TsVX(to) - TsVX(from)) - step));
                }
            };
            Do(() =>
            {
                dim0 = TsDim();
                dimDev = adjDev = fight = 0f;
                both = 0;
                step = TsStep();
                tsPaged = false;
                tsPhases.Clear();
            });
            TsSwipe(() => TsPoint(from, fx), fx, 12, 0, watch, shot);
            TsUntil(() => !R0926TabPager.Paging, 9f, watch, name + " — 자리 잡기");
            TsWatchFor(0.45f, watch);
            Do(() => log.Add($"  {name}: 겹친 프레임 {both} · 나란히 어긋남 최대 {adjDev:0.0} (한 칸 {step:0}) · 자리 다툼 {fight:0.0} · 뒤 그늘 {dim0:0.00} ± {dimDev:0.000} · 단계 {string.Join("/", tsPhases)} · 도크 {TsDock()}"));
            TsCheck(() => TsTabs() == expect, () => $"{name} — {expect} (지금 {TsTabs()})");
            TsCheck(() => tsPaged && both >= 3 && adjDev <= 2f, () => $"{name} — 두 창이 한 칸 떨어져 나란히 간다 (겹친 프레임 {both} · 어긋남 {adjDev:0.0})");
            TsCheck(() => fight <= 1f, () => $"{name} — 올라오기 · 끌어 닫기 같은 다른 움직임이 창 자리를 다투지 않는다 ({fight:0.0})");
            TsCheck(() => dim0 > 0.1f && dimDev <= 0.02f, () => $"{name} — 뒤 그늘은 한 겹 그대로 ({dim0:0.00} ± {dimDev:0.000})");
            TsCheck(() => Mathf.Abs(TsVX(to)) < 0.5f && Mathf.Abs(TsX(to)) < 0.5f && TsSheetShown(to), () => $"{name} — 새 창은 제자리에 다 보이게 (x {TsVX(to):0.0} · 투명도 {TsSheetAlpha(to):0.00})");
            TsCheck(() => !R0926TabPager.Paging && !R0926DockSlotSwap.Quiet && !R0926DockSlotSwap.Switching, () => $"{name} — 넘기기 끝 (도크 칸 바꾸기 조용히 풀림)");
            TsCheck(() => TsDockOk(dock), () => $"{name} — 도크: 다섯 칸 그대로 · {TsSlotNames[dock]} 칸에 강조 ({TsDock()})");
        }

        // 밀어도 탭은 그대로 — 끝(목록 첫 쪽 · 프로필) · 덜 밀어 되돌아옴 · 프로필 못 받음 · 로그인 전 · 원래 쪽 넘기기
        private static void TsStay(string sheet, float fx, int stepsN, int hold, string expect, string name, bool pagerTakes, bool dimSame = true, string shot = null)
        {
            float dim0 = 0f, dimDev = 0f;
            Action watch = () =>
            {
                if (R0926TabPager.Paging) tsPaged = true;
                if (Active(sheet)) tsMaxX = Mathf.Max(tsMaxX, Mathf.Abs(TsVX(sheet)));
                dimDev = Mathf.Max(dimDev, Mathf.Abs(TsDim() - dim0));
                string now = TsTabs();
                if (tsSeen.Count == 0 || tsSeen[tsSeen.Count - 1] != now) tsSeen.Add(now);
            };
            Do(() =>
            {
                tsPaged = false;
                tsMaxX = 0f;
                dim0 = TsDim();
                dimDev = 0f;
                tsSeen.Clear();
            });
            TsSwipe(() => TsPoint(sheet, fx), fx, stepsN, hold, watch, shot);
            TsUntil(() => !R0926TabPager.Paging, 9f, watch, name + " — 자리 잡기");
            TsWatchFor(0.6f, watch);
            Do(() => log.Add($"  {name}: 가장 많이 밀림 {tsMaxX:0.0} · 탭 넘기기 {(tsPaged ? "잡음" : "안 잡음")} · 지나간 모습 {string.Join(" → ", tsSeen)} · 뒤 그늘 {dim0:0.00} ± {dimDev:0.000}"));
            TsCheck(() => TsTabs() == expect, () => $"{name} — {expect} (지금 {TsTabs()})");
            TsCheck(() => tsPaged == pagerTakes, () => $"{name} — 하단 탭 넘기기가 {(pagerTakes ? "잡았다가 되돌림" : "잡지 않음")} ({(tsPaged ? "잡음" : "안 잡음")})");
            TsCheck(() => Mathf.Abs(TsVX(sheet)) < 0.5f && Mathf.Abs(TsX(sheet)) < 0.5f, () => $"{name} — 창은 제자리 (x {TsVX(sheet):0.0})");
            TsCheck(() => !R0926TabPager.Paging && !R0926DockSlotSwap.Quiet && !R0926DockSlotSwap.Switching, () => $"{name} — 넘기기 끝");
            if (dimSame) TsCheck(() => dimDev <= 0.02f, () => $"{name} — 뒤 그늘은 한 겹 그대로 ({dim0:0.00} ± {dimDev:0.000})");
        }

        // 추가 창 카드 넘기기 (장소 ↔ 3D모델) — 원래 카드 넘기기 그대로, 하단 탭 넘기기는 끼지 않는다
        private static void TsCard(float fx, string expect, string name)
        {
            bool other = false;
            Action watch = () =>
            {
                if (R0926TabPager.Paging) tsPaged = true;
                if (Active(TsList) || Active(TsMsg)) other = true;
            };
            Do(() => { tsPaged = other = false; });
            TsSwipe(() => TsPoint(TsUpSheet, fx), fx, 12, 0, watch, null);
            TsWatchFor(0.7f, watch);
            TsCheck(() => TsTabs() == expect && !tsPaged && !other, () => $"{name} — 카드만 넘어감 (지금 {TsTabs()} · 하단 탭 넘기기 {(tsPaged ? "끼어듦" : "안 낌")}{(other ? " · 다른 창이 열렸다" : "")})");
            TsCheck(() => Mathf.Abs(TsVX(TsUpSheet)) < 0.5f, () => $"{name} — 추가 창 틀은 제자리 (x {TsVX(TsUpSheet):0.0})");
        }

        // 추가 창 카드 끝 — 3D모델 ↔ 보물찾기 (같은 창 · 카드 넘기기가 잇는다). 하단 탭 넘기기는 끼지 않고, 도크 X 는 그 칸으로 · '추가' 칸은 보물찾기에서만 보인다
        private static void TsEdge(float fx, bool toHunt, string name, string shot = null)
        {
            bool edged = false;
            float dim0 = 0f, dimDev = 0f;
            Action watch = () =>
            {
                if (tsCards != null && tsCards.EdgeMoving) edged = true;
                if (R0926TabPager.Paging) tsPaged = true;
                dimDev = Mathf.Max(dimDev, Mathf.Abs(TsDim() - dim0));
            };
            Do(() => { edged = tsPaged = false; dim0 = TsDim(); dimDev = 0f; });
            TsSwipe(() => TsPoint(TsUpSheet, fx), fx, 12, 0, watch, shot);
            TsUntil(() => tsCards == null || !tsCards.EdgeMoving, 4f, watch, name + " — 자리 잡기");
            TsWatchFor(0.35f, watch);
            string expect = toHunt ? "보물찾기" : "추가(3D모델)";
            float slotWant = 0f;
            Do(() =>
            {
                slotWant = TsHuntSlot(toHunt ? "huntSlot" : "addSlot");
                log.Add($"  {name}: 카드 끝 넘기기 {(edged ? "움직임" : "없음")} · 카드 {(tsCards != null ? tsCards.GetCurrentPanel() : -1)} · 도크 X 칸 {TsXSlot():0.00} (원함 {slotWant:0.00}) · 뒤 그늘 {dim0:0.00} ± {dimDev:0.000} · 도크 {TsDock()}");
            });
            TsCheck(() => TsTabs() == expect, () => $"{name} — {expect} (지금 {TsTabs()})");
            TsCheck(() => edged && !tsPaged, () => $"{name} — 카드 끝 넘기기가 잇고 하단 탭 넘기기는 끼지 않는다");
            TsCheck(() => tsCards != null && tsCards.AloneShowing == toHunt && tsCards.GetCurrentPanel() == (toHunt ? 2 : 1), () => $"{name} — 카드 {(toHunt ? "보물찾기 한 장" : "3D모델")} 자리");
            TsCheck(() => Mathf.Abs(TsXSlot() - slotWant) < 0.001f, () => $"{name} — 창 쪽 닫기 칸(보이지 않는 누름 칸)은 {(toHunt ? "보물찾기" : "추가")} 칸 자리 ({TsXSlot():0.00})");
            TsCheck(() => TsDockOk(toHunt ? 2 : 1), () => $"{name} — 도크: 다섯 칸 그대로 · {(toHunt ? "보물찾기" : "추가")} 칸에 강조 ({TsDock()})");
            TsCheck(() => dimDev <= 0.02f && Mathf.Abs(TsVX(TsUpSheet)) < 0.5f, () => $"{name} — 추가 창 틀 · 뒤 그늘은 그대로 ({dim0:0.00} ± {dimDev:0.000})");
        }

        // 가상 손가락 — at 에서 눌러 화면 폭 × fx 를 stepsN 걸음(한 프레임에 한 걸음)에 옆으로 · hold 프레임 멈췄다 뗀다. 프레임마다 watch.
        // 마지막 걸음에서 shot 을 찍는다 (두 창이 나란히 보이는 중간)
        private static void TsSwipe(Func<Vector2?> at, float fx, int stepsN, int hold, Action watch, string shot)
        {
            Vector2 p = default, step = default;
            int k = 0, held = 0, frame = -1;
            bool skip = false;
            steps.Enqueue(() =>
            {
                var a = at();
                skip = a == null || ptTouch == null;
                if (skip) { log.Add("  손가락을 댈 자리가 없음 — 건너뜀"); return true; }
                p = a.Value;
                step = new Vector2(Screen.width * fx / Mathf.Max(1, stepsN), 0f);
                k = held = 0;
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
                if (k < stepsN)
                {
                    p += step;
                    InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Moved, position = p });
                    if (++k == stepsN && shot != null) ScreenCapture.CaptureScreenshot(Path.Combine(dir, "test_" + shot + ".png"));
                    return false;
                }
                return held++ >= hold;
            });
            steps.Enqueue(() => { if (skip || Time.frameCount > frame + 1) return true; watch?.Invoke(); return false; });
            Do(() => { if (!skip) InputSystem.QueueStateEvent(ptTouch, new TouchState { touchId = 7, phase = UnityEngine.InputSystem.TouchPhase.Ended, position = p }); });
        }

        // 조건이 될 때까지 (max 초) — 그동안 프레임마다 watch
        private static void TsUntil(Func<bool> done, float max, Action watch, string what)
        {
            double until = -1;
            int frame = -1;
            steps.Enqueue(() =>
            {
                if (until < 0) until = EditorApplication.timeSinceStartup + max;
                if (Time.frameCount != frame) { frame = Time.frameCount; watch?.Invoke(); }
                if (done()) return true;
                if (EditorApplication.timeSinceStartup > until) { log.Add("  시간 초과: " + what); return true; }
                return false;
            });
        }

        // s 초 (그리고 그만큼의 게임 프레임) 동안 프레임마다 watch — 옛 창이 닫히는 동안까지 본다
        private static void TsWatchFor(float s, Action watch)
        {
            double until = -1;
            int frame = -1, endFrame = 0;
            steps.Enqueue(() =>
            {
                if (until < 0) { until = EditorApplication.timeSinceStartup + s; endFrame = Time.frameCount + Mathf.CeilToInt(s * 30f); }
                if (Time.frameCount != frame) { frame = Time.frameCount; watch?.Invoke(); }
                return EditorApplication.timeSinceStartup >= until && Time.frameCount >= endFrame;
            });
        }

        private static void TsCheck(Func<bool> ok, Func<string> what) => Do(() => log.Add((ok() ? "PASS " : "FAIL ") + what()));

        // ── 조회 ─────────────────────────────────────────────────
        // 지금 열린 탭 창 — 목록(쪽) · 추가(카드) · 보물찾기 · 메세지 · 프로필 · 그 위에 뜬 것
        private static string TsTabs()
        {
            var open = new List<string>();
            if (Active(TsList)) open.Add("목록(" + (tsModes == null ? "?" : tsModes.Current == 0 ? "목록" : tsModes.Current == 1 ? "지도" : tsModes.Current == 2 ? "설정" : tsModes.Current.ToString()) + ")");
            if (Active(TsUp)) open.Add(tsCards != null && tsCards.AloneShowing ? "보물찾기" : "추가(" + (tsCards != null && tsCards.GetCurrentPanel() == 0 ? "장소" : "3D모델") + ")");
            if (Active(TsMsg)) open.Add("메세지");
            if (Active(TsProf)) open.Add("프로필");
            if (Active("ChatRoomPanel")) open.Add("대화방");
            if (Active("FollowPanel")) open.Add("팔로우");
            if (Active("LoginPromptPanel")) open.Add("로그인 안내");
            return open.Count == 0 ? "-" : string.Join(" + ", open);
        }

        // 시트 안에서 손가락을 댈 자리 — 시트 위에 맨 먼저 맞는 것이 세로 목록이거나 끄는 것이 없는 곳 (지도 · 슬라이더 · 입력창 · 가로 목록 · 메세지 줄은 피한다).
        // 왼쪽으로 밀면 오른쪽에서, 오른쪽으로 밀면 왼쪽에서 시작한다
        private static Vector2? TsPoint(string sheet, float fx)
        {
            var rt = Find(sheet) as RectTransform;
            var es = EventSystem.current;
            if (rt == null || es == null || !rt.gameObject.activeInHierarchy) { log.Add("  손가락 자리: 시트 없음 " + sheet); return null; }
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            float x0 = Mathf.Max(0f, c[0].x), x1 = Mathf.Min(Screen.width, c[2].x);
            float y0 = Mathf.Max(0f, c[0].y), y1 = Mathf.Min(Screen.height, c[1].y);
            float[] xs = fx < 0f ? new[] { 0.72f, 0.6f, 0.85f } : new[] { 0.28f, 0.4f, 0.15f };
            foreach (var fy in TsFy)
                foreach (var f in xs)
                {
                    var p = new Vector2(Mathf.Lerp(x0, x1, f), Mathf.Lerp(y1, y0, fy));
                    if (R0926KeyboardSwipe.Claims(p) || R0926PhotoStrip.Covers(p)) continue;
                    tsHits.Clear();
                    es.RaycastAll(new PointerEventData(es) { position = p }, tsHits);
                    if (tsHits.Count == 0 || !tsHits[0].gameObject.transform.IsChildOf(rt)) continue;
                    var h = ExecuteEvents.GetEventHandler<IDragHandler>(tsHits[0].gameObject);
                    if (h != null && h.transform.IsChildOf(rt))
                    {
                        var sr = h.GetComponent<ScrollRect>();
                        if (sr == null || sr.horizontal) continue;
                    }
                    log.Add($"  손가락 자리 {sheet.Substring(sheet.LastIndexOf('/') + 1)} ({f:0.00}, 위에서 {fy:0.00}) — {tsHits[0].gameObject.name}{(h != null ? " / 목록 " + h.name : "")}");
                    return p;
                }
            log.Add("  손가락 자리 못 찾음 " + sheet);
            return null;
        }

        // 시트를 옆으로 민 만큼 — 넘기기가 더해 둔 값 (R0926SwipeDismiss.appliedX) · 실제 자리 (처음 쉬던 자리에서)
        private static float TsX(string sheet)
        {
            var sd = Find(sheet)?.GetComponent<R0926SwipeDismiss>();
            return sd != null && TsAppliedX != null ? (float)TsAppliedX.GetValue(sd) : 0f;
        }
        private static float TsVX(string sheet)
        {
            var rt = Find(sheet) as RectTransform;
            if (rt == null) return 0f;
            return rt.anchoredPosition.x - (tsRest.TryGetValue(sheet, out var r) ? r : 0f);
        }
        private static float TsSheetAlpha(string sheet) { var t = Find(sheet); return t != null ? GroupAlpha(t) : 0f; }
        private static bool TsSheetShown(string sheet) => Active(sheet) && TsSheetAlpha(sheet) > 0.99f;
        private static float TsStep() { var c = CanvasRoot() as RectTransform; return (c != null ? c.rect.width : 1440f) + 40f; }
        private static float TsDim() => R0926DockDim.Current != null ? R0926DockDim.Current.Alpha : 0f;
        private static string TsPhase()
        {
            var p = TsLive?.GetValue(null);
            return p != null && TsPhaseField != null ? TsPhaseField.GetValue(p).ToString() : "?";
        }

        // 도크 칸 — 보이고(켜짐 · 투명도 1) 숨음
        private static bool TsSlotShown(int i) { var t = Find(TsSlots[i]); return t != null && t.gameObject.activeInHierarchy && GroupAlpha(t) > 0.99f; }
        private static string TsDock() => FcDock();
        // 12-03 부터 — 다섯 칸은 늘 그대로(꺼진 목록 · 추가 칸은 대역) · 열린 탭 칸(open)에 강조 알약: 0 목록 · 1 추가 · 2 보물찾기 · 3 메세지 · 4 프로필
        // (예전: 열린 칸만 숨고 그 자리에 창 쪽 X)
        private static bool TsDockOk(int open) => FcDockIs(open);

        // 추가 창 도크 X 가 선 칸 (세로 화면 = 가로 비율 · 가로 화면 = 위에서부터)
        private static float TsXSlot()
        {
            var hd = R0926HuntDock.Instance;
            var f = typeof(R0926HuntDock).GetField("closeX", BindingFlags.NonPublic | BindingFlags.Instance);
            var x = hd != null && f != null ? f.GetValue(hd) as RectTransform : null;
            if (x == null) return -1f;
            return R0926Orientation.IsLandscape ? 1f - x.anchorMin.y : x.anchorMin.x;
        }
        private static float TsHuntSlot(string field)
        {
            var hd = R0926HuntDock.Instance;
            var f = typeof(R0926HuntDock).GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
            return hd != null && f != null ? (float)f.GetValue(hd) : -2f;
        }

        // ── 설정 위에 뜬 장 (11-30 대표님 「오픈소스 라이센스 등의 상세정보 발생하고 나서도 좌측으로 스와이프하면 뒤로가기가 발생하도록 했나?
        //    이럴 때는 우측으로 스와이프해도 다음 탭으로 넘어가지 않도록 했어야 해」 · 12-03 부터 왼쪽 밀기는 '추가'로 — 「우측에서 좌측으로 스와이프하는 경우에는 '추가'탭으로」) ──
        private const string TsLic = SetPath + "LicensePage0926", TsPriv = SetPath + "PrivacyPage0926", TsSetVp = SetPath + "Viewport";
        private static float tsVpBase;

        // ── 창 크기 — 보물찾기 · 메세지도 목록 창과 같은 틀 (12-01) ──
        private static Rect tsListRect;
        private static string TsRect(Rect r) => $"좌 {r.xMin:0} · 우 {r.xMax:0} · 위 {r.yMax:0} · 아래 {r.yMin:0}";
        private static void TsSameAsList(string path, string label)
        {
            TsCheck(() =>
            {
                var rt = Find(path) as RectTransform;
                if (rt == null || tsListRect.width < 1f) return false;
                var r = ScreenRect(rt);
                return Mathf.Abs(r.xMin - tsListRect.xMin) < 1.5f && Mathf.Abs(r.xMax - tsListRect.xMax) < 1.5f
                    && Mathf.Abs(r.yMax - tsListRect.yMax) < 1.5f && Mathf.Abs(r.yMin - tsListRect.yMin) < 1.5f;
            }, () => { var rt = Find(path) as RectTransform; return $"{label} — 목록 창과 같은 크기 · 자리 (목록 {TsRect(tsListRect)} · {label} {(rt != null ? TsRect(ScreenRect(rt)) : "없음")})"; });
        }

        private static float TsPageX(string page) { var p = Find(page) as RectTransform; return p != null && p.gameObject.activeInHierarchy ? p.anchoredPosition.x : -1f; }
        private static bool TsPageOpen(string page) => Active(page) && Mathf.Abs(TsPageX(page)) < 0.5f;
        private static CanvasGroup TsVpGroup() { var v = Find(TsSetVp); return v != null ? v.GetComponent<CanvasGroup>() : null; }
        // 설정 목록 제자리 — 보이고 눌린다
        private static bool TsVpRest()
        {
            var v = Find(TsSetVp) as RectTransform; var g = TsVpGroup();
            return v != null && Mathf.Abs(v.anchoredPosition.x - tsVpBase) < 1f && (g == null || (g.alpha > 0.99f && g.blocksRaycasts));
        }
        // 장이 다 들어와 설정 목록은 안 보이고 안 눌린다
        private static bool TsVpHidden() { var g = TsVpGroup(); return g != null && g.alpha < 0.01f && !g.blocksRaycasts; }
        private static string TsVp()
        {
            var v = Find(TsSetVp) as RectTransform; var g = TsVpGroup();
            return v == null ? "없음" : $"x {v.anchoredPosition.x - tsVpBase:0} · 알파 {(g != null ? g.alpha : 1f):0.00} · 누름 {(g == null || g.blocksRaycasts ? "됨" : "안 됨")}";
        }

        // 장 위에서 손가락 한 번 — 프레임마다 장 자리 · 설정 목록이 장 왼쪽 끝에 붙었는지 · 하단 탭 넘기기 · 목록 시트 · 목록 쪽을 본다.
        // fx > 0 (오른쪽) = 장이 손가락을 따라 나간다 (closes = 놓으면 닫힘 · 아니면 제자리). 왼쪽 밀기는 12-03 부터 '추가'로 넘어간다 — TsPage 로 본다
        private static void TsDetail(string page, float fx, int stepsN, int hold, bool closes, string name, string shot = null)
        {
            float maxX = 0f, downX = 0f, joinDev = 0f;
            int modeLo = 99, modeHi = -1;
            bool paged = false, moved = false, down = false;
            Action watch = () =>
            {
                if (R0926TabPager.Paging) paged = true;
                tsMaxX = Mathf.Max(tsMaxX, Mathf.Abs(TsVX(TsListSheet)));
                if (tsModes != null) { modeLo = Mathf.Min(modeLo, tsModes.Current); modeHi = Mathf.Max(modeHi, tsModes.Current); }
                var p = Find(page) as RectTransform;
                var v = Find(TsSetVp) as RectTransform;
                if (p == null || !p.gameObject.activeInHierarchy) return;
                float x = p.anchoredPosition.x;
                maxX = Mathf.Max(maxX, x);
                if (down) downX = x;   // 손가락이 닿아 있는 동안의 마지막 자리
                if (x > 1f && v != null) { moved = true; joinDev = Mathf.Max(joinDev, Mathf.Abs(ScreenRect(p).xMin - ScreenRect(v).xMax)); }
            };
            Do(() => { tsMaxX = 0f; down = true; });
            TsSwipe(() => TsPoint(page, fx), fx, stepsN, hold, watch, shot);
            Do(() => down = false);
            TsUntil(() => !R0926TabPager.Paging && (closes ? !Active(page) : TsPageOpen(page)), 3f, watch, name + " — 자리 잡기");
            TsWatchFor(0.4f, watch);
            Do(() => log.Add($"  {name}: 장 가장 많이 {maxX:0} · 손 뗄 때 {downX:0} · 붙음 어긋남 {joinDev:0.0} · 목록 시트 {tsMaxX:0.0} · 목록 쪽 {modeLo}~{modeHi} · 탭 넘기기 {(paged ? "잡음" : "안 잡음")} · 설정 목록 {TsVp()}"));
            TsCheck(() => !paged && tsMaxX < 1f, () => $"{name} — 하단 탭 넘기기 · 목록 시트는 움직이지 않는다 (목록 시트 {tsMaxX:0.0})");
            TsCheck(() => modeLo == 2 && modeHi == 2, () => $"{name} — 목록 쪽은 설정 그대로 · 지도로 넘어가지 않음 ({modeLo}~{modeHi})");
            TsCheck(() => TsTabs() == "목록(설정)", () => $"{name} — 목록(설정) (지금 {TsTabs()})");
            if (fx < 0f)
            {
                TsCheck(() => maxX < 1f && TsPageOpen(page) && TsVpHidden(), () => $"{name} — 장은 그대로 (가장 많이 {maxX:0} · 설정 목록 {TsVp()})");
                return;
            }
            TsCheck(() => moved && joinDev < 3f, () => $"{name} — 장이 오른쪽으로 끌려 나가는 동안 설정 목록이 장 왼쪽 끝에 붙어 돌아온다 (어긋남 {joinDev:0.0})");
            if (closes)
            {
                TsCheck(() =>
                {
                    var cv = CanvasRoot()?.GetComponent<Canvas>();
                    float scale = cv != null ? cv.scaleFactor : 1f;
                    float stepC = Screen.width * fx / stepsN / scale;
                    float expect = (stepsN - 1) * stepC;   // 첫 걸음(판단 거리)부터 따라간다
                    log.Add($"  손가락 {expect:0} 만큼 · 장 {downX:0} (한 걸음 {stepC:0})");
                    return Mathf.Abs(downX - expect) <= stepC + 2f;
                }, () => $"{name} — 장 왼쪽 끝이 손가락이 간 만큼 따라간다");
                TsCheck(() => !Active(page) && TsVpRest(), () => $"{name} — 손을 떼면 닫히고 설정 목록 제자리 · 보이고 눌림 ({TsVp()})");
            }
            else TsCheck(() => TsPageOpen(page) && TsVpHidden(), () => $"{name} — 덜 밀면 장이 제자리 · 설정 목록은 다시 숨음 (가장 많이 {maxX:0} · {TsVp()})");
        }
    }
}
