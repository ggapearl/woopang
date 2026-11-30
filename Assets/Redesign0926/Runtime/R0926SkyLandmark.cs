using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 하늘 랜드마크 (11-30 대표님 「하늘랜드마크 500m 넘게 보이게 · 사이즈도 적절히 이 경우 크게」 · 「하늘로 띄우는 로직은 관리자만 — woopangM 에서 버튼 하나로」).
/// 우팡M 「하늘에 띄우기」로 켠 장소(서버 locations.sky)에만 DataManager 가 켠다 — 풀에서 다른 장소로 다시 쓰이면 끈다. 일반 앱에는 이 설정이 없다.
///  1) 멀리서도 보인다: 카메라는 650m(R0926DistanceFade farClip) 까지만 그린다 → AR 카메라가 그리는 그 순간만(beginCameraRendering)
///     카메라 쪽으로 당겨 같은 방향 · 같은 각도로 그리고, 다 그린 뒤(endCameraRendering) 실제 자리로 되돌린다.
///     거리 · 화살표 · 목록 · 누르기 같은 다른 코드는 늘 실제 자리를 본다.
///  2) 멀어져도 minAngle 보다 작아지지 않는다 — 달처럼. 누르는 칸(BoxCollider)도 같은 배율로 키워 보이는 대로 눌린다.
///  3) 하늘에 떠 있는 느낌: 윗면 밝게 · 옆면은 아래로 갈수록 · 밑면 가장 어둡게 (T5EdgeLine _SkyShade) · 뒤에 은은한 빛무리 · 천천히 위아래로 떠다님.
///     땅 그림자는 그리지 않는다 — 앱은 먼 곳의 땅 높이 · 모양을 몰라 그림자가 엉뚱한 곳에 뜬다.
/// </summary>
public class R0926SkyLandmark : MonoBehaviour
{
    [Header("멀리서 그리기")]
    [Tooltip("이보다 먼 하늘 랜드마크는 이 거리로 당겨 같은 방향 · 같은 각도로 그린다 (m) — 카메라 그리는 거리(650m)보다 충분히 안쪽")]
    [SerializeField] private float renderDistance = 300f;
    [Tooltip("멀어져도 상자 한 변이 이 각도(도)보다 작게 보이지 않는다 — 세로 아이폰 가로 화각이 약 35° (8° = 화면 폭의 약 1/4)")]
    [SerializeField] private float minAngle = 8f;

    [Header("하늘 느낌")]
    [Tooltip("명암 세기 (0 = 끔) — 윗면 밝게 · 옆면 아래로 갈수록 어둡게 · 밑면 가장 어둡게")]
    [SerializeField, Range(0f, 1f)] private float shade = 1f;
    [Tooltip("빛무리 재질 — 비우면 Resources/R0926SkyHalo")]
    [SerializeField] private Material haloMaterial;
    [Tooltip("빛무리 크기 — 상자 한 변의 몇 배 (0 = 끔)")]
    [SerializeField] private float haloSize = 3f;
    [Tooltip("떠다니는 폭 — 상자 한 변에 대한 비율 (0 = 끔)")]
    [SerializeField] private float bobAmount = 0.03f;
    [Tooltip("떠다니는 한 바퀴 (초) — 앱 규칙: 10~25초의 느린 움직임")]
    [SerializeField] private float bobPeriod = 14f;

    private static readonly List<R0926SkyLandmark> live = new List<R0926SkyLandmark>();
    private static bool hooked;
    private static Mesh quad;
    private static readonly int SkyShadeId = Shader.PropertyToID("_SkyShade");
    private static readonly int GlobalAlphaId = Shader.PropertyToID("_GlobalAlpha");
    private static readonly int HaloAlphaId = Shader.PropertyToID("_Alpha");

    private Transform box;
    private Renderer[] renderers = new Renderer[0];
    private float refreshAt;
    private BoxCollider col;
    private Vector3 colBase;
    private MaterialPropertyBlock mpb;
    private MeshRenderer halo;
    private bool pulled;
    private Vector3 savedPos, savedScale;
    private float phase;

