using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 지도 위 길안내 (12-04 대표님 「어 좋은데? 다 해」 — 지도 개선 제안 5 · 1단계) — 내 위치에서 목적지까지 분홍 점선 + 「320m · 걸어서 5분」.
///  · 목적지: 길안내 중인 곳(R0926GuideArrow — 목록 · 정보 창 · 지도 핀 어디서 시작했든) · 안내 중이 아니면 꾹 눌러 꽂은 핀
///  · 거리는 곧은 거리(경로 서비스 없이 · 추가 비용 없음), 걸어서 걸리는 시간은 4.3km/h. 30km 넘으면 거리만
///  · 안내 중인 곳에 꽂은 핀이 없으면 그 자리에 분홍 과녁 점(routeEnd)
///  · 화면 밖으로 나간 선은 지도 창 안쪽만 그리고(모서리에 조금만 걸치면 없음), 알약은 보이는 선 가운데의 옆(점선을 덮지 않게 · 지도 창 안 · 칩 줄 아래)
/// 지도를 움직일 때는 Layout 이, 내 위치 · 안내가 바뀔 때는 Update 가 점선만 다시 놓는다.
/// </summary>
public partial class R0926FriendsMap
{
    [Header("지도 위 길안내 — 점선 · 거리 (12-04 지도 개선 5)")]
    [SerializeField] private R0926RouteLine routeLine;
    [SerializeField] private RectTransform routeLabel;
    [SerializeField] private Text routeText;
    [Tooltip("길안내 중인 곳 — 꽂은 핀이 없는 목적지에만 (분홍 과녁 점)")]
    [SerializeField] private RectTransform routeEnd;

    private const double WalkMetersPerMinute = 4300.0 / 60.0;   // 걸음 4.3km/h
    private const double WalkLabelMaxMeters = 30000;             // 30km 넘으면 거리만 — 「걸어서 몇 시간」은 뜻이 없다
    private const float RouteMeInset = 34f, RouteEndInset = 26f, RouteDropInset = 6f, RouteMinScreen = 120f, RouteEdge = 24f, RouteLabelMargin = 16f, RouteLabelGap = 14f, RouteMinVisible = 80f;

    private bool routeOn, routeGuiding;
    private double routeLat, routeLon;
    private Vector2 routeMe;
    private string routeShown;

    // 목적지 — 길안내 중인 곳이 먼저, 아니면 꽂은 핀
    private bool RouteTarget(out double lat, out double lon, out bool guiding)
    {
        if (R0926GuideArrow.Current(out float gl, out float gn)) { lat = gl; lon = gn; guiding = true; return true; }
        guiding = false;
        lat = dropLat; lon = dropLon;
        return hasDrop;
    }

    // 매 프레임 — 내 위치(약 1m)나 목적지 · 안내가 바뀌었을 때만 점선을 다시 놓는다
    private void RouteUpdate()
    {
        if (routeLine == null || viewport == null) return;
        bool has = RouteTarget(out double lat, out double lon, out bool g);
        Vector2 me = MyLatLon();
        bool on = has && me != Vector2.zero;
        if (on == routeOn && (!on || lat == routeLat && lon == routeLon && g == routeGuiding && (me - routeMe).sqrMagnitude < 1e-10f)) return;
        LayoutRoute(viewport.rect.size);
    }

