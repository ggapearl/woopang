using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v144: 단골가게 (12-03 대표님 「'단골등록' 버튼을 만들어서 단골등록이 되도록 하고 등록을 하면 지도에서 이 가게가 보이도록 …
    /// '등록해제' … 'ㅇㅇㅇ님의 단골가게' 라고 리스트가 쭉 나오고 지도에서도 그 때는 그 리스트만 … '돌아가기' 버튼을 적절히 하나 이모지로」).
    ///  · ⋯ 시트 「단골등록」 칸 (Tiles0926/RegularTile0926 — 「가게등록」 다음) → R0926ShopWindow
    ///  · 지도 핀 틀 (RegularPinTemplate0926 — 분홍 테 안에 대표 사진) · 지도 목록 줄 그림 (RowTemplate0926/RegularIcon) → R0926FriendsMap
    ///  · 목록 시트 돌아가기 줄 (RegularBack0926 — 「‹ ㅇㅇㅇ님의 단골가게」 · 내 목록이면 오른쪽 「팔로워에게 공개」 스위치) → R0926RegularView
    ///  · 프로필 카드 「단골가게 N곳 ›」 줄 (RegularRow0926) → R0926RegularProfile · R0926ProfileLayout
    ///  · R0926Regulars (Shop0926) — 등록 · 해제 · 공개 · 보기 상태
    /// ApplyShop 다음에 부른다 (Shop0926 · 「가게등록」 칸 · 프로필 「단골 가게」 줄이 먼저 있어야 한다).
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float RegularBackY = -172f, RegularBackH = 112f;   // 창 제목(-40 … -164) 바로 아래 — R0926RegularView 의 summaryTop · listTop · mapTop 과 짝
        private const float RegularPublicW = 500f;                       // 「팔로워에게 공개」 + 스위치 (R0926RegularView.publicWidth 520 안)
        private const float RegularBackIcon = 44f, RegularBackInset = 62f;

        private static void ApplyRegulars(Transform root, List<string> log)
        {
            var shop = root.Find("Shop0926");
            if (shop == null) { log.Add("단골가게: Shop0926 없음 — 건너뜀"); return; }
            var missing = new List<string>();

            // ── ⋯ 시트 「단골등록」 칸 ──
            var window = shop.GetComponent<R0926ShopWindow>();
            var full = Find(root, "FullScreenPanel");
            var more = full != null ? Find(full.transform, "MoreSheet0926") : null;
            var tiles = more != null ? more.transform.Find("Tiles0926") : null;
            if (window != null && tiles != null)
            {
                var tile = RegularTile(tiles);
                window.regularTile = RT(tile);
                window.regularText = tile.transform.Find("Label0926")?.GetComponent<Text>();
                window.regularIcon = tile.transform.Find("Icon0926")?.GetComponent<Image>();
                window.regularOffSprite = Spr("r0926_i_regular");
                window.regularOnSprite = Spr("r0926_i_regular_on");
                EditorUtility.SetDirty(window);
            }
            else missing.Add("⋯ 시트 칸");

            // ── 목록 시트 ──
            var panel = Find(root, "ListPanel");
            var sheet = panel != null ? Find(panel.transform, "Sheet0926") : null;
            var seg = sheet != null ? sheet.transform.Find("ModeSeg0926") : null;
            var modes = seg != null ? seg.GetComponent<R0926SheetModes>() : null;
            var rows = root.GetComponentInChildren<R0926PlaceRows>(true);

            // ── R0926Regulars ──
            var rg = Ensure<R0926Regulars>(shop.gameObject);
            rg.listPanel = panel;
            rg.listOpen = Find(root, "Dock0926")?.transform.Find("List_Button")?.GetComponent<Button>();
            rg.modes = modes;
            rg.rows = rows;
            EditorUtility.SetDirty(rg);
            if (panel == null || modes == null || rows == null) missing.Add("목록 시트");

            // ── 지도: 핀 틀 · 목록 줄 그림 ──
            var map = root.GetComponentInChildren<R0926FriendsMap>(true);
            var mso = map != null ? new SerializedObject(map) : null;
            var pins = mso != null ? mso.FindProperty("pinLayer").objectReferenceValue as RectTransform : null;
            var rowTpl = mso != null ? mso.FindProperty("rowTemplate").objectReferenceValue as GameObject : null;
            if (pins != null)
            {
                mso.FindProperty("regularPinTemplate").objectReferenceValue = BuildRegularPinTemplate(pins);
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
            else missing.Add("지도 핀 자리");
            if (rowTpl != null) BuildRegularRowIcon(rowTpl.transform);
            else missing.Add("지도 목록 줄 틀");

            // ── 돌아가기 줄 ──
            if (sheet != null) RegularBackRow(sheet, modes);
            else missing.Add("돌아가기 줄");

            // ── 프로필 줄 ──
            if (!RegularProfileRow(root)) missing.Add("프로필 줄");

            log.Add(missing.Count == 0 ? "단골가게: 칸 · 핀 틀 · 줄 그림 · 돌아가기 줄 · 프로필 줄"
                                       : "단골가게: 빠진 것 — " + string.Join(" · ", missing));
        }

        // 「가게등록」(금색) 다음 칸 — 분홍 하트 · 글은 실행 때 「단골등록」 ↔ 「등록해제」 (R0926ShopWindow.Regular — 다섯 언어)
        private static GameObject RegularTile(Transform tiles)
        {
            var tile = FindOrCreate(tiles, "RegularTile0926");
            tile.transform.SetSiblingIndex(tiles.Find("OwnerTile0926") != null ? 1 : 0);
            Ensure<Button>(tile);
            var lb = FindOrCreate(tile.transform, "Label0926");
            Txt(lb, "단골등록", 50, Pink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MoreTile(tile, 1, tiles.childCount, "r0926_i_regular", Pink, null, false);
            var b = tile.GetComponent<Button>();
            b.transition = Selectable.Transition.ColorTint;
            b.targetGraphic = tile.GetComponent<Image>();
            EditorUtility.SetDirty(b);
            tile.SetActive(false);   // 실행 때 R0926ShopWindow 가 켠다 (열쇠가 있는 장소 · 내가 올린 곳이 아닐 때)
            return tile;
        }

        // 보이지 않는 누름 칸
        private static Image RegularHit(GameObject go)
        {
            var hit = Img(go, null, new Color(0, 0, 0, 0), Image.Type.Simple);
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;   // 투명해도 눌리게
            return hit;
        }

        // 동그란 얼굴 — 어두운 원(마스크) 안에 가게 그림, 사진을 받으면 그 위에 (R0926FriendsMap.SetRegPhoto 가 Photo 를 켜고 Icon 을 끈다)
        private static void RegularFace(Transform ring, float size, float icon)
        {
            var c = new Vector2(0.5f, 0.5f);
            var face = FindOrCreate(ring, "Face");
            SetRect(RT(face), c, c, c, Vector2.zero, new Vector2(size, size));
            Img(face, Spr("r0926_circle"), Dark, Image.Type.Simple).raycastTarget = false;
            var mask = Ensure<Mask>(face);
            mask.showMaskGraphic = true;
            EditorUtility.SetDirty(mask);
            var ic = FindOrCreate(face.transform, "Icon");
            SetRect(RT(ic), c, c, c, Vector2.zero, new Vector2(icon, icon));
            var ii = Img(ic, Spr("r0926_i_store"), Soft, Image.Type.Simple);
            ii.raycastTarget = false; ii.preserveAspect = true;
            ic.SetActive(true);
            var photo = FindOrCreate(face.transform, "Photo");
            photo.transform.SetAsLastSibling();
            Stretch(RT(photo));
            RT(photo).localScale = Vector3.one;
            var ph = Ensure<RawImage>(photo);
            ph.texture = null; ph.color = Color.white; ph.raycastTarget = false; ph.enabled = false;
            EditorUtility.SetDirty(ph);
        }

        // 지도의 단골가게 — 친구 · 보물 핀과 같은 틀(240×184 · 원 가운데가 그 자리) · 분홍 테 안에 대표 사진, 아래에 가게 이름, 겹치면 「+N」
        private static GameObject BuildRegularPinTemplate(Transform pins)
        {
            var pin = FindOrCreate(pins, "RegularPinTemplate0926");
            SetRect(RT(pin), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0.5f, 0.66f), Vector2.zero, new Vector2(240, 184));
            RegularHit(pin);
            Ensure<Button>(pin).transition = Selectable.Transition.None;
            var mid = new Vector2(0.5f, 0.5f);
            var ring = FindOrCreate(pin.transform, "Ring");
            SetRect(RT(ring), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(116, 116));
            Img(ring, Spr("r0926_circle"), Pink, Image.Type.Simple).raycastTarget = false;
            RegularFace(ring.transform, 104f, 60f);
            var name = FindOrCreate(pin.transform, "Name");
            SetRect(RT(name), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(150, 52));
            Img(name, Spr("r0926_pill"), new Color(0.055f, 0.067f, 0.078f, 0.88f), Image.Type.Sliced, 64f / 26f).raycastTarget = false;
            var nh = Ensure<HorizontalLayoutGroup>(name);
            nh.padding = new RectOffset(20, 20, 0, 0); nh.childAlignment = TextAnchor.MiddleCenter;
            nh.childControlWidth = true; nh.childControlHeight = true; nh.childForceExpandWidth = false; nh.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(name).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var nt = FindOrCreate(name.transform, "Text");
            Txt(nt, "단골가게", 34, Soft, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            // 한 자리에 여러 곳 — 친구 핀의 「+1」 과 같은 배지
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

        // 지도 목록의 단골가게 줄은 아바타 대신 이 그림 (R0926FriendsMap.BuildRegularRows 가 켠다) — 그림을 누르면 정보 창, 줄의 나머지는 그 자리로
        private static void BuildRegularRowIcon(Transform row)
        {
            var ri = FindOrCreate(row, "RegularIcon");
            SetRect(RT(ri), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(18, 0), new Vector2(104, 104));
            RegularHit(ri);
            Ensure<Button>(ri).transition = Selectable.Transition.None;
            var ring = FindOrCreate(ri.transform, "Ring");
            Stretch(RT(ring));
            Img(ring, Spr("r0926_circle"), Pink, Image.Type.Simple).raycastTarget = false;
            RegularFace(ring.transform, 92f, 54f);
            ri.SetActive(false);
        }

        // 창 제목 아래 「‹ ㅇㅇㅇ님의 단골가게」 — 줄 어디를 눌러도 돌아가기 · 내 목록이면 오른쪽에 「팔로워에게 공개」 스위치
        private static void RegularBackRow(GameObject sheet, R0926SheetModes modes)
        {
            var st = sheet.transform;
            var row = FindOrCreate(st, "RegularBack0926");
            SetRect(RT(row), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, RegularBackY), new Vector2(-SheetPad * 2, RegularBackH));
            var hit = RegularHit(row);
            var back = Ensure<Button>(row);
            back.transition = Selectable.Transition.None;
            back.targetGraphic = hit;
            EditorUtility.SetDirty(back);
            var group = Ensure<CanvasGroup>(row);

            var ic = FindOrCreate(row.transform, "Icon");
            SetRect(RT(ic), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0), new Vector2(RegularBackIcon, RegularBackIcon));
            var ii = Img(ic, Spr("r0926_i_back"), Ink, Image.Type.Simple);
            ii.raycastTarget = false; ii.preserveAspect = true;

            // 한 줄 — 긴 이름은 글자를 줄인다 (칸 높이 64 에는 30 크기 두 줄이 들지 않아 줄바꿈 대신 줄어든다)
            var label = FindOrCreate(row.transform, "Label");
            SetRect(RT(label), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), new Vector2(RegularBackInset, 0), new Vector2(-RegularBackInset, 64));
            var lt = Txt(label, "단골가게", 46, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            lt.horizontalOverflow = HorizontalWrapMode.Wrap; lt.verticalOverflow = VerticalWrapMode.Truncate;
            lt.resizeTextForBestFit = true; lt.resizeTextMinSize = 30; lt.resizeTextMaxSize = 46;
            EditorUtility.SetDirty(lt);

            // 공개 스위치 — 칸 전체가 버튼
            var pub = FindOrCreate(row.transform, "Public0926");
            pub.transform.SetAsLastSibling();
            SetRect(RT(pub), new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(RegularPublicW, 0));
            var pubHit = RegularHit(pub);
            var pubBtn = Ensure<Button>(pub);
            pubBtn.transition = Selectable.Transition.None;
            pubBtn.targetGraphic = pubHit;
            EditorUtility.SetDirty(pubBtn);
            var pl = FindOrCreate(pub.transform, "Label");
            SetRect(RT(pl), new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(-SwitchW - 22, 52));
            var plt = Txt(pl, "팔로워에게 공개", 36, Soft, TextAnchor.MiddleRight, FontStyle.Normal);
            plt.horizontalOverflow = HorizontalWrapMode.Wrap; plt.verticalOverflow = VerticalWrapMode.Truncate;
            plt.resizeTextForBestFit = true; plt.resizeTextMinSize = 24; plt.resizeTextMaxSize = 36;
            EditorUtility.SetDirty(plt);
            Loc(pl, "팔로워에게 공개", "Visible to followers", "フォロワーに公開", "向关注者公开", "Visible para seguidores");
            var sw = FindOrCreate(pub.transform, "Switch");
            SetRect(RT(sw), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(SwitchW, SwitchHgt));
            var swImg = Img(sw, Spr("r0926_sw_off"), Color.white, Image.Type.Simple);
            swImg.raycastTarget = false;
            pub.SetActive(false);
            row.SetActive(false);

            var page = st.Find("ListPage0926");
            var filt = Find(st, "FilterButtonPanel");
            var scroll = page != null ? page.Find("Scroll View") : null;
            var view = Ensure<R0926RegularView>(sheet);
            var so = new SerializedObject(view);
            so.FindProperty("modes").objectReferenceValue = modes;
            so.FindProperty("backRow").objectReferenceValue = RT(row);
            so.FindProperty("backGroup").objectReferenceValue = group;
            so.FindProperty("backLabel").objectReferenceValue = lt;
            so.FindProperty("backButton").objectReferenceValue = back;
            var sheetTitle = st.Find("Header0926/Title");
            so.FindProperty("title").objectReferenceValue = sheetTitle != null ? sheetTitle.GetComponent<Text>() : null;   // 보는 동안 「단골가게」
            so.FindProperty("slider").objectReferenceValue = Find(st, "DistanceSliderUI");
            so.FindProperty("filters").objectReferenceValue = filt != null ? Ensure<CanvasGroup>(filt) : null;
            so.FindProperty("summary").objectReferenceValue = Find(st, "Summary0926")?.transform as RectTransform;
            so.FindProperty("scroll").objectReferenceValue = scroll as RectTransform;
            so.FindProperty("listScroll").objectReferenceValue = scroll != null ? scroll.GetComponent<ScrollRect>() : null;
            so.FindProperty("mapPanel").objectReferenceValue = st.Find("MapPanel0926") as RectTransform;
            so.FindProperty("publicBox").objectReferenceValue = pub;
            so.FindProperty("publicButton").objectReferenceValue = pubBtn;
            so.FindProperty("publicSwitch").objectReferenceValue = swImg;
            so.FindProperty("switchOn").objectReferenceValue = Spr("r0926_sw_on");
            so.FindProperty("switchOff").objectReferenceValue = Spr("r0926_sw_off");
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // 프로필 카드 「단골가게  12곳 ›」 — 「단골 가게」(선결제) 줄 앞 · 보물찾기 묶음 위. 켜고 끄기 · 글은 R0926RegularProfile
        private static bool RegularProfileRow(Transform root)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var bottom = content != null ? content.Find("BottomPanel") : null;
            var lay = content != null ? content.GetComponent<R0926ProfileLayout>() : null;
            if (bottom == null || lay == null) return false;
            var style = R0926ShopStyleIn(root);

            var row = FindOrCreate(bottom, "RegularRow0926");
            Transform before = bottom.Find("ShopRow0926");
            if (before == null) before = bottom.Find("HuntSection0926");
            if (before == null) before = bottom.Find("LogoutButton");
            if (before != null)
            {
                int bi = before.GetSiblingIndex(), ri = row.transform.GetSiblingIndex();
                row.transform.SetSiblingIndex(ri < bi ? bi - 1 : bi);
            }
            var bg = Img(row, Spr("r0926_pill"), new Color(style.pink.r, style.pink.g, style.pink.b, 0.14f), Image.Type.Sliced, 63f / 40f);
            bg.raycastTarget = true;
            SetRect(RT(row), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -1300), new Vector2(HuntSectionW, ShopProfileRowH));
            Ensure<R0926SkinIgnore>(row);
            var b = Ensure<Button>(row);
            b.transition = Selectable.Transition.ColorTint;
            b.targetGraphic = bg;
            EditorUtility.SetDirty(b);
            var label = FindOrCreate(row.transform, "Label");
            Stretch(RT(label));
            RT(label).offsetMin = new Vector2(50, 0); RT(label).offsetMax = new Vector2(-50, 0);
            var lt = Txt(label, "단골가게", 46, style.ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            lt.horizontalOverflow = HorizontalWrapMode.Overflow;
            var value = FindOrCreate(row.transform, "Value");
            Stretch(RT(value));
            RT(value).offsetMin = new Vector2(50, 0); RT(value).offsetMax = new Vector2(-50, 0);
            var vt = Txt(value, "", 46, style.pinkText, TextAnchor.MiddleRight, FontStyle.Bold);
            vt.horizontalOverflow = HorizontalWrapMode.Overflow;
            row.SetActive(false);   // 실행 때 R0926RegularProfile 이 켠다 (볼 수 있고 한 곳 이상일 때)

            var rp = Ensure<R0926RegularProfile>(content.gameObject);
            var so = new SerializedObject(rp);
            so.FindProperty("row").objectReferenceValue = row;
            so.FindProperty("button").objectReferenceValue = b;
            so.FindProperty("label").objectReferenceValue = lt;
            so.FindProperty("value").objectReferenceValue = vt;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 카드 배치(R0926ProfileLayout)의 한 항목 — before 바로 앞에 (없으면 맨 끝)
            var lso = new SerializedObject(lay);
            var arr = lso.FindProperty("items");
            int at = -1, beforeAt = -1;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var o = arr.GetArrayElementAtIndex(i).FindPropertyRelative("rt").objectReferenceValue;
                if (o == RT(row)) at = i;
                if (before != null && o == before) beforeAt = i;
            }
            if (at >= 0 && beforeAt >= 0 && at != beforeAt - 1)
            {
                arr.DeleteArrayElementAtIndex(at);
                if (beforeAt > at) beforeAt--;
                at = -1;
            }
            if (at < 0)
            {
                if (beforeAt >= 0) { arr.InsertArrayElementAtIndex(beforeAt); at = beforeAt; }
                else { arr.arraySize++; at = arr.arraySize - 1; }
            }
            var it = arr.GetArrayElementAtIndex(at);
            it.FindPropertyRelative("rt").objectReferenceValue = RT(row);
            it.FindPropertyRelative("activeIf").objectReferenceValue = null;
            it.FindPropertyRelative("height").floatValue = ShopProfileRowH;
            it.FindPropertyRelative("width").floatValue = HuntSectionW;
            it.FindPropertyRelative("gapBefore").floatValue = 40f;
            it.FindPropertyRelative("companion").objectReferenceValue = null;
            it.FindPropertyRelative("pair").objectReferenceValue = null;
            it.FindPropertyRelative("tail").objectReferenceValue = null;
            lso.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
