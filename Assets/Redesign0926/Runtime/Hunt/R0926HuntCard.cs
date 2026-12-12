using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// '추가' 창 세 번째 카드 — 보물찾기 (2026-10-06 대표님: 주최는 장소 추가·3D모델 추가 옆에서. 따로 탭은 찾기 어렵다).
///  · 처음: 맨 위 '지금 이 자리에 보물 숨기기' · 코드로 참가 · 근처 보물찾기(참가) · 참여한 / 주최한 보물찾기 (12-03 — 끝난 것까지 · /api/hunts/mine)
///  · 주최수칙 · 숨기기 양식 · 보물 정보는 처음 화면 위로 오른쪽에서 밀려 들어오는 장 (R0926SubPages · 12-03) — 카드 제목 '보물찾기' 아래 머리 줄
///    '‹ 이 위치에 보물 숨기기' · 오른쪽으로 밀면 뒤로, 왼쪽으로 밀면 '메세지' 탭. '주최수칙 보기'는 카드 제목 줄 오른쪽 끝.
///    쓰던 숨기기는 창을 닫았다 열어도 그 양식 그대로고, 앱을 껐다 켜도 글 · 칩이 남는다 (12-03 대표님)
///  · 숨기기: 처음엔 주최 수칙 동의 → 양식(현장 GPS · 제목 · 상품 · 상품 사진 · 힌트 · 모양 · 방식 · 인원 · 보이는 거리 · 범위 · 대상 · 시작 · 진행 시간)
///    상품 사진(11-06 — 할인쿠폰·QR 코드 캡처)은 주최자와 찾은 사람만 본다 — 상세에서 눌러 크게 보고 저장(R0926PhotoView), 찾기 전엔 자물쇠
///    → 확인 카드(고치기 · 숨기기) → 숨기면 같은 카드에 참가 코드 · 공유하기 (10-26) · 공유 링크로 열면 OpenLink(코드가 있으면 바로 참가)
///  · 상세: 게임 정보 · 참가/나가기/포기 · 8초마다 근접 단계 · 찾기는 AR 보물을 두 번 톡톡(R0926HuntTreasure — '보물 열기' 버튼은 10-14 대표님 요청으로 없앰),
///    코드 게임은 보이는 거리 안에서 코드 칸 · 찾은 사람·주최자 메시지 · 주최자 늘리기(1시간·1일 한 줄)/끝내기/위치 공개
///  · 한마디·코드 칸은 키보드 위 입력줄의 보내기(엔터)로 바로 보낸다 (UploadInputMirror.SetSubmitAction)
/// 서버: R0926HuntApi (/api/hunts). UI 틀은 에디터 Redesign0926ApplyHunt 가 만들고, 줄·칩은 여기서 본보기로 찍는다.
/// </summary>
public class R0926HuntCard : MonoBehaviour
{
    [Header("화면")]
    [SerializeField] private GameObject hub;
    [SerializeField] private GameObject form;
    [SerializeField] private GameObject rules;
    [SerializeField] private GameObject detail;
    [SerializeField] private ScrollRect hubScroll, formScroll, rulesScroll, detailScroll;

    [Header("처음 화면")]
    [SerializeField] private Button heroButton;
    [SerializeField] private Button rulesLink;
    [SerializeField] private InputField joinCodeInput;
    [SerializeField] private Button joinCodeButton;
    [SerializeField] private Text nearHead;
    [SerializeField] private RectTransform nearList;
    [SerializeField] private Text nearEmpty;
    [SerializeField] private GameObject mineHead;
    [SerializeField] private RectTransform mineList;
    [SerializeField] private GameObject loginBox;
    [SerializeField] private Button loginButton;
    [SerializeField] private GameObject offBox;          // 설정에서 보물찾기를 꺼 둔 사람

    [Header("창 안의 장 (12-03 — 주최수칙 · 숨기기 · 보물 정보가 오른쪽에서 들어오고, 오른쪽으로 밀면 뒤로)")]
    [SerializeField] private R0926SubPages pages;

    [Header("참여한 / 주최한 보물찾기 (12-03 — mineHead 가 두 칸 고르기 줄)")]
    [SerializeField] private Button mineJoinedTab, mineHostedTab;
    [SerializeField] private Image mineJoinedPill, mineHostedPill;
    [SerializeField] private Text mineJoinedLabel, mineHostedLabel;
    [SerializeField] private Text mineEmpty;

    [Header("본보기 (꺼 둔 채)")]
    [SerializeField] private GameObject rowTemplate;
    [SerializeField] private GameObject chipTemplate;
    [SerializeField] private GameObject ruleTemplate;
    [SerializeField] private GameObject feedTemplate;

    [Header("숨기기 양식")]
    [SerializeField] private Button formBack;
    [SerializeField] private Text gpsText;
    [SerializeField] private InputField titleInput, hintInput, codeInput, questionInput, prizeInput;
    [SerializeField] private GameObject codeBox;
    [SerializeField] private RectTransform modeChips, winnerChips, playerChips, visibleChips, radiusChips, audienceChips, startChips, durationChips;
    [SerializeField] private Text audienceNote;          // '누구에게' 아래 — 고른 대상이 무엇인지 (참가 코드는 어떻게 쓰이는지)
    [SerializeField] private Button submitButton;
    [SerializeField] private Text submitLabel;
    [SerializeField] private Text formMsg;

    [Header("선물로 숨기기 (12-12 대표님 — 받는 한 사람에게 링크로 · 받는 사람은 반려동물 인증 없이)")]
    [SerializeField] private Button giftButton;
    [SerializeField] private Image giftBg;
    [SerializeField] private Text giftLabel;
    [SerializeField] private Text giftNote;

    [Header("보물 모양 (10-24 — 고르면 미리보기 · 사진·3D 모델은 숨길 때 올린다)")]
    [SerializeField] private RectTransform shapeChips;
    [SerializeField] private R0926HuntShapePreview shapePreview;
    [SerializeField] private Button pickButton;
    [SerializeField] private Text pickLabel;
    [SerializeField] private Text pickCaption;
    [Tooltip("3D 캐릭터 생성 (11-12 대표님 「3D모델(GLB) 고르기 버튼 우측에 '3D 캐릭터 생성' … '요청사항' … '작업 중..' 이라고 하면서 샘플이 먼저 발생하고 이 창에서 기다렸다가라도 바로 볼 수 있도록」)")]
    [SerializeField] private Button charButton;
    [SerializeField] private GameObject pickRow;          // 고르기 · 3D 캐릭터 생성 한 줄
    [SerializeField] private GameObject charAsk;          // 요청사항 칸 + 만들기 (키보드 위 입력줄의 보내기 = 만들기)
    [SerializeField] private InputField charRequest;
    [SerializeField] private Button charMake;
    [SerializeField] private GameObject charBusyBox;      // 미리보기 칸 아래쪽 '작업 중..' — 그동안 견본·고른 모델은 그대로 돈다
    [SerializeField] private Text charBusy;

    [Header("상품 사진 (11-06 — 쿠폰·QR 캡처 · 주최자와 찾은 사람만 본다)")]
    [SerializeField] private Button prizePhotoButton;     // 양식 — 사진 고르기 · 바꾸기
    [SerializeField] private Text prizePhotoLabel;
    [SerializeField] private Button prizePhotoRemove;     // 양식 — 빼기
    [SerializeField] private RawImage prizePhotoThumb;    // 양식 — 고른 사진 (칸은 그 부모)
    [SerializeField] private Button dPrizePhoto;          // 상세 — 누르면 크게 보고 저장
    [SerializeField] private RawImage dPrizePhotoThumb;
    [SerializeField] private GameObject dPrizePhotoLock;  // 상세 — 찾기 전 자물쇠
    [SerializeField] private Text dPrizePhotoText;
    [SerializeField] private R0926PhotoView photoView;    // 크게 보기 (대화방 사진과 같은 화면)

    [Header("주최 수칙")]
    [SerializeField] private Text rulesTitle;
    [SerializeField] private RectTransform rulesList;
    [SerializeField] private Button agreeRow;
    [SerializeField] private Image agreeBox;
    [SerializeField] private GameObject agreeCheck;
    [SerializeField] private Text agreeLabel;
    [SerializeField] private Button agreeButton;
    [SerializeField] private Image agreeButtonBg;
    [SerializeField] private Button rulesBack;

    [Header("상세")]
    [SerializeField] private Button detailBack;
    [SerializeField] private Text dTitle, dStatus, dInfo, dNear, dMine, feedHead;
    [SerializeField] private Button dHost;
    [SerializeField] private Text dHostText;
    [SerializeField] private GameObject claimCodeBox;
    [SerializeField] private InputField claimCodeInput;
    [SerializeField] private Button claimCodeButton;      // 코드 게임 — 넣은 코드로 열기
    [SerializeField] private Button joinButton, leaveButton, giveupButton, endButton, revealButton, profileButton;
    [SerializeField] private Button shareButton;           // 공유하기 — 주최자는 늘, 다른 사람은 '모두' 게임만
    [SerializeField] private GameObject extendRow;         // 주최자 — '1시간 연장하기 · 1일 연장하기' 한 줄
    [SerializeField] private Button extendButton, extendDayButton;
    [SerializeField] private GameObject msgBox;
    [SerializeField] private InputField msgInput;
    [SerializeField] private Button msgSend;
    [SerializeField] private RectTransform feedList;
    [SerializeField] private UploadInputMirror inputMirror;   // 키보드 위 입력줄 — 보내기(엔터)로 한마디·코드를 바로

    [Header("찾은 사람 (10-27 — 프로필 사진·아이디 · 찾은 순서 · 다섯 명까지 보이고 '더 보기')")]
    [SerializeField] private GameObject findersBox;
    [SerializeField] private Text findersHead, findersStat, findersEmpty, findersMoreText;
    [SerializeField] private RectTransform findersList;
    [SerializeField] private Button findersMore;
    [SerializeField] private GameObject finderTemplate;

    [Header("숨기기 전 확인 카드 (10-26 — 캔버스 맨 위 층 · 숨긴 뒤엔 참가 코드 · 공유하기)")]
    [SerializeField] private GameObject review;
    [SerializeField] private Button reviewDim;
    [SerializeField] private Text reviewHead, reviewSub, reviewNote, reviewMsg, reviewCode;
    [SerializeField] private Text reviewWarn;   // 낚시성·도박·유해 → 계정 정지·삭제 (10-24 대표님) — 숨기기 전에만
    [SerializeField] private GameObject reviewCodeBox;
    [SerializeField] private RectTransform reviewRows;
    [SerializeField] private GameObject reviewRowTemplate;
    [SerializeField] private Button reviewEdit, reviewGo, reviewShare, reviewDone;
    [SerializeField] private Text reviewGoLabel;

    [Header("알림")]
    [SerializeField] private Text toast;

    private static readonly Color Ink = new Color(0.953f, 0.961f, 0.965f, 1f);
    private static readonly Color Muted = new Color(0.549f, 0.584f, 0.616f, 1f);
    private static readonly Color Gold = new Color(0.910f, 0.749f, 0.310f, 1f);
    private static readonly Color Teal = new Color(0.247f, 0.757f, 0.690f, 1f);
    private static readonly Color Amber = new Color(1f, 0.702f, 0.278f, 1f);
    private static readonly Color Red = new Color(1f, 0.42f, 0.42f, 1f);
    private static readonly Color ChipOn = new Color(0.910f, 0.749f, 0.310f, 0.22f);
    private static readonly Color ChipOff = new Color(1f, 1f, 1f, 0.06f);

    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly Dictionary<string, string> picked = new Dictionary<string, string>();
    private bool rulesAccepted, agreed, busy, built;
    private int rulesVersion = 1;
    private JSONNode current;                 // 상세에 띄운 게임
    private float nextNear;
    private int nearRank = -1;                // 지난번 근접 단계 (0 멀다 ~ 4 30m · 5 보임) — 가까워질 때만 진동
    private float nextDist;
    private float nextReload;                 // 상세를 보는 동안 소식·상태를 다시 받는 때
    private int detailGen;                    // 상세를 새로 열 때마다 — 그 전에 떠난 다시 받기는 버린다
    private Coroutine toastCo;
    private const int FindersShown = 5;
    private int findersFor;                   // '더 보기'를 펼친 게임 — 다른 게임을 열면 다시 접는다
    private bool findersAll;
    private readonly Dictionary<string, Texture2D> faces = new Dictionary<string, Texture2D>();   // 찾은 사람 사진 (받는 중이면 null)

    // 참여한 / 주최한 보물찾기 — 고른 칸은 다음에도 (0 참여한 · 1 주최한)
    private const string MineTabKey = "r0926_hunt_mine_tab";
    private static readonly Color TabOn = new Color(1f, 1f, 1f, 0.14f);   // 장소 추가 '장소 / 3D모델' 구분 버튼과 같은 색 (R0926SegmentState)
    private int mineTab;
    private JSONNode mineJoined, mineHosted;
    private int hubGen;                       // 처음 화면을 새로 받을 때마다 — 그 전에 떠난 받기는 버린다

    // 쓰던 숨기기 (12-03) — 창을 닫아도 칸은 그대로고, 앱을 껐다 켜도 이어 쓰게 글 · 칩을 PlayerPrefs 에 둔다
    private const string DraftKey = "r0926_hunt_draft";
    private readonly Dictionary<string, string> chipInit = new Dictionary<string, string>();
    private readonly Dictionary<string, RectTransform> chipBoxes = new Dictionary<string, RectTransform>();
    private readonly Dictionary<string, HashSet<string>> chipValues = new Dictionary<string, HashSet<string>>();

    // 확인 카드 — 숨긴 뒤(postedId > 0)엔 그 게임의 참가 코드 · 공유하기
    private int postedId;
    private string postedCode, postedTitle, postedPrize, postedAudience;
    // '참가 코드' 칩은 모두·맞팔·팔로워 모두 위에 더한다 (11-08 대표님 「'참가코드'의 경우에는 중복선택이 되도록」).
    // 코드만 고르면 picked["audience"] == "code" — 목록·알림에 안 나오는 예전 참가 코드 게임
    private bool withCode;

    // 선물로 숨기기 (12-12) — 켜면 선물에 맞는 칩(선물상자 · 받는 사람 1명 · 참가 코드 · 하루 · 30m)으로 바꾸고, 끄면 켜기 전 칩으로 되돌린다.
    // 서버는 gift 게임을 늘 코드 게임으로 두고, 선물 링크(g=1)로 들어온 사람에게 앱이 반려동물 인증을 묻지 않는다 (R0926HuntPush · R0926HuntTreasure)
    private bool gift, postedGift;
    private Dictionary<string, string> giftBefore;
    private bool giftBeforeCode;
    private static readonly (string key, string v)[] GiftPreset = { ("shape", "gift"), ("mode", "touch"), ("winners", "1"), ("players", "10"), ("visible", "30"), ("audience", "code"), ("start", "0"), ("duration", "1440") };
    private R0926LocalizedText shareLoc;
    private string shareKo;

    /// <summary>숨기기 확인 카드가 떠 있다 — 추가 창 옆으로 넘기기·아래로 밀어 닫기를 막는다 (SwipePanelController · R0926SwipeDismiss). 거짓이면 카드가 스스로 닫힌다 (R0926HuntReview)</summary>
    public static bool Reviewing { get; private set; }

    // 고른 사진(JPG)·3D 모델(GLB) — 숨길 때 올리고, 올린 주소는 같은 파일로 다시 숨길 때 쓴다
    private byte[] objData;
    private string objKind, objUrl;
    private Texture2D objTex;                 // 고른 사진 (미리보기 액자)
    private string pickNote;                  // 고르기 칸 아래 알림 (못 연 파일 등)
    private string objAi;                     // 3D 캐릭터로 만든 모델 — 그 요약 ("노란 고양이 · 모자")
    private bool charOpen, charWorking;
    private int charGen, charVariant;
    private string charLast;
    private float charStart;
    private const float CharTimeout = 40f;
    private bool uploading, previewLoading;
    private readonly R0926PickerWait pick = new R0926PickerWait();
    private const int ModelMax = 10 * 1024 * 1024;   // 서버 OBJECT_MAX['model'] 과 같다

    // 상품 사진 — 숨길 때 올린다 (올린 주소는 다시 숨길 때 그대로). 쿠폰 바코드가 읽히게 크게 (서버 PRIZE_SIDE 와 같다)
    private byte[] prizeData;
    private Texture2D prizeTex;
    private string prizeUrl;
    private Texture2D dPrizeTex;              // 상세에 띄운 상품 사진
    private string dPrizeFor;                 // 그 사진의 주소 (받는 중이어도)
    private const int PrizeSide = 2048;

