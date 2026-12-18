using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.InputSystem;
#if !UNITY_EDITOR
using Google.XR.ARCoreExtensions;
using UnityEngine.XR.ARSubsystems;
#endif

/// <summary>
/// 릴레이 보물찾기 AR 보물 (2026-12-18) — 팀이 진행 중일 때 열린 지점의 '보이는 거리' 안에 들어오면 그 자리에 보물상자를 띄운다.
/// 두 번 톡톡 누르면 R0926Relay 가 서버에 인증(/ar)하고 그 지점 문제를 띄운다 — 팀원 모두가 각자 열어야 지점 통과.
/// 상자는 보물찾기와 같은 프리팹(HuntTreasure0926) · 같은 목록(R0926HuntTreasure.SpawnedObjects, 키 relay_지점번호)에 넣어
/// 줌 · 백그라운드 복귀 · fallback · 하늘 날씨 가림 · 앵커 다시 붙이기를 보물찾기 보물과 똑같이 받는다 (docs/claude/ar-object-spawn.md).
/// 이동 중(시속 10km 넘게) · 플레이 시간 밖이면 누르기를 받지 않고 알린다(게임 화면 잠금과 같은 기준).
/// </summary>
public class R0926RelayTreasure : MonoBehaviour
{
    [SerializeField] private GameObject treasurePrefab;   // HuntTreasure0926

    private const float BelowEye = 0.6f;
    private const float DoubleTap = 0.45f;
    private static readonly Color Gold = new Color(0.910f, 0.749f, 0.310f, 1f);

    private class Spot { public int id; public string name; public double lat, lon; public GameObject obj; }
    private readonly Dictionary<int, Spot> spots = new Dictionary<int, Spot>();
    private int pressed, tapId;
    private float tapAt;
    private Vector2 pressAt;
    private float nextRetry;
    private static R0926RelayTreasure instance;
#if !UNITY_EDITOR
    private static AREarthManager earth;
#endif

    public static R0926RelayTreasure I => instance;

    private void Awake() => instance = this;
    private void OnDestroy() { if (instance == this) instance = null; }

    /// <summary>R0926Relay 가 팀 상태를 받을 때마다 — 열린 지점 중 보이는 거리 안이고 아직 내가 열지 않은 곳에만 상자</summary>
    public void Sync(JSONNode team, double lat, double lon, bool haveFix, float visibleM)
    {
        var want = new HashSet<int>();
        if (team != null && team["status"] == "playing" && haveFix)
            foreach (var p in team["points"].Children)
            {
                if (p["state"] != "open" || p["approx"].AsBool || p["my_ar"].AsBool) continue;
                double d = GeoDist(lat, lon, p["lat"].AsDouble, p["lon"].AsDouble);
                int id = p["id"].AsInt;
                bool near = d <= visibleM + (spots.ContainsKey(id) ? 8f : 0f);   // 경계에서 깜빡이지 않게 나갈 땐 조금 더
                if (!near) continue;
                want.Add(id);
                if (!spots.TryGetValue(id, out var s)) spots[id] = s = new Spot { id = id };
                s.name = p["name"]; s.lat = p["lat"].AsDouble; s.lon = p["lon"].AsDouble;
            }
        var gone = new List<int>();
        foreach (var k in spots.Keys) if (!want.Contains(k)) gone.Add(k);
        foreach (var k in gone) { Despawn(spots[k], false); spots.Remove(k); }
    }

    public void ClearAll()
    {
        foreach (var s in spots.Values) Despawn(s, false);
        spots.Clear();
    }

    /// <summary>인증이 됐다 — 그 상자는 열리며 사라진다</summary>
    public void Opened(int id)
    {
        if (spots.TryGetValue(id, out var s)) { Despawn(s, true); spots.Remove(id); }
    }

    public bool Showing(int id) => spots.TryGetValue(id, out var s) && s.obj != null;

    private void Update()
    {
        R0926RelaySession.Tick(this);   // 팀 상태 받기 — 추가 창이 닫혀 있어도 (AR 화면에서 게임이 이어진다)
        if (spots.Count == 0) return;
        foreach (var s in spots.Values) if (s.obj == null) Spawn(s);
        if (Time.unscaledTime >= nextRetry) { nextRetry = Time.unscaledTime + 2f; R0926HuntTreasure.RetryFailedAnchors(); }
        Pointer();
        if (tapId != 0 && Time.unscaledTime - tapAt > DoubleTap) tapId = 0;
    }

