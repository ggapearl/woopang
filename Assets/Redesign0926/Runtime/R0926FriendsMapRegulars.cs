using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 지도의 단골가게 (R0926FriendsMap 의 한 부분 — 12-03 대표님 「등록을 하면 지도에서 이 가게가 보이도록 해줘. 지도에서 해당 메인이미지가
/// 발생하도록 하고, 지도에서 터치하면 더블탭 눌렀을 때처럼 상세정보가 나오도록」 · 「'ㅇㅇㅇ님의 단골가게' … 지도에서도 그 때는 그 리스트만」).
///  · 핀 — 분홍 테 안의 대표 사진 + 이름. 가까운 곳은 하나로 묶고 「+N」(누르면 그 자리를 키운다). 한 곳이면 그 장소의 정보 창.
///  · 지도 아래 목록 — 평소: 친구 · 보물찾기 아래 「단골가게 N」 제목과 가까운 곳들. 줄은 그 자리로, 줄의 사진은 정보 창.
///  · 보기(R0926Regulars.View) — 친구 · 보물찾기 없이 그 사람의 목록만, 처음에 그 목록이 다 보이게 맞춘다 (평소 보던 자리는 건드리지 않는다).
///  · 사진 — 목록 줄과 같은 주소(256 사본) · 화면에 뜬 핀과 보이는 줄 것만 받고, 지도를 닫으면 모두 놓는다.
/// 무엇을 그릴지는 R0926Regulars.MapItems (보는 중이면 그 목록, 아니면 내 단골가게).
/// </summary>
public partial class R0926FriendsMap
{
    [Header("단골가게")]
    [Tooltip("단골가게 핀 — 분홍 테 안의 대표 사진 + 이름. 누르면 그 장소의 정보 창 (두 번 누른 것과 같은 창)")]
    [SerializeField] private GameObject regularPinTemplate;
    [Tooltip("이보다 가까운 단골가게 핀은 하나로 묶는다 (화면 단위)")]
    [SerializeField] private float regularClusterRadius = 110f;
    [Tooltip("한 화면에 그리는 단골가게 핀 수 — 넘으면 더 넓게 묶는다")]
    [SerializeField] private int regularPinLimit = 40;
    [Tooltip("평소 지도 아래 목록에 넣는 내 단골가게 줄 수 (가까운 순)")]
    [SerializeField] private int regularRowLimit = 20;
    [Tooltip("「ㅇㅇㅇ님의 단골가게」를 볼 때 지도 아래 목록의 줄 수 (가까운 순 — 전부는 목록 쪽에 있다)")]
    [SerializeField] private int regularFocusRowLimit = 80;
    [Tooltip("묶인 핀을 누르면 이만큼 확대한다")]
    [SerializeField] private float regularClusterZoom = 3f;
    [Tooltip("줄을 눌렀을 때 확대 단계 (지도 타일 단계 — 16 = 화면 폭 약 2km). 한 곳뿐인 목록은 이보다 한 단계 넓게 맞춘다")]
    [SerializeField] private float regularFocusLevel = 16f;
    [SerializeField] private Color regularColor = new Color(0.914f, 0.325f, 0.514f);
    [Tooltip("한꺼번에 받는 사진 수")]
    [SerializeField] private int regularPhotoLoads = 4;
    [Tooltip("받아 두는 사진 수 — 넘으면 오래 안 쓴 것부터 놓는다 (화면에 뜬 것은 남긴다)")]
    [SerializeField] private int regularPhotoCache = 64;
    [Tooltip("핀 · 줄 사진 크기 — 우팡 서버 사진은 이 크기의 사본 (목록 줄과 같은 256)")]
    [SerializeField] private int regularPhotoSize = 256;
    [Tooltip("사진이 없는 가게의 분류 그림(앱 그림)은 원 안에 이만큼 줄여 넣는다")]
    [SerializeField] private float regularIconScale = 0.72f;
    [Tooltip("사진을 못 받았을 때 다시 받아 보기까지(초)")]
    [SerializeField] private float regularPhotoRetry = 30f;

    private sealed class RegPin
    {
        public GameObject go, icon, nameBox, more;
        public RectTransform rt;
        public RawImage photo;
        public Text name, moreText;
        public string key, photoKey;      // 지금 그리는 곳 (꺼지면 null — 다시 켜질 때 새로 채운다)
        public int count;
        public Vector2 pos;
        public R0926RegularPlace place;
    }

    private sealed class RegRowPhoto
    {
        public string key;
        public RawImage photo;
        public GameObject icon;
        public RectTransform rt;
        public bool shown;
    }

    private struct RegGroup { public Vector2 pos; public int first, count; }
    private sealed class RegTex { public Texture2D tex; public bool owned; public int used; }

    private readonly List<RegPin> regPins = new List<RegPin>();
    private readonly List<RegRowPhoto> regRowPhotos = new List<RegRowPhoto>();
    private readonly List<D2> regNorm = new List<D2>();                     // regItems 와 같은 순서의 지도 좌표
    private readonly List<(int i, Vector2 q)> regSeen = new List<(int, Vector2)>();
    private readonly List<RegGroup> regGroups = new List<RegGroup>();
    private readonly List<(int i, float km)> regOrder = new List<(int, float)>();
    private readonly Dictionary<string, RegTex> regPics = new Dictionary<string, RegTex>();
    private readonly HashSet<string> regLoading = new HashSet<string>();
    private readonly HashSet<string> regKeep = new HashSet<string>();
    private readonly Dictionary<string, float> regFailed = new Dictionary<string, float>();   // 열쇠 → 다시 받아 볼 때
    private readonly List<string> regQueue = new List<string>();            // 받을 차례를 기다리는 열쇠 (나중 것 먼저)
    private readonly List<UnityWebRequest> regRequests = new List<UnityWebRequest>();
    private static readonly Vector3[] regCorners = new Vector3[4];
    private IReadOnlyList<R0926RegularPlace> regItems;
    private R0926Regulars.ViewState regularView;
    private bool regularFocus;        // 「ㅇㅇㅇ님의 단골가게」를 보는 중 — 친구 · 보물찾기 없이 그 목록만
    private bool regDirty = true, regRefill;
    private string selectedRegular;
    private int regGen, regTick;
    private float nextRegRows;

    /// <summary>지금 단골가게 보기 모양인지 (플레이 시험)</summary>
    public bool RegularFocus => regularFocus;

    private bool HasRegularPins => R0926Regulars.MapItems.Count > 0;

    // ── 켜짐 · 꺼짐 ──────────────────────────────────────────
    private void RegularAwake()
    {
        if (regularPinTemplate != null) regularPinTemplate.SetActive(false);
    }

    private void RegularEnable()
    {
        R0926Regulars.Changed += OnRegularsChanged;
        R0926Regulars.ViewChanged += OnRegularView;
        regDirty = true;
        regularView = R0926Regulars.View;
        regularFocus = regularView != null;
        selectedRegular = null;
        if (regularFocus) restorePending = false;   // 보기 — 평소 보던 자리가 아니라 그 목록이 다 보이게 (RegularUpdate 가 맞춘다)
    }

    private void RegularDisable()
    {
        R0926Regulars.Changed -= OnRegularsChanged;
        R0926Regulars.ViewChanged -= OnRegularView;
        // 받은 사진을 모두 놓는다 — 다시 열면 보이는 것만 새로 받는다
        regGen++;
        var reqs = regRequests.ToArray();
        regRequests.Clear();
        foreach (var q in reqs) q.Abort();
        regLoading.Clear();
        regQueue.Clear();
        foreach (var pin in regPins)
        {
            if (pin.go == null) continue;
            ClearRegPhoto(pin.photo, pin.icon);
            pin.key = pin.photoKey = null;
        }
        foreach (var r in regRowPhotos)
        {
            if (r.photo != null) ClearRegPhoto(r.photo, r.icon);
            r.shown = false;
        }
        foreach (var e in regPics.Values) if (e.owned && e.tex != null) Destroy(e.tex);
        regPics.Clear();
    }

    private void RegularClear()
    {
        foreach (var pin in regPins) Kill(pin.go);
        regPins.Clear();
        regRowPhotos.Clear();
    }

    // 내 목록이 바뀌었다 (등록 · 해제 · 새로 받음 · 아이디가 바뀜)
    private void OnRegularsChanged()
    {
        regDirty = true;
        if (!loaded && !regularFocus) return;   // 친구 지도 답이 오면 그때 같이 그린다
        Refresh();
    }

    // 보기가 시작됐다 · 끝났다 · 보는 목록이 새로 왔다
    private void OnRegularView()
    {
        var v = R0926Regulars.View;
        bool now = v != null, same = ReferenceEquals(v, regularView);
        if (now && !regularFocus) SaveView();   // 보기로 들어간다 — 평소 보던 자리를 적어 둔다 (보기에서 움직인 자리는 적지 않는다)
        regDirty = true;
        regularView = v;
        if (!same)
        {
            regularFocus = now;
            selectedRegular = null;
            fitted = false;
            touched = false;
            restorePending = !now;   // 보기가 끝났다 — 평소 보던 자리로 (Update)
        }
        else if (now && !touched) fitted = false;   // 같은 목록이 새로 왔다 (등록 · 해제) — 손대지 않았으면 다시 맞춘다
        if (loaded || now) Refresh();
    }

    private void RegularUpdate()
    {
        R0926Regulars.Touch();   // 지도가 열려 있는 동안 — 내 목록이 오래됐으면 다시 받는다
        if (regularFocus && !fitted && !restorePending && viewport.rect.width > 1f)
        {
            // 보기 — 친구 지도 답을 기다리지 않고 그 목록이 다 보이게
            FitAll();
            fitted = true;
            Refresh();
        }
        if (Time.unscaledTime >= nextRegRows)
        {
            nextRegRows = Time.unscaledTime + 0.2f;
            UpdateRegRowPhotos();
        }
        while (regLoading.Count < regularPhotoLoads && regQueue.Count > 0)
        {
            string key = regQueue[regQueue.Count - 1];
            regQueue.RemoveAt(regQueue.Count - 1);
            StartRegLoad(key);
        }
    }

    // 지금 그릴 목록 — 바뀌었으면 지도 좌표를 다시 계산해 둔다 (핀 배치는 끌 때마다 돈다)
    private IReadOnlyList<R0926RegularPlace> RegItems
    {
        get
        {
            var items = R0926Regulars.MapItems;
            if (regDirty || !ReferenceEquals(items, regItems) || regNorm.Count != items.Count)
            {
                regDirty = false;
                regItems = items;
                regNorm.Clear();
                for (int i = 0; i < items.Count; i++) regNorm.Add(NormD(items[i].lat, items[i].lon));
                regRefill = true;
            }
            return items;
        }
    }

    private double RegularZoom(double level) =>
        Clip(Tiled ? tiles.ZoomForLevel(level, viewport.rect.width, Scale) : 64 * Math.Pow(2, level - SearchLevel), 1, MaxZoom);

    // 보기에서 처음 맞출 자리 — 그 목록의 모든 곳 (목록이 비었으면 내 자리)
    private void RegularFitPoints(List<D2> pts, Vector2 me)
    {
        var items = RegItems;
        for (int i = 0; i < items.Count; i++) pts.Add(regNorm[i]);
        if (pts.Count == 0 && me != Vector2.zero) pts.Add(NormD(me.x, me.y));
    }

    // ── 핀 ───────────────────────────────────────────────────
    private void LayoutRegulars(Vector2 v, bool force)
    {
        int used = 0;
        var items = regularPinTemplate != null ? RegItems : null;
        if (items != null && items.Count > 0)
        {
            if (regRefill) { regRefill = false; force = true; }
            // 화면과 그 둘레의 곳만 묶는다 (목록 순서대로 — 지도를 끌어도 묶음이 바뀌지 않게)
            regSeen.Clear();
            float margin = regularClusterRadius * 2f + 160f;
            for (int i = 0; i < items.Count; i++)
            {
                Vector2 q = ToView(regNorm[i]);
                if (q.x < -margin || q.y < -margin || q.x > v.x + margin || q.y > v.y + margin) continue;
                regSeen.Add((i, q));
            }
            float radius = regularClusterRadius;
            for (int pass = 0; ; pass++)
            {
                regGroups.Clear();
                float r2 = radius * radius;
                foreach (var (i, q) in regSeen)
                {
                    int hit = -1;
                    for (int g = 0; g < regGroups.Count; g++)
                        if ((regGroups[g].pos - q).sqrMagnitude < r2) { hit = g; break; }
                    if (hit < 0) { regGroups.Add(new RegGroup { pos = q, first = i, count = 1 }); continue; }
                    var grp = regGroups[hit];
                    grp.count++;
                    grp.pos = (grp.pos * (grp.count - 1) + q) / grp.count;
                    regGroups[hit] = grp;
                }
                if (regGroups.Count <= regularPinLimit || pass >= 3) break;
                radius *= 1.6f;   // 핀이 너무 많다 — 더 넓게 묶는다
            }
            foreach (var g in regGroups)
            {
                if (g.pos.x < -160f || g.pos.y < -160f || g.pos.x > v.x + 160f || g.pos.y > v.y + 160f) continue;
                if (used >= regularPinLimit) break;
                var pin = RegPinAt(used++);
                var p = items[g.first];
                if (force || pin.key != p.key) FillRegPin(pin, p);
                if (pin.count != g.count)
                {
                    pin.count = g.count;
                    bool many = g.count > 1;
                    if (pin.more != null && pin.more.activeSelf != many) pin.more.SetActive(many);
                    if (many && pin.moreText != null) pin.moreText.text = "+" + (g.count - 1);
                }
                pin.pos = g.pos;
                Place(pin.rt, g.pos);
                // 친구 핀 · 보물 상자 · 먼저 놓인 단골가게와 겹치면 이름표는 숨긴다 (사진은 그대로 눌린다)
                bool crowded = false;
                foreach (var t in labelTaken)
                    if (Mathf.Abs(t.x - g.pos.x) < 260f && Mathf.Abs(t.y - g.pos.y) < 110f) { crowded = true; break; }
                if (pin.nameBox != null && pin.nameBox.activeSelf == crowded) pin.nameBox.SetActive(!crowded);
                labelTaken.Add(g.pos);
            }
        }
        for (int i = used; i < regPins.Count; i++)
        {
            var pin = regPins[i];
            if (pin.go == null || !pin.go.activeSelf) continue;
            pin.go.SetActive(false);
            pin.key = pin.photoKey = null;   // 사진을 놓아도 되게 — 다시 켜질 때 새로 채운다
            pin.count = 0;
        }
    }

    private RegPin RegPinAt(int index)
    {
        while (regPins.Count <= index)
        {
            var go = Instantiate(regularPinTemplate, pinLayer);
            go.name = "_";
            go.transform.SetAsFirstSibling();   // 친구 · 보물 상자 · 내 위치보다 뒤
            var t = go.transform;
            var pin = new RegPin
            {
                go = go,
                rt = (RectTransform)t,
                photo = t.Find("Ring/Face/Photo")?.GetComponent<RawImage>(),
                icon = t.Find("Ring/Face/Icon")?.gameObject,
                nameBox = t.Find("Name")?.gameObject,
                name = t.Find("Name/Text")?.GetComponent<Text>(),
                more = t.Find("More")?.gameObject,
            };
            pin.moreText = pin.more != null ? pin.more.GetComponentInChildren<Text>(true) : null;
            var btn = go.GetComponent<Button>();
            if (btn != null) btn.onClick.AddListener(() => TapRegular(pin));
            regPins.Add(pin);
        }
        var found = regPins[index];
        if (!found.go.activeSelf) found.go.SetActive(true);
        return found;
    }

    private void FillRegPin(RegPin pin, R0926RegularPlace p)
    {
        pin.key = p.key;
        pin.place = p;
        pin.go.name = "Reg_" + p.key;
        if (pin.name != null) pin.name.text = Ellipsis(p.name ?? "", 12);
        pin.photoKey = p.PhotoKey(regularPhotoSize);
        SetRegPhoto(pin.photo, pin.icon, pin.photoKey);
    }

    // 핀 — 한 곳이면 그 장소의 정보 창, 묶음이면 그 자리를 키워 풀어 본다 (끝까지 키워도 겹치면 첫 곳)
    private void TapRegular(RegPin pin)
    {
        if (pin.place == null) return;
        if (pin.count > 1 && zoom < MaxZoom * 0.98)
        {
            StartAnim(ToNorm(pin.pos), Clip(zoom * regularClusterZoom, 1, MaxZoom));
            return;
        }
        OpenRegular(pin.place);
    }

    private void OpenRegular(R0926RegularPlace p)
    {
        if (p != null && R0926Regulars.I != null) R0926Regulars.I.OpenDetail(p);
    }

    // 목록의 단골가게 줄 — 그 자리로 지도를 옮기기만 (정보 창은 줄의 사진이나 지도의 핀을 눌러서)
    private void FocusRegular(R0926RegularPlace p)
    {
        selectedRegular = p.key;
        selectedId = null;
        selectedHunt = 0;
        Highlight();
        StartAnim(NormD(p.lat, p.lon), Math.Max(zoom, RegularZoom(regularFocusLevel)));
    }

    // ── 지도 아래 목록 ───────────────────────────────────────
    // focus — 「ㅇㅇㅇ님의 단골가게」: 그 목록만 (안내 줄에 곳 수). 평소 — 친구 · 보물찾기 아래 「단골가게 N」 제목과 가까운 곳들
    private void BuildRegularRows(bool focus)
    {
        regRowPhotos.Clear();
        var items = RegItems;
        Vector2 me = MyLatLon();
        bool here = me != Vector2.zero;
        int limit = Mathf.Min(items.Count, focus ? regularFocusRowLimit : regularRowLimit);
        if (focus && listHint != null)
        {
            int n = items.Count;
            listHint.gameObject.SetActive(true);
            listHint.text = n == 0 ? R0926Regulars.EmptyText
                : n > limit ? string.Format(L("가까운 {0}곳 · 전체 {1}곳은 목록에서", "Nearest {0} · all {1} in the list", "近い{0}件 · 全{1}件はリストで", "最近的{0}家 · 全部{1}家见列表", "{0} más cercanos · los {1} en la lista"), limit, n)
                : here && n > 1 ? string.Format(L("{0}곳 · 가까운 순", "{0} places · nearest first", "{0}件 · 近い順", "{0}家 · 由近到远", "{0} lugares · más cercanos primero"), n)
                : R0926Regulars.CountText(n);
        }
        if (rowTemplate == null || listContent == null || limit <= 0) return;

        regOrder.Clear();
        for (int i = 0; i < items.Count; i++) regOrder.Add((i, here ? KmTo(me, items[i].lat, items[i].lon) : 0f));
        if (here) regOrder.Sort((a, b) => a.km != b.km ? a.km.CompareTo(b.km) : a.i.CompareTo(b.i));
        if (!focus && sectionTemplate != null)
        {
            var head = Instantiate(sectionTemplate, listContent);
            head.name = "RegularSection";
            head.SetActive(true);
            var t = head.GetComponentInChildren<Text>(true);
            if (t != null) { t.text = R0926Regulars.Word + " " + items.Count; t.color = regularColor; }
            rows.Add(head);
        }
        for (int k = 0; k < limit; k++)
        {
            var p = items[regOrder[k].i];
            var go = Instantiate(rowTemplate, listContent);
            go.name = "RegRow_" + p.key;
            go.SetActive(true);
            go.transform.Find("Avatar")?.gameObject.SetActive(false);
            var icon = go.transform.Find("RegularIcon");
            if (icon != null)
            {
                icon.gameObject.SetActive(true);
                var photo = icon.Find("Ring/Face/Photo")?.GetComponent<RawImage>();
                if (photo != null)
                    regRowPhotos.Add(new RegRowPhoto { key = p.PhotoKey(regularPhotoSize), photo = photo, icon = icon.Find("Ring/Face/Icon")?.gameObject, rt = (RectTransform)icon });
                var face = icon.GetComponent<Button>();   // 동그란 사진은 정보 창
                if (face != null) { var place = p; face.onClick.AddListener(() => OpenRegular(place)); }
            }
            var name = go.transform.Find("Name")?.GetComponent<Text>();
            if (name != null) name.text = Ellipsis(p.name ?? "", 18);
            var sub = go.transform.Find("Sub")?.GetComponent<Text>();
            if (sub != null)
            {
                string tag = focus && p.mine ? L("직접 올린 장소", "Uploaded place", "投稿した場所", "上传的地点", "Lugar subido") : null;
                string dist = here ? Dist(regOrder[k].km, true) : null;
                sub.text = tag != null && dist != null ? tag + " · " + dist : tag ?? dist ?? R0926Regulars.Word;
            }
            var sel = go.transform.Find("Sel");
            if (sel != null) sel.gameObject.SetActive(p.key == selectedRegular);
            var btn = go.GetComponent<Button>();
            if (btn != null) { var place = p; btn.onClick.AddListener(() => FocusRegular(place)); }   // 줄은 그 자리로
            rows.Add(go);
        }
        nextRegRows = 0f;   // 보이는 줄의 사진을 곧바로
    }

    // 보이는 줄(위아래 한 화면까지)의 사진만 올린다 — 멀리 지나간 줄은 사진을 놓는다
    private void UpdateRegRowPhotos()
    {
        if (regRowPhotos.Count == 0 || listContent == null) return;
        var view = listContent.parent as RectTransform;
        if (view == null) return;
        view.GetWorldCorners(regCorners);
        float lo = regCorners[0].y, hi = regCorners[1].y, h = hi - lo;
        foreach (var r in regRowPhotos)
        {
            if (r.photo == null || r.rt == null) continue;
            r.rt.GetWorldCorners(regCorners);
            bool near = regCorners[1].y >= lo - h && regCorners[0].y <= hi + h;
            if (near && !r.shown) r.shown = SetRegPhoto(r.photo, r.icon, r.key);
            else if (!near && r.shown) { ClearRegPhoto(r.photo, r.icon); r.shown = false; }
        }
    }

    // ── 사진 ─────────────────────────────────────────────────
    // 받아 둔 사진 — 없으면 받을 줄에 세우고 null (앱 그림 "res:" 은 그 자리에서)
    private Texture2D RegTexture(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        if (regPics.TryGetValue(key, out var e)) { e.used = ++regTick; return e.tex; }
        if (key.StartsWith("res:", StringComparison.Ordinal))
        {
            var t = Resources.Load<Texture2D>(key.Substring(4));   // 함께 쓰는 에셋 — 지우지 않는다 (없으면 null 로 적어 다시 찾지 않는다)
            regPics[key] = new RegTex { tex = t, owned = false, used = ++regTick };
            return t;
        }
        if (regLoading.Contains(key) || regQueue.Contains(key)) return null;
        if (regFailed.TryGetValue(key, out float until) && Time.unscaledTime < until) return null;
        regQueue.Add(key);
        return null;
    }

    // 사진을 올린다 — 아직 없으면 가게 그림을 두고 false (받으면 RegLoaded 가 채운다)
    private bool SetRegPhoto(RawImage photo, GameObject icon, string key)
    {
        var tex = RegTexture(key);
        if (photo != null)
        {
            photo.texture = tex;
            photo.enabled = tex != null;
            if (tex != null)
            {
                bool res = key.StartsWith("res:", StringComparison.Ordinal);
                float w = Mathf.Max(1, tex.width), h = Mathf.Max(1, tex.height);
                photo.uvRect = res ? new Rect(0f, 0f, 1f, 1f)   // 분류 그림은 통째로 (줄여서)
                    : w > h ? new Rect((1f - h / w) * 0.5f, 0f, h / w, 1f) : new Rect(0f, (1f - w / h) * 0.5f, 1f, w / h);   // 사진은 가운데를 정사각형으로
                photo.rectTransform.localScale = Vector3.one * (res ? regularIconScale : 1f);
            }
        }
        if (icon != null && icon.activeSelf != (tex == null)) icon.SetActive(tex == null);
        return tex != null;
    }

    private static void ClearRegPhoto(RawImage photo, GameObject icon)
    {
        if (photo != null) { photo.texture = null; photo.enabled = false; }
        if (icon != null && !icon.activeSelf) icon.SetActive(true);
    }

    private void StartRegLoad(string key)
    {
        UnityWebRequest req = null;
        try
        {
            string url = key;
#if UNITY_EDITOR
            if (R0926PlaceRows.EditorPhotoUrl != null) url = R0926PlaceRows.EditorPhotoUrl(url);
#endif
            req = UnityWebRequestTexture.GetTexture(url, true);   // 읽기 전용 — CPU 쪽 사본을 남기지 않는다
            req.timeout = 15;
            regLoading.Add(key);
            regRequests.Add(req);
            int gen = regGen;
            var q = req;
            req.SendWebRequest().completed += _ => RegLoaded(key, q, gen);
        }
        catch (Exception)
        {
            // 주소가 이상하다 — 그 사진만 건너뛴다
            regLoading.Remove(key);
            if (req != null) { regRequests.Remove(req); req.Dispose(); }
            regFailed[key] = Time.unscaledTime + regularPhotoRetry;
        }
    }

    private void RegLoaded(string key, UnityWebRequest req, int gen)
    {
        regRequests.Remove(req);
        Texture2D tex = null;
        if (req.result == UnityWebRequest.Result.Success)
        {
            try { tex = DownloadHandlerTexture.GetContent(req); }
            catch (Exception) { tex = null; }
        }
        req.Dispose();
        if (this == null || gen != regGen) { if (tex != null) Destroy(tex); return; }   // 지도를 닫았다
        regLoading.Remove(key);
        if (tex == null) { regFailed[key] = Time.unscaledTime + regularPhotoRetry; return; }
        tex.wrapMode = TextureWrapMode.Clamp;
        if (regPics.TryGetValue(key, out var old) && old.owned && old.tex != null && old.tex != tex) Destroy(old.tex);
        regPics[key] = new RegTex { tex = tex, owned = true, used = ++regTick };
        foreach (var pin in regPins)
            if (pin.go != null && pin.go.activeSelf && pin.photoKey == key) SetRegPhoto(pin.photo, pin.icon, key);
        nextRegRows = 0f;   // 줄은 다음 프레임에 (보이는 줄만)
        TrimRegPics();
    }

    // 받아 둔 사진이 많으면 오래 안 쓴 것부터 놓는다 (켜진 핀 · 사진이 올라간 줄 것은 그대로)
    private void TrimRegPics()
    {
        if (regPics.Count <= regularPhotoCache) return;
        regKeep.Clear();
        foreach (var pin in regPins) if (pin.go != null && pin.go.activeSelf && pin.photoKey != null) regKeep.Add(pin.photoKey);
        foreach (var r in regRowPhotos) if (r.shown && r.key != null) regKeep.Add(r.key);
        var order = new List<KeyValuePair<string, RegTex>>(regPics);
        order.Sort((a, b) => a.Value.used.CompareTo(b.Value.used));
        foreach (var kv in order)
        {
            if (regPics.Count <= regularPhotoCache) break;
            if (regKeep.Contains(kv.Key)) continue;
            regPics.Remove(kv.Key);
            if (kv.Value.owned && kv.Value.tex != null) Destroy(kv.Value.tex);
        }
    }
}
