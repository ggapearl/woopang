using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 대화방 제목 — 누구든 같은 흰 글. 우팡 공식 방은 이름 옆에 분홍 체크 배지 (예전엔 제목을 노랗게 칠했다).
/// 메세지 목록 · 검색 줄의 이름 옆에도 같은 배지 (12-03 대표님 「채팅창 보면 옆에 핑크색 배지 붙어있는데 대화방에는 없거든? … 동일하게 발생할 수 있도록」).
/// 배지(Badge0926)는 적용 단계가 ChatTitle · 대화 줄 프리팹(UsernameText) 밑에 만든다.
/// </summary>
public static class R0926ChatTitle
{
    private static readonly Color Ink = new Color(0.953f, 0.961f, 0.965f, 1f);

    public static void Paint(Text title, bool official)
    {
        if (title == null) return;
        title.color = Ink;
        var badge = title.transform.Find("Badge0926") as RectTransform;
        if (badge == null) return;
        badge.gameObject.SetActive(official);
        if (!official) return;
        // 제목은 가운데 정렬 — 글 오른쪽 끝 바로 옆에
        float w = Mathf.Min(title.preferredWidth, title.rectTransform.rect.width);
        badge.anchoredPosition = new Vector2(w / 2f + 18f + badge.sizeDelta.x / 2f, badge.anchoredPosition.y);
    }

    /// <summary>우팡 공식 계정인가 — 공지 방(WOOPANG) · 아이디 3 (woopang)</summary>
    public static bool Official(string userId) => userId == MessagePanelManager.WoopangId;

    /// <summary>목록 · 검색 줄 이름(왼쪽 정렬) — 글 오른쪽 끝 바로 옆에 같은 배지 (줄 칸을 넘지 않게)</summary>
    public static void Row(Text name, bool official)
    {
        if (name == null) return;
        var badge = name.transform.Find("Badge0926") as RectTransform;
        if (badge == null) return;
        badge.gameObject.SetActive(official);
        if (!official) return;
        const float gap = 14f;
        float w = name.preferredWidth, room = name.rectTransform.rect.width - badge.sizeDelta.x - gap;
        if (room > 0f) w = Mathf.Min(w, room);
        badge.anchoredPosition = new Vector2(w + gap + badge.sizeDelta.x / 2f, badge.anchoredPosition.y);
    }
}
