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
/// 지금 위치를 공개해 내게 보이는 사람이면(근처 사람 · 지도 친구) 공유 왼쪽에 길안내 동그라미 —
/// 12-11 대표님 「프로필 우측상단 공유버튼 좌측에 '팔로우' 버튼은 길안내 버튼을 말한거였어. 장소의 경우 길안내를 상세페이지에서 할 수 있는데
/// 사용자의 경우에는 길안내 버튼이 없는 상태여서 그걸 만들어달라고 한거야」 — 장소 상세 「길안내」와 같은 화살표 그림 ·
/// 누르면 프로필을 닫고 그 사람에게 길안내(R0926GuideArrow.GuidePerson — 앱을 켠 사람이면 지금 자리를 따라간다 · 목록 · 지도의 사람 이름과 같은 길).
/// 뒤로가기 · 아래로 밀어 닫기 · 도크 X 는 그대로 닫는다.
/// </summary>
public class R0926ProfileShare : MonoBehaviour
{
    [SerializeField] private Button button;
    [SerializeField] private CanvasGroup closeGroup;   // 프로필 X(CloseButton) — 내 프로필에선 왼쪽 위로 (12-04)
    [SerializeField] private string chooserTitle = "프로필 링크 공유";
    [SerializeField] private Button guide;             // 남의 프로필 — 공유 왼쪽 길안내 동그라미 (위치공개 중인 사람만 · 12-11)

    private bool busy;
    private string who;                                    // 남의 프로필이면 그 사람 아이디 (내 프로필 null)
    private float guideCheckAt;                            // 길안내 동그라미 — 위치공개(근처 사람 · 지도 친구)가 바뀌면 0.5초 안에 따라 보인다
    private bool placed;                                   // X 의 처음 자리(오른쪽 위)를 기억했다
    private Vector2 closeMin, closeMax, closePivot, closePos;

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 대신 이 답 (응답 코드 · 본문 JSON 글 — 에디터 쪽은 SimpleJSON 이름이 다른 꾸러미와 겹쳐 글로 넘긴다)</summary>
    public static Func<(long, string)> EditorReply;
    /// <summary>플레이 시험 — 마지막으로 공유를 누른 프로필 (남의 것이면 그 아이디 · 내 것이면 빈 글)</summary>
    public static string EditorAskedFor;
    public bool EditorGuideShown => guide != null && guide.gameObject.activeInHierarchy;
#endif

    // 누르면 Share — 에디터 단계(Redesign0926ApplyProfileShare)가 버튼에 이어 둔다 (Inspector 에 보인다)

    // 받는 중에 프로필이 닫히면 코루틴이 멈춘다 — 다시 열었을 때 눌리게
    private void OnDisable() { busy = false; }

    /// <summary>ProfileManager 가 프로필을 그릴 때 — 오른쪽 위에 공유(내 것 · 남의 것) · X 는 왼쪽 위 · 위치공개 중인 남이면 공유 왼쪽에 길안내</summary>
    public void Refresh(bool mine, string userId = null)
    {
        who = mine ? null : userId;
        if (button != null) button.gameObject.SetActive(mine || !string.IsNullOrEmpty(who));
        ShowGuide();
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

    // 위치공개가 켜지고 꺼지는 것을 따라 (근처 사람 목록은 30초 안에 온 사람만 · 지도 친구는 1분마다 새로)
    private void Update()
    {
        if (Time.unscaledTime < guideCheckAt) return;
        guideCheckAt = Time.unscaledTime + 0.5f;
        ShowGuide();
    }

    private void ShowGuide()
    {
        if (guide == null) return;
        bool show = !string.IsNullOrEmpty(who) && LocationOpen(who);
        if (guide.gameObject.activeSelf != show) guide.gameObject.SetActive(show);
    }

    /// <summary>위치를 공개해 지금 내게 보이는 사람 — 근처 사람 목록(30초 안)에 왔거나 지도에 자리를 보여 주는 친구</summary>
    public static bool LocationOpen(string id) => Where(id, out _, out _, out _);

    /// <summary>그 사람의 지금 자리 · 이름(@아이디) — 근처 사람 목록이 먼저(지금 자리), 없으면 지도 친구의 마지막 자리</summary>
    public static bool Where(string id, out float lat, out float lon, out string name)
    {
        lat = lon = 0f; name = null;
        if (string.IsNullOrEmpty(id)) return false;
        if (P2PManager.Instance != null && P2PManager.Instance.TryGetNearbyUser(id, out var u) && u != null)
        {
            lat = (float)u.latitude; lon = (float)u.longitude; name = "@" + u.username;
            return true;
        }
        foreach (var f in R0926FriendsMap.Shared)
            if (f != null && f.id == id)
            {
                lat = (float)f.lat; lon = (float)f.lon; name = "@" + f.name;
                return true;
            }
        return false;
    }

    // 길안내 동그라미 — 프로필을 닫고 그 사람에게 (목록 · 지도의 사람 이름을 눌러 「안내할까요?」에서 확인한 것과 같은 길).
    // 장소 상세의 「길안내」처럼 묻지 않고 바로 — 일부러 누르는 단추라서
    public void Guide()
    {
        if (string.IsNullOrEmpty(who)) return;
        if (!Where(who, out float lat, out float lon, out string name))
        {
            R0926ShopApi.Toast("지금은 이 분의 위치를 알 수 없어요");
            ShowGuide();
            return;
        }
        bool started = R0926Notch.Guide(lat, lon, null, name);
        if (R0926GuideArrow.GuidePerson(who, lat, lon, name)) started = true;
        if (!started)
        {
            if (ToastManager.Instance != null) ToastManager.Instance.ShowError(R0926LocalizedText.Say("길안내를 시작하지 못했어요",
                "Couldn't start directions", "案内を開始できませんでした", "无法开始导航", "No se pudo iniciar la guía"));
            return;
        }
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.TriggerLightHaptic();
        // 프로필을 닫되 열어 준 곳(목록 시트 · 대화창 · 팔로우 목록)으로 돌아가지 않는다 — AR 화면 아래 화살표가 보이게
        if (ProfileManager.Instance != null) ProfileManager.Instance.CloseAway();
        var rows = FindAnyObjectByType<R0926PlaceRows>();
        if (rows != null) rows.CloseForGuide();
        R0926NearModal.CloseForGuide();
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
