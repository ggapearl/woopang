using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「전화번호 기입하는 바에 있어서도 각 나라 번호(국가코드 ex. '+82 (KR)') 이 있고 그 다음에 번호가 위치하도록」
        //  번호 풀기·합치기(화면 없이) → 프로필 편집 전화번호 칸 칩 「+82 (KR)」 · 번호는 칩 오른쪽 → 칩을 누르면 국가 번호 장(밑의 칸은 밀려 나가 사라짐)
        //  → 첫소리 줄 · 뒤로가기(장만 닫힘) → 다른 나라 고르면 고침 표시 · 되돌리면 꺼짐 → 칸에 국가 번호째 쓰기 → 저장하기 보낼 값.
        //  시험 서버 없이 — 프로필 서버 주소는 아무도 받지 않는 내 PC 자리로 돌려 운영 서버에는 아무것도 묻지 않는다
        private static void PlanDial()
        {
            const string Phone = PfC + "F_phone/Input";
            const string Chip = Phone + "/Dial0926";
            const string Picker = PfCard + "/DialPicker0926";
            const string Rows = Picker + "/List0926/Viewport/Content/";
            const string Key = "r0926_phone_iso_" + PfId;
            R0926ProfileEdit pe = null;
            R0926DialPicker dp = null;
            GameObject profilePanel = null;
            bool panelWas = false;
            Vector2 titlePos = Vector2.zero, savePos = Vector2.zero, viewPos = Vector2.zero;

            string Lbl() => Find(Chip + "/Label0926")?.GetComponent<Text>()?.text ?? "-";
            string Num() => Find(Phone)?.GetComponent<InputField>()?.text ?? "-";
            RectTransform R(string p) => Find(p) as RectTransform;
            float Alpha(string p) { var g = Find(p)?.GetComponent<CanvasGroup>(); return g != null ? g.alpha : 1f; }
            bool Dirty() { var m = UnityEngine.Object.FindAnyObjectByType<R0926EditMark>(FindObjectsInactive.Include); return m != null && m.Any; }
            float TopY(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return c[1].y; }

            // ── 번호 풀기·합치기 (화면 없이) ──
            Do(() => PlayerPrefs.DeleteKey(Key));
            Check(() => R0926DialCodes.All.Length == 202 && R0926DialCodes.Initial("대한민국") == 'ㄷ' && R0926DialCodes.Initial("까치") == 'ㄱ',
                "나라 202곳 · 가나다 첫소리 묶음 (된소리는 예사소리 묶음)");
            Check(() => R0926DialCodes.Compose("KR", "010-1234-5678") == "+82 1012345678" && R0926DialCodes.Compose("KR", "") == ""
                     && R0926DialCodes.Compose("IT", "0612345678") == "+39 0612345678" && R0926DialCodes.Compose("US", "2125550100") == "+1 2125550100",
                "합치기 — 앞의 0 을 떼고 「+82 1012345678」 (이탈리아는 0 을 남김 · 번호가 없으면 빈 글)");
            Check(() =>
            {
                R0926DialCodes.Parse("+82 1012345678", PfId, out var a, out var b);
                R0926DialCodes.Parse("010-1234-5678", PfId, out var c, out var d);
                R0926DialCodes.Parse("+44 7700900123", PfId, out var e, out var f);
                R0926DialCodes.Parse("+998 901234567", PfId, out var g, out var h);
                log.Add($"  풀기: {a} {b} · {c} {d} · {e} {f} · {g} {h}");
                return a == "KR" && b == "1012345678" && c == "KR" && d == "1012345678" && e == "GB" && f == "7700900123" && g == "UZ" && h == "901234567";
            }, "풀기 — 「+82 …」 · 예전 「010-…」 · +44 영국 · +998 우즈베키스탄");
            Check(() =>
            {
                R0926DialCodes.Parse("+1 4165550100", PfId, out var a, out _);
                R0926DialCodes.Remember(PfId, "CA");
                R0926DialCodes.Parse("+1 4165550100", PfId, out var b, out _);
                PlayerPrefs.DeleteKey(Key);
                return a == "US" && b == "CA";
            }, "+1 은 기억한 나라가 없으면 미국 · 캐나다로 저장한 뒤엔 캐나다");
            Check(() => R0926DialCodes.Compose("UZ", "0" + new string('9', 16)).Length <= 20, "가장 긴 값도 서버 전화번호 20자 안");
            Check(() => R0926DialCodes.TryInternational("+81 90-1234-5678", PfId, out var a, out var b) && a == "JP" && b == "9012345678"
                     && !R0926DialCodes.TryInternational("010-1234-5678", PfId, out _, out _),
                "칸에 「+81 90-…」 → 일본 · 국가 번호 없는 번호는 그대로");

            // ── 화면 ──
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                if (Active("LoginPromptPanel")) LoginManager.Instance?.CloseLoginPrompt();
            });
            Sleep(0.6f);
            Do(() =>
            {
                ProfileManager.EditorBase = "http://127.0.0.1:5099";
                SfLogin(true, PfId);
                pe = UnityEngine.Object.FindAnyObjectByType<R0926ProfileEdit>(FindObjectsInactive.Include);
                var fp = Find("FullProfilePanel");
                profilePanel = fp != null ? fp.gameObject : null;
                panelWas = profilePanel != null && profilePanel.activeSelf;
                if (profilePanel != null) profilePanel.SetActive(true);
                pe?.Open(null);
            });
            Wait(() => pe != null && pe.EditorFailed, 16f, "불러오기 실패 (시험 서버 없음)");
            Do(() =>
            {
                pe.EditorFill("+82 1012345678");   // 서버에서 이 번호를 받은 것처럼
                dp = Find(Picker)?.GetComponent<R0926DialPicker>();
                var content = R(PfC.TrimEnd('/'));
                var g = R(PfC + "F_phone");
                Find(PfCard + "/Form0926")?.GetComponent<ScrollRect>()?.StopMovement();
                if (content != null && g != null)
                {
                    float top = -(g.anchoredPosition.y + g.rect.height * (1f - g.pivot.y));
                    content.anchoredPosition = new Vector2(content.anchoredPosition.x, Mathf.Max(0f, top - 320f));
                }
            });
            Sleep(0.6f);
            Shot("dial_field");
            Check(() =>
            {
                log.Add($"  칩 {Lbl()} · 칸 {Num()} · 보낼 값 {pe.EditorPhoneValue}");
                return Lbl() == "+82 (KR)" && Num() == "1012345678" && pe.EditorPhoneValue == "+82 1012345678" && !Dirty();
            }, "불러온 「+82 1012345678」 → 칩 「+82 (KR)」 + 칸 「1012345678」 · 고침 표시 없음");
            Check(() =>
            {
                var chip = R(Chip);
                var t = Find(Phone)?.GetComponent<InputField>()?.textComponent?.rectTransform;
                if (chip == null || t == null) return false;
                var a = new Vector3[4]; var b = new Vector3[4];
                chip.GetWorldCorners(a); t.GetWorldCorners(b);
                log.Add($"  칩 오른쪽 {a[2].x:F0} · 번호 왼쪽 {b[0].x:F0}");
                return b[0].x > a[2].x;
            }, "번호 글은 칩 오른쪽에서 시작 (겹치지 않음)");

            // 칩 → 국가 번호 장
            Do(() =>
            {
                titlePos = R(PfCard + "/Title0926").anchoredPosition;
                savePos = R(PfCard + "/Save0926").anchoredPosition;
                viewPos = R(PfCard + "/Form0926/Viewport").anchoredPosition;
                Click(Chip);
            });
            Sleep(0.6f);
            Shot("dial_picker");
            Check(() => Active(Picker) && dp != null && dp.EditorSlide >= 1f && R0926DialPicker.Showing
                     && Alpha(PfCard + "/Form0926/Viewport") < 0.01f && Alpha(PfCard + "/Title0926") < 0.01f && Alpha(PfCard + "/Save0926") < 0.01f,
                "칩을 누르면 국가 번호 장이 들어오고 밑의 칸(제목·칸 목록·저장하기)은 사라짐 · 열려 있는 동안 끌어내려 닫기 막음");
            Check(() =>
            {
                float w = R(PfCard).rect.width;
                float dx = R(PfCard + "/Title0926").anchoredPosition.x - titlePos.x;
                log.Add($"  밑의 제목이 옮겨 간 만큼 {dx:F0} (카드 폭 {w:F0})");
                return Mathf.Abs(dx + w) < 2f;
            }, "밑의 칸은 카드 폭만큼 왼쪽으로 같이 밀려 나감");
            Check(() =>
            {
                bool heads = true;
                foreach (char k in "ㄱㄴㄷㄹㅁㅂㅅㅇㅈㅊㅋㅌㅍㅎ") heads &= dp.EditorHasHead(k);
                log.Add($"  나라 줄 {dp.EditorRowCount}");
                return dp.EditorRowCount == 206 && heads;
            }, "나라 줄 206 (자주 찾는 4 + 가나다 202) · 첫소리 묶음 14");
            Check(() =>
            {
                var n = Find(Rows + "Row_KR/Name")?.GetComponent<Text>();
                var j = Find(Rows + "Row_JP/Name")?.GetComponent<Text>();
                return n != null && j != null && n.fontStyle == FontStyle.Bold && j.fontStyle == FontStyle.Normal;
            }, "지금 나라(대한민국)만 핑크 굵게");

            Do(() => dp.EditorJump('ㅍ'));
            Sleep(0.3f);
            Shot("dial_jump");
            Check(() =>
            {
                var h = R(Rows + "Head_ㅍ");
                var v = R(Picker + "/List0926/Viewport");
                if (h == null || v == null) return false;
                log.Add($"  ㅍ 묶음 윗변 {TopY(h):F0} · 목록 윗변 {TopY(v):F0}");
                return Mathf.Abs(TopY(h) - TopY(v)) < 4f;
            }, "첫소리 ㅍ 를 누르면 ㅍ 묶음이 목록 맨 위로");

            // 안드로이드 뒤로가기 → 장만 닫힌다
            Do(BackNow);
            Sleep(0.1f);
            Do(InputSystemRelease);
            Sleep(0.6f);
            Check(() => !Active(Picker) && Active(PfS) && !R0926DialPicker.Showing && Alpha(PfCard + "/Form0926/Viewport") > 0.99f
                     && Vector2.Distance(R(PfCard + "/Title0926").anchoredPosition, titlePos) < 1f
                     && Vector2.Distance(R(PfCard + "/Save0926").anchoredPosition, savePos) < 1f
                     && Vector2.Distance(R(PfCard + "/Form0926/Viewport").anchoredPosition, viewPos) < 1f,
                "뒤로가기 → 국가 번호 장만 닫히고 프로필 편집은 그대로 (밑의 칸 제자리)");

            // 다른 나라 → 고침 표시 · 되돌리면 꺼짐
            Do(() => Click(Chip));
            Sleep(0.5f);
            Do(() => dp.EditorPick("JP"));
            Sleep(0.6f);
            Shot("dial_jp");
            Check(() =>
            {
                log.Add($"  칩 {Lbl()} · 보낼 값 {pe.EditorPhoneValue}");
                return Lbl() == "+81 (JP)" && pe.EditorPhoneValue == "+81 1012345678" && Dirty() && !Active(Picker);
            }, "일본을 고르면 장이 닫히고 칩 「+81 (JP)」 · 전화번호 칸·저장하기 핑크");
            Do(() => Click(Chip));
            Sleep(0.5f);
            Do(() => dp.EditorPick("KR"));
            Sleep(0.6f);
            Check(() => Lbl() == "+82 (KR)" && !Dirty(), "다시 대한민국 → 처음 값과 같아 핑크가 꺼짐");

            // 칸에 국가 번호째 · 예전 꼴
            Do(() => pe.EditorPhoneEnd("+1 416-555-0100"));
            Check(() => Lbl() == "+1 (US)" && Num() == "4165550100", "칸에 「+1 416-555-0100」 → 칩 「+1 (US)」 · 칸 「4165550100」");
            Do(() => pe.EditorPhoneEnd("+82 010-9876-5432"));
            Check(() => Lbl() == "+82 (KR)" && Num() == "1098765432", "칸에 「+82 010-9876-5432」 → 칩 「+82 (KR)」 · 앞의 0 뗌");
            Do(() => pe.EditorPhoneEnd("010-9876-5432"));
            Check(() => Lbl() == "+82 (KR)" && Num() == "1098765432", "국가 번호 없이 「010-…」 → 칩은 그대로 · 숫자만 · 앞의 0 뗌");
            Sleep(0.3f);
            Shot("dial_edited");

            // 저장하기 → 보낼 값 (아무도 안 받는 자리라 연결 안내로 끝난다)
            Do(() => { pe.EditorLastBody = null; pe.OnSave(); });
            Sleep(0.2f);
            Check(() =>
            {
                log.Add("  보낸 값: " + pe.EditorLastBody);
                string b = pe.EditorLastBody ?? "";
                return b.Contains("\"phone\"") && b.Contains("+82 1098765432") && !b.Contains("\"username\"") && !b.Contains("\"bio\"");
            }, "저장하기 → 전화번호만 「+82 1098765432」 로 보냄");
            Wait(() => pe.EditorReady, 16f, "저장 실패 뒤 다시 고칠 수 있음");
            Check(() => string.IsNullOrEmpty(PlayerPrefs.GetString(Key, "")), "저장이 안 됐으니 나라를 기억하지 않음");

            Do(() =>
            {
                dp?.Hide();
                if (pe != null) pe.gameObject.SetActive(false);
                if (profilePanel != null) profilePanel.SetActive(panelWas);
                SfLogin(false);
                ProfileManager.EditorBase = null;
                PlayerPrefs.DeleteKey(Key);
            });
            Sleep(0.3f);
        }
    }
}
