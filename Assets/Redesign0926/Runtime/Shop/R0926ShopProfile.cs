using System.Collections;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;
using static R0926ShopPrepaid;

/// <summary>
/// D5 프로필 「단골」 줄 — 내 프로필에서만, 단골 선결제를 한 가게가 있을 때만 (GET /api/prepaid/mine).
/// 「단골 가게 3곳 · 크레딧 12만 4천 원 ›」 → 가게 화면 시트에 단골 가게 목록 → 가게별 크레딧 · 쿠폰 · 돌려받기(D6).
/// 줄은 카드 배치(R0926ProfileLayout)의 한 항목 — 꺼져 있으면 자리를 접는다. 선결제 스위치가 꺼져 있으면(준비중) 줄도 없다.
/// </summary>
public class R0926ShopProfile : MonoBehaviour
{
    [SerializeField] private GameObject row;     // ShopRow0926 — 카드 배치 항목 (켜고 끈다)
    [SerializeField] private Button button;
    [SerializeField] private Text label;         // 왼쪽 「단골 가게 3곳」
    [SerializeField] private Text value;         // 오른쪽 「크레딧 12만 4천 원 ›」

    private string shownId;
    private JSONNode data;
    private int gen;
    private bool dirty;

    private void Awake()
    {
        AutoConnect();
        if (button != null)
        {
            button.onClick.RemoveListener(OnTap);
            button.onClick.AddListener(OnTap);
        }
        Show(false);
    }

    private void AutoConnect()
    {
        if (row == null)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "ShopRow0926") { row = t.gameObject; break; }
        }
        if (row == null) return;
        if (button == null) button = row.GetComponent<Button>();
        if (label == null) label = row.transform.Find("Label")?.GetComponent<Text>();
        if (value == null) value = row.transform.Find("Value")?.GetComponent<Text>();
    }

    private void OnEnable() => R0926ShopPrepaid.Changed += OnChanged;

    private void OnDisable()
    {
        R0926ShopPrepaid.Changed -= OnChanged;
        shownId = null;
        data = null;
        gen++;
        Show(false);
    }

    private void OnChanged() => dirty = true;

    private void Update()
    {
        var pm = ProfileManager.Instance;
        string id = pm != null ? pm.CurrentProfileId : null;
        if (id != shownId)
        {
            shownId = id;
            data = null;
            gen++;
            dirty = false;
            Show(false);
            if (Mine()) StartCoroutine(Fetch(gen));
        }
        else if (dirty)
        {
            dirty = false;
            if (Mine()) StartCoroutine(Fetch(gen));
        }
    }

    private bool Mine()
    {
        var lm = LoginManager.Instance;
        return !string.IsNullOrEmpty(shownId) && lm != null && lm.IsLoggedIn && lm.CurrentUser != null && lm.CurrentUser.id == shownId;
    }

    private IEnumerator Fetch(int g)
    {
        long code = 0;
        JSONNode j = null;
        yield return R0926ShopApi.Get("/api/prepaid/mine", (c, r) => { code = c; j = r; });
        if (g != gen) yield break;
        if (!R0926ShopApi.Ok(code, j) || j["count"].AsInt <= 0) { data = null; Show(false); yield break; }   // 준비중 · 로그인 전 · 단골 가게 없음 — 줄 없이
        data = j;
        if (label != null) label.text = string.Format(L("단골 가게 {0}곳", "Regular stores · {0}", "常連のお店 {0}件", "常去店铺 {0}家", "Tiendas habituales · {0}"), j["count"].AsInt);
        if (value != null) value.text = string.Format(L("크레딧 {0} ›", "Credit {0} ›", "クレジット {0} ›", "余额 {0} ›", "Crédito {0} ›"), R0926ShopPrepaid.Man(j["total"].AsLong));
        Show(true);
    }

    private void Show(bool on)
    {
        if (row != null && row.activeSelf != on) row.SetActive(on);
    }

    private void OnTap()
    {
        var sheet = R0926ShopSheet.I;
        if (sheet == null || data == null) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        sheet.ResetTo(new R0926ShopRegularListPage(data));
    }
}

/// <summary>D5 단골 가게 목록 — 가게마다 크레딧 · 쿠폰. 누르면 그 가게 크레딧(D6)</summary>
public class R0926ShopRegularListPage : R0926ShopPage
{
    private JSONNode data;
    private bool loading;

    public R0926ShopRegularListPage(JSONNode data = null) { this.data = data; }

