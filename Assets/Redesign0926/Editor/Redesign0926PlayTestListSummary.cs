using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-10 대표님 「목록탭 … 리스트 상단에 'HD현대오일뱅크(주)' , '선익상사(주)' 이렇게 발생하는 이유가 뭐지? 광고야 뭐야 이거?? …
        //  해당 부분에 있어서 레이아웃이 살짝 짤리는데 잘 확인하고 발생할거면 제대로 발생하도록」
        //  · 까닭: 공공데이터 화장실 이름에 줄바꿈(「선익상사(주)⏎동자동주유소」) — 목록 글이 그 자리에서 쪼개져 회사 이름만 요약 칸에 뜨고 그 줄은 사라졌다
        //  · 이름은 한 줄로 (PlaceData.name · 가벼운 캐시) · 쪼개진 조각은 요약 칸에 올리지 않는다
        //  · 요약 칸은 목록과 겹치지 않고 글이 칸 안에 다 들어간다
        private static void PlanListSummary()
        {
            R0926PlaceRows rows = null;
            Text sum = null;
            RectTransform view = null;

            // 그려진 글자(잉크)의 위 · 아래 끝 — 칸 기준(로컬)
            bool Ink(out float lo, out float hi)
            {
                lo = float.MaxValue; hi = float.MinValue;
                var v = sum.cachedTextGenerator.verts;
                float ppu = Mathf.Max(0.01f, sum.pixelsPerUnit);
                for (int i = 0; i < v.Count; i++) { float y = v[i].position.y / ppu; if (y < lo) lo = y; if (y > hi) hi = y; }
                return v.Count > 0;
            }
            string Geom()
            {
                var srt = sum.rectTransform;
                var vc = new Vector3[4]; view.GetWorldCorners(vc);
                float viewTop = srt.InverseTransformPoint(vc[1]).y;
                var gen = sum.cachedTextGenerator;
                string ink = Ink(out float lo, out float hi) ? $"{lo:0}~{hi:0}" : "없음";
                return $"칸 {srt.rect.yMin:0}~{srt.rect.yMax:0} · 글자 {ink} · 목록 위 끝 {viewTop:0} · 보인 글자 {gen.characterCountVisible}/{gen.characterCount} · 줄 {gen.lineCount} · 「{sum.text}」 {sum.fontSize}px (맞춤 {sum.resizeTextForBestFit})";
            }
            // 글자가 칸 안 · 목록 위 끝보다 위 · 잘린 글자 없음
            bool Fits()
            {
                if (string.IsNullOrEmpty(sum.text)) return true;
                var srt = sum.rectTransform;
                var vc = new Vector3[4]; view.GetWorldCorners(vc);
                float viewTop = srt.InverseTransformPoint(vc[1]).y;
                if (!Ink(out float lo, out float hi)) return false;
                var gen = sum.cachedTextGenerator;
                int plain = System.Text.RegularExpressions.Regex.Replace(sum.text, "<[^>]+>", "").Replace(" ", "").Length;
                int drawn = gen.verts.Count / 4;
                return lo >= srt.rect.yMin - 2f && hi <= srt.rect.yMax + 2f && lo >= viewTop - 1f && drawn >= plain;
            }

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Check(() =>
            {
                var p = new PlaceData { name = "선익상사(주)\n동자동주유소" };
                var q = new PlaceData { name = "에이치디현대오일뱅크㈜ \r\n 직영강변현대주유소" };
                var j = Newtonsoft.Json.JsonConvert.DeserializeObject<PlaceData>("{\"id\":1,\"name\":\"교대역\\n3호선\"}");
                log.Add($"  한 줄: 「{p.name}」 · 「{q.name}」 · JSON 「{j.name}」 · 보통 이름 「{new PlaceData { name = "서울역" }.name}」");
                return p.name == "선익상사(주) 동자동주유소" && q.name == "에이치디현대오일뱅크㈜ 직영강변현대주유소" && j.name == "교대역 3호선" && PlaceData.OneLine("서울역") == "서울역";
            }, "장소 이름은 한 줄로 (줄바꿈 → 띄어쓰기 · 서버 JSON 도)");

            Wait(() => DataManager.Instance != null && DataManager.Instance.GetSpawnedObjects().Count > 0, 40f, "주변 장소가 AR 에 뜸");
            Sleep(1.5f);
            Do(() => Click("Dock0926/List_Button"));
            Sleep(2.5f);
            Do(() =>
            {
                rows = Object.FindAnyObjectByType<R0926PlaceRows>();
                foreach (var x in Object.FindObjectsByType<Text>(FindObjectsInactive.Include)) if (x.name == "Summary0926") { sum = x; break; }
                var sv = rows != null ? rows.GetComponentInParent<ScrollRect>(true) : null;
                view = sv != null ? sv.viewport : null;
            });
            Check(() => { if (rows == null || sum == null || view == null) return false; log.Add("  지금: " + Geom()); return Fits(); },
                "지금 목록: 요약 칸이 목록 위에 겹치지 않고 글이 칸 안에 다 보인다");
            Shot("listsum_live");

            // 쪼개진 장소 줄(옛 서버 · 다른 출처) — 요약 칸에 회사 이름이 뜨지 않는다
            Do(() => rows.EditorPreview("<color=#9C7AFF>선익상사(주)\n동자동주유소 - 146m</color>\n<color=#9C7AFF>서울역 - 230m</color>\n<color=#FFFFFF>서부지방법원 - 124m</color>\n\n우팡: 3\n공공데이터: 12\n공공교통: 4"));
            Sleep(0.3f);
            Check(() =>
            {
                log.Add("  쪼개진 줄: " + Geom());
                return !sum.text.Contains("선익상사") && !sum.text.Contains("동자동") && sum.text.Contains("공공데이터") && Fits();
            }, "이름이 쪼개져 와도 회사 이름이 요약 칸에 뜨지 않는다 (요약은 그대로 · 칸 안)");
            Shot("listsum_broken");

            // 진짜 안내 문구는 그대로 칸 안에
            Do(() => rows.EditorPreview("<color=#FFFFFF>서울역 - 230m</color>\n\n근처 축제를 아직 받는 중이에요"));
            Sleep(0.3f);
            Check(() => { log.Add("  안내: " + Geom()); return sum.text.Contains("축제") && Fits(); }, "안내 문구는 그대로 요약 칸에 — 목록과 겹치지 않고 다 보인다");
            Shot("listsum_notice");
            Do(() => rows.EditorPreviewClear());
            Do(() => Click("Dock0926/List_Button"));
            Sleep(0.6f);
        }
    }
}
