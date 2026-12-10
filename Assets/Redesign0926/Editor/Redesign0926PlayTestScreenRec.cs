using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-10 대표님 「'프로필' 탭에서 '로그아웃' 좌측에 '화면녹화' 버튼 … (3,2,1 카운트 후 녹화) … 자동으로 갤러리, 사진첩에 저장」
        //  · 내 프로필: 로그아웃 왼쪽 같은 줄 「화면녹화」 (남의 프로필엔 없다)
        //  · 누르면 프로필이 닫히고 3 · 2 · 1 → 숫자가 사라진 뒤에 녹화 시작 (편집기는 네이티브 대신 흉내)
        //  · 녹화 중 위 가운데 알약 「0:0n   끝내기」 — 안전영역 아래 · 누르면 끝내고 저장 안내
        //  · 녹화 중 프로필 버튼은 「녹화 끝내기」 — 누르면 끝난다
        private static bool srRun;

        private static void SrFinish()
        {
            if (!srRun) return;
            srRun = false;
            if (R0926ScreenRecord.Recording) R0926ScreenRecord.Toggle();
            SfLogin(false);
            ProfileManager.EditorBase = null;
            FollowManager.EditorBase = null;
            R0926FriendsMap.EditorBase = null;
            R0926Nearby.EditorBase = null;
            R0926HuntApi.EditorBase = null;
        }

        private static void PlanScreenRec()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            ProfileManager pm = null;
            int starts0 = 0, stops0 = 0;

            Transform Rec() => R0926ScreenRecord.I != null ? R0926ScreenRecord.I.transform : null;
            Text CountText() => Rec()?.Find("Root/Count")?.GetComponent<Text>();
            RectTransform Pill() => Rec()?.Find("Root/Pill") as RectTransform;
            string BtnLabel() => pm != null && pm.screenRecordButton != null ? pm.screenRecordButton.transform.Find("Label")?.GetComponent<Text>()?.text ?? "-" : "-";
            void OpenMine() => typeof(ProfileManager).GetMethod("ShowProfilePanel", F).Invoke(pm, new object[] { new ProfileData { id = LoginManager.Instance.CurrentUser.id, username = "hunt_test_sfme", bio = "", followers_count = 3, following_count = 5 } });

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                srRun = true;
                ProfileManager.EditorBase = FollowManager.EditorBase = R0926FriendsMap.EditorBase = "http://127.0.0.1:9";
                R0926Nearby.EditorBase = R0926HuntApi.EditorBase = "http://127.0.0.1:9";
                pm = ProfileManager.Instance;
                SfLogin(true);
                starts0 = R0926ScreenRecord.EditorStarts;
                stops0 = R0926ScreenRecord.EditorStops;
            });
            Sleep(0.4f);
            Check(() => R0926ScreenRecord.I != null && R0926ScreenRecord.I.name == "ScreenRecord0926" && !R0926ScreenRecord.Busy, "녹화기가 스스로 생겼다 (ScreenRecord0926 · 쉬는 중)");

            // 내 프로필 — 「● 화면녹화」 가 로그아웃 왼쪽 같은 줄
            Do(OpenMine);
            Wait(() => Active("FullProfilePanel") && pm.logoutButton != null && pm.logoutButton.gameObject.activeInHierarchy, 3f, "내 프로필 열림");
            Sleep(0.8f);
            Check(() =>
            {
                var b = pm.screenRecordButton;
                if (b == null || !b.gameObject.activeInHierarchy) { log.Add("  화면녹화 버튼 없음/숨김"); return false; }
                var br = (RectTransform)b.transform;
                var lr = (RectTransform)pm.logoutButton.transform;
                var bc = br.TransformPoint(br.rect.center);
                var lc = lr.TransformPoint(lr.rect.center);
                var dot = b.transform.Find("Dot") as RectTransform;
                var lbl = b.transform.Find("Label")?.GetComponent<Text>();
                var lo = pm.logoutButton.GetComponentInChildren<Text>();
                bool dotLeft = dot != null && lbl != null && dot.TransformPoint(dot.rect.center).x < lbl.rectTransform.TransformPoint(lbl.rectTransform.rect.center).x - lbl.preferredWidth * 0.5f * lbl.rectTransform.lossyScale.x + 1f;
                log.Add($"  화면녹화 가운데 ({bc.x:0},{bc.y:0}) · 로그아웃 ({lc.x:0},{lc.y:0}) · 글 「{BtnLabel()}」 {(lbl != null ? lbl.fontSize : 0)}px / 로그아웃 {(lo != null ? lo.fontSize : 0)}px · 점 {(dot != null ? "있음" : "없음")}");
                return bc.x < lc.x && Mathf.Abs(bc.y - lc.y) < 2f && BtnLabel() == "화면녹화" && dotLeft && lbl != null && lo != null && lbl.fontSize == lo.fontSize;
            }, "내 프로필: 로그아웃 왼쪽 같은 줄 「● 화면녹화」 (같은 글 크기 · 점은 글 왼쪽)");
            Shot("screenrec_profile");

            // 누르면 — 프로필이 닫히고 3 · 2 · 1
            Do(() => pm.screenRecordButton.onClick.Invoke());
            Sleep(0.5f);
            Check(() =>
            {
                var c = CountText();
                log.Add($"  누른 뒤: 프로필 {(Active("FullProfilePanel") ? "열림" : "닫힘")} · 숫자 「{(c != null && c.gameObject.activeInHierarchy ? c.text : "-")}」 · 바쁨 {R0926ScreenRecord.Busy} · 녹화 {R0926ScreenRecord.Recording}");
                return !Active("FullProfilePanel") && c != null && c.gameObject.activeInHierarchy && c.text == "3" && R0926ScreenRecord.Busy && !R0926ScreenRecord.Recording;
            }, "누르면 프로필이 닫히고 가운데 「3」 (아직 녹화 전)");
            Shot("screenrec_count3");
            Do(() => pm.screenRecordButton.onClick.Invoke());   // 카운트 중 다시 눌림 — 무시
            Sleep(1.0f);
            Check(() => CountText() != null && CountText().text == "2" && R0926ScreenRecord.EditorStarts == starts0, "1초 뒤 「2」 · 카운트 중 다시 눌러도 그대로");
            Wait(() => R0926ScreenRecord.Recording, 4f, "녹화 시작");
            Sleep(1.2f);
            Check(() =>
            {
                var p = Pill();
                var c = CountText();
                var t = p != null ? p.Find("Time")?.GetComponent<Text>() : null;
                var cv = Rec().GetComponent<Canvas>();
                float sf = cv.scaleFactor > 0f ? cv.scaleFactor : 1f;
                var corners = new Vector3[4];
                if (p != null) p.GetWorldCorners(corners);
                float topPx = corners[1].y;   // 화면 아래에서 잰 알약 위 끝 (픽셀)
                float safeTop = Screen.safeArea.yMax;
                log.Add($"  녹화 중: 알약 {(p != null && p.gameObject.activeInHierarchy ? "보임" : "안 보임")} · 글 「{(t != null ? t.text : "-")}」 · 알약 위 끝 {topPx:0}px / 안전영역 위 {safeTop:0}px (화면 {Screen.width}x{Screen.height}) · 시작 {R0926ScreenRecord.EditorStarts - starts0}번");
                return p != null && p.gameObject.activeInHierarchy && (c == null || !c.gameObject.activeInHierarchy)
                    && t != null && t.text.StartsWith("0:01") && t.text.EndsWith("끝내기")
                    && topPx <= safeTop - 1f && R0926ScreenRecord.EditorStarts - starts0 == 1;
            }, "숫자가 사라진 뒤 녹화 시작 (한 번) · 위 가운데 알약 「0:01   끝내기」 · 안전영역 아래");
            Shot("screenrec_recording");

            // 녹화 중 프로필 — 「녹화 끝내기」
            Do(OpenMine);
            Wait(() => Active("FullProfilePanel"), 3f, "녹화 중 내 프로필");
            Sleep(0.6f);
            Check(() => BtnLabel() == "녹화 끝내기", "녹화 중엔 프로필 버튼이 「녹화 끝내기」");
            Shot("screenrec_profile_rec");
            Do(() => pm.screenRecordButton.onClick.Invoke());
            Sleep(0.4f);
            Check(() =>
            {
                log.Add($"  끝: 녹화 {R0926ScreenRecord.Recording} · 바쁨 {R0926ScreenRecord.Busy} · 끝낸 횟수 {R0926ScreenRecord.EditorStops - stops0} · 프로필 {(Active("FullProfilePanel") ? "열림" : "닫힘")} · 글 「{BtnLabel()}」");
                return !R0926ScreenRecord.Busy && R0926ScreenRecord.EditorStops - stops0 == 1 && Active("FullProfilePanel") && BtnLabel() == "화면녹화"
                    && !Rec().GetComponent<Canvas>().enabled;
            }, "「녹화 끝내기」 → 끝내고 저장 (프로필은 그대로 · 버튼은 다시 「화면녹화」 · 녹화 화면 꺼짐)");
            Shot("screenrec_saved");

            // 알약으로 끝내기
            Do(() => pm.screenRecordButton.onClick.Invoke());
            Wait(() => R0926ScreenRecord.Recording, 5f, "두 번째 녹화 시작");
            Sleep(0.3f);
            Do(() => Pill().GetComponent<Button>().onClick.Invoke());
            Sleep(0.3f);
            Check(() => !R0926ScreenRecord.Busy && R0926ScreenRecord.EditorStops - stops0 == 2 && !Pill().gameObject.activeSelf, "위 알약을 누르면 끝내고 저장 (알약 사라짐)");

            Do(() => { if (Active("FullProfilePanel")) Click("FullProfilePanel/DockMirror0926/ProfileToggle0926"); });
            Wait(() => !Active("FullProfilePanel"), 2f, "내 프로필 닫힘");
            // 남의 프로필엔 없다
            Do(() => typeof(ProfileManager).GetMethod("ShowProfilePanel", F).Invoke(pm, new object[] { new ProfileData { id = "sr_other_user", username = "다른 사람" } }));
            Wait(() => Active("FullProfilePanel"), 3f, "남의 프로필 열림");
            Sleep(0.6f);
            Check(() => pm.screenRecordButton != null && !pm.screenRecordButton.gameObject.activeInHierarchy, "남의 프로필엔 「화면녹화」 없음");
            Do(() => Click("FullProfilePanel/DockMirror0926/ProfileToggle0926"));
            Wait(() => !Active("FullProfilePanel"), 2f, "프로필 닫힘");
            Do(SrFinish);
        }
    }
}
