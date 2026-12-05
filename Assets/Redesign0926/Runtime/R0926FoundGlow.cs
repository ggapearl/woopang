using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「발견한 장소」 카드 — B안 스포트라이트 · 반짝임 (12-05 대표님 「발견한 장소는 B안으로 작업해줘」 · 시안 우팡_발견한장소_시안_1204 B).
///  · 카드 테두리는 「근처 장소」와 같게 두고, 오브젝트 뒤에 천천히 도는 빛살(16초에 한 바퀴) + 은은한 조명
///  · 오브젝트 둘레에 작은 별빛 넷이 번갈아 반짝(1.6초 주기) · 꼬리표만 금빛(✦)
///  · 카드가 살짝 올라오며 나타나고(Rise) · 아래쪽 가는 막대가 남은 시간 — 5초 동안 줄어든다
///    (만지는 동안 · 다른 창에 가려진 동안은 멈춤 — R0926NearModal.FoundClock 과 같은 시계)
/// R0926NearModal 이 카드를 그릴 때마다 Tick 을 부른다. 「근처 장소」면 다 끄고 꼬리표를 원래 모양으로 돌려놓는다.
/// 부품 · 자리 · 크기는 Redesign0926ApplyFoundGlow 가 만든다.
/// </summary>
public class R0926FoundGlow : MonoBehaviour
{
    [Header("오브젝트 뒤 — 조명 · 빛살 (무대 맨 뒤)")]
    [SerializeField] private GameObject back;
    [SerializeField] private Image spot;
    [SerializeField] private Image rays;
    [Tooltip("빛살이 한 바퀴 도는 시간(초) — 시안 16초")]
    [SerializeField] private float raysTurn = 16f;
    [Tooltip("빛살이 나타나기 시작하는 때(초) · 다 나타나기까지(초) — 시안 0.25 · 0.7")]
    [SerializeField] private float raysDelay = 0.25f, raysFadeIn = 0.7f;
    [Tooltip("빛살이 다 나타났을 때의 진하기 (0~1)")]
    [SerializeField] private float raysAlpha = 0.32f;

    [Header("별빛 — 오브젝트 둘레 (칸 위층)")]
    [SerializeField] private GameObject sparkLayer;
    [SerializeField] private Image[] sparks;
    [Tooltip("별빛 하나가 반짝였다 사라지는 주기(초) — 시안 1.6초")]
    [SerializeField] private float twinkle = 1.6f;
    [Tooltip("별빛마다 처음 반짝이는 때(초) — 시안 0.3 · 0.75 · 1.15 · 1.5")]
    [SerializeField] private float[] sparkDelays = { 0.3f, 0.75f, 1.15f, 1.5f };

    [Header("남은 시간 막대 (카드 아래)")]
    [SerializeField] private RectTransform bar;
    [SerializeField] private RectTransform barFill;

    [Header("꼬리표 — 「발견한 장소」만 금빛")]
    [SerializeField] private Image tagFill;
    [SerializeField] private Image tagRing;
    [SerializeField] private Image tagIcon;
    [SerializeField] private Text tagText;
    [SerializeField] private Sprite foundIcon;
    [SerializeField] private Color goldFill = new Color(1f, 0.784f, 0.314f, 0.24f);
    [SerializeField] private Color goldRing = new Color(1f, 0.843f, 0.431f, 0.75f);
    [SerializeField] private Color goldText = new Color(1f, 0.89f, 0.631f, 1f);

    [Header("나타날 때 — 아래에서 살짝 올라온다")]
    [Tooltip("올라오는 거리(카드 단위) — 시안 22px")]
    [SerializeField] private float riseDistance = 90f;
    [Tooltip("올라오는 시간(초) — 시안 0.45초")]
    [SerializeField] private float riseTime = 0.45f;

    private bool on, kept;
    private float since;
    private Color plainFill, plainRing, plainIcon, plainText;
    private Sprite plainSprite;

    /// <summary>카드가 아래에서 올라오는 중 — 아직 남은 거리 (카드 단위 · R0926NearModal 이 카드 자리에서 뺀다)</summary>
    public float Rise
    {
        get
        {
            if (!on || riseTime <= 0f) return 0f;
            float t = Mathf.Clamp01((Time.unscaledTime - since) / riseTime);
            float k = 1f - t;
            return riseDistance * k * k * k;   // 처음엔 빠르게, 끝은 천천히
        }
    }

    private void OnDisable() => Stop();

    /// <summary>
    /// 카드를 그릴 때마다 — found: 「발견한 장소」 카드다 · left: 남은 시간 1 → 0 (음수면 막대를 숨긴다 · Inspector 0 = 안 사라짐)
    /// </summary>
    public void Tick(bool found, float left)
    {
        if (!found) { Stop(); return; }
        if (!on) Begin();
        float t = Time.unscaledTime - since;

        if (rays != null)
        {
            float a = raysFadeIn > 0f ? Mathf.Clamp01((t - raysDelay) / raysFadeIn) : 1f;
            SetAlpha(rays, raysAlpha * (1f - (1f - a) * (1f - a)));   // 서서히 밝아진다
            float turn = raysTurn > 0f ? (t / raysTurn) % 1f : 0f;
            rays.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -360f * turn);   // 시계 방향
        }

