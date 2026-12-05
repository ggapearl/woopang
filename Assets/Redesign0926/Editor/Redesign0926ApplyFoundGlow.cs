using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 「발견한 장소」 카드 B안 부품 (12-05 대표님 「발견한 장소는 B안으로 작업해줘」 · 시안 우팡_발견한장소_시안_1204 B — 시안 카드 300px 를 카드 1240 에 맞춰 약 4.2배).
    ///  · 무대(Stage) 맨 뒤(그림자 다음 · 칸 앞) FoundBack — 조명(Spot · r0926_glow) + 천천히 도는 빛살(Rays · r0926_rays)
    ///  · 무대 바로 위층 FoundSparks — 별빛 넷(r0926_found_spark). 칸(Views)이 가운데 칸을 맨 앞으로 올려도 별빛이 그 위에 있게 무대 밖 형제로 둔다
    ///  · 카드 아래 FoundBar — 남은 시간 막대 (가는 알약 · 금빛 채움)
    ///  · 꼬리표(Head/Tag)의 바탕 · 테두리 · 그림 · 글을 R0926FoundGlow 에 잇는다 (금빛은 「발견한 장소」 동안만)
    /// 움직임은 R0926FoundGlow, 켜고 끄기는 R0926NearModal.Layout. 「근처 장소」 카드는 그대로다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        // 시안 B 의 별빛 자리(오브젝트 칸 264x196 안) → 무대 가운데 기준
        private static readonly Vector2[] FoundSparkAt = { new Vector2(-262f, 254f), new Vector2(279f, 162f), new Vector2(-212f, -271f), new Vector2(229f, -304f) };
        private static readonly Vector2 FoundSpotSize = new Vector2(1260f, 890f), FoundRaysSize = new Vector2(1000f, 1000f);
        private static readonly Vector2 FoundBarSize = new Vector2(877f, 12f);
        private const float FoundSparkSize = 112f, FoundBarBottom = 40f;
        private static readonly Color FoundSpotColor = new Color(1f, 0.957f, 0.824f, 0.22f);    // rgba(255,244,210,.2)
        private static readonly Color FoundRaysColor = new Color(1f, 0.902f, 0.627f, 0f);       // rgba(255,230,160) — 진하기는 R0926FoundGlow.raysAlpha
        private static readonly Color FoundBarTrack = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color FoundBarGold = new Color(1f, 0.871f, 0.541f, 1f);         // #ffe7a3 → #ffd56b 사이

        private static void ApplyFoundGlow(Transform root, List<string> log)
        {
            var host = Find(root, "NearModal0926");
            var nm = host != null ? host.GetComponent<R0926NearModal>() : null;
            var card = host != null ? host.transform.Find("Card") : null;
            var stage = card != null ? card.Find("Stage") : null;
            var tag = card != null ? card.Find("Head/Tag") : null;
            if (nm == null || card == null || stage == null || tag == null) { log.Add("발견한 장소 B안: 가까이 모달 부품 없음 — 건너뜀"); return; }
            var c = new Vector2(0.5f, 0.5f);

            // 조명 · 빛살 — 무대 맨 뒤 (그림자 다음 · 칸 앞)
            var back = FindOrCreate(stage, "FoundBack");
            Stretch(RT(back));
            back.transform.SetSiblingIndex(1);
            var spotGo = FindOrCreate(back.transform, "Spot");
            SetRect(RT(spotGo), c, c, c, Vector2.zero, FoundSpotSize);
            var spot = Img(spotGo, Spr("r0926_glow"), FoundSpotColor, Image.Type.Simple);
            spot.raycastTarget = false;
            var raysGo = FindOrCreate(back.transform, "Rays");
            SetRect(RT(raysGo), c, c, c, Vector2.zero, FoundRaysSize);
            var rays = Img(raysGo, Spr("r0926_rays"), FoundRaysColor, Image.Type.Simple);
            rays.raycastTarget = false;
            back.SetActive(false);

            // 별빛 — 무대와 같은 자리, 무대 바로 다음 형제
            var srt = (RectTransform)stage;
            var layer = FindOrCreate(card, "FoundSparks");
            SetRect(RT(layer), srt.anchorMin, srt.anchorMax, srt.pivot, srt.anchoredPosition, srt.sizeDelta);
            layer.transform.SetSiblingIndex(stage.GetSiblingIndex() + 1);
            var sparkSprite = Spr("r0926_found_spark");
            var sparks = new Image[FoundSparkAt.Length];
            for (int i = 0; i < sparks.Length; i++)
            {
                var s = FindOrCreate(layer.transform, "Spark" + i);
                SetRect(RT(s), c, c, c, FoundSparkAt[i], new Vector2(FoundSparkSize, FoundSparkSize));
                sparks[i] = Img(s, sparkSprite, new Color(1f, 1f, 1f, 0f), Image.Type.Simple);
                sparks[i].raycastTarget = false;
                sparks[i].preserveAspect = true;
            }
            layer.SetActive(false);

            // 남은 시간 막대 — 카드 아래 가운데 (카드가 하늘 카드 폭으로 넓어져도 가운데 그 길이)
            var bot = new Vector2(0.5f, 0f);
            var bar = FindOrCreate(card, "FoundBar");
            SetRect(RT(bar), bot, bot, bot, new Vector2(0f, FoundBarBottom), FoundBarSize);
            float ppu = 63f / (FoundBarSize.y * 0.5f);
            Img(bar, Spr("r0926_pill"), FoundBarTrack, Image.Type.Sliced, ppu).raycastTarget = false;
            var fill = FindOrCreate(bar.transform, "Fill");
            SetRect(RT(fill), Vector2.zero, new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(FoundBarSize.x, 0f));
            Img(fill, Spr("r0926_pill"), FoundBarGold, Image.Type.Sliced, ppu).raycastTarget = false;
            bar.SetActive(false);

            // 꼬리표 부품 · 움직임 잇기
            var fg = Ensure<R0926FoundGlow>(card.gameObject);
            var so = new SerializedObject(fg);
            so.FindProperty("back").objectReferenceValue = back;
            so.FindProperty("spot").objectReferenceValue = spot;
            so.FindProperty("rays").objectReferenceValue = rays;
            so.FindProperty("sparkLayer").objectReferenceValue = layer;
            SetArray(so.FindProperty("sparks"), sparks);
            so.FindProperty("bar").objectReferenceValue = RT(bar);
            so.FindProperty("barFill").objectReferenceValue = RT(fill);
            so.FindProperty("tagFill").objectReferenceValue = tag.GetComponent<Image>();
            var ring = tag.Find("Ring");
            so.FindProperty("tagRing").objectReferenceValue = ring != null ? ring.GetComponent<Image>() : null;
            var pin = tag.Find("Pin");
            so.FindProperty("tagIcon").objectReferenceValue = pin != null ? pin.GetComponent<Image>() : null;
            var dist = tag.Find("Distance");
            so.FindProperty("tagText").objectReferenceValue = dist != null ? dist.GetComponent<Text>() : null;
            so.FindProperty("foundIcon").objectReferenceValue = sparkSprite;
            so.ApplyModifiedPropertiesWithoutUndo();

            var nso = new SerializedObject(nm);
            nso.FindProperty("foundGlow").objectReferenceValue = fg;
            nso.ApplyModifiedPropertiesWithoutUndo();

            if (sparkSprite == null || ring == null || pin == null || dist == null) log.Add("발견한 장소 B안: 별빛 그림 · 꼬리표 부품 일부 없음");
            log.Add("발견한 장소 B안: 빛살 · 조명 · 별빛 " + sparks.Length + " · 남은 시간 막대 · 금빛 꼬리표");
        }
    }
}
