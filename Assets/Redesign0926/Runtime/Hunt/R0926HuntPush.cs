using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 보물찾기 알림(hunt_new · start · found · message · extend · end)을 누르면 — '추가' 창 보물찾기 카드의 그 게임 상세로.
/// 끝 알림에 review=1(별점 자격)이 붙어 있으면 주최자 프로필로.
/// 알림은 시작화면보다 먼저 올 수 있다 — 받아 두었다가 시작화면·첫 안내가 걷히고 로그인이 돌아오면 연다.
/// 위에 덮인 창은 닫고 연다 — 프로필·팔로우 목록·대화방·메시지 목록은 바로, 나머지(목록 …)는 뒤로가기 순서대로 (추가 창은 그대로 둔다).
/// 메시지 탭의 보물찾기 말풍선을 눌렀을 때도 같은 길로 연다(OpenHunt).
/// FirebaseNotification 이 부른다 — 안드로이드: 알림바에서 눌러 열림 · 앱을 보는 중 띄운 알림을 누름 / 아이폰: 눌러 열림 · 보는 중 뜬 배너를 누름.
/// 추가 창이 켜진 채 연 프로필(카드의 주최자 · 별점 알림)은 추가 창 위로 올린다 — 프로필 창이 캔버스에서 추가 창보다 앞 순서라 뒤에 가려졌다.
/// 새 팔로워 알림(notification_type=follow)도 같은 길로 — 덮인 창을 추가 창까지 닫고 내 팔로워 탭을 연다. 그 사람은 맨 위에 두고 잠깐 밝힌다 (B8, 10-18).
/// 공유 링크(woopang://hunt?id=…&amp;c=… — woopang.com/hunt/&lt;번호&gt; 의 '우팡 앱에서 열기')로 열려도 같은 길로 — 코드가 있으면 바로 참가 (10-26).
/// 메시지·공지 알림(type=dm · admin_broadcast)도 같은 길로 — 덮인 창을 추가 창까지 닫고 그 대화방을 연다 (L12).
/// 프로필 공유 링크(woopang://profile?t=&lt;토큰&gt; — woopang.com/u/&lt;토큰&gt; 의 '우팡 앱에서 열기')는 토큰으로 그 사람을 찾아 덮인 창을 다 닫고 그 프로필을 연다.
/// 로그인 전이면 로그인 안내를 띄우고 로그인하면 이어서 연다 · 없는 링크면 안내만 (12-01, 11-30 대표님 「링크공유」).
/// 장소 공유 링크(woopang://place?t=&lt;토큰&gt; — woopang.com/p/&lt;토큰&gt;)는 덮인 창을 다 닫고 그 장소를 두 번 누른 것과 같은 창으로 — 거리와 상관없이 · 로그인 없이 (12-04 · R0926PlaceLink).
/// 닮은 견종 카드 링크 화면(woopang.com/pet/&lt;토큰&gt;)의 「우리 아이도 찾아보기」(woopang://pet)는 덮인 창을 닫고 인증했으면 내 카드 · 아니면 인증 창 (12-12 · R0926PetGate.OpenFromLink).
/// 릴레이 보물찾기 알림(relay_team · relay_rival — 팀원 도착 · 통과 · 완주 · 경쟁팀 소식)은 보물찾기 카드의 릴레이 쪽에서 그 팀(team_id = 받는 사람의 팀)을 연다.
/// 그 팀 화면을 보고 있는 중 오면 다시 받기만 (12-18 대표님 「팀원들과 함께 공유하면서 플레이될 수 있도록 실시간으로」).
/// </summary>
public class R0926HuntPush : MonoBehaviour
{
    [SerializeField] private Button plusButton;                 // 도크 '추가' — 누른 것처럼 연다 (여는 로직은 버튼 것 그대로)
    [SerializeField] private GameObject uploadPage;              // 추가 창 — 위에 덮인 창을 닫다가 여기서 멈춘다
    [SerializeField] private SwipePanelController swipe;
    [SerializeField] private R0926HuntCard card;

