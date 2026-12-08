using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using SimpleJSON;
using UnityEngine;

// 가게 자료 — 서버 대답(server/shop · 흐름 documents/woopang_next_flow.html 10번)을 앱이 쓰는 모양으로.
// 금액은 서버가 다시 셈한다 — 앱의 금액은 보여 주기용 (주문할 때 앱이 아는 값과 다르면 서버가 price_changed 로 알려 준다).

/// <summary>가게 요약 — GET /api/shop/&lt;id&gt;/summary (가게 창 새 버튼 · 단골 알약 · 사장님 줄)</summary>
public class R0926ShopSummary
{
    public string id, name, state, byline, hours, nextOpen, closedNote, claim, regularLabel;
    public bool verified, menuButton, prepaidButton, orderOpen, prepaidOpen, owner, regular;
    /// <summary>내가 가게로 등록할 수 있다 — 사람이 올린 장소(pl_)는 올린 사람만 (서버가 판단)</summary>
    public bool canClaim;
    public bool gateMenu, gateOrder, gateTable, gatePrepaid, gateOwner;
    public int prepMin, menuVer, menuCount, regularCoupons;
    public long regularBalance;
    /// <summary>등록한 가게의 서브 사진 — 보이는 메뉴의 대표 사진 (서버가 10장까지 · 장소 창이 사진부터 뜬다)</summary>
    public readonly List<string> photos = new List<string>();
    public float at;

    public bool Gone => state == "gone";

    public static R0926ShopSummary Parse(JSONNode j)
    {
        var s = j["shop"];
        var b = j["buttons"];
        var g = j["gates"];
        var r = j["regular"];
        var me = j["me"];
        bool reg = R0926ShopApi.Obj(r);
        var sum = new R0926ShopSummary
        {
            id = R0926ShopApi.Str(s["id"]),
            name = R0926ShopApi.Str(s["name"]),
            state = R0926ShopApi.Str(s["state"]),
            byline = R0926ShopApi.Str(s["byline"]),
            hours = R0926ShopApi.Str(s["hours"]),
            nextOpen = R0926ShopApi.Str(s["next_open"]),
            closedNote = R0926ShopApi.Str(s["closed_note"]),
            verified = s["verified"].AsBool,
            prepMin = s["prep_min"].AsInt,
            menuVer = s["menu_ver"].AsInt,
            menuCount = s["menu_count"].AsInt,
            menuButton = R0926ShopApi.Obj(b) && b["menu"].AsBool,
            prepaidButton = R0926ShopApi.Obj(b) && b["prepaid"].AsBool,
            gateMenu = R0926ShopApi.Obj(g) && g["menu"].AsBool,
            gateOrder = R0926ShopApi.Obj(g) && g["order"].AsBool,
            gateTable = R0926ShopApi.Obj(g) && g["table_qr"].AsBool,
            gatePrepaid = R0926ShopApi.Obj(g) && g["prepaid"].AsBool,
            gateOwner = R0926ShopApi.Obj(g) && g["owner"].AsBool,
            orderOpen = j["order_open"].AsBool,
            prepaidOpen = j["prepaid_open"].AsBool,
            regular = reg,
            regularBalance = reg ? r["balance"].AsLong : 0,
            regularCoupons = reg ? r["coupons"].AsInt : 0,
            regularLabel = reg ? R0926ShopApi.Str(r["label"]) : "",
            claim = R0926ShopApi.Obj(me) ? R0926ShopApi.Str(me["claim"]) : "none",
            owner = R0926ShopApi.Obj(me) && me["owner"].AsBool,
            canClaim = R0926ShopApi.Obj(me) && me["can_claim"].AsBool,
            at = Time.realtimeSinceStartup,
        };
        if (R0926ShopApi.Obj(s)) sum.photos.AddRange(R0926ShopApi.Strings(s["photos"]));
        return sum;
    }
}

public class R0926ShopOption
{
    public int id;
    public string name;
    public long price;
    public bool soldout;
}

public class R0926ShopGroup
{
    public int id, min, max;
    public string name;
    public readonly List<R0926ShopOption> options = new List<R0926ShopOption>();

