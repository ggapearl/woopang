using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;

/// <summary>
/// 가게 대화방 — 메세지 탭의 가게 줄 · 새 주문 울림 (12-08 대표님 「사장님이 받은 경우에 '메세지' 창에 '우팡이네집' 으로 (내 가게 이름) 메세지가 오도록 …
/// 주문 들어오는 건 '메세지' 탭에서 '우팡이네' 로 해서 계속 메세지가 오도록 … 물론 여기서도 '소리 켜기, 멈추기' 등을 설정할 수 있도록 … 가게 운영을 이 메세지창 하나로 …
/// 직원들도 QR코드로 받았을 경우에는 이러한 메세지창으로 동시에 푸시알림을 받을 수도 있도록」).
///  · 내가 사장님 · 직원인 가게마다 한 줄 (GET /api/shop/me/inbox) — 새 주문(받기 전) 수가 안 읽음 · 마지막 소식이 미리보기. 누르면 가게 대화방(R0926ShopRoomPage).
///  · 앱을 보는 동안만 묻는다 — 가게가 있으면 idleEvery 초, 새 주문 · 진행 중 주문이 있으면 busyEvery 초. 가게가 없으면 앱으로 돌아올 때만 (noneEvery 초에 한 번).
///  · 「소리」(가게마다 · 이 휴대폰에만 · 기본 켜짐) — 받기 전 주문이 있는 동안 ringEvery 초마다 벨 소리 + 진동 (앱을 보는 동안). 받기 · 거절하면 멎는다.
///    앱이 꺼져 있을 때는 서버 푸시(주문 호출 채널)가 울린다.
/// 앱이 켜질 때 스스로 생긴다 (씬에 붙일 것 없음).
/// </summary>
public class R0926ShopInbox : MonoBehaviour
{
    public sealed class Shop
    {
        public string id, name, role, lastText, lastAt, pausedUntil, photo;
        public int newCount, openCount;
        public bool acceptOrder;
        public bool Owner => role == "owner";
    }

    public static R0926ShopInbox I { get; private set; }
    public static readonly List<Shop> Shops = new List<Shop>();
    /// <summary>가게 줄이 바뀌었다 (메세지 목록 · 안 읽음 · 프로필 「내 가게」)</summary>
    public static event Action Changed;
    /// <summary>한 번이라도 대답을 받았다</summary>
    public static bool Known { get; private set; }

    [Tooltip("가게가 있을 때 묻는 간격(초)")] public float idleEvery = 30f;
    [Tooltip("받기 전 · 진행 중 주문이 있을 때 묻는 간격(초)")] public float busyEvery = 6f;
    [Tooltip("내 가게가 없을 때 앱으로 돌아오면 다시 묻는 최소 간격(초)")] public float noneEvery = 600f;
    [Tooltip("받기 전 주문이 있는 동안 울리는 간격(초)")] public float ringEvery = 4f;

    private static bool poked;
    private string sig = "";
    private bool asking, focused = true;
    private float nextAsk, nextRing, lastAsked = -999f;
    private AudioSource audioSrc;
    private string loggedFor;