    private void LayoutRoute(Vector2 v)
    {
        if (routeLine == null) return;
        bool has = RouteTarget(out double lat, out double lon, out bool guiding);
        Vector2 me = MyLatLon();
        routeOn = has && me != Vector2.zero;
        routeLat = lat; routeLon = lon; routeGuiding = guiding; routeMe = me;

        bool atDrop = hasDrop && Math.Abs(dropLat - lat) < 1e-6 && Math.Abs(dropLon - lon) < 1e-6;   // 꽂은 핀으로 안내 중 — 핀이 이미 그 자리를 보여 준다
        bool endOn = false, lineOn = false;
        Vector2 labelAt = default, labelDir = Vector2.right, endAt = default;
        if (routeOn)
        {
            D2 m = MapSize;
            D2 na = NormD(me.x, me.y), nb = NormD(lat, lon);
            D2 a = SpinD(new D2(origin.x + na.x * m.x, origin.y + na.y * m.y)), b = SpinD(new D2(origin.x + nb.x * m.x, origin.y + nb.y * m.y));   // 돌린 지도면 돌린 자리
            endOn = guiding && !atDrop && routeEnd != null && b.x > -60 && b.y > -60 && b.x < v.x + 60 && b.y < v.y + 60;
            if (endOn) { endAt = new Vector2((float)b.x, (float)b.y); Place(routeEnd, endAt); }

            double dx = b.x - a.x, dy = b.y - a.y, len = Math.Sqrt(dx * dx + dy * dy);
            double endInset = guiding && !atDrop ? RouteEndInset : RouteDropInset;   // 과녁 점 둘레 · 꽂은 핀은 끝이 그 자리
            if (len >= Math.Max(RouteMinScreen, RouteMeInset + endInset + 10))   // 화면에서 너무 가까우면(멀리서 본 지도 · 거의 도착) 선 없이
            {
                double ux = dx / len, uy = dy / len;
                a = new D2(a.x + ux * RouteMeInset, a.y + uy * RouteMeInset);
                b = new D2(b.x - ux * endInset, b.y - uy * endInset);
                double sx = b.x - a.x, sy = b.y - a.y, t0 = 0, t1 = 1;
                if (ClipEdge(-sx, a.x + RouteEdge, ref t0, ref t1) && ClipEdge(sx, v.x + RouteEdge - a.x, ref t0, ref t1)
                    && ClipEdge(-sy, a.y + RouteEdge, ref t0, ref t1) && ClipEdge(sy, v.y + RouteEdge - a.y, ref t0, ref t1) && t1 > t0)
                {
                    double segLen = Math.Sqrt(sx * sx + sy * sy);
                    float step = routeLine.Spacing;
                    double skipped = t0 * segLen;
                    float firstDot = (float)((step - skipped % step) % step);
                    var from = new Vector2((float)(a.x + sx * t0), (float)(a.y + sy * t0));
                    var to = new Vector2((float)(a.x + sx * t1), (float)(a.y + sy * t1));
                    if ((t1 - t0) * segLen >= RouteMinVisible)   // 화면 모서리에 조금만 걸친 선은 그리지 않는다 (나도 목적지도 화면 밖)
                    {
                        routeLine.Set(from, to, firstDot);
                        lineOn = true;
                        labelAt = (from + to) * 0.5f;
                        labelDir = new Vector2((float)ux, (float)uy);
                    }
                }
            }
        }
        if (!lineOn) routeLine.Clear();
        if (routeEnd != null && routeEnd.gameObject.activeSelf != endOn) routeEnd.gameObject.SetActive(endOn);

        if (routeLabel == null) return;
        bool labelOn = lineOn && routeText != null;
        if (routeLabel.gameObject.activeSelf != labelOn) routeLabel.gameObject.SetActive(labelOn);
        if (!labelOn) return;
        string text = RouteText(KmTo(me, lat, lon) * 1000.0);
        if (text != routeShown)
        {
            routeShown = text;
            routeText.text = text;
            LayoutRebuilder.ForceRebuildLayoutImmediate(routeLabel);
        }
        // 선 옆으로 비켜 (알약이 점선을 덮지 않게) — 양쪽 중 지도 창 안에 더 잘 드는 쪽. 지도 창 안 · 위는 칩 줄 · 친구 수 칩 아래부터
        Vector2 s = routeLabel.rect.size;
        float top = RouteLabelMargin;
        if (placeChipRail != null && placeChipRail.gameObject.activeInHierarchy) top = -placeChipRail.anchoredPosition.y + placeChipRail.rect.height + RouteLabelMargin;
        var nrm = new Vector2(-labelDir.y, labelDir.x);
        float ext = Mathf.Abs(nrm.x) * s.x / 2f + Mathf.Abs(nrm.y) * s.y / 2f + RouteLabelGap;
        // 내 위치 점 · 꽂은 핀(끝이 그 자리 · 몸은 위로) · 과녁 점과 겹치는 자리는 피한다 — 선 양옆 × 선을 따라 조금씩 비켜 본 자리 중 가장 나은 곳
        Vector2 meAt = ToView(NormD(me.x, me.y));
        Rect meBox = new Rect(meAt.x - 34f, meAt.y - 34f, 68f, 68f);
        Rect pinBox = hasDrop ? PinBox(ToView(NormD(dropLat, dropLon))) : default;
        Rect endBox = endOn ? new Rect(endAt.x - 32f, endAt.y - 32f, 64f, 64f) : default;
        Vector2 best = labelAt;
        float bestScore = float.MaxValue;
        for (int side = 0; side < 2; side++)
            for (int k = 0; k < LabelShifts.Length; k++)
            {
                float shift = LabelShifts[k] * s.x;
                Vector2 want = labelAt + nrm * (side == 0 ? ext : -ext) + labelDir * shift;
                Vector2 at = ClampLabel(want, s, top, v);
                float score = (at - want).sqrMagnitude + 40f * (Overlap(at, s, meBox) + Overlap(at, s, pinBox) + Overlap(at, s, endBox)) + shift * shift * 0.5f + (side == 0 ? 0f : 0.5f);   // 같으면 가운데 · 첫 쪽
                if (score < bestScore) { bestScore = score; best = at; }
            }
        Place(routeLabel, best);
    }

    private static readonly float[] LabelShifts = { 0f, 0.25f, -0.25f, 0.45f, -0.45f };   // 알약 폭의 몇 배만큼 선을 따라

