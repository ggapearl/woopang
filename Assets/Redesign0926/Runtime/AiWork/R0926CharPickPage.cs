using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 장소추가 ▸ 대표 사진 ▸ 「3D캐릭터」 — 미리 만든 3D 모음(R0926CharLibrary)에서 골라 바로 세운다.
/// 12-10 대표님 「'장소추가' 에서도 '사진 촬영 / 갤러리' 만 있는데 여기서 '3D캐릭터 추가' 버튼도 하나 만들어서 그냥 이렇게 우리가 미리 만들어둔 캐릭터를 추가할 수도 있도록」
/// 아래에서 올라오는 시트(가게 시트 틀 — 머리줄을 아래로 끌거나 위 틈을 누르면 닫힌다 · 뒤로가기). 위에 찾기 칸(견종 · 털색 · 자세), 아래 세 칸 격자
/// (정지 사진 + 자세 꼬리표 · 견종 · 털색). 처음엔 24개, 「더 보기」로 24개씩. 누르면 모델을 받아 닫고 picked 에 넘긴다.
/// </summary>
public class R0926CharPickPage : R0926ShopPage
{
    private const int PageSize = 24, Cols = 3;
    private const float TypeWait = 0.45f;

    private readonly Action<R0926CharLibrary.Item, byte[]> picked;
    private readonly List<R0926CharLibrary.Item> items = new List<R0926CharLibrary.Item>();
    private RectTransform grid, foot;
    private Text info;
    private string asked;            // 지금 목록을 받은 검색어 (null = 아직)
    private string typed = "";
    private float typedAt = -1f;
    private int shown, ticket;
    private bool fetching, loading, failed;

    /// <summary>시트를 연다 — 가게 시트가 없거나 로그인 전이면 false</summary>
    public static bool Open(Action<R0926CharLibrary.Item, byte[]> picked)
    {
        var host = R0926ShopSheet.I;
        if (host == null) { R0926ShopApi.Toast("지금은 3D 캐릭터를 열 수 없어요 — 잠시 뒤 다시 해 주세요"); return false; }
        if (R0926ShopSheet.Locked) return false;
        if (!R0926CharLibrary.CanUse) { R0926ShopApi.Toast("로그인하면 3D 캐릭터를 고를 수 있어요"); return false; }
        host.Push(new R0926CharPickPage(picked));
        return true;
    }

    private R0926CharPickPage(Action<R0926CharLibrary.Item, byte[]> picked) { this.picked = picked; }

    public override string Title => "3D 캐릭터";
    public override bool Rises => true;

    protected override void Build()
    {
        var input = R0926ShopUI.Input(Body, "견종 · 털색 · 자세로 찾기 (예: 흰 진돗개)", 30, typed, v => { typed = v ?? ""; typedAt = Time.unscaledTime; });
        input.name = "CharSearch";
        input.onEndEdit.AddListener(v => { typed = v ?? ""; typedAt = -1f; Fetch(); });
        info = Small(Body, "");
        info.name = "CharInfo";
        grid = R0926ShopUI.Make("CharGrid", Body);
        var g = grid.gameObject.AddComponent<GridLayoutGroup>();
        float w = (Root != null && Root.rect.width > 10f ? Root.rect.width : 1440f) - BodyPad * 2f;
        float gap = S.rowGap * 1.5f;
        float cell = Mathf.Floor((w - gap * (Cols - 1)) / Cols);
        g.cellSize = new Vector2(cell, cell + S.bodySize + S.smallSize + 44f);
        g.spacing = new Vector2(gap, S.gap);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = Cols;
        g.childAlignment = TextAnchor.UpperLeft;
        foot = R0926ShopUI.Make("CharFoot", Body);
        R0926ShopUI.Column(foot, 0f);
        Paint();
        if (asked == null) Fetch();
        Run(Watch());
    }

    // 글을 멈추고 잠깐 뒤에 찾는다 (한 글자마다 묻지 않게)
    private IEnumerator Watch()
    {
        while (!Closed)
        {
            if (typedAt > 0f && Time.unscaledTime - typedAt > TypeWait) { typedAt = -1f; Fetch(); }
            yield return null;
        }
    }

    private void Fetch()
    {
        string q = (typed ?? "").Trim();
        if (q == asked && !failed) return;
        int t = ++ticket;
        fetching = true;
        failed = false;
        Paint();
        Run(R0926CharLibrary.Search(q, 200, (list, breed) =>
        {
            if (t != ticket || Closed) return;
            fetching = false;
            items.Clear();
            if (list == null) failed = true;
            else items.AddRange(list);
            asked = q;
            shown = 0;
            Clear(grid);
            More();
        }));
    }

