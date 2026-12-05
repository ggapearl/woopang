using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 가게 (우팡 다음 · 시안 woopang_next_flow) — 메뉴 · 주문 · 진동벨 · 단골 선결제의 장면 쪽.
    ///  · Shop0926 — 위치 권한 창 바로 앞 (장소 창 · 프로필 · 목록보다 위, 로그인 안내 · 토스트보다 아래).
    ///    모양(R0926ShopStyle) · 화면 쌓기(Sheet) · 주문 지켜보기(Orders) · 들어오는 길(Links) · 가게 창 버튼(Window) · 진동벨 소리
    ///  · OrderPill0926 — 노치 아래 한 줄(하늘 칩 자리)에 진행 중인 주문 「A-17 만드는 중 ›」 — 떠 있는 동안 하늘 칩은 비켜 준다
    ///  · ShopPills0926 — 가게 창 만든 사람 줄 아래 「메뉴 · 주문」 · 「단골 되기」
    ///  · OwnerTile0926 — 가게 창 ⋯ 시트 「정보수정」 왼쪽 칸 「가게등록」 (11-30 — 예전엔 시트 맨 위 노란 줄)
    ///  · ShopRow0926 — 내 프로필 카드 「단골 가게 3곳 · 크레딧 …」 (카드 배치 항목 — 보물찾기 칸 앞)
    /// 화면(메뉴판 · 장바구니 · 결제 …)은 코드가 그 자리에서 만든다 (R0926ShopUI). 크기 · 색은 R0926ShopStyle Inspector.
    /// 창 스킨(ApplyWindowSkin) 뒤 · 시작 패널 닫기 앞에 돈다 — 프로필 카드 배치(ApplyHuntProfile)가 항목을 다 깐 뒤.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float ShopProfileRowH = 130f;

        private static void ApplyShop(Transform root, List<string> log)
        {
            // ── Shop0926 ──
            var shop = FindOrCreate(root, "Shop0926");
            var lp = root.Find("LocationPermissionPanel");
            if (lp != null)
            {
                int li = lp.GetSiblingIndex(), si = shop.transform.GetSiblingIndex();
                shop.transform.SetSiblingIndex(si < li ? li - 1 : li);
            }
            else log.Add("가게: LocationPermissionPanel 없음 — 캔버스 맨 뒤에 둠");
            Stretch(RT(shop));
            Ensure<R0926SkinIgnore>(shop);
            var stack = FindOrCreate(shop.transform, "Stack0926");
            Stretch(RT(stack));
            stack.SetActive(false);

            var style = Ensure<R0926ShopStyle>(shop);
            if (font != null) style.font = font;
            style.round = Spr("r0926_pill");
            style.sheetTop = Spr("r0926_sheet");
            style.circle = Spr("r0926_circle");
            style.check = Spr("r0926_i_check");
            style.back = Spr("r0926_i_back");
            style.close = Spr("r0926_i_close");
            EditorUtility.SetDirty(style);

            var audio = Ensure<AudioSource>(shop);
            audio.playOnAwake = false;
            audio.loop = false;
            audio.spatialBlend = 0f;
            EditorUtility.SetDirty(audio);

            var sheet = Ensure<R0926ShopSheet>(shop);
            sheet.stack = RT(stack);
            EditorUtility.SetDirty(sheet);
            var orders = Ensure<R0926ShopOrders>(shop);
            Ensure<R0926ShopLinks>(shop);
            var window = Ensure<R0926ShopWindow>(shop);

            // ── 주문 알약 (노치 아래 한 줄 — 하늘 칩 자리) ──
            var pill = ShopOrderPill(root, style);
            var zoom = FindInScene<ZoomIndicator>(root.gameObject);
            var full = Find(root, "FullScreenPanel");
            orders.pill = RT(pill);
            orders.pillBg = pill.GetComponent<Image>();
            orders.pillText = pill.GetComponentInChildren<Text>(true);
            orders.pillGroup = pill.GetComponent<CanvasGroup>();
            orders.hideWhen = new[] { zoom != null ? zoom.gameObject : null, full };
            EditorUtility.SetDirty(orders);
            var marker = Find(root, "Redesign0926Marker");
            var sky = marker != null ? marker.GetComponent<R0926SkyWeather>() : null;
            if (sky != null)
            {
                var so = new SerializedObject(sky);
                var arr = so.FindProperty("chipWaitFor");
                bool has = false;
                for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == pill) has = true;
                if (!has)
                {
                    arr.arraySize++;
                    arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = pill;
                }
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else log.Add("가게: 하늘 날씨(R0926SkyWeather) 없음 — 주문 알약과 하늘 칩이 겹칠 수 있음");

            // ── 가게 창 알약 · ⋯ 시트 사장님 줄 ──
            var cb = full != null ? Find(full.transform, "CreatedByText") : null;
            if (cb != null)
            {
                var pills = ShopWindowPills(cb.transform, style);
                window.pills = RT(pills);
                window.menuPill = pills.transform.Find("MenuPill0926").GetComponent<Button>();
                window.prepaidPill = pills.transform.Find("PrepaidPill0926").GetComponent<Button>();
                window.pillsGroup = pills.GetComponent<CanvasGroup>();
                window.createdBy = cb.GetComponent<Text>();
                // 12-05 알약이 만든 사람 줄 자리에 든다 — 줄 글자는 알약이 나타나는 만큼 사라지고(CanvasGroup), 알약은 사진 위끝 아래로 내려가지 않는다
                var cbg = Ensure<CanvasGroup>(cb);
                cbg.alpha = 1f;
                cbg.blocksRaycasts = false;   // 글자 줄은 누르는 곳이 아니다 — 겹친 알약 · 사진의 누름을 막지 않게
                EditorUtility.SetDirty(cbg);
                window.createdByGroup = cbg;
                var photo = Find(full.transform, "FullScreenImage");
                window.photo = photo != null ? RT(photo) : null;
                var placeName = Find(full.transform, "PlaceName");
                window.placeName = placeName != null ? placeName.GetComponent<Text>() : null;   // 세로 화면 — 알약은 이름 글과 사진 사이 가운데
                if (Mathf.Approximately(style.windowPillH, 104f)) { style.windowPillH = 92f; EditorUtility.SetDirty(style); }   // 줄 자리에 맞춰 (Inspector 로 바꾼 값은 그대로)
                if (style.windowPillFont == 42) { style.windowPillFont = 48; EditorUtility.SetDirty(style); }   // 12-06 글자 조금 크게 (Inspector 로 바꾼 값은 그대로)
                if (Mathf.Approximately(style.bandInkK, 0.48f)) { style.bandInkK = 0.06f; EditorUtility.SetDirty(style); }   // 12-06 안내 띠 — 바탕을 레이아웃에서 뺀 뒤 실측값
            }
            else log.Add("가게: 가게 창 CreatedByText 없음 — 「메뉴 · 주문」 · 「단골 되기」 알약 없이");
            var more = full != null ? Find(full.transform, "MoreSheet0926") : null;
            var tiles = more != null ? more.transform.Find("Tiles0926") : null;
            var cancel = more != null ? Find(more.transform, "MoreCancel0926") : null;
            if (more != null && tiles != null)
            {
                var tile = ShopOwnerTile(more.transform, tiles, style);
                window.moreSheet = RT(more);
                window.moreTiles = (RectTransform)tiles;
                window.ownerTile = RT(tile);
                window.ownerText = tile.GetComponentInChildren<Text>(true);
                window.moreCancel = cancel != null ? cancel.GetComponent<Button>() : null;
            }
            else log.Add("가게: 가게 창 ⋯ 시트(MoreSheet0926/Tiles0926) 없음 — 「가게등록」 칸 없이");
            EditorUtility.SetDirty(window);

            // ── 내 프로필 「단골」 줄 ──
            ShopProfileRow(root, log);

            log.Add("가게 ok");
        }

        private static GameObject ShopOrderPill(Transform root, R0926ShopStyle style)
        {
            var pill = FindOrCreate(root, "OrderPill0926");
            var chip = root.Find("SkyChip0926");
            if (chip != null)
            {
                int ci = chip.GetSiblingIndex(), pi = pill.transform.GetSiblingIndex();
                pill.transform.SetSiblingIndex(pi < ci ? ci : ci + 1);   // 하늘 칩 바로 뒤 (같은 층 — 도크 그늘 아래)
            }
            float h = style.orderPillH;
            var bg = Img(pill, Spr("r0926_pill"), style.violet, Image.Type.Sliced, 63f / (h / 2f));
            bg.raycastTarget = true;
            SetRect(RT(pill), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -8), new Vector2(420, h));
            Ensure<R0926SafeInset>(pill);
            Ensure<R0926SkinIgnore>(pill);
            var cg = Ensure<CanvasGroup>(pill);
            cg.alpha = 0f;
            cg.blocksRaycasts = false;
            var b = Ensure<Button>(pill);
            b.transition = Selectable.Transition.None;
            b.targetGraphic = bg;
            var label = FindOrCreate(pill.transform, "Label0926");
            Stretch(RT(label));
            var t = Txt(label, "", style.orderPillFont, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            pill.SetActive(false);
            return pill;
        }

        private static GameObject ShopWindowPills(Transform createdBy, R0926ShopStyle style)
        {
            var pills = FindOrCreate(createdBy.parent, "ShopPills0926");
            int ci = createdBy.GetSiblingIndex(), pi = pills.transform.GetSiblingIndex();
            pills.transform.SetSiblingIndex(pi < ci ? ci : ci + 1);   // 만든 사람 줄 바로 뒤
            var cbr = (RectTransform)createdBy;
            float h = style.windowPillH;
            // 자리는 실행 중 만든 사람 줄 글자 바로 아래로 (R0926ShopWindow.PlacePills) — 여기선 처음 자리만
            SetRect(RT(pills), cbr.anchorMin, cbr.anchorMax, new Vector2(0.5f, 1), cbr.anchoredPosition + new Vector2(0, -cbr.sizeDelta.y), new Vector2(cbr.sizeDelta.x, h));
            Ensure<R0926SkinIgnore>(pills);
            var hl = Ensure<HorizontalLayoutGroup>(pills);
            hl.spacing = style.windowPillGap;
            hl.childAlignment = TextAnchor.UpperCenter;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = false;
            hl.childForceExpandHeight = false;
            hl.padding = new RectOffset(0, 0, 0, 0);
            EditorUtility.SetDirty(hl);
            var cg = Ensure<CanvasGroup>(pills);
            cg.alpha = 0f;
            cg.interactable = cg.blocksRaycasts = false;
            ShopWindowPill(pills.transform, "MenuPill0926", "메뉴 · 주문", style.pink, Color.white, style);   // 앱 강조 분홍 (12-05 저녁 — 보라에서)
            ShopWindowPill(pills.transform, "PrepaidPill0926", "단골 되기", style.gold, style.goldInk, style);
            pills.SetActive(false);
            return pills;
        }

        private static void ShopWindowPill(Transform parent, string name, string text, Color fill, Color ink, R0926ShopStyle style)
        {
            var p = FindOrCreate(parent, name);
            float h = style.windowPillH;
            var bg = Img(p, Spr("r0926_pill"), fill, Image.Type.Sliced, 63f / (h / 2f));
            bg.raycastTarget = true;
            var b = Ensure<Button>(p);
            b.transition = Selectable.Transition.ColorTint;
            b.targetGraphic = bg;
            var le = Ensure<LayoutElement>(p);
            le.preferredHeight = h;
            le.preferredWidth = 360f;
            EditorUtility.SetDirty(le);
            var label = FindOrCreate(p.transform, "Label");
            Stretch(RT(label));
            var t = Txt(label, text, style.windowPillFont, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
        }

        // 11-30 대표님 「'가게등록' 을 4가지 버튼을 '정보수정' 좌측에 위치해서 '가게등록' 이라고」 — 시트 위 노란 줄이던 것을 같은 모양의 칸으로 (맨 왼쪽).
        // 뜨면 다섯 칸 · 안 뜨면 원래 네 칸 — 실행 중 R0926ShopWindow.LayTiles 가 나눈다
        private static GameObject ShopOwnerTile(Transform more, Transform tiles, R0926ShopStyle style)
        {
            var oldRow = more.Find("OwnerRow0926");   // 예전 노란 줄
            if (oldRow != null) Object.DestroyImmediate(oldRow.gameObject);
            var tile = FindOrCreate(tiles, "OwnerTile0926");
            tile.transform.SetSiblingIndex(0);   // 「정보수정」 왼쪽
            Ensure<Button>(tile);
            // 글자는 실행 중 사장님 상태에 따라 바뀐다(가게등록 · 내 가게 · 확인 중 · 등록된 가게) — 언어 바꾸기(Loc)는 달지 않는다
            var lb = FindOrCreate(tile.transform, "Label0926");
            Txt(lb, "가게등록", 50, style.ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            // 12-03 대표님 「'가게등록' 버튼 이모지 깔끔하고 간단한 걸로 다른 이모지랑 어울리게」 — 색 그림(r0926_c_store) → 옆 칸들과 같은 굵기의 선 그림.
            // 12-05 대표님 「빨간색 버튼과 글자로 발생하는 거 없이 그냥 다 흰색으로 (취소버튼 회색 그대로)」 — 금색 → 옆 칸들과 같은 흰색
            MoreTile(tile, 0, tiles.childCount, "r0926_i_store", style.ink, null, false);
            var t = lb.GetComponent<Text>();
            if (t != null) { t.color = style.ink; EditorUtility.SetDirty(t); }
            var b = tile.GetComponent<Button>();
            b.transition = Selectable.Transition.ColorTint;
            b.targetGraphic = tile.GetComponent<Image>();
            EditorUtility.SetDirty(b);
            tile.SetActive(false);
            return tile;
        }

        private static void ShopProfileRow(Transform root, List<string> log)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var bottom = content != null ? content.Find("BottomPanel") : null;
            var lay = content != null ? content.GetComponent<R0926ProfileLayout>() : null;
            if (bottom == null || lay == null) { log.Add("가게: 프로필 카드 없음 — 단골 줄 없이"); return; }
            var style = R0926ShopStyleIn(root);

            var row = FindOrCreate(bottom, "ShopRow0926");
            var hunt = bottom.Find("HuntSection0926");
            var logout = bottom.Find("LogoutButton");
            var before = hunt != null ? hunt : logout;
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
            var label = FindOrCreate(row.transform, "Label");
            Stretch(RT(label));
            RT(label).offsetMin = new Vector2(50, 0);
            RT(label).offsetMax = new Vector2(-50, 0);
            var lt = Txt(label, "단골 가게", 46, style.ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            lt.horizontalOverflow = HorizontalWrapMode.Overflow;
            var value = FindOrCreate(row.transform, "Value");
            Stretch(RT(value));
            RT(value).offsetMin = new Vector2(50, 0);
            RT(value).offsetMax = new Vector2(-50, 0);
            var vt = Txt(value, "", 46, style.gold, TextAnchor.MiddleRight, FontStyle.Bold);
            vt.horizontalOverflow = HorizontalWrapMode.Overflow;
            row.SetActive(false);

            var sp = Ensure<R0926ShopProfile>(content.gameObject);
            var so = new SerializedObject(sp);
            so.FindProperty("row").objectReferenceValue = row;
            so.FindProperty("button").objectReferenceValue = b;
            so.FindProperty("label").objectReferenceValue = lt;
            so.FindProperty("value").objectReferenceValue = vt;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 카드 배치 — 보물찾기 칸(없으면 로그아웃) 앞에 한 줄. 꺼져 있으면 자리를 접는다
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
            lso.ApplyModifiedPropertiesWithoutUndo();
        }

        private static R0926ShopStyle R0926ShopStyleIn(Transform root)
        {
            var shop = root.Find("Shop0926");
            var s = shop != null ? shop.GetComponent<R0926ShopStyle>() : null;
            return s != null ? s : R0926ShopStyle.I;
        }
    }
}
