using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-05 「발견한 장소」 B안 (foundglow) — R0926FoundGlow.
    /// 대표님 「발견한 장소는 B안으로 작업해줘」 (시안 우팡_발견한장소_시안_1204 B — 스포트라이트 · 반짝임):
    /// 빛살이 서서히 나타나 천천히 돈다(16초에 한 바퀴) · 별빛 넷이 번갈아 반짝 · 꼬리표만 금빛(✦) · 아래에서 살짝 올라오며 나타남 ·
    /// 아래 막대 = 남은 시간(누르는 동안 멈춤) · 5초 뒤 사라지면 처음 모양으로 · 「근처 장소」 카드는 그대로 · 효과는 누르기를 막지 않는다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanFoundGlow()
        {
            GameObject a = null;
            R0926FoundGlow fg = null;
            float riseMin = 0f, riseEnd = 0f, ang1 = 0f, barHeld = 0f;
            float t0 = -1f;
            var sparkMax = new float[4];
            int together = 0;

            NmBoot(true, true);
            NmWaitPlaces(1, true);
            Do(() =>
            {
                if (nmPicked.Count == 0) throw new Exception("AR 에 보이는 우팡 큐브가 없다");
                a = nmPicked[0];
                NmClearAround();
                R0926NearModal.EditorFoundLife = -1f;   // Inspector 값 그대로 (5초)
                nmModal.EditorForget();
                nmModal.EditorLive(30f);
                fg = nmModal.EditorFoundGlow;
                log.Add($"  고른 큐브 '{NmName(a)}'");
            });
            Check(() => fg != null, "준비: 「발견한 장소」 B안 부품 (Card · R0926FoundGlow)");
            Check(() => !fg.EditorOn && !fg.EditorBackShown && !fg.EditorBarShown, "처음엔 효과가 꺼져 있다");

            // 1) 나타날 때 — 아래에서 살짝 올라온다
            Do(() => NmPut(a, 3f));
            Wait(() => nmModal.EditorCardOn, 6f, "3m — 카드가 켜짐");
            Do(() => { t0 = Time.unscaledTime; riseMin = float.MaxValue; });
            steps.Enqueue(() =>
            {
                float y = nmModal.EditorCard.anchoredPosition.y;
                if (Time.unscaledTime - t0 < 0.15f) riseMin = Mathf.Min(riseMin, y);
                riseEnd = y;
                return Time.unscaledTime - t0 > 0.7f;
            });
            Check(() => { log.Add($"  올라온 만큼 {riseEnd - riseMin:0} (카드 배율 {nmModal.EditorCardScale:0.00})"); return riseEnd - riseMin > 30f; }, "카드가 아래에서 살짝 올라오며 나타난다");
            Check(() => nmModal.EditorShowing && nmModal.EditorCurrent == a && nmModal.EditorMode == "Found", "「발견한 장소」 카드");
            Check(() => fg.EditorOn && fg.EditorBackShown && fg.EditorBarShown, "빛살 · 조명 · 남은 시간 막대가 켜졌다");
            Check(() => fg.EditorTagGold, "꼬리표가 금빛 — 글 · ✦ 그림");
            Check(() => nmModal.EditorDistance.StartsWith("발견한 장소"), "꼬리표 글 「발견한 장소 · …」 그대로");

            // 2) 빛살 — 서서히 나타나 시계 방향으로 천천히 (16초에 한 바퀴)
            Sleep(0.5f);
            Do(() => ang1 = fg.EditorRaysAngle);
            Sleep(1f);
            Check(() =>
            {
                float d = Mathf.DeltaAngle(ang1, fg.EditorRaysAngle);
                log.Add($"  빛살 1초에 {d:0.0}도 · 진하기 {fg.EditorRaysAlpha:0.00}");
                return d < -15f && d > -30f && fg.EditorRaysAlpha > 0.2f;
            }, "빛살이 나타나 시계 방향으로 천천히 돈다 (1초에 약 22도)");
            Shot("foundglow_b");

            // 3) 별빛 넷 — 번갈아 반짝 (한꺼번에 다 켜지지 않는다)
            Do(() => { for (int i = 0; i < sparkMax.Length; i++) sparkMax[i] = 0f; together = 0; t0 = Time.unscaledTime; });
            steps.Enqueue(() =>
            {
                int lit = 0;
                for (int i = 0; i < sparkMax.Length && i < fg.EditorSparkCount; i++)
                {
                    float al = fg.EditorSparkAlpha(i);
                    sparkMax[i] = Mathf.Max(sparkMax[i], al);
                    if (al > 0.8f) lit++;
                }
                together = Mathf.Max(together, lit);
                return Time.unscaledTime - t0 > 1.7f;
            });
            Check(() =>
            {
                log.Add($"  별빛 가장 밝을 때 {sparkMax[0]:0.00} · {sparkMax[1]:0.00} · {sparkMax[2]:0.00} · {sparkMax[3]:0.00} · 한꺼번에 밝은 수 최대 {together}");
                return fg.EditorSparkCount == 4 && sparkMax[0] > 0.8f && sparkMax[1] > 0.8f && sparkMax[2] > 0.8f && sparkMax[3] > 0.8f && together <= 2;
            }, "별빛 넷이 번갈아 반짝인다");

            // 4) 남은 시간 막대 — 5초 시계와 같이 줄고, 누르는 동안 멈춘다
            Check(() =>
            {
                float want = Mathf.Clamp01(1f - nmModal.EditorFoundSeen / 5f);
                log.Add($"  막대 {fg.EditorBarLeft:0.00} · 남은 시간 {want:0.00}");
                return Mathf.Abs(fg.EditorBarLeft - want) < 0.04f && want < 0.8f;
            }, "막대가 남은 시간만큼 (5초 동안 줄어든다)");
            Do(() => { nmModal.EditorPress(true); barHeld = fg.EditorBarLeft; });
            Sleep(1.5f);
            Check(() => { log.Add($"  누르는 동안 막대 {barHeld:0.00} → {fg.EditorBarLeft:0.00}"); return Mathf.Abs(fg.EditorBarLeft - barHeld) < 0.02f && !nmModal.EditorClosing; }, "카드를 누르고 있는 동안 막대도 멈춘다");
            Do(() => nmModal.EditorPress(false));

            // 5) 효과는 누르기를 막지 않는다 (별빛 · 빛살 · 막대 모두 raycastTarget 꺼짐)
            Check(() =>
            {
                var card = nmModal.EditorCard;
                foreach (var n in new[] { "Stage/FoundBack", "FoundSparks", "FoundBar" })
                {
                    var t = card.Find(n);
                    if (t == null) return false;
                    foreach (var g in t.GetComponentsInChildren<Graphic>(true)) if (g.raycastTarget) return false;
                }
                return true;
            }, "빛살 · 별빛 · 막대가 오브젝트 누르기를 막지 않는다");

            // 6) 5초가 지나 사라지면 — 처음 모양으로
            Wait(() => nmModal.EditorClosing, 6f, "남은 시간이 다 됨");
            Wait(() => nmModal.EditorCount == 0 && !nmModal.EditorCardOn, 2f, "다 사라짐");
            Check(() => !fg.EditorOn && !fg.EditorBackShown && !fg.EditorBarShown && fg.EditorTagPlain, "사라지면 효과가 꺼지고 꼬리표가 원래 모양");

            // 7) 「근처 장소」 카드는 그대로 (파란 테두리 · 흰 꼬리표 · 효과 없음)
            Do(() => { if (!nmModal.EditorOpenNearby()) log.Add("  「근처 장소」를 띄우지 못함"); });
            Wait(() => nmModal.EditorShowing, 4f, "「근처 장소」 뜸");
            Sleep(0.6f);
            Check(() => nmModal.EditorMode == "Nearby" && !fg.EditorOn && !fg.EditorBackShown && !fg.EditorBarShown && fg.EditorTagPlain, "「근처 장소」는 효과 없이 원래 모양 (흰 꼬리표)");
            Shot("foundglow_nearby");
            Do(() => nmModal.EditorDismiss());
            Wait(() => !nmModal.EditorCardOn, 2f, "「근처 장소」 닫음");

            // 8) 다시 「발견한 장소」 — 처음부터 다시 올라오고 금빛
            Do(() => { nmModal.EditorForget(); NmPut(a, 7f); });
            Sleep(1.8f);
            Do(() => NmPut(a, 3f));
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 4f, "다시 3m");
            Check(() => nmModal.EditorMode == "Found" && fg.EditorOn && fg.EditorTagGold && fg.EditorBarLeft > 0.85f, "다시 뜬 「발견한 장소」도 금빛 · 막대가 다시 가득");
            Do(() =>
            {
                R0926NearModal.EditorFoundLife = -1f;
                nmModal.EditorDismiss();
                nmModal.EditorForget();
            });
            Sleep(0.6f);
        }
    }
}
