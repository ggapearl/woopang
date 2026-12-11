using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Redesign0926
{
    /// <summary>
    /// 12-01 프로필 「링크공유」 시험 (profileshare) — 11-30 대표님 「'프로필' 탭 우측상단 x버튼 없애고 '링크공유' 버튼으로 바꾸자 … 'ㅇㅇㅇ님과 함께 숨은장소를 발견해요♥'」.
    /// 내 프로필: X 자리에 「링크공유」(X 는 투명 · 안 눌림 · 켜진 채) → 누르면 서버 답(가짜)의 글 + 링크를 공유 창으로 · 서버가 실패하면 안내만.
    /// 뒤로가기 · 도크 X 로 그대로 닫힌다. 남의 프로필: X 그대로 · 「링크공유」 숨김.
    /// 공유 링크로 열기(가짜 서버) — 내 링크면 내 프로필 · 남이면 그 프로필(덮인 창은 닫고) · 없는 링크면 보던 화면 그대로 안내만 ·
    /// 같은 링크가 두 길로 와도 한 번 · 로그인 전이면 로그인 안내 뒤 로그인하면 이어서.
    /// 운영 서버에 쓰지 않는다 — 공유 · 링크 찾기 · 프로필은 에디터 가짜, 나머지는 닿지 않는 주소로.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string PsShare = "FullProfilePanel/Content/ShareLink0926";
        private const string PsGuide = "FullProfilePanel/Content/GuideTop0926";
        private const string PsClose = "FullProfilePanel/Content/CloseButton";
        private const string PsDockX = "FullProfilePanel/DockMirror0926/ProfileToggle0926";
        private const string PsTokMine = "MineTok12345_ab", PsTokOther = "OtherTok-678_cd", PsTokGone = "GoneTok999999zz";
        private const string PsOther = "ps_other_user";
        private const string PsUrl = "https://woopang.com/u/MineTok12345_ab?v=1a2b3c4d";
        private static bool psLogin;
        private static int psResolves;

        private static void PlanProfileShare()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(1.0f);
            Do(() =>
            {
                SessionState.SetBool(LoginReadyKey, true);   // 플레이를 끄면 덜어 둔 로그인 저장값을 되돌린다
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                P2PManager.EditorBase = NmDeadStub;
                FirebaseNotification.EditorBase = NmDeadStub;
                R0926HuntApi.EditorBase = NmDeadStub;
                R0926Nearby.EditorBase = NmDeadStub;
                R0926FriendsMap.EditorBase = NmDeadStub;
                CommentManager.EditorBase = NmDeadStub;
                SfLogin(true);
                psLogin = true;
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ProfileManager.Instance?.EditorForgetMine();
                ProfileManager.EditorProfile = id => id == PsOther ? new ProfileData { id = PsOther, username = "다른 사람" } : null;
                R0926Share.EditorLast = null;
                R0926ProfileShare.EditorReply = () => (200, "{\"ok\":true,\"token\":\"" + PsTokMine + "\",\"url\":\"" + PsUrl + "\",\"text\":\"" + SfMe + "님과 함께 숨은장소를 발견해요♥\"}");
                psResolves = 0;
                R0926HuntPush.EditorResolve = tok =>
                {
                    psResolves++;
                    if (tok == PsTokMine) return (200, "{\"ok\":true,\"user_id\":\"" + SfMe + "\"}");
                    if (tok == PsTokOther) return (200, "{\"ok\":true,\"user_id\":\"" + PsOther + "\"}");
                    return (404, "{\"ok\":false,\"error\":\"not_found\"}");
                };
            });
            Check(() => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn && LoginManager.Instance.CurrentUser.id == SfMe, "준비: 시험 아이디 (로그인 이벤트 없이 · 서버는 가짜/닿지 않는 주소)");
            Check(() => ProfileManager.Instance != null && ProfileManager.Instance.shareLink != null && Find(PsClose)?.GetComponent<CanvasGroup>() != null,
                "준비: ProfileManager.shareLink · X 의 CanvasGroup 이 이어져 있다");

            // 1) 링크 읽기 — 서버 profile_share._TOKEN 과 같은 규칙
            Check(() => R0926HuntPush.TryParseProfileLink("woopang://profile?t=" + PsTokMine, out var t) && t == PsTokMine, "링크 읽기: woopang://profile?t=<토큰>");
            Check(() => R0926HuntPush.TryParseProfileLink(PsUrl, out var t) && t == PsTokMine, "링크 읽기: https://woopang.com/u/<토큰>?v=…");
            Check(() => R0926HuntPush.TryParseProfileLink("https://www.woopang.com/u/" + PsTokOther + "/", out var t) && t == PsTokOther, "링크 읽기: www · 끝의 / · - _ 섞인 토큰");
            Check(() => !R0926HuntPush.TryParseProfileLink("https://woopang.com/u/short", out _)
                        && !R0926HuntPush.TryParseProfileLink("https://woopang.com/u/" + PsTokMine + "/og.jpg", out _)
                        && !R0926HuntPush.TryParseProfileLink("https://evil.example/u/" + PsTokMine, out _)
                        && !R0926HuntPush.TryParseProfileLink("woopang://hunt?id=3", out _)
                        && !R0926HuntPush.TryParseProfileLink("woopang://profile?t=Ab%3Cscript%3E123456", out _)
                        && !R0926HuntPush.TryParseProfileLink("woopang://profile", out _),
                "링크 읽기: 짧은 토큰 · 그림 주소 · 다른 사이트 · 보물찾기 링크 · 이상한 글자 · 토큰 없음은 아니다");
            Check(() => !R0926HuntPush.TryParseLink("woopang://profile?t=" + PsTokMine, out _, out _), "보물찾기 링크 읽기는 프로필 링크를 받지 않는다 (먼저 읽는 쪽)");

            // 2) 내 프로필 — X 자리에 「링크공유」
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active("FullProfilePanel"), 3f, "내 프로필 열림");
            Sleep(0.8f);
            Check(() => Active(PsShare), "내 프로필: 「링크공유」 보임");
            // 12-01 대표님 「x표시 없애달라고 한 거 모달의 좌측상단에 위치하도록」 — X 는 왼쪽 위에 보이고 눌린다
            DfLive(() => PsCloseShown() && PsCloseSide() < 0, () => "내 프로필: X 는 왼쪽 위 · 보이고 눌린다 (" + PsCloseState() + " · 쪽 " + PsCloseSide() + ")");
            DfLive(() => PsSameSpot(out _), () => { PsSameSpot(out string why); return "「링크공유」 오른쪽 여백 = X 왼쪽 여백 · 같은 줄 (" + why + ")"; });
            DfLive(() => PsCloseClear(out _), () => { PsCloseClear(out string why); return "왼쪽 위 X 가 사진 · 아이디와 안 겹친다 (" + why + ")"; });
            DfLive(() => PsClear(out _), () => { PsClear(out string why); return "「링크공유」 가 카드 안 · 사진 · 아이디와 겹치지 않는다 (" + why + ")"; });
            Shot("profileshare_mine");

            // 3) 누르면 공유 창 — 글 + 링크 (카톡은 링크의 미리보기 카드를 붙인다)
            Do(() => { R0926Share.EditorLast = null; Click(PsShare); });
            Sleep(0.2f);
            DfLive(() => R0926Share.EditorLast == SfMe + "님과 함께 숨은장소를 발견해요♥\n" + PsUrl,
                () => "누르면 공유 창에 「…님과 함께 숨은장소를 발견해요♥」 + 링크 (보낸 글 「" + (R0926Share.EditorLast ?? "-").Replace("\n", " ⏎ ") + "」)");

            // 4) 서버가 실패하면 — 공유 창 없이 안내만
            Do(() =>
            {
                R0926Share.EditorLast = null;
                R0926ProfileShare.EditorReply = () => (500, "{}");
                Click(PsShare);
            });
            Sleep(0.3f);
            Check(() => R0926Share.EditorLast == null && PsToast("링크를 만들지 못했어요"), "서버가 실패하면 — 공유 창 없이 「링크를 만들지 못했어요」");
            Shot("profileshare_fail");
            Do(() => R0926ProfileShare.EditorReply = () => (200, "{\"ok\":true,\"url\":\"" + PsUrl + "\",\"text\":\"" + SfMe + "님과 함께 숨은장소를 발견해요♥\"}"));

            // 5) 프로필 편집 시트를 열면 — 「링크공유」 가 시트 위로 비치지 않는지 (그림으로 본다)
            Do(() => ProfileManager.Instance?.editProfileButton?.onClick.Invoke());
            Sleep(0.8f);
            Shot("profileshare_edit");
            Back();
            Sleep(0.8f);

            // 5-1) 왼쪽 위로 옮긴 X 를 누르면 닫힌다 (12-04)
            Do(() => { if (!Active("FullProfilePanel")) Click("Dock0926/MiniProfile"); });
            Sleep(0.6f);
            Do(() => Click(PsClose));
            Wait(() => !Active("FullProfilePanel"), 2f, "왼쪽 위 X 로 닫힘");
            Check(() => !Active("FullProfilePanel"), "내 프로필: 왼쪽 위 X 를 누르면 닫힌다");
            Sleep(0.4f);

            // 6) 닫기 — 뒤로가기 · 도크 X 로도 닫힌다
            Do(() => { if (!Active("FullProfilePanel")) Click("Dock0926/MiniProfile"); });
            Sleep(0.6f);
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "뒤로가기로 닫힘");
            Check(() => !Active("FullProfilePanel"), "뒤로가기 — 내 프로필이 닫힌다 (X 가 투명해도)");
            Sleep(0.4f);
            Do(() => Click("Dock0926/MiniProfile"));
            Sleep(0.8f);
            Do(() => Find(PsDockX)?.GetComponent<R0926CloseProxy>()?.Run());
            Wait(() => !Active("FullProfilePanel"), 2f, "도크 X 로 닫힘");
            Check(() => !Active("FullProfilePanel"), "도크 X — 내 프로필이 닫힌다");
            Sleep(0.4f);

            // 7) 남의 프로필 — 12-09 대표님 「다른 사람 프로필 열었을 때 상대방이 위치공개 중이며 팔로우버튼 만들어줘. (우측상단 / 공유버튼 좌측)
            //    그리고 우측상단에 공유버튼 만들어서 다른사람에게 공유할 수 있도록 해줘. x버튼은 좌측위로 옮기고」
            //    (가) 위치를 공개하지 않은(내게 안 보이는) 사람 — X 왼쪽 위 · 공유 오른쪽 위 · 팔로우 동그라미 없음
            Do(() => ProfileManager.Instance?.ShowProfile(PsOther));
            Wait(() => Active("FullProfilePanel"), 2f, "남의 프로필 열림");
            Sleep(0.8f);
            Check(() => Active(PsShare), "남의 프로필: 오른쪽 위 공유 동그라미 보임 (12-09)");
            DfLive(() => PsCloseShown() && PsCloseSide() < 0, () => "남의 프로필: X 는 왼쪽 위 · 보이고 눌린다 (" + PsCloseState() + " · 쪽 " + PsCloseSide() + ")");
            DfLive(() => PsSameSpot(out _), () => { PsSameSpot(out string why); return "남의 프로필: 공유 오른쪽 여백 = X 왼쪽 여백 · 같은 줄 (" + why + ")"; });
            Check(() => !Active(PsGuide), "위치를 공개하지 않은 사람 — 길안내 동그라미 없음");
            Do(() => { R0926Share.EditorLast = null; R0926ProfileShare.EditorAskedFor = null; Click(PsShare); });
            Sleep(0.2f);
            DfLive(() => R0926ProfileShare.EditorAskedFor == PsOther && R0926Share.EditorLast != null,
                () => $"남의 프로필 공유 — 그 사람 링크를 달라고 한다 (보낸 아이디 「{R0926ProfileShare.EditorAskedFor ?? "-"}」 · 공유 창 {(R0926Share.EditorLast != null ? "열림" : "없음")})");
            Shot("profileshare_other");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "남의 프로필 닫힘");
            Sleep(0.4f);

            //    (나) 위치를 공개해 근처 사람 목록에 온 사람 — 공유 왼쪽에 길안내 동그라미 (12-11 대표님 「'팔로우' 버튼은 길안내 버튼을 말한거였어」)
            //         누르면 프로필이 닫히고 그 사람을 따라가는 길안내 (R0926GuideArrow.GuidePerson)
            Do(() =>
            {
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();   // 에디터 가상 사용자가 목록을 덮어쓰지 않게
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                var pm = P2PManager.Instance;
                if (pm == null || VirtualLocation.Instance == null) return;
                double la = VirtualLocation.Instance.Latitude + 30 / 111320.0, lo = VirtualLocation.Instance.Longitude;
                pm.InjectTestUsersData(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                    "{{\"users\":[{{\"user_id\":\"{0}\",\"username\":\"다른 사람\",\"latitude\":{1:0.0000000},\"longitude\":{2:0.0000000},\"altitude\":0,\"avatar_url\":\"\",\"avatar_glb_url\":\"\",\"distance\":30.0,\"visibility_mode\":\"public\"}}]}}",
                    PsOther, la, lo));
                ProfileManager.Instance?.ShowProfile(PsOther);
            });
            Wait(() => Active("FullProfilePanel") && Active(PsGuide), 4f, "길안내 동그라미");
            Sleep(0.4f);
            Check(() =>
            {
                var ic = Find(PsGuide + "/Disc/Icon")?.GetComponent<UnityEngine.UI.Image>();
                log.Add($"  길안내 그림 {(ic != null && ic.sprite != null ? ic.sprite.name : "없음")} · 돌림 {(ic != null ? ic.rectTransform.localEulerAngles.z : 0f):0}° · 옛 팔로우 동그라미 {(Find("FullProfilePanel/Content/FollowTop0926") != null ? "남아 있음" : "없음")}");
                return R0926ProfileShare.LocationOpen(PsOther) && Active(PsGuide) && ic != null && ic.sprite != null && ic.sprite.name == "r0926_i_navarrow"
                       && Find("FullProfilePanel/Content/FollowTop0926") == null;
            }, "위치공개 중인 사람 — 공유 왼쪽에 길안내 동그라미 (장소 상세 「길안내」와 같은 화살표) · 팔로우 동그라미는 없앰");
            DfLive(() => PsGuideSpot(out _), () => { PsGuideSpot(out string why); return "길안내 동그라미: 공유와 같은 줄 · 공유 왼쪽 · 누르는 자리 안 겹침 · 사진 · 아이디와 안 겹침 (" + why + ")"; });
            Shot("profileshare_guide");
            Do(() => { R0926GuideArrow.EditorForceAr = true; Click(PsGuide); });
            Wait(() => !Active("FullProfilePanel"), 3f, "길안내 — 프로필 닫힘");
            Sleep(0.8f);
            Check(() =>
            {
                var ga = R0926GuideArrow.Instance;
                log.Add($"  누른 뒤: 프로필 {(Active("FullProfilePanel") ? "열림" : "닫힘")} · 안내 {(ga != null && ga.EditorGuiding ? "중" : "없음")} · 따라가는 사람 {ga?.EditorPerson ?? "없음"} · 글 「{ga?.EditorLabel}」 · 열린 창 {OpenPanels()}");
                return !Active("FullProfilePanel") && ga != null && ga.EditorGuiding && ga.EditorPerson == PsOther && !Active("ListPanel");
            }, "길안내를 누르면 — 프로필이 닫히고 그 사람을 따라가는 길안내 (AR 화면 아래 화살표)");
            Shot("profileshare_guide_started");
            Do(() => { R0926GuideArrow.Stop(); R0926GuideArrow.EditorForceAr = false; });
            Do(() => P2PManager.Instance?.RemoveTestUserAvatar(PsOther));
            Sleep(0.4f);

            // 8) 공유 링크로 열기 — 내 링크: 덮인 목록을 닫고 내 프로필
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.9f);
            Do(() => { psResolves = 0; R0926HuntPush.OpenProfileLink("woopang://profile?t=" + PsTokMine); R0926HuntPush.OpenProfileLink(PsUrl); });   // 같은 링크가 두 길로 (앱을 연 주소 · 링크)
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing != null, 6f, "링크 → 내 프로필");
            Sleep(0.6f);
            DfLive(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == SfMe && !Active("ListPanel"),
                () => $"내 링크 — 덮인 목록을 닫고 내 프로필 (열린 창 {OpenPanels()} · 보이는 프로필 {ProfileManager.Instance?.EditorShowing?.id ?? "-"})");
            Check(() => Active(PsShare) && !Active(PsGuide), "  └ 링크로 연 내 프로필에도 공유 동그라미 · 길안내 동그라미는 없음");
            DfLive(() => psResolves == 1, () => $"같은 링크가 두 길로 와도 한 번만 찾는다 (찾은 횟수 {psResolves})");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "닫힘");
            Sleep(0.4f);

            // 9) 남의 링크 — 그 사람 프로필
            Do(() => R0926HuntPush.OpenProfileLink("https://www.woopang.com/u/" + PsTokOther));
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing != null, 6f, "링크 → 남의 프로필");
            Sleep(0.5f);
            DfLive(() => ProfileManager.Instance.EditorShowing?.id == PsOther && Active(PsShare),
                () => $"남의 링크 — 그 사람 프로필 · 공유 동그라미 (보이는 프로필 {ProfileManager.Instance?.EditorShowing?.id ?? "-"})");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "닫힘");
            Sleep(0.4f);

            // 10) 없는 링크 — 보던 목록은 그대로 · 안내만
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.9f);
            Do(() => R0926HuntPush.OpenProfileLink("woopang://profile?t=" + PsTokGone));
            Wait(() => PsToast("링크를 찾을 수 없어요"), 6f, "없는 링크 안내");
            DfLive(() => PsToast("링크를 찾을 수 없어요") && Active("ListPanel") && !Active("FullProfilePanel"),
                () => $"없는 링크 — 보던 목록 그대로 · 「링크를 찾을 수 없어요」 (열린 창 {OpenPanels()})");
            Shot("profileshare_gone");
            Back();
            Sleep(0.9f);

            // 11) 로그인 전 — 로그인 안내 · 로그인하면 이어서 내 프로필
            Do(() => { SfLogin(false); psLogin = false; });
            Check(() => !R0926HuntApi.CanCall, "로그아웃 상태로 (시험 아이디를 뺐다)");
            Do(() => R0926HuntPush.OpenProfileLink("woopang://profile?t=" + PsTokMine + "&x=1"));
            Wait(() => Active("LoginPromptPanel"), 14f, "로그인 안내");   // 자동 로그인을 8초 기다린 뒤
            DfLive(() => Active("LoginPromptPanel") && !Active("FullProfilePanel"), () => $"로그인 전 — 로그인 안내 (열린 창 {OpenPanels()})");
            Shot("profileshare_login");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });   // 웹 로그인으로 나간 것처럼 안내는 닫힌다
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Sleep(0.6f);
            Do(() => { SfLogin(true); psLogin = true; });
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing != null, 6f, "로그인 뒤 이어서");
            Sleep(0.5f);
            DfLive(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == SfMe,
                () => $"로그인하면 — 기다리던 링크로 이어서 내 프로필 (열린 창 {OpenPanels()})");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "닫힘");
            Sleep(0.4f);

            // 끝 — 가짜를 떼고 원래대로
            Do(() =>
            {
                R0926ProfileShare.EditorReply = null;
                R0926HuntPush.EditorResolve = null;
                ProfileManager.EditorProfile = null;
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                R0926Share.EditorLast = null;
                if (psLogin) { SfLogin(false); psLogin = false; }
                log.Add("  끝: 열린 창 " + OpenPanels());
            });
        }

        private static CanvasGroup PsCloseGroup() => Find(PsClose)?.GetComponent<CanvasGroup>();

        // 길안내 동그라미 — 공유와 같은 줄 · 공유 왼쪽 · 누르는 자리가 공유와 안 겹침 · 사진 · 아이디와 안 겹침 · 카드 안
        private static bool PsGuideSpot(out string why)
        {
            why = "-";
            var f = Find(PsGuide) as RectTransform;
            var sh = Find(PsShare) as RectTransform;
            var card = Find("FullProfilePanel/Content") as RectTransform;
            if (f == null || sh == null || card == null) return false;
            var a = PsRect(f); var b = PsRect(sh); var k = PsRect(card);
            var fd = f.Find("Disc") as RectTransform;
            var d = fd != null ? PsRect(fd) : a;
            bool row = Mathf.Abs(a.center.y - b.center.y) < 2f, left = a.center.x < b.center.x, apart = a.xMax <= b.xMin + 1f;
            bool inside = d.xMin >= k.xMin && d.xMax <= k.xMax && d.yMin >= k.yMin && d.yMax <= k.yMax;
            var hits = new System.Collections.Generic.List<string>();
            foreach (var n in new[] { "AvatarMask", "AvatarOutline", "UsernameText" })
            {
                Transform t = null;
                foreach (var tr in card.GetComponentsInChildren<Transform>(false)) if (tr.name == n) { t = tr; break; }
                if (t is RectTransform rt && rt.gameObject.activeInHierarchy && PsRect(rt).Overlaps(d)) hits.Add(n);
            }
            why = $"같은 줄 {row} · 왼쪽 {left} · 누름 자리 사이 {b.xMin - a.xMax:0}px · 카드 안 {inside}" + (hits.Count > 0 ? " · 겹침 " + string.Join(",", hits) : "");
            return row && left && apart && inside && hits.Count == 0;
        }

        private static string PsCloseState()
        {
            var g = PsCloseGroup();
            var b = Find(PsClose)?.GetComponent<UnityEngine.UI.Button>();
            return g == null || b == null ? "X 없음" : $"투명도 {g.alpha:0.00} · 누름 받기 {g.blocksRaycasts} · 켜짐 {b.gameObject.activeInHierarchy} · 버튼 {b.interactable}";
        }

        // X 가 카드의 어느 쪽인가 — 왼쪽 -1 · 오른쪽 1 · 모름 0
        private static int PsCloseSide()
        {
            var c = Find(PsClose) as RectTransform;
            var card = Find("FullProfilePanel/Content") as RectTransform;
            if (c == null || card == null) return 0;
            var a = PsRect(c); var k = PsRect(card);
            return a.center.x < k.center.x - 1f ? -1 : a.center.x > k.center.x + 1f ? 1 : 0;
        }

        private static bool PsCloseClear(out string why)
        {
            why = "-";
            var c = Find(PsClose) as RectTransform;
            var card = Find("FullProfilePanel/Content") as RectTransform;
            if (c == null || card == null) return false;
            var a = PsRect(c); var k = PsRect(card);
            bool inside = a.xMin >= k.xMin && a.xMax <= k.xMax && a.yMin >= k.yMin && a.yMax <= k.yMax;
            var hits = new System.Collections.Generic.List<string>();
            foreach (var n in new[] { "AvatarMask", "AvatarOutline", "UsernameText", "VisibilityStatusText" })
            {
                Transform t = null;
                foreach (var tr in card.GetComponentsInChildren<Transform>(false)) if (tr.name == n) { t = tr; break; }
                if (t is RectTransform rt && rt.gameObject.activeInHierarchy && PsRect(rt).Overlaps(a)) hits.Add(n);
            }
            why = (inside ? "카드 안" : "카드 밖으로 나감") + (hits.Count > 0 ? " · 겹침 " + string.Join(",", hits) : " · 겹침 없음");
            return inside && hits.Count == 0;
        }

        private static bool PsCloseShown()
        {
            var g = PsCloseGroup();
            var b = Find(PsClose)?.GetComponent<UnityEngine.UI.Button>();
            return g != null && b != null && g.alpha == 1f && g.blocksRaycasts && b.gameObject.activeInHierarchy && b.interactable;
        }

        // 캔버스 단위로 — 「링크공유」 오른쪽 여백이 (왼쪽 위로 옮긴) X 의 왼쪽 여백과 같고 높이 가운데가 같은 줄인지
        private static bool PsSameSpot(out string why)
        {
            why = "-";
            var s = Find(PsShare) as RectTransform;
            var c = Find(PsClose) as RectTransform;
            var card = Find("FullProfilePanel/Content") as RectTransform;
            if (s == null || c == null || card == null) return false;
            var a = PsRect(s); var b = PsRect(c); var k = PsRect(card);
            float dr = Mathf.Abs((k.xMax - a.xMax) - (b.xMin - k.xMin)), dy = Mathf.Abs(a.center.y - b.center.y);
            why = $"여백 차이 {dr:0.0} · 가운데 높이 차이 {dy:0.0} · 알약 {a.width:0}×{a.height:0}";
            return dr < 1.5f && dy < 1.5f;
        }

        private static bool PsClear(out string why)
        {
            why = "-";
            var s = Find(PsShare) as RectTransform;
            var card = Find("FullProfilePanel/Content") as RectTransform;
            if (s == null || card == null) return false;
            var a = PsRect(s); var k = PsRect(card);
            bool inside = a.xMin >= k.xMin && a.xMax <= k.xMax && a.yMin >= k.yMin && a.yMax <= k.yMax;
            var hits = new System.Collections.Generic.List<string>();
            foreach (var n in new[] { "AvatarMask", "AvatarOutline", "UsernameText", "VisibilityStatusText" })
            {
                Transform t = null;
                foreach (var tr in card.GetComponentsInChildren<Transform>(false)) if (tr.name == n) { t = tr; break; }
                if (t is RectTransform rt && rt.gameObject.activeInHierarchy && PsRect(rt).Overlaps(a)) hits.Add(n);
            }
            why = (inside ? "카드 안" : "카드 밖으로 나감") + (hits.Count > 0 ? " · 겹침 " + string.Join(",", hits) : " · 겹침 없음");
            return inside && hits.Count == 0;
        }

        private static Rect PsRect(RectTransform rt)
        {
            var w = new Vector3[4];
            rt.GetWorldCorners(w);
            var root = CanvasRoot();
            float k = root != null ? Mathf.Max(root.lossyScale.x, 1e-6f) : 1f;
            return Rect.MinMaxRect(w[0].x / k, w[0].y / k, w[2].x / k, w[2].y / k);
        }
        // 토스트 글 찾기는 PsToast (Redesign0926PlayTest.cs — 화면에 떠 있는 알약의 글)
    }
}