        if (sparks != null)
            for (int i = 0; i < sparks.Length; i++)
            {
                var s = sparks[i];
                if (s == null) continue;
                float d = sparkDelays != null && i < sparkDelays.Length ? sparkDelays[i] : 0f;
                Twinkle(s, t - d);
            }

        if (bar != null)
        {
            bool show = left >= 0f;
            if (bar.gameObject.activeSelf != show) bar.gameObject.SetActive(show);
            if (show && barFill != null)
            {
                float w = bar.rect.width, h = bar.rect.height;
                float want = w * Mathf.Clamp01(left);
                barFill.sizeDelta = new Vector2(Mathf.Max(want, h), 0f);   // 둥근 끝은 지킨다 — 막대 높이보다 짧아지면 옅어진다
                var img = barFill.GetComponent<Image>();
                if (img != null) SetAlpha(img, h > 0f ? Mathf.Clamp01(want / h) : 1f);
            }
        }
    }

    /// <summary>카드가 꺼졌다 — 다음에 켜지면 처음부터 (올라오기 · 빛살 · 별빛)</summary>
    public void Stop()
    {
        if (!on) return;
        on = false;
        if (back != null) back.SetActive(false);
        if (sparkLayer != null) sparkLayer.SetActive(false);
        if (bar != null) bar.gameObject.SetActive(false);
        Tag(false);
    }

    private void Begin()
    {
        on = true;
        since = Time.unscaledTime;
        if (back != null) back.SetActive(true);
        if (sparkLayer != null) sparkLayer.SetActive(true);
        if (rays != null) SetAlpha(rays, 0f);
        if (sparks != null) foreach (var s in sparks) if (s != null) SetAlpha(s, 0f);
        Tag(true);
    }

    // 꼬리표 — 「발견한 장소」면 금빛 바탕 · 테두리 · 글 + ✦, 아니면 처음 모양 그대로
    private void Tag(bool gold)
    {
        if (!kept)
        {
            kept = true;
            if (tagFill != null) plainFill = tagFill.color;
            if (tagRing != null) plainRing = tagRing.color;
            if (tagIcon != null) { plainIcon = tagIcon.color; plainSprite = tagIcon.sprite; }
            if (tagText != null) plainText = tagText.color;
        }
        if (tagFill != null) tagFill.color = gold ? goldFill : plainFill;
        if (tagRing != null) tagRing.color = gold ? goldRing : plainRing;
        if (tagIcon != null)
        {
            tagIcon.color = gold ? goldText : plainIcon;
            var sp = gold && foundIcon != null ? foundIcon : plainSprite;
            if (tagIcon.sprite != sp) tagIcon.sprite = sp;
        }
        if (tagText != null) tagText.color = gold ? goldText : plainText;
    }

    // 별빛 하나 — 0% 안 보임(0.3배) → 40% 다 보임(1배 · 30도) → 70% 사라짐(0.4배 · 60도) → 쉼 (시안 tw · 각 구간 ease-in-out)
    private void Twinkle(Image s, float t)
    {
        float a = 0f, sc = 0.3f, rot = 0f;
        if (t >= 0f && twinkle > 0f)
        {
            float p = (t % twinkle) / twinkle;
            if (p < 0.4f) { float e = Smooth(p / 0.4f); a = e; sc = Mathf.Lerp(0.3f, 1f, e); rot = 30f * e; }
            else if (p < 0.7f) { float e = Smooth((p - 0.4f) / 0.3f); a = 1f - e; sc = Mathf.Lerp(1f, 0.4f, e); rot = Mathf.Lerp(30f, 60f, e); }
        }
        SetAlpha(s, a);
        var rt = s.rectTransform;
        rt.localScale = new Vector3(sc, sc, 1f);
        rt.localRotation = Quaternion.Euler(0f, 0f, -rot);   // 시계 방향
    }

    private static float Smooth(float x) => x * x * (3f - 2f * x);

    private static void SetAlpha(Graphic g, float a)
    {
        var c = g.color;
        if (Mathf.Approximately(c.a, a)) return;
        c.a = a;
        g.color = c;
    }

#if UNITY_EDITOR
    public bool EditorOn => on;
    public float EditorRaysAngle => rays != null ? rays.rectTransform.localEulerAngles.z : 0f;
    public float EditorRaysAlpha => rays != null ? rays.color.a : 0f;
    public float EditorSparkAlpha(int i) => sparks != null && i >= 0 && i < sparks.Length && sparks[i] != null && sparkLayer != null && sparkLayer.activeInHierarchy ? sparks[i].color.a : 0f;
    public int EditorSparkCount => sparks != null ? sparks.Length : 0;
    public bool EditorBarShown => bar != null && bar.gameObject.activeInHierarchy;
    public float EditorBarLeft => bar != null && barFill != null && bar.rect.width > 0f ? barFill.rect.width / bar.rect.width : -1f;
    public bool EditorBackShown => back != null && back.activeInHierarchy;
    public bool EditorTagGold => tagText != null && tagText.color == goldText && (tagIcon == null || foundIcon == null || tagIcon.sprite == foundIcon);
    public bool EditorTagPlain => kept && tagText != null && tagText.color == plainText && (tagIcon == null || tagIcon.sprite == plainSprite)
                                  && (tagFill == null || tagFill.color == plainFill) && (tagRing == null || tagRing.color == plainRing);
#endif
}
