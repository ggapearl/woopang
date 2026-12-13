using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 반려동물 인증 창 (12-01 대표님) — 한 창 안에서 차례로:
///   소개(「인증 / 나중에」) → 스캐너(QR 스캐너처럼 네모 안에 우리 아이를 비추면 알아본다) → 소개 쓰기(이름 · 나이 · 성별 · 에피소드 10자 이상) → 완료.
/// 12-13 완료 창 대신 바로 「나의 반려동물」 카드가 보물찾기 축하처럼 짜잔 + 「우리 아이의 견BTI가 도착했어요」 (R0926PetReveal · Arrive). 소개 쓰기는 이름 · 나이 한 줄.
/// 프로필 편집의 「나의 반려동물」은 인증한 내용 카드 + 내 아이디 QR 스티커 (MyPet).
/// 12-12 닮은 견종 카드 — 카드에 닮은 견종 위 셋(「푸들 48%」 막대) · 오른쪽 위 공유 단추(ShareCard → /api/pet/share → woopang.com/pet/&lt;토큰&gt; · 카톡 미리보기 카드) ·
///        인증 완료 창에 「푸들을 48% 닮았어요」 한 줄. 견종은 서버가 인증 사진으로 셈한다(pet_verify.breeds_of). 새 글은 한국어만 (CLAUDE.md 번역 규칙).
/// 서버: /api/pet/scan (알아보기만 · 저장 안 함) · /api/pet/verify (사진 + 칸 → 인증) · /api/pet/photo · /api/profile/share (QR) — server/pet_verify.py.
/// 스캔하는 동안은 메인 화면(도크 · 칩 · AR 물체)을 감추고 카메라 그림만 — 네모 안 그림을 그대로 잘라 보낸다.
/// 오브젝트 · 연결은 Redesign0926ApplyPetModal 이 만든다.
/// </summary>
public class R0926PetModal : MonoBehaviour
{
    private enum Step { None, Intro, Scan, Form, Done, MyPet }

    [Header("창")]
    [SerializeField] private GameObject panel;
    [SerializeField] private CanvasGroup panelGroup;
    [Tooltip("메인 캔버스의 CanvasGroup — 스캔 · 소개 쓰기 동안 감춘다 (이 창은 ignoreParentGroups)")]
    [SerializeField] private CanvasGroup mainGroup;
    [SerializeField] private R0926PetGate gate;
    [Tooltip("소개 쓰기 · 나의 반려동물 카드의 가장 큰 폭 — 가로 화면에서 가운데로 모은다")]
    [SerializeField] private float cardMaxWidth = 1400f;
    [SerializeField] private RectTransform[] wideCards;
    [Tooltip("가운데 대화상자 카드 (소개 · 완료) — 화면이 낮으면(가로) 줄여 담는다")]
    [SerializeField] private RectTransform[] fitCards;
    [SerializeField] private float fitMargin = 60f;

    [Header("소개 (인증 / 나중에)")]
    [SerializeField] private GameObject intro;
    [SerializeField] private Text introTitle;
    [SerializeField] private Text introBody;
    [SerializeField] private Text goLabel;
    [SerializeField] private RectTransform paw;

    [Header("스캐너")]
    [SerializeField] private GameObject scan;
    [SerializeField] private RectTransform scanRoot;
    [SerializeField] private RectTransform window;
    [Tooltip("네모 밖 어둡게 — 위 · 아래 · 왼쪽 · 오른쪽")]
    [SerializeField] private RectTransform[] shades;
    [SerializeField] private RectTransform sweep;
    [Tooltip("모서리 · 훑는 빛 — 사진을 찍는 한 프레임은 감춘다")]
    [SerializeField] private CanvasGroup deco;
    [SerializeField] private RectTransform[] corners;
    [SerializeField] private Image[] cornerImages;
    [SerializeField] private RawImage freeze;
    [SerializeField] private Image flash;
    [SerializeField] private Text scanStatus;
    [Tooltip("네모 한 변의 가장 큰 길이")]
    [SerializeField] private float windowMax = 1240f;   // 12-07 대표님 「스캐너 사이즈 더 크면 좋을 것 같아」 1000 → 1240 (꺾쇠 틀 포함 1320 · 화면 폭 1440 에서 양옆 60)
    [Tooltip("네모 위아래로 남길 자리 (제목 · 안내 · 나중에)")]
    [SerializeField] private float windowReserve = 620f;
    [SerializeField] private float windowSideMargin = 80f;   // 꺾쇠 틀이 네모보다 40 크다 — 틀 바깥으로 40 은 남긴다
    [Tooltip("훑는 빛 한 번(위→아래) 걸리는 초 — 12-07 대표님 「위아래 왔다갔다하는 애니메이션 천천히」 1.8 → 3.6")]
    [SerializeField] private float sweepSeconds = 3.6f;
    [SerializeField] private Color cornerIdle = new Color(1f, 0.831f, 0.231f, 1f);    // #FFD43B
    [SerializeField] private Color cornerHit = new Color(0.914f, 0.118f, 0.388f, 1f); // #E91E63

    [Header("스캐너 틀 — 인디케이터처럼 (12-07)")]
    [Tooltip("네모 꺾쇠 틀 (r0926_scan_frame 9분할 · 둘레 옅은 그림자) — 예전 모서리 넷(곡선이 어긋나 계단처럼 보였다) 대신. 알아보는 상태 색으로 칠한다")]
    [SerializeField] private Image frame;
    [Tooltip("찍는 요령 한 줄 (제목 아래)")]
    [SerializeField] private Text guide;
    [Tooltip("처음 · 찾는 중 — 흰색")]
    [SerializeField] private Color frameIdle = Color.white;
    [Tooltip("잘 안될 때 — 회색")]
    [SerializeField] private Color frameMiss = new Color(0.604f, 0.627f, 0.651f, 1f);   // #9AA0A6
    [Tooltip("애매할 때 — 노란색")]
    [SerializeField] private Color frameMaybe = new Color(1f, 0.831f, 0.231f, 1f);      // #FFD43B
    [Tooltip("잘됐을 때 — 파스텔 짙은 녹색")]
    [SerializeField] private Color frameGood = new Color(0.322f, 0.718f, 0.533f, 1f);   // #52B788
    [Tooltip("훑는 빛 — 틀 색에 곱하는 진하기")]
    [SerializeField] private float sweepAlpha = 0.85f;
    [Tooltip("이만큼 연달아 못 알아봐야 회색 (부족한 점이 보이면 바로)")]
    [SerializeField] private int missToGray = 2;
    [Tooltip("기준엔 못 미쳐도 이보다 높으면 애매 — 서버가 level 을 안 보낼 때 (서버 MAYBE_MIN 과 같게)")]
    [SerializeField] private float maybeScore = 0.12f;

    [Header("스캔 설정")]
    [Tooltip("알아보기용으로 보내는 사진 한 변 (px)")]
    [SerializeField] private int scanSize = 360;
    [Tooltip("인증에 쓰는 사진 한 변 (px)")]
    [SerializeField] private int finalSize = 720;
    [Tooltip("알아보기 사이 쉬는 시간 (초)")]
    [SerializeField] private float scanGap = 0.6f;
    [Tooltip("연달아 몇 번 알아보면 찍나")]
    [SerializeField] private int needHits = 2;
    [Tooltip("이만큼 못 알아보면 비추는 요령을 알려 준다 (초)")]
    [SerializeField] private float hintAfter = 20f;

    [Header("소개 쓰기")]
    [SerializeField] private GameObject form;
    [SerializeField] private CanvasGroup formGroup;
    [SerializeField] private ScrollRect formScroll;
    [SerializeField] private RawImage formPhoto;
    [SerializeField] private Text speciesLabel;
    [SerializeField] private InputField nameInput;
    [SerializeField] private InputField ageInput;
    [SerializeField] private InputField episodeInput;
    [SerializeField] private RectTransform genderArea;
    [SerializeField] private Image[] genderChips;     // 0 남아 · 1 여아
    [SerializeField] private Text[] genderLabels;
    [SerializeField] private Text episodeCount;
    [SerializeField] private Text formMessage;
    [SerializeField] private Image saveImage;
    [SerializeField] private Text saveLabel;
    [SerializeField] private R0926EditMark editMark;

    [Header("완료")]
    [SerializeField] private GameObject done;
    [SerializeField] private RectTransform doneCheck;
    [SerializeField] private Text doneName;
    [Tooltip("완료 창이 스스로 닫히기까지 (초) — 0 이면 「확인」을 눌러야")]
    [SerializeField] private float doneAutoClose = 6f;

