using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 지도 위 길안내 점선 (12-04 지도 개선 5 · 1단계) — 두 점 사이를 동그란 점으로 잇는다(걷는 길 표시처럼). 점마다 어두운 테를 둘러 밝은 지도에서도 보인다.
/// 좌표는 이 그림 칸(지도 창에 꽉 차게 · 피벗 왼쪽 위)의 왼쪽 위 기준, 아래가 + — R0926FriendsMap 의 지도 좌표와 같다.
/// 점은 출발점에서 일정한 간격으로 — 화면 밖에서 잘린 선도 first 로 그 간격을 이어 받아, 지도를 끌어도 점이 미끄러지지 않는다.
/// 점 그림은 처음 한 번 코드로 만든다(64px 부드러운 원).
/// </summary>
[RequireComponent(typeof(CanvasRenderer))]
public class R0926RouteLine : MaskableGraphic
{
    [SerializeField] private float dot = 18f;
    [SerializeField] private float spacing = 34f;
    [Tooltip("점 둘레 어두운 테 두께")]
    [SerializeField] private float casing = 5f;
    [SerializeField] private Color casingColor = new Color(0.03f, 0.04f, 0.06f, 0.6f);

    private static Texture2D dotTex;
    private Vector2 a, b;
    private float first;
    private bool has;

    public override Texture mainTexture => DotTexture;

    public float Spacing => spacing;

    /// <summary>from → to 를 잇는다. first — from 에서 첫 점까지 (잘린 선이 간격을 이어 받게)</summary>
    public void Set(Vector2 from, Vector2 to, float firstDot)
    {
        if (has && from == a && to == b && Mathf.Approximately(firstDot, first)) return;
        a = from; b = to; first = firstDot; has = true;
        SetVerticesDirty();
    }

    public void Clear()
    {
        if (!has) return;
        has = false;
        SetVerticesDirty();
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (!has || spacing < 1f) return;
        Rect r = rectTransform.rect;
        Vector2 p0 = new Vector2(r.xMin + a.x, r.yMax - a.y), p1 = new Vector2(r.xMin + b.x, r.yMax - b.y);
        Vector2 d = p1 - p0;
        float len = d.magnitude;
        if (len < 1f) return;
        Vector2 dir = d / len;
        Color32 under = new Color(casingColor.r, casingColor.g, casingColor.b, casingColor.a * color.a), over = color;
        int n = Mathf.Min(400, Mathf.FloorToInt((len - first) / spacing) + 1);
        for (int pass = 0; pass < 2; pass++)   // 테를 먼저 다 깔고 점을 위에 — 이웃 점의 테가 점을 덮지 않게
        {
            float half = (pass == 0 ? dot + casing * 2f : dot) * 0.5f;
            for (int i = 0; i < n; i++)
            {
                Vector2 c = p0 + dir * (first + i * spacing);
                int k = vh.currentVertCount;
                Color32 col = pass == 0 ? under : over;
                vh.AddVert(new Vector3(c.x - half, c.y - half), col, new Vector2(0f, 0f));
                vh.AddVert(new Vector3(c.x - half, c.y + half), col, new Vector2(0f, 1f));
                vh.AddVert(new Vector3(c.x + half, c.y + half), col, new Vector2(1f, 1f));
                vh.AddVert(new Vector3(c.x + half, c.y - half), col, new Vector2(1f, 0f));
                vh.AddTriangle(k, k + 1, k + 2);
                vh.AddTriangle(k + 2, k + 3, k);
            }
        }
    }

    private static Texture2D DotTexture
    {
        get
        {
            if (dotTex != null) return dotTex;
            const int S = 64;
            dotTex = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "R0926RouteDot", hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[S * S];
            float c = (S - 1) * 0.5f, rad = S * 0.5f - 1f;
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dist = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    byte al = (byte)Mathf.RoundToInt(Mathf.Clamp01(rad - dist + 0.5f) * 255f);   // 가장자리 1px 부드럽게
                    px[y * S + x] = new Color32(255, 255, 255, al);
                }
            dotTex.SetPixels32(px);
            dotTex.Apply(false, true);
            return dotTex;
        }
    }

#if UNITY_EDITOR
    public bool EditorHas => has;
    public Vector2 EditorFrom => a;
    public Vector2 EditorTo => b;
#endif
}
