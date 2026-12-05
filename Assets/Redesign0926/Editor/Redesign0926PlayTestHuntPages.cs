using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 보물찾기 창 안의 아래 쪽 시험 (huntpages) — R0926SubPages · R0926HuntCard.
    /// 대표님 「'주최수칙 보기' 의 경우 … 상단 '보물찾기' 제목 우측에 조금 작은 글씨로 '주최수칙 보기' … 우측에서 좌측으로 슬라이드로 발생하도록 하고,
    /// 다시 돌아갈 때도 슬라이드로 … 스와이프를 통해서 돌아가기」 · 「보물찾기 탭에서 '주최수칙' 을 보는 경우에 좌측에서 우측으로 스와이프하면 다시 보물찾기 탭으로 …
    /// 우측에서 좌측으로 스와이프하면 '메세지' 탭으로」 · 「'참여한 보물찾기  / 주최한 보물찾기' 로 선택해서 볼 수 있도록」 ·
    /// 「보물찾기 숨기기 기입하던 중 탭 꺼지면 해당 내용 모두 삭제되던데 모두 유지 … 다시 닫았다가 열었을 때도 해당 기입하던 것이 다시 그대로」 ·
    /// 「'보물찾기' 아래 '&lt;이 위치에 보물 숨기기' 이런식으로 … 좌측에서 우측으로 스와이프하면 이전 페이지(보물찾기 탭) 로 슬라이드로 이동」.
    /// 서버 대신 R0926HuntApi.EditorFake 가 대답한다 (운영 서버에 쓰지 않는다 · 주최수칙 본문은 가짜 글). 다섯 언어 · 가로 화면도 찍는다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string HpCard = TsUpSheet + "/HuntUploadPage/";
        private const string HpHub = HuntCardPath + "Hub", HpRules = HuntCardPath + "Rules", HpForm = HuntCardPath + "Form", HpDetail = HuntCardPath + "Detail";
        private const string HpHubC = HpHub + "/Viewport/Content/", HpF = HpForm + "/Viewport/Content/";
        private const string HpLink = HpCard + "RulesLink0926", HpTitle = HpCard + "TITLE";
        private const string HpDraftKey = "r0926_hunt_draft", HpTabKey = "r0926_hunt_mine_tab";
        private static readonly string[] HpLangs = { "ko", "en", "ja", "zh", "es" };
        private static R0926HuntCard hpCard;
        private static R0926SubPages hpPages;
        private static string hpDraftWas;
        private static int hpTabWas = -1;
        private static bool hpRun;   // 시험이 돌고 있다 — 플레이를 도중에 꺼도 Tick 이 HpFinish 로 되돌린다
        private static bool hpMineEmpty, hpAccepted, hpMidShot;
        private static float hpMinX, hpMaxX, hpDownX, hpJoinDev;
        private static bool hpPaged, hpEdged, hpMoved, hpDown;
        private static readonly List<string> hpCalls = new List<string>();

        private static void PlanHuntPages()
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
                R0926HuntApi.EditorBase = NmDeadStub;   // 가짜가 모르는 길은 닿지 않는 주소로
                R0926Nearby.EditorBase = NmDeadStub;
                R0926FriendsMap.EditorBase = NmDeadStub;
                CommentManager.EditorBase = NmDeadStub;
                hpCalls.Clear();
                hpMineEmpty = hpAccepted = false;
                R0926HuntApi.EditorFake = HpFake;
                hpDraftWas = PlayerPrefs.HasKey(HpDraftKey) ? PlayerPrefs.GetString(HpDraftKey) : null;
                hpTabWas = PlayerPrefs.HasKey(HpTabKey) ? PlayerPrefs.GetInt(HpTabKey) : -1;
                hpRun = true;
                PlayerPrefs.DeleteKey(HpDraftKey);
                PlayerPrefs.SetInt(HpTabKey, 0);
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
                hpCard = UnityEngine.Object.FindAnyObjectByType<R0926HuntCard>(FindObjectsInactive.Include);
                hpPages = Find(HuntCardPath.TrimEnd('/'))?.GetComponent<R0926SubPages>();
                if (hpCard != null) typeof(R0926HuntCard).GetField("mineTab", NPI)?.SetValue(hpCard, 0);   // 앞서 깨어 있었으면 (Awake 가 이미 읽음)
                log.Add($"  준비: 보물찾기 카드 {(hpCard != null)} · 아래 쪽 {(hpPages != null)} · 화면 {Screen.width}x{Screen.height} · 열린 창 {OpenPanels()}");
            });
            Check(() => hpCard != null && hpPages != null, "준비: 보물찾기 카드 · 창 안의 아래 쪽(R0926SubPages)");

            // 1) 처음 화면 — 제목 줄 오른쪽 '주최수칙 보기' · 참여한 / 주최한 보물찾기
            Do(() => Click("Dock0926/Hunt_Button0926"));
            Wait(() => Active(HpHub) && HpRows(HpHubC + "MineList") >= 3 && HpRows(HpHubC + "NearList") >= 1, 8f, "보물찾기 처음 화면 · 근처 · 내 게임 받음 (가짜 서버)");
            Sleep(0.5f);
            Shot("huntpages_hub");
            TsCheck(() => TsTabs() == "보물찾기", () => $"도크 보물찾기 칸 → 보물찾기 (지금 {TsTabs()})");
            TsCheck(() => HpHubRest(), () => $"처음 화면 제자리 · '주최수칙 보기' 보이고 눌림 ({HpState()})");
            TsCheck(() => HpLinkOnTitleRow(out _), () => { HpLinkOnTitleRow(out string n); return "'주최수칙 보기' — 제목 '보물찾기' 줄 오른쪽 끝 · 작은 글씨 · 제목과 안 겹침 (" + n + ")"; });
            Check(() => TextOf(HpLink + "/Label") == "주최수칙 보기  ›" && Find(HpHubC + "RulesLink") == null, "'주최수칙 보기  ›' 한 줄 · 예전 처음 화면 가운데 줄 없음");
            Check(() =>
            {
                foreach (var n in new[] { HpForm, HpRules, HpDetail })
                {
                    var head = Find(n + "/Head0926") as RectTransform;
                    var vp = Find(n + "/Viewport") as RectTransform;
                    if (head == null || vp == null || head.GetComponent<Button>() == null || head.Find("Icon0926") == null) return false;
                    if (Find(n + "/Viewport/Content/BackRow") != null) return false;
                    if (Mathf.Abs(vp.offsetMax.y + head.rect.height) > 0.5f) return false;
                }
                return TextOf(HpForm + "/Head0926/Title") == "이 위치에 보물 숨기기" && TextOf(HpRules + "/Head0926/Title") == "주최수칙" && TextOf(HpDetail + "/Head0926/Title") == "보물 정보";
            }, "양식 · 주최수칙 · 보물 정보 맨 위 '‹ 쪽 이름' 줄 (이 위치에 보물 숨기기 · 주최수칙 · 보물 정보) · 예전 가운데 '‹ 돌아가기' 없음");
            Check(() =>
            {
                var seg = Find(HpHubC + "MineSeg0926");
                var list = Find(HpHubC + "MineList");
                var empty = Find(HpHubC + "MineEmpty");
                var near = Find(HpHubC + "NearEmpty");
                return seg != null && list != null && empty != null && near != null && seg.gameObject.activeSelf
                       && near.GetSiblingIndex() < seg.GetSiblingIndex() && seg.GetSiblingIndex() + 1 == list.GetSiblingIndex() && list.GetSiblingIndex() + 1 == empty.GetSiblingIndex();
            }, "근처 보물찾기 아래 — '참여한 / 주최한 보물찾기' 고르기 줄 · 목록 · 빈 안내 순서");
            TsCheck(() => HpSegIs(0), () => $"처음엔 '참여한 보물찾기' 칸 (알약 · 흰 글씨) — {HpSeg()}");
            TsCheck(() => HpBadges(HpHubC + "MineList") == "참가 중,찾음,끝" && HpSub(HpHubC + "MineList", 2).Contains("끝남"),
                () => $"참여한 보물찾기 — 참가 중 · 찾음 · 끝 (끝난 것은 날짜 '…끝남') — {HpBadges(HpHubC + "MineList")} · {HpSub(HpHubC + "MineList", 2)}");
            Do(() => Click(HpHubC + "MineSeg0926/Tab1"));
            Sleep(0.3f);
            Shot("huntpages_hosted");
            TsCheck(() => HpSegIs(1) && PlayerPrefs.GetInt(HpTabKey, -1) == 1, () => $"'주최한 보물찾기' 누름 → 그 칸 (다음에도 이 칸 · 저장 {PlayerPrefs.GetInt(HpTabKey, -1)}) — {HpSeg()}");
            TsCheck(() => HpBadges(HpHubC + "MineList") == "진행 중,예정,끝,취소됨" && HpSub(HpHubC + "MineList", 2).Contains("끝남") && HpSub(HpHubC + "MineList", 3).Contains("취소됨"),
                () => $"주최한 보물찾기 — 진행 중 · 예정 · 끝 · 취소됨 (배지 = 게임 상태) — {HpBadges(HpHubC + "MineList")} · {HpSub(HpHubC + "MineList", 2)} · {HpSub(HpHubC + "MineList", 3)}");
            Do(() => { hpMineEmpty = true; HpCall("EnterHub"); });
            Wait(() => HpRows(HpHubC + "MineList") == 0 && Active(HpHubC + "MineEmpty"), 4f, "내 게임이 없을 때");
            Check(() => TextOf(HpHubC + "MineEmpty") == "아직 주최한 보물찾기가 없어요 — 위에서 첫 보물을 숨겨 보세요", "주최한 게임이 없으면 — '아직 주최한 보물찾기가 없어요 — 위에서 첫 보물을 숨겨 보세요'");
            Shot("huntpages_hosted_empty");
            Do(() => Click(HpHubC + "MineSeg0926/Tab0"));
            Sleep(0.2f);
            Check(() => TextOf(HpHubC + "MineEmpty") == "아직 참여한 보물찾기가 없어요" && HpSegIs(0), "참여한 게임이 없으면 — '아직 참여한 보물찾기가 없어요'");
            Do(() => { hpMineEmpty = false; HpCall("EnterHub"); });
            Wait(() => HpRows(HpHubC + "MineList") >= 3, 4f, "내 게임 다시 받음");

            // 2) '주최수칙 보기' → 오른쪽에서 밀려 들어온다 (처음 화면은 왼쪽으로 밀려 나가며 옅어짐)
            HpSlide(() => Click(HpLink), HpRules, true, "'주최수칙 보기' 누름 → 주최수칙이 오른쪽에서 밀려 들어온다", "huntpages_rules_in_mid");
            Wait(() => HpRows(HpRules + "/Viewport/Content/List") == 8, 5f, "수칙 8가지 받음");
            Sleep(0.2f);
            Shot("huntpages_rules");
            TsCheck(() => TsTabs() == "보물찾기" && tsCards != null && tsCards.AloneShowing, () => $"  └ 탭은 보물찾기 그대로 (지금 {TsTabs()})");
            TsCheck(() => TextOf(HpRules + "/Head0926/Title") == "주최수칙" && HpHeadOverViewport(HpRules), () => $"  └ 맨 위 '‹ 주최수칙' 줄 · 글은 그 아래부터 ({HpHeadNote(HpRules)})");
            HpScrollKeepsHead(HpRules, "주최수칙");
            HpSlide(() => Click(HpRules + "/Head0926"), HpRules, false, "'‹ 주최수칙' 누름 → 오른쪽으로 밀려 나가고 처음 화면이 왼쪽에서 돌아온다", "huntpages_rules_out_mid");

            // 3) 밀어서 뒤로 — 조금만 밀면 제자리 · 끝까지 밀면 처음 화면 (하단 탭 넘기기 · 카드 끝 넘기기는 끼지 않는다)
            HpSlide(() => Click(HpLink), HpRules, true, "주최수칙 다시 열기", null);
            HpSwipeBack(HpRules, 0.08f, 24, 6, false, "주최수칙 위에서 오른쪽으로 조금만 밀고 멈췄다 뗌 — 제자리로");
            HpSwipeBack(HpRules, 0.45f, 12, 0, true, "주최수칙 위에서 오른쪽으로 — 뒤로 (처음 화면)", "huntpages_rules_swipe_mid");

            // 4) 주최수칙 위에서 왼쪽으로 → 다음 탭 '메세지' · 돌아오면 보던 주최수칙 그대로
            HpSlide(() => Click(HpLink), HpRules, true, "주최수칙 다시 열기", null);
            TsPage(TsUpSheet, TsMsgSheet, -0.45f, "메세지", 3, "주최수칙 위에서 왼쪽으로 → 다음 탭 '메세지' (12-03)", "huntpages_rules_msg_mid");
            TsPage(TsMsgSheet, TsUpSheet, 0.45f, "보물찾기", 2, "메세지에서 오른쪽으로 → 보물찾기");
            TsCheck(() => HpOpen(HpRules), () => $"  └ 보던 주최수칙이 그대로 떠 있다 ({HpState()})");
            HpSwipeBack(HpRules, 0.45f, 12, 0, true, "돌아온 주최수칙에서 오른쪽으로 — 뒤로");

            // 5) 처음 주최 — 주최수칙 동의 → 양식이 이어서 들어온다 (주최수칙은 왼쪽으로 나감) · 머리 줄 '‹ 이 위치에 보물 숨기기'
            HpSlide(() => Click(HpHubC + "Hero"), HpRules, true, "'지금 이 자리에 보물 숨기기' (처음 주최) → 주최수칙", null);
            Wait(() => HpRows(HpRules + "/Viewport/Content/List") == 8 && Active(HpRules + "/Viewport/Content/AgreeButton"), 5f, "수칙 · 동의 버튼");
            Do(() => Click(HpRules + "/Viewport/Content/Agree"));
            Sleep(0.2f);
            HpSlide(() => Click(HpRules + "/Viewport/Content/AgreeButton"), HpForm, true, "동의하고 보물 숨기기 → 양식이 오른쪽에서 들어온다", "huntpages_rules_form_mid", HpRules);
            Sleep(0.3f);
            Shot("huntpages_form");
            TsCheck(() => hpAccepted && TextOf(HpForm + "/Head0926/Title") == "이 위치에 보물 숨기기" && HpHeadOverViewport(HpForm),
                () => $"  └ 동의 저장(가짜 서버 {hpAccepted}) · 맨 위 '‹ 이 위치에 보물 숨기기' ({HpHeadNote(HpForm)})");
            HpScrollKeepsHead(HpForm, "숨기기 양식");

            // 6) 쓰던 숨기기 — 창을 닫았다 열어도 그대로 · 앱을 껐다 켜도 (PlayerPrefs)
            Do(() =>
            {
                HpInput("titleInput").text = "시험 숨긴 보물 — 분수대 옆";
                HpInput("hintInput").text = "물소리가 들리는 곳";
                HpInput("prizeInput").text = "아메리카노";
                Click(HpF + "PlayerChips/Chip_30");
            });
            Sleep(0.2f);
            Do(() => Click("UploadPage/DockMirror0926/XButton_Upload"));
            Wait(() => !Active(TsUp), 4f, "도크 칸으로 보물찾기 창 닫기");
            Check(() =>
            {
                string d = PlayerPrefs.GetString(HpDraftKey, "");
                log.Add("  적어 둔 숨기기: " + d);
                return d.Contains("분수대 옆") && d.Contains("물소리") && d.Contains("아메리카노") && d.Contains("\"players\":\"30\"");
            }, "창을 닫으면 쓰던 숨기기를 적어 둔다 (제목 · 힌트 · 상품 · 고른 칩)");
            Do(() => Click("Dock0926/Hunt_Button0926"));
            Wait(() => Active(HpForm) && Active(TsUp), 5f, "보물찾기 다시 열기");
            Sleep(0.6f);
            Shot("huntpages_form_reopen");
            TsCheck(() => HpOpen(HpForm) && HpFormIs("시험 숨긴 보물 — 분수대 옆", "물소리가 들리는 곳", "아메리카노", "30"),
                () => $"다시 열면 숨기기 양식 그대로 — 쓰던 글 · 칩 ({HpFormNote()} · {HpState()})");
            Do(() =>
            {
                HpInput("titleInput").text = ""; HpInput("hintInput").text = ""; HpInput("prizeInput").text = "";
                if (HpPicked() != null) HpPicked()["players"] = "100";
                HpCall("LoadDraft");
            });
            TsCheck(() => HpFormIs("시험 숨긴 보물 — 분수대 옆", "물소리가 들리는 곳", "아메리카노", "30"), () => $"앱을 껐다 켠 것처럼(칸을 비우고 적어 둔 것 읽기) — 그대로 돌아온다 ({HpFormNote()})");
            HpSwipeBack(HpForm, 0.45f, 12, 0, true, "숨기기 양식 위에서 오른쪽으로 — 뒤로 (쓰던 것은 남는다)");
            Check(() => PlayerPrefs.GetString(HpDraftKey, "").Contains("분수대 옆"), "  └ 뒤로 가도 적어 둔 숨기기는 그대로");
            HpSlide(() => Click(HpHubC + "Hero"), HpForm, true, "다시 '지금 이 자리에 보물 숨기기' (동의함) → 바로 양식", null);
            TsCheck(() => HpFormIs("시험 숨긴 보물 — 분수대 옆", "물소리가 들리는 곳", "아메리카노", "30"), () => $"  └ 쓰던 글 · 칩 그대로 ({HpFormNote()})");
            TsPage(TsUpSheet, TsMsgSheet, -0.45f, "메세지", 3, "숨기기 양식 위에서 왼쪽으로 → '메세지'");
            TsPage(TsMsgSheet, TsUpSheet, 0.45f, "보물찾기", 2, "메세지 → 보물찾기");
            TsCheck(() => HpOpen(HpForm) && HpFormIs("시험 숨긴 보물 — 분수대 옆", "물소리가 들리는 곳", "아메리카노", "30"), () => $"  └ 숨기기 양식 · 쓰던 글 그대로 ({HpFormNote()} · {HpState()})");
            HpSlide(() => Click(HpForm + "/Head0926"), HpForm, false, "'‹ 이 위치에 보물 숨기기' 누름 → 처음 화면", null);

            // 7) 근처 보물찾기 줄 → 보물 정보 (쪽 이름 '보물 정보') → 오른쪽으로 밀어 뒤로
            HpSlide(() => HpClickRow(HpHubC + "NearList", 0), HpDetail, true, "근처 보물찾기 줄 → 보물 정보", null);
            Sleep(0.3f);
            Shot("huntpages_detail");
            TsCheck(() => TextOf(HpDetail + "/Head0926/Title") == "보물 정보" && TextOf(HpDetail + "/Viewport/Content/Title").Contains("광화문") && HpHeadOverViewport(HpDetail),
                () => $"  └ 맨 위 '‹ 보물 정보' · 그 게임 ({TextOf(HpDetail + "/Viewport/Content/Title")} · {HpHeadNote(HpDetail)})");
            HpSwipeBack(HpDetail, 0.45f, 12, 0, true, "보물 정보 위에서 오른쪽으로 — 뒤로");

            // 8) 다섯 언어 — 제목 줄 링크 · 고르기 줄 · 쪽 머리 줄
            foreach (var code in HpLangs)
            {
                string c = code;
                Do(() => HpLang(c));
                Wait(() => HpRows(HpHubC + "MineList") >= 3, 4f, c + " — 처음 화면 다시 받음");
                Sleep(0.3f);
                Shot("huntpages_" + c + "_hub");
                TsCheck(() => HpLinkOnTitleRow(out _) && HpFits(HpLink + "/Label") && HpFits(HpHubC + "MineSeg0926/Tab0/Label0926") && HpFits(HpHubC + "MineSeg0926/Tab1/Label0926"),
                    () => { bool row = HpLinkOnTitleRow(out string n); return $"[{c}] 제목 줄 '{TextOf(HpTitle)}' · '{TextOf(HpLink + "/Label")}' 안 겹침 {(row ? "ok" : "아님")} ({n}) · 링크 글 한 줄 {(HpFits(HpLink + "/Label") ? "ok" : "아님")} ({HpFitNote(HpLink + "/Label")}) · 고르기 줄 '{TextOf(HpHubC + "MineSeg0926/Tab0/Label0926")} / {TextOf(HpHubC + "MineSeg0926/Tab1/Label0926")}' 한 줄 ({HpFitNote(HpHubC + "MineSeg0926/Tab0/Label0926")} · {HpFitNote(HpHubC + "MineSeg0926/Tab1/Label0926")})"; });
                Do(() => { Click(HpLink); hpPages?.EditorSettle(); });
                Wait(() => HpRows(HpRules + "/Viewport/Content/List") == 8, 4f, c + " — 주최수칙");
                Sleep(0.3f);
                Shot("huntpages_" + c + "_rules");
                TsCheck(() => HpFits(HpRules + "/Head0926/Title") && TextOf(HpRules + "/Head0926/Title") == HpWord(c, "주최수칙", "Host rules", "主催ルール", "主办规则", "Normas para organizar"),
                    () => $"[{c}] 주최수칙 머리 줄 '{TextOf(HpRules + "/Head0926/Title")}' ({HpFitNote(HpRules + "/Head0926/Title")})");
                Do(() => { hpPages?.Back(true); HpCall("EnterHub"); Click(HpHubC + "Hero"); hpPages?.EditorSettle(); });
                Sleep(0.4f);
                Shot("huntpages_" + c + "_form");
                TsCheck(() => HpFits(HpForm + "/Head0926/Title") && TextOf(HpForm + "/Head0926/Title") == HpWord(c, "이 위치에 보물 숨기기", "Hide a treasure here", "この場所に宝を隠す", "在此处藏宝", "Esconder un tesoro aquí"),
                    () => $"[{c}] 양식 머리 줄 '{TextOf(HpForm + "/Head0926/Title")}' ({HpFitNote(HpForm + "/Head0926/Title")})");
                Do(() => { hpPages?.Back(true); HpCall("EnterHub"); });
                Sleep(0.2f);
            }
            Do(() => HpLang(null));
            Wait(() => HpRows(HpHubC + "MineList") >= 3, 4f, "한국어로 — 처음 화면 다시 받음");

            // 9) 가로 화면 — 처음 화면 · 주최수칙
            Do(() => Rotate(true));
            Sleep(1.2f);
            Shot("huntpages_land_hub");
            TsCheck(() => HpLinkOnTitleRow(out _), () => { HpLinkOnTitleRow(out string n); return "가로 화면 — '주최수칙 보기' 제목 줄 오른쪽 · 안 겹침 (" + n + ")"; });
            HpSlide(() => Click(HpLink), HpRules, true, "가로 화면 — 주최수칙이 오른쪽에서 들어온다", "huntpages_land_rules_mid");
            Sleep(0.3f);
            Shot("huntpages_land_rules");
            TsCheck(() => HpHeadOverViewport(HpRules) && HpFits(HpRules + "/Head0926/Title"), () => $"  └ 가로 화면 머리 줄 ({HpHeadNote(HpRules)})");
            HpSlide(() => Click(HpRules + "/Head0926"), HpRules, false, "가로 화면 — '‹ 주최수칙' → 처음 화면", null);
            Do(() => Rotate(false));
            Sleep(1.0f);

            // 끝 — 되돌리기
            Do(() =>
            {
                log.Add("  가짜 서버가 받은 것: " + string.Join(" · ", hpCalls.ConvertAll(s => s.Length > 48 ? s.Substring(0, 48) : s)));
                HpCall("ClearDraft");
                foreach (var f in new[] { "titleInput", "hintInput", "prizeInput" }) { var i = HpInput(f); if (i != null) i.text = ""; }
                if (HpPicked() != null) HpPicked()["players"] = "100";
                HpCall("SaveDraft");   // 다 처음 값이면 지운다
                HpRestorePrefs();
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                if (tsLogin) { SfLogin(false); tsLogin = false; }
            });
            Do(() => Click("UploadPage/DockMirror0926/XButton_Upload"));
            Sleep(0.6f);
            Do(() =>
            {
                R0926HuntApi.EditorFake = null;
                hpRun = false;
                log.Add("  끝: 열린 창 " + OpenPanels());
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            });
        }

        private static void HpRestorePrefs()
        {
            if (hpDraftWas != null) PlayerPrefs.SetString(HpDraftKey, hpDraftWas); else PlayerPrefs.DeleteKey(HpDraftKey);
            if (hpTabWas >= 0) PlayerPrefs.SetInt(HpTabKey, hpTabWas); else PlayerPrefs.DeleteKey(HpTabKey);
        }

        // 플레이를 도중에 끈 경우 (Tick) — 창이 꺼지며 저장한 시험 초안 · 탭을 원래 값으로, 가짜 서버도 뗀다
        private static void HpFinish()
        {
            if (!hpRun) return;
            hpRun = false;
            R0926HuntApi.EditorFake = null;
            HpRestorePrefs();
            PlayerPrefs.Save();
        }

        // ── 가짜 서버 (R0926HuntApi.EditorFake) ──────────────────────
        private static KeyValuePair<long, string>? HpFake(string method, string path, string body)
        {
            hpCalls.Add(method + " " + path);
            string p = path;
            int q = p.IndexOf('?');
            if (q >= 0) p = p.Substring(0, q);
            if (method == "GET" && p == "/api/hunts/nearby") return HpOk(HpNearbyJson());
            if (method == "GET" && p == "/api/hunts/mine")
                return HpOk(hpMineEmpty ? "{\"ok\":true,\"joined\":[],\"hosted\":[]}"
                    : "{\"ok\":true,\"joined\":[" + HpGame(990201, "live", "시험 경복궁 보물찾기", false, true, 0) + "," + HpGame(990202, "ended", "시험 서촌 골목 보물찾기", false, true, 1) + ","
                      + HpGame(990203, "ended", "시험 청계천 보물찾기", false, true, 0) + "],\"hosted\":[" + HpGame(990301, "live", "시험 우리 동네 보물찾기", true, false, 0) + ","
                      + HpGame(990302, "scheduled", "시험 주말 공원 보물찾기", true, false, 0) + "," + HpGame(990303, "ended", "시험 지난주 보물찾기", true, false, 0) + ","
                      + HpGame(990304, "cancelled", "시험 비 오는 날 보물찾기", true, false, 0) + "]}");
            if (method == "GET" && p == "/api/hunts/rules") return HpOk(HpRulesJson(path.Contains("lang=ko") || !path.Contains("lang=")));
            if (method == "POST" && p == "/api/hunts/rules/accept") { hpAccepted = true; return HpOk("{\"ok\":true}"); }
            if (method == "GET" && p == "/api/hunts/prefs") return HpOk("{\"prefs\":{\"enabled\":true}}");
            if (method == "POST" && p.EndsWith("/near")) return HpOk("{\"ok\":true,\"rank\":0}");
            if (method == "GET" && p.StartsWith("/api/hunts/") && int.TryParse(p.Substring("/api/hunts/".Length), out int id))
            {
                if (id == 990101) return HpOk("{\"hunt\":" + HpGame(990101, "live", "시험 광화문 보물찾기", false, false, 0) + "}");
                return new KeyValuePair<long, string>(404, "{\"error\":\"not_found\"}");
            }
            return null;   // 그 밖은 닿지 않는 주소로 (EditorBase)
        }
        private static KeyValuePair<long, string>? HpOk(string json) => new KeyValuePair<long, string>(200, json);

        private static string HpNearbyJson() =>
            "{\"prefs\":{\"enabled\":true},\"host_rules\":{\"accepted\":" + (hpAccepted ? "true" : "false") + ",\"version\":2},\"hosted\":[],\"joined\":[],\"hunts\":["
            + HpGame(990101, "live", "시험 광화문 보물찾기", false, false, 0) + "]}";

        private static string HpIso(double hours) => DateTime.UtcNow.AddHours(hours).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        // 게임 한 판 — 진행 중(5시간 남음) · 예정(3시간 뒤) · 끝 · 취소(사흘 전)
        private static string HpGame(int id, string status, string title, bool host, bool joined, int rank)
        {
            string t = status == "scheduled" ? ",\"starts_at\":\"" + HpIso(3) + "\",\"ends_at\":\"" + HpIso(27) + "\""
                     : status == "live" ? ",\"starts_at\":\"" + HpIso(-2) + "\",\"ends_at\":\"" + HpIso(5) + "\""
                     : ",\"starts_at\":\"" + HpIso(-80) + "\",\"ends_at\":\"" + HpIso(-56) + "\",\"ended_at\":\"" + HpIso(-60) + "\"";
            return "{\"id\":" + id + ",\"status\":\"" + status + "\",\"title\":\"" + title + "\",\"is_host\":" + (host ? "true" : "false")
                   + ",\"me\":{\"joined\":" + (joined ? "true" : "false") + ",\"rank\":" + rank + ",\"gave_up\":false},\"full\":false,\"official\":false,\"mode\":\"touch\""
                   + ",\"participants\":" + (3 + id % 7) + ",\"max_players\":100,\"winners_max\":1,\"found\":" + (status == "ended" ? 1 : 0)
                   + ",\"distance_m\":" + (300 + id % 900) + ",\"prize\":\"아메리카노 기프티콘\",\"audience\":\"all\",\"object_kind\":\"chest\""
                   + ",\"host_id\":\"" + (host ? SfMe : "hp_host") + "\",\"host_name\":\"" + (host ? SfMe : "우팡이") + "\"" + t + "}";
        }

        // 주최수칙 — 길게 여덟 가지 (글이 머리 줄 아래로 굴러가는지 보려고). 본문은 가짜 — 한국어가 아니면 영어로
        private static string HpRulesJson(bool ko)
        {
            var items = new List<string>();
            for (int i = 1; i <= 8; i++)
            {
                string title = ko ? "수칙 " + i + " — 누구나 갈 수 있는 곳에 숨겨요" : "Rule " + i + " — hide it where anyone can go";
                string body = ko ? "다른 사람의 집 · 가게 안 · 위험한 곳에는 숨기지 않아요. 찾는 사람이 길을 건너거나 담을 넘지 않아도 되는 곳이어야 해요. 상품은 약속한 대로 꼭 전해 주세요."
                                 : "Never hide it in homes, inside shops or dangerous spots. Finders should never need to cross roads or climb walls. Always deliver the promised prize.";
                items.Add("{\"title\":\"" + title + "\",\"body\":\"" + body + "\",\"warn\":" + (i == 4 ? "true" : "false") + "}");
            }
            return "{\"version\":2,\"accepted\":" + (hpAccepted ? "true" : "false") + ",\"title\":\"" + (ko ? "보물을 숨기기 전에 꼭 읽어 주세요" : "Please read before hiding a treasure")
                   + "\",\"agree\":\"" + (ko ? "주최수칙을 읽었고 지킬게요" : "I have read and will follow the host rules") + "\",\"items\":[" + string.Join(",", items) + "]}";
        }

        // ── 움직임 ────────────────────────────────────────────────
        // act 뒤 page 가 들어오거나(opening) 나가는 동안 프레임마다 — 중간 자리를 지나는지 · 처음 화면이 쪽 왼쪽 끝에 붙어 가는지 · 탭은 그대로인지.
        // from = 앞 아래 쪽 (주최수칙 → 양식처럼 쪽에서 쪽으로) — 그 쪽은 왼쪽으로 나가야 한다
        private static void HpSlide(Action act, string page, bool opening, string name, string shot, string from = null)
        {
            bool mid = false, joinOk = true;
            float fromMin = 0f, joinDev = 0f;
            Action watch = () =>
            {
                var p = Find(page) as RectTransform;
                if (p == null || !p.gameObject.activeInHierarchy) return;
                float w = Mathf.Max(1f, p.rect.width), x = p.anchoredPosition.x;
                if (x > w * 0.1f && x < w * 0.9f)
                {
                    mid = true;
                    if (shot != null && !hpMidShot && x > w * 0.3f && x < w * 0.7f) { hpMidShot = true; ScreenCapture.CaptureScreenshot(Path.Combine(dir, "test_" + shot + ".png")); }
                    if (from == null)
                    {
                        var h = Find(HpHub) as RectTransform;
                        if (h != null) joinDev = Mathf.Max(joinDev, Mathf.Abs(ScreenRect(h).xMax - ScreenRect(p).xMin));
                    }
                }
                if (from != null) { var f = Find(from) as RectTransform; if (f != null && f.gameObject.activeInHierarchy) fromMin = Mathf.Min(fromMin, f.anchoredPosition.x); }
            };
            Do(() => { hpMidShot = false; mid = false; joinOk = true; fromMin = 0f; joinDev = 0f; act(); });
            TsUntil(() => hpPages != null && !hpPages.Moving && (opening ? HpOpen(page) : !Active(page) && HpHubRest()), 4f, watch, name);
            TsWatchFor(0.15f, watch);
            Do(() => { joinOk = from != null || joinDev < 3f; log.Add($"  {name}: 지나감 {(mid ? "봄" : "못 봄")} · 처음 화면 붙음 어긋남 {joinDev:0.0}{(from != null ? $" · 앞 쪽 가장 왼쪽 {fromMin:0}" : "")} · {HpState()}"); });
            TsCheck(() => mid && joinOk && (from == null || fromMin < -50f) && (opening ? HpOpen(page) : !Active(page) && HpHubRest()) && TsTabs() == "보물찾기",
                () => $"{name} — 옆으로 밀려 {(opening ? "들어옴" : "나감")}{(from != null ? " · 앞 쪽은 왼쪽으로 나감" : " · 처음 화면이 쪽 왼쪽 끝에 붙어 감")} ({HpState()} · 탭 {TsTabs()})");
        }

        // 쪽 위에서 손가락 한 번 (오른쪽) — closes = 놓으면 처음 화면 · 아니면 제자리. 하단 탭 넘기기 · 카드 끝 넘기기(3D모델로)는 끼지 않는다
        private static void HpSwipeBack(string page, float fx, int stepsN, int hold, bool closes, string name, string shot = null)
        {
            Action watch = () =>
            {
                if (R0926TabPager.Paging) hpPaged = true;
                if (tsCards != null && tsCards.EdgeMoving) hpEdged = true;
                var p = Find(page) as RectTransform;
                if (p == null || !p.gameObject.activeInHierarchy) return;
                float x = p.anchoredPosition.x;
                hpMaxX = Mathf.Max(hpMaxX, x);
                if (hpDown) hpDownX = x;
                var h = Find(HpHub) as RectTransform;
                if (x > 1f && h != null) { hpMoved = true; hpJoinDev = Mathf.Max(hpJoinDev, Mathf.Abs(ScreenRect(h).xMax - ScreenRect(p).xMin)); }
            };
            Do(() => { hpPaged = hpEdged = hpMoved = false; hpMaxX = hpDownX = hpJoinDev = 0f; hpDown = true; });
            TsSwipe(() => TsPoint(page, fx), fx, stepsN, hold, watch, shot);
            Do(() => hpDown = false);
            TsUntil(() => !R0926TabPager.Paging && hpPages != null && !hpPages.Moving && (closes ? !Active(page) : HpOpen(page)), 3f, watch, name + " — 자리 잡기");
            TsWatchFor(0.3f, watch);
            Do(() => log.Add($"  {name}: 쪽 가장 많이 {hpMaxX:0} · 손 뗄 때 {hpDownX:0} · 처음 화면 붙음 어긋남 {hpJoinDev:0.0} · 탭 넘기기 {(hpPaged ? "잡음" : "안 잡음")} · 카드 끝 {(hpEdged ? "움직임" : "없음")} · {HpState()}"));
            TsCheck(() => !hpPaged && !hpEdged && TsTabs() == "보물찾기" && tsCards != null && tsCards.AloneShowing && tsCards.GetCurrentPanel() == 2,
                () => $"{name} — 하단 탭 넘기기 · 카드 끝 넘기기(3D모델)는 끼지 않고 보물찾기 그대로 (지금 {TsTabs()})");
            TsCheck(() => hpMoved && hpJoinDev < 3f, () => $"{name} — 쪽이 손가락을 따라 오른쪽으로 · 처음 화면이 쪽 왼쪽 끝에 붙어 돌아온다 (어긋남 {hpJoinDev:0.0})");
            if (closes) TsCheck(() => !Active(page) && HpHubRest(), () => $"{name} — 손을 떼면 처음 화면 · '주최수칙 보기' 다시 보이고 눌림 ({HpState()})");
            else TsCheck(() => HpOpen(page), () => $"{name} — 덜 밀면 쪽이 제자리 (가장 많이 {hpMaxX:0} · {HpState()})");
        }

        // 글을 맨 아래로 굴려도 머리 줄은 그 자리
        private static void HpScrollKeepsHead(string page, string label)
        {
            Rect before = default;
            float y0 = 0f;
            Do(() =>
            {
                var h = Find(page + "/Head0926") as RectTransform;
                var c = Find(page + "/Viewport/Content") as RectTransform;
                before = h != null ? ScreenRect(h) : default;
                y0 = c != null ? c.anchoredPosition.y : 0f;
                var sr = Find(page)?.GetComponent<ScrollRect>();
                if (sr != null) { sr.StopMovement(); sr.verticalNormalizedPosition = 0f; }
            });
            Sleep(0.2f);
            Shot("huntpages_" + (page == HpRules ? "rules" : "form") + "_scrolled");
            TsCheck(() =>
            {
                var h = Find(page + "/Head0926") as RectTransform;
                var c = Find(page + "/Viewport/Content") as RectTransform;
                if (h == null || c == null) return false;
                var r = ScreenRect(h);
                return Mathf.Abs(r.yMin - before.yMin) < 0.5f && Mathf.Abs(r.yMax - before.yMax) < 0.5f && c.anchoredPosition.y - y0 > 200f;
            }, () => { var c = Find(page + "/Viewport/Content") as RectTransform; return $"  └ {label} 글을 아래로 굴려도 머리 줄은 그 자리 (글 {(c != null ? c.anchoredPosition.y - y0 : 0f):0} 올라감)"; });
            Do(() => { var sr = Find(page)?.GetComponent<ScrollRect>(); if (sr != null) { sr.StopMovement(); sr.verticalNormalizedPosition = 1f; } });
            Sleep(0.1f);
        }

        // ── 조회 ─────────────────────────────────────────────────
        private static CanvasGroup HpGroup(string path) { var t = Find(path); return t != null ? t.GetComponent<CanvasGroup>() : null; }
        private static float HpX(string path) { var r = Find(path) as RectTransform; return r != null && r.gameObject.activeInHierarchy ? r.anchoredPosition.x : float.NaN; }

        // 처음 화면이 제자리에 다 보이고 눌린다 · 제목 줄 '주최수칙 보기'도
        private static bool HpHubRest()
        {
            var g = HpGroup(HpHub); var lg = HpGroup(HpLink);
            return hpPages != null && hpPages.Current == null && Active(HpHub) && Mathf.Abs(HpX(HpHub)) < 0.5f
                   && (g == null || (g.alpha > 0.99f && g.blocksRaycasts)) && lg != null && lg.alpha > 0.99f && lg.blocksRaycasts;
        }
        // 아래 쪽이 다 들어와 처음 화면 · 링크는 안 보이고 안 눌린다
        private static bool HpHubHidden()
        {
            var g = HpGroup(HpHub); var lg = HpGroup(HpLink);
            return g != null && g.alpha < 0.01f && !g.blocksRaycasts && lg != null && lg.alpha < 0.01f && !lg.blocksRaycasts;
        }
        private static bool HpOpen(string page) => hpPages != null && Active(page) && Mathf.Abs(HpX(page)) < 0.5f && hpPages.Current == Find(page) && !hpPages.Moving && HpHubHidden();
        private static string HpState()
        {
            var g = HpGroup(HpHub); var lg = HpGroup(HpLink);
            string cur = hpPages == null ? "없음" : hpPages.Current == null ? "처음 화면" : hpPages.Current.name;
            return $"쪽 {cur} · 처음 화면 x {HpX(HpHub):0} 알파 {(g != null ? g.alpha : 1f):0.00} · 링크 알파 {(lg != null ? lg.alpha : -1f):0.00}";
        }

        // '주최수칙 보기' — 제목 줄과 세로 가운데가 같고 · 카드 오른쪽 끝 안 · 제목보다 작은 글씨 · 두 글이 안 겹친다
        private static bool HpLinkOnTitleRow(out string note)
        {
            note = "없음";
            var link = Find(HpLink) as RectTransform;
            var title = Find(HpTitle) as RectTransform;
            var card = Find(HpCard.TrimEnd('/')) as RectTransform;
            var lt = Find(HpLink + "/Label")?.GetComponent<Text>();
            var tt = title != null ? title.GetComponent<Text>() : null;
            if (link == null || title == null || card == null || lt == null || tt == null) return false;
            Rect lr = ScreenRect(link), tr = ScreenRect(title), cr = ScreenRect(card);
            var cv = CanvasRoot()?.GetComponent<Canvas>();
            float s = cv != null ? cv.scaleFactor : 1f;
            float titleEnd = tr.xMin + tt.preferredWidth * s;
            float used = lt.resizeTextForBestFit && lt.cachedTextGenerator.fontSizeUsedForBestFit > 0 ? lt.cachedTextGenerator.fontSizeUsedForBestFit : lt.fontSize;
            float linkW = Mathf.Min(lr.width, lt.preferredWidth * s * used / Mathf.Max(1, lt.fontSize));
            float linkStart = lr.xMax - linkW;
            note = $"세로 가운데 차 {Mathf.Abs(lr.center.y - tr.center.y):0.0} · 카드 오른쪽 여백 {cr.xMax - lr.xMax:0} · 제목 끝 {titleEnd:0} · 링크 글 시작 {linkStart:0} · 글씨 {used:0}/{tt.fontSize}";
            return Mathf.Abs(lr.center.y - tr.center.y) < 2f && lr.xMax <= cr.xMax + 0.5f && cr.xMax - lr.xMax > 10f && titleEnd + 20f * s < linkStart && used < tt.fontSize;
        }

        // 머리 줄 바로 아래부터 글 (Viewport 위 끝 = 머리 줄 아래 끝)
        private static bool HpHeadOverViewport(string page)
        {
            var h = Find(page + "/Head0926") as RectTransform;
            var v = Find(page + "/Viewport") as RectTransform;
            return h != null && v != null && h.gameObject.activeInHierarchy && Mathf.Abs(ScreenRect(v).yMax - ScreenRect(h).yMin) < 1.5f && h.Find("Icon0926") != null;
        }
        private static string HpHeadNote(string page)
        {
            var h = Find(page + "/Head0926") as RectTransform;
            var v = Find(page + "/Viewport") as RectTransform;
            return h == null || v == null ? "머리 줄 없음" : $"머리 줄 아래 {ScreenRect(h).yMin:0} · 글 위 {ScreenRect(v).yMax:0} · '{TextOf(page + "/Head0926/Title")}'";
        }

        // 한 줄에 들어갔다 (넘치지 않음 · 자동 줄임 30 이상)
        private static bool HpFits(string path)
        {
            var t = Find(path)?.GetComponent<Text>();
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            int used = t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit : t.fontSize;
            return used >= 28 && t.cachedTextGenerator.lineCount <= 1 && TextCut(t) == null;
        }
        private static string HpFitNote(string path)
        {
            var t = Find(path)?.GetComponent<Text>();
            if (t == null) return "없음";
            int used = t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit : t.fontSize;
            return $"글씨 {used} · 줄 {t.cachedTextGenerator.lineCount}{(TextCut(t) != null ? " · 넘침 " + TextCut(t) : "")}";
        }

        private static int HpRows(string list)
        {
            var t = Find(list);
            int n = 0;
            if (t != null) foreach (Transform c in t) if (c.gameObject.activeSelf) n++;
            return n;
        }
        private static Transform HpRow(string list, int i)
        {
            var t = Find(list);
            if (t == null) return null;
            int n = 0;
            foreach (Transform c in t) if (c.gameObject.activeSelf && n++ == i) return c;
            return null;
        }
        private static string HpBadges(string list)
        {
            var t = Find(list);
            var b = new List<string>();
            if (t != null) foreach (Transform c in t) if (c.gameObject.activeSelf) b.Add(c.Find("Badge")?.GetComponent<Text>()?.text ?? "-");
            return string.Join(",", b);
        }
        private static string HpSub(string list, int i) => HpRow(list, i)?.Find("Sub")?.GetComponent<Text>()?.text ?? "";
        private static void HpClickRow(string list, int i)
        {
            var b = HpRow(list, i)?.GetComponent<Button>();
            if (b != null) b.onClick.Invoke(); else log.Add("  줄 없음 " + list + " " + i);
        }

        // 고르기 줄 — on 칸만 알약 · 흰 글씨
        private static bool HpSegIs(int on)
        {
            for (int i = 0; i < 2; i++)
            {
                var pill = Find(HpHubC + "MineSeg0926/Tab" + i)?.GetComponent<Image>();
                var label = Find(HpHubC + "MineSeg0926/Tab" + i + "/Label0926")?.GetComponent<Text>();
                if (pill == null || label == null) return false;
                bool lit = pill.color.a > 0.1f && label.color == Color.white;
                if (lit != (i == on)) return false;
            }
            return true;
        }
        private static string HpSeg()
        {
            var parts = new List<string>();
            for (int i = 0; i < 2; i++)
            {
                var pill = Find(HpHubC + "MineSeg0926/Tab" + i)?.GetComponent<Image>();
                var label = Find(HpHubC + "MineSeg0926/Tab" + i + "/Label0926")?.GetComponent<Text>();
                parts.Add(label == null ? "없음" : $"{label.text} 알약 {(pill != null ? pill.color.a : -1f):0.00}");
            }
            return string.Join(" / ", parts);
        }

        // ── 카드 속 (리플렉션) ────────────────────────────────────
        private static object HpField(string name) => hpCard != null ? typeof(R0926HuntCard).GetField(name, NPI)?.GetValue(hpCard) : null;
        private static void HpCall(string name)
        {
            var m = hpCard != null ? typeof(R0926HuntCard).GetMethod(name, NPI) : null;
            if (m == null) { log.Add("  카드 함수 없음 " + name); return; }
            m.Invoke(hpCard, null);
        }
        private static InputField HpInput(string name) => HpField(name) as InputField;
        private static Dictionary<string, string> HpPicked() => HpField("picked") as Dictionary<string, string>;
        private static bool HpFormIs(string title, string hint, string prize, string players)
        {
            var p = HpPicked();
            return HpInput("titleInput")?.text == title && HpInput("hintInput")?.text == hint && HpInput("prizeInput")?.text == prize
                   && p != null && p.TryGetValue("players", out var v) && v == players && HpChipOn("PlayerChips", players);
        }
        private static bool HpChipOn(string box, string v)
        {
            var l = Find(HpF + box + "/Chip_" + v + "/Label")?.GetComponent<Text>();
            return l != null && l.fontStyle == FontStyle.Bold;
        }
        private static string HpFormNote()
        {
            var p = HpPicked();
            return $"제목 '{HpInput("titleInput")?.text}' · 힌트 '{HpInput("hintInput")?.text}' · 상품 '{HpInput("prizeInput")?.text}' · 인원 {(p != null && p.TryGetValue("players", out var v) ? v : "-")}";
        }

        // 언어 바꾸기 — 고정 문구(R0926LocalizedText)를 다시 그리고 처음 화면을 다시 받는다 (줄 · 고르기 줄은 코드가 그 말로)
        private static void HpLang(string code)
        {
            AppLanguage.EditorOverride = code;
            foreach (var l in UnityEngine.Object.FindObjectsByType<R0926LocalizedText>(FindObjectsInactive.Include)) l.Set(l.ko, l.en, l.ja, l.zh, l.es);
            HpCall("EnterHub");
        }
        private static string HpWord(string code, string ko, string en, string ja, string zh, string es) =>
            code == "en" ? en : code == "ja" ? ja : code == "zh" ? zh : code == "es" ? es : ko;
    }
}