    private static string Lang => R0926LocalizedText.Lang();
    private static string T(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    // ── 칩 정의 (값, 한국어, 영어, 일본어, 중국어, 스페인어) ──
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Modes = { ("touch", "먼저 터치", "First touch", "先にタッチ", "先触碰", "Al tocar"), ("code", "비밀번호", "Password", "パスワード", "密码", "Contraseña") };
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Winners = { ("1", "1명", "1", "1人", "1人", "1"), ("3", "3명", "3", "3人", "3人", "3"), ("5", "5명", "5", "5人", "5人", "5"), ("10", "10명", "10", "10人", "10人", "10"), ("all", "모두", "Everyone", "全員", "所有人", "Todos") };
    // 참가 인원 상한 (2026-10-12 대표님 — 서버 1~100 · 당첨 인원 이상. 칩은 모두 당첨 최대 10명 이상이라 어긋나지 않는다)
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Players = { ("10", "10명", "10", "10人", "10人", "10"), ("20", "20명", "20", "20人", "20人", "20"), ("30", "30명", "30", "30人", "30人", "30"), ("50", "50명", "50", "50人", "50人", "50"), ("100", "100명", "100", "100人", "100人", "100") };
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Visibles = { ("10", "10m", "10m", "10m", "10m", "10m"), ("30", "30m", "30m", "30m", "30m", "30m"), ("50", "50m", "50m", "50m", "50m", "50m"), ("100", "100m", "100m", "100m", "100m", "100m"), ("200", "200m", "200m", "200m", "200m", "200m") };
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Radii = { ("1", "1km", "1km", "1km", "1km", "1km"), ("5", "5km", "5km", "5km", "5km", "5km"), ("10", "10km", "10km", "10km", "10km", "10km"), ("30", "30km", "30km", "30km", "30km", "30km"), ("100", "100km", "100km", "100km", "100km", "100km") };
    // 위치 공개(정확히·대략·비공개) 칩은 없앴다 — 늘 정확히 (10-26 대표님). 예전 대략·비공개 게임은 상세가 그대로 그린다
    // 누구에게 — 팔로워 모두 = 주최자를 팔로우하는 사람(맞팔 포함 · 10-26 대표님)
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Audiences = { ("all", "모두", "Everyone", "全員", "所有人", "Todos"), ("friends", "맞팔", "Mutuals", "相互フォロー", "互关好友", "Mutuos"), ("follower", "팔로워 모두", "Followers", "フォロワー全員", "所有粉丝", "Seguidores"), ("code", "참가 코드", "Join code", "参加コード", "参加代码", "Código") };
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Starts = { ("0", "바로", "Now", "すぐ", "立即", "Ahora"), ("60", "1시간 뒤", "In 1h", "1時間後", "1小时后", "En 1 h"), ("180", "3시간 뒤", "In 3h", "3時間後", "3小时后", "En 3 h"), ("1440", "내일", "Tomorrow", "明日", "明天", "Mañana"), ("2880", "2일 뒤", "In 2 days", "2日後", "2天后", "En 2 días") };
    // 진행 시간 — 1시간부터 · 7일은 '일주일' (10-26 대표님 — 30분은 없앰. 서버는 옛 앱을 위해 15분부터 그대로 받는다)
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Durations = { ("60", "1시간", "1 hour", "1時間", "1小时", "1 hora"), ("180", "3시간", "3 hours", "3時間", "3小时", "3 horas"), ("1440", "1일", "1 day", "1日", "1天", "1 día"), ("4320", "3일", "3 days", "3日", "3天", "3 días"), ("10080", "일주일", "1 week", "1週間", "1周", "1 semana") };
    // 보물 모양 (2026-10-24 대표님 — 주최자가 고른다. 서버 hunts.object_kind · 모르는 모양은 옛 앱에서 보물상자).
    // 10-26 대표님 — 고르는 칩은 보물상자·선물상자·하트·사진·3D 모델만. 예전에 숨긴 보물알·보석·별 게임은 AR 이 그대로 그린다
    private static readonly (string v, string ko, string en, string ja, string zh, string es)[] Shapes = { ("chest", "보물상자", "Chest", "宝箱", "宝箱", "Cofre"), ("gift", "선물상자", "Gift box", "ギフト箱", "礼物盒", "Regalo"), ("heart", "하트", "Heart", "ハート", "爱心", "Corazón"), ("photo", "사진", "Photo", "写真", "照片", "Foto"), ("model", "3D 모델", "3D model", "3Dモデル", "3D 模型", "Modelo 3D") };

    private void Awake()
    {
        foreach (var t in new[] { rowTemplate, chipTemplate, ruleTemplate, feedTemplate }) if (t != null) t.SetActive(false);
        Wire(heroButton, OnHero);
        Wire(rulesLink, () => StartCoroutine(OpenRules(false)));
        Wire(joinCodeButton, () => StartCoroutine(JoinByCode()));
        Wire(loginButton, () => { if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup(); });
        Wire(formBack, ShowHub);
        Wire(submitButton, OnSubmit);
        Wire(giftButton, ToggleGift);
        Wire(reviewEdit, () => { if (!busy) HideReview(); });
        Wire(reviewGo, () => StartCoroutine(Post()));
        Wire(reviewDone, CloseDone);
        Wire(reviewShare, () => Share(postedId, postedCode, postedTitle, postedPrize, postedGift));
        Wire(reviewDim, OnReviewBack);
        Wire(shareButton, ShareCurrent);
        Wire(pickButton, OnPick);
        Wire(charButton, ToggleChar);
        Wire(charMake, MakeChar);
        Wire(prizePhotoButton, OnPickPrize);
        Wire(prizePhotoRemove, () => { if (busy) return; ClearPrize(); PaintPrize(); });
        Wire(dPrizePhoto, OpenPrizePhoto);
        Wire(agreeRow, () => { agreed = !agreed; PaintAgree(); });
        Wire(agreeButton, () => StartCoroutine(Accept()));
        Wire(rulesBack, ShowHub);
        Wire(detailBack, ShowHub);
        Wire(dHost, () => OpenHostProfile(false));
        Wire(profileButton, () => OpenHostProfile(true));   // 별점 남기기 — 프로필의 보물찾기 칸을 펼쳐 남기기까지
        Wire(claimCodeButton, () => StartCoroutine(Claim()));
        Wire(joinButton, () => StartCoroutine(Act("join")));
        Wire(leaveButton, () => StartCoroutine(Act("leave")));
        Wire(giveupButton, () => StartCoroutine(Act("giveup")));
        Wire(extendButton, () => StartCoroutine(Act("extend", 60)));
        Wire(extendDayButton, () => StartCoroutine(Act("extend", 1440)));
        Wire(endButton, () => StartCoroutine(Act("end")));
        Wire(revealButton, () => StartCoroutine(Act("reveal")));
        Wire(msgSend, () => StartCoroutine(SendMessage()));
        Wire(findersMore, () => { findersAll = !findersAll; if (current != null) PaintFinders(current); });
        Wire(mineJoinedTab, () => PickMineTab(0));
        Wire(mineHostedTab, () => PickMineTab(1));
        mineTab = PlayerPrefs.GetInt(MineTabKey, 0) == 1 ? 1 : 0;
        if (pages != null) pages.SwipedBack += OnSwipedBack;
        if (inputMirror != null)
        {
            // 입력줄의 보내기(또는 키패드 엔터)를 누르면 글이 칸에 들어간 뒤 바로 보낸다 — 대화창과 같이 (10-14 대표님)
            inputMirror.SetSubmitAction(msgInput, () => StartCoroutine(SendMessage()));
            inputMirror.SetSubmitAction(claimCodeInput, () => StartCoroutine(Claim()));
            inputMirror.SetSubmitAction(charRequest, MakeChar);   // 요청사항 — 보내기가 곧 만들기
        }
    }

    private static void Wire(Button b, Action a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() =>
        {
            if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
            a();
        });
    }

    private void OnEnable()
    {
        if (!built) { BuildChips(); LoadDraft(); built = true; }
        if (LoginManager.Instance != null) LoginManager.Instance.OnLoginStateChanged += OnLoginChanged;
        // 보던 장(주최수칙 · 숨기기 양식 · 보물 정보)은 창을 닫았다 열어도 그대로 — 뒤로 가야 처음 화면 (설정 › 개인정보처리방침과 같다 · 12-03).
        // 숨기기는 쓰던 그대로 (12-03 대표님 「다시 닫았다가 열었을 때도 해당 기입하던 것이 다시 그대로 보이도록」)
        if (pages != null && pages.Current != null && R0926HuntApi.CanCall)
        {
            if (FormShowing) PaintForm();
            else if (current != null && detail != null && pages.IsShowing((RectTransform)detail.transform)) nextReload = 0f;   // 보물 정보는 상태 · 소식을 바로 다시 받는다
            RefreshHub();   // 밑의 처음 화면은 새로 받아 둔다 (뒤로 가면 바로 보이게)
            return;
        }
        if (hubScroll != null) hubScroll.verticalNormalizedPosition = 1f;
        ShowHub(true);
    }

    private void OnDisable()
    {
        SaveDraft();
        if (LoginManager.Instance != null) LoginManager.Instance.OnLoginStateChanged -= OnLoginChanged;
        NearHuntId = 0;
        busy = false;   // 보내는 중에 창이 닫히면 코루틴이 멈춘 채 남아 — 다시 열었을 때 버튼이 다 먹통이었다
        uploading = false;
        charWorking = false; charGen++;
        Reviewing = false;   // 확인 카드는 다음 LateUpdate 에 스스로 닫힌다 (꺼지는 중엔 다른 오브젝트를 끄지 않는다)
        postedId = 0;
    }

    private void OnApplicationFocus(bool hasFocus) => R0926PickerWait.NoteFocus(hasFocus);

    // 앱이 뒤로 간다 — 그대로 꺼질 수 있으니 쓰던 숨기기를 바로 적어 둔다
    private void OnApplicationPause(bool paused)
    {
        if (!paused) return;
        SaveDraft();
        PlayerPrefs.Save();
    }

    /// <summary>상세가 근접 확인 중인 게임 (없으면 0) — R0926HuntTreasure 가 같은 게임을 따로 묻지 않는다</summary>
    public static int NearHuntId { get; private set; }

    // 로그인하고 돌아오면 처음 화면을 다시 — '로그인하면 …' 안내가 그대로 남아 있었다
    private void OnLoginChanged(bool loggedIn)
    {
        if (loggedIn && linkId > 0 && R0926HuntApi.CanCall) { StartCoroutine(OpenLink(linkId, linkCode)); return; }   // 공유 링크로 왔다가 로그인했다 — 이어서
        if (HubShowing) EnterHub();   // 장(양식 · 상세)을 보는 중이면 그대로 — 뒤로 오면 새로 받는다
    }

    private void Update()
    {
        NearHuntId = detail != null && detail.activeInHierarchy && current != null && NearMode(current) ? current["id"].AsInt : 0;
        if (form != null && form.activeInHierarchy && gpsText != null) PaintGps();
        if (form != null && form.activeInHierarchy && shapePreview != null)
        {
            // 고른 3D 모델을 미리보기가 못 열었다 — 숨겨도 보물상자로만 보이니 다시 고르게 한다
            if (objKind == "model" && shapePreview.ModelFailed)
            {
                ClearObject();
                pickNote = T("이 3D 모델은 열 수 없어요 — 다른 GLB 를 골라 주세요", "Couldn't open this 3D model — choose another GLB", "この3Dモデルは開けません — 別のGLBを選んでください", "无法打开此 3D 模型 — 请选择其他 GLB", "No se pudo abrir este modelo 3D — elige otro GLB");
                PaintShape();
            }
            if (shapePreview.Loading != previewLoading) { previewLoading = shapePreview.Loading; PaintPick(); }
            if (charWorking && Time.unscaledTime - charStart > CharTimeout)
            {
                Debug.LogError("[R0926HuntCard] 3D 캐릭터 시간 초과");
                charGen++; charWorking = false;
                PickFailed(T("이번엔 만들지 못했어요 — 다시 눌러 주세요", "Couldn't make it this time — try again", "今回は作れませんでした — もう一度押してください", "这次没能生成 — 请再试一次", "No se pudo crear esta vez — inténtalo de nuevo"));
            }
            else if (charWorking) PaintCharBusy();
        }
        if (detail != null && detail.activeInHierarchy && current != null && Time.unscaledTime >= nextNear && !busy)
        {
            nextNear = Time.unscaledTime + 8.5f;
            StartCoroutine(Near());
        }
        if (detail != null && detail.activeInHierarchy && current != null && Time.unscaledTime >= nextDist)
        {
            nextDist = Time.unscaledTime + 2f;
            PaintDistance();
        }
        // 보고 있는 동안 시작·끝·새 소식이 바뀐다 — 알림을 꺼 두었어도 30초마다 (글을 쓰는 중엔 미룬다)
        if (detail != null && detail.activeInHierarchy && current != null && Time.unscaledTime >= nextReload && !busy)
        {
            nextReload = Time.unscaledTime + 30f;
            if (!Typing()) StartCoroutine(ReloadDetail(current["id"].AsInt));
        }
    }

    // ── 위치 ──────────────────────────────────────────────
    // 장소 올리기·정보 수정과 같은 자리 (GeoHere) — Geospatial(VPS) 이 잡혀 있으면 그것(AR 보물 앵커와 같은 기준), 아니면 휴대폰 위치.
    // 예전엔 휴대폰 위치(float)만 봐서 숨긴 자리가 GPS 오차만큼 AR 보물과 어긋날 수 있었다. 보내고 저장하는 값은 소수 6자리 (10-26)
    internal static bool TryLocation(out double lat, out double lon, out float acc)
    {
        if (GeoHere.TryGet(out lat, out lon, out _, out acc))
        {
            lat = Math.Round(lat, 6); lon = Math.Round(lon, 6);
            return true;
        }
        acc = 0f;
        return false;
    }

    private static string Q(double v) => v.ToString("F6", CultureInfo.InvariantCulture);

    // ── 처음 화면 ─────────────────────────────────────────
    // 처음 화면은 늘 밑에 깔려 있고, 주최수칙 · 숨기기 양식 · 보물 정보는 그 위로 오른쪽에서 밀려 들어오는 장 (R0926SubPages · 12-03).
    // 장 부품이 없는 옛 장면이면 예전처럼 하나만 켠다. 장은 열 때 맨 위부터 · 처음 화면은 돌아와도 보던 자리 그대로
    private void Show(GameObject view, bool instant = false)
    {
        if (pages != null)
        {
            if (hub != null && !hub.activeSelf) hub.SetActive(true);
            if (view == hub) pages.Back(instant);
            else if (view != null) pages.Open((RectTransform)view.transform, instant);
        }
        else foreach (var v in new[] { hub, form, rules, detail }) if (v != null) v.SetActive(v == view);
        if (view == hub)
        {
            if (pages == null && hubScroll != null) hubScroll.verticalNormalizedPosition = 1f;
            return;
        }
        var sr = view == form ? formScroll : view == rules ? rulesScroll : detailScroll;
        if (sr != null) sr.verticalNormalizedPosition = 1f;
    }

    /// <summary>처음 화면이 보인다 (장이 떠 있지 않다)</summary>
    private bool HubShowing => pages != null ? isActiveAndEnabled && pages.Current == null : hub != null && hub.activeInHierarchy;

    /// <summary>숨기기 양식 장이 떠 있다 (나가는 중은 빼고) — 창이 꺼져 있어도 다시 열면 이 장이다</summary>
    private bool FormShowing => form != null && (pages != null ? pages.IsShowing((RectTransform)form.transform) : form.activeSelf);

    public void ShowHub() => ShowHub(false);

    private void ShowHub(bool instant)
    {
        if (FormShowing) SaveDraft();   // 쓰던 숨기기 — 다음에 열면 그대로
        Show(hub, instant);
        EnterHub();
    }

    // 처음 화면으로 왔다 (‹ · 밀어서 뒤로 · 창을 다시 열 때) — 근처 · 참여한 / 주최한 보물찾기를 다시 받는다
    private void EnterHub()
    {
        current = null;
        RefreshHub();
    }

    // 처음 화면 목록만 다시 받는다 — 떠 있는 장(보물 정보 등)은 그대로
    private void RefreshHub()
    {
        if (offBox != null) offBox.SetActive(false);
        if (!R0926HuntApi.CanCall) { ShowLoggedOut(); return; }
        if (loginBox != null) loginBox.SetActive(false);
        if (nearHead != null) nearHead.gameObject.SetActive(true);
        if (isActiveAndEnabled) StartCoroutine(LoadHub());
    }

    // 장 위를 오른쪽으로 밀어 닫았다 — ‹ 와 같다 (숨기기 양식이면 쓰던 것을 남긴다)
    private void OnSwipedBack(RectTransform page)
    {
        if (form != null && page == form.transform) SaveDraft();
        EnterHub();
    }

    // 로그인 전(또는 토큰 만료) — 목록을 못 불러오니 '근처에 없어요'·'내 게임' 대신 로그인 안내만 (없는 것처럼 보였다)
    private void ShowLoggedOut()
    {
        ClearRows(nearList, mineList);
        if (loginBox != null) loginBox.SetActive(true);
        if (nearHead != null) nearHead.gameObject.SetActive(false);
        if (nearEmpty != null) nearEmpty.gameObject.SetActive(false);
        if (mineHead != null) mineHead.SetActive(false);
        if (mineEmpty != null) mineEmpty.gameObject.SetActive(false);
        mineJoined = mineHosted = null;
    }

    private IEnumerator LoadHub()
    {
        int gen = ++hubGen;
        string q = TryLocation(out double lat, out double lon, out _) ? "?lat=" + Q(lat) + "&lon=" + Q(lon) : "";
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/hunts/nearby" + q, (c, r) => { code = c; j = r; });
        if (gen != hubGen) yield break;   // 그사이 다시 받기 시작했다
        if (code == 401) { ShowLoggedOut(); yield break; }
        if (code != 200) { if (nearEmpty != null) { nearEmpty.gameObject.SetActive(true); nearEmpty.text = T("보물찾기를 불러오지 못했어요", "Couldn't load treasure hunts", "宝探しを読み込めませんでした", "无法加载寻宝活动", "No se pudieron cargar las búsquedas del tesoro"); } yield break; }
        rulesAccepted = j["host_rules"]["accepted"].AsBool;
        rulesVersion = j["host_rules"]["version"].AsInt > 0 ? j["host_rules"]["version"].AsInt : 1;
        bool enabled = j["prefs"]["enabled"].AsBool || !j["prefs"].HasKey("enabled");
        R0926HuntPrefs.Take(j["prefs"]);
        R0926HuntList.Take(j);   // 장소 목록의 보물찾기 줄도 같은 응답으로
        if (offBox != null) offBox.SetActive(!enabled);

        ClearRows(nearList);
        var near = j["hunts"].AsArray;
        foreach (JSONNode h in near) AddRow(nearList, h);
        if (nearHead != null) nearHead.text = T("근처 보물찾기", "Nearby hunts", "近くの宝探し", "附近的寻宝", "Búsquedas cercanas") + (near.Count > 0 ? "  " + near.Count : "");
        if (nearEmpty != null)
        {
            nearEmpty.gameObject.SetActive(near.Count == 0 && enabled);   // 꺼 두었으면 offBox 가 이미 말한다 (같은 말이 두 줄 나왔다)
            nearEmpty.text = T("근처에 열린 보물찾기가 없어요 — 첫 보물을 숨겨 보세요", "No hunts nearby yet — hide the first treasure", "近くで開催中の宝探しはありません — 最初の宝を隠してみましょう", "附近还没有寻宝活动 — 来藏第一个宝藏吧", "Aún no hay búsquedas cerca — esconde el primer tesoro");
        }
        // 참가 중인 게임 · 내가 연 게임 — 보물 근처에 가면 AR 로 띄운다 (주최자는 보이기만)
        foreach (var key in new[] { "hosted", "joined" })
            foreach (JSONNode h in j[key].AsArray) R0926HuntTreasure.Track(h);
        // 참여한 / 주최한 보물찾기 — 끝난 것까지 따로 받는다 (못 받으면 위 응답의 진행 중 · 끝난 지 7일 안 것으로)
        JSONNode joined = j["joined"], hosted = j["hosted"];
        long mc = 0; JSONNode mj = null;
        yield return R0926HuntApi.Get("/api/hunts/mine" + q, (c, r) => { mc = c; mj = r; });
        if (gen != hubGen) yield break;
        if (mc == 200 && mj["ok"].AsBool) { joined = mj["joined"]; hosted = mj["hosted"]; }
        mineJoined = joined; mineHosted = hosted;
        PaintMine();
    }

    // ── 참여한 / 주최한 보물찾기 (12-03 대표님 「'참여한 보물찾기 / 주최한 보물찾기' 로 선택해서 볼 수 있도록」) ──
    private void PickMineTab(int t)
    {
        if (mineTab == t) return;
        mineTab = t;
        PlayerPrefs.SetInt(MineTabKey, t);
        PaintMine();
    }

    private void PaintMine()
    {
        bool hostedTab = mineTab == 1;
        if (mineHead != null) mineHead.SetActive(true);
        Tab(mineJoinedPill, mineJoinedLabel, !hostedTab, T("참여한 보물찾기", "Joined hunts", "参加した宝探し", "参加过的寻宝", "Participé"));
        Tab(mineHostedPill, mineHostedLabel, hostedTab, T("주최한 보물찾기", "Hosted hunts", "主催した宝探し", "主办过的寻宝", "Organicé"));
        ClearRows(mineList);
        int n = 0;
        var list = hostedTab ? mineHosted : mineJoined;
        if (list != null) foreach (JSONNode h in list.AsArray) { AddRow(mineList, h, hostedTab); n++; }
        if (mineEmpty == null) return;
        mineEmpty.gameObject.SetActive(n == 0);
        mineEmpty.text = hostedTab
            ? T("아직 주최한 보물찾기가 없어요 — 위에서 첫 보물을 숨겨 보세요", "You haven't hosted a hunt yet — hide your first treasure above", "まだ主催した宝探しはありません — 上から最初の宝を隠してみましょう", "还没有主办过寻宝 — 在上方藏下第一个宝藏吧", "Aún no has organizado ninguna búsqueda: esconde tu primer tesoro arriba")
            : T("아직 참여한 보물찾기가 없어요", "You haven't joined any hunts yet", "まだ参加した宝探しはありません", "还没有参加过寻宝", "Aún no has participado en ninguna búsqueda");
    }

