using UnityEngine;

/// <summary>
/// AR 오브젝트 위 단골 배지 한 개 — 화면에 보이는 오브젝트 윗변 가운데에 걸쳐 선다 (12-05 대표님 「인디케이터는 기존 그대로 발생하고, 오브젝트 위에 해당
/// 단골가게가 발생 … 오브젝트를 확대하거나 축소하면 해당 단골가게 배지도 같이 줄거나 확대되도록 하는건가? 그렇게 해야해」).
///  · 오브젝트 맨 위(뿌리)의 자식 — 핀치 줌은 뿌리 크기를 바꾸므로(ARObjectZoomController.Fit) 배지도 같은 배율로 커지고 작아진다.
///    멀어지면 오브젝트와 똑같이 작아진다 (월드 캔버스).
///  · 크기는 오브젝트 가로의 sizeK 배 (1단계 높이) — 오브젝트 모양(사진 상자 · 3D 모델)은 실행 중 다시 잰다 (모델은 늦게 받아진다).
///  · 자리 — 12-05 저녁 대표님 「카메라 앵글 따라 발생하면 안되고 그냥 오브젝트 위에 고정적으로 … 오브젝트를 돌려도(기본프리팹 돌아가는 구조) 얘는 그대로」:
///    오브젝트 맨 위 가운데에 배지 밑변이 닿게 선다. 모양은 손으로 돌리기 전(CubeTouchRotator.RestLocalRotation) 모습으로 재서, 큐브를 돌려도 자리 · 크기가 그대로다.
///    방향은 처음 보인 순간 나를 바라보는 쪽(세로로 곧게)으로 정해 두고 휴대폰을 기울이거나 옮겨도 따라 돌지 않는다.
///    뒤로 돌아가 거꾸로 보이게 되면(100도 넘게) 그때만 반대쪽으로 한 번 돌아선다 — 글자가 뒤집혀 보이지 않게.
///    (예전: 귀퉁이를 화면에 비춰 가장 높은 곳에 · 화면과 나란히 — 휴대폰 각도에 따라 앞 윗변 · 뒤 윗변을 오가고 같이 기울었다)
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
    private Vector3 localTop;
    private float localSize, sizeK, baseScale;
    private bool measured;
    private float nextMeasure;
    private int stableMeasures;
    private string key;
    private Camera cam;
    private float yaw;
    private bool faced;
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
        if (Mathf.Abs(transform.localScale.x - baseScale) > baseScale * 1e-4f) transform.localScale = new Vector3(baseScale, baseScale, baseScale);
        Pose(out var center, out _);
        transform.position = center;
        if (cam != null)
        {
            Vector3 to = center - cam.transform.position;
            to.y = 0f;
            if (to.sqrMagnitude > 1e-6f)
            {
                float look = Quaternion.LookRotation(to).eulerAngles.y;
                if (!faced) { yaw = look; faced = true; }
                else if (Mathf.Abs(Mathf.DeltaAngle(yaw, look)) > 100f) yaw = Mathf.Repeat(yaw + 180f, 360f);   // 뒤로 돌아갔다 — 반대쪽으로 한 번
            }
        }
        transform.rotation = Quaternion.Euler(0f, yaw, 0f);
    }

    /// <summary>
    /// 배지 가운데(월드)와 1단계 높이(월드) — 오브젝트 맨 위 가운데에 밑변이 닿는 자리. 근처 장소 창이 칸 카메라 그림 위에 같은 자리 · 크기로 얹을 때도 쓴다
    /// </summary>
    public bool Pose(out Vector3 center, out float baseHeight)
    {
        center = root != null ? root.position : transform.position;
        baseHeight = 0f;
        if (!measured || root == null || badge == null) return false;
        float k = transform.parent != null ? transform.parent.lossyScale.y : 1f;
        baseHeight = CanvasHeight * baseScale * k;
        float h = badge.Size.y * baseScale * k;
        center = root.TransformPoint(localTop) + Vector3.up * (h * 0.5f + baseHeight * 0.06f);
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
        baseScale = sizeK * localSize / CanvasHeight;
        measured = true;
        // 모양이 자리 잡을 때까지 자주 (3D 모델은 늦게 받아진다) — 그 뒤엔 가끔
        nextMeasure = Time.unscaledTime + (stableMeasures >= 3 ? 3f : 0.5f);
    }
}
