using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-12 가로 · 폴더블 추가 창 시험 (landup) — 대표님 「모델추가, 보물찾기 등도 현재 가로화면 작동 안되도록 되어잇는데 그냥 가로화면에서도 사용할 수 있도록 해줘.
    /// 레이아웃 잘 정리해서 이상없이」 · 「좌우측 화면 확대되는 폴더블 폰의 경우에도 대응」.
    /// 가로: 「세로로 돌려 주세요」 없이 장소 추가 · 3D 모델 · 보물찾기 카드가 도크 막대 왼쪽 열 · 칸이 위아래로 넘어가 「등록하기」까지 닿는다 · 정보 수정은 가운데.
    /// 세로: 카드가 넉넉하면 예전 그대로(넘기기 꺼짐). 펼친 폴더블(1812×2176)은 세로라도 카드가 낮아 넘긴다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string LuSheet = "UploadPage/Clip0926/UploadSheet0926/";
        private static bool luLogin;
        private static readonly float[] luX = new float[3], luWd = new float[3];
        private static readonly string[] LuCards = { "CubeUploadPage", "ModelUploadPage", "HuntUploadPage" };
        private static uint luW, luH;

        private static R0926LandScroll LuScroll(string card) => Find(card)?.GetComponent<R0926LandScroll>();
        private static ScrollRect LuSr(string card) => Find(card)?.GetComponent<ScrollRect>();

        private static void PlanLandUp()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                PlayModeWindow.GetRenderingResolution(out luW, out luH);
                SfLogin(true);
                luLogin = true;
            });
            Sleep(0.8f);

            // ── 가로 ──
            Do(() => Rotate(true));
            Wait(() => Turned(true), 8f, "가로로 돌림");
            Sleep(1.0f);
            Do(() => Click("Dock0926/PlusButton"));
            Wait(() => Active("UploadPage"), 3f, "가로 — 추가 창 열림");
            Sleep(1.4f);
            Shot("landup_cube");
            Check(() => Find("UploadPage/PortraitHint0926") == null, "가로 추가: 「세로로 돌려 주세요」 안내 없음");
            LuCardChecks(LuSheet + "CubeUploadPage", "장소 추가");
            Check(() => LuOthersAway("CubeUploadPage"), "가로 장소 추가: 3D 모델 · 보물찾기 카드는 화면 밖 (도크를 가리지 않음)");
            Do(() => { var sr = LuSr(LuSheet + "CubeUploadPage"); if (sr != null) sr.verticalNormalizedPosition = 0f; });
            Sleep(0.6f);
            Shot("landup_cube_bottom");
            LuBottomChecks(LuSheet + "CubeUploadPage", "장소 추가");
            Do(() => Object.FindAnyObjectByType<SwipePanelController>()?.SwitchToPanel(1));
            Sleep(1.2f);
            Shot("landup_model");
            LuCardChecks(LuSheet + "ModelUploadPage", "3D 모델");
            Check(() => LuOthersAway("ModelUploadPage"), "가로 3D 모델: 장소 · 보물찾기 카드는 화면 밖");
            Do(() => { var sr = LuSr(LuSheet + "ModelUploadPage"); if (sr != null) sr.verticalNormalizedPosition = 0f; });
            Sleep(0.6f);
            Shot("landup_model_bottom");
            LuBottomChecks(LuSheet + "ModelUploadPage", "3D 모델");
            Do(() => Object.FindAnyObjectByType<SwipePanelController>()?.SwitchToPanel(2));
            Sleep(1.4f);
            Shot("landup_hunt");
            Check(() => LuInside(LuSheet + "HuntUploadPage", "보물찾기"), "가로 보물찾기: 카드가 화면 안 · 도크 막대 왼쪽");
            Check(() => LuOthersAway("HuntUploadPage"), "가로 보물찾기: 장소 · 3D 모델 카드는 화면 밖");
            Check(() =>
            {
                log.Add($"  카드 왼쪽 · 폭: 장소 {luX[0]:0}/{luWd[0]:0} · 3D 모델 {luX[1]:0}/{luWd[1]:0} · 보물찾기 {luX[2]:0}/{luWd[2]:0}");
                return Mathf.Abs(luX[0] - luX[1]) < 2f && Mathf.Abs(luX[0] - luX[2]) < 2f
                    && Mathf.Abs(luWd[0] - luWd[1]) < 2f && Mathf.Abs(luWd[0] - luWd[2]) < 2f;
            }, "가로: 세 카드가 같은 자리 · 같은 폭 (넘겨도 카드가 들썩이지 않음)");
            CloseAll();

            // 정보 수정 — 장소 상세 위에 뜨는 창 (자료 없이 켜서 자리만 본다)
            Do(() => { var f = Find("Fixpage"); if (f != null) f.gameObject.SetActive(true); });
            Sleep(1.0f);
            Shot("landup_fix");
            Check(() => Find("Fixpage/PortraitHint0926") == null, "가로 정보 수정: 「세로로 돌려 주세요」 안내 없음");
            Check(() =>
            {
                var c = Find("Fixpage/FixUploadPage") as RectTransform;
                if (c == null) return false;
                Rect r = ScreenRect(c);
                log.Add($"  정보 수정 카드 {r.xMin:0}~{r.xMax:0} × {r.yMin:0}~{r.yMax:0} (화면 {Screen.width}x{Screen.height})");
                return r.yMin >= -1f && r.yMax <= Screen.height + 1f && Mathf.Abs(r.center.x - Screen.width / 2f) < 4f && r.width < Screen.width * 0.7f;
            }, "가로 정보 수정: 카드가 가운데 · 화면 높이 안");
            Check(() => LuScroll("Fixpage/FixUploadPage")?.Scrolling == true, "가로 정보 수정: 칸이 위아래로 넘어간다");
            Do(() => { var sr = LuSr("Fixpage/FixUploadPage"); if (sr != null) sr.verticalNormalizedPosition = 0f; });
            Sleep(0.6f);
            Shot("landup_fix_bottom");
            Check(() => LuSubmitClear("Fixpage/FixUploadPage", "InstagramAccountInput"), "가로 정보 수정: 맨 아래로 넘기면 「수정하기」가 마지막 칸 아래 · 카드 안");
            Do(() => { var f = Find("Fixpage"); if (f != null) f.gameObject.SetActive(false); });
            Sleep(0.4f);

            // ── 세로 (보통 폰) — 예전 그대로 ──
            Do(() => Rotate(false));
            Wait(() => Turned(false), 8f, "세로로 돌림");
            Sleep(1.0f);
            Do(() => Click("Dock0926/PlusButton"));
            Wait(() => Active("UploadPage"), 3f, "세로 — 추가 창 열림");
            Sleep(1.4f);
            Shot("landup_portrait");
            Check(() =>
            {
                var c = Find(LuSheet + "CubeUploadPage") as RectTransform;
                var ls = LuScroll(LuSheet + "CubeUploadPage");
                if (c == null || ls == null) return false;
                bool need = c.rect.height + 0.5f < ls.ContentHeight;
                log.Add($"  세로 장소 추가 카드 높이 {c.rect.height:0} (판 {ls.ContentHeight:0}) · 넘김 {ls.Scrolling}");
                return ls.Scrolling == need && (need || LuSr(LuSheet + "CubeUploadPage").enabled == false);
            }, "세로: 카드가 넉넉하면 넘기기 꺼짐(예전 그대로) · 낮으면 켜짐");
            Check(() => LuSubmitClear(LuSheet + "CubeUploadPage", "InstagramToggle"), "세로: 「등록하기」가 인스타그램 칸과 겹치지 않음");
            CloseAll();

            // ── 펼친 폴더블 (안쪽 화면 · 세로) ──
            Do(() => PlayModeWindow.SetCustomRenderingResolution(1812, 2176, "playtest fold"));
            Wait(() => Screen.width == 1812 && Screen.height == 2176, 8f, "폴더블 크기");
            Sleep(1.2f);
            Do(() => Click("Dock0926/PlusButton"));
            Wait(() => Active("UploadPage"), 3f, "폴더블 — 추가 창 열림");
            Sleep(1.4f);
            Shot("landup_fold");
            Check(() =>
            {
                var c = Find(LuSheet + "CubeUploadPage") as RectTransform;
                var ls = LuScroll(LuSheet + "CubeUploadPage");
                if (c == null || ls == null) return false;
                log.Add($"  폴더블 장소 추가 카드 높이 {c.rect.height:0} (판 {ls.ContentHeight:0}) · 넘김 {ls.Scrolling}");
                return ls.Scrolling == (c.rect.height + 0.5f < ls.ContentHeight);
            }, "폴더블: 카드가 낮으면 칸이 넘어간다");
            Do(() => { var sr = LuSr(LuSheet + "CubeUploadPage"); if (sr != null && sr.enabled) sr.verticalNormalizedPosition = 0f; });
            Sleep(0.6f);
            Shot("landup_fold_bottom");
            Check(() => LuSubmitClear(LuSheet + "CubeUploadPage", "InstagramToggle"), "폴더블: 「등록하기」가 마지막 칸 아래 · 카드 안");
            CloseAll();

            Do(() =>
            {
                if (luW > 0 && luH > 0) PlayModeWindow.SetCustomRenderingResolution(luW, luH, "playtest restore");
                if (luLogin) { SfLogin(false); luLogin = false; }
            });
            Sleep(1.0f);
        }

        // 카드가 화면 안(위아래) · 도크 막대 왼쪽에 있는지
        private static bool LuInside(string card, string what)
        {
            var c = Find(card) as RectTransform;
            var rail = Find("UploadPage/DockMirror0926") as RectTransform;
            if (c == null || rail == null) { log.Add("  카드 · 도크 막대 없음 " + card); return false; }
            Rect r = ScreenRect(c), d = ScreenRect(rail);
            log.Add($"  {what} 카드 {r.xMin:0}~{r.xMax:0} × {r.yMin:0}~{r.yMax:0} · 도크 막대 {d.xMin:0}~ (화면 {Screen.width}x{Screen.height})");
            int i = System.Array.FindIndex(LuCards, n => card.EndsWith(n));
            if (i >= 0) { luX[i] = r.xMin; luWd[i] = r.width; }
            return r.xMin >= -1f && r.xMax <= d.xMin + 1f && r.yMin >= -1f && r.yMax <= Screen.height + 1f;
        }

        // 지금 카드 말고 나머지 두 장은 화면 밖에 있는지 (세로처럼 옆 카드를 살짝 보이게 하면 가로에선 통째로 보였다)
        private static bool LuOthersAway(string current)
        {
            foreach (var n in LuCards)
            {
                if (n == current) continue;
                var c = Find(LuSheet + n) as RectTransform;
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                Rect r = ScreenRect(c);
                if (r.xMax > 1f && r.xMin < Screen.width - 1f) { log.Add($"  {n} 가 화면에 보임 {r.xMin:0}~{r.xMax:0}"); return false; }
            }
            return true;
        }

        private static void LuCardChecks(string card, string what)
        {
            Check(() => LuInside(card, what), $"가로 {what}: 카드가 화면 안 · 도크 막대 왼쪽");
            Check(() => LuScroll(card)?.Scrolling == true && LuSr(card)?.enabled == true, $"가로 {what}: 칸이 위아래로 넘어간다");
            Check(() =>
            {
                var seg = Find(card + "/Seg0926") as RectTransform;
                var first = Find(card + "/Panel/NameInput") as RectTransform;
                var c = Find(card) as RectTransform;
                if (seg == null || first == null || c == null) return false;
                Rect s = ScreenRect(seg), n = ScreenRect(first), r = ScreenRect(c);
                log.Add($"  {what}: 탭 아래 {s.yMin:0} · 이름 칸 {n.yMin:0}~{n.yMax:0} · 카드 아래 {r.yMin:0}");
                return n.yMax <= s.yMin + 1f && n.yMin >= r.yMin;
            }, $"가로 {what}: 맨 위에서 이름 칸이 탭 아래 · 카드 안");
        }

        private static void LuBottomChecks(string card, string what)
        {
            Check(() => LuSubmitClear(card, "InstagramToggle"), $"가로 {what}: 맨 아래로 넘기면 「등록하기」가 마지막 칸 아래 · 카드 안");
            Check(() => Find(card + "/TITLE")?.gameObject.activeInHierarchy == true && Find(card + "/Seg0926")?.GetComponentInChildren<MaskableGraphic>()?.maskable == false,
                $"가로 {what}: 넘겨도 제목 · 탭은 위에 그대로 (자르지 않음)");
        }

        // 「등록하기」가 마지막 칸 아래에 겹치지 않고 카드 안에 다 보이는지 (화면 좌표)
        private static bool LuSubmitClear(string card, string last)
        {
            var c = Find(card) as RectTransform;
            var sub = Find(card + "/Panel/SubmitButton") as RectTransform;
            var lastRt = Find(card + "/Panel/" + last) as RectTransform;
            if (c == null || sub == null || lastRt == null) { log.Add("  칸 없음 " + card); return false; }
            Rect r = ScreenRect(c), s = ScreenRect(sub), l = ScreenRect(lastRt);
            log.Add($"  {card.Substring(card.LastIndexOf('/') + 1)}: 마지막 칸 아래 {l.yMin:0} · 등록 {s.yMin:0}~{s.yMax:0} · 카드 {r.yMin:0}~{r.yMax:0}");
            return s.yMax <= l.yMin + 1f && s.yMin >= r.yMin - 1f && s.yMax <= r.yMax + 1f;
        }
    }
}
