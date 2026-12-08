using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-05 단골 배지 A안 (regbadge) — 대표님 「'단골가게' 등록한 수에 따라 … 오브젝트 위에 발생하도록 … 상세페이지에서도 장소이름 우측에 해당 배지가」 ·
        // 「오브젝트를 확대하거나 축소하면 해당 단골가게 배지도 같이 줄거나 확대되도록 … 그렇게 해야해」 · 「'단골등록' 하면 해당 창이 사라지는데 사라지지 않고
        // 그냥 '등록해제' 로 바뀌면서 하트가 채워지도록 … 장소의 이름 우측에 '단골모양' 이모지 … 에 숫자가 하나 더 올라가는 게 바로 보이겠지?」 · 「올린 사람도 '단골등록' 이 가능하도록」
        //  · 상세 이름 오른쪽 배지 — 0명이면 없음 · 이름과 한 덩어리로 가운데 · 글줄 가운데 높이 · 긴 이름은 마지막 줄 끝 · 단계(1~9 · 10~ · 30~ · 100~)마다 커진다
        //  · ⋯ 시트 「단골등록」 → 시트는 그대로 · 「등록해제」 · 빨간 하트 · 이름 옆 수 +1 (톡) · 다시 누르면 되돌아감 · 내가 올린 장소도 등록 (「신고」 칸 없음)
        //  · AR 오브젝트 위 배지 — 오브젝트 맨 위 가운데 · 크기는 오브젝트 가로 비례 · 핀치 줌 배율 그대로 · 오브젝트가 숨으면 같이 숨음 · 0명이면 뗌 · 풀로 돌아가면 없어짐 · 로그아웃하면 없음
        //  서버 대신 R0926ShopApi.EditorFake 가 대답한다 (운영 서버에 쓰지 않는다). 시험 아이디로 로그인한 척만 한다. AR 시험 오브젝트는 끝나면 지운다
        private static bool rbRun;
        private static GameObject rbObj;
        private const int RbArId = 990021;   // AR 시험 오브젝트 = pl_990021 (RgPlOther 와 같은 장소)
        private const string RbZero = "pl_990041", RbLong = "pl_990051";
        private static bool rbCamMoved;
        private static Vector3 rbCamPos;
        private static Quaternion rbCamRot;

        // 둘레를 걸어 본 카메라를 시험 전 자리로
        private static void RbCamBack()
        {
            if (!rbCamMoved) return;
            rbCamMoved = false;
            var cam = Camera.main;
            if (cam != null) cam.transform.SetPositionAndRotation(rbCamPos, rbCamRot);
        }

        private static void RbFinish()
        {
            if (!rbRun) return;
            rbRun = false;
            R0926ShopApi.EditorFake = null;
            R0926Web.EditorQuiet = false;
            ProfileManager.EditorMine = null;
            SfLogin(false);
            ProfileManager.EditorBase = null;
            FollowManager.EditorBase = null;
            R0926FriendsMap.EditorBase = null;
            R0926Nearby.EditorBase = null;
            R0926HuntApi.EditorBase = null;
            MessagePanelManager.EditorBase = null;
            if (Application.isPlaying)
            {
                RbCamBack();
                var dm = DataManager.Instance;
                if (dm != null && dm.GetSpawnedObjects().TryGetValue(RbArId, out var g) && g == rbObj) dm.GetSpawnedObjects().Remove(RbArId);
                if (rbObj != null) Object.Destroy(rbObj);
                NmResetZoom();
            }
            rbObj = null;
            R0926RegularCounts.EditorClear();
        }

        // 배지 부품이 다 그려지는지 — 그림이 빠진 칸(흰 네모)이 없고 숫자 글이 보인다
        private static bool PartsOk(R0926RegularBadge b, string num, out string why)
        {
            var miss = new List<string>();
            foreach (var img in b.GetComponentsInChildren<Image>(true)) if (img.enabled && img.sprite == null) miss.Add(img.name);
            Text t = null;
            foreach (var x in b.GetComponentsInChildren<Text>(true)) { t = x; break; }
            why = $"그림 빠진 칸 {(miss.Count == 0 ? "없음" : string.Join(",", miss))} · 숫자 「{(t != null ? t.text : "-")}」 글꼴 {(t != null && t.font != null ? t.font.name : "없음")}";
            return miss.Count == 0 && t != null && t.font != null && t.text == num;
        }

        private static void PlanRegBadge()
        {
            DoubleTap3D host = null;
            R0926ShopWindow win = null;
            R0926RegularNameBadge nb = null;
            var mineKeys = new List<string>();
            string lastAdd = null;
            Vector2 baseSize = Vector2.zero, basePos = Vector2.zero;
            bool popSeen = false;
            float arH1 = 0f;
            Transform cube = null;

            var placeOther = new PlaceData { id = 990021, name = "단골 배지 시험 카페", username = "someone_else_t", latitude = 37.5762, longitude = 126.9771, category = "cafe", sub_photos = new List<List<string>>() };
            var placeMine = new PlaceData { id = 990011, name = "내가 올린 시험 장소", username = SfMe, latitude = 35.1587, longitude = 129.1604, category = "cafe", sub_photos = new List<List<string>>() };
            var placeZero = new PlaceData { id = 990041, name = "단골 없는 시험 장소", username = "someone_else_t", latitude = 37.5701, longitude = 126.9802, category = "cafe", sub_photos = new List<List<string>>() };
            var placeLong = new PlaceData { id = 990051, name = "아주 길고 긴 이름을 가진 단골 배지 줄바꿈 시험 장소", username = "someone_else_t", latitude = 37.5712, longitude = 126.9811, category = "cafe", sub_photos = new List<List<string>>() };

            // ── 시험 서버 대답 ──
            string N(double v) => v.ToString("0.######", System.Globalization.CultureInfo.InvariantCulture);
            KeyValuePair<long, string>? R(long code, string s) => new KeyValuePair<long, string>(code, s);
            string PlaceJson(PlaceData p) =>
                "{\"id\":" + p.id + ",\"name\":\"" + p.name + "\",\"main_photo\":\"\",\"sub_photos\":[],\"pet_friendly\":true,\"latitude\":" + N(p.latitude) + ",\"longitude\":" + N(p.longitude)
                + ",\"altitude\":0,\"color\":\"FF5C93\",\"username\":\"" + p.username + "\",\"model_type\":\"cube\",\"category\":\"cafe\"}";
            string Item(PlaceData p) =>
                "{\"key\":\"pl_" + p.id + "\",\"kind\":\"place\",\"name\":\"" + p.name + "\",\"lat\":" + N(p.latitude) + ",\"lon\":" + N(p.longitude) + ",\"photo\":\"\",\"mine\":false,\"reg\":true,\"data\":" + PlaceJson(p) + "}";
            var catalog = new Dictionary<string, string>
            {
                [RgPlOther] = Item(placeOther), [RgPlMine] = Item(placeMine), [RbZero] = Item(placeZero), [RbLong] = Item(placeLong),
            };
            var others = new Dictionary<string, int> { [RgPlOther] = 11, [RgPlMine] = 2, [RbLong] = 34 };
            int CountOf(string k) => (others.TryGetValue(k, out int n) ? n : 0) + (mineKeys.Contains(k) ? 1 : 0);
            string MineItems() => "[" + string.Join(",", mineKeys.ConvertAll(k => catalog[k])) + "]";
            string KeyOf(string body)
            {
                var m = System.Text.RegularExpressions.Regex.Match(body ?? "", "\"key\"\\s*:\\s*\"([^\"]+)\"");
                return m.Success ? m.Groups[1].Value : "";
            }
            KeyValuePair<long, string>? Fake(string method, string path, string body)
            {
                string p = path;
                int q = p.IndexOf('?');
                if (q >= 0) p = p.Substring(0, q);
                if (method == "GET" && p == "/api/regulars") return R(200, "{\"ok\":true,\"public\":false,\"items\":" + MineItems() + "}");
                if (method == "POST" && (p == "/api/regulars/add" || p == "/api/regulars/remove"))
                {
                    string key = KeyOf(body);
                    if (!catalog.ContainsKey(key)) return R(400, "{\"ok\":false,\"error\":\"key\"}");
                    if (p.EndsWith("/add")) { lastAdd = body; if (!mineKeys.Contains(key)) mineKeys.Add(key); }
                    else mineKeys.Remove(key);
                    return R(200, "{\"ok\":true,\"items\":" + MineItems() + ",\"key\":\"" + key + "\",\"count\":" + CountOf(key) + "}");
                }
                if (method == "POST" && p == "/api/regulars/counts")
                {
                    var parts = new List<string>();
                    foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(body ?? "", "\"((?:pl|st|tr)_[^\"]+)\""))
                    {
                        int n = CountOf(m.Groups[1].Value);
                        if (n > 0) parts.Add("\"" + m.Groups[1].Value + "\":" + n);
                    }
                    return R(200, "{\"ok\":true,\"counts\":{" + string.Join(",", parts) + "}}");
                }
                return R(404, "{\"ok\":false,\"error\":\"not_found\",\"message\":\"시험 서버에 없는 주소예요\"}");   // 가게 요약 등 — 진짜 서버로 가지 않게
            }

            // ── 도우미 ──
            int Calls(string s) { int n = 0; foreach (var c in R0926ShopApi.EditorCalls) if (c == s || c.StartsWith(s + "?")) n++; return n; }
            bool WinOpen() { var d = DoubleTap3D.Shown; return d != null && d.fullscreenCanvasGroup != null && d.fullscreenCanvasGroup.gameObject.activeSelf; }
            bool WinClosed() => DoubleTap3D.Shown == null;
            void OpenData(object d) { host = R0926PlaceInfo.Host(); if (host != null && host.IsReady && R0926PlaceInfo.Fill(host, d)) host.OpenInfo(); else log.Add("  대리 정보 창을 못 열었음"); }
            void OpenMore() { if (Active(MoreBtn)) Click(MoreBtn); else log.Add("  ⋯ 버튼 없음"); }
            bool TileOn() => win != null && win.regularTile != null && win.regularTile.gameObject.activeInHierarchy;
            void TapTile() { var b = win.regularTile.GetComponent<Button>(); if (b != null && TileOn()) b.onClick.Invoke(); else log.Add("  「단골등록」 칸이 안 보임"); }
            void CloseMore() { if (win.moreSheet != null && win.moreSheet.gameObject.activeInHierarchy && win.moreCancel != null) win.moreCancel.onClick.Invoke(); }
            bool SheetOn() => win.moreSheet != null && win.moreSheet.gameObject.activeInHierarchy;
            bool Red(Color c) => c.r > 0.9f && c.g < 0.4f && c.b < 0.5f;
            bool White(Color c) => c.r > 0.9f && c.g > 0.9f && c.b > 0.9f;
            Text Name() => nb != null ? nb.GetComponent<Text>() : null;
            void Close() { if (win != null) CloseMore(); if (WinOpen()) DoubleTap3D.CloseShown(); }

            // 이름 글자 · 배지 자리 (이름 칸 좌표) — 마지막 줄의 왼끝 · 오른끝 · 가운데 높이 · 줄 수 · 배지 사각형
            bool Measure(out float lineL, out float lineR, out float lineCy, out int lines, out Rect badge)
            {
                lineL = lineR = lineCy = 0f; lines = 0; badge = default;
                var t = Name();
                if (t == null || nb.Badge == null) return false;
                var gen = t.cachedTextGenerator;
                float ppu = Mathf.Max(0.01f, t.pixelsPerUnit);
                int n = gen.characterCountVisible;
                if (n <= 0 || gen.lineCount <= 0) return false;
                lines = gen.lineCount;
                int last = gen.lineCount - 1, start = gen.lines[last].startCharIdx, end = Mathf.Min(n, gen.characters.Count);
                lineL = float.PositiveInfinity; lineR = float.NegativeInfinity;
                for (int i = start; i < end; i++)
                {
                    var ch = gen.characters[i];
                    if (ch.charWidth <= 0f) continue;
                    lineL = Mathf.Min(lineL, ch.cursorPos.x / ppu);
                    lineR = Mathf.Max(lineR, (ch.cursorPos.x + ch.charWidth) / ppu);
                }
                lineCy = (gen.lines[last].topY - gen.lines[last].height / 2f) / ppu;
                var c = new Vector3[4];
                ((RectTransform)nb.Badge.transform).GetWorldCorners(c);
                Vector3 a = t.rectTransform.InverseTransformPoint(c[0]), b = t.rectTransform.InverseTransformPoint(c[2]);
                badge = Rect.MinMaxRect(a.x, a.y, b.x, b.y);
                return true;
            }

            // ── 준비 ──
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                rbRun = true;
                R0926ShopApi.EditorFake = Fake;
                R0926ShopApi.EditorCalls.Clear();
                R0926Web.EditorQuiet = true;
                ProfileManager.EditorBase = FollowManager.EditorBase = R0926FriendsMap.EditorBase = NmDeadStub;
                R0926Nearby.EditorBase = R0926HuntApi.EditorBase = MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ProfileManager.Instance?.EditorForgetMine();
                R0926RegularCounts.EditorClear();
                SfLogin(true);
                win = R0926ShopWindow.I;
                host = R0926PlaceInfo.Host();
                nb = Object.FindAnyObjectByType<R0926RegularNameBadge>(FindObjectsInactive.Include);
            });
            Wait(() => R0926Regulars.MineLoaded, 5f, "내 단골가게 목록 받음");
            Wait(() => host != null && host.IsReady, 10f, "대리 정보 창 준비");
            Check(() =>
            {
                var scan = R0926RegularBadges3D.I;
                var b = nb != null ? nb.Badge : null;
                log.Add($"  이름 배지 {(nb != null ? nb.name : "없음")} · 배지 {(b != null ? b.name : "없음")} · AR 배지 {(scan != null ? scan.name : "없음")} · 신고 칸 {(win != null && win.reportTile != null ? "연결" : "없음")}");
                return nb != null && nb.name == "PlaceName" && b != null && b.transform.parent == nb.transform && b.font != null && b.pill != null && b.heart != null && b.glint != null && b.glow != null
                    && scan != null && scan.font != null && scan.pill != null && scan.heart != null && scan.glint != null && scan.glow != null && win != null && win.reportTile != null;
            }, "장면에 단골 배지 부품 — 상세 이름(PlaceName) 오른쪽 배지 · AR 배지(Shop0926) · 그림 · 글꼴 · ⋯ 시트 「신고」 칸 연결");

            // ── 1) 단골 0명 — 배지 없음 · 이름 칸 그대로 ──
            Do(() => { R0926ShopApi.EditorCalls.Clear(); OpenData(placeZero); });
            Wait(WinOpen, 5f, "단골 없는 장소 창");
            Wait(() => R0926RegularCounts.Get(RbZero) == 0, 3f, "단골 수 받음 (0)");
            Sleep(0.4f);
            Check(() =>
            {
                var t = Name();
                baseSize = t.rectTransform.sizeDelta;
                basePos = t.rectTransform.anchoredPosition;
                log.Add($"  0명: 배지 {(nb.Showing ? "보임" : "없음")} · 이름 칸 {baseSize} @ {basePos} · 단골 수 물음 {Calls("POST /api/regulars/counts")}번");
                return !nb.Showing && Calls("POST /api/regulars/counts") >= 1;
            }, "단골 0명 장소 — 이름 옆 배지 없음 (창이 열리면 그 장소의 수를 묻는다)");
            Do(Close);
            Wait(WinClosed, 5f, "창 닫힘");
            Sleep(0.3f);

            // ── 2) 단골 11명 — 이름 오른쪽 배지 · 이름과 한 덩어리로 가운데 · 글줄 가운데 높이 ──
            Do(() => OpenData(placeOther));
            Wait(WinOpen, 5f, "단골 11명 장소 창");
            Wait(() => nb.Showing && nb.Badge.Count == 11, 3f, "이름 옆 배지 11");
            Sleep(0.6f);
            Shot("regbadge_detail");
            Check(() =>
            {
                var t = Name();
                if (!Measure(out float l, out float r, out float cy, out int lines, out Rect b)) { log.Add("  글자를 아직 못 잼"); return false; }
                float fs = t.fontSize, slot = baseSize.x - t.rectTransform.sizeDelta.x;
                float rc = t.rectTransform.rect.center.x + slot / 2f;   // 원래 칸 가운데 (이름 칸 좌표)
                float group = (l + b.xMax) / 2f, gap = b.xMin - r;
                log.Add($"  11명: 단계 {nb.Badge.Tier} · 배지 {b.width:0}×{b.height:0} · 글 {l:0}~{r:0} 줄 {lines} · 틈 {gap:0.0} (글자 {fs}×0.2={fs * 0.2f:0.0}) · 덩어리 가운데 {group:0.0} / 칸 가운데 {rc:0.0}"
                    + $" · 높이 {b.center.y:0.0} / 글줄 {cy:0.0} · 칸 {t.rectTransform.sizeDelta.x:0} (원래 {baseSize.x:0}) · 자리 {t.rectTransform.anchoredPosition.x:0.0} (원래 {basePos.x:0.0})");
                bool parts = PartsOk(nb.Badge, "11", out string pw);
                log.Add("  이름 배지 부품: " + pw);
                return parts && nb.Badge.Tier == 1 && lines == 1 && Mathf.Abs(gap - fs * 0.2f) < 3f && Mathf.Abs(group - rc) < 4f && Mathf.Abs(b.center.y - (cy - fs * nb.InkDropK)) < 3f
                    && slot > 0f && Mathf.Abs(t.rectTransform.anchoredPosition.x - (basePos.x - slot / 2f)) < 0.6f;
            }, "단골 11명 — 이름 바로 오른쪽 배지 (10명~ 단계) · 이름 + 배지가 한 덩어리로 가운데 · 글자 가운데 높이 (글줄 칸 가운데보다 이름 크기 × inkDropK 아래 · 12-06 2차)");
            // 12-06 — 숫자 주아 · 그림자 없음. 화면 픽셀 자리(왼쪽 아래 0,0)를 남겨 캡처에서 하트 · 숫자 · 이름 글자 잉크 높이를 잰다
            Check(() =>
            {
                var num = nb.Badge.GetComponentInChildren<Text>(true);
                var sh = num != null ? num.GetComponent<Shadow>() : null;
                var jua = UnityEditor.AssetDatabase.LoadAssetAtPath<Font>("Assets/Redesign0926/Fonts/Jua-Regular.ttf");
                System.Func<RectTransform, string> px = rt => { var c = new Vector3[4]; rt.GetWorldCorners(c); var a = RectTransformUtility.WorldToScreenPoint(null, c[0]); var z = RectTransformUtility.WorldToScreenPoint(null, c[2]); return $"{a.x:0},{a.y:0},{z.x:0},{z.y:0}"; };
                var heartRt = nb.Badge.transform.Find("Heart") as RectTransform;
                log.Add($"  픽셀 배지 {px((RectTransform)nb.Badge.transform)} · 하트 {(heartRt != null ? px(heartRt) : "-")} · 숫자 {(num != null ? px(num.rectTransform) : "-")} · 이름 {px(Name().rectTransform)} · 화면 {Screen.width}x{Screen.height}");
                log.Add($"  숫자 글꼴 {(num != null && num.font != null ? num.font.name : "-")} {(num != null ? num.fontStyle.ToString() : "-")} 크기 {(num != null ? num.fontSize : 0)} · 그림자 {(sh != null && sh.enabled ? "켜짐" : "꺼짐")}");
                return num != null && num.font == jua && num.fontStyle == FontStyle.Normal && (sh == null || !sh.enabled);
            }, "배지 숫자 — 주아 · 보통 굵기 · 그림자 없음 (12-06 2차)");

            // ── 3) ⋯ 「단골등록」 — 시트 그대로 · 「등록해제」 · 빨간 하트 · 이름 옆 11 → 12 톡 ──
            Do(OpenMore);
            Wait(TileOn, 3f, "⋯ 시트 「단골등록」 칸");
            Sleep(0.5f);
            Check(() => win.regularText.text == "단골등록" && White(win.regularIcon.color) && win.regularIcon.sprite == win.regularOffSprite && MoreTilesOk(win, false, true),
                "남이 올린 장소 ⋯ 시트 — 맨 왼쪽 「단골등록」 흰 선 하트 · 다섯 칸 · 글자 모두 흰색 (빨강 없이)");
            Do(() => { R0926ShopApi.EditorCalls.Clear(); popSeen = false; TapTile(); });
            Wait(() => { if (nb.Badge.Popping) popSeen = true; return nb.Badge.Count == 12 && popSeen; }, 1.5f, "이름 옆 배지 12 · 톡");
            Wait(() => Calls("POST /api/regulars/add") == 1 && R0926Regulars.Mine.Count == 1, 3f, "서버 등록 대답");
            Sleep(0.5f);
            Shot("regbadge_registered");
            Check(() =>
            {
                log.Add($"  등록: 시트 {(SheetOn() ? "그대로" : "닫힘")} · 칸 「{win.regularText.text}」 · 하트 {ColorUtility.ToHtmlStringRGB(win.regularIcon.color)} · 이름 옆 {nb.Badge.Count} (톡 {(popSeen ? "봄" : "못 봄")}) · 단골 수 {R0926RegularCounts.Get(RgPlOther)} · 보낸 것 {lastAdd} · 안내 {(PsToast("단골가게로") ? "뜸" : "없음")}");
                return SheetOn() && win.regularText.text == "등록해제" && Red(win.regularIcon.color) && win.regularIcon.sprite == win.regularOnSprite && White(win.regularText.color)
                    && popSeen && nb.Badge.Count == 12 && R0926RegularCounts.Get(RgPlOther) == 12 && lastAdd != null && lastAdd.Contains(RgPlOther) && !PsToast("단골가게로") && WinOpen();
            }, "「단골등록」 → 시트는 그대로 · 그 자리에서 「등록해제」 · 하트만 빨갛게 채워짐 · 이름 옆 수가 곧바로 11 → 12 (톡) · 서버 대답도 12 · 알림 없음");
            Do(() => { R0926ShopApi.EditorCalls.Clear(); TapTile(); });
            Wait(() => nb.Badge.Count == 11 && Calls("POST /api/regulars/remove") == 1 && R0926Regulars.Mine.Count == 0, 3f, "등록해제 대답");
            Sleep(0.4f);
            Check(() => SheetOn() && win.regularText.text == "단골등록" && White(win.regularIcon.color) && win.regularIcon.sprite == win.regularOffSprite && nb.Badge.Count == 11 && R0926RegularCounts.Get(RgPlOther) == 11,
                "다시 누르면 「단골등록」 · 흰 선 하트 · 이름 옆 12 → 11 (시트 그대로)");
            // 빨리 두 번 — 보내는 동안 또 누르면 끝난 뒤 마지막 상태로 맞춘다 (같은 부름을 되풀이하지 않는다)
            Do(() => { R0926ShopApi.EditorCalls.Clear(); TapTile(); TapTile(); });
            Wait(() => !R0926Regulars.Has(RgPlOther) && R0926RegularCounts.Get(RgPlOther) == 11 && Calls("POST /api/regulars/remove") >= 1, 3f, "두 번 누름 정리");
            Sleep(0.6f);
            Check(() =>
            {
                int add = Calls("POST /api/regulars/add"), rem = Calls("POST /api/regulars/remove");
                log.Add($"  두 번 누름: 등록 부름 {add} · 해제 부름 {rem} · 칸 「{win.regularText.text}」 · 수 {nb.Badge.Count} · 서버 {(mineKeys.Contains(RgPlOther) ? "등록" : "해제")}");
                return add == 1 && rem == 1 && win.regularText.text == "단골등록" && nb.Badge.Count == 11 && !mineKeys.Contains(RgPlOther);
            }, "빨리 두 번 누르면 — 등록 한 번 · 해제 한 번으로 마지막 상태(해제)에 맞춘다 · 수 11 그대로");
            Do(Close);
            Wait(WinClosed, 5f, "창 닫힘");
            Sleep(0.3f);

            // ── 4) 내가 올린 장소 — 「단골등록」 · 「가게등록」 · 「신고」 없음 · 등록하면 2 → 3 ──
            Do(() => OpenData(placeMine));
            Wait(WinOpen, 5f, "내가 올린 장소 창");
            Wait(() => nb.Showing && nb.Badge.Count == 2, 3f, "이름 옆 배지 2");
            Do(OpenMore);
            Wait(TileOn, 3f, "⋯ 시트");
            Sleep(0.6f);
            Shot("regbadge_own_more");
            Check(() =>
            {
                bool owner = win.ownerTile != null && win.ownerTile.gameObject.activeInHierarchy;
                log.Add($"  내가 올린 장소: 「{win.regularText.text}」 · 가게등록 {(owner ? "「" + win.ownerText.text + "」 " + ColorUtility.ToHtmlStringRGB(win.ownerText.color) : "없음")} · 신고 {(win.reportTile.gameObject.activeInHierarchy ? "있음" : "없음")}");
                return win.regularText.text == "단골등록" && owner && White(win.ownerText.color) && MoreTilesOk(win, true, true, false);
            }, "내가 올린 장소 ⋯ 시트 — 「단골등록」 · 「가게등록」(흰 글) · 「정보수정」 · 「삭제요청」 · 「취소」 (「신고」 없음)");
            Do(() => { R0926ShopApi.EditorCalls.Clear(); TapTile(); });
            Wait(() => nb.Badge.Count == 3 && Calls("POST /api/regulars/add") == 1 && R0926Regulars.Mine.Count == 1, 3f, "내 장소 등록");
            Sleep(0.4f);
            Check(() => win.regularText.text == "등록해제" && Red(win.regularIcon.color) && R0926Regulars.Has(RgPlMine) && lastAdd.Contains(RgPlMine) && nb.Badge.Count == 3,
                "내가 올린 장소도 단골등록 — 「등록해제」 · 빨간 하트 · 이름 옆 2 → 3 (12-05 「올린 사람도 '단골등록' 이 가능하도록」)");
            Do(() => TapTile());
            Wait(() => nb.Badge.Count == 2 && R0926Regulars.Mine.Count == 0, 3f, "내 장소 해제");
            Do(Close);
            Wait(WinClosed, 5f, "창 닫힘");
            Sleep(0.3f);

            // ── 5) 긴 이름 — 줄이 바뀌면 배지는 마지막 줄 끝 · 그 줄 가운데 높이 · 원래 칸 안 ──
            Do(() => OpenData(placeLong));
            Wait(WinOpen, 5f, "긴 이름 장소 창");
            Wait(() => nb.Showing && nb.Badge.Count == 34, 3f, "이름 옆 배지 34");
            Sleep(0.6f);
            Shot("regbadge_long");
            Check(() =>
            {
                var t = Name();
                if (!Measure(out float l, out float r, out float cy, out int lines, out Rect b)) return false;
                float fs = t.fontSize, slot = baseSize.x - t.rectTransform.sizeDelta.x;
                float baseR = t.rectTransform.rect.xMax + slot;   // 원래 칸 오른끝 (이름 칸 좌표)
                log.Add($"  긴 이름: 단계 {nb.Badge.Tier} · 줄 {lines} · 마지막 줄 {l:0}~{r:0} · 배지 {b.xMin:0}~{b.xMax:0} (원래 칸 끝 {baseR:0}) · 높이 {b.center.y:0.0} / 글줄 {cy:0.0}");
                return nb.Badge.Tier == 2 && lines >= 2 && Mathf.Abs(b.xMin - r - fs * 0.2f) < 3f && b.xMax <= baseR + 1f && Mathf.Abs(b.center.y - (cy - fs * nb.InkDropK)) < 3f;
            }, "긴 이름 (단골 34명 · 30명~ 단계) — 줄이 바뀌고 배지는 마지막 줄 끝 바로 오른쪽 · 그 줄 가운데 높이 · 원래 이름 칸 밖으로 나가지 않음");
            Do(Close);
            Wait(WinClosed, 5f, "창 닫힘");
            Sleep(0.3f);
            Check(() =>
            {
                var t = Name();
                log.Add($"  창 닫은 뒤 이름 칸 {t.rectTransform.sizeDelta} @ {t.rectTransform.anchoredPosition} (원래 {baseSize} @ {basePos})");
                return Vector2.Distance(t.rectTransform.sizeDelta, baseSize) < 0.5f && Vector2.Distance(t.rectTransform.anchoredPosition, basePos) < 0.5f && !nb.Showing;
            }, "창을 닫으면 배지도 꺼지고 이름 칸은 원래 크기 · 자리로");

            // ── 6) 단계 — 1~9 · 10~ · 30~ · 100~ 마다 커지고 꾸밈이 는다 ──
            var tierH = new float[4];
            Do(() => OpenData(placeOther));
            Wait(WinOpen, 5f, "단계 시험 창");
            Wait(() => nb.Showing, 3f, "배지");
            int[] tierN = { 3, 12, 45, 150 };
            for (int i = 0; i < 4; i++)
            {
                int k = i;
                Do(() => R0926RegularCounts.EditorSet(RgPlOther, tierN[k]));
                Wait(() => nb.Badge.Count == tierN[k], 2f, "배지 " + tierN[k]);
                Sleep(0.7f);
                Shot("regbadge_tier" + k);
                Do(() => tierH[k] = nb.Badge.Size.y);
            }
            Check(() =>
            {
                log.Add($"  단계 높이: {tierH[0]:0.0} → {tierH[1]:0.0} → {tierH[2]:0.0} → {tierH[3]:0.0} (배 {tierH[1] / tierH[0]:0.00} · {tierH[2] / tierH[0]:0.00} · {tierH[3] / tierH[0]:0.00})");
                return tierH[0] > 0f && Mathf.Abs(tierH[1] / tierH[0] - 1.06f) < 0.01f && Mathf.Abs(tierH[2] / tierH[0] - 1.12f) < 0.01f && Mathf.Abs(tierH[3] / tierH[0] - 1.24f) < 0.01f && nb.Badge.Tier == 3;
            }, "단계마다 배지가 커진다 — 10명~ 1.06배 · 30명~ 1.12배 · 100명~ 1.24배 (시안 A안)");
            Do(() => R0926RegularCounts.EditorSet(RgPlOther, 11));
            Do(Close);
            Wait(WinClosed, 5f, "창 닫힘");
            Sleep(0.5f);

            // ── 7) AR 오브젝트 위 — 맨 위 가운데 · 크기는 오브젝트 가로 비례 · 핀치 줌 그대로 ──
            Do(() =>
            {
                var cam = Camera.main;
                rbObj = new GameObject("RegBadgeTest_" + RbArId);
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                c.name = "Body";
                Object.Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(rbObj.transform, false);
                c.transform.localPosition = new Vector3(0f, 0.5f, 0f);   // 뿌리는 바닥 가운데 — 상자 위끝 1 m
                cube = c.transform;
                Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
                f.y = 0f;
                if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
                rbObj.transform.position = (cam != null ? cam.transform.position : Vector3.zero) + f.normalized * 4f + Vector3.down * 0.9f;
                rbObj.transform.rotation = Quaternion.LookRotation(-f.normalized, Vector3.up);
                ARObjectZoomController.Fit(rbObj);
                DataManager.Instance.GetSpawnedObjects()[RbArId] = rbObj;
            });
            R0926RegularBadge3D Ar() => R0926RegularBadges3D.I != null && rbObj != null && R0926RegularBadges3D.I.Badges.TryGetValue(rbObj, out var b) ? b : null;
            // 배지를 오브젝트 앞으로 당기기 전 자리로 되돌린 네 귀퉁이 (12-08 — 카메라 쪽으로 Pull 배 당기고 그만큼 줄여 화면에서는 똑같다)
            Vector3[] Unpulled(R0926RegularBadge3D a)
            {
                var c = new Vector3[4];
                ((RectTransform)a.Badge.transform).GetWorldCorners(c);
                var cam = Camera.main;
                if (cam != null && a.Pull > 0f && a.Pull < 1f)
                    for (int i = 0; i < 4; i++) c[i] = cam.transform.position + (c[i] - cam.transform.position) / a.Pull;
                return c;
            }
            // 배지 높이 — 맨 위 자리에 놓였을 때로 환산 (당긴 만큼 줄어 있다 → 화면 크기 기준)
            float ArH()
            {
                var a = Ar();
                if (a == null) return 0f;
                var c = Unpulled(a);
                return Vector3.Distance(c[0], c[1]);
            }
            // 상자 맨 위 가운데 — 손으로 돌리기 전(제자리 회전 = 0) 모습으로 (배지는 돌려도 그 자리 그대로)
            Vector3 TopPoint() => cube.parent.TransformPoint(cube.localPosition + Vector3.Scale(cube.localScale, new Vector3(0f, 0.5f, 0f)));
            // 12-05 저녁 — 배지 밑변 가운데가 상자 맨 위 가운데에 닿아 있다
            // 12-08 빌보드 — 화면과 나란히 (휴대폰을 기울여도 화면에서 곧게) · 밑변 가운데는 상자 맨 위 가운데 (화면에서 그 점 바로 위) ·
            //       상자 모든 귀퉁이보다 카메라 쪽에 있다 (돌리거나 키워도 상자에 묻히지 않는다)
            bool OnTop(out string why)
            {
                var a = Ar();
                var c = Unpulled(a);
                float h = Vector3.Distance(c[0], c[1]);
                Vector3 foot = (c[0] + c[3]) / 2f, top = TopPoint();
                var cam = Camera.main;
                float screen = cam != null ? Quaternion.Angle(a.transform.rotation, cam.transform.rotation) : 180f;
                float miss = (foot - top - Vector3.up * Vector3.Dot(foot - top, Vector3.up)).magnitude, gap = foot.y - top.y;
                // 앞에 있는지 — 배지 면의 깊이 ≤ 상자 귀퉁이 중 가장 가까운 깊이
                float bd = 0f, near = float.MaxValue;
                if (cam != null)
                {
                    Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
                    bd = Vector3.Dot(a.transform.position - eye, fwd);
                    for (int i = 0; i < 8; i++)
                        near = Mathf.Min(near, Vector3.Dot(cube.TransformPoint(new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? -0.5f : 0.5f, (i & 4) == 0 ? -0.5f : 0.5f)) - eye, fwd));
                }
                bool front = bd <= near + 1e-4f;
                var e = a.transform.rotation.eulerAngles;
                why = $"밑변 가운데 ↔ 상자 위 가운데: 옆 {miss:0.000} m · 위 {gap:0.000} m (배지 높이 {h:0.000}) · 화면과 어긋남 {screen:0.0}° · 눕기 {Mathf.DeltaAngle(0f, e.x):0.0}° · 방향 {e.y:0}° · 당김 {a.Pull:0.00} (배지 깊이 {bd:0.00} / 상자 가장 앞 {near:0.00} m)";
                return screen < 0.5f && front && miss < 0.01f * Mathf.Max(1f, h / 0.2f) && gap > -0.002f && gap < h * 0.15f;
            }
            // 화면에서 배지가 곧게 서 있는지 — 밑변 두 끝을 화면에 비춰 높이 차를 잰다
            float ScreenTilt()
            {
                var a = Ar();
                var cam = Camera.main;
                if (a == null || cam == null) return 180f;
                var c = new Vector3[4];
                ((RectTransform)a.Badge.transform).GetWorldCorners(c);
                Vector3 l = cam.WorldToScreenPoint(c[0]), r = cam.WorldToScreenPoint(c[3]);
                return Mathf.Atan2(r.y - l.y, r.x - l.x) * Mathf.Rad2Deg;
            }
            Wait(() => Ar() != null && Ar().Showing, 3f, "AR 배지 붙음");
            Sleep(0.6f);
            Shot("regbadge_ar");
            Check(() =>
            {
                var a = Ar();
                arH1 = ArH();
                bool parts = PartsOk(a.Badge, "11", out string pw);
                bool top = OnTop(out string why);
                log.Add("  AR 배지 부품: " + pw);
                if (!parts) return false;
                log.Add($"  AR: 배지 {a.Badge.Count} (단계 {a.Badge.Tier}) · 높이 {arH1:0.000} m (상자 가로 1 m × 0.2 × 1.06 = 0.212) · {why} · 부모 {a.transform.parent.name}");
                return a.transform.parent == rbObj.transform && a.Badge.Count == 11 && Mathf.Abs(arH1 - 0.212f) < 0.02f && top;
            }, "AR 오브젝트 위 배지 — 오브젝트(뿌리)의 자식 · 맨 위 가운데에 밑변이 닿음 · 화면과 나란히 정면(빌보드) · 크기는 오브젝트 가로 비례 (가로 1 m → 높이 0.21 m)");
            Do(() => NmZoom(2f));
            Sleep(0.5f);
            Shot("regbadge_ar_zoom2");
            Check(() =>
            {
                float h = ArH();
                bool top = OnTop(out string why);
                log.Add($"  줌 2배: 뿌리 크기 {rbObj.transform.localScale.x:0.00} · 배지 높이 {h:0.000} m (배 {h / arH1:0.00}) · {why}");
                return Mathf.Abs(h / arH1 - 2f) < 0.05f && top;
            }, "핀치 줌 2배 — 배지도 2배 · 커진 오브젝트 맨 위에 그대로");
            Do(() => NmZoom(0.6f));
            Sleep(0.5f);
            Shot("regbadge_ar_zoom06");
            Check(() =>
            {
                float h = ArH();
                bool top = OnTop(out string why);
                log.Add($"  줌 0.6배: 배지 높이 {h:0.000} m (배 {h / arH1:0.00}) · {why}");
                return Mathf.Abs(h / arH1 - 0.6f) < 0.03f && top;
            }, "핀치 줌 0.6배 — 배지도 0.6배로 작아짐");
            Do(NmResetZoom);
            Sleep(0.3f);
            // 비스듬히 돌아 있어도 — 맨 위 가운데 그대로 · 화면과 나란히 그대로 (오브젝트를 따라 돌지 않는다)
            float yaw0 = 0f;
            Vector3 pos0 = Vector3.zero;
            Do(() => { yaw0 = Ar().transform.rotation.eulerAngles.y; pos0 = Ar().transform.position; });
            Do(() => rbObj.transform.rotation *= Quaternion.Euler(0f, 45f, 0f));
            Sleep(0.3f);
            Shot("regbadge_ar_turned");
            Check(() =>
            {
                bool top = OnTop(out string why);
                float dy = Mathf.DeltaAngle(yaw0, Ar().transform.rotation.eulerAngles.y);
                log.Add($"  45° 돌림: {why} · 방향 바뀜 {dy:0.0}°");
                return top && Mathf.Abs(dy) < 0.5f;
            }, "오브젝트가 비스듬히(45°) 돌아 있어도 — 배지는 맨 위 가운데 그대로 · 화면과 나란히 그대로 (따라 돌지 않음)");
            Do(() => rbObj.transform.rotation *= Quaternion.Euler(0f, -45f, 0f));
            Sleep(0.3f);   // 배지가 제 방향으로 돌아선 뒤에 잰다 (뿌리를 돌린 그 프레임엔 아직 같이 돌아 있다)

            // 손으로 돌리는 큐브(CubeTouchRotator) — 돌려도 배지 자리 · 크기 · 방향이 그대로 (대표님 「오브젝트를 돌려도 얘는 그대로」)
            float h0 = 0f;
            Do(() =>
            {
                cube.gameObject.AddComponent<CubeTouchRotator>();   // 깨어날 때 제자리 회전을 기억한다
                h0 = ArH(); pos0 = Ar().transform.position; yaw0 = Ar().transform.rotation.eulerAngles.y;
                cube.localRotation = Quaternion.Euler(35f, 50f, 20f) * cube.localRotation;   // 손으로 비스듬히 돌린 모습
            });
            Sleep(3.6f);   // 모양을 다시 재는 틈 (자리 잡은 뒤엔 3초마다)
            Shot("regbadge_ar_spun");
            Check(() =>
            {
                var a = Ar();
                float moved = Vector3.Distance(a.transform.position, pos0), k = ArH() / Mathf.Max(0.0001f, h0);
                float dy = Mathf.DeltaAngle(yaw0, a.transform.rotation.eulerAngles.y);
                bool top = OnTop(out string why);
                log.Add($"  손으로 돌림: 자리 {moved:0.0000} m · 크기 {k:0.000}배 · 방향 {dy:0.0}° · {why}");
                return moved < 0.002f && Mathf.Abs(k - 1f) < 0.01f && Mathf.Abs(dy) < 0.5f && top;
            }, "큐브를 손으로 돌려도(CubeTouchRotator) — 배지 자리 · 크기 · 방향 그대로 · 솟은 모서리보다 앞이라 묻히지 않음");
            Do(() => { cube.localRotation = Quaternion.identity; Object.Destroy(cube.GetComponent<CubeTouchRotator>()); });

            // 12-08 빌보드 — 오브젝트 둘레를 걸어 옆 · 뒤로 가도, 내려다봐도, 휴대폰을 옆으로 기울여도 배지는 화면에서 곧게 정면 · 맨 위에 붙어 있다
            // (오브젝트는 그대로 — 휴대폰을 기울이면 오브젝트는 바깥 세상과 같이 기울어 보이고 배지만 곧게)
            float yawStart = 0f;
            void CamAt(float around, float up, float dist, float roll)
            {
                var cam = Camera.main;
                if (cam == null) return;
                if (!rbCamMoved) { rbCamMoved = true; rbCamPos = cam.transform.position; rbCamRot = cam.transform.rotation; }
                Vector3 top = TopPoint(), back = rbCamPos - top;
                back.y = 0f;
                if (back.sqrMagnitude < 1e-4f) back = Vector3.back;
                Vector3 p = top + Quaternion.Euler(0f, around, 0f) * back.normalized * dist + Vector3.up * up;
                cam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(top - p, Vector3.up) * Quaternion.Euler(0f, 0f, roll));
            }
            void Around(string shot, float around, float up, float dist, float roll, string what)
            {
                Do(() => CamAt(around, up, dist, roll));
                Sleep(0.3f);
                Shot(shot);
                Check(() =>
                {
                    bool top = OnTop(out string why);
                    float dy = Mathf.DeltaAngle(yawStart, Ar().transform.rotation.eulerAngles.y), tilt = ScreenTilt();
                    log.Add($"  {what}: {why} · 화면에서 기울기 {tilt:0.0}° · 처음보다 {dy:0}° 돌아섬");
                    return top && Mathf.Abs(tilt) < 0.5f;
                }, what + " — 배지는 화면에서 곧게 정면 · 오브젝트 맨 위 가운데에 붙어 있다");
            }
            Do(() => yawStart = Ar().transform.rotation.eulerAngles.y);
            Around("regbadge_ar_side", 90f, 0f, 4f, 0f, "오브젝트 옆으로 돌아가 봄 (90°)");
            Around("regbadge_ar_back", 180f, 0f, 4f, 0f, "오브젝트 뒤로 돌아가 봄 (180°)");
            Around("regbadge_ar_above", 40f, 2.5f, 2f, 0f, "위에서 내려다봄");
            Around("regbadge_ar_below", -40f, -1.2f, 2.5f, 0f, "아래에서 올려다봄");
            Quaternion cubeRoll = Quaternion.identity;
            Do(() => cubeRoll = cube.rotation);
            Around("regbadge_ar_roll", 0f, 0f, 4f, 30f, "휴대폰을 옆으로 30° 기울임");
            Check(() => Quaternion.Angle(cube.rotation, cubeRoll) < 0.01f, "휴대폰을 기울여도 오브젝트 자체는 그대로 (돌리지 않는다 — 배지만 화면에 맞춘다)");
            Around("regbadge_ar_roll_l", 0f, 0f, 4f, -25f, "휴대폰을 반대로 25° 기울임");
            Do(RbCamBack);
            Sleep(0.3f);

            // 숨으면 같이 숨는다 (앵커가 자리 잡기 전 · 거리 · 필터는 렌더러를 끈다)
            Do(() => cube.GetComponent<Renderer>().enabled = false);
            Wait(() => Ar() != null && !Ar().Showing, 1f, "오브젝트 숨김 → 배지 숨김");
            Check(() => Ar() != null && !Ar().Showing, "오브젝트가 숨으면(렌더러를 끔) 배지도 숨는다");
            Do(() => cube.GetComponent<Renderer>().enabled = true);
            Wait(() => Ar() != null && Ar().Showing, 1f, "다시 보임");

            // 「단골등록」 — AR 배지도 곧바로 +1 톡
            Do(() => { popSeen = false; R0926Regulars.I.Toggle(new R0926RegularPlace { key = RgPlOther, kind = "place", name = placeOther.name, lat = placeOther.latitude, lon = placeOther.longitude, data = placeOther }, true); });
            Wait(() => { var a = Ar(); if (a != null && a.Badge.Popping) popSeen = true; return a != null && a.Badge.Count == 12 && popSeen; }, 2f, "AR 배지 12 · 톡");
            Check(() => Ar() != null && Ar().Badge.Count == 12 && popSeen, "단골등록하면 AR 배지도 곧바로 11 → 12 (톡)");
            Wait(() => R0926Regulars.Mine.Count == 1, 3f, "서버 대답");
            Do(() => R0926Regulars.I.Toggle(new R0926RegularPlace { key = RgPlOther, kind = "place", data = placeOther }, true));
            Wait(() => Ar() != null && Ar().Badge.Count == 11 && R0926Regulars.Mine.Count == 0, 3f, "되돌림 11");

            // 100명~ 금색
            Do(() => R0926RegularCounts.EditorSet(RgPlOther, 150));
            Wait(() => Ar() != null && Ar().Badge.Count == 150, 2f, "AR 배지 150");
            Sleep(0.8f);
            Shot("regbadge_ar_t3");
            Check(() => Ar().Badge.Tier == 3 && Mathf.Abs(ArH() / arH1 - 1.24f / 1.06f) < 0.03f, "100명~ — 금색 단계 · 1단계보다 1.24배 (AR)");

            // 0명이면 뗀다 · 풀로 돌아가면(꺼지면) 없어지고 다시 켜지면 새로 붙는다 · 로그아웃하면 없다
            Do(() => R0926RegularCounts.EditorSet(RgPlOther, 0));
            Wait(() => Ar() == null && rbObj.transform.Find("RegularBadge3D") == null, 2f, "0명 → 뗌");
            Check(() => Ar() == null && rbObj.transform.Find("RegularBadge3D") == null, "단골이 0명이 되면 AR 배지를 뗀다");
            Do(() => R0926RegularCounts.EditorSet(RgPlOther, 11));
            Wait(() => Ar() != null && Ar().Showing, 2f, "다시 붙음");
            Do(() => rbObj.SetActive(false));
            Sleep(0.6f);
            Do(() => rbObj.SetActive(true));
            Wait(() => Ar() != null && Ar().Showing, 2f, "다시 켜지면 새로 붙음");
            Check(() =>
            {
                int n = 0;
                foreach (Transform c in rbObj.transform) if (c.name == "RegularBadge3D") n++;
                log.Add($"  꺼졌다 켜진 뒤 배지 {n}개 · 수 {(Ar() != null ? Ar().Badge.Count : -1)}");
                return n == 1 && Ar().Badge.Count == 11;
            }, "오브젝트가 꺼졌다(풀 · 필터) 켜지면 옛 배지는 없어지고 그 장소의 수로 하나만 새로 붙는다");
            Do(() => SfLogin(false));
            Wait(() => Ar() == null, 2f, "로그아웃 → 없음");
            Check(() => Ar() == null && rbObj.transform.Find("RegularBadge3D") == null, "로그아웃하면 AR 배지가 없다 (단골 수는 로그인한 회원만 받는다)");

            Do(() => log.Add("  단골 서버 부름 " + R0926ShopApi.EditorCalls.Count + "번 (모두 시험 대답 · 운영 서버 0번)"));
            Do(RbFinish);
        }
    }
}