    private void More()
    {
        int end = Mathf.Min(items.Count, shown + PageSize);
        for (int i = shown; i < end; i++) Tile(items[i]);
        shown = end;
        Paint();
    }

    private void Paint()
    {
        if (info != null)
        {
            if (fetching && shown == 0) info.text = "찾는 중이에요";
            else if (failed) info.text = "목록을 받지 못했어요 — 인터넷을 확인하고 다시 찾아 주세요";
            else if (asked != null && items.Count == 0) info.text = "찾는 캐릭터가 없어요 — 견종(예: 푸들 · 진돗개 · 말티즈)으로 찾아보세요";
            else if (asked != null) info.text = (string.IsNullOrEmpty(asked) ? "미리 만든 캐릭터 " : "찾은 캐릭터 ") + items.Count + "개 — 누르면 이 자리에 세워요";
            else info.text = "";
        }
        if (foot == null) return;
        Clear(foot);
        if (failed) R0926ShopUI.Ghost(foot, "다시 찾기", S.sub, () => { failed = false; asked = null; Fetch(); }).name = "CharRetry";
        else if (shown < items.Count) R0926ShopUI.Ghost(foot, "더 보기 (" + (items.Count - shown) + ")", S.sub, More).name = "CharMore";
    }

    private void Tile(R0926CharLibrary.Item it)
    {
        var cell = R0926ShopUI.Make("Char_" + it.Id, grid);
        R0926ShopUI.Box(cell, S.card, S.cardRadius * 0.7f, true);
        var col = R0926ShopUI.Column(cell, 4f, 0f, 0f, 14f);
        col.childAlignment = TextAnchor.UpperCenter;

        float side = grid.GetComponent<GridLayoutGroup>().cellSize.x;
        var pic = R0926ShopUI.Thumb(cell, side, S.cardRadius * 0.7f, it.Ko, new Color(0.13f, 0.11f, 0.25f, 1f));
        Photo(pic, it.Thumb);
        if (!string.IsNullOrEmpty(it.Pose))
        {
            var tag = R0926ShopUI.Make("Pose", pic.transform.parent);
            tag.anchorMin = tag.anchorMax = tag.pivot = new Vector2(0f, 0f);
            tag.anchoredPosition = new Vector2(16f, 16f);
            tag.sizeDelta = new Vector2(it.Pose.Length * S.smallSize + 44f, S.smallSize + 22f);
            R0926ShopUI.Box(tag, new Color(0f, 0f, 0f, 0.55f), (S.smallSize + 22f) * 0.5f);
            var pt = R0926ShopUI.Label(tag, it.Pose, S.smallSize, S.ink, TextAnchor.MiddleCenter, false, FontStyle.Bold);
            R0926ShopUI.Stretch((RectTransform)pt.transform);
        }

        var name = R0926ShopUI.Label(cell, it.Ko, S.bodySize, S.ink, TextAnchor.MiddleCenter, false, FontStyle.Bold);
        Fit(name, S.bodySize);
        var color = R0926ShopUI.Label(cell, it.Color, S.smallSize, S.mute, TextAnchor.MiddleCenter, false);
        Fit(color, S.smallSize);
        R0926ShopUI.Tap(cell, () => Choose(it));
    }

    // 칸 폭에 한 줄로 — 넘치면 38 까지 줄인다 (앱 최소 글자)
    private static void Fit(Text t, int size)
    {
        t.resizeTextForBestFit = true;
        t.resizeTextMaxSize = size;
        t.resizeTextMinSize = Mathf.Min(size, 38);
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Truncate;
        R0926ShopUI.Size(t, -1f, size + 10f);
    }

    private void Choose(R0926CharLibrary.Item it)
    {
        if (loading || Closed) return;
        loading = true;
        Host.Busy("캐릭터를 불러오는 중이에요");
        Run(R0926CharLibrary.Load(it, glb =>
        {
            Host?.Unbusy();
            loading = false;
            if (Closed) return;
            if (glb == null) { R0926ShopApi.Toast("캐릭터를 받지 못했어요 — 잠시 뒤 다시 눌러 주세요"); return; }
            var cb = picked;
            Close();
            cb?.Invoke(it, glb);
        }));
    }

    protected override void Closing()
    {
        ticket++;
        if (loading) { Host?.Unbusy(); loading = false; }
    }
}
