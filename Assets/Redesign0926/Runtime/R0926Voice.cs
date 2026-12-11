using System;
using System.Collections.Generic;
using System.Globalization;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;

/// <summary>
/// 말로 찾기 — 휴대폰 자체 받아쓰기 다리 (12-11 대표님 「검색창 우측에 버튼 하나 만들어서 목소리가 바로 반영되어서 나오도록 …
/// 디바이스 자체의 받아쓰기를 하도록 해도 좋고」). 목록 검색창 마이크(R0926ListSearch) · 대화 · 댓글 입력칸 마이크(R0926VoiceKey)가 쓴다.
///  · 아이폰: SFSpeechRecognizer (Plugins/iOS/WoopangVoice.mm) · 안드로이드: SpeechRecognizer (Plugins/Android/src/main/com/que/woopang/VoiceSearch.java)
///  · 말하는 동안 알아들은 글을 바로바로(partial) 보내고, 말이 멈추면 후보 몇 개(final)를 보낸다. hints(지금 목록의 이름들)로 이름을 더 잘 알아듣게 한다.
///  · 말 소리는 휴대폰 받아쓰기(애플 · 구글)로만 간다 — 우리 서버로는 보내지 않는다.
/// 앱이 켜질 때 스스로 생긴다 (씬에 붙일 것 없음) — 네이티브가 이 이름(Voice0926)으로 결과를 보낸다.
/// </summary>
public class R0926Voice : MonoBehaviour
{
    private const string ObjectName = "Voice0926";
    private const int MaxHints = 100;

    private static R0926Voice I;

    private enum State { Idle, Starting, Listening }
    private State state;
    private Action started;
    private Action<string> partial;
    private Action<string[]> final;
    private Action<string> failed;
    private object owner;        // 듣기를 부탁한 쪽 — 다른 마이크가 넘겨받으면 바뀐다 (IsFor)
    private string heard = "";   // 지금까지 알아들은 글

    /// <summary>듣기를 부탁했거나 듣는 중</summary>
    public static bool Busy => I != null && I.state != State.Idle;
    /// <summary>마이크가 열려 듣는 중 (허락 창 · 준비 중이 아니라)</summary>
    public static bool Listening => I != null && I.state == State.Listening;
    /// <summary>지금 소리 크기 0~1 (듣는 중일 때)</summary>
    public static float Level { get; private set; }
    /// <summary>이 쪽(o)이 부탁한 듣기가 아직 진행 중인가 — 다른 마이크가 넘겨받았으면 false (그쪽은 대답을 못 받으니 스스로 원래대로)</summary>
    public static bool IsFor(object o) => I != null && I.state != State.Idle && o != null && ReferenceEquals(I.owner, o);

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern bool _WoopangVoiceAvailable();
    [DllImport("__Internal")] private static extern void _WoopangVoiceStart(string locale, string hints);
    [DllImport("__Internal")] private static extern void _WoopangVoiceStop();
    [DllImport("__Internal")] private static extern void _WoopangVoiceCancel();
#endif

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 마지막으로 네이티브에 넘긴 언어 · 힌트</summary>
    public static string EditorLocale;
    public static string[] EditorHints;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { I = null; Level = 0f; }

    private static R0926Voice Get()
    {
        if (I != null) return I;
        var go = new GameObject(ObjectName);
        DontDestroyOnLoad(go);
        return go.AddComponent<R0926Voice>();
    }