    private static bool pending;
    private static string pendingHunt, pendingHost;
    private static bool pendingProfile;
    private static bool pendingFollow;      // 보물찾기 대신 내 팔로워 탭으로
    private static string pendingFollower;  // 맨 위에 둘 새 팔로워 아이디
    private static string lastKey;
    private static float lastAt = -99f;
    private static bool pendingLink;        // 공유 링크로 열림 — 상세 대신 R0926HuntCard.OpenLink (코드가 있으면 바로 참가)
    private static string pendingLinkCode;
    private static bool pendingLinkGift;    // 선물 보물 링크(g=1 · 12-12) — 반려동물 인증을 묻지 않고 바로 참가
    private static bool pendingChat;        // 보물찾기 대신 그 사람과의 대화방으로
    private static string pendingChatUser, pendingChatName;
    private static bool pendingShare;       // 보물찾기 대신 프로필 공유 링크의 그 사람 프로필로
    private static string pendingShareToken;
    private static string waitShareToken;   // 로그인 전에 들어온 프로필 링크 — 로그인하면 이어서 연다 (10분 지나면 잊는다)
    private static float waitShareAt;
    private static bool pendingPlace;       // 보물찾기 대신 장소 공유 링크의 그 장소 창으로 (12-04)
    private static string pendingPlaceToken;
    private static bool pendingPet;         // 닮은 견종 카드 링크의 「우리 아이도 찾아보기」 — 인증 창 · 내 카드로 (12-12)
    private static bool sharePet;           // 닮은 견종 카드 링크의 「프로필 보기」(woopang://profile?t=…&pet=1 · 12-12) — 그 프로필을 연 뒤 그 아이 카드까지
    private static int pendingRelay;        // 릴레이 알림 — 보물찾기 카드의 릴레이 쪽 · 그 팀 번호 (12-18)

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버 대신 토큰 → (응답 코드 · 본문 JSON 글 — 에디터 쪽은 SimpleJSON 이름이 다른 꾸러미와 겹쳐 글로 넘긴다)</summary>
    public static Func<string, (long, string)> EditorResolve;
#endif

    private bool running;
    private float readySince = -1f;
    private FirstTimeGuide guide;
    private Transform profileNext;   // 추가 창 위로 올린 프로필을 닫히면 돌려 둘 자리 (원래 바로 뒤에 있던 형제)

    public static bool Is(string msgType) => !string.IsNullOrEmpty(msgType) && msgType.StartsWith("hunt_");
    public static bool IsRelay(string msgType) => !string.IsNullOrEmpty(msgType) && msgType.StartsWith("relay_");

