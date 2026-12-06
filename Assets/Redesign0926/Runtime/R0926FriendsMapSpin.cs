using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 내가 보는 방향으로 지도 돌리기 (12-04 대표님 「어 좋은데? 다 해」 — 지도 개선 제안 7).
///  · 「내 위치」로 내 자리가 가운데 온 뒤 한 번 더 누르면 내가 보는 방향이 위로 — 나를 따라가며 돈다. 또 누르면 북쪽이 위로
///  · 손가락 하나로 끌거나 다른 곳(친구 · 장소 · 검색 결과)으로 옮기면 방향 보기를 끝내고 북쪽으로 천천히 돌아온다
///    (+ · − · 두 번 톡톡 · 두 손가락 확대는 방향 보기 그대로 — 내 자리를 붙잡고 확대)
///  · 바탕(세계 그림 · 타일)만 실제로 돌리고, 핀 · 이름표는 돌린 자리에 똑바로 선다 — 지도 좌표 ↔ 화면 좌표 셈(ToView · ToNorm)에 회전을 넣었다
///  · 돌린 바탕이 지도 창 모서리를 비우지 않게 둘레를 대각선만큼 넉넉히(spinPad) 그린다. 돌지 않을 때는 0 — 예전과 똑같다
/// 회전 θ(spinDeg)는 시계 반대 방향 + (Unity z) — 나침반 방향(시계 방향 +)과 같은 값이면 내가 보는 쪽이 위.
/// </summary>
public partial class R0926FriendsMap
{
    [Header("내가 보는 방향으로 돌리기 (12-04 지도 개선 7)")]
    [Tooltip("「내 위치」 버튼 그림 — 방향 보기 중엔 분홍 화살표")]
    [SerializeField] private Image locateIcon;
    [SerializeField] private Sprite locateSprite;
    [SerializeField] private Sprite headingSprite;

    private static readonly Color SpinPink = new Color(0.914f, 0.325f, 0.514f);
    private const float SpinRate = 8f;          // 목표 각도로 다가가는 빠르기 (지수)
    private const float SpinSnap = 0.05f;       // 이만큼 가까우면 딱 맞춘다
    private const float LocateCenterTol = 12f;  // 내 자리가 이만큼 가운데에 있으면 「가운데 왔다」
    private const float SpinDeadband = 0.5f;    // 방향 보기 중 나침반이 이만큼만 흔들리면 그대로 (가만히 서 있을 때 매 프레임 다시 놓지 않게)

    private bool headingUp;      // 방향 보기 중 — 내가 보는 쪽이 위 · 나를 따라간다
    private float spinDeg;       // 지금 지도 회전 (도)
    private Vector2 spinPad;     // 돌린 바탕을 둘레로 더 그리는 폭 (돌지 않으면 0)
    private bool spinKeep;       // 이번 StartAnim 은 방향 보기를 끝내지 않는다 (+ · − · 두 번 톡톡)
    private Color locateTint;
    private bool locateTintKept;

    private bool Spinning => spinDeg != 0f;

    // 돌리기 전 화면 좌표(origin + n·m) → 돌린 화면 좌표. 지도 창 가운데를 축으로
    private D2 SpinD(D2 p)
    {
        if (!Spinning) return p;
        Vector2 v = viewport.rect.size;
        double cx = v.x * 0.5, cy = v.y * 0.5, dx = p.x - cx, dy = p.y - cy;
        double r = spinDeg * (Math.PI / 180), c = Math.Cos(r), s = Math.Sin(r);
        return new D2(cx + c * dx + s * dy, cy - s * dx + c * dy);   // 아래가 + 인 좌표에서 시계 반대 방향
    }

    private Vector2 SpinV(double x, double y)
    {
        D2 q = SpinD(new D2(x, y));
        return new Vector2((float)q.x, (float)q.y);
    }

    // 돌린 화면 좌표(누른 자리) → 돌리기 전 화면 좌표
    private D2 UnspinD(Vector2 p)
    {
        if (!Spinning) return new D2(p.x, p.y);
        Vector2 v = viewport.rect.size;
        double cx = v.x * 0.5, cy = v.y * 0.5, dx = p.x - cx, dy = p.y - cy;
        double r = spinDeg * (Math.PI / 180), c = Math.Cos(r), s = Math.Sin(r);
        return new D2(cx + c * dx - s * dy, cy + s * dx + c * dy);
    }

    // 화면에서 끈 만큼(아래가 +) → 돌리기 전 좌표로 옮길 만큼
    private D2 UnspinDelta(double dx, double dy)
    {
        if (!Spinning) return new D2(dx, dy);
        double r = spinDeg * (Math.PI / 180), c = Math.Cos(r), s = Math.Sin(r);
        return new D2(c * dx - s * dy, s * dx + c * dy);
    }

    // 돌릴 때 둘레 — 지도 창 대각선이 다 덮이게 (+4 여유)
    private Vector2 SpinPadFor(Vector2 v)
    {
        if (!Spinning) return Vector2.zero;
        float diag = v.magnitude;
        return new Vector2(Mathf.Ceil((diag - v.x) * 0.5f) + 4f, Mathf.Ceil((diag - v.y) * 0.5f) + 4f);
    }

    // Clamp 에서 — 바탕(Content0926)을 둘레만큼 키워 가운데를 축으로 돌린다
    private void PlaceContent(Vector2 v)
    {
        spinPad = SpinPadFor(v);
        if (content == null) return;
        content.anchorMin = content.anchorMax = new Vector2(0f, 1f);
        if (!Spinning)
        {
            content.pivot = new Vector2(0f, 1f);
            content.sizeDelta = v;
            content.anchoredPosition = Vector2.zero;
            content.localRotation = Quaternion.identity;
            return;
        }
        content.pivot = new Vector2(0.5f, 0.5f);
        content.sizeDelta = v + spinPad * 2f;
        content.anchoredPosition = new Vector2(v.x * 0.5f, -v.y * 0.5f);
        content.localRotation = Quaternion.Euler(0f, 0f, spinDeg);
    }

