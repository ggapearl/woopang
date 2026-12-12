using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「내 프로필 QR」 — 짙은 칸 위 흰 QR · 가운데 우리 아이 사진 · 둘레 흰 꺾쇠 인디케이터
/// (12-12 대표님 「배경 자체가 좀 어두우니 흰색으로 QR을 보이게 하고 가운데 강아지 사진 넣고 … 주변에 인디케이터 발생하는 것처럼」).
/// 칸이 보일 때 꺾쇠가 바깥에서 오므라들며 나타나고(스캐너가 무언가를 잡은 듯), 그 뒤엔 천천히 숨 쉬듯 · 옅은 테두리가 바깥으로 번져 사라진다.
/// QR 칸 자체는 움직이지 않는다 (찍을 때 흔들리지 않게).
/// </summary>
public class R0926QrGlow : MonoBehaviour
{
    [SerializeField] private RectTransform frame;        // 흰 꺾쇠 틀 (r0926_scan_frame)
    [SerializeField] private Image frameImage;
    [SerializeField] private RectTransform[] ripples;    // 번지는 옅은 테두리 둘
    [SerializeField] private Image[] rippleImages;
    [SerializeField] private RawImage photoSource;       // 앞면 사진 — 같은 그림을 QR 가운데에
    [SerializeField] private RawImage photo;
    [SerializeField] private float popSeconds = 0.42f;
    [SerializeField] private float breathSeconds = 2.6f;
    [SerializeField] private float rippleSeconds = 2.6f;

    private float shownAt;

    private void OnEnable()
    {
        shownAt = Time.unscaledTime;
        Tick();
    }

    private void Update() => Tick();

    private void Tick()
    {
        float t = Time.unscaledTime - shownAt;
        if (frame != null)
        {
            float s;
            float a = 1f;
            if (t < popSeconds)
            {
                float k = t / popSeconds;
                float e = 1f - (1f - k) * (1f - k) * (1f - k);
                s = Mathf.Lerp(1.18f, 1f, e);
                a = e;
            }
            else s = 1f + 0.022f * (0.5f - 0.5f * Mathf.Cos((t - popSeconds) / breathSeconds * Mathf.PI * 2f));
            frame.localScale = new Vector3(s, s, 1f);
            if (frameImage != null) { var c = frameImage.color; c.a = a; frameImage.color = c; }
        }
        for (int i = 0; ripples != null && i < ripples.Length; i++)
        {
            if (ripples[i] == null) continue;
            float p = t < popSeconds ? 0f : Mathf.Repeat((t - popSeconds) / rippleSeconds + i * 0.5f, 1f);
            float s = Mathf.Lerp(1f, 1.16f, p);
            ripples[i].localScale = new Vector3(s, s, 1f);
            if (rippleImages != null && i < rippleImages.Length && rippleImages[i] != null)
            {
                var c = rippleImages[i].color;
                c.a = t < popSeconds ? 0f : 0.42f * (1f - p) * (1f - p);
                rippleImages[i].color = c;
            }
        }
        if (photo != null && photoSource != null && photo.texture != photoSource.texture)
        {
            photo.texture = photoSource.texture;
            photo.uvRect = photoSource.uvRect;
            photo.color = photo.texture != null ? Color.white : new Color(1, 1, 1, 0.06f);
        }
    }

    /// <summary>받은 QR(검정 칸 · 흰 바탕) → 흰 칸 · 투명 바탕 — 짙은 칸 위에 흰 QR 로 그린다</summary>
    public static Texture2D WhiteModules(Texture2D src)
    {
        if (src == null || !src.isReadable) return src;
        var px = src.GetPixels32();
        for (int i = 0; i < px.Length; i++)
        {
            var p = px[i];
            bool dark = p.a > 127 && Mathf.Max(p.r, Mathf.Max(p.g, p.b)) < 128;   // 회색조 PNG 는 R 한 칸으로 읽힐 수 있다 — 가장 밝은 칸으로 본다
            px[i] = dark ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 0);
        }
        var t = new Texture2D(src.width, src.height, TextureFormat.RGBA32, false);
        t.SetPixels32(px);
        t.Apply(false, false);
        t.filterMode = FilterMode.Point;   // QR 칸이 흐려지지 않게
        t.wrapMode = TextureWrapMode.Clamp;
        return t;
    }

#if UNITY_EDITOR
    public float EditorFrameScale => frame != null ? frame.localScale.x : 0f;
    public float EditorFrameAlpha => frameImage != null ? frameImage.color.a : 0f;
    public Texture EditorPhoto => photo != null ? photo.texture : null;
#endif
}