    private static void Tab(Image pill, Text label, bool on, string text)
    {
        if (pill != null) pill.color = on ? TabOn : Color.clear;
        if (label != null) { label.text = text; label.color = on ? Color.white : Muted; }
    }

    private void ClearRows(params RectTransform[] lists)
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            var g = spawned[i];
            if (g == null) { spawned.RemoveAt(i); continue; }
            foreach (var l in lists)
                if (l != null && g.transform.parent == l) { Destroy(g); spawned.RemoveAt(i); break; }
        }
    }

    // hostedTab — '주최한 보물찾기' 칸: 배지가 게임 상태 (진행 중 · 예정 · 끝 · 취소됨)
    private void AddRow(RectTransform list, JSONNode h, bool hostedTab = false)
    {
        if (list == null || rowTemplate == null) return;
        var row = Instantiate(rowTemplate, list);
        row.SetActive(true);
        spawned.Add(row);
        string status = h["status"];
        var dot = row.transform.Find("Dot")?.GetComponent<Image>();
        if (dot != null) dot.color = status == "live" ? Teal : status == "scheduled" ? Amber : Muted;
        SetText(row, "Title", (h["official"].AsBool ? "★ " : "") + h["title"]);
        if (h["mode"] == "code" && row.transform.Find("Lock") is RectTransform lockIcon)   // 비밀번호를 건 보물 — 제목 앞 작은 자물쇠
        {
            lockIcon.gameObject.SetActive(true);
            if (row.transform.Find("Title") is RectTransform tr) tr.offsetMin += new Vector2(lockIcon.sizeDelta.x + 10, 0);
        }
        SetText(row, "Sub", Summary(h));
        var me = h["me"];
        string badge = hostedTab ? (status == "live" ? T("진행 중", "Live", "開催中", "进行中", "En curso")
                                  : status == "scheduled" ? T("예정", "Soon", "開始前", "未开始", "Pronto")
                                  : status == "cancelled" ? T("취소됨", "Cancelled", "中止", "已取消", "Cancelado")
                                  : T("끝", "Ended", "終了", "已结束", "Terminado"))
                     : h["is_host"].AsBool ? T("주최", "Host", "主催", "主办", "Tu juego")
                     : me["rank"].AsInt > 0 ? T("찾음", "Found", "発見", "已找到", "Encontrado")
                     : status == "ended" || status == "cancelled" ? T("끝", "Ended", "終了", "已结束", "Terminado")
                     : me["joined"].AsBool ? T("참가 중", "Joined", "参加中", "参加中", "Participando")
                     : h["full"].AsBool ? T("마감", "Full", "満員", "已满", "Completo") : T("보기", "View", "見る", "查看", "Ver");
        SetText(row, "Badge", badge);
        int id = h["id"].AsInt;
        var b = row.GetComponent<Button>();
        if (b != null) Wire(b, () => StartCoroutine(OpenDetail(id)));
    }

    private static void SetText(GameObject root, string child, string text)
    {
        var t = root.transform.Find(child)?.GetComponent<Text>();
        if (t != null) t.text = text ?? "";
    }

    private static string Summary(JSONNode h)
    {
        var parts = new List<string>();
        if (h.HasKey("distance_m")) parts.Add(Dist(h["distance_m"].AsFloat) + (h["coord_mode"] == "approx" ? T(" 근처", " away", " 付近", " 附近", " aprox.") : ""));
        else if (h.HasKey("distance_text")) parts.Add(h["distance_text"]);
        parts.Add(T("참가 ", "Players ", "参加 ", "参加 ", "Jugadores ") + PlayerCount(h));
        int wm = h["winners_max"].AsInt;
        parts.Add(wm > 0 ? T(h["found"].AsInt + "/" + wm + "명 찾음", h["found"].AsInt + "/" + wm + " found", h["found"].AsInt + "/" + wm + "人発見", h["found"].AsInt + "/" + wm + " 人找到", h["found"].AsInt + "/" + wm + " encontrados") : T(h["found"].AsInt + "명 찾음", h["found"].AsInt + " found", h["found"].AsInt + "人発見", h["found"].AsInt + " 人找到", h["found"].AsInt + " encontrados"));
        parts.Add(TimeText(h));
        return string.Join(" · ", parts);
    }

    // 참가 수 — 상한이 있으면 'N/M' (관리자 공식 게임은 상한 없이 'N')
    private static string PlayerCount(JSONNode h)
    {
        int mp = h["max_players"].AsInt;
        return h["participants"].AsInt + (mp > 0 ? "/" + mp : "");
    }

    private static string Dist(float m) => m < 1000f ? Mathf.RoundToInt(m) + "m" : (m / 1000f).ToString(m < 10000f ? "0.0" : "0", CultureInfo.InvariantCulture) + "km";

    private static DateTime? When(JSONNode n)
    {
        if (n == null || n.IsNull || string.IsNullOrEmpty(n.Value)) return null;
        if (DateTime.TryParse(n.Value, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)) return t;
        return null;
    }

    // 분은 올림 — 방금 만들거나 늘린 게임이 '1시간 59분'이 아니라 '2시간'으로 보이게. 10시간 안쪽은 분까지
    private static string Span(TimeSpan s)
    {
        int m = Mathf.Max(1, Mathf.CeilToInt((float)s.TotalMinutes));
        if (m < 60) return m + T("분", "m", "分", "分钟", " min");
        if (m < 600) return m / 60 + T("시간", "h", "時間", "小时", " h") + (m % 60 > 0 ? " " + m % 60 + T("분", "m", "分", "分钟", " min") : "");
        if (m < 2880) return (m + 30) / 60 + T("시간", "h", "時間", "小时", " h");
        return m / 1440 + T("일", "d", "日", "天", " días");
    }

    private static string TimeText(JSONNode h)
    {
        var now = DateTime.UtcNow;
        string status = h["status"];
        if (status == "scheduled") { var s = When(h["starts_at"]); return s.HasValue ? T(Span(s.Value - now) + " 뒤 시작", "Starts in " + Span(s.Value - now), Span(s.Value - now) + "後に開始", Span(s.Value - now) + "后开始", "Empieza en " + Span(s.Value - now)) : T("곧 시작", "Soon", "まもなく開始", "即将开始", "Pronto"); }
        if (status == "live") { var e = When(h["ends_at"]); return e.HasValue ? T(Span(e.Value - now) + " 남음", Span(e.Value - now) + " left", "残り" + Span(e.Value - now), "剩余 " + Span(e.Value - now), "Quedan " + Span(e.Value - now)) : T("진행 중", "Live", "開催中", "进行中", "En curso"); }
        var end = When(h["ended_at"]) ?? When(h["ends_at"]);
        if (end.HasValue)
        {
            var d = end.Value.ToLocalTime();
            string md = T(d.Month + "월 " + d.Day + "일", d.ToString("MMM d", CultureInfo.InvariantCulture), d.Month + "月" + d.Day + "日", d.Month + "月" + d.Day + "日", d.Day + "/" + d.Month);
            return status == "cancelled" ? T(md + " 취소됨", "Cancelled " + md, md + " 中止", md + " 已取消", "Cancelado el " + md) : T(md + " 끝남", "Ended " + md, md + "終了", md + "结束", "Terminó el " + md);
        }
        return status == "cancelled" ? T("취소됨", "Cancelled", "中止", "已取消", "Cancelado") : T("끝남", "Ended", "終了", "已结束", "Terminado");
    }

    // ── 숨기기 ────────────────────────────────────────────
    private void OnHero()
    {
        if (!R0926HuntApi.CanCall) { if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup(); return; }
        if (!rulesAccepted) StartCoroutine(OpenRules(true));
        else OpenForm();
    }

    private void OpenForm()
    {
        Show(form);
        if (formMsg != null) formMsg.text = "";
        pickNote = null;
        PaintForm();
    }

    // 양식을 지금 값대로 — 열 때 · 쓰던 양식으로 다시 열릴 때
    private void PaintForm()
    {
        foreach (var kv in chipBoxes) PaintChips(kv.Value, kv.Key);
        PaintCodeBox();
        PaintShape();
        PaintPrize();
        PaintAudience();
        PaintGift();
        PaintSubmit();
    }

    // ── 쓰던 숨기기 (12-03 대표님 「보물찾기 숨기기 기입하던 중 탭 꺼지면 해당 내용 모두 삭제되던데 모두 유지할 수 있도록」) ──
    // 글(제목 · 상품 · 힌트 · 비밀번호 · 비밀번호 힌트 · 3D 캐릭터 요청)과 고른 칩. 고른 사진 · 3D 모델 · 상품 사진은 앱이 켜져 있는 동안만 남는다.
    // 다 처음 그대로면 지운다 · 숨기면(Post) 지운다
    private (string key, InputField field)[] DraftFields => new[] { ("title", titleInput), ("prize", prizeInput), ("hint", hintInput), ("code", codeInput), ("question", questionInput), ("char", charRequest) };

    private void SaveDraft()
    {
        if (!built) return;
        var d = new JSONObject();
        bool any = withCode || gift;
        foreach (var (key, field) in DraftFields)
        {
            string s = field != null ? field.text : "";
            if (s.Length == 0) continue;
            d[key] = s;
            any = true;
        }
        var p = new JSONObject();
        foreach (var kv in picked)
        {
            p[kv.Key] = kv.Value;
            if (!chipInit.TryGetValue(kv.Key, out var first) || first != kv.Value) any = true;
        }
        d["picked"] = p;
        if (withCode) d["with_code"] = true;
        if (gift) d["gift"] = true;
        if (any) PlayerPrefs.SetString(DraftKey, d.ToString());
        else PlayerPrefs.DeleteKey(DraftKey);
    }

    private void LoadDraft()
    {
        string s = PlayerPrefs.GetString(DraftKey, "");
        if (string.IsNullOrEmpty(s)) return;
        JSONNode d = null;
        try { d = JSON.Parse(s); } catch (Exception) { d = null; }
        if (d == null || !d.IsObject) { PlayerPrefs.DeleteKey(DraftKey); return; }
        foreach (var (key, field) in DraftFields) if (field != null && d.HasKey(key)) field.text = d[key];
        var p = d["picked"];
        foreach (string key in p.Keys)
            if (chipValues.TryGetValue(key, out var ok) && ok.Contains(p[key].Value)) picked[key] = p[key].Value;   // 칩이 바뀌었으면(없는 값) 처음 값 그대로
        string audience = picked.TryGetValue("audience", out var a) ? a : "all";
        withCode = audience == "code" || d["with_code"].AsBool;   // 코드만 고른 게임은 늘 코드 (PickAudience 와 같은 규칙)
        gift = d["gift"].AsBool;   // 켜기 전 칩은 모른다 — 끄면 처음 값으로
        giftBefore = null;
        foreach (var kv in chipBoxes) PaintChips(kv.Value, kv.Key);
    }

    private void ClearDraft() => PlayerPrefs.DeleteKey(DraftKey);

    // 기본값 (10-26 대표님) — 보물상자 · 먼저 터치 · 당첨 1명 · 참가 100명 · 보이는 거리 10m · 참가 범위 10km · 모두 · 바로 · 일주일
    private void BuildChips()
    {
        Chips(shapeChips, "shape", Shapes, "chest");
        Chips(modeChips, "mode", Modes, "touch");
        Chips(winnerChips, "winners", Winners, "1");
        Chips(playerChips, "players", Players, "100");
        Chips(visibleChips, "visible", Visibles, "10");
        Chips(radiusChips, "radius", Radii, "10");
        Chips(audienceChips, "audience", Audiences, "all");
        Chips(startChips, "start", Starts, "0");
        Chips(durationChips, "duration", Durations, "10080");
    }

    private void Chips(RectTransform box, string key, (string v, string ko, string en, string ja, string zh, string es)[] defs, string initial)
    {
        if (box == null || chipTemplate == null) return;
        picked[key] = initial;
        chipInit[key] = initial;
        chipBoxes[key] = box;
        var values = new HashSet<string>();
        foreach (var d in defs) values.Add(d.v);
        chipValues[key] = values;
        foreach (var d in defs)
        {
            var c = Instantiate(chipTemplate, box);
            c.name = "Chip_" + d.v;
            c.SetActive(true);
            SetText(c, "Label", T(d.ko, d.en, d.ja, d.zh, d.es));
            string v = d.v;
            Wire(c.GetComponent<Button>(), () =>
            {
                if (key == "audience") { PickAudience(v); return; }
                picked[key] = v; PaintChips(box, key);
                if (key == "mode") PaintCodeBox();
                else if (key == "shape") { pickNote = null; if (v != "model") StopChar(); PaintShape(); }
                else if (key == "audience") PaintAudience();
            });
        }
        PaintChips(box, key);
    }

    private void PaintChips(RectTransform box, string key)
    {
        foreach (Transform c in box)
        {
            if (!c.gameObject.activeSelf || !c.name.StartsWith("Chip_")) continue;
            bool on = c.name == "Chip_" + picked[key] || (key == "audience" && withCode && c.name == "Chip_code");
            var img = c.GetComponent<Image>();
            if (img != null) img.color = on ? ChipOn : ChipOff;
            var l = c.Find("Label")?.GetComponent<Text>();
            if (l != null) { l.color = on ? Gold : Muted; l.fontStyle = on ? FontStyle.Bold : FontStyle.Normal; }
        }
    }

    private void PaintCodeBox()
    {
        bool code = picked.TryGetValue("mode", out var m) && m == "code";
        if (codeBox != null) codeBox.SetActive(code);
        if (shapePreview != null) shapePreview.Locked = code;   // 미리보기 보물에도 자물쇠
    }

    private void PaintGps()
    {
        if (!TryLocation(out _, out _, out float acc)) { gpsText.text = T("위치를 찾는 중이에요…", "Finding your location…", "位置を確認しています…", "正在获取位置…", "Buscando tu ubicación…"); gpsText.color = Muted; return; }
        int a = Mathf.RoundToInt(acc);
        bool good = acc > 0f && acc <= 30f;
        gpsText.text = good ? T("지금 서 있는 자리에 숨겨요 · 정확도 " + a + "m", "Hidden right where you stand · accuracy " + a + "m", "今立っている場所に隠します · 精度 " + a + "m", "藏在你现在站的位置 · 精度 " + a + "m", "Se esconde justo donde estás · precisión " + a + "m")
                            : T("정확도 " + a + "m — 하늘이 보이는 곳에서 잠시 기다려 주세요 (30m 이내)", "Accuracy " + a + "m — wait outdoors (need 30m)", "精度 " + a + "m — 空が見える場所で少しお待ちください（30m以内）", "精度 " + a + "m — 请在能看到天空的地方稍等（需 30m 以内）", "Precisión " + a + "m — espera al aire libre (máx. 30m)");
        gpsText.color = good ? Teal : Amber;
    }

    private void PaintSubmit()
    {
        string state = uploading ? T("올리는 중…", "Uploading…", "アップロード中…", "正在上传…", "Subiendo…")
                     : busy ? T("숨기는 중…", "Hiding…", "隠しています…", "正在藏宝…", "Escondiendo…") : null;
        if (submitLabel != null) submitLabel.text = state ?? T("이 자리에 보물 숨기기", "Hide the treasure here", "ここに宝を隠す", "在这里藏宝", "Esconder el tesoro aquí");
        if (reviewGoLabel != null) reviewGoLabel.text = state ?? T("숨기기", "Hide it", "隠す", "藏起来", "Esconderlo");
        if (reviewEdit != null) reviewEdit.interactable = !busy;
    }

    // 누구에게 — 모두·맞팔·팔로워 모두는 하나만, '참가 코드'는 그 위에 켜고 끈다. 하나도 안 고른 채로는 둘 수 없다:
    // 켜진 모두·맞팔·팔로워를 다시 누르면 코드가 켜져 있을 때만 꺼져 '코드만'이 되고, 코드만일 땐 코드 칩이 꺼지지 않는다
    private void PickAudience(string v)
    {
        string a = picked["audience"];
        if (v == "code")
        {
            if (a == "code") return;
            withCode = !withCode;
        }
        else if (v == a)
        {
            if (!withCode) return;
            picked["audience"] = "code";
        }
        else picked["audience"] = v;
        if (picked["audience"] == "code") withCode = true;
        if (audienceChips != null) PaintChips(audienceChips, "audience");
        PaintAudience();
    }

    /// <summary>누구에게 — all · friends · follower · code(코드만). 코드를 같이 고르면 all+code 처럼</summary>
    private string AudienceKey
    {
        get
        {
            string a = picked.TryGetValue("audience", out var x) ? x : "all";
            return a != "code" && withCode ? a + "+code" : a;
        }
    }

    private void PaintAudience()
    {
        if (audienceNote != null) audienceNote.text = AudienceText(AudienceKey);
    }

    // ── 선물로 숨기기 (12-12 대표님 「보물 선물하기」) ──
    private void ToggleGift()
    {
        if (busy) return;
        if (!gift)
        {
            giftBefore = new Dictionary<string, string>(picked);
            giftBeforeCode = withCode;
            foreach (var (key, v) in GiftPreset) if (picked.ContainsKey(key)) picked[key] = v;
            withCode = true;
            gift = true;
        }
        else EndGift();
        AfterGiftChips();
    }

    // 끄기 · 숨긴 뒤 — 켜기 전 칩으로 (앱을 껐다 켜서 모르면 처음 값으로)
    private void EndGift()
    {
        var before = giftBefore ?? chipInit;
        foreach (var (key, _) in GiftPreset)
            if (picked.ContainsKey(key) && before.TryGetValue(key, out var v)) picked[key] = v;
        withCode = (picked.TryGetValue("audience", out var a) && a == "code") || (giftBefore != null && giftBeforeCode);
        giftBefore = null;
        gift = false;
    }

    private void AfterGiftChips()
    {
        pickNote = null;
        if (Shape != "model") StopChar();
        foreach (var kv in chipBoxes) PaintChips(kv.Value, kv.Key);
        PaintCodeBox();
        PaintShape();
        PaintAudience();
        PaintGift();
        SaveDraft();
    }

    private void PaintGift()
    {
        if (giftBg != null) giftBg.color = gift ? Gold : new Color(Gold.r, Gold.g, Gold.b, 0.16f);
        if (giftLabel != null)
        {
            giftLabel.text = gift ? "선물로 숨기기 · 켜짐" : "선물로 숨기기";
            giftLabel.color = gift ? new Color(0.1f, 0.08f, 0.02f, 1f) : Gold;
        }
        if (giftNote != null)
            giftNote.text = gift ? "받는 사람 1명 · 참가 코드 · 하루 동안 · 30m 안에서 보이게 맞췄어요 — 숨긴 뒤 「선물 링크 보내기」로 받을 분께 보내 주세요"
                                 : "링크를 받은 한 사람에게 주는 선물 보물이에요 — 받는 분은 반려동물 인증 없이 바로 받아요";
    }

    // 숨긴 뒤 오른쪽 버튼 — 선물이면 「선물 링크 보내기」 (다른 말은 원래 「공유하기」 그대로)
    private void PaintShareLabel(bool forGift)
    {
        if (reviewShare == null) return;
        if (shareLoc == null)
        {
            shareLoc = reviewShare.GetComponentInChildren<R0926LocalizedText>(true);
            if (shareLoc != null) shareKo = shareLoc.ko;
        }
        if (shareLoc != null) shareLoc.Set(forGift ? "선물 링크 보내기" : shareKo, shareLoc.en, shareLoc.ja, shareLoc.zh, shareLoc.es);
    }

    private static string AudienceText(string a) => a switch
    {
        "friends" => T("나와 서로 팔로우하는 사람만 보고 참가할 수 있어요", "Only people who follow each other with you can see and join", "相互フォローの人だけが見て参加できます", "只有与你互相关注的人可以看到并参加", "Solo quienes os seguís mutuamente pueden verlo y unirse"),
        "follower" => T("나를 팔로우하는 사람만 보고 참가할 수 있어요 (맞팔 포함)", "Only your followers can see and join (mutuals included)", "あなたをフォローしている人だけが見て参加できます（相互フォローを含む）", "只有关注你的人可以看到并参加（含互关）", "Solo tus seguidores pueden verlo y unirse (mutuos incluidos)"),
        "code" => T("목록·알림에 나오지 않아요 — 숨기면 참가 코드가 만들어지고, 코드나 공유 링크를 받은 사람만 어디서든 참가할 수 있어요",
                    "Hidden from lists and alerts — a join code is made when you hide it, and only people with the code or link can join, from anywhere",
                    "一覧・通知には出ません — 隠すと参加コードが作られ、コードか共有リンクを受け取った人だけがどこからでも参加できます",
                    "不会出现在列表和通知中 — 藏好后会生成参加代码，只有收到代码或分享链接的人才能在任何地方参加",
                    "No aparece en listas ni avisos: al esconderlo se crea un código y solo quien tenga el código o el enlace puede unirse, desde cualquier lugar"),
        "all+code" => T("참가 범위 안의 우팡 사용자라면 누구나 보고 참가하고, 참가 코드나 공유 링크를 받은 사람은 어디서든 참가할 수 있어요",
                        "Anyone on WOOPANG within the join area can see and join — people with the join code or link can join from anywhere",
                        "参加範囲内のWOOPANGユーザーなら誰でも見て参加でき、参加コードか共有リンクを受け取った人はどこからでも参加できます",
                        "参加范围内的任何 WOOPANG 用户都可以看到并参加，收到参加代码或分享链接的人可在任何地方参加",
                        "Cualquier usuario de WOOPANG dentro del área puede verlo y unirse, y quien tenga el código o el enlace puede unirse desde cualquier lugar"),
        "friends+code" => T("나와 서로 팔로우하는 사람이 보고 참가하고, 참가 코드나 공유 링크를 받은 사람은 누구나 어디서든 참가할 수 있어요",
                            "Mutuals can see and join — anyone with the join code or link can join from anywhere",
                            "相互フォローの人が見て参加でき、参加コードか共有リンクを受け取った人は誰でもどこからでも参加できます",
                            "互关好友可以看到并参加，收到参加代码或分享链接的任何人都可在任何地方参加",
                            "Tus mutuos pueden verlo y unirse, y cualquiera con el código o el enlace puede unirse desde cualquier lugar"),
        "follower+code" => T("나를 팔로우하는 사람이 보고 참가하고(맞팔 포함), 참가 코드나 공유 링크를 받은 사람은 누구나 어디서든 참가할 수 있어요",
                             "Your followers can see and join (mutuals included) — anyone with the join code or link can join from anywhere",
                             "あなたのフォロワーが見て参加でき（相互フォローを含む）、参加コードか共有リンクを受け取った人は誰でもどこからでも参加できます",
                             "关注你的人可以看到并参加（含互关），收到参加代码或分享链接的任何人都可在任何地方参加",
                             "Tus seguidores pueden verlo y unirse (mutuos incluidos), y cualquiera con el código o el enlace puede unirse desde cualquier lugar"),
        _ => T("참가 범위 안의 우팡 사용자라면 누구나 보고 참가할 수 있어요", "Anyone on WOOPANG within the join area can see and join", "参加範囲内のWOOPANGユーザーなら誰でも見て参加できます", "参加范围内的任何 WOOPANG 用户都可以看到并参加", "Cualquier usuario de WOOPANG dentro del área puede verlo y unirse"),
    };

    // ── 보물 모양 ─────────────────────────────────────────
    private string Shape => picked.TryGetValue("shape", out var s) ? s : "chest";

    private void PaintShape()
    {
        string k = Shape;
        bool have = objData != null && objKind == k;
        if (shapePreview != null)
        {
            if (have && k == "photo") shapePreview.ShowPhoto(objTex);
            else if (have && k == "model") shapePreview.ShowModel(objData);
            else shapePreview.Show(k);   // 3D 모델을 아직 안 골랐으면 — 견본(티베탄 마스티프)
        }
        PaintPick();
    }

    private void PaintPick()
    {
        string k = Shape;
        bool file = k == "photo" || k == "model";
        if (pickRow != null) pickRow.SetActive(file);
        if (pickButton != null) pickButton.gameObject.SetActive(file);
        if (charButton != null) charButton.gameObject.SetActive(k == "model");
        if (charAsk != null) charAsk.SetActive(k == "model" && charOpen);
        if (pickCaption != null) pickCaption.gameObject.SetActive(file);
        PaintCharBusy();
        if (!file) return;
        bool have = objData != null && objKind == k;
        if (pickLabel != null)
            pickLabel.text = k == "photo" ? (have ? T("다른 사진 고르기", "Choose another photo", "別の写真を選ぶ", "选择其他照片", "Elegir otra foto") : T("앨범에서 사진 고르기", "Choose a photo", "アルバムから写真を選ぶ", "从相册选择照片", "Elegir una foto"))
                                          : (have ? T("다른 3D 모델 고르기", "Choose another 3D model", "別の3Dモデルを選ぶ", "选择其他 3D 模型", "Elegir otro modelo 3D") : T("3D 모델(GLB) 고르기", "Choose a 3D model (GLB)", "3Dモデル（GLB）を選ぶ", "选择 3D 模型（GLB）", "Elegir un modelo 3D (GLB)"));
        if (pickCaption == null || (charWorking && k == "model")) return;   // 만드는 중엔 PaintCharBusy 가 '작업 중..'
        bool warn = !string.IsNullOrEmpty(pickNote);
        pickCaption.color = warn ? Amber : Muted;
        if (warn) pickCaption.text = pickNote;
        else if (have && k == "photo") pickCaption.text = T("사진", "Photo", "写真", "照片", "Foto") + (objTex != null ? " " + objTex.width + "×" + objTex.height : "") + " · " + Size(objData.Length);
        else if (have) pickCaption.text = (objAi != null ? T("3D 캐릭터", "3D character", "3Dキャラ", "3D 角色", "Personaje 3D") + (objAi.Length > 0 ? " · " + objAi : "")
                                                         : T("3D 모델", "3D model", "3Dモデル", "3D 模型", "Modelo 3D")) + " · " + Size(objData.Length)
                                          + (shapePreview != null && shapePreview.Loading ? T(" · 불러오는 중…", " · loading…", " · 読み込み中…", " · 正在加载…", " · cargando…") : "");
        else pickCaption.text = k == "photo" ? T("고른 사진을 액자에 끼워 숨겨요", "Your photo goes in a frame as the treasure", "選んだ写真を額に入れて隠します", "所选照片会装进相框藏起来", "Tu foto se esconde en un marco")
                                             : T("GLB 한 파일 · 10MB 까지 — 고르면 여기서 먼저 보여 줘요", "One GLB file, up to 10MB — previewed here first", "GLB 1ファイル・10MBまで — 選ぶとここで先に確認できます", "单个 GLB 文件，最大 10MB — 选好后先在这里预览", "Un solo archivo GLB, hasta 10 MB — se previsualiza aquí");
    }

    private static string Size(int n) => n < 1024 * 1024 ? Mathf.Max(1, n / 1024) + "KB" : (n / 1048576f).ToString("0.0", CultureInfo.InvariantCulture) + "MB";

    private void OnPick()
    {
        if (busy) return;
        // 앞서 연 고르기 창의 답이 끝내 안 왔으면(창이 못 떴거나 앱 전환으로 잃음) 버리고 새로 연다 (CubeUploadManager 와 같이)
        if (pick.Waiting && !pick.TryAbandon()) { FormMsg(R0926PickerWait.BusyText); return; }
        StartCoroutine(Shape == "photo" ? PickPhoto() : PickModel());
    }

    private IEnumerator PickPhoto()
    {
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.Gallery)) { FormMsg(R0926PickerWait.BusyText); yield break; }
        bool answered = false;
        string path = null;
        int t = pick.Begin(R0926PickerWait.Source.Gallery);
        try
        {
            NativeGallery.GetImageFromGallery(p => { if (!pick.End(t)) return; path = p; answered = true; },
                T("보물 사진 고르기", "Choose a treasure photo", "宝の写真を選ぶ", "选择宝藏照片", "Elige la foto del tesoro"), "image/*");
        }
        catch (Exception) { pick.End(t); answered = true; }
        yield return new WaitUntil(() => answered || !pick.Holds(t));
        if (!answered || string.IsNullOrEmpty(path)) yield break;   // 표를 버렸거나 고르지 않고 닫았다 — 고른 것은 그대로
        if (pickCaption != null) { pickCaption.text = T("사진을 읽는 중…", "Reading the photo…", "写真を読み込み中…", "正在读取照片…", "Leyendo la foto…"); pickCaption.color = Muted; }
        yield return null;   // 사진 읽기는 화면을 멈춘다 — 안내를 먼저 그린다
        Texture2D tex = null;
        byte[] jpg = null;
        try
        {
            tex = NativeGallery.LoadImageAtPath(path, 1280, false, false);   // 서버도 긴 변 1280 으로 줄인다
            if (tex != null) jpg = tex.EncodeToJPG(85);
        }
        catch (Exception) { jpg = null; }
        if (jpg == null)
        {
            if (tex != null) Destroy(tex);
            PickFailed(T("이 사진은 열 수 없어요 — 다른 사진을 골라 주세요", "Couldn't open this photo — choose another", "この写真は開けません — 別の写真を選んでください", "无法打开这张照片 — 请选择其他照片", "No se pudo abrir esta foto — elige otra"));
            yield break;
        }
        TakeObject("photo", jpg, tex);
    }

    private IEnumerator PickModel()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        if (!NativeFilePicker.CheckPermission())
        {
            var perm = NativeFilePicker.Permission.Denied;
            bool asked = false;
            NativeFilePicker.RequestPermissionAsync(p => { perm = p; asked = true; });
            yield return new WaitUntil(() => asked);
            if (perm != NativeFilePicker.Permission.Granted) { PickFailed(T("파일을 열 권한이 없어요 — 설정에서 허용해 주세요", "No permission to open files — allow it in Settings", "ファイルを開く権限がありません — 設定で許可してください", "没有打开文件的权限 — 请在设置中允许", "Sin permiso para abrir archivos — actívalo en Ajustes")); yield break; }
        }
        string[] types = { "model/gltf-binary", "application/octet-stream", "*/*" };
