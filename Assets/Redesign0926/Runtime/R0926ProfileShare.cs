using System;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 내 프로필 오른쪽 위 공유 단추 — 11-30 대표님 「'프로필' 탭 우측상단 x버튼 없애고 '링크공유' 버튼으로 바꾸자 … 'ㅇㅇㅇ님과 함께 숨은장소를 발견해요♥'」.
/// 12-05 — 「링크공유」 글 알약 → 근처장소 창과 같은 동그라미 공유 그림만 · X 도 근처장소 창의 X 모양 (Redesign0926ApplyProfileShare).
/// 누르면 서버(/api/profile/share)에서 내 링크(woopang.com/u/&lt;토큰&gt;)를 받아 시스템 공유 창(카톡 · 문자 …)으로 보낸다.
/// 카톡 미리보기는 서버가 그린 카드(사진 · 아이디 · 문구) · 앱이 있으면 링크가 앱의 내 프로필로 연다(R0926HuntPush.OpenProfileLink).
/// X — 왼쪽 위 (12-01 대표님 「프로필 공유창 관련해서 x표시 없애달라고 한 거 모달의 좌측상단에 위치하도록」 — 예전엔 투명하게 숨김).
/// 12-09 대표님 「다른 사람 프로필 열었을 때 상대방이 위치공개 중이며 팔로우버튼 만들어줘. (우측상단 / 공유버튼 좌측) 그리고 우측상단에 공유버튼 만들어서
/// 다른사람에게 공유할 수 있도록 해줘. x버튼은 좌측위로 옮기고」 — 남의 프로필도 X 왼쪽 위 · 공유 오른쪽 위(그 사람 링크) ·
/// 지금 위치를 공개해 내게 보이는 사람이면(근처 사람 · 지도 친구) 공유 왼쪽에 팔로우 동그라미 (사람+ · 팔로우 중이면 사람✓ — 누르면 아래 팔로우 단추와 같은 길).
/// 뒤로가기 · 아래로 밀어 닫기 · 도크 X 는 그대로 닫는다.
/// </summary>
public class R0926ProfileShare : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private CanvasGroup closeGroup;   // 프로필 X(CloseButton) — 내 프로필에선 왼쪽 위로 (12-04)
    [SerializeField] private string chooserTitle = "프로필 링크 공유";
    [SerializeField] private Button follow;            // 남의 프로필 — 공유 왼쪽 팔로우 동그라미 (위치공개 중인 사람만)
    [SerializeField] private Image followIcon;
    [SerializeField] private Sprite followAdd, followDone;   // 사람+ · 사람✓

    private bool busy;
    private string who;                                    // 남의 프로필이면 그 사람 아이디 (내 프로필 null)
    private bool followBusy;
    private float followAt;                                // 팔로우를 보낸 때 — 답이 안 오면(서버 실패) 8초 뒤 다시 누를 수 있게
    private const float FollowWait = 8f;
    private bool placed;                                   // X 의 처음 자리(오른쪽 위)를 기억했다
    private Vector2 closeMin, closeMax, closePivot, closePos;

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 대신 이 답 (응답 코드 · 본문 JSON 글 — 에디터 쪽은 SimpleJSON 이름이 다른 꾸러미와 겹쳐 글로 넘긴다)</summary>
    public static Func<(long, string)> EditorReply;
    /// <summary>플레이 시험 — 마지막으로 공유를 누른 프로필 (남의 것이면 그 아이디 · 내 것이면 빈 글)</summary>
    public static string EditorAskedFor;
    public bool EditorFollowShown => follow != null && follow.gameObject.activeInHierarchy;
    public Sprite EditorFollowSprite => followIcon != null ? followIcon.sprite : null;
    public bool EditorFollowing => followIcon != null && followIcon.sprite != null && followIcon.sprite == followDone;
