using System;
using System.Collections;
using SimpleJSON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 반려동물 인증 — 상태와 「언제 권할지」 (12-01 대표님).
/// 인증 전(로그인 안 함 · 로그인했지만 인증 안 함)이면 「추가 · 보물찾기 · 메세지」를 막고(Check — 막힌 이유와 「인증 / 나중에」 창),
/// 앱이 켜지고 10초 뒤(첫 설치는 사용가이드가 닫히고 5초 뒤 · 로그인한 뒤에도) 권유 창을 한 번 띄운다 — 다른 창은 닫고.
/// 상태는 서버 /api/pet/status (server/pet_verify.py) — 계정마다 기기에 기억해 두고(켜자마자 막을지 알게) 받으면 고친다.
/// 서버를 못 읽어 모르는 동안은 막지 않는다(서버도 아직 막지 않는다 — 옛 앱이 깨지지 않게).
/// </summary>
public class R0926PetGate : MonoBehaviour
{
    public enum Reason { Auto, Blocked, Profile }

    [Tooltip("앱이 켜지고 권유 창까지 (초)")]
    [SerializeField] private float startDelay = 10f;
    [Tooltip("로그인한 뒤(인증 전이면) 권유 창까지 (초)")]
    [SerializeField] private float afterLoginDelay = 1.5f;
    [Tooltip("다른 창이 열려 있어 미룰 때 다시 볼 간격 (초)")]
    [SerializeField] private float retryGap = 1f;
    [Tooltip("첫 설치 — 사용가이드를 기다리는 최대 (초). 넘으면 가이드 없이 띄운다")]
    [SerializeField] private float guideWaitMax = 60f;
    [Tooltip("서버 상태를 못 받았을 때 기다리는 최대 (초) — 넘으면 이번엔 권하지 않는다")]
    [SerializeField] private float statusWaitMax = 20f;
    [SerializeField] private R0926PetModal modal;
    [SerializeField] private FirstTimeGuide guide;
    [SerializeField] private R0926SkyWeather sky;
    [Tooltip("이 창이 열려 있으면 자동 권유를 미룬다 (프로필 편집 · 사진 자르기 등 — 쓰던 것을 잃지 않게)")]
    [SerializeField] private GameObject[] holdOff;

    private const string KeyRequired = "r0926_pet_req";
    private const string KeyPrefix = "r0926_pet_";

    /// <summary>이 계정의 인증 여부를 안다 (서버에서 받았거나 기기에 기억해 둔 것 · 로그인 안 했으면 안다 = 인증 전)</summary>
    public static bool Known { get; private set; }
    public static bool Verified { get; private set; }
    /// <summary>서버가 인증을 요구하는가 (PET_GATE=0 이면 false — 심사 · 시험 때)</summary>
    public static bool Required { get; private set; } = true;
    /// <summary>인증한 반려동물 (species · name · age · gender · episode · photo · verified_at) — 인증 전이면 null</summary>
    public static JSONNode Pet { get; private set; }
    /// <summary>상태가 바뀌었다 (도크 잠금 · 프로필 인장 · 배지가 다시 그린다)</summary>
    public static event Action Changed;

    /// <summary>「추가 · 보물찾기 · 메세지」를 써도 되나</summary>
    public static bool Allowed
    {
        get
        {
#if UNITY_EDITOR
            if (!EditorOn) return true;
#endif
            return !Required || Verified || !Known;
        }
    }

    public static bool LoggedIn => Uid() != 0;

