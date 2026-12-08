using UnityEngine;

/// <summary>
/// AR 오브젝트 위 단골 배지 한 개 — 화면에 보이는 오브젝트 윗변 가운데에 걸쳐 선다 (12-05 대표님 「인디케이터는 기존 그대로 발생하고, 오브젝트 위에 해당
/// 단골가게가 발생 … 오브젝트를 확대하거나 축소하면 해당 단골가게 배지도 같이 줄거나 확대되도록 하는건가? 그렇게 해야해」).
///  · 오브젝트 맨 위(뿌리)의 자식 — 핀치 줌은 뿌리 크기를 바꾸므로(ARObjectZoomController.Fit) 배지도 같은 배율로 커지고 작아진다.
///    멀어지면 오브젝트와 똑같이 작아진다 (월드 캔버스).
///  · 크기는 오브젝트 가로의 sizeK 배 (1단계 높이) — 오브젝트 모양(사진 상자 · 3D 모델)은 실행 중 다시 잰다 (모델은 늦게 받아진다).
///  · 자리 — 12-05 저녁 대표님 「카메라 앵글 따라 발생하면 안되고 그냥 오브젝트 위에 고정적으로 … 오브젝트를 돌려도(기본프리팹 돌아가는 구조) 얘는 그대로」:
///    오브젝트 맨 위 가운데에 배지 밑변 가운데가 닿는다. 모양은 손으로 돌리기 전(CubeTouchRotator.RestLocalRotation) 모습으로 재서, 큐브를 돌려도 자리 · 크기가 그대로다.
///  · 방향 — 빌보드 (12-08 대표님 「오브젝트 위에 단골가게 등록한 사람 하트 발생하는 건 빌보드로 발생하도록 하자」 · 「화면 기울었을 때 … 그냥 배지만 빌보드로
///    정면으로 보이도록 하면 돼. 큐브 돌려서 배지는 돌아가지 않는거지. 확대축소만 같은 비율로 반응하고」): 배지는 늘 화면과 나란히 — 옆 · 뒤로 돌아가도,
///    내려다봐도, 휴대폰을 옆으로 기울여도 화면에서 곧게 정면으로 보인다. 오브젝트(큐브 · 모델)는 그대로 둔다.
///    밑변 가운데를 축으로 돌아서 어떤 각도에서도 오브젝트 맨 위 가운데에 붙어 있다 (화면에서 그 점 바로 위).
///    자기 오브젝트에 묻히지 않게 오브젝트를 감싸는 공 앞으로 당기고 당긴 만큼 줄인다 — 카메라에서 보면 자리 · 크기가 똑같다
///    (큐브를 손으로 돌려 모서리가 솟거나 · 키워서 올려다보면 배지가 오브젝트 속에 묻혀 안 보였다).
///    (예전 12-05 저녁 ~ 12-08: 처음 보인 순간 나를 보는 쪽으로 세워 두고 100도 넘게 돌아가야 한 번 돌아섰다 — 옆에서 보면 비스듬히 보였다.
///     그 전: 귀퉁이를 화면에 비춰 가장 높은 곳에 · 화면과 나란히 — 휴대폰 각도에 따라 앞 윗변 · 뒤 윗변을 오가며 자리가 바뀌었다)
///  · 근처 장소 창(R0926NearModal)은 칸 카메라로 오브젝트를 따로 찍는다 — Pose 로 같은 자리 · 크기를 알려 주면 창이 그 그림 위에 같은 배지를 얹는다.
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
    private Vector3 localTop, localCenter;
    private float localSize, localRadius, sizeK, baseScale, pull = 1f;
    private bool measured;
    private float nextMeasure;
    private int stableMeasures;
    private string key;
    private Camera cam;
    private readonly System.Collections.Generic.List<CubeTouchRotator> spin = new System.Collections.Generic.List<CubeTouchRotator>();
    private readonly System.Collections.Generic.List<Quaternion> spinWas = new System.Collections.Generic.List<Quaternion>();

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
        var b = cfg.Make(t, CanvasHeight);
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
        Foot(out var foot, out float h, out _);
        // 빌보드 — 화면과 나란히 (캔버스 앞면이 화면 쪽 · 위쪽은 화면 위쪽)
        var rot = cam != null ? cam.transform.rotation : transform.rotation;
        var pos = foot + rot * Vector3.up * (h * 0.5f);   // 밑변 가운데를 축으로 — 어느 각도에서도 맨 위에 붙어 있다
        pull = 1f;
        if (cam != null)
        {
            // 자기 오브젝트에 가리지 않게 — 오브젝트 앞으로 당기고 당긴 만큼 줄인다 (카메라에서 보면 화면 자리 · 크기가 똑같다).
            // 큐브를 손으로 돌려 모서리가 솟거나 · 키워서 올려다볼 때 배지가 오브젝트 속에 묻혔다
            Vector3 eye = cam.transform.position, fwd = cam.transform.forward;
            float depth = Vector3.Dot(pos - eye, fwd);
            var ls = root.lossyScale;
            float front = Vector3.Dot(root.TransformPoint(localCenter) - eye, fwd) - localRadius * Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)) * 1.02f;
            if (depth > 1e-4f && front < depth) pull = Mathf.Clamp(Mathf.Max(front, cam.nearClipPlane * 1.5f) / depth, 0.02f, 1f);
            pos = eye + (pos - eye) * pull;
        }
        float s = baseScale * pull;
        if (Mathf.Abs(transform.localScale.x - s) > s * 1e-4f) transform.localScale = new Vector3(s, s, s);
        transform.rotation = rot;
        transform.position = pos;
    }

    /// <summary>오브젝트 앞으로 당긴 비율 (1 = 맨 위 그 자리) — 화면에서는 자리 · 크기가 같다</summary>
    public float Pull => pull;

    /// <summary>
    /// 배지 가운데(월드 · 세로로 선 때)와 1단계 높이(월드) — 오브젝트 맨 위 가운데에 밑변이 닿는 자리. 근처 장소 창이 칸 카메라 그림 위에 같은 자리 · 크기로 얹을 때 쓴다
    /// </summary>
    public bool Pose(out Vector3 center, out float baseHeight)
    {
        bool ok = Foot(out var foot, out float h, out baseHeight);
        center = ok ? foot + Vector3.up * (h * 0.5f) : foot;
        return ok;
    }

    // 배지 밑변 가운데(월드) · 배지 높이 · 1단계 높이 — 오브젝트 맨 위 가운데에서 1단계 높이의 6% 위
    private bool Foot(out Vector3 foot, out float h, out float baseHeight)
    {
        foot = root != null ? root.position : transform.position;
        h = 0f;
        baseHeight = 0f;
        if (!measured || root == null || badge == null) return false;
        float k = transform.parent != null ? transform.parent.lossyScale.y : 1f;
        baseHeight = CanvasHeight * baseScale * k;
        h = badge.Size.y * baseScale * k;
        foot = root.TransformPoint(localTop) + Vector3.up * (baseHeight * 0.06f);
        return true;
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
        // 손으로 돌린 큐브는 잠깐 제자리 모습으로 돌려 놓고 잰다 (그리기 전에 바로 되돌린다) — 돌려도 배지 자리 · 크기가 그대로
        root.GetComponentsInChildren(true, spin);
        spinWas.Clear();
        foreach (var s in spin) { spinWas.Add(s.transform.localRotation); s.transform.localRotation = s.RestLocalRotation; }
        try { MeasureNow(); }
        finally { for (int i = 0; i < spin.Count; i++) if (spin[i] != null) spin[i].transform.localRotation = spinWas[i]; }
    }

    private void MeasureNow()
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
        // 오브젝트를 감싸는 공 — 손으로 돌리는 부분은 제 축을 돌아도 이 안에 있다 (배지를 이 공 앞으로 당긴다)
        localCenter = (min + max) / 2f;
        float off = 0f;
        foreach (var s in spin) if (s != null) off = Mathf.Max(off, (toRoot.MultiplyPoint3x4(s.transform.position) - localCenter).magnitude);
        localRadius = size.magnitude / 2f + off * 2f;
        baseScale = sizeK * localSize / CanvasHeight;
        measured = true;
        // 모양이 자리 잡을 때까지 자주 (3D 모델은 늦게 받아진다) — 그 뒤엔 가끔
        nextMeasure = Time.unscaledTime + (stableMeasures >= 3 ? 3f : 0.5f);
    }
}
