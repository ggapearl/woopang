using System.Collections;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 목록 시트 '설정' 탭 — 하늘 화면에 무엇을, 언제 띄울지.
///  · 하늘 화면 켜기(전체) · 날씨 · 동네 이벤트·게임
///  · 보이는 각도(조금만 들어도 / 보통 / 똑바로 위) · 누워서 쓸 땐 숨기기 · 처음엔 접어 두기
///  · 숨긴 장소 수 (인디케이터 X — 앱을 다시 켜면 다시 보인다) · 숨긴 게 있으면 '모두 다시 보이기'
///  · 보물찾기 참여 · 새 게임 알림 · 가까워지면 진동 — 계정 설정이라 서버(/api/hunts/prefs)에 있다. 로그인 전엔 흐리게
///  · 디스플레이 선택 — 물방울 모드 · 네온 모드 (둘 다 고를 수 있다 · 처음엔 둘 다 켬 · 둘 다 끄면 예전 기본 모양 — 11-23 대표님 S8, R0926MenuStyle)
///  · 창 배경 진하기 — 50 / 75 / 90 % (기본 75 · 11-26 대표님 · 기본 모양이면 흐리게)
///  · 화면 프레임 30 / 60 (기본 60 — 11-26 대표님)
///  · 멀리 있는 오브젝트 흐리게 — 끄기 / 약하게 / 강하게 (기본 끄기 — 11-26 대표님)
/// 이벤트는 아직 보낼 내용이 없어 '곧' 표시 — 켜고 끄는 값은 지금부터 저장된다.
/// </summary>
public class R0926SettingsPanel : MonoBehaviour
{
    [Header("보물찾기 (서버 설정)")]
    [SerializeField] private Image huntSwitch;            // 보물찾기 참여
    [SerializeField] private Image huntNewSwitch;         // 새 게임 알림
    [SerializeField] private Image huntNearSwitch;        // 가까워지면 진동
    [SerializeField] private CanvasGroup huntGroup;       // '참여' 칸 — 로그인 전엔 흐리다
    [SerializeField] private CanvasGroup huntAlertGroup;  // 알림 두 줄 칸 — 로그인 전·참여를 끄면 흐리다
    [SerializeField] private Text huntNote;               // 두 칸 아래 한 줄 — 로그인 안내 · 못 불러옴 (아무 일 없으면 숨김)

    [SerializeField] private Image masterSwitch;
    [SerializeField] private Image weatherSwitch;
    [SerializeField] private Image eventsSwitch;
    [SerializeField] private Image lyingSwitch;
    [SerializeField] private Image collapsedSwitch;
    [SerializeField] private CanvasGroup channelGroup;   // 전체를 끄면 아래 항목이 흐려진다
    [SerializeField] private Image[] angleTabs;
    [SerializeField] private Text[] angleLabels;
    [SerializeField] private Image[] fpsTabs;             // 30 FPS / 60 FPS
    [SerializeField] private Text[] fpsLabels;
    [SerializeField] private Image[] displayButtons;      // 디스플레이 선택 — 물방울 모드 / 네온 모드 (칸마다 따로 켜고 끈다)
    [SerializeField] private Image[] densityTabs;         // 창 배경 진하기 — 50% / 75% / 90%
    [SerializeField] private Text[] densityLabels;
    [SerializeField] private CanvasGroup densityGroup;    // 둘 다 끄면(기본 모양) 흐리게
    [SerializeField] private Image removeSwitch;         // 오브젝트 삭제 기능 (장소 박스 X)
    [SerializeField] private Image nearStartSwitch;      // 앱 시작 시 근처 장소 보기 (11-18 J/M1)
    [SerializeField] private Image[] fadeTabs;            // 멀리 있는 오브젝트 흐리게 — 끄기 / 약하게 / 강하게
    [SerializeField] private Text[] fadeLabels;
    [SerializeField] private Image[] peopleTabs;          // 사용자 오브젝트 유효시간 — 1시간 / 6시간 / 24시간 / 일주일 (11-17 D1)
    [SerializeField] private Text[] peopleLabels;
    [SerializeField] private Text hiddenText;
    [SerializeField] private GameObject showAllRow;       // 모두 다시 보이기 (숨긴 장소가 있을 때만)
    [SerializeField] private Sprite switchOn;
    [SerializeField] private Sprite switchOff;