#endif

    // 누르면 Share — 에디터 단계(Redesign0926ApplyProfileShare)가 버튼에 이어 둔다 (Inspector 에 보인다)

    // 받는 중에 프로필이 닫히면 코루틴이 멈춘다 — 다시 열었을 때 눌리게
    private void OnDisable() { busy = false; followBusy = false; }

    /// <summary>ProfileManager 가 프로필을 그릴 때 — 오른쪽 위에 공유(내 것 · 남의 것) · X 는 왼쪽 위. 팔로우 동그라미는 팔로우 여부를 받은 뒤(SetFollow)</summary>
    public void Refresh(bool mine, string userId = null)
    {
        who = mine ? null : userId;
        if (button != null) button.gameObject.SetActive(mine || !string.IsNullOrEmpty(who));
        followBusy = false;
        if (follow != null) follow.gameObject.SetActive(false);
        if (closeGroup == null) return;
        closeGroup.alpha = 1f;
        closeGroup.blocksRaycasts = true;
        var rt = closeGroup.transform as RectTransform;
        if (rt == null) return;
        if (!placed)
        {
            placed = true;
            closeMin = rt.anchorMin; closeMax = rt.anchorMax; closePivot = rt.pivot; closePos = rt.anchoredPosition;
        }
        // 가운데 세로줄을 기준으로 뒤집은 자리 — 오른쪽 위에서 떨어진 만큼 왼쪽 위에서 (남의 프로필도 · 12-09)
        rt.anchorMin = new Vector2(1f - closeMax.x, closeMin.y);
        rt.anchorMax = new Vector2(1f - closeMin.x, closeMax.y);
        rt.pivot = new Vector2(1f - closePivot.x, closePivot.y);
        rt.anchoredPosition = new Vector2(-closePos.x, closePos.y);
    }

    /// <summary>ProfileManager 가 남의 프로필 팔로우 여부를 받았을 때 — 지금 위치를 공개해 내게 보이는 사람이면 팔로우 동그라미 (사람+ · 팔로우 중이면 사람✓)</summary>
    public void SetFollow(bool following)
    {
        followBusy = false;
        if (follow == null) return;
        bool show = !string.IsNullOrEmpty(who) && LocationOpen(who);
        follow.gameObject.SetActive(show);
        if (followIcon != null && (following ? followDone : followAdd) != null) followIcon.sprite = following ? followDone : followAdd;
    }

    /// <summary>위치를 공개해 지금 내게 보이는 사람 — 근처 사람 목록(30초 안)에 왔거나 지도에 자리를 보여 주는 친구</summary>
    public static bool LocationOpen(string id)
    {
        if (string.IsNullOrEmpty(id)) return false;
        if (R0926GuideArrow.IsLive(id)) return true;
        foreach (var f in R0926FriendsMap.Shared)
            if (f != null && f.id == id) return true;
        return false;
    }

    // 팔로우 동그라미 — 아래 팔로우 · 팔로잉 단추와 같은 길(서버 상태를 보고 뒤집는다). 답이 올 때까지 다시 누르지 않는다 (두 번 눌러 되돌아가지 않게)
    public void Follow()
    {
        if (followBusy && Time.unscaledTime - followAt < FollowWait || string.IsNullOrEmpty(who)) return;
        if (!R0926HuntApi.CanCall)
        {
            if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            return;
        }
        var pm = ProfileManager.Instance;
        if (pm == null) return;
        followBusy = true;
        followAt = Time.unscaledTime;
        pm.ToggleFollow();
    }

    public void Share()
    {
        if (busy) return;
        if (!R0926HuntApi.CanCall)
        {
            if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            return;
        }
#if UNITY_EDITOR
        if (EditorReply != null) { EditorAskedFor = who ?? ""; var r = EditorReply(); Done(r.Item1, JSON.Parse(r.Item2 ?? "{}")); return; }
#endif
        busy = true;
        var body = new JSONObject();
        if (!string.IsNullOrEmpty(who)) body["user_id"] = who;   // 남의 프로필 — 그 사람 링크 (12-09)
        StartCoroutine(R0926HuntApi.Post("/api/profile/share", body, (code, j) => { busy = false; Done(code, j); }));
    }

    private void Done(long code, JSONNode j)
    {
        string url = j != null ? (string)j["url"] : null;
        string text = j != null ? (string)j["text"] : null;
        if (code != 200 || string.IsNullOrEmpty(url))
        {
            if (ToastManager.Instance != null) ToastManager.Instance.ShowError(R0926LocalizedText.Say("링크를 만들지 못했어요 — 잠시 뒤 다시 해 주세요",
                "Couldn't create the link — try again later", "リンクを作成できませんでした — しばらくしてからお試しください", "无法生成链接 — 请稍后再试", "No se pudo crear el enlace — inténtalo más tarde"));
            return;
        }
        // 글 + 링크 — 카톡은 링크의 미리보기 카드를 붙인다
        string title = R0926LocalizedText.Say(chooserTitle, "Share profile link", "プロフィールリンクを共有", "分享主页链接", "Compartir enlace del perfil");
        if (R0926Share.Text(string.IsNullOrEmpty(text) ? url : text + "\n" + url, title)) return;
        if (ToastManager.Instance != null) ToastManager.Instance.ShowSuccess(R0926LocalizedText.Say("링크를 복사했어요 — 붙여 넣어 보내 주세요",
            "Link copied — paste it to share", "リンクをコピーしました — 貼り付けて送ってください", "链接已复制 — 粘贴即可发送", "Enlace copiado — pégalo para compartir"));
    }
}
