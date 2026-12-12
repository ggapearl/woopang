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
            // 12-12 밤 대표님 「목록탭 검색창에 사이즈 좀 더 위아래 크게 (다른 텍스트입력창처럼)」 — 프로필 편집 칸(140)과 같은 높이
            // 12-13 「야 너무 키웠다. '장소추가' 에서 장소이름 보이는 정도면 돼」 — 칸 140 · 글 48 · 안내 글 44(실제로 그려진 크기 · 한 줄) · 돋보기 58
            //  · 「마이크 버튼 … 사이즈 더 키워주고 살짝 왼쪽으로」 — 그림 80 · 칸 오른쪽 끝에서 22 안쪽
            Check(() =>
            {
                var barT = Find(Bar);
                float h = (barT as RectTransform)?.rect.height ?? 0f;
                int fs = ls != null && ls.EditorInput != null && ls.EditorInput.textComponent != null ? ls.EditorInput.textComponent.fontSize : 0;
                var ph = ls != null && ls.EditorInput != null ? ls.EditorInput.placeholder as Text : null;
                int phUsed = 0, phLines = 0;
                if (ph != null)
                {
                    var g = ph.cachedTextGenerator;   // fontSizeUsedForBestFit 은 화면 픽셀 — 캔버스 배율로 나눠 글자 크기로
                    float sf = ph.canvas != null && ph.canvas.scaleFactor > 0f ? ph.canvas.scaleFactor : 1f;
                    phUsed = ph.resizeTextForBestFit ? Mathf.RoundToInt(g.fontSizeUsedForBestFit / sf) : ph.fontSize;
                    phLines = g.lineCount;
                }
                float icon = (barT != null ? barT.Find("Icon") as RectTransform : null)?.rect.width ?? 0f;
                float mic = (barT != null ? barT.Find("Mic/Glyph") as RectTransform : null)?.rect.width ?? 0f;
                float micIn = -((barT != null ? barT.Find("Mic") as RectTransform : null)?.anchoredPosition.x ?? 0f);
                var up = Find("UploadPage/Clip0926/UploadSheet0926/CubeUploadPage/Panel/NameInput")?.GetComponent<InputField>();
                float uh = up != null ? ((RectTransform)up.transform).rect.height : -1f;
                int uf = up != null && up.textComponent != null ? up.textComponent.fontSize : -1, upf = up != null && up.placeholder is Text upt ? upt.fontSize : -1;
                log.Add($"  검색창 칸 높이 {h:0} (장소 이름 칸 {uh:0}) · 입력 글 {fs} ({uf}) · 안내 글 그려진 크기 {phUsed} ({upf} · {phLines}줄) · 돋보기 {icon:0} · 마이크 {mic:0} · 오른쪽 끝에서 {micIn:0}");
                return Mathf.Abs(h - uh) < 0.5f && fs == uf && phUsed >= upf - 1 && phLines == 1 && icon >= 57f && mic >= 79f && micIn >= 21f;
            }, "검색창 = 장소 추가 이름 칸 크기(칸 140 · 글 48 · 안내 글 44 한 줄) · 마이크 그림 80 · 오른쪽 끝에서 22 안쪽 (12-13)");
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

            // 5-2) 칸을 누르면 키보드 위 큰 입력줄 (v185 · 12-11 대표님 「리스트에서 검색하는 거 … textinputfield 가 옛날걸로 적용되서 아주 작거든? … 지금 텍스트 다른 데에서 입력하는 사이즈로」)
            UploadInputMirror lm = null;
            Do(() =>
            {
                lm = ls.EditorMirror;
                var tap = ls.EditorInput != null ? ls.EditorInput.GetComponent<MirrorSourceTap>() : null;
                log.Add($"  입력줄 연결 {(lm != null ? lm.name : "없음")} · 칸 누름 받기 {(tap != null && tap.onTap != null ? "있음" : "없음")} · 칸 켜짐 {ls.EditorInput?.enabled}");
                tap?.onTap?.Invoke();   // 칸을 눌렀다 뗀 것처럼 (MirrorSourceTap)
            });
            Wait(() => lm != null && lm.ActiveSource == ls.EditorInput, 4f, "검색칸 → 키보드 위 입력줄");
            Sleep(0.9f);
            Check(() =>
            {
                if (lm == null || lm.Bar == null) return false;
                var up = Find("UploadPage")?.GetComponent<UploadInputMirror>();
                var bar = lm.Bar;
                var ph = bar.placeholder as Text;
                var barRt = bar.transform.parent as RectTransform;
                var upBar = up != null && up.Bar != null ? up.Bar : null;
                float h = barRt != null ? barRt.rect.height : 0f, fh = ((RectTransform)bar.transform).rect.height;
                float uh = upBar != null ? ((RectTransform)upBar.transform).rect.height : -1f;
                int uf = upBar != null && upBar.textComponent != null ? upBar.textComponent.fontSize : -1;
                log.Add($"  입력줄 칸 높이 {fh:0} (장소 추가 {uh:0}) · 줄 {h:0} · 글 {bar.textComponent.fontSize} (장소 추가 {uf} · 검색칸 안 글 {ls.EditorInput.textComponent.fontSize}) · 안내 「{ph?.text}」");
                return lm.ActiveSource == ls.EditorInput && Mathf.Abs(fh - uh) < 1f && fh >= 150f && bar.textComponent.fontSize == uf && uf >= 60
                       && ph != null && ph.text == ((Text)ls.EditorInput.placeholder).text;
            }, "검색칸을 누르면 키보드 위 큰 입력줄 — 장소 추가와 같은 칸 높이 · 글자 크기 · 검색칸 안내 글");
            Shot("listsearch_mirror_open");
            Do(() => { if (lm != null && pick != null) lm.Bar.text = chosung; });
            Wait(() => pick == null || Plm().ShownEntries.Count > 0 && Plm().ShownEntries.Count < before, 4f, "입력줄로 친 글로 거른 목록");
            Sleep(0.5f);
            Check(() =>
            {
                if (pick == null) return true;
                bool has = false;
                foreach (var e in Plm().ShownEntries) if (e.name == pick) has = true;
                log.Add($"  입력줄 「{lm.Bar.text}」 → 검색칸 「{ls.EditorText}」 · {Plm().ShownEntries.Count}곳");
                return ls.EditorText == chosung && has && Plm().ShownEntries.Count < before;
            }, "입력줄에 친 글이 검색칸으로 바로 옮겨지고 목록이 따라 걸러짐");
            Shot("listsearch_mirror_typed");
            Do(() =>
            {
                var m = typeof(UploadInputMirror).GetMethod("OnCloseClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (lm != null && m != null) m.Invoke(lm, null);
            });
            Sleep(0.6f);
            Check(() =>
            {
                log.Add($"  ✓ 뒤 입력줄 {(lm.ActiveSource != null ? "열림" : "닫힘")} · 검색칸 「{ls.EditorText}」 · {Plm().ShownEntries.Count}곳");
                return lm.ActiveSource == null && (pick == null || ls.EditorText == chosung && Plm().ShownEntries.Count < before);
            }, "✓ 를 누르면 입력줄만 닫히고 검색어 · 거른 목록은 그대로");
            Do(() => Find(Bar + "/Clear")?.GetComponent<Button>()?.onClick.Invoke());
            Sleep(0.4f);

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
                return ls.EditorVoice && R0926Voice.Listening && voice != null && ls.EditorPlaceholder == "듣고 있어요" && used >= 36f - 0.6f && lines == 1
                       && hinted && hints.Length > 0 && ring != null && ring.color.a > 0.5f;
            }, "마이크를 누르면 듣는 중 — 안내는 「듣고 있어요」만 · 분홍 원 · 지금 목록 이름을 받아쓰기 힌트로");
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
            // 말로 찾기 중에 칸을 눌러 치기 시작 — 그만 (키보드 위 입력줄이 뜬다)
            Do(() => ls.EditorMic());
            Sleep(0.2f);
            Do(() => ls.EditorInput?.GetComponent<MirrorSourceTap>()?.onTap?.Invoke());
            Sleep(0.6f);
            Check(() => !ls.EditorVoice && !R0926Voice.Busy && lm != null && lm.ActiveSource == ls.EditorInput, "말로 찾기 중 칸을 누르면 듣기는 그만 · 입력줄이 뜸");
            Do(() =>
            {
                var m = typeof(UploadInputMirror).GetMethod("OnCloseClicked", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                if (lm != null && m != null) m.Invoke(lm, null);
            });
            Sleep(0.5f);

            // 7) 대화방 · 댓글 입력칸 마이크 (v185 · 12-11 대표님 「다른 채팅창에서도 마이크 버튼 … 누르고 그냥 입력되면 떼는 식으로 (지금 검색창에서 발생하는 것처럼)」)
            Check(() =>
            {
                bool ok = true;
                foreach (var path in new[] { "ChatRoomPanel/Clip0926/Background/InputArea/ChatInput", "CommentPanel" })
                {
                    InputField f = null;
                    if (path == "CommentPanel") { var cm = UnityEngine.Object.FindAnyObjectByType<CommentManager>(FindObjectsInactive.Include); f = cm != null ? cm.commentInputField : null; }
                    else f = Find(path)?.GetComponent<InputField>();
                    var key = f != null ? f.transform.Find("VoiceButton0926") as RectTransform : null;
                    var emo = f != null ? f.transform.Find("EmojiButton0926") as RectTransform : null;
                    var vk = key != null ? key.GetComponent<R0926VoiceKey>() : null;
                    var g = key != null ? key.Find("Glyph")?.GetComponent<Image>() : null;
                    if (f == null || key == null || emo == null || vk == null) { log.Add($"  {path}: 칸 {(f != null)} · 마이크 {(key != null)} · 이모지 {(emo != null)} · 부품 {(vk != null)}"); ok = false; continue; }
                    // 같은 구석(오른쪽 아래) 기준 — 마이크 오른끝 ≤ 이모지 왼끝 · 크기 같음 · 칸 글은 마이크 앞에서 끝
                    float keyRight = key.anchoredPosition.x, emoLeft = emo.anchoredPosition.x - emo.sizeDelta.x;
                    float textRight = -f.textComponent.rectTransform.offsetMax.x, keyLeftFromRight = -(key.anchoredPosition.x - key.sizeDelta.x);
                    float phRight = f.placeholder != null ? -f.placeholder.rectTransform.offsetMax.x : 0f;
                    log.Add($"  {path.Split('/')[0]}: 마이크 {key.sizeDelta.x:0} @ {key.anchoredPosition.x:0} · 이모지 {emo.sizeDelta.x:0} @ {emo.anchoredPosition.x:0} · 글 오른쪽 여백 {textRight:0}/{phRight:0} (마이크 왼끝 {keyLeftFromRight:0}) · 그림 {(g != null && g.sprite != null ? g.sprite.name : "없음")}");
                    ok &= key.anchorMin == emo.anchorMin && keyRight <= emoLeft + 0.5f && Mathf.Approximately(key.sizeDelta.x, emo.sizeDelta.x)
                          && textRight >= keyLeftFromRight - 0.5f && phRight >= keyLeftFromRight - 0.5f && g != null && g.sprite != null && g.sprite.name == "r0926_i_mic";
                }
                return ok;
            }, "대화 · 댓글 입력칸: 이모지 단추 바로 왼쪽에 같은 크기 마이크 · 칸 글은 두 단추 앞에서 끝");

            // 동작 — 시험용 칸에 같은 부품을 달아 (대화방은 로그인 · 대화 상대가 있어야 열린다)
            InputField tf = null;
            R0926VoiceKey tk = null;
            GameObject tgo = null;
            Do(() =>
            {
                var cv = Find(Bar)?.GetComponentInParent<Canvas>()?.rootCanvas;
                tgo = new GameObject("VoiceKeyTest0926", typeof(RectTransform), typeof(Image));
                tgo.transform.SetParent(cv != null ? cv.transform : null, false);
                ((RectTransform)tgo.transform).sizeDelta = new Vector2(900, 160);
                var txt = new GameObject("Text", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                txt.transform.SetParent(tgo.transform, false);
                txt.font = ls.EditorInput != null ? ls.EditorInput.textComponent.font : null;
                var phd = new GameObject("Placeholder", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                phd.transform.SetParent(tgo.transform, false);
                phd.font = txt.font; phd.text = "메시지 보내기";
                tf = tgo.AddComponent<InputField>();
                tf.textComponent = txt; tf.placeholder = phd; tf.lineType = InputField.LineType.MultiLineNewline;
                var kgo = new GameObject("VoiceButton0926", typeof(RectTransform), typeof(Image));
                kgo.transform.SetParent(tgo.transform, false);
                var glyph = new GameObject("Glyph", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                glyph.transform.SetParent(kgo.transform, false);
                var ring = new GameObject("Ring", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
                ring.transform.SetParent(kgo.transform, false);
                ring.color = new Color(1, 0.3f, 0.5f, 0f);
                tk = kgo.AddComponent<R0926VoiceKey>();
                tk.EditorWire(tf, glyph, ring);
                tf.text = "안녕하세요";
                tk.EditorTap();
            });
            Sleep(0.3f);
            Check(() => { log.Add($"  누름 → 듣는 중 {tk.EditorVoice} · 받아쓰기 {R0926Voice.Listening}"); return tk.EditorVoice && R0926Voice.Listening && R0926Voice.IsFor(tk); }, "대화 마이크를 누르면 듣는 중");
            Do(() => UnityEngine.Object.FindAnyObjectByType<R0926Voice>()?.OnVoicePartial("오늘 몇 시에 와요"));
            Sleep(0.2f);
            Check(() => { log.Add($"  말하는 중 → 칸 「{tf.text}」"); return tf.text == "안녕하세요 오늘 몇 시에 와요" && tk.EditorVoice; }, "말하는 동안 알아들은 글이 이미 쓴 글 뒤에 바로 붙음");
            Do(() => UnityEngine.Object.FindAnyObjectByType<R0926Voice>()?.OnVoiceFinal("오늘 몇 시에 와요?\n오늘 몇시에 와요"));
            Sleep(0.3f);
            Check(() => { log.Add($"  다 말함 → 칸 「{tf.text}」 · 듣는 중 {tk.EditorVoice}"); return tf.text == "안녕하세요 오늘 몇 시에 와요?" && !tk.EditorVoice && !R0926Voice.Busy; }, "말이 끝나면 첫 후보로 · 마이크는 원래대로 (보내기는 원래 단추로)");
            Do(() => { tf.text = ""; tk.EditorTap(); });
            Sleep(0.3f);
            Check(() => { log.Add($"  빈 칸 → 안내 「{tk.EditorPlaceholder}」"); return tk.EditorVoice && tk.EditorPlaceholder == "듣고 있어요"; }, "빈 칸이면 듣는 동안 안내는 「듣고 있어요」만");
            Do(() => ls.EditorMic());   // 그 사이 검색창 마이크를 누름 — 듣기를 넘겨받는다
            Sleep(0.3f);
            Check(() => { log.Add($"  검색창 마이크가 넘겨받음 → 대화 마이크 {tk.EditorVoice} · 안내 「{tk.EditorPlaceholder}」 · 검색창 {ls.EditorVoice}"); return !tk.EditorVoice && tk.EditorPlaceholder == "메시지 보내기" && ls.EditorVoice && R0926Voice.IsFor(ls); }, "다른 마이크가 듣기를 넘겨받으면 이쪽은 원래대로 (안내 글도)");
            Do(() => R0926Voice.Cancel());
            Sleep(0.3f);
            Do(() => { tf.text = "칸을 눌러 치기"; tk.EditorTap(); });
            Sleep(0.2f);
            Do(() => { tf.ActivateInputField(); tf.Select(); });
            Sleep(0.5f);
            Check(() => { log.Add($"  칸 포커스 {tf.isFocused} → 대화 마이크 {tk.EditorVoice} · 칸 「{tf.text}」"); return !tk.EditorVoice && !R0926Voice.Busy && tf.text == "칸을 눌러 치기"; }, "듣는 중 칸을 눌러 치기 시작하면 그만 (쓴 글은 그대로)");
            Do(() => { tf.DeactivateInputField(); tf.interactable = false; tk.EditorTap(); });
            Sleep(0.2f);
            Check(() => !tk.EditorVoice && !R0926Voice.Busy, "칸이 꺼진 방(공지)에서는 눌러도 안 듣는다");
            Do(() => { if (tgo != null) UnityEngine.Object.Destroy(tgo); });
            Sleep(0.2f);
            Do(() => Find(Bar + "/Clear")?.GetComponent<Button>()?.onClick.Invoke());
            Sleep(0.3f);
            Do(() => Click("ListPanel/DockMirror0926/XButton_List"));
            Sleep(0.6f);
        }
    }
}
