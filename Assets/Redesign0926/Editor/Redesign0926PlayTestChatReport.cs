using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 대화방 '···' (chatreport) — R0926ChatMenu · R0926ChatReportSheet.
    /// 대표님 「대화창 우측상단 '...' 눌러서 '신고하기' 눌렀을 때 사유 작성하도록 해줘. 그리고 '차단하기' 의 경우 한번 더 눌러서 차단확인하도록」.
    /// 서버 없이 — 신고는 ReportService.EditorFake 가 받고, 차단 · 대화 목록은 아무도 받지 않는 내 PC 자리로 보낸다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string CrSheet = "ChatRoomPanel/ChatReportSheet0926", CrCard = CrSheet + "/Card0926";
        private static MessagePanelManager crMpm;
        private static R0926ChatMenu crMenu;
        private static R0926ChatReportSheet crSheet;
        private static GameObject crPop;
        private static string crSent;
        private static bool crOk = true, crRun;

        private static void PlanChatReport()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                if (Active("LoginPromptPanel")) LoginManager.Instance?.CloseLoginPrompt();
            });
            Sleep(0.5f);
            Do(() =>
            {
                crRun = true;
                crSent = null;
                crOk = true;
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                R0926ChatMenu.EditorBase = NmDeadStub;
                ReportService.EditorFake = json => { crSent = json; return crOk; };
                SfLogin(true, PfId);
                crMpm = UnityEngine.Object.FindAnyObjectByType<MessagePanelManager>(FindObjectsInactive.Include);
                crMenu = UnityEngine.Object.FindAnyObjectByType<R0926ChatMenu>(FindObjectsInactive.Include);
                crSheet = UnityEngine.Object.FindAnyObjectByType<R0926ChatReportSheet>(FindObjectsInactive.Include);
                crPop = crMenu != null ? typeof(R0926ChatMenu).GetField("popover", NPI)?.GetValue(crMenu) as GameObject : null;
            });
            Check(() => crMpm != null && crMenu != null && crSheet != null && crPop != null, "준비: 대화방 메뉴 · 신고 사유 시트 · 메뉴 팝오버");
            Do(() => Click("Dock0926/Message_Button"));
            Sleep(0.6f);
            Do(() => crMpm.OpenChatRoom("cr_peer", "연남동이웃", null, false));
            Wait(() => Active("ChatRoomPanel"), 4f, "대화방");
            Sleep(0.5f);

            // 1) 차단하기 — 처음 누르면 「한 번 더 누르면 차단」 (보내지 않음) · 4초 지나면 처음으로
            Do(() => crMenu.TogglePopover());
            Sleep(0.3f);
            Shot("chatreport_menu");
            Do(() => CrRow("Block0926"));
            Sleep(0.2f);
            Shot("chatreport_block_armed");
            Check(() =>
            {
                var t = crPop.transform.Find("Block0926/Label0926")?.GetComponent<Text>();
                log.Add($"  차단 줄 '{(t != null ? t.text : "-")}' · 빨강 {(t != null && t.color.r > 0.9f && t.color.g < 0.6f)} · 메뉴 열림 {crPop.activeInHierarchy} · 보냄 {crMenu.EditorBusy}");
                return crMenu.EditorArmed && !crMenu.EditorBusy && crPop.activeInHierarchy && t != null && t.text == "한 번 더 누르면 차단"
                    && t.color.r > 0.9f && t.color.g < 0.6f && CrFits(t);
            }, "'차단하기'를 처음 누르면 차단하지 않고 줄이 빨갛게 '한 번 더 누르면 차단' (메뉴는 그대로)");
            Sleep(4.4f);
            Check(() =>
            {
                var t = crPop.transform.Find("Block0926/Label0926")?.GetComponent<Text>();
                return !crMenu.EditorArmed && !crMenu.EditorBusy && t != null && t.text == "차단하기";
            }, "4초 안에 다시 안 누르면 '차단하기'로 돌아온다 (차단 안 됨)");
            Do(() => CrRow("Block0926"));
            Sleep(0.2f);
            Do(() => crMenu.TogglePopover());
            Sleep(0.2f);
            Do(() => crMenu.TogglePopover());
            Sleep(0.2f);
            Check(() => !crMenu.EditorArmed && TextOf2(crPop.transform.Find("Block0926/Label0926")) == "차단하기", "메뉴를 닫았다 열면 처음부터 ('차단하기')");
            Do(() => CrRow("Block0926"));
            Sleep(0.2f);
            Do(() => CrRow("Block0926"));
            Sleep(0.1f);
            Check(() => !crPop.activeInHierarchy && !crMenu.EditorArmed, "한 번 더 누르면 차단을 보낸다 (메뉴가 닫힘 — 시험에선 아무도 안 받는 자리라 실패 안내)");
            Wait(() => !crMenu.EditorBusy, 8f, "차단 요청 끝");

            // 2) 신고하기 → 사유 시트
            Do(() => { crMenu.TogglePopover(); CrRow("Report0926"); });
            Sleep(0.5f);
            Shot("chatreport_sheet");
            Check(() => Active(CrSheet) && !crPop.activeInHierarchy && crSheet.EditorTarget == "cr_peer" && crSheet.EditorPicked < 0 && crSent == null,
                "'신고하기' → 바로 접수하지 않고 사유 시트 (그 대화 상대 · 아무것도 안 고른 채)");
            Check(() =>
            {
                bool ok = true;
                for (int i = 0; i < 4; i++) ok &= CrFits(Find(CrCard + "/Reason" + i + "/Label0926")?.GetComponent<Text>());
                ok &= CrFits(Find(CrCard + "/Title0926")?.GetComponent<Text>());
                return ok && TextOf(CrCard + "/Reason3/Label0926") == "기타" && TextOf(CrCard + "/Send0926/Label0926") == "신고하기" && Active(CrCard + "/Detail0926");
            }, "제목 · 사유 넷(스팸·광고 · 욕설·비방 · 음란·혐오 · 기타) · 자세한 내용 칸 · '신고하기'");
            Check(() =>
            {
                var m = Find(CrSheet)?.GetComponent<UploadInputMirror>();
                var src = m != null ? typeof(UploadInputMirror).GetField("sourceInputs", NPI)?.GetValue(m) as InputField[] : null;
                var f = Find(CrCard + "/Detail0926")?.GetComponent<InputField>();
                return src != null && f != null && Array.IndexOf(src, f) >= 0 && !f.enabled && f.lineType == InputField.LineType.MultiLineNewline && f.characterLimit == 300;
            }, "자세한 내용 칸은 키보드 위 입력줄로 (여러 줄 · 300자)");
            Do(() => Click(CrCard + "/Send0926"));
            Sleep(0.2f);
            Check(() => crSheet.EditorMessage == "신고하는 이유를 골라 주세요" && crSent == null, "사유를 안 고르고 '신고하기' → '신고하는 이유를 골라 주세요'");
            Do(() => Click(CrCard + "/Reason3"));
            Do(() => Click(CrCard + "/Send0926"));
            Sleep(0.2f);
            Shot("chatreport_other_empty");
            Check(() => crSheet.EditorPicked == 3 && crSheet.EditorMessage.StartsWith("'기타'는") && crSent == null, "'기타'에 내용이 없으면 → '기타는 자세한 내용을 적어 주세요'");
            Do(() => crSheet.EditorDetail("계속 광고 메시지를 보내요"));
            Do(() => Click(CrCard + "/Send0926"));
            Wait(() => !Active(CrSheet), 3f, "접수되면 닫힘");
            Check(() =>
            {
                log.Add("  보낸 신고: " + crSent);
                return crSent != null && crSent.Contains("\"target_type\":\"user\"") && crSent.Contains("\"target_id\":\"cr_peer\"")
                    && crSent.Contains("\"reason\":\"other\"") && crSent.Contains("\"detail\":\"dm") && crSent.Contains("계속 광고 메시지를 보내요");
            }, "보낸 신고 — 사람(user) · 그 대화 상대 · 사유 '기타' · 적은 내용");

            // 3) 다시 열면 처음부터 · 고르면 핑크 · 서버 실패면 그대로 · 취소 · 뒤로가기
            Do(() => { crMenu.TogglePopover(); CrRow("Report0926"); });
            Sleep(0.4f);
            Check(() => crSheet.EditorPicked < 0 && (Find(CrCard + "/Detail0926")?.GetComponent<InputField>()?.text ?? "x") == "", "다시 열면 고른 사유 · 적은 내용이 비어 있음");
            Do(() => Click(CrCard + "/Reason1"));
            Sleep(0.2f);
            Shot("chatreport_picked");
            Check(() =>
            {
                var on = Find(CrCard + "/Reason1")?.GetComponent<Image>();
                var off = Find(CrCard + "/Reason0")?.GetComponent<Image>();
                var send = Find(CrCard + "/Send0926")?.GetComponent<Image>();
                return crSheet.EditorPicked == 1 && on != null && off != null && send != null && on.color.r > 0.8f && on.color.a > off.color.a && send.color.a > 0.9f;
            }, "'욕설·비방'을 고르면 그 칸이 핑크 · '신고하기'도 핑크 (고를 수 있는 상태)");
            Do(() => { crOk = false; Click(CrCard + "/Send0926"); });
            Sleep(0.4f);
            Check(() => Active(CrSheet) && !crSheet.EditorSending && crSheet.EditorPicked == 1, "서버가 못 받으면 시트는 그대로 (고른 사유도 그대로)");
            Do(() => { crOk = true; Click(CrSheet + "/Cancel0926"); });
            Sleep(0.5f);
            Check(() => !Active(CrSheet) && Active("ChatRoomPanel"), "'취소' → 시트만 닫히고 대화방은 그대로");
            Do(() => { crMenu.TogglePopover(); CrRow("Report0926"); });
            Sleep(0.4f);
            Do(BackNow);
            Sleep(0.5f);
            Check(() => !Active(CrSheet) && Active("ChatRoomPanel"), "뒤로가기 → 시트만 닫힘");

            // 4) 다섯 언어 · 가로 화면
            foreach (var code in HpLangs)
            {
                string c = code;
                Do(() => { PbLang(c); crMenu.TogglePopover(); CrRow("Block0926"); });
                Sleep(0.3f);
                Shot("chatreport_" + c + "_armed");
                TsCheck(() => CrFits(crPop.transform.Find("Block0926/Label0926")?.GetComponent<Text>()) && CrFits(crPop.transform.Find("Report0926/Label0926")?.GetComponent<Text>()),
                    () => $"[{c}] 메뉴 '{TextOf2(crPop.transform.Find("Report0926/Label0926"))}' · '{TextOf2(crPop.transform.Find("Block0926/Label0926"))}' 한 줄");
                Do(() => { crMenu.TogglePopover(); crMenu.TogglePopover(); CrRow("Report0926"); });
                Sleep(0.4f);
                Shot("chatreport_" + c + "_sheet");
                TsCheck(() =>
                {
                    bool ok = CrFits(Find(CrCard + "/Title0926")?.GetComponent<Text>()) && CrFits(Find(CrCard + "/Send0926/Label0926")?.GetComponent<Text>());
                    for (int i = 0; i < 4; i++) ok &= CrFits(Find(CrCard + "/Reason" + i + "/Label0926")?.GetComponent<Text>());
                    return ok && TextOf(CrCard + "/Send0926/Label0926") == HpWord(c, "신고하기", "Report", "報告する", "举报", "Denunciar");
                }, () => $"[{c}] 시트 '{TextOf(CrCard + "/Title0926")}' · {TextOf(CrCard + "/Reason0/Label0926")} / {TextOf(CrCard + "/Reason1/Label0926")} / {TextOf(CrCard + "/Reason2/Label0926")} / {TextOf(CrCard + "/Reason3/Label0926")} · '{TextOf(CrCard + "/Send0926/Label0926")}'");
                Do(() => Click(CrSheet + "/Cancel0926"));
                Sleep(0.4f);
            }
            Do(() => PbLang(null));
            Do(() => Rotate(true));
            Sleep(1.2f);
            Do(() => { crMenu.TogglePopover(); CrRow("Report0926"); });
            Sleep(0.5f);
            Shot("chatreport_land");
            Check(() =>
            {
                var card = Find(CrCard) as RectTransform;
                var cancel = Find(CrSheet + "/Cancel0926") as RectTransform;
                if (card == null || cancel == null) return false;
                Rect cr = ScreenRect(card), xr = ScreenRect(cancel);
                log.Add($"  가로 화면: 카드 {cr.yMin:0}~{cr.yMax:0} · 취소 {xr.yMin:0}~{xr.yMax:0} · 화면 높이 {Screen.height}");
                return cr.yMax <= Screen.height + 1f && xr.yMin >= -1f && cr.yMin >= xr.yMax - 1f;
            }, "가로 화면 — 신고 시트가 화면 안 (취소 위에 카드)");
            Do(() => { Click(CrSheet + "/Cancel0926"); Rotate(false); });
            Sleep(1.0f);

            Do(() => { CrFinish(); log.Add("  끝: 열린 창 " + OpenPanels()); });
            Sleep(0.3f);
        }

        private static void CrRow(string name)
        {
            var b = crPop != null ? crPop.transform.Find(name)?.GetComponent<Button>() : null;
            if (b == null) { log.Add("  메뉴 줄 없음 " + name); return; }
            b.onClick.Invoke();
        }

        private static string TextOf2(Transform t) => t != null && t.GetComponent<Text>() != null ? t.GetComponent<Text>().text : "-";

        // 글 한 줄 · 28 이상 · 잘림 없음
        private static bool CrFits(Text t)
        {
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            Canvas.ForceUpdateCanvases();
            int used = t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit : t.fontSize;
            return used >= 28 && t.cachedTextGenerator.lineCount <= 1 && TextCut(t) == null;
        }

        // 끝 · 시험이 중간에 멈췄을 때 (Tick)
        private static void CrFinish()
        {
            if (!crRun) return;
            crRun = false;
            ReportService.EditorFake = null;
            R0926ChatMenu.EditorBase = null;
            AppLanguage.EditorOverride = null;
            if (crSheet != null) crSheet.Close();
            if (crMpm != null && Active("ChatRoomPanel")) crMpm.CloseChatRoom();
            MessagePanelManager.EditorBase = null;
            ProfileManager.EditorBase = null;
            FollowManager.EditorBase = null;
            SfLogin(false);
        }
    }
}
