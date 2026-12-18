using System;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 릴레이 보물찾기 팀 지도 (2026-12-18 대표님 「팀원 위치공유는 지도에 팀원위치와 인증상태 대략거리 다 해얄 것 같아」).
/// 친구 지도와 같은 지도 타일(R0926MapTiles — 우팡 서버가 내주는 웹 메르카토르 타일)에 지점 핀 · 팀원 점을 얹는다.
///  · 지점: 번호 동그라미 — 통과(초록 ✓) · 열림(금빛) · 잠김(회색). 고리 순서의 잠긴 지점은 대략 원(정확한 자리를 모른다)
///  · 팀원: 이름 첫 글자 동그라미 + 이름 — 인증 상태 색(정답까지 초록 · AR 만 금빛 · 아직 흰색), 이동 중이면 흐리게
///  · 처음엔 지점 · 팀원이 다 들어오게 맞추고, 손가락으로 옮기기 · 두 손가락(편집기 휠)으로 확대. 「전체 보기」로 다시 맞춘다
/// </summary>
public class R0926RelayMap : MonoBehaviour, IDragHandler, IBeginDragHandler, IScrollHandler
{
    [Tooltip("지도 창 — 이 안에만 그린다 (RectMask2D)")]
    [SerializeField] private RectTransform view;
    [SerializeField] private R0926MapTiles tiles;
    [Tooltip("핀을 놓는 층 — 지도 창과 같은 크기 · 왼쪽 위 기준")]
    [SerializeField] private RectTransform pinLayer;
    [SerializeField] private GameObject pointPin;     // 본보기 — 동그라미(Image) · Num(Text) · Label(Text)
    [SerializeField] private GameObject memberPin;    // 본보기 — 동그라미(Image) · Initial(Text) · Label(Text)
    [SerializeField] private GameObject areaPin;      // 본보기 — 대략 원 (Image)
    [SerializeField] private Button fitButton;
    [SerializeField] private Text emptyText;
    [Header("색")]
    [SerializeField] private Color doneColor = new Color(0.36f, 0.80f, 0.55f, 1f);
    [SerializeField] private Color openColor = new Color(0.910f, 0.749f, 0.310f, 1f);
    [SerializeField] private Color lockedColor = new Color(0.55f, 0.58f, 0.62f, 1f);
    [SerializeField] private Color memberIdle = new Color(0.95f, 0.96f, 0.97f, 1f);
    [Tooltip("가장 멀리 · 가장 가까이 (웹 메르카토르 단계)")]
    [SerializeField] private Vector2 zoomRange = new Vector2(6f, 18.5f);

    private const double Tile = 256.0;
    private double zoom = 12;                 // 단계 (소수)
    private double cx, cy;                    // 가운데 — 단계 0 의 세계 좌표(0~256)
    private bool fitted;
    private readonly List<GameObject> pins = new List<GameObject>();
    private JSONNode points, members;
    private Canvas canvas;

    public bool HasData => points != null && points.Count > 0;

    private void Awake()
    {
        if (fitButton != null) fitButton.onClick.AddListener(() => { fitted = false; Redraw(); });
        if (pointPin != null) pointPin.SetActive(false);
        if (memberPin != null) memberPin.SetActive(false);
        if (areaPin != null) areaPin.SetActive(false);
    }

    private void OnEnable() => Redraw();

    /// <summary>새 팀 상태 — points: [{id,seq,name,lat,lon,state,approx,approx_m}] · members: [{name,lat?,lon?,check,moving,me}]</summary>
    public void SetData(JSONNode pts, JSONNode mem, bool refit = false)
    {
        points = pts;
        members = mem;
        if (refit) fitted = false;
        Redraw();
    }

    public void Clear()
    {
        points = members = null;
        fitted = false;
        Redraw();
    }

    // ── 좌표 ──
    private static double WX(double lon) => (lon + 180.0) / 360.0 * Tile;
    private static double WY(double lat)
    {
        double s = Math.Sin(Math.Max(-85.0, Math.Min(85.0, lat)) * Math.PI / 180.0);
        return (0.5 - Math.Log((1 + s) / (1 - s)) / (4 * Math.PI)) * Tile;
    }
    private double Scale => Math.Pow(2, zoom);
    private Vector2 Size => view != null ? view.rect.size : Vector2.zero;

    // 세계 좌표 → 지도 창 안(왼쪽 위 0,0 · 아래가 +)
    private Vector2 ToView(double lat, double lon)
    {
        var s = Size;
        return new Vector2((float)((WX(lon) - cx) * Scale + s.x / 2), (float)((WY(lat) - cy) * Scale + s.y / 2));
    }

