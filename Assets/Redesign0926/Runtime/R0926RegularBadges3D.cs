using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// AR 에 떠 있는 장소 오브젝트마다 단골 배지를 붙이고 뗀다 (12-05 대표님 A안 — 단골이 있으면 오브젝트 위에 하트 + 수).
///  · 우팡 장소(DataManager · pl_) · 근처 가게(StoreManager · st_) · 관광공사 장소(TourAPIManager · tr_) — 단골 열쇠가 있는 것만.
///    지하철 · 기차역 · 터미널 · 사람 · 보물은 단골이 없다.
///  · interval 초마다 훑는다 — 떠 있는 오브젝트의 수를 R0926RegularCounts 에 청하고, 1명 이상이면 배지(R0926RegularBadge3D), 0이면 뗀다.
///  · 로그인 전이면 배지가 없다 (단골 수는 로그인한 회원만 받는다).
/// Redesign0926 적용이 Shop0926 에 붙이고 그림 · 글꼴을 잇는다 (ApplyRegularBadge).
/// </summary>
public class R0926RegularBadges3D : MonoBehaviour
{
    public static R0926RegularBadges3D I { get; private set; }

    [Tooltip("배지 1단계 높이 = 오브젝트 가로 × 이 값")] public float sizeK = 0.2f;
    [Tooltip("떠 있는 오브젝트를 훑는 간격 (초)")] public float interval = 0.25f;
    public Font font;
    [Tooltip("숫자 글꼴 (주아) — R0926RegularBadge.numFont")] public Font numFont;
    [Tooltip("R0926RegularBadge.numLiftK")] public float numLiftK = 0.025f;
    [Tooltip("R0926RegularBadge.numInkK")] public float numInkK = 0.065f;
    public Sprite pill, heart, glint, glow;
    [Tooltip("알약 테 선 (r0926_pill_ring) — 있으면 배지 안쪽이 투명 (12-05 저녁)")] public Sprite ring;

    private readonly Dictionary<GameObject, R0926RegularBadge3D> badges = new Dictionary<GameObject, R0926RegularBadge3D>();
    private readonly List<(string key, GameObject go)> scan = new List<(string, GameObject)>();
    private readonly HashSet<GameObject> seen = new HashSet<GameObject>();
    private readonly List<GameObject> gone = new List<GameObject>();
    private StoreManager stores;
    private float next, nextStoreLook;

    /// <summary>지금 붙어 있는 배지 (플레이 시험이 본다)</summary>
    public IReadOnlyDictionary<GameObject, R0926RegularBadge3D> Badges => badges;

    private void Awake() { if (I == null) I = this; }

    /// <summary>같은 그림 · 글꼴의 배지를 parent 아래에 만든다 (AR 오브젝트 위 · 근처 장소 창 그림 위)</summary>
    public R0926RegularBadge Make(Transform parent, float height)
    {
        var inner = new GameObject("Badge", typeof(RectTransform));
        inner.layer = parent.gameObject.layer;
        inner.SetActive(false);   // 그림 · 글꼴을 넣은 뒤에 켠다 — 켜지는 순간(Awake) 부품을 만든다
        inner.transform.SetParent(parent, false);
        var b = inner.AddComponent<R0926RegularBadge>();
        b.height = height;
        b.font = font; b.numFont = numFont; b.numLiftK = numLiftK; b.numInkK = numInkK; b.pill = pill; b.ring = ring; b.heart = heart; b.glint = glint; b.glow = glow;
        inner.SetActive(true);
        return b;
    }

    /// <summary>이 오브젝트에 붙은 배지 (없으면 null)</summary>
    public R0926RegularBadge3D Of(GameObject go) => go != null && badges.TryGetValue(go, out var b) && b != null ? b : null;
    private void OnDestroy() { if (I == this) I = null; }

    private void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + interval;
        Scan();
    }

    /// <summary>지금 곧바로 훑는다 (등록 · 해제 직후 — 기다리지 않고)</summary>
    public void Scan()
    {
        scan.Clear();
        if (R0926ShopApi.LoggedIn)
        {
            var dm = DataManager.Instance;
            if (dm != null) foreach (var kv in dm.GetSpawnedObjects()) scan.Add(("pl_" + kv.Key, kv.Value));
            var tm = TourAPIManager.Instance;
            if (tm != null) foreach (var kv in tm.GetSpawnedObjects()) if (!string.IsNullOrEmpty(kv.Key)) scan.Add(("tr_" + kv.Key, kv.Value));
            if (stores == null && Time.unscaledTime >= nextStoreLook)
            {
                nextStoreLook = Time.unscaledTime + 2f;
                stores = FindAnyObjectByType<StoreManager>(FindObjectsInactive.Include);
            }
            if (stores != null) foreach (var kv in stores.GetSpawnedObjects()) if (kv.Key != null && kv.Key.StartsWith("st_")) scan.Add((kv.Key, kv.Value));
        }

        seen.Clear();
        foreach (var (key, go) in scan)
        {
            if (go == null || !go.activeInHierarchy) continue;
            R0926RegularCounts.Want(key);
            int n = R0926RegularCounts.Get(key);
            badges.TryGetValue(go, out var b);
            if (n > 0)
            {
                if (b == null) { b = R0926RegularBadge3D.Attach(go, this); badges[go] = b; }
                b.Bind(key, n);
                seen.Add(go);
            }
        }
        // 떼기 — 0명이 됐거나 · 사라졌거나 · 풀로 돌아갔거나(배지가 스스로 없어졌다) · 로그아웃
        gone.Clear();
        foreach (var kv in badges) if (kv.Key == null || kv.Value == null || !seen.Contains(kv.Key)) gone.Add(kv.Key);
        foreach (var g in gone)
        {
            if (badges.TryGetValue(g, out var b) && b != null) Destroy(b.gameObject);
            badges.Remove(g);
        }
    }
}
