using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using static R0926ShopPrepaid;

// 메뉴판 — 흐름 documents/woopang_next_flow.html B3 (테이블 QR 은 C1). 장바구니(B5 · 12-08 부터 주문까지 한 화면)는 R0926ShopOrderPages.cs.
// 12-06 대표님 「그냥 이 메뉴판 상태에서 그냥 '담기' 하면 되니까 해당 페이지는 삭제해줘」 — B4 메뉴 상세 화면 · 사진 화면을 없앴다.
// 옵션은 「담기」를 누르면 아래에서 올라오는 창에서 고르고, 사진은 누른 그 자리에서 크게(Host.ShowPhoto) 본다.
// 금액은 보여 주기용 — 주문할 때 서버가 DB 값으로 다시 셈한다 (다르면 price_changed).

/// <summary>B3 메뉴판 — 분류 칩(누르면 그 자리로 · 내리면 따라감) · 메뉴 줄 · 아래 장바구니 띠</summary>
public class R0926ShopMenuPage : R0926ShopPage
{
    public readonly string ShopId;
    private readonly string fallbackName;
    private string tableToken;

    public R0926ShopMenu Menu { get; private set; }
    private bool asked, failed;
    private string failMessage;

    private readonly List<KeyValuePair<RectTransform, Button>> sections = new List<KeyValuePair<RectTransform, Button>>();
    private ScrollRect chipRail;
    private int spyOn = -1;
    private int heroAt;

    // 사장님 — 꾸욱 눌러 고치기 · 지우기 · 분류 상자를 끌어 순서 바꾸기 (12-05)
    private struct CatRow { public int cat; public RectTransform head, card; }   // head = 상자 맨 위 이름 줄 · card = 분류 상자 (이름 + 메뉴)
    private readonly List<CatRow> catRows = new List<CatRow>();
    private bool sorting, settling, webHooked;
    private int sortKey;
    private RectTransform sortBox, sortHolder;
    private float sortGrab, sortScrollY;
    private Vector2 sortPoint;
    private Camera sortCam;
    private readonly List<int> sortBefore = new List<int>();
    // 사장님 — 메뉴 줄 꾸욱: 그대로 놓으면 「편집 · 삭제 · 취소」 · 끌면 그 분류 안에서 순서 (12-06)
    private readonly Dictionary<RectTransform, int> itemIds = new Dictionary<RectTransform, int>();
    private bool sortItem, itemMoved;
    private RectTransform liftRow;
    private int liftId;
    private Vector2 liftAt;

    /// <param name="tableToken">테이블 QR 로 들어왔으면 그 토큰 (없으면 3시간 안에 찍은 그 가게 테이블)</param>
    public R0926ShopMenuPage(string shopId, string shopName, string tableToken = null)
    {
        ShopId = shopId;
        fallbackName = shopName;
        this.tableToken = tableToken;
    }

    public override string Title => string.Format(L("{0} 메뉴", "{0} menu", "{0} メニュー", "{0} 菜单", "Menú de {0}"), Menu != null && !string.IsNullOrEmpty(Menu.shopName) ? Menu.shopName : fallbackName);
    public override string Right => Menu != null ? Menu.HowText() : "";
    /// <summary>장소 창 위로 아래에서 올라온다 (11-29 대표님) — 메뉴 상세 · 장바구니는 옆에서 밀려 들어온다</summary>
    public override bool Rises => true;

    /// <summary>지금 담을 수 있나 — 못 하면 까닭 (준비중 · 쉬는 중 · 끊김)</summary>
    public string Block => Menu == null ? R0926ShopApi.RetryText : Menu.OrderBlock();

    protected override void Build()
    {
        sections.Clear();
        chipRail = null;
        spyOn = -1;
        catRows.Clear();
        itemIds.Clear();
        sorting = settling = sortItem = false;
        sortBox = sortHolder = liftRow = null;
        if (!asked) { asked = true; Load(); }

        if (Menu == null)
        {
            if (failed) Note(Body, failMessage, L("다시 불러오기", "Reload", "再読み込み", "重新加载", "Recargar"), () => { failed = false; asked = true; Load(); Rebuild(); });
            else Note(Body, L("메뉴를 불러오는 중이에요", "Loading menu…", "メニューを読み込み中です", "正在加载菜单", "Cargando menú…"));
            return;
        }

        BuildHero();
        BuildBands();
        BuildOwnerHint();
        BuildChips();
        BuildItems();
        BuildStoreInfo();
        BuildCartBand();
        if (Scroll != null)
        {
            Scroll.onValueChanged.RemoveAllListeners();
            Scroll.onValueChanged.AddListener(_ => Spy());
        }
    }

    protected override void Shown(bool first)
    {
        R0926ShopCart.Changed -= OnCart;
        R0926ShopCart.Changed += OnCart;
        if (!first) OnCart();
    }

    protected override void Closing()
    {
        R0926ShopCart.Changed -= OnCart;
        if (webHooked) { R0926Web.Returned -= OnWebBack; webHooked = false; }
    }

    protected override void Focus(bool on)
    {
        if (on && Menu != null && !Menu.offline) Load();   // 품절 · 영업 상태가 바뀌었을 수 있다
    }

    private void OnCart()
    {
        if (Closed || Bottom == null || Menu == null) return;
        Clear(Bottom);
        BuildCartBand();
        Bottom.gameObject.SetActive(Bottom.childCount > 0);
    }

    // ── 불러오기 ────────────────────────────────────────

    /// <summary>다시 묻는다 — 주문 확인이 품절 · 값 바뀜 · 영업 끝을 들었을 때</summary>
    public void Reload()
    {
        if (!Closed && Host != null) Load();
    }

    /// <summary>테이블 QR 이 더 쓰이지 않는다 — 테이블 없이 다시</summary>
    public void ForgetTable()
    {
        tableToken = null;
        if (Menu != null) { Menu.tableToken = null; Menu.tableKind = null; Menu.tableLabel = null; }
        Reload();
    }

