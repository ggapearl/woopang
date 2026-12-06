using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 목록 시트의 「단골가게 보기」 모양 (12-03 대표님 「'ㅇㅇㅇ님의 단골가게' 라고 리스트가 쭉 나오고 지도에서도 그 때는 그 리스트만 …
/// 상단에 적당히 'ㅇㅇㅇ님의 단골가게' 라고 발생해서 '돌아가기' 버튼을 적절히 하나 이모지로」).
///  · 보는 동안: 창 제목(「목록」) 바로 아래 「‹ ㅇㅇㅇ님의 단골가게」 줄 — 누르거나, 목록 쪽에서 왼쪽 → 오른쪽으로 밀면 그 사람 프로필로 돌아간다
///    (우팡 앱의 아래 쪽 규칙 — docs/claude/unity-app.md 「창 안의 아래 쪽」).
///    거리 슬라이더 · 종류 칩은 숨기고(이 목록에는 거리 · 종류 거르기가 없다) 요약 줄 · 목록 · 지도를 그 자리로 올린다.
///  · 설정 쪽으로 넘기면 줄이 옅어진다 (설정은 보기와 상관없다).
///  · 내 목록(「나의 단골가게」)이면 줄 오른쪽에 「팔로워에게 공개」 스위치 — 켜면 나를 팔로우하는 사람이 내 프로필에서 이 목록을 볼 수 있다 (처음엔 꺼짐).
///    스위치는 누르자마자 그 모양으로 바뀌고, 서버가 못 바꿨으면 제 모양으로 돌아온다.
///  · 「나의 등록장소」(12-05)도 같은 줄 · 같은 스위치 — 그때는 등록장소 공개 스위치 (R0926Regulars.ViewPlaces).
/// 무엇을 보여 줄지는 R0926Regulars(보기 상태) · PlaceListManager(목록) · R0926FriendsMap(지도)가 한다 — 여기는 시트의 모양만.
/// 시트가 닫히면 보기를 끝내는 것도 R0926Regulars (잠깐 꺼졌다 켜지는 것은 넘긴다).
/// Redesign0926 적용이 목록 시트(ListPanel 의 Sheet0926)에 붙이고 칸을 잇는다.
/// </summary>
public class R0926RegularView : MonoBehaviour
{
    [SerializeField] private R0926SheetModes modes;

    [Header("돌아가기 줄 (RegularBack0926 — 창 제목 아래 「‹ ㅇㅇㅇ님의 단골가게」)")]
    [SerializeField] private RectTransform backRow;
    [SerializeField] private CanvasGroup backGroup;
    [SerializeField] private Text backLabel;
    [SerializeField] private Button backButton;

    [Header("목록 쪽 — 보는 동안 숨기는 것 · 올리는 것")]
    [Tooltip("거리 슬라이더 줄 (DistanceSliderUI) — 손가락을 직접 읽어서 숨기지 않고 꺼 둔다")]
    [SerializeField] private GameObject slider;
    [Tooltip("종류 칩 줄 (FilterButtonPanel) — FilterManager 가 살아 있어야 해서 끄지 않고 숨긴다")]
    [SerializeField] private CanvasGroup filters;
    [SerializeField] private RectTransform summary;
    [SerializeField] private RectTransform scroll;
    [SerializeField] private ScrollRect listScroll;
    [Tooltip("보는 동안 요약 줄 윗변 (시트 위에서 아래로)")]
    [SerializeField] private float summaryTop = 296f;
    [Tooltip("보는 동안 목록 윗변 (시트 위에서 아래로)")]
    [SerializeField] private float listTop = 360f;

    [Header("지도 쪽")]
    [SerializeField] private RectTransform mapPanel;
    [Tooltip("보는 동안 지도 윗변 (시트 위에서 아래로)")]
    [SerializeField] private float mapTop = 292f;

    [Header("공개 스위치 — 내 목록(「나의 단골가게」)에서만, 돌아가기 줄 오른쪽 「팔로워에게 공개」")]
    [SerializeField] private GameObject publicBox;      // Public0926
    [SerializeField] private Button publicButton;
    [SerializeField] private Image publicSwitch;
    [SerializeField] private Sprite switchOn;
    [SerializeField] private Sprite switchOff;
    [Tooltip("공개 스위치가 떠 있는 동안 제목 오른쪽을 이만큼 비운다")]
    [SerializeField] private float publicWidth = 520f;

    [Header("창 제목 (Header0926/Title) — 보는 동안 「근처 장소」 대신 「단골가게」")]
    [SerializeField] private Text title;

    private bool known, focus, dirty;
    private bool? pending;                 // 스위치를 눌러 서버 답을 기다리는 값 — 누르자마자 그 모양으로
    private float labelRight;              // 제목 오른쪽 끝 (평소)
    private float summaryY, listY, mapY;   // 평소 값 — 장면에 넣어 둔 것
    private bool sliderWasOn, filtersBlock, filtersInteract;
    private float filtersAlpha = 1f;
    private R0926Regulars.ViewState shown;

    /// <summary>지금 단골가게 보기 모양인지 (플레이 시험)</summary>
    public bool Focus => focus;

    private void Cache()
    {
        if (known) return;
        known = true;
        if (summary != null) summaryY = summary.anchoredPosition.y;
        if (scroll != null) listY = scroll.offsetMax.y;
        if (mapPanel != null) mapY = mapPanel.offsetMax.y;
        if (backLabel != null) labelRight = backLabel.rectTransform.offsetMax.x;
        if (publicBox != null) publicBox.SetActive(false);
        if (backRow != null) backRow.gameObject.SetActive(false);
        if (backButton != null) backButton.onClick.AddListener(OnBack);
        if (publicButton != null) publicButton.onClick.AddListener(OnPublic);
    }

    private void Awake() => Cache();

    private void OnEnable()
    {
        Cache();
        R0926Regulars.ViewChanged += Mark;
        if (modes != null) modes.PulledBack += OnBack;
        dirty = true;   // 닫혀 있는 사이 보기가 시작됐거나 끝났다 — 이번 프레임 끝(LateUpdate)에 맞춘다 (켜지는 중에 자식을 켜고 끄지 않게)
    }

    private void OnDisable()
    {
        R0926Regulars.ViewChanged -= Mark;
        if (modes != null) modes.PulledBack -= OnBack;
    }

    private void Mark() => dirty = true;

    // 평소 창 제목 — 제목에 붙은 다국어 글(R0926LocalizedText)에서 다시 고른다
    private string TitleNormal()
    {
        var loc = title.GetComponent<R0926LocalizedText>();
        return loc != null ? R0926LocalizedText.Say(loc.ko, loc.en, loc.ja, loc.zh, loc.es) : null;
    }

    private void OnBack()
    {
        if (focus && R0926Regulars.I != null) R0926Regulars.I.Back();
    }

    private void LateUpdate()
    {
        var v = R0926Regulars.View;
        if (dirty || v != shown) Apply(v);
        if (!focus) return;
        // 창 제목 — 목록 창이 이번에 처음 켜진 것이면 제목의 다국어 글(R0926LocalizedText.Start)이 Apply 뒤에 「근처 장소」로 다시 쓴다 → 보는 동안은 지켜 준다
        if (title != null)
        {
            string word = R0926Regulars.Word;
            if (title.text != word) title.text = word;
        }
        Public();
        if (backGroup == null) return;
        float a = modes != null ? Mathf.Clamp01(2f - modes.Pos) : 1f;   // 목록 · 지도 쪽에서는 다 보이고, 설정 쪽으로 넘어가며 옅어진다
        if (!Mathf.Approximately(backGroup.alpha, a)) backGroup.alpha = a;
        bool hit = a > 0.5f;
        if (backGroup.blocksRaycasts != hit) backGroup.blocksRaycasts = hit;
    }

    // 내 목록을 보는 동안만 — 공개 여부는 내 목록(GET /api/regulars)과 같이 온다. 받기 전에는 스위치를 띄우지 않는다 (틀린 모양으로 보이지 않게)
    private void Public()
    {
        bool self = shown != null && shown.self;
        if (self) R0926Regulars.Touch();
        bool show = self && (shown.places || R0926Regulars.MineLoaded) && publicBox != null;   // 등록장소 공개 여부는 목록과 같이 왔다
        if (publicBox != null && publicBox.activeSelf != show)
        {
            publicBox.SetActive(show);
            if (backLabel != null)
            {
                var rt = backLabel.rectTransform;
                rt.offsetMax = new Vector2(show ? -publicWidth : labelRight, rt.offsetMax.y);
            }
        }
        if (!show || publicSwitch == null) return;
        var sprite = (pending ?? R0926Regulars.ViewPublic) ? switchOn : switchOff;
        if (sprite != null && publicSwitch.sprite != sprite) publicSwitch.sprite = sprite;
    }

    private void OnPublic()
    {
        var rg = R0926Regulars.I;
        if (rg == null || pending.HasValue || shown == null || !shown.self) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        bool want = !R0926Regulars.ViewPublic;
        var v = shown;
        bool places = v.places;
        pending = want;
        rg.SetPublic(want, now =>
        {
            if (shown == v) pending = null;
            if (now != want) return;   // 못 바꿨다 — 안내는 R0926Regulars 가 했다
            if (places) R0926ShopApi.Info(now ? R0926Regulars.L("팔로워가 내 등록장소를 볼 수 있어요", "Your followers can now see your places", "フォロワーが登録した場所を見られるようになりました", "关注者现在可以看到你的地点", "Tus seguidores ya pueden ver tus lugares") : R0926Regulars.L("이제 나만 볼 수 있어요", "Only you can see them now", "自分だけが見られるようになりました", "现在只有你能看到", "Ahora solo tú puedes verlos"));
            else R0926ShopApi.Info(now
                ? R0926Regulars.L("팔로워가 내 단골가게를 볼 수 있어요", "Your followers can now see your favorite places", "フォロワーが常連のお店を見られるようになりました", "关注者现在可以看到你的常去店铺", "Tus seguidores ya pueden ver tus favoritos")
                : R0926Regulars.L("이제 나만 볼 수 있어요", "Only you can see them now", "自分だけが見られるようになりました", "现在只有你能看到", "Ahora solo tú puedes verlos"));
        }, places);
    }

    private void Apply(R0926Regulars.ViewState v)
    {
        dirty = false;
        bool on = v != null, other = v != shown;
        shown = v;
        if (other) pending = null;   // 다른 목록 · 보기 끝 — 기다리던 스위치 값은 버린다
        if (on != focus)
        {
            focus = on;
            if (on)
            {
                if (slider != null) { sliderWasOn = slider.activeSelf; slider.SetActive(false); }
                if (filters != null)
                {
                    filtersAlpha = filters.alpha; filtersBlock = filters.blocksRaycasts; filtersInteract = filters.interactable;
                    filters.alpha = 0f; filters.blocksRaycasts = false; filters.interactable = false;
                }
            }
            else
            {
                if (slider != null && sliderWasOn) slider.SetActive(true);
                if (filters != null) { filters.alpha = filtersAlpha; filters.blocksRaycasts = filtersBlock; filters.interactable = filtersInteract; }
            }
            // 세로만 — 가로(쪽 넘기기)는 R0926SheetModes 가 움직인다
            if (summary != null) summary.anchoredPosition = new Vector2(summary.anchoredPosition.x, on ? -summaryTop : summaryY);
            if (scroll != null) scroll.offsetMax = new Vector2(scroll.offsetMax.x, on ? -listTop : listY);
            if (mapPanel != null) mapPanel.offsetMax = new Vector2(mapPanel.offsetMax.x, on ? -mapTop : mapY);
            if (backRow != null) backRow.gameObject.SetActive(on);
        }
        if (title != null)
        {
            // 창 제목 — 보는 동안은 「단골가게」 (수백 km 떨어진 곳도 드는 목록이라 「근처 장소」가 아니다). 옆의 숫자(Count0926)는 그대로 줄 수
            string want = on ? R0926Regulars.Word : TitleNormal();
            if (want != null && title.text != want) title.text = want;
        }
        if (on && backLabel != null)
        {
            string title = R0926Regulars.ViewTitle;
            if (backLabel.text != title) backLabel.text = title;
        }
        if (other && listScroll != null) listScroll.verticalNormalizedPosition = 1f;   // 다른 목록이 됐다 — 맨 위부터
    }
}