    [Header("나의 반려동물")]
    [SerializeField] private GameObject myPet;
    [SerializeField] private Text myTitle;
    [Tooltip("내 카드에만 보이는 것 — 다시 인증하기 · 오른쪽 위 공유 (남의 카드에서는 끈다). 12-12 저녁 QR 칸은 꺼 두어 빠졌다")]
    [SerializeField] private GameObject[] mineOnly;
    [SerializeField] private ScrollRect myScroll;
    [SerializeField] private RawImage myPhoto;
    [SerializeField] private Text myName;
    [SerializeField] private Text myFacts;
    [SerializeField] private Text myEpisode;
    [SerializeField] private Text myId;
    [SerializeField] private R0926PetMark myIdMark;
    [SerializeField] private RawImage myQr;
    [SerializeField] private Text myQrNote;

    [Header("닮은 견종 (12-12)")]
    [Tooltip("닮은 견종 묶음 — 견종을 아직 모르면 감춘다")]
    [SerializeField] private GameObject breedBox;
    [SerializeField] private Text breedTitle;
    [SerializeField] private GameObject[] breedRows;
    [SerializeField] private Text[] breedNames;
    [SerializeField] private Text[] breedPcts;
    [Tooltip("막대 채움 — 오른쪽 끝(anchorMax.x)을 % 로")]
    [SerializeField] private RectTransform[] breedFills;
    [Tooltip("막대가 아무리 짧아도 이만큼은 보이게 (0~1)")]
    [SerializeField] private float breedFillMin = 0.03f;
    [Tooltip("「닮은 견종 카드 공유」 단추 글 (12-12 오른쪽 위 그림 단추로 옮겨 비어 있다)")]
    [SerializeField] private Text shareLabel;
    [Tooltip("오른쪽 위 공유 단추 그림 — 카드를 만드는 동안 옅게 (12-12 대표님 「우측상단에 공유버튼」)")]
    [SerializeField] private Graphic shareIcon;
    [Tooltip("완료 창 — 「푸들을 48% 닮았어요」 (견종을 모르면 비운다)")]
    [SerializeField] private Text doneBreed;
    /// <summary>성격 카드 한 장 — 닮은 견종 + 이름 · 나이 · 에피소드로 고른 카드 이름 · 태그 · 한마디 · 성격 · 키우기 (12-12, 뒷면 없이 바로)</summary>
    [UnityEngine.Serialization.FormerlySerializedAs("petBack")]
    [SerializeField] private R0926PetCard petCard;
    [Tooltip("완료 창 — 프로필에서 카드를 공유하라는 안내 (견종을 모르면 비운다)")]
    [SerializeField] private Text doneShareHint;
    [Tooltip("인증 직후 카드 짜잔 (12-13) — 있으면 완료 창 대신 「나의 반려동물」 카드가 보물찾기 축하처럼 솟는다. 비우면 예전 완료 창")]
    [SerializeField] private R0926PetReveal reveal;

    public const int NameMax = 20, EpisodeMin = 10, EpisodeMax = 300, AgeMax = 40;   // 서버 pet_verify.py 와 같게
    private const string ScanPath = "/api/pet/scan", VerifyPath = "/api/pet/verify";

    private static readonly Color ChipOn = new Color(0.914f, 0.118f, 0.388f, 1f);
    private static readonly Color ChipOff = new Color(1f, 1f, 1f, 0.08f);
    private static readonly Color InkOn = Color.white;
    private static readonly Color InkOff = new Color(0.549f, 0.584f, 0.616f, 1f);
    private static readonly Color Warn = new Color(1f, 0.55f, 0.66f, 1f);

    private Step step;
    private R0926PetGate.Reason reason;
    private int session;
    private bool worldHidden;
    private Camera hiddenCam;
    private int savedMask;
    private bool pendingLogin;
    private float pendingAt;
    private string species = "";
    private int gender = -1;
    private byte[] photoJpg;
    private Texture2D photoTex, myPhotoTex, qrTex;
    private int qrFor;
    private string photoFor = "";   // myPhotoTex 가 누구 아이 사진인지 (내 것이면 "")
    private bool cardBusy;
    private bool saving;
    private bool shareBusy;
    private float sweepT0, flashT0 = -9f, popT0 = -9f;
    private bool hitLook;
    private enum Look { Idle, Miss, Maybe, Good }
    private Look look;
    private Image sweepImage;
    private Coroutine doneClose;
    private bool arrived;   // 인증 직후 짜잔 카드 — 닫을 때 「이제 다 쓸 수 있어요」 알림 (카드 위 안내 줄과 겹치지 않게 메인 화면으로 돌아갈 때)

    public bool Showing => panel != null && panel.activeSelf;
    /// <summary>인증 창에서 「로그인하고 인증하기」를 눌러 로그인을 기다린다 — 로그인되면 바로 스캐너 (R0926PetGate 가 권유 창을 따로 띄우지 않게)</summary>
    public bool PendingAfterLogin => pendingLogin && Time.unscaledTime - pendingAt < 600f;

    // ── 열기 · 닫기 ──

    public void Open(R0926PetGate.Reason why)
    {
        if (why == R0926PetGate.Reason.Profile && R0926PetGate.Verified) { OpenMyPet(); return; }
        reason = why;
        bool loggedIn = R0926PetGate.LoggedIn;
        if (introTitle != null)
            introTitle.text = why == R0926PetGate.Reason.Blocked
                ? L("반려동물 인증해야 사용 가능해요", "Pet verification required", "ペット認証が必要です", "需要宠物认证", "Verifica tu mascota primero")
                : L("반려동물 인증", "Pet verification", "ペット認証", "宠物认证", "Verificación de mascota");
        if (introBody != null)
            introBody.text = why == R0926PetGate.Reason.Blocked
                ? L("추가 · 보물찾기 · 메세지는\n반려동물 인증 후에 쓸 수 있어요.\n카메라로 우리 아이를 비추면 바로 인증돼요.",
                    "Add · Treasure hunt · Messages\nopen after pet verification.\nPoint your camera at your pet to verify.",
                    "追加・宝探し・メッセージは\nペット認証後に使えます。\nカメラでペットを映すとすぐ認証されます。",
                    "添加 · 寻宝 · 消息\n需完成宠物认证后才能使用。\n用相机对准你的宠物即可认证。",
                    "Añadir · Búsqueda del tesoro · Mensajes\nse activan al verificar tu mascota.\nApunta la cámara a tu mascota y listo.")
                : L("우팡은 반려인과 반려동물이 함께하는 공간이에요.\n카메라로 우리 아이를 비추면 바로 인증되고\n추가 · 보물찾기 · 메세지가 열려요.",
                    "Woopang is a space for pets and their people.\nPoint your camera at your pet to verify\nand unlock Add · Treasure hunt · Messages.",
                    "ウーパンはペットと飼い主が一緒に過ごす場所です。\nカメラでペットを映すとすぐ認証され\n追加・宝探し・メッセージが使えます。",
                    "Woopang 是宠物和主人共同的空间。\n用相机对准你的宠物即可完成认证\n并解锁添加 · 寻宝 · 消息。",
                    "Woopang es un espacio para mascotas y sus dueños.\nApunta la cámara a tu mascota para verificarla\ny desbloquea Añadir · Búsqueda del tesoro · Mensajes.");
        if (goLabel != null)
            goLabel.text = loggedIn
                ? L("인증하기", "Verify", "認証する", "去认证", "Verificar")
                : L("로그인하고 인증하기", "Sign in & verify", "ログインして認証", "登录并认证", "Entra y verifica");
        ClearForm();
        Show(Step.Intro);
    }

    // 새로 여는 인증 — 쓰던 칸 · 찍은 사진을 비운다 (다시 찍기 · 다시 인증은 그대로 둔다)
    private void ClearForm()
    {
        if (nameInput != null) nameInput.text = "";
        if (ageInput != null) ageInput.text = "";
        if (episodeInput != null) episodeInput.text = "";
        gender = -1;
        photoJpg = null;
        species = "";
    }

    /// <summary>프로필 편집 「나의 반려동물」 — 인증했으면 카드, 아니면 인증 창</summary>
    public void OpenMyPet()
    {
        if (!R0926PetGate.Verified || R0926PetGate.Pet == null) { Open(R0926PetGate.Reason.Profile); return; }
        reason = R0926PetGate.Reason.Profile;
        Show(Step.MyPet);
        FillMyPet();
    }

