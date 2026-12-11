using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 목록 쪽 맨 위 검색창 (R0926ListSearch) — 12-10 효딩쓰 전달 「목록 탭 맨 위에 검색창을 만들고 초성 검색(예: ㅎㄷㅇㄱ → 홍대입구)이 되게 해 주세요」.
    /// 제목줄(근처 장소 · 목록 | 지도 | 설정) 바로 아래 — 목록 쪽(ListPage0926) 안이라 지도 · 설정으로 넘기면 같이 옆으로 간다.
    /// 거리 막대 · 칩 · 요약 · 목록은 ListSearchBlock 만큼 아래로 (Redesign0926Apply 의 SliderBlock).
    /// 모양은 지도 좌표 검색칸 · 팔로우 검색칸과 같은 알약 (돋보기 · 흐린 안내 글 · 글이 있으면 × · 오른쪽 끝 마이크)
    /// 마이크 — 말로 찾기 (v183 · 12-11 대표님 「검색창 우측에 버튼 하나 만들어서 목소리가 바로 반영되어서 나오도록」 · R0926Voice)
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyListSearch(Transform root, List<string> log)
        {
            var sheet = Find(root, "Sheet0926");
            var page = sheet != null ? sheet.transform.Find(ListPage) : null;
            var slider = page != null ? page.Find("DistanceSliderUI") : null;
            if (page == null) { log.Add("목록 검색창: 목록 쪽(ListPage0926) 없음"); return; }
            var c = new Vector2(0.5f, 0.5f);

            // 12-11 대표님 「검색창 안내 글도 그렇고 사이즈도 그런데 다시 만들어봐」 — 틀(ListPage0926)을 풀었다 씌울 때 검색창이 다시 안 들어가
            // 적용할 때마다 시트에 하나씩 남았다(v180~181 에 4개 — 1.2.85 에 다섯 겹: 반투명 칸이 겹쳐 진해지고 안내 글이 겹쳐 보였다).
            // 시트 · 목록 쪽에 있는 것 가운데 하나만 목록 쪽에 두고 나머지는 지운다
            GameObject bar = null;
            var extra = new List<GameObject>();
            foreach (var parent in new[] { page, sheet.transform })
                foreach (Transform k in parent)
                    if (k.name == "ListSearch0926") { if (bar == null) bar = k.gameObject; else extra.Add(k.gameObject); }
            foreach (var e in extra) Object.DestroyImmediate(e);
            if (extra.Count > 0) log.Add("목록 검색창: 겹쳐 남아 있던 " + extra.Count + "개 지움");
            if (bar == null) bar = FindOrCreate(page, "ListSearch0926");
            if (bar.transform.parent != page) bar.transform.SetParent(page, false);
            bar.transform.SetSiblingIndex(slider != null ? slider.GetSiblingIndex() + 1 : 0);   // 거리 막대 칸(투명 · 높이에 검색창 자리 포함)보다 나중에 — 누름을 먼저 받는다
            SetRect(RT(bar), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, HeaderY - HeaderH - ListSearchTop), new Vector2(-SheetPad * 2, ListSearchH));
            Img(bar, Spr("r0926_pill"), new Color(1, 1, 1, 0.1f), Image.Type.Sliced, 64f / (ListSearchH / 2f)).raycastTarget = true;
            var group = Ensure<CanvasGroup>(bar);
            group.alpha = 1f; group.blocksRaycasts = true; group.interactable = true;
            EditorUtility.SetDirty(group);

            var icon = FindOrCreate(bar.transform, "Icon");
            SetRect(RT(icon), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(48, 48));
            Img(icon, Spr("r0926_i_search"), Muted, Image.Type.Simple).raycastTarget = false;

            const float ClearW = 92f, MicW = 92f;
            var field = FindOrCreate(bar.transform, "Input");
            var frt = RT(field);
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.pivot = c;
            frt.offsetMin = new Vector2(100, 4); frt.offsetMax = new Vector2(-(MicW + ClearW + 6), -4);
            EditorUtility.SetDirty(frt);
            var fImg = Img(field, null, new Color(0, 0, 0, 0), Image.Type.Simple);
            fImg.raycastTarget = true;
            var txt = FindOrCreate(field.transform, "Text");
            Stretch(RT(txt));
            var t = Txt(txt, "", 44, Ink, TextAnchor.MiddleLeft, FontStyle.Normal);
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = FindOrCreate(field.transform, "Placeholder");
            Stretch(RT(ph));
            // 12-11 짧게 · 입력 글(44)과 거의 같은 크기로 — 아주 좁은 폰에서만 34 까지 줄인다
            var pt = Txt(ph, "이름 · 초성으로 검색 (예: ㅎㄷㅇㄱ)", 42, Muted, TextAnchor.MiddleLeft, FontStyle.Normal);
            pt.horizontalOverflow = HorizontalWrapMode.Wrap;
            pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 34; pt.resizeTextMaxSize = 42;   // 좁은 폰에서도 한 줄
            var input = Ensure<InputField>(field);
            input.textComponent = t;
            input.placeholder = pt;
            input.targetGraphic = fImg;
            input.transition = Selectable.Transition.None;
            input.lineType = InputField.LineType.SingleLine;
            input.contentType = InputField.ContentType.Standard;
            input.characterLimit = 40;
            input.shouldHideMobileInput = true;   // 맨 위 칸 — 키보드에 가리지 않으니 칸 안에서 바로 (지도 좌표 검색칸과 같게)
            var nav = input.navigation; nav.mode = Navigation.Mode.None; input.navigation = nav;
            EditorUtility.SetDirty(input);

            var cb = FindOrCreate(bar.transform, "Clear");
            SetRect(RT(cb), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-(4 + MicW), 0), new Vector2(ClearW, ClearW));
            Img(cb, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var clear = Ensure<Button>(cb);
            clear.transition = Selectable.Transition.None;
            var cnav = clear.navigation; cnav.mode = Navigation.Mode.None; clear.navigation = cnav;
            EditorUtility.SetDirty(clear);
            var cg = FindOrCreate(cb.transform, "Glyph");
            SetRect(RT(cg), c, c, c, Vector2.zero, new Vector2(38, 38));
            Img(cg, Spr("r0926_i_close"), Soft, Image.Type.Simple).raycastTarget = false;
            Ensure<UITouchForwarder>(cb);
            cb.SetActive(false);   // 글이 있을 때만 (R0926ListSearch)

            // 마이크 — 맨 오른쪽. 듣는 동안 분홍 원(Ring)이 소리 크기만큼 커지고 마이크는 흰색 (R0926ListSearch.PaintVoice)
            var mb = FindOrCreate(bar.transform, "Mic");
            SetRect(RT(mb), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-4, 0), new Vector2(MicW, MicW));
            Img(mb, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var micBtn = Ensure<Button>(mb);
            micBtn.transition = Selectable.Transition.None;
            var mnav = micBtn.navigation; mnav.mode = Navigation.Mode.None; micBtn.navigation = mnav;
            EditorUtility.SetDirty(micBtn);
            var ring = FindOrCreate(mb.transform, "Ring");
            SetRect(RT(ring), c, c, c, Vector2.zero, new Vector2(76, 76));
            var ringImg = Img(ring, Spr("r0926_circle"), new Color(Pink.r, Pink.g, Pink.b, 0f), Image.Type.Simple);
            ringImg.raycastTarget = false;
            var mg = FindOrCreate(mb.transform, "Glyph");
            SetRect(RT(mg), c, c, c, Vector2.zero, new Vector2(46, 46));
            var mgImg = Img(mg, Spr("r0926_i_mic"), Muted, Image.Type.Simple);
            mgImg.raycastTarget = false;
            Ensure<UITouchForwarder>(mb);
            mb.SetActive(true);

            var ls = Ensure<R0926ListSearch>(bar);
            var so = new SerializedObject(ls);
            so.FindProperty("input").objectReferenceValue = input;
            so.FindProperty("clear").objectReferenceValue = clear;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("mic").objectReferenceValue = micBtn;
            so.FindProperty("micGlyph").objectReferenceValue = mgImg;
            so.FindProperty("micRing").objectReferenceValue = ringImg;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("목록 검색창: 제목줄 아래 · 높이 " + ListSearchH + " · 돋보기 · 「이름 · 초성으로 검색」 · × · 마이크(말로 찾기) — 거리 막대 · 칩 · 요약 · 목록은 " + ListSearchBlock + " 아래로");
        }
    }
}
