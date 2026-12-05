using System;
using UnityEngine;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 「발견한 장소」 5초 뒤 사라짐 (foundfade) — R0926NearModal.FoundClock.
    /// 대표님 「'발견한 장소' 의 경우 5초 후에 사라지도록 되어있나? 안되어있으면 5초 후 사라지도록 해줘」 (예전엔 4.6m 안에 있는 동안 계속 떠 있었다).
    /// 다 보인 뒤 5초 → 아래로 내려가며 사라짐 · 그 자리에 서 있어도 다시 안 튀어나옴 · 4m 밖에 나갔다 오면 다시 · 누르고 있는 동안 · 창에 가려진 동안은 멈춤 ·
    /// × 로 닫은 것은 지금처럼 앱을 끌 때까지 · Inspector 0 = 안 사라짐.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanFoundFade()
        {
            GameObject a = null;
            float tShown = -1f, tClose = -1f, pullMin = 0f;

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
                NmPut(a, 3f);
                log.Add($"  고른 큐브 '{NmName(a)}'");
            });

            // 1) 다 보인 뒤 5초 — 아래로 내려가며 사라진다
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 6f, "3m — 「발견한 장소」 뜸");
            Do(() => tShown = Time.unscaledTime);
            Shot("foundfade_shown");
            Sleep(3.5f);
            Check(() => nmModal.EditorShowing && !nmModal.EditorClosing, "3.5초 — 아직 떠 있다");
            Wait(() => nmModal.EditorClosing, 3f, "5초 — 닫히기 시작");
            Do(() => { tClose = Time.unscaledTime; pullMin = 0f; log.Add($"  다 보인 뒤 {tClose - tShown:0.00}초에 닫히기 시작"); });
            Check(() => tClose - tShown >= 4.9f && tClose - tShown <= 5.4f, "다 보이고 5초가 지나면 저절로 닫힌다");
            steps.Enqueue(() =>   // 내려가는 동안 (0.15초) 카드가 얼마나 내려갔나
            {
                if (nmModal.EditorCardOn) pullMin = Mathf.Min(pullMin, nmModal.EditorPullOffset);
                return !nmModal.EditorCardOn || Time.unscaledTime - tClose > 0.15f;
            });
            Shot("foundfade_closing");
            Wait(() => nmModal.EditorCount == 0 && !nmModal.EditorCardOn, 2f, "다 사라짐");
            Check(() => { log.Add($"  내려간 만큼 {pullMin:0}"); return pullMin < -20f; }, "옅어지며 아래로 내려간다 (밀어 닫을 때와 같은 길)");
            Check(() => nmModal.EditorDismissed(a) && !nmModal.EditorClosedFound(a), "5초로 사라진 곳은 '4m 밖에 나갔다 올 때까지'만 쉰다 (× 처럼 앱을 끌 때까지가 아니다)");
            Sleep(2f);
            Check(() => nmModal.EditorCount == 0, "3m 에 그대로 서 있어도 다시 튀어나오지 않는다");

            // 2) 4m 밖에 나갔다 오면 다시
            Do(() => NmPut(a, 7f));
            Sleep(1.8f);
            Check(() => !nmModal.EditorDismissed(a), "4m 밖에서 1초 — 다시 뜰 수 있다");
            Do(() => NmPut(a, 3f));
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 4f, "다시 3m");
            Check(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, "다시 4m 안에 들어오면 또 「발견한 장소」");

            // 3) 누르고 있는 동안은 멈춘다 — 떼면 남은 시간만큼
            Sleep(1f);
            Do(() => nmModal.EditorPress(true));
            Sleep(6f);
            Check(() => { log.Add($"  누르는 동안 센 시간 {nmModal.EditorFoundSeen:0.00}초"); return nmModal.EditorShowing && !nmModal.EditorClosing && nmModal.EditorFoundSeen < 1.4f; }, "카드를 누르고 있는 동안(6초)은 시간이 멈춘다");
            Do(() => { nmModal.EditorPress(false); tShown = Time.unscaledTime; });
            Wait(() => nmModal.EditorClosing, 6f, "손을 뗀 뒤 남은 시간");
            Check(() => { float t = Time.unscaledTime - tShown; log.Add($"  손을 떼고 {t:0.00}초에 닫힘"); return t > 3.2f && t < 4.4f; }, "손을 떼면 남은 시간(약 4초) 뒤 사라진다");
            Wait(() => nmModal.EditorCount == 0 && !nmModal.EditorCardOn, 2f, "다 사라짐");

            // 4) 다른 창에 가려진 동안도 멈춘다
            Do(() => NmPut(a, 7f));
            Sleep(1.8f);
            Do(() => NmPut(a, 3f));
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 4f, "다시 3m");
            Sleep(2f);
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel") && !nmModal.EditorCardOn, 3f, "목록 창 — 카드가 숨는다");
            Sleep(4f);
            Check(() => { log.Add($"  가려진 동안 센 시간 {nmModal.EditorFoundSeen:0.00}초"); return !nmModal.EditorCardOn && nmModal.EditorCount == 1 && nmModal.EditorFoundSeen < 2.6f; }, "목록 창에 가려진 동안(4초)은 시간이 멈춘다 (카드는 숨고 장소는 그대로)");
            Do(() => BackNow());
            Wait(() => !Active("ListPanel") && nmModal.EditorShowing, 4f, "목록을 닫으면 카드가 다시");
            Do(() => { tShown = Time.unscaledTime; log.Add($"  다시 보일 때 센 시간 {nmModal.EditorFoundSeen:0.00}초"); });
            Check(() => nmModal.EditorShowing && !nmModal.EditorClosing, "창을 닫으면 같은 카드가 다시 보인다");
            Wait(() => nmModal.EditorClosing, 5f, "남은 시간");
            Check(() => { float t = Time.unscaledTime - tShown; log.Add($"  다시 보이고 {t:0.00}초에 닫힘"); return t > 2.2f && t < 3.6f; }, "다시 보인 뒤 남은 시간(약 3초)만 더 있다 사라진다");
            Wait(() => nmModal.EditorCount == 0 && !nmModal.EditorCardOn, 2f, "다 사라짐");

            // 5) × 로 닫은 것은 지금처럼 앱을 끌 때까지
            Do(() => NmPut(a, 7f));
            Sleep(1.8f);
            Do(() => NmPut(a, 3f));
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 4f, "다시 3m");
            Do(() => nmModal.EditorDismiss());
            Wait(() => nmModal.EditorCount == 0 && !nmModal.EditorCardOn, 2f, "× 로 닫음");
            Check(() => nmModal.EditorClosedFound(a), "× 로 닫은 것은 지금처럼 앱을 끌 때까지 안 뜬다");

            // 6) Inspector 0 — 안 사라짐 (예전처럼)
            Do(() =>
            {
                R0926NearModal.EditorFoundLife = 0f;
                nmModal.EditorForget();
                NmPut(a, 7f);
            });
            Sleep(1.8f);
            Do(() => NmPut(a, 3f));
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 4f, "다시 3m");
            Sleep(6.5f);
            Check(() => nmModal.EditorShowing && !nmModal.EditorClosing, "foundLife 0 이면 예전처럼 4.6m 안에 있는 동안 계속");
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
