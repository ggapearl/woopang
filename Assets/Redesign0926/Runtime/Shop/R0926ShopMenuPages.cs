using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

// 메뉴판 · 메뉴 상세 · 장바구니 — 흐름 documents/woopang_next_flow.html B3 · B4 · B5 (테이블 QR 은 C1).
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

    /// <param name="tableToken">테이블 QR 로 들어왔으면 그 토큰 (없으면 3시간 안에 찍은 그 가게 테이블)</param>
    public R0926ShopMenuPage(string shopId, string shopName, string tableToken = null)
    {
        ShopId = shopId;
        fallbackName = shopName;
        this.tableToken = tableToken;
    }

    public override string Title => (Menu != null && !string.IsNullOrEmpty(Menu.shopName) ? Menu.shopName : fallbackName) + " 메뉴";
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
        sorting = settling = false;
        sortBox = sortHolder = null;
        if (!asked) { asked = true; Load(); }

        if (Menu == null)
        {
            if (failed) Note(Body, failMessage, "다시 불러오기", () => { failed = false; asked = true; Load(); Rebuild(); });
            else Note(Body, "메뉴를 불러오는 중이에요");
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
            failMessage = code == 0 ? R0926ShopApi.OfflineText : (!string.IsNullOrEmpty(msg) ? msg : "메뉴를 불러오지 못했어요");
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
        if (gone.Count > 0) R0926ShopApi.Info(string.Join(", ", gone) + " — 메뉴판에서 빠져 장바구니에서 뺐어요");
    }

    // ── 위 띠 ───────────────────────────────────────────

    private void BuildBands()
    {
        if (Menu.HasTable)
            TopBand((string.IsNullOrEmpty(Menu.tableLabel) ? "테이블" : Menu.tableLabel) + " · 자리로 가져다 드려요", S.gold, S.goldInk);
        string warn = null;
        if (Menu.offline) warn = R0926ShopApi.OfflineText + " — 전에 받아 둔 메뉴예요";
        else if (Menu.state == "gone") warn = "지금은 주문을 받지 않는 가게예요";
        else if (Menu.state == "paused") warn = "가게가 잠깐 주문을 멈췄어요 — 조금 뒤 다시 시도해 주세요";
        else if (Menu.state == "closed" && Menu.gateOrder && Menu.orderOpen)
            warn = Menu.HasTable ? "지금은 주문을 받지 않아요" : "지금은 영업 시간이 아니에요 — 예약 주문만 돼요";
        else if (Menu.gateOrder && !Menu.orderOpen) warn = "지금은 주문을 받지 않는 가게예요 — 메뉴만 볼 수 있어요";
        if (warn != null) TopBand(warn, S.yellowBox, S.yellowInk);

        var info = new List<string>();
        if (Menu.prepMin > 0) info.Add("준비 약 " + Menu.prepMin + "분");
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
        var urls = new List<string>();
        foreach (var p in photos) urls.Add(p.url);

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
            int k = i, id = photos[i].item;
            var cell = R0926ShopUI.Make("Photo" + i, content);
            cell.anchorMin = new Vector2((float)i / n, 0f);
            cell.anchorMax = new Vector2((float)(i + 1) / n, 1f);
            cell.offsetMin = cell.offsetMax = Vector2.zero;
            var raw = cell.gameObject.AddComponent<RawImage>();
            raw.enabled = false;
            raw.raycastTarget = false;
            Photo(raw, photos[i].url);
            if (!string.IsNullOrEmpty(photos[i].caption)) Tag(cell, photos[i].caption, new Vector2(0f, 0f));
            if (id >= 0) R0926ShopUI.Tap(cell, () => OpenItem(id));
            else R0926ShopUI.Tap(cell, () => Host?.Push(new R0926ShopPhotoPage(Title, urls, k)));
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
        if (!string.IsNullOrEmpty(Menu.hours)) lines.Add("영업 시간  " + Menu.hours);
        if (place != null && !string.IsNullOrEmpty(place.addr)) lines.Add("주소  " + place.addr);
        string more = place != null ? StoreManager.Overview(place).Replace("\n\n", "\n").Trim() : "";
        if (lines.Count == 0 && string.IsNullOrEmpty(tel) && string.IsNullOrEmpty(more)) return;

        R0926ShopUI.Divider(Body);
        var box = R0926ShopUI.Make("StoreInfo", Body);
        R0926ShopUI.Column(box, S.rowGap * 0.6f, 0f, S.rowGap * 0.5f, 0f);
        R0926ShopUI.Label(box, "가게 정보", S.subSize, S.sub, TextAnchor.UpperLeft, true, FontStyle.Bold);
        foreach (var l in lines) Small(box, l);
        if (!string.IsNullOrEmpty(tel))
        {
            var call = Small(box, "전화  " + tel + "  ›", S.violet);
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
        if (loose) list.Add(new KeyValuePair<int, string>(int.MinValue, "그 밖의 메뉴"));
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
        if (Menu.items.Count == 0) { Note(Body, "아직 올린 메뉴가 없어요"); return; }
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

    // 메뉴 한 줄 — 왼쪽 큰 사진(누르면 크게) · 이름 · 설명 · 값 · 오른쪽 「담기」 (12-05 저녁 대표님 「메뉴 버튼 우측에 '담기' 버튼이 있으면 돼 … 해당 페이지로 이동할 필요 없어 ·
    // 사진의 경우 현재 우측에 있는데 왼쪽에 … 위아래 여유두지말고 목록에 있어서 큼직하게」). 줄을 누르면 예전처럼 메뉴 상세.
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
        var price = R0926ShopUI.Make("Price", col);
        R0926ShopUI.Row(price, S.rowGap, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Label(price, R0926ShopApi.Comma(it.price), S.priceSize, it.Soldout ? S.mute : S.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        if (it.Soldout) R0926ShopUI.Label(price, "오늘 품절", S.smallSize, S.no, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        int id = it.id;
        if (canAdd && !it.Soldout)
        {
            Button add = null;
            add = R0926ShopUI.Pill(row, "담기", S.pink, Color.white, S.addH, S.addPad, S.subSize, () => QuickAdd(id, add));
            add.name = "Add";
            var label = add.GetComponentInChildren<Text>();
            float w = label != null ? Mathf.Max(Wide(label, "담기"), Wide(label, Added)) + S.addPad * 2f : -1f;
            if (w > 0f) { var le = R0926ShopUI.Size(add, w, S.addH); le.minWidth = w; }   // 「담았어요」로 바뀌어도 줄이 흔들리지 않게
        }
        if (it.Soldout) row.gameObject.AddComponent<CanvasGroup>().alpha = 0.5f;
        R0926ShopUI.Tap(row, () => OpenItem(id));
        if (big != null) R0926ShopUI.Tap(thumb, () => ShowPhoto(id));
        if (Owner)
        {
            row.gameObject.AddComponent<R0926ShopPress>().Held = () => ItemMenu(id);
            if (big != null) thumb.gameObject.AddComponent<R0926ShopPress>().Held = () => ItemMenu(id);   // 사진 위를 꾸욱 눌러도
        }
    }

    private const string Added = "담았어요";

    private static float Wide(Text t, string s)
    {
        string was = t.text;
        t.text = s;
        float w = t.preferredWidth;
        t.text = was;
        return w;
    }

    /// <summary>크게 볼 사진 — 메뉴 상세 첫 장(원본) · 없으면 줄 사진</summary>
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
        string url = BigPhoto(it);
        if (url != null) Host.ShowPhoto(url, Textures, it.name);
    }

    // ── 「담기」 — 그 자리에서 장바구니에 하나 (메뉴 상세로 가지 않는다). 꼭 골라야 하는 옵션이 있는 메뉴만 상세에서 고르고 담는다 ──

    private void QuickAdd(int id, Button btn)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null || Closed || sorting || it.Soldout) return;
        string block = Block;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        foreach (var g in it.groups)
            if (g.Required) { OpenItem(id); return; }
        if (R0926ShopCart.IsOther(ShopId))
        {
            Host.Ask("장바구니에 " + (string.IsNullOrEmpty(R0926ShopCart.ShopName) ? "다른 가게" : R0926ShopCart.ShopName) + " 메뉴가 있어요. 비우고 담을까요?",
                "한 번에 한 가게만 주문할 수 있어요", "비우고 담기", () => { R0926ShopCart.Clear(); AddOne(it, btn); }, "그대로 두기");
            return;
        }
        AddOne(it, btn);
    }

    private void AddOne(R0926ShopItem it, Button btn)
    {
        R0926ShopCart.Add(ShopId, Menu != null ? Menu.shopName : "", new R0926ShopLine
        {
            id = it.id,
            name = it.name,
            photo = it.thumb,
            basePrice = it.price,
            unit = it.price,
            qty = 1,
        });
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        if (btn != null) Run(AddedPop(btn));   // 아래 「담은 것」 띠는 곧바로 바뀐다 (OnCart)
    }

    private IEnumerator AddedPop(Button btn)
    {
        var rt = (RectTransform)btn.transform;
        var t = btn.GetComponentInChildren<Text>();
        if (t != null) t.text = Added;
        for (float a = 0f; a < 1f && rt != null;)
        {
            a += Time.unscaledDeltaTime / 0.24f;
            float k = 1f + 0.08f * Mathf.Sin(Mathf.Clamp01(a) * Mathf.PI);
            rt.localScale = new Vector3(k, k, 1f);
            yield return null;
        }
        if (rt != null) rt.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(0.9f);
        if (t != null) t.text = "담기";
    }

    private void OpenItem(int id)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null) return;
        Host.Push(new R0926ShopItemPage(this, it));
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
        Small(Body, "사장님만 보여요 — 메뉴를 꾸욱 누르면 편집 · 삭제" + (cats >= 2 ? " · 분류 이름 줄을 꾸욱 누른 채 위아래로 끌면 분류 상자째 순서를 바꿔요" : ""), S.sub);
    }

    private void ItemMenu(int id)
    {
        var it = Menu != null ? Menu.Item(id) : null;
        if (it == null || Host == null || Closed || sorting || Host.ModalShowing) return;
        Host.OpenSheet(m =>
        {
            R0926ShopUI.Space(m.Content, S.rowGap * 0.5f);
            R0926ShopUI.Label(m.Content, it.name, S.headSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
            Small(m.Content, "사장님만 보는 창이에요");
            R0926ShopUI.Space(m.Content, S.gap * 0.5f);
            var row = R0926ShopUI.Make("Buttons", m.Content);
            R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter).childForceExpandWidth = true;
            R0926ShopUI.Cta(row, "편집", S.pink, Color.white, () => Host.CloseModal(m, () => EditItem(id))).name = "Edit";
            R0926ShopUI.Ghost(row, "삭제", S.no, () => Host.CloseModal(m, () => AskDelete(id)), S.ctaH).name = "Delete";
            R0926ShopUI.Ghost(row, "취소", S.sub, () => Host.CloseModal(m, null), S.ctaH).name = "Cancel";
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
        Host.Ask("「" + it.name + "」 메뉴를 지울까요?", "지우면 손님 메뉴판에서 바로 빠져요", "지우기", () => DeleteItem(id), danger: true);
    }

    private void DeleteItem(int id)
    {
        if (Host == null || Closed) return;
        var body = new JSONObject();
        body["shop"] = ShopId;
        Host.Busy("지우는 중…");
        Host.StartCoroutine(R0926ShopApi.Delete("/api/shop/me/menu/" + id + "?shop=" + UnityWebRequest.EscapeURL(ShopId), body, (code, j) =>
        {
            if (Host != null) Host.Unbusy();
            if (Closed || Host == null) return;
            if (R0926ShopApi.Ok(code, j)) { Gone(id, R0926ShopApi.Str(j["message"])); return; }
            string e = R0926ShopApi.Error(j);
            if (code == 409 && (e == "ordered" || e == "coupon"))   // 주문 · 쿠폰 기록이 있는 메뉴는 지우지 않는다 — 숨기기로
            {
                Host.Ask(e == "ordered" ? "주문된 적이 있는 메뉴라 지울 수 없어요" : "단골 혜택 쿠폰에 쓰는 메뉴라 지울 수 없어요",
                    "대신 숨기면 손님 메뉴판에서 안 보여요 — 사장님 웹에서 다시 보이게 할 수 있어요", "숨기기", () => HideItem(id));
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
        Host.Busy("숨기는 중…");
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
        R0926ShopApi.Info(string.IsNullOrEmpty(msg) ? "지웠어요" : msg);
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
        if (sorting || settling || Scroll == null || Body == null || Host == null || Host.ModalShowing) return;
        int at = catRows.FindIndex(r => r.cat == key);
        if (at < 0) return;
        sorting = true;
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
        float dy = vp.TransformPoint(new Vector3(0f, y, 0f)).y - vp.TransformPoint(new Vector3(0f, MidY(sortBox, vp), 0f)).y;
        sortBox.position += new Vector3(0f, dy, 0f);
    }

    /// <summary>빈자리를 손가락보다 위에 있는 상자 수만큼 아래로 — 상자들은 한 덩어리로 붙어 있다 (큰 상자를 끌어도 들썩이지 않게 손가락으로 잰다)</summary>
    private void SortOrder()
    {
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
        if (box == null || holder == null || Menu == null) { sortBox = sortHolder = null; Rebuild(); yield break; }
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
            if (R0926ShopApi.Ok(code, j)) R0926ShopApi.Info("분류 순서를 바꿨어요");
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
        var l = R0926ShopUI.Label(band, "담은 것 " + R0926ShopCart.Count + " · " + R0926ShopApi.Won(R0926ShopCart.Total), S.bodySize, Color.white, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        R0926ShopUI.Flex(l);
        R0926ShopUI.Label(band, "주문하기 ›", S.ctaSize, Color.white, TextAnchor.MiddleRight, false, FontStyle.Bold);
        R0926ShopUI.Tap(band, OpenCart);
        // 「주문하기」 오른쪽 「취소」 — 담은 메뉴를 모두 뺀다 (한 번 묻는다 · 12-05 저녁 대표님 「'주문하기' 우측에 '취소' 버튼도 하나 만들어주고」)
        var cancel = R0926ShopUI.Ghost(line, "취소", S.sub, AskEmpty, S.ctaH);
        cancel.name = "Cancel";
        var ct = cancel.GetComponentInChildren<Text>();
        float w = (ct != null ? ct.preferredWidth : S.bodySize * 2f) + S.cardPad * 2f;
        R0926ShopUI.Size(cancel, w, S.ctaH, 0f);
    }

    private void AskEmpty()
    {
        if (Host == null || Closed || !R0926ShopCart.For(ShopId)) return;
        Host.Ask("담은 메뉴를 모두 뺄까요?", null, "모두 빼기", () => R0926ShopCart.Clear(), "그대로 두기");
    }

    public void OpenCart()
    {
        if (Host == null || !R0926ShopCart.For(ShopId)) return;
        var have = Host.Find<R0926ShopCartPage>();
        if (have != null) { Host.PopTo(p => p == have); return; }
        Host.Push(new R0926ShopCartPage(this));
    }
}

/// <summary>B4 메뉴 상세 — 사진(옆으로 1~5장 · 눌러서 크게) · 옵션(최소 n · 최대 m) · 개수 · 담기</summary>
public class R0926ShopItemPage : R0926ShopPage
{
    private readonly R0926ShopMenuPage menuPage;
    private readonly R0926ShopItem item;
    private readonly Dictionary<int, List<int>> picked = new Dictionary<int, List<int>>();
    private readonly Dictionary<int, RectTransform> groupCards = new Dictionary<int, RectTransform>();
    private int qty = 1;
    private bool showInfo;
    private int photoAt;

    public R0926ShopItemPage(R0926ShopMenuPage menuPage, R0926ShopItem item)
    {
        this.menuPage = menuPage;
        this.item = item;
        foreach (var g in item.groups) picked[g.id] = new List<int>();
    }

    protected override float BodyPad => 0f;

    private long Unit
    {
        get
        {
            long u = item.price;
            foreach (var g in item.groups)
                foreach (int oid in picked[g.id])
                {
                    var o = item.Option(oid);
                    if (o != null) u += o.price;
                }
            return u;
        }
    }

    /// <summary>아직 고르지 않은 필수 묶음 (없으면 null)</summary>
    private R0926ShopGroup Missing()
    {
        foreach (var g in item.groups) if (picked[g.id].Count < g.min) return g;
        return null;
    }

    protected override void Build()
    {
        groupCards.Clear();
        Hero();
        var col = R0926ShopUI.Make("Detail", Body);
        R0926ShopUI.Column(col, S.gap, S.side, S.gap * 0.5f, 0f);
        Info(col);
        foreach (var g in item.groups) Group(col, g);
        BottomBar();
    }

    // ── 사진 ────────────────────────────────────────────

    private void Hero()
    {
        int n = item.photos.Count;
        var hero = R0926ShopUI.Make("Hero", Body);
        R0926ShopUI.Size(hero, -1f, n > 0 ? S.heroH : S.heroH * 0.55f);
        R0926ShopUI.Box(hero, new Color(0.173f, 0.153f, 0.314f, 1f), 0f, true);
        if (n == 0)
        {
            var t = R0926ShopUI.Label(hero, item.Initial, Mathf.RoundToInt(S.heroH * 0.22f), S.sub, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            R0926ShopUI.Stretch((RectTransform)t.transform);
            return;
        }
        var view = R0926ShopUI.Make("Viewport", hero);
        R0926ShopUI.Stretch(view);
        view.gameObject.AddComponent<RectMask2D>();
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
            int k = i;
            var cell = R0926ShopUI.Make("Photo" + i, content);
            cell.anchorMin = new Vector2((float)i / n, 0f);
            cell.anchorMax = new Vector2((float)(i + 1) / n, 1f);
            cell.offsetMin = cell.offsetMax = Vector2.zero;
            var raw = cell.gameObject.AddComponent<RawImage>();
            raw.enabled = false;
            raw.raycastTarget = false;
            Photo(raw, item.photos[i]);
            R0926ShopUI.Tap(cell, () => Host?.Push(new R0926ShopPhotoPage(item.name, item.photos, k)));
        }
        if (n > 1)
        {
            var count = R0926ShopUI.Make("Count", hero);
            count.anchorMin = count.anchorMax = new Vector2(1f, 0f);
            count.pivot = new Vector2(1f, 0f);
            count.anchoredPosition = new Vector2(-S.side * 0.6f, S.side * 0.6f);
            R0926ShopUI.Box(count, new Color(0f, 0f, 0f, 0.55f), S.chipH * 0.35f);
            R0926ShopUI.Row(count, 0f, 26f, 6f, TextAnchor.MiddleCenter);
            var fit = count.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var label = R0926ShopUI.Label(count, (photoAt + 1) + "/" + n, S.smallSize, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            pager.changed = p => { photoAt = p; if (label != null) label.text = (p + 1) + "/" + n; };
            if (photoAt > 0) pager.Go(photoAt, true);
        }
    }

    // ── 이름 · 값 · 설명 ────────────────────────────────

    private void Info(Transform col)
    {
        R0926ShopUI.Label(col, item.name, S.titleSize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        R0926ShopUI.Label(col, R0926ShopApi.Won(item.price), S.priceSize, S.ink, TextAnchor.UpperLeft, false, FontStyle.Bold);
        if (item.Soldout) Band(col, "오늘 품절이에요 — 보기만 할 수 있어요", S.yellowBox, S.yellowInk);
        bool more = !string.IsNullOrEmpty(item.allergy) || !string.IsNullOrEmpty(item.origin);
        if (!string.IsNullOrEmpty(item.desc)) R0926ShopUI.Label(col, item.desc, S.subSize, S.sub, TextAnchor.UpperLeft);
        if (!more) return;
        var toggle = R0926ShopUI.Label(col, "알레르기 · 원산지 " + (showInfo ? "▴" : "▾"), S.subSize, S.violet, TextAnchor.UpperLeft, false, FontStyle.Bold);
        toggle.raycastTarget = true;
        R0926ShopUI.Tap(toggle, () => { showInfo = !showInfo; Rebuild(); });
        if (!showInfo) return;
        var card = R0926ShopUI.Card(col);
        if (!string.IsNullOrEmpty(item.allergy)) R0926ShopUI.Pair(card, "알레르기", item.allergy, S.smallSize, S.mute, S.ink);
        if (!string.IsNullOrEmpty(item.origin)) R0926ShopUI.Pair(card, "원산지", item.origin, S.smallSize, S.mute, S.ink);
        foreach (Transform p in card)
        {
            var v = p.Find("Value");
            var vt = v != null ? v.GetComponent<Text>() : null;
            if (vt != null) { vt.horizontalOverflow = HorizontalWrapMode.Wrap; R0926ShopUI.Flex(vt).flexibleWidth = 2f; }
        }
    }

    // ── 옵션 묶음 ───────────────────────────────────────

    private void Group(Transform col, R0926ShopGroup g)
    {
        var card = R0926ShopUI.Card(col, S.rowGap);
        groupCards[g.id] = card;
        var head = R0926ShopUI.Make("Head", card);
        R0926ShopUI.Row(head, S.rowGap, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Label(head, g.name, S.bodySize, S.ink, TextAnchor.MiddleLeft, false, FontStyle.Bold);
        var sel = picked[g.id];
        if (g.Required)
        {
            R0926ShopUI.Pill(head, "필수", S.chipOn, S.chipOnInk, S.chipH * 0.62f, 20f, S.smallSize - 4, null);
            var sp = R0926ShopUI.Make("Space", head);
            R0926ShopUI.Flex(sp);
            bool done = sel.Count >= g.min;
            R0926ShopUI.Label(head, done ? "✓" : "골라 주세요", S.subSize, done ? S.ok : S.pinkText, TextAnchor.MiddleRight, false, FontStyle.Bold);
        }
        else
        {
            R0926ShopUI.Label(head, "· " + g.min + "~" + g.max, S.subSize, S.mute, TextAnchor.MiddleLeft, false);
        }

        var chips = R0926ShopUI.Make("Options", card);
        var grid = chips.gameObject.AddComponent<R0926ShopFlow>();
        grid.spacing = S.rowGap;
        foreach (var o in g.options)
        {
            var opt = o;
            string text = o.name + (o.price != 0 ? " " + R0926ShopApi.Plus(o.price) : "");
            bool on = sel.Contains(o.id);
            R0926ShopUI.Chip(chips, text, on, () => Pick(g, opt), o.soldout && !on);
        }
    }

    private void Pick(R0926ShopGroup g, R0926ShopOption o)
    {
        var sel = picked[g.id];
        if (sel.Contains(o.id)) { sel.Remove(o.id); Rebuild(); return; }
        if (o.soldout) { R0926ShopApi.Toast(o.name + " — 오늘 품절이에요"); return; }
        if (g.Single) { sel.Clear(); sel.Add(o.id); Rebuild(); return; }
        if (sel.Count >= g.max)
        {
            if (groupCards.TryGetValue(g.id, out var card)) Run(R0926ShopUI.Shake(card));
            return;
        }
        sel.Add(o.id);
        Rebuild();
    }

    // ── 아래 — 개수 · 담기 ──────────────────────────────

    private void BottomBar()
    {
        var row = R0926ShopUI.Make("Qty", Bottom);
        R0926ShopUI.Row(row, S.gap, 0f, 0f, TextAnchor.MiddleLeft);
        R0926ShopUI.Stepper(row, qty, v => { qty = v; Rebuild(); }, 1, 99);
        var sp = R0926ShopUI.Make("Space", row);
        R0926ShopUI.Flex(sp);
        R0926ShopUI.Label(row, R0926ShopApi.Won(Unit * qty), S.priceSize, S.ink, TextAnchor.MiddleRight, false, FontStyle.Bold);

        if (item.Soldout)
        {
            R0926ShopUI.Cta(Bottom, "오늘 품절이에요", S.chipLine, S.mute, null);
            return;
        }
        var miss = Missing();
        if (miss != null)
        {
            R0926ShopUI.Cta(Bottom, miss.name + "을(를) 골라 주세요", S.chipLine, S.ink, () => ShowMissing(miss));
            return;
        }
        R0926ShopUI.Cta(Bottom, "담기 · " + R0926ShopApi.Won(Unit * qty), S.pink, Color.white, TryAdd);
    }

    private void ShowMissing(R0926ShopGroup g)
    {
        if (!groupCards.TryGetValue(g.id, out var card)) return;
        ScrollTo(card, S.gap);
        Run(R0926ShopUI.Shake(card));
    }

    private void TryAdd()
    {
        string block = menuPage != null ? menuPage.Block : R0926ShopApi.RetryText;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        if (Missing() != null) { ShowMissing(Missing()); return; }
        string shop = menuPage.ShopId;
        if (R0926ShopCart.IsOther(shop))
        {
            Host.Ask("장바구니에 " + (string.IsNullOrEmpty(R0926ShopCart.ShopName) ? "다른 가게" : R0926ShopCart.ShopName) + " 메뉴가 있어요. 비우고 담을까요?",
                "한 번에 한 가게만 주문할 수 있어요", "비우고 담기", () => { R0926ShopCart.Clear(); Add(); }, "그대로 두기");
            return;
        }
        Add();
    }

    private void Add()
    {
        var m = menuPage.Menu;
        var line = new R0926ShopLine
        {
            id = item.id,
            name = item.name,
            photo = item.thumb,
            basePrice = item.price,
            unit = Unit,
            qty = qty,
        };
        foreach (var g in item.groups)
            foreach (var o in g.options)
                if (picked[g.id].Contains(o.id)) { line.opts.Add(o.id); line.optNames.Add(o.name); }
        R0926ShopCart.Add(menuPage.ShopId, m != null ? m.shopName : "", line);
        Close();   // 메뉴판으로 — 아래 띠가 곧 알림 (「담았어요」 알림은 띄우지 않는다)
    }
}

/// <summary>사진 크게 — 옆으로 넘기기 · 닫기</summary>
public class R0926ShopPhotoPage : R0926ShopPage
{
    private readonly string name;
    private readonly List<string> photos;
    private int at;

    public R0926ShopPhotoPage(string name, List<string> photos, int at)
    {
        this.name = name;
        this.photos = photos ?? new List<string>();
        this.at = Mathf.Clamp(at, 0, Mathf.Max(0, this.photos.Count - 1));
    }

    public override bool Bare => true;
    public override bool Fades => true;

    protected override void Build()
    {
        R0926ShopUI.Box(Body, Color.black, 0f, true);
        int n = photos.Count;
        var view = R0926ShopUI.Make("Viewport", Body);
        R0926ShopUI.Stretch(view);
        view.gameObject.AddComponent<RectMask2D>();
        var content = R0926ShopUI.Make("Content", view);
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(Mathf.Max(1, n), 1f);
        content.pivot = new Vector2(0f, 0.5f);
        content.offsetMin = content.offsetMax = Vector2.zero;
        var pager = view.gameObject.AddComponent<R0926ShopNestedScroll>();
        pager.horizontal = n > 1;
        pager.vertical = false;
        pager.viewport = view;
        pager.content = content;
        pager.movementType = ScrollRect.MovementType.Elastic;
        pager.scrollSensitivity = 0f;
        pager.pageCount = Mathf.Max(1, n);
        for (int i = 0; i < n; i++)
        {
            var cell = R0926ShopUI.Make("Photo" + i, content);
            cell.anchorMin = new Vector2((float)i / n, 0f);
            cell.anchorMax = new Vector2((float)(i + 1) / n, 1f);
            cell.offsetMin = cell.offsetMax = Vector2.zero;
            var pic = R0926ShopUI.Make("Pic", cell);
            pic.anchorMin = pic.anchorMax = new Vector2(0.5f, 0.5f);
            pic.sizeDelta = Vector2.zero;
            var raw = pic.gameObject.AddComponent<RawImage>();
            raw.enabled = false;
            raw.raycastTarget = false;
            Run(Fit(raw, cell, photos[i]));
        }

        R0926ShopUI.SafeInsets(Body, out float top, out float bottom);
        var close = R0926ShopUI.Make("Close", Body);
        close.anchorMin = close.anchorMax = new Vector2(1f, 1f);
        close.pivot = new Vector2(1f, 1f);
        close.sizeDelta = new Vector2(S.backSize, S.backSize);
        close.anchoredPosition = new Vector2(-S.side * 0.4f, -top - S.side * 0.4f);
        R0926ShopUI.Box(close, new Color(0f, 0f, 0f, 0.45f), S.backSize * 0.5f, true);
        if (S.close != null)
        {
            var ic = R0926ShopUI.Make("Icon", close);
            ic.anchorMin = ic.anchorMax = new Vector2(0.5f, 0.5f);
            ic.sizeDelta = new Vector2(S.backSize * 0.4f, S.backSize * 0.4f);
            var img = ic.gameObject.AddComponent<Image>();
            img.sprite = S.close;
            img.color = Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
        }
        else
        {
            var t = R0926ShopUI.Label(close, "✕", S.headSize, Color.white, TextAnchor.MiddleCenter, false);
            R0926ShopUI.Stretch((RectTransform)t.transform);
        }
        R0926ShopUI.Tap(close, Close);

        var caption = R0926ShopUI.Make("Caption", Body);
        caption.anchorMin = new Vector2(0f, 0f);
        caption.anchorMax = new Vector2(1f, 0f);
        caption.pivot = new Vector2(0.5f, 0f);
        caption.sizeDelta = new Vector2(0f, S.buttonH);
        caption.anchoredPosition = new Vector2(0f, bottom + S.side);
        var label = R0926ShopUI.Label(caption, Caption(), S.subSize, Color.white, TextAnchor.MiddleCenter, false, FontStyle.Bold);
        R0926ShopUI.Stretch((RectTransform)label.transform);
        pager.changed = p => { at = p; if (label != null) label.text = Caption(); };
        if (at > 0) pager.Go(at, true);
    }

    private string Caption() => photos.Count > 1 ? name + "  " + (at + 1) + "/" + photos.Count : name;

    private System.Collections.IEnumerator Fit(RawImage raw, RectTransform cell, string url)
    {
        Texture2D tex = null;
        yield return R0926ShopUI.Load(url, Textures, t => tex = t);
        if (tex == null || raw == null) yield break;
        yield return null;
        if (raw == null || cell == null) yield break;
        var box = cell.rect;
        float k = Mathf.Min(box.width / Mathf.Max(1, tex.width), box.height / Mathf.Max(1, tex.height));
        ((RectTransform)raw.transform).sizeDelta = new Vector2(tex.width * k, tex.height * k);
        raw.texture = tex;
        raw.enabled = true;
    }
}

/// <summary>B5 장바구니 — 개수 고치기(0 이면 빠짐 · 다 빠지면 메뉴로) · 합계 · 받는 방법 고르기</summary>
public class R0926ShopCartPage : R0926ShopPage
{
    private readonly R0926ShopMenuPage menuPage;

    public R0926ShopCartPage(R0926ShopMenuPage menuPage) { this.menuPage = menuPage; }

    public override string Title => "장바구니";
    public override string Right => R0926ShopCart.ShopName ?? "";

    protected override void Shown(bool first)
    {
        R0926ShopCart.Changed -= OnCart;
        R0926ShopCart.Changed += OnCart;
        if (!first) OnCart();
    }

    protected override void Closing() => R0926ShopCart.Changed -= OnCart;

    private void OnCart()
    {
        if (Closed) return;
        if (R0926ShopCart.Count == 0) { Close(); return; }
        Rebuild();
    }

    protected override void Build()
    {
        if (R0926ShopCart.Count == 0) { Note(Body, "장바구니가 비었어요"); return; }

        var card = R0926ShopUI.Card(Body, 0f);
        for (int i = 0; i < R0926ShopCart.Lines.Count; i++)
        {
            if (i > 0) R0926ShopUI.Divider(card);
            Line(card, i, R0926ShopCart.Lines[i]);
        }

        long total = R0926ShopCart.Total;
        var sum = R0926ShopUI.Card(Body);
        R0926ShopUI.Pair(sum, "메뉴 합계", R0926ShopApi.Won(total), S.subSize, S.sub, S.ink);
        R0926ShopUI.Pair(sum, "수수료", "0원", S.subSize, S.sub, S.ink);
        R0926ShopUI.Divider(sum);
        R0926ShopUI.Pair(sum, "내는 돈", R0926ShopApi.Won(total), S.bodySize, S.ink, S.ink, true);
        Small(Body, "손님이 내는 돈 = 메뉴 값 그대로 · 단골 크레딧 · 쿠폰은 다음 화면에서");

        var m = menuPage != null ? menuPage.Menu : null;
        bool table = m != null && m.HasTable && m.tableOpen;
        R0926ShopUI.Cta(Bottom, table ? "주문 확인" : "받는 방법 고르기", S.pink, Color.white, () => Next(table));
    }

    private void Line(Transform parent, int index, R0926ShopLine ln)
    {
        var row = R0926ShopUI.Make("Line", parent);
        R0926ShopUI.Row(row, S.gap, 0f, S.rowGap, TextAnchor.MiddleLeft);
        var col = R0926ShopUI.Make("Text", row);
        R0926ShopUI.Column(col, 6f);
        R0926ShopUI.Flex(col);
        R0926ShopUI.Label(col, ln.name, S.bodySize, S.ink, TextAnchor.UpperLeft, true, FontStyle.Bold);
        if (ln.optNames.Count > 0) R0926ShopUI.Label(col, ln.OptText, S.smallSize, S.mute, TextAnchor.UpperLeft);
        R0926ShopUI.Label(col, R0926ShopApi.Comma(ln.unit) + " × " + ln.qty + "  =  " + R0926ShopApi.Won(ln.Total), S.smallSize, S.sub, TextAnchor.UpperLeft, false);
        int k = index;
        R0926ShopUI.Stepper(row, ln.qty, v => R0926ShopCart.SetQty(k, v), 0, 99);
    }

    private void Next(bool table)
    {
        if (Host == null || R0926ShopCart.Count == 0) return;
        string block = menuPage != null ? menuPage.Block : R0926ShopApi.RetryText;
        if (block != null) { R0926ShopApi.Toast(block); return; }
        var m = menuPage.Menu;
        if (table)
        {
            var order = new R0926ShopOrderDraft { shopId = m.shopId, shopName = m.shopName, how = "table", table = m.tableToken, tableLabel = m.tableLabel };
            Host.NeedLogin(this, () => Host.Push(new R0926ShopConfirmPage(menuPage, order)));
            return;
        }
        Host.Push(new R0926ShopHowPage(menuPage));
    }
}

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