    public bool Required => min > 0;
    public bool Single => max == 1;
}

public class R0926ShopItem
{
    public int id, cat;
    public string name, desc, allergy, origin, state, thumb;
    public long price;
    public bool takeout, dinein;
    public readonly List<string> photos = new List<string>();
    public readonly List<R0926ShopGroup> groups = new List<R0926ShopGroup>();

    public bool Soldout => state == "soldout";
    public string Initial => string.IsNullOrEmpty(name) ? "" : name.Substring(0, 1);

    public R0926ShopOption Option(int optionId)
    {
        foreach (var g in groups) foreach (var o in g.options) if (o.id == optionId) return o;
        return null;
    }

    public static R0926ShopItem Parse(JSONNode n)
    {
        var it = new R0926ShopItem
        {
            id = n["id"].AsInt,
            cat = n["cat"].AsInt,
            name = R0926ShopApi.Str(n["name"]),
            desc = R0926ShopApi.Str(n["desc"]),
            allergy = R0926ShopApi.Str(n["allergy"]),
            origin = R0926ShopApi.Str(n["origin"]),
            state = R0926ShopApi.Str(n["state"]),
            thumb = R0926ShopApi.Str(n["thumb"]),
            price = n["price"].AsLong,
            takeout = n["takeout"].AsBool,
            dinein = n["dinein"].AsBool,
        };
        it.photos.AddRange(R0926ShopApi.Strings(n["photos"]));
        foreach (JSONNode gn in R0926ShopApi.Arr(n["groups"]))
        {
            var g = new R0926ShopGroup
            {
                id = gn["id"].AsInt,
                name = R0926ShopApi.Str(gn["name"]),
                min = Mathf.Max(0, gn["min"].AsInt),
                max = Mathf.Max(1, gn["max"].AsInt),
            };
            foreach (JSONNode on in R0926ShopApi.Arr(gn["options"]))
                g.options.Add(new R0926ShopOption { id = on["id"].AsInt, name = R0926ShopApi.Str(on["name"]), price = on["price"].AsLong, soldout = on["soldout"].AsBool });
            it.groups.Add(g);
        }
        return it;
    }
}

/// <summary>메뉴판 — GET /api/shop/&lt;id&gt;/menu. 머리(영업 · 받는 방법 · 테이블)는 늘 새로, 메뉴(분류 · 메뉴)는 판이 같으면 기기에 둔 것으로</summary>
public class R0926ShopMenu
{
    public string shopId, shopName, state, byline, hours;
    public int ver, prepMin;
    public bool orderOpen, tableOpen, howTakeout, howBell, howTable;
    // 결제 수단 (12-06 「당분간은 카운터에서 결제」) — 서버가 pay 를 안 보내면(예전 서버) 카드만
    public bool payKnown, payCounter, payCounterFirst, payCard = true;
    public bool gateMenu, gateOrder, gateTable, gatePrepaid;
    public string tableToken, tableKind, tableLabel;
    public bool offline;   // 서버에 닿지 못해 기기에 둔 메뉴를 보여 준다 (주문은 안 된다)
    public bool mine;      // 보는 사람이 이 가게 사장님 — 메뉴판에서 꾸욱 눌러 고치기 · 지우기 · 분류 순서 (12-05)
    public readonly List<KeyValuePair<int, string>> cats = new List<KeyValuePair<int, string>>();
    public readonly List<R0926ShopItem> items = new List<R0926ShopItem>();

    public bool HasTable => !string.IsNullOrEmpty(tableToken) && tableKind == "table";

    public R0926ShopItem Item(int id)
    {
        foreach (var it in items) if (it.id == id) return it;
        return null;
    }

