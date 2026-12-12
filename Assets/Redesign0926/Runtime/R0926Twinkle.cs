using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 반려동물 카드 우주 바탕의 반짝임 (12-12 밤 대표님 「강아지 사진 뒤에 있는 우주배경에도 적당히 반짝임 등이 있으면」).
/// 별(빛 점 · 네 갈래 반짝이)이 저마다 다른 빠르기로 밝아졌다 흐려지고, 가끔 별똥별 하나가 위쪽을 비스듬히 지나간다.
/// 별 자리 · 크기 · 색은 편집기(Redesign0926ApplyPetCard)가 놓는다 — 여기서는 밝기 · 크기만 움직인다.
/// </summary>
public class R0926Twinkle : MonoBehaviour
{
    [SerializeField] private Image[] stars;
    [SerializeField] private Image shooting;                              // 별똥별 — 길게 늘인 빛 점
    [SerializeField] private Vector2 shootFrom = new Vector2(0.16f, 0.95f); // 바탕 안 비율 자리 (y 1 = 맨 위)
    [SerializeField] private Vector2 shootTo = new Vector2(0.46f, 0.80f);
    [SerializeField] private float shootEvery = 7f, shootTime = 0.9f;

    private float[] phase, speed, alpha;
    private Vector3[] size;
    private float nextShoot;

    private void Awake()
    {
        int n = stars != null ? stars.Length : 0;
        phase = new float[n]; speed = new float[n]; alpha = new float[n]; size = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            phase[i] = i * 2.39996f;                                  // 황금각 — 이웃 별끼리 같이 깜빡이지 않게
            speed[i] = Mathf.PI * 2f / (1.8f + (i * 0.618f) % 1.6f);  // 1.8 ~ 3.4초에 한 번
            alpha[i] = stars[i] != null ? stars[i].color.a : 1f;
            size[i] = stars[i] != null ? stars[i].rectTransform.localScale : Vector3.one;
        }
    }

    private void OnEnable()
    {
        nextShoot = Time.unscaledTime + 2.2f;
        if (shooting != null) shooting.enabled = false;
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        for (int i = 0; stars != null && i < stars.Length; i++)
        {
            var s = stars[i];
            if (s == null) continue;
            float k = 0.5f + 0.5f * Mathf.Sin(t * speed[i] + phase[i]);
            k *= k;   // 어두운 때가 길고 밝은 때는 잠깐 — 반짝
            var c = s.color; c.a = alpha[i] * Mathf.Lerp(0.15f, 1f, k); s.color = c;
            s.rectTransform.localScale = size[i] * Mathf.Lerp(0.6f, 1.08f, k);
        }
        if (shooting == null) return;
        if (t < nextShoot) return;
        float p = (t - nextShoot) / shootTime;
        if (p >= 1f)
        {
            shooting.enabled = false;
            nextShoot = t + shootEvery;
            return;
        }
        shooting.enabled = true;
        var rt = shooting.rectTransform;
        rt.anchorMin = rt.anchorMax = Vector2.Lerp(shootFrom, shootTo, p);
        var sc = shooting.color; sc.a = Mathf.Sin(Mathf.PI * p); shooting.color = sc;
    }

#if UNITY_EDITOR
    public int EditorStars => stars != null ? stars.Length : 0;
    public bool EditorHasShooting => shooting != null;
#endif
}
