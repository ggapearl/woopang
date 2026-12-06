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
    ///  · 프로필 숫자 줄 「등록장소」 · 「단골가게」 칸 (PlacesStat0926 · RegularStat0926 — 팔로잉 · 팔로워 다음, 보물찾기 앞) → R0926RegularProfile
    ///    (12-05 — 예전 「단골가게 N곳 ›」 줄 RegularRow0926 은 지운다)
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
                window.reportTile = tiles.Find("ReportButton0926") as RectTransform;   // 내가 올린 장소 · 내 가게에서는 뺀다 (12-05)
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

            // ── 프로필 숫자 칸 ──
            if (!RegularProfileStats(root)) missing.Add("프로필 숫자 칸");

            log.Add(missing.Count == 0 ? "단골가게: 칸 · 핀 틀 · 줄 그림 · 돌아가기 줄 · 프로필 숫자 칸"
                                       : "단골가게: 빠진 것 — " + string.Join(" · ", missing));
        }

        // 맨 왼쪽 칸 — 흰 선 하트 · 글은 실행 때 「단골등록」 ↔ 「등록해제」 (R0926ShopWindow.Regular — 다섯 언어 · 등록하면 하트만 빨갛게 채워진다).
        // 12-05 대표님 「빨간색 버튼과 글자로 발생하는 거 없이 그냥 다 흰색으로」 · 「올린 사람도 '단골등록' 이 가능하도록」 — 분홍 → 흰색, 「가게등록」 앞으로
        // (가게등록이 뜨든 안 뜨든 하트는 늘 같은 자리)
        private static GameObject RegularTile(Transform tiles)
        {
            var tile = FindOrCreate(tiles, "RegularTile0926");
            tile.transform.SetSiblingIndex(0);
            Ensure<Button>(tile);
            var lb = FindOrCreate(tile.transform, "Label0926");
            Txt(lb, "단골등록", 50, Ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            MoreTile(tile, 0, tiles.childCount, "r0926_i_regular", Ink, null, false);
            var b = tile.GetComponent<Button>();
            b.transition = Selectable.Transition.ColorTint;
            b.targetGraphic = tile.GetComponent<Image>();
            EditorUtility.SetDirty(b);
            tile.SetActive(false);   // 실행 때 R0926ShopWindow 가 켠다 (열쇠가 있는 장소 — 내가 올린 곳도)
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

            // 공개 스위치 — 12-06 스위치만 버튼 (대표님 「설명 글을 터치했을 때 설정이 바뀌면 안 됩니다」).
            // 칸은 누름을 받아 버린다 — 「팔로워에게 공개」 글을 눌러도 안 바뀌고 뒤 줄의 '돌아가기'로 새지도 않게
            var pub = FindOrCreate(row.transform, "Public0926");
            pub.transform.SetAsLastSibling();
            SetRect(RT(pub), new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(RegularPublicW, 0));
            RegularHit(pub);
            var boxBtn = pub.GetComponent<Button>();
            if (boxBtn != null) Object.DestroyImmediate(boxBtn);
            Ensure<R0926ClickSink>(pub);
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
            swImg.raycastTarget = true;
            var pubBtn = Ensure<Button>(sw);
            pubBtn.transition = Selectable.Transition.None;
            pubBtn.targetGraphic = swImg;
            EditorUtility.SetDirty(pubBtn);
            SwitchHitPad(sw.transform);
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

        // 프로필 숫자 줄 — 팔로잉 · 팔로워 · 등록장소 · 단골가게 · 보물찾기 다섯 칸을 같은 폭으로 (12-05 대표님 「'팔로잉 / 팔로워 / 등록장소 / 단골가게 / 보물찾기'
        // 이렇게 있으면 될 것 같거든?」). ProfileCard(칸 모양) · ApplyHuntProfile(보물찾기 칸) 다음에 돌아 폭 · 간격을 마지막에 정한다.
        // 예전 「단골가게  N곳 ›」 줄(RegularRow0926)은 이 칸들로 옮겨 가 지운다.
        private const float StatW = 200f, StatH = 190f, StatGap = 13f;   // 다섯 칸 = 카드 폭 1052

        private static bool RegularProfileStats(Transform root)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var bottom = content != null ? content.Find("BottomPanel") : null;
            var lay = content != null ? content.GetComponent<R0926ProfileLayout>() : null;
            var statsGo = content != null ? Find(content, "FollowStats") : null;
            var followers = statsGo != null ? statsGo.transform.Find("FollowersBtn") : null;
            if (bottom == null || lay == null || followers == null) return false;
            var stats = statsGo.transform;
            float total = StatW * 5 + StatGap * 4;

            // 예전 줄 — 카드 배치 항목에서 빼고 지운다 · 숫자 줄 항목은 다섯 칸 폭으로
            var old = bottom.Find("RegularRow0926");
            var lso = new SerializedObject(lay);
            var arr = lso.FindProperty("items");
            for (int i = arr.arraySize - 1; i >= 0; i--)
            {
                var it = arr.GetArrayElementAtIndex(i);
                var o = it.FindPropertyRelative("rt").objectReferenceValue;
                if (old != null && o == old) arr.DeleteArrayElementAtIndex(i);
                else if (o == stats) it.FindPropertyRelative("width").floatValue = total;
            }
            lso.ApplyModifiedPropertiesWithoutUndo();
            if (old != null) Object.DestroyImmediate(old.gameObject);

            // 새 칸 — 팔로워 칸의 글 모양을 그대로 (숫자 · 이름 크기 · 색은 실행 때 R0926RegularProfile 이 칠한다)
            var like = followers.GetComponentInChildren<Text>(true);
            (Button b, Text t) Stat(string name, int index)
            {
                var go = FindOrCreate(stats, name);
                go.transform.SetSiblingIndex(index);
                var hit = Img(go, null, new Color(0, 0, 0, 0), Image.Type.Simple);
                hit.raycastTarget = true;
                var b = Ensure<Button>(go);
                b.transition = Selectable.Transition.None;
                b.targetGraphic = hit;
                EditorUtility.SetDirty(b);
                Ensure<UITouchForwarder>(go);   // 누름 소리 — 팔로잉 · 팔로워 칸과 같이
                var tg = FindOrCreate(go.transform, "Text");
                Stretch(RT(tg));
                var t = Txt(tg, "", 46, Ink, TextAnchor.MiddleCenter, FontStyle.Normal);
                if (like != null) { t.font = like.font; t.fontSize = like.fontSize; t.fontStyle = like.fontStyle; t.color = like.color; t.lineSpacing = like.lineSpacing; }
                t.supportRichText = true; t.resizeTextForBestFit = false; t.raycastTarget = false;
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                EditorUtility.SetDirty(t);
                return (b, t);
            }
            var places = Stat("PlacesStat0926", followers.GetSiblingIndex() + 1);
            var regular = Stat("RegularStat0926", followers.GetSiblingIndex() + 2);
            var hunt = stats.Find("HuntStat0926");
            if (hunt != null) hunt.SetAsLastSibling();

            foreach (Transform c in stats) RT(c.gameObject).sizeDelta = new Vector2(StatW, StatH);
            var hl = stats.GetComponent<HorizontalLayoutGroup>();
            if (hl != null)
            {
                hl.spacing = StatGap; hl.childAlignment = TextAnchor.MiddleCenter;
                hl.padding = new RectOffset(0, 0, 0, 0);
                EditorUtility.SetDirty(hl);
            }
            RT(statsGo).sizeDelta = new Vector2(total, StatH);

            var rp = Ensure<R0926RegularProfile>(content.gameObject);
            var so = new SerializedObject(rp);
            so.FindProperty("placesButton").objectReferenceValue = places.b;
            so.FindProperty("placesText").objectReferenceValue = places.t;
            so.FindProperty("regularButton").objectReferenceValue = regular.b;
            so.FindProperty("regularText").objectReferenceValue = regular.t;
            so.ApplyModifiedPropertiesWithoutUndo();
            return true;
        }
    }
}
