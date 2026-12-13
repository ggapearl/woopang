using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v139: 12-01 대표님 반려동물 인증 — 「인증 / 나중에」 창 · QR 스캐너 같은 카메라 화면 · 이름 / 나이 / 성별 / 에피소드(10자 이상) 쓰기 ·
    /// 완료 · 나의 반려동물(기입한 내용 + 내 아이디 QR 스티커). 메인 캔버스 위 중첩 캔버스(9400) 하나 — 스캔 · 소개 쓰기 동안은 메인 화면을 감춘다(메인 캔버스 CanvasGroup).
    /// 움직이는 것은 R0926PetModal · 언제 권할지는 R0926PetGate (같은 오브젝트).
    /// 크기 · 색 · 글은 모두 이 오브젝트들의 Inspector 에서 바꿀 수 있다 (적용은 자리 · 연결만 다시 잡는다).
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static readonly Color PetGold = new Color(1f, 0.831f, 0.231f, 1f);        // #FFD43B
        private static readonly Color PetShade = new Color(0f, 0f, 0f, 0.62f);            // 스캐너 네모 밖
        private static readonly Color PetWarn = new Color(1f, 0.55f, 0.66f, 1f);
        private const float PetDialogSide = 52f;
        private const float ScanFrameOut = 40f;   // 꺾쇠 틀이 네모보다 사방으로 큰 만큼 — r0926_scan_frame 의 E (그림자 자리)
        // 12-13 이름 · 나이 한 줄 — 나이 칸은 숫자 두 자리(46 글자 + 양옆 36)가 넉넉히 · 「살」 한 글자
        private const float PetNameAgeGap = 24f, PetAgeInputW = 240f, PetAgeGap = 16f, PetAgeUnitW = 56f;

        private static string[] K(string ko) => new[] { ko, ko, ko, ko, ko };

        private static void ApplyPetModal(Transform root, List<string> log)
        {
            var host = FindOrCreate(root, "PetAuth0926");
            host.transform.SetAsLastSibling();
            host.transform.localScale = Vector3.one;
            Stretch(RT(host));
            host.SetActive(true);
            var cv = Ensure<Canvas>(host);
            var cso = new SerializedObject(cv);
            cso.FindProperty("m_OverrideSorting").boolValue = true;
            cso.FindProperty("m_SortingOrder").intValue = 9400;   // 사진 크게 보기(9200) 위 · 토스트(9500) · 노치(9600) 아래
            cso.ApplyModifiedPropertiesWithoutUndo();
            Ensure<GraphicRaycaster>(host);
            var hg = Ensure<CanvasGroup>(host);
            hg.ignoreParentGroups = true;   // 메인 화면을 감춰도(메인 캔버스 투명) 이 창은 보이게
            hg.alpha = 1f; hg.blocksRaycasts = true; hg.interactable = true;
            EditorUtility.SetDirty(hg);
            var mainGroup = Ensure<CanvasGroup>(root.gameObject);
            mainGroup.alpha = 1f; mainGroup.blocksRaycasts = true; mainGroup.interactable = true;
            EditorUtility.SetDirty(mainGroup);
            var gate = Ensure<R0926PetGate>(host);
            var modal = Ensure<R0926PetModal>(host);

            var panel = FindOrCreate(host.transform, "Panel0926");
            Stretch(RT(panel));
            var panelGroup = Ensure<CanvasGroup>(panel);
            panelGroup.alpha = 1f;
            panel.SetActive(true);   // 만드는 동안 켜 두고 맨 끝에 끈다

            // ── 소개 — 「인증 / 나중에」 ──
            var intro = PetStep(panel.transform, "Intro0926", true);
            var iCard = PetDialog(intro.transform, 1290f);
            var paw = FindOrCreate(iCard.transform, "Paw0926");
            SetRect(RT(paw), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -195), new Vector2(230, 230));
            Img(paw, Spr("r0926_circle"), new Color(PetGold.r, PetGold.g, PetGold.b, 0.14f), Image.Type.Simple).raycastTarget = false;
            var pawIc = FindOrCreate(paw.transform, "Icon0926");
            var pawImg = Img(pawIc, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
            pawImg.raycastTarget = false; pawImg.preserveAspect = true;
            SetRect(RT(pawIc), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140, 140));
            var iTitle = PetText(iCard.transform, "Title0926", "반려동물 인증", 62, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Row(iTitle.gameObject, -340, 100);
            var iBody = PetText(iCard.transform, "Body0926", "", 44, Muted, TextAnchor.UpperCenter, FontStyle.Normal);
            iBody.lineSpacing = 1.15f;
            Row(iBody.gameObject, -462, 250);
            var steps = FindOrCreate(iCard.transform, "Steps0926");
            Row(steps, -735, 300);
            Img(steps, Spr("r0926_pill"), Glass7, Image.Type.Sliced, 64f / 40f).raycastTarget = false;
            var stepsText = PetText(steps.transform, "Text0926",
                "<color=#FFD43B>1</color>    카메라로 우리 아이 비추기\n<color=#FFD43B>2</color>    이름 · 나이 · 성별 · 에피소드 쓰기\n<color=#FFD43B>3</color>    추가 · 보물찾기 · 메세지 열림",
                42, Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            stepsText.supportRichText = true; stepsText.lineSpacing = 1.35f;
            var srt = stepsText.rectTransform;
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.offsetMin = new Vector2(64, 24); srt.offsetMax = new Vector2(-48, -24);
            var later = PetButton(iCard.transform, "Later0926", "나중에", false, modal.Later, true);
            Loc(later.transform.Find("Label0926").gameObject, "나중에", "Later", "あとで", "以后再说", "Más tarde");
            PetHalf(later, true);
            var go = PetButton(iCard.transform, "Go0926", "인증하기", true, modal.Go, false);
            PetHalf(go, false);

            // ── 스캐너 — QR 스캐너처럼 네모 밖은 어둡게 · 모서리 꺾쇠 · 위아래로 훑는 빛 ──
            var scan = PetStep(panel.transform, "Scan0926", false);
            var block = FindOrCreate(scan.transform, "Block0926");   // 네모 안을 눌러도 뒤(AR 물체 · 지도)가 눌리지 않게
            block.transform.SetSiblingIndex(0);
            Stretch(RT(block));
            Img(block, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var shades = new RectTransform[4];
            string[] shadeNames = { "ShadeT0926", "ShadeB0926", "ShadeL0926", "ShadeR0926" };
            for (int i = 0; i < 4; i++)
            {
                var sh = FindOrCreate(scan.transform, shadeNames[i]);
                sh.transform.SetSiblingIndex(i + 1);
                Img(sh, null, PetShade, Image.Type.Simple).raycastTarget = true;
                shades[i] = RT(sh);
            }
            var window = FindOrCreate(scan.transform, "Window0926");
            window.transform.SetAsLastSibling();
            SetRect(RT(window), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 100), new Vector2(1240, 1240));
            var freezeGo = FindOrCreate(window.transform, "Freeze0926");
            freezeGo.transform.SetSiblingIndex(0);
            Stretch(RT(freezeGo));
            var freeze = Ensure<RawImage>(freezeGo);
            freeze.raycastTarget = false; freeze.color = Color.white;
            EditorUtility.SetDirty(freeze);
            freezeGo.SetActive(false);
            var hole = FindOrCreate(window.transform, "Hole0926");
            hole.transform.SetSiblingIndex(1);
            Stretch(RT(hole));
            Img(hole, Spr("r0926_scan_hole"), PetShade, Image.Type.Sliced, 64f / 60f).raycastTarget = false;
            var deco = FindOrCreate(window.transform, "Deco0926");
            deco.transform.SetSiblingIndex(2);
            Stretch(RT(deco));
            var decoGroup = Ensure<CanvasGroup>(deco);
            decoGroup.blocksRaycasts = false; decoGroup.interactable = false; decoGroup.alpha = 1f;
            // 12-07 — 가림 칸 이름이 「Clip0926」이면 Apply 맨 앞 Unwrap0930(창 틀 벗기기)이 속을 꺼내, 훑는 빛이 가림 밖으로 빠지고 Apply 마다 하나씩 쌓였다
            // (45개 · 잘리지 않은 금색 막대가 네모 위 제목 뒤에 보였다 — 대표님 「QR 화면의 외곽이 조금씩 어긋나」). 이름을 따로 두고, 빠져나와 쌓인 것은 지운다
            var clipT = deco.transform.Find("ScanClip0926") ?? deco.transform.Find("Clip0926");
            var clip = clipT != null ? clipT.gameObject : NewUI("ScanClip0926", deco.transform);
            clip.name = "ScanClip0926";
            int strays = 0;
            for (int i = deco.transform.childCount - 1; i >= 0; i--)
            {
                var k = deco.transform.GetChild(i);
                if (k.name != "Sweep0926") continue;
                Object.DestroyImmediate(k.gameObject);
                strays++;
            }
            if (strays > 0) log.Add("반려동물 스캐너: 가림 밖으로 빠져 쌓인 훑는 빛 " + strays + "개 지움");
            Stretch(RT(clip));
            Ensure<RectMask2D>(clip);
            var sweep = FindOrCreate(clip.transform, "Sweep0926");
            SetRect(RT(sweep), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 280));
            Img(sweep, Spr("r0926_scan_line"), new Color(PetGold.r, PetGold.g, PetGold.b, 0.95f), Image.Type.Simple).raycastTarget = false;
            var corners = new RectTransform[4];
            var cornerImgs = new Image[4];
            var cornerDefs = new (string n, Vector2 a, Vector2 pos, float rot)[]
            {
                ("CornerTL0926", new Vector2(0, 1), new Vector2(77, -77), 0f),
                ("CornerTR0926", new Vector2(1, 1), new Vector2(-77, -77), -90f),
                ("CornerBR0926", new Vector2(1, 0), new Vector2(-77, 77), 180f),
                ("CornerBL0926", new Vector2(0, 0), new Vector2(77, 77), 90f),
            };
            for (int i = 0; i < 4; i++)
            {
                var c = FindOrCreate(deco.transform, cornerDefs[i].n);
                SetRect(RT(c), cornerDefs[i].a, cornerDefs[i].a, new Vector2(0.5f, 0.5f), cornerDefs[i].pos, new Vector2(190, 190));
                RT(c).localEulerAngles = new Vector3(0, 0, cornerDefs[i].rot);
                cornerImgs[i] = Img(c, Spr("r0926_scan_corner"), PetGold, Image.Type.Simple);
                cornerImgs[i].raycastTarget = false;
                corners[i] = RT(c);
                c.SetActive(false);   // 12-07 — 꺾쇠 그림의 곡선이 직선 팔보다 안쪽으로 밀려 계단처럼 보였다 (대표님 「외곽이 조금씩 어긋나」) → 아래 Frame0926 이 대신 (지우지 않고 끈다)
            }
            // 꺾쇠 틀 — 인디케이터 박스처럼 흰 꺾쇠 + 둘레 옅은 그림자 (12-07 대표님 「우리가 인디케이터 있는 모습처럼 … 흰색 인디케이터로 있다가, 잘 안될 때는 회색,
            // 애매할 때 노란색, 잘됐을 때 파스텔 짙은 녹색」). 9분할 한 장 — 곡선이 네모 구멍(모서리 반지름 60)과 같은 중심이라 어긋나지 않고, 네모 크기가 바뀌어도 꺾쇠는 그대로.
            // 그림 1px = 1 단위 · 네모보다 사방 40 크게(그림자 자리) — 그림을 만드는 스크립트: woopang-app/mockups/메시지사진_스캔틀_1207/make_sprites.py
            var frameGo = FindOrCreate(deco.transform, "Frame0926");
            frameGo.transform.SetAsLastSibling();   // 훑는 빛 위
            frameGo.transform.localScale = Vector3.one;
            var frt = RT(frameGo);
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.pivot = new Vector2(0.5f, 0.5f);
            frt.offsetMin = new Vector2(-ScanFrameOut, -ScanFrameOut); frt.offsetMax = new Vector2(ScanFrameOut, ScanFrameOut);
            var frameImg = Img(frameGo, Spr("r0926_scan_frame"), Color.white, Image.Type.Sliced, 1f);
            frameImg.raycastTarget = false;
            frameImg.fillCenter = true;
            var flash = FindOrCreate(window.transform, "Flash0926");
            flash.transform.SetSiblingIndex(3);
            Stretch(RT(flash));
            var flashImg = Img(flash, null, new Color(1, 1, 1, 0), Image.Type.Simple);
            flashImg.raycastTarget = false;
            var scanTitle = PetText(window.transform, "Title0926", "우리 아이를 네모 안에 비춰 주세요", 54, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            SetRect(scanTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 124), new Vector2(1300, 100));
            // 찍는 요령 한 줄 — 제목 아래 · 네모 위 (12-07 「강아지를 어떻게 찍어라 등의 간단한 안내」 · 글은 R0926PetModal.GuideLine)
            var guideText = PetText(window.transform, "Guide0926", "밝은 곳에서 · 얼굴이 정면으로 · 몸까지 네모 안에", 40, new Color(1f, 1f, 1f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Normal);
            SetRect(guideText.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(1300, 64));
            guideText.resizeTextForBestFit = true; guideText.resizeTextMinSize = 30; guideText.resizeTextMaxSize = 40;
            guideText.verticalOverflow = VerticalWrapMode.Truncate;
            guideText.raycastTarget = false;
            var status = FindOrCreate(window.transform, "Status0926");
            SetRect(RT(status), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -56), new Vector2(1300, 116));
            Img(status, Spr("r0926_pill"), new Color(0, 0, 0, 0.55f), Image.Type.Sliced, 64f / 58f).raycastTarget = false;
            var statusText = PetText(status.transform, "Text0926", "네모 안에 우리 아이가 보이게 비춰 주세요", 42, Ink, TextAnchor.MiddleCenter, FontStyle.Normal);
            statusText.horizontalOverflow = HorizontalWrapMode.Wrap;
            statusText.resizeTextForBestFit = true; statusText.resizeTextMinSize = 30; statusText.resizeTextMaxSize = 42;
            var strt = statusText.rectTransform;
            strt.anchorMin = Vector2.zero; strt.anchorMax = Vector2.one; strt.offsetMin = new Vector2(40, 0); strt.offsetMax = new Vector2(-40, 0);
            var scanLater = PetButton(window.transform, "Later0926", "나중에", false, modal.Later, true);
            Loc(scanLater.transform.Find("Label0926").gameObject, "나중에", "Later", "あとで", "以后再说", "Más tarde");
            SetRect(RT(scanLater), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -56 - 116 - 48), new Vector2(440, 140));

            // ── 소개 쓰기 — 목록 창과 같은 틀 ──
            var form = PetStep(panel.transform, "Form0926", true);
            var fCard = PetFrame(form.transform);
            var formGroup = Ensure<CanvasGroup>(fCard);
            formGroup.alpha = 1f; formGroup.interactable = true; formGroup.blocksRaycasts = true;
            PetClose(fCard.transform, modal.Later);
            Row(PetText(fCard.transform, "Title0926", "우리 아이 소개", 54, Ink, TextAnchor.MiddleCenter, FontStyle.Bold).gameObject, -64, 120);
            var fContent = HuntScroll(fCard.transform, "View0926", out var fView, out var fScroll);
            var fvr = RT(fView);
            fvr.offsetMin = new Vector2(0, PeSaveY + PeSaveH + 12 + PeMsgH + 8); fvr.offsetMax = new Vector2(0, -200);
            // 사진 · 강아지/고양이 · 다시 찍기
            var photoRow = FindOrCreate(fContent, "PhotoRow0926");
            photoRow.transform.SetAsLastSibling();
            Ensure<LayoutElement>(photoRow).preferredHeight = 340;
            var fBorder = FindOrCreate(photoRow.transform, "Border0926");
            fBorder.transform.SetSiblingIndex(0);
            SetRect(RT(fBorder), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(158, 0), new Vector2(316, 316));
            Img(fBorder, Spr("r0926_circle"), PetGold, Image.Type.Simple).raycastTarget = false;
            var formPhoto = PetPhoto(photoRow.transform, "Photo0926", new Vector2(0, 0.5f), new Vector2(158, 0), 300);
            var species = FindOrCreate(photoRow.transform, "Species0926");
            SetRect(RT(species), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(366, 62), new Vector2(250, 92));
            Img(species, Spr("r0926_pill"), new Color(PetGold.r, PetGold.g, PetGold.b, 0.16f), Image.Type.Sliced, 64f / 46f).raycastTarget = false;
            var speciesText = PetText(species.transform, "Text0926", "강아지", 42, PetGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Stretch(speciesText.rectTransform);
            var retake = FindOrCreate(photoRow.transform, "Retake0926");
            SetRect(RT(retake), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(366, -62), new Vector2(330, 112));
            var rImg = Img(retake, Spr("r0926_pill"), new Color(1, 1, 1, 0.1f), Image.Type.Sliced, 64f / 56f);
            rImg.raycastTarget = true;
            var rIc = FindOrCreate(retake.transform, "Icon0926");
            var rIcImg = Img(rIc, Spr("r0926_i_cam"), Ink, Image.Type.Simple);
            rIcImg.raycastTarget = false; rIcImg.preserveAspect = true;
            SetRect(RT(rIc), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(40, 0), new Vector2(52, 52));
            var rLabel = PetText(retake.transform, "Label0926", "다시 찍기", 40, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            var rlr = rLabel.rectTransform;
            rlr.anchorMin = Vector2.zero; rlr.anchorMax = Vector2.one; rlr.offsetMin = new Vector2(96, 0); rlr.offsetMax = new Vector2(-28, 0);
            PetWire(retake, rImg, modal.Retake);
            // 이름 · 나이 · 성별 · 에피소드
            // 12-13 대표님 「'이름' 옆에 그냥 바로 '나이' 입력하도록 … 쓸데없이 아랫칸으로 내리지 않아도」 — 이름 · 나이를 한 줄에 (이름은 남는 폭 · 나이는 숫자 두 자리 + 「살」)
            var nameAge = FindOrCreate(fContent, "NameAge0926");
            nameAge.transform.SetAsLastSibling();
            nameAge.transform.localScale = Vector3.one;
            var nhl = Ensure<HorizontalLayoutGroup>(nameAge);
            nhl.spacing = PetNameAgeGap; nhl.padding = new RectOffset(0, 0, 0, 0); nhl.childAlignment = TextAnchor.UpperLeft;
            nhl.childControlWidth = true; nhl.childControlHeight = true; nhl.childForceExpandWidth = false; nhl.childForceExpandHeight = false;
            EditorUtility.SetDirty(nhl);
            foreach (var n in new[] { "F_name", "F_age" })   // 예전 장면 — 아랫줄에 따로 있던 칸을 이 줄 안으로 옮긴다 (새로 만들면 칸이 둘씩 된다)
            {
                var old = fContent.Find(n);
                if (old != null) old.SetParent(nameAge.transform, false);
            }
            var nameGroup = PeGroup(nameAge.transform, "F_name", K("이름"));
            var nle = Ensure<LayoutElement>(nameGroup.gameObject);
            nle.minWidth = 0; nle.preferredWidth = -1; nle.flexibleWidth = 1;
            EditorUtility.SetDirty(nle);
            var nameIn = PeInput(nameGroup, "Input", 140, K("우리 아이 이름"), false, R0926PetModal.NameMax, InputField.ContentType.Standard, TouchScreenKeyboardType.Default);
            var ageGroup = PeGroup(nameAge.transform, "F_age", K("나이"));
            var agle = Ensure<LayoutElement>(ageGroup.gameObject);
            agle.minWidth = PetAgeInputW + PetAgeGap + PetAgeUnitW; agle.preferredWidth = agle.minWidth; agle.flexibleWidth = 0;
            EditorUtility.SetDirty(agle);
            var ageRow = FindOrCreate(ageGroup, "AgeRow0926");
            ageRow.transform.SetSiblingIndex(1);
            var ahl = Ensure<HorizontalLayoutGroup>(ageRow);
            ahl.spacing = PetAgeGap; ahl.padding = new RectOffset(0, 0, 0, 0);
            ahl.childControlWidth = true; ahl.childControlHeight = true; ahl.childForceExpandWidth = false; ahl.childForceExpandHeight = true;
            EditorUtility.SetDirty(ahl);
            Ensure<LayoutElement>(ageRow).preferredHeight = 140;
            var ageIn = PeInput(ageRow.transform, "Input", 140, K("숫자"), false, 2, InputField.ContentType.IntegerNumber, TouchScreenKeyboardType.NumberPad);
            ageIn.keyboardType = TouchScreenKeyboardType.NumberPad;
            EditorUtility.SetDirty(ageIn);
            var ale = Ensure<LayoutElement>(ageIn.gameObject);
            ale.preferredWidth = PetAgeInputW; ale.flexibleWidth = 0;
            EditorUtility.SetDirty(ale);
            var unit = PetText(ageRow.transform, "Unit0926", "살", 46, Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            unit.transform.SetAsLastSibling();
            var ule = Ensure<LayoutElement>(unit.gameObject);
            ule.preferredWidth = PetAgeUnitW; ule.flexibleWidth = 1;
            EditorUtility.SetDirty(ule);
            var genderGroup = PeGroup(fContent, "F_gender", K("성별"));
            var gRow = FindOrCreate(genderGroup, "GenderRow0926");
            gRow.transform.SetSiblingIndex(1);
            var ghl = Ensure<HorizontalLayoutGroup>(gRow);
            ghl.spacing = 24; ghl.padding = new RectOffset(0, 0, 0, 0);
            ghl.childControlWidth = true; ghl.childControlHeight = true; ghl.childForceExpandWidth = true; ghl.childForceExpandHeight = true;
            EditorUtility.SetDirty(ghl);
            Ensure<LayoutElement>(gRow).preferredHeight = 130;
            var chips = new Image[2];
            var chipLabels = new Text[2];
            string[] gNames = { "Male0926", "Female0926" }, gWords = { "남아", "여아" };
            UnityAction[] gCalls = { modal.PickMale, modal.PickFemale };
            for (int i = 0; i < 2; i++)
            {
                var chip = FindOrCreate(gRow.transform, gNames[i]);
                chip.transform.SetSiblingIndex(i);
                chips[i] = Img(chip, Spr("r0926_pill"), new Color(1, 1, 1, 0.08f), Image.Type.Sliced, 64f / 65f);
                chips[i].raycastTarget = true;
                chipLabels[i] = PetText(chip.transform, "Label0926", gWords[i], 46, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
                Stretch(chipLabels[i].rectTransform);
                PetWire(chip, chips[i], gCalls[i]);
            }
            var epGroup = PeGroup(fContent, "F_episode", K("반려동물과의 에피소드"));
            var epIn = PeInput(epGroup, "Input", 330, K("우리 아이와 있었던 일을 10자 이상 써 주세요"), true, R0926PetModal.EpisodeMax, InputField.ContentType.Standard, TouchScreenKeyboardType.Default);
            var count = PetText(epGroup, "Count0926", "0자 · 10자 이상 써 주세요", 38, Muted, TextAnchor.MiddleRight, FontStyle.Normal);
            count.transform.SetAsLastSibling();
            Ensure<LayoutElement>(count.gameObject).preferredHeight = 52;
            // 안내 줄 · 「인증 완료」
            var msg = PetText(fCard.transform, "Message0926", "", 40, PetWarn, TextAnchor.MiddleCenter, FontStyle.Normal);
            SetRect(msg.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, PeSaveY + PeSaveH + 12), new Vector2(-2 * UP, PeMsgH));
            var save = FindOrCreate(fCard.transform, "Save0926");
            save.transform.SetAsLastSibling();
            SetRect(RT(save), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, PeSaveY), new Vector2(-2 * UP, PeSaveH));
            var saveLabelGo = FindOrCreate(save.transform, "Label0926");
            Stretch(RT(saveLabelGo));
            var saveLabel = Txt(saveLabelGo, "인증 완료", 46, Dark, TextAnchor.MiddleCenter, FontStyle.Bold);
            PillButton(save, true);
            saveLabel.fontSize = 46;
            var saveImg = save.GetComponent<Image>();
            PetWire(save, saveImg, modal.Save);
            // 「수정 → 저장」 핑크 (11-17 규칙)
            var mark = Ensure<R0926EditMark>(form);
            var mso = new SerializedObject(mark);
            mso.FindProperty("ringSprite").objectReferenceValue = Spr("r0926_pill_ring");
            mso.FindProperty("saveImage").objectReferenceValue = saveImg;
            mso.FindProperty("saveLabel").objectReferenceValue = saveLabel;
            mso.ApplyModifiedPropertiesWithoutUndo();
            PetMirror(root, form, new[] { nameIn, ageIn, epIn }, log);

            // ── 완료 ──
            var done = PetStep(panel.transform, "Done0926", true);
            var dCard = PetDialog(done.transform, 1200f);   // 12-12 닮은 견종 두 줄만큼 1060 → 1200
            // 12-03 대표님 「노란색 별표 느낌 … 인스타그램 … 별모양 인장」 — 완료 창에도 같은 인장을 크게 (예전: 분홍 동그라미 + 체크 · 이름 형광펜)
            var check = FindOrCreate(dCard.transform, "Check0926");
            SetRect(RT(check), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -200), new Vector2(250, 250));
            var sealImg = Img(check, Spr("r0926_petseal_l"), Color.white, Image.Type.Simple);
            sealImg.raycastTarget = false; sealImg.preserveAspect = true;
            var checkIc = check.transform.Find("Icon0926");
            if (checkIc != null) Object.DestroyImmediate(checkIc.gameObject);
            Row(PetText(dCard.transform, "Title0926", "인증 완료!", 62, Ink, TextAnchor.MiddleCenter, FontStyle.Bold).gameObject, -350, 100);
            var dName = PetText(dCard.transform, "Name0926", "", 76, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Row(dName.gameObject, -470, 120);
            var oldDoneMark = dCard.transform.Find("PetMark0926");
            if (oldDoneMark != null) Object.DestroyImmediate(oldDoneMark.gameObject);
            // 12-12 닮은 견종 — 「푸들을 48% 닮았어요」 + 프로필에서 공유 안내 (견종을 모르면 글이 비어 자리만 남는다)
            var dBreed = PetText(dCard.transform, "Breed0926", "", 50, PetGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            dBreed.resizeTextForBestFit = true; dBreed.resizeTextMinSize = 34; dBreed.resizeTextMaxSize = 50;
            Row(dBreed.gameObject, -596, 76);
            var dHint = PetText(dCard.transform, "ShareHint0926", "", 36, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            dHint.resizeTextForBestFit = true; dHint.resizeTextMinSize = 28; dHint.resizeTextMaxSize = 36;
            Row(dHint.gameObject, -672, 56);
            var dBody = PetText(dCard.transform, "Body0926", "이제 추가 · 보물찾기 · 메세지를\n모두 쓸 수 있어요.\n프로필 아이디 옆에 노란 인장이 붙어요", 44, Muted, TextAnchor.UpperCenter, FontStyle.Normal);
            dBody.lineSpacing = 1.15f;
            Row(dBody.gameObject, -752, 200);
            var ok = PetButton(dCard.transform, "Ok0926", "확인", true, modal.DoneOk, true);
            SetRect(RT(ok), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(-2 * UP, 150));

            // ── 나의 반려동물 — 기입한 내용 + 내 아이디 QR 스티커 ──
            var my = PetStep(panel.transform, "MyPet0926", true);
            var mCard = PetFrame(my.transform);
            PetClose(mCard.transform, modal.Later);
            // 12-05 밤 대표님 「아이디 옆 배지 버튼 눌렀을 때도 좌측상단에 뒤로가기 버튼 만들어주고 이 역시 좌측에서 우측으로 스와이프하면 이전 페이지로(프로필페이지)」 —
            // 프로필에서 연 카드는 닫기(X)가 아니라 뒤로(‹) · 오른쪽으로 밀면 카드가 손가락을 따라 나가며 프로필로 (뒤로가기 키도 같은 버튼)
            PetBack(mCard.transform);
            var swipe = Ensure<R0926SwipeClose>(my);
            var swo = new SerializedObject(swipe);
            swo.FindProperty("page").objectReferenceValue = RT(my);
            swo.FindProperty("dim").objectReferenceValue = my.transform.Find("Dim0926")?.GetComponent<Image>();
            swo.FindProperty("back").objectReferenceValue = mCard.transform.Find("Close0926")?.GetComponent<Button>();
            swo.ApplyModifiedPropertiesWithoutUndo();
            var myTitle = PetText(mCard.transform, "Title0926", "나의 반려동물", 54, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            Row(myTitle.gameObject, -64, 120);
            myTitle.resizeTextForBestFit = true; myTitle.resizeTextMinSize = 38; myTitle.resizeTextMaxSize = 54;   // 긴 아이디 — 「ㅇㅇ님의 반려동물」
            var mtr = myTitle.rectTransform;
            mtr.offsetMin = new Vector2(190, mtr.offsetMin.y); mtr.offsetMax = new Vector2(-190, mtr.offsetMax.y);   // 왼쪽 위 X 를 피해
            EditorUtility.SetDirty(mtr);
            // 12-12 대표님 「우리아이카드 발생했을 때 우측상단에 공유버튼 만들어주면 좋을 것 같은데?」 — 왼쪽 위 ‹ 와 짝 (프로필 공유와 같은 그림).
            // 내 카드만(남의 아이는 공유 링크를 만들 수 없다 — mineOnly). 예전 가운데 「닮은 견종 카드 공유」 단추는 이 자리로 옮겨 끈다
            var shareTop = FindOrCreate(mCard.transform, "ShareTop0926");
            shareTop.transform.SetAsLastSibling();
            SetRect(RT(shareTop), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-52, -52), new Vector2(133, 133));
            var stBg = Img(shareTop, Spr("r0926_circle"), new Color(1, 1, 1, 0f), Image.Type.Simple);
            stBg.raycastTarget = true;
            var stIc = FindOrCreate(shareTop.transform, "Icon0926");
            var stImg = Img(stIc, Spr("r0926_i_share"), Ink, Image.Type.Simple);
            stImg.raycastTarget = false; stImg.preserveAspect = true;
            SetRect(RT(stIc), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64, 64));
            PetWire(shareTop, stBg, modal.ShareCard);
            var mContent = HuntScroll(mCard.transform, "View0926", out var mView, out var mScroll);
            var mvr = RT(mView);
            mvr.offsetMin = new Vector2(0, 40); mvr.offsetMax = new Vector2(0, -200);
            // 12-12 저녁 대표님 「QR 안보여주고 바로 성격분석해서 카드 보여주는 게 앞면에 바로 나오면 될 것 같거든? (뒷면필요x)」 —
            // 사진 · 이름 · 강아지 · 3살 · 남아 · 닮은 견종 · 이야기를 성격 카드 한 장(PetCard0926) 안으로 (Redesign0926ApplyPetCard)
            var pcParts = PetCardFront(mCard, mContent);
            var myPhoto = pcParts.photo; var myName = pcParts.name; var myFacts = pcParts.facts; var myEpisode = pcParts.episode;
            var brBox = pcParts.breedBox; var brTitle = pcParts.breedTitle;
            var brRows = pcParts.rows; var brNames = pcParts.names; var brPcts = pcParts.pcts; var brFills = pcParts.fills;
            var oldShare = mContent.Find("Share0926");
            if (oldShare != null) oldShare.gameObject.SetActive(false);   // → 오른쪽 위 ShareTop0926
            // 12-12 대표님 「강아지 인증하는 것도 우팡앱 배경 디자인에 맞게 … 내 프로필 QR로 정리」 — 회색으로 보이던 흰 종이 스티커 대신
            // 다른 칸과 같은 짙은 칸 하나: 「내 프로필 QR」 머리 · 흰 QR 판 · 아이디 + 인장 · 한 줄. QR 판만 물방울 모드에서도 흰색 그대로(찍히게)
            // 같은 날 저녁 「QR과 인디케이터 사이에 쓸데없이 여백이 많은데」 — 판을 QR(440)에 붙여 476 (꺾쇠 틀이 QR 에 18 만큼 붙는다) · 칸도 그만큼 줄인다.
            // 이어서 「내 프로필 QR이 필요할까? … 다 온라인 공유일텐데」 — 칸은 만들어 두되 끈다(되살리려면 켜고 mineOnly · myQr 연결)
            var sticker = FindOrCreate(mContent, "Sticker0926");
            sticker.transform.SetAsLastSibling();
            Ensure<LayoutElement>(sticker).preferredHeight = 916;
            var paper = FindOrCreate(sticker.transform, "Paper0926");
            SetRect(RT(paper), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            Img(paper, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 40f).raycastTarget = false;
            var pPaw = FindOrCreate(paper.transform, "Paw0926");
            var pPawImg = Img(pPaw, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
            pPawImg.raycastTarget = false; pPawImg.preserveAspect = true;
            SetRect(RT(pPaw), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(52, -46), new Vector2(56, 56));
            var qrHead = PetText(paper.transform, "Head0926", "내 프로필 QR", 40, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            SetRect(qrHead.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(124, -42), new Vector2(-176, 64));
            // 12-12 대표님 「배경 자체가 좀 어두우니 흰색으로 QR을 보이게 하고 가운데 강아지 사진 넣고 … 주변에 인디케이터 발생하는 것처럼」 —
            // 흰 판을 걷고 짙은 칸 위에 흰 QR(R0926QrGlow.WhiteModules) · 가운데 금빛 테두리 사진(서버 QR 은 오류 복원 H) ·
            // 둘레에 반려동물 스캐너와 같은 흰 꺾쇠 틀(r0926_scan_frame)이 오므라들며 나타나고 숨 쉬듯 · 옅은 테두리가 바깥으로 번진다 (QR 은 가만히)
            var tile = FindOrCreate(paper.transform, "Tile0926");
            tile.transform.SetSiblingIndex(Mathf.Min(paper.transform.childCount - 1, qrHead.transform.GetSiblingIndex() + 1));
            SetRect(RT(tile), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -170), new Vector2(476, 476));
            Img(tile, Spr("r0926_pill"), new Color(1, 1, 1, 0f), Image.Type.Sliced, 64f / 40f).raycastTarget = false;   // 흰 판 없음 — 칸 바탕(짙은 남색)이 QR 바탕
            Ensure<R0926KeepSolid>(tile);
            var oldQr = paper.transform.Find("Qr0926");   // 예전 스티커는 종이 바로 아래에 QR 이 있었다 — 판 안으로 옮긴다
            if (oldQr != null) oldQr.SetParent(tile.transform, false);
            var ripples = new Object[2]; var rippleImgs = new Object[2];
            for (int i = 0; i < 2; i++)
            {
                var rp = FindOrCreate(tile.transform, "Ripple" + i + "0926");
                rp.transform.SetSiblingIndex(i);
                SetRect(RT(rp), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-24, -24));
                var ri = Img(rp, Spr("r0926_pill_ring"), new Color(1, 1, 1, 0f), Image.Type.Sliced, 64f / 60f);
                ri.raycastTarget = false;
                ripples[i] = RT(rp); rippleImgs[i] = ri;
            }
            var qFrame = FindOrCreate(tile.transform, "Frame0926");
            qFrame.transform.SetSiblingIndex(2);
            qFrame.transform.localScale = Vector3.one;
            var qfr = RT(qFrame);
            qfr.anchorMin = Vector2.zero; qfr.anchorMax = Vector2.one; qfr.pivot = new Vector2(0.5f, 0.5f);
            qfr.offsetMin = new Vector2(-ScanFrameOut, -ScanFrameOut); qfr.offsetMax = new Vector2(ScanFrameOut, ScanFrameOut);
            EditorUtility.SetDirty(qfr);
            var qFrameImg = Img(qFrame, Spr("r0926_scan_frame"), Color.white, Image.Type.Sliced, 1f);
            qFrameImg.raycastTarget = false; qFrameImg.fillCenter = true;
            var qrGo = FindOrCreate(tile.transform, "Qr0926");
            qrGo.transform.SetSiblingIndex(3);
            SetRect(RT(qrGo), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(440, 440));
            var qr = Ensure<RawImage>(qrGo);
            qr.raycastTarget = false;
            EditorUtility.SetDirty(qr);
            var center = FindOrCreate(tile.transform, "Center0926");
            center.transform.SetAsLastSibling();
            SetRect(RT(center), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(124, 124));
            Img(center, Spr("r0926_circle"), Card, Image.Type.Simple).raycastTarget = false;   // QR 칸과 사진 사이 짙은 띠 (칸이 사진에 닿지 않게)
            var cRing = FindOrCreate(center.transform, "Ring0926");
            cRing.transform.SetSiblingIndex(0);
            SetRect(RT(cRing), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(108, 108));
            Img(cRing, Spr("r0926_circle"), PetGold, Image.Type.Simple).raycastTarget = false;
            var qrPhoto = PetPhoto(center.transform, "Photo0926", new Vector2(0.5f, 0.5f), Vector2.zero, 96);
            var glow = Ensure<R0926QrGlow>(tile);
            var gso2 = new SerializedObject(glow);
            gso2.FindProperty("frame").objectReferenceValue = qfr;
            gso2.FindProperty("frameImage").objectReferenceValue = qFrameImg;
            gso2.FindProperty("photoSource").objectReferenceValue = myPhoto;
            gso2.FindProperty("photo").objectReferenceValue = qrPhoto;
            SetArray(gso2.FindProperty("ripples"), ripples);
            SetArray(gso2.FindProperty("rippleImages"), rippleImgs);
            gso2.ApplyModifiedPropertiesWithoutUndo();
            var myId = PetText(paper.transform, "Id0926", "", 54, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            // 아이디 + 인장이 칸 가운데 오게 — 인장 자리(글자 크기의 1.09배 ≈ 60)만큼 글 칸을 왼쪽으로
            SetRect(myId.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-30, -708), new Vector2(900, 84));
            myId.resizeTextForBestFit = true; myId.resizeTextMinSize = 34; myId.resizeTextMaxSize = 54;
            var myIdMark = PetMarkFor(myId, false, null);
            var qrNote = PetText(paper.transform, "Note0926", "QR 을 찍으면 우팡 앱에서 내 프로필이 열려요", 36, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            SetRect(qrNote.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 52), new Vector2(-104, 64));
            sticker.SetActive(false);
            var redo = PetButton(mContent, "Redo0926", "다시 인증하기", false, modal.Redo, false);
            Loc(redo.transform.Find("Label0926").gameObject, "다시 인증하기", "Verify again", "もう一度認証する", "重新认证", "Verificar de nuevo");   // 12-12 카드 번역
            redo.transform.SetAsLastSibling();
            Ensure<LayoutElement>(redo).preferredHeight = 130;
            // 12-13 대표님 「인증 완료되면 바로 축하모션 발생하면서 카드가 짜잔 … 보물찾기에서 보물찾았을 때의 모션 … '우리 아이의 견BTI가 도착했어요' 라는 안내와 함께」 —
            // 인증이 끝나면 완료 창(Done0926) 대신 이 카드가 보물찾기 축하처럼 솟으며 뒤집혀 앞면 (R0926PetReveal · 그림은 보물찾기 축하와 같은 것)
            var petReveal = PetRevealParts(my, mCard, myTitle, mScroll);

            // ── 연결 ──
            var so = new SerializedObject(modal);
            void S(string n, Object v) { so.FindProperty(n).objectReferenceValue = v; }
            S("panel", panel); S("panelGroup", panelGroup); S("mainGroup", mainGroup); S("gate", gate);
            SetArray(so.FindProperty("wideCards"), RT(fCard), RT(mCard));
            SetArray(so.FindProperty("fitCards"), RT(iCard), RT(dCard));
            S("intro", intro); S("introTitle", iTitle); S("introBody", iBody); S("goLabel", go.transform.Find("Label0926").GetComponent<Text>()); S("paw", RT(paw));
            S("scan", scan); S("scanRoot", RT(scan)); S("window", RT(window));
            SetArray(so.FindProperty("shades"), shades[0], shades[1], shades[2], shades[3]);
            S("sweep", RT(sweep)); S("deco", decoGroup);
            SetArray(so.FindProperty("corners"), corners[0], corners[1], corners[2], corners[3]);
            SetArray(so.FindProperty("cornerImages"), cornerImgs[0], cornerImgs[1], cornerImgs[2], cornerImgs[3]);
            S("freeze", freeze); S("flash", flashImg); S("scanStatus", statusText);
            S("frame", frameImg); S("guide", guideText);
            so.FindProperty("windowReserve").floatValue = 760f;
            so.FindProperty("sweepSeconds").floatValue = 3.6f;      // 12-07 대표님 「위아래 왔다갔다하는 애니메이션 천천히」 — 1.8 → 3.6 초
            so.FindProperty("windowMax").floatValue = 1240f;        // 12-07 대표님 「스캐너 사이즈 더 크면」 — 1000 → 1240
            so.FindProperty("windowSideMargin").floatValue = 80f;   // 120 → 80 (꺾쇠 틀 40 + 바깥 40)   // 제목 위로 요령 한 줄이 늘어 — 가로 화면에서 제목이 위 끝에 닿지 않게 (620 → 760)
            S("form", form); S("formGroup", formGroup); S("formScroll", fScroll); S("formPhoto", formPhoto); S("speciesLabel", speciesText);
            S("nameInput", nameIn); S("ageInput", ageIn); S("episodeInput", epIn); S("genderArea", RT(gRow));
            SetArray(so.FindProperty("genderChips"), chips[0], chips[1]);
            SetArray(so.FindProperty("genderLabels"), chipLabels[0], chipLabels[1]);
            S("episodeCount", count); S("formMessage", msg); S("saveImage", saveImg); S("saveLabel", saveLabel); S("editMark", mark);
            S("done", done); S("doneCheck", RT(check)); S("doneName", dName);
            S("myPet", my); S("myTitle", myTitle); SetArray(so.FindProperty("mineOnly"), redo, shareTop); S("myScroll", mScroll); S("myPhoto", myPhoto); S("myName", myName); S("myFacts", myFacts); S("myEpisode", myEpisode);
            S("myId", null); S("myIdMark", null); S("myQr", null); S("myQrNote", null);   // QR 칸은 꺼 둔다 — 비우면 QR 을 받으러 가지도 않는다
            S("breedBox", brBox); S("breedTitle", brTitle);
            SetArray(so.FindProperty("breedRows"), brRows); SetArray(so.FindProperty("breedNames"), brNames);
            SetArray(so.FindProperty("breedPcts"), brPcts); SetArray(so.FindProperty("breedFills"), brFills);
            S("shareLabel", null); S("shareIcon", stImg);
            S("doneBreed", dBreed); S("doneShareHint", dHint); S("petCard", pcParts.card);
            S("reveal", petReveal);
            so.ApplyModifiedPropertiesWithoutUndo();

            var gso = new SerializedObject(gate);
            gso.FindProperty("modal").objectReferenceValue = modal;
            gso.FindProperty("guide").objectReferenceValue = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
            var marker = Find(root, "Redesign0926Marker");
            gso.FindProperty("sky").objectReferenceValue = marker != null ? marker.GetComponent<R0926SkyWeather>() : null;
            var hold = new List<Object>();
            foreach (var n in new[] { "FullProfilePanel/ProfileEdit0926", "PhotoCrop0926", "Busy0926", "Fixpage", "ChatRoomPanel", "AskAISheet0926" })
            {
                int cut = n.IndexOf('/');
                var top = Find(root, cut < 0 ? n : n.Substring(0, cut));
                var h = top != null && cut >= 0 ? top.transform.Find(n.Substring(cut + 1))?.gameObject : top;
                if (h != null) hold.Add(h); else log.Add("반려동물 인증: 미룰 창 없음 " + n);
            }
            SetArray(gso.FindProperty("holdOff"), hold.ToArray());
            gso.ApplyModifiedPropertiesWithoutUndo();

            intro.SetActive(false); scan.SetActive(false); form.SetActive(false); done.SetActive(false); my.SetActive(false);
            panel.SetActive(false);
            log.Add("pet modal ok");
        }

        // ── 부품 ────────────────────────────────────────────

        // 인증 직후 카드 짜잔 (12-13) — 보물찾기 축하(HuntCelebrate)와 같은 그림 · 같은 꽃가루.
        // 단계(MyPet0926) 아래: Dim0926 위에 RevealBack0926(어둠 한 겹 · 빛줄기 둘 · 번짐) → 카드 → RevealFront0926(꽃가루 · 번쩍)
        // 카드 안: Arrive0926(제목 자리 금색 안내) · RevealShine0926(반짝임 — 카드 안쪽만) · RevealBackFace0926(금박 뒷면 · 노란 별 인장 — 맨 위)
        private static R0926PetReveal PetRevealParts(GameObject step, GameObject card, Text title, ScrollRect scroll)
        {
            GameObject Layer(Transform parent, string name, Sprite sp, Color c, Vector2 size)
            {
                var g = FindOrCreate(parent, name);
                g.transform.localScale = Vector3.one;
                SetRect(RT(g), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
                var im = Img(g, sp, c, Image.Type.Simple);
                im.raycastTarget = false; im.preserveAspect = true;
                return g;
            }

            var back = FindOrCreate(step.transform, "RevealBack0926");
            back.transform.SetSiblingIndex(1);
            back.transform.localScale = Vector3.one;
            Stretch(RT(back));
            var shade = FindOrCreate(back.transform, "Shade0926");
            shade.transform.SetSiblingIndex(0);
            Stretch(RT(shade));
            var shadeImg = Img(shade, null, new Color(0.02f, 0.02f, 0.04f, 0f), Image.Type.Simple);
            shadeImg.raycastTarget = false;
            var rays = Layer(back.transform, "Rays0926", Spr("r0926_rays"), new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0f), new Vector2(1500, 1500));
            var rays2 = Layer(back.transform, "Rays20926", Spr("r0926_rays"), new Color(HuntAmber.r, HuntAmber.g, HuntAmber.b, 0f), new Vector2(1020, 1020));
            RT(rays2).localEulerAngles = new Vector3(0, 0, 13f);
            var glow = Layer(back.transform, "Glow0926", Spr("r0926_glow"), new Color(1f, 0.82f, 0.45f, 0f), new Vector2(900, 900));

            var arrive = PetText(card.transform, "Arrive0926", "우리 아이의 견BTI가 도착했어요", 56, PetGold, TextAnchor.MiddleCenter, FontStyle.Bold);
            Row(arrive.gameObject, -64, 120);
            arrive.resizeTextForBestFit = true; arrive.resizeTextMinSize = 36; arrive.resizeTextMaxSize = 56;
            arrive.raycastTarget = false;
            var arr = arrive.rectTransform;
            arr.offsetMin = new Vector2(170, arr.offsetMin.y); arr.offsetMax = new Vector2(-170, arr.offsetMax.y);   // 왼쪽 위 ‹ · 오른쪽 위 공유를 피해
            EditorUtility.SetDirty(arr);
            arrive.gameObject.SetActive(false);

            var clip = FindOrCreate(card.transform, "RevealShine0926");
            clip.transform.SetAsLastSibling();
            Stretch(RT(clip));
            RT(clip).offsetMin = new Vector2(24, 24); RT(clip).offsetMax = new Vector2(-24, -24);   // 둥근 모서리 밖으로 새지 않게
            Ensure<RectMask2D>(clip);
            var shine = Layer(clip.transform, "Shine0926", Spr("r0926_shine"), new Color(1f, 1f, 1f, 0.22f), new Vector2(210, 4200));
            RT(shine).localEulerAngles = new Vector3(0, 0, -22f);
            RT(shine).anchoredPosition = new Vector2(-4000, 0);
            shine.GetComponent<Image>().preserveAspect = false;

            var face = FindOrCreate(card.transform, "RevealBackFace0926");
            face.transform.SetAsLastSibling();
            face.transform.localScale = Vector3.one;
            Stretch(RT(face));
            Img(face, Spr("r0926_pill"), CardBg, Image.Type.Sliced, 64f / 104f).raycastTarget = false;   // 금박 카드는 가운데가 비친다 — 밑에 카드와 같은 짙은 판 (앞면 글씨가 비치지 않게)
            Ensure<R0926SkinIgnore>(face);   // 창 꾸밈(R0926WindowFill)이 창을 다 덮는 같은 색 판을 「창 바탕」으로 보고 지우지 않게 — 뒷면 · 금박 · 인장은 제 모양 그대로
            var foil = FindOrCreate(face.transform, "Foil0926");
            foil.transform.SetSiblingIndex(0);
            foil.transform.localScale = Vector3.one;
            Stretch(RT(foil));
            Img(foil, Spr("r0926_card"), Color.white, Image.Type.Sliced, 1.5625f).raycastTarget = false;
            Layer(face.transform, "Rays0926", Spr("r0926_rays"), new Color(HuntGold.r, HuntGold.g, HuntGold.b, 0.22f), new Vector2(1300, 1300));
            Layer(face.transform, "Seal0926", Spr("r0926_petseal_l"), Color.white, new Vector2(460, 460));
            face.SetActive(false);

            var front = FindOrCreate(step.transform, "RevealFront0926");
            front.transform.SetAsLastSibling();
            front.transform.localScale = Vector3.one;
            Stretch(RT(front));
            var fx = FindOrCreate(front.transform, "Fx0926");
            fx.transform.SetSiblingIndex(0);
            Stretch(RT(fx));
            var flash = FindOrCreate(front.transform, "Flash0926");
            flash.transform.SetAsLastSibling();
            Stretch(RT(flash));
            var flashImg = Img(flash, null, new Color(1f, 0.97f, 0.88f, 0f), Image.Type.Simple);
            flashImg.raycastTarget = false;

            var rv = Ensure<R0926PetReveal>(step);
            var so = new SerializedObject(rv);
            void S(string n, Object v) { so.FindProperty(n).objectReferenceValue = v; }
            var cardGroup = Ensure<CanvasGroup>(card);   // 솟기 전엔 투명 (크기 0 은 카드 안 스크롤을 깨뜨린다)
            cardGroup.alpha = 1f; cardGroup.interactable = true; cardGroup.blocksRaycasts = true;
            EditorUtility.SetDirty(cardGroup);
            S("card", RT(card)); S("cardGroup", cardGroup); S("scroll", scroll); S("backFace", face); S("shade", shadeImg);
            S("rays", RT(rays)); S("rays2", RT(rays2)); S("glow", RT(glow)); S("shine", RT(shine));
            S("title", title); S("headline", arrive); S("fx", RT(fx)); S("flash", flashImg);
            S("confettiRound", Spr("r0926_circle")); S("glintSprite", Spr("r0926_glint")); S("coinSprite", Spr("r0926_coin"));
            so.ApplyModifiedPropertiesWithoutUndo();
            return rv;
        }

        // 한 단계(소개 · 스캐너 · 소개 쓰기 · 완료 · 나의 반려동물) — 화면 가득, 필요하면 어두운 바탕
        private static GameObject PetStep(Transform panel, string name, bool dim)
        {
            var s = FindOrCreate(panel, name);
            s.transform.SetAsLastSibling();
            s.transform.localScale = Vector3.one;
            Stretch(RT(s));
            s.SetActive(true);
            if (dim)
            {
                var d = FindOrCreate(s.transform, "Dim0926");
                d.transform.SetSiblingIndex(0);
                Stretch(RT(d));
                Img(d, null, new Color(0, 0, 0, 0.55f), Image.Type.Simple).raycastTarget = true;   // 뒤를 누르지 못하게 (바깥 누르기로 닫지 않는다)
            }
            return s;
        }

        // 가운데 대화상자 카드
        private static GameObject PetDialog(Transform step, float h)
        {
            var c = FindOrCreate(step, "Card0926");
            c.transform.SetAsLastSibling();
            c.transform.localScale = Vector3.one;
            SetRect(RT(c), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(-2 * PetDialogSide, h));
            Img(c, Spr("r0926_pill"), CardBg, Image.Type.Sliced, 64f / CardRadius).raycastTarget = true;
            return c;
        }

        // 목록 창과 같은 틀 (도크 윗선 ~ 위 250 — ClipSheets · 프로필 카드와 같은 값)
        private static GameObject PetFrame(Transform step)
        {
            var c = FindOrCreate(step, "Card0926");
            c.transform.SetAsLastSibling();
            c.transform.localScale = Vector3.one;
            var rt = RT(c);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(CardSide, DockBottom + DockHeight + 10 + SheetOverDock); rt.offsetMax = new Vector2(-CardSide, -SheetGapTall);
            EditorUtility.SetDirty(rt);
            Img(c, Spr("r0926_pill"), CardBg, Image.Type.Sliced, 64f / 104f).raycastTarget = true;
            var si = Ensure<R0926SafeInset>(c);
            si.SetEdge(R0926SafeInset.Edge.Bottom, R0926SafeInset.Mode.Stretch);
            var sso = new SerializedObject(si);
            sso.FindProperty("trim").floatValue = BottomTrim;
            sso.ApplyModifiedPropertiesWithoutUndo();
            return c;
        }

        // 왼쪽 위 X (12-01 대표님 메시지 8 — 모달 닫기는 왼쪽 위) — 뒤로가기도 이것
        private static void PetClose(Transform card, UnityAction call)
        {
            var x = FindOrCreate(card, "Close0926");
            x.transform.SetAsLastSibling();
            SetRect(RT(x), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(52, -52), new Vector2(133, 133));
            var img = Img(x, Spr("r0926_circle"), new Color(1, 1, 1, 0.12f), Image.Type.Simple);
            img.raycastTarget = true;
            var ic = FindOrCreate(x.transform, "Icon0926");
            var icImg = Img(ic, Spr("r0926_i_close"), Ink, Image.Type.Simple);
            icImg.raycastTarget = false; icImg.preserveAspect = true;
            SetRect(RT(ic), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            PetWire(x, img, call);
            Ensure<ClickButtonOnBack>(x);
        }

        // 왼쪽 위 X 를 뒤로(‹)로 — 앞 화면(프로필 · 편집)으로 돌아가는 장. 동그라미 없이 다른 장의 ‹ 줄(SubHead)과 같은 그림 · 크기, 누르는 자리는 그대로
        private static void PetBack(Transform card)
        {
            var x = card.Find("Close0926");
            if (x == null) return;
            var bg = x.GetComponent<Image>();
            if (bg != null) { bg.color = new Color(1, 1, 1, 0f); bg.raycastTarget = true; EditorUtility.SetDirty(bg); }
            var ic = x.Find("Icon0926");
            var icImg = ic != null ? ic.GetComponent<Image>() : null;
            if (icImg == null) return;
            icImg.sprite = Spr("r0926_i_back");
            icImg.color = Ink;
            RT(ic.gameObject).sizeDelta = new Vector2(72, 72);
            EditorUtility.SetDirty(icImg);
        }

        private static Text PetText(Transform parent, string name, string text, float size, Color c, TextAnchor a, FontStyle st)
        {
            var go = FindOrCreate(parent, name);
            go.transform.localScale = Vector3.one;
            var t = Txt(go, text, size, c, a, st);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = false;
            EditorUtility.SetDirty(t);
            return t;
        }

        private static GameObject PetButton(Transform parent, string name, string label, bool primary, UnityAction call, bool back)
        {
            var b = FindOrCreate(parent, name);
            b.transform.localScale = Vector3.one;
            var lb = FindOrCreate(b.transform, "Label0926");
            Stretch(RT(lb));
            var t = Txt(lb, label, 44, primary ? Dark : Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            PillButton(b, primary);
            t.fontSize = 44;
            var img = b.GetComponent<Image>();
            img.pixelsPerUnitMultiplier = 64f / 70f;
            PetWire(b, img, call);
            if (back) Ensure<ClickButtonOnBack>(b);
            return b;
        }

        // 대화상자 아래 두 버튼 — 왼쪽 반 · 오른쪽 반
        private static void PetHalf(GameObject b, bool left)
        {
            var rt = RT(b);
            rt.anchorMin = new Vector2(left ? 0f : 0.5f, 0f); rt.anchorMax = new Vector2(left ? 0.5f : 1f, 0f); rt.pivot = new Vector2(0.5f, 0f);
            rt.offsetMin = new Vector2(left ? UP : 12f, 56f); rt.offsetMax = new Vector2(left ? -12f : -UP, 56f + 150f);
            EditorUtility.SetDirty(rt);
        }

        private static void PetWire(GameObject go, Graphic target, UnityAction call)
        {
            var b = Ensure<Button>(go);
            b.targetGraphic = target;
            b.transition = Selectable.Transition.None;
            ResetListeners(b);
            UnityEventTools.AddPersistentListener(b.onClick, call);
            EditorUtility.SetDirty(b);
        }

        // 둥근 사진 (원 마스크 + RawImage)
        private static RawImage PetPhoto(Transform parent, string name, Vector2 anchor, Vector2 pos, float size)
        {
            var m = FindOrCreate(parent, name);
            m.transform.SetAsLastSibling();
            SetRect(RT(m), anchor, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
            Img(m, Spr("r0926_circle"), new Color(0.12f, 0.13f, 0.15f, 1f), Image.Type.Simple).raycastTarget = false;
            Ensure<Mask>(m).showMaskGraphic = true;
            var pic = FindOrCreate(m.transform, "Pic0926");
            Stretch(RT(pic));
            var raw = Ensure<RawImage>(pic);
            raw.raycastTarget = false; raw.color = Color.white;
            EditorUtility.SetDirty(raw);
            return raw;
        }

        /// <summary>
        /// 아이디 오른쪽 노란 인장 (R0926PetMark) — 글자와 같은 부모 · 글자 다음 순서(위에 그려진다) · 레이아웃에서 빠진다.
        /// modal 을 주면 누를 수 있다 (그 사람의 반려동물 카드) — 창 안 장식은 null.
        /// </summary>
        private static R0926PetMark PetMarkFor(Text target, bool followGate, R0926PetModal modal)
        {
            var parent = target.transform.parent;
            var go = FindOrCreate(parent, "PetMark0926");
            go.transform.SetSiblingIndex(Mathf.Min(parent.childCount - 1, target.transform.GetSiblingIndex() + 1));
            go.transform.localScale = Vector3.one;
            Ensure<LayoutElement>(go).ignoreLayout = true;
            var img = Img(go, Spr("r0926_petseal"), Color.white, Image.Type.Simple);
            img.preserveAspect = true;
            img.raycastTarget = modal != null;
            var m = Ensure<R0926PetMark>(go);
            var so = new SerializedObject(m);
            so.FindProperty("target").objectReferenceValue = target;
            so.FindProperty("followGate").boolValue = followGate;
            so.FindProperty("clickable").boolValue = modal != null;
            so.FindProperty("modal").objectReferenceValue = modal;
            so.ApplyModifiedPropertiesWithoutUndo();
            return m;
        }

        // 키보드 위 입력줄 — 장소 추가 창과 같은 줄 (보물찾기 프로필 리뷰 칸과 같은 방법)
        private static void PetMirror(Transform root, GameObject owner, InputField[] inputs, List<string> log)
        {
            var bar = owner.transform.Find("UploadInputMirror");
            if (bar == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UploadInputMirror.prefab");
                if (prefab != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, owner.transform);
                    inst.name = "UploadInputMirror";
                    bar = inst.transform;
                }
            }
            if (bar == null) { log.Add("반려동물 인증: 입력줄 프리팹 없음"); return; }
            bar.SetAsLastSibling();
            bar.gameObject.SetActive(false);
            var m = Ensure<UploadInputMirror>(owner);
            var mso = new SerializedObject(m);
            SetArray(mso.FindProperty("sourceInputs"), inputs);
            var page = Find(root, "UploadPage");
            var refM = page != null ? page.GetComponent<UploadInputMirror>() : null;
            if (refM != null)
            {
                var rso = new SerializedObject(refM);
                foreach (var p in new[] { "keyboardTopPadding", "lerpSpeed", "createBackdrop" })
                {
                    var src = rso.FindProperty(p);
                    if (src != null && mso.FindProperty(p) != null) mso.CopyFromSerializedProperty(src);
                }
            }
            mso.ApplyModifiedPropertiesWithoutUndo();
            InputBar(bar.gameObject, "TextInput", "SendButton", true, log);
            WireMirror(m, bar, log);
        }
    }
}