    private void Load()
    {
        if (string.IsNullOrEmpty(tableToken) && R0926ShopCart.TableFor(ShopId, out var t, out _)) tableToken = t;
        var cached = R0926ShopMenuCache.Get(ShopId);
        var q = new List<string>();
        if (cached != null) q.Add("ver=" + cached["ver"].AsInt);
        if (!string.IsNullOrEmpty(tableToken)) q.Add("t=" + UnityWebRequest.EscapeURL(tableToken));
        string path = "/api/shop/" + UnityWebRequest.EscapeURL(ShopId) + "/menu" + (q.Count > 0 ? "?" + string.Join("&", q) : "");
        Get(path, (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j))
            {
                bool same = j["same"].AsBool && cached != null;
                if (!same) R0926ShopMenuCache.Put(ShopId, j);
                Menu = R0926ShopMenu.Parse(ShopId, fallbackName, j, same ? cached : j);
                if (Menu.HasTable) R0926ShopCart.SetTable(ShopId, Menu.tableToken, Menu.tableLabel);
                else if (!string.IsNullOrEmpty(tableToken) && Menu.tableKind != "counter") { R0926ShopCart.ClearTable(); tableToken = null; }   // 더 쓰지 않는 QR
                if (R0926ShopCart.For(ShopId)) PruneCart();
                failed = false;
                Rebuild();
                return;
            }
            if (code == 0 && cached != null && Menu == null)
            {
                Menu = R0926ShopMenu.Parse(ShopId, fallbackName, cached, cached);
                Menu.offline = true;
                Menu.mine = false;
                Rebuild();
                return;
            }
            if (Menu != null) return;   // 다시 묻기가 실패 — 보던 메뉴 그대로
            if (R0926ShopApi.Preparing(code, j)) { R0926ShopApi.Toast(R0926ShopApi.PreparingText); Close(); return; }
            failed = true;
            string msg = j != null ? j["message"].Value : "";
            failMessage = code == 0 ? R0926ShopApi.OfflineText : (!string.IsNullOrEmpty(msg) ? msg : L("메뉴를 불러오지 못했어요", "Couldn't load the menu", "メニューを読み込めませんでした", "无法加载菜单", "No se pudo cargar el menú"));
            Rebuild();
        });
    }

    /// <summary>메뉴판에서 사라진 메뉴는 장바구니에서도 뺀다 (값 · 품절은 주문할 때 서버가 본다)</summary>
    private void PruneCart()
    {
        var names = new List<string>();
        foreach (var ln in R0926ShopCart.Lines)
            if (Menu.Item(ln.id) == null) names.Add(ln.name);
        if (names.Count == 0) return;
        var gone = R0926ShopCart.RemoveSoldout(names);
        if (gone.Count > 0) R0926ShopApi.Info(string.Format(L("{0} — 메뉴판에서 빠져 장바구니에서 뺐어요", "{0} — no longer on the menu, removed from your cart", "{0} — メニューから外れたため、カートから削除しました", "{0} — 已从菜单下架，已移出购物车", "{0} — ya no está en el menú, lo quitamos del carrito"), string.Join(", ", gone)));
    }

    // ── 위 띠 ───────────────────────────────────────────

    private void BuildBands()
    {
        if (Menu.HasTable)
            TopBand(string.Format(L("{0} · 자리로 가져다 드려요", "{0} · We'll bring it to you", "{0}・お席までお持ちします", "{0} · 送到座位", "{0} · Te lo llevamos"),
                string.IsNullOrEmpty(Menu.tableLabel) ? L("테이블", "Table", "テーブル", "餐桌", "Mesa") : Menu.tableLabel), S.gold, S.goldInk);
        string warn = null;
        if (Menu.offline) warn = string.Format(L("{0} — 전에 받아 둔 메뉴예요", "{0} — showing a saved menu", "{0} — 以前に保存したメニューです", "{0} — 这是之前保存的菜单", "{0} — es un menú guardado"), R0926ShopApi.OfflineText);
        else if (Menu.state == "gone") warn = L("지금은 주문을 받지 않는 가게예요", "This store isn't taking orders now", "現在、注文を受け付けていないお店です", "该店目前不接单", "Esta tienda no acepta pedidos ahora");
        else if (Menu.state == "paused") warn = L("가게가 잠깐 주문을 멈췄어요 — 조금 뒤 다시 시도해 주세요", "The store paused orders — please try again shortly", "お店が一時的に注文を停止しています — 少し後でもう一度お試しください", "店铺暂停接单 — 请稍后再试", "La tienda pausó los pedidos — inténtalo en un rato");
        else if (Menu.state == "closed" && Menu.gateOrder && Menu.orderOpen)
            warn = Menu.HasTable ? L("지금은 주문을 받지 않아요", "Not taking orders right now", "現在、注文を受け付けていません", "目前不接单", "Ahora no se aceptan pedidos")
                                 : L("지금은 영업 시간이 아니에요 — 예약 주문만 돼요", "Closed now — scheduled orders only", "現在は営業時間外です — 予約注文のみ可能です", "现在不在营业时间 — 仅可预约下单", "Ahora está cerrado — solo pedidos programados");
        else if (Menu.gateOrder && !Menu.orderOpen) warn = L("지금은 주문을 받지 않는 가게예요 — 메뉴만 볼 수 있어요", "This store isn't taking orders — menu only", "現在、注文を受け付けていないお店です — メニューのみ見られます", "该店目前不接单 — 仅可查看菜单", "Esta tienda no acepta pedidos — solo puedes ver el menú");
        if (warn != null) TopBand(warn, S.yellowBox, S.yellowInk);

        var info = new List<string>();
        if (Menu.prepMin > 0) info.Add(string.Format(L("준비 약 {0}분", "Ready in ~{0} min", "準備 約{0}分", "准备约{0}分钟", "Listo en ~{0} min"), Menu.prepMin));
        if (!string.IsNullOrEmpty(Menu.hours)) info.Add(Menu.hours);
        if (info.Count > 0) Small(Body, string.Join(" · ", info));
    }

    // ── 맨 위 사진 띠 · 맨 아래 가게 정보 (11-29 대표님 「'메뉴' 버튼 누르면 그 사진을 메뉴사진과 함께 … 스크롤해서 보일 수 있도록」) ──

    private struct HeroPhoto
    {
        public string url, caption;
        public int item;   // 메뉴 사진이면 그 메뉴 id · 가게 사진이면 -1
    }

    /// <summary>장소 창 서브 사진과 같은 줄 — 가게 사진(있으면) + 보이는 메뉴의 대표 사진(첫 장) · 사장님 순서 · 한도 shopPhotoMax</summary>
    private List<HeroPhoto> HeroPhotos()
    {
        int max = R0926ShopWindow.I != null ? Mathf.Max(1, R0926ShopWindow.I.shopPhotoMax) : 10;
        var list = new List<HeroPhoto>();
        var seen = new HashSet<string>();
        foreach (var u in StoreManager.Photos(R0926ShopWindow.Place(ShopId)))
            if (list.Count < max && !string.IsNullOrEmpty(u) && seen.Add(u)) list.Add(new HeroPhoto { url = u, item = -1 });
        foreach (var it in Menu.items)
        {
            if (list.Count >= max) break;
            if (it.photos.Count == 0 || string.IsNullOrEmpty(it.photos[0]) || !seen.Add(it.photos[0])) continue;
            list.Add(new HeroPhoto { url = it.photos[0], item = it.id, caption = it.name + " · " + R0926ShopApi.Won(it.price) });
        }
        return list;
    }

    private void BuildHero()
    {
        var photos = HeroPhotos();
        int n = photos.Count;
        if (n == 0) return;   // 사진이 없으면 메뉴 줄만
        var hero = R0926ShopUI.Make("Hero", Body);
        R0926ShopUI.Size(hero, -1f, S.menuHeroH);
        R0926ShopUI.Box(hero, new Color(0.173f, 0.153f, 0.314f, 1f), S.cardRadius, true);
        hero.gameObject.AddComponent<Mask>().showMaskGraphic = true;   // 사진도 둥근 모서리로
        var view = R0926ShopUI.Make("Viewport", hero);
        R0926ShopUI.Stretch(view);
        var content = R0926ShopUI.Make("Content", view);
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(n, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var pager = view.gameObject.AddComponent<R0926ShopNestedScroll>();
        pager.horizontal = n > 1;
        pager.vertical = false;
        pager.viewport = view;
        pager.content = content;
        pager.movementType = ScrollRect.MovementType.Elastic;
        pager.inertia = true;
        pager.scrollSensitivity = 0f;
        pager.pageCount = n;
        for (int i = 0; i < n; i++)
        {
            string url = photos[i].url, cap = photos[i].caption;
            var cell = R0926ShopUI.Make("Photo" + i, content);
            cell.anchorMin = new Vector2((float)i / n, 0f);
            cell.anchorMax = new Vector2((float)(i + 1) / n, 1f);
            cell.offsetMin = cell.offsetMax = Vector2.zero;
            var raw = cell.gameObject.AddComponent<RawImage>();
            raw.enabled = false;
            raw.raycastTarget = false;
            Photo(raw, photos[i].url);
            if (!string.IsNullOrEmpty(photos[i].caption)) Tag(cell, photos[i].caption, new Vector2(0f, 0f));
            R0926ShopUI.Tap(cell, () => ShowUrl(url, cap));   // 12-06 — 화면을 옮기지 않고 그 자리에서 크게
        }
        if (n < 2) return;
        var label = Tag(hero, (heroAt + 1) + "/" + n, new Vector2(1f, 0f));
        pager.changed = p => { heroAt = p; if (label != null) label.text = (p + 1) + "/" + n; };
        if (heroAt > 0) pager.Go(Mathf.Min(heroAt, n - 1), true);
    }

    /// <summary>사진 위 작은 이름표 — corner (0,0) 왼쪽 아래 · (1,0) 오른쪽 아래</summary>
    private Text Tag(RectTransform parent, string text, Vector2 corner)
    {
        var tag = R0926ShopUI.Make("Tag", parent);
        tag.anchorMin = tag.anchorMax = tag.pivot = corner;
        float m = S.side * 0.6f;
        tag.anchoredPosition = new Vector2(corner.x > 0.5f ? -m : m, m);
        R0926ShopUI.Box(tag, new Color(0f, 0f, 0f, 0.55f), S.chipH * 0.35f);
        R0926ShopUI.Row(tag, 0f, 26f, 6f, TextAnchor.MiddleCenter);
        var fit = tag.gameObject.AddComponent<ContentSizeFitter>();
        fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        return R0926ShopUI.Label(tag, text, S.smallSize, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold);
    }

    /// <summary>맨 아래 작게 — 영업 시간 · 전화(누르면 걸기) · 주소 · 업종 · 층 · 출처 (예전 장소 창 글 쪽을 대신한다)</summary>
    private void BuildStoreInfo()
    {
        var place = R0926ShopWindow.Place(ShopId);
        string tel = place != null ? place.tel : null;
        var lines = new List<string>();
        if (!string.IsNullOrEmpty(Menu.hours)) lines.Add(string.Format(L("영업 시간  {0}", "Hours  {0}", "営業時間  {0}", "营业时间  {0}", "Horario  {0}"), Menu.hours));
        if (place != null && !string.IsNullOrEmpty(place.addr)) lines.Add(string.Format(L("주소  {0}", "Address  {0}", "住所  {0}", "地址  {0}", "Dirección  {0}"), place.addr));
        string more = place != null ? StoreManager.Overview(place).Replace("\n\n", "\n").Trim() : "";
        if (lines.Count == 0 && string.IsNullOrEmpty(tel) && string.IsNullOrEmpty(more)) return;

        R0926ShopUI.Divider(Body);
        var box = R0926ShopUI.Make("StoreInfo", Body);
        R0926ShopUI.Column(box, S.rowGap * 0.6f, 0f, S.rowGap * 0.5f, 0f);
        R0926ShopUI.Label(box, L("가게 정보", "Store info", "お店の情報", "店铺信息", "Info de la tienda"), S.subSize, S.sub, TextAnchor.UpperLeft, true, FontStyle.Bold);
        foreach (var l in lines) Small(box, l);
        if (!string.IsNullOrEmpty(tel))
        {
            var call = Small(box, string.Format(L("전화  {0}  ›", "Call  {0}  ›", "電話  {0}  ›", "电话  {0}  ›", "Llamar  {0}  ›"), tel), S.violet);
            call.raycastTarget = true;
            string digits = Digits(tel);
            R0926ShopUI.Tap(call, () => { if (digits.Length > 0) Application.OpenURL("tel:" + digits); });
        }
        if (!string.IsNullOrEmpty(more)) Small(box, more);
    }

    private static string Digits(string s)
    {
        var sb = new System.Text.StringBuilder();
        foreach (char c in s ?? "") if (char.IsDigit(c)) sb.Append(c);
        return sb.ToString();
    }

    /// <summary>붙어 있는 띠 (TopBar 는 좌우 여백이 없다 — 몸통과 같은 여백을 둔다)</summary>
    private void TopBand(string text, Color bg, Color fg)
    {
        var wrap = R0926ShopUI.Make("BandWrap", TopBar);
        R0926ShopUI.Column(wrap, 0f, S.side);
        Band(wrap, text, bg, fg);
    }

    // ── 분류 칩 ─────────────────────────────────────────

    private List<KeyValuePair<int, string>> ShownCats()
    {
        var used = new HashSet<int>();
        foreach (var it in Menu.items) used.Add(it.cat);
        var list = new List<KeyValuePair<int, string>>();
        foreach (var c in Menu.cats) if (used.Contains(c.Key)) list.Add(c);
        bool loose = false;
        foreach (var it in Menu.items)
        {
            bool known = false;
            foreach (var c in Menu.cats) if (c.Key == it.cat) { known = true; break; }
            if (!known) { loose = true; break; }
        }
        if (loose) list.Add(new KeyValuePair<int, string>(int.MinValue, L("그 밖의 메뉴", "Other", "その他のメニュー", "其他菜品", "Otros")));
        return list;
    }

    private void BuildChips()
    {
        var cats = ShownCats();
        if (cats.Count < 2) return;   // 분류가 하나면 칩이 필요 없다

        var rail = R0926ShopUI.Make("Cats", TopBar);
        R0926ShopUI.Size(rail, -1f, S.chipH + 8f);
        var view = R0926ShopUI.Make("Viewport", rail);
        R0926ShopUI.Stretch(view);
        view.gameObject.AddComponent<RectMask2D>();
        var hit = view.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        var content = R0926ShopUI.Make("Content", view);
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(0f, 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        R0926ShopUI.Row(content, S.rowGap, S.side, 4f, TextAnchor.MiddleLeft);
        content.gameObject.AddComponent<ContentSizeFitter>().horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        chipRail = view.gameObject.AddComponent<ScrollRect>();
        chipRail.horizontal = true;
        chipRail.vertical = false;
        chipRail.viewport = view;
        chipRail.content = content;
        chipRail.movementType = ScrollRect.MovementType.Clamped;
        chipRail.inertia = true;
        chipRail.scrollSensitivity = 0f;

        for (int i = 0; i < cats.Count; i++)
        {
            int k = i;
            var chip = R0926ShopUI.Chip(content, cats[i].Value, i == 0, () => JumpTo(k));
            sections.Add(new KeyValuePair<RectTransform, Button>(null, chip));
        }
    }

    private void JumpTo(int k)
    {
        if (k < 0 || k >= sections.Count || sections[k].Key == null) return;
        ScrollTo(sections[k].Key, S.rowGap);
        SetSpy(k);
    }

    /// <summary>내리는 동안 — 화면 위에 걸린 분류의 칩을 켠다</summary>
    private void Spy()
    {
        if (sections.Count < 2 || Scroll == null) return;
        var vp = Scroll.viewport;
        var corners = new Vector3[4];
        vp.GetWorldCorners(corners);
        float top = vp.InverseTransformPoint(corners[1]).y;
        int on = 0;
        for (int i = 0; i < sections.Count; i++)
        {
            var head = sections[i].Key;
            if (head == null) continue;
            head.GetWorldCorners(corners);
            float y = vp.InverseTransformPoint(corners[1]).y;
            if (y >= top - S.headSize * 2f) on = i;
        }
        if (Body.rect.height > vp.rect.height && Scroll.verticalNormalizedPosition <= 0.001f) on = sections.Count - 1;   // 맨 아래 — 마지막 분류
        SetSpy(on);
    }

    private void SetSpy(int on)
    {
        if (on == spyOn) return;
        spyOn = on;
        for (int i = 0; i < sections.Count; i++) R0926ShopUI.SetChip(sections[i].Value, i == on);
        ShowChip(on);
    }

    private void ShowChip(int k)
    {
        if (chipRail == null || k < 0 || k >= sections.Count) return;
        var chip = (RectTransform)sections[k].Value.transform;
        var content = chipRail.content;
        float viewW = chipRail.viewport.rect.width, contentW = content.rect.width;
        if (contentW <= viewW) return;
        float left = chip.anchoredPosition.x - chip.rect.width * chip.pivot.x;
        float x = -content.anchoredPosition.x;
        if (left - S.side < x) x = left - S.side;
        else if (left + chip.rect.width + S.side > x + viewW) x = left + chip.rect.width + S.side - viewW;
        x = Mathf.Clamp(x, 0f, contentW - viewW);
        content.anchoredPosition = new Vector2(-x, content.anchoredPosition.y);
    }

    // ── 메뉴 줄 ─────────────────────────────────────────

    private void BuildItems()
    {
        var cats = ShownCats();
        if (Menu.items.Count == 0) { Note(Body, L("아직 올린 메뉴가 없어요", "No menu items yet", "まだメニューがありません", "还没有上架菜品", "Aún no hay platos")); return; }
        bool canAdd = Block == null;   // 지금 담을 수 없는 가게(준비중 · 쉬는 중 · 끊김 · 메뉴만 보기)는 「담기」를 두지 않는다
        int real = 0;
        foreach (var c in cats) if (c.Key != int.MinValue) real++;
        bool grips = Owner && real >= 2;
        int ci = 0;
        foreach (var c in cats)
        {
            var list = new List<R0926ShopItem>();
            foreach (var it in Menu.items)
            {
                bool inCat = c.Key == int.MinValue ? !HasCat(it.cat) : it.cat == c.Key;
                if (inCat) list.Add(it);
            }
            list.Sort((a, b) => (a.Soldout ? 1 : 0).CompareTo(b.Soldout ? 1 : 0));   // 오늘 품절은 분류 맨 아래 (사장님 순서는 그대로)
            if (list.Count == 0) continue;
            // 분류 상자 — 이름 줄과 그 분류 메뉴를 한 상자에 (12-05 저녁 대표님 「해당 카테고리에 뭔가 박스처리를 하고 그 안에 해당 카테고리의 메뉴가 있도록」)
            var box = R0926ShopUI.Card(Body, 0f);
            box.name = "Cat";
            var head = CatHead(box, c.Value, grips && c.Key != int.MinValue);
            if (cats.Count >= 2 && ci < sections.Count)
                sections[ci] = new KeyValuePair<RectTransform, Button>(box, sections[ci].Value);
            ci++;
            foreach (var it in list)
            {
                R0926ShopUI.Divider(box);
                ItemRow(box, it, canAdd);
            }
            catRows.Add(new CatRow { cat = c.Key, head = head, card = box });
        }
        if (CanSort) foreach (var r in catRows) if (r.cat != int.MinValue) HoldHead(r);
    }

    /// <summary>분류 상자 맨 위 이름 줄 — 사장님이 끌 수 있으면 오른쪽에 잡는 자리(세 줄)</summary>
    private RectTransform CatHead(RectTransform box, string name, bool grip)
    {
        var row = R0926ShopUI.Make("CatHead", box);
        R0926ShopUI.Row(row, S.rowGap, 0f, S.catHeadGap, TextAnchor.MiddleLeft);
        var t = R0926ShopUI.Label(row, name, S.headSize, S.ink, TextAnchor.MiddleLeft, true, FontStyle.Bold);
        t.name = "Head";
        R0926ShopUI.Flex(t);
        if (grip)
        {
            var g = R0926ShopUI.Make("Grip", row);
            R0926ShopUI.Column(g, S.headSize * 0.16f, 0f, 0f, 0f, TextAnchor.MiddleCenter).childForceExpandWidth = false;   // 세 줄은 제 길이 그대로 가운데
            R0926ShopUI.Size(g, S.headSize * 0.9f, S.headSize, 0f, 0f);   // 남는 폭은 분류 이름 몫 (안 그러면 세 줄 칸이 반을 가져가 길게 늘어난다)
            for (int i = 0; i < 3; i++)
            {
                var bar = R0926ShopUI.Make("Bar", g);
                R0926ShopUI.Size(bar, S.headSize * 0.7f, S.headSize * 0.1f);
                R0926ShopUI.Box(bar, S.sub, S.headSize * 0.05f);
            }
        }
        var hit = row.gameObject.AddComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
        hit.raycastTarget = grip;
        return row;
    }

    private bool HasCat(int id)
    {
        foreach (var c in Menu.cats) if (c.Key == id) return true;
        return false;
    }

    // 메뉴 한 줄 — 왼쪽 큰 사진(누르면 그 자리에서 크게) · 이름 · 설명 · 값 · 오른쪽 「담기」 (12-05 저녁 대표님 「메뉴 버튼 우측에 '담기' 버튼이 있으면 돼 … 해당 페이지로 이동할 필요 없어 ·
    // 사진의 경우 현재 우측에 있는데 왼쪽에 … 위아래 여유두지말고 목록에 있어서 큼직하게」). 12-06 대표님 「해당 버튼 눌렀을 때 현재 또 페이지 이동하거든? 이렇게 하면 안되고
    // 그냥 '사진' 눌럿을때만 해당 창에서 그냥 모달로 크게」 — 줄을 눌러도 다른 화면으로 가지 않는다 (메뉴 상세 화면은 없앰 · 옵션은 「담기」의 아래 창에서 고른다).
    private void ItemRow(Transform parent, R0926ShopItem it, bool canAdd)
    {
        var row = R0926ShopUI.Make("Item", parent);
        R0926ShopUI.Row(row, S.gap, 0f, S.menuRowPad, TextAnchor.MiddleLeft);
        var pic = R0926ShopUI.Thumb(row, S.menuThumb, S.thumbRadius, it.Initial);
        var thumb = (RectTransform)pic.transform.parent;
        string big = BigPhoto(it);
        if (!string.IsNullOrEmpty(it.thumb)) Photo(pic, it.thumb);
        else if (big != null) Photo(pic, big);
        var col = R0926ShopUI.Make("Text", row);
        R0926ShopUI.Column(col, 8f);
        R0926ShopUI.Flex(col);
        R0926ShopUI.Label(col, it.name, S.bodySize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        if (!string.IsNullOrEmpty(it.desc)) R0926ShopUI.Label(col, it.desc, S.smallSize, S.mute, TextAnchor.UpperLeft);
        string facts = Facts(it);
        if (facts != null) R0926ShopUI.Label(col, facts, S.smallSize, S.mute, TextAnchor.UpperLeft);   // 메뉴 상세에 있던 알레르기 · 원산지
        var price = R0926ShopUI.Make("Price", col);
        R0926ShopUI.Row(price, S.rowGap, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Label(price, R0926ShopApi.Comma(it.price), S.priceSize, it.Soldout ? S.mute : S.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        if (it.Soldout) R0926ShopUI.Label(price, L("오늘 품절", "Sold out today", "本日売り切れ", "今日售罄", "Agotado hoy"), S.smallSize, S.no, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        int id = it.id;
        if (canAdd && !it.Soldout)
        {
            Button add = null;
            add = R0926ShopUI.Pill(row, AddText, S.pink, Color.white, S.addH, S.addPad, S.subSize, () => QuickAdd(id, add));
            add.name = "Add";
            var label = add.GetComponentInChildren<Text>();
            float w = label != null ? Mathf.Max(Wide(label, AddText), Wide(label, Added)) + S.addPad * 2f : -1f;
            if (w > 0f) { var le = R0926ShopUI.Size(add, w, S.addH); le.minWidth = w; }   // 「담았어요」로 바뀌어도 줄이 흔들리지 않게
        }
        if (it.Soldout) row.gameObject.AddComponent<CanvasGroup>().alpha = 0.5f;
        if (big != null) R0926ShopUI.Tap(thumb, () => ShowPhoto(id));
        if (Owner)
        {
            itemIds[row] = id;
            var hit = row.gameObject.AddComponent<Image>();   // 줄 빈 곳을 꾸욱 눌러도 받게 (손님 줄은 누를 것이 없다)
            hit.color = new Color(0f, 0f, 0f, 0f);
            HoldItem(row, row.gameObject.AddComponent<R0926ShopPress>(), id);
            if (big != null) HoldItem(row, thumb.gameObject.AddComponent<R0926ShopPress>(), id);   // 사진 위를 꾸욱 눌러도
        }
    }

    /// <summary>알레르기 · 원산지 한 줄 (예전 메뉴 상세에 있던 것) — 없으면 null</summary>
    private static string Facts(R0926ShopItem it)
    {
        var bits = new List<string>();
        if (!string.IsNullOrEmpty(it.allergy)) bits.Add(string.Format(L("알레르기 {0}", "Allergens {0}", "アレルギー {0}", "过敏原 {0}", "Alérgenos {0}"), it.allergy));
        if (!string.IsNullOrEmpty(it.origin)) bits.Add(string.Format(L("원산지 {0}", "Origin {0}", "原産地 {0}", "产地 {0}", "Origen {0}"), it.origin));
        return bits.Count > 0 ? string.Join(" · ", bits) : null;
    }

    private static string AddText => L("담기", "Add", "追加", "加入", "Añadir");
    private static string Added => "✓ " + L("담았어요", "Added", "追加済み", "已加入", "Añadido");

    private static float Wide(Text t, string s)
    {
        string was = t.text;
        t.text = s;
        float w = t.preferredWidth;
        t.text = was;
        return w;
    }

    /// <summary>크게 볼 사진 — 메뉴 사진 첫 장(원본) · 없으면 줄 사진</summary>
    private static string BigPhoto(R0926ShopItem it)
    {
        if (it.photos.Count > 0 && !string.IsNullOrEmpty(it.photos[0])) return it.photos[0];
        return string.IsNullOrEmpty(it.thumb) ? null : it.thumb;
    }

    /// <summary>사진을 눌렀다 — 가운데 크게 (실제 비율) · 오른쪽 위 X · 바깥을 누르면 닫힘</summary>
    private void ShowPhoto(int id)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null || Closed || sorting || Host.ModalShowing) return;
        ShowUrl(BigPhoto(it), it.name);
    }

    private void ShowUrl(string url, string caption)
    {
        if (string.IsNullOrEmpty(url) || Host == null || Closed || sorting || liftRow != null || Host.ModalShowing) return;
        Host.ShowPhoto(url, Textures, caption);
    }

    // ── 「담기」 — 그 자리에서 장바구니에 하나. 옵션이 있는 메뉴는 아래에서 올라오는 창에서 고르고 담는다 (12-06 — 메뉴 상세 화면 대신) ──

    private void QuickAdd(int id, Button btn)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null || Closed || sorting || it.Soldout) return;
        string block = Block;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        if (it.groups.Count > 0) { OptionSheet(it, btn); return; }
        if (R0926ShopCart.IsOther(ShopId))
        {
            Host.Ask(OtherCartText(), OneShopText, EmptyAddText, () => { R0926ShopCart.Clear(); AddOne(it, btn); }, KeepText);
            return;
        }
        AddOne(it, btn);
    }

    // 장바구니에 다른 가게 메뉴가 있을 때 묻는 글 (「담기」 · 옵션 창 「담기」가 같이 쓴다)
    private static string OtherCartText() => string.Format(L("장바구니에 {0} 메뉴가 있어요. 비우고 담을까요?", "Your cart has items from {0}. Empty it and add this?", "カートに{0}のメニューがあります。空にして追加しますか？", "购物车里有{0}的菜品。清空后加入吗？", "Tu carrito tiene platos de {0}. ¿Vaciarlo y añadir este?"),
        string.IsNullOrEmpty(R0926ShopCart.ShopName) ? L("다른 가게", "another store", "別のお店", "其他店铺", "otra tienda") : R0926ShopCart.ShopName);
    private static string OneShopText => L("한 번에 한 가게만 주문할 수 있어요", "You can order from one store at a time", "一度に注文できるのは1店舗だけです", "一次只能在一家店铺下单", "Solo puedes pedir a una tienda a la vez");
    private static string EmptyAddText => L("비우고 담기", "Empty & add", "空にして追加", "清空并加入", "Vaciar y añadir");
    private static string KeepText => L("그대로 두기", "Keep it", "そのままにする", "保持不变", "Dejarlo así");

    private void AddOne(R0926ShopItem it, Button btn) => AddLine(new R0926ShopLine
    {
        id = it.id,
        name = it.name,
        photo = it.thumb,
        basePrice = it.price,
        unit = it.price,
        qty = 1,
    }, btn);

    private void AddLine(R0926ShopLine line, Button btn)
    {
        R0926ShopCart.Add(ShopId, Menu != null ? Menu.shopName : "", line);
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        if (btn == null) return;
        Run(AddedPop(btn));   // 아래 「담은 것」 띠는 곧바로 바뀐다 (OnCart)
        Run(Fly(btn, line.name));
    }

    // 「담기」 — 버튼이 초록 「✓ 담았어요」로 부드럽게 바뀌었다가 잠시 뒤 분홍 「담기」로 (12-08 대표님 「버튼 색이 바뀌면서 애니메이션으로 완료됐다는 내용」).
    // 빨리 또 누르면 처음부터 다시 — 늦게 끝난 앞의 것이 되돌리지 않게 버튼마다 차례 번호를 둔다
    private readonly Dictionary<Button, int> addSeq = new Dictionary<Button, int>();

    private IEnumerator AddedPop(Button btn)
    {
        addSeq.TryGetValue(btn, out int n);
        int my = addSeq[btn] = n + 1;
        var rt = (RectTransform)btn.transform;
        var bg = btn.GetComponent<Image>();
        var t = btn.GetComponentInChildren<Text>();
        Color bg0 = bg != null ? bg.color : S.pink, ink0 = t != null ? t.color : Color.white;
        if (t != null) t.text = Added;
        float fade = Mathf.Max(0.01f, S.addedFade);
        for (float a = 0f; a < 1f;)
        {
            if (rt == null || addSeq[btn] != my) yield break;
            a = Mathf.Min(1f, a + Time.unscaledDeltaTime / fade);
            float e = a * a * (3f - 2f * a);
            if (bg != null) bg.color = Color.Lerp(bg0, S.addedBg, e);
            if (t != null) t.color = Color.Lerp(ink0, S.addedInk, e);
            float k = 1f + 0.08f * Mathf.Sin(a * Mathf.PI);
            rt.localScale = new Vector3(k, k, 1f);
            yield return null;
        }
        rt.localScale = Vector3.one;
        for (float w = 0f; w < S.addedHold; w += Time.unscaledDeltaTime)
        {
            if (rt == null || addSeq[btn] != my) yield break;
            yield return null;
        }
        if (t != null) t.text = AddText;
        float back = fade * 1.6f;
        for (float a = 0f; a < 1f;)
        {
            if (rt == null || addSeq[btn] != my) yield break;
            a = Mathf.Min(1f, a + Time.unscaledDeltaTime / back);
            float e = a * a * (3f - 2f * a);
            if (bg != null) bg.color = Color.Lerp(S.addedBg, S.pink, e);
            if (t != null) t.color = Color.Lerp(S.addedInk, Color.white, e);
            yield return null;
        }
        addSeq.Remove(btn);
    }

    // 담은 메뉴가 아래 「담은 것」 띠로 날아 들어간다 — 줄 사진(없으면 첫 글자)이 위로 살짝 솟았다가 작아지며 띠에 닿고 띠가 한 번 부푼다 (12-08 「해당 메뉴가 담기는 느낌의 애니메이션」)
    private IEnumerator Fly(Button btn, string name)
    {
        if (Root == null || btn == null) yield break;
        var from = (RectTransform)btn.transform;
        RawImage src = null;
        var row = from.parent;
        var thumbRt = row != null ? row.Find("Thumb") : null;
        if (thumbRt != null) src = thumbRt.GetComponentInChildren<RawImage>(true);
        float size = S.flySize;
        var pic = R0926ShopUI.Thumb(Root, size, S.thumbRadius * size / Mathf.Max(1f, S.menuThumb), string.IsNullOrEmpty(name) ? "" : name);
        var fly = (RectTransform)pic.transform.parent;
        fly.name = "AddFly";
        var le = fly.GetComponent<LayoutElement>() ?? fly.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        fly.anchorMin = fly.anchorMax = fly.pivot = new Vector2(0.5f, 0.5f);
        fly.sizeDelta = new Vector2(size, size);
        if (src != null && src.enabled && src.texture != null) { pic.texture = src.texture; pic.uvRect = src.uvRect; pic.enabled = true; }
        var cg = fly.gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;
        cg.alpha = 0f;
        fly.SetAsLastSibling();
        Vector3 a0 = Root.InverseTransformPoint(from.TransformPoint(from.rect.center));
        float time = Mathf.Max(0.05f, S.flyTime);
        RectTransform band = null;
        for (float a = 0f; a < 1f;)
        {
            if (Closed || fly == null || Root == null) { if (fly != null) UnityEngine.Object.Destroy(fly.gameObject); yield break; }
            a = Mathf.Min(1f, a + Time.unscaledDeltaTime / time);
            band = Bottom != null ? Bottom.Find("CartRow/CartBand") as RectTransform : null;   // 첫 메뉴면 띠가 이제 막 생겼다 — 매번 다시 찾는다
            Vector3 b = band != null ? Root.InverseTransformPoint(band.TransformPoint(band.rect.center))
                                     : new Vector3(a0.x, Root.rect.yMin + S.ctaH, 0f);
            float e = a * a * (3f - 2f * a);
            var p = Vector3.Lerp(a0, b, e);
            p.y += S.flyArc * 4f * e * (1f - e);
            fly.localPosition = new Vector3(p.x, p.y, 0f);
            float k = Mathf.Lerp(1f, S.flyEndScale, e);
            fly.localScale = new Vector3(k, k, 1f);
            cg.alpha = Mathf.Min(1f, a / 0.12f) * (a > 0.85f ? Mathf.Clamp01((1f - a) / 0.15f) : 1f);
            yield return null;
        }
        if (fly != null) UnityEngine.Object.Destroy(fly.gameObject);
        if (band != null && !Closed) Run(Pulse(band));
    }

    // 띠가 한 번 살짝 부풀었다 돌아온다 (레이아웃은 그대로 — 크기만)
    private IEnumerator Pulse(RectTransform band)
    {
        float time = Mathf.Max(0.05f, S.cartPulseTime);
        for (float a = 0f; a < 1f;)
        {
            if (band == null) yield break;
            a = Mathf.Min(1f, a + Time.unscaledDeltaTime / time);
            float k = 1f + S.cartPulse * Mathf.Sin(a * Mathf.PI);
            band.localScale = new Vector3(k, k, 1f);
            yield return null;
        }
        if (band != null) band.localScale = Vector3.one;
    }

    // ── 옵션 고르기 — 「담기」를 누르면 아래에서 올라오는 창 (12-06 대표님 「사진을 누르던 메뉴를 누르던 그 안에 페이지로 들어가는데 그냥 이 메뉴판 상태에서
    //    그냥 '담기' 하면 되니까 해당 페이지는 삭제해줘」 — 예전 메뉴 상세의 옵션 · 개수 · 담기를 이 창으로). 많으면 옵션 칸만 굴린다 ──

    // 이름 뒤 '을' / '를' — 끝 한글 글자 받침으로 (한글이 아니면 '을(를)')
    private static string Eul(string s)
    {
        for (int i = (s ?? "").Length - 1; i >= 0; i--)
        {
            char c = s[i];
            if (c >= 0xAC00 && c <= 0xD7A3) return (c - 0xAC00) % 28 == 0 ? "를" : "을";
            if (char.IsLetterOrDigit(c)) break;
        }
        return "을(를)";
    }

    private void OptionSheet(R0926ShopItem it, Button btn)
    {
        var picked = new Dictionary<int, List<int>>();
        foreach (var g in it.groups) picked[g.id] = new List<int>();
        var chips = new Dictionary<int, List<KeyValuePair<int, Button>>>();
        var marks = new Dictionary<int, Text>();
        var cards = new Dictionary<int, RectTransform>();
        int qty = 1;
        Text total = null;
        Button cta = null;
        R0926ShopModal sheet = null;

        long Unit()
        {
            long u = it.price;
            foreach (var g in it.groups)
                foreach (int oid in picked[g.id])
                {
                    var o = it.Option(oid);
                    if (o != null) u += o.price;
                }
            return u;
        }
        R0926ShopGroup Missing()
        {
            foreach (var g in it.groups) if (picked[g.id].Count < g.min) return g;
            return null;
        }
        void Paint()
        {
            foreach (var g in it.groups)
            {
                if (chips.TryGetValue(g.id, out var cs)) foreach (var kv in cs) R0926ShopUI.SetChip(kv.Value, picked[g.id].Contains(kv.Key));
                if (marks.TryGetValue(g.id, out var mk) && mk != null)
                {
                    bool done = picked[g.id].Count >= g.min;
                    mk.text = done ? "✓" : L("골라 주세요", "Choose", "選んでください", "请选择", "Elige");
                    mk.color = done ? S.ok : S.pinkText;
                }
            }
            if (total != null) total.text = R0926ShopApi.Won(Unit() * qty);
            if (cta == null) return;
            var miss = Missing();
            var bg = cta.GetComponent<Image>();
            var label = cta.transform.Find("Label")?.GetComponent<Text>();
            if (bg != null) bg.color = miss != null ? S.chipLine : S.pink;
            if (label != null)
            {
                label.text = miss != null ? string.Format(L("{0}" + Eul(miss.name) + " 골라 주세요", "Choose {0}", "{0}を選んでください", "请选择{0}", "Elige {0}"), miss.name)
                                          : string.Format(L("담기 · {0}", "Add · {0}", "追加・{0}", "加入 · {0}", "Añadir · {0}"), R0926ShopApi.Won(Unit() * qty));
                label.color = miss != null ? S.ink : Color.white;
            }
        }
        void Pick(R0926ShopGroup g, R0926ShopOption o)
        {
            var sel = picked[g.id];
            if (sel.Contains(o.id)) sel.Remove(o.id);
            else if (o.soldout) { R0926ShopApi.Toast(string.Format(L("{0} — 오늘 품절이에요", "{0} — sold out today", "{0} — 本日売り切れです", "{0} — 今日已售罄", "{0} — agotado hoy"), o.name)); return; }
            else if (g.Single) { sel.Clear(); sel.Add(o.id); }
            else if (sel.Count >= g.max) { if (cards.TryGetValue(g.id, out var full)) Run(R0926ShopUI.Shake(full)); return; }
            else sel.Add(o.id);
            Paint();
        }
        void Add()
        {
            var miss = Missing();
            if (miss != null) { if (cards.TryGetValue(miss.id, out var card)) Run(R0926ShopUI.Shake(card)); return; }
            string block = Block;
            if (block != null) { R0926ShopApi.Toast(block); return; }
            var line = new R0926ShopLine { id = it.id, name = it.name, photo = it.thumb, basePrice = it.price, unit = Unit(), qty = qty };
            foreach (var g in it.groups)
                foreach (var o in g.options)
                    if (picked[g.id].Contains(o.id)) { line.opts.Add(o.id); line.optNames.Add(o.name); }
            Host.CloseModal(sheet, () =>
            {
                if (Closed || Host == null) return;
                if (R0926ShopCart.IsOther(ShopId))
                    Host.Ask(OtherCartText(), OneShopText, EmptyAddText, () => { R0926ShopCart.Clear(); AddLine(line, btn); }, KeepText);
                else AddLine(line, btn);
            });
        }

        sheet = Host.OpenSheet(m =>
        {
            R0926ShopUI.Label(m.Content, it.name, S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            if (!string.IsNullOrEmpty(it.desc)) Small(m.Content, it.desc);

            var view = R0926ShopUI.Make("Options", m.Content);
            view.gameObject.AddComponent<RectMask2D>();
            var hit = view.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            var list = R0926ShopUI.Make("List", view);
            list.anchorMin = new Vector2(0f, 1f);
            list.anchorMax = new Vector2(1f, 1f);
            list.pivot = new Vector2(0.5f, 1f);
            list.offsetMin = list.offsetMax = Vector2.zero;
            R0926ShopUI.Column(list, S.rowGap);
            list.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = view.gameObject.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.viewport = view;
            sr.content = list;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.elasticity = 0.1f;
            sr.scrollSensitivity = 60f;
            foreach (var g in it.groups)
            {
                var grp = g;
                var card = R0926ShopUI.Card(list, S.rowGap);
                card.name = "Group";
                cards[g.id] = card;
                var gh = R0926ShopUI.Make("Head", card);
                R0926ShopUI.Row(gh, S.rowGap, 0f, 0f, TextAnchor.MiddleLeft);
                R0926ShopUI.Label(gh, g.name, S.bodySize, S.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold);
                if (g.Required)
                {
                    R0926ShopUI.Pill(gh, L("필수", "Required", "必須", "必选", "Requerido"), S.chipOn, S.chipOnInk, S.chipH * 0.62f, 20f, S.smallSize - 4, null);
                    R0926ShopUI.Flex(R0926ShopUI.Make("Space", gh));
                    marks[g.id] = R0926ShopUI.Label(gh, "", S.subSize, S.pinkText, TextAnchor.MiddleRight, false, FontStyle.Bold);
                }
                else R0926ShopUI.Label(gh, "· " + g.min + "~" + g.max, S.subSize, S.mute, TextAnchor.MiddleLeft, false);
                var flowRt = R0926ShopUI.Make("Chips", card);
                flowRt.gameObject.AddComponent<R0926ShopFlow>().spacing = S.rowGap;
                var cs = new List<KeyValuePair<int, Button>>();
                foreach (var o in g.options)
                {
                    var opt = o;
                    string text = o.name + (o.price != 0 ? " " + R0926ShopApi.Plus(o.price) : "");
                    cs.Add(new KeyValuePair<int, Button>(o.id, R0926ShopUI.Chip(flowRt, text, false, () => Pick(grp, opt), o.soldout)));
                }
                chips[g.id] = cs;
            }
            var viewSize = R0926ShopUI.Size(view, -1f, 1f);

            var row = R0926ShopUI.Make("Qty", m.Content);
            R0926ShopUI.Row(row, S.gap, 0f, 0f, TextAnchor.MiddleLeft);
            R0926ShopUI.Stepper(row, qty, v => { qty = v; Paint(); }, 1, 99);
            R0926ShopUI.Flex(R0926ShopUI.Make("Space", row));
            total = R0926ShopUI.Label(row, "", S.priceSize, S.ink, TextAnchor.MiddleRight, false, FontStyle.Bold);
            cta = R0926ShopUI.Cta(m.Content, "", S.pink, Color.white, Add);
            cta.name = "AddCta";
            Paint();

            // 옵션 칸 높이 — 다 보이면 그만큼 · 많으면 화면 절반까지만 (그 안에서 굴린다 · 「담기」는 늘 보인다)
            LayoutRebuilder.ForceRebuildLayoutImmediate(m.Content);
            LayoutRebuilder.ForceRebuildLayoutImmediate(list);
            float most = Mathf.Max(S.ctaH * 2f, m.Root.rect.height * S.optionSheetMaxH);
            viewSize.preferredHeight = viewSize.minHeight = Mathf.Min(list.rect.height, most);
        });
    }

    // ── 사장님: 꾸욱 눌러 고치기 · 지우기 (12-05 대표님 「가게등록한 사람이 '사용자 보는 시점' 에 있어서도 꾸욱 눌러서 버튼발생하면 삭제하거나 편집할 수 있도록」) ──

    /// <summary>보는 사람이 이 가게 사장님 — 서버가 메뉴판 대답에 알려 준다 (기기에 둔 메뉴로 보는 중이면 아니다)</summary>
    private bool Owner => Menu != null && Menu.mine && !Menu.offline;

    /// <summary>분류 상자를 끌어 순서를 바꿀 수 있나 — 사장님 · 진짜 분류가 둘 이상</summary>
    private bool CanSort
    {
        get
        {
            if (!Owner) return false;
            int n = 0;
            foreach (var r in catRows) if (r.cat != int.MinValue) n++;
            return n >= 2;
        }
    }

    private void BuildOwnerHint()
    {
        if (!Owner || Menu.items.Count == 0) return;
        int cats = 0;
        foreach (var c in ShownCats()) if (c.Key != int.MinValue) cats++;
        Small(Body, L("사장님만 보여요 — 메뉴를 꾸욱 누르면 편집 · 삭제 · 꾸욱 누른 채 위아래로 끌면 그 분류 안에서 순서를 바꿔요",
                "Only you (owner) see this — press and hold an item to edit or delete · hold and drag up or down to reorder within its category",
                "オーナーにだけ表示されます — メニューを長押しで編集・削除・長押ししたまま上下にドラッグでカテゴリ内の順番を変更",
                "仅店主可见 — 长按菜品可编辑 · 删除 · 长按并上下拖动可在该分类内调整顺序",
                "Solo lo ves tú (dueño) — mantén pulsado un plato para editar o borrar · mantén y arrastra arriba o abajo para reordenar en su categoría")
            + (cats >= 2 ? L(" · 분류 이름 줄을 꾸욱 누른 채 끌면 분류 상자째 순서를 바꿔요",
                " · hold a category name and drag to move the whole category",
                "・カテゴリ名の行を長押ししたままドラッグでカテゴリごと順番を変更",
                " · 长按分类名称行并拖动可整体调整分类顺序",
                " · mantén el nombre de una categoría y arrastra para mover toda la categoría") : ""), S.sub);
    }

    // ── 사장님: 메뉴 줄 꾸욱 (12-06 대표님 「카테고리는 잘 이동이 되는데 여전히 각 카테고리에 있는 메뉴(ex. 아메리카노) 의 경우 꾸욱 눌러서 스와이프해서 옮길 수 있도록」).
    //    꾸욱 → 줄이 살짝 떠오름. 그대로 놓으면 예전처럼 「편집 · 삭제 · 취소」 · 끌면 그 줄이 옅어져 손가락을 따라가고 그 분류 상자 안에서 자리를 바꾼다
    //    (분류 상자 끌기와 같은 빈자리 · 위아래 끝 굴리기). 놓으면 그 순서로 저장 — POST order {items}. 다른 분류로는 옮기지 않는다 ──

    private void HoldItem(RectTransform row, R0926ShopPress press, int id)
    {
        press.Held = () => ItemLift(row, id, press);
        press.Dragging = e => ItemMove(e.position);
        press.Dropped = ItemDrop;
    }

    private void ItemLift(RectTransform row, int id, R0926ShopPress press)
    {
        if (sorting || settling || liftRow != null || Scroll == null || Body == null || Host == null || Host.ModalShowing) return;
        liftRow = row;
        liftId = id;
        itemMoved = false;
        sortCam = press.Cam;
        liftAt = sortPoint = press.Point;
        Scroll.StopMovement();
        row.localScale = new Vector3(1.02f, 1.02f, 1f);
    }

    private void ItemMove(Vector2 screen)
    {
        if (liftRow == null) return;
        sortPoint = screen;
        if (!itemMoved)
        {
            float slop = Mathf.Min(Screen.width, Screen.height) * S.itemDragSlop;
            if ((screen - liftAt).sqrMagnitude < slop * slop || !ItemDragStart()) return;
            itemMoved = true;
        }
        SortPlace();
        SortOrder();
    }

    private void ItemDrop()
    {
        var row = liftRow;
        if (row == null) return;
        if (itemMoved) { SortEnd(); return; }
        liftRow = null;
        row.localScale = Vector3.one;
        ItemMenu(liftId);
    }

    /// <summary>끌기 시작 — 그 자리엔 같은 높이 빈자리 · 줄은 레이아웃에서 빼 맨 위에 그린다 · 줄 사이 선은 끄는 동안 숨김</summary>
    private bool ItemDragStart()
    {
        var row = liftRow;
        var box = row != null ? row.parent as RectTransform : null;
        if (box == null || Body == null || Scroll == null || sorting || settling) return false;
        sorting = true;
        sortItem = true;
        sortBox = row;
        sortScrollY = Body.anchoredPosition.y;
        sortBefore.Clear();
        foreach (Transform c in box)
        {
            if (itemIds.TryGetValue((RectTransform)c, out int cid)) sortBefore.Add(cid);
            else if (c.name == "Line") c.gameObject.SetActive(false);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(Body);
        sortHolder = R0926ShopUI.Make("SortHolder", box);
        sortHolder.SetSiblingIndex(row.GetSiblingIndex());
        R0926ShopUI.Size(sortHolder, -1f, row.rect.height);
        var hb = R0926ShopUI.Box(sortHolder, S.chipLine, S.thumbRadius);
        var hc = hb.color; hc.a *= 0.35f; hb.color = hc;
        var vp = Scroll.viewport;
        sortGrab = MidY(row, vp) - FingerY(liftAt, vp);
        var le = row.GetComponent<LayoutElement>();
        if (le == null) le = row.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        var g = row.GetComponent<CanvasGroup>();
        if (g == null) g = row.gameObject.AddComponent<CanvasGroup>();
        g.alpha = S.sortAlpha;
        row.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Body);
        Run(SortEdge());
        return true;
    }

    /// <summary>그 분류 상자 안 메뉴 줄 (끄는 줄은 빼고 · 빈자리는 넣지 않는다) — 형제 순서대로</summary>
    private List<RectTransform> OtherRows()
    {
        var l = new List<RectTransform>();
        if (sortHolder == null) return l;
        foreach (Transform c in sortHolder.parent)
        {
            var rt = (RectTransform)c;
            if (rt != sortBox && itemIds.ContainsKey(rt)) l.Add(rt);
        }
        return l;
    }

    /// <summary>빈자리를 끄는 줄보다 위에 있는 줄 수만큼 아래로 (줄 높이가 같아 줄 가운데로 잰다)</summary>
    private void ItemOrder()
    {
        if (sortBox == null || sortHolder == null) return;
        var others = OtherRows();
        if (others.Count == 0) return;
        var vp = Scroll.viewport;
        float y = MidY(sortBox, vp);
        int above = 0;
        foreach (var o in others) if (MidY(o, vp) > y) above++;
        int cur = sortHolder.GetSiblingIndex();
        int to = above < others.Count ? others[above].GetSiblingIndex() : others[others.Count - 1].GetSiblingIndex() + 1;
        if (to > cur) to--;
        if (to == cur) return;
        sortHolder.SetSiblingIndex(to);
        LayoutRebuilder.ForceRebuildLayoutImmediate(Body);
    }

    /// <summary>끄는 줄이 갈 수 있는 높이 — 그 상자의 맨 위 줄 ~ 맨 아래 줄 (상자 밖으로 안 나감)</summary>
    private void ItemRange(RectTransform vp, out float lo, out float hi)
    {
        lo = hi = MidY(sortHolder, vp);
        foreach (var o in OtherRows())
        {
            float y = MidY(o, vp);
            lo = Mathf.Min(lo, y);
            hi = Mathf.Max(hi, y);
        }
    }

    /// <summary>놓았다 — 그 순서를 메뉴판에 넣고 다시 그린 뒤 저장 (그대로면 저장 안 함)</summary>
    private void ItemSettled(RectTransform row, RectTransform holder)
    {
        var order = new List<KeyValuePair<int, int>>();
        foreach (Transform c in holder.parent)
        {
            var rt = (RectTransform)c;
            if (rt == holder) order.Add(new KeyValuePair<int, int>(liftId, rt.GetSiblingIndex()));
            else if (rt != row && itemIds.TryGetValue(rt, out int id)) order.Add(new KeyValuePair<int, int>(id, rt.GetSiblingIndex()));
        }
        order.Sort((a, b) => a.Value.CompareTo(b.Value));
        var ids = new List<int>();
        foreach (var kv in order) ids.Add(kv.Key);
        bool moved = ids.Count != sortBefore.Count;
        for (int i = 0; !moved && i < ids.Count; i++) if (ids[i] != sortBefore[i]) moved = true;
        float keep = Body != null ? Body.anchoredPosition.y : 0f;
        sortBox = sortHolder = liftRow = null;
        sortItem = false;
        if (moved) PutItemOrder(ids);
        Rebuild();
        if (Body != null && Scroll != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(Body);
            float max = Mathf.Max(0f, Body.rect.height - Scroll.viewport.rect.height);
            Body.anchoredPosition = new Vector2(Body.anchoredPosition.x, Mathf.Clamp(keep, 0f, max));   // 보던 자리 그대로
        }
        if (moved) SaveItemOrder();
    }

    /// <summary>그 분류 메뉴의 새 순서를 전체 메뉴에 — 그 메뉴들이 있던 자리에 새 순서로 (다른 분류 메뉴는 제자리)</summary>
    private void PutItemOrder(List<int> ids)
    {
        var byId = new Dictionary<int, R0926ShopItem>();
        var slots = new List<int>();
        for (int i = 0; i < Menu.items.Count; i++)
        {
            byId[Menu.items[i].id] = Menu.items[i];
            if (ids.Contains(Menu.items[i].id)) slots.Add(i);
        }
        for (int i = 0; i < slots.Count && i < ids.Count; i++) Menu.items[slots[i]] = byId[ids[i]];
    }

    /// <summary>보이는 메뉴 전부를 지금 순서로 — 서버는 보낸 메뉴만 그 순서로 바꾸고 숨긴 메뉴는 제자리에 둔다</summary>
    private void SaveItemOrder()
    {
        var body = new JSONObject();
        body["shop"] = ShopId;
        var arr = new JSONArray();
        foreach (var it in Menu.items) arr.Add(it.id);
        body["items"] = arr;
        Post("/api/shop/me/menu/order", body, (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j)) R0926ShopApi.Info(L("메뉴 순서를 바꿨어요", "Menu order updated", "メニューの順番を変更しました", "已调整菜品顺序", "Orden del menú actualizado"));
            else R0926ShopApi.Warn(code, j);
            Reload();
        });
    }

    private void ItemMenu(int id)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null || Closed || sorting || Host.ModalShowing) return;
        Host.OpenSheet(m =>
        {
            R0926ShopUI.Space(m.Content, S.rowGap * 0.5f);
            R0926ShopUI.Label(m.Content, it.name, S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            Small(m.Content, L("사장님만 보는 창이에요", "Only the owner sees this", "オーナーだけが見る画面です", "仅店主可见", "Solo el dueño ve esto"));
            R0926ShopUI.Space(m.Content, S.gap * 0.5f);
            var row = R0926ShopUI.Make("Buttons", m.Content);
            R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter).childForceExpandWidth = true;
            R0926ShopUI.Cta(row, L("편집", "Edit", "編集", "编辑", "Editar"), S.pink, Color.white, () => Host.CloseModal(m, () => EditItem(id))).name = "Edit";
            R0926ShopUI.Ghost(row, L("삭제", "Delete", "削除", "删除", "Borrar"), S.no, () => Host.CloseModal(m, () => AskDelete(id)), S.ctaH).name = "Delete";
            R0926ShopUI.Ghost(row, L("취소", "Cancel", "キャンセル", "取消", "Cancelar"), S.sub, () => Host.CloseModal(m, null), S.ctaH).name = "Cancel";
        });
    }

    /// <summary>편집 — 사장님 웹의 그 메뉴 칸 (앱 로그인을 이어 간다). 돌아오면 메뉴판을 새로</summary>
    private void EditItem(int id)
    {
        if (!webHooked) { R0926Web.Returned += OnWebBack; webHooked = true; }   // 아이폰 — 시트가 닫혔다 (안드로이드는 앱이 앞으로 오면 Focus 가 새로 묻는다)
        R0926ShopWindow.OwnerWeb("/shop/menu/" + id + "?shop=" + UnityWebRequest.EscapeURL(ShopId));
    }

    private void OnWebBack(string _)
    {
        R0926Web.Returned -= OnWebBack;
        webHooked = false;
        Reload();
    }

    private void AskDelete(int id)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null || Closed) return;
        Host.Ask(string.Format(L("「{0}」 메뉴를 지울까요?", "Delete \"{0}\"?", "「{0}」を削除しますか？", "要删除「{0}」吗？", "¿Borrar «{0}»?"), it.name),
            L("지우면 손님 메뉴판에서 바로 빠져요", "It'll be removed from the customer menu right away", "削除するとお客様のメニューからすぐに消えます", "删除后将立即从顾客菜单中移除", "Se quitará al instante del menú de clientes"),
            L("지우기", "Delete", "削除", "删除", "Borrar"), () => DeleteItem(id), danger: true);
    }

    private void DeleteItem(int id)
    {
        if (Host == null || Closed) return;
        var body = new JSONObject();
        body["shop"] = ShopId;
        Host.Busy(L("지우는 중…", "Deleting…", "削除中…", "正在删除…", "Borrando…"));
        Host.StartCoroutine(R0926ShopApi.Delete("/api/shop/me/menu/" + id + "?shop=" + UnityWebRequest.EscapeURL(ShopId), body, (code, j) =>
        {
            if (Host != null) Host.Unbusy();
            if (Closed || Host == null) return;
            if (R0926ShopApi.Ok(code, j)) { Gone(id, R0926ShopApi.Str(j["message"])); return; }
            string e = R0926ShopApi.Error(j);
            if (code == 409 && (e == "ordered" || e == "coupon"))   // 주문 · 쿠폰 기록이 있는 메뉴는 지우지 않는다 — 숨기기로
            {
                Host.Ask(e == "ordered"
                        ? L("주문된 적이 있는 메뉴라 지울 수 없어요", "This item has been ordered before, so it can't be deleted", "注文されたことがあるメニューのため削除できません", "该菜品有订单记录，无法删除", "Este plato ya se ha pedido, no se puede borrar")
                        : L("단골 혜택 쿠폰에 쓰는 메뉴라 지울 수 없어요", "This item is used in a regular coupon, so it can't be deleted", "常連特典クーポンで使われているメニューのため削除できません", "该菜品用于常客优惠券，无法删除", "Este plato se usa en un cupón habitual, no se puede borrar"),
                    L("대신 숨기면 손님 메뉴판에서 안 보여요 — 사장님 웹에서 다시 보이게 할 수 있어요", "Hide it instead to remove it from the customer menu — you can show it again on the owner web", "代わりに非表示にするとお客様のメニューに表示されません — オーナー用ウェブで再表示できます", "改为隐藏后顾客菜单中将不显示 — 可在店主网页中重新显示", "Ocúltalo y no se verá en el menú de clientes — puedes volver a mostrarlo en la web del dueño"),
                    L("숨기기", "Hide", "非表示", "隐藏", "Ocultar"), () => HideItem(id));
                return;
            }
            R0926ShopApi.Warn(code, j);
        }));
    }

    private void HideItem(int id)
    {
        if (Host == null || Closed) return;
        var body = new JSONObject();
        body["shop"] = ShopId;
        body["state"] = "hidden";
        Host.Busy(L("숨기는 중…", "Hiding…", "非表示にしています…", "正在隐藏…", "Ocultando…"));
        Post("/api/shop/me/menu/" + id + "/state", body, (code, j) =>
        {
            if (Host != null) Host.Unbusy();
            if (Closed) return;
            if (R0926ShopApi.Ok(code, j)) Gone(id, R0926ShopApi.Str(j["message"]));
            else R0926ShopApi.Warn(code, j);
        }, true);
    }

    /// <summary>지웠다 · 숨겼다 — 메뉴판에서 바로 빼고, 판 번호가 바뀌었으니 서버에 다시 묻는다</summary>
    private void Gone(int id, string msg)
    {
        R0926ShopApi.Info(string.IsNullOrEmpty(msg) ? L("지웠어요", "Deleted", "削除しました", "已删除", "Borrado") : msg);
        if (Menu != null) Menu.items.RemoveAll(x => x.id == id);
        Rebuild();
        Reload();
    }

    // ── 사장님: 분류 상자를 끌어 순서 — 메뉴는 분류를 따라간다 (12-05 대표님 「'메뉴카테고리' 에 있어서는 꾸욱 누른 채로
    //    스와이프하면 위아래 보이는 바의 목록을 메뉴랑 같이 다 바꿀 수 있도록」 · 12-05 저녁 「해당 카테고리를 선택했을 때 해당 메뉴 포함해서 모두 살짝 반투명
    //    발생하면서 전체를 끌어서 이동하는 느낌으로」). 이름 줄을 꾸욱 누르면 그 상자(이름 + 메뉴)가 통째로 살짝 옅어져 손가락을 따라가고,
    //    그 자리엔 같은 높이의 빈자리 · 지나가는 상자는 자리를 비켜 준다 · 놓으면 빈자리로 미끄러져 들어가고 서버에 저장.
    //    위아래 끝에 손가락을 대고 있으면 몸통이 따라 굴러간다. 「그 밖의 메뉴」(분류 없는 메뉴)는 늘 맨 아래.
    //    (예전: 메뉴 칸을 접고 이름만 끌었다 — 꾸욱 눌렀을 때 무엇이 움직이는지 알기 어려웠다)

    private void HoldHead(CatRow r)
    {
        var hold = r.head.gameObject.AddComponent<R0926ShopPress>();
        int key = r.cat;
        hold.Held = () => SortStart(key, hold);
        hold.Dragging = e => SortMove(e.position);
        hold.Dropped = SortEnd;
    }

    private static float MidY(RectTransform rt, RectTransform space) => space.InverseTransformPoint(rt.TransformPoint(rt.rect.center)).y;

    private float FingerY(Vector2 screen, RectTransform space)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(space, screen, sortCam, out var l);
        return l.y;
    }

    private void SortStart(int key, R0926ShopPress hold)
    {
        if (sorting || settling || liftRow != null || Scroll == null || Body == null || Host == null || Host.ModalShowing) return;
        int at = catRows.FindIndex(r => r.cat == key);
        if (at < 0) return;
        sorting = true;
        sortItem = false;
        sortKey = key;
        sortBox = catRows[at].card;
        sortCam = hold.Cam;
        sortPoint = hold.Point;
        sortScrollY = Body.anchoredPosition.y;
        sortBefore.Clear();
        foreach (var r in catRows) if (r.cat != int.MinValue) sortBefore.Add(r.cat);
        Scroll.StopMovement();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Body);

        // 빈자리 — 상자와 같은 높이 · 옅은 바탕 (놓을 곳)
        sortHolder = R0926ShopUI.Make("SortHolder", Body);
        sortHolder.SetSiblingIndex(sortBox.GetSiblingIndex());
        R0926ShopUI.Size(sortHolder, -1f, sortBox.rect.height);
        var hb = R0926ShopUI.Box(sortHolder, S.chipLine, S.cardRadius);
        var hc = hb.color; hc.a *= 0.35f; hb.color = hc;
        var vp = Scroll.viewport;
        sortGrab = MidY(sortBox, vp) - FingerY(sortPoint, vp);
        // 잡은 상자 — 레이아웃에서 빼고 맨 위에 그린다 · 살짝 옅게 · 살짝 크게
        var le = sortBox.GetComponent<LayoutElement>();
        if (le == null) le = sortBox.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        var g = sortBox.GetComponent<CanvasGroup>();
        if (g == null) g = sortBox.gameObject.AddComponent<CanvasGroup>();
        g.alpha = S.sortAlpha;
        sortBox.localScale = new Vector3(1.02f, 1.02f, 1f);
        sortBox.SetAsLastSibling();
        LayoutRebuilder.ForceRebuildLayoutImmediate(Body);
        SortPlace();
        Run(SortEdge());
    }

    private void SortMove(Vector2 screen)
    {
        if (!sorting || sortBox == null) return;
        sortPoint = screen;
        SortPlace();
        SortOrder();
    }

    /// <summary>잡은 상자를 손가락 자리로 — 잡은 곳이 손가락 밑에 그대로</summary>
    private void SortPlace()
    {
        if (sortBox == null || Scroll == null) return;
        var vp = Scroll.viewport;
        float y = FingerY(sortPoint, vp) + sortGrab;
        if (sortItem && sortHolder != null) { ItemRange(vp, out float lo, out float hi); y = Mathf.Clamp(y, lo, hi); }
        float dy = vp.TransformPoint(new Vector3(0f, y, 0f)).y - vp.TransformPoint(new Vector3(0f, MidY(sortBox, vp), 0f)).y;
        sortBox.position += new Vector3(0f, dy, 0f);
    }

    /// <summary>빈자리를 손가락보다 위에 있는 상자 수만큼 아래로 — 상자들은 한 덩어리로 붙어 있다 (큰 상자를 끌어도 들썩이지 않게 손가락으로 잰다)</summary>
    private void SortOrder()
    {
        if (sortItem) { ItemOrder(); return; }
        if (sortBox == null || sortHolder == null) return;
        var vp = Scroll.viewport;
        float y = FingerY(sortPoint, vp);
        int above = 0, first = sortHolder.GetSiblingIndex();
        foreach (var r in catRows)
        {
            if (r.cat == int.MinValue || r.card == sortBox) continue;
            if (MidY(r.card, vp) > y) above++;
            first = Mathf.Min(first, r.card.GetSiblingIndex());
        }
        if (sortHolder.GetSiblingIndex() == first + above) return;
        sortHolder.SetSiblingIndex(first + above);
        LayoutRebuilder.ForceRebuildLayoutImmediate(Body);
    }

    /// <summary>손가락이 위아래 끝에 있으면 몸통을 굴린다</summary>
    private IEnumerator SortEdge()
    {
        while (sorting && sortBox != null && Scroll != null && Body != null)
        {
            var vp = Scroll.viewport;
            float f = FingerY(sortPoint, vp), zone = S.ctaH, v = 0f;
            if (f > vp.rect.yMax - zone) v = (f - (vp.rect.yMax - zone)) / zone;
            else if (f < vp.rect.yMin + zone) v = -((vp.rect.yMin + zone) - f) / zone;
            if (v != 0f)
            {
                float max = Mathf.Max(0f, Body.rect.height - vp.rect.height);
                float y = Mathf.Clamp(Body.anchoredPosition.y - Mathf.Clamp(v, -1f, 1f) * 1600f * Time.unscaledDeltaTime, 0f, max);
                if (!Mathf.Approximately(y, Body.anchoredPosition.y))
                {
                    Body.anchoredPosition = new Vector2(Body.anchoredPosition.x, y);
                    SortPlace();
                    SortOrder();
                }
            }
            yield return null;
        }
    }

    private void SortEnd()
    {
        if (!sorting) return;
        sorting = false;
        if (sortBox == null || sortHolder == null || Menu == null) { Rebuild(); return; }
        settling = true;
        Run(SortSettle());
    }

    // 놓았다 — 상자가 빈자리로 미끄러져 들어가며 진해진 뒤 그 순서로 다시 그린다
    private IEnumerator SortSettle()
    {
        var box = sortBox;
        var holder = sortHolder;
        var g = box != null ? box.GetComponent<CanvasGroup>() : null;
        Vector3 from = box != null ? box.position : Vector3.zero;
        float a0 = g != null ? g.alpha : 1f;
        for (float t = 0f; t < 1f && box != null && holder != null;)
        {
            t += Time.unscaledDeltaTime / 0.16f;
            float k = R0926ShopUI.EaseOut(t);
            Vector3 to = holder.TransformPoint(holder.rect.center) - box.TransformVector(box.rect.center);
            box.position = Vector3.Lerp(from, new Vector3(from.x, to.y, from.z), k);
            box.localScale = Vector3.Lerp(new Vector3(1.02f, 1.02f, 1f), Vector3.one, k);
            if (g != null) g.alpha = Mathf.Lerp(a0, 1f, k);
            yield return null;
        }
        settling = false;
        if (box == null || holder == null || Menu == null) { sortBox = sortHolder = liftRow = null; sortItem = false; Rebuild(); yield break; }
        if (sortItem) { ItemSettled(box, holder); yield break; }
        var order = new List<KeyValuePair<int, int>>();
        foreach (var r in catRows)
            if (r.cat != int.MinValue) order.Add(new KeyValuePair<int, int>(r.cat, (r.card == box ? holder : r.card).GetSiblingIndex()));
        order.Sort((a, b) => a.Value.CompareTo(b.Value));
        var shown = new List<int>();
        foreach (var kv in order) shown.Add(kv.Key);
        bool moved = false;
        for (int i = 0; i < shown.Count; i++) if (i >= sortBefore.Count || shown[i] != sortBefore[i]) moved = true;
        sortBox = sortHolder = null;

        if (moved) PutCatOrder(shown);
        Rebuild();
        if (moved)
        {
            foreach (var r in catRows) if (r.cat == sortKey) { ScrollTo(r.card, S.rowGap); break; }   // 옮긴 분류로 굴러간다
            SaveCatOrder();
        }
        else if (Body != null && Scroll != null)
        {
            float max = Mathf.Max(0f, Body.rect.height - Scroll.viewport.rect.height);
            Body.anchoredPosition = new Vector2(Body.anchoredPosition.x, Mathf.Clamp(sortScrollY, 0f, max));   // 그대로 놓았다 — 보던 자리
        }
    }

    /// <summary>보이는 분류의 새 순서를 전체 분류에 — 메뉴가 없어 안 보이는 분류는 제자리</summary>
    private void PutCatOrder(List<int> shown)
    {
        var full = new List<KeyValuePair<int, string>>(Menu.cats);
        var byKey = new Dictionary<int, KeyValuePair<int, string>>();
        foreach (var c in full) byKey[c.Key] = c;
        var slots = new List<int>();
        for (int i = 0; i < full.Count; i++) if (shown.Contains(full[i].Key)) slots.Add(i);
        for (int i = 0; i < slots.Count && i < shown.Count; i++) full[slots[i]] = byKey[shown[i]];
        Menu.cats.Clear();
        Menu.cats.AddRange(full);
    }

    private void SaveCatOrder()
    {
        var body = new JSONObject();
        body["shop"] = ShopId;
        var arr = new JSONArray();
        foreach (var c in Menu.cats) arr.Add(c.Key);
        body["cats"] = arr;
        Post("/api/shop/me/menu/order", body, (code, j) =>
        {
            if (R0926ShopApi.Ok(code, j)) R0926ShopApi.Info(L("분류 순서를 바꿨어요", "Category order updated", "カテゴリの順番を変更しました", "已调整分类顺序", "Orden de categorías actualizado"));
            else R0926ShopApi.Warn(code, j);
            Reload();   // 판 번호가 바뀌었다 (못 했으면 서버 순서로 되돌아간다)
        });
    }

    // ── 아래 장바구니 띠 ─────────────────────────────────

    private void BuildCartBand()
    {
        if (!R0926ShopCart.For(ShopId)) return;
        var line = R0926ShopUI.Make("CartRow", Bottom);
        R0926ShopUI.Row(line, S.rowGap, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Size(line, -1f, S.ctaH);
        var band = R0926ShopUI.Make("CartBand", line);
        R0926ShopUI.Box(band, S.pink, S.ctaRadius, true);
        R0926ShopUI.Row(band, S.gap, S.cardPad, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Size(band, -1f, S.ctaH);
        R0926ShopUI.Flex(band);
        var l = R0926ShopUI.Label(band, string.Format(L("담은 것 {0} · {1}", "Cart {0} · {1}", "カート {0}・{1}", "已选 {0} · {1}", "Carrito {0} · {1}"), R0926ShopCart.Count, R0926ShopApi.Won(R0926ShopCart.Total)), S.bodySize, Color.white, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        R0926ShopUI.Flex(l);
        R0926ShopUI.Label(band, L("주문하기 ›", "Order ›", "注文する ›", "去下单 ›", "Pedir ›"), S.ctaSize, Color.white, TextAnchor.MiddleRight, false, FontStyle.Bold);
        R0926ShopUI.Tap(band, OpenCart);
        // 「주문하기」 오른쪽 「취소」 — 담은 메뉴를 모두 뺀다 (한 번 묻는다 · 12-05 저녁 대표님 「'주문하기' 우측에 '취소' 버튼도 하나 만들어주고」)
        // 12-08 대표님 「취소버튼 조금 커도 좋을 것 같아」 — 글자를 「주문하기」만큼 · 폭은 cartCancelW 이상
        var cancel = R0926ShopUI.Ghost(line, L("취소", "Cancel", "キャンセル", "取消", "Cancelar"), S.sub, AskEmpty, S.ctaH);
        cancel.name = "Cancel";
        var ct = cancel.GetComponentInChildren<Text>();
        if (ct != null) ct.fontSize = S.cartCancelSize;
        float w = Mathf.Max(S.cartCancelW, (ct != null ? ct.preferredWidth : S.cartCancelSize * 2f) + S.cardPad * 2f);
        R0926ShopUI.Size(cancel, w, S.ctaH, 0f);
    }

    private void AskEmpty()
    {
        if (Host == null || Closed || !R0926ShopCart.For(ShopId)) return;
        Host.Ask(L("담은 메뉴를 모두 뺄까요?", "Remove everything from your cart?", "カートのメニューをすべて削除しますか？", "要清空购物车吗？", "¿Quitar todo del carrito?"), null,
            L("모두 빼기", "Remove all", "すべて削除", "全部移除", "Quitar todo"), () => R0926ShopCart.Clear(), KeepText);
    }

    public void OpenCart()
    {
        if (Host == null || !R0926ShopCart.For(ShopId)) return;
        var have = Host.Find<R0926ShopCartPage>();
        if (have != null) { Host.PopTo(p => p == have); return; }
        Host.Push(new R0926ShopCartPage(this));
    }
}

// B5 장바구니(주문)는 R0926ShopOrderPages.cs 의 R0926ShopCartPage — 12-08 받는 방법 · 주문 확인 화면을 장바구니 한 화면으로 합쳤다

/// <summary>옵션 칩처럼 폭이 제각각인 것을 줄을 바꿔 가며 놓는다 (왼쪽부터 · 넘치면 다음 줄)</summary>
public class R0926ShopFlow : LayoutGroup
{
    public float spacing = 18f;

    private float Width => rectTransform.rect.width - padding.horizontal;

    public override void CalculateLayoutInputHorizontal()
    {
        base.CalculateLayoutInputHorizontal();
        SetLayoutInputForAxis(padding.horizontal, padding.horizontal, 1f, 0);
    }

    public override void CalculateLayoutInputVertical()
    {
        float h = Place(-1);
        SetLayoutInputForAxis(h, h, 0f, 1);
    }

    public override void SetLayoutHorizontal() => Place(0);
    public override void SetLayoutVertical() => Place(1);

    /// <param name="axis">0 = 가로 자리 · 1 = 세로 자리 · -1 = 높이만 잰다</param>
    private float Place(int axis)
    {
        float w = Width, x = 0f, y = padding.top, lineH = 0f;
        foreach (var child in rectChildren)
        {
            float cw = Mathf.Min(LayoutUtility.GetPreferredWidth(child), Mathf.Max(1f, w));
            float ch = LayoutUtility.GetPreferredHeight(child);
            if (x > 0f && x + cw > w) { x = 0f; y += lineH + spacing; lineH = 0f; }
            if (axis == 0) SetChildAlongAxis(child, 0, padding.left + x, cw);
            else if (axis == 1) SetChildAlongAxis(child, 1, y, ch);
            x += cw + spacing;
            lineH = Mathf.Max(lineH, ch);
        }
        return y + lineH + padding.bottom;
    }
}