    /// <summary>장소마다 켜고 끈다 — 풀에서 다른 장소로 다시 쓰일 때도 (DataManager.SetupObjectComponents)</summary>
    public static void Apply(GameObject obj, bool sky)
    {
        if (obj == null) return;
        var s = obj.GetComponent<R0926SkyLandmark>();
        if (s == null)
        {
            if (!sky) return;
            s = obj.AddComponent<R0926SkyLandmark>();
        }
        if (s.enabled != sky) s.enabled = sky;
    }

    /// <summary>이 오브젝트(또는 부모)가 지금 하늘 랜드마크인지 — 거리로 3D · 화살표를 끄는 스크립트가 하늘 반경까지 둔다</summary>
    public static bool IsSky(Component c)
    {
        var s = c != null ? c.GetComponentInParent<R0926SkyLandmark>() : null;
        return s != null && s.isActiveAndEnabled;
    }

    /// <summary>지금 AR 카메라에 그려지는 배율 (1 = 실제 크기 그대로) — 시험용</summary>
    public float LastBoost { get; private set; } = 1f;

    private void OnEnable()
    {
        mpb ??= new MaterialPropertyBlock();
        phase = Random.value * 10f;   // 여러 개가 같이 오르내리지 않게
        Collect();
        if (!live.Contains(this)) live.Add(this);
        if (!hooked)
        {
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
            hooked = true;
        }
    }

    private void OnDisable()
    {
        Restore();
        live.Remove(this);
        if (col != null) col.size = colBase;
        Shade(0f);
        if (halo != null) halo.enabled = false;
        LastBoost = 1f;
    }

    private void OnDestroy()
    {
        if (halo != null) Destroy(halo.gameObject);
    }

    // 상자 · 렌더러 · 누르는 칸 — 3D(GLB)는 늦게 붙으므로 가끔 다시 모은다
    private void Collect()
    {
        var tap = GetComponentInChildren<DoubleTap3D>(true);
        box = tap != null ? tap.transform : transform;
        var all = GetComponentsInChildren<Renderer>(true);
        var keep = new List<Renderer>(all.Length);
        foreach (var r in all) if (halo == null || r != halo) keep.Add(r);
        renderers = keep.ToArray();
        var c = box.GetComponent<BoxCollider>();
        if (c != col)
        {
            if (col != null) col.size = colBase;
            col = c;
            if (col != null) colBase = col.size;
        }
        refreshAt = Time.unscaledTime + 2f;
    }

