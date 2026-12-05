using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;

/// <summary>
/// 장소마다 단골 수 — 단골 배지(A안 하트 + 숫자)가 읽는다 (12-05 대표님 「'단골등록' 했을 때 '3D오브젝트' 에 … 배지 같은 게 적당히 있어서
/// '단골이 많은 가게' 라는 걸 보여주도록」 · 시안 「우팡_단골배지_시안_1205.html」 A안).
///  · 서버(/api/regulars/counts)가 정본 — 필요한 열쇠(pl_ · st_ · tr_)를 모아 한 번에 묻는다 (300개까지 · 묻고 나면 잠깐 쉰다).
///    받은 수는 StaleSeconds 동안 쓰고, 그 뒤에 또 필요하면 다시 묻는다. 0 인 곳은 서버가 빼고 준다 → 0 으로 적는다.
///  · 「단골등록」 · 「등록해제」를 누르면 그 자리에서 ±1 (R0926Regulars) — 서버 대답의 count 로 바로잡는다.
///  · 로그인한 회원만 (서버가 401) — 로그인 전에는 묻지 않고 배지도 없다. 아이디가 바뀌면 다 버린다.
/// R0926Regulars.Update 가 Tick 을 부른다 (그 MonoBehaviour 로 코루틴을 돌린다).
/// </summary>
public static class R0926RegularCounts
{
    public const float StaleSeconds = 120f;
    private const int Batch = 300;
    private const float Rest = 0.4f, FailRest = 10f;

    private static readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    private static readonly Dictionary<string, float> at = new Dictionary<string, float>();
    private static readonly HashSet<string> wanted = new HashSet<string>();
    private static readonly List<string> picked = new List<string>();
    private static string user;
    private static bool busy;
    private static float nextSend;
    private static int gen;

    /// <summary>수가 바뀔 때마다 +1 — 배지가 보고 다시 그린다</summary>
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        counts.Clear(); at.Clear(); wanted.Clear(); picked.Clear();
        user = null; busy = false; nextSend = 0f; gen = 0; Version = 0;
    }

    /// <summary>지금 아는 단골 수 — 아직 모르면 -1</summary>
    public static int Get(string key) => key != null && counts.TryGetValue(key, out int n) ? n : -1;

    /// <summary>이 열쇠의 수가 필요하다 — 모르거나 fresh 초보다 오래됐으면 다음 묶음에 넣는다</summary>
    public static void Want(string key, float fresh = StaleSeconds)
    {
        if (string.IsNullOrEmpty(key) || user == null) return;
        if (at.TryGetValue(key, out float t) && Time.unscaledTime - t < fresh) return;
        wanted.Add(key);
    }

    /// <summary>서버가 준 수 · 누른 자리에서 바뀐 수</summary>
    public static void Set(string key, int n)
    {
        if (string.IsNullOrEmpty(key)) return;
        n = Mathf.Max(0, n);
        at[key] = Time.unscaledTime;
        if (counts.TryGetValue(key, out int old) && old == n) return;
        counts[key] = n;
        Version++;
    }

    /// <summary>누른 자리에서 ±1 (모르던 곳이면 0 에서)</summary>
    public static void Bump(string key, int delta)
    {
        int n = Get(key);
        Set(key, (n < 0 ? 0 : n) + delta);
    }

    /// <summary>매 프레임 — 아이디가 바뀌면 버리고, 모인 열쇠를 묶어서 보낸다</summary>
    internal static void Tick(MonoBehaviour host, string uid)
    {
        if (uid != user)
        {
            user = uid;
            counts.Clear(); at.Clear(); wanted.Clear();
            busy = false;
            gen++;
            Version++;
        }
        if (uid == null || host == null || busy || wanted.Count == 0 || Time.unscaledTime < nextSend) return;
        host.StartCoroutine(Send());
    }

    private static IEnumerator Send()
    {
        busy = true;
        int g = gen;
        picked.Clear();
        foreach (var k in wanted) { picked.Add(k); if (picked.Count >= Batch) break; }
        var keys = new List<string>(picked);
        foreach (var k in keys) wanted.Remove(k);
        var arr = new JSONArray();
        foreach (var k in keys) arr.Add(k);
        var body = new JSONObject();
        body["keys"] = arr;
        long code = 0; JSONNode j = null;
        yield return R0926ShopApi.Post("/api/regulars/counts", body, (c, r) => { code = c; j = r; });
        if (g != gen) yield break;   // 그사이 아이디가 바뀌었다 (busy 는 바뀔 때 풀었다)
        busy = false;
        if (!R0926ShopApi.Ok(code, j))
        {
            // 못 받았다 — FailRest 뒤에 다시 (그동안 아는 수는 그대로 쓴다)
            nextSend = Time.unscaledTime + FailRest;
            foreach (var k in keys) at[k] = Time.unscaledTime - StaleSeconds + FailRest;
            yield break;
        }
        nextSend = Time.unscaledTime + Rest;
        var got = j["counts"];
        bool obj = got != null && got.IsObject;
        foreach (var k in keys) Set(k, obj && got.HasKey(k) ? got[k].AsInt : 0);
    }

    /// <summary>배지 숫자 — 1,000 부터 줄인다 (한국어 「1.2천」 · 「3.4만」, 다른 언어 「1.2K」)</summary>
    public static string Text(int n)
    {
        if (n < 1000) return n.ToString();
        bool ko = R0926LocalizedText.Lang() == "ko";
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (ko) return n < 10000 ? (Mathf.Floor(n / 100f) / 10f).ToString("0.#", inv) + "천" : (Mathf.Floor(n / 1000f) / 10f).ToString("0.#", inv) + "만";
        return n < 1000000 ? (Mathf.Floor(n / 100f) / 10f).ToString("0.#", inv) + "K" : (Mathf.Floor(n / 100000f) / 10f).ToString("0.#", inv) + "M";
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 묻지 않고 수를 넣는다 · 다 버린다</summary>
    public static void EditorSet(string key, int n) => Set(key, n);
    public static void EditorClear() { counts.Clear(); at.Clear(); wanted.Clear(); Version++; }
    public static int EditorWanted => wanted.Count;
#endif
}
