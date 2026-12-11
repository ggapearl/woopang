using System;
using System.Collections;
#if UNITY_IOS && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 화면 녹화 — 프로필 「로그아웃」 왼쪽 「화면녹화」 (12-10 대표님 「화면녹화를 자연스럽게 할 수 있도록 … 그 화면이 자동으로 갤러리, 사진첩에 저장 …
/// (3,2,1 카운트 후 녹화) 이때 아이폰의 경우 기본설정이 오디오가 녹화가 안되는데 가능하면 화면녹화와 같이 오디오도 같이 녹화될 수 있도록」).
///  · 누르면 프로필 창이 닫히고 화면 가운데 3 · 2 · 1 → 숫자가 사라진 뒤 녹화 시작 (숫자는 영상에 담기지 않는다).
///  · 녹화 중에는 위 가운데 작은 알약 「● 0:12  끝내기」 — 누르면 끝나고 사진첩(아이폰) · 갤러리 Movies/Woopang(안드로이드)에 저장.
///    앱을 떠나도 끝나고 저장한다 (다른 앱 · 알림 화면이 담기지 않게).
///  · 아이폰: ReplayKit(이 앱 화면 + 앱 소리) + 마이크는 따로 받아 끝날 때 한 소리 줄로 섞는다 (Plugins/iOS/WoopangRecord.mm).
///    무음 스위치를 켜 둬도 앱 소리가 담긴다. 처음 한 번 「마이크」·「화면 녹화 허용」 창이 뜬다. 마이크를 거절했으면 말소리 없이 녹화하고 알려 준다.
///    (12-11 대표님 「화면 소리는 나는데 내가 말하는 목소리는 안 들어가」 — ReplayKit 마이크를 쓰지 않게 바꿈)
///  · 안드로이드: MediaProjection 앞 서비스 — 마이크 소리 (Plugins/Android/src/main/com/que/woopang/ScreenRecord*.java). 매번 녹화 허락 창이 뜬다.
/// 앱이 켜질 때 스스로 생긴다 (씬에 붙일 것 없음) — 네이티브가 이 이름(ScreenRecord0926)으로 결과를 보낸다.
/// 새 글은 한국어만 (CLAUDE.md 2.0.7).
/// </summary>
public class R0926ScreenRecord : MonoBehaviour
{
    private const string ObjectName = "ScreenRecord0926";

    public static R0926ScreenRecord I { get; private set; }
    /// <summary>카운트 · 녹화 · 저장 중</summary>
    public static bool Busy => I != null && I.state != State.Idle;
    public static bool Recording => I != null && I.state == State.Recording;

    [Header("모양")]
    [Tooltip("카운트 숫자 크기")] public int countSize = 420;
    [Tooltip("카운트 한 숫자 시간(초)")] public float countStep = 1f;
    [Tooltip("녹화 알약 크기")] public Vector2 pillSize = new Vector2(420f, 104f);
    [Tooltip("녹화 알약 — 화면 위 안전영역(노치 · 다이나믹 아일랜드) 아래로 띄우는 거리")] public float pillTop = 36f;
    [Tooltip("녹화 알약 글 크기")] public int pillFont = 40;
    [Tooltip("녹화 알약 바탕")] public Color pillBg = new Color(0.06f, 0.06f, 0.09f, 0.78f);
    [Tooltip("녹화 점 색")] public Color dotColor = new Color(1f, 0.27f, 0.33f, 1f);
    [Tooltip("녹화 점이 숨 쉬는 주기(초)")] public float dotBreath = 1.6f;

