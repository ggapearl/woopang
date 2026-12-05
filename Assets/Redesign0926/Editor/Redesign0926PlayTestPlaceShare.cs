using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Redesign0926
{
    /// <summary>
    /// 12-04 장소 「공유」 시험 (placeshare) — 12-01 대표님 「'근처장소' 모달 발생했을 경우에도(모달탭 말고) 해당 모달에서 좌측상단에 x표시, 우측상단에 공유 버튼 만들어서
    /// 해당 오브젝트를 공유해서 링크로 보내줄 수 있도록 해줘. 그리고 링크를 통해 앱으로 이동햇을 경우에는 해당 거리와 가까이있지 않음에도 불구하고 더블탭으로 열린 상태의 모습이 보일 수 있도록 하자」.
    /// 근처 카드: 왼쪽 위 X · 오른쪽 위 「공유」(같은 줄 · 같은 여백) → 누르면 서버 답(가짜)의 글 + 링크를 공유 창으로 · 실패 · 로그인 전.
    /// 링크로 열기(가짜 서버): 멀리 있는 우팡 장소 · 가게 · 교통 = 대리 창 · AR 에 떠 있는 곳 = 그 오브젝트의 창 · 덮인 목록은 닫는다 ·
    /// 없는 링크면 보던 화면 그대로 안내만 · 같은 링크가 두 길로 와도 한 번 · 로그인 없이도 열린다 · 가로 화면.
    /// 운영 서버에 쓰지 않는다 — 링크 만들기 · 풀기 · 장소 자료는 에디터 가짜, 나머지는 닿지 않는 주소로.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string PlsTokFar = "FarPlace12345_ab", PlsTokFar2 = "FarPlace67890_cd", PlsTokFar3 = "FarPlace24680_ef";
        private const string PlsTokNear = "NearPlace1234_gh", PlsTokStore = "StorePlace123_ij", PlsTokFac = "FacPlace12345_kl", PlsTokGone = "GonePlace9999_zz";
        private const string PlsFarName = "멀리 있는 시험 장소", PlsStoreName = "시험 가게", PlsFacName = "시험역";
        private const string PlsUrl = "https://woopang.com/p/ShareTok1234_xy";
        private const string PlsText = "pdnom님이 발견한 장소 ‘시험’ - 우팡에서 함께해요♥";
        private const string PlsGuestText = "시험 - 우팡에서 함께해요♥";
        private static bool plsLogin;
        private static int plsResolves;
        private static string plsBody;
        private static string plsNearId, plsNearName;
        private static Func<string, (long, string)> plsReply;

        private static void PlanPlaceShare()
        {
            GameObject a = null;
            DoubleTap3D dtA = null;
            int shared0 = 0, kList = -1;
            string wantList = null;
            Func<bool> infoOpen = () => DoubleTap3D.Shown != null && DoubleTap3D.Shown.fullscreenCanvasGroup != null && DoubleTap3D.Shown.fullscreenCanvasGroup.gameObject.activeSelf;
            Func<string> shownName = () => DoubleTap3D.Shown != null ? DoubleTap3D.Shown.GetName() : "-";
            Action closeInfo = () => { var s = DoubleTap3D.Shown; if (s != null && s.closeButton != null) s.closeButton.onClick.Invoke(); };

            NmBoot(true, true);
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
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
                R0926NearModal.EditorFoundLife = 0f;   // 「발견한 장소」 5초 뒤 저절로 사라짐(12-03)은 끄고 — 카드를 오래 두고 본다
                SfLogin(true);
                plsLogin = true;
                R0926Share.EditorLast = null;
                plsBody = null;
                plsResolves = 0;
                plsReply = body => (200, "{\"ok\":true,\"token\":\"ShareTok1234_xy\",\"url\":\"" + PlsUrl + "\",\"text\":\"" + PlsText + "\"}");
                R0926PlaceLink.EditorShare = body => { plsBody = body; return plsReply(body); };
                R0926PlaceLink.EditorGet = PlsGet;
            });
            Check(() => LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn && R0926HuntApi.CanCall, "준비: 시험 아이디 (서버는 가짜/닿지 않는 주소)");

            // 1) 링크 읽기 — 서버 place_share._TOKEN 과 같은 규칙
            Check(() => R0926PlaceLink.TryParse("woopang://place?t=" + PlsTokFar, out var t) && t == PlsTokFar, "링크 읽기: woopang://place?t=<토큰>");
            Check(() => R0926PlaceLink.TryParse("https://woopang.com/p/" + PlsTokFar + "?v=1", out var t) && t == PlsTokFar, "링크 읽기: https://woopang.com/p/<토큰>?v=…");
            Check(() => R0926PlaceLink.TryParse("https://www.woopang.com/p/" + PlsTokFac + "/", out var t) && t == PlsTokFac, "링크 읽기: www · 끝의 / · - _ 섞인 토큰");
            Check(() => !R0926PlaceLink.TryParse("https://woopang.com/p/short", out _)
                        && !R0926PlaceLink.TryParse("https://woopang.com/p/" + PlsTokFar + "/og.jpg", out _)
                        && !R0926PlaceLink.TryParse("https://evil.example/p/" + PlsTokFar, out _)
                        && !R0926PlaceLink.TryParse("woopang://profile?t=" + PlsTokFar, out _)
                        && !R0926PlaceLink.TryParse("woopang://place?t=Ab%3Cscript%3E123456", out _)
                        && !R0926PlaceLink.TryParse("woopang://place", out _),
                "링크 읽기: 짧은 토큰 · 그림 주소 · 다른 사이트 · 프로필 링크 · 이상한 글자 · 토큰 없음은 아니다");
            Check(() => !R0926HuntPush.TryParseLink("woopang://place?t=" + PlsTokFar, out _, out _) && !R0926HuntPush.TryParseProfileLink("woopang://place?t=" + PlsTokFar, out _)
                        && !R0926HuntPush.OpenPlaceLink("woopang://profile?t=MineTok12345_ab"),
                "보물찾기 · 프로필 링크 읽기는 장소 링크를 받지 않고, 장소 링크 열기는 프로필 링크를 받지 않는다");

            // 2) 무엇을 공유하나 — 자료 종류마다 (서버 _check_* 와 같은 이름)
            Check(() => R0926PlaceLink.FromData(new PlaceData { id = 42 }, out var r) && r.kind == "pl" && r.id == "42" && !r.hasPos, "우팡 장소 → pl · 번호");
            Check(() => R0926PlaceLink.FromData(new StoreData { id = "st_77", lat = 37.5, lon = 127.0 }, out var r) && r.kind == "st" && r.id == "st_77" && r.hasPos, "가게 → st · st_번호 · 자리");
            Check(() => R0926PlaceLink.FromData(new FacilityData { type = "subway", name = "강남", latitude = 37.49, longitude = 127.02 }, out var r) && r.kind == "fac" && r.id == "subway:강남" && r.hasPos, "교통 → fac · 종류:이름 · 자리");
            Check(() => R0926PlaceLink.FromData(new TourPlaceData { contentid = "1234", stayOnly = false, mapx = 127.1, mapy = 37.4 }, out var r) && r.kind == "tour" && r.id == "1234" && r.svc == "pet" && Math.Abs(r.lat - 37.4) < 1e-9,
                "관광공사 → tour · 번호 · 반려동물 여행(pet) · 위도 = mapy");
            Check(() => R0926PlaceLink.FromKey("sub:서울역_37.5546_126.9706", null, out var r) && r.kind == "fac" && r.id == "subway:서울역" && Math.Abs(r.lat - 37.5546) < 1e-9 && Math.Abs(r.lon - 126.9706) < 1e-9,
                "「발견한 장소」 교통 열쇠(이름_위도_경도) → fac · 자리는 열쇠에서");
            Check(() => !R0926PlaceLink.FromData(new PlaceData { id = 0 }, out _) && !R0926PlaceLink.FromKey("hunt:3", null, out _) && !R0926PlaceLink.FromKey("p2p:9", null, out _) && !R0926PlaceLink.FromKey("dm:", null, out _),
                "번호 없는 장소 · 보물상자 · 사람은 공유하지 않는다");

            // 3) 「발견한 장소」 카드 — 왼쪽 위 X · 오른쪽 위 「공유」
            NmWaitPlaces(1, true);
            Do(() =>
            {
                if (nmPicked.Count == 0) throw new Exception("AR 에 보이는 우팡 큐브가 없다");
                a = nmPicked[0];
                dtA = a.GetComponentInChildren<DoubleTap3D>(true);
                var tg = a.GetComponentInChildren<Target>(true);
                plsNearId = PlsDmId(a);
                plsNearName = tg != null ? tg.PlaceName : "";
                NmClearAround();
                nmModal.EditorLive(30f);
                NmPut(a, 3f);
                log.Add($"  고른 큐브 '{NmName(a)}' · 번호 {plsNearId} · 화면 이름 '{plsNearName}' · Target 번호 {(tg != null ? tg.placeId : "-")}");
            });
            Wait(() => nmModal.EditorShowing && nmModal.EditorCurrent == a, 6f, "3m — 「발견한 장소」 카드");
            Sleep(0.6f);
            Check(() => nmModal.EditorShowing && nmModal.EditorMode == "Found", "「발견한 장소」 카드가 뜬다");
            DfLive(() => PlsCorners(out _), () => { PlsCorners(out string why); return "X 는 왼쪽 위 · 「공유」 는 오른쪽 위 · 같은 줄 · 같은 여백 · 카드 안 (" + why + ")"; });
            DfLive(() => nmModal.EditorShareShown && nmModal.EditorShareButton.interactable, () => "우팡 장소면 「공유」 가 보이고 눌린다 (보임 " + nmModal.EditorShareShown + ")");
            DfLive(() => nmModal.EditorShareRef == "pl|" + plsNearId, () => $"공유할 것 = 그 장소 (pl|{plsNearId} · 카드가 고른 것 {nmModal.EditorShareRef ?? "-"})");
            Shot("placeshare_found");

            // 4) 누르면 — 서버가 준 글 + 링크를 공유 창으로
            Do(() => { R0926Share.EditorLast = null; plsBody = null; shared0 = R0926PlaceLink.EditorShared; nmModal.EditorShareButton.onClick.Invoke(); });
            Wait(() => R0926Share.EditorLast != null, 3f, "공유 창");
            DfLive(() => R0926Share.EditorLast == PlsText + "\n" + PlsUrl, () => "누르면 공유 창에 「○○님이 발견한 장소 ‘…’ - 우팡에서 함께해요♥」 + 링크 (보낸 글 「" + (R0926Share.EditorLast ?? "-").Replace("\n", " ⏎ ") + "」)");
            DfLive(() => PlsBodyHas("kind", "pl") && PlsBodyHas("ref", plsNearId) && PlsBodyHas("lang", AppLanguage.Code),
                   () => "서버에 보낸 것 = 종류 · 번호 · 앱 언어 (12-05 — 글 · 카드가 그 언어로) (" + (plsBody ?? "-") + ")");
            Check(() => R0926PlaceLink.EditorShared == shared0 + 1 && nmModal.EditorShowing && nmModal.EditorCurrent == a, "한 번 누르면 한 번만 · 카드는 그대로");

            // 5) 서버가 못 찾은 장소(404) · 서버 실패 — 공유 창 없이 안내만
            Do(() => { R0926Share.EditorLast = null; plsReply = body => (404, "{\"ok\":false,\"error\":\"not_found\"}"); nmModal.EditorShareButton.onClick.Invoke(); });
            Wait(() => PsToast("공유할 수 없는 장소예요"), 3f, "404 안내");
            Check(() => R0926Share.EditorLast == null && PsToast("공유할 수 없는 장소예요"), "서버가 못 찾은 장소면 — 공유 창 없이 「공유할 수 없는 장소예요」");
            Wait(() => !R0926PlaceLink.Sharing, 2f, "공유 끝");
            Do(() => { plsReply = body => (500, "{}"); nmModal.EditorShareButton.onClick.Invoke(); });
            Wait(() => PsToast("링크를 만들지 못했어요"), 3f, "실패 안내");
            Check(() => R0926Share.EditorLast == null && PsToast("링크를 만들지 못했어요"), "서버가 실패하면 — 공유 창 없이 「링크를 만들지 못했어요」");
            Shot("placeshare_fail");
            Do(() => plsReply = body => (200, "{\"ok\":true,\"url\":\"" + PlsUrl + "\",\"text\":\"" + PlsText + "\"}"));
            Wait(() => !R0926PlaceLink.Sharing, 2f, "공유 끝");

            // 6) 로그인 전에도 공유된다 (12-05) — 서버가 「○○님이 발견한」 없는 글을 준다 · 로그인 안내는 뜨지 않는다
            Do(() =>
            {
                SfLogin(false); plsLogin = false;
                R0926Share.EditorLast = null;
                plsReply = body => (200, "{\"ok\":true,\"url\":\"" + PlsUrl + "\",\"text\":\"" + PlsGuestText + "\"}");
                shared0 = R0926PlaceLink.EditorShared;
                nmModal.EditorShareButton.onClick.Invoke();
            });
            Wait(() => R0926Share.EditorLast != null, 3f, "로그인 전 공유 창");
            DfLive(() => R0926Share.EditorLast == PlsGuestText + "\n" + PlsUrl && R0926PlaceLink.EditorShared == shared0 + 1 && !Active("LoginPromptPanel"),
                () => "로그인 전에도 — 공유 창에 「장소 - 우팡에서 함께해요♥」 + 링크 · 로그인 안내 없음 (보낸 글 「" + (R0926Share.EditorLast ?? "-").Replace("\n", " ⏎ ") + "」)");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Wait(() => !R0926PlaceLink.Sharing, 2f, "공유 끝");
            Do(() => plsReply = body => (200, "{\"ok\":true,\"url\":\"" + PlsUrl + "\",\"text\":\"" + PlsText + "\"}"));
            Sleep(0.6f);
            Do(() => { SfLogin(true); plsLogin = true; });

            // 7) 가로 화면 — X · 「공유」 자리
            Do(() => Rotate(true));
            Sleep(1.2f);
            DfLive(() => !nmModal.EditorShowing || PlsCorners(out _), () => { PlsCorners(out string why); return "가로: X 왼쪽 위 · 「공유」 오른쪽 위 (카드 " + (nmModal.EditorShowing ? "보임" : "안 보임") + " · " + why + ")"; });
            Shot("placeshare_found_land");
            Do(() => Rotate(false));
            Sleep(1.2f);

            // 8) 왼쪽 위 X — 누르면 카드가 닫힌다
            Wait(() => nmModal.EditorShowing, 3f, "세로로 돌아와 카드");
            Do(() => nmModal.EditorCloseButton.onClick.Invoke());
            Wait(() => !nmModal.EditorCardOn, 3f, "X 로 닫힘");
            Check(() => !nmModal.EditorCardOn, "왼쪽 위 X 를 누르면 카드가 닫힌다");
            Sleep(0.6f);

            // 9) 「근처 장소」 — 목록 줄의 원본 자료로 공유
            Do(() =>
            {
                if (!nmModal.EditorOpenNearby()) log.Add("  위로 밀기(근처 장소)가 열리지 않았다");
            });
            Wait(() => nmModal.EditorShowing && nmModal.EditorMode == "Nearby", 4f, "「근처 장소」 카드");
            Sleep(0.6f);
            Do(() =>
            {
                kList = -1;
                for (int k = 0; k < nmModal.EditorCount && kList < 0; k++)
                    if (R0926PlaceLink.FromData(nmModal.EditorEntryData(k), out var r)) { kList = k; wantList = r.kind + "|" + r.id; }
                log.Add($"  근처 장소 {nmModal.EditorCount}곳 · 공유할 수 있는 첫 줄 {kList + 1}번째 ({wantList ?? "-"} · {nmModal.EditorEntryData(Math.Max(kList, 0))?.GetType().Name ?? "-"})");
                if (kList >= 0) nmModal.EditorGo(kList);
            });
            Sleep(0.8f);
            DfLive(() => kList >= 0 && nmModal.EditorShareShown && nmModal.EditorShareRef == wantList, () => $"「근처 장소」 줄도 「공유」 — 목록 원본 자료 그대로 ({nmModal.EditorShareRef ?? "-"} = {wantList ?? "-"})");
            DfLive(() => PlsCorners(out _), () => { PlsCorners(out string why); return "「근처 장소」 카드도 X 왼쪽 위 · 「공유」 오른쪽 위 (" + why + ")"; });
            Shot("placeshare_nearby");
            Do(() => { R0926Share.EditorLast = null; plsBody = null; if (kList >= 0) nmModal.EditorShareButton.onClick.Invoke(); });
            Wait(() => R0926Share.EditorLast != null, 3f, "공유 창");
            DfLive(() => wantList != null && PlsBodyHas("kind", wantList.Split('|')[0]) && PlsBodyHas("ref", wantList.Substring(wantList.IndexOf('|') + 1)) && R0926Share.EditorLast == PlsText + "\n" + PlsUrl,
                () => "「근처 장소」 공유 — 보낸 것 " + (plsBody ?? "-"));
            Do(() => nmModal.EditorDismiss());
            Wait(() => !nmModal.EditorCardOn, 3f, "근처 카드 닫힘");
            Sleep(0.5f);

            // 10) 링크로 열기 — 멀리 있는 우팡 장소: 덮인 목록을 닫고 대리 창 (두 번 누른 것과 같은 창)
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.9f);
            Do(() => { plsResolves = 0; R0926HuntPush.OpenPlaceLink("woopang://place?t=" + PlsTokFar); R0926HuntPush.OpenPlaceLink("https://woopang.com/p/" + PlsTokFar); });   // 같은 링크가 두 길로 (앱을 연 주소 · 링크)
            Wait(infoOpen, 12f, "링크 → 멀리 있는 장소 창");
            Sleep(0.8f);
            DfLive(() => infoOpen() && R0926PlaceInfo.IsHost(DoubleTap3D.Shown) && shownName() == PlsFarName && !Active("ListPanel"),
                () => $"멀리 있는 우팡 장소 — 덮인 목록을 닫고 그 장소 창 (대리 창 {R0926PlaceInfo.IsHost(DoubleTap3D.Shown)} · 이름 「{shownName()}」 · 열린 창 {OpenPanels()})");
            DfLive(() => plsResolves == 1, () => $"같은 링크가 두 길로 와도 한 번만 푼다 (푼 횟수 {plsResolves})");
            Shot("placeshare_link_far");
            Do(closeInfo);
            Wait(() => !infoOpen(), 3f, "창 닫힘");
            Check(() => !infoOpen(), "창 X 로 닫힌다");
            Sleep(0.5f);

            // 11) AR 에 떠 있는 곳 — 대리 창이 아니라 그 오브젝트의 창 (자료를 다시 받지 않는다)
            Do(() => R0926HuntPush.OpenPlaceLink("woopang://place?t=" + PlsTokNear));
            Wait(infoOpen, 8f, "링크 → AR 에 있는 장소 창");
            Sleep(0.6f);
            DfLive(() => infoOpen() && DoubleTap3D.Shown == dtA && !R0926PlaceInfo.IsHost(DoubleTap3D.Shown),
                () => $"AR 에 떠 있는 곳 — 그 오브젝트의 창 (같은 오브젝트 {DoubleTap3D.Shown == dtA} · 이름 「{shownName()}」)");
            Do(closeInfo);
            Wait(() => !infoOpen(), 3f, "창 닫힘");
            Sleep(0.5f);

            // 12) 가게 · 교통 — 대리 창 (서버 자료가 없으면 링크의 이름 · 자리로)
            Do(() => R0926HuntPush.OpenPlaceLink("woopang://place?t=" + PlsTokStore));
            Wait(infoOpen, 8f, "링크 → 가게 창");
            Sleep(0.6f);
            DfLive(() => infoOpen() && R0926PlaceInfo.IsHost(DoubleTap3D.Shown) && shownName() == PlsStoreName, () => $"가게 링크 — 그 가게 창 (이름 「{shownName()}」)");
            Shot("placeshare_link_store");
            Do(closeInfo);
            Wait(() => !infoOpen(), 3f, "창 닫힘");
            Sleep(0.5f);
            Do(() => R0926HuntPush.OpenPlaceLink("https://woopang.com/p/" + PlsTokFac));
            Wait(infoOpen, 8f, "링크 → 교통 창");
            Sleep(0.6f);
            DfLive(() => infoOpen() && R0926PlaceInfo.IsHost(DoubleTap3D.Shown) && shownName().Contains(PlsFacName), () => $"교통 링크 — 그 역 창 (이름 「{shownName()}」)");
            Shot("placeshare_link_fac");
            Do(closeInfo);
            Wait(() => !infoOpen(), 3f, "창 닫힘");
            Sleep(0.5f);

            // 13) 없는 링크 — 보던 목록은 그대로 · 안내만
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.9f);
            Do(() => R0926HuntPush.OpenPlaceLink("woopang://place?t=" + PlsTokGone));
            Wait(() => PsToast("링크를 찾을 수 없어요"), 6f, "없는 링크 안내");
            DfLive(() => PsToast("링크를 찾을 수 없어요") && Active("ListPanel") && !infoOpen(),
                () => $"없는 링크 — 보던 목록 그대로 · 「링크를 찾을 수 없어요」 (열린 창 {OpenPanels()})");
            Shot("placeshare_gone");
            Back();
            Sleep(0.9f);

            // 14) 로그인 없이도 — 링크 풀기는 로그인이 필요 없다 (받은 사람이 앱을 막 깔았어도 그 장소를 본다)
            Do(() => { SfLogin(false); plsLogin = false; });
            Check(() => !R0926HuntApi.CanCall, "로그아웃 상태로 (시험 아이디를 뺐다)");
            Do(() => R0926HuntPush.OpenPlaceLink("woopang://place?t=" + PlsTokFar2));
            Wait(infoOpen, 8f, "로그인 전 링크 → 장소 창");
            Sleep(0.5f);
            DfLive(() => infoOpen() && shownName() == PlsFarName && !Active("LoginPromptPanel"), () => $"로그인 전에도 — 기다리지 않고 그 장소 창 (이름 「{shownName()}」 · 열린 창 {OpenPanels()})");
            Do(closeInfo);
            Wait(() => !infoOpen(), 3f, "창 닫힘");
            Do(() => { SfLogin(true); plsLogin = true; });
            Sleep(0.5f);

            // 15) 가로 화면 — 링크로 연 창
            Do(() => Rotate(true));
            Sleep(1.0f);
            Do(() => R0926HuntPush.OpenPlaceLink("woopang://place?t=" + PlsTokFar3));
            Wait(infoOpen, 8f, "가로 — 링크 → 장소 창");
            Sleep(0.8f);
            DfLive(() => infoOpen() && shownName() == PlsFarName, () => $"가로 화면에서도 링크로 그 장소 창 (이름 「{shownName()}」)");
            Shot("placeshare_link_land");
            Do(closeInfo);
            Wait(() => !infoOpen(), 3f, "창 닫힘");
            Do(() => Rotate(false));
            Sleep(1.0f);

            // 16) 프로필 링크는 그대로 프로필로 (장소 링크를 넣은 뒤에도)
            Do(() =>
            {
                ProfileManager.EditorMine = TsMine;
                ProfileManager.EditorMineDelay = 0f;
                ProfileManager.Instance?.EditorForgetMine();
                R0926HuntPush.EditorResolve = tok => tok == "MineTok12345_ab" ? (200, "{\"ok\":true,\"user_id\":\"" + SfMe + "\"}") : (404, "{\"ok\":false}");
                R0926HuntPush.OpenProfileLink("woopang://profile?t=MineTok12345_ab");
            });
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing != null, 6f, "프로필 링크 → 내 프로필");
            DfLive(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == SfMe && !infoOpen(), () => $"프로필 링크는 그대로 내 프로필 (열린 창 {OpenPanels()})");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "닫힘");
            Sleep(0.4f);

            Do(() => { PlsFinish(); log.Add("  끝: 열린 창 " + OpenPanels()); });
        }

        // 가짜 서버 — 링크 풀기 · 장소 자료 (운영 서버에 묻지 않는다)
        private static (long, string) PlsGet(string url)
        {
            string tok = null;
            int i = url.IndexOf("/api/place/share/resolve?t=", StringComparison.Ordinal);
            if (i >= 0)
            {
                plsResolves++;
                tok = Uri.UnescapeDataString(url.Substring(i + "/api/place/share/resolve?t=".Length));
                if (tok == PlsTokFar || tok == PlsTokFar2 || tok == PlsTokFar3)
                    return (200, "{\"ok\":true,\"kind\":\"pl\",\"ref\":\"987654\",\"name\":\"" + PlsFarName + "\",\"lat\":33.4507,\"lon\":126.5706}");
                if (tok == PlsTokNear)
                    return (200, "{\"ok\":true,\"kind\":\"pl\",\"ref\":\"" + plsNearId + "\",\"name\":\"" + (plsNearName ?? "").Replace("\"", "\\\"") + "\",\"lat\":37.5,\"lon\":127.0}");
                if (tok == PlsTokStore)
                    return (200, "{\"ok\":true,\"kind\":\"st\",\"ref\":\"st_test_1\",\"name\":\"" + PlsStoreName + "\",\"lat\":35.1796,\"lon\":129.0756}");
                if (tok == PlsTokFac)
                    return (200, "{\"ok\":true,\"kind\":\"fac\",\"ref\":\"subway:" + PlsFacName + "\",\"name\":\"" + PlsFacName + "\",\"type\":\"subway\",\"lat\":35.8714,\"lon\":128.6014}");
                return (404, "{\"ok\":false,\"error\":\"not_found\"}");
            }
            if (url.StartsWith(ApiConfig.LOCATIONS_DETAIL, StringComparison.Ordinal) && url.Contains("ids=987654"))
                return (200, "[{\"id\":987654,\"name\":\"" + PlsFarName + "\",\"latitude\":33.4507,\"longitude\":126.5706,\"altitude\":0,\"category\":\"cafe\",\"model_type\":\"cube\",\"color\":\"#FF6F9C\",\"username\":\"시험\"}]");
            if (url.StartsWith(ApiConfig.STORES_NEAR, StringComparison.Ordinal)) return (200, "{\"items\":[]}");
            if (url.StartsWith(ApiConfig.NEARBY_FACILITIES, StringComparison.Ordinal)) return (200, "[]");
            return (404, "");
        }

        private static string PlsDmId(GameObject go)
        {
            var dm = UnityEngine.Object.FindAnyObjectByType<DataManager>();
            var map = dm != null ? dm.GetSpawnedObjects() : null;
            if (map == null) return null;
            foreach (var kv in map) if (kv.Value == go) return kv.Key.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return null;
        }

        // 보낸 본문 JSON 에 "이름":"값" 이 있나 (SimpleJSON 의 빈칸 없는 글)
        private static bool PlsBodyHas(string key, string value)
        {
            if (string.IsNullOrEmpty(plsBody) || value == null) return false;
            string b = plsBody.Replace(" ", "");
            return b.Contains("\"" + key + "\":\"" + value + "\"");
        }

        // 카드에서 X 는 왼쪽 위 · 「공유」 는 오른쪽 위 — 같은 줄 · 카드 가장자리에서 같은 여백 · 둘 다 카드 안
        private static bool PlsCorners(out string why)
        {
            why = "-";
            var card = nmModal != null ? nmModal.EditorCard : null;
            var x = nmModal != null && nmModal.EditorCloseButton != null ? nmModal.EditorCloseButton.transform as RectTransform : null;
            var s = nmModal != null && nmModal.EditorShareButton != null ? nmModal.EditorShareButton.transform as RectTransform : null;
            if (card == null || x == null || s == null) { why = "카드 · X · 공유 중 없음"; return false; }
            var k = PsRect(card); var a = PsRect(x); var b = PsRect(s);
            bool left = a.center.x < k.center.x && a.center.y > k.center.y;
            bool right = b.center.x > k.center.x && b.center.y > k.center.y;
            bool inside = a.xMin >= k.xMin - 0.5f && a.yMax <= k.yMax + 0.5f && b.xMax <= k.xMax + 0.5f && b.yMax <= k.yMax + 0.5f;
            float dm = Mathf.Abs((a.xMin - k.xMin) - (k.xMax - b.xMax)), dy = Mathf.Abs(a.center.y - b.center.y);
            why = $"X {(left ? "왼쪽 위" : "자리 틀림")} · 공유 {(right ? "오른쪽 위" : "자리 틀림")} · 여백 차이 {dm:0.0} · 높이 차이 {dy:0.0} · {(inside ? "카드 안" : "카드 밖")} · 공유 {b.width:0}×{b.height:0}";
            return left && right && inside && dm < 1.5f && dy < 1.5f;
        }

        // 시험이 끝나거나 끊겼을 때 — 가짜를 떼고 원래대로
        private static void PlsFinish()
        {
            R0926PlaceLink.EditorGet = null;
            R0926PlaceLink.EditorShare = null;
            R0926HuntPush.EditorResolve = null;
            plsReply = null;
            plsBody = null;
            if (CommentManager.EditorBase == NmDeadStub) CommentManager.EditorBase = null;
            R0926NearModal.EditorFoundLife = -1f;
            if (plsLogin)
            {
                ProfileManager.EditorMine = null;
                ProfileManager.EditorMineDelay = 0f;
                R0926Share.EditorLast = null;
                SfLogin(false);
                plsLogin = false;
            }
        }
    }
}
