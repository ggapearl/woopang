using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 가게 창(근처 가게 오브젝트를 두 번 톡 · 목록 사진) 위의 새 버튼 — B2 · E1.
///  · 「메뉴 · 주문」(보라) — 사장님이 메뉴를 하나라도 올린 가게만. 메뉴 스위치가 꺼져 있으면 「서비스 준비중입니다」
///  · 「단골 되기」(금색) — 사장님이 단골 선결제를 켠 가게만. 이미 단골이면 분홍 「단골 · 잔액 6.2만」 → 잔액 시트(D4)
///  · 「Created by WOOPANG」 줄 — 사장님 확인이 끝난 가게는 「영업 중 · 준비 약 15분」 (「사장님 확인 ✓」은 뺐다 — 11-29 대표님 「왜 필요하지?」)
///  · 등록한 가게(「메뉴」 알약이 뜨는 곳)는 장소 창이 사진부터 — 가게 사진 + 메뉴 대표 사진(10장까지) · 정보 글은 「메뉴」 창 맨 아래로 (사진이 없으면 지금처럼 정보 글)
///  · ⋯ 시트 「정보수정」 왼쪽 칸 — 「가게등록」 · 「내 가게」 · 「확인 중」 · 「등록된 가게」 (뜨면 다섯 칸 · 안 뜨면 원래 네 칸)
///    공공 가게(st_)는 누구에게나, 사람이 올린 장소(pl_&lt;장소번호&gt;)는 올린 사람에게만 뜬다 (11-30)
///  · ⋯ 시트 「단골등록」 ↔ 「등록해제」 칸 (12-03) — 「가게등록」 다음 자리. 가게(st_) · 관광공사 장소(tr_) · 남이 올린 장소(pl_)에 뜬다.
///    내가 올린 장소 · 내 가게에는 없다 (올린 장소는 단골가게 목록에 저절로 든다). 등록 · 해제 · 내 목록은 R0926Regulars.
///    두 칸이 다 뜨면 여섯 칸 — 글자 · 그림을 조금 더 줄인다
/// 가게 요약은 서버(/api/shop/&lt;id&gt;/summary)에 묻고 60초 기억한다. 메뉴가 없는 가게(대부분)는 창이 지금 그대로다.
/// Redesign0926 적용이 Shop0926 에 붙이고 칸을 잇는다 — 비어 있으면 이름으로 찾는다.
/// </summary>
public class R0926ShopWindow : MonoBehaviour
{
    public static R0926ShopWindow I { get; private set; }

    [Header("가게 창 알약 (FullScreenGuide/ShopPills0926)")]
    public RectTransform pills;
    public Button menuPill;
    public Button prepaidPill;
    public CanvasGroup pillsGroup;
    [Tooltip("만든 사람 줄 (CreatedByText) — 알약이 이 줄 글자 바로 아래에 붙는다")]
    public Text createdBy;

    [Header("⋯ 시트 「가게등록」 칸 (MoreSheet0926/Tiles0926/OwnerTile0926 — 「정보수정」 왼쪽)")]
    public RectTransform moreSheet;
    public RectTransform moreTiles;
    [UnityEngine.Serialization.FormerlySerializedAs("ownerRow")] public RectTransform ownerTile;
    public Text ownerText;
    [Tooltip("⋯ 시트의 닫기 칸 — 「가게등록」을 누르면 시트를 닫고 연다")]
    public Button moreCancel;
    [Tooltip("칸 사이 (Redesign0926 SheetTile 과 같게)")] public float tileGap = 20f;
    [Tooltip("칸이 다섯이면 (「가게등록」이 뜨면) 칸 글자 최대 크기 — 넷일 때는 장면에 넣어 둔 크기")] public int fiveLabelMax = 46;
    [Tooltip("칸이 다섯이면 그림 크기 — 넷일 때는 장면에 넣어 둔 크기")] public float fiveIconSize = 96f;

