using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// 실제 눈처럼 보이게 — 가까우면 또렷하게, 멀면 옅고 뿌옇게 (대기 원근).
///  · 안개(대기색): 씬 안개를 켜고 색은 카메라가 잰 주변 밝기에 맞춘다 (낮=옅은 하늘색, 밤=어두운 남색)
///  · 큐브 테두리 빛: 가까우면 조금 더 밝게(작아도 잘 보이게), 멀면 약하게
/// AR 오브젝트(큐브·3D 캐릭터)를 거리에 따라 살짝 흐리게 — 화면 밖 화살표·박스의 거리별 흐림과 같은 방식.
///  · 큐브(T5EdgeLine 셰이더): _GlobalAlpha 로 투명도를 낮춘다 (셰이더가 원래 투명 렌더링)
///  · GLB 등 불투명 재질: 투명으로 바꾸면 겹침이 깨져서, 대신 색을 살짝 어둡게 해 멀어 보이게 한다
/// 오브젝트마다 MaterialPropertyBlock 으로만 덮어써서 원본 재질·Renderer.enabled(표시/숨김 로직)는 건드리지 않는다.
/// 대상: 5개 데이터 매니저의 GetSpawnedObjects() 전부.
/// 세기는 설정 ▸ 장소 ▸ '멀리 있는 오브젝트 흐리게'(R0926PlaceSettings.FarFade) — 끄기면 거리 흐림·안개 없이, 처음 나타날 때 서서히만.
/// 장소 박스·화살표는 같은 설정을 OffScreenIndicator 가 따른다.
/// </summary>
public class R0926DistanceFade : MonoBehaviour
{
    [Tooltip("가까울 때 큐브 테두리 빛 배율 — 작아도 잘 보이게")]
    [SerializeField] private float nearEdgeBoost = 1.25f;

    [Header("대기 원근 (안개)")]
    [SerializeField] private bool useFog = true;
    [SerializeField] private float fogStart = 60f;
    [SerializeField] private float fogEnd = 1500f;
    [SerializeField] private Color dayHaze = new Color(0.77f, 0.81f, 0.85f, 1f);
    [SerializeField] private Color nightHaze = new Color(0.16f, 0.19f, 0.25f, 1f);

    [Header("실제 스폰 반경에 맞추기")]
    [Tooltip("FilterManager 의 3D 오브젝트 반경(기본 500m)에 안개·카메라 거리를 맞춘다. " +
             "3D 오브젝트는 그 반경 안에만 생기고 밖은 화살표·박스(메시 없음)라, 카메라를 1000m 까지 그릴 이유가 없다.")]
    [SerializeField] private bool matchSpawnRadius = true;
    [Tooltip("카메라 최대 렌더 거리 = 스폰 반경 + 이 여유 (GPS 오차·배분 히스테리시스)")]
    [SerializeField] private float farClipMargin = 150f;

    // 처음 보일 때 서서히 나타나는 시간 — 11-19 대표님 P1 「발생하는 오브젝트는 0.2초 페이드인으로 발생해서 자연스럽게」
    // (예전 0.45초 인스펙터 값 — 씬에 남은 값은 쓰지 않는다. 장소 3D 는 GLBSpawnEffect.PlaceFadeSeconds 로 같은 0.2초)
    private const float FadeInSeconds = 0.2f;

    [Tooltip("갱신 주기 (초) — 매 프레임 할 필요 없음 (나타나는 중일 때만 매 프레임)")]
    [SerializeField] private float interval = 0.2f;

    private readonly Dictionary<int, float> shownAt = new Dictionary<int, float>();
    private readonly Dictionary<int, float> lastShown = new Dictionary<int, float>();
    private readonly Dictionary<int, int> gens = new Dictionary<int, int>();   // 앵커가 받은 좌표 차례 — 바뀌면 풀에서 다시 나온 것
    private bool anyAppearing, caught;

    private float farClip = -1f;   // matchSpawnRadius 일 때 카메라에 넣을 값

    // 설정 단계별 — 0 끄기 · 1 약하게(기본) · 2 강하게 (10-27 대표님 「끄기 / 약하게 / 강하게」).
    // 1.2.58 까지는 40m 부터 반경 끝(450m)까지 S자로 천천히 옅어져, 큐브가 또렷이 보이는 100m 안쪽에선
    // 단계를 바꿔도 2~4% 차이뿐이었다. 이제 near 부터 바로 옅어지기 시작해(ease-out) 60~150m 에서 단계 차이가 보인다.
    // alpha·tint·edge 는 far 이상일 때 값, fog 는 안개 세기(클수록 가까이에서 짙다 · 0 이면 안개 없음). 끄기면 멀어도 가까울 때와 같다
    private struct Level { public float near, far, alpha, tint, edge, fog; }
    private static readonly Level[] Levels =
    {
        new Level(),                                                                              // 끄기 (Visit 이 거리를 안 본다)
        new Level { near = 25f, far = 300f, alpha = 0.45f, tint = 0.72f, edge = 0.5f, fog = 1f },
        new Level { near = 15f, far = 220f, alpha = 0.2f, tint = 0.5f, edge = 0.3f, fog = 1.6f },
    };
    private const float NearTint = 1.04f;   // 가까우면 아주 살짝 밝게
    private int level = -1;
    private Level cur;
    private float baseFogEnd;