    private void Spawn(Spot s)
    {
        if (treasurePrefab == null || !Altitude(out double alt)) return;
        var go = Instantiate(treasurePrefab);
        go.name = "RelayTreasure_" + s.id;
        go.transform.localScale = Vector3.one;
        ARObjectZoomController.Fit(go);
        var target = go.GetComponentInChildren<Target>(true);
        if (target != null)
        {
            target.PlaceName = s.name;
            target.placeId = "relay_" + s.id;
            target.gpsLatitude = (float)s.lat;
            target.gpsLongitude = (float)s.lon;
            target.TargetColor = Gold;
            target.Sparkle = true;
            int id = s.id;
            target.OnIndicatorTapped = () => Tap(id);
        }
        var anchor = go.GetComponent<CustomARGeospatialCreatorAnchor>();
        if (anchor != null) anchor.SetCoordinatesAndCreateAnchor(s.lat, s.lon, alt);
        s.obj = go;
        R0926HuntTreasure.SpawnedObjects["relay_" + s.id] = go;
    }

    private static void Despawn(Spot s, bool open)
    {
        R0926HuntTreasure.SpawnedObjects.Remove("relay_" + s.id);
        var go = s.obj;
        s.obj = null;
        if (go == null) return;
        var a = go.GetComponent<CustomARGeospatialCreatorAnchor>();
        if (a != null) a.ReleaseAnchor();
        var chest = open && go.activeInHierarchy ? go.GetComponentInChildren<R0926HuntChest>() : null;
        if (chest != null) chest.Open();
        else Destroy(go);
    }

    private static bool Altitude(out double alt)
    {
#if UNITY_EDITOR
        var cam = Camera.main;
        alt = (cam != null ? cam.transform.position.y : 0f) - BelowEye;
        return true;
#else
        alt = 0;
        if (earth == null) earth = FindFirstObjectByType<AREarthManager>();
        if (earth == null || earth.EarthTrackingState != TrackingState.Tracking) return false;
        alt = earth.CameraGeospatialPose.Altitude - BelowEye;
        return true;
#endif
    }

    // ── 누르기 (보물찾기 보물과 같은 두 번 톡톡) ──
    private void Pointer()
    {
#if UNITY_EDITOR
        var m = Mouse.current;
        if (m == null) return;
        if (m.leftButton.wasPressedThisFrame) { var mp = m.position.ReadValue(); Press(mp, !WorldTouch.Free(mp)); }
        else if (m.leftButton.wasReleasedThisFrame) Release(m.position.ReadValue());
#else
        var ts = Touchscreen.current;
        if (ts == null) return;
        int down = 0;
        foreach (var tc in ts.touches) if (tc.isInProgress) down++;
        if (down > 1) { pressed = 0; return; }
        var p = ts.primaryTouch;
        if (p.press.wasPressedThisFrame) { var pp = p.position.ReadValue(); Press(pp, !WorldTouch.Free(pp)); }
        else if (p.press.wasReleasedThisFrame) Release(p.position.ReadValue());
#endif
    }

    private void Press(Vector2 pos, bool overUI)
    {
        pressed = 0;
        if (overUI || R0926GuideOverlay.BlocksWorld) return;
        var cam = Camera.main;
        if (cam == null || !Physics.Raycast(cam.ScreenPointToRay(pos), out var hit, 500f)) return;
        foreach (var s in spots.Values)
            if (s.obj != null && hit.transform.IsChildOf(s.obj.transform)) { pressed = s.id; pressAt = pos; return; }
    }

    private void Release(Vector2 pos)
    {
        int id = pressed;
        pressed = 0;
        float slop = Screen.dpi > 0f ? Screen.dpi * 0.15f : 40f;
        if (id != 0 && (pos - pressAt).sqrMagnitude <= slop * slop) Tap(id);
    }

    private void Tap(int id)
    {
        if (!spots.TryGetValue(id, out var s) || s.obj == null) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        s.obj.GetComponentInChildren<R0926HuntChest>()?.Nudge();
        float now = Time.unscaledTime;
        if (tapId == id && now - tapAt <= DoubleTap)
        {
            tapId = 0;
            R0926RelayQuiz.I?.ArTapped(id);
            return;
        }
        tapId = id;
        tapAt = now;
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 손가락 대신 그 상자를 두 번 누른다</summary>
    public void EditorDoubleTap(int id) { Tap(id); Tap(id); }
    public GameObject EditorObject(int id) => spots.TryGetValue(id, out var s) ? s.obj : null;
#endif

    private static double GeoDist(double lat1, double lon1, double lat2, double lon2)
    {
        const double r = 6371000.0;
        double p1 = lat1 * Mathf.Deg2Rad, p2 = lat2 * Mathf.Deg2Rad;
        double dp = p2 - p1, dl = (lon2 - lon1) * Mathf.Deg2Rad;
        double a = System.Math.Sin(dp / 2) * System.Math.Sin(dp / 2) + System.Math.Cos(p1) * System.Math.Cos(p2) * System.Math.Sin(dl / 2) * System.Math.Sin(dl / 2);
        return 2 * r * System.Math.Asin(System.Math.Min(1.0, System.Math.Sqrt(a)));
    }
}
