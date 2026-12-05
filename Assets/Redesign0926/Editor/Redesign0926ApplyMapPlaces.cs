using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v149: 지도 개선 2차 (12-04 대표님 「어 좋은데? 다 해」 — 제안 4 「우팡 장소 · 가게 · 공공데이터를 지도에 + 위에 칩」).
    ///  · 칩 줄 PlaceChips0926 — 친구 · 우팡 장소 · 가게 · 공공데이터 · 공공기관 · 교통 · 보물찾기 (가로로 밀린다 · 친구 수 칩 아래 · 오른쪽은 돋보기 자리를 비운다)
    ///  · 장소 핀 층 PlacePins0926 (Pins0926 바로 아래) + 핀 틀 PlacePinTemplate0926 — 칩 색 테 안의 분류 그림 · 이름 · 「+N」
    ///  · 안내 한 줄 PlaceHint0926 — 「더 확대하면 …」
    /// 모양 · 켜짐은 실행 때 R0926FriendsMap(R0926FriendsMapPlaces.cs)이 칠한다. ApplyMapCoord(고르는 창) · ApplyRegulars(목록 줄 그림) 다음에 부른다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float MapChipH = 84f, MapChipIcon = 44f, MapChipGap = 12f, PlacePinSize = 92f;
        private static readonly string[] MapChipWords = { "친구", "우팡 장소", "가게", "공공데이터", "공공기관", "교통", "보물찾기" };
        private static readonly string[] MapChipIcons = { "r0926_i_user", "r0926_c_3d", "r0926_c_store", "r0926_c_tour", "r0926_c_gov", "r0926_c_subway", "r0926_i_treasure" };
        private static readonly Color MapChipOff = new Color(0.055f, 0.067f, 0.078f, 0.86f);

        private static void ApplyMapPlaces(Transform root, List<string> log)
        {
            var map = root.GetComponentInChildren<R0926FriendsMap>(true);
            if (map == null) { log.Add("지도 위 장소: 지도 없음 — 건너뜀"); return; }
            var view = map.transform;
            var so = new SerializedObject(map);
            var pins = so.FindProperty("pinLayer").objectReferenceValue as RectTransform;
            var pick = so.FindProperty("clusterPick").objectReferenceValue as GameObject;
            var dim = Find(view, "Dim0926");
            if (pins == null || dim == null) { log.Add("지도 위 장소: 핀 자리 · 덮개 없음 — 건너뜀"); return; }

            // 장소 핀 층 — 친구 · 보물 · 단골가게 핀 바로 아래 (그 핀들이 늘 위에)
            var layer = FindOrCreate(view, "PlacePins0926");
            Stretch(RT(layer));
            RT(layer).pivot = new Vector2(0, 1);
            layer.transform.SetAsLastSibling();
            layer.transform.SetSiblingIndex(pins.GetSiblingIndex());
            var tpl = BuildPlacePinTemplate(layer.transform);

            var rail = BuildMapChipRail(view, out var chips);
            var hintText = BuildPlaceHint(view, out var hint);
            var before = pick != null ? pick.transform : dim.transform;   // 고르는 창 · 덮개보다 아래
            PutBefore(rail.transform, before);
            PutBefore(hint.transform, before);

            var cats = new List<Sprite>();
            foreach (var file in System.IO.Directory.GetFiles(SpriteDir, "r0926_c_*.png"))
            {
                var s = Spr(System.IO.Path.GetFileNameWithoutExtension(file));
                if (s != null) cats.Add(s);
            }
            var rows = root.GetComponentInChildren<R0926PlaceRows>(true);

            so.FindProperty("placeLayer").objectReferenceValue = RT(layer);
            so.FindProperty("placePinTemplate").objectReferenceValue = tpl;
            so.FindProperty("placeChipRail").objectReferenceValue = RT(rail);
            SetArray(so.FindProperty("placeChips"), chips);
            so.FindProperty("placeHint").objectReferenceValue = hintText;
            SetArray(so.FindProperty("placeIcons"), cats.ToArray());
            so.FindProperty("placeRows").objectReferenceValue = rows;
            so.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < chips.Length; i++)
            {
                ResetListeners(chips[i]);
                UnityEventTools.AddIntPersistentListener(chips[i].onClick, map.OnChip, i);
                EditorUtility.SetDirty(chips[i]);
            }

            var missing = new List<string>();
            if (pick == null) missing.Add("고르는 창");
            if (rows == null) missing.Add("목록 줄(정보 창)");
            if (cats.Count == 0) missing.Add("분류 그림");
            log.Add(missing.Count == 0 ? "지도 위 장소: 칩 " + chips.Length + "개 · 핀 층 · 핀 틀 · 안내 줄 · 분류 그림 " + cats.Count
                                       : "지도 위 장소: 빠진 것 — " + string.Join(" · ", missing));
        }

        // 칩 줄 — 가로로 밀리는 알약들. 위치(y)는 실행 때 친구 수 칩이 있는지 보고 R0926FriendsMap.UpdateChipRail 이 정한다
        private static GameObject BuildMapChipRail(Transform view, out Button[] chips)
        {
            var rail = FindOrCreate(view, "PlaceChips0926");
            SetRect(RT(rail), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -128), new Vector2(-(30 + 30 + CtrlSize + 16), MapChipH));
            Ensure<RectMask2D>(rail);
            var content = FindOrCreate(rail.transform, "Content");
            var crt = RT(content);
            crt.anchorMin = new Vector2(0, 0); crt.anchorMax = new Vector2(0, 1); crt.pivot = new Vector2(0, 0.5f);
            crt.anchoredPosition = Vector2.zero; crt.sizeDelta = Vector2.zero;
            var h = Ensure<HorizontalLayoutGroup>(content);
            h.spacing = MapChipGap; h.padding = new RectOffset(0, 0, 0, 0); h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true; h.childControlHeight = true; h.childForceExpandWidth = false; h.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(content).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = Ensure<ScrollRect>(rail);
            sr.content = crt; sr.viewport = RT(rail);
            sr.horizontal = true; sr.vertical = false;
            sr.movementType = ScrollRect.MovementType.Elastic; sr.inertia = true; sr.scrollSensitivity = 0f;
            EditorUtility.SetDirty(sr);

            chips = new Button[MapChipWords.Length];
            for (int i = 0; i < MapChipWords.Length; i++)
            {
                var chip = FindOrCreate(content.transform, "MapChip" + i);
                chip.transform.SetSiblingIndex(i);
                var img = Img(chip, Spr("r0926_pill"), MapChipOff, Image.Type.Sliced, 64f / (MapChipH / 2f));
                img.raycastTarget = true;
                var b = Ensure<Button>(chip);
                b.transition = Selectable.Transition.None;
                b.targetGraphic = img;
                var hl = Ensure<HorizontalLayoutGroup>(chip);
                hl.padding = new RectOffset(22, 28, 0, 0); hl.spacing = 10; hl.childAlignment = TextAnchor.MiddleLeft;
                hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
                var ic = FindOrCreate(chip.transform, "Icon");
                var ii = Img(ic, Spr(MapChipIcons[i]), Color.white, Image.Type.Simple);
                ii.raycastTarget = false; ii.preserveAspect = true;
                var le = Ensure<LayoutElement>(ic);
                le.minWidth = le.preferredWidth = MapChipIcon; le.minHeight = le.preferredHeight = MapChipIcon;
                var lb = FindOrCreate(chip.transform, "Label");
                lb.transform.SetAsLastSibling();
                var t = Txt(lb, MapChipWords[i], 36, Soft, TextAnchor.MiddleLeft, FontStyle.Bold);
                t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
                t.resizeTextForBestFit = false;
                EditorUtility.SetDirty(t);
                chips[i] = b;
            }
            return rail;
        }

        // 「더 확대하면 …」 — 칩 줄 아래 작은 알약 (y 는 실행 때)
        private static Text BuildPlaceHint(Transform view, out GameObject hint)
        {
            hint = FindOrCreate(view, "PlaceHint0926");
            SetRect(RT(hint), new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -224), new Vector2(420, 64));
            Img(hint, Spr("r0926_pill"), MapChipOff, Image.Type.Sliced, 64f / 32f).raycastTarget = false;
            var hh = Ensure<HorizontalLayoutGroup>(hint);
            hh.padding = new RectOffset(26, 26, 0, 0); hh.childAlignment = TextAnchor.MiddleCenter;
            hh.childControlWidth = true; hh.childControlHeight = true; hh.childForceExpandWidth = false; hh.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(hint).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var tx = FindOrCreate(hint.transform, "Text");
            var t = Txt(tx, "더 확대하면 장소가 보여요", 32, Soft, TextAnchor.MiddleCenter, FontStyle.Normal);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            hint.SetActive(false);
            return t;
        }

        // 장소 핀 — 누르는 칸은 동그라미만 (이름표는 그 아래로 삐져나오고 누름 없음 · 촘촘한 곳에서 옆 핀을 가리지 않게). 원 가운데가 그 자리
        private static GameObject BuildPlacePinTemplate(Transform layer)
        {
            var c = new Vector2(0.5f, 0.5f);
            var pin = FindOrCreate(layer, "PlacePinTemplate0926");
            SetRect(RT(pin), new Vector2(0, 1), new Vector2(0, 1), c, Vector2.zero, new Vector2(PlacePinSize, PlacePinSize));
            RegularHit(pin);
            Ensure<Button>(pin).transition = Selectable.Transition.None;
            var ring = FindOrCreate(pin.transform, "Ring");
            SetRect(RT(ring), c, c, c, Vector2.zero, new Vector2(84, 84));
            Img(ring, Spr("r0926_circle"), Pink, Image.Type.Simple).raycastTarget = false;
            var face = FindOrCreate(ring.transform, "Face");
            SetRect(RT(face), c, c, c, Vector2.zero, new Vector2(72, 72));
            Img(face, Spr("r0926_circle"), Dark, Image.Type.Simple).raycastTarget = false;
            var ic = FindOrCreate(face.transform, "Icon");
            SetRect(RT(ic), c, c, c, Vector2.zero, new Vector2(46, 46));
            var ii = Img(ic, Spr("r0926_c_3d"), Color.white, Image.Type.Simple);
            ii.raycastTarget = false; ii.preserveAspect = true;

            var name = FindOrCreate(pin.transform, "Name");
            SetRect(RT(name), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(150, 46));
            Img(name, Spr("r0926_pill"), new Color(0.055f, 0.067f, 0.078f, 0.88f), Image.Type.Sliced, 64f / 23f).raycastTarget = false;
            var nh = Ensure<HorizontalLayoutGroup>(name);
            nh.padding = new RectOffset(16, 16, 0, 0); nh.childAlignment = TextAnchor.MiddleCenter;
            nh.childControlWidth = true; nh.childControlHeight = true; nh.childForceExpandWidth = false; nh.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(name).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var nt = FindOrCreate(name.transform, "Text");
            Txt(nt, "장소", 28, Soft, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;

            var more = FindOrCreate(pin.transform, "More");
            SetRect(RT(more), new Vector2(0.5f, 1), new Vector2(0.5f, 1), c, new Vector2(34, -6), new Vector2(66, 46));
            Img(more, Spr("r0926_pill"), Color.white, Image.Type.Sliced, 64f / 23f).raycastTarget = false;
            var moreIn = FindOrCreate(more.transform, "In");
            SetRect(RT(moreIn), c, c, c, Vector2.zero, new Vector2(60, 40));
            Img(moreIn, Spr("r0926_pill"), Pink, Image.Type.Sliced, 64f / 20f).raycastTarget = false;
            var mt = FindOrCreate(moreIn.transform, "Text");
            Stretch(RT(mt));
            Txt(mt, "+1", 26, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            more.transform.SetAsLastSibling();
            more.SetActive(false);
            pin.SetActive(false);
            return pin;
        }
    }
}