    private Rect PinBox(Vector2 tip) => dropPin != null ? new Rect(tip.x - dropPin.rect.width / 2f, tip.y - dropPin.rect.height, dropPin.rect.width, dropPin.rect.height) : default;

    // 알약(가운데 c · 크기 s)과 상자가 겹치는 넓이
    private static float Overlap(Vector2 c, Vector2 s, Rect box)
    {
        if (box.width <= 0f) return 0f;
        float w = Mathf.Min(c.x + s.x / 2f, box.xMax) - Mathf.Max(c.x - s.x / 2f, box.xMin);
        float h = Mathf.Min(c.y + s.y / 2f, box.yMax) - Mathf.Max(c.y - s.y / 2f, box.yMin);
        return w > 0f && h > 0f ? w * h : 0f;
    }

    private static Vector2 ClampLabel(Vector2 p, Vector2 s, float top, Vector2 v) => new Vector2(
        Mathf.Clamp(p.x, RouteLabelMargin + s.x / 2f, Mathf.Max(RouteLabelMargin + s.x / 2f, v.x - RouteLabelMargin - s.x / 2f)),
        Mathf.Clamp(p.y, top + s.y / 2f, Mathf.Max(top + s.y / 2f, v.y - RouteLabelMargin - s.y / 2f)));

    // 선분 자르기 한 변 (Liang–Barsky) — 지도 창 둘레 RouteEdge 밖은 그리지 않는다
    private static bool ClipEdge(double p, double q, ref double t0, ref double t1)
    {
        if (Math.Abs(p) < 1e-12) return q >= 0;
        double r = q / p;
        if (p < 0) { if (r > t1) return false; if (r > t0) t0 = r; }
        else { if (r < t0) return false; if (r < t1) t1 = r; }
        return true;
    }

    /// <summary>「320m · 걸어서 5분」 · 「1.2km · 걸어서 17분」 · 「2시간 5분」 · 30km 넘으면 거리만 (12-04 · 12-06 기기 언어로)</summary>
    public static string RouteText(double meters)
    {
        long r10 = (long)Math.Round(meters / 10.0) * 10;
        string d = r10 < 1000 ? Math.Max(10, r10) + "m"
                 : meters < 10000 ? (meters / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "km"
                 : Math.Round(meters / 1000.0).ToString("N0", CultureInfo.InvariantCulture) + "km";
        if (meters > WalkLabelMaxMeters) return d;
        int min = Math.Max(1, (int)Math.Ceiling(meters / WalkMetersPerMinute));
        string w = min < 60 ? string.Format(L("{0}분", "{0} min", "{0}分", "{0}分钟", "{0} min"), min)
                 : min % 60 > 0 ? string.Format(L("{0}시간 {1}분", "{0} h {1} min", "{0}時間{1}分", "{0}小时{1}分钟", "{0} h {1} min"), min / 60, min % 60)
                 : string.Format(L("{0}시간", "{0} h", "{0}時間", "{0}小时", "{0} h"), min / 60);
        return string.Format(L("{0} · 걸어서 {1}", "{0} · {1} walk", "{0} · 徒歩{1}", "{0} · 步行{1}", "{0} · {1} a pie"), d, w);
    }

#if UNITY_EDITOR
    public bool EditorRouteLine => routeLine != null && routeLine.EditorHas;
    public Vector2 EditorRouteFrom => routeLine != null ? routeLine.EditorFrom : default;
    public Vector2 EditorRouteTo => routeLine != null ? routeLine.EditorTo : default;
    public string EditorRouteText => routeLabel != null && routeLabel.gameObject.activeSelf && routeText != null ? routeText.text : null;
    public Rect EditorRouteLabel => routeLabel != null ? new Rect(routeLabel.anchoredPosition.x - routeLabel.rect.width / 2f, -routeLabel.anchoredPosition.y - routeLabel.rect.height / 2f, routeLabel.rect.width, routeLabel.rect.height) : default;
    public bool EditorRouteEnd => routeEnd != null && routeEnd.gameObject.activeSelf;
    public Vector2 EditorViewPoint(double lat, double lon) => ToView(NormD(lat, lon));
    /// <summary>플레이 시험 — 내 위치를 그 자리로 (0,0 이면 원래대로)</summary>
    public void EditorSetMe(float lat, float lon) { previewMe = new Vector2(lat, lon); if (viewport != null) Layout(); }
    /// <summary>플레이 시험 — 그 자리에 핀을 꽂는다 (검색한 장소처럼 이름과 함께 — 주소를 묻지 않게)</summary>
    public void EditorDrop(double lat, double lon) => SetDrop(lat, lon, "시험 핀");
    public bool EditorHasDrop => hasDrop;
    public Rect EditorPinBox => hasDrop ? PinBox(ToView(NormD(dropLat, dropLon))) : default;
#endif
}