#else
        string[] types = { "com.khronos.glb", "public.data", "public.item", "public.content" };
#endif
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.File)) { FormMsg(R0926PickerWait.BusyText); yield break; }
        bool answered = false;
        string path = null;
        int t = pick.Begin(R0926PickerWait.Source.File);
        try { NativeFilePicker.PickFile(p => { if (!pick.End(t)) return; path = p; answered = true; }, types); }
        catch (Exception) { pick.End(t); answered = true; }
        yield return new WaitUntil(() => answered || !pick.Holds(t));
        if (!answered || string.IsNullOrEmpty(path)) yield break;
        byte[] data = null;
        string err = null;
        try
        {
            if (new FileInfo(path).Length > ModelMax) err = R0926HuntApi.ErrorText("file_size", Lang);
            else data = File.ReadAllBytes(path);
        }
        catch (Exception) { err = T("파일을 읽지 못했어요 — 다시 골라 주세요", "Couldn't read the file — choose it again", "ファイルを読み込めませんでした — もう一度選んでください", "无法读取文件 — 请重新选择", "No se pudo leer el archivo — elígelo de nuevo"); }
        if (err == null && !IsGlb(data)) err = R0926HuntApi.ErrorText("file_type", Lang);
        if (err != null) { PickFailed(err); yield break; }
        TakeObject("model", data, null);
    }

    // ── 상품 사진 (11-06 대표님 — 할인쿠폰·QR 코드 캡처를 찾은 사람에게) ──
    private void OnPickPrize()
    {
        if (busy) return;
        if (pick.Waiting && !pick.TryAbandon()) { FormMsg(R0926PickerWait.BusyText); return; }
        StartCoroutine(PickPrize());
    }

    private IEnumerator PickPrize()
    {
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.Gallery)) { FormMsg(R0926PickerWait.BusyText); yield break; }
        bool answered = false;
        string path = null;
        int t = pick.Begin(R0926PickerWait.Source.Gallery);
        try
        {
            NativeGallery.GetImageFromGallery(p => { if (!pick.End(t)) return; path = p; answered = true; },
                T("상품 사진 고르기", "Choose a prize photo", "賞品の写真を選ぶ", "选择奖品照片", "Elige la foto del premio"), "image/*");
        }
        catch (Exception) { pick.End(t); answered = true; }
        yield return new WaitUntil(() => answered || !pick.Holds(t));
        if (!answered || string.IsNullOrEmpty(path)) yield break;
        if (prizePhotoLabel != null) prizePhotoLabel.text = T("사진을 읽는 중…", "Reading the photo…", "写真を読み込み中…", "正在读取照片…", "Leyendo la foto…");
        yield return null;
        Texture2D tex = null;
        byte[] jpg = null;
        try
        {
            tex = NativeGallery.LoadImageAtPath(path, PrizeSide, false, false);
            if (tex != null) jpg = tex.EncodeToJPG(92);
        }
        catch (Exception) { jpg = null; }
        if (jpg == null)
        {
            if (tex != null) Destroy(tex);
            PaintPrize();
            FormMsg(T("이 사진은 열 수 없어요 — 다른 사진을 골라 주세요", "Couldn't open this photo — choose another", "この写真は開けません — 別の写真を選んでください", "无法打开这张照片 — 请选择其他照片", "No se pudo abrir esta foto — elige otra"));
            yield break;
        }
        TakePrize(jpg, tex);
    }

    private void TakePrize(byte[] jpg, Texture2D tex)
    {
        ClearPrize();
        prizeData = jpg; prizeTex = tex;
        if (formMsg != null) formMsg.text = "";
        PaintPrize();
    }

    private void ClearPrize()
    {
        if (prizeTex != null) Destroy(prizeTex);
        prizeTex = null; prizeData = null; prizeUrl = null;
    }

    private void PaintPrize()
    {
        bool have = prizeData != null;
        if (prizePhotoThumb != null)
        {
            prizePhotoThumb.texture = prizeTex;
            Envelope(prizePhotoThumb, prizeTex);
            prizePhotoThumb.transform.parent.gameObject.SetActive(have);
        }
        if (prizePhotoRemove != null) prizePhotoRemove.gameObject.SetActive(have);
        if (prizePhotoLabel != null)
            prizePhotoLabel.text = have ? T("다른 사진으로 바꾸기", "Change photo", "別の写真に変える", "更换照片", "Cambiar foto")
                                        : T("＋ 상품 사진 (쿠폰·QR)", "+ Prize photo (coupon · QR)", "＋ 賞品の写真（クーポン・QR）", "＋ 奖品照片（优惠券·二维码）", "+ Foto del premio (cupón · QR)");
    }

    // 네모 칸을 꽉 채우게 — 넘치는 쪽은 칸의 마스크가 자른다
    private static void Envelope(RawImage img, Texture tex)
    {
        var f = img.GetComponent<AspectRatioFitter>();
        if (f != null && tex != null) f.aspectRatio = tex.width / (float)Mathf.Max(1, tex.height);
    }

    // 상세 — 주최자·찾은 사람은 사진(누르면 크게 · 저장), 다른 사람은 자물쇠와 '찾으면 열려요'
    private void PaintPrizePhoto(JSONNode h)
    {
        if (dPrizePhoto == null) return;
        string url = h.HasKey("prize_photo") ? (string)h["prize_photo"] : "";
        bool have = !string.IsNullOrEmpty(url), locked = !have && h["prize_photo_locked"].AsBool;
        dPrizePhoto.gameObject.SetActive(have || locked);
        dPrizePhoto.interactable = have;
        if (dPrizePhotoLock != null) dPrizePhotoLock.SetActive(locked);
        if (dPrizePhotoText != null)
            dPrizePhotoText.text = have ? T("상품 사진 보기  ›", "View the prize photo  ›", "賞品の写真を見る  ›", "查看奖品照片  ›", "Ver la foto del premio  ›") + "\n<size=36><color=#8C959D>"
                                          + T("눌러서 크게 보고 저장할 수 있어요", "Tap to view it large and save it", "タップで大きく表示・保存できます", "点击可放大查看并保存", "Toca para verla en grande y guardarla") + "</color></size>"
                                        : T("상품 사진이 있어요", "There's a prize photo", "賞品の写真があります", "有奖品照片", "Hay una foto del premio") + "\n<size=36><color=#8C959D>"
                                          + T("보물을 찾으면 열려요", "It unlocks when you find the treasure", "宝を見つけると開きます", "找到宝藏后即可查看", "Se desbloquea al encontrar el tesoro") + "</color></size>";
        if (!have) { SetPrizeThumb(null, null); return; }
        if (url == dPrizeFor) return;   // 받았거나 받는 중
        SetPrizeThumb(null, url);
        StartCoroutine(LoadDetailPrize(url));
    }

    private void SetPrizeThumb(Texture2D tex, string forUrl)
    {
        if (dPrizeTex != null && dPrizeTex != tex) Destroy(dPrizeTex);
        dPrizeTex = tex;
        dPrizeFor = forUrl;
        if (dPrizePhotoThumb == null) return;
        dPrizePhotoThumb.texture = tex;
        dPrizePhotoThumb.enabled = tex != null;
        Envelope(dPrizePhotoThumb, tex);
    }

    private IEnumerator LoadDetailPrize(string url)
    {
        Texture2D tex = null;
        yield return R0926HuntApi.LoadPrize(url, t => tex = t);
        if (url != dPrizeFor) { if (tex != null) Destroy(tex); yield break; }   // 그사이 다른 게임을 열었다
        if (tex == null) { dPrizeFor = null; yield break; }                     // 다음에 그릴 때 다시 받는다
        SetPrizeThumb(tex, url);
    }

    private void OpenPrizePhoto()
    {
        if (dPrizeTex == null || string.IsNullOrEmpty(dPrizeFor))
        {
            Toast(T("사진을 받는 중이에요 — 잠시만요", "Loading the photo — one moment", "写真を読み込み中です — 少々お待ちください", "正在加载照片 — 请稍候", "Cargando la foto — un momento"), 2f);
            return;
        }
        if (photoView != null) photoView.OpenPrize(dPrizeFor, dPrizeTex);
    }

    // GLB 2.0 한 파일 — 서버(_glb_ok)와 같은 앞머리 검사 (바깥 파일을 부르는지는 서버가 본다)
    private static bool IsGlb(byte[] d) =>
        d != null && d.Length >= 20 && d[0] == 0x67 && d[1] == 0x6C && d[2] == 0x54 && d[3] == 0x46
        && BitConverter.ToUInt32(d, 4) == 2 && BitConverter.ToUInt32(d, 8) == (uint)d.Length;

    private void TakeObject(string kind, byte[] data, Texture2D tex)
    {
        ClearObject();
        objKind = kind; objData = data; objTex = tex; pickNote = null;
        picked["shape"] = kind;
        if (shapeChips != null) PaintChips(shapeChips, "shape");
        PaintShape();
    }

    // ── 3D 캐릭터 생성 (11-12 대표님) — 요청사항 → '작업 중..'(견본·고른 모델은 그대로 돈다) → 이 칸에서 바로 · 숨기면 고른 GLB 처럼 올린다 ──
    private void ToggleChar()
    {
        if (busy) return;
        charOpen = !charOpen;
        PaintPick();
    }

    private void MakeChar()
    {
        if (busy || Shape != "model") return;
        string req = charRequest != null ? charRequest.text.Trim() : "";
        charVariant = req == charLast && objAi != null ? charVariant + 1 : 0;   // 같은 요청을 다시 → 다른 모습
        charLast = req;
        pickNote = null;
        StartCoroutine(CharWork(++charGen, req, charVariant));
    }

    private IEnumerator CharWork(int g, string req, int v)
    {
        charWorking = true;
        charStart = Time.unscaledTime;
        PaintPick();
        RevealPreview();
        R0926AiWork.Result r = null;
        yield return R0926AiWork.Character(req, v, x => r = x);
        if (g != charGen) yield break;   // 다시 눌렀거나 · 모양을 바꿨거나 · 시간 초과
        charWorking = false;
        if (r == null || r.Glb == null) { PickFailed(T("이번엔 만들지 못했어요 — 다시 눌러 주세요", "Couldn't make it this time — try again", "今回は作れませんでした — もう一度押してください", "这次没能生成 — 请再试一次", "No se pudo crear esta vez — inténtalo de nuevo")); yield break; }
        TakeObject("model", r.Glb, null);
        objAi = r.Label ?? "";
        PaintPick();
        RevealPreview();
    }

    private void StopChar()
    {
        if (!charWorking) return;
        charGen++;
        charWorking = false;
    }

    // 미리보기 칸 아래쪽과 고르기 칸 아래 — '작업 중' 뒤 점이 하나씩 (자리는 그대로)
    private void PaintCharBusy()
    {
        bool on = charWorking && Shape == "model";
        if (charBusyBox != null && charBusyBox.activeSelf != on) charBusyBox.SetActive(on);
        if (!on) return;
        int n = 1 + (int)(Time.unscaledTime * 3f) % 3;
        string s = T("작업 중", "Working", "作業中", "处理中", "Trabajando") + new string('.', n) + "<color=#00000000>" + new string('.', 3 - n) + "</color>";
        if (charBusy != null) charBusy.text = s;
        if (pickCaption != null)
        {
            pickCaption.text = T("3D 캐릭터 ", "3D character · ", "3Dキャラ ", "3D 角色 ", "Personaje 3D · ") + s;
            pickCaption.color = Muted;
        }
    }

    // 미리보기 칸의 윗부분이 화면 위로 밀려 있으면 양식을 내려 칸이 다 보이게 — 만든 캐릭터를 이 창에서 바로 본다
    private void RevealPreview()
    {
        if (formScroll == null || formScroll.content == null || shapePreview == null) return;
        var view = formScroll.viewport != null ? formScroll.viewport : (RectTransform)formScroll.transform;
        var c = new Vector3[4];
        ((RectTransform)shapePreview.transform).GetWorldCorners(c);
        float top = c[1].y;
        view.GetWorldCorners(c);
        float over = top - c[1].y;
        if (over <= 0f) return;
        float scale = Mathf.Max(0.0001f, formScroll.content.lossyScale.y);
        var p = formScroll.content.anchoredPosition;
        p.y = Mathf.Max(0f, p.y - over / scale - 24f);
        formScroll.StopMovement();
        formScroll.content.anchoredPosition = p;
    }

    // 고르다 못 연 파일 — 앞서 고른 것은 그대로 두고 칸 아래에 알린다
    private void PickFailed(string note)
    {
        pickNote = note;
        PaintPick();
    }

    private void ClearObject()
    {
        if (objTex != null) Destroy(objTex);
        objTex = null; objData = null; objKind = null; objUrl = null; objAi = null;
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 「선물로 숨기기」 상태 · 누르기</summary>
    public bool EditorGift => gift;
    public void EditorToggleGift() => ToggleGift();
    public void EditorOpenForm() { rulesAccepted = true; OpenForm(); }
    public string EditorPicked(string key) => picked.TryGetValue(key, out var v) ? v : null;
    public bool EditorWithCode => withCode;

    /// <summary>플레이 시험 — 고르기 창 없이 사진(JPG·PNG)·3D 모델(GLB)을 고른 것처럼</summary>
    public void EditorPick(string kind, byte[] bytes)
    {
        if (kind == "prize")
        {
            var pt = new Texture2D(2, 2);
            if (pt.LoadImage(bytes)) TakePrize(pt.EncodeToJPG(92), pt);
            else Destroy(pt);
            return;
        }
        if (kind == "photo")
        {
            var tex = new Texture2D(2, 2);
            if (tex.LoadImage(bytes)) TakeObject("photo", tex.EncodeToJPG(85), tex);
            else { Destroy(tex); PickFailed("photo"); }
        }
        else if (IsGlb(bytes)) TakeObject("model", bytes, null);
        else PickFailed(R0926HuntApi.ErrorText("file_type", Lang));
    }
#endif

    // 서버처럼 빈칸을 빼고 센 글자 수 (두 칸을 쓰는 이모지도 한 글자)
    private static int Letters(string s)
    {
        int n = 0;
        foreach (char c in s) if (!char.IsWhiteSpace(c) && !char.IsLowSurrogate(c)) n++;
        return n;
    }

    // ── 숨기기 → 확인 카드 → 올리기 (10-26 대표님 — 올리기 전에 한 번 보고 '숨기기') ──
    private void OnSubmit()
    {
        if (busy || !Validate(out _, out _, out _)) return;
        if (formMsg != null) formMsg.text = "";   // 앞서 틀렸던 안내 — 고치기로 돌아와도 남지 않게
        OpenReview();
    }

    private static string Field(InputField f) => f != null ? f.text.Trim() : "";

    // 양식 확인 — 틀리면 알림 줄(확인 카드가 떠 있으면 카드 안)에 적고 false
    private bool Validate(out double lat, out double lon, out float acc)
    {
        if (!TryLocation(out lat, out lon, out acc)) { Warn(T("위치를 아직 못 받았어요", "Location not available yet", "まだ位置情報を取得できていません", "尚未获取到位置", "Aún no hay ubicación")); return false; }
        if (Field(titleInput).Length == 0) { Warn(R0926HuntApi.ErrorText("title", Lang)); return false; }
        string shape = Shape;
        if (shape == "model" && charWorking) { Warn(T("3D 캐릭터를 만드는 중이에요 — 잠시만요", "Still making the 3D character — one moment", "3Dキャラを作成中です — 少々お待ちください", "正在生成 3D 角色 — 请稍候", "Creando el personaje 3D — un momento")); return false; }
        if ((shape == "photo" || shape == "model") && (objData == null || objKind != shape))
        {
            Warn(shape == "photo" ? T("보물로 쓸 사진을 골라 주세요", "Choose a photo for the treasure", "宝にする写真を選んでください", "请选择用作宝藏的照片", "Elige una foto para el tesoro")
                                  : T("보물로 쓸 3D 모델(GLB)을 고르거나 3D 캐릭터를 만들어 주세요", "Choose a 3D model (GLB) or make a 3D character for the treasure", "宝にする3Dモデル（GLB）を選ぶか、3Dキャラを作ってください", "请选择用作宝藏的 3D 模型（GLB）或生成 3D 角色", "Elige un modelo 3D (GLB) o crea un personaje 3D para el tesoro"));
            return false;
        }
        if (shape == "model" && shapePreview != null && shapePreview.Loading) { Warn(T("3D 모델을 불러오는 중이에요 — 잠시만요", "Still loading the 3D model — one moment", "3Dモデルを読み込み中です — 少々お待ちください", "正在加载 3D 模型 — 请稍候", "Cargando el modelo 3D — un momento")); return false; }
        // 비밀번호는 4자 — 비밀번호 힌트는 선택 (10-26 대표님 — 힌트는 모두 선택으로 통일 · 서버도 같은 규칙)
        if (picked["mode"] == "code" && Letters(codeInput != null ? codeInput.text : "") != R0926HuntApi.CodeLen) { Warn(R0926HuntApi.ErrorText("code", Lang)); return false; }
        // 12-12 대표님 「어떤 사진을 숨기든 뭔가 내용이 있어야하는데 아예 글만 있으면 좀 썰렁 · 선물용 보물찾기도 일반 보물찾기도 사진첨부 필수」 —
        // 상품 사진(기프트 카드 · 쿠폰) 없이는 숨기지 않는다 (서버도 같은 규칙 — prize_required). 다른 칸을 먼저 알려 주고 맨 끝에 묻는다
        if (prizeData == null) { Warn(R0926HuntApi.ErrorText("prize_required", Lang)); return false; }
        return true;
    }

    private void Warn(string s)
    {
        if (review != null && review.activeSelf && reviewMsg != null) { reviewMsg.text = s; reviewMsg.gameObject.SetActive(true); }
        else FormMsg(s);
    }

    private void OpenReview()
    {
        postedId = 0;
        if (review == null) { StartCoroutine(Post()); return; }   // 확인 카드를 아직 안 만든 장면 — 예전처럼 바로
        Reviewing = true;
        review.SetActive(true);
        PaintReview();
    }

    private void HideReview()
    {
        Reviewing = false;
        if (review != null) review.SetActive(false);
    }

    // 바깥(어두운 곳)·뒤로가기 — 올리는 중엔 그대로, 숨긴 뒤면 '확인'과 같이, 아니면 '고치기'와 같이
    private void OnReviewBack()
    {
        if (busy) return;
        if (postedId > 0) CloseDone(); else HideReview();
    }

    private void CloseDone()
    {
        int id = postedId;
        postedId = 0;
        HideReview();
        if (id > 0) StartCoroutine(OpenDetail(id));
    }

    private static string Pick((string v, string ko, string en, string ja, string zh, string es)[] defs, string v)
    {
        foreach (var d in defs) if (d.v == v) return T(d.ko, d.en, d.ja, d.zh, d.es);
        return v;
    }

    private static string Cut(string s, int n) => s.Length <= n ? s : s.Substring(0, n) + "…";

    // 확인 카드 — 고른 그대로 한 줄씩 (숨긴 뒤엔 시간 늘리기·끝내기만 된다)
    private void PaintReview()
    {
        TryLocation(out _, out _, out float acc);
        string none = T("없음", "None", "なし", "无", "Ninguno");
        string prize = Field(prizeInput), hint = Field(hintInput), question = Field(questionInput);
        bool locked = picked["mode"] == "code", code = picked["audience"] == "code", plusCode = !code && withCode;
        var rows = new List<(string, string)>
        {
            (T("제목", "Title", "タイトル", "标题", "Título"), Field(titleInput)),
            (T("상품", "Prize", "賞品", "奖品", "Premio"), PrizeRow(prize, none)),
            (T("힌트", "Hint", "ヒント", "提示", "Pista"), hint.Length > 0 ? Cut(hint, 60) : none),
            (T("보물 모양", "Shape", "宝の形", "宝藏外形", "Forma"), Pick(Shapes, Shape)),
            (T("찾는 방식", "How", "見つけ方", "寻宝方式", "Cómo"), locked ? T("비밀번호 ", "Password ", "パスワード ", "密码 ", "Contraseña ") + Field(codeInput) + (question.Length > 0 ? "\n" + T("힌트 ", "Hint ", "ヒント ", "提示 ", "Pista ") + Cut(question, 40) : "") : Pick(Modes, "touch")),
            (T("당첨 · 참가", "Winners · players", "当選 · 参加", "中奖 · 参加", "Ganadores · jugadores"), Pick(Winners, picked["winners"]) + " · " + T("최대 ", "up to ", "最大 ", "最多 ", "hasta ") + Pick(Players, picked["players"])),
            (T("보이는 거리", "Visible within", "見える距離", "可见距离", "Visible a"), Pick(Visibles, picked["visible"])),
            (T("참가 범위", "Join area", "参加範囲", "参加范围", "Área"), code ? T("코드를 받은 사람은 어디서든", "Anywhere, with the code", "コードを受け取った人はどこからでも", "收到代码的人可在任何地方参加", "Desde cualquier lugar, con el código")
                : Pick(Radii, picked["radius"]) + (plusCode ? T(" · 코드를 받은 사람은 어디서든", " · anywhere with the code", " · コードがあればどこからでも", " · 凭代码可在任何地方参加", " · con el código, desde cualquier lugar") : "")),
            (T("누구에게", "Who can join", "参加できる人", "谁可以参加", "Quién puede unirse"), Pick(Audiences, picked["audience"]) + (plusCode ? " + " + Pick(Audiences, "code") : "")),
            (T("시작 · 진행", "Start · length", "開始 · 期間", "开始 · 时长", "Inicio · duración"), Pick(Starts, picked["start"]) + " · " + Pick(Durations, picked["duration"])),
            (T("숨길 자리", "Spot", "隠す場所", "藏宝位置", "Lugar"), T("지금 서 있는 자리", "Where you stand now", "今立っている場所", "你现在站的位置", "Donde estás ahora") + (acc > 0f ? T(" · 정확도 ", " · accuracy ", " · 精度 ", " · 精度 ", " · precisión ") + Mathf.RoundToInt(acc) + "m" : "")),
        };
        if (gift) rows.Insert(0, ("선물", "링크를 받은 한 사람에게 — 반려동물 인증 없이 받아요"));
        if (reviewHead != null) reviewHead.text = T("이대로 숨길까요?", "Hide it like this?", "この内容で隠しますか？", "就这样藏起来吗？", "¿Lo escondemos así?");
        if (reviewSub != null) reviewSub.text = T("숨긴 뒤에는 내용을 고칠 수 없어요 — 한 번 더 확인해 주세요", "You can't edit it after hiding — please check once more", "隠した後は内容を修正できません — もう一度確認してください", "藏好后无法修改内容 — 请再确认一次", "No podrás editarlo después — revísalo una vez más");
        if (reviewNote != null) reviewNote.text = AudienceText(AudienceKey);
        if (reviewWarn != null)
        {
            reviewWarn.text = T("낚시성·도박·유해한 게임은 내려가고, 계정이 정지되거나 삭제될 수 있어요",
                                "Bait, gambling or harmful games are taken down, and the account may be suspended or deleted",
                                "釣り・賭博・有害なゲームは取り下げられ、アカウントが停止または削除されることがあります",
                                "诱导、赌博或有害的游戏会被撤下，账号可能被停用或删除",
                                "Los juegos engañosos, de apuestas o dañinos se retiran, y la cuenta puede suspenderse o eliminarse");
            reviewWarn.gameObject.SetActive(true);
        }
        if (reviewMsg != null) { reviewMsg.text = ""; reviewMsg.gameObject.SetActive(false); }
        if (reviewCodeBox != null) reviewCodeBox.SetActive(false);
        if (reviewRows != null)
        {
            reviewRows.gameObject.SetActive(true);
            for (int i = reviewRows.childCount - 1; i >= 0; i--)
            {
                var c = reviewRows.GetChild(i).gameObject;
                if (c != reviewRowTemplate) { c.SetActive(false); Destroy(c); }
            }
            if (reviewRowTemplate != null)
                foreach (var (k, v) in rows)
                {
                    var g = Instantiate(reviewRowTemplate, reviewRows);
                    g.SetActive(true);
                    SetText(g, "Label", k);
                    SetText(g, "Value", v);
                }
        }
        Set(reviewEdit, true); Set(reviewGo, true); Set(reviewShare, false); Set(reviewDone, false);
        PaintSubmit();
    }

    private string PrizeRow(string prize, string none)
    {
        if (prizeData == null) return prize.Length > 0 ? prize : none;
        string photo = T("사진 1장 — 찾은 사람에게만 보여요", "1 photo — only finders see it", "写真1枚 — 見つけた人だけに表示", "1 张照片 — 仅找到的人可见", "1 foto — solo la ve quien lo encuentre");
        return prize.Length > 0 ? prize + "\n" + photo : photo;
    }

    // 숨긴 뒤 — 같은 카드에 참가 코드 · 공유하기 · 확인 (참가 코드 게임은 코드·링크를 받은 사람만 들어온다)
    private void PaintDone()
    {
        bool hasCode = !string.IsNullOrEmpty(postedCode);
        if (reviewHead != null) reviewHead.text = T("보물을 숨겼어요!", "Treasure hidden!", "宝を隠しました！", "宝藏已藏好！", "¡Tesoro escondido!");
        if (reviewSub != null) reviewSub.text = postedTitle;
        if (reviewRows != null) reviewRows.gameObject.SetActive(false);
        if (reviewCodeBox != null) reviewCodeBox.SetActive(hasCode);
        if (reviewCode != null) reviewCode.text = postedCode ?? "";
        if (reviewNote != null) reviewNote.text = DoneText(postedAudience);
        if (postedGift)
        {
            if (reviewHead != null) reviewHead.text = "선물 보물을 숨겼어요!";
            if (reviewNote != null) reviewNote.text = "이 링크를 받은 사람만 참가할 수 있어요 — 「선물 링크 보내기」로 받을 분께 보내 주세요. 받는 분은 반려동물 인증 없이 바로 받아요";
        }
        if (reviewWarn != null) reviewWarn.gameObject.SetActive(false);
        if (reviewMsg != null) { reviewMsg.text = ""; reviewMsg.gameObject.SetActive(false); }
        Set(reviewEdit, false); Set(reviewGo, false); Set(reviewShare, true); Set(reviewDone, true);
        PaintShareLabel(postedGift);
    }

    private static string DoneText(string a) => a switch
    {
        "code" => T("이 코드나 공유 링크를 받은 사람만 어디서든 참가할 수 있어요 — 목록·알림에는 나오지 않으니 공유해 주세요",
                    "Only people with this code or the shared link can join, from anywhere — it isn't listed, so share it",
                    "このコードか共有リンクを受け取った人だけがどこからでも参加できます — 一覧に出ないので共有してください",
                    "只有收到此代码或分享链接的人才能在任何地方参加 — 不会出现在列表中，请分享出去",
                    "Solo quien tenga este código o el enlace puede unirse, desde cualquier lugar — no aparece en listas, así que compártelo"),
        "all+code" => T("참가 범위 안의 사람들이 목록에서 보고 참가하고, 이 코드나 공유 링크를 받은 사람은 어디서든 참가할 수 있어요",
                        "People in the join area will find it in their list — anyone with this code or the shared link can join from anywhere",
                        "参加範囲内の人が一覧で見つけて参加し、このコードか共有リンクを受け取った人はどこからでも参加できます",
                        "参加范围内的人会在列表中看到并参加，收到此代码或分享链接的人可在任何地方参加",
                        "La gente dentro del área lo verá en su lista, y quien tenga este código o el enlace puede unirse desde cualquier lugar"),
        "friends+code" => T("맞팔 친구에게 보이고, 이 코드나 공유 링크를 받은 사람은 누구나 어디서든 참가할 수 있어요",
                            "Mutuals can see it — anyone with this code or the shared link can join from anywhere",
                            "相互フォローの友だちに表示され、このコードか共有リンクを受け取った人は誰でもどこからでも参加できます",
                            "互关好友可见，收到此代码或分享链接的任何人都可在任何地方参加",
                            "Lo ven tus mutuos, y cualquiera con este código o el enlace puede unirse desde cualquier lugar"),
        "follower+code" => T("나를 팔로우하는 사람에게 보이고, 이 코드나 공유 링크를 받은 사람은 누구나 어디서든 참가할 수 있어요",
                             "Your followers can see it — anyone with this code or the shared link can join from anywhere",
                             "あなたのフォロワーに表示され、このコードか共有リンクを受け取った人は誰でもどこからでも参加できます",
                             "关注你的人可见，收到此代码或分享链接的任何人都可在任何地方参加",
                             "Lo ven tus seguidores, y cualquiera con este código o el enlace puede unirse desde cualquier lugar"),
        "friends" => T("맞팔 친구에게만 보여요 — 링크를 받아도 맞팔이 아니면 참가할 수 없어요", "Only mutuals can see it — people without a mutual follow can't join, even with the link", "相互フォローの友だちにだけ表示されます — リンクを受け取っても相互フォローでなければ参加できません", "仅互关好友可见 — 即使收到链接，非互关也无法参加", "Solo lo ven tus mutuos — sin seguimiento mutuo no pueden unirse, aunque tengan el enlace"),
        "follower" => T("나를 팔로우하는 사람에게만 보여요 — 링크를 받은 사람도 팔로우하면 참가할 수 있어요", "Only your followers can see it — people with the link can join once they follow you", "あなたのフォロワーにだけ表示されます — リンクを受け取った人もフォローすれば参加できます", "仅关注你的人可见 — 收到链接的人关注你后即可参加", "Solo lo ven tus seguidores — quien tenga el enlace puede unirse si te sigue"),
        _ => T("참가 범위 안의 사람들이 목록에서 보고 참가해요 — 공유하면 더 많은 사람이 찾아와요", "People in the join area will find it in their list — share it to bring more", "参加範囲内の人が一覧で見つけて参加します — 共有するともっと多くの人が来ます", "参加范围内的人会在列表中看到并参加 — 分享出去会有更多人来", "La gente dentro del área lo verá en su lista — compártelo para atraer a más"),
    };

    private IEnumerator Post()
    {
        if (busy || postedId > 0) yield break;
        if (!Validate(out double lat, out double lon, out float acc)) yield break;   // 카드를 보는 사이 위치·고른 파일이 바뀌었을 수 있다
        string title = Field(titleInput), prize = Field(prizeInput), audience = picked["audience"], audienceKey = AudienceKey;
        string shape = Shape;
        bool file = shape == "photo" || shape == "model";
        var b = new JSONObject();
        b["title"] = title;
        b["hint"] = Field(hintInput);
        b["mode"] = picked["mode"];
        if (picked["mode"] == "code")
        {
            b["code"] = Field(codeInput);
            b["question"] = Field(questionInput);
        }
        if (picked["winners"] == "all") b["winners_all"] = true; else b["winners"] = int.Parse(picked["winners"]);
        if (picked.TryGetValue("players", out var players)) b["max_players"] = int.Parse(players);
        b["prize"] = prize;
        b["visible_m"] = int.Parse(picked["visible"]);
        b["radius_km"] = float.Parse(picked["radius"], CultureInfo.InvariantCulture);
        b["coord_mode"] = "exact";   // 위치 공개 칩은 없앴다 — 늘 정확히 (10-26 대표님)
        b["audience"] = audience;
        if (audience != "code" && withCode) b["with_code"] = true;   // 코드도 같이 — 받은 사람은 누구나 어디서든 (11-08)
        b["start_in_min"] = int.Parse(picked["start"]);
        b["duration_min"] = int.Parse(picked["duration"]);
        b["lat"] = lat; b["lon"] = lon; b["acc"] = acc; b["mock"] = false;
        b["object_kind"] = shape;
        if (gift) b["gift"] = true;
        if (reviewMsg != null) reviewMsg.gameObject.SetActive(false);

        busy = true; PaintSubmit();
        if (file)
        {
            // 사진·3D 모델은 먼저 올리고 받은 주소로 숨긴다 — 숨기기가 막혀 다시 누르면 올린 주소를 그대로 쓴다
            if (string.IsNullOrEmpty(objUrl))
            {
                byte[] data = objData;
                uploading = true; PaintSubmit();
                long uc = 0; JSONNode uj = null;
                yield return R0926HuntApi.Upload("/api/hunts/object", data, shape == "photo" ? "treasure.jpg" : "treasure.glb", shape == "photo" ? "image/jpeg" : "model/gltf-binary",
                                                 new Dictionary<string, string> { { "kind", shape } }, (c, r) => { uc = c; uj = r; });
                uploading = false;
                string url = uc == 200 && uj != null && uj["ok"].AsBool ? (string)uj["url"] : null;
                if (string.IsNullOrEmpty(url) || !ReferenceEquals(objData, data))
                {
                    busy = false; PaintSubmit();
                    if (string.IsNullOrEmpty(url)) Warn(uc == 401 ? R0926HuntApi.ErrorText("login", Lang) : R0926HuntApi.ErrorText(uj != null ? (string)uj["error"] : null, Lang));
                    yield break;   // 올리는 사이 고른 파일이 바뀌었으면 — 바뀐 것을 보고 다시 누르게
                }
                objUrl = url;
            }
            b["object_url"] = objUrl;
        }
        if (prizeData != null && string.IsNullOrEmpty(prizeUrl))
        {
            // 상품 사진 — 보물 모양과 같이 먼저 올리고 받은 주소로 (찾은 사람·주최자만 받는다)
            byte[] pd = prizeData;
            uploading = true; PaintSubmit();
            long pc = 0; JSONNode pj = null;
            yield return R0926HuntApi.Upload("/api/hunts/object", pd, "prize.jpg", "image/jpeg",
                                             new Dictionary<string, string> { { "kind", "prize" } }, (c, r) => { pc = c; pj = r; });
            uploading = false;
            string purl = pc == 200 && pj != null && pj["ok"].AsBool ? (string)pj["url"] : null;
            if (string.IsNullOrEmpty(purl) || !ReferenceEquals(prizeData, pd))
            {
                busy = false; PaintSubmit();
                string pe = pj != null ? (string)pj["error"] : null;
                if (string.IsNullOrEmpty(purl)) Warn(pc == 401 ? R0926HuntApi.ErrorText("login", Lang) : R0926HuntApi.ErrorText(pe == "object" || pe == "file" ? "prize_photo" : pe, Lang));
                yield break;
            }
            prizeUrl = purl;
        }
        if (prizeData != null) b["prize_photo"] = prizeUrl;
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/hunts", b, (c, r) => { code = c; j = r; });
        busy = false; PaintSubmit();
        if (code == 200 && j["ok"].AsBool)
        {
            foreach (var f in new[] { titleInput, hintInput, codeInput, questionInput, prizeInput }) if (f != null) f.text = "";
            ClearDraft();   // 쓰던 숨기기는 이 보물로 끝
            ClearPrize(); PaintPrize();   // 상품 사진도 이 보물 것
            if (file)
            {
                // 고른 파일은 이 보물 것 — 다음 보물은 새로 고른다 (내 3D 모델은 AR 에서 다시 받지 않게 캐시에)
                if (shape == "model" && objData != null) GLBModelLoader.PreloadCache(R0926HuntApi.Url(objUrl), objData);
                ClearObject();
                charOpen = false; charLast = null;
                if (charRequest != null) charRequest.text = "";
                picked["shape"] = "chest";
                if (shapeChips != null) PaintChips(shapeChips, "shape");
                PaintShape();
            }
            R0926HuntList.Stale();
            postedId = j["hunt"]["id"].AsInt;
            postedCode = j["join_code"];
            postedTitle = title; postedPrize = prize; postedAudience = string.IsNullOrEmpty(postedCode) ? audience : audienceKey;   // 코드를 못 받았으면 코드 안내를 하지 않는다
            postedGift = gift && !string.IsNullOrEmpty(postedCode);
            if (gift) { EndGift(); AfterGiftChips(); }   // 선물은 이 보물로 끝 — 다음 숨기기는 켜기 전 칩으로
            if (review != null && review.activeSelf) PaintDone();
            else CloseDone();
            yield break;
        }
        if (j["error"] == "need_rules") { HideReview(); rulesAccepted = false; StartCoroutine(OpenRules(true)); yield break; }
        if (j["error"] == "prize_photo") prizeUrl = null;   // 올린 사진이 하루가 지나 치워졌다 — 다음엔 다시 올린다
        Warn(code == 401 ? R0926HuntApi.ErrorText("login", Lang) : R0926HuntApi.ErrorText(j["error"], Lang));
    }

    // ── 공유하기 (10-26 대표님 — 카톡·문자·SNS 로 널리) ──
    // 링크는 woopang.com/hunt/<번호>(?c=참가 코드) — 앱이 있으면 '우팡 앱에서 열기', 없으면 스토어. 좌표는 싣지 않는다
    private void Share(int id, string code, string title, string prize, bool forGift = false)
    {
        if (id <= 0) return;
        bool hasCode = !string.IsNullOrEmpty(code);
        forGift = forGift && hasCode;   // 선물 링크(g=1)는 코드가 있어야 — 받는 사람이 인증 없이 바로 참가한다
        var lines = new List<string> { (forGift ? "[우팡 보물 선물] " : T("[우팡 보물찾기] ", "[WOOPANG treasure hunt] ", "[WOOPANG 宝探し] ", "[WOOPANG 寻宝] ", "[WOOPANG búsqueda del tesoro] ")) + title };
        if (forGift) lines.Add("보물을 숨겨 두었어요 — 링크를 열면 반려동물 인증 없이 바로 참가돼요");
        if (!string.IsNullOrEmpty(prize)) lines.Add(T("상품: ", "Prize: ", "賞品: ", "奖品: ", "Premio: ") + prize);
        if (hasCode) lines.Add(T("참가 코드: ", "Join code: ", "参加コード: ", "参加代码: ", "Código: ") + code);
        lines.Add(R0926HuntApi.Url("hunt/" + id) + (hasCode ? "?c=" + code : "") + (forGift ? "&g=1" : ""));
        if (R0926Share.Text(string.Join("\n", lines), forGift ? "보물 선물 보내기" : T("보물찾기 공유하기", "Share treasure hunt", "宝探しを共有", "分享寻宝", "Compartir búsqueda del tesoro"))) return;
        string copied = T("링크를 복사했어요 — 붙여 넣어 보내 주세요", "Link copied — paste it to share", "リンクをコピーしました — 貼り付けて送ってください", "链接已复制 — 粘贴后发送即可", "Enlace copiado — pégalo para compartir");
        if (review != null && review.activeSelf) Warn(copied); else Toast(copied, 3f);
    }

    private void ShareCurrent()
    {
        if (current == null) return;
        Share(current["id"].AsInt, current["is_host"].AsBool ? (string)current["join_code"] : null, current["title"], current["prize"], current["gift"].AsBool);
    }

    // ── 공유 링크로 열기 (R0926HuntPush 가 부른다) ──
    private int linkId;
    private string linkCode;

    /// <summary>공유 링크(woopang://hunt?id=…&amp;c=…)로 들어왔다 — 코드가 있으면 바로 참가하고 그 게임 상세를, 없으면 상세만.
    /// 로그인 전이면 처음 화면에 코드를 넣어 두고, 로그인하면 이어서 연다</summary>
    public IEnumerator OpenLink(int id, string code)
    {
        if (!R0926HuntApi.CanCall)
        {
            linkId = id; linkCode = code;
            ShowHub();
            if (joinCodeInput != null && !string.IsNullOrEmpty(code)) joinCodeInput.text = code;
            Toast(T("로그인하면 이 보물찾기를 바로 열어요", "Log in to open this treasure hunt", "ログインするとこの宝探しを開きます", "登录后即可打开这个寻宝", "Inicia sesión para abrir esta búsqueda"), 3.5f);
            if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            yield break;
        }
        linkId = 0; linkCode = null;
        if (string.IsNullOrEmpty(code)) { yield return OpenDetail(id); yield break; }
        long rc = 0; JSONNode j = null;
        var b = new JSONObject(); b["code"] = code;
        yield return R0926HuntApi.Post("/api/hunts/join_code", b, (c, r) => { rc = c; j = r; });
        if (rc == 200)
        {
            if (joinCodeInput != null) joinCodeInput.text = "";
            R0926HuntList.Stale();
            Toast(T("참가했어요!", "Joined!", "参加しました！", "已参加！", "¡Te uniste!"), 2.5f);
            yield return OpenDetail(j["hunt"]["id"].AsInt);
            yield break;
        }
        if (j["error"] == "host") { yield return OpenDetail(id); yield break; }   // 내가 연 게임 — 상세로
        ShowHub();
        if (joinCodeInput != null) joinCodeInput.text = code;
        Toast(R0926HuntApi.ErrorText(j["error"], Lang), 3.5f);
    }

    private void FormMsg(string s)
    {
        if (formMsg != null) { formMsg.text = s; formMsg.color = Amber; }
    }

    // ── 주최수칙 ──────────────────────────────────────────
    private IEnumerator OpenRules(bool thenForm)
    {
        Show(rules);
        agreed = false;
        PaintAgree();
        if (agreeButton != null) agreeButton.gameObject.SetActive(thenForm || !rulesAccepted);
        if (agreeRow != null) agreeRow.gameObject.SetActive(thenForm || !rulesAccepted);
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/hunts/rules?lang=" + Lang, (c, r) => { code = c; j = r; });   // 다섯 말 (예전엔 ko 가 아니면 en)
        if (code != 200) { Toast(R0926HuntApi.ErrorText(code == 401 ? "login" : "", Lang), 3f); yield break; }
        rulesVersion = j["version"].AsInt;
        rulesAccepted = j["accepted"].AsBool;
        if (rulesTitle != null) rulesTitle.text = j["title"];
        if (agreeLabel != null) agreeLabel.text = j["agree"];
        for (int i = rulesList.childCount - 1; i >= 0; i--)
        {
            var c = rulesList.GetChild(i).gameObject;
            if (c != ruleTemplate) Destroy(c);
        }
        int n = 0;
        foreach (JSONNode it in j["items"].AsArray)
        {
            var g = Instantiate(ruleTemplate, rulesList);
            g.SetActive(true);
            SetText(g, "Icon/Num", (++n).ToString());   // 서버 글의 이모지는 앱 글꼴이 못 그린다 — 번호 원으로
            SetText(g, "Title", it["title"]);
            SetText(g, "Body", it["body"]);
            if (it["warn"].AsBool && g.transform.Find("Title")?.GetComponent<Text>() is Text wt) wt.color = Amber;   // 계정 정지·삭제 경고 줄
        }
    }

    private void PaintAgree()
    {
        if (agreeCheck != null) agreeCheck.SetActive(agreed);
        if (agreeBox != null) agreeBox.color = agreed ? Gold : new Color(1f, 1f, 1f, 0.26f);
        if (agreeButtonBg != null) agreeButtonBg.color = agreed ? Gold : new Color(1f, 1f, 1f, 0.1f);
        if (agreeButton != null) agreeButton.interactable = agreed;
        var l = agreeButton != null ? agreeButton.GetComponentInChildren<Text>() : null;
        if (l != null) { l.text = T("동의하고 보물 숨기기", "Agree and hide a treasure", "同意して宝を隠す", "同意并藏宝", "Aceptar y esconder un tesoro"); l.color = agreed ? new Color(0.1f, 0.08f, 0.02f, 1f) : Muted; }
    }

    private IEnumerator Accept()
    {
        if (!agreed) yield break;
        long code = 0; JSONNode j = null;
        var b = new JSONObject(); b["version"] = rulesVersion;
        yield return R0926HuntApi.Post("/api/hunts/rules/accept", b, (c, r) => { code = c; j = r; });
        if (code == 200) { rulesAccepted = true; OpenForm(); }
        else Toast(R0926HuntApi.ErrorText(j["error"], Lang), 3f);
    }

    // ── 코드로 참가 ───────────────────────────────────────
    private IEnumerator JoinByCode()
    {
        if (!R0926HuntApi.CanCall) { if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup(); yield break; }
        string c6 = joinCodeInput != null ? joinCodeInput.text.Trim() : "";
        if (c6.Length < 6) { Toast(T("참가 코드 6자리를 넣어 주세요", "Enter the 6-character code", "6桁の参加コードを入力してください", "请输入 6 位参加代码", "Introduce el código de 6 caracteres"), 3f); yield break; }
        long code = 0; JSONNode j = null;
        var b = new JSONObject(); b["code"] = c6;
        yield return R0926HuntApi.Post("/api/hunts/join_code", b, (c, r) => { code = c; j = r; });
        if (code == 200) { if (joinCodeInput != null) joinCodeInput.text = ""; R0926HuntList.Stale(); Toast(T("참가했어요!", "Joined!", "参加しました！", "已参加！", "¡Te uniste!"), 2.5f); StartCoroutine(OpenDetail(j["hunt"]["id"].AsInt)); }
        else Toast(R0926HuntApi.ErrorText(j["error"], Lang), 3f);
    }

    // ── 상세 ──────────────────────────────────────────────
    public IEnumerator OpenDetail(int id)
    {
        detailGen++;
        string q = TryLocation(out double lat, out double lon, out _) ? "?lat=" + Q(lat) + "&lon=" + Q(lon) : "";
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/hunts/" + id + q, (c, r) => { code = c; j = r; });
        if (code != 200)
        {
            // 팔로워 게임 링크를 받았는데 아직 팔로우 전 — 알리고 주최자 프로필을 연다 (팔로우하면 참가, 10-26)
            string host = j["error"] == "followers_only" ? (string)j["host_id"] : null;
            bool follow = !string.IsNullOrEmpty(host) && ProfileManager.Instance != null;
            Toast(R0926HuntApi.ErrorText(j["error"], Lang) + (follow ? T(" — 프로필에서 팔로우해 주세요", " — follow them from their profile", " — プロフィールからフォローしてください", " — 请在主页关注", " — síguelo desde su perfil") : ""), 3f);
            if (!follow) yield break;
            yield return new WaitForSecondsRealtime(1.6f);   // 알림을 읽을 틈 — 프로필이 추가 창 위로 덮는다
            if (!isActiveAndEnabled) yield break;
#if UNITY_EDITOR
            EditorFollowHost = host;
#endif
            ProfileManager.Instance.ShowProfile(host);
            yield break;
        }
        current = j["hunt"];
        Show(detail);
        PaintDetail();
        nextNear = Time.unscaledTime + 0.3f;
        nearRank = -1;
        nextReload = Time.unscaledTime + 30f;
        // 알림으로 바로 들어오면 처음 화면(설정값이 같이 오는 곳)을 거치지 않는다 — '가까워지면 진동' 값을 따로 받아 둔다
        if (!R0926HuntPrefs.Known)
            yield return R0926HuntApi.Get("/api/hunts/prefs", (c, r) => { if (c == 200) R0926HuntPrefs.Take(r["prefs"]); });
    }

    /// <summary>그 게임 소식(알림)이 왔을 때 — 그 게임 상세를 보고 있으면 다시 받고 true (R0926HuntPush 가 부른다 · 알림은 띄우지 않는다)</summary>
    public bool RefreshIfShowing(int id)
    {
        if (detail == null || !detail.activeInHierarchy || current == null || current["id"].AsInt != id) return false;
        nextReload = Time.unscaledTime + 30f;
        StartCoroutine(ReloadDetail(id));
        return true;
    }

    // 보던 자리(스크롤)는 그대로 두고 상태·소식만 다시 그린다 — 코드 칸은 근접 확인이 정한 대로 남긴다
    private IEnumerator ReloadDetail(int id)
    {
        int gen = detailGen;
        string q = TryLocation(out double lat, out double lon, out _) ? "?lat=" + Q(lat) + "&lon=" + Q(lon) : "";
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/hunts/" + id + q, (c, r) => { code = c; j = r; });
        if (code != 200 || gen != detailGen || busy || current == null || current["id"].AsInt != id || !detail.activeInHierarchy) yield break;
        bool wasNear = NearMode(current);
        bool codeOn = claimCodeBox != null && claimCodeBox.activeSelf;
        current = j["hunt"];
        PaintDetail();
        if (!NearMode(current)) yield break;
        if (wasNear) { if (claimCodeBox != null) claimCodeBox.SetActive(codeOn); }
        else { nextNear = Time.unscaledTime + 0.3f; nearRank = -1; }   // 방금 시작했다 — 근접 확인을 바로 (첫 확인은 기준만 잡는다)
    }

    private bool Typing() => (msgInput != null && msgInput.isFocused) || (claimCodeInput != null && claimCodeInput.isFocused);

    private void PaintDetail()
    {
        var h = current;
        // 근접 확인을 이 상세가 맡는다는 걸 지켜보기보다 먼저 — 참가 직후 같은 프레임에 AR 보물도 따로 물어 둘 중 하나가 429(slow_down)를 받았다
        NearHuntId = detail != null && detail.activeInHierarchy && NearMode(h) ? h["id"].AsInt : 0;
        R0926HuntTreasure.Track(h);   // 참가 중·아직 못 찾음이면 AR 보물을 지켜보고, 찾음·끝남이면 치운다
        var me = h["me"];
        bool host = h["is_host"].AsBool, joined = me["joined"].AsBool, found = me["rank"].AsInt > 0;
        string status = h["status"];
        bool open = status == "live" || status == "scheduled";
        if (dTitle != null) dTitle.text = (h["official"].AsBool ? "★ " : "") + h["title"];
        if (dStatus != null) { dStatus.text = TimeText(h); dStatus.color = status == "live" ? Teal : status == "scheduled" ? Amber : Muted; }
        var host_ = h["host"];
        if (dHostText != null)
        {
            string stars = host_["rating"].IsNull || host_["rating"].AsFloat <= 0 ? "" : "  ★" + host_["rating"].AsFloat.ToString("0.0", CultureInfo.InvariantCulture);
            dHostText.text = T("주최 ", "Host ", "主催 ", "主办 ", "Organiza ") + LocalName(host_["username"]) + stars + T("  · 주최 " + host_["hosted"].AsInt + "회", "  · hosted " + host_["hosted"].AsInt, "  · 主催 " + host_["hosted"].AsInt + "回", "  · 主办 " + host_["hosted"].AsInt + " 次", "  · organizó " + host_["hosted"].AsInt);
        }
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(h["hint"])) lines.Add(T("힌트  ", "Hint  ", "ヒント  ", "提示  ", "Pista  ") + h["hint"]);
        bool locked = h["mode"] == "code";
        lines.Add(T("찾는 방식  ", "How  ", "見つけ方  ", "寻宝方式  ", "Cómo  ") + (locked ? T("비밀번호 (4자)", "Password (4 characters)", "パスワード（4文字）", "密码（4 个字符）", "Contraseña (4 caracteres)") : T("먼저 터치한 사람", "First to touch", "先にタッチした人", "最先触碰的人", "Al tocar")));
        if (locked && !string.IsNullOrEmpty(h["question"])) lines.Add(T("비밀번호 힌트  ", "Password hint  ", "パスワードのヒント  ", "密码提示  ", "Pista de la contraseña  ") + h["question"]);
        int wm = h["winners_max"].AsInt;
        lines.Add(T("당첨  ", "Winners  ", "当選  ", "中奖  ", "Ganadores  ") + (wm > 0 ? T(wm + "명 · " + h["found"].AsInt + "명 찾음", wm + " · " + h["found"].AsInt + " found", wm + "人 · " + h["found"].AsInt + "人発見", wm + " 人 · " + h["found"].AsInt + " 人找到", wm + " · " + h["found"].AsInt + " encontrados") : T("찾는 사람 모두 · " + h["found"].AsInt + "명 찾음", "Everyone · " + h["found"].AsInt + " found", "見つけた人全員 · " + h["found"].AsInt + "人発見", "找到的人都中奖 · " + h["found"].AsInt + " 人找到", "Todos · " + h["found"].AsInt + " encontrados")));
        if (!string.IsNullOrEmpty(h["prize"])) lines.Add(T("상품  ", "Prize  ", "賞品  ", "奖品  ", "Premio  ") + h["prize"]);
        lines.Add(T("보이는 거리 ", "Visible within ", "見える距離 ", "可见距离 ", "Visible a ") + h["visible_m"].AsInt + "m" + (h["radius_km"].IsNull ? "" : T(" · 참가 범위 ", " · area ", " · 参加範囲 ", " · 参加范围 ", " · área ") + h["radius_km"].AsFloat.ToString("0.#", CultureInfo.InvariantCulture) + "km"));
        // 위치 공개 칩은 없앴다(10-26 — 늘 정확히). 예전에 대략·비공개로 숨긴 게임만 그 줄을 남긴다
        if (h["coord_mode"] != "exact") lines.Add(T("위치 공개  ", "Location  ", "位置の公開  ", "位置公开  ", "Ubicación  ") + (h["coord_mode"] == "approx" ? T("대략 " + h["approx_m"].AsInt + "m 원", "approx. " + h["approx_m"].AsInt + "m", "おおよそ " + h["approx_m"].AsInt + "m の円", "大致 " + h["approx_m"].AsInt + "m 范围", "aprox. " + h["approx_m"].AsInt + "m") : T("비공개", "hidden", "非公開", "不公开", "oculta")));
        if (host && !string.IsNullOrEmpty(h["join_code"])) lines.Add(T("참가 코드  ", "Join code  ", "参加コード  ", "参加代码  ", "Código  ") + h["join_code"]);
        bool full = h["full"].AsBool;
        lines.Add(T("참가  ", "Players  ", "参加  ", "参加  ", "Jugadores  ") + PlayerCount(h) + T("명", "", "人", "人", "") + (full ? T(" · 마감", " · full", " · 満員", " · 已满", " · completo") : ""));
        if (dInfo != null) dInfo.text = string.Join("\n", lines);
        PaintPrizePhoto(h);
        if (dMine != null)
            dMine.text = host ? (open ? T("내가 연 게임이에요 — 보물 근처에 가면 내 보물이 보여요", "You're the host — your treasure shows up when you're near it", "あなたが主催したゲームです — 宝の近くに行くと自分の宝が見えます", "这是你主办的游戏 — 走近宝藏就能看到", "Organizas este juego — verás tu tesoro cuando estés cerca")
                                      : T("내가 연 게임이에요", "You're the host", "あなたが主催したゲームです", "这是你主办的游戏", "Organizas este juego"))
                       : found ? T(me["rank"].AsInt + "번째로 찾았어요!", "You found it (#" + me["rank"].AsInt + ")", me["rank"].AsInt + "番目に見つけました！", "你第 " + me["rank"].AsInt + " 个找到了！", "¡Lo encontraste! (#" + me["rank"].AsInt + ")")
                       : me["gave_up"].AsBool ? T("못 찾았다고 남겼어요", "You marked it as not found", "見つけられなかったと記録しました", "已标记为未找到", "Lo marcaste como no encontrado")
                       : joined ? T("참가 중이에요 — 보물 근처에 가면 보물상자가 보여요", "Joined — the treasure chest shows up when you get close", "参加中です — 宝に近づくと宝箱が見えます", "已参加 — 走近宝藏会看到宝箱", "Participando — verás el cofre cuando estés cerca")
                       : open && full ? T("참가 인원이 다 찼어요 — 누가 나가면 자리가 생겨요", "This game is full — a spot opens if someone leaves", "参加人数がいっぱいです — 誰かが抜けると空きが出ます", "参加人数已满 — 有人退出就会空出名额", "Este juego está completo — habrá sitio si alguien sale")
                       : "";
        if (dMine != null) dMine.gameObject.SetActive(dMine.text.Length > 0);   // 참가 전엔 빈 줄이 '주최'와 '나와의 거리' 사이에 틈으로 남았다
        PaintDistance();

        Set(joinButton, open && !joined && !host && h["audience"] != "code" && !full);
        Set(shareButton, open && (host || h["audience"] == "all"));   // 맞팔·팔로워·코드 게임은 주최자만 퍼뜨린다
        Set(leaveButton, open && joined && !host && !found);
        Set(giveupButton, status == "live" && joined && !host && !found && !me["gave_up"].AsBool);
        if (extendRow != null) extendRow.SetActive(host && open && !h["ends_at"].IsNull);
        Set(endButton, host && open);
        Set(revealButton, host && !open && h["coord_mode"] != "exact");
        Set(profileButton, !host && me["can_rate"].AsBool);
        if (profileButton != null && me["can_rate"].AsBool)
        {
            var l = profileButton.GetComponentInChildren<Text>();
            if (l != null) l.text = me["my_rating"].AsInt > 0 ? T("주최자 프로필에서 별점 고치기", "Edit your rating on the host's profile", "主催者のプロフィールで評価を修正", "在主办者资料中修改评分", "Edita tu valoración en el perfil del organizador") : T("주최자 프로필에서 별점 남기기", "Rate on the host's profile", "主催者のプロフィールで評価する", "在主办者资料中评分", "Valora en el perfil del organizador");
        }
        if (msgBox != null) msgBox.SetActive(found || host);
        // 코드 칸은 근접 확인(Near)이 참가자에게 보이는 거리 안일 때만 켠다 — 주최자·찾은 사람·끝난 게임엔 없다
        if (claimCodeBox != null) claimCodeBox.SetActive(false);
        PaintFinders(h);

        // 소식
        for (int i = feedList.childCount - 1; i >= 0; i--)
        {
            var c = feedList.GetChild(i).gameObject;
            if (c != feedTemplate) Destroy(c);
        }
        var feed = h["feed"].AsArray;
        if (feedHead != null) feedHead.gameObject.SetActive(feed.Count > 0);
        foreach (JSONNode f in feed)
        {
            var g = Instantiate(feedTemplate, feedList);
            g.SetActive(true);
            string who = f["kind"] == "message" && !string.IsNullOrEmpty(f["user"]["username"]) ? f["user"]["username"] + ": " : "";
            var at = When(f["at"]);
            SetText(g, "Text", who + FeedText(f));
            SetText(g, "Time", at.HasValue ? at.Value.ToLocalTime().ToString("M/d HH:mm", CultureInfo.InvariantCulture) : "");
        }
    }

    // 서버의 소식 글은 한국어 한 줄이다(이미 쌓인 소식도) — 한국어가 아닌 기기엔 여기서 옮긴다. 모르는 글은 그대로
    private static string FeedText(JSONNode f)
    {
        string s = f["text"];
        if (string.IsNullOrEmpty(s) || f["kind"] == "message" || R0926LocalizedText.Lang() == "ko") return s;
        switch (s)
        {
            case "보물을 숨겼어요": return T(s, "The treasure is hidden", "宝物を隠しました", "宝物已藏好", "El tesoro está escondido");
            case "보물을 숨겼어요 — 곧 시작해요": return T(s, "The treasure is hidden — starting soon", "宝物を隠しました — まもなく開始", "宝物已藏好 — 即将开始", "El tesoro está escondido — empieza pronto");
            case "못 찾았어요": return T(s, "Gave up", "見つけられませんでした", "未能找到", "Se rindió");
            case "모든 보물을 찾았어요 — 보물찾기가 끝났어요": return T(s, "All treasures found — the hunt is over", "宝物がすべて見つかり、宝探しが終わりました", "宝物已全部找到，寻宝结束", "Se encontraron todos los tesoros — la búsqueda terminó");
            case "주최자가 보물찾기를 마쳤어요": return T(s, "The host ended the hunt", "主催者が宝探しを終了しました", "主办人已结束寻宝", "El organizador terminó la búsqueda");
            case "주최자가 보물 위치를 공개했어요": return T(s, "The host revealed the treasure's location", "主催者が宝物の場所を公開しました", "主办人已公开宝物位置", "El organizador reveló la ubicación del tesoro");
            case "보물찾기가 시작됐어요": return T(s, "The hunt has started", "宝探しが始まりました", "寻宝已开始", "La búsqueda ha comenzado");
            case "시간이 끝났어요": return T(s, "Time is up", "時間切れです", "时间已到", "Se acabó el tiempo");
        }
        const string foundTail = "님이 보물을 찾았어요! (";
        int cut = s.IndexOf(foundTail, StringComparison.Ordinal);
        if (cut > 0 && s.EndsWith(")"))
        {
            string name = LocalName(s.Substring(0, cut));
            string rank = s.Substring(cut + foundTail.Length, s.Length - cut - foundTail.Length - 1);
            if (rank.EndsWith("번째")) { string n = rank.Substring(0, rank.Length - 2); rank = T(rank, "#" + n, n + "番目", "第 " + n + " 位", "n.º " + n); }
            return T(s, name + " found the treasure! (" + rank + ")", name + "さんが宝物を見つけました！（" + rank + "）", name + " 找到了宝物！（" + rank + "）", "¡" + name + " encontró el tesoro! (" + rank + ")");
        }
        const string moreTail = " 늘었어요";
        if (s.EndsWith(moreTail))
        {
            string t = s.Substring(0, s.Length - moreTail.Length);
            if (t.EndsWith("일") && int.TryParse(t.Substring(0, t.Length - 1), out int d)) t = d + T("일", d == 1 ? " day" : " days", "日", " 天", d == 1 ? " día" : " días");
            else t = t.Replace("시간", T("시간", " h", "時間", " 小时", " h")).Replace("분", T("분", " min", "分", " 分钟", " min"));
            return T(s, "Extended by " + t, t + "延長されました", "已延长 " + t, "Ampliado " + t);
        }
        return s;
    }

    // 서버는 이름 없는 계정을 '사용자'라고 보낸다
    private static string LocalName(string name) => name == "사용자" ? T(name, "User", "ユーザー", "用户", "Usuario") : name;

    private static void Set(Button b, bool on) { if (b != null) b.gameObject.SetActive(on); }

    // 찾은 사람 (10-27 대표님) — 찾은 순서대로 프로필 사진·아이디, 내 줄은 '나'. 다섯 명까지 보이고 나머지는 '더 보기'
    // (내가 다섯 명 밖이면 내 줄은 덧붙인다). 나와 차단 관계인 사람은 서버가 뺀다. 시작 전 게임엔 칸이 없다
    private void PaintFinders(JSONNode h)
    {
        if (findersBox == null || findersList == null || finderTemplate == null) return;
        int id = h["id"].AsInt;
        if (id != findersFor) { findersFor = id; findersAll = false; }
        var list = h["finders"].AsArray;
        int found = Mathf.Max(h["found"].AsInt, list.Count);
        string status = h["status"];
        bool show = status != "scheduled" || found > 0;
        findersBox.SetActive(show);
        if (!show) return;
        // 참가 전이면 '참가하기·공유하기' 아래로 — 참가 버튼이 밀려 내려가지 않게. 그 밖엔 게임 정보 바로 아래 (현황)
        bool joinFirst = joinButton != null && joinButton.gameObject.activeSelf;
        Transform after = joinFirst ? (shareButton != null && shareButton.gameObject.activeSelf ? shareButton.transform : joinButton.transform)
                                    : dPrizePhoto != null && dPrizePhoto.gameObject.activeSelf ? dPrizePhoto.transform   // 상품 사진은 게임 정보에 붙여 둔다
                                    : dInfo != null ? dInfo.transform : null;
        if (after != null && after.parent == findersBox.transform.parent)
        {
            findersBox.transform.SetAsLastSibling();
            findersBox.transform.SetSiblingIndex(after.GetSiblingIndex() + 1);
        }
        if (findersHead != null) findersHead.text = T("찾은 사람 " + found + "명", "Found · " + found, "見つけた人 " + found + "人", "找到的人 " + found + " 人", "Encontrado · " + found);
        // 참가 인원·당첨 수는 바로 위 게임 정보에 있다 — 여기엔 남은 당첨 자리만 ('모두 당첨'·끝난 게임은 비움)
        int wm = h["winners_max"].AsInt, left = Mathf.Max(0, wm - found);
        bool open = status == "live" || status == "scheduled";
        if (findersStat != null)
            findersStat.text = wm > 0 && open ? T("남은 당첨 " + left + "자리", left + " left", "残り " + left + "枠", "剩余 " + left + " 个名额", "quedan " + left) : "";

        for (int i = findersList.childCount - 1; i >= 0; i--)
        {
            var c = findersList.GetChild(i).gameObject;
            c.SetActive(false);   // 지우는 건 프레임 끝 — 그 전에 레이아웃에서 빠지게
            Destroy(c);
        }
        int folded = 0;
        for (int i = 0; i < list.Count; i++)
        {
            if (i < FindersShown || list[i]["me"].AsBool || findersAll) AddFinder(list[i]);
            if (i >= FindersShown && !list[i]["me"].AsBool) folded++;
        }
        if (findersMore != null) findersMore.gameObject.SetActive(folded > 0);
        if (findersMoreText != null)
            findersMoreText.text = findersAll ? T("접기", "Show less", "閉じる", "收起", "Ver menos")
                                              : T(folded + "명 더 보기", "Show " + folded + " more", "あと " + folded + "人を見る", "再看 " + folded + " 人", "Ver " + folded + " más");
        if (findersEmpty != null)
        {
            findersEmpty.gameObject.SetActive(found == 0);
            findersEmpty.text = status == "ended" ? T("찾은 사람 없이 끝났어요", "Ended with no finders", "見つけた人なしで終了しました", "无人找到，游戏已结束", "Terminó sin ganadores")
                                                  : T("아직 찾은 사람이 없어요", "No one has found it yet", "まだ誰も見つけていません", "还没有人找到", "Nadie lo ha encontrado aún");
        }
    }

    private void AddFinder(JSONNode f)
    {
        var g = Instantiate(finderTemplate, findersList);
        g.SetActive(true);
        string name = f["username"];
        name = LocalName(string.IsNullOrEmpty(name) ? "사용자" : name);
        SetText(g, "Name", name.Length > 12 ? name.Substring(0, 11) + "…" : name);
        bool me = f["me"].AsBool;
        var tag = g.transform.Find("Me");
        if (tag != null) { tag.gameObject.SetActive(me); SetText(tag.gameObject, "Pill/Text", T("나", "Me", "自分", "我", "Yo")); }
        int rank = f["rank"].AsInt;
        var at = When(f["at"]);
        string when = "";
        if (at.HasValue)
        {
            var local = at.Value.ToLocalTime();
            when = local.ToString(local.Date == DateTime.Now.Date ? "HH:mm" : "M/d", CultureInfo.InvariantCulture);
        }
        SetText(g, "Rank", "<color=#E8BF4F><b>" + T(rank + "번째", "#" + rank, rank + "番目", "第 " + rank + " 个", "#" + rank) + "</b></color>" + (when != "" ? "   " + when : ""));
        FillFace(g.transform.Find("Avatar"), name, f["avatar_url"]);
        string uid = f["id"];
        var b = g.GetComponent<Button>();
        if (me || string.IsNullOrEmpty(uid)) { if (b != null) b.enabled = false; }
        else Wire(b, () => OpenFinder(uid));
    }

