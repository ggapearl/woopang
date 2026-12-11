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

            // 6) 말로 찾기 (12-11 대표님 「검색창 우측에 버튼 하나 만들어서 목소리가 바로 반영되어서 나오도록」) — 고르기 규칙 · 마이크 자리 · 듣기 흐름(네이티브 대답을 흉내)
            Check(() =>
            {
                var names = new[] { "홍대입구3번출구", "스타벅스 홍대점", "우팡이네집", "오리샛기" };
                string a = R0926ListSearch.Refine(new[] { "홍대입구 찾아줘" }, names);
                string b = R0926ListSearch.Refine(new[] { "스타벅스를 찾아 줘" }, names);
                string c = R0926ListSearch.Refine(new[] { "근처에 있는 우팡이네집 어디야?" }, names);
                log.Add($"  「홍대입구 찾아줘」→「{a}」 · 「스타벅스를 찾아 줘」→「{b}」 · 「근처에 있는 우팡이네집 어디야?」→「{c}」");
                return a == "홍대입구" && b == "스타벅스" && c == "우팡이네집";
            }, "말로 찾기 고르기: 시키는 말 · 조사 · 앞말 · 문장부호를 빼고 목록 이름에 맞춘다");
            Check(() =>
            {
                var names = new[] { "스타벅스", "홍대입구", "오리샛기", "우팡이네집" };
                string a = R0926ListSearch.Refine(new[] { "홍대 스타벅스" }, names);
                string b = R0926ListSearch.Refine(new[] { "오리 새끼" }, names);
                string c = R0926ListSearch.Refine(new[] { "오리 샤기 찾아줘", "오리샛기 찾아줘" }, names);
                string d = R0926ListSearch.Refine(new[] { "강남역 가는 길" }, names);
                string e = R0926ListSearch.StripCommands("찾아줘");
                log.Add($"  「홍대 스타벅스」→「{a}」 · 「오리 새끼」→「{b}」 · 후보 둘→「{c}」 · 「강남역 가는 길」→「{d}」 · 「찾아줘」만→「{e}」");
                return a == "스타벅스" && b == "오리샛기" && c == "오리샛기" && d == "강남역" && e == "찾아줘";
            }, "말 안에 든 이름 · 자모로 비슷한 이름(받아쓰기가 한두 소리 틀림) · 다른 후보 · 없으면 시키는 말만 뺌");
            Check(() =>
            {
                var bar = R(Bar);
                var mic = R(Bar + "/Mic");
                var clr = Find(Bar + "/Clear") as RectTransform;
                var input = R(Bar + "/Input");
                var glyph = Find(Bar + "/Mic/Glyph")?.GetComponent<Image>();
                var c = clr != null ? PsRect(clr) : default;
                log.Add($"  마이크 {mic.xMin:0}~{mic.xMax:0} · × {c.xMin:0}~{c.xMax:0} · 글칸 {input.xMin:0}~{input.xMax:0} · 검색창 {bar.xMin:0}~{bar.xMax:0} · 그림 {(glyph != null && glyph.sprite != null ? glyph.sprite.name : "없음")}");
                return ls.EditorMicShown && mic.width > 0 && mic.xMax <= bar.xMax + 1f && mic.yMin >= bar.yMin - 1f && mic.yMax <= bar.yMax + 1f
                       && c.xMax <= mic.xMin + 1f && input.xMax <= c.xMin + 1f && glyph != null && glyph.sprite != null && glyph.sprite.name == "r0926_i_mic";
            }, "마이크: 검색창 오른쪽 끝 · × 는 그 왼쪽 · 글칸과 안 겹침");

            R0926Voice voice = null;
            string misheard = null;
            Do(() =>
            {
                ls.EditorMic();
                voice = UnityEngine.Object.FindAnyObjectByType<R0926Voice>();
                // 그 장소 이름의 끝 글자 받침을 바꿔 받아쓰기가 한 소리 틀린 것처럼 (자모로 비슷한 이름을 찾는지)
                if (pick != null)
                {
                    char last = pick[pick.Length - 1];
                    char wrong = last >= '가' && last <= '힣' ? (char)((last - '가') % 28 == 0 ? last + 4 : last - (last - '가') % 28) : last;
                    misheard = pick.Substring(0, pick.Length - 1) + wrong;
                }
            });
            Sleep(0.4f);
            Check(() =>
            {
                var ph = Find(Bar + "/Input/Placeholder")?.GetComponent<Text>();
                Canvas.ForceUpdateCanvases();
                float scale = ph != null && ph.canvas != null && ph.canvas.scaleFactor > 0f ? ph.canvas.scaleFactor : 1f;
                float used = ph != null ? ph.cachedTextGenerator.fontSizeUsedForBestFit / scale : 0f;
                int lines = ph != null ? ph.cachedTextGenerator.lineCount : 0;
                var hints = R0926Voice.EditorHints ?? new string[0];
                bool hinted = pick == null || Array.IndexOf(hints, pick) >= 0;
                var ring = Find(Bar + "/Mic/Ring")?.GetComponent<Image>();
                log.Add($"  듣는 중 · 안내 「{ls.EditorPlaceholder}」 {used:0.#} · {lines}줄 · 언어 {R0926Voice.EditorLocale} · 힌트 {hints.Length}개 (시험 장소 {(hinted ? "있음" : "없음")}) · 분홍 원 {(ring != null ? ring.color.a : -1f):0.##}");
                return ls.EditorVoice && R0926Voice.Listening && voice != null && ls.EditorPlaceholder.StartsWith("듣고 있어요") && used >= 34f - 0.6f && lines == 1
                       && hinted && hints.Length > 0 && ring != null && ring.color.a > 0.5f;
            }, "마이크를 누르면 듣는 중 — 「듣고 있어요」 · 분홍 원 · 지금 목록 이름을 받아쓰기 힌트로");
            Shot("listsearch_voice_listening");
            Do(() => voice?.OnVoicePartial(pick + " 찾아"));
            Wait(() => pick == null || Plm().ShownEntries.Count > 0 && Plm().ShownEntries.Count < before, 4f, "말하는 동안 거른 목록");
            Check(() =>
            {
                if (pick == null) return true;
                bool has = false;
                foreach (var e in Plm().ShownEntries) if (e.name == pick) has = true;
                log.Add($"  말하는 중 「{pick} 찾아」 → 칸 「{ls.EditorText}」 · {Plm().ShownEntries.Count}곳");
                return ls.EditorText == pick && has && ls.EditorVoice;
            }, "말하는 동안 알아들은 글이 바로 칸에 (시키는 말 「찾아」는 빼고) · 목록이 따라 걸러짐");
            Do(() => voice?.OnVoiceFinal(misheard + " 찾아줘\n" + misheard + "찾아 줘"));
            Sleep(0.6f);
            Check(() =>
            {
                if (pick == null) return true;
                bool has = false;
                foreach (var e in Plm().ShownEntries) if (e.name == pick) has = true;
                log.Add($"  다 말함 「{misheard} 찾아줘」 → 칸 「{ls.EditorText}」 · {Plm().ShownEntries.Count}곳 · 안내 「{ls.EditorPlaceholder}」");
                return ls.EditorText == pick && has && !ls.EditorVoice && !R0926Voice.Busy && !ls.EditorPlaceholder.StartsWith("듣고");
            }, "말이 끝나면 한 소리 틀려도 목록의 그 이름으로 · 마이크는 원래대로");
            Shot("listsearch_voice_result");
            Do(() => { ls.EditorMic(); });
            Sleep(0.3f);
            Do(() => { ls.EditorMic(); });   // 아무 말 없이 다시 누름 — 끝내기
            Sleep(0.3f);
            Check(() => !ls.EditorVoice && !R0926Voice.Busy, "다시 누르면 끝 (아무 말 없으면 안내만)");
            Do(() => Find(Bar + "/Clear")?.GetComponent<Button>()?.onClick.Invoke());
            Sleep(0.3f);
            Do(() => Click("ListPanel/DockMirror0926/XButton_List"));
            Sleep(0.6f);
        }
    }
}
