using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v150: 지도 개선 3차 5 「지도 위 길안내 — 내 위치에서 목적지까지」 1단계 (12-04 대표님 「어 좋은데? 다 해」).
    ///  · Route0926 — 분홍 점선(R0926RouteLine). 모든 핀 아래(장소 핀 층 PlacePins0926 바로 앞)
    ///  · Route0926/RouteEnd0926 — 길안내 중인 곳의 분홍 과녁 점 (꽂은 핀이 없는 목적지에만)
    ///  · RouteLabel0926 — 「320m · 걸어서 5분」 알약. 핀 위(Pins0926 바로 다음) · 고르는 창 · 칩 줄 · 검색 결과 아래
    /// 자리 · 켜짐은 실행 때 R0926FriendsMap(R0926FriendsMapRoute.cs)이 정한다. ApplyMapPlaces 다음에 부른다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyMapRoute(Transform root, List<string> log)
        {
            var map = root.GetComponentInChildren<R0926FriendsMap>(true);
            if (map == null) { log.Add("지도 위 길안내: 지도 없음 — 건너뜀"); return; }
            var view = map.transform;
            var so = new SerializedObject(map);
            var pins = so.FindProperty("pinLayer").objectReferenceValue as RectTransform;
            var places = so.FindProperty("placeLayer").objectReferenceValue as RectTransform;
            if (pins == null) { log.Add("지도 위 길안내: 핀 자리 없음 — 건너뜀"); return; }
            var c = new Vector2(0.5f, 0.5f);

            // 점선 — 지도 창에 꽉 차게, 피벗 왼쪽 위 (지도 좌표와 같은 기준). 누름은 받지 않는다
            var route = FindOrCreate(view, "Route0926");
            Stretch(RT(route));
            RT(route).pivot = new Vector2(0, 1);
            var line = Ensure<R0926RouteLine>(route);
            line.color = Pink;
            line.raycastTarget = false;
            EditorUtility.SetDirty(line);
            route.transform.SetAsLastSibling();
            route.transform.SetSiblingIndex((places != null ? places : pins).GetSiblingIndex());

            // 과녁 점 — 분홍 테 · 어두운 안 · 흰 가운데 (내 위치 점 — 분홍 점 · 흰 테 — 과 헷갈리지 않게)
            var end = FindOrCreate(route.transform, "RouteEnd0926");
            SetRect(RT(end), new Vector2(0, 1), new Vector2(0, 1), c, Vector2.zero, new Vector2(52, 52));
            Img(end, Spr("r0926_circle"), Pink, Image.Type.Simple).raycastTarget = false;
            var face = FindOrCreate(end.transform, "Face");
            SetRect(RT(face), c, c, c, Vector2.zero, new Vector2(34, 34));
            Img(face, Spr("r0926_circle"), Dark, Image.Type.Simple).raycastTarget = false;
            var core = FindOrCreate(face.transform, "Core");
            SetRect(RT(core), c, c, c, Vector2.zero, new Vector2(14, 14));
            Img(core, Spr("r0926_circle"), Color.white, Image.Type.Simple).raycastTarget = false;
            end.SetActive(false);

            // 거리 알약 — 어두운 알약 · 분홍 얇은 테 · 흰 글
            var label = FindOrCreate(view, "RouteLabel0926");
            SetRect(RT(label), new Vector2(0, 1), new Vector2(0, 1), c, Vector2.zero, new Vector2(320, 64));
            Img(label, Spr("r0926_pill"), Pink, Image.Type.Sliced, 64f / 32f).raycastTarget = false;
            var hl = Ensure<HorizontalLayoutGroup>(label);
            hl.padding = new RectOffset(3, 3, 3, 3); hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = true;
            Ensure<ContentSizeFitter>(label).horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var inner = FindOrCreate(label.transform, "In");
            Img(inner, Spr("r0926_pill"), new Color(0.055f, 0.067f, 0.078f, 0.94f), Image.Type.Sliced, 64f / 29f).raycastTarget = false;
            var ih = Ensure<HorizontalLayoutGroup>(inner);
            ih.padding = new RectOffset(26, 26, 0, 0); ih.childAlignment = TextAnchor.MiddleCenter;
            ih.childControlWidth = true; ih.childControlHeight = true; ih.childForceExpandWidth = false; ih.childForceExpandHeight = true;
            var tx = FindOrCreate(inner.transform, "Text");
            var t = Txt(tx, "320m · 걸어서 5분", 32, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            EditorUtility.SetDirty(t);
            label.SetActive(false);
            label.transform.SetAsLastSibling();
            label.transform.SetSiblingIndex(pins.GetSiblingIndex() + 1);

            so.FindProperty("routeLine").objectReferenceValue = line;
            so.FindProperty("routeLabel").objectReferenceValue = RT(label);
            so.FindProperty("routeText").objectReferenceValue = t;
            so.FindProperty("routeEnd").objectReferenceValue = RT(end);
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("지도 위 길안내: 점선 · 과녁 점 · 거리 알약" + (places == null ? " (장소 핀 층 없음 — 핀 바로 아래)" : ""));
        }
    }
}
