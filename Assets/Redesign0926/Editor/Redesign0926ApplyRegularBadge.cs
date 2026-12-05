using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-05 대표님 단골 배지 A안 (「'단골가게' 등록한 수에 따라 … 오브젝트 위에 발생하도록」 · 「상세페이지에서도 … 장소이름 우측에 해당 배지가 표시되도록」 ·
    /// 「오브젝트를 확대하거나 축소하면 해당 단골가게 배지도 같이 줄거나 확대되도록 … 그렇게 해야해」).
    ///  · Shop0926 에 R0926RegularBadges3D — 떠 있는 장소 오브젝트마다 배지를 붙이고 뗀다 (오브젝트 뿌리의 자식 · 핀치 줌과 같은 배율)
    ///  · 상세 이름(PlaceName)에 R0926RegularNameBadge + 자식 RegularBadge0926 (R0926RegularBadge) — 이름 바로 오른쪽 · 이름과 한 덩어리로 가운데
    ///  · 그림: 둥근 알약 r0926_pill · 채운 하트 r0926_i_regular_on · 별빛 r0926_glint · 둘레 빛 r0926_glow · 글꼴은 이름과 같은 것
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyRegularBadge(Transform root, List<string> log)
        {
            var missing = new List<string>();
            Sprite pill = Spr("r0926_pill"), heart = Spr("r0926_i_regular_on"), glint = Spr("r0926_glint"), glow = Spr("r0926_glow");
            Sprite ring = Spr("r0926_pill_ring");   // v159: 안쪽 바탕 없이 테 선만 (12-05 저녁 대표님 「투명하게」)
            if (pill == null) missing.Add("r0926_pill");
            if (ring == null) missing.Add("r0926_pill_ring");
            if (heart == null) missing.Add("r0926_i_regular_on");
            if (glint == null) missing.Add("r0926_glint");
            if (glow == null) missing.Add("r0926_glow");

            var full = Find(root, "FullScreenPanel");
            var nameGo = full != null ? Find(full.transform, "PlaceName") : null;
            var nameText = nameGo != null ? nameGo.GetComponent<Text>() : null;
            Font font = nameText != null ? nameText.font : null;
            // 12-06 대표님 「숫자도 주아체로」 · 「글자 뒤에 셰도우는 없애고」 · 2차 A 「아주 조금 숫자 내려야 해」 (시안 C:\woopang-app\mockups\단골배지숫자_1206)
            var jua = AssetDatabase.LoadAssetAtPath<Font>("Assets/Redesign0926/Fonts/Jua-Regular.ttf");
            if (jua == null) missing.Add("Jua-Regular.ttf");
            const float NumLift = 0.025f, NumInk = 0.065f;

            // ── AR 오브젝트 위 ──
            var shop = root.Find("Shop0926");
            if (shop != null)
            {
                var scan = Ensure<R0926RegularBadges3D>(shop.gameObject);
                scan.font = font;
                scan.numFont = jua; scan.numLiftK = NumLift; scan.numInkK = NumInk;
                scan.pill = pill; scan.heart = heart; scan.glint = glint; scan.glow = glow; scan.ring = ring;
                EditorUtility.SetDirty(scan);
            }
            else missing.Add("Shop0926");

            // ── 상세 이름 오른쪽 ──
            if (nameText != null)
            {
                var badgeGo = FindOrCreate(nameGo.transform, "RegularBadge0926");
                var brt = RT(badgeGo);
                brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
                brt.pivot = new Vector2(0.5f, 0.5f);
                brt.localScale = Vector3.one;
                var badge = Ensure<R0926RegularBadge>(badgeGo);
                badge.height = 56f;
                badge.font = font;
                badge.numFont = jua; badge.numLiftK = NumLift; badge.numInkK = NumInk;
                badge.pill = pill; badge.heart = heart; badge.glint = glint; badge.glow = glow; badge.ring = ring;
                // v159: 12-05 저녁 대표님 「장소이름 옆 … 하트랑 숫자 조금 키워줘. 숫자는 … 확실히 좀 더 키워줘」 — 배지 높이 이름 0.74 → 0.80 배 · 숫자 높이 0.56 → 0.78 배
                badge.numK = 0.78f;
                badge.heartK = 0.62f;
                Ensure<R0926SkinIgnore>(badgeGo);   // 물방울 · 네온 창 바탕 맞춤이 배지 색을 바꾸지 않게
                badgeGo.SetActive(false);           // 단골이 1명 이상일 때 R0926RegularNameBadge 가 켠다
                EditorUtility.SetDirty(badge);

                var nb = Ensure<R0926RegularNameBadge>(nameGo);
                var so = new SerializedObject(nb);
                so.FindProperty("target").objectReferenceValue = nameText;
                so.FindProperty("badge").objectReferenceValue = badge;
                so.FindProperty("heightK").floatValue = 0.80f;
                so.FindProperty("inkDropK").floatValue = 0.02f;   // 12-06 2차 — 글자 가운데 높이로 (글 줄 칸 가운데보다 이름 크기의 2% 아래 · 적용 화면 픽셀로 맞춤)
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            else missing.Add("FullScreenPanel/PlaceName");

            log.Add(missing.Count == 0 ? "regular badge ok" : "단골 배지: 빠진 것 — " + string.Join(" · ", missing));
        }
    }
}
