using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 대화방 '···' (chatreport) — R0926ChatMenu · R0926ChatReportSheet.
    /// 대표님 「대화창 우측상단 '...' 눌러서 '신고하기' 눌렀을 때 사유 작성하도록 해줘. 그리고 '차단하기' 의 경우 한번 더 눌러서 차단확인하도록」.
    /// 서버 없이 — 신고는 ReportService.EditorFake 가 받고, 차단 · 대화 목록은 아무도 받지 않는 내 PC 자리로 보낸다.
    /// 12-05: 「취소」는 카드 안 「신고하기」 오른쪽 · 메뉴 「신고하기」 흰색 · 장소 신고도 같은 시트 (사유 · 내용 · 「신고하기 | 취소」).
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string CrSheet = "ChatRoomPanel/ChatReportSheet0926", CrCard = CrSheet + "/Card0926";
        private const string CrPlace = "FullScreenPanel/ReportSheet0926", CrPlaceCard = CrPlace + "/Card0926";
        private const string CrMore = "FullScreenPanel/FullScreenGuide/TopUIPanel/FixButton", CrReportTile = "FullScreenPanel/FullScreenGuide/FixButtonPanel/MoreSheet0926/Tiles0926/ReportButton0926";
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
                crSheet = Find(CrSheet)?.GetComponent<R0926ChatReportSheet>();   // 장소 신고 시트도 같은 부품이라 자리로 찾는다
                crPop = crMenu != null ? typeof(R0926ChatMenu).GetField("popover", NPI)?.GetValue(crMenu) as GameObject : null;
            });
            Check(() => crMpm != null && crMenu != null && crSheet != null && crPop != null, "준비: 대화방 메뉴 · 신고 사유 시트 · 메뉴 팝오버");

            // 0) 도크 프로필 테두리 — 얇은 반투명 선 + 옅은 빛 · 전체공개(분홍)면 천천히 숨 (12-05 대표님 「외곽선이 너무 두꺼운데 작게 … pulse 효과로 … 천천히」 · 「적당히 투명도를 넣어서」)
            R0926AvatarPulse ap = null;
            float b0 = -1f, b1 = -1f;
            Do(() => ap = UnityEngine.Object.FindAnyObjectByType<R0926AvatarPulse>(FindObjectsInactive.Include));
            Sleep(0.4f);
            Do(() => { if (ap != null && ap.Ring != null) b0 = ap.Ring.Breath; });
            Sleep(1.1f);
            Do(() => { if (ap != null && ap.Ring != null) b1 = ap.Ring.Breath; });
            Shot("dock_ring");
            Check(() =>
            {
                if (ap == null || ap.Ring == null) return false;
                var outline = ap.transform.Find("AvatarOutline")?.GetComponent<Image>();
                var ripple = ap.transform.Find("Ripple0926")?.GetComponent<Image>();
                Color c = ap.Ring.color;
                bool pink = Mathf.Abs(c.r - 0.914f) < 0.12f && Mathf.Abs(c.g - 0.325f) < 0.12f && Mathf.Abs(c.b - 0.514f) < 0.12f;
                float stroke = (float)(typeof(R0926PulseRing).GetField("stroke", NPI)?.GetValue(ap.Ring) ?? -1f);
                log.Add($"  도크 테두리: 선 {stroke} · 색 {ColorUtility.ToHtmlStringRGBA(c)} · 분홍 {pink} · 숨 {b0:0.00} → {b1:0.00} · 굵은 그림 테 {(outline != null && outline.enabled ? "보임" : "꺼짐")} · 물결 {(ripple != null && ripple.enabled ? "보임" : "꺼짐")}");
                bool breathing = pink ? Mathf.Abs(b1 - b0) > 0.02f && b0 >= 0f && b0 <= 1f && b1 >= 0f && b1 <= 1f : b0 == 0f && b1 == 0f;
                return ap.Ring.isActiveAndEnabled && outline != null && !outline.enabled && (ripple == null || !ripple.enabled)
                    && Mathf.Abs(c.r - outline.color.r) < 0.01f && Mathf.Abs(c.g - outline.color.g) < 0.01f && stroke > 0f && stroke <= 6f && breathing;
            }, "도크 프로필 테두리 — 굵은 그림 테 · 퍼지던 물결 없이 얇은 선(≤6) + 빛, 상태 색 그대로 · 전체공개면 천천히 숨 (12-05)");
            Do(() => Click("Dock0926/Message_Button"));
            Sleep(0.6f);
            Do(() => crMpm.OpenChatRoom("cr_peer", "연남동이웃", null, false));
            Wait(() => Active("ChatRoomPanel"), 4f, "대화방");
            Sleep(0.5f);
            Check(() => !Active(CrSheet), "대화방을 열어도 신고 사유 시트는 닫혀 있음 (12-05: 대화방을 열 때 자식을 다 켜는 길에 시트도 같이 켜졌다)");

            // 1) 차단하기 — 처음 누르면 「한 번 더 누르면 차단」 (보내지 않음) · 4초 지나면 처음으로
            Do(() => crMenu.TogglePopover());
            Sleep(0.3f);
            Shot("chatreport_menu");
            Check(() =>
            {
                var t = crPop.transform.Find("Report0926/Label0926")?.GetComponent<Text>();
                var ic = crPop.transform.Find("Report0926/Icon0926")?.GetComponent<Image>();
                log.Add($"  메뉴 「신고하기」 글 {(t != null ? ColorUtility.ToHtmlStringRGB(t.color) : "-")} · 그림 {(ic != null ? ColorUtility.ToHtmlStringRGB(ic.color) : "-")}");
                return t != null && ic != null && t.color.r > 0.85f && t.color.g > 0.85f && t.color.b > 0.85f && ic.color.g > 0.85f && ic.color.b > 0.85f;
            }, "메뉴 「신고하기」는 흰 글 · 흰 그림 (12-05 대표님 「빨간색으로 되어있는 거 그냥 흰색으로」)");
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
            Check(() => CrRow2(CrSheet), "「취소」는 카드 안 「신고하기」 오른쪽 한 줄 (12-05 대표님 「'취소' 버튼의 경우 모달 밖 아래에 따로 위치하거든? … '신고하기' 우측에」)");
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
            Do(() => { crOk = true; Click(CrCard + "/Cancel0926"); });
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
                    return ok && TextOf(CrCard + "/Send0926/Label0926") == HpWord(c, "신고하기", "Report", "報告する", "举报", "Denunciar") && CrRow2(CrSheet);
                }, () => $"[{c}] 시트 '{TextOf(CrCard + "/Title0926")}' · {TextOf(CrCard + "/Reason0/Label0926")} / {TextOf(CrCard + "/Reason1/Label0926")} / {TextOf(CrCard + "/Reason2/Label0926")} / {TextOf(CrCard + "/Reason3/Label0926")} · '{TextOf(CrCard + "/Send0926/Label0926")}'");
                Do(() => Click(CrCard + "/Cancel0926"));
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
                if (card == null) return false;
                Rect cr = ScreenRect(card);
                log.Add($"  가로 화면: 카드 {cr.yMin:0}~{cr.yMax:0} · 화면 높이 {Screen.height}");
                return cr.yMax <= Screen.height + 1f && cr.yMin >= -1f && CrRow2(CrSheet);
            }, "가로 화면 — 신고 시트가 화면 안 (「신고하기 | 취소」 한 줄)");
            Do(() => { Click(CrCard + "/Cancel0926"); Rotate(false); });
            Sleep(1.0f);

            // 4.5) 대화방을 왼쪽에서 오른쪽으로 밀면 메세지 목록 (12-05 대표님 「채팅창에서 좌측에서 우측으로 스와이프 했을 때 해당 채팅창을 나와서 '메세지창' 으로 이동하도록」)
            float chatX0 = 0f, chatMaxX = 0f;
            bool msgSeen = false;
            Do(() =>
            {
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;   // 에디터 창이 뒤에 있어도
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
                if (!Active("ChatRoomPanel")) crMpm.OpenChatRoom("cr_peer", "연남동이웃", null, false);
            });
            Wait(() => Active("ChatRoomPanel"), 4f, "대화방");
            Sleep(0.8f);
            Do(() => chatX0 = CrChatRect().xMin);
            Finger(CrChatPoint, new[] { new Vector2(Screen.width * 0.12f, 0f) }, 36, null, "chat_swipe_short");
            Sleep(0.9f);
            Check(() =>
            {
                var r = CrChatRect();
                log.Add($"  조금 밀고 놓음: 대화방 {(Active("ChatRoomPanel") ? "열림" : "닫힘")} · 왼쪽 끝 {chatX0:0} → {r.xMin:0} · 목록 {(Active("MessagePanel") ? "켜짐" : "꺼짐")}");
                return Active("ChatRoomPanel") && !Active("MessagePanel") && Mathf.Abs(r.xMin - chatX0) < 2f;
            }, "대화방을 조금만 오른쪽으로 밀고 놓으면 제자리 (밑에 따라 나온 목록은 다시 꺼짐)");
            Finger(CrChatPoint, new[] { new Vector2(Screen.width * 0.25f, 0f), new Vector2(Screen.width * 0.25f, 0f) }, 8,
                () => { if (!Active("ChatRoomPanel")) return; chatMaxX = Mathf.Max(chatMaxX, CrChatRect().xMin - chatX0); msgSeen |= Active("MessagePanel"); }, "chat_swipe_mid");
            Sleep(1.0f);
            Shot("chat_swipe_after");
            Check(() =>
            {
                log.Add($"  밀어서 목록으로: 끄는 동안 대화방이 오른쪽으로 {chatMaxX:0} · 밑에 목록 {(msgSeen ? "보임" : "없음")} · 지금 대화방 {(Active("ChatRoomPanel") ? "열림" : "닫힘")} · 목록 {(Active("MessagePanel") ? "열림" : "닫힘")}");
                return chatMaxX > Screen.width * 0.3f && msgSeen && !Active("ChatRoomPanel") && Active("MessagePanel");
            }, "대화방을 왼쪽에서 오른쪽으로 밀면 손가락을 따라 빠지고 메세지 목록으로 (12-05)");
            Do(() =>
            {
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            });

            // 5) 장소 신고 — 대화 신고와 같은 시트 (12-05 대표님 「장소신고의 경우에도 '사용자 신고' 와 같이 신고내용을 기입할 수 있도록 하고 해당 버튼도 동일하게 …
            //    지금은 뭐 기입하는 창이 없이 그냥 버튼만 누르면 바로 신고되고 있거든?」)
            var pl = new PlaceData { id = 990002, name = "시험 남이 올린 장소", username = "someone_else_t", latitude = 37.5762, longitude = 126.9771, category = "cafe", sub_photos = new List<List<string>>() };
            R0926ChatReportSheet ps = null;
            DoubleTap3D host = null;
            Do(() => { if (Active("ChatRoomPanel")) crMpm.CloseChatRoom(); ps = Find(CrPlace)?.GetComponent<R0926ChatReportSheet>(); host = R0926PlaceInfo.Host(); });
            Wait(() => host != null && host.IsReady, 10f, "대리 정보 창 준비");
            Sleep(0.3f);
            Do(() => { if (host != null && host.IsReady && R0926PlaceInfo.Fill(host, pl)) host.OpenInfo(); else log.Add("  장소 창 못 엶"); });
            Wait(CrPlaceOpen, 5f, "장소 창");
            Sleep(0.6f);
            Do(() => { if (Active(CrMore)) Click(CrMore); else log.Add("  ⋯ 버튼 없음"); });
            Sleep(0.6f);
            Do(() => { crSent = null; if (Active(CrReportTile)) Click(CrReportTile); else log.Add("  「신고」 칸 없음"); });
            Sleep(0.6f);
            Shot("chatreport_place_sheet");
            Check(() =>
            {
                log.Add($"  장소 신고 시트: 열림 {Active(CrPlace)} · 종류 {(ps != null ? ps.EditorType : "-")} · 대상 {(ps != null ? ps.EditorTarget : "-")} · 보냄 {(crSent != null ? "예" : "아니오")}");
                return ps != null && Active(CrPlace) && ps.EditorType == "location" && ps.EditorTarget == "990002" && ps.EditorPicked < 0 && crSent == null;
            }, "장소 '···' › 「신고」 → 바로 접수하지 않고 사유 시트 (그 장소 번호 · 아무것도 안 고른 채)");
            Check(() =>
            {
                bool ok = Active(CrPlaceCard + "/Detail0926") && Find(CrPlaceCard + "/Reason_spam") == null && Find(CrPlace + "/Cancel0926") == null;
                for (int i = 0; i < 4; i++) ok &= CrFits(Find(CrPlaceCard + "/Reason" + i + "/Label0926")?.GetComponent<Text>());
                return ok && TextOf(CrPlaceCard + "/Reason1/Label0926") == "부적절한 사진" && TextOf(CrPlaceCard + "/Reason2/Label0926") == "없는 장소·잘못된 정보"
                    && TextOf(CrPlaceCard + "/Title0926") == "이 장소를 신고하는 이유" && CrRow2(CrPlace);
            }, "장소 신고 시트 — 사유 넷(스팸·광고 · 부적절한 사진 · 없는 장소·잘못된 정보 · 기타) · 자세한 내용 칸 · 「신고하기 | 취소」 한 줄 (누르면 바로 접수되던 줄 없음)");
            Do(() => Click(CrPlaceCard + "/Reason3"));
            Do(() => Click(CrPlaceCard + "/Send0926"));
            Sleep(0.2f);
            Check(() => ps != null && ps.EditorMessage.StartsWith("'기타'는") && crSent == null && Active(CrPlace), "장소도 '기타'에 내용이 없으면 → '기타는 자세한 내용을 적어 주세요'");
            Do(() => { Click(CrPlaceCard + "/Reason1"); ps.EditorDetail("사진이 다른 가게예요"); Click(CrPlaceCard + "/Send0926"); });
            Wait(() => !Active(CrPlace), 3f, "장소 신고 접수되면 닫힘");
            Check(() =>
            {
                log.Add("  보낸 장소 신고: " + crSent);
                return crSent != null && crSent.Contains("\"target_type\":\"location\"") && crSent.Contains("\"target_id\":\"990002\"")
                    && crSent.Contains("\"reason\":\"inappropriate_photo\"") && crSent.Contains("시험 남이 올린 장소") && crSent.Contains("사진이 다른 가게예요");
            }, "보낸 장소 신고 — 장소(location) · 그 번호 · '부적절한 사진' · 장소 이름 · 적은 내용");
            Check(CrPlaceOpen, "신고한 뒤에도 장소 창은 그대로");
            Do(() => { Click(CrMore); });
            Sleep(0.5f);
            Do(() => Click(CrReportTile));
            Sleep(0.5f);
            Check(() => Active(CrPlace) && ps.EditorPicked < 0 && (Find(CrPlaceCard + "/Detail0926")?.GetComponent<InputField>()?.text ?? "x") == "", "다시 열면 고른 사유 · 적은 내용이 비어 있음");
            Do(() => Click(CrPlaceCard + "/Cancel0926"));
            Sleep(0.6f);
            Check(() => !Active(CrPlace) && CrPlaceOpen(), "'취소' → 시트만 닫힘 (장소 창 그대로)");
            Do(() => { Click(CrMore); });
            Sleep(0.5f);
            Do(() => Click(CrReportTile));
            Sleep(0.5f);
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));   // 앞의 뒤로가기 키를 뗀다 (눌린 채면 다시 눌러도 안 먹는다)
            Sleep(0.15f);
            Do(BackNow);
            Sleep(0.7f);
            Check(() =>
            {
                log.Add($"  뒤로가기 뒤: 장소 신고 시트 {(Active(CrPlace) ? "열림" : "닫힘")} · 장소 창 {(CrPlaceOpen() ? "열림" : "닫힘")}");
                return !Active(CrPlace) && CrPlaceOpen();
            }, "뒤로가기 → 장소 신고 시트만 닫힘");
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Do(() => DoubleTap3D.CloseShown());
            Sleep(0.8f);

            Do(() => { CrFinish(); log.Add("  끝: 열린 창 " + OpenPanels()); });
            Sleep(0.3f);
        }

        private static void CrRow(string name)
        {
            var b = crPop != null ? crPop.transform.Find(name)?.GetComponent<Button>() : null;
            if (b == null) { log.Add("  메뉴 줄 없음 " + name); return; }
            b.onClick.Invoke();
        }

        // 카드 안 아래 한 줄 — 왼쪽 「신고하기」 · 오른쪽 「취소」 (같은 높이 · 같은 크기 · 따로 뜬 취소 없음)
        private static bool CrRow2(string sheet)
        {
            var send = Find(sheet + "/Card0926/Send0926") as RectTransform;
            var cancel = Find(sheet + "/Card0926/Cancel0926") as RectTransform;
            if (send == null || cancel == null || !cancel.gameObject.activeInHierarchy || Find(sheet + "/Cancel0926") != null) return false;
            Rect a = ScreenRect(send), b = ScreenRect(cancel);
            log.Add($"  {sheet}: 신고하기 {a.xMin:0}~{a.xMax:0} · 취소 {b.xMin:0}~{b.xMax:0} · 아래 {a.yMin:0}/{b.yMin:0} · 높이 {a.height:0}/{b.height:0}");
            return b.xMin > a.xMax && Mathf.Abs(a.yMin - b.yMin) < 1f && Mathf.Abs(a.height - b.height) < 1f && Mathf.Abs(a.width - b.width) < 1f
                && TextOf(sheet + "/Card0926/Cancel0926/Label0926") == HpWord(AppLanguage.Code, "취소", "Cancel", "キャンセル", "取消", "Cancelar")
                && CrFits(Find(sheet + "/Card0926/Cancel0926/Label0926")?.GetComponent<Text>());
        }

        private static Rect CrChatRect() { var r = Find("ChatRoomPanel/Clip0926/Background") as RectTransform; return r != null ? ScreenRect(r) : default; }

        // 대화방 말풍선 칸 가운데쯤 (왼쪽 ⅓) — 밀어서 목록으로 시작하는 자리
        private static Vector2? CrChatPoint()
        {
            if (!Active("ChatRoomPanel")) return null;
            var r = CrChatRect();
            return r.width > 0f ? new Vector2(r.xMin + r.width * 0.3f, r.yMin + r.height * 0.55f) : (Vector2?)null;
        }

        private static bool CrPlaceOpen() { var d = DoubleTap3D.Shown; return d != null && d.fullscreenCanvasGroup != null && d.fullscreenCanvasGroup.gameObject.activeSelf; }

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
            if (ptTouch != null)
            {
                if (ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            }
            if (crSheet != null) crSheet.Close();
            var place = Find(CrPlace)?.GetComponent<R0926ChatReportSheet>();
            if (place != null) place.Close();
            if (CrPlaceOpen()) DoubleTap3D.CloseShown();
            if (crMpm != null && Active("ChatRoomPanel")) crMpm.CloseChatRoom();
            MessagePanelManager.EditorBase = null;
            ProfileManager.EditorBase = null;
            FollowManager.EditorBase = null;
            SfLogin(false);
        }
    }
}