    // 상자 가운데 · 한 변 (월드 m) — 사진 상자는 메시 모양으로, 3D 는 렌더러 둘레로
    private bool Measure(out Vector3 center, out float edge)
    {
        center = Vector3.zero;
        edge = 0f;
        var mf = box.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && box != transform)
        {
            Bounds b = mf.sharedMesh.bounds;
            center = box.TransformPoint(b.center);
            edge = b.size.y * Mathf.Abs(box.lossyScale.y);
            return edge > 0.01f;
        }
        bool any = false;
        Bounds w = default;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            if (!any) { w = r.bounds; any = true; } else w.Encapsulate(r.bounds);
        }
        if (!any) return false;
        center = w.center;
        edge = w.size.y;
        return edge > 0.01f;
    }

    private static float Boost(float d, float edge, float minDeg)
    {
        if (d < 0.01f || minDeg <= 0f) return 1f;
        float deg = 2f * Mathf.Atan(edge * 0.5f / d) * Mathf.Rad2Deg;
        return Mathf.Max(1f, minDeg / Mathf.Max(0.01f, deg));
    }

    // 그리기 전 — 누르는 칸 배율 · 명암 (화면에 보이는 크기와 같게)
    private void LateUpdate()
    {
        if (Time.unscaledTime >= refreshAt) Collect();
        var cam = Camera.main;
        if (cam != null && col != null && Measure(out Vector3 c, out float edge))
        {
            float b = Boost(Vector3.Distance(cam.transform.position, c), edge, minAngle);
            Vector3 want = colBase * b;
            if ((col.size - want).sqrMagnitude > 1e-6f) col.size = want;
        }
        Shade(shade);
    }

    private void Shade(float v)
    {
        if (mpb == null) return;
        foreach (var r in renderers)
        {
            if (r == null) continue;
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null || !mats[i].HasProperty(SkyShadeId)) continue;
                r.GetPropertyBlock(mpb, i);   // 다른 코드(멀어지면 옅게 · 사진)가 넣은 값은 살린다
                if (Mathf.Approximately(mpb.GetFloat(SkyShadeId), v)) continue;
                mpb.SetFloat(SkyShadeId, v);
                r.SetPropertyBlock(mpb, i);
            }
        }
    }

    private static void Begin(ScriptableRenderContext ctx, Camera cam)
    {
        if (cam == null || !cam.CompareTag("MainCamera")) return;   // AR 카메라만 — 가까이 모달 칸 카메라 · UI 카메라는 그대로
        for (int i = live.Count - 1; i >= 0; i--)
            if (live[i] != null) live[i].Pull(cam);
    }

    private static void End(ScriptableRenderContext ctx, Camera cam)
    {
        for (int i = live.Count - 1; i >= 0; i--)
            if (live[i] != null) live[i].Restore();
    }

    private void Pull(Camera cam)
    {
        if (pulled || box == null || !Measure(out Vector3 c, out float edge)) return;
        Vector3 k = cam.transform.position;
        Vector3 v = c - k;
        float d = v.magnitude;
        if (d < 0.5f) return;
        float boost = Boost(d, edge, minAngle);
        float s = renderDistance > 1f ? Mathf.Min(1f, renderDistance / d) : 1f;
        float f = s * boost;
        LastBoost = boost;
        float bob = bobAmount > 0f && bobPeriod > 0.1f
            ? Mathf.Sin((Time.time + phase) * Mathf.PI * 2f / bobPeriod) * bobAmount * edge * f : 0f;

        Transform t = transform;
        savedPos = t.position;
        savedScale = t.localScale;
        pulled = true;
        Vector3 c2 = k + v * s + Vector3.up * bob;   // 같은 방향 · 당긴 자리의 가운데
        t.position = c2 + (savedPos - c) * f;        // 가운데를 축으로 f 배 (밑면 · 앵커 자리 관계 그대로)
        t.localScale = savedScale * f;

        DrawHalo(cam, k, c2, v / d, edge * f);
    }

    private void Restore()
    {
        if (!pulled) return;
        pulled = false;
        transform.position = savedPos;
        transform.localScale = savedScale;
        if (halo != null) halo.enabled = false;
    }

    // 상자 뒤 빛무리 — 카메라를 보는 판 · 상자가 보일 때만 · 상자의 투명도(처음 나타나는 중)를 따른다
    private void DrawHalo(Camera cam, Vector3 k, Vector3 c2, Vector3 dir, float edge)
    {
        if (haloSize <= 0f) return;
        float alpha = 0f;
        foreach (var r in renderers)
        {
            if (r == null || !r.enabled || !r.gameObject.activeInHierarchy || r.sharedMaterial == null) continue;
            r.GetPropertyBlock(mpb, 0);
            float a = mpb.HasFloat(GlobalAlphaId) ? mpb.GetFloat(GlobalAlphaId) : 1f;
            alpha = Mathf.Max(alpha, a);
        }
        if (alpha <= 0.001f) return;
        if (halo == null && !MakeHalo()) return;
        Transform h = halo.transform;
        h.position = c2 + dir * (edge * 0.75f);   // 상자 뒤
        h.rotation = Quaternion.LookRotation(h.position - k, Vector3.up);
        h.localScale = Vector3.one * (edge * haloSize);
        halo.gameObject.layer = gameObject.layer;
        mpb.Clear();
        mpb.SetFloat(HaloAlphaId, alpha);
        halo.SetPropertyBlock(mpb);
        halo.enabled = true;
    }

    private bool MakeHalo()
    {
        var mat = haloMaterial != null ? haloMaterial : Resources.Load<Material>("R0926SkyHalo");
        if (mat == null) return false;
        if (quad == null)
        {
            quad = new Mesh { name = "SkyHaloQuad0926" };
            quad.vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f) };
            quad.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
            quad.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            quad.RecalculateBounds();
        }
        var go = new GameObject("SkyHalo0926");
        go.hideFlags = HideFlags.DontSave;
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        halo = go.AddComponent<MeshRenderer>();
        halo.sharedMaterial = mat;
        halo.shadowCastingMode = ShadowCastingMode.Off;
        halo.receiveShadows = false;
        halo.enabled = false;
        return true;
    }
}
