using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    // 반려동물 카드 — 성격 카드 한 장 (12-12 대표님 「종만 나오는게 아니라 성격이나 … 활동량 등에 대한 정보값」 · 「카드 자체도 디자인을 해서 보여줘야지」 ·
    // 같은 날 저녁 「QR 안보여주고 바로 성격분석해서 카드 보여주는 게 앞면에 바로 나오면 될 것 같거든? (뒷면필요x) · 입력한 정보값을 반영해서 … 적절히 대화를」).
    // 「나의 반려동물」 스크롤 맨 위 PetCard0926 — 공유 카드와 같은 남색 우주 바탕(r0926_petcard_cover) · 꺾쇠 틀 + 금빛 테두리 사진 + 발바닥 배지 ·
    // 이름 · 분홍 카드 이름 · 강아지 · 3살 · 남아 · #태그 · 「콩이의 한마디」 말풍선 · 닮은 견종 막대 · 성격 · 키우기 다섯 칸 · 이렇게 키워 주세요 · 보호자가 들려준 이야기.
    // 같은 날 오후의 앞면(사진 · 이름 · 닮은 견종 · 이야기 칸)과 뒷면(BackView0926 · 「성격 카드」 뒤집기)은 이 한 장으로 합쳐 걷어 낸다.
    // 12-12 밤 「견종까지 해서 견BTI 넣어서」 · 「다른 사람이 봤을 때도 이 화면으로 … 나도, 다른사람들도 같이」 — 웹 공유 화면과 같은 차례로:
    // 사진 · 「콩이의 견BTI는」 · 네 글자 · 유형 이름♥ · 한 줄 · 강아지 · 3살 · 남아 · 네 축 · 닮은 견종 · 우팡 성격 카드(카드 이름 · #태그 알약 · 한마디) · 찰떡 친구 · 성격 · 키우기 ….
    public static partial class Redesign0926Apply
    {
        private static readonly Color PetPink = new Color(1f, 0.361f, 0.541f, 1f);          // #FF5C8A — 닮은 견종 첫 막대
        private static readonly Color PetCardBody = new Color(0.047f, 0.063f, 0.188f, 1f);  // #0C1030 — 우주 바탕 아래 끝과 같은 색
        private static readonly Color PetCardPanel = new Color(0.090f, 0.110f, 0.282f, 1f); // #171C48
        private static readonly Color PetCardChip = new Color(0.141f, 0.169f, 0.400f, 1f);  // #242B66
        private static readonly Color PetPinkSoft = new Color(1f, 0.561f, 0.690f, 1f);      // #FF8FB0

        private struct PetCardParts
        {
            public R0926PetCard card;
            public RawImage photo;
            public Text name, facts, episode, breedTitle;
            public GameObject breedBox;
            public Object[] rows, names, pcts, fills;
        }

        private static PetCardParts PetCardFront(GameObject mCard, Transform content)
        {
            // 같은 날 오후의 앞면 칸들 · 뒷면 — 카드 한 장으로 합치며 걷어 낸다 (QR 칸 Sticker0926 은 감춰 둔다)
            foreach (var n in new[] { "PhotoWrap0926", "Name0926", "Facts0926", "Breeds0926", "EpisodeBox0926" })
            {
                var old = content.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var oldBack = mCard.transform.Find("BackView0926");
            if (oldBack != null) Object.DestroyImmediate(oldBack.gameObject);

            var pc = FindOrCreate(content, "PetCard0926");
            pc.transform.SetSiblingIndex(0);
            var pcard = Ensure<R0926PetCard>(pc);
            Img(pc, Spr("r0926_pill"), PetCardBody, Image.Type.Sliced, 64f / 48f).raycastTarget = false;
            Ensure<Mask>(pc).showMaskGraphic = true;
            Ensure<R0926KeepSolid>(pc);   // 물방울 모드에서도 카드는 제 색 그대로
            var vl = Ensure<VerticalLayoutGroup>(pc);
            vl.padding = new RectOffset(44, 44, 36, 40); vl.spacing = 24;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            EditorUtility.SetDirty(vl);

            // 우주 바탕 — 카드 폭에 맞춰 비율 그대로 (가로 화면에서도 별이 늘어나지 않게)
            var cover = FindOrCreate(pc.transform, "Cover0926");
            Ensure<LayoutElement>(cover).ignoreLayout = true;
            SetRect(RT(cover), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 1000));
            Img(cover, Spr("r0926_petcard_cover"), Color.white, Image.Type.Simple).raycastTarget = false;
            var arf = Ensure<AspectRatioFitter>(cover);
            arf.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight; arf.aspectRatio = 960f / 1000f;
            EditorUtility.SetDirty(arf);
            PetCardTwinkle(cover);
            var oldTurn = pc.transform.Find("Top0926/Turn0926");   // 뒷면 시절 「앞면」 단추
            if (oldTurn != null) Object.DestroyImmediate(oldTurn.gameObject);
            foreach (var n in new[] { "Lead0926", "Mix0926" })      // 뒷면 시절 「콩이는」 · 섞인 비율 막대 → 이름 · 닮은 견종 칸
            {
                var old = pc.transform.Find(n);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            // 위 줄 — 왼쪽 「닮은 견종 카드」 띠
            var top = PetRow(pc.transform, "Top0926", 72);
            var tag = FindOrCreate(top.transform, "Tag0926");
            SetRect(RT(tag), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(380, 64));   // 「닮은 고양이 카드」 32 ≈ 270
            Img(tag, Spr("r0926_pill"), new Color(PetPink.r, PetPink.g, PetPink.b, 0.18f), Image.Type.Sliced, 64f / 32f).raycastTarget = false;
            var tagPaw = FindOrCreate(tag.transform, "Icon0926");
            var tagPawImg = Img(tagPaw, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
            tagPawImg.raycastTarget = false; tagPawImg.preserveAspect = true;
            SetRect(RT(tagPaw), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(22, 0), new Vector2(36, 36));
            var tagText = PetText(tag.transform, "Label0926", "닮은 견종 카드", 32, PetPinkSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetRect(tagText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(34, 0), new Vector2(-88, 0));

            // 사진 — 금빛 테두리 · 오른쪽 아래 발바닥 배지. 꺾쇠 틀(Frame0926)은 12-12 밤 대표님 「반려동물 프로필 상단에는 인디케이터 들어갈 필요 없어」로 뺐다
            var hero = PetRow(pc.transform, "Hero0926", 380);
            var oldFrame = hero.transform.Find("Frame0926");
            if (oldFrame != null) Object.DestroyImmediate(oldFrame.gameObject);
            var ring = FindOrCreate(hero.transform, "Ring0926");
            SetRect(RT(ring), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(316, 316));
            Img(ring, Spr("r0926_circle"), PetGold, Image.Type.Simple).raycastTarget = false;
            var photo = PetPhoto(hero.transform, "Photo0926", new Vector2(0.5f, 0.5f), Vector2.zero, 296);
            var badge = FindOrCreate(hero.transform, "Badge0926");
            badge.transform.SetAsLastSibling();
            SetRect(RT(badge), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(112, -112), new Vector2(88, 88));
            Img(badge, Spr("r0926_circle"), PetGold, Image.Type.Simple).raycastTarget = false;
            var badgeIn = FindOrCreate(badge.transform, "In0926");
            SetRect(RT(badgeIn), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 76));
            Img(badgeIn, Spr("r0926_circle"), PetCardPanel, Image.Type.Simple).raycastTarget = false;
            var badgePaw = FindOrCreate(badgeIn.transform, "Icon0926");
            SetRect(RT(badgePaw), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46));
            var badgePawImg = Img(badgePaw, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
            badgePawImg.raycastTarget = false; badgePawImg.preserveAspect = true;

            // 이름 — 견BTI 가 있으면 R0926PetCard 가 감춘다(「콩이의 견BTI는」에 이름이 들어간다). 옛 서버 · 견BTI 없음이면 크게
            var name = PetText(pc.transform, "Name0926", "", 72, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            name.transform.SetAsLastSibling();
            Ensure<LayoutElement>(name.gameObject).preferredHeight = 92;
            name.resizeTextForBestFit = true; name.resizeTextMinSize = 44; name.resizeTextMaxSize = 72;   // 이름은 20자까지

            // 12-12 밤 대표님 「견종까지 해서 견BTI 넣어서 보이도록」 · 「다른 사람이 봤을 때도 이 화면으로」 — 웹 공유 화면(woopang.com/pet/…)과 같은 머리:
            // 「콩이의 견BTI는」 · 분홍 네 글자 · 유형 이름♥ · 한 줄 · 강아지 · 3살 · 남아 · 네 축
            var kick = PetText(pc.transform, "BtiKick0926", "", 46, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            kick.transform.SetAsLastSibling();
            Ensure<LayoutElement>(kick.gameObject).preferredHeight = 64;
            kick.resizeTextForBestFit = true; kick.resizeTextMinSize = 34; kick.resizeTextMaxSize = 46;   // 「El PerroBTI de Mantequilla es」
            var codeRow = PetRow(pc.transform, "BtiCode0926", 212);
            const float chipW = 168f, chipH = 192f, chipGap = 24f;   // 웹 .code b 58×66 · 사이 8 (×3.4 보다 조금 작게 — 앱 카드 안쪽 넓이)
            var letters = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                var chip = FindOrCreate(codeRow.transform, "L" + i + "0926");
                SetRect(RT(chip), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1.5f) * (chipW + chipGap), 6), new Vector2(chipW, chipH));
                Img(chip, Spr("r0926_pill"), PetPink, Image.Type.Sliced, 64f / 52f).raycastTarget = false;
                var sh = Ensure<Shadow>(chip);   // 웹 box-shadow 0 8px 22px 분홍 — 아래로 번지는 분홍 그림자
                sh.effectColor = new Color(PetPink.r, PetPink.g, PetPink.b, 0.32f); sh.effectDistance = new Vector2(0, -12); sh.useGraphicAlpha = true;
                EditorUtility.SetDirty(sh);
                var lt = PetText(chip.transform, "Text0926", "", 124, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
                SetRect(lt.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                lt.horizontalOverflow = HorizontalWrapMode.Overflow;
                letters[i] = lt;
            }
            var btiName = PetText(pc.transform, "BtiName0926", "", 68, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            btiName.transform.SetAsLastSibling();
            btiName.supportRichText = true;   // 끝의 분홍 ♥
            Ensure<LayoutElement>(btiName.gameObject).preferredHeight = 96;
            btiName.resizeTextForBestFit = true; btiName.resizeTextMinSize = 44; btiName.resizeTextMaxSize = 68;   // 「Ángel guardián pegadito」
            var btiLine = PetText(pc.transform, "BtiLine0926", "", 42, new Color(0.851f, 0.871f, 0.941f, 1f), TextAnchor.UpperCenter, FontStyle.Normal);   // #D9DEF0 (웹 .line)
            btiLine.transform.SetAsLastSibling();
            btiLine.lineSpacing = 1.25f;
            var facts = PetText(pc.transform, "Facts0926", "", 40, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            facts.transform.SetAsLastSibling();
            Ensure<LayoutElement>(facts.gameObject).preferredHeight = 56;

            // 네 축 — 「E 인싸파 71%」 · 막대(고른 쪽 끝에서 % 만큼) · 「집콕파 I」 (고른 쪽 글이 밝다)
            var axBox = FindOrCreate(pc.transform, "Axes0926");
            axBox.transform.SetAsLastSibling();
            Img(axBox, Spr("r0926_pill"), PetCardPanel, Image.Type.Sliced, 64f / 36f).raycastTarget = false;
            var axl = Ensure<VerticalLayoutGroup>(axBox);
            axl.padding = new RectOffset(40, 40, 36, 36); axl.spacing = 24;
            axl.childControlWidth = true; axl.childControlHeight = true; axl.childForceExpandWidth = true; axl.childForceExpandHeight = false;
            EditorUtility.SetDirty(axl);
            var axL = new Object[4]; var axR = new Object[4]; var axF = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                var row = PetRow(axBox.transform, "Axis" + i + "0926", 58);
                var lt = PetText(row.transform, "L0926", "", 36, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
                SetRect(lt.rectTransform, new Vector2(0, 0), new Vector2(0.35f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
                lt.supportRichText = true; lt.verticalOverflow = VerticalWrapMode.Truncate;
                lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 24; lt.resizeTextMaxSize = 36;   // 「Amante del sofá I」
                var track = FindOrCreate(row.transform, "Track0926");
                SetRect(RT(track), new Vector2(0.37f, 0.5f), new Vector2(0.63f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 20));
                Img(track, Spr("r0926_pill"), new Color(1f, 1f, 1f, 0.10f), Image.Type.Sliced, 64f / 10f).raycastTarget = false;
                var fill = FindOrCreate(track.transform, "Fill0926");
                var fr = RT(fill);
                fr.anchorMin = Vector2.zero; fr.anchorMax = new Vector2(0.5f, 1f); fr.pivot = new Vector2(0.5f, 0.5f);
                fr.offsetMin = fr.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(fr);
                Img(fill, Spr("r0926_pill"), PetPink, Image.Type.Sliced, 64f / 10f).raycastTarget = false;
                var rt2 = PetText(row.transform, "R0926", "", 36, Muted, TextAnchor.MiddleRight, FontStyle.Bold);
                SetRect(rt2.rectTransform, new Vector2(0.65f, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, Vector2.zero);
                rt2.supportRichText = true; rt2.verticalOverflow = VerticalWrapMode.Truncate;
                rt2.resizeTextForBestFit = true; rt2.resizeTextMinSize = 24; rt2.resizeTextMaxSize = 36;
                axL[i] = lt; axR[i] = rt2; axF[i] = fr;
            }

            // 닮은 견종 — 견종 · % · 막대 세 줄 (R0926PetModal.FillBreeds 가 채운다 — 견종을 모르면 칸째 감춘다)
            var brBox = PetCardBox(pc.transform, "Breeds0926", "닮은 견종");
            var brTitle = brBox.transform.Find("Head0926").GetComponent<Text>();
            Color[] fillCols = { PetPink, new Color(0.561f, 0.651f, 1f, 1f), new Color(0.765f, 0.8f, 0.941f, 1f) };   // #FF5C8A · #8FA6FF · #C3CCF0 (공유 카드와 같은 색)
            var brRows = new Object[3]; var brNames = new Object[3]; var brPcts = new Object[3]; var brFills = new Object[3];
            for (int i = 0; i < 3; i++)
            {
                var row = PetRow(brBox.transform, "Row" + i + "0926", 88);
                var nm = PetText(row.transform, "Name0926", "", 42, i == 0 ? Ink : Muted, TextAnchor.UpperLeft, i == 0 ? FontStyle.Bold : FontStyle.Normal);
                SetRect(nm.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), Vector2.zero, new Vector2(-170, 58));
                nm.resizeTextForBestFit = true; nm.resizeTextMinSize = 30; nm.resizeTextMaxSize = 42;   // 긴 견종 이름(웨스트 하이랜드 화이트 테리어)
                var pct = PetText(row.transform, "Pct0926", "", 42, i == 0 ? fillCols[0] : Muted, TextAnchor.UpperRight, FontStyle.Bold);
                SetRect(pct.rectTransform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(160, 58));
                var track = FindOrCreate(row.transform, "Track0926");
                SetRect(RT(track), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(0, 16));
                Img(track, Spr("r0926_pill"), new Color(1f, 1f, 1f, 0.10f), Image.Type.Sliced, 64f / 8f).raycastTarget = false;
                var fill = FindOrCreate(track.transform, "Fill0926");
                var fillRt = RT(fill);
                fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = new Vector2(0.5f, 1f); fillRt.pivot = new Vector2(0, 0.5f);
                fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
                EditorUtility.SetDirty(fillRt);
                Img(fill, Spr("r0926_pill"), fillCols[i], Image.Type.Sliced, 64f / 8f).raycastTarget = false;
                brRows[i] = row; brNames[i] = nm; brPcts[i] = pct; brFills[i] = fillRt;
            }

            // 우팡 성격 카드 — 웹 공유 화면과 같은 칸 하나: 금빛 「카드 이름」(한 줄) · #태그 알약(한 줄에 드는 것만) · 「콩이의 한마디」(왼쪽 분홍 줄 · 줄마다 한 줄)
            // (같은 날 저녁엔 카드 이름 · #태그 · 한마디가 카드 바로 아래에 따로 있었다 — 이 칸 안으로 옮긴다. 줄바꿈 #태그 글(Tags0926)은 알약 줄로 바꾼다)
            var pcBox = PetCardBox(pc.transform, "Pc0926", "우팡 성격 카드");
            Loc(pcBox.transform.Find("Head0926").gameObject, "우팡 성격 카드", "WOOPANG personality card", "ウーパン性格カード", "WOOPANG 性格卡片", "Tarjeta de personalidad WOOPANG");
            foreach (var n in new[] { "Nick0926", "Voice0926" })
            {
                var old = pc.transform.Find(n);
                if (old != null) old.SetParent(pcBox.transform, false);
            }
            var oldTags = pc.transform.Find("Tags0926");
            if (oldTags != null) Object.DestroyImmediate(oldTags.gameObject);
            var nick = PetText(pcBox.transform, "Nick0926", "", 60, PetGold, TextAnchor.MiddleLeft, FontStyle.Bold);
            nick.transform.SetAsLastSibling();
            var nle = Ensure<LayoutElement>(nick.gameObject);
            nle.preferredHeight = -1; nle.minHeight = 76;
            EditorUtility.SetDirty(nle);
            nick.resizeTextForBestFit = false;   // 크기는 R0926PetCard 가 한 줄에 들게 맞춘다 (60 → 38)

            var chipRow = FindOrCreate(pcBox.transform, "TagChips0926");
            chipRow.transform.SetAsLastSibling();
            Ensure<LayoutElement>(chipRow).preferredHeight = 68;
            var chl = Ensure<HorizontalLayoutGroup>(chipRow);
            chl.spacing = 16; chl.childAlignment = TextAnchor.MiddleLeft;
            chl.childControlWidth = true; chl.childControlHeight = true; chl.childForceExpandWidth = false; chl.childForceExpandHeight = true;
            EditorUtility.SetDirty(chl);
            const int chipN = 6;
            var chips = new Object[chipN]; var chipTexts = new Object[chipN];
            for (int i = 0; i < chipN; i++)
            {
                var chip = FindOrCreate(chipRow.transform, "Chip" + i + "0926");
                chip.transform.SetSiblingIndex(i);
                Img(chip, Spr("r0926_pill"), new Color(PetPink.r, PetPink.g, PetPink.b, 0.16f), Image.Type.Sliced, 64f / 34f).raycastTarget = false;
                var cl = Ensure<HorizontalLayoutGroup>(chip);
                cl.padding = new RectOffset(28, 28, 4, 4); cl.childAlignment = TextAnchor.MiddleCenter;
                cl.childControlWidth = true; cl.childControlHeight = true; cl.childForceExpandWidth = false; cl.childForceExpandHeight = true;
                EditorUtility.SetDirty(cl);
                var ct = PetText(chip.transform, "Text0926", "", 34, new Color(1f, 0.816f, 0.867f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);   // #FFD0DD (웹 .tags span)
                ct.horizontalOverflow = HorizontalWrapMode.Overflow;
                chips[i] = chip; chipTexts[i] = ct;
            }

            var vBox = FindOrCreate(pcBox.transform, "Voice0926");
            vBox.transform.SetAsLastSibling();
            // 웹 .say — 옅은 칸 + 왼쪽 분홍 줄. 흰 .05 를 그대로 주면 앱(선형 색 공간)에선 회색 판처럼 밝아져 칸 색(#171C48)에 흰 5% 를 미리 섞은 불투명 색으로
            Img(vBox, Spr("r0926_pill"), new Color(0.136f, 0.155f, 0.318f, 1f), Image.Type.Sliced, 64f / 32f).raycastTarget = false;
            var vvl = Ensure<VerticalLayoutGroup>(vBox);
            vvl.padding = new RectOffset(48, 36, 28, 32); vvl.spacing = 10;
            vvl.childControlWidth = true; vvl.childControlHeight = true; vvl.childForceExpandWidth = true; vvl.childForceExpandHeight = false;
            EditorUtility.SetDirty(vvl);
            var vBar = FindOrCreate(vBox.transform, "Bar0926");
            Ensure<LayoutElement>(vBar).ignoreLayout = true;
            SetRect(RT(vBar), new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(10, -36));
            Img(vBar, Spr("r0926_pill"), PetPink, Image.Type.Sliced, 64f / 5f).raycastTarget = false;
            var vHead = FindOrCreate(vBox.transform, "Head0926");
            vHead.transform.SetSiblingIndex(0);
            Ensure<LayoutElement>(vHead).preferredHeight = 50;
            var vIc = FindOrCreate(vHead.transform, "Icon0926");
            var vIcImg = Img(vIc, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
            vIcImg.raycastTarget = false; vIcImg.preserveAspect = true;
            SetRect(RT(vIc), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(38, 38));
            var vHeadText = PetText(vHead.transform, "Label0926", "", 36, PetPinkSoft, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetRect(vHeadText.rectTransform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(27, 0), new Vector2(-54, 0));
            var voice = PetText(vBox.transform, "Text0926", "", 44, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
            voice.transform.SetSiblingIndex(1);
            voice.lineSpacing = 1.3f;
            voice.resizeTextForBestFit = false;   // 줄마다 한 줄에 들게 R0926PetCard 가 맞춘다 (44 → 32)
            vBar.transform.SetAsLastSibling();

            // 찰떡 친구 — 「INTJ  밀당 고수 전략견」 · 친구네 아이가 INTJ라면 찰떡궁합!
            var mateBox = PetCardBox(pc.transform, "Mate0926", "찰떡 친구");
            Loc(mateBox.transform.Find("Head0926").gameObject, "찰떡 친구", "Best match", "相性ぴったりの友だち", "最佳拍档", "Pareja ideal");
            var mateCode = PetText(mateBox.transform, "Code0926", "", 50, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            mateCode.transform.SetAsLastSibling();
            mateCode.supportRichText = true;
            var mateNote = PetText(mateBox.transform, "Note0926", "", 36, Muted, TextAnchor.UpperLeft, FontStyle.Normal);
            mateNote.transform.SetAsLastSibling();
            mateNote.lineSpacing = 1.2f;

            // 성격 — 낱말 + 닮은 견종을 섞은 글 · 나이 · 에피소드 글
            var sBox = PetCardBox(pc.transform, "Story0926", "성격");
            Loc(sBox.transform.Find("Head0926").gameObject, "성격", "Personality", "性格", "性格", "Personalidad");   // 12-12 카드 번역
            var traits = PetText(sBox.transform, "Traits0926", "", 38, PetGold, TextAnchor.UpperLeft, FontStyle.Bold);
            traits.transform.SetAsLastSibling();
            traits.lineSpacing = 1.15f;
            var story = PetText(sBox.transform, "Text0926", "", 42, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
            story.transform.SetAsLastSibling();
            story.lineSpacing = 1.3f;
            var life = PetText(sBox.transform, "Life0926", "", 42, Ink, TextAnchor.UpperLeft, FontStyle.Normal);   // 나이 · 에피소드 글 — 칸 간격만큼 띄워 따로
            life.transform.SetAsLastSibling();
            life.lineSpacing = 1.3f;
            Ensure<LayoutElement>(life.gameObject).minHeight = 0;

            // 키우기 — 활동량 · 털 빠짐 · 훈련 쉬움(고양이는 사람 좋아함) 다섯 칸
            var mBox = PetCardBox(pc.transform, "Meters0926", "키우기");
            Loc(mBox.transform.Find("Head0926").gameObject, "키우기", "At a glance", "飼いやすさ", "饲养指数", "De un vistazo");
            var meterLabels = new Object[3]; var meterWords = new Object[3]; var mSegs = new Object[15];
            for (int m = 0; m < 3; m++)
            {
                var row = PetRow(mBox.transform, "Meter" + m + "0926", 64);
                var lab = PetText(row.transform, "Label0926", "", 40, Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
                SetRect(lab.rectTransform, new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(250, 0));
                lab.resizeTextForBestFit = true; lab.resizeTextMinSize = 38; lab.resizeTextMaxSize = 40;   // 사람 좋아함 (앱 글자 맞춤은 38 아래로 줄이지 않는다)
                var segRow = FindOrCreate(row.transform, "Segs0926");
                SetRect(RT(segRow), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(250, 0), new Vector2(5 * 48 + 4 * 12, 22));
                for (int s = 0; s < 5; s++)
                {
                    var seg = FindOrCreate(segRow.transform, "Seg" + s + "0926");
                    SetRect(RT(seg), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(s * 60, 0), new Vector2(48, 22));
                    var si = Img(seg, Spr("r0926_pill"), new Color(1, 1, 1, 0.10f), Image.Type.Sliced, 64f / 11f);
                    si.raycastTarget = false;
                    mSegs[m * 5 + s] = si;
                }
                var word = PetText(row.transform, "Word0926", "", 36, Muted, TextAnchor.MiddleRight, FontStyle.Normal);
                SetRect(word.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(236, 0));
                word.resizeTextForBestFit = false;
                word.horizontalOverflow = HorizontalWrapMode.Overflow;   // 「아주 어려움」 36 ≈ 200 — 한 줄로
                meterLabels[m] = lab; meterWords[m] = word;
            }

            // 이렇게 키워 주세요 — 둥근 그림 + 머리(분홍) + 글, 최대 여섯 줄 (산책 · 털 관리 · 훈련 · 나이 · 건강 · 알아 두기)
            var cBox = PetCardBox(pc.transform, "Care0926", "이렇게 키워 주세요");
            Loc(cBox.transform.Find("Head0926").gameObject, "이렇게 키워 주세요", "Care tips", "お世話のコツ", "养育小贴士", "Consejos de cuidado");
            var cvl = Ensure<VerticalLayoutGroup>(cBox);
            cvl.spacing = 28;
            EditorUtility.SetDirty(cvl);
            const int careN = 6;
            var careRows = new Object[careN]; var careIcons = new Object[careN]; var careKeys = new Object[careN]; var careTexts = new Object[careN];
            for (int r = 0; r < careN; r++)
            {
                var row = FindOrCreate(cBox.transform, "Row" + r + "0926");
                row.transform.SetAsLastSibling();
                var hl = Ensure<HorizontalLayoutGroup>(row);
                hl.spacing = 26; hl.childAlignment = TextAnchor.UpperLeft;
                hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
                EditorUtility.SetDirty(hl);
                var iconBox = FindOrCreate(row.transform, "IconBox0926");
                iconBox.transform.SetSiblingIndex(0);
                var ile = Ensure<LayoutElement>(iconBox);
                ile.preferredWidth = ile.minWidth = 76; ile.preferredHeight = ile.minHeight = 76; ile.flexibleWidth = 0;   // 글이 길어도 동그라미가 찌그러지지 않게
                Img(iconBox, Spr("r0926_circle"), PetCardChip, Image.Type.Simple).raycastTarget = false;
                var ic = FindOrCreate(iconBox.transform, "Icon0926");
                SetRect(RT(ic), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(46, 46));
                var icImg = Img(ic, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
                icImg.raycastTarget = false; icImg.preserveAspect = true;
                var body = FindOrCreate(row.transform, "Body0926");
                body.transform.SetSiblingIndex(1);
                Ensure<LayoutElement>(body).flexibleWidth = 1;
                var bvl = Ensure<VerticalLayoutGroup>(body);
                bvl.padding = new RectOffset(0, 0, 2, 0); bvl.spacing = 6;
                bvl.childControlWidth = true; bvl.childControlHeight = true; bvl.childForceExpandWidth = true; bvl.childForceExpandHeight = false;
                EditorUtility.SetDirty(bvl);
                var key = PetText(body.transform, "Key0926", "", 34, PetPinkSoft, TextAnchor.UpperLeft, FontStyle.Bold);
                key.transform.SetSiblingIndex(0);
                var txt = PetText(body.transform, "Text0926", "", 40, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
                txt.transform.SetSiblingIndex(1);
                txt.lineSpacing = 1.22f;
                careRows[r] = row; careIcons[r] = icImg; careKeys[r] = key; careTexts[r] = txt;
            }

            // 보호자가 들려준 이야기 — 인증 때 쓴 에피소드 그대로
            var eBox = PetCardBox(pc.transform, "Episode0926", "보호자가 들려준 이야기");
            Loc(eBox.transform.Find("Head0926").gameObject, "보호자가 들려준 이야기", "In their human's words", "飼い主さんのエピソード", "主人讲的故事", "Lo que cuenta su familia");
            var episode = PetText(eBox.transform, "Text0926", "", 42, Ink, TextAnchor.UpperLeft, FontStyle.Normal);
            episode.transform.SetAsLastSibling();
            episode.lineSpacing = 1.25f;

            var foot = PetText(pc.transform, "Foot0926", "닮은 견종 · 나이 · 이야기로 짐작한 성격이에요 · 아이마다 달라요", 30, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            foot.transform.SetAsLastSibling();
            Ensure<LayoutElement>(foot.gameObject).minHeight = 52;
            cover.transform.SetSiblingIndex(0);

            var so = new SerializedObject(pcard);
            void S(string n, Object v) { so.FindProperty(n).objectReferenceValue = v; }
            S("tagLabel", tagText); S("nickname", nick); S("voiceHead", vHeadText); S("voice", voice); S("traits", traits); S("story", story); S("life", life); S("foot", foot);
            SetArray(so.FindProperty("mixOnly"), pcBox, sBox, mBox, cBox, foot.gameObject);
            SetArray(so.FindProperty("tagChips"), chips); SetArray(so.FindProperty("tagChipTexts"), chipTexts);
            so.FindProperty("tagGap").floatValue = chl.spacing;
            S("nameRow", name.gameObject); S("btiKick", kick); S("btiName", btiName); S("btiLine", btiLine); S("mateCode", mateCode); S("mateNote", mateNote);
            SetArray(so.FindProperty("btiLetters"), letters);
            SetArray(so.FindProperty("axisLeft"), axL); SetArray(so.FindProperty("axisRight"), axR); SetArray(so.FindProperty("axisFills"), axF);
            SetArray(so.FindProperty("btiOnly"), kick.gameObject, codeRow, btiName.gameObject, btiLine.gameObject, axBox, mateBox);
            SetArray(so.FindProperty("meterLabels"), meterLabels); SetArray(so.FindProperty("meterWords"), meterWords);
            SetArray(so.FindProperty("meterSegs"), mSegs);
            SetArray(so.FindProperty("careRows"), careRows); SetArray(so.FindProperty("careIcons"), careIcons);
            SetArray(so.FindProperty("careKeys"), careKeys); SetArray(so.FindProperty("careTexts"), careTexts);
            SetArray(so.FindProperty("careSprites"), Spr("r0926_c_pet"), Spr("r0926_f_sparkle"), Spr("r0926_f_sport"), Spr("r0926_re_heart"), Spr("r0926_c_medical"), Spr("r0926_i_flag"), Spr("r0926_f_party"));
            SetArray(so.FindProperty("breedFills"), brFills); SetArray(so.FindProperty("breedPcts"), brPcts);   // 열 때 닮은 견종 막대도 차오르게
            so.ApplyModifiedPropertiesWithoutUndo();

            return new PetCardParts
            {
                card = pcard, photo = photo, name = name, facts = facts, episode = episode, breedTitle = brTitle, breedBox = brBox,
                rows = brRows, names = brNames, pcts = brPcts, fills = brFills,
            };
        }

        // 우주 바탕의 반짝임 (12-12 밤 대표님 「강아지 사진 뒤에 있는 우주배경에도 적당히 반짝임」 · R0926Twinkle) —
        // 바탕 그림 위 가장자리에 빛 점 · 네 갈래 반짝이, 가끔 위쪽을 비스듬히 지나가는 별똥별. 사진 · 네 글자가 있는 가운데는 비운다
        private static void PetCardTwinkle(GameObject cover)
        {
            // x · 위에서부터 y (바탕 안 비율) · 크기 · 0 빛 점 / 1 네 갈래 반짝이 — 왼쪽 위 「견BTI 카드」 띠 자리는 비운다
            float[,] spots = {
                { 0.06f, 0.12f, 26, 0 }, { 0.40f, 0.035f, 18, 0 }, { 0.62f, 0.05f, 22, 0 }, { 0.90f, 0.07f, 28, 0 },
                { 0.15f, 0.21f, 46, 1 }, { 0.84f, 0.22f, 20, 0 }, { 0.06f, 0.33f, 18, 0 }, { 0.93f, 0.35f, 42, 1 },
                { 0.20f, 0.41f, 22, 0 }, { 0.80f, 0.43f, 18, 0 }, { 0.05f, 0.55f, 24, 0 }, { 0.95f, 0.58f, 22, 0 },
                { 0.10f, 0.70f, 38, 1 }, { 0.90f, 0.72f, 20, 0 }, { 0.72f, 0.14f, 16, 0 }, { 0.28f, 0.30f, 14, 0 } };
            Color[] tints = { Color.white, new Color(1f, 0.82f, 0.90f, 1f), new Color(0.80f, 0.87f, 1f, 1f) };   // 흰 · 연분홍 · 연하늘
            int n = spots.GetLength(0);
            var stars = new Object[n];
            for (int i = 0; i < n; i++)
            {
                var s = FindOrCreate(cover.transform, "Tw" + i + "0926");
                var at = new Vector2(spots[i, 0], 1f - spots[i, 1]);
                SetRect(RT(s), at, at, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(spots[i, 2], spots[i, 2]));
                bool spark = spots[i, 3] > 0.5f;
                var img = Img(s, Spr(spark ? "r0926_found_spark" : "r0926_star"), spark ? new Color(1f, 1f, 1f, 0.9f) : tints[i % tints.Length], Image.Type.Simple);
                img.raycastTarget = false; img.preserveAspect = true;
                stars[i] = img;
            }
            for (int i = n; ; i++)   // 예전에 더 많이 놓았던 별
            {
                var old = cover.transform.Find("Tw" + i + "0926");
                if (old == null) break;
                Object.DestroyImmediate(old.gameObject);
            }
            var sh = FindOrCreate(cover.transform, "Shoot0926");
            var srt = RT(sh);
            SetRect(srt, new Vector2(0.16f, 0.95f), new Vector2(0.16f, 0.95f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260, 12));
            srt.localEulerAngles = new Vector3(0, 0, -27f);   // 가는 쪽(오른쪽 아래)으로 눕힌 빛 줄
            EditorUtility.SetDirty(srt);
            var shImg = Img(sh, Spr("r0926_star"), Color.white, Image.Type.Simple);
            shImg.raycastTarget = false; shImg.preserveAspect = false;
            shImg.enabled = false;   // R0926Twinkle 이 지나갈 때만 켠다
            var tw = Ensure<R0926Twinkle>(cover);
            var so = new SerializedObject(tw);
            SetArray(so.FindProperty("stars"), stars);
            so.FindProperty("shooting").objectReferenceValue = shImg;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 성격 카드 안의 칸 하나 — 머리 글(회색) + 아래로 쌓기
        private static GameObject PetCardBox(Transform parent, string name, string headText)
        {
            var box = FindOrCreate(parent, name);
            box.transform.SetAsLastSibling();
            Img(box, Spr("r0926_pill"), PetCardPanel, Image.Type.Sliced, 64f / 36f).raycastTarget = false;
            var vl = Ensure<VerticalLayoutGroup>(box);
            vl.padding = new RectOffset(40, 40, 32, 38); vl.spacing = 16;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            EditorUtility.SetDirty(vl);
            var head = PetText(box.transform, "Head0926", headText, 36, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            head.transform.SetSiblingIndex(0);
            Ensure<LayoutElement>(head.gameObject).preferredHeight = 48;
            return box;
        }

        // 높이가 정해진 줄 하나 (안의 것은 앵커로 놓는다)
        private static GameObject PetRow(Transform parent, string name, float h)
        {
            var row = FindOrCreate(parent, name);
            row.transform.SetAsLastSibling();
            Ensure<LayoutElement>(row).preferredHeight = h;
            return row;
        }
    }
}