    private void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        gameObject.name = ObjectName;
    }

    private void OnDestroy() { if (I == this) I = null; }

    /// <summary>이 빌드에서 말로 찾기를 쓸 수 있나 — 아니면 마이크 버튼을 숨긴다</summary>
    public static bool Supported
    {
        get
        {
#if UNITY_EDITOR
            return true;
#elif UNITY_IOS
            try { return _WoopangVoiceAvailable(); } catch (Exception) { return false; }
#elif UNITY_ANDROID
            return true;   // 인식 서비스가 없는 폰은 누르면 「쓸 수 없어요」 (available 은 누를 때 네이티브가 본다)
#else
            return false;
#endif
        }
    }

    /// <summary>듣기 시작 — 전에 듣던 것은 조용히 그만둔다</summary>
    public static void Begin(IList<string> hints, Action onStarted, Action<string> onPartial, Action<string[]> onFinal, Action<string> onFailed)
        => Begin(null, hints, onStarted, onPartial, onFinal, onFailed);

    /// <summary>듣기 시작 — owner 는 IsFor 로 「아직 내 듣기인가」를 볼 때 쓴다</summary>
    public static void Begin(object owner, IList<string> hints, Action onStarted, Action<string> onPartial, Action<string[]> onFinal, Action<string> onFailed)
    {
        var v = Get();
        if (v.state != State.Idle) v.Quiet();
        v.started = onStarted; v.partial = onPartial; v.final = onFinal; v.failed = onFailed;
        v.owner = owner;
        v.state = State.Starting;
        v.heard = "";
        Level = 0f;
        v.StartNative(Locale(AppLanguage.Code), JoinHints(hints));
    }

    /// <summary>다 말했어요 — 마이크를 닫고 알아들은 것을 받는다 (아직 준비 중이면 그만둔다)</summary>
    public static void Finish()
    {
        if (I == null || I.state == State.Idle) return;
        if (I.state == State.Starting) { Cancel(); return; }
#if UNITY_EDITOR
        if (I.heard.Length > 0) I.OnVoiceFinal(I.heard); else I.OnVoiceFailed("nospeech");
#elif UNITY_IOS
        try { _WoopangVoiceStop(); } catch (Exception) { I.OnVoiceFailed("unavailable"); }
#elif UNITY_ANDROID
        try { using (var c = new AndroidJavaClass("com.que.woopang.VoiceSearch")) using (var act = Activity()) c.CallStatic("stop", act); }
        catch (Exception) { I.OnVoiceFailed("unavailable"); }
#endif
    }

    /// <summary>그만 — 결과 없이 (부른 쪽에는 failed("cancel") 한 번)</summary>
    public static void Cancel()
    {
        if (I == null || I.state == State.Idle) return;
        var f = I.failed;
        I.Quiet();
        f?.Invoke("cancel");
    }

    // 네이티브를 멈추고 콜백을 지운다 (아무것도 부르지 않는다)
    private void Quiet()
    {
        state = State.Idle;
        started = null; partial = null; final = null; failed = null;
        owner = null;
        Level = 0f;
#if UNITY_IOS && !UNITY_EDITOR
        try { _WoopangVoiceCancel(); } catch (Exception) { }
#elif UNITY_ANDROID && !UNITY_EDITOR
        try { using (var c = new AndroidJavaClass("com.que.woopang.VoiceSearch")) using (var act = Activity()) c.CallStatic("cancel", act); } catch (Exception) { }
#endif
    }

    private void OnApplicationPause(bool paused) { if (paused) Cancel(); }

    // ko → ko-KR … (앱 언어로 알아듣는다)
    private static string Locale(string code)
    {
        switch (code)
        {
            case "en": return "en-US";
            case "ja": return "ja-JP";
            case "zh": return "zh-CN";
            case "es": return "es-ES";
            default: return "ko-KR";
        }
    }

    // 이름 → 한 줄씩 (@ 뺌 · 같은 것 한 번 · 앞에서부터 MaxHints 개)
    private static string JoinHints(IList<string> hints)
    {
        if (hints == null || hints.Count == 0) return "";
        var seen = new HashSet<string>();
        var b = new System.Text.StringBuilder();
        foreach (var h in hints)
        {
            if (string.IsNullOrEmpty(h)) continue;
            string s = h.Replace("\n", " ").Trim().TrimStart('@');
            if (s.Length == 0 || s.Length > 40 || !seen.Add(s)) continue;
            if (b.Length > 0) b.Append('\n');
            b.Append(s);
            if (seen.Count >= MaxHints) break;
        }
        return b.ToString();
    }

    private void StartNative(string locale, string hints)
    {
#if UNITY_EDITOR
        EditorLocale = locale;
        EditorHints = hints.Length > 0 ? hints.Split('\n') : new string[0];
        OnVoiceStarted("");
#elif UNITY_IOS
        try { _WoopangVoiceStart(locale, hints); } catch (Exception) { OnVoiceFailed("unavailable"); }
#elif UNITY_ANDROID
        StartCoroutine(AndroidStart(locale, hints));
#else
        OnVoiceFailed("unavailable");
#endif
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static AndroidJavaObject Activity()
    {
        using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            return unity.GetStatic<AndroidJavaObject>("currentActivity");
    }

    // 마이크 — 처음 한 번 묻는다 (거절했으면 설정으로 안내)
    private System.Collections.IEnumerator AndroidStart(string locale, string hints)
    {
        string Mic = UnityEngine.Android.Permission.Microphone;
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(Mic))
        {
            bool answered = false;
            var cb = new UnityEngine.Android.PermissionCallbacks();
            cb.PermissionGranted += _ => answered = true;
            cb.PermissionDenied += _ => answered = true;
            UnityEngine.Android.Permission.RequestUserPermission(Mic, cb);
            float until = Time.unscaledTime + 30f;
            while (!answered && Time.unscaledTime < until && state == State.Starting) yield return null;
            if (state != State.Starting) yield break;   // 그 사이 그만둠
            if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(Mic)) { OnVoiceFailed("denied_mic"); yield break; }
        }
        bool ok;
        try
        {
            using (var c = new AndroidJavaClass("com.que.woopang.VoiceSearch"))
            using (var act = Activity())
            {
                ok = c.CallStatic<bool>("available", act);
                if (ok) c.CallStatic("start", act, locale, hints);
            }
        }
        catch (Exception) { ok = false; }
        if (!ok) OnVoiceFailed("unavailable");
    }
#endif

    // ============================================================
    // 네이티브 대답 (UnitySendMessage)
    // ============================================================

    public void OnVoiceStarted(string _)
    {
        if (state != State.Starting) return;
        state = State.Listening;
        started?.Invoke();
    }

    public void OnVoicePartial(string text)
    {
        if (state == State.Idle || string.IsNullOrEmpty(text)) return;
        if (state == State.Starting) OnVoiceStarted("");
        heard = text;
        partial?.Invoke(text);
    }

    public void OnVoiceFinal(string lines)
    {
        if (state == State.Idle) return;
        var f = final;
        var bad = failed;
        state = State.Idle;
        started = null; partial = null; final = null; failed = null;
        owner = null;
        Level = 0f;
        var alts = new List<string>();
        foreach (var s in (lines ?? "").Split('\n'))
            if (s.Trim().Length > 0) alts.Add(s.Trim());
        if (alts.Count == 0) bad?.Invoke("nospeech");
        else f?.Invoke(alts.ToArray());
    }

    public void OnVoiceFailed(string why)
    {
        if (state == State.Idle) return;
        var f = failed;
        state = State.Idle;
        started = null; partial = null; final = null; failed = null;
        owner = null;
        Level = 0f;
        if (!string.IsNullOrEmpty(why) && why.StartsWith("error")) Debug.LogWarning("[Voice] 말로 찾기 실패: " + why);
        f?.Invoke(why ?? "");
    }

    public void OnVoiceLevel(string v)
    {
        if (state != State.Listening) return;
        if (float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float x)) Level = Mathf.Clamp01(x);
    }
}