    private static R0926PetGate I;
    private float t0;
    private float autoAt = -1f;      // 권유 창을 띄울 때 (-1 없음)
    private float autoSince;          // 상태를 기다리기 시작한 때
    private int lastUid = -1;
    private bool hooked, fetching;
    private Coroutine fetchJob;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Known = false; Verified = false; Required = true; Pet = null; Changed = null; I = null;
#if UNITY_EDITOR
        EditorOn = false; EditorStatus = null;
#endif
    }

    private void Awake()
    {
        I = this;
        Required = PlayerPrefs.GetInt(KeyRequired, 1) == 1;
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
        var lm = LoginManager.Instance;
        if (hooked && lm != null) lm.OnLoginStateChanged -= OnLogin;
    }

    private void Start()
    {
        t0 = Time.unscaledTime;
        autoAt = t0 + startDelay;
        autoSince = autoAt;
        Sync(false);
    }

    private void OnApplicationPause(bool paused)
    {
        if (!paused && LoggedIn) Fetch();   // 다른 기기에서 인증했을 수 있다
    }

    private void Update()
    {
        if (!hooked && LoginManager.Instance != null)
        {
            LoginManager.Instance.OnLoginStateChanged += OnLogin;
            hooked = true;
            Sync(false);
        }
        else if (hooked && Uid() != lastUid) Sync(true);   // 알림 없이 계정이 바뀐 길(손님 · 세션 만료)도 놓치지 않게
        if (autoAt < 0f || Time.unscaledTime < autoAt) return;
        float now = Time.unscaledTime;
#if UNITY_EDITOR
        if (!EditorOn) { autoAt = -1f; return; }
#endif
        if (!Known)
        {
            if (now - autoSince > statusWaitMax) { autoAt = -1f; return; }
            if (!fetching) Fetch();
            autoAt = now + retryGap;
            return;
        }
        if (Allowed) { autoAt = -1f; return; }   // 인증했거나 서버가 요구하지 않는다
        if (Busy(now)) { autoAt = now + retryGap; return; }
        autoAt = -1f;
        Prompt(Reason.Auto);
    }

    // 다른 일을 하는 중 — 자동 권유를 미룬다 (막힌 기능을 눌렀을 때 · 프로필의 배지는 바로 띄운다)
    private bool Busy(float now)
    {
        if (modal != null && modal.Showing) return true;
        if (BootOverlay.Showing || R0926TabPager.Paging || R0926HuntCelebrate.Showing) return true;
        if (guide != null && (guide.Showing || (guide.FirstRunBusy && now - t0 < guideWaitMax))) return true;
        var lm = LoginManager.Instance;
        if (lm != null && lm.loginPromptPanel != null && lm.loginPromptPanel.activeInHierarchy) return true;
        if (TouchScreenKeyboard.visible) return true;
        var es = EventSystem.current;
        var sel = es != null ? es.currentSelectedGameObject : null;
        if (sel != null)
        {
            var f = sel.GetComponent<InputField>();
            if (f != null && f.isFocused) return true;
        }
        if (holdOff != null)
            foreach (var h in holdOff)
                if (h != null && h.activeInHierarchy) return true;
        return false;
    }

    // ── 로그인 ──

    private void OnLogin(bool on) => Sync(true);

    // 계정이 바뀌었으면 기억해 둔 상태를 꺼내고 서버에 다시 묻는다. login = 로그인 · 로그아웃 알림에서 (앱 시작의 자동 로그인도 여기로 온다)
    private void Sync(bool login)
    {
        int uid = Uid();
        if (uid == lastUid) { if (login && uid != 0) Fetch(); return; }
        bool cameIn = lastUid == 0 && uid != 0;   // 로그아웃 상태에서 로그인했다 (앱 시작 때 -1 → uid 는 아님)
        lastUid = uid;
        if (uid == 0)
        {
            Set(true, false, null);
            return;
        }
        if (PlayerPrefs.HasKey(KeyPrefix + uid))
        {
            JSONNode pet = null;
            try { pet = JSON.Parse(PlayerPrefs.GetString(KeyPrefix + uid + "_j", "")); } catch (Exception) { pet = null; }
            bool v = PlayerPrefs.GetInt(KeyPrefix + uid, 0) == 1;
            Set(true, v, v ? pet : null);
        }
        else Set(false, false, null);
        Fetch();
        if (cameIn && (modal == null || !modal.PendingAfterLogin))
        {
            // 인증 안 한 사람은 로그인한 뒤에도 권한다 (12-01 「인증하지 않은 사용자가 로그인 후에도 이와 같은 로직이 발생하도록」) — 앱이 막 켜졌으면 10초는 지켜서
            autoAt = Mathf.Max(Time.unscaledTime + afterLoginDelay, t0 + startDelay);
            autoSince = autoAt;
        }
    }

    private static int Uid()
    {
        var lm = LoginManager.Instance;
        return lm != null && lm.IsLoggedIn ? lm.CurrentUserId : 0;
    }

    // ── 서버 ──

    /// <summary>서버에 다시 묻는다 (인증 창이 로그인을 마친 뒤 · 앱으로 돌아올 때)</summary>
    public static void Refresh()
    {
        if (I != null) I.Sync(true);
    }

    private void Fetch()
    {
        if (!isActiveAndEnabled || Uid() == 0) return;
        if (fetchJob != null) StopCoroutine(fetchJob);
        fetchJob = StartCoroutine(FetchJob());
    }

    private IEnumerator FetchJob()
    {
        fetching = true;
        int uid = Uid();
        long code = 0;
        JSONNode j = null;
#if UNITY_EDITOR
        if (EditorStatus != null)
        {
            var r = EditorStatus();
            code = r.Item1;
            try { j = JSON.Parse(r.Item2); } catch (Exception) { j = null; }
            yield return null;
        }
        else
#endif
            yield return R0926HuntApi.Get("/api/pet/status", (c, n) => { code = c; j = n; });
        fetching = false;
        fetchJob = null;
        if (uid != Uid()) yield break;   // 그새 계정이 바뀌었다
        if (code == 200 && j != null && j["ok"].AsBool)
        {
            bool req = !j.HasKey("required") || j["required"].AsBool;
            if (req != Required) { Required = req; PlayerPrefs.SetInt(KeyRequired, req ? 1 : 0); }
            bool v = j["verified"].AsBool;
            Remember(uid, v, v ? j["pet"] : null);
        }
        // 못 받았으면 아는 것을 그대로 둔다 — 「로그인하고 인증하기」로 왔으면 그래도 이어서 (기억한 상태로)
        if (modal != null) modal.AfterStatus();
    }

    /// <summary>인증 창이 저장을 마쳤다 — 바로 모든 기능을 연다</summary>
    public static void MarkVerified(JSONNode pet)
    {
        int uid = Uid();
        if (uid != 0) Remember(uid, true, pet);
        else Set(true, true, pet);
    }

    private static void Remember(int uid, bool verified, JSONNode pet)
    {
        PlayerPrefs.SetInt(KeyPrefix + uid, verified ? 1 : 0);
        PlayerPrefs.SetString(KeyPrefix + uid + "_j", pet != null ? pet.ToString() : "");
        PlayerPrefs.Save();
        Set(true, verified, pet);
    }

    private static void Set(bool known, bool verified, JSONNode pet)
    {
        bool same = known == Known && verified == Verified && (pet == null) == (Pet == null) && (pet == null || pet.ToString() == Pet.ToString());
        Known = known;
        Verified = verified;
        Pet = verified ? pet : null;
        if (!same) Changed?.Invoke();
    }

    // ── 창 ──

    /// <summary>막힌 기능 앞에서 — 써도 되면 true, 아니면 「반려동물 인증해야 사용 가능해요」 창을 띄우고 false</summary>
    public static bool Check()
    {
        if (Allowed) return true;
        Prompt(Reason.Blocked);
        return false;
    }

    /// <summary>인증 창 — Auto(앱이 권함: 위에 덮인 창을 닫고) · Blocked(막힌 기능을 눌렀다) · Profile(프로필의 「반려동물 인증」)</summary>
    public static void Prompt(Reason why)
    {
        if (I == null || I.modal == null) return;
        if (I.modal.Showing) return;
        I.StartCoroutine(I.PromptJob(why));
    }

    /// <summary>닮은 견종 카드 링크 화면의 「우리 아이도 찾아보기」(woopang://pet — 12-12) — 덮인 창을 닫고, 인증했으면 내 카드 · 아니면 인증 창</summary>
    public static void OpenFromLink()
    {
        if (I == null || I.modal == null || I.modal.Showing) return;
        I.StartCoroutine(I.LinkJob());
    }

    private IEnumerator LinkJob()
    {
        if (sky != null && sky.Pinned) sky.SetPinned(false);
        yield return CloseCovering();
        if (modal.Showing) yield break;
        modal.Open(Reason.Profile);   // 인증했으면 「나의 반려동물」, 아니면 「반려동물 인증」 소개
    }

    /// <summary>첫 설치 사용가이드가 닫혔다 — sec 초 뒤 권유 (FirstTimeGuide.AfterClose)</summary>
    public static void AfterGuide(float sec)
    {
        if (I == null) return;
        I.autoAt = Time.unscaledTime + Mathf.Max(0f, sec);
        I.autoSince = I.autoAt;
    }

    private IEnumerator PromptJob(Reason why)
    {
        if (why == Reason.Auto)
        {
            // 다른 탭 · 하늘 보기 · 근처 장소는 사라지고 권유 창만 (12-01 「인증창 발생 시 다른 탭은 사라지고 … 근처장소, 하늘보기 등 다 사라지고」)
            if (sky != null && sky.Pinned) sky.SetPinned(false);
            yield return CloseCovering();
            if (modal.Showing || Allowed) yield break;
        }
        modal.Open(why);
    }

    // 위에 덮인 창을 한 장씩 닫는다 (뒤로가기와 같이 — 닫히는 움직임이 끝날 때까지 기다리고, 안 닫히는 창에서 멈춘다)
    private static IEnumerator CloseCovering()
    {
        var back = BackButtonHandler.Instance;
        if (back == null) yield break;
        for (int i = 0; i < 8; i++)
        {
            var top = back.Top;
            if (top == null) yield break;
            back.HandleBackPress();
            float until = Time.unscaledTime + 1.5f;
            while (back.Top == top && Time.unscaledTime < until) yield return null;
            if (back.Top == top) yield break;
        }
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 에디터에서는 막지 않는다(다른 시험이 그대로 돌게). 이 시험만 켠다</summary>
    public static bool EditorOn;
    /// <summary>플레이 시험 — /api/pet/status 대신 (응답 코드, 본문)</summary>
    public static Func<(long, string)> EditorStatus;
    public static void EditorSet(bool known, bool verified, bool required = true)
    {
        Required = required;
        Set(known, verified, verified ? JSON.Parse("{\"species\":\"dog\",\"name\":\"콩이\",\"age\":3,\"gender\":\"male\",\"episode\":\"산책 나가면 꼭 같은 나무에 인사해요\"}") : null);
    }
    public bool EditorAutoPending => autoAt >= 0f;
    public float EditorAutoIn => autoAt < 0f ? -1f : autoAt - Time.unscaledTime;
    public static void EditorAutoNow(float sec = 0f)
    {
        if (I == null) return;
        I.autoAt = Time.unscaledTime + sec;
        I.autoSince = I.autoAt;
    }
#endif
}
