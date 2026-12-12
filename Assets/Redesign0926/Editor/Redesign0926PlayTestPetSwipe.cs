using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-05 밤 대표님 「아이디 옆 배지 버튼 눌렀을 때도 좌측상단에 뒤로가기 버튼 만들어주고 이 역시 좌측에서 우측으로 스와이프하면 이전 페이지로(프로필페이지)」
        //  · 반려동물 카드 왼쪽 위는 X 가 아니라 ‹ (동그라미 없이 · 누르는 자리 그대로) — 누르면 카드만 닫히고 프로필 그대로
        //  · 카드를 오른쪽으로 밀면 손가락을 따라 나가고 뒤 그늘이 옅어진다 — 30% 넘게 밀고 놓으면 닫힘 · 덜 밀면 제자리 · 위아래로 밀면 카드 글만 넘어간다
        // 내 프로필에서 「나의 반려동물」 카드가 열린 채로 부른다 — 끝나면 카드는 닫히고 프로필은 열린 채
        private const string PetSwStep = PgRoot + "/MyPet0926";
        private static float petSwMax, petSwDimMin, petSwDim0;
        private static bool petSwDrag;

        private static R0926SwipeClose PetSwSwipe() => Find(PetSwStep)?.GetComponent<R0926SwipeClose>();
        private static RectTransform PetSwStepRT() => Find(PetSwStep) as RectTransform;
        private static Image PetSwDim() => Find(PetSwStep + "/Dim0926")?.GetComponent<Image>();
        private static RectTransform PetSwBack() => Find(PetSwStep + "/Card0926/Close0926") as RectTransform;

        private static void PlanPetSwipe()
        {
            InputSettings.EditorInputBehaviorInPlayMode focusWas = default;
            DfLive(() => PetSwBackOk(out _), () => { PetSwBackOk(out string why); return "카드 왼쪽 위 ‹ 뒤로 (" + why + ")"; });
            Check(() =>
            {
                var sw = PetSwSwipe();
                var so = sw != null ? new UnityEditor.SerializedObject(sw) : null;
                return so != null && so.FindProperty("page").objectReferenceValue == PetSwStepRT()
                       && so.FindProperty("dim").objectReferenceValue == PetSwDim()
                       && so.FindProperty("back").objectReferenceValue == PetSwBack()?.GetComponent<Button>();
            }, "밀어 닫기(R0926SwipeClose) — 장 · 그늘 · ‹ 버튼 연결");

            Do(() =>
            {
                focusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                if (ptTouch == null) ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
            });

            // 위아래로 밀면 — 카드 글만 넘어가고 카드는 옆으로 안 움직인다
            Do(PetSwReset);
            Finger(PetSwPoint, new[] { new Vector2(0f, Screen.height * 0.1f), Vector2.zero }, 8, PetSwWatch, null);
            Sleep(0.4f);
            DfLive(() => !petSwDrag && petSwMax < 1f && PgStep() == "MyPet" && Mathf.Abs(PetSwStepRT().anchoredPosition.x) < 0.5f,
                () => $"카드를 위아래로 밀면 — 옆으로 안 움직이고 카드 그대로 (가장 밀린 {petSwMax:0} · 단계 {PgStep()})");

            // 조금만(폭 15%) 밀고 멈췄다 놓으면 — 손가락을 따라 갔다가 제자리
            Do(PetSwReset);
            Finger(PetSwPoint, new[] { new Vector2(Screen.width * 0.15f, 0f), Vector2.zero }, 10, PetSwWatch, "pet_swipe_short");
            Sleep(0.6f);
            DfLive(() => petSwDrag && petSwMax > 100f && PgStep() == "MyPet" && Mathf.Abs(PetSwSwipe().Offset) < 0.5f && Mathf.Abs(PetSwStepRT().anchoredPosition.x) < 0.5f
                         && PetSwDim().color.a > petSwDim0 - 0.01f,
                () => $"조금 밀고 놓으면 — 손가락을 따라 {petSwMax:0} 갔다가 제자리 · 그늘 원래대로 (단계 {PgStep()} · 자리 {PetSwStepRT()?.anchoredPosition.x:0} · 그늘 {PetSwDim()?.color.a:0.00}/{petSwDim0:0.00})");

            // 반쯤 밀고 놓으면 — 카드가 마저 나가며 닫히고 프로필 그대로
            Do(PetSwReset);
            Finger(PetSwPoint, new[] { new Vector2(Screen.width * 0.5f, 0f) }, 12, PetSwWatch, "pet_swipe_out");
            Wait(() => PgStep() != "MyPet" && !Active(PgRoot), 2f, "밀어서 닫힘");
            Sleep(0.3f);
            DfLive(() => !Active(PgRoot) && Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgUid && petSwDrag && petSwDimMin < 0.7f,
                () => $"오른쪽으로 반쯤 밀고 놓으면 — 카드가 나가며 닫히고 내 프로필 그대로 (가장 밀린 {petSwMax:0} · 그늘 가장 옅을 때 {petSwDimMin:0.00}배 · 창 {Active(PgRoot)})");
            Shot("pet_swipe_closed");

            Do(() =>
            {
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = focusWas;
            });

            // 다시 열면 제자리 · 그늘 원래대로
            Do(() => PgTapAt(PgSeal()));
            Wait(() => PgStep() == "MyPet", 3f, "다시 나의 반려동물");
            Sleep(0.5f);
            DfLive(() => PgStep() == "MyPet" && Mathf.Abs(PetSwStepRT().anchoredPosition.x) < 0.5f && Mathf.Abs(PetSwDim().rectTransform.anchoredPosition.x) < 0.5f && PetSwDim().color.a > 0.5f,
                () => $"다시 열면 카드 제자리 · 그늘 원래대로 (자리 {PetSwStepRT()?.anchoredPosition.x:0} · 그늘 {PetSwDim()?.color.a:0.00})");

            // ‹ 를 누르면 — 카드만 닫히고 프로필 그대로
            Do(() => PgTapAt(PetSwBack()));
            Wait(() => !Active(PgRoot), 2f, "‹ 로 닫힘");
            Sleep(0.3f);
            DfLive(() => !Active(PgRoot) && Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgUid,
                () => $"‹ 누름 — 카드만 닫히고 내 프로필 그대로 (창 {Active(PgRoot)} · 프로필 {Active("FullProfilePanel")})");
        }

        private static void PetSwReset()
        {
            petSwMax = 0f;
            petSwDrag = false;
            petSwDimMin = 1f;
            var d = PetSwDim();
            petSwDim0 = d != null ? d.color.a : 0f;
        }

        private static void PetSwWatch()
        {
            var sw = PetSwSwipe();
            if (sw != null) { petSwMax = Mathf.Max(petSwMax, sw.Offset); petSwDrag |= sw.Dragging; }
            var d = PetSwDim();
            if (d != null && petSwDim0 > 0f) petSwDimMin = Mathf.Min(petSwDimMin, d.color.a / petSwDim0);
        }

        // 카드 안 왼쪽에서 ⅓ · 세로 가운데 (오버레이 캔버스 — 월드 좌표가 곧 화면 좌표)
        private static Vector2? PetSwPoint()
        {
            var card = Find(PetSwStep + "/Card0926") as RectTransform;
            if (card == null || !card.gameObject.activeInHierarchy) return null;
            var c = new Vector3[4];
            card.GetWorldCorners(c);
            return new Vector2(Mathf.Lerp(c[0].x, c[2].x, 0.33f), (c[0].y + c[2].y) * 0.5f);
        }

        // ‹ — 뒤로 그림 · 동그라미 없음 · 카드 왼쪽 위 · 그 자리를 누르면 ‹ 가 맞는다
        private static bool PetSwBackOk(out string why)
        {
            why = "-";
            var b = PetSwBack();
            var card = Find(PetSwStep + "/Card0926") as RectTransform;
            if (b == null || card == null) { why = "‹ 없음"; return false; }
            var icon = b.Find("Icon0926")?.GetComponent<Image>();
            var bg = b.GetComponent<Image>();
            var cb = new Vector3[4]; b.GetWorldCorners(cb);
            var cc = new Vector3[4]; card.GetWorldCorners(cc);
            float s = Mathf.Max(0.0001f, card.lossyScale.x);
            bool sprite = icon != null && icon.sprite != null && icon.sprite.name == "r0926_i_back";
            bool clear = bg != null && bg.color.a < 0.01f && bg.raycastTarget;
            bool topLeft = (cb[0].x - cc[0].x) / s < 120f && (cc[2].y - cb[2].y) / s < 120f && cb[0].x >= cc[0].x - 0.5f;
            var hit = PgHitAt(b, out _);
            bool hits = hit != null && hit.transform.IsChildOf(b);
            why = $"그림 {icon?.sprite?.name} · 동그라미 투명 {clear} · 왼쪽 위 {topLeft} · 누르면 맞는 것 {hit?.name} ({pgHitWhy})";
            return sprite && clear && topLeft && hits;
        }
    }
}
