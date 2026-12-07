using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v9: 친구 지도 — 목록 시트 제목줄 오른쪽 '목록 | 지도' + 지도 패널.
    /// 지도 그림은 Resources/Maps0926 (압축·밉맵) — 실행 때 지도를 처음 열 때만 불러온다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const string MapDir = "Assets/Redesign0926/Resources/Maps0926/";
        private static readonly Color SeaColor = new Color(0.055f, 0.071f, 0.082f, 1f);   // 지도 바다색과 같게
        private static readonly Color Green = new Color(0.384f, 0.827f, 0.616f, 1f);
        private const float ShareRowH = 140f;
        // 2026-10-05 지도·설정 글자가 너무 작다 하셔서 키움 (예전 스위치 104x60 · 지도 버튼 96)
        private const float SwitchW = 130f, SwitchHgt = 76f;
        private const float CtrlSize = 124f;
        private const float MapSplit = 0.42f;   // 패널 아래 42% 는 친구 목록

        private static void ApplyFriendsMap(Transform root, List<string> log)
        {
            EnsureMapImports(log);
            var panel = Find(root, "ListPanel");
            var sheet = panel != null ? Find(panel.transform, "Sheet0926") : null;
            if (sheet == null) { log.Add("friends map: Sheet0926 없음"); return; }

            // ── 거리 숫자는 슬라이더 줄 오른쪽으로 (제목줄 오른쪽은 '목록 | 지도') ──
            var sliderUI = Find(sheet.transform, "DistanceSliderUI");
            if (sliderUI != null)
            {
                var slider = Find(sliderUI.transform, "DistanceSlider");
                if (slider != null) SetRect(RT(slider), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 0), new Vector2(-190, 56));
                var val = Find(sliderUI.transform, "DistanceValueText");
                if (val != null) SetRect(RT(val), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(172, 56));
            }

            // ── 지도 패널 ──
            var mp = FindOrCreate(sheet.transform, "MapPanel0926");
            mp.transform.SetAsLastSibling();
            var mrt = RT(mp);
            mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one; mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.offsetMin = Vector2.zero; mrt.offsetMax = new Vector2(0, HeaderY - HeaderH - 4);   // 거리 슬라이더 줄까지 덮는다 (손잡이가 삐져나왔다)
            Img(mp, Spr("r0926_pill"), new Color(Sheet.r, Sheet.g, Sheet.b, 1f), Image.Type.Sliced, 64f / CardRadius).raycastTarget = true;

            // 지도 창 (둥근 마스크)
            var view = FindOrCreate(mp.transform, "MapView0926");
            var vrt = RT(view);
            vrt.anchorMin = new Vector2(0, MapSplit); vrt.anchorMax = Vector2.one; vrt.pivot = new Vector2(0.5f, 0.5f);
            vrt.offsetMin = new Vector2(SheetPad - 8, 0); vrt.offsetMax = new Vector2(-(SheetPad - 8), -4);
            Img(view, Spr("r0926_pill"), SeaColor, Image.Type.Sliced, 64f / 44f).raycastTarget = true;
            Ensure<Mask>(view).showMaskGraphic = true;

            var content = FindOrCreate(view.transform, "Content0926");
            SetRect(RT(content), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, new Vector2(1000, 557));
            var world = FindOrCreate(content.transform, "World");
            Stretch(RT(world));
            var wImg = Ensure<RawImage>(world); wImg.texture = null; wImg.raycastTarget = false; wImg.color = Color.white;
            var detail = FindOrCreate(content.transform, "Detail");
            var dRt = RT(detail);
            Vector2 n1 = R0926FriendsMap.Norm(R0926FriendsMap.DetailT, R0926FriendsMap.DetailL);
            Vector2 n2 = R0926FriendsMap.Norm(R0926FriendsMap.DetailB, R0926FriendsMap.DetailR);
            dRt.anchorMin = new Vector2(n1.x, 1f - n2.y); dRt.anchorMax = new Vector2(n2.x, 1f - n1.y);
            dRt.offsetMin = Vector2.zero; dRt.offsetMax = Vector2.zero;
            var dImg = Ensure<RawImage>(detail); dImg.texture = null; dImg.raycastTarget = false; dImg.color = Color.white;

            var pins = FindOrCreate(view.transform, "Pins0926");
            Stretch(RT(pins));
            RT(pins).pivot = new Vector2(0, 1);

            // 내 위치
            var me = FindOrCreate(pins.transform, "Me0926");
            SetRect(RT(me), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58, 58));
            var pulse = FindOrCreate(me.transform, "Pulse");
            SetRect(RT(pulse), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(78, 78));
            var pulseImg = Img(pulse, Spr("r0926_circle"), new Color(Pink.r, Pink.g, Pink.b, 0.35f), Image.Type.Simple); pulseImg.raycastTarget = false;
            var heading = FindOrCreate(me.transform, "Heading0926");   // 위쪽이 앞 — 앱이 나침반대로 돌린다 (R0926FriendsMap.UpdateHeading)
            SetRect(RT(heading), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(130, 130));
            var headingImg = Img(heading, Spr("r0926_heading"), Color.white, Image.Type.Simple); headingImg.raycastTarget = false;
            heading.SetActive(false);
            var ring = FindOrCreate(me.transform, "Ring");
            SetRect(RT(ring), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
            Img(ring, Spr("r0926_circle"), Color.white, Image.Type.Simple).raycastTarget = false;
            var dot = FindOrCreate(me.transform, "Dot");
            SetRect(RT(dot), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(42, 42));
            Img(dot, Spr("r0926_circle"), Pink, Image.Type.Simple).raycastTarget = false;

            var pinTpl = BuildPinTemplate(pins.transform);
            var areaTpl = BuildAreaTemplate(pins.transform);
            var clusterTpl = BuildClusterTemplate(pins.transform);

            // 깊은 확대용 서버 지도 타일 — 세계 그림 위 · 핀 아래 (서버가 켜 두지 않으면 비어 있다) + 지도 출처 한 줄
            var tilesLayer = FindOrCreate(view.transform, "Tiles0926");
            Stretch(RT(tilesLayer));
            tilesLayer.transform.SetSiblingIndex(content.transform.GetSiblingIndex() + 1);
            var attr = FindOrCreate(view.transform, "Attribution0926");
            attr.transform.SetSiblingIndex(pins.transform.GetSiblingIndex() + 1);
            SetRect(RT(attr), Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(28, 20), new Vector2(900, 40));
            var attrT = Txt(attr, "", 24, new Color(Ink.r, Ink.g, Ink.b, 0.6f), TextAnchor.LowerLeft, FontStyle.Normal);
            attrT.horizontalOverflow = HorizontalWrapMode.Overflow;
            attrT.enabled = false;   // 타일이 보일 때만 R0926MapTiles 가 켠다
            var mapTiles = Ensure<R0926MapTiles>(view);
            var tso = new SerializedObject(mapTiles);
            tso.FindProperty("layer").objectReferenceValue = RT(tilesLayer);
            tso.FindProperty("attribution").objectReferenceValue = attrT;
            tso.ApplyModifiedPropertiesWithoutUndo();

            // 공유 수 칩
            var chip = FindOrCreate(view.transform, "Chip0926");
            SetRect(RT(chip), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -30), new Vector2(640, 84));
            var chipBg = Img(chip, Spr("r0926_pill"), new Color(0.055f, 0.067f, 0.078f, 0.86f), Image.Type.Sliced, 64f / 42f); chipBg.raycastTarget = false;
            var chipH = Ensure<HorizontalLayoutGroup>(chip);
            chipH.padding = new RectOffset(32, 32, 0, 0); chipH.childAlignment = TextAnchor.MiddleCenter;
            chipH.childControlWidth = true; chipH.childControlHeight = true; chipH.childForceExpandWidth = false; chipH.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(chip).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var chipTxt = FindOrCreate(chip.transform, "Text");
            var chipT = Txt(chipTxt, "", 40, Soft, TextAnchor.MiddleCenter, FontStyle.Bold);
            chipT.horizontalOverflow = HorizontalWrapMode.Overflow;

            // +, −, 내 위치
            var ctrls = FindOrCreate(view.transform, "Ctrls0926");
            SetRect(RT(ctrls), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 30), new Vector2(CtrlSize, CtrlSize * 3 + 18 * 2));
            var cv = Ensure<VerticalLayoutGroup>(ctrls);
            cv.spacing = 18; cv.childControlWidth = true; cv.childControlHeight = true; cv.childForceExpandWidth = true; cv.childForceExpandHeight = true;
            var zin = CtrlButton(ctrls.transform, "ZoomIn", "+", null);
            var zout = CtrlButton(ctrls.transform, "ZoomOut", "−", null);
            var loc = CtrlButton(ctrls.transform, "Locate", null, "r0926_i_pin");

            // 동의 · 안내 카드
            var dim = FindOrCreate(view.transform, "Dim0926");
            Stretch(RT(dim));
            Img(dim, null, new Color(0.043f, 0.051f, 0.059f, 0.66f), Image.Type.Simple).raycastTarget = true;
            var card = FindOrCreate(view.transform, "Consent0926");
            SetRect(RT(card), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-64, 0));
            Img(card, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 48f).raycastTarget = true;
            var cvl = Ensure<VerticalLayoutGroup>(card);
            cvl.padding = new RectOffset(52, 52, 52, 48); cvl.spacing = 26;
            cvl.childControlWidth = true; cvl.childControlHeight = true; cvl.childForceExpandWidth = true; cvl.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(card).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ic = FindOrCreate(card.transform, "Icon");
            var icLe = Ensure<LayoutElement>(ic); icLe.preferredHeight = 104; icLe.preferredWidth = 104;
            var icBox = FindOrCreate(ic.transform, "Box");
            SetRect(RT(icBox), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(104, 104));
            Img(icBox, Spr("r0926_pill"), new Color(Pink.r, Pink.g, Pink.b, 0.16f), Image.Type.Sliced, 64f / 34f).raycastTarget = false;
            var icG = FindOrCreate(icBox.transform, "Glyph");
            SetRect(RT(icG), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58, 58));
            Img(icG, Spr("r0926_i_pin"), Pink, Image.Type.Simple).raycastTarget = false;
            var ctitle = FindOrCreate(card.transform, "Title");
            Txt(ctitle, "친구 지도", 54, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            var cbody = FindOrCreate(card.transform, "Body");
            var cbT = Txt(cbody, "", 42, Soft, TextAnchor.UpperLeft, FontStyle.Normal); cbT.lineSpacing = 1.15f; cbT.horizontalOverflow = HorizontalWrapMode.Wrap;
            var srow = FindOrCreate(card.transform, "SwitchRow");
            Ensure<LayoutElement>(srow).preferredHeight = 96;
            var srowLabel = FindOrCreate(srow.transform, "Label");
            SetRect(RT(srowLabel), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(-SwitchW - 30, 0));
            Txt(srowLabel, "내 위치 공유", 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Loc(srowLabel, "내 위치 공유", "Share my location", "位置を共有", "共享我的位置", "Compartir ubicación");
            var sw = FindOrCreate(srow.transform, "Switch");
            SetRect(RT(sw), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(SwitchW, SwitchHgt));
            var swImg = Img(sw, Spr("r0926_sw_off"), Color.white, Image.Type.Simple); swImg.raycastTarget = true;
            var swBtn = Ensure<Button>(sw); swBtn.transition = Selectable.Transition.None;
            SwitchHitPad(sw.transform);   // 12-06 스위치만 누름 — 둘레 여유 칸
            var note = FindOrCreate(card.transform, "Note");
            var noteT = Txt(note, "", 35, Muted, TextAnchor.UpperLeft, FontStyle.Normal); noteT.horizontalOverflow = HorizontalWrapMode.Wrap;

            // ── 친구 목록 ──
            var fl = FindOrCreate(mp.transform, "FriendList0926");
            var frt = RT(fl);
            frt.anchorMin = Vector2.zero; frt.anchorMax = new Vector2(1, MapSplit); frt.pivot = new Vector2(0.5f, 0.5f);
            frt.offsetMin = new Vector2(SheetPad - 16, ShareRowH); frt.offsetMax = new Vector2(-(SheetPad - 16), -14);
            var sr = Ensure<ScrollRect>(fl);
            sr.horizontal = false; sr.vertical = true; sr.movementType = ScrollRect.MovementType.Elastic; sr.scrollSensitivity = 30;
            var flVp = FindOrCreate(fl.transform, "Viewport");
            Stretch(RT(flVp));
            Ensure<RectMask2D>(flVp);
            var flImg = Img(flVp, null, new Color(0, 0, 0, 0), Image.Type.Simple); flImg.raycastTarget = true;
            var flContent = FindOrCreate(flVp.transform, "Content");
            SetRect(RT(flContent), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 0));
            var fvl = Ensure<VerticalLayoutGroup>(flContent);
            fvl.spacing = 4; fvl.padding = new RectOffset(0, 0, 4, 12);
            fvl.childControlWidth = true; fvl.childControlHeight = true; fvl.childForceExpandWidth = true; fvl.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(flContent).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = RT(flVp); sr.content = RT(flContent);
            var rowTpl = BuildFriendRowTemplate(flContent.transform);
            // 안내 한 줄은 목록 맨 위 칸으로 (예전엔 목록 위에 겹쳐 떠서 광고 카드와 겹쳤다)
            var hint = Find(fl.transform, "Hint0926") ?? NewUI("Hint0926", flContent.transform);
            if (hint.transform.parent != flContent.transform) hint.transform.SetParent(flContent.transform, false);
            hint.transform.SetAsFirstSibling();
            Ensure<LayoutElement>(hint).preferredHeight = 80;
            Txt(hint, "", 38, Muted, TextAnchor.MiddleLeft, FontStyle.Normal).horizontalOverflow = HorizontalWrapMode.Wrap;
            var huntSection = BuildHuntSectionTemplate(flContent.transform);
            var ad = BuildAdSlot(flContent.transform, "friends_map");

            // ── 공유 줄 ──
            var share = FindOrCreate(mp.transform, "ShareRow0926");
            SetRect(RT(share), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, ShareRowH));
            var line = FindOrCreate(share.transform, "Line");
            SetRect(RT(line), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(-SheetPad * 2, 2));
            Img(line, null, new Color(1, 1, 1, 0.07f), Image.Type.Simple).raycastTarget = false;
            var shareLabel = FindOrCreate(share.transform, "Label");
            SetRect(RT(shareLabel), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(SheetPad, 0), new Vector2(-SheetPad * 2 - SwitchW - 36, 0));
            Txt(shareLabel, "", 40, Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
            var ssw = FindOrCreate(share.transform, "Switch");
            SetRect(RT(ssw), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-SheetPad, 0), new Vector2(SwitchW, SwitchHgt));
            var sswImg = Img(ssw, Spr("r0926_sw_off"), Color.white, Image.Type.Simple); sswImg.raycastTarget = true;
            var sswBtn = Ensure<Button>(ssw); sswBtn.transition = Selectable.Transition.None;
            SwitchHitPad(ssw.transform);

            // ── 설정 패널 (하늘 화면 등) ──
            var settings = BuildSettingsPanel(sheet);

            // ── 제목줄 오른쪽 '목록 | 지도 | 설정' ──
            var seg = FindOrCreate(sheet.transform, "ModeSeg0926");
            SetRect(RT(seg), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-SheetPad, HeaderY), new Vector2(12 + SegTabW * 3, HeaderH));
            Img(seg, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / (HeaderH / 2f)).raycastTarget = true;
            var tabList = SegTab(seg.transform, "TabList", 0, "목록", new[] { "목록", "List", "リスト", "列表", "Lista" });
            var tabMap = SegTab(seg.transform, "TabMap", 1, "지도", new[] { "지도", "Map", "地図", "地图", "Mapa" });
            var tabSet = SegTab(seg.transform, "TabSettings", 2, "설정", new[] { "설정", "Settings", "設定", "设置", "Ajustes" });
            var modes = Ensure<R0926SheetModes>(seg);
            var mso = new SerializedObject(modes);
            SetArray(mso.FindProperty("panels"), null, mp, settings);
            SetArray(mso.FindProperty("tabs"), tabList.GetComponent<Image>(), tabMap.GetComponent<Image>(), tabSet.GetComponent<Image>());
            SetArray(mso.FindProperty("labels"), tabList.transform.Find("Text").GetComponent<Text>(), tabMap.transform.Find("Text").GetComponent<Text>(), tabSet.transform.Find("Text").GetComponent<Text>());
            mso.ApplyModifiedPropertiesWithoutUndo();
            var tabs = new[] { tabList, tabMap, tabSet };
            for (int i = 0; i < tabs.Length; i++)
            {
                var b = tabs[i].GetComponent<Button>();
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, modes.Show, i);
                Ensure<UITouchForwarder>(tabs[i]);   // 누름 소리 — 추가 창의 탭과 같이 (10-21)
                EditorUtility.SetDirty(b);
            }
            // 설정 탭을 누르면 개인정보처리방침 · 오픈소스 라이센스 장을 닫고 설정 첫 화면으로
            foreach (var page in settings.GetComponentsInChildren<R0926PrivacyPage>(true))
                UnityEventTools.AddPersistentListener(tabSet.GetComponent<Button>().onClick, page.Close);

            // ── 연결 ──
            var fm = Ensure<R0926FriendsMap>(view);
            var so = new SerializedObject(fm);
            so.FindProperty("worldImage").objectReferenceValue = wImg;
            so.FindProperty("detailImage").objectReferenceValue = dImg;
            so.FindProperty("content").objectReferenceValue = RT(content);
            so.FindProperty("pinLayer").objectReferenceValue = RT(pins);
            so.FindProperty("pinTemplate").objectReferenceValue = pinTpl;
            so.FindProperty("clusterTemplate").objectReferenceValue = clusterTpl;
            so.FindProperty("areaTemplate").objectReferenceValue = areaTpl;
            so.FindProperty("meDot").objectReferenceValue = RT(me);
            so.FindProperty("mePulse").objectReferenceValue = pulseImg;
            so.FindProperty("chipText").objectReferenceValue = chipT;
            so.FindProperty("dim").objectReferenceValue = dim;
            so.FindProperty("consentCard").objectReferenceValue = card;
            so.FindProperty("consentTitle").objectReferenceValue = ctitle.GetComponent<Text>();
            so.FindProperty("consentBody").objectReferenceValue = cbT;
            so.FindProperty("consentSwitchRow").objectReferenceValue = srow;
            so.FindProperty("consentSwitch").objectReferenceValue = swImg;
            so.FindProperty("consentNote").objectReferenceValue = noteT;
            so.FindProperty("listContent").objectReferenceValue = RT(flContent);
            so.FindProperty("rowTemplate").objectReferenceValue = rowTpl;
            so.FindProperty("sectionTemplate").objectReferenceValue = huntSection;
            so.FindProperty("meHeading").objectReferenceValue = RT(heading);
            so.FindProperty("listHint").objectReferenceValue = hint.GetComponent<Text>();
            so.FindProperty("adSlot").objectReferenceValue = RT(ad);
            so.FindProperty("shareText").objectReferenceValue = shareLabel.GetComponent<Text>();
            so.FindProperty("shareSwitch").objectReferenceValue = sswImg;
            so.FindProperty("switchOn").objectReferenceValue = Spr("r0926_sw_on");
            so.FindProperty("switchOff").objectReferenceValue = Spr("r0926_sw_off");
            so.FindProperty("tiles").objectReferenceValue = mapTiles;
            so.FindProperty("maxZoom").floatValue = 200f;        // 타일 없을 때 (예전 40 — 한반도 정도에서 멈췄다)
            so.FindProperty("clusterRadius").floatValue = 120f;  // 핀을 키운 만큼
            so.ApplyModifiedPropertiesWithoutUndo();

            Wire(zin.GetComponent<Button>(), fm.ZoomIn);
            Wire(zout.GetComponent<Button>(), fm.ZoomOut);
            Wire(loc.GetComponent<Button>(), fm.LocateMe);
            Wire(swBtn, fm.ToggleShare);
            Wire(sswBtn, fm.ToggleShare);

            mp.SetActive(false);   // 처음엔 목록
            settings.SetActive(false);
            ApplySkyChipToggle(root);
            ApplyHiddenUndo(root, log);
            log.Add("friends map + settings ok");
        }

        private const float SegTabW = 240f;   // 10-18 대표님 '필터 버튼 정도의 사이즈로' — 높이 112·글자 44 = 필터 칩 (10-05 176·40 · 예전 132·30)
        private const float ShowAllRowH = 148f, ShowAllBtnH = 108f;   // 설정 '모두 다시 보이기' 줄 · 알약
        // 숨긴 뒤 '되돌리기' 알림 · 버튼 — 알림은 기본 알림 팝업(캔버스의 WarningText)과 같은 자리 · 크기 (11-19 L2 · 예전엔 위치 칩 바로 위 132).
        // 적용할 때 WarningText 에서 읽고, 없을 때만 이 값
        private const float UndoBarH = 150f, UndoBarW = 960f, UndoBtnH = 104f;
        private static readonly Vector2 UndoBarPos = new Vector2(0, 100);

        private static void SetArray(SerializedProperty arr, params Object[] items)
        {
            arr.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // ── 하늘 칩: 판이 떠 있으면 '하늘 접기 ▲', 접혔으면 '맑음 19° ▼' — 누르면 접고 편다 ──
        private static void ApplySkyChipToggle(Transform root)
        {
            var chip = Find(root, "SkyChip0926");
            var marker = Find(root, "Redesign0926Marker");
            var sky = marker != null ? marker.GetComponent<R0926SkyWeather>() : null;
            if (chip == null || sky == null) return;
            chip.GetComponent<Image>().raycastTarget = true;
            var b = Ensure<Button>(chip); b.transition = Selectable.Transition.None;
            var arrow = FindOrCreate(chip.transform, "Arrow0926");
            SetRect(RT(arrow), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-50, 0), new Vector2(38, 38));   // 11-09 칩을 조금 키움 (34 → 38)
            Img(arrow, Spr("r0926_i_arrowdown"), Soft, Image.Type.Simple).raycastTarget = false;
            var label = Find(chip.transform, "Label0926");
            if (label != null) RT(label).offsetMax = new Vector2(-78, 0);
            var so = new SerializedObject(sky);
            so.FindProperty("chipArrow").objectReferenceValue = RT(arrow);
            so.FindProperty("chipRect").objectReferenceValue = RT(chip);
            so.ApplyModifiedPropertiesWithoutUndo();
            Wire(b, sky.ToggleCollapse);
        }

        private static readonly string[] UndoCoveredBy =
        {
            "FullScreenPanel", "ListPanel", "UploadPage", "Fixpage", "MessagePanel", "ChatRoomPanel", "FullProfilePanel", "FollowPanel",
            "CommentPanel_HQ", "LoginPromptPanel", "FirstTimeGuidePanel", "UpdateChecker", "RemoveRequestPanel", "ARPreviewPanel",
            "DanceAnimPanel", "AskAISheet0926",
        };

        // ── 인디케이터 X 로 숨긴 뒤 '이 장소를 숨겼어요 · 되돌리기' — 화면 가운데 기본 알림 팝업 자리에 몇 초 (R0926IndicatorClose) ──
        // 11-19 L2 대표님 「오브젝트 X 로 숨겼을 때 '이 장소를 숨겼어요' — 지금 하단에 뜸 → 기본 알림 팝업과 같은 로직 · 같은 위치(화면 가운데)」
        //  → 장소 추가 · 정보 수정 · 삭제 요청이 함께 쓰는 WarningText('업로드 성공!')와 같은 자리 · 폭 · 높이 · 알약 색 · 모서리 · 글자 크기,
        //    밝은 테두리 · 훑는 빛도 같다(ApplyToastRims). '되돌리기'는 그대로 오른쪽에 — 누를 시간이 있게 4초 (기본 팝업은 글만이라 2초)
        private static void ApplyHiddenUndo(Transform root, List<string> log)
        {
            var marker = Find(root, "Redesign0926Marker");
            if (marker == null) { log.Add("되돌리기 알림: 마커 없음"); return; }
            var bar = FindOrCreate(root, "Undo0926");
            bar.transform.SetAsLastSibling();
            var warn = root.Find("WarningText") as RectTransform;   // 캔버스 바로 아래 것
            var warnImg = warn != null ? warn.GetComponent<Image>() : null;
            if (warn == null) log.Add("되돌리기 알림: 기본 알림 팝업(WarningText) 없음 — 기본값 자리");
            Vector2 pos = warn != null ? warn.anchoredPosition : UndoBarPos;
            float barW = warn != null ? warn.sizeDelta.x : UndoBarW, barH = warn != null ? warn.sizeDelta.y : UndoBarH;
            SetRect(RT(bar), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(barW, barH));
            var inset = bar.GetComponent<R0926SafeInset>();
            if (inset != null) Object.DestroyImmediate(inset);   // 아래(홈 막대 위)에 있던 때의 안전 여백 — 가운데라 필요 없다
            Img(bar, Spr("r0926_pill"), warnImg != null ? warnImg.color : new Color(Card.r, Card.g, Card.b, 0.96f), Image.Type.Sliced,
                warnImg != null ? warnImg.pixelsPerUnitMultiplier : 64f / 60f).raycastTarget = true;
            OnTop(bar);
            var cg = Ensure<CanvasGroup>(bar);
            cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;
            var h = Ensure<HorizontalLayoutGroup>(bar);
            int padV = Mathf.RoundToInt((barH - UndoBtnH) / 2f);
            h.padding = new RectOffset(48, padV, padV, padV); h.spacing = 28; h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(bar).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var barLe = Ensure<LayoutElement>(bar);
            barLe.minWidth = barW;   // 글이 짧아도 기본 팝업과 같은 폭 — 길면(외국어) 늘어난다
            EditorUtility.SetDirty(barLe);

            var msg = FindOrCreate(bar.transform, "Text0926");
            var warnTxt = warn != null ? warn.GetComponentInChildren<Text>(true) : null;
            var mt = Txt(msg, "이 장소를 숨겼어요", warnTxt != null ? warnTxt.fontSize : 38, Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            mt.horizontalOverflow = HorizontalWrapMode.Overflow;

            var btn = FindOrCreate(bar.transform, "UndoButton0926");
            Img(btn, Spr("r0926_pill"), new Color(Pink.r, Pink.g, Pink.b, 0.16f), Image.Type.Sliced, 64f / (UndoBtnH / 2f)).raycastTarget = true;
            var b = Ensure<Button>(btn); b.transition = Selectable.Transition.None;
            var bh = Ensure<HorizontalLayoutGroup>(btn);
            bh.padding = new RectOffset(36, 36, 0, 0); bh.childAlignment = TextAnchor.MiddleCenter;
            bh.childControlWidth = true; bh.childControlHeight = true; bh.childForceExpandWidth = false; bh.childForceExpandHeight = true;
            var ble = Ensure<LayoutElement>(btn); ble.minHeight = UndoBtnH; ble.preferredHeight = UndoBtnH;
            var lab = FindOrCreate(btn.transform, "Label");
            var lt = Txt(lab, "되돌리기", 36, Pink, TextAnchor.MiddleCenter, FontStyle.Bold);
            lt.horizontalOverflow = HorizontalWrapMode.Overflow;
            bar.SetActive(false);   // 숨길 때만 R0926IndicatorClose 가 켠다

            var close = Ensure<R0926IndicatorClose>(marker);
            var so = new SerializedObject(close);
            so.FindProperty("undoBar").objectReferenceValue = cg;
            so.FindProperty("undoText").objectReferenceValue = mt;
            so.FindProperty("undoLabel").objectReferenceValue = lt;
            // 창이 열리면 알림을 바로 거둔다 (v19 — 목록·상세 창 위에 남아 누름을 막았다). 평소 꺼져 있다가 열릴 때 켜지는 창만
            var windows = new List<Object>();
            foreach (var n in UndoCoveredBy)
            {
                var w = Find(root, n);
                if (w != null) windows.Add(w); else log.Add("되돌리기 알림: 창 없음 " + n);
            }
            SetArray(so.FindProperty("coveredBy"), windows.ToArray());
            so.ApplyModifiedPropertiesWithoutUndo();
            Wire(b, close.UndoHide);
            log.Add("hidden undo ok");
        }

        // ── 설정 탭: 하늘 화면 ─────────────────────────────────────
        private static GameObject BuildSettingsPanel(GameObject sheet)
        {
            var sp = FindOrCreate(sheet.transform, "SettingsPanel0926");
            sp.transform.SetAsLastSibling();
            var srt = RT(sp);
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one; srt.pivot = new Vector2(0.5f, 0.5f);
            srt.offsetMin = Vector2.zero; srt.offsetMax = new Vector2(0, HeaderY - HeaderH - 4);
            Img(sp, Spr("r0926_pill"), new Color(Sheet.r, Sheet.g, Sheet.b, 1f), Image.Type.Sliced, 64f / CardRadius).raycastTarget = true;

            var sr = Ensure<ScrollRect>(sp);
            sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 30;
            var vp = FindOrCreate(sp.transform, "Viewport");
            Stretch(RT(vp));
            RT(vp).offsetMin = new Vector2(0, 24);
            Ensure<RectMask2D>(vp);
            Img(vp, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var content = FindOrCreate(vp.transform, "Content");
            SetRect(RT(content), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            var vl = Ensure<VerticalLayoutGroup>(content);
            vl.padding = new RectOffset((int)SheetPad - 8, (int)SheetPad - 8, 8, 24); vl.spacing = 22;   // 아래 48→24 (10-24 — 버전·저작권을 조금 아래로)
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(content).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = RT(vp); sr.content = RT(content);

            SectionLabel(content.transform, "SecSky", new[] { "하늘 화면", "Sky", "空の表示", "天空显示", "Cielo" });
            var g1 = Group(content.transform, "GroupMaster");
            var master = SettingRow(g1.transform, "RowMaster", new[] { "하늘에 띄우기", "Show in the sky", "空に表示", "在天空显示", "Mostrar en el cielo" },
                new[] { "휴대폰을 하늘로 들면 먼 하늘에 정보가 떠요", "Lift your phone to the sky to see info", "スマホを空に向けると情報が浮かびます", "把手机举向天空即可看到信息", "Levanta el móvil al cielo para ver información" }, false);

            var g2 = Group(content.transform, "GroupChannels");
            var cg = Ensure<CanvasGroup>(g2);
            var weather = SettingRow(g2.transform, "RowWeather", new[] { "날씨", "Weather", "天気", "天气", "Tiempo" },
                new[] { "기온 · 미세먼지 · 일몰", "Temperature · air · sunset", "気温 · PM10 · 日没", "气温 · 空气 · 日落", "Temperatura · aire · atardecer" }, false);
            // v38: 날씨판 옆 장(R0926SkyPages) — 끄면 하늘엔 날씨만 (예전 '동네 이벤트 · 게임 (곧)' 자리)
            var events = SettingRow(g2.transform, "RowEvents", new[] { "동네 소식 · 라이브", "Nearby & live", "近くの情報・ライブ", "附近动态 · 直播", "Cerca y en directo" },
                new[] { "보물찾기 · 축제 · 핫플 · 친구 · 라이브", "Hunts · festivals · hot spots · friends · news", "宝探し・祭り・スポット・友だち・ライブ", "寻宝 · 节庆 · 热门 · 好友 · 直播", "Tesoros, fiestas, sitios, amigos, TV" }, false);
            // 라이브 방송 · 광고 · 제휴 소식 줄은 뺐다 (10-18 대표님 "'라이브 / 광고소식' 로직은 삭제해도 될 것 같은데?") — 이미 만든 씬에서도 지운다
            foreach (var oldRowName in new[] { "RowLive", "RowAds" })
            {
                var oldRow = g2.transform.Find(oldRowName);
                if (oldRow != null) Object.DestroyImmediate(oldRow.gameObject);
            }
            var angleRow = AngleRow(g2.transform, out var angleTabs, out var angleLabels);
            var lying = SettingRow(g2.transform, "RowLying", new[] { "누워서 쓸 땐 숨기기", "Hide when lying down", "寝転んで使う時は隠す", "躺着使用时隐藏", "Ocultar al estar acostado" },
                new[] { "천장을 보고 가만히 있으면 저절로 접어요", "Folds away when you face the ceiling", "天井を向いて静止すると自動でたたみます", "对着天花板静止时自动收起", "Se pliega si miras al techo" }, false);
            var collapsed = SettingRow(g2.transform, "RowCollapsed", new[] { "처음엔 접어 두기", "Start folded", "最初はたたんでおく", "默认收起", "Empezar plegado" },
                new[] { "하늘을 봐도 위쪽 작은 칩으로만 보여요", "Only a small chip at the top", "上の小さなチップだけ表示", "只显示顶部小标签", "Solo una pequeña etiqueta arriba" }, false);

            SectionLabel(content.transform, "SecPlaces", new[] { "장소", "Places", "場所", "地点", "Lugares" });
            var g3 = Group(content.transform, "GroupHidden");
            // 오브젝트 삭제 기능 — 기본 켜짐. 끄면 장소 박스에 X 가 없다 (거리 위·이름 아래는 그대로)
            var removeX = SettingRow(g3.transform, "RowRemoveX", new[] { "오브젝트 삭제 기능", "Remove button (X)", "削除ボタン (X)", "删除按钮 (X)", "Botón de borrar (X)" },
                new[] { "장소 박스 오른쪽 위 X 로 이 기기에서 숨겨요", "Hide a place on this device with the X on its box", "マーカー右上のXでこの端末から隠せます", "点标记右上角的 X 可在本机隐藏", "Oculta un lugar con la X de su marcador" }, false);
            removeX.transform.parent.SetSiblingIndex(0);
            // 멀리 있는 오브젝트 흐리게 — 세 칸 고르기 (10-20 대표님 「오브젝트 설정에서 투명도 — 멀리 있는 거 흐리게 보이도록 하는 거 설정」 ·
            // 10-27 「'끄기 / 약하게 / 강하게' 로」 — 예전 네 번째 칸(Step3)은 SegRow 가 지운다)
            var fadeRow = SegRow(g3.transform, "RowFarFade",
                new[] { "멀리 있는 오브젝트 흐리게", "Fade distant objects", "遠くのオブジェクトを淡く", "远处物体变淡", "Atenuar objetos lejanos" },
                new[] { "멀수록 옅고 뿌옇게 — 실제 눈에 보이듯", "Farther ones look fainter, like real distance", "遠いほど淡く霞んで — 実際の見え方のように", "越远越淡，像真实的距离感", "Más lejos, más tenue, como en la realidad" },
                new[]
                {
                    new[] { "끄기", "Off", "オフ", "关闭", "No" },
                    new[] { "약하게", "Light", "弱め", "弱", "Suave" },
                    new[] { "강하게", "Strong", "強め", "强", "Fuerte" },
                },
                1, out var fadeTabs, out var fadeLabels);
            fadeRow.transform.SetSiblingIndex(1);
            // 앱 시작 시 근처 장소 보기 — 기본 켜짐 (11-18 대표님 J/M1 「이게 앱 처음 시작할 때마다 보여지도록 하는 걸 '설정' 에서 옵션으로」). 꺼도 AR 화면을 위로 밀면 뜬다
            var nearStart = SettingRow(g3.transform, "RowNearStart", new[] { "앱 시작 시 근처 장소 보기", "Show nearby at launch", "起動時に近くの場所を表示", "启动时显示附近地点", "Lugares cercanos al abrir" },
                new[] { "가까운 10곳 — 꺼도 AR 화면을 위로 밀면 떠요", "10 closest — or swipe up on the AR view", "近い10か所 — 上にスワイプでいつでも", "最近的10处 — 关闭后上滑 AR 画面也能看", "Los 10 más cercanos — o desliza hacia arriba" }, false);
            nearStart.transform.parent.SetSiblingIndex(2);
            var hidden = FindOrCreate(g3.transform, "HiddenText");
            Ensure<LayoutElement>(hidden).preferredHeight = 132;
            var ht = Txt(hidden, "숨긴 장소 없음", 38, Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
            ht.horizontalOverflow = HorizontalWrapMode.Wrap;
            // 숨긴 장소 모두 다시 보이기 — 숨긴 게 있을 때만 보인다 (R0926SettingsPanel.Refresh)
            var showAll = FindOrCreate(g3.transform, "RowShowAll");
            showAll.transform.SetSiblingIndex(hidden.transform.GetSiblingIndex() + 1);
            Ensure<LayoutElement>(showAll).preferredHeight = ShowAllRowH;
            var showBtn = FindOrCreate(showAll.transform, "Button");
            SetRect(RT(showBtn), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, ShowAllBtnH));
            Img(showBtn, Spr("r0926_pill"), new Color(Pink.r, Pink.g, Pink.b, 0.16f), Image.Type.Sliced, 64f / (ShowAllBtnH / 2f)).raycastTarget = true;
            Ensure<Button>(showBtn).transition = Selectable.Transition.None;
            var sbh = Ensure<HorizontalLayoutGroup>(showBtn);
            sbh.padding = new RectOffset(40, 40, 0, 0); sbh.childAlignment = TextAnchor.MiddleCenter;
            sbh.childControlWidth = true; sbh.childControlHeight = true; sbh.childForceExpandWidth = false; sbh.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(showBtn).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var showLabel = FindOrCreate(showBtn.transform, "Text");
            Txt(showLabel, "모두 다시 보이기", 38, Pink, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            Loc(showLabel, "모두 다시 보이기", "Show all again", "すべて再表示", "全部重新显示", "Mostrar todos");
            showAll.SetActive(false);   // 앱을 켠 직후엔 숨긴 장소가 없다

            // 사람 — 사용자 오브젝트 유효시간 (11-16 대표님 「'설정' 에서 '사용자 오브젝트 유효시간' 이라는 옵션을 걸어서 '1시간 / 6시간 / 24시간 / 일주일' 로 …
            // (기본값 일주일) 해당 값에 따라 AR화면, 목록리스트가 동일하게 발생하도록」 — R0926PeopleSettings 를 목록 · AR 이 같이 쓴다)
            SectionLabel(content.transform, "SecPeople", new[] { "사람", "People", "ユーザー", "用户", "Personas" });
            var gp = Group(content.transform, "GroupPeople");
            SegRow(gp.transform, "RowPeopleWindow",
                new[] { "사용자 오브젝트 유효시간", "Show people active within", "ユーザー表示の有効時間", "用户对象有效时间", "Mostrar personas activas en" },
                new[] { "이 시간 안에 접속한 사람만 보여요", "Only people online in this time appear", "この時間内に接続した人だけ表示", "仅显示此时间内上线的人", "Solo quien se conectó en este tiempo" },
                new[]
                {
                    new[] { "1시간", "1 hour", "1時間", "1小时", "1 hora" },
                    new[] { "6시간", "6 hours", "6時間", "6小时", "6 horas" },
                    new[] { "24시간", "24 hours", "24時間", "24小时", "24 horas" },
                    new[] { "일주일", "1 week", "1週間", "1周", "1 semana" },
                },
                R0926PeopleSettings.Default, out var peopleTabs, out var peopleLabels);

            // 보물찾기 — 계정 설정이라 서버에 있다(R0926SettingsPanel · /api/hunts/prefs). 참여를 끄면 알림 칸이 흐려진다 (2026-10-12)
            SectionLabel(content.transform, "SecHunt", new[] { "보물찾기", "Treasure hunts", "宝探し", "寻宝", "Búsqueda del tesoro" });
            var gh = Group(content.transform, "GroupHunt");
            var huntCg = Ensure<CanvasGroup>(gh);
            var hunt = SettingRow(gh.transform, "RowHunt", new[] { "보물찾기 참여", "Join treasure hunts", "宝探しに参加", "参与寻宝", "Participar" },
                new[] { "끄면 근처 게임·알림이 모두 멈춰요", "Off stops nearby games and all hunt alerts", "オフで近くのゲームと通知が止まります", "关闭后不显示附近游戏和通知", "Desactívalo para pausar juegos y avisos" }, false);
            var gha = Group(content.transform, "GroupHuntAlerts");
            var huntAlertCg = Ensure<CanvasGroup>(gha);
            var huntNew = SettingRow(gha.transform, "RowHuntNew", new[] { "새 게임 알림", "New game alerts", "新しいゲームの通知", "新游戏通知", "Avisos de juegos nuevos" },
                new[] { "근처에 보물이 숨겨지면 알려요", "When a treasure is hidden nearby", "近くに宝が隠されたら通知します", "附近有人藏宝时通知", "Cuando esconden un tesoro cerca" }, false);
            var huntNear = SettingRow(gha.transform, "RowHuntNear", new[] { "가까워지면 진동", "Vibrate when close", "近づくと振動", "靠近时振动", "Vibrar al acercarte" },
                new[] { "참가한 게임의 보물에 다가갈 때마다", "As you near a joined game's treasure", "参加中の宝に近づくたびに", "每次接近已参加游戏的宝藏", "Al acercarte al tesoro de tu juego" }, false);
            var huntNoteGo = FindOrCreate(content.transform, "HuntNote");
            Ensure<LayoutElement>(huntNoteGo).preferredHeight = 64;
            var huntNote = Txt(huntNoteGo, "로그인하면 보물찾기 설정을 바꿀 수 있어요", 34, Soft, TextAnchor.MiddleLeft, FontStyle.Normal);
            huntNote.horizontalOverflow = HorizontalWrapMode.Wrap;
            huntNote.raycastTarget = false;
            huntNoteGo.SetActive(false);   // 로그인 전·못 불러왔을 때만 (R0926SettingsPanel.RefreshHunt)

            // 화면 — 디스플레이 선택 '물방울 모드 · 네온 모드' (11-23 대표님 S8 — 예전 '기본메뉴 / 물방울메뉴' 자리, 둘 다 고를 수 있다) ·
            // 창 배경 진하기 '50% / 75% / 90%' (11-26 대표님 「'50 / 75 / 90'」 · 기본 75) · 30 / 60 FPS (11-26 대표님: 기본 60 — 10-06 엔 30). 새 글은 한국어만 (2.0.7)
            SectionLabel(content.transform, "SecDisplay", new[] { "화면", "Display", "画面", "显示", "Pantalla" });
            var g5 = Group(content.transform, "GroupDisplay");
            var oldMenu = g5.transform.Find("RowMenuStyle");
            if (oldMenu != null) Object.DestroyImmediate(oldMenu.gameObject);
            var fpsRow = SegRow(g5.transform, "RowFps", new[] { "화면 프레임", "Frame rate", "フレームレート", "帧率", "Fotogramas" },
                new[] { "60 은 더 부드럽고, 30 은 배터리·발열이 덜해요", "60 is smoother, 30 saves battery and heat", "60はなめらか、30は電池と発熱を抑えます", "60 更流畅，30 更省电、发热更少", "60 es más fluido, 30 ahorra batería" },
                new[] { new[] { "30 FPS", "30 FPS", "30 FPS", "30 FPS", "30 FPS" }, new[] { "60 FPS", "60 FPS", "60 FPS", "60 FPS", "60 FPS" } },
                0, out var fpsTabs, out var fpsLabels);
            var displayRow = DisplayRow(g5.transform, out var displayButtons);
            var densityRow = SegRow(g5.transform, "RowDensity", Ko("창 배경 진하기"), Ko("진할수록 뒤 화면이 덜 비쳐요"),
                new[] { Ko("50%"), Ko("75%"), Ko("90%") }, 1, out var densityTabs, out var densityLabels);
            var densityCg = Ensure<CanvasGroup>(densityRow);   // 둘 다 끄면(기본 모양) 흐리게
            // 디스플레이 선택 → 창 배경 진하기 → 화면 프레임 순서 (자리 번호로 옮기면 적용할 때마다 위아래가 뒤바뀐다)
            displayRow.transform.SetAsLastSibling();
            densityRow.transform.SetAsLastSibling();
            fpsRow.transform.SetAsLastSibling();

            // 앱 정보 —목록 맨 아래 '버전'을 펼치면 나오던 문의·개인정보처리방침·데이터 출처를 여기로 (2026-10-06)
            SectionLabel(content.transform, "SecInfo", new[] { "앱 정보", "About", "アプリ情報", "应用信息", "Acerca de" });
            var g4 = Group(content.transform, "GroupInfo");
            var appInfo = Ensure<R0926AppInfo>(g4);
            // 사용가이드 다시 보기 — 맨 위 · 문의 위 (11-26 대표님 26번). 새 글은 한국어만 (2.0.7) · 새 줄은 맨 뒤에 붙으므로 맨 앞으로
            var rGuide = InfoRow(g4.transform, "RowGuide", Ko("사용가이드"), new[] { "" }, true);
            rGuide.transform.SetAsFirstSibling();
            var rMail = InfoRow(g4.transform, "RowContact", new[] { "문의", "Contact", "お問い合わせ", "联系我们", "Contacto" },
                new[] { R0926AppInfo.ContactMail }, true);
            var rInsta = InfoRow(g4.transform, "RowInstagram", new[] { "인스타그램", "Instagram", "Instagram", "Instagram", "Instagram" },
                new[] { "@" + R0926AppInfo.Instagram }, true);
            var rPriv = InfoRow(g4.transform, "RowPrivacy", new[] { "개인정보처리방침", "Privacy policy", "プライバシーポリシー", "隐私政策", "Política de privacidad" },
                new[] { "" }, true);   // 홈페이지로 나가지 않고 앱 안에서 바로 열린다 (2026-10-23)
            // 관광 정보 출처는 오픈소스 라이센스 장 안으로 옮겼다 (Text/licenses_*.txt 맨 위) — 줄은 감춰 둔다
            // (11-30 대표님 「여기 눌렀을 때 '관광정보 출처' 도 그 안에서 보이도록」)
            var oldData = g4.transform.Find("RowData");
            if (oldData != null) oldData.gameObject.SetActive(false);
            var rLicense = InfoRow(g4.transform, "RowLicenses", LicenseWords, new[] { "" }, true);   // 이모지 그림(Fluent Emoji · MIT) 고지 — 앱 안에서 바로 (11-02)
            // 버전은 줄이 아니라 탭 맨 아래에 작게 (2026-10-06 대표님)
            var oldVer = g4.transform.Find("RowVersion");
            if (oldVer != null) Object.DestroyImmediate(oldVer.gameObject);
            // 10-24 대표님 「copy 랑 version footer 조금씩만 아래로」 — 버전 칸 56→80(글은 가운데라 12 아래) · 맨 아래 여백 48→24.
            // 끝까지 내리면 위 '앱 정보' 묶음은 그 자리 그대로, 버전 12 · 저작권 24 만큼 내려간다
            var verFoot = FindOrCreate(content.transform, "VersionFooter");
            Ensure<LayoutElement>(verFoot).preferredHeight = 80;
            var verText = Txt(verFoot, "Version", 30, Muted, TextAnchor.MiddleCenter, FontStyle.Normal);
            // 버전 아래 저작권 그림 — 목록 맨 아래에 있던 것을 여기로 (2026-10-23 대표님: 버전이 위, 저작권이 아래). 목록에서 보던 크기 그대로(높이 약 61)
            var copyFoot = FindOrCreate(content.transform, "CopyrightFooter");
            Ensure<LayoutElement>(copyFoot).preferredHeight = 61;
            var copyImg = Img(copyFoot, Spr("r0926_copyright"), new Color(1, 1, 1, 0.82f), Image.Type.Simple);
            copyImg.preserveAspect = true;
            copyImg.raycastTarget = false;
            Ensure<R0926PixelSnap>(copyFoot);   // 밀 때 떨림 없이 — 글자처럼 1px 씩 통째로 (11-20 대표님 S6 v116)
            var aso = new SerializedObject(appInfo);
            aso.FindProperty("versionText").objectReferenceValue = verText;
            aso.FindProperty("devMark").stringValue = "";   // 12-07 대표님 「'ver.1.2.82' 이렇게만」 — 'dev.sigorpd & ' 뺌
            aso.FindProperty("privacyPage").objectReferenceValue = BuildPrivacyPage(sp);
            aso.FindProperty("licensePage").objectReferenceValue = BuildLicensePage(sp);
            // 사용가이드를 끄면 도크 '목록'과 같은 길로 설정 탭에 돌아온다 (11-30)
            aso.FindProperty("listOpen").objectReferenceValue = Find(sheet.transform.root, "Dock0926")?.transform.Find("List_Button")?.GetComponent<Button>();
            aso.ApplyModifiedPropertiesWithoutUndo();
            Wire(rGuide.GetComponent<Button>(), appInfo.OpenGuide);
            Wire(rMail.GetComponent<Button>(), appInfo.OpenMail);
            Wire(rInsta.GetComponent<Button>(), appInfo.OpenInstagram);
            Wire(rPriv.GetComponent<Button>(), appInfo.OpenPrivacy);
            Wire(rLicense.GetComponent<Button>(), appInfo.OpenLicenses);

            // 새로 만든 칸은 맨 뒤에 붙으므로 순서를 매번 맞춘다
            foreach (var n in new[] { "SecSky", "GroupMaster", "GroupChannels", "SecPlaces", "GroupHidden", "SecPeople", "GroupPeople", "SecHunt", "GroupHunt", "GroupHuntAlerts", "HuntNote", "SecDisplay", "GroupDisplay", "SecInfo", "GroupInfo", "VersionFooter", "CopyrightFooter" })
            {
                var c = content.transform.Find(n);
                if (c != null) c.SetAsLastSibling();
            }

            var panel = Ensure<R0926SettingsPanel>(sp);
            var so = new SerializedObject(panel);
            so.FindProperty("masterSwitch").objectReferenceValue = master;
            so.FindProperty("weatherSwitch").objectReferenceValue = weather;
            so.FindProperty("eventsSwitch").objectReferenceValue = events;
            so.FindProperty("lyingSwitch").objectReferenceValue = lying;
            so.FindProperty("collapsedSwitch").objectReferenceValue = collapsed;
            so.FindProperty("channelGroup").objectReferenceValue = cg;
            SetArray(so.FindProperty("angleTabs"), angleTabs);
            SetArray(so.FindProperty("angleLabels"), angleLabels);
            SetArray(so.FindProperty("fpsTabs"), fpsTabs);
            SetArray(so.FindProperty("fpsLabels"), fpsLabels);
            SetArray(so.FindProperty("displayButtons"), displayButtons);
            SetArray(so.FindProperty("densityTabs"), densityTabs);
            SetArray(so.FindProperty("densityLabels"), densityLabels);
            so.FindProperty("densityGroup").objectReferenceValue = densityCg;
            so.FindProperty("hiddenText").objectReferenceValue = ht;
            so.FindProperty("showAllRow").objectReferenceValue = showAll;
            so.FindProperty("removeSwitch").objectReferenceValue = removeX;
            so.FindProperty("nearStartSwitch").objectReferenceValue = nearStart;
            SetArray(so.FindProperty("fadeTabs"), fadeTabs);
            SetArray(so.FindProperty("fadeLabels"), fadeLabels);
            SetArray(so.FindProperty("peopleTabs"), peopleTabs);
            SetArray(so.FindProperty("peopleLabels"), peopleLabels);
            so.FindProperty("huntSwitch").objectReferenceValue = hunt;
            so.FindProperty("huntNewSwitch").objectReferenceValue = huntNew;
            so.FindProperty("huntNearSwitch").objectReferenceValue = huntNear;
            so.FindProperty("huntGroup").objectReferenceValue = huntCg;
            so.FindProperty("huntAlertGroup").objectReferenceValue = huntAlertCg;
            so.FindProperty("huntNote").objectReferenceValue = huntNote;
            so.FindProperty("switchOn").objectReferenceValue = Spr("r0926_sw_on");
            so.FindProperty("switchOff").objectReferenceValue = Spr("r0926_sw_off");
            so.ApplyModifiedPropertiesWithoutUndo();

            Wire(master.GetComponent<Button>(), panel.ToggleMaster);
            Wire(weather.GetComponent<Button>(), panel.ToggleWeather);
            Wire(events.GetComponent<Button>(), panel.ToggleEvents);
            Wire(lying.GetComponent<Button>(), panel.ToggleLying);
            Wire(collapsed.GetComponent<Button>(), panel.ToggleCollapsed);
            Wire(removeX.GetComponent<Button>(), panel.ToggleRemove);
            Wire(nearStart.GetComponent<Button>(), panel.ToggleNearStart);
            Wire(hunt.GetComponent<Button>(), panel.ToggleHunt);
            Wire(huntNew.GetComponent<Button>(), panel.ToggleHuntNew);
            Wire(huntNear.GetComponent<Button>(), panel.ToggleHuntNear);
            Wire(showBtn.GetComponent<Button>(), panel.ShowAllHidden);
            for (int i = 0; i < angleTabs.Length; i++)
            {
                var b = angleTabs[i].GetComponent<Button>();
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, panel.SetAngle, i);
                EditorUtility.SetDirty(b);
            }
            for (int i = 0; i < fpsTabs.Length; i++)
            {
                var b = fpsTabs[i].GetComponent<Button>();
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, panel.SetFps, i);
                EditorUtility.SetDirty(b);
            }
            Wire(displayButtons[0].GetComponent<Button>(), panel.ToggleDroplet);
            Wire(displayButtons[1].GetComponent<Button>(), panel.ToggleNeon);
            for (int i = 0; i < densityTabs.Length; i++)
            {
                var b = densityTabs[i].GetComponent<Button>();
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, panel.SetDensity, i);
                EditorUtility.SetDirty(b);
            }
            for (int i = 0; i < fadeTabs.Length; i++)
            {
                var b = fadeTabs[i].GetComponent<Button>();
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, panel.SetFarFade, i);
                EditorUtility.SetDirty(b);
            }
            for (int i = 0; i < peopleTabs.Length; i++)
            {
                var b = peopleTabs[i].GetComponent<Button>();
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, panel.SetPeopleWindow, i);
                EditorUtility.SetDirty(b);
            }
            return sp;
        }

        private const float PrivacyTopH = 120f;

        // 한국어는 「라이센스」 (11-30 대표님 「'오픈소스 라이선스' 가 아닌 '오픈소스 라이센스' 라고」)
        private static readonly string[] LicenseWords = { "오픈소스 라이센스", "Open source licenses", "オープンソースライセンス", "开源许可", "Licencias de código abierto" };

        /// <summary>설정 › 앱 정보 › 개인정보처리방침 — 설정 쪽을 덮는 한 장 (2026-10-23 대표님: 홈페이지로 보내지 말고 바로 보이게).
        /// 글 줄은 실행 때 R0926PrivacyPage 가 Text/privacy_*.txt 를 읽어 만든다 — 여기서는 틀과 글 본(本)만</summary>
        private static R0926PrivacyPage BuildPrivacyPage(GameObject sp) =>
            BuildTextPage(sp, "PrivacyPage0926", new[] { "개인정보처리방침", "Privacy policy", "プライバシーポリシー", "隐私政策", "Política de privacidad" }, "privacy");

        /// <summary>설정 › 앱 정보 › 오픈소스 라이센스 — 같은 모양의 한 장, 글은 Text/licenses_*.txt (이모지 그림 Fluent Emoji · MIT 고지 · 11-02)</summary>
        private static R0926PrivacyPage BuildLicensePage(GameObject sp) => BuildTextPage(sp, "LicensePage0926", LicenseWords, "licenses");

        private static R0926PrivacyPage BuildTextPage(GameObject sp, string name, string[] words, string textName)
        {
            var page = FindOrCreate(sp.transform, name);
            page.transform.SetAsLastSibling();
            Stretch(RT(page));
            Img(page, Spr("r0926_pill"), new Color(Sheet.r, Sheet.g, Sheet.b, 1f), Image.Type.Sliced, 64f / CardRadius).raycastTarget = true;

            // 맨 위 '‹ 제목' — 줄 전체가 닫기 버튼 (안드로이드 뒤로가기도 이 버튼)
            var top = FindOrCreate(page.transform, "Top0926");
            SetRect(RT(top), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, PrivacyTopH));
            Img(top, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var backBtn = Ensure<Button>(top);
            backBtn.transition = Selectable.Transition.None;
            Ensure<ClickButtonOnBack>(top);
            var icon = FindOrCreate(top.transform, "Icon0926");   // 대화방·팔로우 제목줄의 뒤로 그림과 같은 것
            SetRect(RT(icon), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(SheetPad - 20, 0), new Vector2(72, 72));
            Img(icon, Spr("r0926_i_back"), Ink, Image.Type.Simple).raycastTarget = false;
            var title = FindOrCreate(top.transform, "Title");
            SetRect(RT(title), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(SheetPad + 64, 0), new Vector2(-(SheetPad * 2 + 64), PrivacyTopH));
            Txt(title, words[0], 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            Loc(title, words[0], words[1], words[2], words[3], words[4]);
            var line = FindOrCreate(top.transform, "Line");
            SetRect(RT(line), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(-SheetPad * 2, 2));
            Img(line, null, new Color(1, 1, 1, 0.07f), Image.Type.Simple).raycastTarget = false;

            // 본문 — 세로로만 넘긴다 (옆으로 밀면 목록·지도로 넘어간다: R0926SheetModes)
            var sv = FindOrCreate(page.transform, "Scroll0926");
            Stretch(RT(sv));
            RT(sv).offsetMin = new Vector2(0, 24);
            RT(sv).offsetMax = new Vector2(0, -PrivacyTopH);
            var sr = Ensure<ScrollRect>(sv);
            sr.horizontal = false; sr.vertical = true; sr.scrollSensitivity = 30; sr.movementType = ScrollRect.MovementType.Elastic;
            var vp = FindOrCreate(sv.transform, "Viewport");
            Stretch(RT(vp));
            Ensure<RectMask2D>(vp);
            Img(vp, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var content = FindOrCreate(vp.transform, "Content");
            SetRect(RT(content), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            var vl = Ensure<VerticalLayoutGroup>(content);
            vl.padding = new RectOffset((int)SheetPad, (int)SheetPad, 28, 72); vl.spacing = 10;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(content).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            sr.viewport = RT(vp); sr.content = RT(content);
            EditorUtility.SetDirty(sr);

            var pp = Ensure<R0926PrivacyPage>(page);
            var so = new SerializedObject(pp);
            so.FindProperty("korean").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Redesign0926/Text/" + textName + "_ko.txt");
            so.FindProperty("english").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Redesign0926/Text/" + textName + "_en.txt");
            so.FindProperty("scroll").objectReferenceValue = sr;
            so.FindProperty("content").objectReferenceValue = RT(content);
            so.FindProperty("headTemplate").objectReferenceValue = PrivacyTpl(content, "HeadTpl", 42, Ink, FontStyle.Bold);
            so.FindProperty("subTemplate").objectReferenceValue = PrivacyTpl(content, "SubTpl", 38, Soft, FontStyle.Bold);
            so.FindProperty("bodyTemplate").objectReferenceValue = PrivacyTpl(content, "BodyTpl", 36, Soft, FontStyle.Normal);
            so.FindProperty("noteTemplate").objectReferenceValue = PrivacyTpl(content, "NoteTpl", 32, Muted, FontStyle.Normal);
            // 들어오는 동안 설정 목록은 왼쪽으로 같이 밀려 나가며 사라진다 — 겹쳐 비치지 않게 (11-30)
            so.FindProperty("under").objectReferenceValue = sp.transform.Find("Viewport") as RectTransform;
            so.ApplyModifiedPropertiesWithoutUndo();
            Wire(backBtn, pp.Close);
            page.SetActive(false);
            return pp;
        }

        private static Text PrivacyTpl(GameObject content, string name, float size, Color c, FontStyle style)
        {
            var go = FindOrCreate(content.transform, name);
            var t = Txt(go, "", size, c, TextAnchor.UpperLeft, style);
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.lineSpacing = 1.15f;
            t.supportRichText = false;
            go.SetActive(false);
            return t;
        }

        private static void SectionLabel(Transform parent, string name, string[] words)
        {
            var l = FindOrCreate(parent, name);
            Ensure<LayoutElement>(l).preferredHeight = 72;
            Txt(l, words[0], 36, Muted, TextAnchor.LowerLeft, FontStyle.Bold);
            Loc(l, words[0], words[1], words[2], words[3], words[4]);
        }

        private static GameObject Group(Transform parent, string name)
        {
            var g = FindOrCreate(parent, name);
            Img(g, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 46f).raycastTarget = false;
            var v = Ensure<VerticalLayoutGroup>(g);
            v.padding = new RectOffset(36, 36, 8, 8); v.spacing = 0;
            v.childControlWidth = true; v.childControlHeight = true; v.childForceExpandWidth = true; v.childForceExpandHeight = false;
            Ensure<ContentSizeFitter>(g).verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            return g;
        }

        /// <summary>
        /// 제목 + 설명 + 오른쪽 스위치 한 줄. 스위치(와 둘레 손가락 여유 칸)만 버튼이다 — 제목 · 설명 글을 눌러도 바뀌지 않는다
        /// (12-06 대표님 「설정 화면을 밀다가 설명 글이 잘못 눌려 설정이 바뀌면 안 된다」 — 예전엔 줄 전체가 버튼). 스위치 Image 를 돌려준다
        /// </summary>
        private static Image SettingRow(Transform parent, string name, string[] title, string[] sub, bool soon)
        {
            var row = FindOrCreate(parent, name);
            Ensure<LayoutElement>(row).preferredHeight = 176;
            Img(row, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;   // 누름은 받아 두되(밀기는 목록으로) 아무것도 바꾸지 않는다
            var rowBtn = row.GetComponent<Button>();
            if (rowBtn != null) Object.DestroyImmediate(rowBtn);
            var t = FindOrCreate(row.transform, "Title");
            SetRect(RT(t), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(0, 5), new Vector2(-SwitchW - 50, 60));
            var tt = Txt(t, title[0], 44, Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            tt.horizontalOverflow = HorizontalWrapMode.Overflow;
            Loc(t, title[0], title[1], title[2], title[3], title[4]);
            var s = FindOrCreate(row.transform, "Sub");
            SetRect(RT(s), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(0, -3), new Vector2(-SwitchW - 50, 52));
            var st = Txt(s, sub[0], 34, Muted, TextAnchor.UpperLeft, FontStyle.Normal);
            st.horizontalOverflow = HorizontalWrapMode.Wrap; st.verticalOverflow = VerticalWrapMode.Truncate;
            Loc(s, sub[0], sub[1], sub[2], sub[3], sub[4]);
            var soonTag = row.transform.Find("Soon");
            if (soon)
            {
                var b = soonTag != null ? soonTag.gameObject : NewUI("Soon", row.transform);
                SetRect(RT(b), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-SwitchW - 18, 0), new Vector2(84, 48));
                Img(b, Spr("r0926_pill"), new Color(Pink.r, Pink.g, Pink.b, 0.16f), Image.Type.Sliced, 64f / 24f).raycastTarget = false;
                var bt = FindOrCreate(b.transform, "Text");
                Stretch(RT(bt));
                Txt(bt, "곧", 29, Pink, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
                Loc(bt, "곧", "Soon", "近日", "即将", "Pronto");
            }
            else if (soonTag != null) Object.DestroyImmediate(soonTag.gameObject);
            var sw = FindOrCreate(row.transform, "Switch");
            SetRect(RT(sw), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(SwitchW, SwitchHgt));
            var img = Img(sw, Spr("r0926_sw_on"), Color.white, Image.Type.Simple);
            img.raycastTarget = true;
            Ensure<Button>(sw).transition = Selectable.Transition.None;
            // 손가락 여유 칸 — 스위치 둘레로만 조금 넓힌다. 왼쪽 끝이 글자 칸(오른쪽에서 SwitchW+50)에 닿지 않게
            var hit = FindOrCreate(sw.transform, "Hit");
            var hrt = RT(hit);
            hrt.anchorMin = Vector2.zero; hrt.anchorMax = Vector2.one; hrt.pivot = new Vector2(0.5f, 0.5f);
            hrt.offsetMin = new Vector2(-SwitchHitPadX, -SwitchHitPadY); hrt.offsetMax = new Vector2(SwitchHitPadX, SwitchHitPadY);
            EditorUtility.SetDirty(hrt);
            Img(hit, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            return img;
        }

        private const float SwitchHitPadX = 24f, SwitchHitPadY = 28f;   // 130x76 스위치 → 누르는 칸 178x132 (줄 높이 176 안)

        /// <summary>'앱 정보' 한 줄 — 왼쪽 이름 · 오른쪽 값(누를 수 있으면 › ). value 가 하나면 모든 언어 같은 글</summary>
        private static GameObject InfoRow(Transform parent, string name, string[] title, string[] value, bool tappable)
        {
            var row = FindOrCreate(parent, name);
            Ensure<LayoutElement>(row).preferredHeight = 132;
            Img(row, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = tappable;
            var btn = Ensure<Button>(row);
            btn.transition = Selectable.Transition.None;
            btn.enabled = tappable;
            var t = FindOrCreate(row.transform, "Title");
            SetRect(RT(t), new Vector2(0, 0), new Vector2(0.5f, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            var tt = Txt(t, title[0], 42, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            tt.horizontalOverflow = HorizontalWrapMode.Overflow;
            Loc(t, title[0], title[1], title[2], title[3], title[4]);
            var v = FindOrCreate(row.transform, "Value");
            SetRect(RT(v), new Vector2(0.4f, 0), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(tappable ? -44 : 0, 0), Vector2.zero);
            var vt = Txt(v, value[0], 36, Muted, TextAnchor.MiddleRight, FontStyle.Normal);
            vt.horizontalOverflow = HorizontalWrapMode.Wrap; vt.verticalOverflow = VerticalWrapMode.Truncate;
            if (value.Length >= 5) Loc(v, value[0], value[1], value[2], value[3], value[4]);
            var chev = row.transform.Find("Chevron");
            if (tappable)
            {
                var c = chev != null ? chev.gameObject : NewUI("Chevron", row.transform);
                SetRect(RT(c), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(36, 60));
                Txt(c, "›", 48, Muted, TextAnchor.MiddleRight, FontStyle.Normal).raycastTarget = false;
            }
            else if (chev != null) Object.DestroyImmediate(chev.gameObject);
            return row;
        }

        // 새 글은 한국어만 (2.0.7 — 번역은 대표님이 「번역해줘」 하신 것만). 다른 언어에서도 한국어로 보인다
        private static string[] Ko(string s) => new[] { s, s, s, s, s };

        private static readonly Color DisplayBlue = new Color(125f / 255f, 185f / 255f, 1f, 1f);   // 시안 --blue #7DB9FF
        private static readonly Color DisplayCheckInk = new Color(6f / 255f, 16f / 255f, 31f / 255f, 1f);

        /// <summary>
        /// 디스플레이 선택 — 제목 + 설명 + 아래 두 칸(물방울 모드 · 네온 모드). 칸마다 따로 켜고 끈다 (둘 다 · 하나만 · 둘 다 끔 = 기본 모양).
        /// 칸 = 옅은 바탕 + 테두리 + 체크 동그라미 · 이름. 켜진 칸의 색은 R0926SettingsPanel.Refresh 가 칠한다 (시안 .dsel)
        /// </summary>
        private static GameObject DisplayRow(Transform parent, out Image[] buttons)
        {
            var row = FindOrCreate(parent, "RowDisplayMode");
            Ensure<LayoutElement>(row).preferredHeight = 270;
            var t = FindOrCreate(row.transform, "Title");
            SetRect(RT(t), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -26), new Vector2(0, 60));
            Txt(t, "디스플레이 선택", 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            var s = FindOrCreate(row.transform, "Sub");
            SetRect(RT(s), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -88), new Vector2(0, 50));
            Txt(s, "둘 다 고를 수 있어요 · 둘 다 끄면 기본 모양", 34, Muted, TextAnchor.MiddleLeft, FontStyle.Normal);
            var grid = FindOrCreate(row.transform, "Buttons");
            SetRect(RT(grid), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(0, 92));
            var h = Ensure<HorizontalLayoutGroup>(grid);
            h.padding = new RectOffset(0, 0, 0, 0); h.spacing = 26;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            string[] words = { "물방울 모드", "네온 모드" };
            buttons = new Image[words.Length];
            for (int i = 0; i < words.Length; i++)
            {
                var b = FindOrCreate(grid.transform, "Mode" + i);
                buttons[i] = Img(b, Spr("r0926_pill"), new Color(1, 1, 1, 0.07f), Image.Type.Sliced, 63f / 40f);
                buttons[i].raycastTarget = true;
                Ensure<Button>(b).transition = Selectable.Transition.None;
                var ring = FindOrCreate(b.transform, "Ring");
                Stretch(RT(ring));
                Img(ring, Spr("r0926_pill_ring"), new Color(1, 1, 1, 0.14f), Image.Type.Sliced, 63f / 40f).raycastTarget = false;
                // 체크 동그라미 + 이름 — 한 묶음으로 칸 가운데
                var inner = FindOrCreate(b.transform, "Inner");
                SetRect(RT(inner), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 92));
                var ih = Ensure<HorizontalLayoutGroup>(inner);
                ih.padding = new RectOffset(0, 0, 0, 0); ih.spacing = 22; ih.childAlignment = TextAnchor.MiddleCenter;
                ih.childControlWidth = true; ih.childControlHeight = true; ih.childForceExpandWidth = false; ih.childForceExpandHeight = false;
                Ensure<ContentSizeFitter>(inner).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
                var box = FindOrCreate(inner.transform, "Box");
                var ble = Ensure<LayoutElement>(box);
                ble.preferredWidth = 52; ble.preferredHeight = 52;
                Img(box, Spr("r0926_ring_mini"), new Color(1, 1, 1, 0.4f), Image.Type.Simple).raycastTarget = false;
                Ensure<R0926SkinIgnore>(box);   // 체크는 물방울 모드에서도 꽉 찬 파랑 그대로
                var fill = FindOrCreate(box.transform, "Fill");
                Stretch(RT(fill));
                Img(fill, Spr("r0926_circle"), DisplayBlue, Image.Type.Simple).raycastTarget = false;
                var chk = FindOrCreate(box.transform, "Check");
                SetRect(RT(chk), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(34, 34));
                Img(chk, Spr("r0926_i_check"), DisplayCheckInk, Image.Type.Simple).raycastTarget = false;
                var lt = FindOrCreate(inner.transform, "Text");
                Ensure<LayoutElement>(lt).preferredHeight = 92;
                var tx = Txt(lt, words[i], 38, Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
                tx.horizontalOverflow = HorizontalWrapMode.Overflow;
                tx.raycastTarget = false;
            }
            return row;
        }

        private static GameObject AngleRow(Transform parent, out Image[] tabs, out Text[] labels)
        {
            return SegRow(parent, "RowAngle", new[] { "보이는 각도", "When to show", "表示する角度", "显示角度", "Cuándo mostrar" },
                new[] { "휴대폰을 얼마나 들어야 하늘 화면이 뜰지", "How far to tilt your phone up", "どれだけ上に向けたら表示するか", "手机抬高多少时显示", "Cuánto inclinar el móvil" },
                new[]
                {
                    new[] { "조금만 들어도", "A little", "少し", "稍微", "Un poco" },
                    new[] { "보통", "Normal", "ふつう", "一般", "Normal" },
                    new[] { "똑바로 위", "Straight up", "真上", "正上方", "Hacia arriba" },
                }, 1, out tabs, out labels);
        }

        /// <summary>제목 + 설명 + 아래 칸 나눔 고르기(보이는 각도 · 화면 프레임). 고른 칸 표시는 R0926SettingsPanel.Refresh 가 칠한다</summary>
        private static GameObject SegRow(Transform parent, string name, string[] title, string[] sub, string[][] words, int selected, out Image[] tabs, out Text[] labels)
        {
            var row = FindOrCreate(parent, name);
            Ensure<LayoutElement>(row).preferredHeight = 270;
            var t = FindOrCreate(row.transform, "Title");
            SetRect(RT(t), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -26), new Vector2(0, 60));
            Txt(t, title[0], 44, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            Loc(t, title[0], title[1], title[2], title[3], title[4]);
            var s = FindOrCreate(row.transform, "Sub");
            SetRect(RT(s), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(0, -88), new Vector2(0, 50));
            Txt(s, sub[0], 34, Muted, TextAnchor.MiddleLeft, FontStyle.Normal);
            Loc(s, sub[0], sub[1], sub[2], sub[3], sub[4]);
            var seg = FindOrCreate(row.transform, "Seg");
            SetRect(RT(seg), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(0, 92));
            Img(seg, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / 46f).raycastTarget = true;
            var h = Ensure<HorizontalLayoutGroup>(seg);
            h.padding = new RectOffset(6, 6, 6, 6); h.spacing = 4;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            int n = words.Length;
            tabs = new Image[n]; labels = new Text[n];
            for (int i = 0; i < n; i++)
            {
                var tab = FindOrCreate(seg.transform, "Step" + i);
                tabs[i] = Img(tab, Spr("r0926_pill"), new Color(1, 1, 1, i == selected ? 0.14f : 0f), Image.Type.Sliced, 64f / 40f);
                tabs[i].raycastTarget = true;
                Ensure<Button>(tab).transition = Selectable.Transition.None;
                var lt = FindOrCreate(tab.transform, "Text");
                Stretch(RT(lt));
                labels[i] = Txt(lt, words[i][0], 36, i == selected ? Ink : Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
                Loc(lt, words[i][0], words[i][1], words[i][2], words[i][3], words[i][4]);
            }
            for (int i = n; seg.transform.Find("Step" + i) != null; i++)   // 칸 수를 줄였으면 남은 칸을 지운다
                Object.DestroyImmediate(seg.transform.Find("Step" + i).gameObject);
            return row;
        }

        private static void Wire(Button b, UnityEngine.Events.UnityAction action)
        {
            if (b == null) return;
            ResetListeners(b);
            UnityEventTools.AddPersistentListener(b.onClick, action);
            EditorUtility.SetDirty(b);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            EditorUtility.SetDirty(rt);
        }

        private static GameObject SegTab(Transform seg, string name, int index, string label, string[] words)
        {
            var tab = FindOrCreate(seg, name);
            SetRect(RT(tab), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(6 + index * SegTabW, 0), new Vector2(SegTabW, HeaderH - 12));
            Img(tab, Spr("r0926_pill"), new Color(1, 1, 1, index == 0 ? 0.14f : 0f), Image.Type.Sliced, 64f / ((HeaderH - 12) / 2f)).raycastTarget = true;
            Ensure<Button>(tab).transition = Selectable.Transition.None;
            var t = FindOrCreate(tab.transform, "Text");
            Stretch(RT(t));
            var tt = Txt(t, label, 44, index == 0 ? Ink : Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            tt.horizontalOverflow = HorizontalWrapMode.Overflow;   // 긴 언어(Settings·Ajustes)도 줄바꿈 없이
            Loc(t, words[0], words[1], words[2], words[3], words[4]);
            return tab;
        }

        private static GameObject CtrlButton(Transform parent, string name, string glyph, string icon)
        {
            var b = FindOrCreate(parent, name);
            Img(b, Spr("r0926_circle"), new Color(0.055f, 0.067f, 0.078f, 0.9f), Image.Type.Simple).raycastTarget = true;
            Ensure<Button>(b).transition = Selectable.Transition.None;
            var g = FindOrCreate(b.transform, "Glyph");
            if (icon != null)
            {
                SetRect(RT(g), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56));
                Img(g, Spr(icon), Ink, Image.Type.Simple).raycastTarget = false;
            }
            else
            {
                Stretch(RT(g));
                Txt(g, glyph, 60, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            return b;
        }

        // 아바타: Avatar(묶음) > Face(원형 마스크) > Photo · Initial,  Avatar > Live(초록 점)
        private static GameObject BuildAvatar(Transform parent, float size, bool ring)
        {
            var av = FindOrCreate(parent, "Avatar");
            Ensure<CanvasGroup>(av);
            if (ring)
            {
                var r = FindOrCreate(av.transform, "Ring");
                SetRect(RT(r), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size + 10, size + 10));
                Img(r, Spr("r0926_circle"), Color.white, Image.Type.Simple).raycastTarget = false;
                r.transform.SetAsFirstSibling();
            }
            var face = FindOrCreate(av.transform, "Face");
            SetRect(RT(face), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size));
            Img(face, Spr("r0926_circle"), new Color(0.97f, 0.78f, 0.45f), Image.Type.Simple).raycastTarget = true;
            Ensure<Mask>(face).showMaskGraphic = true;
            var photo = FindOrCreate(face.transform, "Photo");
            Stretch(RT(photo));
            var ph = Ensure<RawImage>(photo); ph.raycastTarget = false; ph.enabled = false;
            var ini = FindOrCreate(face.transform, "Initial");
            Stretch(RT(ini));
            Txt(ini, "M", size * 0.42f, Dark, TextAnchor.MiddleCenter, FontStyle.Bold);
            ini.transform.SetAsFirstSibling();   // 사진이 있으면 글자를 덮는다
            var live = FindOrCreate(av.transform, "Live");
            SetRect(RT(live), new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(4, -4), new Vector2(size * 0.34f, size * 0.34f));
            Img(live, Spr("r0926_circle"), new Color(Sheet.r, Sheet.g, Sheet.b, 1f), Image.Type.Simple).raycastTarget = false;
            var liveIn = FindOrCreate(live.transform, "In");
            SetRect(RT(liveIn), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.22f, size * 0.22f));
            Img(liveIn, Spr("r0926_circle"), Green, Image.Type.Simple).raycastTarget = false;
            return av;
        }

        private static GameObject BuildPinTemplate(Transform pins)
        {
            var pin = FindOrCreate(pins, "PinTemplate0926");
            SetRect(RT(pin), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(240, 184));
            Img(pin, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            Ensure<Button>(pin).transition = Selectable.Transition.None;
            var av = BuildAvatar(pin.transform, 104, true);
            SetRect(RT(av), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(116, 116));
            var name = FindOrCreate(pin.transform, "Name");
            SetRect(RT(name), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 0), new Vector2(150, 52));
            Img(name, Spr("r0926_pill"), new Color(0.055f, 0.067f, 0.078f, 0.88f), Image.Type.Sliced, 64f / 26f).raycastTarget = false;
            var nh = Ensure<HorizontalLayoutGroup>(name);
            nh.padding = new RectOffset(20, 20, 0, 0); nh.childAlignment = TextAnchor.MiddleCenter;
            nh.childControlWidth = true; nh.childControlHeight = true; nh.childForceExpandWidth = false; nh.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(name).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var nt = FindOrCreate(name.transform, "Text");
            Txt(nt, "name", 34, Soft, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            // 겹친 친구 — 가장 최근 친구 사진 오른쪽 위 '+N' (11-05 대표님 · R0926FriendsMap 이 켜고 숫자를 넣는다)
            var mid = new Vector2(0.5f, 0.5f);
            var more = FindOrCreate(pin.transform, "More");
            SetRect(RT(more), new Vector2(0.5f, 1), new Vector2(0.5f, 1), mid, new Vector2(48, -18), new Vector2(78, 56));
            Img(more, Spr("r0926_pill"), Color.white, Image.Type.Sliced, 64f / 28f).raycastTarget = false;
            var moreIn = FindOrCreate(more.transform, "In");
            SetRect(RT(moreIn), mid, mid, mid, Vector2.zero, new Vector2(70, 48));
            Img(moreIn, Spr("r0926_pill"), Pink, Image.Type.Sliced, 64f / 24f).raycastTarget = false;
            var moreT = FindOrCreate(moreIn.transform, "Text");
            Stretch(RT(moreT));
            Txt(moreT, "+1", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            more.transform.SetAsLastSibling();
            more.SetActive(false);
            pin.SetActive(false);
            return pin;
        }

        // 깊이 확대했을 때 친구 핀 둘레의 '이 근처' 원 — 크기는 실행 때 지도 배율로 정한다 (R0926FriendsMap.AreaRadius)
        private static GameObject BuildAreaTemplate(Transform pins)
        {
            var area = FindOrCreate(pins, "AreaTemplate0926");
            area.transform.SetAsFirstSibling();
            SetRect(RT(area), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 200));
            Img(area, Spr("r0926_circle"), new Color(Ink.r, Ink.g, Ink.b, 0.025f), Image.Type.Simple).raycastTarget = false;   // 리니어 색 공간 — 어두운 지도 위에선 이 정도가 옅은 회색
            area.SetActive(false);
            return area;
        }

        private static GameObject BuildClusterTemplate(Transform pins)
        {
            var c = FindOrCreate(pins, "ClusterTemplate0926");
            SetRect(RT(c), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(156, 156));
            Img(c, Spr("r0926_circle"), new Color(Ink.r, Ink.g, Ink.b, 0.16f), Image.Type.Simple).raycastTarget = true;
            Ensure<Button>(c).transition = Selectable.Transition.None;
            var inner = FindOrCreate(c.transform, "Inner");
            SetRect(RT(inner), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(116, 116));
            Img(inner, Spr("r0926_circle"), Ink, Image.Type.Simple).raycastTarget = false;
            var t = FindOrCreate(inner.transform, "Text");
            Stretch(RT(t));
            Txt(t, "3", 50, Dark, TextAnchor.MiddleCenter, FontStyle.Bold);
            c.SetActive(false);
            return c;
        }

        private static GameObject BuildFriendRowTemplate(Transform content)
        {
            var row = FindOrCreate(content, "RowTemplate0926");
            Ensure<LayoutElement>(row).preferredHeight = 150;
            Img(row, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            Ensure<Button>(row).transition = Selectable.Transition.None;
            var sel = FindOrCreate(row.transform, "Sel");
            Stretch(RT(sel));
            Img(sel, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / 36f).raycastTarget = false;
            sel.SetActive(false);
            var av = BuildAvatar(row.transform, 104, false);
            SetRect(RT(av), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(104, 104));
            Ensure<Button>(av).transition = Selectable.Transition.None;   // 동그란 사진은 프로필 · 줄의 나머지는 그 자리로 (11-05 대표님 — R0926FriendsMap)
            var name = FindOrCreate(row.transform, "Name");
            SetRect(RT(name), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0), new Vector2(156, 2), new Vector2(-176, 58));
            var nameT = Txt(name, "@name", 46, Ink, TextAnchor.LowerLeft, FontStyle.Bold);
            nameT.horizontalOverflow = HorizontalWrapMode.Overflow; nameT.verticalOverflow = VerticalWrapMode.Overflow;   // 한 줄 — 글자 줄높이(1.3배)가 칸보다 커도 사라지지 않게
            var sub = FindOrCreate(row.transform, "Sub");
            SetRect(RT(sub), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 1), new Vector2(156, -4), new Vector2(-176, 50));
            var subT = Txt(sub, "", 37, Muted, TextAnchor.UpperLeft, FontStyle.Normal);
            subT.horizontalOverflow = HorizontalWrapMode.Overflow; subT.verticalOverflow = VerticalWrapMode.Overflow;
            // 보물찾기 줄은 아바타 대신 이 그림 (R0926FriendsMap.AddHuntRows 가 켠다)
            var hi = FindOrCreate(row.transform, "HuntIcon");
            SetRect(RT(hi), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(104, 104));
            var center = new Vector2(0.5f, 0.5f);
            var ring = FindOrCreate(hi.transform, "Ring");
            Stretch(RT(ring));
            Img(ring, Spr("r0926_circle"), HuntGold, Image.Type.Simple).raycastTarget = false;
            var face = FindOrCreate(ring.transform, "Face");
            SetRect(RT(face), center, center, center, Vector2.zero, new Vector2(92, 92));
            Img(face, Spr("r0926_circle"), Dark, Image.Type.Simple).raycastTarget = false;
            var icon = FindOrCreate(face.transform, "Icon");
            SetRect(RT(icon), center, center, center, new Vector2(0, 2), new Vector2(72, 72));
            var ii = Img(icon, Spr("r0926_i_treasure"), Color.white, Image.Type.Simple);
            ii.raycastTarget = false; ii.preserveAspect = true;
            var lk = FindOrCreate(ring.transform, "Lock");
            SetRect(RT(lk), center, center, center, new Vector2(36, -36), new Vector2(44, 44));
            Img(lk, Spr("r0926_circle"), HuntGold, Image.Type.Simple).raycastTarget = false;
            var lf = FindOrCreate(lk.transform, "Face");
            SetRect(RT(lf), center, center, center, Vector2.zero, new Vector2(36, 36));
            Img(lf, Spr("r0926_circle"), Dark, Image.Type.Simple).raycastTarget = false;
            var lg = FindOrCreate(lf.transform, "Glyph");
            SetRect(RT(lg), center, center, center, new Vector2(0, 1), new Vector2(24, 24));
            var lgi = Img(lg, Spr("r0926_lock"), HuntGold, Image.Type.Simple);
            lgi.raycastTarget = false; lgi.preserveAspect = true;
            lk.SetActive(false);
            hi.SetActive(false);
            row.SetActive(false);
            return row;
        }

        // 목록의 '근처 보물찾기' 제목 줄 — 금빛 작은 제목 (친구 줄 아래, 가까운 순 보물찾기 줄 앞에 한 번)
        private static GameObject BuildHuntSectionTemplate(Transform content)
        {
            var sec = FindOrCreate(content, "HuntSection0926");
            Ensure<LayoutElement>(sec).preferredHeight = 104;
            var t = FindOrCreate(sec.transform, "Text");
            SetRect(RT(t), new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(22, -10), new Vector2(-44, 0));
            var tt = Txt(t, "근처 보물찾기", 41, HuntGold, TextAnchor.LowerLeft, FontStyle.Bold);
            tt.horizontalOverflow = HorizontalWrapMode.Overflow;
            sec.SetActive(false);
            return sec;
        }

        // 광고 한 칸: [썸네일] 제목 · 두 줄 문구 · '광고' 표시 · [버튼]
        private static GameObject BuildAdSlot(Transform parent, string placement)
        {
            var card = FindOrCreate(parent, "AdSlot0926");
            Ensure<LayoutElement>(card).preferredHeight = 216;
            Img(card, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 40f).raycastTarget = true;
            Ensure<Button>(card).transition = Selectable.Transition.None;

            var thumb = FindOrCreate(card.transform, "Thumb");
            SetRect(RT(thumb), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(26, 0), new Vector2(150, 150));
            Img(thumb, Spr("r0926_pill"), new Color(Pink.r, Pink.g, Pink.b, 0.16f), Image.Type.Sliced, 64f / 32f).raycastTarget = false;
            Ensure<Mask>(thumb).showMaskGraphic = true;
            var photo = FindOrCreate(thumb.transform, "Photo");
            Stretch(RT(photo));
            var ph = Ensure<RawImage>(photo); ph.raycastTarget = false; ph.enabled = false;
            var icon = FindOrCreate(thumb.transform, "Icon");
            SetRect(RT(icon), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(76, 76));
            Img(icon, Spr("r0926_i_megaphone"), Pink, Image.Type.Simple).raycastTarget = false;

            var badge = FindOrCreate(card.transform, "Badge");
            SetRect(RT(badge), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(204, -32), new Vector2(104, 50));   // 최소 글자 38 이 들어가는 높이 — 46 이면 글이 줄째 사라져 빈 알약이 됐다
            Img(badge, Spr("r0926_pill"), new Color(1, 1, 1, 0.1f), Image.Type.Sliced, 64f / 25f).raycastTarget = false;
            var bt = FindOrCreate(badge.transform, "Text");
            Stretch(RT(bt));
            var btT = Txt(bt, "광고", MinFont, Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            btT.resizeTextForBestFit = false;   // 'Anuncio' 같은 긴 말은 R0926AdSlot 이 알약을 넓혀 담는다
            btT.horizontalOverflow = HorizontalWrapMode.Overflow; btT.verticalOverflow = VerticalWrapMode.Overflow;
            Loc(bt, "광고", "Ad", "広告", "广告", "Anuncio");

            var title = FindOrCreate(card.transform, "Title");
            SetRect(RT(title), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(330, -28), new Vector2(-330 - 262, 60));
            var tt = Txt(title, "이 자리에 가게를 알려 보세요", 41, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            tt.horizontalOverflow = HorizontalWrapMode.Wrap; tt.verticalOverflow = VerticalWrapMode.Truncate;
            var body = FindOrCreate(card.transform, "Body");
            SetRect(RT(body), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(204, -94), new Vector2(-204 - 262, 104));   // 두 줄(35 · 줄간격 1.05)이 꼭 맞게
            var bdy = Txt(body, "동네 반경 안의 우팡 사용자에게만 보여요", 35, Muted, TextAnchor.UpperLeft, FontStyle.Normal);
            bdy.horizontalOverflow = HorizontalWrapMode.Wrap; bdy.verticalOverflow = VerticalWrapMode.Truncate; bdy.lineSpacing = 1.05f;

            var ctaBox = FindOrCreate(card.transform, "Cta");
            SetRect(RT(ctaBox), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-26, 0), new Vector2(216, 82));
            Img(ctaBox, Spr("r0926_pill"), new Color(Pink.r, Pink.g, Pink.b, 0.16f), Image.Type.Sliced, 64f / 41f).raycastTarget = false;
            var ct = FindOrCreate(ctaBox.transform, "Text");
            Stretch(RT(ct));
            Txt(ct, "광고 문의", 35, Pink, TextAnchor.MiddleCenter, FontStyle.Bold);

            var slot = Ensure<R0926AdSlot>(card);
            var so = new SerializedObject(slot);
            so.FindProperty("placement").stringValue = placement;
            so.FindProperty("badge").objectReferenceValue = RT(badge);
            so.FindProperty("photo").objectReferenceValue = ph;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("title").objectReferenceValue = tt;
            so.FindProperty("body").objectReferenceValue = bdy;
            so.FindProperty("cta").objectReferenceValue = ct.GetComponent<Text>();
            so.ApplyModifiedPropertiesWithoutUndo();
            Wire(card.GetComponent<Button>(), slot.Click);
            card.transform.SetAsLastSibling();
            return card;
        }

        private static void EnsureMapImports(List<string> log)
        {
            foreach (var (file, max) in new[] { ("r0926_worldmap", 4096), ("r0926_worldmap_asia", 2048) })
            {
                string path = MapDir + file + ".png";
                var ti = AssetImporter.GetAtPath(path) as TextureImporter;
                if (ti == null) { AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
                if (ti == null) { log.Add("지도 그림 없음: " + path); continue; }
                bool dirty = ti.textureType != TextureImporterType.Default || !ti.mipmapEnabled || ti.maxTextureSize != max
                             || ti.textureCompression != TextureImporterCompression.CompressedHQ || ti.wrapMode != TextureWrapMode.Clamp
                             || ti.alphaSource != TextureImporterAlphaSource.None;
                if (!dirty) continue;
                ti.textureType = TextureImporterType.Default;
                ti.mipmapEnabled = true;
                ti.filterMode = FilterMode.Trilinear;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.maxTextureSize = max;
                ti.alphaSource = TextureImporterAlphaSource.None;
                ti.textureCompression = TextureImporterCompression.CompressedHQ;
                ti.SaveAndReimport();
                log.Add("import " + file);
            }
        }
    }
}
