using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 그림(Image) 위 비스듬한 색 넘김 — 단골 배지 바탕(시안 CSS linear-gradient(135deg, …))을 그대로 옮긴다.
/// 꼭짓점 색에 곱한다 (그림 색 · 투명도는 그대로). 셋째 색(mid)을 켜면 at 자리에서 한 번 꺾는다 (100명~ 금색: 밝은 금 → 금 → 진한 금).
/// </summary>
[RequireComponent(typeof(Graphic))]
public class R0926BadgeGradient : BaseMeshEffect
{
    public Color from = Color.white, to = Color.white, mid = Color.white;
    public bool useMid;
    [Range(0f, 1f)] public float at = 0.45f;
    [Tooltip("넘어가는 방향 (도) — 135 = 왼쪽 위 → 오른쪽 아래")] public float angle = 135f;

    public void Set(Color a, Color b) { from = a; to = b; useMid = false; Dirty(); }
    public void Set(Color a, Color m, Color b, float t) { from = a; mid = m; to = b; at = t; useMid = true; Dirty(); }

    private void Dirty() { if (graphic != null) graphic.SetVerticesDirty(); }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || vh.currentVertCount == 0) return;
        var r = graphic.rectTransform.rect;
        if (r.width <= 0f || r.height <= 0f) return;
        // CSS 각도: 0 = 아래→위, 90 = 왼→오, 135 = 왼쪽 위 → 오른쪽 아래 (UI 좌표는 위가 +y)
        float rad = angle * Mathf.Deg2Rad;
        var dir = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
        // 사각형 네 귀퉁이를 그 방향에 대 본 길이 — 0..1 로 맞춘다 (CSS 처럼 귀퉁이에서 귀퉁이까지)
        float half = Mathf.Abs(dir.x) * r.width / 2f + Mathf.Abs(dir.y) * r.height / 2f;
        var v = new UIVertex();
        for (int i = 0; i < vh.currentVertCount; i++)
        {
            vh.PopulateUIVertex(ref v, i);
            var p = (Vector2)v.position - r.center;
            float t = half > 0f ? Mathf.Clamp01(0.5f + Vector2.Dot(p, dir) / (2f * half)) : 0.5f;
            Color c = !useMid ? Color.Lerp(from, to, t)
                : t < at ? Color.Lerp(from, mid, at > 0f ? t / at : 1f) : Color.Lerp(mid, to, at < 1f ? (t - at) / (1f - at) : 1f);
            v.color = (Color32)((Color)v.color * c);
            vh.SetUIVertex(v, i);
        }
    }
}