    private enum State { Idle, Counting, Starting, Recording, Saving }
    private State state;
    private float startedAt;
    private Canvas canvas;
    private RectTransform root, pill;
    private Text countText, timeText;
    private Image dot, pillImage;
    private Coroutine flow;
    private Font font;

#if UNITY_IOS && !UNITY_EDITOR
    [DllImport("__Internal")] private static extern bool _WoopangRecAvailable();
    [DllImport("__Internal")] private static extern bool _WoopangRecRecording();
    [DllImport("__Internal")] private static extern void _WoopangRecStart(bool mic);
    [DllImport("__Internal")] private static extern void _WoopangRecStop();
#endif

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 네이티브 없이 시작 · 저장을 흉내 낸다 (시작 몇 번 · 끝 몇 번)</summary>
    public static int EditorStarts, EditorStops;
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => I = null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (I != null) return;
        var go = new GameObject(ObjectName);
        DontDestroyOnLoad(go);
        go.AddComponent<R0926ScreenRecord>();
    }

    private void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        gameObject.name = ObjectName;
        font = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
        BuildUi();
    }

    private void OnDestroy() { if (I == this) I = null; }

    // ============================================================
    // 밖에서 부르는 것
    // ============================================================

    /// <summary>프로필 「화면녹화」 — 녹화 중이면 끝낸다</summary>
    public static void Toggle()
    {
        if (I == null) Boot();
        if (I == null) return;
        if (I.state == State.Recording) { I.Stop(); return; }
        if (I.state != State.Idle) return;   // 카운트 · 시작 · 저장 중 — 두 번 눌림
        if (!Available())
        {
            R0926ShopApi.Toast("이 휴대폰에서는 화면 녹화를 쓸 수 없어요");
            return;
        }
        I.flow = I.StartCoroutine(I.Begin());
    }

    /// <summary>이 빌드에 화면녹화가 들어 있는지 — 버튼을 아예 뺄지 (1.2.85 안드로이드는 없음). 지금 쓸 수 있는지는 Available() (아이폰 화면 미러링 중엔 잠깐 false)</summary>
    public static bool Supported
    {
        get
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            return false;
#else
            return true;
#endif
        }
    }

    public static bool Available()
    {
#if UNITY_EDITOR
        return true;
#elif UNITY_IOS
        try { return _WoopangRecAvailable(); } catch (Exception) { return false; }
#elif UNITY_ANDROID
        // 1.2.85 안드로이드는 녹화 없이 — Play 「포그라운드 서비스(화면 녹화)」 신고에 시연 영상이 있어야 해서 다음에 (12-10 대표님 「일단 패스하고 출시해」).
        // 플러그인(WoopangRecord.androidlib · ScreenRecord*.java)은 안드로이드 빌드에서 빼 두었다 — 다시 켤 땐 둘 다 되돌린다
        return false;
#else
        return false;
#endif
    }

    // ============================================================
    // 카운트 → 시작
    // ============================================================

    private IEnumerator Begin()
    {
        state = State.Counting;
#if UNITY_ANDROID && !UNITY_EDITOR
        // 마이크 — 처음 한 번 묻는다. 거절해도 소리 없이 녹화한다
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone))
        {
            bool answered = false;
            var cb = new UnityEngine.Android.PermissionCallbacks();
            cb.PermissionGranted += _ => answered = true;
            cb.PermissionDenied += _ => answered = true;
            UnityEngine.Android.Permission.RequestUserPermission(UnityEngine.Android.Permission.Microphone, cb);
            float until = Time.unscaledTime + 30f;
            while (!answered && Time.unscaledTime < until) yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
        }
#endif
        canvas.enabled = true;
        pill.gameObject.SetActive(false);
        countText.gameObject.SetActive(true);
        for (int n = 3; n >= 1; n--)
        {
            countText.text = n.ToString();
            float t0 = Time.unscaledTime, step = Mathf.Max(0.3f, countStep);
            while (Time.unscaledTime - t0 < step)
            {
                float k = (Time.unscaledTime - t0) / step;
                // 살짝 커지며 나타났다가 끝에서 옅어진다 (요란하지 않게)
                countText.transform.localScale = Vector3.one * Mathf.Lerp(1.18f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k * 2.5f)));
                var c = countText.color;
                c.a = k < 0.7f ? Mathf.Clamp01(k * 4f) : Mathf.Clamp01((1f - k) / 0.3f);
                countText.color = c;
                yield return null;
            }
        }
        countText.gameObject.SetActive(false);
        yield return null;   // 숫자가 지워진 화면이 한 번 그려진 뒤에 시작 — 숫자가 영상에 담기지 않게
        yield return new WaitForEndOfFrame();
        state = State.Starting;
        NativeStart();
        flow = null;
    }

    private void NativeStart()
    {
#if UNITY_EDITOR
        EditorStarts++;
        OnRecStarted("");
#elif UNITY_IOS
        try { _WoopangRecStart(true); } catch (Exception e) { OnRecFailed(e.Message); }
#elif UNITY_ANDROID
        try
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var rec = new AndroidJavaClass("com.que.woopang.ScreenRecord"))
                rec.CallStatic("start", activity, UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Microphone));
        }
        catch (Exception e) { OnRecFailed(e.Message); }