    private void Fit()
    {
        var s = Size;
        if (points == null || points.Count == 0 || s.x < 10 || s.y < 10) return;
        double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
        void Add(double lat, double lon) { double x = WX(lon), y = WY(lat); x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
        foreach (var p in points.Children) Add(p["lat"].AsDouble, p["lon"].AsDouble);
        if (members != null) foreach (var m in members.Children) if (m.HasKey("lat")) Add(m["lat"].AsDouble, m["lon"].AsDouble);
        cx = (x0 + x1) / 2; cy = (y0 + y1) / 2;
        double w = Math.Max(x1 - x0, 1e-6), h = Math.Max(y1 - y0, 1e-6);
        double pad = 0.78;   // 가장자리 핀 이름이 잘리지 않게
        zoom = Math.Log(Math.Min(s.x * pad / w, s.y * pad / h), 2);
        zoom = Math.Max(zoomRange.x, Math.Min(zoomRange.y - 2, zoom));
        fitted = true;
    }

    private void Redraw()
    {
        if (view == null) return;
        if (canvas == null) canvas = GetComponentInParent<Canvas>();
        foreach (var g in pins) if (g != null) Destroy(g);
        pins.Clear();
        bool any = points != null && points.Count > 0;
        if (emptyText != null) emptyText.gameObject.SetActive(!any);
        if (!any) return;
        if (!fitted) Fit();
        var s = Size;
        double W = Tile * Scale;   // 세계 전체 폭 (지도 창 단위)
        if (tiles != null && tiles.isActiveAndEnabled)
        {
            double a = R0926FriendsMap.WebToNormY(0), b = R0926FriendsMap.WebToNormY(1) - a;
            double mapH = W / b;
            double ox = s.x / 2 - cx * Scale, baseY = s.y / 2 - cy * Scale;
            tiles.UpdateView(ox, baseY - mapH * a, W, mapH, s, canvas != null ? canvas.rootCanvas.scaleFactor : 1f);
        }
        // 대략 원 → 지점 → 팀원 순 (팀원이 맨 위)
        foreach (var p in points.Children)
        {
            if (!p["approx"].AsBool || areaPin == null) continue;
            var pos = ToView(p["lat"].AsDouble, p["lon"].AsDouble);
            double mPerUnit = 156543.03392 * Math.Cos(p["lat"].AsDouble * Math.PI / 180) / (Scale * (256.0 / Tile));
            float r = (float)(p["approx_m"].AsDouble / Math.Max(1e-6, mPerUnit));
            var g = Place(areaPin, pos);
            ((RectTransform)g.transform).sizeDelta = Vector2.one * Mathf.Clamp(r * 2f, 40f, 900f);
        }
        foreach (var p in points.Children)
        {
            var g = Place(pointPin, ToView(p["lat"].AsDouble, p["lon"].AsDouble));
            string st = p["state"];
            var img = g.GetComponent<Image>();
            if (img != null) img.color = st == "done" ? doneColor : st == "open" ? openColor : lockedColor;
            var num = g.transform.Find("Num")?.GetComponent<Text>();
            if (num != null) num.text = st == "done" ? "✓" : p["seq"].AsInt.ToString();
            var label = g.transform.Find("Label")?.GetComponent<Text>();
            if (label != null) label.text = p["name"];
        }
        if (members != null)
            foreach (var m in members.Children)
            {
                if (!m.HasKey("lat") || memberPin == null) continue;
                var g = Place(memberPin, ToView(m["lat"].AsDouble, m["lon"].AsDouble));
                string chk = m["check"];
                var img = g.GetComponent<Image>();
                var c = chk == "solved" ? doneColor : chk == "ar" ? openColor : memberIdle;
                if (m["moving"].AsBool) c.a = 0.55f;
                if (img != null) img.color = c;
                string name = m["name"];
                var ini = g.transform.Find("Initial")?.GetComponent<Text>();
                if (ini != null) ini.text = string.IsNullOrEmpty(name) ? "?" : name.Substring(0, 1);
                var label = g.transform.Find("Label")?.GetComponent<Text>();
                if (label != null) label.text = m["me"].AsBool ? "나" : name;
                g.transform.SetAsLastSibling();
            }
    }

    private GameObject Place(GameObject tpl, Vector2 pos)
    {
        var g = Instantiate(tpl, pinLayer);
        g.SetActive(true);
        var rt = (RectTransform)g.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(pos.x, -pos.y);
        pins.Add(g);
        return g;
    }

    // ── 손가락 ──
    public void OnBeginDrag(PointerEventData e) { }

    public void OnDrag(PointerEventData e)
    {
        if (!HasData) return;
        if (TwoFingers(out _, out _)) return;   // 두 손가락 — Update 가 확대
        float k = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
        cx -= e.delta.x / k / Scale;
        cy += e.delta.y / k / Scale;
        Redraw();
    }

    private float lastPinch = -1f;

    private static bool TwoFingers(out Vector2 a, out Vector2 b)
    {
        a = b = Vector2.zero;
        var ts = UnityEngine.InputSystem.Touchscreen.current;
        if (ts == null) return false;
        int n = 0;
        foreach (var t in ts.touches)
        {
            if (!t.isInProgress) continue;
            if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue();
            n++;
        }
        return n >= 2;
    }

    private void Update()
    {
        if (!HasData || !TwoFingers(out var a, out var b)) { lastPinch = -1f; return; }
        float d = (a - b).magnitude;
        if (lastPinch > 0f && d > 1f && Mathf.Abs(d - lastPinch) > 0.5f) Zoom(Math.Log(d / lastPinch, 2));
        lastPinch = d;
    }

    public void OnScroll(PointerEventData e) => Zoom(e.scrollDelta.y > 0 ? 0.5 : -0.5);

    private void Zoom(double by)
    {
        zoom = Math.Max(zoomRange.x, Math.Min(zoomRange.y, zoom + by));
        Redraw();
    }

#if UNITY_EDITOR
    public int EditorPins => pins.Count;
    public double EditorZoom => zoom;
    public void EditorFocus(double lat, double lon, double z) { cx = WX(lon); cy = WY(lat); zoom = Math.Max(zoomRange.x, Math.Min(zoomRange.y, z)); fitted = true; Redraw(); }
#endif
}