    // Update — 방향 보기면 내가 보는 쪽으로, 아니면 북쪽(0)으로 천천히. 방향 보기 중엔 나를 가운데에
    private void SpinUpdate()
    {
        Vector2 me = MyLatLon();
        if (headingUp && me == Vector2.zero) EndHeading();
        float target = headingUp ? headingDeg : 0f;
        float before = spinDeg;
        float diff = Mathf.DeltaAngle(spinDeg, target);
        if (spinDeg != target && !(headingUp && Mathf.Abs(diff) < SpinDeadband))
        {
            spinDeg = Mathf.Abs(diff) <= SpinSnap ? target : Mathf.Repeat(spinDeg + diff * (1f - Mathf.Exp(-SpinRate * Time.unscaledDeltaTime)) + 180f, 360f) - 180f;
            if (!headingUp && Mathf.Abs(spinDeg) <= SpinSnap) spinDeg = 0f;
        }
        bool moved = false;
        if (headingUp && anim == null && viewport.rect.width > 1f)
        {
            Vector2 c = viewport.rect.size / 2f, at = ToView(NormD(me.x, me.y));
            if ((at - c).sqrMagnitude > 0.25f) { CenterOn(NormD(me.x, me.y)); moved = true; }
        }
        if (spinDeg != before || moved)
        {
            if (!moved) Clamp();
            Layout();
        }
        if (meHeading != null && meHeading.gameObject.activeSelf) meHeading.localRotation = Quaternion.Euler(0f, 0f, spinDeg - headingDeg);
    }

    // 방향 보기 끝 — 북쪽으로는 SpinUpdate 가 천천히 돌린다
    private void EndHeading()
    {
        if (!headingUp) return;
        headingUp = false;
        StyleLocate();
    }

    // 꺼질 때 — 다음에 열면 북쪽이 위
    private void ResetSpin()
    {
        headingUp = false;
        spinKeep = false;
        if (spinDeg != 0f)
        {
            spinDeg = 0f;
            if (viewport != null && viewport.rect.width > 1f) Clamp();
            if (tiles != null) tiles.SetSpin(Vector2.zero, 0f);
        }
        StyleLocate();
    }

    // 「내 위치」 — 방향 보기 중이면 북쪽으로 · 내 자리가 가운데 와 있으면 방향 보기 · 아니면 내 자리로
    private bool LocateSpin(Vector2 me)
    {
        if (headingUp) { EndHeading(); return true; }
        D2 mn = NormD(me.x, me.y);
        if (anim != null)   // 내 자리로 가는 중에 또 누름 — 끝자리에서 본다 (다른 곳으로 가는 중이면 내 자리로)
        {
            double far = Math.Max(Math.Abs(animTo.x - mn.x), Math.Abs(animTo.y - mn.y)) * viewport.rect.width * animZoom;
            if (animKeep.HasValue || far > LocateCenterTol) return false;
            FinishAnim();
        }
        Vector2 at = ToView(NormD(me.x, me.y)), c = viewport.rect.size / 2f;
        if ((at - c).magnitude > LocateCenterTol || zoom < FocusZoom * 0.98) return false;
        if (!headingOk)
        {
            if (ToastManager.Instance != null) ToastManager.Instance.ShowInfo(L("이 기기에선 방향을 읽을 수 없어요", "Can't read direction on this device", "この端末では向きを読み取れません", "此设备无法读取方向", "Este dispositivo no puede leer la dirección"));
            return true;
        }
        headingUp = true;
        touched = true;
        StyleLocate();
        return true;
    }

    private void StyleLocate()
    {
        if (locateIcon == null) return;
        if (!locateTintKept) { locateTint = locateIcon.color; locateTintKept = true; }
        Sprite want = headingUp && headingSprite != null ? headingSprite : locateSprite;
        if (want != null && locateIcon.sprite != want) locateIcon.sprite = want;
        Color col = headingUp ? SpinPink : locateTint;
        if (locateIcon.color != col) locateIcon.color = col;
    }

#if UNITY_EDITOR
    public bool EditorHeadingUp => headingUp;
    public float EditorSpin => spinDeg;
    public RectTransform EditorContent => content;
    public Image EditorLocateIcon => locateIcon;
    public Sprite EditorHeadingSprite => headingSprite;
    /// <summary>플레이 시험 — 나침반 대신 이 각도 (음수면 미리보기 끔)</summary>
    public static void EditorSetHeading(float deg) => previewHeading = deg;
    /// <summary>플레이 시험 — 그 위경도의 지금 화면 자리(돌린 것 포함)</summary>
    public Vector2 EditorScreenPoint(double lat, double lon) => ToView(NormD(lat, lon));
    /// <summary>플레이 시험 — 화면 자리 → 위경도</summary>
    public Vector2 EditorLatLonAt(Vector2 viewPoint) { LatLon(ToNorm(viewPoint), out double la, out double lo); return new Vector2((float)la, (float)lo); }
    /// <summary>플레이 시험 — 손가락으로 끈 것처럼 (화면 좌표 · 아래가 +)</summary>
    public void EditorDragBy(Vector2 delta)
    {
        EndHeading();
        D2 d = UnspinDelta(delta.x, delta.y);
        origin = new D2(origin.x + d.x, origin.y + d.y);
        touched = true;
        Clamp();
        Layout();
    }
#endif
}