    /// <summary>지금 담기 · 주문을 막는 까닭 — 없으면 null (준비중 · 쉬는 중 · 영업 안 함)</summary>
    public string OrderBlock()
    {
        if (offline) return R0926ShopApi.OfflineText;
        if (state == "gone") return NotTaking;
        if (state == "paused") return L("가게가 잠깐 주문을 멈췄어요 — 조금 뒤 다시 시도해 주세요", "The store paused orders — try again soon", "お店が一時的に注文を止めています — 少し後でもう一度お試しください", "店铺暂停接单 — 请稍后再试", "La tienda pausó los pedidos — inténtalo pronto");
        if (!gateOrder) return R0926ShopApi.PreparingText;
        if (!orderOpen) return NotTaking;
        if (HasTable && !tableOpen) return R0926ShopApi.PreparingText;
        return null;
    }

    /// <summary>머리줄 오른쪽 — 「매장 · 포장」 (12-06 매장이 먼저)</summary>
    public string HowText()
    {
        var bits = new List<string>();
        if (howBell || tableOpen) bits.Add(L("매장", "Dine-in", "店内", "堂食", "En local"));
        if (howTakeout) bits.Add(L("포장", "Takeout", "持ち帰り", "外带", "Para llevar"));
        return string.Join(" · ", bits);
    }

    private static string NotTaking => L("지금은 주문을 받지 않는 가게예요", "This store isn't taking orders now", "現在このお店は注文を受け付けていません", "该店铺目前不接受订单", "Esta tienda no acepta pedidos ahora");

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    /// <param name="head">이번 대답 (머리)</param>
    /// <param name="body">분류 · 메뉴가 든 대답 — 판이 같으면 기기에 둔 것</param>
    public static R0926ShopMenu Parse(string shopId, string fallbackName, JSONNode head, JSONNode body)
    {
        var m = new R0926ShopMenu
        {
            shopId = shopId,
            shopName = body != null && R0926ShopApi.Obj(body["shop"]) ? R0926ShopApi.Str(body["shop"]["name"]) : "",
            ver = head["ver"].AsInt,
            state = R0926ShopApi.Str(head["state"]),
            byline = R0926ShopApi.Str(head["byline"]),
            hours = R0926ShopApi.Str(head["hours"]),
            prepMin = head["prep_min"].AsInt,
            orderOpen = head["order_open"].AsBool,
            tableOpen = head["table_open"].AsBool,
            mine = head["mine"].AsBool,
        };
        if (string.IsNullOrEmpty(m.shopName)) m.shopName = fallbackName ?? "";
        var how = head["how"];
        if (R0926ShopApi.Obj(how)) { m.howTakeout = how["takeout"].AsBool; m.howBell = how["bell"].AsBool; m.howTable = how["table"].AsBool; }
        var pay = head["pay"];
        if (R0926ShopApi.Obj(pay)) { m.payKnown = true; m.payCounter = pay["counter"].AsBool; m.payCounterFirst = pay["counter_first"].AsBool; m.payCard = pay["card"].AsBool; }
        var g = head["gates"];
        if (R0926ShopApi.Obj(g)) { m.gateMenu = g["menu"].AsBool; m.gateOrder = g["order"].AsBool; m.gateTable = g["table_qr"].AsBool; m.gatePrepaid = g["prepaid"].AsBool; }
        var t = head["table"];
        if (R0926ShopApi.Obj(t)) { m.tableToken = R0926ShopApi.Str(t["token"]); m.tableKind = R0926ShopApi.Str(t["kind"]); m.tableLabel = R0926ShopApi.Str(t["label"]); }
        if (body != null)
        {
            foreach (JSONNode c in R0926ShopApi.Arr(body["cats"])) m.cats.Add(new KeyValuePair<int, string>(c["id"].AsInt, R0926ShopApi.Str(c["name"])));
            foreach (JSONNode n in R0926ShopApi.Arr(body["items"])) m.items.Add(R0926ShopItem.Parse(n));
        }
        return m;
    }
}

/// <summary>메뉴판을 기기에 — 판 번호(ver)가 같으면 서버가 메뉴를 다시 보내지 않는다 (same:true). 가게마다 파일 하나</summary>
public static class R0926ShopMenuCache
{
    private static readonly Dictionary<string, JSONNode> mem = new Dictionary<string, JSONNode>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => mem.Clear();