    // 밀다가 잘못 누름 막기 (12-06 대표님) — 미끄러지던 목록을 손가락으로 멈춘 누름은 「멈추기」일 뿐, 설정을 바꾸지 않는다 (아이폰 목록과 같게).
    // 스위치 · 고르기 칸만 버튼이고 제목 · 설명 글은 눌러도 아무 일 없다 (Redesign0926Apply6.SettingRow)
    [Header("밀다가 잘못 누름 막기")]
    [Tooltip("목록이 이 빠르기(캔버스 단위/초)보다 빨리 움직이던 중의 누름은 무시")]
    [SerializeField] private float flingSpeed = 250f;
    [Tooltip("움직이던 목록이 멈춘 뒤 이 시간(초) 안에 떨어진 누름도 무시")]
    [SerializeField] private float flingGrace = 0.35f;
    private ScrollRect scroll;
    private float lastFling = -999f;

    private void Awake() { scroll = GetComponent<ScrollRect>(); }

    private void LateUpdate()
    {
        if (scroll != null && scroll.velocity.sqrMagnitude > flingSpeed * flingSpeed) lastFling = Time.unscaledTime;
    }

    private bool Fling() => Time.unscaledTime - lastFling < flingGrace;

    private void OnEnable()
    {
        lastFling = -999f;
        // 패널이 켜진 채로 숨기거나 되돌려도 수가 맞게
        HiddenPlaces.Hidden += OnHiddenChanged;
        HiddenPlaces.Restored += Refresh;
        R0926HuntPrefs.Changed += Refresh;
        huntBusy = false;
        huntFailed = huntLogin = false;
        Refresh();
        if (R0926HuntApi.CanCall) StartCoroutine(LoadHunt());
    }

    private void OnDisable()
    {
        HiddenPlaces.Hidden -= OnHiddenChanged;
        HiddenPlaces.Restored -= Refresh;
        R0926HuntPrefs.Changed -= Refresh;
    }

    private void OnHiddenChanged(string uniqueId) { Refresh(); }

    public void ToggleMaster() { if (Fling()) return; R0926SkySettings.Enabled = !R0926SkySettings.Enabled; Refresh(); }
    public void ToggleWeather() { if (Fling()) return; R0926SkySettings.Weather = !R0926SkySettings.Weather; Refresh(); }
    public void ToggleEvents() { if (Fling()) return; R0926SkySettings.Events = !R0926SkySettings.Events; Refresh(); }
    public void ToggleLying() { if (Fling()) return; R0926SkySettings.HideWhenLying = !R0926SkySettings.HideWhenLying; Refresh(); }
    public void ToggleCollapsed() { if (Fling()) return; R0926SkySettings.StartCollapsed = !R0926SkySettings.StartCollapsed; Refresh(); }
    public void SetAngle(int step) { if (Fling()) return; R0926SkySettings.Angle = step; Refresh(); }
    public void SetFps(int step) { if (Fling()) return; R0926FrameRate.Fps = step == 1 ? 60 : 30; Refresh(); }
    public void ToggleDroplet() { if (Fling()) return; R0926MenuStyle.Droplet = !R0926MenuStyle.Droplet; Refresh(); }
    public void ToggleNeon() { if (Fling()) return; R0926MenuStyle.Neon = !R0926MenuStyle.Neon; Refresh(); }
    public void SetDensity(int step) { if (Fling()) return; R0926MenuStyle.Density = R0926MenuStyle.Densities[Mathf.Clamp(step, 0, R0926MenuStyle.Densities.Length - 1)]; Refresh(); }
    public void ToggleRemove() { if (Fling()) return; R0926PlaceSettings.RemoveButton = !R0926PlaceSettings.RemoveButton; Refresh(); }
    public void ToggleNearStart() { if (Fling()) return; R0926PlaceSettings.NearOnStart = !R0926PlaceSettings.NearOnStart; Refresh(); }
    public void SetFarFade(int step) { if (Fling()) return; R0926PlaceSettings.FarFade = step; Refresh(); }
    public void SetPeopleWindow(int step) { if (Fling()) return; R0926PeopleSettings.Window = step; Refresh(); }
    public void ShowAllHidden() { if (Fling()) return; HiddenPlaces.ShowAll(); Refresh(); }
    public void ToggleHunt() => ToggleHuntPref("enabled");
    public void ToggleHuntNew() => ToggleHuntPref("notify_new");
    public void ToggleHuntNear() => ToggleHuntPref("notify_near");

