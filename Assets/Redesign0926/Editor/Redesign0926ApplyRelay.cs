using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 릴레이 보물찾기 (2026-12-18 대표님) — 보물찾기 카드 안의 아래 쪽 두 장과 AR 위 문제 창을 만들고 잇는다. 움직임은 R0926Relay · R0926RelayHost ·
    /// R0926RelayQuiz · R0926RelayTreasure · R0926RelaySession. 새 글자는 한국어만(번역은 요청이 있을 때).
    ///  · 처음 화면 — 참가 코드 줄 아래 「릴레이 보물찾기」 큰 단추
    ///  · RelayPage0926 — 들어가기 · 환영 · 대기실 · 진행(팀 지도) · 완주 · 이동 중/시간 밖 잠금 · 플레이 시간 안내
    ///  · RelayHostPage0926 — 관리자 주최하기(목록 · 현황 · 만들기/고치기)
    ///  · RelayQuiz0926 — 캔버스 맨 위 문제 창 · 알림 알약 (AR 화면에서)
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static readonly Color RlGreen = new Color(0.36f, 0.80f, 0.55f, 1f);
        private static readonly Color RlRed = new Color(1f, 0.52f, 0.52f, 1f);
        private static readonly Color RlFaint = new Color(1f, 1f, 1f, 0.08f);

        private static void ApplyRelay(Transform root, List<string> log)
        {
            var page = Find(root, "UploadPage");
            var card = page != null ? Find(page.transform, "HuntUploadPage") : null;
            var body = card != null ? card.transform.Find("Body0926") : null;
            var hubC = body != null ? body.Find("Hub/Viewport/Content") : null;
            var tplRoot = body != null ? body.Find("Templates0926") : null;
            var sp = body != null ? body.GetComponent<R0926SubPages>() : null;
            if (hubC == null || tplRoot == null || sp == null) { log.Add("릴레이: 보물찾기 카드 틀 없음 (ApplyHunt 먼저)"); return; }
            var toastT = card.transform.Find("Toast0926/Text");
            var toast = toastT != null ? toastT.GetComponent<Text>() : null;
            var xUp = Find(page.transform, "XButton_Upload");

            var relay = Ensure<R0926Relay>(card);
            var host = Ensure<R0926RelayHost>(card);
            var so = new SerializedObject(relay);
            var ho = new SerializedObject(host);
            void S(string prop, Object v) { var p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = v; else log.Add("릴레이: 칸 없음 " + prop); }
            void H(string prop, Object v) { var p = ho.FindProperty(prop); if (p != null) p.objectReferenceValue = v; else log.Add("릴레이 주최: 칸 없음 " + prop); }

            // ── 본보기 ──
            var tpl = FindOrCreate(tplRoot, "Relay0926");
            S("ruleTpl", RlRuleTpl(tpl.transform));
            var prizeTpl = RlPrizeTpl(tpl.transform);
            S("prizeTpl", prizeTpl); H("prizeTpl", prizeTpl);
            S("pointTpl", RlPointTpl(tpl.transform));
            S("memberTpl", RlMemberTpl(tpl.transform));
            S("chipTpl", RlChipTpl(tpl.transform));
            S("boardTpl", RlBoardTpl(tpl.transform));
            S("mineTpl", RlMineTpl(tpl.transform, "MineRow"));
            H("courseTpl", RlCourseTpl(tpl.transform));
            H("teamTpl", RlMineTpl(tpl.transform, "TeamRow", "Name"));
            H("fPrizeTpl", RlFormPrizeTpl(tpl.transform));
            H("fPointTpl", RlFormPointTpl(tpl.transform));
            var icons = new[] { "r0926_i_pin", "r0926_i_flag", "r0926_i_team", "r0926_i_ar", "r0926_i_quiz", "r0926_i_clock", "r0926_i_car", "r0926_i_shield" };
            var ia = so.FindProperty("ruleIcons");
            ia.arraySize = icons.Length;
            for (int i = 0; i < icons.Length; i++) ia.GetArrayElementAtIndex(i).objectReferenceValue = Spr(icons[i]);

            // ── 처음 화면의 들어가는 단추 — 참가 코드 줄 바로 아래 ──
            var entry = HButton(hubC, "RelayEntry0926", 190, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f),
                "릴레이 보물찾기\n<size=40>팀이 함께 지점을 돌며 미션 · 코드로 참가</size>", null, 52, HuntGold, FontStyle.Bold, out _);
            var jr = hubC.Find("JoinCodeRow");
            if (jr != null) entry.transform.SetSiblingIndex(jr.GetSiblingIndex() + 1);
            S("entryButton", entry);

            // ══ 릴레이 쪽 ══
            var c = HuntScroll(body, "RelayPage0926", out var view, out var sr);
            var back = SubHead(view, new[] { "릴레이 보물찾기", "릴레이 보물찾기", "릴레이 보물찾기", "릴레이 보물찾기", "릴레이 보물찾기" });
            S("pageBack", back);
            S("pages", sp); S("page", RT(view)); S("scroll", sr); S("toast", toast);
            S("closeWindow", xUp != null ? xUp.GetComponent<Button>() : null);

            // 들어가기
            var entryBox = HList(c, "Entry");
            HLabel(entryBox, "Intro", 0, "운영자가 나눠 준 코스 코드나, 팀장이 알려 준 팀 코드 6자리를 넣어 주세요", null, 42, Soft, FontStyle.Normal);
            var cr = HRow(entryBox, "CodeRow", 132);
            var codeIn = RlInput(cr, "CodeInput", 132, "코드 6자리", false, 6);
            Ensure<LayoutElement>(codeIn.gameObject).flexibleWidth = 1;
            var codeB = HButton(cr, "CodeButton", 132, HuntGold, "확인", null, 46, HuntDark, FontStyle.Bold, out _);
            var cle = Ensure<LayoutElement>(codeB.gameObject); cle.preferredWidth = 220; cle.flexibleWidth = 0;
            var mineHead = HLabel(entryBox, "MineHead", 80, "내 릴레이", null, 44, Muted, FontStyle.Bold);
            var mineList = HList(entryBox, "MineList");
            var hostBox = HList(entryBox, "HostBox");
            HLabel(hostBox, "L", 80, "운영자", null, 44, Muted, FontStyle.Bold);
            var hostB = HButton(hostBox, "Host", 132, RlFaint, "릴레이 코스 주최하기  ›", null, 46, Ink, FontStyle.Bold, out _);
            S("entryBox", entryBox.gameObject); S("codeInput", codeIn); S("codeButton", codeB);
            S("mineHead", mineHead.gameObject); S("mineList", mineList); S("hostBox", hostBox.gameObject); S("hostButton", hostB);

            // 환영
            var wb = HList(c, "Welcome");
            S("welcomeBox", wb.gameObject);
            S("wTitle", HLabel(wb, "Title", 0, "", null, 60, Ink, FontStyle.Bold));
            S("wRegion", HLabel(wb, "Region", 0, "", null, 40, HuntGold, FontStyle.Bold));
            S("wWelcome", HLabel(wb, "Welcome", 0, "", null, 42, Soft, FontStyle.Normal));
            HLabel(wb, "RulesHead", 80, "게임 방법", null, 44, Muted, FontStyle.Bold);
            S("wRules", HList(wb, "Rules"));
            HLabel(wb, "PrizesHead", 80, "상품", null, 44, Muted, FontStyle.Bold);
            S("wPrizes", HList(wb, "Prizes"));
            HLabel(wb, "PointsHead", 80, "지점", null, 44, Muted, FontStyle.Bold);
            S("wPoints", HLabel(wb, "Points", 0, "", null, 42, Ink, FontStyle.Normal));
            S("wTeamLine", HLabel(wb, "TeamLine", 0, "", null, 42, HuntGold, FontStyle.Bold));
            var teamIn = RlInput(wb, "TeamName", 132, "팀 이름 (예: 예산 사과팀)", false, 16);
            S("teamNameInput", teamIn);
            S("wPrimary", HButton(wb, "Primary", 140, HuntGold, "팀 만들기", null, 48, HuntDark, FontStyle.Bold, out var wpl));
            S("wPrimaryLabel", wpl);
            S("wNote", HLabel(wb, "Note", 0, "", null, 38, Muted, FontStyle.Normal));
            S("wOther", HButton(wb, "Other", 112, RlFaint, "다른 코드 넣기", null, 42, Soft, FontStyle.Bold, out _));

            // 대기실
            var lb = HList(c, "Lobby");
            S("lobbyBox", lb.gameObject);
            S("lTitle", HLabel(lb, "Title", 0, "", null, 60, Ink, FontStyle.Bold));
            S("lSub", HLabel(lb, "Sub", 0, "", null, 40, Muted, FontStyle.Normal));
            var codeCard = FindOrCreate(lb, "CodeCard");
            Ensure<LayoutElement>(codeCard).preferredHeight = 200;
            Img(codeCard, Spr("r0926_pill"), new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.12f), Image.Type.Sliced, 64f / 40f).raycastTarget = false;
            var ccl = FindOrCreate(codeCard.transform, "Label");
            SetRect(RT(ccl), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(44, -28), new Vector2(600, 50));
            Txt(ccl, "팀 코드 — 팀원에게 알려 주세요", 38, Soft, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            var cc = FindOrCreate(codeCard.transform, "Code");
            SetRect(RT(cc), new Vector2(0, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(44, 22), new Vector2(560, 110));
            var ccT = Txt(cc, "", 84, HuntGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            ccT.horizontalOverflow = HorizontalWrapMode.Overflow;
            S("lCode", ccT);
            var copy = FindOrCreate(codeCard.transform, "Copy");
            SetRect(RT(copy), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-36, 0), new Vector2(300, 112));
            var copyImg = Img(copy, Spr("r0926_pill"), HuntGold, Image.Type.Sliced, 64f / 56f); copyImg.raycastTarget = true;
            var copyB = Ensure<Button>(copy); copyB.targetGraphic = copyImg;
            var copyL = FindOrCreate(copy.transform, "Label"); Stretch(RT(copyL));
            Txt(copyL, "코드 복사", 42, HuntDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            S("lCopy", copyB);
            S("lMembersHead", HLabel(lb, "MembersHead", 80, "팀원", null, 44, Muted, FontStyle.Bold));
            S("lMembers", HList(lb, "Members"));
            S("lStartHead", HLabel(lb, "StartHead", 80, "출발 지점 고르기 — 팀마다 달라 붐비지 않아요", null, 42, Muted, FontStyle.Bold).gameObject);
            S("lStartChips", RlChips(lb, "StartChips"));
            S("lInfo", HLabel(lb, "Info", 0, "", null, 40, Soft, FontStyle.Normal));
            S("lStart", HButton(lb, "Start", 140, HuntGold, "출발하기", null, 48, HuntDark, FontStyle.Bold, out var lsl));
            S("lStartLabel", lsl);
            S("lLeave", HButton(lb, "Leave", 112, new Color(1f, 0.42f, 0.42f, 0.12f), "팀 나가기", null, 42, RlRed, FontStyle.Bold, out _));

            // 진행
            var pb = HList(c, "Play");
            S("playBox", pb.gameObject);
            S("pProgress", HLabel(pb, "Progress", 80, "", null, 46, HuntGold, FontStyle.Bold));
            S("map", RlMap(pb, log));
            HLabel(pb, "Legend", 0, "<color=#E8BF4F>●</color> 열린 지점   <color=#5CCC8C>●</color> 통과   <color=#8C959D>●</color> 잠김 · 큰 원은 대략 위치   ○ 팀원", null, 38, Muted, FontStyle.Normal).supportRichText = true;
            S("pAr", HButton(pb, "ToAr", 140, Pink, "AR 화면에서 보물 찾기", null, 48, Ink, FontStyle.Bold, out _));
            HLabel(pb, "PointsHead", 80, "지점", null, 44, Muted, FontStyle.Bold);
            S("pPoints", HList(pb, "Points"));
            S("pMembersHead", HLabel(pb, "MembersHead", 80, "팀원", null, 44, Muted, FontStyle.Bold));
            S("pMembers", HList(pb, "Members"));
            S("pBoardHead", HLabel(pb, "BoardHead", 80, "대회 순위", null, 44, Muted, FontStyle.Bold).gameObject);
            S("pBoard", HList(pb, "Board"));
            S("pLeave", HButton(pb, "Leave", 112, new Color(1f, 0.42f, 0.42f, 0.12f), "게임 그만두기", null, 42, RlRed, FontStyle.Bold, out _));

            // 완주
            var db = HList(c, "Done");
            S("doneBox", db.gameObject);
            S("dTitle", HLabel(db, "Title", 0, "", null, 60, HuntGold, FontStyle.Bold));
            S("dSub", HLabel(db, "Sub", 0, "", null, 40, Soft, FontStyle.Normal));
            S("dPrize", HList(db, "Prize"));
            S("dBoardHead", HLabel(db, "BoardHead", 80, "대회 순위", null, 44, Muted, FontStyle.Bold).gameObject);
            S("dBoard", HList(db, "Board"));
            S("dClose", HButton(db, "Close", 132, RlFaint, "확인 — 처음으로", null, 46, Ink, FontStyle.Bold, out _));

            // 잠금 덮개 — 이 쪽만 (머리 줄은 남겨 뒤로 갈 수 있게)
            var lk = FindOrCreate(view.transform, "Lock0926");
            Stretch(RT(lk)); RT(lk).offsetMax = new Vector2(0, -112);
            lk.transform.SetSiblingIndex(view.transform.Find("Head0926").GetSiblingIndex());
            Img(lk, null, new Color(0.04f, 0.045f, 0.055f, 1f), Image.Type.Simple).raycastTarget = true;   // 선형 색 공간에선 0.96 도 밝은 글자가 비친다
            var lkG = Ensure<CanvasGroup>(lk);
            var lkI = FindOrCreate(lk.transform, "Icon");
            SetRect(RT(lkI), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 260), new Vector2(200, 200));
            Img(lkI, Spr("r0926_circle"), new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), Image.Type.Simple).raycastTarget = false;
            var lkGl = FindOrCreate(lkI.transform, "Glyph");
            SetRect(RT(lkGl), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(112, 112));
            var lkGi = Img(lkGl, Spr("r0926_i_car"), HuntGold, Image.Type.Simple); lkGi.raycastTarget = false; lkGi.preserveAspect = true;
            var lkT = FindOrCreate(lk.transform, "Title");
            SetRect(RT(lkT), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 80), new Vector2(-UP * 2, 90));
            var lkTt = Txt(lkT, "", 54, Ink, TextAnchor.MiddleCenter, FontStyle.Bold); lkTt.horizontalOverflow = HorizontalWrapMode.Wrap;
            var lkS = FindOrCreate(lk.transform, "Sub");
            SetRect(RT(lkS), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 1), new Vector2(0, 10), new Vector2(-UP * 2, 400));
            var lkSt = Txt(lkS, "", 42, Soft, TextAnchor.UpperCenter, FontStyle.Normal); lkSt.horizontalOverflow = HorizontalWrapMode.Wrap; lkSt.lineSpacing = 1.2f;
            lk.SetActive(false);
            S("lockCover", lkG); S("lockIcon", lkGi); S("lockTitle", lkTt); S("lockSub", lkSt);
            S("carSprite", Spr("r0926_i_car")); S("clockSprite", Spr("r0926_i_clock"));

            // 처음 시작 전 — 플레이 가능 시간 안내
            var ns = FindOrCreate(view.transform, "Notice0926");
            ns.transform.SetAsLastSibling();
            Stretch(RT(ns));
            Img(ns, null, new Color(0f, 0f, 0f, 0.6f), Image.Type.Simple).raycastTarget = true;
            var nc = FindOrCreate(ns.transform, "Card");
            SetRect(RT(nc), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-UP * 2, 0));
            Img(nc, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 46f).raycastTarget = true;
            var ncv = Ensure<VerticalLayoutGroup>(nc);
            ncv.padding = new RectOffset(56, 56, 56, 48); ncv.spacing = 22;
            ncv.childControlWidth = true; ncv.childControlHeight = true; ncv.childForceExpandWidth = true; ncv.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(nc).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            HLabel(nc.transform, "Head", 70, "플레이 가능 시간", null, 46, Muted, FontStyle.Bold);
            S("nHours", HLabel(nc.transform, "Hours", 100, "", null, 72, HuntGold, FontStyle.Bold));
            S("nBody", HLabel(nc.transform, "Body", 0, "", null, 40, Soft, FontStyle.Normal));
            S("nOk", HButton(nc.transform, "Ok", 132, HuntGold, "확인했어요 — 계속", null, 46, HuntDark, FontStyle.Bold, out _));
            S("nCancel", HButton(nc.transform, "Cancel", 112, RlFaint, "취소", null, 42, Soft, FontStyle.Bold, out _));
            Ensure<ClickButtonOnBack>(nc.transform.Find("Cancel").gameObject);
            ns.SetActive(false);
            S("noticeSheet", ns);

            // ══ 주최하기 쪽 ══
            var hc = HuntScroll(body, "RelayHostPage0926", out var hview, out var hsr);
            S("hostBack", SubHead(hview, new[] { "릴레이 주최하기", "릴레이 주최하기", "릴레이 주최하기", "릴레이 주최하기", "릴레이 주최하기" }));
            S("hostPage", RT(hview));
            H("pages", sp); H("page", RT(hview)); H("scroll", hsr); H("toast", toast);
            // 목록
            var hl = HList(hc, "List");
            H("listBox", hl.gameObject);
            H("newButton", HButton(hl, "New", 140, HuntGold, "+ 새 릴레이 코스 만들기", null, 48, HuntDark, FontStyle.Bold, out _));
            HLabel(hl, "Head", 80, "만든 코스", null, 44, Muted, FontStyle.Bold);
            H("courseList", HList(hl, "Courses"));
            H("listEmpty", HLabel(hl, "Empty", 0, "아직 만든 코스가 없어요", null, 40, Muted, FontStyle.Normal));
            // 현황
            var hd = HList(hc, "Detail");
            H("detailBox", hd.gameObject);
            H("dTitle", HLabel(hd, "Title", 0, "", null, 58, Ink, FontStyle.Bold));
            H("dSub", HLabel(hd, "Sub", 0, "", null, 40, Soft, FontStyle.Normal));
            var hcr = HRow(hd, "CodeRow", 150);
            var hcl = HLabel(hcr, "L", 150, "코스 코드", null, 42, Muted, FontStyle.Bold);
            Ensure<LayoutElement>(hcl.gameObject).preferredWidth = 260;
            var hcode = HLabel(hcr, "Code", 150, "", null, 80, HuntGold, FontStyle.Bold);
            Ensure<LayoutElement>(hcode.gameObject).flexibleWidth = 1;
            H("dCode", hcode);
            var hcopy = HButton(hcr, "Copy", 112, RlFaint, "복사", null, 42, Ink, FontStyle.Bold, out _);
            var hcle = Ensure<LayoutElement>(hcopy.gameObject); hcle.preferredWidth = 200; hcle.flexibleWidth = 0;
            H("dCopy", hcopy);
            var srow = HRow(hd, "StatusRow", 124);
            H("dLive", RlFlex(HButton(srow, "Live", 124, RlGreen, "공개하기", null, 44, HuntDark, FontStyle.Bold, out _)));
            H("dDraft", RlFlex(HButton(srow, "Draft", 124, RlFaint, "비공개로", null, 44, Ink, FontStyle.Bold, out _)));
            H("dEnd", RlFlex(HButton(srow, "End", 124, new Color(1f, 0.42f, 0.42f, 0.14f), "끝내기", null, 44, RlRed, FontStyle.Bold, out _)));
            H("dEdit", HButton(hd, "Edit", 124, RlFaint, "코스 고치기", null, 44, Ink, FontStyle.Bold, out _));
            HLabel(hd, "PrizeHead", 80, "상품 카드 — 참가자에게 이렇게 보여요", null, 44, Muted, FontStyle.Bold);
            H("dPrizes", HList(hd, "Prizes"));
            H("dTeamsHead", HLabel(hd, "TeamsHead", 80, "참가 팀", null, 44, Muted, FontStyle.Bold));
            H("dTeams", HList(hd, "Teams"));
            HLabel(hd, "PointsHead", 80, "지점 · 문제 · 정답", null, 44, Muted, FontStyle.Bold);
            H("dPoints", HLabel(hd, "Points", 0, "", null, 40, Ink, FontStyle.Normal));
            // 만들기 · 고치기
            var hf = HList(hc, "Form");
            H("formBox", hf.gameObject);
            H("fHead", HLabel(hf, "Head", 90, "새 릴레이 코스", null, 54, Ink, FontStyle.Bold));
            RlField(hf, "제목", "Title", "예: 예산 문화유산 릴레이", false, 40, 132, out var fTitle); H("fTitle", fTitle);
            RlField(hf, "지역", "Region", "예: 충남 예산군", false, 30, 132, out var fRegion); H("fRegion", fRegion);
            RlField(hf, "환영 메세지 — 코드를 넣으면 맨 위에 보여요", "Welcome", "참가자에게 하는 첫 인사 · 코스 소개", true, 600, 280, out var fWelcome); H("fWelcome", fWelcome);
            RlField(hf, "상품 제공", "Provider", "예: 예산군 · 우팡", false, 40, 132, out var fProvider); H("fProvider", fProvider);
            HLabel(hf, "LOrder", 72, "지점 순서", null, 44, Muted, FontStyle.Bold);
            var orow = HRow(hf, "OrderRow", 112);
            H("orderFree", RlFlex(HButton(orow, "Free", 112, HuntGold, "자유 순서", null, 44, HuntDark, FontStyle.Bold, out _)));
            H("orderRing", RlFlex(HButton(orow, "Ring", 112, RlFaint, "고리 순서", null, 44, Ink, FontStyle.Bold, out _)));
            HLabel(hf, "NOrder", 0, "자유 — 모든 지점이 처음부터 열림 · 고리 — 팀마다 다른 지점에서 출발해 한 곳씩 열림", null, 38, Muted, FontStyle.Normal);
            HLabel(hf, "LMode", 72, "게임 방식", null, 44, Muted, FontStyle.Bold);
            var mrow = HRow(hf, "ModeRow", 112);
            H("modeMission", RlFlex(HButton(mrow, "Mission", 112, HuntGold, "미션 수행", null, 44, HuntDark, FontStyle.Bold, out _)));
            H("modeRace", RlFlex(HButton(mrow, "Race", 112, RlFaint, "대회 (순위)", null, 44, Ink, FontStyle.Bold, out _)));
            var rr = HList(hf, "RaceRow");
            RlField(rr, "함께 출발할 시각", "Race", "예: 2026-12-20 10:00", false, 16, 132, out var fRace); H("fRace", fRace);
            H("raceRow", rr.gameObject);
            HLabel(hf, "LTeam", 72, "팀 인원 (1~10명)", null, 44, Muted, FontStyle.Bold);
            var trow = HRow(hf, "TeamRow", 132);
            var tmin = RlFlex(RlInput(trow, "Min", 132, "최소", false, 2)); tmin.contentType = InputField.ContentType.IntegerNumber;
            HLabel(trow, "Dash", 132, "~", null, 44, Muted, FontStyle.Bold);
            var tmax = RlFlex(RlInput(trow, "Max", 132, "최대", false, 2)); tmax.contentType = InputField.ContentType.IntegerNumber;
            H("fTeamMin", tmin); H("fTeamMax", tmax);
            // 통과 조건 — 게임 시작 전에 정한다 (12-18 대표님 「팀원 전체가 참여해야 하는지, 일정 인원만 참여해도 되는지」)
            var lpass = HLabel(hf, "LPass", 72, "통과 조건 — 못 온 팀원이 있을 때", null, 44, Muted, FontStyle.Bold);
            var prow = HRow(hf, "PassRow", 112);
            H("passAll", RlFlex(HButton(prow, "All", 112, RlFaint, "팀원 모두", null, 44, Ink, FontStyle.Bold, out _)));
            H("passSome", RlFlex(HButton(prow, "Some", 112, HuntGold, "최소 인원", null, 44, HuntDark, FontStyle.Bold, out _)));
            var pmr = HRow(hf, "PassMinRow", 132);
            HLabel(pmr, "L", 132, "최소", null, 44, Soft, FontStyle.Bold);
            var pmin = RlInput(pmr, "Min", 132, "1", false, 2); pmin.contentType = InputField.ContentType.IntegerNumber;
            var ple = Ensure<LayoutElement>(pmin.gameObject); ple.preferredWidth = 200; ple.minWidth = 200; ple.flexibleWidth = 0;
            Ensure<LayoutElement>(HLabel(pmr, "Unit", 132, "명 이상이 인증 · 정답을 마치면", null, 42, Soft, FontStyle.Normal).gameObject).flexibleWidth = 1;
            H("passMinRow", pmr.gameObject); H("fPassMin", pmin);
            var npass = HLabel(hf, "NPass", 0, "팀원 모두 — 한 명이라도 빠지면 그 지점은 통과 못 해요 · 최소 인원 — 그 인원 이상이 마치면 첫 인증 10분 뒤 팀장이 안 온 팀원을 빼고 넘어갈 수 있어요. 진행 중인 팀이 있으면 바꿀 수 없어요", null, 38, Muted, FontStyle.Normal);
            // 경쟁팀 소식 알림 — 게임 시작 전에 정한다 (12-18 대표님 「경쟁알림 … 알림을 가도록 할 지 말지 … 게임 시작 전에 관리자가 선택」)
            var lrival = HLabel(hf, "LRival", 72, "경쟁팀 소식 알림", null, 44, Muted, FontStyle.Bold);
            var rvrow = HRow(hf, "RivalRow", 112);
            H("rivalOn", RlFlex(HButton(rvrow, "On", 112, HuntGold, "보냄", null, 44, HuntDark, FontStyle.Bold, out _)));
            H("rivalOff", RlFlex(HButton(rvrow, "Off", 112, RlFaint, "안 보냄", null, 44, Ink, FontStyle.Bold, out _)));
            var nrival = HLabel(hf, "NRival", 0, "보냄 — 다른 팀이 지점을 통과하거나 완주하면 진행 중인 팀의 팀장에게만 알림이 가요(같은 팀장에게 3분에 한 번까지 · 완주는 바로). 팀 안 알림(도착 · 통과 · 완주)과 우팡M 알림은 늘 가요. 진행 중인 팀이 있으면 바꿀 수 없어요", null, 38, Muted, FontStyle.Normal);
            int pat = trow.GetSiblingIndex() + 1;
            lpass.transform.SetSiblingIndex(pat); prow.SetSiblingIndex(pat + 1); pmr.SetSiblingIndex(pat + 2); npass.transform.SetSiblingIndex(pat + 3);
            lrival.transform.SetSiblingIndex(pat + 4); rvrow.SetSiblingIndex(pat + 5); nrival.transform.SetSiblingIndex(pat + 6);
            HLabel(hf, "LHours", 72, "플레이 시간 — 안전 잠금", null, 44, Muted, FontStyle.Bold);
            var hrow = HRow(hf, "HoursRow", 132);
            var ffrom = RlFlex(RlInput(hrow, "From", 132, "09:00", false, 5));
            HLabel(hrow, "Dash", 132, "~", null, 44, Muted, FontStyle.Bold);
            var fto = RlFlex(RlInput(hrow, "To", 132, "18:00", false, 5));
            H("fFrom", ffrom); H("fTo", fto);
            HLabel(hf, "NHours", 0, "이 시간 밖에는 출발 · 인증이 막히고 게임 화면이 잠겨요. 참가자는 첫 출발 전에 이 시간을 안내받아요", null, 38, Muted, FontStyle.Normal);
            HLabel(hf, "LPrizes", 72, "상품 — 대회는 등수를 넣고, 비우면 완주한 모든 팀", null, 44, Muted, FontStyle.Bold);
            H("fPrizes", HList(hf, "Prizes"));
            H("addPrize", HButton(hf, "AddPrize", 112, RlFaint, "+ 상품 추가", null, 42, Ink, FontStyle.Bold, out _));
            HLabel(hf, "LPoints", 72, "지점 — 그 자리에 서서 추가하면 정확해요", null, 44, Muted, FontStyle.Bold);
            H("fPoints", HList(hf, "Points"));
            H("addPoint", HButton(hf, "AddPoint", 124, RlFaint, "+ 현재 위치로 지점 추가", null, 44, Ink, FontStyle.Bold, out _));
            H("save", HButton(hf, "Save", 140, Pink, "저장", null, 48, Ink, FontStyle.Bold, out var saveL));
            H("saveLabel", saveL);
            H("cancel", HButton(hf, "Cancel", 112, RlFaint, "취소", null, 42, Soft, FontStyle.Bold, out _));

            so.ApplyModifiedPropertiesWithoutUndo();
            ho.ApplyModifiedPropertiesWithoutUndo();

            // 처음엔 들어가기만 · 쪽은 꺼 둔 채(R0926SubPages 가 연다)
            entryBox.gameObject.SetActive(true);
            foreach (var g in new[] { wb, lb, pb, db, hd, hf }) g.gameObject.SetActive(false);
            hl.gameObject.SetActive(true);
            foreach (var v in new[] { view, hview })
            {
                RT(v).anchoredPosition = Vector2.zero;
                v.SetActive(false);
            }

            // 아래 쪽 목록에 넣기
            var spo = new SerializedObject(sp);
            var pages = spo.FindProperty("pages");
            foreach (var v in new[] { RT(view), RT(hview) })
            {
                bool have = false;
                for (int i = 0; i < pages.arraySize; i++) if (pages.GetArrayElementAtIndex(i).objectReferenceValue == v) have = true;
                if (have) continue;
                pages.arraySize++;
                pages.GetArrayElementAtIndex(pages.arraySize - 1).objectReferenceValue = v;
            }
            spo.ApplyModifiedPropertiesWithoutUndo();

            // 키보드 위 입력줄 — 이 쪽의 입력칸도
            var mirror = page.GetComponentInChildren<UploadInputMirror>(true);
            if (mirror != null)
            {
                var mso = new SerializedObject(mirror);
                var src = mso.FindProperty("sourceInputs");
                var have = new HashSet<Object>();
                for (int i = 0; i < src.arraySize; i++) have.Add(src.GetArrayElementAtIndex(i).objectReferenceValue);
                foreach (var f in new[] { codeIn, teamIn, fTitle, fRegion, fWelcome, fProvider, fRace, tmin, tmax, ffrom, fto })
                {
                    if (have.Contains(f)) continue;
                    src.arraySize++;
                    src.GetArrayElementAtIndex(src.arraySize - 1).objectReferenceValue = f;
                }
                mso.ApplyModifiedPropertiesWithoutUndo();
            }

            RelayQuiz(root, log);
            var rt = Ensure<R0926RelayTreasure>(root.gameObject);
            var rto = new SerializedObject(rt);
            rto.FindProperty("treasurePrefab").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(TreasurePrefabPath);
            rto.ApplyModifiedPropertiesWithoutUndo();
            log.Add("relay ok");
        }

        // ── AR 위 문제 창 · 알림 알약 — 캔버스 맨 위(축하 화면 9000 아래) ──
        private static void RelayQuiz(Transform root, List<string> log)
        {
            var host = FindOrCreate(root, "RelayQuiz0926");
            host.transform.SetAsLastSibling();
            Stretch(RT(host));
            var cv = Ensure<Canvas>(host);
            cv.overrideSorting = true; cv.sortingOrder = 8500;
            EditorUtility.SetDirty(cv);
            Ensure<GraphicRaycaster>(host);
            var q = Ensure<R0926RelayQuiz>(host);
            var so = new SerializedObject(q);
            void S(string prop, Object v) { var p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = v; else log.Add("릴레이 문제: 칸 없음 " + prop); }

            var panel = FindOrCreate(host.transform, "Panel");
            Stretch(RT(panel));
            Img(panel, null, new Color(0.02f, 0.02f, 0.04f, 0.55f), Image.Type.Simple).raycastTarget = true;
            var card = FindOrCreate(panel.transform, "Card");
            SetRect(RT(card), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14 - PillH - 40), new Vector2(1300, 0));
            Ensure<R0926SafeInset>(card).SetEdge(R0926SafeInset.Edge.Top);
            Img(card, Spr("r0926_pill"), new Color(Card.r, Card.g, Card.b, 0.98f), Image.Type.Sliced, 64f / 46f).raycastTarget = true;
            var v = Ensure<VerticalLayoutGroup>(card);
            v.padding = new RectOffset(60, 60, 56, 48); v.spacing = 20;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(card).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            S("panel", panel); S("card", RT(card));
            S("pointText", HLabel(card.transform, "Point", 0, "", null, 46, HuntGold, FontStyle.Bold));
            S("storyText", HLabel(card.transform, "Story", 0, "", null, 40, Soft, FontStyle.Normal));
            S("questionText", HLabel(card.transform, "Question", 0, "", null, 54, Ink, FontStyle.Bold));
            S("noteText", HLabel(card.transform, "Note", 0, "", null, 40, HuntGold, FontStyle.Normal));
            S("input", RlInput(card.transform, "Answer", 132, "정답 입력 (주관식)", false, 40));
            S("submit", HButton(card.transform, "Submit", 132, Pink, "정답 보내기", null, 48, Ink, FontStyle.Bold, out var sl));
            S("submitLabel", sl);
            S("resultText", HLabel(card.transform, "Result", 0, "", null, 42, RlGreen, FontStyle.Bold));
            var later = HButton(card.transform, "Later", 112, RlFaint, "나중에", null, 42, Soft, FontStyle.Bold, out _);
            Ensure<ClickButtonOnBack>(later.gameObject);
            S("later", later);
            var badge = FindOrCreate(card.transform, "Badge");
            Ensure<LayoutElement>(badge).ignoreLayout = true;
            SetRect(RT(badge), new Vector2(1, 1), new Vector2(1, 1), new Vector2(0.5f, 0.5f), new Vector2(-70, -70), new Vector2(96, 96));
            Img(badge, Spr("r0926_circle"), RlGreen, Image.Type.Simple).raycastTarget = false;
            var bg = FindOrCreate(badge.transform, "Glyph");
            SetRect(RT(bg), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            var bgi = Img(bg, Spr("r0926_i_check"), HuntDark, Image.Type.Simple); bgi.raycastTarget = false; bgi.preserveAspect = true;
            S("badge", badge.GetComponent<Image>());
            panel.SetActive(false);

            var pill = FindOrCreate(host.transform, "Pill");
            SetRect(RT(pill), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -14 - PillH - 200), new Vector2(1240, 120));
            Ensure<R0926SafeInset>(pill).SetEdge(R0926SafeInset.Edge.Top);
            Img(pill, Spr("r0926_pill"), new Color(PillBg.r, PillBg.g, PillBg.b, 0.94f), Image.Type.Sliced, 63f / 56f).raycastTarget = false;
            var pg = Ensure<CanvasGroup>(pill); pg.blocksRaycasts = false; pg.interactable = false; pg.alpha = 0f;
            var pt = FindOrCreate(pill.transform, "Text");
            Stretch(RT(pt)); RT(pt).offsetMin = new Vector2(44, 0); RT(pt).offsetMax = new Vector2(-44, 0);
            var ptt = Txt(pt, "", 42, Ink, TextAnchor.MiddleCenter, FontStyle.Bold); ptt.horizontalOverflow = HorizontalWrapMode.Wrap;
            S("pill", pg); S("pillText", ptt);
            pill.SetActive(false);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── 팀 지도 — 서버 지도 타일(R0926MapTiles) 위에 지점 · 대략 원 · 팀원 ──
        private static R0926RelayMap RlMap(Transform parent, List<string> log)
        {
            var m = FindOrCreate(parent, "Map0926");
            Ensure<LayoutElement>(m).preferredHeight = 900;
            Img(m, Spr("r0926_pill"), new Color(0.11f, 0.125f, 0.14f, 1f), Image.Type.Sliced, 64f / 40f).raycastTarget = true;
            Ensure<Mask>(m).showMaskGraphic = true;
            var tiles = FindOrCreate(m.transform, "Tiles");
            Stretch(RT(tiles));
            var pins = FindOrCreate(m.transform, "Pins");
            Stretch(RT(pins));
            var attr = FindOrCreate(m.transform, "Attribution");
            SetRect(RT(attr), Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(28, 18), new Vector2(900, 40));
            var attrT = Txt(attr, "", 24, new Color(Ink.r, Ink.g, Ink.b, 0.6f), TextAnchor.LowerLeft, FontStyle.Normal);
            attrT.horizontalOverflow = HorizontalWrapMode.Overflow; attrT.enabled = false;
            var mt = Ensure<R0926MapTiles>(m);
            var tso = new SerializedObject(mt);
            tso.FindProperty("layer").objectReferenceValue = RT(tiles);
            tso.FindProperty("attribution").objectReferenceValue = attrT;
            tso.ApplyModifiedPropertiesWithoutUndo();

            // 본보기 — 지점(번호 동그라미 + 이름) · 팀원(머리글자 동그라미 + 이름) · 대략 원
            var pointPin = FindOrCreate(pins.transform, "PointPin");
            SetRect(RT(pointPin), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84, 84));
            Img(pointPin, Spr("r0926_circle"), HuntGold, Image.Type.Simple).raycastTarget = false;
            var pn = FindOrCreate(pointPin.transform, "Num"); Stretch(RT(pn));
            Txt(pn, "1", 42, HuntDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            var pl = FindOrCreate(pointPin.transform, "Label");
            SetRect(RT(pl), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(420, 50));
            var plt = Txt(pl, "", 38, Ink, TextAnchor.UpperCenter, FontStyle.Bold); plt.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ensure<Shadow>(pl).effectColor = new Color(0, 0, 0, 0.8f);
            var memberPin = FindOrCreate(pins.transform, "MemberPin");
            SetRect(RT(memberPin), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(70, 70));
            Img(memberPin, Spr("r0926_circle"), Ink, Image.Type.Simple).raycastTarget = false;
            Ensure<Outline>(memberPin).effectColor = new Color(0.05f, 0.06f, 0.07f, 1f);
            var mi = FindOrCreate(memberPin.transform, "Initial"); Stretch(RT(mi));
            Txt(mi, "", 38, HuntDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            var ml = FindOrCreate(memberPin.transform, "Label");
            SetRect(RT(ml), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(300, 46));
            var mlt = Txt(ml, "", 38, Ink, TextAnchor.LowerCenter, FontStyle.Bold); mlt.horizontalOverflow = HorizontalWrapMode.Overflow;
            Ensure<Shadow>(ml).effectColor = new Color(0, 0, 0, 0.8f);
            var area = FindOrCreate(pins.transform, "AreaPin");
            SetRect(RT(area), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(300, 300));
            Img(area, Spr("r0926_circle"), new Color(0.55f, 0.58f, 0.62f, 0.22f), Image.Type.Simple).raycastTarget = false;

            var fit = FindOrCreate(m.transform, "Fit");
            SetRect(RT(fit), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(220, 92));
            var fitImg = Img(fit, Spr("r0926_pill"), new Color(0.05f, 0.06f, 0.07f, 0.86f), Image.Type.Sliced, 64f / 46f); fitImg.raycastTarget = true;
            var fitB = Ensure<Button>(fit); fitB.targetGraphic = fitImg;
            var fl = FindOrCreate(fit.transform, "Label"); Stretch(RT(fl));
            Txt(fl, "전체 보기", 38, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            var empty = FindOrCreate(m.transform, "Empty"); Stretch(RT(empty));
            var et = Txt(empty, "지도를 불러오는 중…", 40, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);

            var map = Ensure<R0926RelayMap>(m);
            var so = new SerializedObject(map);
            so.FindProperty("view").objectReferenceValue = RT(m);
            so.FindProperty("tiles").objectReferenceValue = mt;
            so.FindProperty("pinLayer").objectReferenceValue = RT(pins);
            so.FindProperty("pointPin").objectReferenceValue = pointPin;
            so.FindProperty("memberPin").objectReferenceValue = memberPin;
            so.FindProperty("areaPin").objectReferenceValue = area;
            so.FindProperty("fitButton").objectReferenceValue = fitB;
            so.FindProperty("emptyText").objectReferenceValue = et;
            so.ApplyModifiedPropertiesWithoutUndo();
            pointPin.SetActive(false); memberPin.SetActive(false); area.SetActive(false);
            return map;
        }

        // ── 본보기 ──
        private static GameObject RlCardRow(Transform parent, string name, bool vertical, int pad = 36)
        {
            var g = FindOrCreate(parent, name);
            Img(g, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 40f).raycastTarget = true;
            HorizontalOrVerticalLayoutGroup l = vertical ? (HorizontalOrVerticalLayoutGroup)Ensure<VerticalLayoutGroup>(g) : Ensure<HorizontalLayoutGroup>(g);
            l.padding = new RectOffset(pad, pad, 30, 30); l.spacing = vertical ? 16 : 28;
            l.childAlignment = vertical ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            l.childControlWidth = true; l.childControlHeight = true; l.childForceExpandWidth = vertical; l.childForceExpandHeight = false;
            return g;
        }

        private static Transform RlTexts(Transform parent, params (string name, float size, Color c, FontStyle st)[] lines)
        {
            var t = FindOrCreate(parent, "Texts");
            var v = Ensure<VerticalLayoutGroup>(t);
            v.spacing = 6; v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            Ensure<LayoutElement>(t).flexibleWidth = 1;
            foreach (var l in lines)
            {
                var g = FindOrCreate(t.transform, l.name);
                var tx = Txt(g, "", l.size, l.c, TextAnchor.MiddleLeft, l.st);
                tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.verticalOverflow = VerticalWrapMode.Overflow; tx.supportRichText = true; tx.lineSpacing = 1.1f;
            }
            return t.transform;
        }

        private static GameObject RlCircle(Transform parent, string name, float size, Color c, string text, Color fg, Sprite glyph = null)
        {
            var g = FindOrCreate(parent, name);
            var le = Ensure<LayoutElement>(g); le.preferredWidth = size; le.preferredHeight = size; le.minWidth = size; le.minHeight = size; le.flexibleWidth = 0;
            Img(g, Spr("r0926_circle"), c, Image.Type.Simple).raycastTarget = false;
            if (glyph != null)
            {
                var gl = FindOrCreate(g.transform, "Glyph");
                SetRect(RT(gl), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.56f, size * 0.56f));
                var gi = Img(gl, glyph, fg, Image.Type.Simple); gi.raycastTarget = false; gi.preserveAspect = true;
            }
            else
            {
                var t = FindOrCreate(g.transform, text == null ? "Initial" : "Text"); Stretch(RT(t));
                Txt(t, text ?? "", size * 0.46f, fg, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            return g;
        }

        private static GameObject RlRuleTpl(Transform tpl)
        {
            var g = FindOrCreate(tpl, "RuleRow");
            var h = Ensure<HorizontalLayoutGroup>(g);
            h.padding = new RectOffset(0, 0, 8, 8); h.spacing = 28; h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            RlCircle(g.transform, "Icon", 96, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), null, HuntGold, Spr("r0926_i_flag"));
            var ic = g.transform.Find("Icon/Glyph");
            if (ic != null) ic.GetComponent<Image>().color = HuntGold;
            RlTexts(g.transform, ("Title", 44, Ink, FontStyle.Bold), ("Text", 40, Soft, FontStyle.Normal));
            return g;
        }

        private static GameObject RlPrizeTpl(Transform tpl)
        {
            var g = FindOrCreate(tpl, "PrizeCard");
            Img(g, Spr("r0926_pill"), HuntGold, Image.Type.Sliced, 64f / 40f).raycastTarget = false;
            var v = Ensure<VerticalLayoutGroup>(g);
            v.padding = new RectOffset(48, 170, 40, 40); v.spacing = 8;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            foreach (var (n, s, st, a) in new[] { ("Label", 38f, FontStyle.Bold, 0.75f), ("Title", 54f, FontStyle.Bold, 1f), ("Detail", 40f, FontStyle.Normal, 0.9f), ("Provider", 38f, FontStyle.Normal, 0.7f) })
            {
                var t = FindOrCreate(g.transform, n);
                var tx = Txt(t, "", s, new Color(HuntDark.r, HuntDark.g, HuntDark.b, a), TextAnchor.MiddleLeft, st);
                tx.horizontalOverflow = HorizontalWrapMode.Wrap; tx.verticalOverflow = VerticalWrapMode.Overflow;
            }
            var gift = FindOrCreate(g.transform, "Gift");
            Ensure<LayoutElement>(gift).ignoreLayout = true;
            SetRect(RT(gift), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(110, 110));
            var gi = Img(gift, Spr("r0926_i_gift"), new Color(HuntDark.r, HuntDark.g, HuntDark.b, 0.85f), Image.Type.Simple); gi.raycastTarget = false; gi.preserveAspect = true;
            return g;
        }

        private static GameObject RlPointTpl(Transform tpl)
        {
            var g = RlCardRow(tpl, "PointRow", true);
            var top = FindOrCreate(g.transform, "Top");
            var h = Ensure<HorizontalLayoutGroup>(top);
            h.spacing = 28; h.childAlignment = TextAnchor.UpperLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            RlCircle(top.transform, "Num", 96, HuntGold, "1", HuntDark);
            RlTexts(top.transform, ("Name", 46, Ink, FontStyle.Bold), ("Sub", 38, Soft, FontStyle.Normal), ("Hint", 38, Muted, FontStyle.Normal));
            var act = HButton(g.transform, "Action", 112, HuntGold, "문제 풀기", null, 44, HuntDark, FontStyle.Bold, out _);
            act.gameObject.SetActive(false);
            return g;
        }

        private static GameObject RlMemberTpl(Transform tpl)
        {
            var g = RlCardRow(tpl, "MemberRow", false);
            RlCircle(g.transform, "Avatar", 96, new Color(1, 1, 1, 0.16f), null, Ink);
            RlTexts(g.transform, ("Name", 44, Ink, FontStyle.Bold), ("Sub", 38, Soft, FontStyle.Normal));
            foreach (var (n, label, bg, fg) in new[] { ("Accept", "수락", RlGreen, HuntDark), ("Reject", "거절", RlFaint, Ink) })
            {
                var b = HButton(g.transform, n, 100, bg, label, null, 40, fg, FontStyle.Bold, out _);
                var le = Ensure<LayoutElement>(b.gameObject); le.preferredWidth = 170; le.flexibleWidth = 0;
                b.gameObject.SetActive(false);
            }
            return g;
        }

        private static GameObject RlChipTpl(Transform tpl)
        {
            var g = FindOrCreate(tpl, "StartChip");
            var img = Img(g, Spr("r0926_pill"), RlFaint, Image.Type.Sliced, 64f / 46f); img.raycastTarget = true;
            var b = Ensure<Button>(g); b.targetGraphic = img;
            var l = FindOrCreate(g.transform, "Label"); Stretch(RT(l)); RT(l).offsetMin = new Vector2(20, 0); RT(l).offsetMax = new Vector2(-20, 0);
            var t = Txt(l, "", 40, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.resizeTextForBestFit = true; t.resizeTextMinSize = 30; t.resizeTextMaxSize = 40;
            return g;
        }

        private static RectTransform RlChips(Transform parent, string name)
        {
            var g = FindOrCreate(parent, name);
            var gl = Ensure<GridLayoutGroup>(g);
            gl.cellSize = new Vector2(560, 108); gl.spacing = new Vector2(16, 16);
            gl.startAxis = GridLayoutGroup.Axis.Horizontal; gl.childAlignment = TextAnchor.UpperLeft;
            gl.constraint = GridLayoutGroup.Constraint.FixedColumnCount; gl.constraintCount = 2;
            return RT(g);
        }

        private static GameObject RlBoardTpl(Transform tpl)
        {
            var g = RlCardRow(tpl, "BoardRow", false);
            var r = FindOrCreate(g.transform, "Rank");
            var rle = Ensure<LayoutElement>(r); rle.preferredWidth = 130; rle.flexibleWidth = 0;
            Txt(r, "", 48, HuntGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            var n = FindOrCreate(g.transform, "Name");
            Ensure<LayoutElement>(n).flexibleWidth = 1;
            var nt = Txt(n, "", 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold); nt.supportRichText = true; nt.horizontalOverflow = HorizontalWrapMode.Wrap;
            var s = FindOrCreate(g.transform, "Sub");
            var sle = Ensure<LayoutElement>(s); sle.preferredWidth = 380; sle.flexibleWidth = 0;
            Txt(s, "", 38, Soft, TextAnchor.MiddleRight, FontStyle.Normal).horizontalOverflow = HorizontalWrapMode.Wrap;
            return g;
        }

        private static GameObject RlMineTpl(Transform tpl, string name, string first = "Title")
        {
            var g = RlCardRow(tpl, name, false);
            var b = Ensure<Button>(g); b.targetGraphic = g.GetComponent<Image>();
            RlTexts(g.transform, (first, 46, Ink, FontStyle.Bold), ("Sub", 38, Soft, FontStyle.Normal));
            return g;
        }

        private static GameObject RlCourseTpl(Transform tpl)
        {
            var g = RlMineTpl(tpl, "CourseRow");
            var badge = FindOrCreate(g.transform, "Badge");
            badge.transform.SetAsLastSibling();
            var le = Ensure<LayoutElement>(badge); le.preferredWidth = 190; le.preferredHeight = 72; le.flexibleWidth = 0;
            Img(badge, Spr("r0926_pill"), HuntGold, Image.Type.Sliced, 64f / 36f).raycastTarget = false;
            var t = FindOrCreate(badge.transform, "Text"); Stretch(RT(t));
            Txt(t, "", 38, HuntDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            return g;
        }

        private static GameObject RlFormPrizeTpl(Transform tpl)
        {
            var g = RlCardRow(tpl, "FormPrize", true);
            g.GetComponent<Image>().raycastTarget = false;
            var rk = RlInput(g.transform, "Rank", 120, "등수 (예: 1 · 비우면 완주 상품)", false, 2);
            rk.contentType = InputField.ContentType.IntegerNumber;
            RlInput(g.transform, "Title", 120, "상품 이름 (예: 예산 ○○호텔 스위트룸 1박)", false, 60);
            RlInput(g.transform, "Detail", 180, "안내 (예: 평일 1박 · 2027년 3월까지 · 운영자가 팀장에게 연락)", true, 300);
            HButton(g.transform, "Remove", 100, new Color(1f, 0.42f, 0.42f, 0.12f), "이 상품 빼기", null, 40, RlRed, FontStyle.Bold, out _);
            return g;
        }

        private static GameObject RlFormPointTpl(Transform tpl)
        {
            var g = RlCardRow(tpl, "FormPoint", true);
            g.GetComponent<Image>().raycastTarget = false;
            var head = HRow(g.transform, "Head", 100);
            var num = HLabel(head, "Num", 100, "지점", null, 44, HuntGold, FontStyle.Bold);
            Ensure<LayoutElement>(num.gameObject).preferredWidth = 170;
            var coord = HLabel(head, "Coord", 100, "", null, 38, Muted, FontStyle.Normal);
            Ensure<LayoutElement>(coord.gameObject).flexibleWidth = 1;
            var here = HButton(head, "Here", 96, RlFaint, "여기로", null, 38, Ink, FontStyle.Bold, out _);
            var hle = Ensure<LayoutElement>(here.gameObject); hle.preferredWidth = 170; hle.flexibleWidth = 0;
            var rm = HButton(head, "Remove", 96, new Color(1f, 0.42f, 0.42f, 0.12f), "빼기", null, 38, RlRed, FontStyle.Bold, out _);
            var rle = Ensure<LayoutElement>(rm.gameObject); rle.preferredWidth = 140; rle.flexibleWidth = 0;
            RlInput(g.transform, "Name", 120, "지점 이름 (예: 추사고택)", false, 40);
            RlInput(g.transform, "Hint", 120, "힌트 (예: 고택 마당 소나무 옆)", false, 120);
            RlInput(g.transform, "Story", 180, "통과하면 보여 줄 이야기 (선택)", true, 400);
            RlInput(g.transform, "QuizQ", 150, "주관식 문제 (선택 — 비우면 보물만 열면 통과)", true, 200);
            RlInput(g.transform, "QuizA", 120, "정답 (여러 개는 | 로 · 예: 추사체|추사)", false, 120);
            return g;
        }

        // 입력 칸 — 보물찾기 HInput 과 같은 모양 · 번역 없이 한국어 안내만
        private static InputField RlInput(Transform parent, string name, float h, string ph, bool multi, int limit)
        {
            var g = FindOrCreate(parent, name);
            Ensure<LayoutElement>(g).preferredHeight = h;
            var img = Img(g, Spr("r0926_pill"), InputBg, Image.Type.Sliced, 64f / Mathf.Min(48f, h / 2f));
            img.raycastTarget = true;
            var f = Ensure<InputField>(g);
            TextAnchor a = multi ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            var tg = FindOrCreate(g.transform, "Text");
            Stretch(RT(tg)); RT(tg).offsetMin = new Vector2(36, 16); RT(tg).offsetMax = new Vector2(-36, -16);
            var t = Txt(tg, null, 44, Ink, a, FontStyle.Normal);
            t.supportRichText = false;
            t.horizontalOverflow = multi ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var pg = FindOrCreate(g.transform, "Placeholder");
            Stretch(RT(pg)); RT(pg).offsetMin = new Vector2(36, 16); RT(pg).offsetMax = new Vector2(-36, -16);
            var p = Txt(pg, ph, 40, Muted, a, FontStyle.Normal);
            p.horizontalOverflow = HorizontalWrapMode.Wrap;
            f.textComponent = t; f.placeholder = p;
            f.lineType = multi ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
            f.characterLimit = limit;
            f.targetGraphic = img;
            f.transition = Selectable.Transition.None;
            EditorUtility.SetDirty(f);
            return f;
        }

        private static void RlField(Transform parent, string label, string name, string ph, bool multi, int limit, float h, out InputField f)
        {
            HLabel(parent, "L" + name, 72, label, null, 44, Muted, FontStyle.Bold);
            f = RlInput(parent, name, h, ph, multi, limit);
        }

        private static T RlFlex<T>(T c) where T : Component
        {
            var le = Ensure<LayoutElement>(c.gameObject); le.preferredWidth = 0; le.flexibleWidth = 1;
            return c;
        }
    }
}
