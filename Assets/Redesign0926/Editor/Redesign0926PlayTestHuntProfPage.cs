using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-05 저녁 프로필 쪽 시험 (hprofpage) — 가짜 서버(R0926HuntApi.EditorFake)라 시험 서버 없이 돈다.
    ///  · 프로필 「보물찾기」 칸 → 카드 안의 아래 쪽 「‹ 나의 보물찾기」가 오른쪽에서 들어오고 첫 쪽(TopPanel · BottomPanel)은 왼쪽으로 밀려 옅어진다 (R0926SubPages)
    ///  · 쪽 위에서 왼쪽 → 오른쪽 밀기 · 머리 줄 ‹ → 프로필 첫 쪽 (하단 탭 넘기기는 끼지 않는다) · 오른쪽 위 X 는 쪽 위에서도 눌린다
    ///  · 팔로잉 · 팔로워 창 — 팔로워 칸에서 오른쪽으로 밀면 팔로잉 칸, 팔로잉 칸에서 밀면 프로필로 (FollowManager.OnSwipeRight)
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string HppCard = "FullProfilePanel/Content";
        private const string HppSec = HppCard + "/HuntSection0926";
        private const string HppHead = HppSec + "/Scroll/Head0926";
        private const string HppCol = HppCard + "/BottomPanel/FollowStats/HuntStat0926";
        private static R0926SubPages hppPages;
        private static bool hppPaged, hppMoved;
        private static float hppMaxX;

        private static void PlanHuntProfPage()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(1.0f);
            Do(() =>
            {
                SessionState.SetBool(LoginReadyKey, true);
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                P2PManager.EditorBase = NmDeadStub;
                FirebaseNotification.EditorBase = NmDeadStub;
                R0926HuntApi.EditorBase = NmDeadStub;
                R0926Nearby.EditorBase = NmDeadStub;
                R0926FriendsMap.EditorBase = NmDeadStub;
                CommentManager.EditorBase = NmDeadStub;
                R0926HuntApi.EditorFake = HppFake;
                SfLogin(true);
                tsLogin = true;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
                hppPages = Find(HppCard)?.GetComponent<R0926SubPages>();
                log.Add($"  준비: 카드의 아래 쪽 {(hppPages != null)} · 보물찾기 쪽 {(Find(HppSec) != null)} · 화면 {Screen.width}x{Screen.height}");
            });
            Check(() => hppPages != null && Find(HppSec) != null && Find(HppSec).parent == Find(HppCard), "준비: 프로필 카드 R0926SubPages · 보물찾기 쪽은 카드 바로 아래 (BottomPanel 밖)");

            // 1) 내 프로필 — 「보물찾기」 칸 (주최 2)
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active(HppCol) && TextOf(HppCol + "/Main").Contains("<b>2</b>"), 10f, "내 프로필 → 「보물찾기」 칸 2 (가짜 서버)");
            Sleep(0.6f);
            Shot("hpp_home");
            TsCheck(() => !Active(HppSec) && HppHomeRest(), () => "처음엔 쪽 없음 · 첫 쪽 제자리 (" + HppState() + ")");

            // 2) 칸을 누르면 쪽이 오른쪽에서 들어온다
            Do(() => Click(HppCol));
            Sleep(0.1f);
            Shot("hpp_mid");
            Do(() => log.Add("  들어오는 중: " + HppState()));
            Wait(() => hppPages != null && hppPages.IsShowing(Find(HppSec) as RectTransform) && !hppPages.Moving, 3f, "「보물찾기」 칸 → 보물찾기 쪽");
            Sleep(0.3f);
            Shot("hpp_open");
            TsCheck(() => HppOpen(), () => "쪽이 제자리 · 첫 쪽(TopPanel · BottomPanel)은 왼쪽 밖에서 옅어져 안 눌림 (" + HppState() + ")");
            TsCheck(() => TextOf(HppHead + "/Title") == "나의 보물찾기" && Find(HppHead + "/Icon0926") != null && Find(HppHead)?.GetComponent<Button>() != null,
                () => "머리 줄 「‹ 나의 보물찾기」 (" + TextOf(HppHead + "/Title") + ")");
            Check(() => TextOf(HppSec + "/Scroll/Viewport/Content/RecordBox/Nums/N0").Contains("<b>2</b>"), "쪽 안: 주최 기록 2");
            TsCheck(() => HppOpenRowOk(out _), () => { HppOpenRowOk(out string why); return "지금 열린 게임 — 긴 제목도 한 줄 · 「보기」 칸 · 카드 밖으로 안 나감 (" + why + ")"; });
            TsCheck(() => TopHit(HppCard + "/CloseButton").StartsWith("ClosePx0926") || TopHit(HppCard + "/CloseButton").StartsWith("CloseButton") || TopHit(HppCard + "/ShareLink0926").EndsWith("(그 칸)"),
                () => "쪽 위에서도 오른쪽 위 X(링크공유)가 맨 위 — X " + TopHit(HppCard + "/CloseButton") + " · 링크 " + TopHit(HppCard + "/ShareLink0926"));
            TsCheck(() => HppHeadClearOfX(out _), () => { HppHeadClearOfX(out string n); return "머리 줄이 모서리 X · 공유 줄 아래 (" + n + ")"; });

            // 3) 쪽 위에서 왼쪽 → 오른쪽으로 밀면 프로필 첫 쪽 (하단 탭 넘기기는 끼지 않는다)
            Action watch = () =>
            {
                if (R0926TabPager.Paging) hppPaged = true;
                var p = Find(HppSec) as RectTransform;
                if (p == null || !p.gameObject.activeInHierarchy) return;
                hppMaxX = Mathf.Max(hppMaxX, p.anchoredPosition.x);
                if (p.anchoredPosition.x > 1f) hppMoved = true;
            };
            Do(() => { hppPaged = hppMoved = false; hppMaxX = 0f; });
            TsSwipe(() => TsPoint(HppSec + "/Scroll/Viewport", 0.45f), 0.45f, 12, 0, watch, "hpp_swipe_mid");
            TsUntil(() => !R0926TabPager.Paging && hppPages != null && !hppPages.Moving && !Active(HppSec), 3f, watch, "밀어서 뒤로 — 자리 잡기");
            Sleep(0.3f);
            Shot("hpp_back");
            TsCheck(() => !hppPaged && hppMoved && !Active(HppSec) && HppHomeRest() && Active("FullProfilePanel"),
                () => $"쪽 위 오른쪽 밀기 → 쪽이 손가락을 따라 나가고(가장 많이 {hppMaxX:0}) 프로필 첫 쪽 · 하단 탭 넘기기 {(hppPaged ? "잡음" : "안 잡음")} ({HppState()})");

            // 4) 다시 열고 머리 줄 ‹
            Do(() => Click(HppCol));
            Wait(() => HppOpen(), 3f, "다시 열기");
            Do(() => Click(HppHead));
            Wait(() => !Active(HppSec) && HppHomeRest(), 3f, "머리 줄 ‹ → 첫 쪽");
            TsCheck(() => !Active(HppSec) && HppHomeRest(), () => "머리 줄 ‹ → 프로필 첫 쪽 (" + HppState() + ")");

            // 5) 쪽을 연 채 창을 닫았다 열면 첫 쪽부터
            Do(() => Click(HppCol));
            Wait(() => HppOpen(), 3f, "또 열기");
            Do(() => ProfileManager.Instance?.CloseFullProfile());
            Sleep(0.8f);
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active(HppCol), 6f, "프로필 다시");
            Sleep(0.5f);
            TsCheck(() => !Active(HppSec) && HppHomeRest(), () => "닫았다 다시 열면 첫 쪽부터 (" + HppState() + ")");

            // 6) 팔로잉 · 팔로워 — 오른쪽으로 밀기
            Do(() => ProfileManager.Instance?.followersButton?.onClick.Invoke());
            Wait(() => Active("FollowPanel") && FollowShowsFollowers() == true, 4f, "팔로워 창");
            Sleep(0.6f);
            Shot("hpp_followers");
            TsSwipe(HppFollowPoint, 0.4f, 10, 0, null, null);
            Sleep(0.8f);
            TsCheck(() => Active("FollowPanel") && FollowShowsFollowers() == false, () => "팔로워 칸에서 오른쪽으로 밀기 → 팔로잉 칸 (" + TsTabs() + ")");
            TsSwipe(HppFollowPoint, 0.4f, 10, 0, null, "hpp_follow_back_mid");
            Wait(() => !Active("FollowPanel") && Active("FullProfilePanel"), 3f, "팔로잉 칸에서 밀기 → 프로필");
            Sleep(0.4f);
            Shot("hpp_follow_back");
            TsCheck(() => !Active("FollowPanel") && Active("FullProfilePanel"), () => "팔로잉 칸에서 오른쪽으로 밀기 → 앞 화면(프로필) (" + TsTabs() + ")");

            // 끝 — 되돌리기
            Do(() =>
            {
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                if (tsLogin) { SfLogin(false); tsLogin = false; }
            });
            Do(() => ProfileManager.Instance?.CloseFullProfile());
            Sleep(0.6f);
            Do(() =>
            {
                R0926HuntApi.EditorFake = null;
                if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
                ptTouch = null;
                InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            });
        }

        private static KeyValuePair<long, string>? HppFake(string method, string path, string body)
        {
            string p = path;
            int q = p.IndexOf('?');
            if (q >= 0) p = p.Substring(0, q);
            if (method == "GET" && p.StartsWith("/api/hunts/profile/"))
            {
                string at = DateTime.UtcNow.AddDays(-3).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
                string first = DateTime.UtcNow.AddDays(-40).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'");
                return new KeyValuePair<long, string>(200,
                    "{\"ok\":true,\"suspended\":false,\"joined\":[],\"reviews\":[],"
                    + "\"host\":{\"hosted\":2,\"hosted_30d\":1,\"avg_participants\":4,\"last_at\":\"" + at + "\",\"first_at\":\"" + first + "\",\"open\":[" + HppLongOpen + "],\"rating\":3.8,\"raters\":3},"
                    + "\"me\":{\"is_me\":true,\"can_review\":[]}}");
            }
            return null;
        }

        // 12-05 검토 — 지금 열린 게임 줄: 마흔 자 가까운 제목이 한 줄로 넘쳐 「보기」 칸 밑 · 카드 밖까지 그렸다
        private const string HppLongTitle = "겨울방학 특집 우리 동네 한 바퀴 보물찾기 대회 시즌 두 번째 이야기";
        private static string HppLongOpen => "{\"id\":77,\"title\":\"" + HppLongTitle + "\",\"official\":true,\"status\":\"live\",\"ends_at\":\""
            + DateTime.UtcNow.AddHours(2).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'") + "\",\"participants\":12,\"winners_max\":3,\"found\":1}";

        // 그려진 제목이 한 줄 · 제목 칸 안 · 오른쪽 「보기」 칸보다 왼쪽 · 줄(카드) 안
        private static bool HppOpenRowOk(out string why)
        {
            why = "-";
            var sec = Find(HppSec);
            var row = sec != null ? BioFind(sec, "OpenRow(Clone)") as RectTransform : null;
            if (row == null) { why = "열린 게임 줄 없음"; return false; }
            var t = row.Find("Title")?.GetComponent<Text>();
            var badge = row.Find("Badge") as RectTransform;
            if (t == null || badge == null) { why = "제목 · 「보기」 칸 없음"; return false; }
            var gen = t.cachedTextGenerator;
            float ppu = Mathf.Max(0.01f, t.pixelsPerUnit), right = float.MinValue;
            var chars = gen.characters;
            int n = Mathf.Min(gen.characterCountVisible, chars.Count);
            for (int i = 0; i < n; i++) right = Mathf.Max(right, (chars[i].cursorPos.x + chars[i].charWidth) / ppu);
            float textR = t.rectTransform.TransformPoint(new Vector3(right, 0f, 0f)).x;
            var bc = new Vector3[4]; badge.GetWorldCorners(bc);
            var rc = new Vector3[4]; row.GetWorldCorners(rc);
            var tc = new Vector3[4]; t.rectTransform.GetWorldCorners(tc);
            float fs = t.resizeTextForBestFit ? gen.fontSizeUsedForBestFit / ppu : t.fontSize;
            why = $"{gen.lineCount}줄 · 글씨 {fs:0} · 글 끝 {textR:0} · 제목 칸 끝 {tc[2].x:0} · 「보기」 왼쪽 {bc[0].x:0} · 줄 끝 {rc[2].x:0}";
            return n > 0 && gen.lineCount == 1 && textR <= tc[2].x + 1f && textR < bc[0].x && textR < rc[2].x;
        }

        private static float HppX(string path) { var r = Find(path) as RectTransform; return r != null ? r.anchoredPosition.x : float.NaN; }
        private static float HppAlpha(string path) { var g = Find(path)?.GetComponent<CanvasGroup>(); return g != null ? g.alpha : 1f; }
        private static bool HppTouch(string path) { var g = Find(path)?.GetComponent<CanvasGroup>(); return g == null || g.blocksRaycasts; }

        private static bool HppHomeRest() =>
            Mathf.Abs(HppX(HppCard + "/TopPanel")) < 0.5f && Mathf.Abs(HppX(HppCard + "/BottomPanel")) < 0.5f
            && HppAlpha(HppCard + "/TopPanel") > 0.99f && HppAlpha(HppCard + "/BottomPanel") > 0.99f && HppTouch(HppCard + "/TopPanel") && HppTouch(HppCard + "/BottomPanel");

        private static bool HppOpen()
        {
            var card = Find(HppCard) as RectTransform;
            if (card == null || hppPages == null || !Active(HppSec) || hppPages.Moving) return false;
            float w = card.rect.width;
            return Mathf.Abs(HppX(HppSec)) < 0.5f && HppX(HppCard + "/TopPanel") < -w * 0.95f && HppX(HppCard + "/BottomPanel") < -w * 0.95f
                   && HppAlpha(HppCard + "/TopPanel") < 0.01f && HppAlpha(HppCard + "/BottomPanel") < 0.01f && !HppTouch(HppCard + "/TopPanel") && !HppTouch(HppCard + "/BottomPanel");
        }

        private static string HppState() =>
            $"쪽 {(Active(HppSec) ? "켜짐 x " + HppX(HppSec).ToString("0") : "꺼짐")} · Top x {HppX(HppCard + "/TopPanel"):0} α {HppAlpha(HppCard + "/TopPanel"):0.00} · Bottom x {HppX(HppCard + "/BottomPanel"):0} α {HppAlpha(HppCard + "/BottomPanel"):0.00}";

        // 머리 줄이 모서리 X · 공유 동그라미 줄 아래 (내 프로필은 X 가 왼쪽 위 — ‹ 와 같은 쪽)
        private static bool HppHeadClearOfX(out string note)
        {
            note = "-";
            var h = Find(HppHead) as RectTransform;
            var x = Find(HppCard + "/CloseButton") as RectTransform;
            var sh = Find(HppCard + "/ShareLink0926") as RectTransform;
            if (h == null || x == null) return false;
            Rect a = ScreenRect(h), b = ScreenRect(x);
            float low = b.yMin;
            if (sh != null && sh.gameObject.activeInHierarchy) low = Mathf.Min(low, ScreenRect(sh).yMin);
            note = $"머리 줄 위 {a.yMax:0} · 아래 {a.yMin:0} · 모서리 단추 아래 끝 {low:0} · X {(b.center.x < Screen.width / 2f ? "왼쪽" : "오른쪽")}";
            return a.yMax <= low + 1f;
        }

        private static Vector2? HppFollowPoint()
        {
            var sr = FollowManager.Instance != null ? FollowManager.Instance.scrollRect : null;
            if (sr == null || !sr.gameObject.activeInHierarchy) { log.Add("  손가락 자리: 팔로우 목록 없음"); return null; }
            var r = ScreenRect((RectTransform)sr.transform);
            return new Vector2(r.xMin + r.width * 0.2f, r.center.y);
        }

        private static bool? FollowShowsFollowers()
        {
            var fm = FollowManager.Instance;
            if (fm == null) return null;
            var f = typeof(FollowManager).GetField("showingFollowers", NPI);
            return f != null ? (bool?)(bool)f.GetValue(fm) : null;
        }
    }
}