    private static string PathFor(string shop)
    {
        var sb = new StringBuilder();
        foreach (char c in shop ?? "") if (char.IsLetterOrDigit(c) || c == '_' || c == '-') sb.Append(c);
        if (sb.Length == 0) return null;
        return Path.Combine(Application.persistentDataPath, "shop_menu", sb + ".json");
    }

    public static JSONNode Get(string shop)
    {
        if (string.IsNullOrEmpty(shop)) return null;
        if (mem.TryGetValue(shop, out var hit)) return hit;
        string p = PathFor(shop);
        if (p == null || !File.Exists(p)) return null;
        try
        {
            var j = JSON.Parse(File.ReadAllText(p, Encoding.UTF8));
            if (j == null || !R0926ShopApi.Obj(j) || !j["items"].IsArray) return null;
            mem[shop] = j;
            return j;
        }
        catch (Exception) { return null; }
    }

    public static void Put(string shop, JSONNode full)
    {
        if (string.IsNullOrEmpty(shop) || full == null) return;
        mem[shop] = full;
        string p = PathFor(shop);
        if (p == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            File.WriteAllText(p, full.ToString(), Encoding.UTF8);
        }
        catch (Exception e) { Debug.LogWarning("[Shop] 메뉴 저장 실패: " + e.Message); }
    }
}

/// <summary>장바구니 한 줄 — 같은 메뉴 · 같은 옵션이면 한 줄로 모은다</summary>
public class R0926ShopLine
{
    public int id;
    public string name, photo;
    public long basePrice, unit;   // 메뉴 값 · 옵션까지 더한 한 개 값
    public int qty;
    public readonly List<int> opts = new List<int>();
    public readonly List<string> optNames = new List<string>();

    public long Total => unit * qty;
    public string OptText => string.Join(" · ", optNames);

    public string Key
    {
        get
        {
            var s = new List<int>(opts);
            s.Sort();
            return id + ":" + string.Join(",", s);
        }
    }
}

/// <summary>
/// 장바구니 — 휴대폰에만 (서버에 두지 않는다). 한 번에 한 가게 · 2시간이 지나면 비운다.
/// 테이블 QR 로 들어온 자리도 여기 — 그 가게에서 3시간 동안만 (장바구니에서 받는 방법 없이 테이블로 주문).
/// </summary>
public static class R0926ShopCart
{
    private const string Pref = "shop_cart_v1";
    private const long KeepSec = 2 * 3600;
    private const long TableKeepSec = 3 * 3600;

    public static event Action Changed;

    public static string Shop { get; private set; }
    public static string ShopName { get; private set; }
    public static readonly List<R0926ShopLine> Lines = new List<R0926ShopLine>();