    private static readonly int GlobalAlpha = Shader.PropertyToID("_GlobalAlpha");
    private static readonly int EdgeIntensity = Shader.PropertyToID("_EdgeIntensity");
    private static readonly int[] ColorIds =
    {
        Shader.PropertyToID("_BaseColor"),
        Shader.PropertyToID("baseColorFactor"),   // glTFast 셰이더 그래프
        Shader.PropertyToID("_BaseColorFactor"),
        Shader.PropertyToID("_Color"),
    };

    private class Entry
    {
        public Renderer[] renderers;
        public CustomARGeospatialCreatorAnchor anchor;
        public GLBSpawnEffect glb;   // 장소 3D — 드러나는 동안 재질 투명도가 바뀐다
        public R0926SkyLandmark sky;  // 하늘 랜드마크 — 멀어도 옅게 하지 않는다 (11-30)
        public float refreshAt;
    }

    private readonly Dictionary<int, Entry> cache = new Dictionary<int, Entry>();
    private readonly List<int> seen = new List<int>();
    private MaterialPropertyBlock mpb;
    private Camera cam;
    private float next;

    private ARCameraManager arCam;
    private float brightness = 0.6f;   // 0(밤)~1(낮) — 빛 추정이 없으면 낮 쪽 기본값

    private static float nearEdge = 1.25f;   // nearEdgeBoost — 가까이 모달의 사본(NearLook)도 같은 값

    private void Awake()
    {
        mpb = new MaterialPropertyBlock();
        nearEdge = nearEdgeBoost;
    }

    /// <summary>
    /// 가까이 모달(R0926NearModal)의 사본 — 칸 카메라가 찍는 그 순간만 가까이에서 보는 값으로 (멀어서 옅어짐 · 어두워짐 · 처음 나타나는 중 없이).
    /// 원래 값은 R0926NearHold 가 찍기 전에 받아 두었다가 찍은 뒤 되돌린다. mats = r 의 sharedMaterials
    /// </summary>
    public static void NearLook(Renderer r, MaterialPropertyBlock block, List<Material> mats)
    {
        for (int i = 0; i < mats.Count; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            r.GetPropertyBlock(block, i);
            if (m.HasProperty(GlobalAlpha))
            {
                block.SetFloat(GlobalAlpha, m.GetFloat(GlobalAlpha));
                if (m.HasProperty(EdgeIntensity)) block.SetFloat(EdgeIntensity, m.GetFloat(EdgeIntensity) * nearEdge);
            }
            else
            {
                bool set = false;
                foreach (var cid in ColorIds)
                {
                    if (!m.HasProperty(cid)) continue;
                    Color c = m.GetColor(cid);
                    block.SetColor(cid, new Color(c.r * NearTint, c.g * NearTint, c.b * NearTint, c.a));
                    set = true;
                    break;
                }
                if (!set) continue;
            }
            r.SetPropertyBlock(block, i);
        }
    }

    private void Start()
    {
        var fm = matchSpawnRadius ? FindFirstObjectByType<FilterManager>() : null;
        if (fm != null && fm.FullObjectRadius > 50f)
        {
            float r = fm.FullObjectRadius;
            fogEnd = r * 2.4f;               // 반경 끝에서 약 40% 뿌옇게 — 사라지지는 않는다
            farClip = r + farClipMargin;     // 500m → 650m
        }
        baseFogEnd = fogEnd;
        if (useFog)
        {
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogColor = Color.Lerp(nightHaze, dayHaze, brightness);
        }
        ApplyLevel(R0926PlaceSettings.FarFade);
        arCam = FindFirstObjectByType<ARCameraManager>();
        if (arCam != null) arCam.frameReceived += OnFrame;
    }

    private void OnDestroy()
    {
        if (arCam != null) arCam.frameReceived -= OnFrame;
    }

    // 안개는 세기 k 가 클수록 가까이에서 짙어진다 (약하게 = 반경 끝에서 약 40%)
    private void ApplyLevel(int lv)
    {
        level = lv;
        cur = Levels[Mathf.Clamp(lv, 0, Levels.Length - 1)];
        if (useFog)
        {
            RenderSettings.fog = cur.fog > 0f;
            if (cur.fog > 0f) RenderSettings.fogEndDistance = fogStart + (baseFogEnd - fogStart) / cur.fog;
        }
    }

