using UnityEngine;

/// <summary>
/// AR 오브젝트 위 단골 배지 한 개 — 화면에 보이는 오브젝트 윗변 가운데에 걸쳐 선다 (12-05 대표님 「인디케이터는 기존 그대로 발생하고, 오브젝트 위에 해당
/// 단골가게가 발생 … 오브젝트를 확대하거나 축소하면 해당 단골가게 배지도 같이 줄거나 확대되도록 하는건가? 그렇게 해야해」).
///  · 오브젝트 맨 위(뿌리)의 자식 — 핀치 줌은 뿌리 크기를 바꾸므로(ARObjectZoomController.Fit) 배지도 같은 배율로 커지고 작아진다.
///    멀어지면 오브젝트와 똑같이 작아진다 (월드 캔버스).
///  · 크기는 오브젝트 가로의 sizeK 배 (1단계 높이) — 오브젝트 모양(사진 상자 · 3D 모델)은 실행 중 다시 잰다 (모델은 늦게 받아진다).
///  · 자리 — 오브젝트 경계 상자 여덟 귀퉁이를 화면에 비춰 가장 높은 곳(눈높이보다 높으면 앞 윗변 · 낮으면 뒤 윗변)과 가로 가운데.
///    깊이는 가장 가까운 귀퉁이보다 조금 앞이라 제 오브젝트에 가리지 않고, 앞으로 나온 만큼 줄여 화면 크기는 오브젝트 맨 위 가운데에 놓인 것과 같다.
///    화면과 나란히 선다 (스티커처럼 · 비스듬히 찌그러지지 않게).
///  · 오브젝트가 숨으면(렌더러를 끈다 — 앵커가 자리 잡기 전 · 거리 · 필터) 같이 숨는다. 풀로 돌아가면(꺼지면) 스스로 없어진다 —
///    다른 장소로 다시 쓰일 때 옛 수가 비치지 않게. 붙이고 떼는 것은 R0926RegularBadges3D.
/// </summary>
public class R0926RegularBadge3D : MonoBehaviour
{
    public const float CanvasHeight = 100f;   // 배지 1단계 높이 (캔버스 단위) — 크기는 transform 배율로

    private Transform root;
    private R0926RegularBadge badge;
    private Canvas canvas;
    private Renderer[] rends;
    private Vector3 localTop;
    private float localSize, sizeK, baseScale;
    private readonly Vector3[] corner = new Vector3[8];
    private bool measured;
    private float nextMeasure;
    private int stableMeasures;
    private string key;
    private Camera cam;

    public string Key => key;
    public R0926RegularBadge Badge => badge;
    public bool Showing => canvas != null && canvas.enabled;

    public static R0926RegularBadge3D Attach(GameObject target, R0926RegularBadges3D cfg)
    {
        var go = new GameObject("RegularBadge3D", typeof(RectTransform));
        go.layer = target.layer;
        var t = (RectTransform)go.transform;
        t.SetParent(target.transform, false);
        t.sizeDelta = new Vector2(CanvasHeight * 4f, CanvasHeight * 2f);
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.WorldSpace;
        c.enabled = false;   // 처음 잴 때까지
        var inner = new GameObject("Badge", typeof(RectTransform));
        inner.layer = target.layer;
        inner.SetActive(false);   // 그림 · 글꼴을 넣은 뒤에 켠다 — 켜지는 순간(Awake) 부품을 만든다
        inner.transform.SetParent(t, false);
        var b = inner.AddComponent<R0926RegularBadge>();
        b.height = CanvasHeight;
        b.font = cfg.font; b.pill = cfg.pill; b.heart = cfg.heart; b.glint = cfg.glint; b.glow = cfg.glow;
        inner.SetActive(true);
        var me = go.AddComponent<R0926RegularBadge3D>();
        me.root = target.transform;
        me.badge = b;
        me.canvas = c;
        me.sizeK = cfg.sizeK;
        return me;
    }

    /// <summary>이 오브젝트의 장소 · 단골 수 — 같은 장소에서 수가 바뀌면 톡 튄다</summary>
    public void Bind(string k, int n)
    {
        bool pop = k == key && badge.Count > 0 && n != badge.Count;
        key = k;
        badge.Set(n, pop);
    }

