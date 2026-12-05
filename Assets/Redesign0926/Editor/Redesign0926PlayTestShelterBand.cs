using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 11-17 D5 — 애견동반을 켜면 목록 맨 위에 뜨는 보호소 줄: 애견동반 칩(켜짐)처럼 진한 노랑 바탕 · 검정 글자, 오른쪽 방향 · 거리는 보일 만큼 회색.
    /// 11-29 「투명도 넣지 않고」 — 바탕은 알파 1, 물방울 모드 창 스킨(R0926WindowFill)이 옅게 · 글자를 희게 바꾸지 않는다 (그리는 정점 색으로 확인).
    ///  · shelterband : 보호소 세 곳을 앱 안에 바로 넣고(서버는 닫힌 포트 — 운영 서버에 묻지 않음) 애견동반을 켠다 →
    ///    맨 위 보호소 줄 바탕 = 켜진 칩 바탕색 · 이름 = 칩 글자색 · 방향/거리 회색(노랑과 대비 4.5 이상) · 다른 줄은 그대로 /
    ///    누르면 묻는 창 없이 카카오맵 쪽 / 애견동반을 끄면 그 줄을 다시 쓰는 줄이 원래 색으로
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string LongShelter = "아산시 동물복지지원센터 온봉";   // 12-06 대표님 사진 — 두 줄로 내려가며 글자가 잘리던 이름

        private static void PlanShelterBand()
        {
            const string DockList = "Dock0926/List_Button";
            const string ListX = "ListPanel/DockMirror0926/XButton_List";
            var petWas = FilterManager.PetFriendlyFilterState.All;
            FilterManager fm = null;
            Func<RectTransform> topRow = () => { var l = ListRows(); return l.Count > 0 ? (RectTransform)l[0] : null; };
            Func<Transform, Image> bandOf = row => row != null ? row.Find("Band")?.GetComponent<Image>() : null;
            Func<Transform, bool> bandOn = row => { var b = bandOf(row); return b != null && b.gameObject.activeSelf; };
            Func<bool> shelterTop = () =>
            {
                var p = Plm();
                return p != null && p.ShownEntries.Count > 0 && p.ShownEntries[0].kind == PlaceListManager.EntryKind.Shelter && ListRows().Count > 0;
            };
            Func<Color, Color, float, bool> same = (a, b, tol) => Mathf.Abs(a.r - b.r) < tol && Mathf.Abs(a.g - b.g) < tol && Mathf.Abs(a.b - b.b) < tol && Mathf.Abs(a.a - b.a) < tol;
            Func<Color, string> hex = c => "#" + ColorUtility.ToHtmlStringRGBA(c);
            bool dropWas = true;
            // 12-05 「주아」 — 보호소 줄 · 노란(애견동반) 이름만 귀여운 글씨, 크기는 템플릿 × 1.05 · 그 밖은 템플릿 글씨 그대로
            Func<Font> juaFont = () => typeof(R0926PlaceRows).GetField("petFont", NPI)?.GetValue(UnityEngine.Object.FindAnyObjectByType<R0926PlaceRows>(FindObjectsInactive.Include)) as Font;
            Func<Text> tplName = () => (typeof(R0926PlaceRows).GetField("rowTemplate", NPI)?.GetValue(UnityEngine.Object.FindAnyObjectByType<R0926PlaceRows>(FindObjectsInactive.Include)) as GameObject)?.transform.Find("Name")?.GetComponent<Text>();
            Func<float> juaScale = () => (float)(typeof(R0926PlaceRows).GetField("petFontScale", NPI)?.GetValue(UnityEngine.Object.FindAnyObjectByType<R0926PlaceRows>(FindObjectsInactive.Include)) ?? 1f);
            Func<string, bool> juaRule = what =>
            {
                var jua = juaFont();
                var tpl = tplName();
                if (jua == null || tpl == null) { log.Add("  주아 글씨 · 템플릿 없음"); return false; }
                float sc = juaScale();
                int cute = 0, plain = 0, bad = 0;
                var l = ListRows();
                foreach (var r in l)
                {
                    var n = r.Find("Name")?.GetComponent<Text>();
                    if (n == null) continue;
                    bool want = bandOn(r) || same(n.color, R0926PlaceRows.PetName, 0.01f);
                    bool ok = want ? n.font == jua && n.fontSize == Mathf.RoundToInt(tpl.fontSize * sc) && n.resizeTextMaxSize == Mathf.RoundToInt(tpl.resizeTextMaxSize * sc)
                                   : n.font == tpl.font && n.fontSize == tpl.fontSize && n.resizeTextMaxSize == tpl.resizeTextMaxSize && n.resizeTextMinSize == tpl.resizeTextMinSize && Mathf.Approximately(n.lineSpacing, tpl.lineSpacing)
                                     && Mathf.Approximately(n.rectTransform.offsetMin.y, tpl.rectTransform.offsetMin.y) && Mathf.Approximately(n.rectTransform.offsetMax.y, tpl.rectTransform.offsetMax.y);
                    if (want) cute++; else plain++;
                    if (!ok) { bad++; log.Add($"  어긋남: {n.text} · {(n.font != null ? n.font.name : "-")} {n.fontSize} (바탕 {bandOn(r)} · 색 {hex(n.color)})"); }
                }
                log.Add($"  {what}: 주아 {cute}줄 · 보통 {plain}줄 · 어긋남 {bad} (템플릿 {tpl.font.name} {tpl.fontSize} → 주아 {Mathf.RoundToInt(tpl.fontSize * sc)} · 가장 크게 {Mathf.RoundToInt(tpl.resizeTextMaxSize * sc)})");
                return bad == 0 && l.Count > 0;
            };
            // 12-06 — 이름 글자의 실제 잉크(그린 글자 네모) 위 · 아래 끝을 줄 가운데 기준으로 (줄 좌표). 보이는 글자 수 · 실제 크기 · 줄 수도
            Func<Transform, (float top, float bot, float mid, float dot, int vis, int len, int size, int lines, string text)> inkOf = row =>
            {
                var n = row != null ? row.Find("Name")?.GetComponent<Text>() : null;
                var m = n != null ? n.canvasRenderer.GetMesh() : null;
                if (m == null) return (0, 0, 0, 0, 0, 0, 0, 0, "-");
                var vs = new List<Vector3>(); m.GetVertices(vs);
                var cs = new List<Color32>(); m.GetColors(cs);
                var rr = ((RectTransform)row).rect;
                float top = float.MinValue, bot = float.MaxValue;
                for (int i = 0; i < vs.Count; i++)
                {
                    if (i < cs.Count && cs[i].a == 0) continue;
                    float y = row.InverseTransformPoint(n.transform.TransformPoint(vs[i])).y - rr.center.y;
                    top = Mathf.Max(top, y); bot = Mathf.Min(bot, y);
                }
                var dot = row.Find("Dot") as RectTransform;
                float dy = dot != null ? row.InverseTransformPoint(dot.TransformPoint(dot.rect.center)).y - rr.center.y : 0f;
                var g = n.cachedTextGenerator;
                int len = n.text.Replace(" ", "").Replace("\n", "").Length;
                int vis = 0;
                for (int i = 0; i < Mathf.Min(g.characterCountVisible, n.text.Length); i++) if (n.text[i] != ' ' && n.text[i] != '\n') vis++;
                return (top, bot, (top + bot) / 2f, dy, vis, len, g.fontSizeUsedForBestFit, g.lineCount, n.text);
            };
            Func<Transform, (float top, float bot)> bandBox = row =>
            {
                var b = bandOf(row);
                if (b == null) return (0, 0);
                var rr = ((RectTransform)row).rect;
                var br = b.rectTransform;
                float t = row.InverseTransformPoint(br.TransformPoint(new Vector3(0, br.rect.yMax))).y - rr.center.y;
                float o = row.InverseTransformPoint(br.TransformPoint(new Vector3(0, br.rect.yMin))).y - rr.center.y;
                return (t, o);
            };
            // 주아가 아닌 한글 이름 줄 (기준) — 앱 글씨 잉크 가운데와 왼쪽 그림 가운데의 차이
            Func<Transform> plainRow = () =>
            {
                var jua = juaFont();
                foreach (var r in ListRows())
                {
                    var n = r.Find("Name")?.GetComponent<Text>();
                    if (n != null && n.font != jua && !bandOn(r) && n.text.Any(ch => ch >= 0xAC00 && ch <= 0xD7A3) && inkOf(r).lines == 1) return r;
                }
                return null;
            };
            Func<string, Transform, string> inkLog = (what, r) =>
            {
                var k = inkOf(r);
                (float top, float bot) b = bandOn(r) ? bandBox(r) : (0f, 0f);
                return $"  {what}: 「{k.text}」 크기 {k.size} · {k.lines}줄 · 보이는 글자 {k.vis}/{k.len} · 잉크 {k.top:F0}~{k.bot:F0} (가운데 {k.mid:F1}) · 그림 가운데 {k.dot:F1} · 차이 {k.mid - k.dot:F1}"
                       + (bandOn(r) ? $" · 노란 바탕 {b.top:F0}~{b.bot:F0} (위 여유 {b.top - k.top:F0} · 아래 여유 {k.bot - b.bot:F0})" : "");
            };
            // 실제로 그리는 정점 색 (창 스킨 · 메시 효과를 거친 뒤) — 다르면 처음 다른 색
            Func<Graphic, List<Color32>> drawn = gr =>
            {
                var m = gr != null ? gr.canvasRenderer.GetMesh() : null;
                var l = new List<Color32>();
                if (m != null) m.GetColors(l);
                return l;
            };
            // 두 색의 명암 대비 (WCAG) — 바탕(불투명도 a)은 어두운 목록 칸 위에 얹힌 색으로
            Func<Color, Color, float> contrast = (fg, bg) =>
            {
                Func<float, float> lin = v => v <= 0.03928f ? v / 12.92f : Mathf.Pow((v + 0.055f) / 1.055f, 2.4f);
                Func<Color, float> lum = c => 0.2126f * lin(c.r) + 0.7152f * lin(c.g) + 0.0722f * lin(c.b);
                float a = lum(fg), b = lum(bg);
                return (Mathf.Max(a, b) + 0.05f) / (Mathf.Min(a, b) + 0.05f);
            };
            Func<string> rowsLog = () =>
            {
                var p = Plm();
                var l = ListRows();
                var s = new List<string>();
                for (int i = 0; i < l.Count && i < 4; i++)
                {
                    var name = l[i].Find("Name")?.GetComponent<Text>();
                    var dist = l[i].Find("Dist")?.GetComponent<Text>();
                    string kind = p != null && i < p.ShownEntries.Count ? p.ShownEntries[i].kind.ToString() : "?";
                    s.Add($"{i + 1}:{kind} 바탕 {(bandOn(l[i]) ? hex(bandOf(l[i]).color) : "-")} 이름 {(name != null ? hex(name.color) : "-")} 거리 {(dist != null ? hex(dist.color) : "-")}");
                }
                return string.Join(" | ", s);
            };

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Wait(() => DataManager.Instance != null && DataManager.Instance.GetSpawnedObjects().Count > 0, 40f, "주변 장소가 AR 에 뜸");
            Sleep(1.5f);
            Do(() =>
            {
                // 물방울 모드(기본)에서 본다 — 창 스킨이 상자를 옅게 만드는 모드
                dropWas = R0926MenuStyle.Droplet;
                R0926MenuStyle.Droplet = true;
                fm = UnityEngine.Object.FindAnyObjectByType<FilterManager>();
                petWas = fm != null ? fm.PetState : FilterManager.PetFriendlyFilterState.All;
                // 보호소는 운영 서버에 묻지 않는다 — 닫힌 포트로 돌리고(받기 실패 → 넣은 목록 그대로) 가까운 세 곳을 앱 안에 바로 넣는다
                R0926Nearby.EditorBase = "http://127.0.0.1:9";
                R0926Nearby.EditorOpened = new List<string>();
                double la = VirtualLocation.Instance.Latitude, lo = VirtualLocation.Instance.Longitude;
                R0926Nearby.Shelters.Clear();
                for (int i = 0; i < 3; i++)
                    R0926Nearby.Shelters.Add(new R0926Nearby.Shelter
                    {
                        id = "sb_" + i, name = LongShelter, addr = "", tel = "",
                        url = "https://place.map.kakao.com/sb_" + i, lat = la + 0.004 * (i + 1), lon = lo + 0.003 * (i + 1), dist = 500 * (i + 1),
                    });
                if (fm != null && fm.PetState != FilterManager.PetFriendlyFilterState.OnlyPetFriendly) ClickToggle("PetFriendlyToggle");
            });
            Sleep(0.4f);
            Do(() => Click(DockList));
            Sleep(1.2f);
            Do(() => Plm()?.UpdateUI());
            Wait(() => shelterTop() && bandOn(topRow()), 10f, "애견동반 → 맨 위 보호소 줄");
            Sleep(0.6f);
            Do(() => log.Add("  " + rowsLog()));
            Shot("shelterband_top");

            Check(() => shelterTop() && bandOn(topRow()), "애견동반을 켜면 맨 위 보호소 줄에 바탕 (11-16 D5)");
            Check(() =>
            {
                var chip = Chip("PetFriendlyToggle");
                var cb = chip != null ? chip.GetComponent<Image>() : null;
                var b = bandOf(topRow());
                log.Add($"  칩 바탕 {(cb != null ? hex(cb.color) : "-")} · 줄 바탕 {(b != null ? hex(b.color) : "-")}");
                return cb != null && b != null && same(new Color(cb.color.r, cb.color.g, cb.color.b, 1f), b.color, 0.01f);
            }, "보호소 줄 바탕 = 애견동반 칩과 같은 진한 노랑 · 투명도 없음 (11-29)");
            Check(() =>
            {
                var b = bandOf(topRow());
                var vs = drawn(b);
                Color32 want = R0926PlaceRows.PetName;
                int odd = vs.FindIndex(c => Mathf.Abs(c.r - want.r) > 1 || Mathf.Abs(c.g - want.g) > 1 || Mathf.Abs(c.b - want.b) > 1 || c.a < 254);
                log.Add($"  그리는 바탕 정점 {vs.Count}개 · {(odd < 0 ? "모두 " + hex(want) : odd + "번째 " + hex(vs[odd]))} · 창 스킨 {(b != null && b.GetComponent<R0926WindowFill>() != null ? "붙음" : "안 붙음")}");
                return b != null && vs.Count > 0 && odd < 0 && b.GetComponent<R0926WindowFill>() == null;
            }, "물방울 모드에서도 실제로 그리는 바탕이 진한 노랑 그대로 (창 스킨이 옅게 하지 않음)");
            Check(() =>
            {
                var name = topRow()?.Find("Name")?.GetComponent<Text>();
                var vs = drawn(name);
                int light = vs.FindIndex(c => c.a > 0 && Mathf.Max(c.r, Mathf.Max(c.g, c.b)) > 60);
                log.Add($"  그리는 이름 정점 {vs.Count}개 · {(light < 0 ? "모두 어두움" : light + "번째 " + hex(vs[light]))}");
                return vs.Count > 0 && light < 0;
            }, "실제로 그리는 보호소 이름도 검정 그대로 (창 스킨이 희게 바꾸지 않음)");
            Check(() =>
            {
                var chipLabel = Chip("PetFriendlyToggle")?.Find("Label")?.GetComponent<Text>();
                var name = topRow()?.Find("Name")?.GetComponent<Text>();
                log.Add($"  칩 글자 {(chipLabel != null ? hex(chipLabel.color) : "-")} · 줄 이름 {(name != null ? hex(name.color) : "-")}");
                return chipLabel != null && name != null && same(chipLabel.color, name.color, 0.01f) && name.color.r < 0.2f;
            }, "보호소 이름 = 칩 글자색 (검정)");
            Check(() => juaRule("애견동반 켬") && topRow()?.Find("Name")?.GetComponent<Text>()?.font == juaFont(),
                "보호소 줄 이름 · 노란 애견동반 이름은 귀여운 「주아」 (크기 petFontScale 배) · 그 밖은 원래 글씨 (12-05 대표님 「봤어. '주아' 로 해」)");
            // 12-06 대표님 「글 길게 나오면 2줄로 … 글자 잘리지 않고 다 보이도록」 · 「주아체 자체가 살짝 위로 … 살짝 키우고 아래로 조금 내리면」
            Do(() => { log.Add(inkLog("기준(앱 글씨)", plainRow())); log.Add(inkLog("긴 보호소 이름", topRow())); });
            Shot("shelterband_long");
            Check(() =>
            {
                var r = topRow();
                var k = inkOf(r);
                var b = bandBox(r);
                return k.lines == 2 && k.vis == k.len && k.top <= b.top && k.bot >= b.bot;
            }, "긴 보호소 이름 — 두 줄로 다 보이고(잘린 글자 없음) 글자 네모(잉크보다 위아래 조금 큼)까지 노란 바탕 안에");
            Check(() =>
            {
                var a = inkOf(topRow());
                var tpl = tplName();
                return tpl != null && a.size >= 38;
            }, "두 줄 주아 이름도 38 이상 (줄여서 넣되 잘리지 않게)");
            // 짧은 이름 — 한 줄 주아가 왼쪽 그림과 같은 높이 (앱 글씨 줄과 같은 차이)
            Do(() =>
            {
                for (int i = 0; i < R0926Nearby.Shelters.Count; i++) R0926Nearby.Shelters[i].name = "시험 유기동물 보호소 " + (i + 1);
                Plm()?.UpdateUI();
            });
            Sleep(0.8f);
            Do(() => log.Add(inkLog("짧은 보호소 이름", topRow())));
            Shot("shelterband_short");
            Check(() =>
            {
                var k = inkOf(topRow());
                return k.lines == 1 && k.vis == k.len && Mathf.Abs(k.mid - k.dot) <= 3f;
            }, "한 줄 주아 이름 — 글자 가운데가 왼쪽 그림 가운데와 같은 높이 (차이 3 이하)");
            Check(() =>
            {
                var dist = topRow()?.Find("Dist")?.GetComponent<Text>();
                var b = bandOf(topRow());
                if (dist == null || b == null) return false;
                float k = contrast(dist.color, b.color), kName = contrast(R0926FilterChip.InkOnWhite, b.color);
                bool gray = Mathf.Abs(dist.color.r - dist.color.g) < 0.02f && Mathf.Abs(dist.color.g - dist.color.b) < 0.02f;
                log.Add($"  방향·거리 {hex(dist.color)} · 노랑과 대비 {k:F1} (이름 {kName:F1}) · 글: {dist.text}");
                return gray && k >= 4.5f && k < kName && dist.color.r > 0.2f;
            }, "방향 · 거리는 회색 — 노랑 위에서 보이되(대비 4.5 이상) 이름보다 옅게");
            Check(() =>
            {
                var l = ListRows();
                var tplDist = l.Count > 1 ? l[1].Find("Dist")?.GetComponent<Text>() : null;
                for (int i = 1; i < l.Count; i++)
                {
                    if (bandOn(l[i])) return false;
                    var d = l[i].Find("Dist")?.GetComponent<Text>();
                    if (d == null || tplDist == null || !same(d.color, tplDist.color, 0.01f)) return false;
                }
                return l.Count > 1 && !same(tplDist.color, new Color32(0x55, 0x55, 0x55, 0xFF), 0.02f);
            }, "다른 줄은 바탕 없이 원래 색 그대로");
            Check(() =>
            {
                var b = bandOf(topRow());
                if (b == null || b.sprite == null || b.raycastTarget) return false;
                // 앞에는 꺼 둔 네온 강조 줄만 (네온은 바탕 줄에서 켜지지 않는다)
                for (int i = 0; i < b.transform.GetSiblingIndex(); i++)
                {
                    var s = b.transform.parent.GetChild(i);
                    if (s.name != "Neon" || s.gameObject.activeSelf) return false;
                }
                var fl = b.transform.parent.Find("Flash");
                return fl != null && fl.GetSiblingIndex() > b.transform.GetSiblingIndex();
            }, "바탕은 줄 맨 뒤 (분홍 누름 바탕 · 글자 · 사진 아래) · 누름은 줄이 받음");

            // 누르면 묻는 창 없이 카카오맵 쪽 (보호소는 길안내 줄이 아니다 — D4 묻는 창과 겹치지 않음)
            Do(() => { R0926Nearby.EditorOpened.Clear(); ListRows()[0].GetComponent<Button>().onClick.Invoke(); });
            Sleep(0.5f);
            Check(() => !Active("GuideAsk0926") && R0926Nearby.EditorOpened.Count == 1 && R0926Nearby.EditorOpened[0].StartsWith("https://place.map.kakao.com/sb_"),
                "보호소 줄을 누르면 묻는 창 없이 카카오맵 장소 쪽");

            // 애견동반을 끄면 보호소 줄이 빠지고, 그 줄을 다시 쓰는 장소 줄은 원래 색
            Do(() => ClickToggle("PetFriendlyToggle"));
            Sleep(0.4f);
            Do(() => Plm()?.UpdateUI());
            Wait(() => { var p = Plm(); return p != null && !p.ShownEntries.Any(e => e.kind == PlaceListManager.EntryKind.Shelter) && ListRows().Count > 0; }, 6f, "애견동반 끔 → 보호소 줄 없음");
            Sleep(0.6f);
            Do(() => log.Add("  끈 뒤: " + rowsLog()));
            Check(() =>
            {
                var l = ListRows();
                var tpl = new Color(0, 0, 0, 0);
                foreach (var r in l)
                {
                    if (bandOn(r)) return false;
                    var d = r.Find("Dist")?.GetComponent<Text>();
                    if (d == null) return false;
                    if (tpl.a == 0f) tpl = d.color;
                    else if (!same(d.color, tpl, 0.01f)) return false;
                    var n = r.Find("Name")?.GetComponent<Text>();
                    if (n == null || same(n.color, R0926FilterChip.InkOnWhite, 0.02f)) return false;
                }
                return l.Count > 0;
            }, "애견동반을 끄면 맨 윗줄도 바탕 없이 원래 이름 · 거리 색 (줄을 다시 써도 남지 않음)");
            Check(() => juaRule("애견동반 끔"), "애견동반을 끄면 — 노란 이름만 「주아」 · 보호소였던 줄을 다시 쓴 장소 줄은 원래 글씨로 돌아옴");
            Do(() =>
            {
                log.Add(inkLog("기준(앱 글씨)", plainRow()));
                var jua = juaFont();
                var pet = ListRows().FirstOrDefault(r => r.Find("Name")?.GetComponent<Text>()?.font == jua && inkOf(r).lines == 1);
                if (pet != null) log.Add(inkLog("노란 애견동반(주아)", pet));
            });
            Check(() =>
            {
                var p = plainRow();
                var jua = juaFont();
                var pet = ListRows().FirstOrDefault(r => r.Find("Name")?.GetComponent<Text>()?.font == jua && inkOf(r).lines == 1);
                if (p == null || pet == null) return p != null;
                var q = inkOf(p); var k = inkOf(pet);
                return Mathf.Abs((k.mid - k.dot) - (q.mid - q.dot)) <= 3f;
            }, "노란 애견동반(주아) 줄도 앱 글씨 줄처럼 왼쪽 그림과 같은 높이 (차이 3 이하)");
            Shot("shelterband_mixed");
            Shot("shelterband_off");

            // 되돌리기 — 애견동반 · 넣은 보호소 · 서버 주소 · 목록
            Do(() =>
            {
                if (fm != null && fm.PetState != petWas) ClickToggle("PetFriendlyToggle");
                R0926MenuStyle.Droplet = dropWas;
                R0926Nearby.EditorForget();
                R0926Nearby.EditorBase = null;
                R0926Nearby.EditorOpened = null;
                if (Active("ListPanel")) Click(ListX + "/ClosePx0926");
            });
            Sleep(0.8f);
            Check(() => fm == null || fm.PetState == petWas, "되돌림: 애견동반 처음 상태");
        }
    }
}
