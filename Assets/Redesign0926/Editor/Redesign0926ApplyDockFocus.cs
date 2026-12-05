using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 하단 탭 — 열린 칸 강조 · 움찔 · 탭 줄에서 밀어 고르기 · 꺼진 칸 대역 (R0926DockFocus).
    /// 12-03 대표님 「하단탭에서 열려있는 탭이 있는 경우 하단탭에 '닫기' 버튼 말고 해당 창이 열려있는 다는 느낌이 들도록 적당히 포커싱된 느낌 …
    /// 해당 부분을 터치했을 때 하단탭 바 전체가 살짝 반응해서 애니메이션 (살짝 움찔하는) … 첨부한 사진처럼 열려있는 부분에 적당히 하이라이트 …
    /// 이 하단버튼들 내에서도 스와이프를 통해서 해당 탭으로 이동」
    /// 12-04 대표님 「좀 너무 뻔한느낌 … 테두리불빛이랑 네온 불켜짐 둘다 적용해서 디자인 … 깜빡임 없이 그냥 바로 해당 색이 발생하도록」 — 옅은 회색 알약을 없애고:
    ///  · 도크 안 Spill0926 — 칸 안 번짐. 도크 모양으로 자르는 틀(Mask) + 그 안의 빛 한 장 (네온 테 다음 · 칸 아이콘 뒤)
    ///  · 도크 안 Focus0926 — 테두리 불빛. 열린 칸 자리로 움직이는 부드러운 가림막(RectMask2D) + 그 안의 색 테두리 Rim0926 (번짐 Glow + 선 Line —
    ///    도크와 같은 모양 한 겹 · 늘 도크 테두리 자리)
    ///  · 칸(과 대역) 안 Glow0926 — 아이콘 뒤 번짐 (그림 이름 = 아이콘 그림 + _glow). 켜지는 아이콘 · 이름과 함께 R0926DockFocus.looks 로
    ///  · 도크 안 ListStand0926 · AddStand0926 — 목록 · 추가 칸 버튼이 꺼져 있는 동안 같은 아이콘 · 이름 (칸의 Icon0926 · Label0926 을 본뜬다)
    ///  · 도크에 R0926DockFocus — 탭 칸 5개(도크 순서) · 불빛 · 창들의 도크 거울 · 대역 · 칸마다 네온
    /// 도크 칸의 모습 · 창들의 도크 거울 · 탭 넘기기가 다 정해진 뒤에 부른다
    /// </summary>
    public static partial class Redesign0926Apply
    {
        // 도크 순서 = R0926TabPager.Kind 순서
        private static readonly string[] DockFocusTabs = { "List_Button", "PlusButton", "Hunt_Button0926", "Message_Button", "MiniProfile" };
        // 창이 열리면 스스로 꺼지는 칸 (버튼의 옛 OnClick) — 대역 이름
        private static readonly string[] DockFocusStands = { "ListStand0926", "AddStand0926", null, null, null };

        // 열린 칸 표시 — 크기 · 진하기 · 색 (R0926DockFocus 인스펙터로 들어간다)
        // 12-04 대표님 「하단버튼 강조하는 테두리 범위가 지금보다 조금 좁아도 좋을 것 같아」 — 길이 520 → 400 · 옅어지는 끝 172 → 135 · 칸 간격의 1.95 → 1.5배까지
        // 12-04 저녁 대표님 「번짐이 아직도 좀 넓어 … 80% 정도 … 상하단 테두리 외곽선에 가로양쪽이」 — 불빛 길이 · 끝 옅어짐 · 칸 안 번짐 가로를 0.8 배 (400 → 320 · 135 → 108 · 380 → 304).
        // 세로 화면은 칸 간격 상한(LightMaxSlots)에 먼저 걸려 길이만 줄여선 그대로였다 — 상한도 0.8 배 (1.5 → 1.2). 아이콘 네온은 그대로
        private const float LightAlong = 320f, LightFade = 108f, LightMaxSlots = 1.2f, LightFarSide = 0.36f, LightStrength = 1f;   // 반대쪽 0.36 → S자를 거쳐 밝기 약 0.3
        // 색 테두리 재질 — 가림막 끝을 S자로 옅게 (기본 UI 셰이더는 직선이라 어두운 바탕에서 끝이 네모나게 보인다). 장면이 참조하므로 셰이더가 빌드에 들어간다
        private const string SoftLightMatPath = "Assets/Redesign0926/Materials/R0926SoftLightUI.mat";
        private const float SpillAlong = 304f, SpillAcross = 420f, SpillStrength = 0.6f, NeonGlow = 0.9f;
        private const float LitRimRadiusPx = 112f, LitRimMarginPx = 64f;   // r0926_dock_lit_* — 반지름 112 + 번짐 여백 64 (가운데 2px 만 늘어난다)
        private const float DockGlowScale = 224f / 128f;                   // r0926_i_*_glow — 아이콘 128 + 사방 여백 48
        private static readonly Color DockLight = new Color(1f, 86f / 255f, 150f / 255f, 1f);        // 불빛 (분홍)
        private static readonly Color DockLightPale = new Color(1f, 200f / 255f, 223f / 255f, 1f);   // 선 · 켜진 아이콘 (밝은 분홍)

        private static void ApplyDockFocus(Transform root, List<string> log)
        {
            var dock = Find(root, "Dock0926");
            if (dock == null) { log.Add("탭 강조: 도크 없음"); return; }
            var dockImg = dock.GetComponent<Image>();
            var rim = dock.transform.Find("NeonRim0926");
            int at = rim != null ? rim.GetSiblingIndex() + 1 : 0;
            var mid = new Vector2(0.5f, 0.5f);

            // 칸 안 번짐 — 도크 모양 틀(그림은 안 보이고 자르기만) + 빛. 처음엔 안 그린다 (열린 칸이 있을 때만)
            var spill = FindOrCreate(dock.transform, "Spill0926");
            spill.transform.SetAsLastSibling();
            spill.transform.SetSiblingIndex(at);
            RT(spill).localScale = Vector3.one;
            Stretch(RT(spill));
            var spillShape = Img(spill, dockImg != null && dockImg.sprite != null ? dockImg.sprite : Spr("r0926_pill"), Color.white,
                dockImg != null ? dockImg.type : Image.Type.Sliced, dockImg != null ? dockImg.pixelsPerUnitMultiplier : 1f);
            spillShape.material = null;
            spillShape.raycastTarget = false;
            spillShape.enabled = false;
            Ensure<Mask>(spill).showMaskGraphic = false;
            var spillGlow = FindOrCreate(spill.transform, "Glow");
            RT(spillGlow).localScale = Vector3.one;
            SetRect(RT(spillGlow), mid, mid, mid, Vector2.zero, new Vector2(SpillAlong, SpillAcross));
            var spillImg = Img(spillGlow, Spr("r0926_glow"), DockLight, Image.Type.Simple);
            spillImg.raycastTarget = false;
            spillImg.enabled = false;

            // 테두리 불빛 — 가림막(Focus0926) + 색 테두리. 12-03 의 옅은 회색 알약 그림은 뗀다
            var pill = FindOrCreate(dock.transform, "Focus0926");
            pill.transform.SetAsLastSibling();
            pill.transform.SetSiblingIndex(at + 1);
            var prt = RT(pill);
            prt.localScale = Vector3.one;
            SetRect(prt, mid, mid, mid, Vector2.zero, new Vector2(LightAlong, 400f));
            var oldPill = pill.GetComponent<Image>();
            if (oldPill != null) Object.DestroyImmediate(oldPill, true);
            var oldRenderer = pill.GetComponent<CanvasRenderer>();
            if (oldRenderer != null) Object.DestroyImmediate(oldRenderer, true);
            var clip = Ensure<RectMask2D>(pill);
            clip.softness = new Vector2Int(Mathf.RoundToInt(LightFade * 2f), 448);   // 실행 중엔 R0926DockFocus 가 화면 방향에 맞춰 다시 정한다
            var lightRim = FindOrCreate(pill.transform, "Rim0926");
            RT(lightRim).localScale = Vector3.one;
            SetRect(RT(lightRim), mid, mid, mid, Vector2.zero, RT(dock).rect.size + new Vector2(LitRimMarginPx, LitRimMarginPx) * 2f);
            var soft = SoftLightMaterial(log);
            var glowImg = DockLitRim(lightRim.transform, "Glow", "r0926_dock_lit_glow", DockLight, soft);
            var lineImg = DockLitRim(lightRim.transform, "Line", "r0926_dock_lit_line", DockLightPale, soft);

            var tabs = new RectTransform[DockFocusTabs.Length];
            var stands = new RectTransform[DockFocusTabs.Length];
            var marks = new List<Graphic>[DockFocusTabs.Length];
            var glows = new List<Graphic>[DockFocusTabs.Length];
            int made = 0, neon = 0;
            for (int i = 0; i < DockFocusTabs.Length; i++)
            {
                marks[i] = new List<Graphic>();
                glows[i] = new List<Graphic>();
                var tab = Find(root, DockFocusTabs[i]);
                if (tab == null) { log.Add("탭 강조: 칸 없음 " + DockFocusTabs[i]); continue; }
                tabs[i] = RT(tab);
                DockNeon(tab.transform, marks[i], glows[i]);
                if (DockFocusStands[i] != null)
                {
                    stands[i] = DockStand(dock.transform, DockFocusStands[i], tab, log);
                    if (stands[i] != null) { made++; DockNeon(stands[i], marks[i], glows[i]); }
                }
                if (glows[i].Count > 0) neon++;
            }

            var mirrors = new List<RectTransform>();
            foreach (var n in DockKeepMirrors)
            {
                var p = Find(root, n);
                var m = p != null ? p.transform.Find("DockMirror0926") : null;
                if (m != null) mirrors.Add((RectTransform)m);
            }

            var focus = Ensure<R0926DockFocus>(dock);
            var so = new SerializedObject(focus);
            so.FindProperty("pill").objectReferenceValue = prt;
            so.FindProperty("lightClip").objectReferenceValue = clip;
            so.FindProperty("lightRim").objectReferenceValue = RT(lightRim);
            so.FindProperty("lightLine").objectReferenceValue = lineImg;
            so.FindProperty("lightGlow").objectReferenceValue = glowImg;
            so.FindProperty("dockShape").objectReferenceValue = dockImg;
            so.FindProperty("spillShape").objectReferenceValue = spillShape;
            so.FindProperty("spill").objectReferenceValue = RT(spillGlow);
            so.FindProperty("spillGraphic").objectReferenceValue = spillImg;
            so.FindProperty("lightAlong").floatValue = LightAlong;
            so.FindProperty("fadeLength").floatValue = LightFade;
            so.FindProperty("maxSlots").floatValue = LightMaxSlots;
            so.FindProperty("farSide").floatValue = LightFarSide;
            so.FindProperty("rimRadiusPx").floatValue = LitRimRadiusPx;
            so.FindProperty("rimMarginPx").floatValue = LitRimMarginPx;
            so.FindProperty("lightColor").colorValue = DockLight;
            so.FindProperty("lineColor").colorValue = DockLightPale;
            so.FindProperty("lightStrength").floatValue = LightStrength;
            so.FindProperty("spillSize").vector2Value = new Vector2(SpillAlong, SpillAcross);
            so.FindProperty("spillStrength").floatValue = SpillStrength;
            so.FindProperty("neonColor").colorValue = DockLightPale;
            so.FindProperty("neonGlow").floatValue = NeonGlow;
            var tp = so.FindProperty("tabs");
            tp.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++) tp.GetArrayElementAtIndex(i).objectReferenceValue = tabs[i];
            var sp = so.FindProperty("stands");
            sp.arraySize = stands.Length;
            for (int i = 0; i < stands.Length; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = stands[i];
            var mp = so.FindProperty("mirrors");
            mp.arraySize = mirrors.Count;
            for (int i = 0; i < mirrors.Count; i++) mp.GetArrayElementAtIndex(i).objectReferenceValue = mirrors[i];
            var lp = so.FindProperty("looks");
            lp.arraySize = tabs.Length;
            for (int i = 0; i < tabs.Length; i++)
            {
                var e = lp.GetArrayElementAtIndex(i);
                DockFill(e.FindPropertyRelative("marks"), marks[i]);
                DockFill(e.FindPropertyRelative("glows"), glows[i]);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(focus);
            log.Add($"dock focus ok (대역 {made} · 도크 거울 {mirrors.Count} · 네온 칸 {neon})");
        }

        private static void DockFill(SerializedProperty list, List<Graphic> items)
        {
            list.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // 색 테두리 한 겹 — 도크와 같은 모양 (가운데 2px 만 늘어나는 9-조각). 처음엔 안 그린다
        private static Image DockLitRim(Transform parent, string name, string sprite, Color color, Material soft)
        {
            var go = FindOrCreate(parent, name);
            RT(go).localScale = Vector3.one;
            Stretch(RT(go));
            var im = Img(go, Spr(sprite), color, Image.Type.Sliced);
            im.fillCenter = false;
            im.raycastTarget = false;
            im.enabled = false;
            im.material = soft;   // 없으면 기본 UI 재질 (끝이 직선으로 옅어질 뿐 · 동작은 같다)
            return im;
        }

        private static Material SoftLightMaterial(List<string> log)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SoftLightMatPath);
            if (mat != null) return mat;
            var sh = Shader.Find("Hidden/R0926/SoftLightUI");
            if (sh == null) { log.Add("탭 강조: SoftLightUI 셰이더 없음 — 기본 UI 재질로"); return null; }
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(SoftLightMatPath));
            mat = new Material(sh) { name = "R0926SoftLightUI" };
            AssetDatabase.CreateAsset(mat, SoftLightMatPath);
            log.Add("탭 강조: SoftLightUI 재질 만듦");
            return mat;
        }

        // 칸(또는 대역)의 네온 — 켜질 아이콘 · 이름을 모으고, 아이콘 뒤에 번짐 그림(Glow0926)을 둔다. 프로필 칸은 사진뿐이라 켤 것이 없다
        private static void DockNeon(Transform slot, List<Graphic> marks, List<Graphic> glows)
        {
            var icon = slot.Find("Icon0926")?.GetComponent<Image>();
            if (icon == null || icon.sprite == null) return;
            marks.Add(icon);
            var label = slot.Find("Label0926")?.GetComponent<Text>();
            if (label != null) marks.Add(label);

            var sp = AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + icon.sprite.name + "_glow.png");
            if (sp == null) return;
            var go = FindOrCreate(slot, "Glow0926");
            go.transform.SetSiblingIndex(0);   // 아이콘 뒤
            var irt = icon.rectTransform;
            RT(go).localScale = irt.localScale;
            SetRect(RT(go), irt.anchorMin, irt.anchorMax, irt.pivot, irt.anchoredPosition, irt.sizeDelta * DockGlowScale);
            var im = Img(go, sp, DockLight, Image.Type.Simple);
            im.raycastTarget = false;
            im.enabled = false;
            glows.Add(im);
        }

        // 칸 버튼이 꺼져 있는 동안 그 자리에 같은 모습 — 칸의 Icon0926 · Label0926 을 그대로 본뜬다 (그림 · 색 · 글자 · 번역). 누름은 없다
        private static RectTransform DockStand(Transform dock, string name, GameObject slot, List<string> log)
        {
            var srcIcon = slot.transform.Find("Icon0926")?.GetComponent<Image>();
            var srcLabel = slot.transform.Find("Label0926")?.GetComponent<Text>();
            if (srcIcon == null || srcLabel == null) { log.Add("탭 강조: 칸 모습 없음 " + slot.name); return null; }

            var go = FindOrCreate(dock, name);
            go.transform.SetAsLastSibling();
            go.transform.SetSiblingIndex(slot.transform.GetSiblingIndex() + 1);   // 칸 바로 다음 (같은 층)
            var rt = RT(go);
            var srt = RT(slot);
            rt.localScale = Vector3.one;
            SetRect(rt, srt.anchorMin, srt.anchorMax, srt.pivot, srt.anchoredPosition, srt.sizeDelta);

            var ic = FindOrCreate(go.transform, "Icon0926");
            var icImg = Ensure<Image>(ic);
            EditorUtility.CopySerialized(srcIcon, icImg);
            icImg.raycastTarget = false;
            var irt = srcIcon.rectTransform;
            RT(ic).localScale = irt.localScale;
            SetRect(RT(ic), irt.anchorMin, irt.anchorMax, irt.pivot, irt.anchoredPosition, irt.sizeDelta);

            var lb = FindOrCreate(go.transform, "Label0926");
            var lText = Ensure<Text>(lb);
            EditorUtility.CopySerialized(srcLabel, lText);
            lText.raycastTarget = false;
            var lrt = srcLabel.rectTransform;
            RT(lb).localScale = lrt.localScale;
            SetRect(RT(lb), lrt.anchorMin, lrt.anchorMax, lrt.pivot, lrt.anchoredPosition, lrt.sizeDelta);
            var loc = srcLabel.GetComponent<R0926LocalizedText>();
            if (loc != null) Loc(lb, loc.ko, loc.en, loc.ja, loc.zh, loc.es);
            lb.SetActive(srcLabel.gameObject.activeSelf);

            go.SetActive(false);   // 칸 버튼이 꺼져 있는 동안만 (R0926DockFocus)
            EditorUtility.SetDirty(go);
            return rt;
        }
    }
}
