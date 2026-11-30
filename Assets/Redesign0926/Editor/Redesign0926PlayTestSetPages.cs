using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「설정탭에서 '오픈소스 라이선스' 버튼 눌럿을 때 우측에서 슬라이드로 발생하는 내역들이 기존 설정탭에 있는 것들 위에 중복으로 발생하는데
        // 기존 것들이 함께 슬라이드 이동하면서 안보이고 해당 관련 내용만 보이도록 … '오픈소스 라이센스' 라고 발생하도록 하고 여기 눌럿을 때 '관광정보 출처' 도 그 안에서 …
        // '개인정보처리방침' 의 경우에도 겹쳐서 발생하는데 해당 로직 잘 파악해서 개선해줘」
        //  물방울 + 네온(창 안 쪽 바탕을 그리지 않는 모드)에서 개인정보처리방침 · 오픈소스 라이센스를 열고 —
        //  들어오는 동안 설정 목록(Viewport)이 장 왼쪽 끝에 붙어 같이 밀려 나가는지 · 다 들어오면 안 보이고 안 눌리는지 ·
        //  ‹ · 뒤로가기 · 설정 탭 · 목록 탭에 갔다가 설정 탭 · 장 연 채 시트 닫고 다시 열기 — 어느 길로 닫아도 목록이 제자리로 돌아오는지
        private static void PlanSetPages()
        {
            const string C = SetPath + "Viewport/Content/";
            const string VP = SetPath + "Viewport";
            const string Lic = SetPath + "LicensePage0926";
            const string Tabs = "ListPanel/Sheet0926/ModeSeg0926/";
            const string StyleKey = "r0926_menu_style", NeonKey = "r0926_neon";
            bool hadD = false, hadN = false;
            int sD = 0, sN = 0;
            float baseX = 0f;

            RectTransform Vpt() => Find(VP) as RectTransform;
            CanvasGroup Vg() => Vpt() != null ? Vpt().GetComponent<CanvasGroup>() : null;
            string Vp()
            {
                var v = Vpt(); var g = Vg();
                return v == null ? "없음" : $"x {v.anchoredPosition.x:0} · 알파 {(g != null ? g.alpha : 1f):0.00} · 누름 {(g == null || g.blocksRaycasts ? "됨" : "안 됨")}";
            }
            // 설정 목록 제자리 — 다시 보이고 눌린다
            bool Rest()
            {
                var v = Vpt(); var g = Vg();
                return v != null && Mathf.Abs(v.anchoredPosition.x - baseX) < 1f && (g == null || (g.alpha > 0.99f && g.blocksRaycasts));
            }
            // 장이 다 들어왔다 — 목록은 장 폭만큼 왼쪽 밖 · 안 보이고 안 눌린다
            bool Gone(string page)
            {
                var v = Vpt(); var g = Vg(); var p = Find(page) as RectTransform;
                return v != null && p != null && p.gameObject.activeInHierarchy && Mathf.Abs(p.anchoredPosition.x) < 1f
                       && g != null && g.alpha < 0.01f && !g.blocksRaycasts && v.anchoredPosition.x <= baseX - p.rect.width + 1f;
            }
            // 목록 오른쪽 끝 = 장 왼쪽 끝 — 들어오고 나가는 내내 같이 움직인다
            bool Joined(string page)
            {
                var v = Vpt(); var p = Find(page) as RectTransform;
                if (v == null || p == null || !p.gameObject.activeInHierarchy) return false;
                Rect pr = ScreenRect(p), vr = ScreenRect(v);
                log.Add($"  장 왼쪽 끝 {pr.xMin:0} · 목록 오른쪽 끝 {vr.xMax:0} · 목록 {Vp()}");
                return Mathf.Abs(pr.xMin - vr.xMax) < 3f;
            }
            string Texts(string path)
            {
                var sb = new System.Text.StringBuilder();
                var t = Find(path);
                if (t != null) foreach (var x in t.GetComponentsInChildren<Text>(false)) sb.Append(x.text).Append('\n');
                return sb.ToString();
            }
            string Rows()
            {
                var names = new List<string>();
                var g = Find(C + "GroupInfo");
                if (g != null) foreach (Transform ch in g) if (ch.gameObject.activeSelf) names.Add(ch.name);
                return string.Join(" · ", names);
            }
            string Title(string page) => Find(page + "/Top0926/Title")?.GetComponent<Text>()?.text ?? "";

            void PageCase(string row, string page, string label, string[] must, string tag)
            {
                Do(() => Click(C + "GroupInfo/" + row));
                Sleep(0.07f);
                Shot($"sp_{tag}_mid");
                Check(() => Joined(page), $"{label}: 들어오는 동안 설정 목록이 장 왼쪽 끝에 붙어 같이 밀려 나간다");
                Sleep(0.6f);
                Shot($"sp_{tag}");
                Check(() => { log.Add($"  {label} 다 들어옴: 목록 {Vp()}"); return Gone(page); }, $"{label}: 다 들어오면 설정 목록은 왼쪽 밖 · 안 보이고 안 눌림 (겹쳐 비치지 않음)");
                Check(() =>
                {
                    string all = Texts(page), title = Title(page);
                    var miss = new List<string>();
                    foreach (var m in must) if (!all.Contains(m)) miss.Add(m);
                    log.Add($"  {label} 제목 「{title}」 · 빠진 글 {(miss.Count == 0 ? "없음" : string.Join(", ", miss))}");
                    return title == label && miss.Count == 0;
                }, $"{label}: 제목 「{label}」 · 안의 글 ({string.Join(" · ", must)})");
                Do(() => Click(page + "/Top0926"));
                Sleep(0.07f);
                Check(() => Joined(page), $"{label}: ‹ 로 나가는 동안도 붙어서 같이 돌아온다");
                Sleep(0.6f);
                Check(() => { log.Add($"  ‹ 닫힘: 목록 {Vp()}"); return !Active(page) && Rest(); }, $"{label}: ‹ 로 닫으면 설정 목록이 제자리 · 다시 보이고 눌림");
                Shot($"sp_{tag}_closed");
            }

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Sleep(1.0f);
            Do(() =>
            {
                hadD = PlayerPrefs.HasKey(StyleKey); sD = PlayerPrefs.GetInt(StyleKey, 1);
                hadN = PlayerPrefs.HasKey(NeonKey); sN = PlayerPrefs.GetInt(NeonKey, 1);
                R0926MenuStyle.Droplet = true;
                R0926MenuStyle.Neon = true;
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                if (Active("LoginPromptPanel")) BackNow();
                Backdrop("bg_city.png");
            });
            Sleep(0.8f);
            Do(() => InputSystemRelease());
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.3f);
            Do(() => Modes()?.Show(2));
            Sleep(0.9f);
            Do(ScrollSettingsBottom);
            Sleep(0.6f);
            Do(() => { baseX = Vpt() != null ? Vpt().anchoredPosition.x : 0f; log.Add("  설정 목록 제자리: " + Vp()); });
            Check(() =>
            {
                string t = Find(C + "GroupInfo/RowLicenses/Title")?.GetComponent<Text>()?.text ?? "";
                log.Add($"  앱 정보 줄: {Rows()} · 라이센스 줄 「{t}」");
                return t == "오픈소스 라이센스" && Active(C + "GroupInfo/RowLicenses") && !Active(C + "GroupInfo/RowData");
            }, "앱 정보: 「오픈소스 라이센스」 줄 · 따로 있던 「관광 정보 출처」 줄은 감춤 (라이센스 장 안으로)");
            Shot("sp_settings");

            PageCase("RowLicenses", Lic, "오픈소스 라이센스", new[] { "관광 정보 출처", "한국관광공사", "Fluent Emoji" }, "license");
            PageCase("RowPrivacy", PrivacyPath, "개인정보처리방침", new[] { "개인정보" }, "privacy");

            // 뒤로가기
            Do(() => Click(C + "GroupInfo/RowLicenses"));
            Sleep(0.7f);
            Back();
            Sleep(0.8f);
            Check(() => { log.Add($"  뒤로가기: 열린 창 {OpenPanels()} · 목록 {Vp()}"); return !Active(Lic) && Rest() && Active("ListPanel"); }, "뒤로가기로 닫아도 설정 목록 제자리 (목록 시트는 그대로)");

            // 설정 탭 (보고 있던 탭)
            Do(() => Click(C + "GroupInfo/RowLicenses"));
            Sleep(0.7f);
            Do(() => Click(Tabs + "TabSettings"));
            Sleep(0.8f);
            Check(() => { log.Add("  설정 탭: 목록 " + Vp()); return !Active(Lic) && Rest(); }, "설정 탭을 누르면 장이 닫히고 설정 목록 제자리");

            // 목록 탭에 갔다가 설정 탭 — 꺼진 채 닫히는 길
            Do(() => Click(C + "GroupInfo/RowPrivacy"));
            Sleep(0.7f);
            Do(() => Click(Tabs + "TabList"));
            Sleep(1.0f);
            Check(() => Modes()?.Current == 0 && !Active(SetPath + "Viewport"), "목록 탭으로 — 설정 쪽 꺼짐");
            Do(() => Click(Tabs + "TabSettings"));
            Sleep(1.0f);
            Check(() => { log.Add($"  다시 설정 탭: 탭 {Modes()?.Current} · 장 {(Active(PrivacyPath) ? "열림" : "닫힘")} · 목록 {Vp()}"); return Modes()?.Current == 2 && !Active(PrivacyPath) && Rest(); },
                "목록 탭에 갔다가 설정 탭을 누르면 장은 닫히고 설정 목록이 보인다 (빈 화면 아님)");
            Shot("sp_back_from_list");

            // 장 연 채 시트를 닫았다 다시 연다
            Do(() => Click(C + "GroupInfo/RowLicenses"));
            Sleep(0.7f);
            Do(() => Click("ListPanel/DockMirror0926/XButton_List"));
            Sleep(1.3f);
            Check(() => !Active("ListPanel"), "장 연 채 시트 닫음");
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.3f);
            Check(() =>
            {
                log.Add($"  다시 열기: 탭 {Modes()?.Current} · 장 {(Active(Lic) ? "열림" : "닫힘")} · 목록 {Vp()}");
                return Modes()?.Current == 2 && (Active(Lic) ? Gone(Lic) : Rest());
            }, "다시 열면 — 장이 열린 채면 목록은 숨은 채 · 닫혔으면 목록 제자리 (섞여 보이지 않음)");
            Shot("sp_reopen");
            Do(() => { if (Active(Lic)) Click(Lic + "/Top0926"); });
            Sleep(0.8f);
            Check(() => { log.Add("  ‹: 목록 " + Vp()); return !Active(Lic) && Rest(); }, "‹ 로 닫으면 제자리");

            Do(() => Modes()?.Show(0));
            Sleep(0.6f);
            Do(() => Click("ListPanel/DockMirror0926/XButton_List"));
            Sleep(1.0f);
            Do(() =>
            {
                if (hadD) PlayerPrefs.SetInt(StyleKey, sD); else PlayerPrefs.DeleteKey(StyleKey);
                if (hadN) PlayerPrefs.SetInt(NeonKey, sN); else PlayerPrefs.DeleteKey(NeonKey);
                PlayerPrefs.Save();
                R0926MenuStyle.Reload();
            });
        }

        private static void InputSystemRelease() =>
            UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState());
    }
}