    private static R0926ShopStyle S => R0926ShopStyle.I;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        I = null;
        Shops.Clear();
        Changed = null;
        Known = false;
        poked = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (I != null) return;
        var go = new GameObject("ShopInbox0926");
        DontDestroyOnLoad(go);
        go.AddComponent<R0926ShopInbox>();
    }

    private void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
    }

    private void OnDestroy() { if (I == this) I = null; }

    // 앱을 보는 중 — 휴대폰은 앱이 앞에 있을 때 · 에디터 플레이 시험은 창을 빼앗지 않고 뒤에서도 돈다 (runInBackground)
    private bool Live => focused || Application.runInBackground;

    private void OnApplicationFocus(bool on)
    {
        focused = on;
        if (on && (Shops.Count > 0 || Time.unscaledTime - lastAsked > noneEvery)) poked = true;
    }

    // ============================================================
    // 밖에서 부르는 것
    // ============================================================

    /// <summary>가게 알림이 왔다 · 주문을 받았다 · 대화방을 열었다 — 곧 다시 묻는다</summary>
    public static void Poke() => poked = true;

    public static Shop Find(string id)
    {
        foreach (var s in Shops) if (s.id == id) return s;
        return null;
    }

    public static int TotalNew
    {
        get { int n = 0; foreach (var s in Shops) n += s.newCount; return n; }
    }

    /// <summary>새 주문 소리 — 가게마다 · 이 휴대폰에만 (기본 켜짐)</summary>
    public static bool SoundOn(string shopId) => PlayerPrefs.GetInt("shop_ring_" + shopId, 1) == 1;

    public static void SetSound(string shopId, bool on)
    {
        PlayerPrefs.SetInt("shop_ring_" + shopId, on ? 1 : 0);
        PlayerPrefs.Save();
        if (on && I != null) I.nextRing = 0f;   // 켜자마자 한 번 (받기 전 주문이 있으면)
    }

    /// <summary>서버 대답(가게 줄)을 그대로 넣는다 — 대화방이 주문 목록을 받았을 때도 그 가게의 수를 맞춘다</summary>
    public static void Patch(string shopId, int newCount, int openCount, string pausedUntil, bool acceptOrder)
    {
        var s = Find(shopId);
        if (s == null) return;
        bool more = newCount > s.newCount;
        bool changed = s.newCount != newCount || s.openCount != openCount || s.pausedUntil != pausedUntil || s.acceptOrder != acceptOrder;
        s.newCount = newCount;
        s.openCount = openCount;
        s.pausedUntil = pausedUntil;
        s.acceptOrder = acceptOrder;
        if (more && I != null) I.nextRing = 0f;
        if (changed) Fire();
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 서버에 묻지 않고 지금 곧바로 묻게 (EditorFake 가 대답)</summary>
    public static void EditorAskNow() { poked = true; if (I != null) I.nextAsk = 0f; }
    public static int EditorRings;
#endif

    // ============================================================
    // 묻기 · 울리기
    // ============================================================

    private void Update()
    {
        string who = R0926ShopApi.LoggedIn && LoginManager.Instance.CurrentUser != null ? LoginManager.Instance.CurrentUser.id : null;
        if (who != loggedFor)
        {
            loggedFor = who;
            sig = "";
            if (Shops.Count > 0 || Known) { Shops.Clear(); Known = false; Fire(); }
            poked = who != null;
        }
        if (who == null) return;
        if (!asking && Live && (poked || (Shops.Count > 0 && Time.unscaledTime >= nextAsk))) StartCoroutine(Ask());
        Ring();
    }

    private IEnumerator Ask()
    {
        asking = true;
        poked = false;
        lastAsked = Time.unscaledTime;
        long code = 0;
        JSONNode j = null;
        yield return R0926ShopApi.Get("/api/shop/me/inbox", (c, r) => { code = c; j = r; }, 10);
        asking = false;
        bool busy = false;
        if (R0926ShopApi.Ok(code, j))
        {
            string text = j["shops"].ToString();
            var fresh = new List<Shop>();
            foreach (JSONNode n in R0926ShopApi.Arr(j["shops"]))
            {
                var s = new Shop
                {
                    id = R0926ShopApi.Str(n["id"]),
                    name = R0926ShopApi.Str(n["name"]),
                    role = R0926ShopApi.Str(n["role"]),
                    newCount = n["new"].AsInt,
                    openCount = n["open"].AsInt,
                    acceptOrder = n["accept_order"].AsBool,
                    pausedUntil = R0926ShopApi.Str(n["paused_until"]),
                    photo = R0926ShopApi.Str(n["photo"]),   // 가게 대표 사진 — 메세지 탭 가게 줄 사진 (12-10)
                };
                if (R0926ShopApi.Obj(n["last"]))
                {
                    s.lastText = R0926ShopApi.Str(n["last"]["text"]);
                    s.lastAt = R0926ShopApi.Str(n["last"]["at"]);
                }
                if (string.IsNullOrEmpty(s.id)) continue;
                var was = Find(s.id);
                if (was != null && s.newCount > was.newCount) nextRing = 0f;   // 새 주문이 왔다 — 곧바로 울린다
                if (was == null && s.newCount > 0) nextRing = 0f;
                if (s.newCount > 0 || s.openCount > 0) busy = true;
                fresh.Add(s);
            }
            bool first = !Known;
            Known = true;
            if (text != sig || first)
            {
                sig = text;
                Shops.Clear();
                Shops.AddRange(fresh);
                Fire();
            }
        }
        nextAsk = Time.unscaledTime + (busy ? busyEvery : idleEvery);
    }

    private void Ring()
    {
        if (!Live || Time.unscaledTime < nextRing) return;
        bool any = false;
        foreach (var s in Shops) if (s.newCount > 0 && SoundOn(s.id)) { any = true; break; }
        if (!any) return;
        nextRing = Time.unscaledTime + Mathf.Max(1f, ringEvery);
#if UNITY_EDITOR
        EditorRings++;
#endif
        if (audioSrc != null && S != null && S.bellSound != null) audioSrc.PlayOneShot(S.bellSound);
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private static void Fire()
    {
        try { Changed?.Invoke(); }
        catch (Exception e) { Debug.LogWarning("[ShopInbox] 바뀜: " + e.Message); }
    }
}