    /// <summary>
    /// 아이디 옆 노란 인장 — 그 사람의 반려동물 카드 (12-03 대표님 「그거 누르면 해당 '반려동물 카드' 를 볼 수 있도록」).
    /// 내 것이면 「나의 반려동물」(QR 스티커 · 다시 인증). 남의 것은 서버 /api/pet/card (로그인한 사람만).
    /// </summary>
    public void OpenCard(string userId, string username)
    {
        var lm = LoginManager.Instance;
        bool mine = string.IsNullOrEmpty(userId) || (lm != null && lm.IsLoggedIn && lm.CurrentUserId.ToString() == userId);
        if (mine) { OpenMyPet(); return; }
        if (!R0926PetGate.LoggedIn) { if (lm != null) lm.ShowLoginRequirementPopup(); return; }
        if (cardBusy) return;
        StartCoroutine(CardJob(userId, username ?? ""));
    }

    private IEnumerator CardJob(string userId, string username)
    {
        cardBusy = true;
        long code = 0; JSONNode j = null;
#if UNITY_EDITOR
        if (EditorCard != null) { yield return null; var r = EditorCard(userId); code = r.Item1; try { j = JSON.Parse(r.Item2); } catch (Exception) { j = null; } }
        else
#endif
            yield return R0926HuntApi.Get("/api/pet/card?user_id=" + UnityWebRequest.EscapeURL(userId), (c, n) => { code = c; j = n; });
        cardBusy = false;
        var pet = code == 200 && j != null ? j["pet"] : null;
        if (pet == null || pet.IsNull || Str(pet["name"]).Length == 0)
        {
            Toast(code == 404
                ? L("반려동물 카드가 아직 없어요", "No pet card yet", "ペットカードはまだありません", "还没有宠物卡片", "Aún no hay tarjeta de mascota")
                : L("반려동물 카드를 불러오지 못했어요", "Couldn't load the pet card", "ペットカードを読み込めませんでした", "无法加载宠物卡片", "No se pudo cargar la tarjeta de mascota"));
            yield break;
        }
        if (Showing && step != Step.MyPet) yield break;   // 그사이 인증 창이 떴다 — 덮지 않는다
        reason = R0926PetGate.Reason.Profile;
        Show(Step.MyPet);
        FillCard(pet, username, userId);
    }

    /// <summary>「나중에」 · 뒤로가기</summary>
    public void Later()
    {
        Feedback();
        bool hint = step == Step.Intro && reason == R0926PetGate.Reason.Auto;
        Close();
        if (hint) Toast(L("추가 · 보물찾기 · 메세지는 반려동물 인증 후에 쓸 수 있어요",
            "Add · Treasure hunt · Messages open after pet verification",
            "追加・宝探し・メッセージはペット認証後に使えます",
            "添加 · 寻宝 · 消息需完成宠物认证后才能使用",
            "Añadir · Búsqueda del tesoro · Mensajes se activan al verificar tu mascota"));
    }

    public void Close()
    {
        bool hint = arrived && step == Step.MyPet;
        arrived = false;
        session++;
        saving = false;
        if (doneClose != null) { StopCoroutine(doneClose); doneClose = null; }
        HideWorld(false);
        step = Step.None;
        if (panel != null) panel.SetActive(false);
        if (editMark != null) editMark.Clear();
        if (hint) Toast("인증 완료! 이제 추가 · 보물찾기 · 메세지를 쓸 수 있어요", true);
    }

    private void OnDisable()
    {
        HideWorld(false);
    }

    private void Show(Step s)
    {
        session++;
        step = s;
        arrived = false;
        if (reveal != null) reveal.Stop();   // 다시 열면 늘 그대로의 카드 (짜잔은 Arrive 가 Show 뒤에 튼다)
        if (panel != null && !panel.activeSelf)
        {
            panel.SetActive(true);
            if (panelGroup != null) panelGroup.alpha = 0f;
        }
        if (intro != null) intro.SetActive(s == Step.Intro);
        if (scan != null) scan.SetActive(s == Step.Scan);
        if (form != null) form.SetActive(s == Step.Form);
        if (done != null) done.SetActive(s == Step.Done);
        if (myPet != null) myPet.SetActive(s == Step.MyPet);
        HideWorld(s == Step.Scan || s == Step.Form);
        popT0 = Time.unscaledTime;
    }

    // ── 인증하기 ──

    /// <summary>「인증하기」 — 로그인 전이면 로그인부터 (로그인되면 R0926PetGate 가 AfterStatus 로 이어 준다)</summary>
    public void Go()
    {
        Feedback();
        if (!R0926PetGate.LoggedIn)
        {
            pendingLogin = true;
            pendingAt = Time.unscaledTime;
            Close();
            var lm = LoginManager.Instance;
            if (lm != null) lm.ShowLoginRequirementPopup();
            return;
        }
        StartScan();
    }

    /// <summary>로그인 · 상태 받기가 끝났다 (R0926PetGate) — 「로그인하고 인증하기」로 왔으면 이어서</summary>
    public void AfterStatus()
    {
        if (!PendingAfterLogin) { pendingLogin = false; return; }
        pendingLogin = false;
        if (R0926PetGate.Verified) { Toast(L("이미 반려동물 인증을 마친 계정이에요", "This account is already pet-verified", "このアカウントはペット認証済みです", "该账号已完成宠物认证", "Esta cuenta ya verificó su mascota")); return; }
        StartScan();
    }

    public void StartScan()
    {
        if (!R0926PetGate.LoggedIn) { Go(); return; }
        Show(Step.Scan);
        ResetScan();
        StartCoroutine(ScanJob(session));
    }

    private void ResetScan()
    {
        hitLook = false;
        look = Look.Idle;
        sweepT0 = Time.unscaledTime;
        if (freeze != null) { freeze.texture = null; freeze.gameObject.SetActive(false); }
        if (flash != null) { var c = flash.color; c.a = 0f; flash.color = c; }
        if (deco != null) deco.alpha = 1f;
        if (guide != null) guide.text = GuideLine;
        Status(FrameHint());
    }

    private static string FrameHint() => L("네모 안에 우리 아이가 보이게 비춰 주세요", "Fit your pet inside the frame", "枠の中にペットが映るようにしてください", "请让宠物出现在框内", "Encuadra a tu mascota en el marco");

    // 12-07 대표님 「강아지를 어떻게 찍어라 등의 간단한 안내 … 인식했을 때랑 안됐을 때 부족한 점 등이 나오는 식」 — 새 문구는 한국어만 (CLAUDE.md 번역 규칙)
    private const string GuideLine = "밝은 곳에서 · 얼굴이 정면으로 · 몸까지 네모 안에";

    /// <summary>못 알아봤을 때 부족한 점 — 서버 tips(dark · bright · blur) 첫 번째. 없으면 ""</summary>
    private static string TipText(JSONNode tips)
    {
        string t = tips != null && tips.IsArray && tips.Count > 0 ? tips[0].Value : "";
        switch (t)
        {
            case "dark": return "조금 어두워요 — 더 밝은 곳에서 비춰 주세요";
            case "bright": return "빛이 너무 세요 — 그늘진 곳에서 비춰 주세요";
            case "blur": return "흐릿해요 — 폰을 잠깐 멈추고 우리 아이에게 초점을 맞춰 주세요";
            // 12-07 — 서버가 RT-DETR(오픈소스 위치 찾기)로 찾은 자리 · 크기
            case "far": return "조금 더 가까이 와 주세요 — 우리 아이가 네모를 채우게";
            case "close": return "너무 가까워요 — 조금 뒤로 가서 몸까지 보이게 해 주세요";
            case "center": return "우리 아이를 네모 가운데로 비춰 주세요";
            default: return "";
        }
    }

