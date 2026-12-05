using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 프로필 편집 › 「차단한 친구」 (blocked) — R0926BlockedList · 전화번호 칸 없음 (R0926ProfileEdit).
    /// 대표님 「'프로필 편집' 하단에 '차단한 친구' 버튼 하나 만들어서 차단한 리스트 쭉 보일 수 있도록 하고, 차단해제 버튼 만들어서 해제하고 추가도 할 수 있도록 해줘.
    /// 차단해제 하고 바로 추가할 수는 있는데, 차단해제 하고 나면 해당 창 나가고 다시 들어오면 해당 리스트는 보이지 않도록」 · 「전화번호 그냥 삭제하자」.
    /// 서버 없이 — 차단 목록 · 차단 해제 · 팔로우는 R0926HuntApi.EditorFake 가 대답하고, 프로필 서버는 아무도 받지 않는 내 PC 자리로 돌린다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string PbPage = PfCard + "/Blocked0926", PbList = PbPage + "/Viewport/Content/", PbLink = PfC + "BlockedLink0926";
        private const string PbLong = "아주아주긴아이디를가진이웃사람입니다";
        private static readonly List<string[]> pbUsers = new List<string[]>();   // 아이디 · 이름 (null = 탈퇴)
        private static long pbCode = 200;
        private static int pbGets;
        private static string pbUnblock, pbFollow;
        private static bool pbRun;
        private static R0926ProfileEdit pbPe;
        private static R0926SubPages pbPages;
        private static R0926BlockedList pbList;
        private static GameObject pbPanel;
        private static bool pbPanelWas;

        private static void PlanBlocked()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                if (Active("LoginPromptPanel")) LoginManager.Instance?.CloseLoginPrompt();
            });
            Sleep(0.6f);
            Do(() =>
            {
                pbRun = true;
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;   // 5) 밀어 뒤로 — 가상 손가락
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
                pbUsers.Clear();
                pbUsers.Add(new[] { "pb_1", "연남동이웃" });
                pbUsers.Add(new[] { "pb_2", PbLong });
                pbUsers.Add(new[] { "pb_3", null });
                pbCode = 200;
                pbGets = 0;
                pbUnblock = pbFollow = null;
                R0926HuntApi.EditorFake = PbFake;
                ProfileManager.EditorBase = "http://127.0.0.1:5099";
                SfLogin(true, PfId);
                pbPe = UnityEngine.Object.FindAnyObjectByType<R0926ProfileEdit>(FindObjectsInactive.Include);
                var fp = Find("FullProfilePanel");
                pbPanel = fp != null ? fp.gameObject : null;
                pbPanelWas = pbPanel != null && pbPanel.activeSelf;
                if (pbPanel != null) pbPanel.SetActive(true);
                pbPe?.Open(null);
                pbPages = Find(PfCard)?.GetComponent<R0926SubPages>();
                pbList = Find(PbPage)?.GetComponent<R0926BlockedList>();
            });
            Wait(() => pbPe != null && pbPe.EditorFailed, 16f, "불러오기 실패 (시험 서버 없음)");
            Do(() =>
            {
                pbPe.EditorFill();   // 서버에서 받은 것처럼 — 칸을 누를 수 있게
                var sr = Find(PfCard + "/Form0926")?.GetComponent<ScrollRect>();
                if (sr != null) { sr.StopMovement(); sr.verticalNormalizedPosition = 0f; }
            });
            Sleep(0.6f);
            Shot("blocked_form");

            // 1) 전화번호 칸 없음 · 맨 아래 「차단한 친구  ›」 (비밀번호 줄 바로 위)
            Check(() => pbPages != null && pbList != null, "준비: 카드의 아래 쪽 부품 (R0926SubPages) · 차단한 친구 쪽 (R0926BlockedList)");
            Check(() =>
            {
                bool noPhone = Find(PfC + "F_phone") == null && Find(PfCard + "/DialPicker0926") == null;
                var link = Find(PbLink);
                var web = Find(PfC + "Web0926");
                bool order = link != null && web != null && link.GetSiblingIndex() + 1 == web.GetSiblingIndex();
                log.Add($"  전화번호 칸 {(noPhone ? "없음" : "남음")} · 링크 '{TextOf(PbLink + "/Label0926")}' · 비밀번호 줄 바로 위 {order}");
                return noPhone && order && TextOf(PbLink + "/Label0926") == "차단한 친구  ›";
            }, "전화번호 칸 · 국가 번호 장은 없음 · 칸 목록 맨 아래 '차단한 친구  ›' (비밀번호 변경 줄 바로 위)");

            // 2) 들어가기 — 오른쪽에서 들어오고 밑의 칸 · 저장하기는 옅어진다 · 제목 「프로필 편집」 · X 는 그대로
            Do(() => Click(PbLink));
            Wait(() => pbPages.IsShowing(Find(PbPage) as RectTransform) && !pbPages.Moving && pbList.EditorRows == 3, 4f, "차단한 친구 쪽 · 세 줄");
            Sleep(0.3f);
            Shot("blocked_list");
            Check(() =>
            {
                float form = PbAlpha(PfCard + "/Form0926/Viewport"), save = PbAlpha(PfCard + "/Save0926");
                log.Add($"  칸 목록 밝기 {form:0.00} · 저장하기 {save:0.00} · 제목 '{TextOf(PfCard + "/Title0926")}' · 머리 줄 '{TextOf(PbPage + "/Head0926/Title")}'");
                return form < 0.01f && save < 0.01f && Active(PfCard + "/Title0926") && Active(PfCard + "/Close0926")
                    && TextOf(PfCard + "/Title0926") == "프로필 편집" && TextOf(PbPage + "/Head0926/Title") == "차단한 친구" && HpFits(PbPage + "/Head0926/Title");
            }, "'차단한 친구  ›' → 아래 쪽이 들어옴 · 칸 목록 · 저장하기는 사라짐 · 제목 '프로필 편집' 아래 '‹ 차단한 친구'");
            Check(() =>
            {
                bool words = pbList.EditorWord(0) == "차단 해제" && pbList.EditorWord(1) == "차단 해제" && pbList.EditorWord(2) == "차단 해제";
                bool names = TextOf(PbList + "Row_pb_1/Name") == "연남동이웃" && TextOf(PbList + "Row_pb_3/Name") == "알 수 없는 사용자";
                log.Add($"  줄: {TextOf(PbList + "Row_pb_1/Name")} · {TextOf(PbList + "Row_pb_2/Name")} · {TextOf(PbList + "Row_pb_3/Name")} · 안내 '{pbList.EditorNote}'");
                return words && names && pbList.EditorNote == "";
            }, "줄마다 둥근 사진 · 아이디 · '차단 해제' (탈퇴한 사람은 '알 수 없는 사용자')");
            Check(() => PbRowFits("pb_1") && PbRowFits("pb_2"), "긴 아이디도 버튼과 겹치지 않고 한 줄 · 버튼은 카드 안");

            // 3) 차단 해제 → 팔로우 → 팔로잉
            Do(() => Click(PbList + "Row_pb_1/Action"));
            Wait(() => pbList.EditorWord(0) == "팔로우", 3f, "차단 해제됨");
            Sleep(0.2f);
            Shot("blocked_unblocked");
            Check(() =>
            {
                log.Add("  보낸 차단 해제: " + pbUnblock);
                var b = Find(PbList + "Row_pb_1/Action")?.GetComponent<Button>();
                return pbUnblock != null && pbUnblock.Contains(PfId) && pbUnblock.Contains("pb_1") && b != null && b.interactable && Active(PbList + "Row_pb_1");
            }, "'차단 해제' → 서버에 해제(내 아이디 · 그 사람) · 줄은 남고 버튼이 '팔로우' (바로 다시 추가할 수 있게)");
            Do(() => Click(PbList + "Row_pb_1/Action"));
            Wait(() => pbList.EditorWord(0) == "팔로잉", 3f, "팔로우함");
            Check(() =>
            {
                log.Add("  보낸 팔로우: " + pbFollow);
                var b = Find(PbList + "Row_pb_1/Action")?.GetComponent<Button>();
                return pbFollow != null && pbFollow.Contains(PfId) && pbFollow.Contains("pb_1") && b != null && !b.interactable;
            }, "'팔로우' → 서버에 팔로우 · '팔로잉' (더 누를 수 없음)");

            // 4) '‹ 차단한 친구' → 프로필 편집 · 다시 들어오면 푼 사람은 빠진다
            Do(() => Click(PbPage + "/Head0926"));
            Wait(() => !Active(PbPage) && !pbPages.Moving, 3f, "프로필 편집으로");
            Check(() => PbAlpha(PfCard + "/Form0926/Viewport") > 0.99f && PbAlpha(PfCard + "/Save0926") > 0.99f, "'‹ 차단한 친구' → 칸 목록 · 저장하기 다시 보임");
            Do(() => Click(PbLink));
            Wait(() => Active(PbPage) && !pbPages.Moving && pbList.EditorRows == 2, 4f, "다시 들어감");
            Check(() => Find(PbList + "Row_pb_1") == null && pbList.EditorRowId(0) == "pb_2" && pbGets >= 2,
                "나갔다 다시 들어오면 서버에서 새로 받아 차단을 푼 사람은 목록에 없음");

            // 5) 오른쪽으로 밀어 뒤로
            TsSwipe(() => TsPoint(PbPage, 0.45f), 0.45f, 12, 0, null, null);
            TsUntil(() => !Active(PbPage) && !pbPages.Moving, 3f, null, "밀어서 뒤로");
            Check(() => !Active(PbPage) && Active(PfS) && PbAlpha(PfCard + "/Form0926/Viewport") > 0.99f, "차단한 친구 쪽에서 오른쪽으로 밀면 프로필 편집으로 (시트는 그대로)");

            // 6) 떠 있던 채 프로필 편집을 닫았다 열면 — 그 쪽 그대로 · 새로 받음
            Do(() => Click(PbLink));
            Wait(() => Active(PbPage) && !pbPages.Moving && pbList.EditorRows == 2, 4f, "다시 들어감");
            Do(() =>
            {
                pbUsers.RemoveAll(u => u[0] == "pb_3");
                pbPe.Close();
            });
            Sleep(0.3f);
            Do(() => pbPe.Open(null));
            Wait(() => Active(PbPage) && pbList.EditorRows == 1, 4f, "다시 열기");
            Check(() => Active(PbPage) && pbList.EditorRows == 1 && pbList.EditorRowId(0) == "pb_2",
                "차단한 친구 쪽에서 닫았다 다시 열면 그 쪽 그대로 · 목록은 새로 받음 (창 안의 아래 쪽 규칙)");

            // 7) 빈 목록 · 못 받음
            Do(() => { pbUsers.Clear(); pbPages.Back(true); });
            Sleep(0.2f);
            Do(() => Click(PbLink));
            Wait(() => Active(PbPage) && pbList.EditorNote != "" && pbList.EditorNote != "불러오는 중…", 4f, "빈 목록");
            Sleep(0.2f);
            Shot("blocked_empty");
            Check(() => pbList.EditorRows == 0 && pbList.EditorNote == "차단한 친구가 없어요", "아무도 차단하지 않았으면 '차단한 친구가 없어요'");
            Do(() => { pbCode = 500; pbPages.Back(true); });
            Sleep(0.2f);
            Do(() => Click(PbLink));
            Wait(() => Active(PbPage) && pbList.EditorNote.StartsWith("목록을"), 4f, "못 받음");
            Check(() => pbList.EditorRows == 0 && pbList.EditorNote.StartsWith("목록을 불러오지 못했어요"), "서버가 못 주면 '목록을 불러오지 못했어요 …'");

            // 8) 다섯 언어 · 가로 화면
            Do(() =>
            {
                pbCode = 200;
                pbUsers.Clear();
                pbUsers.Add(new[] { "pb_1", "연남동이웃" });
                pbUsers.Add(new[] { "pb_2", PbLong });
                pbPages.Back(true);
            });
            foreach (var code in HpLangs)
            {
                string c = code;
                Do(() => { PbLang(c); Click(PbLink); pbPages.EditorSettle(); });
                Wait(() => Active(PbPage) && pbList.EditorRows == 2, 4f, c + " — 차단한 친구");
                Sleep(0.3f);
                Shot("blocked_" + c);
                TsCheck(() => HpFits(PbPage + "/Head0926/Title") && HpFits(PbList + "Row_pb_1/Action/Label") && PbRowFits("pb_2")
                           && TextOf(PbPage + "/Head0926/Title") == HpWord(c, "차단한 친구", "Blocked friends", "ブロックした友だち", "已屏蔽的好友", "Amigos bloqueados")
                           && pbList.EditorWord(0) == HpWord(c, "차단 해제", "Unblock", "ブロック解除", "解除屏蔽", "Desbloquear"),
                    () => $"[{c}] 머리 줄 '{TextOf(PbPage + "/Head0926/Title")}' ({HpFitNote(PbPage + "/Head0926/Title")}) · 버튼 '{pbList.EditorWord(0)}' ({HpFitNote(PbList + "Row_pb_1/Action/Label")}) · 링크 '{TextOf(PbLink + "/Label0926")}'");
                Do(() => pbPages.Back(true));
                Sleep(0.2f);
            }
            Do(() => PbLang(null));
            Do(() => Rotate(true));
            Sleep(1.2f);
            Do(() => { Click(PbLink); pbPages.EditorSettle(); });
            Wait(() => Active(PbPage) && pbList.EditorRows == 2, 4f, "가로 화면 — 차단한 친구");
            Sleep(0.3f);
            Shot("blocked_land");
            Check(() => HpFits(PbPage + "/Head0926/Title") && PbRowFits("pb_1") && PbRowFits("pb_2"), "가로 화면 — 머리 줄 · 줄 · 버튼이 카드 안에 겹치지 않고");
            Do(() => { pbPages.Back(true); Rotate(false); });
            Sleep(1.0f);

            Do(() => { PbFinish(); log.Add("  끝: 열린 창 " + OpenPanels()); });
            Sleep(0.3f);
        }

        private static KeyValuePair<long, string>? PbFake(string method, string path, string body)
        {
            if (method == "GET" && path.StartsWith("/api/blocked-users"))
            {
                pbGets++;
                if (pbCode != 200) return new KeyValuePair<long, string>(pbCode, "{\"error\":\"test\"}");
                var sb = new StringBuilder("{\"blocked_users\":[");
                for (int i = 0; i < pbUsers.Count; i++)
                {
                    var u = pbUsers[i];
                    sb.Append(i > 0 ? "," : "").Append("{\"id\":\"").Append(u[0]).Append("\",\"username\":")
                      .Append(u[1] == null ? "null" : "\"" + u[1] + "\"").Append(",\"avatar_url\":null,\"reason\":\"dm\"}");
                }
                sb.Append("],\"count\":").Append(pbUsers.Count).Append('}');
                return new KeyValuePair<long, string>(200, sb.ToString());
            }
            if (method == "POST" && path == "/api/unblock")
            {
                pbUnblock = body;
                pbUsers.RemoveAll(u => body != null && body.Contains("\"" + u[0] + "\""));
                return new KeyValuePair<long, string>(200, "{\"success\":true,\"message\":\"User unblocked\"}");
            }
            if (method == "POST" && path == "/api/follow")
            {
                pbFollow = body;
                return new KeyValuePair<long, string>(200, "{\"success\":true,\"message\":\"Followed\"}");
            }
            return null;
        }

        private static float PbAlpha(string path)
        {
            var t = Find(path);
            if (t == null) return -1f;
            float a = 1f;
            for (var p = t; p != null; p = p.parent)
            {
                var g = p.GetComponent<CanvasGroup>();
                if (g != null) a *= g.alpha;
            }
            return a;
        }

        // 줄 — 아이디 글 끝이 버튼 왼쪽보다 앞 · 한 줄 · 버튼이 카드 안
        private static bool PbRowFits(string id)
        {
            var name = Find(PbList + "Row_" + id + "/Name")?.GetComponent<Text>();
            var act = Find(PbList + "Row_" + id + "/Action") as RectTransform;
            var card = Find(PfCard) as RectTransform;
            if (name == null || act == null || card == null || !name.gameObject.activeInHierarchy) return false;
            Rect nr = ScreenRect(name.rectTransform), ar = ScreenRect(act), cr = ScreenRect(card);
            bool ok = nr.xMax <= ar.xMin + 1f && name.cachedTextGenerator.lineCount <= 1 && ar.xMax <= cr.xMax + 1f && ar.xMin >= cr.xMin;
            if (!ok) log.Add($"  줄 {id}: 글 {nr.xMin:0}~{nr.xMax:0} · 버튼 {ar.xMin:0}~{ar.xMax:0} · 카드 {cr.xMin:0}~{cr.xMax:0} · 줄 수 {name.cachedTextGenerator.lineCount}");
            return ok;
        }

        // 언어 바꾸기 — 고정 문구(R0926LocalizedText)를 다시 그린다 (줄 버튼 · 안내는 들어갈 때 코드가 그 말로)
        private static void PbLang(string code)
        {
            AppLanguage.EditorOverride = code;
            foreach (var l in UnityEngine.Object.FindObjectsByType<R0926LocalizedText>(FindObjectsInactive.Include)) l.Set(l.ko, l.en, l.ja, l.zh, l.es);
        }

        // 끝 · 시험이 중간에 멈췄을 때 (Tick) — 가짜 서버 · 로그인 · 언어 · 창을 되돌린다
        private static void PbFinish()
        {
            if (!pbRun) return;
            pbRun = false;
            if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
            ptTouch = null;
            InputSystem.settings.editorInputBehaviorInPlayMode = ptFocusWas;
            R0926HuntApi.EditorFake = null;
            ProfileManager.EditorBase = null;
            AppLanguage.EditorOverride = null;
            if (pbPages != null) pbPages.Back(true);
            if (pbPe != null) pbPe.gameObject.SetActive(false);
            if (pbPanel != null) pbPanel.SetActive(pbPanelWas);
            SfLogin(false);
        }
    }
}