    public override string Title => L("단골 가게", "Regular stores", "常連のお店", "常去店铺", "Tiendas habituales");

    private void Load()
    {
        if (loading) return;
        loading = true;
        Get("/api/prepaid/mine", (code, j) =>
        {
            loading = false;
            if (R0926ShopApi.Ok(code, j)) { data = j; Rebuild(); return; }
            if (code == 401) { Host?.NeedLogin(this, Load); return; }
            R0926ShopApi.Warn(code, j, L("단골 가게를 불러오지 못했어요", "Couldn't load regular stores", "常連のお店を読み込めませんでした", "无法加载常去店铺", "No se pudieron cargar las tiendas habituales"));
            if (data == null) Close();
        });
    }

    protected override void Shown(bool first)
    {
        if (!first) Load();   // 돌려받기 · 쿠폰 쓰기 뒤 돌아왔다
    }

    protected override void Build()
    {
        if (data == null) { Load(); Note(Body, L("단골 가게를 불러오는 중이에요", "Loading regular stores…", "常連のお店を読み込み中です", "正在加载常去店铺", "Cargando tiendas habituales…")); return; }
        var shops = R0926ShopApi.Arr(data["shops"]);
        var sum = R0926ShopUI.Card(Body);
        R0926ShopUI.Label(sum, L("단골 크레딧 합계", "Total regular credit", "常連クレジット合計", "常客余额合计", "Crédito habitual total"), S.subSize, S.sub, TextAnchor.UpperLeft);
        R0926ShopUI.Label(sum, R0926ShopApi.Won(data["total"].AsLong), S.titleSize, S.gold, TextAnchor.UpperLeft, false, FontStyle.Bold);
        Small(sum, L("가게마다 그 가게에서만 써요 — 다른 가게 · 현금으로 바꿀 수 없어요", "Each credit works only at its store — can't be moved to other stores or cashed out", "各お店のクレジットはそのお店でのみ使えます — 他のお店や現金には換えられません", "每家店的余额仅限该店使用 — 不能转到其他店铺或兑换现金", "Cada crédito solo vale en su tienda — no se pasa a otras ni se cambia por dinero"));

        if (shops.Count == 0) { Note(Body, L("아직 단골 가게가 없어요", "No regular stores yet", "まだ常連のお店がありません", "还没有常去店铺", "Aún no tienes tiendas habituales")); return; }
        var list = R0926ShopUI.Card(Body);
        for (int i = 0; i < shops.Count; i++)
        {
            var s = shops[i];
            if (i > 0) R0926ShopUI.Divider(list);
            Row(list, s);
        }
    }

    private void Row(Transform parent, JSONNode s)
    {
        string id = R0926ShopApi.Str(s["shop_id"]), name = R0926ShopApi.Str(s["name"]);
        var row = R0926ShopUI.Make("Shop", parent);
        R0926ShopUI.Column(row, 6f, 0f, 10f, 10f);
        R0926ShopUI.Box(row, new Color(0f, 0f, 0f, 0f), 0f, true);
        var line = R0926ShopUI.Make("Line", row);
        R0926ShopUI.Row(line, 16f, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Flex(R0926ShopUI.Label(line, name, S.bodySize, S.ink, TextAnchor.MiddleLeft, true, FontStyle.Bold));
        R0926ShopUI.Label(line, R0926ShopApi.Won(s["balance"].AsLong) + " ›", S.bodySize, S.gold, TextAnchor.MiddleRight, false, FontStyle.Bold);

        int coupons = s["coupons"].AsInt, later = s["monthly_left"].AsInt;
        var titles = R0926ShopApi.Strings(s["coupon_titles"]);
        string sub = coupons > 0 ? string.Format(L("쿠폰 {0}장", "Coupons {0}", "クーポン {0}枚", "优惠券 {0}张", "Cupones {0}"), coupons) + (titles.Count > 0 ? " · " + string.Join(" · ", titles) : "") : L("쿠폰 없음", "No coupons", "クーポンなし", "无优惠券", "Sin cupones");
        if (later > 0) sub += string.Format(L(" · 다음 달부터 {0}장 더", " · +{0} from next month", " · 来月から{0}枚追加", " · 下月起再加{0}张", " · +{0} desde el próximo mes"), later);
        Small(row, sub);
        R0926ShopUI.Tap(row, () => Host?.Push(new R0926ShopRegularPage(id, name)));
    }
}
