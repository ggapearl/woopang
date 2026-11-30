using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 창 안에서 다른 것 위에 덮이는 화면 찾기 — 물방울 · 네온 모드에선 창 안 「쪽」 바탕을 그리지 않고(R0926WindowFill Page)
    /// 짙은 상자 바탕은 반투명(Box · 물방울)이라 밑의 것이 비친다.
    /// 11-30 대표님 「이렇게 겹쳐서 보이는 이슈가 곳곳에 있는데 전체적으로 다 확인해서 이런 일이 없도록」 — 결과는 Temp/page_audit.txt
    /// 대상: 창 안에서 처음엔 꺼져 있다가 켜지는 것 중 창의 40% 이상을 덮고, 앞 형제(먼저 그려지는 것) 위에 겹치는 것
    /// </summary>
    public static class Redesign0926AuditPages
    {
        private static readonly string[] BoxSprites = { "square", "Square_Sero_white", "UISprite", "Background" };
        private static readonly Vector3[] wc = new Vector3[4];

        [MenuItem("WOOPANG/Redesign0926/쪽 겹침 점검")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var wins = Object.FindObjectsByType<R0926WindowSkin>(FindObjectsInactive.Include);
            int n = 0;
            foreach (var w in wins)
            {
                if (w.SkinKind != R0926WindowSkin.Kind.Window) continue;
                var wimg = w.GetComponent<Image>();
                if (wimg == null) continue;
                Rect wr = World((RectTransform)w.transform);
                foreach (var t in w.GetComponentsInChildren<RectTransform>(true))
                {
                    if (t == w.transform || t.gameObject.activeSelf || t.parent == null) continue;   // 처음엔 꺼진 것만 (켜졌다 꺼지는 겹침 화면)
                    if (Inner(t, w)) continue;
                    Rect pr = World(t);
                    if (pr.width * pr.height < 0.4f * wr.width * wr.height) continue;
                    var under = new List<string>();
                    for (int i = 0; i < t.GetSiblingIndex(); i++)
                    {
                        var s = (RectTransform)t.parent.GetChild(i);
                        if (!s.gameObject.activeSelf || s.GetComponentInChildren<Graphic>(false) == null) continue;
                        if (!World(s).Overlaps(pr)) continue;
                        under.Add(s.name);
                    }
                    if (under.Count == 0) continue;
                    string bg = Bg(t, w, wimg.color, wr);
                    n++;
                    var comps = new List<string>();
                    foreach (var c in t.GetComponents<MonoBehaviour>()) if (c != null && !(c is Graphic) && !(c is BaseMeshEffect)) comps.Add(c.GetType().Name);
                    sb.AppendLine($"[{w.name}] {Path(t, w.transform)} · 바탕 {bg} · 부품 {string.Join(",", comps)}");
                    sb.AppendLine($"    밑에 깔린 것: {string.Join(" · ", under)}");
                }
            }
            sb.Insert(0, $"겹침 후보 {n}\n");
            var path = System.IO.Path.Combine(Application.dataPath, "../Temp/page_audit.txt");
            File.WriteAllText(path, sb.ToString());
            Debug.Log($"쪽 겹침 점검: 후보 {n} → Temp/page_audit.txt");
        }

        // 안쪽 창(제 모양을 스스로 그린다) · 따로 둔 것 아래는 창 바탕 규칙이 안 걸린다
        private static bool Inner(Transform t, R0926WindowSkin owner)
        {
            for (var p = t; p != null && p != owner.transform; p = p.parent)
            {
                if (p.TryGetComponent<R0926WindowSkin>(out var inner) && inner.SkinKind == R0926WindowSkin.Kind.Window) return true;
                if (p.GetComponent<R0926SkinIgnore>() != null || p.GetComponent<R0926Glass>() != null) return true;
            }
            return false;
        }

        // 물방울 · 네온 모드에서 이 화면 바탕이 어떻게 보이나 — 「없음」 · 「반투명」이면 밑이 비친다
        private static string Bg(Transform t, R0926WindowSkin owner, Color wcol, Rect wr)
        {
            var im = t.GetComponent<Image>();
            if (im == null || !im.enabled) return "없음(그림 없음)";
            if (im.GetComponent<R0926WindowSkin>() != null) return "제 창 모양";
            var c = im.color;
            if (c.a < 0.5f) return $"옅음({c.a:0.00})";
            var sp = im.sprite;
            string sn = sp != null ? sp.name : "";
            bool boxLike = sp == null || im.type == Image.Type.Sliced || im.type == Image.Type.Tiled || System.Array.IndexOf(BoxSprites, sn) >= 0;
            if (!boxLike || im.type == Image.Type.Filled) return "그림";
            Rect r = World(im.rectTransform);
            bool page = c.a >= 0.9f && Mathf.Abs(c.r - wcol.r) + Mathf.Abs(c.g - wcol.g) + Mathf.Abs(c.b - wcol.b) < 0.05f
                        && r.width >= 0.6f * wr.width && r.height >= 0.4f * wr.height && im.GetComponent<Mask>() == null;
            if (page) return "없음(쪽 — 창 바탕이 대신)";
            if (im.GetComponentInParent<R0926KeepSolid>(true) != null) return "불투명(KeepSolid)";
            return $"반투명(물방울 상자 · 원래 알파 {c.a:0.00})";
        }

        private static Rect World(RectTransform rt)
        {
            rt.GetWorldCorners(wc);
            return Rect.MinMaxRect(wc[0].x, wc[0].y, wc[2].x, wc[2].y);
        }

        private static string Path(Transform t, Transform stop)
        {
            var parts = new List<string>();
            for (; t != null && t != stop; t = t.parent) parts.Insert(0, t.name);
            return string.Join("/", parts);
        }
    }
}