#if UNITY_EDITOR
    public static string EditorFinderProfile;   // 플레이 시험 — 찾은 사람 줄을 눌러 연 프로필
#endif

    private static void OpenFinder(string uid)
    {
#if UNITY_EDITOR
        EditorFinderProfile = uid;
#endif
        if (ProfileManager.Instance != null) ProfileManager.Instance.ShowProfile(uid);   // 추가 창 위로 덮는다
    }

    // 친구 지도와 같은 동그라미 — 사진이 없거나 아직 못 받았으면 바탕색 위 첫 글자
    private void FillFace(Transform avatar, string name, string url)
    {
        if (avatar == null) return;
        var bg = avatar.Find("Face")?.GetComponent<Image>();
        if (bg != null) { bg.color = R0926FriendsMap.Palette[(name.GetHashCode() & 0x7fffffff) % R0926FriendsMap.Palette.Length]; R0926AvatarGloss.Put(bg); }   // 왼쪽 위 빛 (12-06)
        SetText(avatar.gameObject, "Face/Initial", name.Substring(0, char.IsSurrogatePair(name, 0) ? 2 : 1).ToUpperInvariant());
        var photo = avatar.Find("Face/Photo")?.GetComponent<RawImage>();
        if (photo == null) return;
        photo.enabled = false;
        if (string.IsNullOrEmpty(url)) return;
        if (!faces.TryGetValue(url, out var tex)) { StartCoroutine(LoadFace(url)); return; }
        if (tex == null) return;
        photo.texture = tex;
        float a = (float)tex.width / Mathf.Max(1, tex.height);   // 가운데 정사각형만 — 눌려 보이지 않게
        photo.uvRect = a > 1f ? new Rect((1f - 1f / a) / 2f, 0f, 1f / a, 1f) : new Rect(0f, (1f - a) / 2f, 1f, a);
        photo.enabled = true;
    }

    private IEnumerator LoadFace(string url)
    {
        faces[url] = null;   // 받는 동안 같은 사진을 또 받지 않게 — 못 받으면 첫 글자로 두고 다음에 그릴 때 다시
        using (var req = UnityWebRequestTexture.GetTexture(ApiConfig.Secure(url)))
        {
            req.timeout = 10;
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { faces.Remove(url); yield break; }
            faces[url] = DownloadHandlerTexture.GetContent(req);
        }
        if (current != null && findersBox != null && findersBox.activeInHierarchy) PaintFinders(current);
    }

    // 보물 근처 알림을 받는 중(참가·진행 중·아직 못 찾음)엔 그 줄을 Near() 가 쓴다
    private static bool NearMode(JSONNode h) =>
        h["status"] == "live" && h["me"]["joined"].AsBool && !h["is_host"].AsBool && h["me"]["rank"].AsInt <= 0;

    // 나와의 거리 (2026-10-06 대표님: 눌렀을 때 얼마나 먼지) — 좌표를 받은 게임(정확 공개·주최자)은 내 위치로 바로 잰다(걸으면 바뀐다).
    // 대략 공개는 원 가운데까지 100m 단위, 비공개는 서버가 준 굵은 거리('1km 이내')만
    private void PaintDistance()
    {
        var h = current;
        if (dNear == null || h == null || NearMode(h)) return;
        bool have = TryLocation(out double lat, out double lon, out _);
        string d = null;
        if (have && h.HasKey("lat")) d = Dist(Meters(lat, lon, h["lat"].AsDouble, h["lon"].AsDouble));
        else if (have && h.HasKey("approx_lat"))
        {
            float m = Meters(lat, lon, h["approx_lat"].AsDouble, h["approx_lon"].AsDouble);
            d = m <= h["approx_m"].AsFloat ? T("대략 위치 원 안이에요", "inside the rough area", "おおよその範囲の中です", "在大致范围内", "dentro del área aproximada") : T("약 ", "about ", "約 ", "约 ", "unos ") + Dist(Mathf.Round(m / 100f) * 100f);
        }
        else if (h.HasKey("distance_m")) d = (h["coord_mode"] == "approx" ? T("약 ", "about ", "約 ", "约 ", "unos ") : "") + Dist(h["distance_m"].AsFloat);
        else if (h.HasKey("distance_text")) d = h["distance_text"];
        dNear.text = d != null ? T("나와의 거리  ", "Distance  ", "自分との距離  ", "与我的距离  ", "Distancia  ") + d : T("나와의 거리 — 위치를 찾는 중이에요", "Distance — finding your location", "自分との距離 — 位置を確認しています", "与我的距离 — 正在获取位置", "Distancia — buscando tu ubicación");
        dNear.color = Ink;
    }

    private static float Meters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000.0, Rad = Math.PI / 180.0;
        double dLat = (lat2 - lat1) * Rad, dLon = (lon2 - lon1) * Rad;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) + Math.Cos(lat1 * Rad) * Math.Cos(lat2 * Rad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return (float)(R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a)));
    }

