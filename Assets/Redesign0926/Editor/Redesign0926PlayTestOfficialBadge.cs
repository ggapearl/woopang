using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 우팡 공식 배지 (officialbadge) — R0926ChatTitle.Row · Paint.
    /// 대표님 「'woopang' 이거 관리자 아이디라서 그런가 채팅창 보면 옆에 핑크색 배지 붙어있는데 대화방에는 없거든? 해당 로직 발생하는 바에 있어서는 동일하게」.
    /// 메세지 목록 줄 · 검색 줄 이름 옆에도 대화방 제목과 같은 분홍 체크 배지 · 프로필 · 검색 · 알림으로 연 woopang 방(isAdmin 아님)도 제목 옆 배지.
    /// 서버 없이 줄을 직접 그려 본다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static MessagePanelManager obMpm;
        private static GameObject obOfficial, obPeer;

        private static void PlanOfficialBadge()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                SfLogin(true);   // 메세지 탭은 로그인해야 열린다 — 로그인 저장값에 기대지 않는다 (12-04 · 안 하면 로그인 창이 뜬다)
                obMpm = UnityEngine.Object.FindAnyObjectByType<MessagePanelManager>(FindObjectsInactive.Include);
            });
            Sleep(0.5f);
            Check(() => obMpm != null && obMpm.conversationItemPrefab != null && obMpm.conversationItemPrefab.transform.Find("Content/UsernameText/Badge0926") != null,
                "준비: 대화 줄 프리팹 이름 밑에 공식 배지(Badge0926)");

            // 1) 메세지 목록 줄 — 공식(WOOPANG)만 이름 바로 옆에 배지
            Do(() => Click("Dock0926/Message_Button"));
            Wait(() => Active("MessagePanel") || Active("MessagesPanel") || obMpm.conversationListContent != null && obMpm.conversationListContent.gameObject.activeInHierarchy, 4f, "메세지 창");
            Do(() =>
            {
                obOfficial = ObRow(new ConversationSummary { userId = MessagePanelManager.WoopangId, username = "WOOPANG", isAdminBroadcast = true, isSystemMessage = true, lastMessage = "우팡 공지" });
                obPeer = ObRow(new ConversationSummary { userId = "ob_peer", username = "연남동이웃", lastMessage = "안녕하세요" });
                if (obOfficial != null) obOfficial.transform.SetAsFirstSibling();
                if (obPeer != null) obPeer.transform.SetSiblingIndex(1);
                Canvas.ForceUpdateCanvases();
            });
            Sleep(0.4f);
            Shot("officialbadge_list");
            Check(() =>
            {
                bool ok = ObBadgeOk(obOfficial, out string n) && !ObBadgeOn(obPeer);
                log.Add("  목록: " + n + " · 일반 줄 배지 " + ObBadgeOn(obPeer));
                return ok;
            }, "메세지 목록 — WOOPANG 줄 이름 바로 옆에 분홍 체크 배지 · 일반 줄은 없음");
            Do(() =>
            {
                if (obOfficial != null) UnityEngine.Object.Destroy(obOfficial);
                if (obPeer != null) UnityEngine.Object.Destroy(obPeer);
            });

            // 2) 프로필 · 검색 · 알림으로 연 woopang 방 (isAdmin 아님) — 제목 옆 배지
            Do(() => obMpm.OpenChatRoom(MessagePanelManager.WoopangId, "woopang", null));
            Wait(() => Active("ChatRoomPanel"), 4f, "woopang 대화방");
            Sleep(0.6f);
            Shot("officialbadge_room");
            Check(() =>
            {
                var t = obMpm.chatRoomTitle;
                var b = t != null ? t.transform.Find("Badge0926") as RectTransform : null;
                log.Add($"  대화방 제목 '{(t != null ? t.text : "-")}' · 배지 {(b != null && b.gameObject.activeInHierarchy)}");
                if (t == null || b == null || !b.gameObject.activeInHierarchy) return false;
                Rect tr = ScreenRect(t.rectTransform), br = ScreenRect(b);
                float textEnd = tr.center.x + t.preferredWidth * 0.5f * (tr.width / Mathf.Max(1f, t.rectTransform.rect.width));
                return br.xMin > textEnd && br.xMin - textEnd < 40f && Mathf.Abs(br.center.y - tr.center.y) < 6f;
            }, "프로필 · 검색으로 연 woopang 방도 제목 바로 옆에 같은 배지 (예전엔 목록에서 연 공지 방만)");
            Do(() => BackNow());
            Sleep(0.6f);
            Do(() => obMpm.OpenChatRoom("ob_peer", "연남동이웃", null, false));
            Sleep(0.6f);
            Check(() =>
            {
                var b = obMpm.chatRoomTitle != null ? obMpm.chatRoomTitle.transform.Find("Badge0926") : null;
                return b != null && !b.gameObject.activeInHierarchy;
            }, "일반 대화방 제목엔 배지 없음");
            Do(() => BackNow());
            Sleep(0.4f);
            Do(() => BackNow());
            Sleep(0.4f);
            Do(() =>
            {
                MessagePanelManager.EditorBase = null;
                ProfileManager.EditorBase = null;
                FollowManager.EditorBase = null;
                SfLogin(false);
                log.Add("  끝: 열린 창 " + OpenPanels());
            });
        }

        private static GameObject ObRow(ConversationSummary c)
        {
            if (obMpm == null || obMpm.conversationItemPrefab == null || obMpm.conversationListContent == null) return null;
            var go = UnityEngine.Object.Instantiate(obMpm.conversationItemPrefab, obMpm.conversationListContent);
            go.name = "OfficialBadgeTest_" + c.userId;
            var m = typeof(MessagePanelManager).GetMethod("SetupConversationItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (m == null) { log.Add("  SetupConversationItem 없음"); return go; }
            m.Invoke(obMpm, new object[] { go, c });
            return go;
        }

        private static bool ObBadgeOn(GameObject row)
        {
            var b = row != null ? row.transform.Find("Content/UsernameText/Badge0926") : null;
            return b != null && b.gameObject.activeInHierarchy;
        }

        // 배지가 켜져 있고 · 이름 글 끝 바로 오른쪽(40px 안) · 세로 가운데가 같다
        private static bool ObBadgeOk(GameObject row, out string note)
        {
            note = "줄 없음";
            if (row == null) return false;
            var t = row.transform.Find("Content/UsernameText")?.GetComponent<Text>();
            var b = row.transform.Find("Content/UsernameText/Badge0926") as RectTransform;
            if (t == null || b == null || !b.gameObject.activeInHierarchy) { note = "배지 꺼짐"; return false; }
            Rect tr = ScreenRect(t.rectTransform), br = ScreenRect(b);
            float s = tr.width / Mathf.Max(1f, t.rectTransform.rect.width);
            float textEnd = tr.xMin + t.preferredWidth * s;
            note = $"글 끝 {textEnd:0} · 배지 {br.xMin:0}~{br.xMax:0} · 세로 차 {Mathf.Abs(br.center.y - tr.center.y):0.0}";
            return br.xMin > textEnd && br.xMin - textEnd < 40f && Mathf.Abs(br.center.y - tr.center.y) < 6f;
        }

    }
}
