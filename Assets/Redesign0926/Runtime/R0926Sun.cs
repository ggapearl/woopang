using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 우팡 햇빛 (2026-12-11 대표님 「앱 전체적으로 '조명' 햇살이 있어서 좀 더 입체적으로」 → 검토 문서 「우팡_AR_조명검토」 → 「응 추천한대로 작업해줘」).
/// 장소 큐브(T5EdgeLine)와 3D 모델(WoopangSunUnlit)이 함께 읽는 셰이더 공용 값 하나. 진짜 조명을 켜지 않고 셰이더가 면 방향으로 명암을 직접 셈한다
/// (빛 없는 셰이더와 비용이 같다 · 셈은 Assets/Shaders/WoopangSun.hlsl).
///  · 방향 — 카메라마다 그 카메라의 왼쪽 위 앞쪽. 어디서 봐도 사진 면이 밝고, 화면의 「왼쪽 위 빛」(아이콘 · 프로필 빛번짐 · 유리 테두리)과 맞는다.
///    위는 늘 하늘 쪽이라 윗면이 밝다. 카메라가 그리기 직전에 맞추므로 가까이 모달 · 3D 미리보기 카메라도 저마다 왼쪽 위에서 빛을 받는다.
///  · 세기 — 은은하게: 빛 쪽 면 100% · 윗면 103% · 반대쪽 옆면 86% · 밑면 84%.
///  · 색 — 실제 해 높이(기기 시각 · 위치)로 낮 · 해 질 녘(살짝 따뜻하게) · 밤(살짝 푸르게, 명암 약하게). 흐리거나 비 · 눈이면 명암을 줄인다(하늘 날씨가 알려 줌).
/// 장면에 둘 것 없음 — 앱이 켜지면 스스로 생긴다. 이 스크립트가 없으면 _WPSunAmt 가 0 이라 셰이더는 예전 모습 그대로다.
/// </summary>
public sealed class R0926Sun : MonoBehaviour
{
    [Header("세기 (은은하게)")]
    [Range(0f, 1f)] public float amount = 1f;            // 0 이면 햇빛 꺼짐 — 예전 모습
    [Range(0.5f, 1f)] public float darkest = 0.80f;      // 빛 반대쪽 끝
    [Range(1f, 1.3f)] public float brightest = 1.07f;    // 빛 쪽 끝

    [Header("방향 (카메라 기준 왼쪽 · 위 · 앞)")]
    public float left = 0.55f;
    public float up = 0.70f;
    public float front = 0.45f;

    private static readonly int DirId = Shader.PropertyToID("_WPSunDir");
    private static readonly int SunTintId = Shader.PropertyToID("_WPSunTint");
    private static readonly int SkyTintId = Shader.PropertyToID("_WPSkyTint");
    private static readonly int ShadeId = Shader.PropertyToID("_WPSunShade");
    private static readonly int AmtId = Shader.PropertyToID("_WPSunAmt");

    // 빛 받는 쪽 · 그늘 쪽 색 (곱하는 값 — 1 이면 그대로). 사진 색이 눈에 띄게 바뀌지 않을 만큼만
    private static readonly Vector4 DaySun = new Vector4(1.03f, 1.00f, 0.96f, 1f), DaySky = new Vector4(0.97f, 0.99f, 1.04f, 1f);
    private static readonly Vector4 GoldSun = new Vector4(1.08f, 0.97f, 0.86f, 1f), GoldSky = new Vector4(0.93f, 0.95f, 1.04f, 1f);
    private static readonly Vector4 NightSun = new Vector4(0.95f, 0.98f, 1.05f, 1f), NightSky = new Vector4(0.90f, 0.94f, 1.05f, 1f);
    private const float NightAmount = 0.65f, OvercastAmount = 0.7f, OvercastNeutral = 0.6f;
    private const double SeoulLat = 37.55, SeoulLon = 126.99;   // 위치를 아직 모를 때

    private static R0926Sun inst;
    private static bool overcast;
    private float nextTint;