#if UNITY_EDITOR
    public static int EditorBuzzes;   // 플레이 시험이 센다 (에디터엔 진동이 없다)
    public static string EditorFollowHost;   // 팔로워 게임 링크로 연 주최자 프로필 (시험 아이디는 실제 서버에 프로필이 없어 창이 안 뜬다)
#endif

    internal static void Buzz()
    {
#if UNITY_EDITOR
        EditorBuzzes++;
#else
        Handheld.Vibrate();
#endif
    }

    private IEnumerator Near()
    {
        var h = current;
        if (h == null || h["status"] != "live" || !h["me"]["joined"].AsBool || h["is_host"].AsBool || h["me"]["rank"].AsInt > 0) yield break;
        if (!TryLocation(out double lat, out double lon, out float acc)) { if (dNear != null) dNear.text = T("위치를 찾는 중이에요…", "Finding your location…", "位置を確認しています…", "正在获取位置…", "Buscando tu ubicación…"); yield break; }
        var b = new JSONObject(); b["lat"] = lat; b["lon"] = lon; b["acc"] = acc;
        long code = 0; JSONNode j = null;
        int id = h["id"].AsInt;
        yield return R0926HuntApi.Post("/api/hunts/" + id + "/near", b, (c, r) => { code = c; j = r; });
        R0926HuntTreasure.Apply(id, code, j);   // 같은 결과로 AR 보물도 — 따로 묻지 않는다
        if (current == null || current["id"].AsInt != id || code != 200) yield break;
        string band = j["band"];
        bool visible = j["visible"].AsBool;
        string bandText = band == "30m" ? T("30m 안 — 거의 다 왔어요!", "Within 30m — almost there!", "30m以内 — もうすぐです！", "30m 以内 — 快到了！", "A menos de 30m — ¡casi llegas!")
                        : band == "100m" ? T("100m 안", "Within 100m", "100m以内", "100m 以内", "A menos de 100m")
                        : band == "300m" ? T("300m 안", "Within 300m", "300m以内", "300m 以内", "A menos de 300m")
                        : band == "1km" ? T("1km 안", "Within 1km", "1km以内", "1km 以内", "A menos de 1km")
                        : T("아직 멀어요", "Still far", "まだ遠いです", "还很远", "Aún lejos");
        if (j.HasKey("distance_m")) bandText += " · " + Dist(j["distance_m"].AsFloat);
        if (visible) bandText = T("보물이 보이는 거리예요", "In view", "宝が見える距離です", "已进入可见范围", "A la vista");
        if (dNear != null) { dNear.text = bandText; dNear.color = visible ? Gold : Ink; }
        // 가까워지면 진동 — 단계가 한 칸이라도 가까워질 때만 (상세를 연 뒤 첫 확인은 기준만 잡는다 · 설정에서 끌 수 있다)
        int rank = visible ? 5 : band == "30m" ? 4 : band == "100m" ? 3 : band == "300m" ? 2 : band == "1km" ? 1 : 0;
        if (nearRank >= 0 && rank > nearRank && R0926HuntPrefs.NotifyNear) Buzz();
        nearRank = rank;
        if (claimCodeBox != null) claimCodeBox.SetActive(visible && current["mode"] == "code");
    }

    private IEnumerator Claim()
    {
        if (busy || current == null) yield break;
        if (!TryLocation(out double lat, out double lon, out float acc)) yield break;
        var b = new JSONObject(); b["lat"] = lat; b["lon"] = lon; b["acc"] = acc; b["mock"] = false;
        b["device_id"] = SystemInfo.deviceUniqueIdentifier;
        if (current["mode"] == "code" && claimCodeInput != null) b["code"] = claimCodeInput.text.Trim();
        busy = true;
        long code = 0; JSONNode j = null;
        int id = current["id"].AsInt;
        yield return R0926HuntApi.Post("/api/hunts/" + id + "/claim", b, (c, r) => { code = c; j = r; });
        busy = false;
        string result = j["result"];
        switch (result)
        {
            case "found":
                if (claimCodeInput != null) claimCodeInput.text = "";
                R0926HuntTreasure.Untrack(id);
                R0926HuntList.Stale();
                if (!R0926HuntCelebrate.Show(id, current["title"], j["rank"].AsInt, j["total"].AsInt, j["ended"].AsBool, current["prize"], current["host"]["username"], current["object_kind"], current["object_url"], null, current["mode"] == "code",
                                             j.HasKey("prize_photo") ? (string)j["prize_photo"] : null))
                    Toast(T("보물을 찾았어요! " + j["rank"].AsInt + "번째", "You found it! #" + j["rank"].AsInt, "宝を見つけました！" + j["rank"].AsInt + "番目", "找到宝藏了！第 " + j["rank"].AsInt + " 个", "¡Lo encontraste! #" + j["rank"].AsInt), 4f);
                StartCoroutine(OpenDetail(id));
                break;
            case "need_code": Toast(T("비밀번호를 넣어 주세요", "Enter the password", "パスワードを入力してください", "请输入密码", "Introduce la contraseña") + (string.IsNullOrEmpty(j["question"]) ? "" : " — " + j["question"]), 3.5f); if (claimCodeBox != null) claimCodeBox.SetActive(true); break;
            case "wrong_code": Toast(T("비밀번호가 달라요 — 남은 기회 " + j["tries_left"].AsInt + "번", "Wrong password — " + j["tries_left"].AsInt + " tries left", "パスワードが違います — 残り " + j["tries_left"].AsInt + "回", "密码错误 — 还剩 " + j["tries_left"].AsInt + " 次机会", "Contraseña incorrecta — quedan " + j["tries_left"].AsInt + " intentos"), 3f); break;
            case "locked": Toast(T("10분 동안 비밀번호를 넣을 수 없어요", "Password locked for 10 minutes", "10分間パスワードを入力できません", "10 分钟内无法输入密码", "Contraseña bloqueada 10 minutos"), 3f); break;
            case "too_far": Toast(T("조금만 더 가까이 — " + j["remaining_m"].AsInt + "m", "A bit closer — " + j["remaining_m"].AsInt + "m", "もう少し近くへ — " + j["remaining_m"].AsInt + "m", "再靠近一点 — " + j["remaining_m"].AsInt + "m", "Un poco más cerca — " + j["remaining_m"].AsInt + "m"), 3f); break;
            case "taken": Toast(T("아쉽게도 다른 사람이 먼저 찾았어요", "Someone found it first", "残念、ほかの人が先に見つけました", "可惜，别人先找到了", "Alguien lo encontró primero"), 3.5f); StartCoroutine(OpenDetail(id)); break;
            case "ended": Toast(T("게임이 끝났어요", "The game has ended", "ゲームが終了しました", "游戏已结束", "El juego terminó"), 3f); StartCoroutine(OpenDetail(id)); break;
            case "weak_gps": Toast(R0926HuntApi.ErrorText("weak_gps", Lang), 3.5f); break;
            case "device_used": Toast(T("이 기기로는 이미 찾았어요", "Already found on this device", "この端末ではすでに見つけています", "此设备已经找到过了", "Ya se encontró en este dispositivo"), 3f); break;
            default: Toast(R0926HuntApi.ErrorText(result ?? j["error"], Lang), 3f); break;
        }
    }

    private IEnumerator Act(string what, int minutes = 0)
    {
        if (busy || current == null) yield break;
        int id = current["id"].AsInt;
        var b = new JSONObject();
        if (what == "join")
        {
            if (!TryLocation(out double lat, out double lon, out _)) { Toast(R0926HuntApi.ErrorText("location", Lang), 3f); yield break; }
            b["lat"] = lat; b["lon"] = lon;
        }
        string prevEnd = null;
        if (what == "extend")
        {
            b["minutes"] = minutes;
            // 누르자마자 남은 시간을 늘려 그린다 — 서버가 거절하면 되돌린다
            prevEnd = current["ends_at"];
            var end = When(current["ends_at"]);
            if (end.HasValue)
            {
                current["ends_at"] = end.Value.AddMinutes(minutes).ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);
                PaintDetail();
            }
        }
        busy = true;
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/hunts/" + id + "/" + what, b, (c, r) => { code = c; j = r; });
        busy = false;
        bool same = current != null && current["id"].AsInt == id;
        if (what == "extend")
        {
            if (code == 200)
            {
                if (same && j.HasKey("ends_at")) { current["ends_at"] = j["ends_at"]; PaintDetail(); StartCoroutine(ReloadDetail(id)); }   // 소식 줄('1시간 늘었어요')까지 — 보던 자리는 그대로
                Toast(minutes % 1440 == 0 ? T(minutes / 1440 + "일 늘렸어요", "Extended by " + minutes / 1440 + (minutes == 1440 ? " day" : " days"), minutes / 1440 + "日延長しました", "已延长 " + minutes / 1440 + " 天", "Ampliado " + minutes / 1440 + (minutes == 1440 ? " día" : " días"))
                                          : T(minutes / 60 + "시간 늘렸어요", "Extended by " + minutes / 60 + (minutes == 60 ? " hour" : " hours"), minutes / 60 + "時間延長しました", "已延长 " + minutes / 60 + " 小时", "Ampliado " + minutes / 60 + (minutes == 60 ? " hora" : " horas")), 2.5f);
            }
            else
            {
                if (same && prevEnd != null) { current["ends_at"] = prevEnd; PaintDetail(); }
                Toast(j["error"] == "duration" ? T("최대 " + j["max_min"].AsInt / 1440 + "일까지만 늘릴 수 있어요", "Up to " + j["max_min"].AsInt / 1440 + " days in total", "延長できるのは合計 " + j["max_min"].AsInt / 1440 + "日までです", "最多只能延长到 " + j["max_min"].AsInt / 1440 + " 天", "Hasta " + j["max_min"].AsInt / 1440 + " días en total")
                                               : R0926HuntApi.ErrorText(j["error"], Lang), 3f);
            }
            yield break;
        }
        if (code == 200)
        {
            R0926HuntList.Stale();   // 참가·나가기·포기·마침 — 장소 목록의 보물찾기 줄을 다음에 다시 받는다
            Toast(what == "join" ? T("참가했어요! 보물 근처에 가 보세요", "Joined! Head to the treasure", "参加しました！宝の近くへ行ってみましょう", "已参加！去宝藏附近看看吧", "¡Te uniste! Ve hacia el tesoro")
                : what == "leave" ? T("나왔어요 — 이 게임 알림은 더 오지 않아요", "Left — no more alerts from this game", "退出しました — このゲームの通知は届きません", "已退出 — 不会再收到此游戏的通知", "Saliste — no recibirás más avisos de este juego")
                : what == "giveup" ? T("못 찾았다고 남겼어요", "Marked as not found", "見つけられなかったと記録しました", "已标记为未找到", "Marcado como no encontrado")
                : what == "end" ? T("게임을 마쳤어요", "Game ended", "ゲームを終了しました", "游戏已结束", "Juego terminado")
                : T("위치를 공개했어요", "Location revealed", "位置を公開しました", "已公开位置", "Ubicación revelada"), 2.5f);
            if (what == "leave") { R0926HuntTreasure.Untrack(id); ShowHub(); }
            else StartCoroutine(OpenDetail(id));
        }
        else Toast(R0926HuntApi.ErrorText(j["error"], Lang), 3f);
    }

    private IEnumerator SendMessage()
    {
        if (busy || current == null || msgInput == null) yield break;
        string text = msgInput.text.Trim();
        if (text.Length == 0) yield break;
        int id = current["id"].AsInt;
        var b = new JSONObject(); b["text"] = text;
        busy = true;
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/hunts/" + id + "/message", b, (c, r) => { code = c; j = r; });
        busy = false;
        if (code == 200) { msgInput.text = ""; Toast(T("참가자·주최자에게 보냈어요", "Sent to players and host", "参加者・主催者に送りました", "已发送给参加者和主办者", "Enviado a jugadores y organizador"), 2.5f); StartCoroutine(OpenDetail(id)); }
        else Toast(R0926HuntApi.ErrorText(j["error"], Lang), 3f);
    }

    private void OpenHostProfile(bool toForm)
    {
        if (current == null) return;
        string hostId = current["host"]["id"];
        if (string.IsNullOrEmpty(hostId) || ProfileManager.Instance == null) return;
        R0926HuntProfile.ExpandNext(hostId, toForm, toForm ? current["id"].AsInt.ToString() : null);
        ProfileManager.Instance.ShowProfile(hostId);
    }

    // ── 알림 ──────────────────────────────────────────────
    private void Toast(string s, float secs)
    {
        if (toast == null) return;
        if (toastCo != null) StopCoroutine(toastCo);
        toastCo = StartCoroutine(ToastCo(s, secs));
    }

    private IEnumerator ToastCo(string s, float secs)
    {
        toast.text = s;
        toast.transform.parent.gameObject.SetActive(true);
        yield return new WaitForSecondsRealtime(secs);
        toast.transform.parent.gameObject.SetActive(false);
        toastCo = null;
    }
}