    private void OnFrame(ARCameraFrameEventArgs args)
    {
        if (args.lightEstimation.averageBrightness.HasValue)
            brightness = Mathf.Lerp(brightness, Mathf.Clamp01(args.lightEstimation.averageBrightness.Value * 1.6f), 0.05f);
    }

    // 그리기 직전(LateUpdate) — 앵커가 렌더러를 켜거나 새로 띄운 것을 그 프레임에 0 에서 시작한다.
    // 예전엔 0.2초마다만 봐서, 그 사이에 켜진 것은 한두 프레임 그대로 보였다가 흐려진 뒤 다시 나타났다 (11-19 P1)
    private void LateUpdate()
    {
        if (Time.unscaledTime < next) { CatchNew(); return; }
        anyAppearing = false;
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        if (farClip > 0f && !Mathf.Approximately(cam.farClipPlane, farClip)) cam.farClipPlane = farClip;
        if (level != R0926PlaceSettings.FarFade) ApplyLevel(R0926PlaceSettings.FarFade);   // 설정에서 바꾸면 바로

        if (useFog) RenderSettings.fogColor = Color.Lerp(nightHaze, dayHaze, brightness);

        seen.Clear();
        if (DataManager.Instance != null) Visit(DataManager.Instance.GetSpawnedObjects()?.Values);
        if (TourAPIManager.Instance != null) Visit(TourAPIManager.Instance.GetSpawnedObjects()?.Values);
        if (SubwayManager.Instance != null) Visit(SubwayManager.Instance.GetSpawnedObjects()?.Values);
        if (TrainStationManager.Instance != null) Visit(TrainStationManager.Instance.GetSpawnedObjects()?.Values);
        if (TerminalManager.Instance != null) Visit(TerminalManager.Instance.GetSpawnedObjects()?.Values);
        if (StoreManager.Instance != null) Visit(StoreManager.Instance.GetSpawnedObjects()?.Values);
        if (WorldManager.Instance != null) Visit(WorldManager.Instance.GetSpawnedObjects()?.Values);

        // 사라진 오브젝트 캐시 정리
        if (cache.Count > seen.Count + 32)
        {
            var keep = new HashSet<int>(seen);
            var drop = new List<int>();
            foreach (var k in cache.Keys) if (!keep.Contains(k)) drop.Add(k);
            foreach (var k in drop) { cache.Remove(k); shownAt.Remove(k); lastShown.Remove(k); gens.Remove(k); }
        }
        next = Time.unscaledTime + (anyAppearing ? 0f : interval);   // 나타나는 동안만 매 프레임
    }

    // 갱신 사이 프레임 — 이번 프레임에 새로 보이기 시작한 것만 바로 (보이던 것은 다음 갱신 때)
    private void CatchNew()
    {
        if (cam == null) return;
        caught = false;
        if (DataManager.Instance != null) Catch(DataManager.Instance.GetSpawnedObjects()?.Values);
        if (TourAPIManager.Instance != null) Catch(TourAPIManager.Instance.GetSpawnedObjects()?.Values);
        if (SubwayManager.Instance != null) Catch(SubwayManager.Instance.GetSpawnedObjects()?.Values);
        if (TrainStationManager.Instance != null) Catch(TrainStationManager.Instance.GetSpawnedObjects()?.Values);
        if (TerminalManager.Instance != null) Catch(TerminalManager.Instance.GetSpawnedObjects()?.Values);
        if (StoreManager.Instance != null) Catch(StoreManager.Instance.GetSpawnedObjects()?.Values);
        if (WorldManager.Instance != null) Catch(WorldManager.Instance.GetSpawnedObjects()?.Values);
        if (caught) next = Time.unscaledTime;   // 나타나는 동안은 다음 프레임부터 매 프레임 전체 갱신
    }

    private void Catch(IEnumerable<GameObject> objects)
    {
        if (objects == null) return;
        foreach (var go in objects)
        {
            if (go == null || !go.activeInHierarchy) continue;
            int id = go.GetInstanceID();
            Entry e = EntryOf(go, id);
            if (lastShown.ContainsKey(id) && !Reborn(id, e)) continue;
            if (!AnyOn(e.renderers)) continue;
            VisitOne(go, id, e);
            caught = true;
        }
    }