#else
        OnRecFailed("unavailable");
#endif
    }

    private void Stop()
    {
        if (state != State.Recording) return;
        state = State.Saving;
        pill.gameObject.SetActive(false);
#if UNITY_EDITOR
        EditorStops++;
        OnRecSaved("");
#elif UNITY_IOS
        try { _WoopangRecStop(); } catch (Exception e) { OnRecSaveFailed(e.Message); }
#elif UNITY_ANDROID
        try
        {
            using (var unity = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (var activity = unity.GetStatic<AndroidJavaObject>("currentActivity"))
            using (var rec = new AndroidJavaClass("com.que.woopang.ScreenRecord"))
                rec.CallStatic("stop", activity);
        }
        catch (Exception e) { OnRecSaveFailed(e.Message); }
#endif
    }

    // 앱을 떠나면 끝내고 저장 — 다른 앱 · 홈 화면이 담기지 않게
    private void OnApplicationPause(bool paused)
    {
        if (paused && state == State.Recording) Stop();
    }

    // ============================================================
    // 네이티브 대답 (UnitySendMessage)
    // ============================================================

    public void OnRecStarted(string info)
    {
        Skin();
        state = State.Recording;
        startedAt = Time.unscaledTime;
        canvas.enabled = true;
        PlacePill();
        pill.gameObject.SetActive(true);
        PaintTime();
        if (info == "nomic") R0926ShopApi.Toast("마이크 권한이 꺼져 있어 말소리 없이 녹화해요 — 설정 › woopang › 마이크");
    }

    // 안전영역 위 끝(노치 · 다이나믹 아일랜드 · 상태 줄) 아래로
    private void PlacePill()
    {
        float scale = canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        float inset = Mathf.Max(0f, Screen.height - Screen.safeArea.yMax) / scale;
        pill.anchoredPosition = new Vector2(0f, -(inset + pillTop));
    }

    public void OnRecFailed(string why)
    {
        state = State.Idle;
        Hide();
        if (why == "declined") R0926ShopApi.Info("화면 녹화를 허용하지 않아 녹화하지 않았어요");
        else R0926ShopApi.Toast("화면 녹화를 시작하지 못했어요");
        if (!string.IsNullOrEmpty(why) && why != "declined") Debug.LogWarning("[ScreenRecord] 시작 못 함: " + why);
    }

    public void OnRecSaved(string _)
    {
        state = State.Idle;
        Hide();
#if UNITY_ANDROID && !UNITY_EDITOR
        R0926ShopApi.Info("녹화한 영상을 갤러리에 저장했어요");
#else
        R0926ShopApi.Info("녹화한 영상을 사진첩에 저장했어요");
#endif
    }

    public void OnRecSaveFailed(string why)
    {
        state = State.Idle;
        Hide();
        if (why == "photos") R0926ShopApi.Toast("사진첩 권한이 없어 저장하지 못했어요 — 설정에서 사진 추가를 허용해 주세요");
        else if (why == "short" || why == "empty") R0926ShopApi.Toast("녹화가 너무 짧아 저장하지 않았어요");
        else if (why != "not_recording") R0926ShopApi.Toast("녹화한 영상을 저장하지 못했어요");
        if (!string.IsNullOrEmpty(why) && why != "not_recording") Debug.LogWarning("[ScreenRecord] 저장 못 함: " + why);
    }

    // ============================================================
    // 화면
    // ============================================================

    private void Update()
    {
        if (state != State.Recording) return;
        PaintTime();
        if (dot != null)
        {
            float k = 0.5f + 0.5f * Mathf.Cos(Time.unscaledTime * Mathf.PI * 2f / Mathf.Max(0.2f, dotBreath));
            var c = dotColor;
            c.a = Mathf.Lerp(0.45f, 1f, k);
            dot.color = c;
        }
    }

    private void PaintTime()
    {
        if (timeText == null) return;
        int s = Mathf.Max(0, Mathf.FloorToInt(Time.unscaledTime - startedAt));
        timeText.text = (s / 60) + ":" + (s % 60).ToString("00") + "   끝내기";
    }

    // 둥근 모양 — 가게 화면과 같은 9조각(r0926_pill). 가게 모양(R0926ShopStyle)은 씬이 뜬 뒤에 있어 처음 보일 때 입힌다
    private void Skin()
    {
        var st = R0926ShopStyle.I;
        if (st == null || st.round == null || pillImage == null || pillImage.sprite != null) return;
        float px = Mathf.Max(1f, st.roundBorderPx);
        pillImage.sprite = st.round;
        pillImage.type = Image.Type.Sliced;
        pillImage.pixelsPerUnitMultiplier = Mathf.Max(0.01f, px / (pillSize.y * 0.5f));
        if (dot != null)
        {
            dot.sprite = st.round;
            dot.type = Image.Type.Sliced;
            dot.pixelsPerUnitMultiplier = Mathf.Max(0.01f, px / (pillSize.y * 0.15f));
        }
    }

    private void Hide()
    {
        if (flow != null) { StopCoroutine(flow); flow = null; }
        if (countText != null) countText.gameObject.SetActive(false);
        if (pill != null) pill.gameObject.SetActive(false);
        if (canvas != null) canvas.enabled = false;
    }

    private void BuildUi()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1440f, 3200f);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        root = new GameObject("Root", typeof(RectTransform)).GetComponent<RectTransform>();
        root.SetParent(transform, false);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;

        // 3 · 2 · 1 — 누름은 받지 않는다 (아래 화면 그대로)
        countText = MakeText(root, "Count", countSize, Color.white, TextAnchor.MiddleCenter);
        var crt = countText.rectTransform;
        crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(countSize * 1.6f, countSize * 1.4f);
        var shadow = countText.gameObject.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
        shadow.effectDistance = new Vector2(0f, -8f);
        countText.gameObject.SetActive(false);

        // 녹화 알약 — 위 가운데 (안전영역 아래)
        pill = new GameObject("Pill", typeof(RectTransform)).GetComponent<RectTransform>();
        pill.SetParent(root, false);
        pill.anchorMin = pill.anchorMax = new Vector2(0.5f, 1f);
        pill.pivot = new Vector2(0.5f, 1f);
        pill.sizeDelta = pillSize;
        pillImage = pill.gameObject.AddComponent<Image>();
        pillImage.color = pillBg;
        var btn = pill.gameObject.AddComponent<Button>();
        btn.transition = Selectable.Transition.None;
        btn.onClick.AddListener(Stop);

        dot = new GameObject("Dot", typeof(RectTransform)).AddComponent<Image>();
        var drt = dot.rectTransform;
        drt.SetParent(pill, false);
        drt.anchorMin = drt.anchorMax = new Vector2(0f, 0.5f);
        drt.sizeDelta = new Vector2(pillSize.y * 0.3f, pillSize.y * 0.3f);
        drt.anchoredPosition = new Vector2(pillSize.y * 0.5f, 0f);
        dot.color = dotColor;
        dot.raycastTarget = false;

        timeText = MakeText(pill, "Time", pillFont, Color.white, TextAnchor.MiddleCenter);
        var trt = timeText.rectTransform;
        trt.anchorMin = Vector2.zero;
        trt.anchorMax = Vector2.one;
        trt.offsetMin = new Vector2(pillSize.y * 0.8f, 0f);
        trt.offsetMax = new Vector2(-pillSize.y * 0.35f, 0f);
        pill.gameObject.SetActive(false);

        canvas.enabled = false;
    }

    private Text MakeText(Transform parent, string name, int size, Color color, TextAnchor align)
    {
        var t = new GameObject(name, typeof(RectTransform)).AddComponent<Text>();
        t.rectTransform.SetParent(parent, false);
        t.font = font;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.color = color;
        t.alignment = align;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }
}
