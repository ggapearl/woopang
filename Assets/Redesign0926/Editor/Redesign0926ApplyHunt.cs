using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 보물찾기 — '추가' 창 세 번째 카드 (2026-10-06 대표님: 주최는 장소 추가·3D모델 추가 옆에서. 메세지 안 탭은 찾기 어렵다).
    /// 틀(처음 화면 · 숨기기 양식 · 주최 수칙 · 상세 · 본보기 · 알림)만 만들고, 움직임은 R0926HuntCard.
    /// 12-03 — 양식 · 주최수칙 · 상세는 처음 화면 위로 밀려 들어오는 '아래 쪽'(R0926SubPages). 쪽마다 맨 위에 '‹ 쪽 이름' 줄(HuntHead),
    /// '주최수칙 보기'는 제목 '보물찾기' 오른쪽 작은 글씨(RulesLink0926), 내 게임은 '참여한 / 주최한 보물찾기' 두 칸 고르기(MineSeg0926).
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static readonly Color HuntGold = new Color(0.910f, 0.749f, 0.310f, 1f);
        private static readonly Color HuntDark = new Color(0.102f, 0.078f, 0.020f, 1f);   // 금색 위 글
        private static readonly Color HuntAmber = new Color(1f, 0.702f, 0.278f, 1f);
        private static readonly Color HuntStage = new Color(0.055f, 0.063f, 0.075f, 1f);   // 보물 모양 미리보기 무대

        private static void ApplyHunt(Transform root, List<string> log)
        {
            var page = Find(root, "UploadPage");
            var wrapGo = page != null ? Find(page.transform, "UploadSheet0926") : null;
            if (wrapGo == null) { log.Add("보물찾기: 추가 창 틀 없음"); return; }
            var swipe = FindInScene<SwipePanelController>(page);

            var card = FindOrCreate(wrapGo.transform, "HuntUploadPage");
            var model = Find(wrapGo.transform, "ModelUploadPage");
            if (model != null) card.transform.SetSiblingIndex(model.transform.GetSiblingIndex() + 1);
            Img(card, Spr("r0926_pill"), new Color(Sheet.r, Sheet.g, Sheet.b, 1f), Image.Type.Sliced, 64f / CardRadius).raycastTarget = true;
            var crt = RT(card);
            crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.pivot = new Vector2(0.5f, 0.5f);
            crt.anchoredPosition = Vector2.zero; crt.sizeDelta = new Vector2(-CardSide * 2, 0);   // 한 장으로 열린다 — 목록 창과 같은 좌우 여백 (12-01 대표님 「'목록'창과 동일하게」 · 11-09 엔 도크 알약과 같은 60 · 예전엔 옆 카드가 보이게 -194)

            var title = FindOrCreate(card.transform, "TITLE");
            Txt(title, "보물찾기", 56, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            Loc(title, "보물찾기", "Treasure hunt", "宝探し", "寻宝", "Búsqueda del tesoro");
            Row(title, -44, 84);
            // 11-09 — 도크 '보물찾기' 칸이 이 카드 한 장으로 연다(R0926HuntDock). 장소 · 3D모델 탭 줄은 이 카드엔 없다
            var oldSeg = card.transform.Find("Seg0926");
            if (oldSeg != null) Object.DestroyImmediate(oldSeg.gameObject);
            Grab(card);
            // 12-03 대표님 「'주최수칙 보기' 의 경우 … 상단 '보물찾기' 제목 우측에 조금 작은 글씨로」 — 처음 화면에서만 보인다(아래 쪽이 들어오면 같이 옅어짐)
            var link = FindOrCreate(card.transform, "RulesLink0926");
            SetRect(RT(link), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-UP, -44), new Vector2(HuntLinkW, 84));
            var linkHit = Img(link, null, new Color(0, 0, 0, 0), Image.Type.Simple);
            linkHit.raycastTarget = true;
            var linkLabel = FindOrCreate(link.transform, "Label");
            Stretch(RT(linkLabel));
            // 38 = 앱 최소 글자(ApplyReadable) — 맞춤(best fit)을 켜 두면 최소 · 최대가 둘 다 38 로 올라가 '가장 작은 글자에 걸림'으로만 보인다 → 맞춤 없이 한 줄 (12-04)
            var linkText = Txt(linkLabel, "주최수칙 보기  ›", 38, Soft, TextAnchor.MiddleRight, FontStyle.Bold);
            linkText.resizeTextForBestFit = false;
            linkText.horizontalOverflow = HorizontalWrapMode.Overflow; linkText.verticalOverflow = VerticalWrapMode.Overflow;
            linkText.raycastTarget = false;
            HLoc(linkLabel, "주최수칙 보기  ›", "Host rules  ›");
            var linkB = Ensure<Button>(link);
            linkB.transition = Selectable.Transition.ColorTint; linkB.targetGraphic = linkText;
            var linkGroup = Ensure<CanvasGroup>(link);
            if (swipe != null)
            {
                var sso = new SerializedObject(swipe);
                sso.FindProperty("panel3").objectReferenceValue = crt;
                sso.FindProperty("panel3Alone").boolValue = true;
                sso.ApplyModifiedPropertiesWithoutUndo();
            }

            var body = FindOrCreate(card.transform, "Body0926");
            Stretch(RT(body));
            RT(body).offsetMin = new Vector2(0, 24); RT(body).offsetMax = new Vector2(0, -160);   // 탭 줄이 빠진 만큼 위로 (예전 -264)
            Ensure<RectMask2D>(body).softness = new Vector2Int(40, 0);   // 옆으로 밀려 들고 나는 쪽이 카드 밖(화면 가장자리)으로 비치지 않게 · 가장자리는 부드럽게

            var hc = Ensure<R0926HuntCard>(card);
            var so = new SerializedObject(hc);
            void S(string prop, Object v) { var p = so.FindProperty(prop); if (p != null) p.objectReferenceValue = v; else log.Add("보물찾기: 칸 없음 " + prop); }

            // ── 본보기 (꺼 둔 채) ──
            var tpl = FindOrCreate(body.transform, "Templates0926");
            Stretch(RT(tpl));
            tpl.SetActive(false);
            S("rowTemplate", HuntRowTemplate(tpl.transform));
            S("chipTemplate", HuntChipTemplate(tpl.transform));
            S("ruleTemplate", HuntRuleTemplate(tpl.transform));
            S("feedTemplate", HuntFeedTemplate(tpl.transform));
            S("finderTemplate", HuntFinderTemplate(tpl.transform));

            // ── 처음 화면 ──
            var hub = HuntScroll(body.transform, "Hub", out var hubView, out var hubSr);
            S("hub", hubView); S("hubScroll", hubSr);
            // 글자는 장소·3D모델 카드와 같은 크기로 · 카드 위아래 여백은 줄인다 (10-17 대표님)
            var hero = HButton(hub, "Hero", 206, HuntGold, "지금 이 자리에 보물 숨기기\n<size=40>보물은 지금 서 있는 자리에 · 처음엔 주최수칙부터</size>",
                "Hide a treasure right here\n<size=40>Placed where you stand · host rules first</size>", 56, HuntDark, FontStyle.Bold, out _);
            S("heroButton", hero);
            var oldLink = hub.Find("RulesLink");   // 예전 처음 화면 가운데 줄 — 제목 줄 오른쪽(RulesLink0926)으로 옮겼다
            if (oldLink != null) Object.DestroyImmediate(oldLink.gameObject);
            S("rulesLink", linkB);
            var jr = HRow(hub, "JoinCodeRow", 132);
            var jci = HInput(jr, "JoinCodeInput", 132, "참가 코드 6자리로 참가", "Join with a 6-character code", false, 6);
            Ensure<LayoutElement>(jci.gameObject).flexibleWidth = 1;
            S("joinCodeInput", jci);
            var jcb = HButton(jr, "JoinCodeButton", 132, new Color(1, 1, 1, 0.12f), "참가", "Join", 46, Ink, FontStyle.Bold, out _);
            var jle = Ensure<LayoutElement>(jcb.gameObject); jle.preferredWidth = 220; jle.flexibleWidth = 0;
            S("joinCodeButton", jcb);
            S("nearHead", HLabel(hub, "NearHead", 80, "근처 보물찾기", null, 44, Muted, FontStyle.Bold));
            S("nearList", HList(hub, "NearList"));
            S("nearEmpty", HLabel(hub, "NearEmpty", 0, "근처에 열린 보물찾기가 없어요 — 첫 보물을 숨겨 보세요", null, 40, Muted, FontStyle.Normal));
            // 12-03 대표님 「내가 참가했던 보물찾기와 주최했던 보물찾기 … '참여한 보물찾기  / 주최한 보물찾기' 로 선택해서」 — 장소 추가 카드의 '장소 / 3D모델' 고르기 줄과 같은 모양
            var oldMineHead = hub.Find("MineHead");
            if (oldMineHead != null) Object.DestroyImmediate(oldMineHead.gameObject);
            var mseg = HuntMineSeg(hub, out var mTabs, out var mPills, out var mLabels);
            S("mineHead", mseg);
            S("mineJoinedTab", mTabs[0]); S("mineHostedTab", mTabs[1]);
            S("mineJoinedPill", mPills[0]); S("mineHostedPill", mPills[1]);
            S("mineJoinedLabel", mLabels[0]); S("mineHostedLabel", mLabels[1]);
            var mineList = HList(hub, "MineList");
            S("mineList", mineList);
            var mineEmpty = HLabel(hub, "MineEmpty", 0, "아직 참여한 보물찾기가 없어요", null, 40, Muted, FontStyle.Normal);
            mineEmpty.gameObject.SetActive(false);
            S("mineEmpty", mineEmpty);
            int mi = hub.Find("NearEmpty").GetSiblingIndex() + 1;   // 근처 보물찾기 다음 — 고르기 줄 · 목록 · 빈 안내
            mseg.transform.SetSiblingIndex(mi);
            mineList.SetSiblingIndex(mi + 1);
            mineEmpty.transform.SetSiblingIndex(mi + 2);
            var login = HList(hub, "LoginBox");
            HLabel(login, "Text", 0, "로그인하면 보물을 숨기고 찾을 수 있어요", "Log in to hide and find treasures", 42, Soft, FontStyle.Normal);
            S("loginButton", HButton(login, "LoginButton", 132, Pink, "로그인", "Log in", 46, Ink, FontStyle.Bold, out _));
            S("loginBox", login.gameObject);
            S("offBox", HLabel(hub, "OffBox", 0, "설정에서 보물찾기 참여를 꺼 두었어요 — 목록 ▸ 설정에서 켤 수 있어요",
                "Treasure hunts are off — turn them on in List ▸ Settings", 40, HuntAmber, FontStyle.Normal).gameObject);

            // ── 숨기기 양식 ──
            var form = HuntScroll(body.transform, "Form", out var formView, out var formSr);
            S("form", formView); S("formScroll", formSr);
            S("formBack", HuntHead(formView, "이 위치에 보물 숨기기", "Hide a treasure here"));   // 12-03 대표님 「'보물찾기' 아래 '<이 위치에 보물 숨기기'」
            S("gpsText", HLabel(form, "Gps", 0, "", null, 40, Muted, FontStyle.Bold));
            // 선물로 숨기기 (12-12 대표님 「보물 선물하기」) — 위치 줄 바로 아래. 누르면 선물에 맞는 칩으로 바뀌고 다시 누르면 되돌린다 (R0926HuntCard)
            var giftB = HButton(form, "Gift0926", 124, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), "선물로 숨기기", null, 46, HuntGold, FontStyle.Bold, out var giftLabel);
            var giftNote = HLabel(form, "GiftNote0926", 0, "링크를 받은 한 사람에게 주는 선물 보물이에요 — 받는 분은 반려동물 인증 없이 바로 받아요", null, 38, Muted, FontStyle.Normal);
            int gi = form.Find("Gps").GetSiblingIndex();
            giftB.transform.SetSiblingIndex(gi + 1);
            giftNote.transform.SetSiblingIndex(gi + 2);
            S("giftButton", giftB); S("giftBg", giftB.GetComponent<Image>()); S("giftLabel", giftLabel); S("giftNote", giftNote);
            HLabel(form, "LTitle", 72, "제목", "Title", 44, Muted, FontStyle.Bold);
            var tIn = HInput(form, "TitleInput", 132, "예: 시청 앞 가을 보물", "e.g. Autumn treasure at City Hall", false, 40); S("titleInput", tIn);
            HLabel(form, "LHint", 72, "힌트 (선택)", "Hint (optional)", 44, Muted, FontStyle.Bold);
            var hIn = HInput(form, "HintInput", 220, "찾는 사람에게 줄 힌트", "A hint for the finders", true, 300); S("hintInput", hIn);
            // 보물 모양 — 고르면 아래 칸에 바로 보인다. 사진·3D 모델은 고르기 버튼이 나온다 (2026-10-24)
            var lShape = HLabel(form, "LShape", 72, "보물 모양", "Treasure look", 44, Muted, FontStyle.Bold);
            var shapeChips = HChips(form, "ShapeChips"); S("shapeChips", shapeChips);
            var shapePreview = HuntShapePreview(form, log); S("shapePreview", shapePreview);
            // 3D 캐릭터를 만드는 동안 — 미리보기 칸 아래쪽에 '작업 중..' (견본·고른 모델은 그대로 돈다)
            var busyBox = FindOrCreate(shapePreview.transform, "CharBusy0926");
            busyBox.transform.SetAsLastSibling();
            SetRect(RT(busyBox), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 28), new Vector2(400, 96));
            Img(busyBox, Spr("r0926_pill"), new Color(0f, 0f, 0f, 0.55f), Image.Type.Sliced, 64f / 48f).raycastTarget = false;
            var busyLabel = FindOrCreate(busyBox.transform, "Label");
            Stretch(RT(busyLabel));
            var busyText = Txt(busyLabel, "작업 중..", 40, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            busyText.supportRichText = true; busyText.raycastTarget = false;
            Loc(busyLabel, "작업 중..", "Working..", "作業中..", "处理中..", "Trabajando..");
            busyBox.SetActive(false);
            S("charBusyBox", busyBox); S("charBusy", busyText);
            // 고르기 · 3D 캐릭터 생성 — 한 줄에 반씩 (11-12 대표님 「3D모델(GLB) 고르기 버튼 우측에 '3D 캐릭터 생성'」). 예전 양식의 고르기 버튼은 이 줄 안으로
            var pickRow = HRow(form, "PickRow0926", 124);
            var oldPick = form.Find("PickButton");
            if (oldPick != null) oldPick.SetParent(pickRow, false);
            var pickButton = HButton(pickRow, "PickButton", 124, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), "앨범에서 사진 고르기", null, 44, HuntGold, FontStyle.Bold, out var pickLabel);
            S("pickButton", pickButton); S("pickLabel", pickLabel);
            var charButton = HButton(pickRow, "CharButton0926", 124, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), "3D 캐릭터 생성", "Make a 3D character", 44, HuntGold, FontStyle.Bold, out _);
            pickButton.transform.SetSiblingIndex(0);
            charButton.transform.SetSiblingIndex(1);
            foreach (var b in new[] { pickButton, charButton })
            {
                var le = Ensure<LayoutElement>(b.gameObject);
                le.minWidth = 0; le.preferredWidth = 0; le.flexibleWidth = 1;   // 사진 모양이면 고르기만 — 줄을 다 쓴다
            }
            S("pickRow", pickRow.gameObject); S("charButton", charButton);
            // 요청사항 + 만들기 — 키보드 위 입력줄의 보내기도 만들기
            var charAsk = HRow(form, "CharAsk0926", 132);
            var crIn = HInput(charAsk, "CharRequest", 132, "요청사항 — 예) 노란 고양이, 빨간 모자", "Your request — e.g. yellow cat, red hat", false, 60);
            Ensure<LayoutElement>(crIn.gameObject).flexibleWidth = 1;
            ((Text)crIn.placeholder).fontSize = 38;
            var crMake = HButton(charAsk, "CharMake", 132, HuntGold, "만들기", "Make", 46, HuntDark, FontStyle.Bold, out _);
            var cmle = Ensure<LayoutElement>(crMake.gameObject); cmle.preferredWidth = 220; cmle.flexibleWidth = 0;
            S("charAsk", charAsk.gameObject); S("charRequest", crIn); S("charMake", crMake);
            var pickCaption = HLabel(form, "PickCaption", 0, "", null, 38, Muted, FontStyle.Normal); S("pickCaption", pickCaption);
            pickRow.gameObject.SetActive(false);
            charAsk.gameObject.SetActive(false);
            pickCaption.gameObject.SetActive(false);
            // 이미 있던 양식엔 맨 끝에 붙으므로 힌트 바로 아래로 — 미리보기 · 고르기 줄 · 요청사항 줄 · 안내
            int si = form.Find("HintInput").GetSiblingIndex();
            foreach (var t in new Transform[] { lShape.transform, shapeChips, shapePreview.transform, pickRow, charAsk, pickCaption.transform }) t.SetSiblingIndex(++si);
            HLabel(form, "LMode", 72, "찾는 방식", "How to win", 44, Muted, FontStyle.Bold);
            S("modeChips", HChips(form, "ModeChips"));
            var codeBox = HList(form, "CodeBox");
            // 비밀번호 — 4자 · 비밀번호 힌트는 선택 (10-26 대표님 — 힌트는 모두 선택으로 통일)
            HLabel(codeBox, "LCode", 68, "비밀번호 (4자) — 보물 앞에서 넣을 답", "Password (4 characters) — the answer to enter at the treasure", 40, Muted, FontStyle.Bold);
            var cIn = HInput(codeBox, "CodeInput", 132, "예: 1234", "e.g. 1234", false, R0926HuntApi.CodeLen); S("codeInput", cIn);
            HLabel(codeBox, "LQuestion", 68, "비밀번호 힌트 (선택)", "Password hint (optional)", 40, Muted, FontStyle.Bold);
            var qIn = HInput(codeBox, "QuestionInput", 132, "예: 가게 간판 아래 숫자 네 자리", "e.g. The four digits under the shop sign", false, 120); S("questionInput", qIn);
            S("codeBox", codeBox.gameObject);
            HLabel(form, "LWinners", 72, "당첨 인원", "Winners", 44, Muted, FontStyle.Bold);
            S("winnerChips", HChips(form, "WinnerChips"));
            var lPlayers = HLabel(form, "LPlayers", 72, "참가 인원 — 이만큼 차면 마감돼요", "Max players — closes when full", 44, Muted, FontStyle.Bold);
            var playerChips = HChips(form, "PlayerChips"); S("playerChips", playerChips);
            // 이미 있던 양식엔 맨 끝에 붙으므로 당첨 인원 바로 아래로 (2026-10-12 추가)
            int wi = form.Find("WinnerChips").GetSiblingIndex();
            lPlayers.transform.SetSiblingIndex(wi + 1);
            playerChips.SetSiblingIndex(wi + 2);
            // 상품은 제목과 힌트 사이 — 위에서 한 번에 쓴다 (10-26 대표님)
            var lPrize = HLabel(form, "LPrize", 72, "상품 (선택)", "Prize (optional)", 44, Muted, FontStyle.Bold);
            var pIn = HInput(form, "PrizeInput", 132, "예: 커피 쿠폰", "e.g. Coffee coupon", false, 80); S("prizeInput", pIn);
            int ti = form.Find("TitleInput").GetSiblingIndex();
            lPrize.transform.SetSiblingIndex(ti + 1);
            pIn.transform.SetSiblingIndex(ti + 2);
            // 상품 사진 (11-06 대표님 — 할인쿠폰·QR 코드 캡처) — 상품 칸 바로 아래. 고르면 왼쪽에 작은 사진 · 오른쪽에 '빼기'
            var ppRow = HRow(form, "PrizePhotoRow", 132);
            var ppThumb = PhotoFill(ppRow, "Thumb", out var ppRaw);
            var ppTle = Ensure<LayoutElement>(ppThumb); ppTle.preferredWidth = 132; ppTle.flexibleWidth = 0;
            var ppPick = HButton(ppRow, "Pick", 132, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), "＋ 상품 사진 (쿠폰·QR)", null, 44, HuntGold, FontStyle.Bold, out var ppLabel);
            var ppPle = Ensure<LayoutElement>(ppPick.gameObject); ppPle.preferredWidth = 0; ppPle.flexibleWidth = 1;
            var ppDel = HButton(ppRow, "Remove", 132, new Color(1, 1, 1, 0.08f), "빼기", "Remove", 44, Soft, FontStyle.Bold, out _);
            var ppDle = Ensure<LayoutElement>(ppDel.gameObject); ppDle.preferredWidth = 200; ppDle.flexibleWidth = 0;
            var ppNote = HLabel(form, "PrizePhotoNote", 0, "할인쿠폰·QR 코드 캡처 등 — 보물을 찾은 사람과 나만 볼 수 있어요",
                "Coupon or QR code screenshot — only finders and you can see it", 38, Muted, FontStyle.Normal);
            // 12-12 대표님 「선물용 보물찾기도 일반 보물찾기도 사진첨부 필수 · '기프트 카드, 쿠폰 등의 선물을 첨부해주세요' 라는 안내」 (새 글은 한국어만 — CLAUDE.md 2.0.7)
            var ppGuide = HLabel(form, "PrizePhotoGuide", 0, "기프트 카드, 쿠폰 등의 선물을 첨부해주세요 (필수)", null, 40, HuntGold, FontStyle.Bold);
            int ppi = form.Find("PrizeInput").GetSiblingIndex();
            ppGuide.transform.SetSiblingIndex(ppi + 1);
            ppRow.SetSiblingIndex(ppi + 2);
            ppNote.transform.SetSiblingIndex(ppi + 3);
            ppThumb.SetActive(false);
            ppDel.gameObject.SetActive(false);
            S("prizePhotoButton", ppPick); S("prizePhotoLabel", ppLabel); S("prizePhotoRemove", ppDel); S("prizePhotoThumb", ppRaw);
            HLabel(form, "LVisible", 72, "보이는 거리 — 이 안에 와야 보물이 보여요", "Visible within — get this close to see it", 44, Muted, FontStyle.Bold);
            S("visibleChips", HChips(form, "VisibleChips"));
            HLabel(form, "LRadius", 72, "참가 범위", "Who can join (distance)", 44, Muted, FontStyle.Bold);
            S("radiusChips", HChips(form, "RadiusChips"));
            // 위치 공개(정확히·대략·비공개)는 없앴다 — 늘 정확히 (10-26 대표님)
            foreach (var gone in new[] { "LCoord", "CoordChips" }) { var g = form.Find(gone); if (g != null) Object.DestroyImmediate(g.gameObject); }
            HLabel(form, "LAudience", 72, "누구에게", "Open to", 44, Muted, FontStyle.Bold);
            var audienceChips = HChips(form, "AudienceChips"); S("audienceChips", audienceChips);
            // 고른 대상이 무엇인지 — 참가 코드는 어떻게 쓰이는지 (R0926HuntCard 가 칩에 맞춰 쓴다)
            var audienceNote = HLabel(form, "AudienceNote", 0, "", null, 38, Muted, FontStyle.Normal); S("audienceNote", audienceNote);
            audienceNote.transform.SetSiblingIndex(audienceChips.GetSiblingIndex() + 1);
            HLabel(form, "LStart", 72, "시작", "Starts", 44, Muted, FontStyle.Bold);
            S("startChips", HChips(form, "StartChips"));
            HLabel(form, "LDuration", 72, "진행 시간", "Duration", 44, Muted, FontStyle.Bold);
            S("durationChips", HChips(form, "DurationChips"));
            S("submitButton", HButton(form, "Submit", 156, HuntGold, "이 자리에 보물 숨기기", "Hide the treasure here", 52, HuntDark, FontStyle.Bold, out var submitLabel));
            S("submitLabel", submitLabel);
            S("formMsg", HLabel(form, "Msg", 0, "", null, 40, HuntAmber, FontStyle.Normal));

            // ── 주최 수칙 ──
            var rules = HuntScroll(body.transform, "Rules", out var rulesView, out var rulesSr);
            S("rules", rulesView); S("rulesScroll", rulesSr);
            S("rulesBack", HuntHead(rulesView, "주최수칙", "Host rules"));   // 12-03 대표님 「' 주최수칙' 의 경우에도 '보물찾기' 바로 아래 '< 주최수칙'」
            S("rulesTitle", HLabel(rules, "Title", 0, "보물을 숨기기 전에 꼭 읽어 주세요", null, 52, Ink, FontStyle.Bold));
            S("rulesList", HList(rules, "List"));
            var agree = FindOrCreate(rules, "Agree");
            Ensure<LayoutElement>(agree).preferredHeight = 128;
            Img(agree, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            Ensure<Button>(agree).transition = Selectable.Transition.None;
            var box = FindOrCreate(agree.transform, "Box");
            SetRect(RT(box), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(64, 64));
            var boxImg = Img(box, Spr("r0926_pill"), new Color(1, 1, 1, 0.26f), Image.Type.Sliced, 64f / 18f);
            boxImg.raycastTarget = false;
            var chk = FindOrCreate(box.transform, "Check");
            SetRect(RT(chk), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(44, 44));
            var chkImg = Img(chk, Spr("r0926_i_check"), HuntDark, Image.Type.Simple);
            chkImg.raycastTarget = false; chkImg.preserveAspect = true;
            chk.SetActive(false);
            var al = FindOrCreate(agree.transform, "Label");
            SetRect(RT(al), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(92, 0), new Vector2(-92, 0));
            S("agreeLabel", Txt(al, "위 내용을 확인했고 지킬게요", 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold));
            S("agreeRow", agree.GetComponent<Button>()); S("agreeBox", boxImg); S("agreeCheck", chk);
            var ab = HButton(rules, "AgreeButton", 150, new Color(1, 1, 1, 0.1f), "동의하고 보물 숨기기", "Agree and hide a treasure", 50, Muted, FontStyle.Bold, out _);
            S("agreeButton", ab); S("agreeButtonBg", ab.GetComponent<Image>());

            // ── 상세 ──
            var det = HuntScroll(body.transform, "Detail", out var detView, out var detSr);
            S("detail", detView); S("detailScroll", detSr);
            // 12-03 — 양식 · 주최수칙과 같은 '‹ 쪽 이름' 줄 (10-29 의 가운데 '‹ 돌아가기' 알약을 바꿈)
            S("detailBack", HuntHead(detView, "보물 정보", "Hunt details"));
            S("dTitle", HLabel(det, "Title", 0, "", null, 58, Ink, FontStyle.Bold));
            S("dStatus", HLabel(det, "Status", 0, "", null, 44, Muted, FontStyle.Bold));
            S("dHost", HButton(det, "Host", 116, new Color(1, 1, 1, 0.06f), "", null, 42, Soft, FontStyle.Normal, out var hostText));
            hostText.alignment = TextAnchor.MiddleLeft;
            RT(hostText.gameObject).offsetMin = new Vector2(36, 0); RT(hostText.gameObject).offsetMax = new Vector2(-36, 0);
            S("dHostText", hostText);
            S("dMine", HLabel(det, "Mine", 0, "", null, 42, HuntGold, FontStyle.Bold));
            S("dNear", HLabel(det, "Near", 0, "", null, 46, Ink, FontStyle.Bold));
            // '보물 열기' 버튼은 없앴다 — 보물(AR 금빛 상자)을 두 번 톡톡 눌러 연다 (10-14 대표님)
            var oldOpen = det.Find("Open");
            if (oldOpen != null) Object.DestroyImmediate(oldOpen.gameObject);
            var ccb = HList(det, "ClaimCodeBox");
            HLabel(ccb, "L", 68, "비밀번호", "Password", 40, Muted, FontStyle.Bold);
            // 코드 칸 옆에 '열기' — 입력줄의 보내기(엔터)로도 바로 연다
            var codeRow = HRow(ccb, "CodeRow", 132);
            var oldCc = ccb.Find("ClaimCodeInput");
            if (oldCc != null) oldCc.SetParent(codeRow, false);
            var ccIn = HInput(codeRow, "ClaimCodeInput", 132, "비밀번호 4자를 넣어 주세요", "Enter the 4-character password", false, R0926HuntApi.CodeLen);
            Ensure<LayoutElement>(ccIn.gameObject).flexibleWidth = 1;
            var ccOk = HButton(codeRow, "CodeOk", 132, HuntGold, "열기", "Open", 46, HuntDark, FontStyle.Bold, out _);
            var ccle = Ensure<LayoutElement>(ccOk.gameObject); ccle.preferredWidth = 220; ccle.flexibleWidth = 0;
            S("claimCodeInput", ccIn); S("claimCodeButton", ccOk); S("claimCodeBox", ccb.gameObject);
            ccb.gameObject.SetActive(false);   // 근접 확인이 켠다
            S("dInfo", HLabel(det, "Info", 0, "", null, 42, Soft, FontStyle.Normal));
            // 찾은 사람 (10-27 대표님) — 프로필 사진·아이디를 찾은 순서대로. 게임 정보 바로 아래 (참가 전엔 앱이 '참가하기' 아래로 옮긴다)
            var fd = HList(det, "Finders");
            fd.SetSiblingIndex(det.Find("Info").GetSiblingIndex() + 1);
            var fdl = fd.GetComponent<VerticalLayoutGroup>();
            fdl.padding = new RectOffset(36, 36, 20, 16); fdl.spacing = 4;
            Img(fd.gameObject, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 40f).raycastTarget = false;
            var fh = HRow(fd, "Head", 76);
            var fht = HLabel(fh, "Title", 76, "찾은 사람", null, 44, Ink, FontStyle.Bold);
            Ensure<LayoutElement>(fht.gameObject).flexibleWidth = 1;
            var fhs = HLabel(fh, "Stat", 76, "", null, 36, Muted, FontStyle.Normal);
            fhs.alignment = TextAnchor.MiddleRight;
            var frows = HList(fd, "Rows");
            frows.GetComponent<VerticalLayoutGroup>().spacing = 4;
            var fe = HLabel(fd, "Empty", 84, "아직 찾은 사람이 없어요", null, 38, Muted, FontStyle.Normal);
            var fm = HButton(fd, "More", 96, new Color(1, 1, 1, 0f), "더 보기", null, 40, HuntGold, FontStyle.Bold, out var fmt);
            S("findersBox", fd.gameObject); S("findersHead", fht); S("findersStat", fhs); S("findersList", frows);
            S("findersEmpty", fe); S("findersMore", fm); S("findersMoreText", fmt);
            // 상품 사진 (11-06) — 주최자·찾은 사람은 사진(누르면 크게 보고 저장), 다른 사람은 자물쇠와 '보물을 찾으면 열려요'
            var dpp = HButton(det, "PrizePhoto", 236, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.10f), "", null, 46, Ink, FontStyle.Bold, out var dppText);
            dppText.alignment = TextAnchor.MiddleLeft;
            RT(dppText.gameObject).offsetMin = new Vector2(236, 0); RT(dppText.gameObject).offsetMax = new Vector2(-36, 0);
            var dppThumb = PhotoFill(dpp.transform, "Thumb", out var dppRaw);
            SetRect(RT(dppThumb), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(184, 184));
            dppRaw.enabled = false;
            var dppLock = FindOrCreate(dppThumb.transform, "Lock");
            SetRect(RT(dppLock), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(84, 84));
            var dli = Img(dppLock, Spr("r0926_lock"), HuntGold, Image.Type.Simple); dli.raycastTarget = false; dli.preserveAspect = true;
            dppLock.transform.SetAsLastSibling();
            dpp.transform.SetSiblingIndex(det.Find("Info").GetSiblingIndex() + 1);   // 게임 정보 · 상품 사진 · 찾은 사람
            dpp.gameObject.SetActive(false);   // 상품 사진이 있는 게임만 (R0926HuntCard)
            S("dPrizePhoto", dpp); S("dPrizePhotoThumb", dppRaw); S("dPrizePhotoLock", dppLock); S("dPrizePhotoText", dppText);
            S("joinButton", HButton(det, "Join", 144, HuntGold, "참가하기", "Join", 50, HuntDark, FontStyle.Bold, out _));
            // 공유하기 — 주최자는 늘, 다른 사람은 '모두' 게임만 (10-26 대표님 — 링크로 널리)
            var shareB = HButton(det, "Share", 124, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), "공유하기", "Share this hunt", 44, HuntGold, FontStyle.Bold, out _);
            shareB.transform.SetSiblingIndex(det.Find("Join").GetSiblingIndex() + 1);
            S("shareButton", shareB);
            S("profileButton", HButton(det, "Profile", 124, new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.16f), "주최자 프로필에서 별점 남기기", "Rate on the host's profile", 44, HuntGold, FontStyle.Bold, out _));
            S("leaveButton", HButton(det, "Leave", 124, new Color(1, 1, 1, 0.08f), "나가기", "Leave", 44, Soft, FontStyle.Bold, out _));
            S("giveupButton", HButton(det, "GiveUp", 124, new Color(1, 1, 1, 0.08f), "못 찾았어요", "Couldn't find it", 44, Soft, FontStyle.Bold, out _));
            // 주최자 늘리기 — '1시간 연장하기 · 1일 연장하기' 한 줄, 누르면 남은 시간이 바로 바뀐다 (10-14 대표님)
            var exRow = HRow(det, "ExtendRow", 124);
            var oldEx = det.Find("Extend");
            if (oldEx != null) oldEx.SetParent(exRow, false);
            exRow.SetSiblingIndex(det.Find("GiveUp").GetSiblingIndex() + 1);
            var exH = HButton(exRow, "Extend", 124, new Color(1, 1, 1, 0.08f), "1시간 연장하기", "Extend 1 hour", 44, Soft, FontStyle.Bold, out _);
            var exD = HButton(exRow, "ExtendDay", 124, new Color(1, 1, 1, 0.08f), "1일 연장하기", "Extend 1 day", 44, Soft, FontStyle.Bold, out _);
            foreach (var eb in new[] { exH, exD }) { var le = Ensure<LayoutElement>(eb.gameObject); le.preferredWidth = 0; le.flexibleWidth = 1; }
            S("extendRow", exRow.gameObject); S("extendButton", exH); S("extendDayButton", exD);
            S("endButton", HButton(det, "End", 124, new Color(1f, 0.42f, 0.42f, 0.14f), "게임 끝내기", "End the game", 44, new Color(1f, 0.55f, 0.55f, 1f), FontStyle.Bold, out _));
            S("revealButton", HButton(det, "Reveal", 124, new Color(1, 1, 1, 0.08f), "보물 위치 공개", "Reveal the location", 44, Soft, FontStyle.Bold, out _));
            var mb = HList(det, "MsgBox");
            HLabel(mb, "L", 68, "참가자·주최자에게 한마디", "Message the players and host", 40, Muted, FontStyle.Bold);
            var mIn = HInput(mb, "MsgInput", 176, "예: 상품 받으러 갈게요!", "e.g. I'll come get the prize!", true, 300);
            S("msgInput", mIn);
            S("msgSend", HButton(mb, "Send", 124, Pink, "보내기", "Send", 46, Ink, FontStyle.Bold, out _));
            S("msgBox", mb.gameObject);
            S("feedHead", HLabel(det, "FeedHead", 80, "소식", "Updates", 44, Muted, FontStyle.Bold));
            S("feedList", HList(det, "Feed"));

            // ── 알림 (카드 아래쪽 알약) ──
            var toast = FindOrCreate(card.transform, "Toast0926");
            toast.transform.SetAsLastSibling();
            SetRect(RT(toast), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 48), new Vector2(-UP * 2, 132));
            Img(toast, Spr("r0926_pill"), new Color(0.05f, 0.06f, 0.07f, 0.96f), Image.Type.Sliced, 64f / 60f).raycastTarget = false;
            var tt = FindOrCreate(toast.transform, "Text");
            Stretch(RT(tt)); RT(tt).offsetMin = new Vector2(40, 0); RT(tt).offsetMax = new Vector2(-40, 0);
            var toastText = Txt(tt, "", 42, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            toastText.horizontalOverflow = HorizontalWrapMode.Wrap;
            toast.SetActive(false);
            S("toast", toastText);
            var mirror = page.GetComponentInChildren<UploadInputMirror>(true);
            S("inputMirror", mirror);   // 한마디·코드 칸 — 입력줄의 보내기(엔터)로 바로 보낸다
            HuntReviewCard(root, so, log);   // 숨기기 전 확인 카드 · 숨긴 뒤 참가 코드·공유하기 (Redesign0926ApplyHuntReview)
            so.ApplyModifiedPropertiesWithoutUndo();

            hubView.SetActive(true); formView.SetActive(false); rulesView.SetActive(false); detView.SetActive(false);
            foreach (var pageView in new[] { hubView, formView, rulesView, detView })
            {
                var vrt = RT(pageView);
                vrt.anchoredPosition = Vector2.zero;
                var vg = pageView.GetComponent<CanvasGroup>();
                if (vg != null) { vg.alpha = 1f; vg.blocksRaycasts = true; }
            }
            linkGroup.alpha = 1f; linkGroup.blocksRaycasts = true;

            // 창 안의 아래 쪽 (12-03 — docs/claude/unity-app.md 「창 안의 아래 쪽」)
            var sp = Ensure<R0926SubPages>(body);
            var spo = new SerializedObject(sp);
            spo.FindProperty("home").objectReferenceValue = RT(hubView);
            SetArray(spo.FindProperty("pages"), new Object[] { RT(formView), RT(rulesView), RT(detView) });
            SetArray(spo.FindProperty("homeOnly"), new Object[] { linkGroup });
            spo.ApplyModifiedPropertiesWithoutUndo();
            var hso2 = new SerializedObject(hc);
            hso2.FindProperty("pages").objectReferenceValue = sp;
            hso2.ApplyModifiedPropertiesWithoutUndo();

            // 키보드 위 입력줄 — 이 카드의 입력칸도 같은 줄로 (입력줄은 칸 목록이 비었을 때만 스스로 모은다)
            if (mirror != null)
            {
                var mso = new SerializedObject(mirror);
                var src = mso.FindProperty("sourceInputs");
                var have = new HashSet<Object>();
                for (int i = 0; i < src.arraySize; i++) have.Add(src.GetArrayElementAtIndex(i).objectReferenceValue);
                foreach (var f in new[] { tIn, hIn, cIn, qIn, pIn, jci, ccIn, mIn, crIn })
                {
                    if (have.Contains(f)) continue;
                    src.arraySize++;
                    src.GetArrayElementAtIndex(src.arraySize - 1).objectReferenceValue = f;
                }
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
            else log.Add("보물찾기: 키보드 입력줄 없음");

            // 보물찾기 알림을 누르면 이 카드의 그 게임으로 — 캔버스에 두어 추가 창이 닫혀 있어도 받는다
            var push = Ensure<R0926HuntPush>(root.gameObject);
            var pso = new SerializedObject(push);
            var plus = Find(root, "PlusButton");
            if (plus == null) log.Add("보물찾기 알림: 추가 버튼 없음");
            pso.FindProperty("plusButton").objectReferenceValue = plus != null ? plus.GetComponent<Button>() : null;
            pso.FindProperty("uploadPage").objectReferenceValue = page;
            pso.FindProperty("swipe").objectReferenceValue = swipe;
            pso.FindProperty("card").objectReferenceValue = hc;
            pso.ApplyModifiedPropertiesWithoutUndo();

            // 도크 '보물찾기' 칸 (11-09) — 누르면 추가 창을 이 카드 한 장으로 · 왼쪽 위 NEW 7일
            var huntBtn = Find(root, "Hunt_Button0926");
            var huntB = huntBtn != null ? huntBtn.GetComponent<Button>() : null;
            if (huntB != null)
            {
                var hd = Ensure<R0926HuntDock>(huntBtn);
                var hso = new SerializedObject(hd);
                var xUp = Find(page.transform, "XButton_Upload");
                var fresh = huntBtn.transform.Find("New0926");
                hso.FindProperty("plusButton").objectReferenceValue = plus != null ? plus.GetComponent<Button>() : null;
                hso.FindProperty("uploadPage").objectReferenceValue = page;
                hso.FindProperty("swipe").objectReferenceValue = swipe;
                hso.FindProperty("closeX").objectReferenceValue = xUp != null ? RT(xUp) : null;
                hso.FindProperty("newBadge").objectReferenceValue = fresh != null ? fresh.gameObject : null;
                hso.FindProperty("addSlot").floatValue = SlotAdd;
                hso.FindProperty("huntSlot").floatValue = SlotHunt;
                hso.ApplyModifiedPropertiesWithoutUndo();
                ResetListeners(huntB);
                UnityEditor.Events.UnityEventTools.AddPersistentListener(huntB.onClick, hd.Open);
                EditorUtility.SetDirty(huntB);
                if (xUp == null || fresh == null) log.Add("보물찾기 칸: 닫기 X 또는 NEW 배지 없음");
            }
            else log.Add("보물찾기 칸: 도크 버튼 없음");
            log.Add("hunt card ok");
        }

        // ── 부품 ────────────────────────────────────────────
        private static Transform HuntScroll(Transform parent, string name, out GameObject view, out ScrollRect sr)
        {
            view = FindOrCreate(parent, name);
            Stretch(RT(view));
            sr = Ensure<ScrollRect>(view);
            sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 30;
            var vp = FindOrCreate(view.transform, "Viewport");
            Stretch(RT(vp));
            Ensure<RectMask2D>(vp);
            Img(vp, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var content = FindOrCreate(vp.transform, "Content");
            SetRect(RT(content), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            var vl = Ensure<VerticalLayoutGroup>(content);
            vl.padding = new RectOffset((int)UP, (int)UP, 8, 200); vl.spacing = 22;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(content).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = RT(vp); sr.content = RT(content);
            return content.transform;
        }

        // 보물찾기 글자의 일본어·중국어·스페인어 — 영어 글자로 찾는다 (10-21 — 그전엔 세 언어 모두 영어가 떴다)
        private static readonly Dictionary<string, string[]> HuntJaZhEs = new Dictionary<string, string[]>
        {
            ["Hide a treasure right here\n<size=40>Placed where you stand · host rules first</size>"] = new[] { "ここに宝を隠す\n<size=40>今立っている場所に · はじめに主催ルールを確認</size>", "在这里藏宝\n<size=40>就藏在你站的位置 · 先看主办规则</size>", "Esconde un tesoro aquí\n<size=40>Donde estás ahora · primero, las normas</size>" },
            ["Host rules  ›"] = new[] { "主催ルールを見る  ›", "查看主办规则  ›", "Normas para organizar  ›" },
            // 창 안의 아래 쪽 머리 줄 (12-03)
            ["Hide a treasure here"] = new[] { "この場所に宝を隠す", "在此处藏宝", "Esconder un tesoro aquí" },
            ["Host rules"] = new[] { "主催ルール", "主办规则", "Normas para organizar" },
            ["Hunt details"] = new[] { "宝探しの詳細", "寻宝详情", "Detalles de la búsqueda" },
            ["Join with a 6-character code"] = new[] { "6桁の参加コードで参加", "用 6 位参加代码参加", "Únete con un código de 6 caracteres" },
            ["Join"] = new[] { "参加", "参加", "Unirse" },
            ["My games"] = new[] { "自分のゲーム", "我的游戏", "Mis juegos" },
            ["Log in to hide and find treasures"] = new[] { "ログインすると宝を隠したり探したりできます", "登录后即可藏宝和寻宝", "Inicia sesión para esconder y buscar tesoros" },
            ["Log in"] = new[] { "ログイン", "登录", "Iniciar sesión" },
            ["Treasure hunts are off — turn them on in List ▸ Settings"] = new[] { "宝探しはオフになっています — 一覧 ▸ 設定でオンにできます", "寻宝已关闭 — 可在 列表 ▸ 设置 中开启", "Las búsquedas están desactivadas — actívalas en Lista ▸ Ajustes" },
            ["‹  Back"] = new[] { "‹  戻る", "‹  返回", "‹  Volver" },
            ["Title"] = new[] { "タイトル", "标题", "Título" },
            ["e.g. Autumn treasure at City Hall"] = new[] { "例：市役所前の秋の宝", "例：市政厅前的秋日宝藏", "p. ej. Tesoro de otoño en el ayuntamiento" },
            ["Hint (optional)"] = new[] { "ヒント（任意）", "提示（选填）", "Pista (opcional)" },
            ["Treasure look"] = new[] { "宝の見た目", "宝藏外观", "Aspecto del tesoro" },
            ["A hint for the finders"] = new[] { "探す人へのヒント", "给寻宝者的提示", "Una pista para quienes buscan" },
            ["How to win"] = new[] { "見つけ方", "寻宝方式", "Cómo se gana" },
            ["Password (4 characters) — the answer to enter at the treasure"] = new[] { "パスワード（4文字）— 宝の前で入力する答え", "密码（4 个字符）— 在宝藏前输入的答案", "Contraseña (4 caracteres): la respuesta que se introduce en el tesoro" },
            ["e.g. 1234"] = new[] { "例：1234", "例：1234", "p. ej. 1234" },
            ["Password hint (optional)"] = new[] { "パスワードのヒント（任意）", "密码提示（选填）", "Pista de la contraseña (opcional)" },
            ["e.g. The four digits under the shop sign"] = new[] { "例：お店の看板の下にある数字4桁", "例：店铺招牌下方的四位数字", "p. ej. Los cuatro dígitos bajo el letrero de la tienda" },
            ["Winners"] = new[] { "当選人数", "中奖人数", "Ganadores" },
            ["Max players — closes when full"] = new[] { "参加人数 — 埋まると締め切り", "参加人数 — 满员即截止", "Máx. de jugadores — se cierra al llenarse" },
            ["Prize (optional)"] = new[] { "賞品（任意）", "奖品（选填）", "Premio (opcional)" },
            ["e.g. Coffee coupon"] = new[] { "例：コーヒーのクーポン", "例：咖啡券", "p. ej. Cupón de café" },
            ["Visible within — get this close to see it"] = new[] { "見える距離 — ここまで近づくと宝が見えます", "可见距离 — 走到这个范围内才能看到宝藏", "Visible a — acércate hasta aquí para verlo" },
            ["Who can join (distance)"] = new[] { "参加範囲（距離）", "参加范围（距离）", "Quién puede unirse (distancia)" },
            ["Open to"] = new[] { "参加できる人", "参加对象", "Abierto a" },
            ["Starts"] = new[] { "開始", "开始", "Empieza" },
            ["Duration"] = new[] { "開催時間", "进行时间", "Duración" },
            ["Hide the treasure here"] = new[] { "ここに宝を隠す", "在这里藏宝", "Esconder el tesoro aquí" },
            ["Agree and hide a treasure"] = new[] { "同意して宝を隠す", "同意并藏宝", "Aceptar y esconder un tesoro" },
            ["‹  Treasure hunt"] = new[] { "‹  宝探し", "‹  寻宝", "‹  Búsqueda del tesoro" },
            ["Password"] = new[] { "パスワード", "密码", "Contraseña" },
            ["Enter the 4-character password"] = new[] { "4文字のパスワードを入力してください", "请输入 4 个字符的密码", "Introduce la contraseña de 4 caracteres" },
            ["Open"] = new[] { "開ける", "打开", "Abrir" },
            ["Rate on the host's profile"] = new[] { "主催者のプロフィールで評価する", "在主办者资料中评分", "Valora en el perfil del organizador" },
            ["Leave"] = new[] { "退出する", "退出", "Salir" },
            ["Couldn't find it"] = new[] { "見つけられなかった", "没找到", "No lo encontré" },
            ["Extend 1 hour"] = new[] { "1時間延長", "延长 1 小时", "Ampliar 1 hora" },
            ["Extend 1 day"] = new[] { "1日延長", "延长 1 天", "Ampliar 1 día" },
            ["End the game"] = new[] { "ゲームを終了", "结束游戏", "Terminar el juego" },
            ["Reveal the location"] = new[] { "宝の位置を公開", "公开宝藏位置", "Revelar la ubicación" },
            ["Message the players and host"] = new[] { "参加者・主催者にひとこと", "给参加者和主办者留言", "Mensaje a jugadores y organizador" },
            ["e.g. I'll come get the prize!"] = new[] { "例：賞品を受け取りに行きます！", "例：我会去领奖品！", "p. ej. ¡Voy a por el premio!" },
            ["Send"] = new[] { "送信", "发送", "Enviar" },
            ["Updates"] = new[] { "お知らせ", "动态", "Novedades" },
            ["Hosting record"] = new[] { "主催記録", "主办记录", "Historial como organizador" },
            ["Player ratings"] = new[] { "参加者の評価", "参加者评分", "Valoraciones de jugadores" },
            ["One-line review (optional)"] = new[] { "ひとことレビュー（任意）", "一句话评价（选填）", "Reseña breve (opcional)" },
            ["Only players who found it or got within 1km can rate · The host can't see who wrote it"] = new[] { "宝を見つけたか、ゲーム中に1km以内まで近づいた参加者だけが評価できます · 書いた人は主催者に表示されません", "只有找到宝藏或游戏中到过 1km 范围内的参加者才能评分 · 主办者看不到是谁写的", "Solo pueden valorar quienes lo encontraron o se acercaron a menos de 1 km · Quien organiza no ve quién lo escribió" },
            ["Player reviews"] = new[] { "参加者のレビュー", "参加者评价", "Reseñas de jugadores" },
            ["You can report only if you played this host's games · Blocking hides their hunts from your list and alerts"] = new[] { "この人のゲームに参加したことがある場合のみ通報できます · ブロックするとこの人のゲームが一覧・通知から消えます", "只有参加过此人的游戏才能举报 · 屏蔽后此人的游戏将从列表和通知中消失", "Solo puedes denunciar si jugaste a sus juegos · Al bloquear, sus búsquedas desaparecen de tu lista y avisos" },
            ["Cancel"] = new[] { "キャンセル", "取消", "Cancelar" },
            // 숨기기 확인 카드 · 공유하기 (10-26)
            ["Edit"] = new[] { "修正する", "修改", "Editar" },
            ["OK"] = new[] { "OK", "确定", "Aceptar" },
            ["Share"] = new[] { "共有する", "分享", "Compartir" },
            ["Join code"] = new[] { "参加コード", "参加代码", "Código para unirse" },
            ["Share this hunt"] = new[] { "この宝探しを共有", "分享这个寻宝", "Compartir esta búsqueda" },
            // 3D 캐릭터 생성 (11-13)
            ["Make a 3D character"] = new[] { "3Dキャラを作る", "生成 3D 角色", "Crear personaje 3D" },
            ["Your request — e.g. yellow cat, red hat"] = new[] { "リクエスト — 例）黄色い猫、赤い帽子", "要求 — 例：黄色的猫、红帽子", "Tu petición — p. ej. gato amarillo, gorro rojo" },
            ["Make"] = new[] { "作る", "生成", "Crear" },
            // 상품 사진 (11-06)
            ["Remove"] = new[] { "外す", "移除", "Quitar" },
            ["Coupon or QR code screenshot — only finders and you can see it"] = new[] { "クーポンやQRコードのキャプチャなど — 見つけた人とあなただけが見られます", "优惠券或二维码截图等 — 仅找到的人和你可见", "Captura de cupón o código QR — solo tú y quien lo encuentre pueden verla" },
        };

        private static void HLoc(GameObject g, string ko, string en)
        {
            if (!HuntJaZhEs.TryGetValue(en, out var t)) { Debug.LogWarning("[Redesign0926] 보물찾기 번역 없음: " + en); t = new[] { en, en, en }; }
            Loc(g, ko, en, t[0], t[1], t[2]);
        }

        // 보물 모양 미리보기 — AR 보물 프리팹을 화면 밖 무대에서 찍어 이 칸에 띄운다 (R0926HuntShapePreview)
        private static R0926HuntShapePreview HuntShapePreview(Transform parent, List<string> log)
        {
            var g = FindOrCreate(parent, "ShapePreview");
            Ensure<LayoutElement>(g).preferredHeight = 540;
            Img(g, Spr("r0926_pill"), HuntStage, Image.Type.Sliced, 64f / 46f).raycastTarget = false;
            Ensure<Mask>(g).showMaskGraphic = true;   // 둥근 모서리 안으로
            var v = FindOrCreate(g.transform, "View");
            Stretch(RT(v));
            var raw = Ensure<RawImage>(v);
            raw.raycastTarget = false;
            raw.enabled = false;   // 처음 찍기 전엔 무대색만
            var pv = Ensure<R0926HuntShapePreview>(g);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TreasurePrefabPath);
            if (prefab == null) log.Add("보물찾기: 미리보기 — 보물 프리팹 없음");
            var pso = new SerializedObject(pv);
            pso.FindProperty("treasurePrefab").objectReferenceValue = prefab;
            pso.FindProperty("view").objectReferenceValue = raw;
            pso.FindProperty("background").colorValue = HuntStage;
            var sample = AssetDatabase.LoadAssetAtPath<TextAsset>(HuntSampleModelPath);
            if (sample == null) log.Add("보물찾기: 미리보기 — 견본 3D 모델 없음");
            pso.FindProperty("sampleModel").objectReferenceValue = sample;
            pso.ApplyModifiedPropertiesWithoutUndo();
            return pv;
        }

        // 사진 칸 — 둥근 칸을 꽉 채우고 넘치는 쪽은 자른다 (RawImage + AspectRatioFitter 바깥 맞춤 — 비율은 앱이 사진에 맞춰 넣는다)
        private static GameObject PhotoFill(Transform parent, string name, out RawImage raw)
        {
            var g = FindOrCreate(parent, name);
            Img(g, Spr("r0926_pill"), InputBg, Image.Type.Sliced, 64f / 32f).raycastTarget = false;
            Ensure<Mask>(g).showMaskGraphic = true;
            var v = FindOrCreate(g.transform, "Photo");
            var rt = RT(v);
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            raw = Ensure<RawImage>(v);
            raw.raycastTarget = false;
            var f = Ensure<AspectRatioFitter>(v);
            f.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            f.aspectRatio = 1f;
            return g;
        }

        private static Text HLabel(Transform parent, string name, float h, string ko, string en, float size, Color c, FontStyle st)
        {
            var g = FindOrCreate(parent, name);
            var le = Ensure<LayoutElement>(g);
            le.preferredHeight = h > 0 ? h : -1; le.minHeight = h > 0 ? h : 44;
            var t = Txt(g, ko, size, c, TextAnchor.MiddleLeft, st);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.1f;
            if (en != null) HLoc(g, ko, en);
            return t;
        }

        private const float HuntHeadH = 112f;   // 아래 쪽 머리 줄 높이 — 설정 › 개인정보처리방침의 머리 줄(PrivacyTopH)과 같은 모양
        private const float HuntLinkW = 560f;   // 제목 줄 오른쪽 '주최수칙 보기' 칸 폭

        /// <summary>
        /// 아래 쪽 맨 위 '‹ 쪽 이름' 줄 (12-03) — 누르면(또는 안드로이드 뒤로) 처음 화면으로. 글은 위로 굴러가도 이 줄은 남는다(Viewport 를 줄 높이만큼 내림).
        /// 예전 가운데 '‹ 돌아가기' 알약 줄(BackRow)은 지운다.
        /// </summary>
        private static Button HuntHead(GameObject view, string ko, string en)
        {
            if (!HuntJaZhEs.TryGetValue(en, out var t)) { Debug.LogWarning("[Redesign0926] 보물찾기 번역 없음: " + en); t = new[] { en, en, en }; }
            return SubHead(view, new[] { ko, en, t[0], t[1], t[2] });
        }

        /// <summary>창 안의 아래 쪽 머리 줄 '‹ 쪽 이름' — 보물찾기 밖의 창도 같은 모양 (프로필 편집 › 차단한 친구 · 12-03). words: ko · en · ja · zh · es</summary>
        private static Button SubHead(GameObject view, string[] words)
        {
            var vp = view.transform.Find("Viewport");
            if (vp != null) RT(vp.gameObject).offsetMax = new Vector2(0, -HuntHeadH);
            var content = vp != null ? vp.Find("Content") : null;
            var oldBack = content != null ? content.Find("BackRow") : null;
            if (oldBack != null) Object.DestroyImmediate(oldBack.gameObject);
            var head = FindOrCreate(view.transform, "Head0926");
            head.transform.SetAsLastSibling();
            SetRect(RT(head), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, HuntHeadH));
            Img(head, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var b = Ensure<Button>(head);
            b.transition = Selectable.Transition.None;
            Ensure<ClickButtonOnBack>(head);
            var icon = FindOrCreate(head.transform, "Icon0926");
            SetRect(RT(icon), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(UP - 20, 0), new Vector2(72, 72));
            Img(icon, Spr("r0926_i_back"), Ink, Image.Type.Simple).raycastTarget = false;
            var title = FindOrCreate(head.transform, "Title");
            SetRect(RT(title), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(UP + 64, 0), new Vector2(-(UP * 2 + 64), HuntHeadH));
            OneLine(Txt(title, words[0], 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold), 32).raycastTarget = false;
            Loc(title, words[0], words[1], words[2], words[3], words[4]);
            var line = FindOrCreate(head.transform, "Line");
            SetRect(RT(line), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(-UP * 2, 2));
            Img(line, null, new Color(1, 1, 1, 0.07f), Image.Type.Simple).raycastTarget = false;
            EditorUtility.SetDirty(head);
            return b;
        }

        /// <summary>'참여한 보물찾기 / 주최한 보물찾기' 두 칸 고르기 줄 — 장소 추가 카드의 '장소 / 3D모델' 줄(UploadSeg)과 같은 모양. 칠하기는 R0926HuntCard.PaintMine</summary>
        private static GameObject HuntMineSeg(Transform hub, out Button[] tabs, out Image[] pills, out Text[] labels)
        {
            var seg = FindOrCreate(hub, "MineSeg0926");
            Ensure<LayoutElement>(seg).preferredHeight = 96;
            Img(seg, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / 48f).raycastTarget = false;
            tabs = new Button[2]; pills = new Image[2]; labels = new Text[2];
            var words = new[]
            {
                new[] { "참여한 보물찾기", "Joined hunts", "参加した宝探し", "参加过的寻宝", "Participé" },
                new[] { "주최한 보물찾기", "Hosted hunts", "主催した宝探し", "主办过的寻宝", "Organicé" },
            };
            for (int i = 0; i < 2; i++)
            {
                var tab = FindOrCreate(seg.transform, "Tab" + i);
                var trt = RT(tab);
                trt.anchorMin = new Vector2(i / 2f, 0); trt.anchorMax = new Vector2((i + 1) / 2f, 1); trt.pivot = new Vector2(0.5f, 0.5f);
                trt.offsetMin = new Vector2(6, 6); trt.offsetMax = new Vector2(-6, -6);
                var img = Img(tab, Spr("r0926_pill"), new Color(1, 1, 1, i == 0 ? 0.14f : 0f), Image.Type.Sliced, 64f / 42f);
                img.raycastTarget = true;
                var l = FindOrCreate(tab.transform, "Label0926");
                Stretch(RT(l));
                var t = OneLine(Txt(l, words[i][0], 44, i == 0 ? Ink : Muted, TextAnchor.MiddleCenter, FontStyle.Bold), 30);
                t.raycastTarget = false;
                Loc(l, words[i][0], words[i][1], words[i][2], words[i][3], words[i][4]);
                var b = Ensure<Button>(tab);
                b.transition = Selectable.Transition.None; b.targetGraphic = img;
                Ensure<UITouchForwarder>(tab);
                tabs[i] = b; pills[i] = img; labels[i] = t;
            }
            seg.SetActive(false);   // 로그인해 목록을 받은 뒤 R0926HuntCard 가 켠다
            return seg;
        }

        private static RectTransform HList(Transform parent, string name)
        {
            var g = FindOrCreate(parent, name);
            var vl = Ensure<VerticalLayoutGroup>(g);
            vl.padding = new RectOffset(0, 0, 0, 0); vl.spacing = 14;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            return RT(g);
        }

        private static Transform HRow(Transform parent, string name, float h)
        {
            var g = FindOrCreate(parent, name);
            Ensure<LayoutElement>(g).preferredHeight = h;
            var hl = Ensure<HorizontalLayoutGroup>(g);
            hl.spacing = 16; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            return g.transform;
        }

        private static RectTransform HChips(Transform parent, string name)
        {
            var g = FindOrCreate(parent, name);
            var gl = Ensure<GridLayoutGroup>(g);
            gl.cellSize = new Vector2(212, 108); gl.spacing = new Vector2(14, 14);
            gl.startAxis = GridLayoutGroup.Axis.Horizontal; gl.childAlignment = TextAnchor.UpperLeft;
            gl.constraint = GridLayoutGroup.Constraint.Flexible;
            return RT(g);
        }

        private static Button HButton(Transform parent, string name, float h, Color bg, string ko, string en, float size, Color fg, FontStyle st, out Text label)
        {
            var g = FindOrCreate(parent, name);
            Ensure<LayoutElement>(g).preferredHeight = h;
            var img = Img(g, Spr("r0926_pill"), bg, Image.Type.Sliced, 64f / Mathf.Min(70f, h / 2f));
            img.raycastTarget = true;
            var b = Ensure<Button>(g);
            b.transition = Selectable.Transition.ColorTint; b.targetGraphic = img;
            var lg = FindOrCreate(g.transform, "Label");
            Stretch(RT(lg));
            label = Txt(lg, ko, size, fg, TextAnchor.MiddleCenter, st);
            label.horizontalOverflow = HorizontalWrapMode.Wrap; label.supportRichText = true; label.lineSpacing = 1.05f;
            if (en != null) HLoc(lg, ko, en);
            return b;
        }

        private static InputField HInput(Transform parent, string name, float h, string phKo, string phEn, bool multi, int limit)
        {
            var g = FindOrCreate(parent, name);
            Ensure<LayoutElement>(g).preferredHeight = h;
            var img = Img(g, Spr("r0926_pill"), InputBg, Image.Type.Sliced, 64f / Mathf.Min(48f, h / 2f));
            img.raycastTarget = true;
            var f = Ensure<InputField>(g);
            TextAnchor a = multi ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
            var tg = FindOrCreate(g.transform, "Text");
            Stretch(RT(tg)); RT(tg).offsetMin = new Vector2(36, 16); RT(tg).offsetMax = new Vector2(-36, -16);
            var t = Txt(tg, null, 46, Ink, a, FontStyle.Normal);
            t.supportRichText = false;
            t.horizontalOverflow = multi ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Truncate;
            var pg = FindOrCreate(g.transform, "Placeholder");
            Stretch(RT(pg)); RT(pg).offsetMin = new Vector2(36, 16); RT(pg).offsetMax = new Vector2(-36, -16);
            var p = Txt(pg, phKo, 42, Muted, a, FontStyle.Normal);
            p.horizontalOverflow = HorizontalWrapMode.Wrap;
            HLoc(pg, phKo, phEn);
            f.textComponent = t; f.placeholder = p;
            f.lineType = multi ? InputField.LineType.MultiLineNewline : InputField.LineType.SingleLine;
            f.characterLimit = limit;
            f.targetGraphic = img;
            f.transition = Selectable.Transition.None;
            EditorUtility.SetDirty(f);
            return f;
        }

        // 한 줄 글 — 길면 칸에 맞게 줄어든다 (넘쳐서 옆 글자와 겹치지 않게)
        private static Text OneLine(Text t, int min)
        {
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            t.resizeTextForBestFit = true; t.resizeTextMinSize = min; t.resizeTextMaxSize = t.fontSize;
            EditorUtility.SetDirty(t);
            return t;
        }

        private static GameObject HuntRowTemplate(Transform tpl)
        {
            var row = FindOrCreate(tpl, "Row");
            Ensure<LayoutElement>(row).preferredHeight = 168;
            var img = Img(row, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 46f);
            img.raycastTarget = true;
            var b = Ensure<Button>(row); b.transition = Selectable.Transition.ColorTint; b.targetGraphic = img;
            var dot = FindOrCreate(row.transform, "Dot");
            SetRect(RT(dot), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(54, 0), new Vector2(30, 30));
            Img(dot, Spr("r0926_circle"), HuntGold, Image.Type.Simple).raycastTarget = false;
            var title = FindOrCreate(row.transform, "Title");
            SetRect(RT(title), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(96, 2), new Vector2(-96 - 250, 66));
            OneLine(Txt(title, "", 50, Ink, TextAnchor.LowerLeft, FontStyle.Bold), 36);
            var lk = FindOrCreate(row.transform, "Lock");
            SetRect(RT(lk), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(96, 26), new Vector2(38, 38));
            Img(lk, Spr("r0926_lock"), HuntGold, Image.Type.Simple).raycastTarget = false;
            lk.SetActive(false);
            var sub = FindOrCreate(row.transform, "Sub");
            SetRect(RT(sub), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(96, -6), new Vector2(-96 - 250, 54));
            OneLine(Txt(sub, "", 40, Soft, TextAnchor.UpperLeft, FontStyle.Normal), 30);
            var badge = FindOrCreate(row.transform, "Badge");
            SetRect(RT(badge), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-40, 0), new Vector2(210, 80));
            Txt(badge, "", 42, HuntGold, TextAnchor.MiddleRight, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            return row;
        }

        private static GameObject HuntChipTemplate(Transform tpl)
        {
            var c = FindOrCreate(tpl, "Chip");
            var img = Img(c, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / 50f);
            img.raycastTarget = true;
            var b = Ensure<Button>(c); b.transition = Selectable.Transition.None; b.targetGraphic = img;
            var l = FindOrCreate(c.transform, "Label");
            SetRect(RT(l), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-20, 60));
            OneLine(Txt(l, "", 40, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 26);
            return c;
        }

        private static GameObject HuntRuleTemplate(Transform tpl)
        {
            var r = FindOrCreate(tpl, "Rule");
            Img(r, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 40f).raycastTarget = false;
            var vl = Ensure<VerticalLayoutGroup>(r);
            vl.padding = new RectOffset(112, 32, 22, 22); vl.spacing = 6;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            var icon = FindOrCreate(r.transform, "Icon");
            Ensure<LayoutElement>(icon).ignoreLayout = true;
            SetRect(RT(icon), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -24), new Vector2(60, 60));
            Img(icon, Spr("r0926_circle"), HuntGold, Image.Type.Simple).raycastTarget = false;
            var num = FindOrCreate(icon.transform, "Num");
            Stretch(RT(num));
            Txt(num, "1", 34, HuntDark, TextAnchor.MiddleCenter, FontStyle.Bold);
            var t = FindOrCreate(r.transform, "Title");
            Txt(t, "", 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Wrap;
            var body = FindOrCreate(r.transform, "Body");
            var bt = Txt(body, "", 38, Soft, TextAnchor.UpperLeft, FontStyle.Normal);
            bt.horizontalOverflow = HorizontalWrapMode.Wrap; bt.lineSpacing = 1.1f;
            return r;
        }

        // 찾은 사람 한 줄 — 프로필 사진 · 아이디 · '나' · 몇 번째 · 찾은 때 (누르면 그 사람 프로필)
        private static GameObject HuntFinderTemplate(Transform tpl)
        {
            var r = FindOrCreate(tpl, "Finder");
            var le = Ensure<LayoutElement>(r); le.preferredHeight = 112; le.minHeight = 112;
            Img(r, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            Ensure<Button>(r).transition = Selectable.Transition.None;
            var hl = Ensure<HorizontalLayoutGroup>(r);
            hl.spacing = 24; hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            var av = BuildAvatar(r.transform, 84, false);
            Ensure<LayoutElement>(av).preferredWidth = 84;
            av.transform.Find("Face").GetComponent<Image>().raycastTarget = false;
            av.transform.Find("Live").gameObject.SetActive(false);
            var n = FindOrCreate(r.transform, "Name");
            Txt(n, "", 42, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            var me = FindOrCreate(r.transform, "Me");
            Ensure<LayoutElement>(me).preferredWidth = 76;
            var mp = FindOrCreate(me.transform, "Pill");
            SetRect(RT(mp), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 50));
            Img(mp, Spr("r0926_pill"), HuntGold, Image.Type.Sliced, 64f / 25f).raycastTarget = false;
            var mt = FindOrCreate(mp.transform, "Text");
            Stretch(RT(mt));
            Txt(mt, "나", 30, HuntDark, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            var sp = FindOrCreate(r.transform, "Space");
            Ensure<LayoutElement>(sp).flexibleWidth = 1;
            var rk = FindOrCreate(r.transform, "Rank");
            var rt = Txt(rk, "", 36, Muted, TextAnchor.MiddleRight, FontStyle.Normal);
            rt.horizontalOverflow = HorizontalWrapMode.Overflow; rt.supportRichText = true;
            return r;
        }

        private static GameObject HuntFeedTemplate(Transform tpl)
        {
            var r = FindOrCreate(tpl, "Feed");
            var le = Ensure<LayoutElement>(r); le.minHeight = 64; le.preferredHeight = -1;
            var hl = Ensure<HorizontalLayoutGroup>(r);
            hl.spacing = 20; hl.childAlignment = TextAnchor.UpperLeft;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            var t = FindOrCreate(r.transform, "Text");
            Ensure<LayoutElement>(t).flexibleWidth = 1;
            Txt(t, "", 40, Soft, TextAnchor.UpperLeft, FontStyle.Normal).horizontalOverflow = HorizontalWrapMode.Wrap;
            var tm = FindOrCreate(r.transform, "Time");
            Ensure<LayoutElement>(tm).preferredWidth = 210;
            Txt(tm, "", 32, Muted, TextAnchor.UpperRight, FontStyle.Normal).horizontalOverflow = HorizontalWrapMode.Overflow;
            return r;
        }
    }
}