    private static long savedAt;
    private static string tableShop, tableToken, tableLabel;
    private static long tableAt;
    private static bool loaded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        loaded = false;
        Lines.Clear();
        Shop = ShopName = null;
        tableShop = tableToken = tableLabel = null;
        savedAt = tableAt = 0;
        Changed = null;
    }

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        string raw = PlayerPrefs.GetString(Pref, "");
        if (string.IsNullOrEmpty(raw)) return;
        try
        {
            var j = JSON.Parse(raw);
            if (!R0926ShopApi.Obj(j)) return;
            savedAt = j["at"].AsLong;
            if (Now - savedAt <= KeepSec)
            {
                Shop = R0926ShopApi.Str(j["shop"]);
                ShopName = R0926ShopApi.Str(j["name"]);
                foreach (JSONNode n in R0926ShopApi.Arr(j["lines"]))
                {
                    var ln = new R0926ShopLine
                    {
                        id = n["id"].AsInt,
                        name = R0926ShopApi.Str(n["name"]),
                        photo = R0926ShopApi.Str(n["photo"]),
                        basePrice = n["base"].AsLong,
                        unit = n["unit"].AsLong,
                        qty = Mathf.Clamp(n["qty"].AsInt, 1, 99),
                    };
                    foreach (JSONNode o in R0926ShopApi.Arr(n["opts"])) ln.opts.Add(o.AsInt);
                    ln.optNames.AddRange(R0926ShopApi.Strings(n["optNames"]));
                    Lines.Add(ln);
                }
            }
            var t = j["table"];
            if (R0926ShopApi.Obj(t) && Now - t["at"].AsLong <= TableKeepSec)
            {
                tableShop = R0926ShopApi.Str(t["shop"]);
                tableToken = R0926ShopApi.Str(t["token"]);
                tableLabel = R0926ShopApi.Str(t["label"]);
                tableAt = t["at"].AsLong;
            }
        }
        catch (Exception) { Lines.Clear(); }
        if (Lines.Count == 0) Shop = ShopName = null;
    }

    private static void Save()
    {
        var j = new JSONObject();
        j["shop"] = Shop ?? "";
        j["name"] = ShopName ?? "";
        j["at"] = savedAt;
        var arr = new JSONArray();
        foreach (var ln in Lines)
        {
            var n = new JSONObject();
            n["id"] = ln.id;
            n["name"] = ln.name ?? "";
            n["photo"] = ln.photo ?? "";
            n["base"] = ln.basePrice;
            n["unit"] = ln.unit;
            n["qty"] = ln.qty;
            var o = new JSONArray();
            foreach (int x in ln.opts) o.Add(x);
            n["opts"] = o;
            var on = new JSONArray();
            foreach (var s in ln.optNames) on.Add(s);
            n["optNames"] = on;
            arr.Add(n);
        }
        j["lines"] = arr;
        if (!string.IsNullOrEmpty(tableToken))
        {
            var t = new JSONObject();
            t["shop"] = tableShop;
            t["token"] = tableToken;
            t["label"] = tableLabel ?? "";
            t["at"] = tableAt;
            j["table"] = t;
        }
        PlayerPrefs.SetString(Pref, j.ToString());
        PlayerPrefs.Save();
    }

    private static void Touch()
    {
        savedAt = Now;
        if (Lines.Count == 0) { Shop = ShopName = null; }
        Save();
        Changed?.Invoke();
    }

    public static int Count
    {
        get
        {
            Load();
            if (Now - savedAt > KeepSec && Lines.Count > 0) { Lines.Clear(); Touch(); }
            int n = 0;
            foreach (var ln in Lines) n += ln.qty;
            return n;
        }
    }

    public static long Total
    {
        get
        {
            Load();
            long t = 0;
            foreach (var ln in Lines) t += ln.Total;
            return t;
        }
    }

    /// <summary>이 가게의 장바구니인가 (비었으면 아니다)</summary>
    public static bool For(string shop) => Count > 0 && Shop == shop;

    /// <summary>다른 가게 메뉴가 담겨 있다 — 담기 전에 비울지 묻는다</summary>
    public static bool IsOther(string shop) => Count > 0 && Shop != shop;

    public static void Add(string shop, string shopName, R0926ShopLine line)
    {
        Load();
        if (line == null || line.qty <= 0) return;
        if (Lines.Count > 0 && Shop != shop) Lines.Clear();
        Shop = shop;
        ShopName = shopName;
        string key = line.Key;
        foreach (var ln in Lines)
            if (ln.Key == key)
            {
                ln.qty = Mathf.Min(99, ln.qty + line.qty);
                ln.unit = line.unit;
                Touch();
                return;
            }
        Lines.Add(line);
        Touch();
    }

    public static void SetQty(int index, int qty)
    {
        Load();
        if (index < 0 || index >= Lines.Count) return;
        if (qty <= 0) Lines.RemoveAt(index);
        else Lines[index].qty = Mathf.Min(99, qty);
        Touch();
    }

    public static void Clear()
    {
        Load();
        if (Lines.Count == 0) return;
        Lines.Clear();
        Touch();
    }

    /// <summary>서버가 품절이라고 한 줄을 뺀다 — 이름은 「메뉴」 또는 「메뉴 · 옵션」. 뺀 메뉴 이름들을 돌려준다</summary>
    public static List<string> RemoveSoldout(List<string> names)
    {
        Load();
        var gone = new List<string>();
        if (names == null || names.Count == 0) return gone;
        for (int i = Lines.Count - 1; i >= 0; i--)
        {
            var ln = Lines[i];
            bool hit = names.Contains(ln.name);
            if (!hit) foreach (var o in ln.optNames) if (names.Contains(ln.name + " · " + o)) { hit = true; break; }
            if (!hit) continue;
            if (!gone.Contains(ln.name)) gone.Insert(0, ln.name);
            Lines.RemoveAt(i);
        }
        if (gone.Count > 0) Touch();
        return gone;
    }

    /// <summary>서버가 바꾼 값(price_changed) — 메뉴마다 값이 다른 첫 줄부터 고친다</summary>
    public static void ApplyPrices(JSONNode changed)
    {
        Load();
        bool any = false;
        foreach (JSONNode c in R0926ShopApi.Arr(changed))
        {
            int id = c["id"].AsInt;
            long price = c["price"].AsLong;
            foreach (var ln in Lines)
                if (ln.id == id && ln.unit != price) { ln.unit = price; any = true; break; }
        }
        if (any) Touch();
    }

    /// <summary>POST /api/shop/orders 의 items — 메뉴 · 옵션 번호와 앱이 아는 한 개 값만 (금액은 서버가 셈)</summary>
    public static JSONArray ToOrder()
    {
        Load();
        var arr = new JSONArray();
        foreach (var ln in Lines)
        {
            var n = new JSONObject();
            n["id"] = ln.id;
            n["qty"] = ln.qty;
            var o = new JSONArray();
            foreach (int x in ln.opts) o.Add(x);
            n["options"] = o;
            n["price"] = ln.unit;
            arr.Add(n);
        }
        return arr;
    }

    /// <summary>「아메리카노 2 · 라떼 1」 — 길면 「… 외 n개」</summary>
    public static string Summary(int show = 3)
    {
        Load();
        var bits = new List<string>();
        for (int i = 0; i < Lines.Count && i < show; i++) bits.Add(Lines[i].name + " " + Lines[i].qty);
        string s = string.Join(" · ", bits);
        if (Lines.Count > show) s += string.Format(L(" 외 {0}개", " +{0} more", " ほか{0}件", " 等{0}项", " +{0} más"), Lines.Count - show);
        return s;
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    /// <summary>같은 걸로 다시 (B11) — 끝난 주문의 줄을 그대로 담는다 (값은 주문할 때 서버가 다시 본다)</summary>
    public static void FromOrder(JSONNode order)
    {
        Load();
        string shop = R0926ShopApi.Str(order["shop"]["id"]);
        Lines.Clear();
        Shop = shop;
        ShopName = R0926ShopApi.Str(order["shop"]["name"]);
        foreach (JSONNode n in R0926ShopApi.Arr(order["items"]))
        {
            var ln = new R0926ShopLine
            {
                id = n["id"].AsInt,
                name = R0926ShopApi.Str(n["name"]),
                photo = "",
                basePrice = n["base"].AsLong,
                unit = n["unit"].AsLong,
                qty = Mathf.Clamp(n["qty"].AsInt, 1, 99),
            };
            foreach (JSONNode o in R0926ShopApi.Arr(n["options"])) { ln.opts.Add(o["id"].AsInt); ln.optNames.Add(R0926ShopApi.Str(o["name"])); }
            Lines.Add(ln);
        }
        Touch();
    }

    // ── 테이블 자리 (C1) ────────────────────────────────

    public static bool TableFor(string shop, out string qr, out string label)
    {
        Load();
        qr = label = null;
        if (string.IsNullOrEmpty(tableToken) || tableShop != shop || Now - tableAt > TableKeepSec) return false;
        qr = tableToken;
        label = tableLabel;
        return true;
    }

    public static void SetTable(string shop, string token, string label)
    {
        Load();
        tableShop = shop;
        tableToken = token;
        tableLabel = label;
        tableAt = Now;
        Save();
    }

    public static void ClearTable()
    {
        Load();
        if (string.IsNullOrEmpty(tableToken)) return;
        tableShop = tableToken = tableLabel = null;
        tableAt = 0;
        Save();
    }
}