    private Entry EntryOf(GameObject go, int id)
    {
        if (!cache.TryGetValue(id, out var e) || Time.unscaledTime >= e.refreshAt)
        {
            // GLB 는 늦게 붙으므로 가끔 다시 모은다
            e = new Entry
            {
                renderers = go.GetComponentsInChildren<Renderer>(true),
                anchor = go.GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true),
                glb = go.GetComponentInChildren<GLBSpawnEffect>(true),
                sky = go.GetComponent<R0926SkyLandmark>(),
                refreshAt = Time.unscaledTime + 2f,
            };
            cache[id] = e;
        }
        return e;
    }

    // 풀에서 다른 장소로 다시 나온 오브젝트 (앵커가 새 좌표를 받았다) — 처음 나타나는 것으로 다시 센다.
    // 예전엔 치운 지 0.6초 안에 다시 쓰이면 서서히 없이 툭 나타났다
    private bool Reborn(int id, Entry e)
    {
        if (e.anchor == null) return false;
        int g = e.anchor.Generation;
        if (gens.TryGetValue(id, out int was) && was == g) return false;
        gens[id] = g;
        if (!lastShown.Remove(id)) return false;
        shownAt.Remove(id);
        return true;
    }

    private static bool AnyOn(Renderer[] renderers)
    {
        foreach (var r in renderers) if (r != null && r.enabled) return true;
        return false;
    }

    // 렌더러가 실제로 켜진 순간부터 잰다 (앵커가 잡히기 전엔 꺼져 있다). 0.6초 넘게 안 보였다면 다시 나타나는 것.
    private float Appear(int id, Renderer[] renderers)
    {
        bool on = false;
        foreach (var r in renderers) if (r != null && r.enabled) { on = true; break; }
        if (!on) { lastShown.Remove(id); return 0f; }
        float now = Time.unscaledTime;
        if (!lastShown.TryGetValue(id, out float ls) || now - ls > 0.6f) shownAt[id] = now;
        lastShown[id] = now;
        float t = Mathf.Clamp01((now - shownAt[id]) / FadeInSeconds);
        if (t < 1f) anyAppearing = true;
        return t * t * (3f - 2f * t);
    }

    private void Visit(IEnumerable<GameObject> objects)
    {
        if (objects == null) return;
        foreach (var go in objects)
        {
            if (go == null || !go.activeInHierarchy) continue;
            int id = go.GetInstanceID();
            seen.Add(id);
            VisitOne(go, id, EntryOf(go, id));
        }
    }

    private void VisitOne(GameObject go, int id, Entry e)
    {
        Reborn(id, e);
        bool sky = e.sky != null && e.sky.isActiveAndEnabled;   // 하늘 랜드마크는 멀리서도 또렷하게 — 안개만 조금 (카메라 쪽으로 당겨 그린 자리 기준)
        float u = level > 0 && !sky ? Mathf.InverseLerp(cur.near, cur.far, Vector3.Distance(cam.transform.position, go.transform.position)) : 0f;
        float t = 1f - (1f - u) * (1f - u);                   // ease-out — near 를 넘자마자 옅어지기 시작
        float appear = Appear(id, e.renderers);               // 처음 보일 때 0→1 (큐브만 — 장소 3D 는 GLBSpawnEffect 가 같은 0.2초로)
        // 장소 3D 가 드러나는 동안은 매 프레임 — 아래 색 덮어쓰기(MPB)가 그때의 재질 투명도를 다음 갱신(0.2초)까지 붙잡아 멈췄다 튀지 않게 (11-20)
        if (e.glb != null && e.glb.PlaceRevealing && AnyOn(e.renderers)) anyAppearing = true;
        float alpha = Mathf.Lerp(1f, cur.alpha, t) * appear;
        float tint = Mathf.Lerp(NearTint, cur.tint, t);
        float edge = Mathf.Lerp(nearEdgeBoost, cur.edge, t) * appear;
        foreach (var r in e.renderers)
            if (r != null) Apply(r, alpha, tint, edge);
    }

    private void Apply(Renderer r, float alpha, float tint, float edge)
    {
        var mats = r.sharedMaterials;
        for (int i = 0; i < mats.Length; i++)
        {
            var m = mats[i];
            if (m == null) continue;
            r.GetPropertyBlock(mpb, i);   // 다른 코드가 넣은 값은 살린다
            if (m.HasProperty(GlobalAlpha))
            {
                mpb.SetFloat(GlobalAlpha, m.GetFloat(GlobalAlpha) * alpha);
                if (m.HasProperty(EdgeIntensity)) mpb.SetFloat(EdgeIntensity, m.GetFloat(EdgeIntensity) * edge);
            }
            else
            {
                foreach (var cid in ColorIds)
                {
                    if (!m.HasProperty(cid)) continue;
                    Color c = m.GetColor(cid);
                    mpb.SetColor(cid, new Color(c.r * tint, c.g * tint, c.b * tint, c.a));
                    break;
                }
            }
            r.SetPropertyBlock(mpb, i);
        }
    }
}
