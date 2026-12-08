using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-04 지도 개선 1차 (fmappick) — 대표님 「어 좋은데? 다 해」 (우팡_지도개선_제안_1204.html 의 1 · 2 · 3 + 함께 정리할 것)
        //  · 위치 안내 문구 — 다섯 언어 모두 「약 1km」 없이 (실제는 마지막으로 앱을 쓴 자리)
        //  · 묶음 핀(+N) — 누르면 그 자리로 확대해 펼친다 · 끝까지 확대해도 한자리면 「여기 모인 친구 n명」 고르는 창(최근 순) → 줄을 누르면 그 친구
        //  · 설정 › 사용자 오브젝트 유효시간 — 지도도 목록 · AR 과 같은 칸 (1시간 · 6시간 · 24시간 · 일주일)
        //  · 정리 — 끌기만 할 땐 묶음을 다시 세지 않는다 · 사진 한 장은 그 친구 줄 · 핀에만 · 받아 둔 사진 비우기
        //  서버 대신 R0926FriendsMap.EditorTake 로 친구 자리를 넣는다 (운영 서버에 묻지 않는다 · 프로필은 닫힌 주소로). 끝나면 유효시간 설정을 되돌린다
        private static bool fpRun;
        private static int fpWindowWas = -1;
        private const string FpPhoto = "http://127.0.0.1:9/fp_a.png";

        private static void FpFinish()
        {
            if (!fpRun) return;
            fpRun = false;
            if (fpWindowWas >= 0) R0926PeopleSettings.Window = fpWindowWas;
            fpWindowWas = -1;
            ProfileManager.EditorBase = null;
            AppLanguage.EditorOverride = null;
        }

        private static void PlanFmapPick()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            const System.Reflection.BindingFlags SF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var T = typeof(R0926FriendsMap);
            R0926FriendsMap map = null;
            double zoomBefore = 0;
            object membersBefore = null;
            GameObject rowBBefore = null;
            Texture2D fakePhoto = null;
            const double CLat = 36.4, CLon = 128.0;   // 서울 · 수원 · 부산이 한 화면에

            string N(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
            string Fr(string id, double lat, double lon, int ago, string avatar = "") =>
                "{\"user_id\":\"" + id + "\",\"username\":\"" + id + "\",\"avatar_url\":\"" + avatar + "\",\"visibility_mode\":\"friends\",\"lat\":" + N(lat) + ",\"lon\":" + N(lon)
                + ",\"ago\":" + ago + ",\"precise\":true}";
            string Resp(params string[] fr) => "{\"status\":\"ok\",\"sharing\":true,\"mutual\":9,\"friends\":[" + string.Join(",", fr) + "]}";
            // 서울시청 한자리(약 1m 안)에 넷 · 수원 하나 · 부산 하나
            string all = Resp(
                Fr("fp_a", 37.5665, 126.9780, 60, FpPhoto),     // 1분 전
                Fr("fp_b", 37.56651, 126.97801, 1200),          // 20분 전
                Fr("fp_c", 37.56650, 126.97799, 7200),          // 2시간 전
                Fr("fp_f", 37.56649, 126.97800, 400000),        // 4일 전
                Fr("fp_d", 37.2636, 127.0286, 300),             // 수원 · 5분 전
                Fr("fp_e", 35.1796, 129.0756, 30000));          // 부산 · 8시간 전
            string onlyOld = Resp(Fr("fp_f", 37.56649, 126.97800, 400000));

            Func<Transform, bool> on = t => t != null && t.gameObject.activeInHierarchy;
            Func<RectTransform> pins = () => T.GetField("pinLayer", F)?.GetValue(map) as RectTransform;
            Func<string, Transform> pinOn = id =>
            {
                var layer = pins();
                if (layer == null) return null;
                foreach (Transform c in layer) if (c.name == "Pin_" + id && c.gameObject.activeSelf) return c;
                return null;
            };
            Func<Transform, string> more = t =>
            {
                var m = t != null ? t.Find("More") : null;
                return m != null && m.gameObject.activeSelf ? m.GetComponentInChildren<Text>(true)?.text ?? "?" : "";
            };
            Func<string> pinsText = () =>
            {
                var l = new List<string>();
                var layer = pins();
                if (layer != null) foreach (Transform c in layer) if (c.gameObject.activeSelf && c.name.StartsWith("Pin_")) l.Add(c.name.Substring(4) + more(c));
                return string.Join(" ", l);
            };
            Func<string, Transform> row = id => (T.GetField("listContent", F)?.GetValue(map) as RectTransform)?.Find("Friend_" + id);
            Func<string> rowsText = () =>
            {
                var l = new List<string>();
                var lc = T.GetField("listContent", F)?.GetValue(map) as RectTransform;
                if (lc != null) foreach (Transform c in lc) if (c.gameObject.activeSelf && c.name.StartsWith("Friend_")) l.Add(c.name.Substring(7));
                return string.Join(" ", l);
            };
            Func<Transform> pick = () => map != null ? map.transform.Find("ClusterPick0926") : null;
            Func<List<string>> pickIds = () =>
            {
                var l = new List<string>();
                var lst = pick()?.Find("List");
                if (lst != null) foreach (Transform c in lst) if (c.gameObject.activeSelf) l.Add(c.name);
                return l;
            };
            Func<string, string> txt = field => (T.GetField(field, F)?.GetValue(map) as Text)?.text ?? "";
            Func<int> visible = () => ((System.Collections.IList)T.GetField("friends", F).GetValue(map)).Count;
            Action refresh = () => T.GetMethod("Refresh", F).Invoke(map, null);
            Func<object> firstMembers = () =>
            {
                var list = (System.Collections.IList)T.GetField("groupCache", F).GetValue(map);
                if (list == null || list.Count == 0) return null;
                var item = list[0];
                return item.GetType().GetField("Item2").GetValue(item);
            };
            Action<string> tapPin = id =>
            {
                var b = pinOn(id)?.GetComponent<Button>();
                if (b == null) { log.Add("  누를 핀 없음 " + id); return; }
                b.onClick.Invoke();
            };
            Func<bool> pickShown = () => pick() != null && pick().gameObject.activeSelf;

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Do(() =>
            {
                fpRun = true;
                fpWindowWas = R0926PeopleSettings.Window;
                R0926PeopleSettings.Window = 3;
                ProfileManager.EditorBase = "http://127.0.0.1:9";   // 닫힌 자리 — 시험 아이디로 운영 서버에 프로필을 묻지 않는다
            });
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(1.0f);
            Do(() => Modes()?.Show(1));
            Sleep(1.0f);
            Do(() =>
            {
                map = UnityEngine.Object.FindAnyObjectByType<R0926FriendsMap>(FindObjectsInactive.Include);
                if (map == null) { log.Add("  지도 없음"); return; }
                map.EditorTake(all);
                map.EditorView(20, CLat, CLon);
            });
            Sleep(0.6f);

            // ── 1) 위치 안내 문구 — 다섯 언어 ──
            Check(() =>
            {
                var bad = new List<string>();
                bool koOk = false;
                foreach (var lang in new[] { "ko", "en", "ja", "zh", "es" })
                {
                    AppLanguage.EditorOverride = lang;
                    T.GetField("loggedIn", F).SetValue(map, false);
                    refresh();
                    string login = txt("consentBody");
                    T.GetField("loggedIn", F).SetValue(map, true);
                    refresh();
                    string body = txt("consentBody"), share = txt("shareText");
                    log.Add($"  {lang}: 안내 「{body}」 · 로그인 전 「{login}」 · 공유 줄 「{share}」");
                    string joined = body + "|" + login + "|" + share;
                    if (joined.Contains("1km") || joined.Contains("1 km") || joined.Contains("1公里") || joined.Contains("대략") || joined.Contains("roughly") || joined.Contains("おおよそ")
                        || joined.Contains("大致") || body.Length < 10 || login.Length < 10 || share.Length < 3) bad.Add(lang);
                    if (lang == "ko") koOk = body == "맞팔로우한 친구끼리 마지막으로 앱을 쓴 자리를 서로 볼 수 있어요. 내 위치를 켜야 친구 위치도 보여요." && share == "내 위치 공유 중"
                        && login == "로그인하면 맞팔로우한 친구끼리 위치를 서로 볼 수 있어요.";
                }
                AppLanguage.EditorOverride = null;
                refresh();
                if (bad.Count > 0) log.Add("  고칠 언어: " + string.Join(", ", bad));
                return bad.Count == 0 && koOk;
            }, "위치 안내 문구 — 다섯 언어 모두 「약 1km」 · 「대략」 없이 마지막으로 앱을 쓴 자리 (동의 카드 · 로그인 전 안내 · 내 위치 공유 줄)");

            // ── 2) 유효시간 일주일 — 다 보이고 서울 다섯은 묶음 하나 ──
            Check(() =>
            {
                string chip = txt("chipText");
                log.Add($"  보이는 친구 {visible()} · 칩 「{chip}」 · 핀 {pinsText()} · 줄 {rowsText()} · 배율 {map.EditorZoom:0.#} (끝 {map.EditorMaxZoom:0.#})");
                return visible() == 6 && more(pinOn("fp_a")) == "+4" && pinOn("fp_e") != null && more(pinOn("fp_e")) == "" && chip.Contains("6");
            }, "유효시간 일주일 — 친구 여섯 다 · 서울 · 수원 다섯은 핀 하나(가장 최근 fp_a · +4) · 부산 fp_e 따로");

            // ── 3) 끌기만 할 땐 묶음을 다시 세지 않는다 · 확대가 바뀌면 다시 ──
            Do(() =>
            {
                membersBefore = firstMembers();
                map.OnDrag(new PointerEventData(EventSystem.current) { delta = new Vector2(40f, -25f) });
            });
            Check(() =>
            {
                bool same = membersBefore != null && ReferenceEquals(firstMembers(), membersBefore);
                log.Add($"  끈 뒤 묶음 {(same ? "그대로" : "다시 셈")} · 핀 {pinsText()}");
                return same && more(pinOn("fp_a")) == "+4";
            }, "지도를 끌기만 하면 친구 묶음을 다시 세지 않는다 (같은 묶음 그대로 · 핀도 그대로)");
            Do(() => map.EditorView(24, CLat, CLon));
            Check(() =>
            {
                bool again = firstMembers() != null && !ReferenceEquals(firstMembers(), membersBefore);
                log.Add($"  확대 뒤 묶음 {(again ? "다시 셈" : "그대로")}");
                return again;
            }, "확대가 바뀌면 묶음을 다시 센다");
            Do(() => map.EditorView(20, CLat, CLon));
            Sleep(0.3f);

            // ── 4) 묶음 핀 → 그 자리로 확대해 펼친다 ──
            Do(() => { zoomBefore = map.EditorZoom; tapPin("fp_a"); });
            Wait(() => !map.EditorAnimating, 3f, "확대 끝");
            Sleep(0.3f);
            Shot("fmappick_spread");
            Check(() =>
            {
                log.Add($"  누른 뒤 배율 {zoomBefore:0.#} → {map.EditorZoom:0.#} (끝 {map.EditorMaxZoom:0.#}) · 핀 {pinsText()} · 고르는 창 {(pickShown() ? "열림" : "닫힘")}");
                return map.EditorZoom > zoomBefore * 2.5 && !pickShown() && pinOn("fp_d") != null && more(pinOn("fp_d")) == "" && more(pinOn("fp_a")) == "+3";
            }, "묶음 핀(+4)을 누르면 그 자리로 확대해 펼친다 — 수원 fp_d 가 따로 나오고 서울 한자리 넷은 +3 (프로필은 열지 않는다)");

            // ── 5) 끝까지 확대해도 한자리 → 고르는 창 ──
            Do(() => tapPin("fp_a"));
            Sleep(0.4f);
            Shot("fmappick_pick");
            Check(() =>
            {
                var ids = pickIds();
                string title = pick()?.Find("Head/Title")?.GetComponent<Text>()?.text ?? "";
                var subs = new List<string>();
                foreach (var id in ids) subs.Add(pick().Find("List/" + id + "/Sub")?.GetComponent<Text>()?.text ?? "");
                var prt = pick() as RectTransform;
                float h = prt != null ? prt.rect.height : -1f, vh = ((RectTransform)map.transform).rect.height;
                log.Add($"  고르는 창 {(pickShown() ? "열림" : "닫힘")} · 제목 「{title}」 · 줄 {string.Join(" ", ids)} · {string.Join(" / ", subs)} · 높이 {h:0} (지도 {vh:0}) · 배율 {map.EditorZoom:0.#}");
                return pickShown() && title == "여기 모인 친구 4명" && string.Join(",", ids) == "Pick_fp_a,Pick_fp_b,Pick_fp_c,Pick_fp_f" && h > 600f && h < vh;
            }, "한자리(약 1m 안)에 모인 넷 — 더 확대하지 않고 「여기 모인 친구 4명」 고르는 창 · 최근 순(fp_a · fp_b · fp_c · fp_f) · 지도 안에 다 들어간다");
            Do(() => pick()?.Find("Head/Close")?.GetComponent<Button>()?.onClick.Invoke());
            Check(() => !pickShown() && pickIds().Count == 0, "× 를 누르면 고르는 창이 닫힌다");
            Do(() => tapPin("fp_a"));
            Sleep(0.2f);
            Do(() =>
            {
                var e = new PointerEventData(EventSystem.current) { pointerCurrentRaycast = new RaycastResult { gameObject = map.gameObject }, pointerId = 7 };
                map.OnPointerDown(e);
                map.OnPointerUp(e);
            });
            Check(() => !pickShown(), "지도 바탕을 누르면 고르는 창이 닫힌다");

            // ── 6) 설정 › 사용자 오브젝트 유효시간 ──
            Do(() => R0926PeopleSettings.Window = 0);
            Sleep(0.2f);
            Check(() =>
            {
                log.Add($"  1시간: 보이는 친구 {visible()} · 칩 「{txt("chipText")}」 · 핀 {pinsText()} · 줄 {rowsText()}");
                return visible() == 3 && rowsText() == "fp_a fp_d fp_b" && more(pinOn("fp_a")) == "+1" && pinOn("fp_d") != null;
            }, "유효시간 1시간 — 1시간 안에 앱을 쓴 셋만 (fp_a 1분 · fp_d 5분 · fp_b 20분) · 핀도 줄도 · 한자리 묶음은 +1");
            Do(() => R0926PeopleSettings.Window = 1);
            Sleep(0.2f);
            Check(() => { log.Add($"  6시간: {visible()} · 줄 {rowsText()}"); return visible() == 4 && rowsText() == "fp_a fp_d fp_b fp_c"; }, "유효시간 6시간 — 2시간 전 fp_c 까지 넷");
            Do(() => R0926PeopleSettings.Window = 2);
            Sleep(0.2f);
            Check(() => { log.Add($"  24시간: {visible()} · 줄 {rowsText()}"); return visible() == 5 && rowsText() == "fp_a fp_d fp_b fp_c fp_e"; }, "유효시간 24시간 — 8시간 전 부산 fp_e 까지 다섯");
            Do(() => R0926PeopleSettings.Window = 3);
            Sleep(0.2f);
            Check(() => { log.Add($"  일주일: {visible()} · 줄 {rowsText()}"); return visible() == 6 && rowsText() == "fp_a fp_d fp_b fp_c fp_e fp_f"; }, "유효시간 일주일 — 4일 전 fp_f 까지 여섯");
            Do(() => { R0926PeopleSettings.Window = 0; map.EditorTake(onlyOld); });
            Sleep(0.2f);
            Check(() =>
            {
                var hint = T.GetField("listHint", F)?.GetValue(map) as Text;
                log.Add($"  다 걸러짐: 보이는 친구 {visible()} · 안내 「{hint?.text}」 {(on(hint?.transform) ? "보임" : "숨김")}");
                return visible() == 0 && on(hint?.transform) && hint.text == "설정한 유효시간 안에 앱을 쓴 친구가 없어요.";
            }, "유효시간에 다 걸러지면 목록 안내가 「설정한 유효시간 안에 앱을 쓴 친구가 없어요.」 (친구가 없다고 하지 않는다)");
            Do(() => { R0926PeopleSettings.Window = 3; map.EditorTake(all); map.EditorView(20, CLat, CLon); });
            Sleep(0.3f);

            // ── 7) 정리 — 사진 한 장 · 받아 둔 사진 ──
            Do(() =>
            {
                rowBBefore = row("fp_b")?.gameObject;
                fakePhoto = new Texture2D(2, 2);
                T.GetMethod("ApplyPhoto", F).Invoke(map, new object[] { FpPhoto, fakePhoto });
            });
            Check(() =>
            {
                var rp = row("fp_a")?.Find("Avatar/Face/Photo")?.GetComponent<RawImage>();
                var pp = pinOn("fp_a")?.Find("Avatar/Face/Photo")?.GetComponent<RawImage>();
                var other = row("fp_b")?.Find("Avatar/Face/Photo")?.GetComponent<RawImage>();
                bool sameRow = rowBBefore != null && row("fp_b")?.gameObject == rowBBefore;
                log.Add($"  사진: 줄 {(rp != null && rp.enabled && rp.texture == fakePhoto ? "들어감" : "없음")} · 핀 {(pp != null && pp.enabled && pp.texture == fakePhoto ? "들어감" : "없음")} · 다른 친구 줄 {(other != null && other.texture == fakePhoto ? "잘못 들어감" : "그대로")} · 목록 {(sameRow ? "그대로" : "다시 그림")}");
                return rp != null && rp.enabled && rp.texture == fakePhoto && pp != null && pp.enabled && pp.texture == fakePhoto && other != null && other.texture != fakePhoto && sameRow;
            }, "친구 사진 한 장이 오면 그 친구의 줄 · 핀에만 넣는다 (목록을 통째로 다시 그리지 않는다)");
            Check(() =>
            {
                var cache = (System.Collections.IDictionary)T.GetField("avatarCache", SF).GetValue(null);
                bool hadMine = cache.Contains(FpPhoto);
                for (int i = 0; i < 170; i++) cache["fp_test_old_" + i] = null;
                T.GetMethod("TrimAvatars", F).Invoke(map, null);
                int left = 0;
                foreach (var k in cache.Keys) if (((string)k).StartsWith("fp_test_old_")) left++;
                log.Add($"  받아 둔 사진 {cache.Count}장 · 지난 사진 남은 것 {left} · 지금 친구 사진 {(cache.Contains(FpPhoto) ? "남음" : (hadMine ? "지워짐" : "처음부터 없음"))}");
                return left == 0 && (!hadMine || cache.Contains(FpPhoto));
            }, "받아 둔 친구 사진이 넉넉히 쌓이면 지금 친구 것만 남기고 비운다");

            // ── 8) 고르는 창의 줄 → 그 친구 ──
            Do(() => tapPin("fp_a"));
            Wait(() => !map.EditorAnimating, 3f, "확대 끝");
            Sleep(0.2f);
            Do(() => tapPin("fp_a"));
            Sleep(0.3f);
            Check(() => pickShown() && pickIds().Count == 4, "다시 펼친 뒤 한자리 넷을 누르면 고르는 창");
            Do(() => pick()?.Find("List/Pick_fp_c")?.GetComponent<Button>()?.onClick.Invoke());
            Sleep(0.3f);
            Check(() =>
            {
                string sel = T.GetField("selectedId", F)?.GetValue(map) as string;
                bool rowSel = row("fp_c")?.Find("Sel")?.gameObject.activeSelf == true;
                var ask = UnityEngine.Object.FindAnyObjectByType<R0926GuideAsk>(FindObjectsInactive.Include);
                bool asked = ask != null && ask.Showing;
                log.Add($"  고른 친구 {sel} · 줄 표시 {(rowSel ? "켜짐" : "꺼짐")} · 고르는 창 {(pickShown() ? "열림" : "닫힘")} · 길안내 묻기 {(asked ? "뜸" : "없음")} · 열린 창 {OpenPanels()}");
                if (asked) ask.No();
                return sel == "fp_c" && rowSel && !pickShown() && asked;
            }, "고르는 창에서 fp_c 줄(이름)을 누르면 창이 닫히고 그 친구 자리로 · 「@fp_c 님이 있던 자리로 안내할까요?」 (12-07 — 사진은 프로필)");

            Do(() => { FpFinish(); log.Add("  끝: 유효시간 되돌림 " + R0926PeopleSettings.Window); });
        }
    }
}