    // ── 보물찾기 — 서버 설정 ─────────────────────────────────
    private bool huntBusy, huntFailed, huntLogin;   // 못 불러옴 · 로그인이 풀림(401 — 토큰 만료)

    private IEnumerator LoadHunt()
    {
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Get("/api/hunts/prefs", (c, r) => { code = c; j = r; });
        huntFailed = code != 200 && code != 401;
        huntLogin = code == 401;
        if (code == 200) R0926HuntPrefs.Take(j["prefs"]);   // Changed → Refresh
        else Refresh();
    }

    private void ToggleHuntPref(string key)
    {
        if (huntBusy || !R0926HuntApi.CanCall || huntLogin || !isActiveAndEnabled || Fling()) return;
        StartCoroutine(SaveHunt(key));
    }

    private IEnumerator SaveHunt(string key)
    {
        huntBusy = true;
        bool before = R0926HuntPrefs.Get(key);
        R0926HuntPrefs.Set(key, !before);   // 누르자마자 바뀐 것처럼 — 서버가 못 받으면 되돌린다
        var body = new JSONObject();
        body[key] = !before;
        long code = 0; JSONNode j = null;
        yield return R0926HuntApi.Post("/api/hunts/prefs", body, (c, r) => { code = c; j = r; });
        huntBusy = false;
        if (code == 200) { huntFailed = false; R0926HuntPrefs.Take(j["prefs"]); yield break; }
        if (code == 401) huntLogin = true;
        R0926HuntPrefs.Set(key, before);
        if (ToastManager.Instance != null)
            ToastManager.Instance.ShowError(code == 401 ? R0926HuntApi.ErrorText("login", R0926LocalizedText.Lang())
                : L("설정을 바꾸지 못했어요 — 잠시 뒤 다시 해 주세요", "Couldn't save — please try again shortly",
                    "保存できませんでした — しばらくしてからもう一度", "未能保存 — 请稍后再试", "No se pudo guardar — inténtalo más tarde"));
    }

    private void RefreshHunt()
    {
        bool can = R0926HuntApi.CanCall && !huntLogin;
        Sw(huntSwitch, R0926HuntPrefs.Enabled);
        Sw(huntNewSwitch, R0926HuntPrefs.NotifyNew);
        Sw(huntNearSwitch, R0926HuntPrefs.NotifyNear);
        Dim(huntGroup, can);
        Dim(huntAlertGroup, can && R0926HuntPrefs.Enabled);
        if (huntNote == null) return;
        string note = !can ? L("로그인하면 보물찾기 설정을 바꿀 수 있어요", "Log in to change treasure hunt settings",
                               "ログインすると宝探しの設定を変更できます", "登录后即可更改寻宝设置", "Inicia sesión para cambiar los ajustes")
                    : huntFailed ? L("설정을 불러오지 못했어요 — 잠시 뒤 다시 열어 주세요", "Couldn't load settings — reopen in a moment",
                               "設定を読み込めませんでした — 少ししてから開き直してください", "未能加载设置 — 请稍后重新打开", "No se pudieron cargar — vuelve a abrir en un momento")
                    : null;
        huntNote.text = note ?? "";
        if (huntNote.gameObject.activeSelf != (note != null)) huntNote.gameObject.SetActive(note != null);
    }

    private static void Dim(CanvasGroup g, bool on)
    {
        if (g == null) return;
        g.alpha = on ? 1f : 0.4f;
        g.interactable = on;
        g.blocksRaycasts = on;
    }

