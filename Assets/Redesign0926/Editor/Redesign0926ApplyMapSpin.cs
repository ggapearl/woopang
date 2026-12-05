using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v150: 지도 개선 3차 7 「내가 보는 방향으로 지도 돌리기」 (12-04 대표님 「어 좋은데? 다 해」).
    /// 「내 위치」(Ctrls0926/Locate) 버튼 그림을 R0926FriendsMap 에 잇는다 — 방향 보기 중엔 앱이 분홍 화살표(r0926_i_navarrow)로 바꾼다.
    /// 돌리는 셈 · 따라가기는 실행 때 R0926FriendsMap(R0926FriendsMapSpin.cs)이 한다. 새로 만드는 오브젝트는 없다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyMapSpin(Transform root, List<string> log)
        {
            var map = root.GetComponentInChildren<R0926FriendsMap>(true);
            if (map == null) { log.Add("지도 방향 보기: 지도 없음 — 건너뜀"); return; }
            var glyph = map.transform.Find("Ctrls0926/Locate/Glyph");
            var img = glyph != null ? glyph.GetComponent<Image>() : null;
            if (img == null) { log.Add("지도 방향 보기: 「내 위치」 버튼 그림 없음 — 건너뜀"); return; }
            var so = new SerializedObject(map);
            so.FindProperty("locateIcon").objectReferenceValue = img;
            so.FindProperty("locateSprite").objectReferenceValue = Spr("r0926_i_pin");
            so.FindProperty("headingSprite").objectReferenceValue = Spr("r0926_i_navarrow");
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("지도 방향 보기: 「내 위치」 한 번 더 → 보는 방향이 위 (버튼 그림 연결)");
        }
    }
}