    private void OnDisable()
    {
        // 오브젝트가 꺼졌다 (풀 · 필터 · 거리) — 다시 켜지면 R0926RegularBadges3D 가 그 장소의 수로 새로 붙인다
        if (Application.isPlaying) Destroy(gameObject);
    }

    private void LateUpdate()
    {
        if (root == null) { Destroy(gameObject); return; }
        if (Time.unscaledTime >= nextMeasure) Measure();
        bool vis = measured && AnyRendererOn();
        if (canvas.enabled != vis) canvas.enabled = vis;
        if (!vis) return;
        if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
        if (cam == null) return;
        // 맨 위 가운데 (크기 기준 깊이 · 가로 자리) · 귀퉁이 중 화면에서 가장 높은 곳 · 가장 가까운 깊이
        Vector3 top = cam.WorldToScreenPoint(root.TransformPoint(localTop));
        float near = cam.nearClipPlane + 0.05f;
        if (top.z <= near) { if (canvas.enabled) canvas.enabled = false; return; }   // 카메라 뒤 · 너무 가까움
        float sy = top.y, minZ = top.z;
        for (int i = 0; i < 8; i++)
        {
            var p = cam.WorldToScreenPoint(root.TransformPoint(corner[i]));
            if (p.z <= near) continue;
            if (p.y > sy) sy = p.y;
            if (p.z < minZ) minZ = p.z;
        }
        float z = Mathf.Max(near, minZ * 0.97f);   // 가장 가까운 귀퉁이보다 조금 앞 — 제 오브젝트에 가리지 않게
        transform.position = cam.ScreenToWorldPoint(new Vector3(top.x, sy, z));
        transform.rotation = cam.transform.rotation;
        float s = baseScale * z / top.z;   // 앞으로 나온 만큼 줄인다 — 화면 크기는 맨 위 가운데에 놓인 것과 같게
        if (Mathf.Abs(transform.localScale.x - s) > s * 1e-4f) transform.localScale = new Vector3(s, s, s);
    }

    private bool AnyRendererOn()
    {
        if (rends == null) return false;
        foreach (var r in rends)
            if (r != null && r.enabled && r.gameObject.activeInHierarchy) return true;
        return false;
    }

    // 오브젝트 모양을 뿌리 좌표로 잰다 — 렌더러마다 자기 경계 상자를 뿌리 좌표로 옮겨 합친다 (뿌리가 돌아 있어도 꼭 맞게)
    private void Measure()
    {
        rends = root.GetComponentsInChildren<Renderer>(true);
        bool any = false;
        Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
        var toRoot = root.worldToLocalMatrix;
        foreach (var r in rends)
        {
            if (r == null || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            var lb = r.localBounds;
            if (lb.size.sqrMagnitude < 1e-10f) continue;
            var m = toRoot * r.localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                var p = lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                var q = m.MultiplyPoint3x4(p);
                min = Vector3.Min(min, q);
                max = Vector3.Max(max, q);
            }
            any = true;
        }
        if (!any)
        {
            measured = false;
            nextMeasure = Time.unscaledTime + 0.5f;
            return;
        }
        var size = max - min;
        var newTop = new Vector3((min.x + max.x) / 2f, max.y, (min.z + max.z) / 2f);
        float newSize = Mathf.Max(size.x, size.z);
        bool same = measured && (newTop - localTop).sqrMagnitude < 1e-8f && Mathf.Abs(newSize - localSize) < 1e-4f;
        stableMeasures = same ? stableMeasures + 1 : 0;
        localTop = newTop;
        localSize = newSize;
        for (int i = 0; i < 8; i++)
            corner[i] = new Vector3((i & 1) == 0 ? min.x : max.x, (i & 2) == 0 ? min.y : max.y, (i & 4) == 0 ? min.z : max.z);
        baseScale = sizeK * localSize / CanvasHeight;
        measured = true;
        // 모양이 자리 잡을 때까지 자주 (3D 모델은 늦게 받아진다) — 그 뒤엔 가끔
        nextMeasure = Time.unscaledTime + (stableMeasures >= 3 ? 3f : 0.5f);
    }
}