    private IEnumerator ScanJob(int s)
    {
        int hits = 0, misses = 0;
        string last = "";
        float began = Time.unscaledTime;
        yield return new WaitForSecondsRealtime(0.5f);   // 메인 화면이 감춰진 뒤의 카메라 그림부터
        while (s == session && step == Step.Scan)
        {
            byte[] jpg = null;
            yield return Grab(scanSize, false, (b, t) => jpg = b);
            if (s != session || step != Step.Scan) yield break;
            if (jpg == null) { yield return new WaitForSecondsRealtime(scanGap); continue; }

            long code = 0; JSONNode j = null; bool back = false;
            float sent = Time.unscaledTime;
            StartCoroutine(Ask(ScanPath, jpg, null, 15, (c, n) => { code = c; j = n; back = true; }));
            while (!back)
            {
                if (s != session) yield break;
                if (Time.unscaledTime - sent > 3f && hits == 0) Status(L("알아보는 준비를 하고 있어요 …", "Getting ready to recognize …", "認識の準備をしています …", "正在准备识别 …", "Preparando el reconocimiento …"));
                yield return null;
            }
            if (s != session || step != Step.Scan) yield break;
            if (code == 401) { NeedLogin(); yield break; }

            string pet = code == 200 && j["ok"].AsBool ? Str(j["pet"]) : "";
            if (pet == "dog" || pet == "cat")
            {
                hits = pet == last ? hits + 1 : 1;
                last = pet;
                misses = 0;
                hitLook = true;
                look = Look.Good;
                if (hits >= needHits) { yield return Capture(s, pet); yield break; }
                Status(pet == "dog"
                    ? L("강아지 같아요 — 그대로 잠깐만요", "Looks like a dog — hold still", "犬のようです — そのままお待ちください", "看起来是狗狗 — 请保持不动", "Parece un perro — no te muevas")
                    : L("고양이 같아요 — 그대로 잠깐만요", "Looks like a cat — hold still", "猫のようです — そのままお待ちください", "看起来是猫咪 — 请保持不动", "Parece un gato — no te muevas"));
            }
            else
            {
                hits = 0;
                misses++;
                hitLook = false;
                // 틀 색 — 애매하면 노랑 · 부족한 점이 보이거나 연달아 못 알아보면 회색 · 첫 한 번은 흰색 그대로 (12-07)
                string level = code == 200 ? Str(j["level"]) : "";
                if (code == 200 && level.Length == 0) level = j["score"].AsFloat >= maybeScore ? "maybe" : "none";   // 예전 서버
                string tip = code == 200 ? TipText(j["tips"]) : "";
                if (code == 503) { look = Look.Miss; Status(L("잠시 뒤 다시 비춰 주세요", "Try again in a moment", "少し待ってからもう一度映してください", "请稍后再试", "Inténtalo en un momento")); }
                else if (code == 0) { look = Look.Miss; Status(NetHint()); }
                else if (level == "maybe") { look = Look.Maybe; Status(tip.Length > 0 ? tip : "거의 다 됐어요 — 조금 더 가까이, 얼굴이 정면으로 보이게 비춰 주세요"); }
                else if (tip.Length > 0) { look = Look.Miss; Status(tip); }
                else
                {
                    look = misses >= missToGray ? Look.Miss : Look.Idle;
                    if (Time.unscaledTime - began > hintAfter) Status(L("밝은 곳에서 얼굴과 몸이 네모 안에 다 들어오게 비춰 주세요", "In good light, fit your pet's face and body in the frame", "明るい場所で顔と体が枠に収まるように映してください", "请在明亮处让宠物的脸和身体都进入框内", "Con buena luz, encuadra cara y cuerpo de tu mascota"));
                    else Status(misses >= missToGray ? "우리 아이가 잘 안 보여요 — 네모 안에 얼굴과 몸이 들어오게 비춰 주세요" : FrameHint());
                }
            }
            yield return new WaitForSecondsRealtime(scanGap);
        }
    }

    // 알아봤다 — 모서리 · 빛을 감춘 깨끗한 한 장을 크게 찍고, 번쩍 · 멈춘 뒤 한 번 더 확인해서 소개 쓰기로
    private IEnumerator Capture(int s, string pet)
    {
        if (deco != null) deco.alpha = 0f;
        byte[] big = null; Texture2D tex = null;
        yield return Grab(finalSize, true, (b, t) => { big = b; tex = t; });
        if (deco != null) deco.alpha = 1f;
        if (s != session) { if (tex != null) Destroy(tex); yield break; }
        if (big == null) { StartCoroutine(ScanJob(s)); yield break; }
        flashT0 = Time.unscaledTime;
        if (freeze != null && tex != null) { freeze.texture = tex; freeze.gameObject.SetActive(true); }
        Status(L("확인하고 있어요 …", "Checking …", "確認しています …", "正在确认 …", "Comprobando …"));

        long code = 0; JSONNode j = null;
        yield return Ask(ScanPath, big, null, 15, (c, n) => { code = c; j = n; });
        if (s != session) { if (tex != null) Destroy(tex); yield break; }
        if (code == 401) { if (tex != null) Destroy(tex); NeedLogin(); yield break; }
        string sure = code == 200 && j["ok"].AsBool ? Str(j["pet"]) : "";
        if (sure != "dog" && sure != "cat")
        {
            if (tex != null) Destroy(tex);
            ResetScan();
            look = Look.Maybe;   // 한 번은 알아봤다 — 애매 (노랑)
            Status(L("다시 비춰 주세요 — 우리 아이가 네모 안에 잘 보이게", "Try again — keep your pet clearly in the frame", "もう一度映してください — ペットが枠の中によく見えるように", "请重新对准 — 让宠物清楚地出现在框内", "Otra vez — que tu mascota se vea bien en el marco"));
            StartCoroutine(ScanJob(s));
            yield break;
        }
        species = sure;
        photoJpg = big;
        if (photoTex != null && photoTex != tex) Destroy(photoTex);
        photoTex = tex;
        Status(sure == "dog"
            ? L("강아지를 찾았어요!", "Found a dog!", "犬を見つけました！", "找到狗狗了！", "¡Encontré un perro!")
            : L("고양이를 찾았어요!", "Found a cat!", "猫を見つけました！", "找到猫咪了！", "¡Encontré un gato!"));
        yield return new WaitForSecondsRealtime(0.7f);
        if (s != session) yield break;
        ShowForm();
    }