    private void Refresh()
    {
        RefreshHunt();
        Sw(masterSwitch, R0926SkySettings.Enabled);
        Sw(weatherSwitch, R0926SkySettings.Weather);
        Sw(eventsSwitch, R0926SkySettings.Events);
        Sw(lyingSwitch, R0926SkySettings.HideWhenLying);
        Sw(collapsedSwitch, R0926SkySettings.StartCollapsed);
        Sw(removeSwitch, R0926PlaceSettings.RemoveButton);
        Sw(nearStartSwitch, R0926PlaceSettings.NearOnStart);
        if (channelGroup != null)
        {
            channelGroup.alpha = R0926SkySettings.Enabled ? 1f : 0.4f;
            channelGroup.interactable = R0926SkySettings.Enabled;
            channelGroup.blocksRaycasts = R0926SkySettings.Enabled;
        }
        Seg(angleTabs, angleLabels, R0926SkySettings.Angle);
        Check(0, R0926MenuStyle.Droplet);
        Check(1, R0926MenuStyle.Neon);
        Seg(densityTabs, densityLabels, System.Array.IndexOf(R0926MenuStyle.Densities, R0926MenuStyle.Density));
        if (densityGroup != null)
        {
            bool live = !R0926MenuStyle.Classic;
            densityGroup.alpha = live ? 1f : 0.4f;
            densityGroup.interactable = live;
            densityGroup.blocksRaycasts = live;
        }
        Seg(fpsTabs, fpsLabels, R0926FrameRate.Fps == 60 ? 1 : 0);
        Seg(fadeTabs, fadeLabels, R0926PlaceSettings.FarFade);
        Seg(peopleTabs, peopleLabels, R0926PeopleSettings.Window);
        if (hiddenText != null)
        {
            int n = HiddenPlaces.Count;
            hiddenText.text = n == 0
                ? L("숨긴 장소 없음 · 장소 박스의 X 로 숨길 수 있어요", "No hidden places · tap X on a place box to hide it",
                    "非表示の場所なし · マーカーのXで隠せます", "没有隐藏的地点 · 点标记上的 X 可隐藏", "Sin lugares ocultos · toca la X de un marcador")
                : string.Format(L("숨긴 장소 {0}곳 · 앱을 다시 켜면 다시 보여요", "{0} hidden · they come back when you restart",
                    "非表示 {0}か所 · アプリを再起動すると戻ります", "已隐藏 {0} 个 · 重启应用后恢复", "{0} ocultos · vuelven al reiniciar"), n);
        }
        if (showAllRow != null) showAllRow.SetActive(HiddenPlaces.Count > 0);
    }

    private static readonly Color CheckBlue = new Color(125f / 255f, 185f / 255f, 1f, 1f);   // 시안 .dsel — 켜진 칸 파란 테두리 · 체크
    private static readonly Color LabelOn = new Color(0.953f, 0.961f, 0.965f), LabelOff = new Color(0.549f, 0.584f, 0.616f);

    // 디스플레이 선택 한 칸 — 켜짐: 파란 바탕 .16 · 파란 테두리 · 꽉 찬 체크 · 밝은 이름 / 꺼짐: 옅은 바탕 · 흰 테두리 · 빈 동그라미 · 흐린 이름
    private void Check(int i, bool on)
    {
        if (displayButtons == null || i >= displayButtons.Length || displayButtons[i] == null) return;
        var b = displayButtons[i];
        b.color = on ? new Color(CheckBlue.r, CheckBlue.g, CheckBlue.b, 0.16f) : new Color(1f, 1f, 1f, 0.07f);
        var t = b.transform;
        Tint(t.Find("Ring"), on ? new Color(CheckBlue.r, CheckBlue.g, CheckBlue.b, 0.9f) : new Color(1f, 1f, 1f, 0.14f));
        var box = t.Find("Inner/Box");
        Tint(box, on ? CheckBlue : new Color(1f, 1f, 1f, 0.4f));
        if (box != null)
        {
            Show(box.Find("Fill"), on);
            Show(box.Find("Check"), on);
        }
        var label = t.Find("Inner/Text");
        if (label != null && label.TryGetComponent<Text>(out var tx)) tx.color = on ? LabelOn : LabelOff;
    }

    private static void Tint(Transform t, Color c)
    {
        if (t != null && t.TryGetComponent<Image>(out var img)) img.color = c;
    }

    private static void Show(Transform t, bool on)
    {
        if (t != null && t.TryGetComponent<Image>(out var img)) img.enabled = on;
    }

    private void Sw(Image img, bool on)
    {
        if (img != null) img.sprite = on ? switchOn : switchOff;
    }

    private static void Seg(Image[] tabs, Text[] labels, int sel)
    {
        if (tabs != null)
            for (int i = 0; i < tabs.Length; i++)
                if (tabs[i] != null) tabs[i].color = new Color(1f, 1f, 1f, i == sel ? 0.14f : 0f);
        if (labels != null)
            for (int i = 0; i < labels.Length; i++)
                if (labels[i] != null) labels[i].color = i == sel ? new Color(0.953f, 0.961f, 0.965f) : new Color(0.549f, 0.584f, 0.616f);
    }

    private static string L(string ko, string en, string ja, string zh, string es)
    {
        switch (R0926LocalizedText.Lang())
        {
            case "ko": return ko;
            case "ja": return ja;
            case "zh": return zh;
            case "es": return es;
            default: return ExtraLang.Pick(en);
        }
    }
}