    [Header("⋯ 시트 「단골등록」 칸 (Tiles0926/RegularTile0926 — 「가게등록」 다음 · 내가 올린 장소 · 내 가게에는 없다)")]
    public RectTransform regularTile;
    public Text regularText;
    public Image regularIcon;
    [Tooltip("등록 전 그림 (선 하트)")] public Sprite regularOffSprite;
    [Tooltip("등록한 뒤 그림 (채운 하트)")] public Sprite regularOnSprite;
    [Tooltip("칸이 여섯이면 (「가게등록」 + 「단골등록」) 칸 글자 최대 크기")] public int sixLabelMax = 42;
    [Tooltip("칸이 여섯이면 칸 글자 최소 크기 — 긴 말(「등록된 가게」 · 외국어)도 한 줄에 들게")] public int sixLabelMin = 28;
    [Tooltip("칸이 여섯이면 그림 크기")] public float sixIconSize = 88f;

    [Tooltip("가게 요약을 다시 묻기까지(초)")] public float summaryKeep = 60f;
    [Tooltip("등록한 가게 장소 창 서브 사진 수 — 장소 서브 사진 한도(올리기 · 고치기 10장)와 같게")] public int shopPhotoMax = 10;

    private static readonly Dictionary<string, R0926ShopSummary> summaries = new Dictionary<string, R0926ShopSummary>();
    private static readonly Dictionary<string, StoreData> places = new Dictionary<string, StoreData>();

    private string current;          // 지금 창에 뜬 가게 번호 (가게가 아니면 null)
    private string asking;
    private bool ownerShown, regularShown, tilesKnown;
    private R0926RegularPlace regularPlace;   // 지금 창의 장소 (단골등록 칸이 쓴다 — 열쇠가 없는 창이면 null)
    private object regularSource;             // regularPlace 를 만든 자료 — 바뀔 때만 다시 만든다
    private readonly List<(Text t, int max, int min)> tileLabels = new List<(Text, int, int)>();
    private readonly List<(RectTransform r, Vector2 size)> tileIcons = new List<(RectTransform, Vector2)>();
    private bool ownPlace;           // 지금 창의 장소를 내가 올렸다 (pl_)
    private Text menuText, prepaidText;
    private Image menuBg, prepaidBg;

