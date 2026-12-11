using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-10 효딩쓰 전달 「목록 탭 맨 위에 검색창을 만들고 초성 검색(예: ㅎㄷㅇㄱ → 홍대입구)이 되게 해 주세요」 —
        //  맞추기(초성 · 띄어쓰기 · 대소문자 · 가운데) · 목록 쪽 맨 위 자리(제목줄 아래 · 거리 막대 위 · 겹침 없음) · 넣으면 맞는 줄만 · 없으면 안내 · × 로 처음대로
        private static void PlanListSearch()
        {
            const string Bar = "ListPanel/Sheet0926/ListPage0926/ListSearch0926";
            R0926ListSearch ls = null;
            int before = 0;
            string pick = null, chosung = null;

            Rect R(string path) { var t = Find(path) as RectTransform; return t != null ? PsRect(t) : default; }
            string Names() { var p = Plm(); var l = new List<string>(); if (p != null) foreach (var e in p.ShownEntries) l.Add(e.name); return string.Join(", ", l.GetRange(0, Math.Min(6, l.Count))) + (l.Count > 6 ? " …" : ""); }
            string Ch(string s)
            {
                const string I = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
                var b = new System.Text.StringBuilder();
                foreach (char c in s) if (c >= '가' && c <= '힣') b.Append(I[(c - '가') / 588]);
                return b.ToString();
            }

            // 1) 맞추기 규칙
            Check(() => R0926ListSearch.Matches("홍대입구3번출구", "ㅎㄷㅇㄱ"), "초성 「ㅎㄷㅇㄱ」 → 홍대입구3번출구");
            Check(() => R0926ListSearch.Matches("홍대입구", R0926ListSearch.Fold("홍ㄷ")) && R0926ListSearch.Matches("홍대 입구", R0926ListSearch.Fold("대입")), "글자 · 초성 섞기 「홍ㄷ」 · 띄어쓰기 무시 「대입」(홍대 입구)");
            Check(() => R0926ListSearch.Matches("Hongik Univ. (홍대입구)", R0926ListSearch.Fold("UNIV")) && R0926ListSearch.Matches("@woopang", R0926ListSearch.Fold("woo")), "영문 대소문자 무시 · 사람(@아이디)");
            Check(() => !R0926ListSearch.Matches("우팡이네집", "ㅎㄷ") && !R0926ListSearch.Matches("홍대", R0926ListSearch.Fold("홍대입구")), "안 맞는 것은 아니다 (ㅎㄷ ≠ 우팡이네집 · 더 긴 검색어)");

            // 2) 목록 열기 — 자리
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel") && Plm() != null && Plm().ShownEntries.Count >= 3, 30f, "목록 3곳 이상");
            Sleep(1.0f);
            Do(() =>
            {
                ls = Find(Bar)?.GetComponent<R0926ListSearch>();
                before = Plm().ShownEntries.Count;
                foreach (var e in Plm().ShownEntries)
                {
                    if (e.kind != PlaceListManager.EntryKind.Place) continue;
                    string c = Ch(e.name);
                    if (c.Length < 3) continue;
                    int same = 0;
                    foreach (var o in Plm().ShownEntries) if (R0926ListSearch.Matches(o.name, c)) same++;
                    if (same > 3) continue;
                    pick = e.name; chosung = c; break;
                }
                log.Add($"  목록 {before}곳 · 시험할 장소 「{pick}」 초성 「{chosung}」 · 앞 줄: {Names()}");
            });
            Check(() => ls != null && Active(Bar), "목록 쪽 맨 위에 검색창 (ListSearch0926 · R0926ListSearch)");
            Check(() =>
            {
                var head = R("ListPanel/Sheet0926/Header0926");
                var bar = R(Bar);
                var sl = R("ListPanel/Sheet0926/ListPage0926/DistanceSliderUI/DistanceSlider");
                var chips = R("ListPanel/Sheet0926/ListPage0926/FilterButtonPanel");
                var sheet = R("ListPanel/Sheet0926");
                log.Add($"  제목줄 아래 {(head.height > 0 ? head.yMin : float.NaN):0} · 검색창 {bar.yMax:0}~{bar.yMin:0} (좌우 {bar.xMin:0}~{bar.xMax:0}) · 거리 막대 위 {sl.yMax:0} · 칩 위 {chips.yMax:0} · 시트 {sheet.xMin:0}~{sheet.xMax:0}");
                return bar.height > 0 && (head.height <= 0 || bar.yMax <= head.yMin + 1f) && bar.yMin >= sl.yMax + 4f && sl.yMin >= chips.yMax - 1f
                       && bar.xMin >= sheet.xMin && bar.xMax <= sheet.xMax;
            }, "자리: 제목줄 아래 · 거리 막대 위 · 겹침 없음 · 시트 안 (좌우 밀림 없음)");
            Check(() =>
            {
                int n = UnityEngine.Object.FindObjectsByType<R0926ListSearch>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
                log.Add($"  검색창 {n}개");
                return n == 1;
            }, "검색창은 하나만 (12-11 — 적용할 때마다 시트에 하나씩 겹쳐 남아 1.2.85 엔 다섯 겹이었다)");
            Check(() =>
            {
                var ph = Find(Bar + "/Input/Placeholder")?.GetComponent<Text>();
                if (ph == null) return false;
                Canvas.ForceUpdateCanvases();
                // fontSizeUsedForBestFit 는 화면 픽셀 — UI 크기로 바꿔 본다 (캔버스 배율로 나눔)
                float scale = ph.canvas != null && ph.canvas.scaleFactor > 0f ? ph.canvas.scaleFactor : 1f;
                float used = ph.cachedTextGenerator.fontSizeUsedForBestFit / scale;
                int lines = ph.cachedTextGenerator.lineCount;
                log.Add($"  안내 글 「{ph.text}」 크기 {used:0.#} (최대 {ph.resizeTextMaxSize}) · {lines}줄 · 칸 높이 {R(Bar).height:0}");
                return used >= 34f - 0.6f && lines == 1;
            }, "안내 글이 또렷하게 (34 이상 · 한 줄)");
            Shot("listsearch_empty");

            // 3) 초성 넣기 — 맞는 줄만
            Do(() => { if (pick != null) ls.EditorType(chosung); });
            Wait(() => pick == null || Plm().ShownEntries.Count > 0 && Plm().ShownEntries.Count < before, 4f, "거른 목록");
            Sleep(0.6f);
            Check(() =>
            {
                if (pick == null) { log.Add("SKIP 초성 시험 — 초성 3자 이상인 장소가 없다"); return true; }
                var l = Plm().ShownEntries;
                bool all = true, has = false;
                foreach (var e in l) { if (!R0926ListSearch.Matches(e.name, chosung)) all = false; if (e.name == pick) has = true; }
                log.Add($"  「{chosung}」 → {l.Count}곳: {Names()}");
                return all && has && l.Count < before && ls.EditorClearShown;
            }, "초성을 넣으면 맞는 줄만 (그 장소 포함) · × 보임");
            Shot("listsearch_chosung");

            // 4) 없는 이름 — 안내
            Do(() => ls.EditorType("ㅋㅋㅋㅋㅋㅋ"));
            Wait(() => Plm().ShownEntries.Count == 0, 4f, "맞는 곳 없음");
            Sleep(0.6f);
            Check(() =>
            {
                var src = Plm().listText != null ? Plm().listText.text : "";
                log.Add($"  안내: 「{src}」");
                return Plm().ShownEntries.Count == 0 && src.Contains("에 맞는 장소가 없어요");
            }, "맞는 곳이 없으면 「「…」에 맞는 장소가 없어요」");
            Shot("listsearch_none");

            // 5) × — 처음 목록
            Do(() => Find(Bar + "/Clear")?.GetComponent<Button>()?.onClick.Invoke());
            Wait(() => Plm().ShownEntries.Count >= before - 1, 4f, "처음 목록");
            Sleep(0.4f);
            Check(() => { log.Add($"  × 뒤 {Plm().ShownEntries.Count}곳"); return !R0926ListSearch.Active && Plm().ShownEntries.Count >= before - 1 && !ls.EditorClearShown; }, "× 를 누르면 검색어가 지워지고 처음 목록 · × 숨김");
            Do(() => Click("ListPanel/DockMirror0926/XButton_List"));
            Sleep(0.6f);
        }
    }
}
