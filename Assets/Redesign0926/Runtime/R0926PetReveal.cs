using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 반려동물 인증이 끝나는 순간 — 「나의 반려동물」 카드가 보물찾기 축하(R0926HuntCelebrate)처럼 짜잔 (12-13 대표님 「인증 완료되면 바로 축하모션 발생하면서
/// 카드가 짜잔 하고 발생하도록 … 보물찾기에서 보물찾았을 때의 모션을 사용 … '우리 아이의 견BTI가 도착했어요' 라는 안내와 함께」). 예전 「인증 완료!」 창(Done0926) 대신.
///  1) 어둠이 한 겹 짙어지고 번쩍 · 강한 진동 · 꽃가루 · 금화가 터지고 빛줄기 둘이 돌기 시작한다
///  2) 카드가 아래에서 작게 솟으며 뒤집혀(금박 뒷면 · 노란 별 인장 → 앞면) 제자리에 내려앉는다 (보물 카드와 같은 0.7초 · 같은 곡선)
///  3) 내려앉으면 진동 한 번 · 모서리 별빛 · 위쪽 꽃가루 · 제목 자리에 금색 「우리 아이의 견BTI가 도착했어요」가 톡 · 반짝임이 4초마다 카드를 훑는다
/// 닫으면(‹ · 오른쪽으로 밀기 · 뒤로가기) 다 치운다 — 다음에 「나의 반려동물」을 열면 늘 그대로의 카드 · 「나의 반려동물」 제목.
/// 어둠은 Dim0926 을 건드리지 않고 한 겹 더 깐다 (밀어 닫기 R0926SwipeClose 가 Dim0926 의 처음 진하기를 기억한다).
/// 오브젝트 · 연결은 Redesign0926ApplyPetModal 이 만든다 — MyPet0926 아래 RevealBack0926(어둠 · 빛줄기) · RevealFront0926(꽃가루 · 번쩍),
/// 카드 안 RevealShine0926(반짝임) · RevealBackFace0926(뒷면) · Arrive0926(안내 한 줄).
/// </summary>
public class R0926PetReveal : MonoBehaviour
{
    [SerializeField] private RectTransform card;
    [Tooltip("카드 투명도 — 솟기 전엔 0 (크기를 0 으로 줄이면 카드 안 스크롤 계산이 깨져 맨 아래로 밀린다)")]
    [SerializeField] private CanvasGroup cardGroup;
    [Tooltip("카드 안 스크롤 — 내려앉으면 맨 위(사진 · 견BTI)로")]
    [SerializeField] private ScrollRect scroll;
    [Tooltip("금박 뒷면 — 뒤집히기 전 반쪽만 보인다")]
    [SerializeField] private GameObject backFace;
    [Tooltip("어둠 한 겹 더 (Dim0926 위)")]
    [SerializeField] private Image shade;
    [SerializeField] private RectTransform rays, rays2, glow;
    [Tooltip("카드를 훑는 반짝임 (카드 안 RectMask2D)")]
    [SerializeField] private RectTransform shine;
    [Tooltip("「나의 반려동물」 — 짜잔 동안은 감추고 그 자리에 안내 한 줄")]
    [SerializeField] private Text title;
    [Tooltip("「우리 아이의 견BTI가 도착했어요」")]
    [SerializeField] private Text headline;
    [SerializeField] private RectTransform fx;
    [Tooltip("번쩍 — 솟는 동안은 화면 누르기도 막는다")]
    [SerializeField] private Image flash;
    [SerializeField] private Sprite confettiRound;
    [SerializeField] private Sprite glintSprite;
    [SerializeField] private Sprite coinSprite;
    [Tooltip("어둠 한 겹의 진하기 — Dim0926(0.55) 위에 겹쳐 보물찾기 축하(0.85)만큼")]
    [SerializeField] private float shadeAlpha = 0.65f;
    [Tooltip("카드가 솟기 시작하는 곳 — 제자리에서 이만큼 아래 (캔버스 단위)")]
    [SerializeField] private float riseFrom = 900f;
    [Tooltip("내려앉은 뒤 빛줄기를 이만큼까지 옅게 (카드 뒤 틈으로만 보인다)")]
    [SerializeField] private float raysRest = 0.55f;

    private const float OpenTime = 0.35f, RiseTime = 0.7f, LandTime = 0.35f, ShineEvery = 4f, ShineTime = 0.8f;
    private static readonly Color Gold = new Color(0.910f, 0.749f, 0.310f, 1f);
    private static readonly Color Amber = new Color(1f, 0.702f, 0.278f, 1f);
    private static readonly Color[] Paper =
    {
        new Color(0.910f, 0.749f, 0.310f), new Color(1f, 0.702f, 0.278f), new Color(0.914f, 0.325f, 0.514f),
        new Color(1f, 1f, 1f), new Color(0.44f, 0.85f, 0.72f), new Color(0.45f, 0.70f, 1f),
    };

    private enum Phase { None, Open, Rise, Land, Rest }

    private class Piece { public RectTransform rt; public Image img; public Vector2 v; public float spin, flip, age, life; }
    private readonly List<Piece> pieces = new List<Piece>();
    private RectTransform[] glints;
    private Image[] glintImgs;
    private Phase phase;
    private Vector2 moved;          // 카드를 옮겨 둔 만큼 — 끝나면 그만큼 되돌린다 (그사이 안전 영역이 바뀌어도 어긋나지 않게)
    private float flashT = 9f, shineT, restT;
    private Coroutine playCo;
    private System.Action landed;

    public bool Playing => phase != Phase.None;

    /// <summary>짜잔 — 카드는 이미 채워져 있어야 한다 (R0926PetModal.FillMyPet 뒤). onLanded = 카드가 내려앉았을 때 (인증 완료 알림)</summary>
    public void Play(string line, System.Action onLanded)
    {
        Stop();
        if (!isActiveAndEnabled || card == null) { onLanded?.Invoke(); return; }
        landed = onLanded;
        if (headline != null) headline.text = line ?? "";
#if UNITY_EDITOR
        EditorBuzz = 0;
#endif
        playCo = StartCoroutine(Run());
    }

    /// <summary>다 치우고 그대로의 카드로 (창을 닫거나 다른 단계로 갈 때 · 다시 열 때)</summary>
    public void Stop()
    {
        if (playCo != null) { StopCoroutine(playCo); playCo = null; }
        phase = Phase.None;
        landed = null;
        if (card != null)
        {
            if (moved != Vector2.zero) card.anchoredPosition -= moved;
            card.localScale = Vector3.one;
            card.localEulerAngles = Vector3.zero;
        }
        if (cardGroup != null) cardGroup.alpha = 1f;
        moved = Vector2.zero;
        if (backFace != null && backFace.activeSelf) backFace.SetActive(false);
        Alpha(shade, 0f);
        Set(rays, 0f, 1f); Set(rays2, 0f, 1f); Set(glow, 0f, 1f);
        foreach (var p in pieces) if (p.rt != null) p.rt.gameObject.SetActive(false);
        SetGlints(false, null);
        if (headline != null) { headline.gameObject.SetActive(false); headline.rectTransform.localScale = Vector3.one; }
        if (title != null) title.enabled = true;
        flashT = 9f;
        if (flash != null) { Alpha(flash, 0f); flash.raycastTarget = false; }
        if (shine != null) shine.anchoredPosition = new Vector2(-4000f, 0f);
    }

    private void OnDisable()
    {
        Stop();
    }

    private IEnumerator Run()
    {
        // 처음 — 카드는 아직 안 보이고, 빛줄기 · 번짐은 카드가 내려앉을 자리 가운데
        Canvas.ForceUpdateCanvases();
        Vector2 home = Center();
        if (rays != null) rays.anchoredPosition = home;
        if (rays2 != null) rays2.anchoredPosition = home;
        if (glow != null) glow.anchoredPosition = home;
        card.localScale = new Vector3(0.1f, 0.1f, 1f);   // 솟기 시작하는 크기 — 0 이면 스크롤이 깨진다
        if (cardGroup != null) cardGroup.alpha = 0f;
        MoveTo(Vector2.down * riseFrom);
        if (backFace != null) { backFace.SetActive(true); backFace.transform.SetAsLastSibling(); }
        if (title != null) title.enabled = false;
        if (headline != null) { headline.gameObject.SetActive(false); }
        if (flash != null) flash.raycastTarget = true;   // 솟는 동안 뒤를 누르지 않게
        if (shine != null) shine.anchoredPosition = new Vector2(-4000f, 0f);

        // 1) 어둠 · 번쩍 · 터짐 · 빛줄기
        phase = Phase.Open;
        flashT = 0f;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect(1f);
#if UNITY_EDITOR
        EditorBuzz++;
#endif
        Burst(home + Vector2.down * 160f, 44);
        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
#if UNITY_EDITOR
            if (EditorHoldOpen >= 0f && t > EditorHoldOpen * OpenTime) t = EditorHoldOpen * OpenTime;   // 플레이 시험 사진 — 이 순간에 멈춰 둔다
#endif
            float k = Mathf.Clamp01(t / OpenTime);
            float e = 1f - (1f - k) * (1f - k);
            Alpha(shade, shadeAlpha * Mathf.Clamp01(t / 0.25f));
            Set(rays, 0.85f * e, 0.6f + 0.4f * e);
            Set(rays2, 0.5f * e, 0.6f + 0.4f * e);
            Set(glow, 0.45f + 0.3f * e, 1f + 0.15f * e);
            if (k >= 1f) break;
            yield return null;
        }

        // 2) 카드 — 아래에서 솟으며 뒤집혀 앞면 (보물 카드와 같은 곡선)
        phase = Phase.Rise;
        Vector2 from = Vector2.down * riseFrom;
        if (cardGroup != null) cardGroup.alpha = 1f;
        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
#if UNITY_EDITOR
            if (EditorHoldRise >= 0f && t > EditorHoldRise * RiseTime) t = EditorHoldRise * RiseTime;
#endif
            float k = Mathf.Clamp01(t / RiseTime);
            float e = 1f - Mathf.Pow(1f - k, 3f);
            MoveTo(Vector2.Lerp(from, Vector2.zero, e) + Vector2.up * Mathf.Sin(k * Mathf.PI) * 170f);
            float sc = Mathf.LerpUnclamped(0.1f, 1f, BackOut(k));
            float flip = 180f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, 0.85f, k));
            bool front = flip > 90f;
            if (backFace != null && backFace.activeSelf == front) backFace.SetActive(!front);
            card.localScale = new Vector3(sc * Mathf.Max(0.02f, Mathf.Abs(Mathf.Cos(flip * Mathf.Deg2Rad))), sc, 1f);
            card.localEulerAngles = new Vector3(0f, 0f, Mathf.Lerp(-14f, 0f, e));
            if (k >= 1f) break;
            yield return null;
        }
        MoveTo(Vector2.zero);
        card.localScale = Vector3.one;
        card.localEulerAngles = Vector3.zero;
        if (backFace != null) backFace.SetActive(false);
        if (flash != null) flash.raycastTarget = false;
        if (scroll != null) { scroll.StopMovement(); scroll.verticalNormalizedPosition = 1f; }

        // 3) 내려앉음 — 진동 · 모서리 별빛 · 위쪽 꽃가루 · 안내 한 줄이 톡
        phase = Phase.Land;
        Buzz();
        SetGlints(true, Spots());
        float top = card.rect.height * 0.5f;
        Burst(home + Vector2.up * (top - 120f), 22);
        shineT = ShineEvery - 0.15f;   // 곧 첫 반짝임
        landed?.Invoke();
        landed = null;
        if (headline != null) headline.gameObject.SetActive(true);
        for (float t = 0f; ; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Clamp01(t / LandTime);
            if (headline != null)
            {
                headline.rectTransform.localScale = Vector3.one * Mathf.Max(0f, BackOut(k));
                var c = headline.color; c.a = Mathf.Clamp01(k * 2f); headline.color = c;
            }
            if (k >= 1f) break;
            yield return null;
        }
        if (headline != null) headline.rectTransform.localScale = Vector3.one;
        phase = Phase.Rest;
        restT = 0f;
        playCo = null;
    }

    private void Update()
    {
        if (phase == Phase.None) return;
        float dt = Time.unscaledDeltaTime;
        if (rays != null) rays.Rotate(0f, 0f, 12f * dt);
        if (rays2 != null) rays2.Rotate(0f, 0f, -8f * dt);
        if (phase == Phase.Rest)
        {
            // 빛줄기 · 번짐은 1.5초에 걸쳐 조금 옅게 — 카드 뒤 틈으로만 은은하게
            restT += dt;
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(restT / 1.5f));
            Set(rays, Mathf.Lerp(0.85f, 0.85f * raysRest, k), 1f);
            Set(rays2, Mathf.Lerp(0.5f, 0.5f * raysRest, k), 1f);
            Set(glow, Mathf.Lerp(0.75f, 0.75f * raysRest, k), 1.15f);
        }
        if (flashT < 0.45f)
        {
            flashT += dt;
            float f = 1f - Mathf.Clamp01(flashT / 0.45f);
            Alpha(flash, 0.9f * f * f);
        }
        if ((phase == Phase.Land || phase == Phase.Rest) && shine != null)
        {
            shineT += dt;
            float c = shineT % ShineEvery;
            float half = card.rect.width * 0.5f + 300f;
            shine.anchoredPosition = new Vector2(c < ShineTime ? Mathf.Lerp(-half, half, Mathf.SmoothStep(0f, 1f, c / ShineTime)) : -4000f, 0f);
        }
        for (int i = 0; i < pieces.Count; i++)
        {
            var p = pieces[i];
            if (!p.rt.gameObject.activeSelf) continue;
            p.age += dt;
            if (p.age >= p.life) { p.rt.gameObject.SetActive(false); continue; }
            p.v.y -= 2400f * dt;
            p.v *= 1f - 1.1f * dt;   // 종이라 공기에 걸려 느려진다
            p.rt.anchoredPosition += p.v * dt;
            p.rt.localEulerAngles = new Vector3(0f, 0f, p.rt.localEulerAngles.z + p.spin * dt);
            p.rt.localScale = new Vector3(Mathf.Cos(p.age * p.flip), 1f, 1f);   // 뒤집히며 팔랑
            var col = p.img.color;
            col.a = Mathf.Clamp01((p.life - p.age) / 0.45f);
            p.img.color = col;
        }
        if (glints != null && glints[0].gameObject.activeSelf)
        {
            float t = Time.unscaledTime;
            for (int i = 0; i < glints.Length; i++)
            {
                float ph = Mathf.Repeat(t / 1.6f + i * 0.37f, 1f);
                float k = Mathf.Sin(ph * Mathf.PI);
                k *= k;
                glints[i].localScale = Vector3.one * (0.4f + 0.6f * k);
                glints[i].localEulerAngles = new Vector3(0f, 0f, 30f * ph - 15f);
                glintImgs[i].color = new Color(1f, 0.94f, 0.7f, k);
            }
        }
    }

    // 카드가 제자리에 있을 때 그 가운데 (fx · 빛줄기 좌표 — 모두 이 단계(MyPet0926) 가득 · 가운데 기준)
    private Vector2 Center()
    {
        var space = fx != null ? fx : (RectTransform)transform;
        Vector3 w = card.TransformPoint(card.rect.center);
        return space.InverseTransformPoint(w);
    }

    // 카드 모서리 · 위 — 별빛 자리
    private Vector2[] Spots()
    {
        Vector2 c = Center();
        float hw = card.rect.width * 0.5f, hh = card.rect.height * 0.5f;
        return new[]
        {
            c + new Vector2(-hw + 70f, hh - 230f), c + new Vector2(hw - 60f, hh - 380f), c + new Vector2(-hw + 50f, -hh + 520f),
            c + new Vector2(hw - 70f, -hh + 300f), c + new Vector2(hw * 0.45f, hh + 10f),
        };
    }

    private void MoveTo(Vector2 offset)
    {
        card.anchoredPosition += offset - moved;
        moved = offset;
    }

    private void Burst(Vector2 from, int n)
    {
        if (fx == null) return;
        int used = 0;
        for (int i = 0; i < pieces.Count && used < n; i++) if (!pieces[i].rt.gameObject.activeSelf) { Launch(pieces[i], from); used++; }
        for (; used < n; used++) Launch(NewPiece(), from);
    }

    private void Launch(Piece p, Vector2 from)
    {
        float roll = Random.value;
        bool coin = coinSprite != null && roll < 0.3f;
        bool round = !coin && confettiRound != null && roll < 0.55f;
        p.img.sprite = coin ? coinSprite : round ? confettiRound : null;
        p.rt.sizeDelta = coin ? Vector2.one * Random.Range(44f, 62f) : round ? Vector2.one * Random.Range(18f, 26f) : new Vector2(Random.Range(14f, 22f), Random.Range(26f, 40f));
        p.img.color = coin ? Color.white : Paper[Random.Range(0, Paper.Length)];
        p.rt.anchoredPosition = from + Random.insideUnitCircle * 40f;
        p.rt.localEulerAngles = new Vector3(0f, 0f, Random.Range(0f, 360f));
        float ang = Random.Range(-70f, 70f) * Mathf.Deg2Rad;
        p.v = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang)) * Random.Range(900f, 1750f);
        p.spin = Random.Range(-520f, 520f);
        p.flip = Random.Range(5f, 11f);
        p.age = 0f;
        p.life = Random.Range(1.3f, 2.1f);
        p.rt.gameObject.SetActive(true);
        p.rt.SetAsLastSibling();
    }

    private Piece NewPiece()
    {
        var go = new GameObject("Paper", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(fx, false);
        var img = go.GetComponent<Image>();
        img.raycastTarget = false;
        var p = new Piece { rt = rt, img = img };
        pieces.Add(p);
        return p;
    }

    private void SetGlints(bool on, Vector2[] spots)
    {
        if (glintSprite == null || fx == null) return;
        if (glints == null)
        {
            if (!on) return;
            glints = new RectTransform[5];
            glintImgs = new Image[5];
            for (int i = 0; i < glints.Length; i++)
            {
                var go = new GameObject("Glint" + i, typeof(RectTransform), typeof(Image));
                glints[i] = (RectTransform)go.transform;
                glints[i].SetParent(fx, false);
                glints[i].sizeDelta = Vector2.one * (i % 2 == 0 ? 110f : 76f);
                glintImgs[i] = go.GetComponent<Image>();
                glintImgs[i].sprite = glintSprite;
                glintImgs[i].raycastTarget = false;
                glintImgs[i].color = new Color(1f, 0.94f, 0.7f, 0f);
            }
        }
        for (int i = 0; i < glints.Length; i++)
        {
            if (spots != null && i < spots.Length) glints[i].anchoredPosition = spots[i];
            glints[i].gameObject.SetActive(on);
        }
    }

    private static void Buzz()
    {
#if UNITY_EDITOR
        EditorBuzz++;
#endif
        var f = UIFeedbackManager.Instance;
        if (f != null) f.TriggerMediumHaptic();
    }

    private static float BackOut(float k)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float x = k - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    private static void Set(RectTransform rt, float alpha, float scale)
    {
        if (rt == null) return;
        rt.localScale = Vector3.one * scale;
        Alpha(rt, alpha);
    }

    private static void Alpha(Component c, float a)
    {
        var g = c != null ? c.GetComponent<Graphic>() : null;
        if (g == null) return;
        var col = g.color;
        col.a = a;
        g.color = col;
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 진동 횟수 (짜잔 · 내려앉음)</summary>
    public static int EditorBuzz;
    /// <summary>플레이 시험 사진 — 터지는 순간 · 솟는 순간을 이 비율(0~1)에서 멈춰 둔다 (-1 이면 그대로 흐름)</summary>
    public static float EditorHoldOpen = -1f, EditorHoldRise = -1f;
    public bool EditorBackFace => backFace != null && backFace.activeSelf;
    public float EditorCardAlpha => cardGroup != null ? cardGroup.alpha : 1f;
    public float EditorScrollTop => scroll != null ? scroll.verticalNormalizedPosition : -1f;
    public string EditorPhase => phase.ToString();
    public int EditorPieces { get { int n = 0; foreach (var p in pieces) if (p.rt != null && p.rt.gameObject.activeSelf) n++; return n; } }
    public float EditorRays => rays != null && rays.GetComponent<Graphic>() != null ? rays.GetComponent<Graphic>().color.a : 0f;
    public float EditorShade => shade != null ? shade.color.a : 0f;
    public Vector2 EditorMoved => moved;
#endif
}