    private static R0926ShopStyle S => R0926ShopStyle.I;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        I = null;
        summaries.Clear();
        places.Clear();
    }

    // ============================================================
    // 밖에서 부르는 것
    // ============================================================

    /// <summary>그 가게의 상가 자료 (창으로 연 적이 있는 가게만) — 위치 · 전화</summary>
    public static StoreData Place(string id) => !string.IsNullOrEmpty(id) && places.TryGetValue(id, out var s) ? s : null;

    /// <summary>가게 전화 (인허가와 맞춘 가게만 — 없으면 빈 글)</summary>
    public static string Tel(string id) => Place(id)?.tel ?? "";

    /// <summary>방금 받은 가게 요약 — 다른 화면(주문 끝)이 받았으면 창도 그걸 쓴다</summary>
    public static void Remember(R0926ShopSummary s)
    {
        if (s == null || string.IsNullOrEmpty(s.id)) return;
        summaries[s.id] = s;
        if (I != null && I.current == s.id) I.Apply(s);
    }

    /// <summary>단골이 됐거나 잔액이 바뀌었다 — 다음에 창을 열 때 다시 묻는다</summary>
    public static void Forget(string id)
    {
        if (!string.IsNullOrEmpty(id)) summaries.Remove(id);
        if (I != null && I.current == id) I.Ask(id, true);
    }

    /// <summary>그 가게 창을 다시 열 수 있다 (창으로 연 적이 있어 자리 · 상가 자료를 안다)</summary>
    public static bool CanOpen(string id) => Place(id) != null;

    /// <summary>D6 「가게 창 열기」 — 가게 화면을 닫고, 목록 사진을 누른 것과 같이 대리 오브젝트에 그 가게를 채워 창을 연다</summary>
    public static void OpenWindow(string id)
    {
        var s = Place(id);
        MonoBehaviour host = I != null ? (MonoBehaviour)I : R0926ShopSheet.I;
        if (s == null || host == null) { R0926ShopApi.Toast("가게 창을 열지 못했어요 — 화면에서 가게를 두 번 눌러 주세요"); return; }
        host.StartCoroutine(OpenRoutine(s));
    }

    private static IEnumerator OpenRoutine(StoreData s)
    {
        if (R0926ShopSheet.I != null) R0926ShopSheet.I.CloseAll();
        R0926PlaceInfo.Mark((float)s.lat, (float)s.lon, s.name);   // 상세 위 「길안내」가 이 자리로
        var dt = R0926PlaceInfo.Host();
        float until = Time.unscaledTime + 2f;
        while (dt != null && !dt.IsReady && Time.unscaledTime < until) yield return null;   // 처음 만든 대리 오브젝트는 한 프레임 뒤에 준비된다
        bool ok = dt != null && dt.IsReady && R0926PlaceInfo.Fill(dt, s) && dt.OpenInfo();
        if (!ok) R0926ShopApi.Toast("가게 창을 열지 못했어요");
    }

    /// <summary>두 지점 사이 거리(m)</summary>
    public static double Meters(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371000.0;
        double dLat = (lat2 - lat1) * Math.PI / 180.0, dLon = (lon2 - lon1) * Math.PI / 180.0;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                 + Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * R * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    /// <summary>사장님 웹(woopang.com/shop…)을 앱 안 브라우저로 — 앱 로그인을 한 번 쓰는 열쇠로 이어 간다 (5분)</summary>
    public static void OwnerWeb(string to)
    {
        if (!R0926ShopApi.LoggedIn) { R0926ShopApi.AskLogin(); return; }
        MonoBehaviour host = I != null ? (MonoBehaviour)I : R0926ShopSheet.I;
        if (host == null) return;
        var body = new JSONObject();
        body["to"] = string.IsNullOrEmpty(to) ? "/shop" : to;
        host.StartCoroutine(R0926ShopApi.Post("/api/shop/web-link", body, (code, j) =>
        {
            string url = R0926ShopApi.Ok(code, j) ? R0926ShopApi.Str(j["url"]) : "";
            if (string.IsNullOrEmpty(url)) { R0926ShopApi.Warn(code, j); return; }
            R0926Web.Open(url, false);
        }));
    }

    // ============================================================
    // 사는 동안
    // ============================================================

    private void Awake()
    {
        if (I == null) I = this;
        AutoConnect();
        if (pills != null) pills.gameObject.SetActive(false);
        if (ownerTile != null) ownerTile.gameObject.SetActive(false);
        if (regularTile != null) regularTile.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (I == this) I = null;
    }

    private void AutoConnect()
    {
        var canvas = GetComponentInParent<Canvas>();
        var root = canvas != null ? canvas.rootCanvas.transform : null;
        if (root == null) return;
        RectTransform Named(string n)
        {
            foreach (var t in root.GetComponentsInChildren<RectTransform>(true)) if (t.name == n) return t;
            return null;
        }
        if (pills == null) pills = Named("ShopPills0926");
        if (createdBy == null) { var t = Named("CreatedByText"); if (t != null) createdBy = t.GetComponent<Text>(); }
        if (pills != null)
        {
            if (menuPill == null) { var t = pills.Find("MenuPill0926"); if (t != null) menuPill = t.GetComponent<Button>(); }
            if (prepaidPill == null) { var t = pills.Find("PrepaidPill0926"); if (t != null) prepaidPill = t.GetComponent<Button>(); }
            if (pillsGroup == null) pillsGroup = pills.GetComponent<CanvasGroup>();
        }
        if (moreSheet == null) moreSheet = Named("MoreSheet0926");
        if (moreSheet != null)
        {
            if (moreTiles == null) moreTiles = moreSheet.Find("Tiles0926") as RectTransform;
            if (ownerTile == null && moreTiles != null) ownerTile = moreTiles.Find("OwnerTile0926") as RectTransform;
            if (regularTile == null && moreTiles != null) regularTile = moreTiles.Find("RegularTile0926") as RectTransform;
            if (moreCancel == null) { var t = Named("MoreCancel0926"); if (t != null) moreCancel = t.GetComponent<Button>(); }
        }
        if (ownerTile != null && ownerText == null) ownerText = ownerTile.GetComponentInChildren<Text>(true);

        if (menuPill != null)
        {
            menuText = menuPill.GetComponentInChildren<Text>(true);
            menuBg = menuPill.GetComponent<Image>();
            menuPill.onClick.RemoveListener(OnMenu);
            menuPill.onClick.AddListener(OnMenu);
        }
        if (prepaidPill != null)
        {
            prepaidText = prepaidPill.GetComponentInChildren<Text>(true);
            prepaidBg = prepaidPill.GetComponent<Image>();
            prepaidPill.onClick.RemoveListener(OnPrepaid);
            prepaidPill.onClick.AddListener(OnPrepaid);
        }
        if (ownerTile != null)
        {
            var b = ownerTile.GetComponent<Button>();
            if (b != null) { b.onClick.RemoveListener(OnOwner); b.onClick.AddListener(OnOwner); }
        }
        if (regularTile != null)
        {
            if (regularText == null) regularText = regularTile.GetComponentInChildren<Text>(true);
            if (regularIcon == null) { var t = regularTile.Find("Icon0926"); if (t != null) regularIcon = t.GetComponent<Image>(); }
            var b = regularTile.GetComponent<Button>();
            if (b != null) { b.onClick.RemoveListener(OnRegular); b.onClick.AddListener(OnRegular); }
        }
    }

    private void LateUpdate()
    {
        var dt = DoubleTap3D.Shown;
        var store = dt != null ? dt.InfoSource as StoreData : null;
        string id = store != null && !string.IsNullOrEmpty(store.id) ? store.id : null;
        if (store != null && id != null) places[id] = store;
        ownPlace = false;
        PlaceData place = null;
        if (id == null && dt != null && DataManager.Instance != null)
        {
            place = DataManager.Instance.PlaceOf(dt);   // 사람이 올린 장소 — 가게로 등록했으면 알약, 내가 올렸으면 「가게등록」 (11-30)
            if (place != null && place.id > 0) { id = "pl_" + place.id; ownPlace = RemoveRequest.LooksMine(place); }
        }
        // 「단골등록」 칸의 장소 — 창의 자료가 바뀔 때만 다시 만든다 (가게 st_ · 관광공사 tr_ · 우팡 장소 pl_ · 지하철 같은 시설은 열쇠가 없다)
        object src = dt == null ? null : dt.InfoSource is StoreData || dt.InfoSource is TourPlaceData ? dt.InfoSource : place;
        if (!ReferenceEquals(src, regularSource))
        {
            regularSource = src;
            regularPlace = src != null ? R0926Regulars.Of(dt) : null;
        }

        if (id != current)
        {
            current = id;
            Apply(null);
            if (id != null) Ask(id, false);
        }

        if (id != null && summaries.TryGetValue(id, out var s))
        {
            Byline(s);
            PlacePills();
            ShopPhotos(dt, store, s);
        }
        bool owner = Owner(id), regular = Regular();
        if (owner != ownerShown || regular != regularShown)
        {
            ownerShown = owner;
            regularShown = regular;
            if (ownerTile != null) ownerTile.gameObject.SetActive(owner);
            if (regularTile != null) regularTile.gameObject.SetActive(regular);
            LayTiles();
        }
        FadePills();
    }

    // ============================================================
    // 가게 요약
    // ============================================================

    private void Ask(string id, bool force)
    {
        if (!force && summaries.TryGetValue(id, out var s) && Time.realtimeSinceStartup - s.at < summaryKeep) { Apply(s); return; }
        if (asking == id) return;
        asking = id;
        StartCoroutine(R0926ShopApi.Get("/api/shop/" + UnityEngine.Networking.UnityWebRequest.EscapeURL(id) + "/summary", (code, j) =>
        {
            if (asking == id) asking = null;
            if (!R0926ShopApi.Ok(code, j)) return;   // 조용히 — 창은 지금 그대로
            var got = R0926ShopSummary.Parse(j);
            if (string.IsNullOrEmpty(got.id)) got.id = id;
            summaries[id] = got;
            if (current == id) Apply(got);
        }));
    }

    /// <summary>알약 두 개를 그 가게에 맞춘다 (null = 숨김)</summary>
    private void Apply(R0926ShopSummary s)
    {
        bool menu = s != null && s.menuButton;
        bool regular = s != null && s.regular;
        bool prepaid = s != null && (regular || s.prepaidButton);
        if (menuPill != null)
        {
            menuPill.gameObject.SetActive(menu);
            if (menu) Paint(menuBg, menuText, "메뉴 · 주문", S.violet, Color.white);
        }
        if (prepaidPill != null)
        {
            prepaidPill.gameObject.SetActive(prepaid);
            if (prepaid)
            {
                if (regular) Paint(prepaidBg, prepaidText, string.IsNullOrEmpty(s.regularLabel) ? "단골" : s.regularLabel, S.pink, Color.white);
                else Paint(prepaidBg, prepaidText, "단골 되기", S.gold, S.goldInk);
            }
        }
        if (pills == null) return;
        bool any = menu || prepaid;
        if (any && !pills.gameObject.activeSelf)
        {
            if (pillsGroup != null) pillsGroup.alpha = 0f;
            pills.gameObject.SetActive(true);
            PlacePills();
        }
        wantPills = any;
    }

    private bool wantPills;

    private void Paint(Image bg, Text label, string text, Color fill, Color ink)
    {
        if (bg != null) bg.color = fill;
        if (label == null) return;
        label.text = text;
        label.color = ink;
        if (S.font != null) label.font = S.font;
        label.fontSize = S.windowPillFont;
        var rt = label.transform.parent as RectTransform;
        var le = rt != null ? rt.GetComponent<LayoutElement>() : null;
        float w = Mathf.Ceil(label.preferredWidth) + S.windowPillPad * 2f;
        if (le != null) { le.preferredWidth = w; le.preferredHeight = S.windowPillH; }
        else if (rt != null) rt.sizeDelta = new Vector2(w, S.windowPillH);
    }

    /// <summary>만든 사람 줄 글자 바로 아래 — 줄이 가로 · 세로 배치로 옮겨져도 따라간다</summary>
    private void PlacePills()
    {
        if (pills == null || createdBy == null || !pills.gameObject.activeSelf) return;
        var cb = createdBy.rectTransform;
        pills.anchorMin = cb.anchorMin;
        pills.anchorMax = cb.anchorMax;
        pills.pivot = new Vector2(0.5f, 1f);
        float top = cb.anchoredPosition.y + cb.rect.height * (1f - cb.pivot.y);   // 줄 칸 위끝 (부모 기준)
        float textBottom = top;
        if (createdBy.gameObject.activeInHierarchy)
        {
            // 글자가 실제로 차지하는 높이(길면 두 줄)로 — 예전엔 글자 크기 절반으로 어림해 알약이 「영업 중 · 준비 약 15분」에 살짝 닿았다 (11-29 대표님)
            float h = createdBy.preferredHeight, box = cb.rect.height;
            switch (createdBy.alignment)
            {
                case TextAnchor.UpperLeft: case TextAnchor.UpperCenter: case TextAnchor.UpperRight: textBottom = top - h; break;
                case TextAnchor.LowerLeft: case TextAnchor.LowerCenter: case TextAnchor.LowerRight: textBottom = top - box; break;
                default: textBottom = top - (box + h) * 0.5f; break;
            }
        }
        pills.anchoredPosition = new Vector2(cb.anchoredPosition.x, textBottom - S.windowPillTop);
    }

    private void FadePills()
    {
        if (pills == null || !pills.gameObject.activeSelf) return;
        bool show = wantPills && current != null;
        if (pillsGroup == null) { if (!show) pills.gameObject.SetActive(false); return; }
        float step = S.windowPillFade > 0f ? Mathf.Min(Time.unscaledDeltaTime, 1f / 30f) / S.windowPillFade : 1f;
        pillsGroup.alpha = Mathf.MoveTowards(pillsGroup.alpha, show ? 1f : 0f, step);
        pillsGroup.interactable = pillsGroup.blocksRaycasts = show;
        if (!show && pillsGroup.alpha <= 0f) pills.gameObject.SetActive(false);
    }

    /// <summary>사장님 확인이 끝난 가게 — 「Created by WOOPANG」 대신 영업 · 준비 시간</summary>
    private void Byline(R0926ShopSummary s)
    {
        if (createdBy == null || !s.verified || !createdBy.gameObject.activeInHierarchy) return;
        string line = s.byline;
        if (!string.IsNullOrEmpty(s.closedNote)) line = s.closedNote;
        if (string.IsNullOrEmpty(line) || createdBy.text == line) return;
        createdBy.text = line;
    }

    // ── 등록한 가게: 사진부터 (11-29 대표님 「사진이 먼저 발생은 해야해(서브사진)」) ──

    private readonly List<string> wantPhotos = new List<string>();
    private R0926ShopSummary wantFrom;

    /// <summary>「메뉴」 알약이 뜨는 가게 — 장소 창 서브 사진 = 가게 사진 + 메뉴 대표 사진, 정보 글 쪽은 빼고 사진부터.
    /// 사진이 하나도 없으면 지금처럼 정보 글. 등록한 가게가 아니면 손대지 않는다 (가게 아닌 곳 · 등록 안 한 가게는 기존 그대로)</summary>
    private void ShopPhotos(DoubleTap3D dt, StoreData store, R0926ShopSummary s)
    {
        if (dt == null || store == null || s == null) return;
        if (!(s.menuButton && s.gateMenu))
        {
            if (dt.InfoPageHidden) { dt.HideInfoPage(false); dt.SetImageUrls(StoreManager.Photos(store), false); }   // 등록이 풀렸다 — 원래대로
            return;
        }
        if (wantFrom != s)
        {
            wantFrom = s;
            wantPhotos.Clear();
            wantPhotos.AddRange(StoreManager.Photos(store));
            foreach (var p in s.photos)
                if (wantPhotos.Count < shopPhotoMax && !string.IsNullOrEmpty(p) && !wantPhotos.Contains(p)) wantPhotos.Add(p);
        }
        if (wantPhotos.Count == 0) return;
        if (!Same(dt.ImageUrls, wantPhotos)) dt.SetImageUrls(wantPhotos, false);
        dt.HideInfoPage(true);
    }

    private static bool Same(IReadOnlyList<string> a, List<string> b)
    {
        if (a == null || a.Count != b.Count) return false;
        for (int i = 0; i < b.Count; i++) if (a[i] != b[i]) return false;
        return true;
    }

    // ============================================================
    // 누르면
    // ============================================================

    private R0926ShopSummary Current => current != null && summaries.TryGetValue(current, out var s) ? s : null;

    private void OnMenu()
    {
        var s = Current;
        var sheet = R0926ShopSheet.I;
        if (s == null || sheet == null || R0926ShopSheet.Locked) return;
        if (!s.gateMenu) { R0926ShopApi.Toast(R0926ShopApi.PreparingText); return; }
        sheet.ResetTo(new R0926ShopMenuPage(s.id, s.name));
    }

    private void OnPrepaid()
    {
        var s = Current;
        var sheet = R0926ShopSheet.I;
        if (s == null || sheet == null || R0926ShopSheet.Locked) return;
        if (s.regular) { R0926ShopPrepaid.Mini(sheet, s); return; }
        if (!s.prepaidOpen) { R0926ShopApi.Toast(R0926ShopApi.PreparingText); return; }
        if (!R0926ShopApi.LoggedIn)
        {
            R0926ShopApi.AskLogin();
            return;
        }
        sheet.ResetTo(new R0926ShopPrepaidPage(s.id, s.name));
    }

    // ── ⋯ 시트 「가게등록」 칸 (E1 · 11-30 대표님 「'가게등록' 을 4가지 버튼을 '정보수정' 좌측에 위치해서」) ──

    // 「가게등록」 칸을 보일지 — 보이면 글자도 맞춘다 (켜고 끄기 · 칸 나누기는 LateUpdate 가 「단골등록」 칸과 함께)
    private bool Owner(string id)
    {
        if (ownerTile == null || moreSheet == null) return false;
        var s = Current;
        string claim = s != null ? s.claim : "none";
        // 공공 가게(st_)는 누구에게나 · 사람이 올린 장소(pl_)는 올린 사람에게만 (11-30 대표님 「내가 올린 오브젝트임에도 … 없던데?」)
        bool can = id != null && (!id.StartsWith("pl_") || ownPlace || (s != null && s.canClaim) || claim == "mine" || claim == "pending");
        bool show = can && moreSheet.gameObject.activeInHierarchy;
        if (show)
        {
            string text;
            switch (claim)   // 칸 글자는 짧게 — 「등록된 가게」를 누르면 문의 안내가 뜬다 (OnOwner)
            {
                case "mine": text = "내 가게"; break;
                case "taken": text = "등록된 가게"; break;
                case "pending": text = "확인 중"; break;
                default: text = "가게등록"; break;
            }
            if (ownerText != null && ownerText.text != text)
            {
                ownerText.text = text;
                ownerText.color = claim == "taken" ? S.mute : S.gold;
            }
        }
        return show;
    }

    // ── ⋯ 시트 「단골등록」 칸 (12-03 대표님 「본인이 등록한 장소가 아닌 경우에는 '가게등록' 버튼이 없잖아? 이 때 같은 위치에 '단골등록' 버튼을 만들어서 …
    //    '단골등록' 버튼 을 이미 누른 상태에서는 '등록해제' 버튼이 있어서 단골등록을 해제할 수 있도록」) ──

    private bool Regular()
    {
        if (regularTile == null || moreSheet == null) return false;
        var s = Current;
        // 내가 올린 장소 · 내 가게에는 없다 — 그 자리는 「가게등록」 · 「내 가게」 (올린 장소는 내 단골가게 목록에 저절로 든다)
        bool can = regularPlace != null && !ownPlace && !(s != null && s.claim == "mine");
        bool show = can && moreSheet.gameObject.activeInHierarchy;
        if (show)
        {
            R0926Regulars.Touch();   // 시트가 떠 있는 동안 내 목록이 오래됐으면 다시 받는다 (다른 기기에서 바꿨을 수 있다)
            bool on = R0926Regulars.Has(regularPlace.key);
            string text = on ? R0926Regulars.L("등록해제", "Unfavorite", "登録解除", "取消收藏", "Quitar")
                             : R0926Regulars.L("단골등록", "Favorite", "常連登録", "收藏", "Favorito");
            if (regularText != null && regularText.text != text) regularText.text = text;
            var sprite = on ? regularOnSprite : regularOffSprite;
            if (regularIcon != null && sprite != null && regularIcon.sprite != sprite) regularIcon.sprite = sprite;
        }
        return show;
    }

    private void OnRegular()
    {
        var p = regularPlace;
        if (p == null || R0926Regulars.I == null) return;
        if (moreCancel != null) moreCancel.onClick.Invoke();   // ⋯ 시트를 닫고 — 결과는 알림으로 (「단골가게로 등록했어요 — 지도에서 볼 수 있어요」)
        R0926Regulars.I.Toggle(p);
    }

    /// <summary>
    /// ⋯ 시트 칸을 한 줄로 다시 나눈다 — 켜진 칸 수대로 폭을 똑같이: 원래 넷 · 「가게등록」이나 「단골등록」이 뜨면 다섯 · 둘 다 뜨면 여섯 (왼쪽부터).
    /// 칸이 늘면 글자 · 그림을 줄인다. 시트 높이는 그대로
    /// </summary>
    private void LayTiles()
    {
        if (moreTiles == null) return;
        if (!tilesKnown)
        {
            tilesKnown = true;
            foreach (Transform c in moreTiles)
            {
                foreach (var t in c.GetComponentsInChildren<Text>(true)) tileLabels.Add((t, t.resizeTextMaxSize, t.resizeTextMinSize));
                var ic = c.Find("Icon0926") as RectTransform;
                if (ic != null) tileIcons.Add((ic, ic.sizeDelta));
            }
        }
        var on = new List<RectTransform>();
        foreach (Transform c in moreTiles) if (c.gameObject.activeSelf) on.Add((RectTransform)c);
        int n = on.Count;
        for (int i = 0; i < n; i++)
        {
            var rt = on[i];
            rt.anchorMin = new Vector2(i / (float)n, 0f);
            rt.anchorMax = new Vector2((i + 1) / (float)n, 1f);
            rt.offsetMin = new Vector2(tileGap * i / n, 0f);   // 칸 폭이 모두 같게 — 양 끝은 바깥에 붙고 사이는 tileGap
            rt.offsetMax = new Vector2(-tileGap * (n - 1 - i) / n, 0f);
        }
        int labelMax = n >= 6 ? sixLabelMax : n == 5 ? fiveLabelMax : int.MaxValue;   // 넷 = 장면에 넣어 둔 크기 그대로
        int labelMin = n >= 6 ? sixLabelMin : int.MaxValue;
        float icon = n >= 6 ? sixIconSize : n == 5 ? fiveIconSize : float.MaxValue;
        foreach (var (t, max, min) in tileLabels)
        {
            if (t == null) continue;
            t.resizeTextMaxSize = Mathf.Min(max, labelMax);
            t.resizeTextMinSize = Mathf.Min(min, labelMin);
        }
        foreach (var (r, size) in tileIcons) if (r != null) r.sizeDelta = icon < size.x ? Vector2.one * icon : size;
    }

    private void OnOwner()
    {
        string id = current;
        if (id == null) return;
        var s = Current;
        if (s == null) { Ask(id, true); R0926ShopApi.Toast(R0926ShopApi.RetryText); return; }   // 가게 요약을 아직 못 받았다
        string claim = s.claim;
        if (claim == "taken") { R0926ShopApi.Info("이미 사장님이 등록한 가게예요 — 내 가게가 맞다면 우팡 메시지로 문의해 주세요"); return; }
        if (!s.gateOwner) { R0926ShopApi.Toast(R0926ShopApi.PreparingText); return; }
        if (moreCancel != null) moreCancel.onClick.Invoke();   // ⋯ 시트를 닫고
        OwnerWeb(claim == "mine" ? "/shop" : "/shop/claim?store=" + UnityEngine.Networking.UnityWebRequest.EscapeURL(id));
    }
}
