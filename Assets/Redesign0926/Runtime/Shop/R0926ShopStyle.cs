using UnityEngine;

/// <summary>
/// 가게 화면(메뉴 · 장바구니 · 주문 · 진동벨 · 단골)의 색 · 글자 크기 · 칸 크기 — 모두 Inspector 에서 고친다 (코드에 크기를 박지 않는다).
/// 기본값은 흐름 시안(woopang.com/plan/woopang_next_flow)의 휴대폰 화면 색 그대로. 크기는 캔버스 단위(1440 폭 — 1pt ≈ 3.4).
/// Redesign0926 적용이 Shop0926 에 붙이고 글꼴 · 그림을 잇는다.
/// </summary>
public class R0926ShopStyle : MonoBehaviour
{
    private static R0926ShopStyle instance;

    /// <summary>지금 쓰는 모양 — 장면에 없으면(적용 전) 기본값으로 하나 만든다</summary>
    public static R0926ShopStyle I
    {
        get
        {
            if (instance != null) return instance;
            instance = FindAnyObjectByType<R0926ShopStyle>(FindObjectsInactive.Include);
            if (instance == null)
            {
                var go = new GameObject("ShopStyle0926 (기본값)");
                go.hideFlags = HideFlags.DontSave;
                instance = go.AddComponent<R0926ShopStyle>();
            }
            if (instance.font == null) instance.font = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
            return instance;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => instance = null;

    private void Awake()
    {
        if (instance == null || instance.gameObject.hideFlags == HideFlags.DontSave) instance = this;
        if (font == null) font = Resources.Load<Font>("Fonts/AppleSDGothicNeoM");
    }

    // ============================================================
    // 글꼴 · 그림
    // ============================================================
    [Header("글꼴 · 그림")]
    public Font font;
    [Tooltip("둥근 네모 (r0926_pill — 9조각, 모서리 63px) — 알약 · 버튼 · 카드 모서리를 이것 하나로 깎는다")]
    public Sprite round;
    [Tooltip("위만 둥근 시트 (r0926_sheet)")]
    public Sprite sheetTop;
    public Sprite circle;
    public Sprite check;
    public Sprite back;
    public Sprite close;
    [Tooltip("둥근 네모 그림의 모서리 픽셀 (r0926_pill 은 63)")]
    public float roundBorderPx = 63f;

    // ============================================================
    // 색 — 흐름 시안의 휴대폰 화면 (.ph-*)
    // ============================================================
    [Header("색")]
    public Color bg = new Color(0.035f, 0.031f, 0.075f, 1f);   // 화면 바탕 — 불투명 (선형 색 공간이라 0.985 만 돼도 뒤 창 글씨가 1할쯤 비쳤다)
    public Color card = new Color(0.086f, 0.071f, 0.176f, 1f);          // #16122D 묶음 칸
    public Color line = new Color(0.149f, 0.129f, 0.247f, 1f);          // #26213F 줄
    public Color chipLine = new Color(0.231f, 0.204f, 0.439f, 1f);      // #3B3470 칩 테두리
    public Color ink = new Color(0.933f, 0.918f, 0.984f, 1f);           // #EEEAFB 글
    public Color sub = new Color(0.788f, 0.765f, 0.910f, 1f);           // #C9C3E8 칩 글 · 뒤로
    public Color mute = new Color(0.588f, 0.565f, 0.737f, 1f);          // #9690BC 작은 글
    public Color violet = new Color(0.357f, 0.247f, 0.816f, 1f);        // #5B3FD0 「메뉴 · 주문」 · 고른 칩
    public Color pink = new Color(1f, 0.361f, 0.576f, 1f);              // #FF5C93 결제 · 담기 · 장바구니 띠
    public Color pinkText = new Color(1f, 0.494f, 0.667f, 1f);          // #FF7EAA 분홍 글
    public Color gold = new Color(0.949f, 0.765f, 0.361f, 1f);          // #F2C35C 단골 · 큰 번호
    public Color goldInk = new Color(0.137f, 0.102f, 0.290f, 1f);       // #231A4A 금색 위 글
    public Color ok = new Color(0.435f, 0.827f, 0.627f, 1f);            // #6FD3A0 사장님 확인 ✓
    public Color no = new Color(1f, 0.541f, 0.651f, 1f);                // #FF8AA6 품절 · 취소
    public Color yellowBox = new Color(0.227f, 0.188f, 0.086f, 1f);     // 노란 결과 칸 바탕 (D2)
    public Color yellowInk = new Color(0.969f, 0.871f, 0.612f, 1f);     // 노란 결과 칸 글
    public Color dim = new Color(0f, 0f, 0f, 0.55f);                    // 아래 시트 뒤 어둡게
    public Color chipOn = Color.white;                                  // 고른 분류 칩
    public Color chipOnInk = new Color(0.067f, 0.067f, 0.067f, 1f);

    // ============================================================
    // 글자 크기 (캔버스 단위 · 앱 최소 38)
    // ============================================================
    [Header("글자 크기")]
    public int titleSize = 58;
    public int headSize = 52;
    public int bodySize = 46;
    public int subSize = 40;
    public int smallSize = 38;
    public int priceSize = 48;
    public int ctaSize = 50;
    public int bigNumSize = 260;
    public int bellTitleSize = 84;

    // ============================================================
    // 칸 크기 (캔버스 단위)
    // ============================================================
    [Header("칸 크기")]
    [Tooltip("화면 좌우 여백")] public float side = 60f;
    [Tooltip("머리줄(‹ 제목) 높이 — 위 안전영역은 따로 더한다")] public float headerH = 190f;
    [Tooltip("뒤로(‹) 누름 칸")] public float backSize = 150f;
    [Tooltip("묶음 사이")] public float gap = 36f;
    [Tooltip("줄 사이")] public float rowGap = 18f;
    [Tooltip("묶음 칸 안쪽 여백")] public float cardPad = 44f;
    [Tooltip("묶음 칸 모서리")] public float cardRadius = 44f;
    [Tooltip("아래 큰 버튼 높이")] public float ctaH = 160f;
    [Tooltip("아래 큰 버튼 모서리")] public float ctaRadius = 44f;
    [Tooltip("작은 버튼 높이")] public float buttonH = 120f;
    [Tooltip("분류 · 옵션 칩 높이")] public float chipH = 100f;
    [Tooltip("칩 좌우 여백")] public float chipPad = 40f;
    [Tooltip("메뉴 줄 사진 한 변")] public float thumb = 190f;
    [Tooltip("메뉴 줄 사진 모서리")] public float thumbRadius = 36f;
    [Tooltip("메뉴판 줄 사진 한 변 — 왼쪽 · 줄 높이만큼 큼직하게 (12-05 대표님)")] public float menuThumb = 250f;
    [Tooltip("메뉴판 줄 위아래 여백 — 사진이 줄을 거의 채운다")] public float menuRowPad = 10f;
    [Tooltip("메뉴판 줄 오른쪽 「담기」 버튼 높이")] public float addH = 96f;
    [Tooltip("「담기」 버튼 좌우 여백")] public float addPad = 40f;
    [Tooltip("메뉴판 분류 상자 — 이름 줄 아래 여백")] public float catHeadGap = 6f;
    [Tooltip("분류를 꾸욱 잡아 끄는 동안 그 상자 진하기")] [Range(0.2f, 1f)] public float sortAlpha = 0.6f;
    [Tooltip("메뉴 줄을 꾸욱 누른 뒤 이만큼(화면 짧은 변 비율) 움직이면 끌기 — 덜 움직이고 놓으면 편집 시트 (12-06)")] public float itemDragSlop = 0.02f;
    [Tooltip("「담기」 옵션 창 — 옵션 칸 최대 높이 (화면 높이 비율 · 넘으면 그 안에서 굴린다)")] [Range(0.2f, 0.8f)] public float optionSheetMaxH = 0.5f;
    [Tooltip("받을 시간 바퀴 — 줄 하나 높이 (12-06 시간 단위로 굴려 고르기)")] public float wheelRowH = 120f;
    [Tooltip("노란 · 금색 안내 띠 글자 크기 (12-06 대표님 「여백없도록 글자 좀 키우고」)")] public int bandSize = 46;
    [Tooltip("안내 띠 위아래 여백 (묶음 칸 안쪽 여백 배)")] public float bandPadK = 0.5f;
    [Tooltip("안내 띠 — 글자가 줄 칸 가운데보다 이만큼(글자 크기 배) 아래에 그려진다. 위 여백에서 덜고 아래에 더해 글자를 띠 가운데로 (12-06 실측 0.06)")] public float bandInkK = 0.06f;
    [Tooltip("사진 크게 보기 창 — 화면 좌우 여백")] public float photoModalSide = 50f;
    [Tooltip("사진 크게 보기 창 — 최대 높이 (화면 비율)")] [Range(0.3f, 0.95f)] public float photoModalMaxH = 0.72f;
    [Tooltip("사진 크게 보기 창 — 오른쪽 위 X 한 변")] public float photoCloseSize = 110f;
    [Tooltip("메뉴 상세 사진 높이")] public float heroH = 900f;
    [Tooltip("메뉴판 맨 위 사진 띠 높이 (가게 사진 + 메뉴 대표 사진)")] public float menuHeroH = 720f;
    [Tooltip("아래에서 올라오는 화면(메뉴판) 위로 남기는 틈 — 위 안전영역은 따로 더한다")] public float risePageTop = 90f;
    [Tooltip("개수 단추 높이")] public float stepperH = 100f;
    [Tooltip("개수 단추 한 칸 폭")] public float stepperCell = 110f;
    [Tooltip("체크 칸 한 변")] public float checkSize = 64f;
    [Tooltip("아래 띠 · 버튼 줄 아래 여백 (아래 안전영역은 따로 더한다)")] public float bottomPad = 40f;
    [Tooltip("화면이 밀려 들어오는 시간(초)")] public float slideTime = 0.28f;
    [Tooltip("아래 시트(확인 · 쿠폰) 최대 높이 비율")] [Range(0.3f, 0.95f)] public float sheetMax = 0.8f;

    // ============================================================
    // 가게 창 새 버튼 (B2)
    // ============================================================
    [Header("가게 창 버튼 (B2)")]
    [Tooltip("알약 높이 (12-05 만든 사람 줄 자리에 들며 104 → 92 — 이름과 사진 사이에 여유 있게)")] public float windowPillH = 92f;
    [Tooltip("알약 사이")] public float windowPillGap = 28f;
    [Tooltip("알약 좌우 여백")] public float windowPillPad = 50f;
    [Tooltip("알약 글자 (12-06 대표님 「'메뉴/주문' 버튼 내에 있는 글자 사이즈를 조금 키워줘」 42 → 48)")] public int windowPillFont = 48;
    [Tooltip("세로 화면에서 알약 아래끝과 사진 위끝 사이 최소 (12-05 대표님 「사진을 가리니까」 — 알약은 만든 사람 줄 자리에 들고 사진 위로는 내려가지 않는다)")] public float windowPillPhotoGap = 16f;
    [Tooltip("세로 화면에서 알약이 이름과 사진 사이 가운데로 갈 때 만든 사람 줄 칸 가운데에서 벗어나도 되는 만큼 (위아래)")] public float windowPillDrift = 40f;
    [Tooltip("알약이 나타나는 시간(초) — 깜박임 없이 살짝")] public float windowPillFade = 0.45f;

    // ============================================================
    // 주문 알약 (어디서든 보이는 진행 중 주문 · B9)
    // ============================================================
    [Header("주문 알약")]
    public float orderPillH = 96f;
    public int orderPillFont = 40;
    public float orderPillPad = 40f;
    [Tooltip("진행 중 주문을 다시 묻는 간격(초) — 앱을 보는 동안만")] public float pollEvery = 6f;
    [Tooltip("진행 중 주문이 없을 때 다시 묻는 간격(초) — 0 이면 묻지 않는다 (주문하거나 알림이 올 때만 다시 본다)")] public float idlePollEvery = 0f;
    [Tooltip("결제창에서 돌아오기를 기다리는 동안 결제가 끝났는지 묻는 간격(초)")] public float payCheckEvery = 3f;
    [Tooltip("「매장에서」를 골랐는데 가게에서 이만큼(m) 넘게 떨어져 있으면 포장을 권한다 (막지는 않는다)")] public float farMeters = 100f;

    // ============================================================
    // 「담기」 · 장바구니 (12-08 대표님 「'담기' 버튼 눌렀을 때 뭔가 버튼 색이 바뀌면서 애니메이션으로 완료됐다는 내용 … 해당 메뉴가 담기는 느낌의 애니메이션 · 취소버튼 조금 커도」)
    // ============================================================
    [Header("「담기」 · 장바구니 (12-08)")]
    [Tooltip("「담기」를 누른 뒤 버튼 바탕 — 담았다는 표시")] public Color addedBg = new Color(0.435f, 0.827f, 0.627f, 1f);   // #6FD3A0
    [Tooltip("「✓ 담았어요」 글")] public Color addedInk = new Color(0.067f, 0.067f, 0.067f, 1f);
    [Tooltip("버튼 색이 바뀌는 시간(초)")] public float addedFade = 0.25f;
    [Tooltip("「✓ 담았어요」로 머무는 시간(초)")] public float addedHold = 1.1f;
    [Tooltip("담은 메뉴 사진이 아래 장바구니 띠로 날아가는 그림 한 변")] public float flySize = 150f;
    [Tooltip("날아가는 시간(초)")] public float flyTime = 0.6f;
    [Tooltip("날아가며 위로 솟는 높이")] public float flyArc = 260f;
    [Tooltip("다 날아갔을 때 크기 (처음 = 1)")] [Range(0.1f, 1f)] public float flyEndScale = 0.35f;
    [Tooltip("사진이 닿을 때 장바구니 띠가 부풀었다 돌아오는 정도")] public float cartPulse = 0.045f;
    [Tooltip("장바구니 띠가 부풀었다 돌아오는 시간(초)")] public float cartPulseTime = 0.32f;
    [Tooltip("「주문하기」 오른쪽 「취소」 버튼 최소 폭")] public float cartCancelW = 230f;
    [Tooltip("「취소」 글자 크기")] public int cartCancelSize = 50;

    // ============================================================
    // 진동벨 (B10)
    // ============================================================
    [Header("진동벨 (B10)")]
    [Tooltip("울리는 시간(초)")] public float bellRingFor = 30f;
    [Tooltip("진동 간격(초)")] public float bellEvery = 1f;
    [Tooltip("「받았어요」가 없으면 다시 울리기까지(초)")] public float bellAgainAfter = 300f;
    public AudioClip bellSound;
}
