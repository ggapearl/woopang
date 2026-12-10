using System;
using System.Collections;
using System.Collections.Generic;
using SimpleJSON;
using UnityEngine;

/// <summary>
/// 3D 모음 — 미리 만든 캐릭터(12-06 강아지 30견종 · 150개)를 서버에서 찾아 받는다 (/api/chars · server/chars_lib.py · 로그인해야 찾는다).
/// 12-10 대표님 「검색을 하고 만들기를 눌러도 다 비슷하게 나오는데 … 위에서 우리가 작업한 게 있을텐데 … 검색에 맞게 적절히 나오도록」
///  · Pick: 만들기(장소추가 · 정보수정 · 보물찾기)가 먼저 부른다 — 견종이 맞으면 가장 맞는 것부터 차례로(다시 만들기 = 다음 것),
///          「강아지」처럼 견종이 없으면 모음에서 골고루, 비었으면 아무거나. 못 찾으면 null → 폰 안에서 짓는다 (R0926AiCharacter)
///  · Search: 장소추가 「3D캐릭터」 고르기 창 — 목록(썸네일 · 이름)
///  · Load: GLB 를 받아 기기에 둔다 (R0926ChatPhoto 캐시 · 한 번 받은 것은 바로)
/// </summary>
public static class R0926CharLibrary
{
    public sealed class Item
    {
        public string Id, Label, Ko, Color, Pose, Glb, Thumb;
        public int Kb;
    }

    private static string lastPick;
    private static readonly System.Random luck = new System.Random();

    public static bool CanUse => R0926HuntApi.CanCall;

    /// <summary>q 로 찾는다 — done(목록 · 견종이 맞았나). 못 물으면 목록 null</summary>
    public static IEnumerator Search(string q, int n, Action<List<Item>, bool> done)
    {
        if (!CanUse) { done(null, false); yield break; }
        long code = 0;
        JSONNode j = null;
        yield return R0926HuntApi.Get("/api/chars?n=" + n + "&q=" + Uri.EscapeDataString((q ?? "").Trim()), (c, r) => { code = c; j = r; });
        if (code != 200 || j == null || !j["ok"].AsBool) { done(null, false); yield break; }
        var list = new List<Item>();
        foreach (JSONNode x in j["items"].AsArray)
        {
            string glb = x["glb"];
            if (string.IsNullOrEmpty(glb)) continue;
            list.Add(new Item
            {
                Id = x["id"], Label = x["label"], Ko = x["ko"], Color = x["color_ko"], Pose = x["pose_ko"],
                Glb = R0926HuntApi.Url(glb), Thumb = R0926HuntApi.Url(x["thumb"]), Kb = x["kb"].AsInt,
            });
        }
        done(list, j["breed"].AsBool);
    }

    /// <summary>모델 받기 — 기기에 둔 것이 있으면 그것 (GLB 가 아니면 null)</summary>
    public static IEnumerator Load(Item it, Action<byte[]> done)
    {
        if (it == null || string.IsNullOrEmpty(it.Glb)) { done(null); yield break; }
        byte[] bytes = null;
        yield return R0926ChatPhoto.Fetch(it.Glb, "ch_" + it.Id + "_" + it.Kb + ".glb", b => bytes = b);
        done(IsGlb(bytes) ? bytes : null);
    }

    /// <summary>만들기 — 요청에 맞는 캐릭터 하나 (Glb · Label · Character). 모음에 없으면 null</summary>
    public static IEnumerator Pick(string request, int variant, Action<R0926AiWork.Result> done)
    {
        List<Item> list = null;
        bool breed = false;
        yield return Search(request, 200, (l, b) => { list = l; breed = b; });
        if (list == null || list.Count == 0) { done(null); yield break; }

        Item it;
        if (breed) it = list[Mathf.Abs(variant) % list.Count];   // 가장 맞는 것부터 — 다시 만들기는 다음 것
        else
        {
            int i = luck.Next(list.Count);
            if (list.Count > 1 && list[i].Id == lastPick) i = (i + 1 + luck.Next(list.Count - 1)) % list.Count;   // 바로 전 것은 피한다
            it = list[i];
        }
        byte[] glb = null;
        yield return Load(it, b => glb = b);
        if (glb == null) { done(null); yield break; }
        lastPick = it.Id;
        done(new R0926AiWork.Result { Glb = glb, Label = it.Label, Style = R0926AiWork.Style.Character });
    }

    private static bool IsGlb(byte[] b) => b != null && b.Length > 20 && b[0] == (byte)'g' && b[1] == (byte)'l' && b[2] == (byte)'T' && b[3] == (byte)'F';
}