    /// <summary>알림 데이터(msg_type · hunt_id · host_id · review)로 연다 — 릴레이 알림(relay_*)이면 그 팀 릴레이 화면. 보물찾기 · 릴레이 알림이 아니면 false</summary>
    public static bool Open(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("msg_type", out var type)) return false;
        if (IsRelay(type)) return OpenRelay(data);
        if (!Is(type)) return false;
        data.TryGetValue("hunt_id", out var hunt);
        data.TryGetValue("host_id", out var host);
        Open(hunt, host, data.TryGetValue("review", out var review) && review == "1");
        return true;
    }

    /// <summary>알림을 누름 — 같은 알림이 두 길로 와도(FCM 콜백 · 앱을 연 인텐트) 한 번만 연다</summary>
    public static void Open(string huntId, string hostId, bool review)
    {
        bool toProfile = review && !string.IsNullOrEmpty(hostId);
        if (!toProfile && !int.TryParse(huntId, out _)) return;
        string key = huntId + "|" + hostId + "|" + toProfile;
        if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingHunt = huntId;
        pendingHost = hostId;
        pendingProfile = toProfile;
        pendingFollow = false;
        pendingLink = false;
        pendingChat = false;
        ForgetShare();
        pending = true;
    }

    /// <summary>릴레이 알림 데이터(msg_type relay_* · team_id)를 누름 — 그 팀 릴레이 화면으로. 릴레이 알림이 아니면 false</summary>
    public static bool OpenRelay(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("msg_type", out var type) || !IsRelay(type)) return false;
        if (data.TryGetValue("team_id", out var team) && int.TryParse(team, out int tid)) OpenRelay(tid);
        return true;
    }

    /// <summary>릴레이 알림을 누름 (안드로이드 앱이 띄운 알림 relay|팀 번호 · 알림바 인텐트) — 두 길로 와도 한 번만</summary>
    public static void OpenRelay(int teamId)
    {
        if (teamId <= 0) return;
        string key = "relay|" + teamId;
        if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingHunt = pendingHost = null;
        pendingProfile = pendingFollow = pendingLink = pendingChat = false;
        ForgetShare();
        pendingRelay = teamId;
        pending = true;
    }

    /// <summary>앱을 보는 중 온 릴레이 알림 — 그 팀 릴레이 화면을 보고 있으면 바로 다시 받고 true (알림을 띄우지 않는다)</summary>
    public static bool RefreshRelay(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("team_id", out var team) || !int.TryParse(team, out int tid)) return false;
        var r = R0926Relay.I;
        return r != null && r.RefreshIfShowing(tid);
    }

    /// <summary>보물찾기 공유 링크로 앱이 열렸다 (woopang://hunt?id=…&amp;c=… · https://woopang.com/hunt/&lt;번호&gt;?c=…) — 그 게임으로, 코드가 있으면 바로 참가.
    /// 보물찾기 링크가 아니면 false. 같은 링크가 두 길로 와도(앱을 연 주소 · 링크 알림) 한 번만</summary>
    public static bool OpenLink(string url)
    {
        if (!TryParseLink(url, out int id, out string code, out bool gift)) return false;
        string key = "link|" + id + "|" + code + (gift ? "|g" : "");
        if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return true;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingHunt = id.ToString();
        pendingHost = null;
        pendingProfile = false;
        pendingFollow = false;
        pendingLink = true;
        pendingLinkCode = code;
        pendingLinkGift = gift && code != null;   // 선물은 코드로 들어오는 게임만
        pendingChat = false;
        ForgetShare();
        pending = true;
        return true;
    }

    /// <summary>공유 링크에서 게임 번호와 참가 코드(영문·숫자만 · 대문자 · 12자까지)를 꺼낸다</summary>
    public static bool TryParseLink(string url, out int id, out string code) => TryParseLink(url, out id, out code, out _);

    /// <summary>위와 같고, 선물 보물 링크(g=1 · 12-12 — 받는 사람은 반려동물 인증 없이 참가)인지도</summary>
    public static bool TryParseLink(string url, out int id, out string code, out bool gift)
    {
        id = 0; code = null; gift = false;
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        string scheme = uri.Scheme.ToLowerInvariant(), host = uri.Host.ToLowerInvariant(), idText;
        if (scheme == "woopang" && host == "hunt") idText = Query(uri.Query, "id");
        else if ((scheme == "https" || scheme == "http") && (host == "woopang.com" || host == "www.woopang.com") && uri.AbsolutePath.StartsWith("/hunt/"))
            idText = uri.AbsolutePath.Substring("/hunt/".Length).TrimEnd('/');
        else return false;
        if (!int.TryParse(idText, NumberStyles.None, CultureInfo.InvariantCulture, out id) || id <= 0) { id = 0; return false; }
        var sb = new StringBuilder();
        foreach (char ch in Query(uri.Query, "c") ?? "")
            if (sb.Length < 12 && ((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9'))) sb.Append(char.ToUpperInvariant(ch));
        code = sb.Length > 0 ? sb.ToString() : null;
        gift = Query(uri.Query, "g") == "1";
        return true;
    }

    /// <summary>프로필 공유 링크로 앱이 열렸다 (woopang://profile?t=&lt;토큰&gt; · https://woopang.com/u/&lt;토큰&gt;) — 그 사람 프로필로.
    /// 프로필 링크가 아니면 false. 같은 링크가 두 길로 와도 한 번만</summary>
    public static bool OpenProfileLink(string url)
    {
        if (!TryParseProfileLink(url, out string token)) return false;
        string key = "profile|" + token;
        if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return true;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingFollow = false;
        pendingLink = false;
        pendingChat = false;
        pendingPlace = false;
        pendingPet = false;
        pendingRelay = 0;
        pendingPlaceToken = null;
        waitShareToken = null;
        pendingShareToken = token;
        sharePet = PetFlag(url);
        pendingShare = true;
        pending = true;
        return true;
    }

    // 닮은 견종 카드 링크 화면에서 연 프로필 링크(…&pet=1) — 프로필 위에 그 아이 카드까지 연다
    private static bool PetFlag(string url)
    {
        return Uri.TryCreate((url ?? "").Trim(), UriKind.Absolute, out var uri) && Query(uri.Query, "pet") == "1";
    }

    /// <summary>장소 공유 링크로 앱이 열렸다 (woopang://place?t=&lt;토큰&gt; · https://woopang.com/p/&lt;토큰&gt;) — 그 장소 창으로.
    /// 장소 링크가 아니면 false. 같은 링크가 두 길로 와도 한 번만</summary>
    public static bool OpenPlaceLink(string url)
    {
        if (!R0926PlaceLink.TryParse(url, out string token)) return false;
        string key = "place|" + token;
        if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return true;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingFollow = false;
        pendingLink = false;
        pendingChat = false;
        ForgetShare();
        pendingPlaceToken = token;
        pendingPlace = true;
        pending = true;
        return true;
    }

    /// <summary>닮은 견종 카드 링크 화면의 「우리 아이도 찾아보기」(woopang://pet) — 인증 창 · 내 카드로. 아니면 false</summary>
    public static bool OpenPetLink(string url)
    {
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme.ToLowerInvariant() != "woopang" || uri.Host.ToLowerInvariant() != "pet") return false;
        if (lastKey == "pet" && Time.realtimeSinceStartup - lastAt < 10f) return true;
        lastKey = "pet";
        lastAt = Time.realtimeSinceStartup;
        pendingFollow = false;
        pendingLink = false;
        pendingChat = false;
        ForgetShare();
        pendingPet = true;
        pending = true;
        return true;
    }

    /// <summary>프로필 공유 링크에서 토큰(영문 · 숫자 · - _ 12~32자 — 서버 profile_share._TOKEN 과 같다)을 꺼낸다</summary>
    public static bool TryParseProfileLink(string url, out string token)
    {
        token = null;
        if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        string scheme = uri.Scheme.ToLowerInvariant(), host = uri.Host.ToLowerInvariant(), t;
        if (scheme == "woopang" && host == "profile") t = Query(uri.Query, "t");
        else if ((scheme == "https" || scheme == "http") && (host == "woopang.com" || host == "www.woopang.com") && uri.AbsolutePath.StartsWith("/u/"))
            t = uri.AbsolutePath.Substring("/u/".Length).TrimEnd('/');
        else return false;
        if (string.IsNullOrEmpty(t) || t.Length < 12 || t.Length > 32) return false;
        foreach (char ch in t)
            if (!((ch >= 'A' && ch <= 'Z') || (ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9') || ch == '-' || ch == '_')) return false;
        token = t;
        return true;
    }

    // 다른 알림 · 링크가 새로 오면 기다리던 프로필 · 장소 링크는 잊는다 (새것이 이긴다)
    private static void ForgetShare()
    {
        pendingShare = pendingPlace = pendingPet = sharePet = false;
        pendingShareToken = waitShareToken = pendingPlaceToken = null;
        pendingRelay = 0;
    }

    private static string Query(string query, string key)
    {
        foreach (var part in (query ?? "").TrimStart('?').Split('&'))
        {
            int eq = part.IndexOf('=');
            if ((eq >= 0 ? part.Substring(0, eq) : part) == key) return eq >= 0 ? Uri.UnescapeDataString(part.Substring(eq + 1).Replace('+', ' ')) : "";
        }
        return null;
    }

    /// <summary>새 팔로워 알림 데이터(notification_type=follow · from_username)면 내 팔로워 탭으로. 아니면 false</summary>
    public static bool OpenFollow(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("notification_type", out var type) || type != "follow") return false;
        data.TryGetValue("from_username", out var from);
        OpenFollowers(from, false);
        return true;
    }

    /// <summary>내 팔로워 탭을 열고 그 사람을 맨 위에. 알림은 두 길로 와도 한 번만 · 메세지 탭의 알림 줄(again)은 누를 때마다</summary>
    public static void OpenFollowers(string fromUsername, bool again)
    {
        string key = "follow|" + fromUsername;
        if (!again && key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingFollower = fromUsername;
        pendingFollow = true;
        pendingLink = false;
        pendingChat = false;
        ForgetShare();
        pending = true;
    }

    public static bool IsChat(string type) => type == "dm" || type == "admin_broadcast";

    /// <summary>메시지·공지 알림 데이터(type · sender_id · sender_username)면 그 대화방으로. 아니면 false</summary>
    public static bool OpenChat(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("type", out var type) || !IsChat(type)) return false;
        data.TryGetValue("sender_id", out var id);
        data.TryGetValue("sender_username", out var name);
        OpenChat(type, id, name);
        return true;
    }

    /// <summary>알림을 누름 — 그 대화방을 연다. 같은 알림이 두 길로 와도 한 번만. 공지는 보낸 사람이 없어도 WOOPANG 방으로</summary>
    public static void OpenChat(string type, string userId, string username)
    {
        if (type == "admin_broadcast")
        {
            if (string.IsNullOrEmpty(userId)) userId = MessagePanelManager.WoopangId;
            if (string.IsNullOrEmpty(username)) username = "WOOPANG";
        }
        if (string.IsNullOrEmpty(userId)) return;
        string key = "chat|" + userId;
        if (key == lastKey && Time.realtimeSinceStartup - lastAt < 10f) return;
        lastKey = key;
        lastAt = Time.realtimeSinceStartup;
        pendingChatUser = userId;
        pendingChatName = username;
        pendingChat = true;
        pendingFollow = false;
        pendingLink = false;
        ForgetShare();
        pending = true;
    }

    /// <summary>메세지 탭의 보물찾기 말풍선을 누름 — 알림과 같은 길로 (덮인 대화창·메세지창을 닫고 그 게임 상세). 같은 게임을 다시 눌러도 연다</summary>
    public static void OpenHunt(int huntId)
    {
        pendingHunt = huntId.ToString();
        pendingHost = null;
        pendingProfile = false;
        pendingFollow = false;
        pendingLink = false;
        pendingChat = false;
        ForgetShare();
        pending = true;
    }

    /// <summary>앱을 보는 중 그 게임 소식이 오면 — 그 게임 상세를 보고 있으면 바로 다시 받고 true (알림은 띄우지 않는다)</summary>
    public static bool RefreshShowing(IDictionary<string, string> data)
    {
        if (data == null || !data.TryGetValue("hunt_id", out var hunt) || !int.TryParse(hunt, out int id)) return false;
        var c = FindAnyObjectByType<R0926HuntCard>();   // 켜진 것만 — 추가 창이 닫혀 있으면 없다
        return c != null && c.RefreshIfShowing(id);
    }

    // 에디터에서 도메인 리로드 없이 플레이를 다시 시작해도 '앱을 새로 켠 것'과 같게
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLaunch()
    {
        pending = pendingProfile = pendingFollow = pendingLink = pendingLinkGift = pendingChat = pendingShare = pendingPlace = pendingPet = sharePet = false;
        pendingHunt = pendingHost = pendingFollower = pendingLinkCode = pendingChatUser = pendingChatName = lastKey = null;
        pendingShareToken = waitShareToken = pendingPlaceToken = null;
        pendingRelay = 0;
        lastAt = -99f;
    }

    // 공유 링크 — 꺼진 앱이 링크로 켜지면 Application.absoluteURL, 켜진 앱이면 deepLinkActivated (로그인 링크 woopang://auth 는 LoginManager)
    private void OnEnable() => Application.deepLinkActivated += OnDeepLink;
    private void OnDisable() => Application.deepLinkActivated -= OnDeepLink;
    private void Start() => OnDeepLink(Application.absoluteURL);
    private static void OnDeepLink(string url)
    {
        if (!OpenLink(url) && !OpenProfileLink(url) && !OpenPlaceLink(url)) OpenPetLink(url);
    }

    private void Update()
    {
        // 로그인 전에 들어온 프로필 링크 — 로그인하면 이어서 연다
        if (waitShareToken != null && !pending && !running)
        {
            if (Time.realtimeSinceStartup - waitShareAt > 600f) waitShareToken = null;
            else if (R0926HuntApi.CanCall)
            {
                pendingShareToken = waitShareToken;
                waitShareToken = null;
                pendingShare = true;
                pending = true;
            }
        }
        if (!pending || running) return;
        if (!Ready()) { readySince = -1f; return; }
        if (readySince < 0f) readySince = Time.unscaledTime;
        if (Time.unscaledTime - readySince < 0.5f) return;                                // 시작화면이 걷히는 중
        if (!R0926HuntApi.CanCall && !pendingPlace && Time.unscaledTime - readySince < 8f) return;   // 자동 로그인이 돌아오는 중 — 끝내 안 되면 카드가 로그인 안내를 띄운다 (장소 링크는 로그인 없이)
        StartCoroutine(Route());
    }

    // 그리기 직전에 맞춘다 — 같은 프레임에 켜진 프로필도 가려진 채 한 번 그려지지 않게. 닫히면 제자리로 (다른 데서 여는 프로필은 예전 순서 그대로)
    private void LateUpdate()
    {
        var pm = ProfileManager.Instance;
        var profile = pm != null && pm.fullProfilePanel != null ? pm.fullProfilePanel.transform : null;
        if (profile == null || uploadPage == null) return;
        var page = uploadPage.transform;
        if (profileNext == null)
        {
            if (!profile.gameObject.activeInHierarchy || !uploadPage.activeInHierarchy || profile.parent != page.parent) return;
            int at = profile.GetSiblingIndex();
            if (at > page.GetSiblingIndex()) return;
            profileNext = profile.parent.GetChild(at + 1);
            profile.SetSiblingIndex(page.GetSiblingIndex());
        }
        else if (!profile.gameObject.activeSelf)
        {
            if (profileNext.parent == profile.parent)
            {
                int to = profileNext.GetSiblingIndex();
                if (profile.GetSiblingIndex() < to) to--;
                profile.SetSiblingIndex(to);
            }
            profileNext = null;
        }
    }

    private bool Ready()
    {
        if (BootOverlay.Showing) return false;
        if (guide == null) guide = FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
        return guide == null || !guide.Showing;
    }

    private IEnumerator Route()
    {
        running = true;
        pending = false;
        string hunt = pendingHunt, host = pendingHost, follower = pendingFollower;
        bool toProfile = pendingProfile, toFollowers = pendingFollow, link = pendingLink;
        string linkCode = pendingLinkCode, chatUser = pendingChatUser, chatName = pendingChatName;
        bool linkGift = link && pendingLinkGift && !string.IsNullOrEmpty(linkCode);
        pendingLinkGift = false;
        bool toChat = pendingChat;
        bool toShare = pendingShare, toPlace = pendingPlace, toPet = pendingPet;
        string shareToken = pendingShareToken, placeToken = pendingPlaceToken;
        int relay = pendingRelay;
        pendingRelay = 0;
        pendingFollow = pendingLink = pendingChat = pendingShare = pendingPlace = pendingPet = false;
        pendingLinkCode = pendingChatUser = pendingChatName = pendingShareToken = pendingPlaceToken = null;
        if (relay > 0)
        {
            yield return OpenRelayTeam(relay);
            running = false;
            yield break;
        }
        if (toPlace)
        {
            yield return OpenPlace(placeToken);
            running = false;
            yield break;
        }
        if (toPet)
        {
            R0926PetGate.OpenFromLink();
            running = false;
            yield break;
        }
        if (toShare)
        {
            bool petToo = sharePet;
            sharePet = false;
            yield return OpenShared(shareToken, petToo);
            running = false;
            yield break;
        }
        var messages = MessagePanelManager.Instance;
        if (toChat && messages != null && messages.IsChatRoomOpenForUser(chatUser)) { running = false; yield break; }   // 이미 그 대화방을 보고 있다
        if (toChat && chatUser != MessagePanelManager.WoopangId && !R0926HuntApi.CanCall)   // 로그인이 끝내 안 돌아왔다 — 빈 대화방 대신 로그인 안내 (공지 방은 로그인 없이도 읽는다)
        {
            if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            running = false;
            yield break;
        }
        // 반려동물 인증 전 — 대화방(우팡 고객센터 말고) · 보물찾기는 보던 화면을 그대로 두고 「인증 / 나중에」만 (12-01).
        // 선물 보물 링크는 묻지 않고 바로 (12-12 대표님 「선물은 인증 없이 열기」)
        bool toHunt = !toChat && !toFollowers && !toProfile && card != null && int.TryParse(hunt, out _);
        if (((toChat && chatUser != MessagePanelManager.WoopangId) || (toHunt && !linkGift)) && !R0926PetGate.Check()) { running = false; yield break; }
        // 프로필·팔로우 목록·대화방은 열어 준 곳으로 돌아가지 않고 바로 닫는다 — 팔로우 목록 → 프로필, 대화방 → 메시지 목록이
        // 닫히며 앞 창을 되살려 상세 위에 겹쳤다 (10-13 대표님). 나머지 창은 뒤로가기 순서대로
        if (FollowManager.Instance != null) FollowManager.Instance.CloseAway();
        if (ProfileManager.Instance != null) ProfileManager.Instance.CloseAway();
        if (MessagePanelManager.Instance != null) MessagePanelManager.Instance.CloseAway();
        yield return CloseCovering(!toFollowers && !toChat);   // 팔로워 탭·대화방은 추가 창까지 닫고 연다 (닫기를 누르면 메인으로)
        if (toChat)
        {
            if (messages != null) messages.OpenChatRoom(chatUser, chatName, null, chatUser == MessagePanelManager.WoopangId);
        }
        else if (toFollowers)
        {
            var me = LoginManager.Instance != null ? LoginManager.Instance.CurrentUser : null;
#if UNITY_EDITOR
            if (me == null && !string.IsNullOrEmpty(R0926HuntApi.EditorTestUser)) me = new UserData { id = R0926HuntApi.EditorTestUser, username = R0926HuntApi.EditorTestUser };   // 플레이 시험 — 로그인 없이 시험 아이디로
#endif
            if (me != null && FollowManager.Instance != null) FollowManager.Instance.ShowNewFollower(me.id, me.username, follower);
        }
        else if (toProfile)
        {
            // 별점 알림 — 주최자 프로필의 보물찾기 칸을 펼쳐 별점 남기기까지 내린다
            R0926HuntProfile.ExpandNext(host, true, hunt);
            if (ProfileManager.Instance != null) ProfileManager.Instance.ShowProfile(host);
        }
        else if (card != null && int.TryParse(hunt, out int id))
        {
            if (R0926HuntDock.Instance != null) { if (linkGift) R0926HuntDock.Instance.OpenForGift(); else R0926HuntDock.Instance.Open(); }   // 도크 '보물찾기' 칸을 누른 것처럼 — 보물찾기 카드 한 장으로 (11-09)
            else if (uploadPage != null && !uploadPage.activeInHierarchy && plusButton != null) plusButton.onClick.Invoke();
            yield return null;
            yield return null;   // 추가 창이 켜지며 첫 장으로 돌아간 뒤에 넘긴다
            if (swipe != null) swipe.SwitchToPanel(2);
            float until = Time.unscaledTime + 3f;
            while (!card.isActiveAndEnabled && Time.unscaledTime < until) yield return null;
            if (card.isActiveAndEnabled) card.StartCoroutine(link ? card.OpenLink(id, linkCode) : card.OpenDetail(id));
        }
        running = false;
    }

    // 릴레이 알림 — 그 팀 화면을 보고 있으면 다시 받기만. 아니면 덮인 창을 추가 창까지 닫고 보물찾기 카드 → 릴레이 쪽 → 그 팀 (반려동물 인증 전이면 도크가 「인증 / 나중에」)
    private IEnumerator OpenRelayTeam(int tid)
    {
        var relay = card != null ? card.GetComponent<R0926Relay>() : null;
        if (relay != null && relay.RefreshIfShowing(tid)) yield break;
        if (!R0926HuntApi.CanCall)
        {
            if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            yield break;
        }
        if (FollowManager.Instance != null) FollowManager.Instance.CloseAway();
        if (ProfileManager.Instance != null) ProfileManager.Instance.CloseAway();
        if (MessagePanelManager.Instance != null) MessagePanelManager.Instance.CloseAway();
        yield return CloseCovering(true);
        if (R0926HuntDock.Instance != null) R0926HuntDock.Instance.Open();
        else if (uploadPage != null && !uploadPage.activeInHierarchy && plusButton != null) plusButton.onClick.Invoke();
        yield return null;
        yield return null;   // 추가 창이 켜지며 첫 장으로 돌아간 뒤에 넘긴다
        if (swipe != null) swipe.SwitchToPanel(2);
        float until = Time.unscaledTime + 3f;
        while ((card == null || !card.isActiveAndEnabled) && Time.unscaledTime < until) yield return null;
        if (card == null || !card.isActiveAndEnabled) yield break;
        yield return null;
        relay = card.GetComponent<R0926Relay>();
        if (relay != null) relay.OpenTeam(tid);
    }

    // 프로필 공유 링크 — 토큰으로 그 사람을 찾는다(로그인 필요 · 서로 차단했으면 없다고 온다). 찾으면 덮인 창을 다 닫고(닫으면 메인으로) 연다 · 내 링크면 내 프로필.
    // 못 찾으면 보던 화면은 그대로 두고 안내만
    private IEnumerator OpenShared(string token, bool pet)
    {
        if (string.IsNullOrEmpty(token)) yield break;
        if (!R0926HuntApi.CanCall) { WaitLogin(token); sharePet = pet; yield break; }
        long code = 0;
        SimpleJSON.JSONNode j = null;
        bool stub = false;
#if UNITY_EDITOR
        if (EditorResolve != null)
        {
            stub = true;
            var r = EditorResolve(token);
            code = r.Item1;
            j = SimpleJSON.JSON.Parse(r.Item2 ?? "{}");
        }
#endif
        if (!stub) yield return R0926HuntApi.Get("/api/profile/share/resolve?t=" + Uri.EscapeDataString(token), (c, n) => { code = c; j = n; });
        if (code == 401)
        {
            // 로그인이 끊겼다 — 다시 로그인하라는 안내는 R0926HuntApi(CheckUnauthorized)가 띄운다.
            // 로그인 전처럼 기다리게 두면 앱은 아직 로그인된 줄 알아 Update 가 곧바로 다시 불러 돈다
            if (ToastManager.Instance != null) ToastManager.Instance.ShowError(L("로그인이 끊겼어요 — 다시 로그인한 뒤 링크를 눌러 주세요", "You were signed out — sign in, then tap the link again", "ログインが切れました — もう一度ログインしてからリンクをタップしてください", "登录已失效 — 请重新登录后再点击链接", "Se cerró tu sesión — inicia sesión y vuelve a tocar el enlace"));
            yield break;
        }
        string uid = j != null ? (string)j["user_id"] : null;
        if (code != 200 || string.IsNullOrEmpty(uid))
        {
            if (ToastManager.Instance != null)
                ToastManager.Instance.ShowError(code == 404
                    ? L("링크를 찾을 수 없어요 — 지워졌거나 열 수 없는 프로필이에요", "Link not found — the profile was removed or can't be opened", "リンクが見つかりません — 削除されたか、開けないプロフィールです", "找不到链接 — 该个人资料已删除或无法打开", "Enlace no encontrado — el perfil se eliminó o no se puede abrir")
                    : L("프로필을 열지 못했어요 — 잠시 뒤 다시 해 주세요", "Couldn't open the profile — try again shortly", "プロフィールを開けませんでした — 少ししてからもう一度お試しください", "无法打开个人资料 — 请稍后再试", "No se pudo abrir el perfil — inténtalo de nuevo en breve"));
            yield break;
        }
        if (FollowManager.Instance != null) FollowManager.Instance.CloseAway();
        if (ProfileManager.Instance != null) ProfileManager.Instance.CloseAway();
        if (MessagePanelManager.Instance != null) MessagePanelManager.Instance.CloseAway();
        yield return CloseCovering(false);
        var pm = ProfileManager.Instance;
        if (pm == null) yield break;
        var me = LoginManager.Instance != null ? LoginManager.Instance.CurrentUser : null;
        bool mine = me != null && me.id == uid;
        if (!(mine && pm.OpenMine(null, null))) pm.ShowProfile(uid);
        if (!pet) yield break;
        // 닮은 견종 카드 링크에서 왔다 — 프로필이 뜬 뒤 그 아이 카드를 위에 (‹ · 밀기로 닫으면 그 프로필)
        float until = Time.unscaledTime + 0.45f;
        while (Time.unscaledTime < until) yield return null;
        var modal = FindAnyObjectByType<R0926PetModal>(FindObjectsInactive.Include);
        if (modal != null) modal.OpenCard(mine ? null : uid, j != null ? (string)j["username"] : null);
    }

    // 장소 공유 링크 — 토큰을 풀고 그 장소 자료를 받은 뒤에 덮인 창을 닫고(닫으면 메인으로) 두 번 누른 것과 같은 창을 연다.
    // 못 찾으면 보던 화면은 그대로 두고 안내만 (12-04 · R0926PlaceLink)
    private IEnumerator OpenPlace(string token)
    {
        if (string.IsNullOrEmpty(token)) yield break;
        long code = 0;
        R0926PlaceLink.Place place = null;
        yield return R0926PlaceLink.Resolve(token, (c, p) => { code = c; place = p; });
        if (place == null)
        {
            if (ToastManager.Instance != null)
                ToastManager.Instance.ShowError(code == 404
                    ? L("링크를 찾을 수 없어요 — 지워졌거나 열 수 없는 장소예요", "Link not found — the place was removed or can't be opened", "リンクが見つかりません — 削除されたか、開けない場所です", "找不到链接 — 该地点已删除或无法打开", "Enlace no encontrado — el lugar se eliminó o no se puede abrir")
                    : PlaceRetryText);
            yield break;
        }
        object data = null;
        bool inAR = R0926PlaceLink.InAR(place);   // AR 에 떠 있으면 그 오브젝트의 창 — 자료를 다시 받지 않는다
        if (!inAR) yield return R0926PlaceLink.Fetch(place, d => data = d);
        if (data == null && !inAR)
        {
            if (ToastManager.Instance != null) ToastManager.Instance.ShowError(code == 200
                ? L("장소를 열지 못했어요 — 지워졌거나 잠시 열 수 없는 장소예요", "Couldn't open the place — it was removed or is unavailable", "場所を開けませんでした — 削除されたか、今は開けない場所です", "无法打开该地点 — 已被删除或暂时无法打开", "No se pudo abrir el lugar — se eliminó o no está disponible")
                : PlaceRetryText);
            yield break;
        }
        if (FollowManager.Instance != null) FollowManager.Instance.CloseAway();
        if (ProfileManager.Instance != null) ProfileManager.Instance.CloseAway();
        if (MessagePanelManager.Instance != null) MessagePanelManager.Instance.CloseAway();
        yield return CloseCovering(false);
        bool ok = false;
        yield return R0926PlaceLink.Show(place, data, r => ok = r);
        if (!ok && ToastManager.Instance != null) ToastManager.Instance.ShowError(PlaceRetryText);
    }

    private static string PlaceRetryText => L("장소를 열지 못했어요 — 잠시 뒤 다시 해 주세요", "Couldn't open the place — try again shortly", "場所を開けませんでした — 少ししてからもう一度お試しください", "无法打开该地点 — 请稍后再试", "No se pudo abrir el lugar — inténtalo de nuevo en breve");

    // 로그인 전(또는 로그인이 끊김) — 로그인 안내를 띄우고 토큰을 들고 기다린다 (Update 가 로그인되면 이어서 연다)
    private static void WaitLogin(string token)
    {
        waitShareToken = token;
        waitShareAt = Time.realtimeSinceStartup;
        if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
    }

    // 위에 덮인 창을 한 장씩 닫는다 — 닫히는 움직임이 끝날 때까지 기다리고, 추가 창(stopAtUpload)이나 안 닫히는 창에서 멈춘다
    private IEnumerator CloseCovering(bool stopAtUpload)
    {
        var back = BackButtonHandler.Instance;
        if (back == null) yield break;
        for (int i = 0; i < 8; i++)
        {
            var top = back.Top;
            // 추가 창에서 멈춘다 — 창 자신만이 아니라 도크 X 덮개(ClosePx0926)도 뒤로가기에 올라 있다
            if (top == null || (stopAtUpload && uploadPage != null && top.transform.IsChildOf(uploadPage.transform))) yield break;
            back.HandleBackPress();
            float until = Time.unscaledTime + 1.5f;
            while (back.Top == top && Time.unscaledTime < until) yield return null;
            if (back.Top == top) yield break;
        }
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);
}