    /// <summary>지금 해 높이(도) — 시험 · 확인용</summary>
    public static float Elevation { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnLaunch() { inst = null; overcast = false; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (inst != null) return;
        var go = new GameObject(nameof(R0926Sun));
        DontDestroyOnLoad(go);
        inst = go.AddComponent<R0926Sun>();
    }

    /// <summary>하늘 날씨가 받은 날씨 코드(WMO) — 3 이상(흐림 · 안개 · 비 · 눈)이면 명암을 줄인다</summary>
    public static void SetSky(int code)
    {
        bool o = code >= 3;
        if (o == overcast) return;
        overcast = o;
        if (inst != null) inst.nextTint = 0f;
    }

    private void OnEnable()
    {
        RenderPipelineManager.beginCameraRendering += OnCamera;
        nextTint = 0f;
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnCamera;
        Off();
    }

    private void Update()
    {
        if (Time.unscaledTime < nextTint) return;
        nextTint = Time.unscaledTime + 30f;
        UpdateTint();
    }

    private void OnCamera(ScriptableRenderContext ctx, Camera cam) => AimAt(cam, left, up, front);

    private void UpdateTint()
    {
        double lat = SeoulLat, lon = SeoulLon;
        if (Input.location.status == LocationServiceStatus.Running)
        {
            var d = Input.location.lastData;
            if (d.latitude != 0f || d.longitude != 0f) { lat = d.latitude; lon = d.longitude; }
        }
        Elevation = SunElevation(DateTime.UtcNow, lat, lon);
        Apply(Elevation, overcast, amount, darkest, brightest);
    }

    /// <summary>해 높이 · 흐림으로 셰이더 공용 값(색 · 세기)을 넣는다 — 방향은 카메라가 그릴 때 따로 (미리보기 도구도 이걸 쓴다)</summary>
    public static void Apply(float elevation, bool overcastSky, float amount = 1f, float darkest = 0.80f, float brightest = 1.07f)
    {
        Tint(elevation, out var sun, out var sky, out float amt);
        if (overcastSky)
        {
            sun = Vector4.Lerp(sun, Vector4.one, OvercastNeutral);
            sky = Vector4.Lerp(sky, Vector4.one, OvercastNeutral);
            amt *= OvercastAmount;
        }
        Shader.SetGlobalVector(SunTintId, sun);
        Shader.SetGlobalVector(SkyTintId, sky);
        Shader.SetGlobalVector(ShadeId, new Vector4(darkest, brightest, 0f, 0f));
        Shader.SetGlobalFloat(AmtId, Mathf.Clamp01(amount) * amt);
    }

    /// <summary>이 카메라 기준 빛 방향을 넣는다 (기본 왼쪽 0.55 · 위 0.70 · 앞 0.45)</summary>
    public static void AimAt(Camera cam, float left = 0.55f, float up = 0.70f, float front = 0.45f)
    {
        if (cam != null) Shader.SetGlobalVector(DirId, Dir(cam.transform, left, up, front));
    }

    /// <summary>햇빛을 끈다 — 셰이더가 예전 모습으로</summary>
    public static void Off() => Shader.SetGlobalFloat(AmtId, 0f);

    /// <summary>해 높이(도)에 따른 빛 색 — 20° 위 낮 · 4° 근처 해 질 녘 · −6° 아래 밤</summary>
    public static void Tint(float elevation, out Vector4 sun, out Vector4 sky, out float amt)
    {
        if (elevation >= 20f) { sun = DaySun; sky = DaySky; amt = 1f; return; }
        if (elevation >= 4f)
        {
            float t = (elevation - 4f) / 16f;
            sun = Vector4.Lerp(GoldSun, DaySun, t); sky = Vector4.Lerp(GoldSky, DaySky, t); amt = 1f;
            return;
        }
        if (elevation >= -6f)
        {
            float t = (elevation + 6f) / 10f;
            sun = Vector4.Lerp(NightSun, GoldSun, t); sky = Vector4.Lerp(NightSky, GoldSky, t); amt = Mathf.Lerp(NightAmount, 1f, t);
            return;
        }
        sun = NightSun; sky = NightSky; amt = NightAmount;
    }

    /// <summary>카메라의 왼쪽 위 앞쪽 (월드). 좌우 · 앞은 땅에 눕혀 쓰고 위는 늘 하늘 쪽 — 하늘을 올려다봐도 윗면이 밝다</summary>
    public static Vector3 Dir(Transform cam, float left, float up, float front)
    {
        Vector3 r = cam.right; r.y = 0f;
        Vector3 b = -cam.forward; b.y = 0f;
        if (b.sqrMagnitude < 1e-4f) { b = -cam.up; b.y = 0f; }   // 바로 아래 · 위를 볼 때 — 화면 아래쪽을 앞으로
        r = r.sqrMagnitude < 1e-4f ? Vector3.Cross(Vector3.up, b) : r;
        Vector3 d = -r.normalized * left + Vector3.up * up + (b.sqrMagnitude < 1e-4f ? Vector3.zero : b.normalized * front);
        return d.sqrMagnitude < 1e-6f ? Vector3.up : d.normalized;
    }

    /// <summary>해 높이(도) — NOAA 근사식 (몇 분 · 0.5° 안쪽). 인터넷 없이 시각과 위치만으로</summary>
    public static float SunElevation(DateTime utc, double latDeg, double lonDeg)
    {
        double hour = utc.Hour + utc.Minute / 60.0 + utc.Second / 3600.0;
        double g = 2.0 * Math.PI / 365.0 * (utc.DayOfYear - 1 + (hour - 12.0) / 24.0);
        double decl = 0.006918 - 0.399912 * Math.Cos(g) + 0.070257 * Math.Sin(g) - 0.006758 * Math.Cos(2 * g)
                      + 0.000907 * Math.Sin(2 * g) - 0.002697 * Math.Cos(3 * g) + 0.00148 * Math.Sin(3 * g);
        double eqt = 229.18 * (0.000075 + 0.001868 * Math.Cos(g) - 0.032077 * Math.Sin(g) - 0.014615 * Math.Cos(2 * g) - 0.040849 * Math.Sin(2 * g));
        double tst = hour * 60.0 + eqt + 4.0 * lonDeg;            // 참 태양시(분)
        double ha = (tst / 4.0 - 180.0) * Math.PI / 180.0;
        double lat = latDeg * Math.PI / 180.0;
        double cosZ = Math.Sin(lat) * Math.Sin(decl) + Math.Cos(lat) * Math.Cos(decl) * Math.Cos(ha);
        return (float)(90.0 - Math.Acos(Math.Max(-1.0, Math.Min(1.0, cosZ))) * 180.0 / Math.PI);
    }
}