    // 네모 안 화면을 그대로 잘라 size 정사각으로 (화면 맨 위 그림 — 메인 화면은 감춰져 카메라 그림 + 이 창의 장식만)
    private IEnumerator Grab(int size, bool keep, Action<byte[], Texture2D> got)
    {
#if UNITY_EDITOR
        if (EditorFrame != null)
        {
            yield return null;
            var eb = EditorFrame();
            Texture2D et = null;
            if (keep && eb != null) { et = new Texture2D(2, 2); et.LoadImage(eb); }
            got(eb, et);
            yield break;
        }
#endif
        yield return new WaitForEndOfFrame();
        var r = ScreenRect(window);
        if (r.width < 16f || r.height < 16f) { got(null, null); yield break; }
        Texture2D full = null, small = null;
        byte[] jpg = null;
        try
        {
            full = new Texture2D((int)r.width, (int)r.height, TextureFormat.RGB24, false);
            full.ReadPixels(r, 0, 0, false);
            full.Apply(false);
            var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32);
            Graphics.Blit(full, rt);
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            small = new Texture2D(size, size, TextureFormat.RGB24, false);
            small.ReadPixels(new Rect(0, 0, size, size), 0, 0, false);
            small.Apply(false);
            RenderTexture.active = prev;
            RenderTexture.ReleaseTemporary(rt);
            jpg = small.EncodeToJPG(85);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[R0926PetModal] 화면 잘라 찍기 실패: " + e.Message);
            jpg = null;
        }
        if (full != null) Destroy(full);
        if ((!keep || jpg == null) && small != null) { Destroy(small); small = null; }
        got(jpg, small);
    }

    private static Rect ScreenRect(RectTransform rt)
    {
        if (rt == null) return Rect.zero;
        var c = new Vector3[4];
        rt.GetWorldCorners(c);   // 화면 덮개 캔버스 — 월드 좌표가 곧 화면 픽셀
        float x0 = Mathf.Clamp(c[0].x, 0, Screen.width), y0 = Mathf.Clamp(c[0].y, 0, Screen.height);
        float x1 = Mathf.Clamp(c[2].x, 0, Screen.width), y1 = Mathf.Clamp(c[2].y, 0, Screen.height);
        return new Rect(Mathf.Round(x0), Mathf.Round(y0), Mathf.Floor(x1 - x0), Mathf.Floor(y1 - y0));
    }

    private IEnumerator Ask(string path, byte[] jpg, Dictionary<string, string> fields, int timeout, Action<long, JSONNode> got)
    {
#if UNITY_EDITOR
        Func<(long, string)> stub = path == ScanPath ? EditorScan : (EditorVerify != null ? () => EditorVerify(fields) : (Func<(long, string)>)null);
        if (stub != null)
        {
            yield return new WaitForSecondsRealtime(0.15f);
            var r = stub();
            JSONNode n = null;
            try { n = JSON.Parse(r.Item2); } catch (Exception) { n = null; }
            got(r.Item1, n ?? new JSONObject());
            yield break;
        }
#endif
        yield return R0926HuntApi.Upload(path, jpg, "pet.jpg", "image/jpeg", fields, got, "image", timeout);
    }

    private void NeedLogin()
    {
        Close();
        var lm = LoginManager.Instance;
        if (lm != null) lm.ShowLoginRequirementPopup();
    }

    // ── 소개 쓰기 ──

    private void ShowForm()
    {
        Show(Step.Form);
        saving = false;
        if (formPhoto != null) formPhoto.texture = photoTex;
        if (speciesLabel != null) speciesLabel.text = SpeciesName(species);
        // 에디터가 한글로 구워 둔 칸 — 기기 언어로 (12-06)
        if (genderLabels != null)
            for (int i = 0; i < genderLabels.Length && i < 2; i++)
                if (genderLabels[i] != null) genderLabels[i].text = GenderName(i == 1);
        if (saveLabel != null) saveLabel.text = SaveWord();
        // 다시 찍어 온 거면 쓰던 칸은 그대로 — 처음이면 비운 채로
        if (formGroup != null) { formGroup.interactable = true; formGroup.alpha = 1f; }
        Say("");
        if (formScroll != null) formScroll.verticalNormalizedPosition = 1f;
        PaintGender();
    }

    /// <summary>「다시 찍기」</summary>
    public void Retake()
    {
        Feedback();
        if (saving) return;
        StartScan();
    }

    public void PickMale() { Feedback(); gender = 0; PaintGender(); }
    public void PickFemale() { Feedback(); gender = 1; PaintGender(); }

    private void PaintGender()
    {
        if (genderChips == null) return;
        for (int i = 0; i < genderChips.Length; i++)
        {
            if (genderChips[i] != null) genderChips[i].color = gender == i ? ChipOn : ChipOff;
            if (genderLabels != null && i < genderLabels.Length && genderLabels[i] != null)
            {
                genderLabels[i].color = gender == i ? InkOn : InkOff;
                genderLabels[i].fontStyle = gender == i ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }

    private static int Letters(string s)
    {
        int n = 0;
        if (s != null) foreach (char ch in s) if (!char.IsWhiteSpace(ch)) n++;
        return n;
    }

    // 「수정 → 저장」 — 채운 칸 테두리 · 저장 버튼 핑크 (11-17 규칙) · 에피소드 글자 수
    private void LateUpdate()
    {
        if (step == Step.Form)
        {
            if (editMark != null)
            {
                bool live = !saving;
                if (nameInput != null) editMark.Set((RectTransform)nameInput.transform, live && nameInput.text.Trim().Length > 0);
                if (ageInput != null) editMark.Set((RectTransform)ageInput.transform, live && ageInput.text.Trim().Length > 0);
                if (episodeInput != null) editMark.Set((RectTransform)episodeInput.transform, live && Letters(episodeInput.text) > 0);
                editMark.Set(genderArea, live && gender >= 0);
            }
            if (episodeCount != null && episodeInput != null)
            {
                int n = Letters(episodeInput.text);
                episodeCount.text = n < EpisodeMin
                    ? string.Format(L("{0}자 · {1}자 이상 써 주세요", "{0} chars · min {1}", "{0}文字 · {1}文字以上書いてください", "{0}字 · 请至少写{1}字", "{0} caracteres · mín. {1}"), n, EpisodeMin)
                    : $"{n} / {EpisodeMax}";
                episodeCount.color = n < EpisodeMin && n > 0 ? Warn : InkOff;
            }
        }
        if (step == Step.Scan) Animate();
        if (step != Step.None) FitCards();
        Pop();
    }

    /// <summary>「인증 완료」 — 칸을 확인하고 사진과 함께 보낸다</summary>
    public void Save()
    {
        Feedback();
        if (saving) return;
        string name = nameInput != null ? nameInput.text.Trim() : "";
        string ageText = ageInput != null ? ageInput.text.Trim() : "";
        string episode = episodeInput != null ? episodeInput.text.Trim() : "";
        if (name.Length == 0) { Say(L("이름을 써 주세요", "Enter a name", "名前を入力してください", "请输入名字", "Escribe un nombre"), nameInput); return; }
        if (name.Length > NameMax) { Say(string.Format(L("이름은 {0}자까지 쓸 수 있어요", "Name can be up to {0} characters", "名前は{0}文字までです", "名字最多{0}个字", "El nombre admite hasta {0} caracteres"), NameMax), nameInput); return; }
        if (!int.TryParse(ageText, out int age) || age < 0 || age > AgeMax) { Say(string.Format(L("나이를 숫자로 써 주세요 (0~{0}살)", "Enter age as a number (0–{0})", "年齢を数字で入力してください (0~{0}歳)", "请用数字填写年龄 (0~{0}岁)", "Escribe la edad en números (0–{0})"), AgeMax), ageInput); return; }
        if (gender < 0) { Say(L("성별을 골라 주세요", "Choose a gender", "性別を選んでください", "请选择性别", "Elige el sexo")); return; }
        if (Letters(episode) < EpisodeMin) { Say(string.Format(L("에피소드를 {0}자 이상 써 주세요", "Write at least {0} characters for the story", "エピソードを{0}文字以上書いてください", "请至少写{0}字的小故事", "Escribe al menos {0} caracteres en la historia"), EpisodeMin), episodeInput); return; }
        if (episode.Length > EpisodeMax) { Say(string.Format(L("에피소드는 {0}자까지 쓸 수 있어요", "Story can be up to {0} characters", "エピソードは{0}文字までです", "小故事最多{0}字", "La historia admite hasta {0} caracteres"), EpisodeMax), episodeInput); return; }
        if (photoJpg == null) { StartScan(); return; }
        var fields = new Dictionary<string, string>
        {
            { "name", name }, { "age", age.ToString() }, { "gender", gender == 0 ? "male" : "female" }, { "episode", episode },
        };
        StartCoroutine(SaveJob(session, fields));
    }

    private IEnumerator SaveJob(int s, Dictionary<string, string> fields)
    {
        saving = true;
        if (formGroup != null) formGroup.interactable = false;
        if (saveLabel != null) saveLabel.text = L("인증하는 중 …", "Verifying …", "認証中 …", "认证中 …", "Verificando …");
        Say("");
        long code = 0; JSONNode j = null;
        yield return Ask(VerifyPath, photoJpg, fields, 60, (c, n) => { code = c; j = n; });
        if (s != session) yield break;
        saving = false;
        if (formGroup != null) formGroup.interactable = true;
        if (saveLabel != null) saveLabel.text = SaveWord();
        if (code == 401) { NeedLogin(); yield break; }
        if (code == 200 && j["ok"].AsBool && j["verified"].AsBool)
        {
            R0926PetGate.MarkVerified(j["pet"]);
            if (editMark != null) editMark.Clear();
            if (reveal != null && myPet != null && R0926PetGate.Pet != null) Arrive();
            else ShowDone(fields["name"], j["pet"]);
            yield break;
        }
        string err = Str(j["error"]), msg = Str(j["message"]);
        if (err == "not_pet" || err == "reused" || err == "image")
        {
            // 사진이 문제 — 스캐너로 돌아가 다시 (쓴 칸은 그대로 둔다)
            StartScan();
            Status(msg.Length > 0 ? msg : L("다시 비춰 주세요", "Try again", "もう一度映してください", "请重新对准", "Inténtalo otra vez"));
            yield break;
        }
        InputField at = err == "name" ? nameInput : err == "age" ? ageInput : err == "episode" ? episodeInput : null;
        if (code == 0) msg = NetHint();
        else if (code == 503 && msg.Length == 0) msg = LaterHint();
        else if (msg.Length == 0) msg = LaterHint();
        Say(msg, at);
    }

    private void Say(string text, InputField at = null)
    {
        if (formMessage != null) { formMessage.text = text; formMessage.color = Warn; }
        if (at != null && formScroll != null && formScroll.content != null)
        {
            // 그 칸이 보이게 — 칸의 위치로 스크롤
            var content = formScroll.content;
            var vp = formScroll.viewport != null ? formScroll.viewport : (RectTransform)formScroll.transform;
            float overflow = content.rect.height - vp.rect.height;
            if (overflow > 1f)
            {
                float fromTop = content.rect.yMax - content.InverseTransformPoint(at.transform.position).y - 200f;
                formScroll.verticalNormalizedPosition = 1f - Mathf.Clamp01(fromTop / overflow);
            }
        }
    }

    // ── 완료 ──

    // 12-13 대표님 「인증 완료되면 바로 축하모션 발생하면서 카드가 짜잔 … '우리 아이의 견BTI가 도착했어요' 라는 안내와 함께」 —
    // 완료 창 없이 바로 「나의 반려동물」 카드가 보물찾기 축하처럼 솟는다. 「이제 다 쓸 수 있어요」는 카드를 닫고 메인 화면으로 돌아갈 때 알림 한 줄로
    // (내려앉을 때 띄우면 알림이 카드 위 안내 줄을 덮는다). 새 글은 한국어만 (번역 규칙)
    private void Arrive()
    {
        Show(Step.MyPet);
        FillMyPet();
        reveal.Play(ArriveLine(), null);
        arrived = true;
    }

    private string ArriveLine()
    {
        if (petCard == null || !petCard.HasBti) return "우리 아이 카드가 도착했어요";
        return IsCat(R0926PetGate.Pet) ? "우리 아이의 냥BTI가 도착했어요" : "우리 아이의 견BTI가 도착했어요";
    }

    private void ShowDone(string name, JSONNode pet)
    {
        Show(Step.Done);
        if (doneName != null) doneName.text = name;
        string line = BreedLine(pet);
        if (doneBreed != null) doneBreed.text = line;
        if (doneShareHint != null) doneShareHint.text = line.Length > 0 ? L("프로필 「나의 반려동물」에서 카드를 공유해 보세요", "Share the card from \"My pet\" in your profile",
            "プロフィールの「マイペット」からカードをシェアしてみてね", "可在个人资料的「我的宠物」中分享卡片", "Comparte la tarjeta desde «Mi mascota» en tu perfil") : "";
        if (doneAutoClose > 0f) doneClose = StartCoroutine(DoneClose(session));
    }

    private IEnumerator DoneClose(int s)
    {
        yield return new WaitForSecondsRealtime(doneAutoClose);
        if (s == session && step == Step.Done) Close();
        doneClose = null;
    }

    /// <summary>완료 창 「확인」</summary>
    public void DoneOk()
    {
        Feedback();
        Close();
    }

    // ── 나의 반려동물 ──

    private void FillMyPet()
    {
        var lm = LoginManager.Instance;
        FillCard(R0926PetGate.Pet, lm != null ? lm.CurrentUsername ?? "" : "", "");
    }

    // owner 가 비면 내 카드 — QR 스티커 · 다시 인증하기까지. 남의 카드는 아이 소개만
    private void FillCard(JSONNode p, string username, string owner)
    {
        if (p == null) return;
        bool mine = string.IsNullOrEmpty(owner);
        string sp = SpeciesName(Str(p["species"]));
        string gd = GenderName(Str(p["gender"]) == "female");
        if (myTitle != null)
            myTitle.text = mine ? L("나의 반려동물", "My pet", "マイペット", "我的宠物", "Mi mascota")
                : username.Length > 0 ? string.Format(L("{0}님의 반려동물", "{0}'s pet", "{0}さんのペット", "{0}的宠物", "Mascota de {0}"), username)
                : L("반려동물 카드", "Pet card", "ペットカード", "宠物卡片", "Tarjeta de mascota");
        if (mineOnly != null) foreach (var g in mineOnly) if (g != null && g.activeSelf != mine) g.SetActive(mine);
        if (myName != null) myName.text = Str(p["name"]);
        if (myFacts != null) myFacts.text = string.Format(L("{0} · {1}살 · {2}", "{0} · {1} yrs · {2}", "{0} · {1}歳 · {2}", "{0} · {1}岁 · {2}", "{0} · {1} años · {2}"), sp, p["age"].AsInt, gd);
        if (myEpisode != null) myEpisode.text = Str(p["episode"]);
        FillBreeds(p);
        if (petCard != null) petCard.Fill(p);
        if (shareLabel != null) shareLabel.text = ShareWord(p);
        if (myScroll != null) myScroll.verticalNormalizedPosition = 1f;
        if (photoFor != owner && myPhotoTex != null) { Destroy(myPhotoTex); myPhotoTex = null; }   // 다른 사람 아이 사진이 잠깐 비치지 않게
        photoFor = owner;
        if (myPhoto != null) { myPhoto.texture = myPhotoTex; myPhoto.color = myPhotoTex != null ? Color.white : new Color(1, 1, 1, 0.06f); }
        string photo = Str(p["photo"]);
        if (photo.Length > 0) StartCoroutine(LoadMyPhoto(session, photo));
        if (!mine) return;

        var lm = LoginManager.Instance;
        if (myId != null) myId.text = username.Length > 0 ? "@" + username : "";
        if (myIdMark != null) myIdMark.SetShown(username.Length > 0);
        int uid = lm != null ? lm.CurrentUserId : 0;
        if (myQr != null)
        {
            bool have = qrTex != null && qrFor == uid;
            myQr.texture = have ? qrTex : null;
            myQr.color = have ? Color.white : new Color(0, 0, 0, 0.06f);
        }
        if (myQrNote != null) myQrNote.text = L("QR 을 찍으면 우팡 앱에서 내 프로필이 열려요", "Scan the QR to open my profile", "QRを読み取るとプロフィールが開きます", "扫描二维码即可打开我的主页", "Escanea el QR para ver mi perfil");
        if (myQr != null && (qrTex == null || qrFor != uid)) StartCoroutine(LoadQr(session, uid));   // QR 칸을 꺼 두면(12-12 저녁) 받으러 가지 않는다
    }

    private IEnumerator LoadMyPhoto(int s, string path)
    {
        long code = 0; byte[] bytes = null;
#if UNITY_EDITOR
        if (EditorPhoto != null) { yield return null; bytes = EditorPhoto(); code = bytes != null ? 200 : 404; }
        else
#endif
            yield return R0926HuntApi.GetBytes(path, (c, b) => { code = c; bytes = b; });
        if (s != session || bytes == null) yield break;
        var t = new Texture2D(2, 2);
        if (!t.LoadImage(bytes)) { Destroy(t); yield break; }
        if (myPhotoTex != null) Destroy(myPhotoTex);
        myPhotoTex = t;
        if (myPhoto != null) { myPhoto.texture = t; myPhoto.color = Color.white; }
    }

    // 내 아이디 QR — 프로필 공유와 같은 주소 (/api/profile/share 가 돌려주는 qr 그림)
    private IEnumerator LoadQr(int s, int uid)
    {
        long code = 0; JSONNode j = null;
#if UNITY_EDITOR
        if (EditorShare != null) { yield return null; var r = EditorShare(); code = r.Item1; try { j = JSON.Parse(r.Item2); } catch (Exception) { j = null; } }
        else
#endif
            yield return R0926HuntApi.Post("/api/profile/share", new JSONObject(), (c, n) => { code = c; j = n; });
        if (s != session) yield break;
        string url = code == 200 && j != null ? Str(j["qr"]) : "";
        if (url.Length == 0) { if (myQrNote != null) myQrNote.text = L("QR 을 아직 못 만들었어요 — 잠시 뒤 다시 열어 주세요", "QR not ready yet — reopen in a moment", "QRをまだ作れていません — 少し後で開き直してください", "二维码尚未生成 — 请稍后再打开", "El QR aún no está listo — reabre en un momento"); yield break; }
        Texture2D t = null;
#if UNITY_EDITOR
        if (EditorQr != null) { t = new Texture2D(2, 2); t.LoadImage(EditorQr()); }
        else
#endif
        {
            using (var req = UnityWebRequestTexture.GetTexture(R0926HuntApi.Url(url)))
            {
                req.timeout = 20;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) t = DownloadHandlerTexture.GetContent(req);
            }
        }
        if (t == null) yield break;
        // 12-12 대표님 「배경 자체가 좀 어두우니 흰색으로 QR을 보이게」 — 검정 칸 · 흰 바탕 → 흰 칸 · 투명 바탕 (짙은 칸 위에 흰 QR)
        var white = R0926QrGlow.WhiteModules(t);
        if (white != t) Destroy(t);
        t = white;
        t.filterMode = FilterMode.Point;   // QR 칸이 흐려지지 않게
        if (qrTex != null) Destroy(qrTex);
        qrTex = t;
        qrFor = uid;
        if (s == session && myQr != null) { myQr.texture = t; myQr.color = Color.white; }
    }

    // ── 닮은 견종 (12-12) ──

    private static bool IsCat(JSONNode p) => p != null && Str(p["species"]) == "cat";

    private static string ShareWord(JSONNode p) => IsCat(p) ? L("닮은 고양이 카드 공유", "Share cat card", "猫カードをシェア", "分享猫咪卡片", "Compartir tarjeta")
        : L("닮은 견종 카드 공유", "Share breed card", "犬種カードをシェア", "分享品种卡片", "Compartir tarjeta");

    /// <summary>견종 이름 — 서버가 앱 언어 이름(t)을 주면 그것, 옛 서버면 한국어(n) (12-12 카드 번역)</summary>
    private static string BreedName(JSONNode b)
    {
        string t = Str(b["t"]);
        return t.Length > 0 ? t : Str(b["n"]);
    }

    /// <summary>받침이 있으면 has(은 · 을), 없으면 no(는 · 를) — 한글이 아니면 no (서버 pet_og._josa 와 같다)</summary>
    private static string Josa(string word, string has, string no)
    {
        if (string.IsNullOrEmpty(word)) return no;
        char ch = word[word.Length - 1];
        return ch >= '가' && ch <= '힣' && (ch - '가') % 28 != 0 ? has : no;
    }

    /// <summary>「푸들을 48% 닮았어요」 — 견종을 모르면 ""</summary>
    private static string BreedLine(JSONNode p)
    {
        var b = p != null ? p["breeds"] : null;
        if (b == null || !b.IsArray || b.Count == 0) return "";
        string n = BreedName(b[0]);
        if (n.Length == 0) return "";
        int pct = Mathf.Clamp(b[0]["p"].AsInt, 0, 100);
        if (R0926LocalizedText.Lang() == "ko") return n + Josa(n, "을", "를") + " " + pct + "% 닮았어요";
        return string.Format(L("", "Looks {1}% like a {0}", "{0}に{1}%似ています", "和{0}有{1}%相似", "Se parece un {1}% a {0}"), n, pct);
    }

    // 카드의 닮은 견종 막대 — 위 셋. 견종을 모르면(셈하기 전 · 실패) 묶음을 감춘다
    private void FillBreeds(JSONNode p)
    {
        var b = p != null ? p["breeds"] : null;
        int n = b != null && b.IsArray ? Mathf.Min(b.Count, breedRows != null ? breedRows.Length : 0) : 0;
        if (breedBox != null && breedBox.activeSelf != (n > 0)) breedBox.SetActive(n > 0);
        if (breedTitle != null) breedTitle.text = IsCat(p) ? L("닮은 고양이", "Cat look-alikes", "似ている猫種", "相似猫种", "Gatos parecidos")
            : L("닮은 견종", "Breed look-alikes", "似ている犬種", "相似品种", "Razas parecidas");
        for (int i = 0; breedRows != null && i < breedRows.Length; i++)
        {
            bool on = i < n;
            if (breedRows[i] != null && breedRows[i].activeSelf != on) breedRows[i].SetActive(on);
            if (!on) continue;
            int pct = Mathf.Clamp(b[i]["p"].AsInt, 0, 100);
            if (breedNames != null && i < breedNames.Length && breedNames[i] != null) breedNames[i].text = BreedName(b[i]);
            if (breedPcts != null && i < breedPcts.Length && breedPcts[i] != null) breedPcts[i].text = pct + "%";
            if (breedFills != null && i < breedFills.Length && breedFills[i] != null)
            {
                var f = breedFills[i];
                f.anchorMin = Vector2.zero;
                f.anchorMax = new Vector2(Mathf.Max(breedFillMin, pct / 100f), 1f);
                f.offsetMin = f.offsetMax = Vector2.zero;
            }
        }
    }

    /// <summary>「닮은 견종 카드 공유」 — 서버가 만든 링크(woopang.com/pet/&lt;토큰&gt;)와 글을 시스템 공유 창으로 (카톡에서 미리보기 카드가 뜬다)</summary>
    public void ShareCard()
    {
        Feedback();
        if (shareBusy) return;
        StartCoroutine(ShareJob(session));
    }

    private IEnumerator ShareJob(int s)
    {
        shareBusy = true;
        if (shareLabel != null) shareLabel.text = L("카드 만드는 중 …", "Making card …", "カード作成中 …", "正在生成卡片 …", "Creando tarjeta …");
        if (shareIcon != null) shareIcon.color = new Color(shareIcon.color.r, shareIcon.color.g, shareIcon.color.b, 0.35f);
        long code = 0; JSONNode j = null;
#if UNITY_EDITOR
        if (EditorPetShare != null) { yield return null; var r = EditorPetShare(); code = r.Item1; try { j = JSON.Parse(r.Item2); } catch (Exception) { j = null; } }
        else
#endif
            yield return R0926HuntApi.Post("/api/pet/share", new JSONObject(), (c, n) => { code = c; j = n; });
        shareBusy = false;
        if (shareLabel != null) shareLabel.text = ShareWord(R0926PetGate.Pet);
        if (shareIcon != null) shareIcon.color = new Color(shareIcon.color.r, shareIcon.color.g, shareIcon.color.b, 1f);
        if (code == 401) yield break;   // 로그인이 끊겼다 — 다시 로그인하라는 안내는 R0926HuntApi(CheckUnauthorized)가 띄운다
        string url = code == 200 && j != null ? Str(j["url"]) : "";
        if (url.Length == 0)
        {
            Toast(code == 404 ? L("우리 아이를 먼저 인증해 주세요", "Please verify your pet first", "先にペット認証をしてね", "请先完成宠物认证", "Primero verifica a tu mascota")
                : code == 0 ? NetHint()
                : L("카드를 만들지 못했어요 — 잠시 뒤 다시 해 주세요", "Couldn't make the card — please try again shortly", "カードを作れませんでした — 少し後でもう一度試してね", "卡片生成失败，请稍后再试", "No se pudo crear la tarjeta — inténtalo de nuevo en un momento"));
            yield break;
        }
        // 서버가 다시 셈한 견종(12-12 전 인증 · CLIP 으로 바꾼 셈법) — 보낸 카드와 내 화면이 같게
        var br = j["breeds"];
        var bm = j["breed_mix"];
        var pet = R0926PetGate.Pet;
        bool newMix = bm != null && bm.IsObject && bm.Count > 0 && pet != null && (pet["breed_mix"] == null || pet["breed_mix"].ToString() != bm.ToString());
        if (br != null && br.IsArray && br.Count > 0 && pet != null && (newMix || pet["breeds"] == null || pet["breeds"].ToString() != br.ToString()))
        {
            pet["breeds"] = br;
            if (bm != null && bm.IsObject) pet["breed_mix"] = bm;   // 성격 카드도 같이 (12-12)
            R0926PetGate.MarkVerified(pet);
            if (s == session && step == Step.MyPet) { FillBreeds(pet); if (petCard != null) petCard.Fill(pet); }
        }
        string text = Str(j["text"]);
        if (R0926Share.Text(text.Length > 0 ? text + "\n" + url : url, ShareWord(pet))) yield break;
        Toast(L("링크를 복사했어요 — 붙여 넣어 보내 주세요", "Link copied — paste it to share", "リンクをコピーしました — 貼り付けて送ってね", "链接已复制，粘贴即可分享", "Enlace copiado — pégalo para compartir"), true);
    }

    /// <summary>나의 반려동물 「다시 인증」 — 사진 · 소개를 새로</summary>
    public void Redo()
    {
        Feedback();
        var p = R0926PetGate.Pet;
        if (p != null)
        {
            if (nameInput != null) nameInput.text = Str(p["name"]);
            if (ageInput != null) ageInput.text = p["age"].AsInt.ToString();
            if (episodeInput != null) episodeInput.text = Str(p["episode"]);
            gender = Str(p["gender"]) == "female" ? 1 : 0;
        }
        StartScan();
    }

    // ── 스캐너 그림 ──

    private void Animate()
    {
        if (window == null || scanRoot == null) return;
        var r = scanRoot.rect;
        float side = Mathf.Max(200f, Mathf.Min(windowMax, r.width - 2f * windowSideMargin, r.height - windowReserve));
        if (Mathf.Abs(window.sizeDelta.x - side) > 0.5f) window.sizeDelta = new Vector2(side, side);

        // 네모 밖 어둡게 — 네 장
        if (shades != null && shades.Length == 4)
        {
            var c = new Vector3[4];
            window.GetWorldCorners(c);
            Vector2 a = scanRoot.InverseTransformPoint(c[0]), b = scanRoot.InverseTransformPoint(c[2]);
            Place(shades[0], r.xMin, b.y, r.xMax, r.yMax);
            Place(shades[1], r.xMin, r.yMin, r.xMax, a.y);
            Place(shades[2], r.xMin, a.y, a.x, b.y);
            Place(shades[3], b.x, a.y, r.xMax, b.y);
        }

        float now = Time.unscaledTime;
        // 훑는 빛 — 위에서 아래로, 끝에서 뒤집어 올라온다 (꼬리가 지나온 쪽에)
        if (sweep != null)
        {
            float u = Mathf.Repeat((now - sweepT0) / Mathf.Max(0.3f, sweepSeconds), 2f);
            bool down = u < 1f;
            float k = down ? u : 2f - u;
            k = k * k * (3f - 2f * k);
            float h = window.rect.height;
            sweep.anchoredPosition = new Vector2(0f, -k * h);
            sweep.localScale = new Vector3(1f, down ? 1f : -1f, 1f);
        }
        // 모서리 — 천천히 숨 쉬고, 알아보면 핑크로
        if (corners != null)
        {
            float s = 1f + 0.025f * (0.5f - 0.5f * Mathf.Cos(now * Mathf.PI * 2f / 1.6f));
            foreach (var cr in corners) if (cr != null) cr.localScale = new Vector3(s, s, 1f);
        }
        if (cornerImages != null)
        {
            var want = hitLook ? cornerHit : cornerIdle;
            foreach (var ci in cornerImages) if (ci != null) ci.color = Color.Lerp(ci.color, want, Time.unscaledDeltaTime * 8f);
        }
        // 꺾쇠 틀 (12-07) — 알아보는 상태 색으로 부드럽게 바뀌고, 천천히 아주 살짝 숨 쉰다. 훑는 빛도 같은 색
        if (frame != null)
        {
            Color want = look == Look.Good ? frameGood : look == Look.Maybe ? frameMaybe : look == Look.Miss ? frameMiss : frameIdle;
            frame.color = Color.Lerp(frame.color, want, Time.unscaledDeltaTime * 6f);
            float s = 1f + 0.012f * (0.5f - 0.5f * Mathf.Cos(now * Mathf.PI * 2f / 1.6f));
            frame.rectTransform.localScale = new Vector3(s, s, 1f);
            if (sweepImage == null && sweep != null) sweepImage = sweep.GetComponent<Image>();
            if (sweepImage != null) { var sc = frame.color; sc.a = sweepAlpha; sweepImage.color = sc; }
        }
        if (flash != null)
        {
            float f = Mathf.Clamp01(1f - (now - flashT0) / 0.35f);
            var fc = flash.color; fc.a = 0.85f * f; flash.color = fc;
        }
    }

    private static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        if (rt == null) return;
        var p = (RectTransform)rt.parent;
        var pr = p.rect;
        rt.anchorMin = rt.anchorMax = Vector2.zero;
        rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(x0 - pr.xMin, y0 - pr.yMin);
        rt.sizeDelta = new Vector2(Mathf.Max(0f, x1 - x0), Mathf.Max(0f, y1 - y0));
    }

    // 열릴 때 살짝 커지며 나타난다 (0.25초)
    private void Pop()
    {
        if (panelGroup == null || !Showing) return;
        float k = Mathf.Clamp01((Time.unscaledTime - popT0) / 0.25f);
        if (panelGroup.alpha < 1f) panelGroup.alpha = Mathf.Max(panelGroup.alpha, k);
        if (paw != null && step == Step.Intro)
        {
            float s = 1f + 0.04f * Mathf.Sin(Time.unscaledTime * 2.2f);
            paw.localScale = new Vector3(s, s, 1f);
        }
        if (doneCheck != null && step == Step.Done)
        {
            float t = Mathf.Clamp01((Time.unscaledTime - popT0) / 0.45f);
            float s = t < 0.7f ? Mathf.Lerp(0.2f, 1.12f, t / 0.7f) : Mathf.Lerp(1.12f, 1f, (t - 0.7f) / 0.3f);
            doneCheck.localScale = new Vector3(s, s, 1f);
        }
    }

    // 가로 화면 — 넓은 카드는 가운데로 모은다
    private void FitCards()
    {
        if (wideCards == null) return;
        foreach (var c in wideCards)
        {
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            var p = c.parent as RectTransform;
            if (p == null) continue;
            // 세로 화면에서는 늘 목록 · 프로필 창과 같은 틀(양옆 24) — 바탕 폭이 1448 을 조금 넘는 폰(1459)에서 이 카드만 11 좁았다 (12-03)
            float w = p.rect.width;
            float side = w > p.rect.height && w > cardMaxWidth + 48f ? (w - cardMaxWidth) / 2f : 24f;
            if (Mathf.Abs(c.offsetMin.x - side) > 0.5f) { c.offsetMin = new Vector2(side, c.offsetMin.y); c.offsetMax = new Vector2(-side, c.offsetMax.y); }
        }
        if (fitCards == null) return;
        foreach (var c in fitCards)
        {
            if (c == null || !c.gameObject.activeInHierarchy) continue;
            var p = c.parent as RectTransform;
            if (p == null) continue;
            float s = Mathf.Min(1f, (p.rect.height - 2f * fitMargin) / Mathf.Max(1f, c.rect.height));
            if (Mathf.Abs(c.localScale.x - s) > 0.001f) c.localScale = new Vector3(s, s, 1f);
        }
    }

    // ── 메인 화면 감추기 (스캔 · 소개 쓰기) ──

    private void HideWorld(bool hide)
    {
        if (hide == worldHidden) return;
        worldHidden = hide;
        if (mainGroup != null) { mainGroup.alpha = hide ? 0f : 1f; mainGroup.blocksRaycasts = !hide; }
        if (hide)
        {
            var cam = Camera.main;
            if (cam != null) { hiddenCam = cam; savedMask = cam.cullingMask; cam.cullingMask = 0; }   // AR 물체 · 말풍선을 감춘다 — 카메라 그림(배경)은 그대로
        }
        else if (hiddenCam != null)
        {
            hiddenCam.cullingMask = savedMask;
            hiddenCam = null;
        }
    }

    // ── 공통 ──

    private void Status(string text)
    {
        if (scanStatus != null) scanStatus.text = text;
    }

    private static string Str(JSONNode n) => n == null || n.IsNull ? "" : n.Value;

    // 기기 언어 문구 — 이 파일의 Say(안내 줄)와 이름이 겹치지 않게 L
    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    private static string SpeciesName(string sp) => sp == "cat"
        ? L("고양이", "Cat", "猫", "猫咪", "Gato")
        : L("강아지", "Dog", "犬", "狗狗", "Perro");

    private static string GenderName(bool female) => female
        ? L("여아", "Female", "女の子", "女孩", "Hembra")
        : L("남아", "Male", "男の子", "男孩", "Macho");

    private static string SaveWord() => L("인증 완료", "Finish", "認証を完了", "完成认证", "Finalizar");

    private static string NetHint() => L("인터넷 연결을 확인해 주세요", "Check your internet connection", "インターネット接続を確認してください", "请检查网络连接", "Revisa tu conexión a internet");

    private static string LaterHint() => L("잠시 뒤 다시 해 주세요", "Please try again later", "しばらくしてからもう一度お試しください", "请稍后再试", "Inténtalo más tarde");

    private static void Feedback()
    {
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
    }

    private static void Toast(string text, bool ok = false)
    {
        if (ToastManager.Instance == null) return;
        if (ok) ToastManager.Instance.ShowSuccess(text); else ToastManager.Instance.ShowInfo(text);
    }

    private void OnDestroy()
    {
        HideWorld(false);
        if (photoTex != null) Destroy(photoTex);
        if (myPhotoTex != null) Destroy(myPhotoTex);
        if (qrTex != null) Destroy(qrTex);
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 카메라 대신 이 그림(JPG)을 찍은 것으로</summary>
    public static Func<byte[]> EditorFrame;
    /// <summary>플레이 시험 — /api/pet/scan 대신 (응답 코드, 본문)</summary>
    public static Func<(long, string)> EditorScan;
    /// <summary>플레이 시험 — /api/pet/verify 대신 (보낸 칸 → 응답 코드, 본문)</summary>
    public static Func<Dictionary<string, string>, (long, string)> EditorVerify;
    public static Func<(long, string)> EditorShare;
    public static Func<byte[]> EditorQr;
    public static Func<byte[]> EditorPhoto;
    /// <summary>남의 반려동물 카드 (회원번호 → 응답)</summary>
    public static Func<string, (long, string)> EditorCard;
    /// <summary>플레이 시험 — /api/pet/share 대신 (응답 코드, 본문)</summary>
    public static Func<(long, string)> EditorPetShare;
    public string EditorDoneBreed => doneBreed != null ? doneBreed.text : "";
    public bool EditorBreedShown => breedBox != null && breedBox.activeInHierarchy;
    public R0926PetCard EditorPetCard => petCard;
    public R0926PetReveal EditorReveal => reveal;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void EditorReset() { EditorFrame = null; EditorScan = null; EditorVerify = null; EditorShare = null; EditorQr = null; EditorPhoto = null; EditorCard = null; EditorPetShare = null; }
    public string EditorStep => step.ToString();
    public string EditorStatusText => scanStatus != null ? scanStatus.text : "";
    /// <summary>플레이 시험 — 꺾쇠 틀 상태 (Idle · Miss · Maybe · Good)</summary>
    public string EditorLook => look.ToString();
    public string EditorMessage => formMessage != null ? formMessage.text : "";
    public bool EditorWorldHidden => worldHidden;
    public int EditorGender => gender;
#endif
}
