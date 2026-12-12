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
    /// 글 치기 — 키보드 위 입력줄 (v185 · 12-11 대표님 「리스트에서 검색하는 거 … textinputfield 가 옛날걸로 적용되서 아주 작거든? … 지금 텍스트 다른 데에서 입력하는 사이즈로」)
    ///  · 목록 창(ListPanel)에 장소 추가 · 프로필 편집과 같은 키보드 위 입력줄(UploadInputMirror · 칸 160 · 글 64)을 두고, 검색칸을 누르면 그 줄로 친다 — 친 글은 검색칸으로 바로 옮겨져 목록이 따라 걸러진다.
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

            // 12-13 대표님 「야 너무 키웠다. '장소추가' 에서 장소이름 보이는 정도면 돼」 — 칸 · 글 · 안내 글은 장소 이름 칸 값(NameFieldH · NameFieldFont · NameFieldHintFont)
            //  · 「마이크 버튼 ㅇ너무 우측에 있고 좀 작은데 사이즈 더 키워주고 살짝 왼쪽으로」 — 장소 이름 칸 마이크와 같은 FieldMic 값 (오른쪽 끝에서 22 안쪽 · 그림 80)
            const float ClearW = 100f, MicW = FieldMicBox, SearchIconX = 34f, SearchIcon = 58f;
            var icon = FindOrCreate(bar.transform, "Icon");
            SetRect(RT(icon), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(SearchIconX, 0), new Vector2(SearchIcon, SearchIcon));   // 12-13 대표님 「너무 키웠다」 — 돋보기 68 → 58 (칸 140 에 맞게)
            Img(icon, Spr("r0926_i_search"), Muted, Image.Type.Simple).raycastTarget = false;

            var field = FindOrCreate(bar.transform, "Input");
            var frt = RT(field);
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.pivot = c;
            frt.offsetMin = new Vector2(SearchIconX + SearchIcon + 18, 4); frt.offsetMax = new Vector2(-(FieldMicRight + MicW + ClearW + 2), -4);
            EditorUtility.SetDirty(frt);
            var fImg = Img(field, null, new Color(0, 0, 0, 0), Image.Type.Simple);
            fImg.raycastTarget = true;
            var txt = FindOrCreate(field.transform, "Text");
            Stretch(RT(txt));
            var t = Txt(txt, "", NameFieldFont, Ink, TextAnchor.MiddleLeft, FontStyle.Normal);   // 12-13 — 칸 140 · 글 48 (장소 추가 이름 칸과 같은 값)
            t.supportRichText = false;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var ph = FindOrCreate(field.transform, "Placeholder");
            Stretch(RT(ph));
            // 12-11 짧게 · 안내 글은 장소 이름 칸 안내 글과 같은 44 — 아주 좁은 폰에서만 36 까지 줄인다
            var pt = Txt(ph, "이름 · 초성으로 검색 (예: ㅎㄷㅇㄱ)", NameFieldHintFont, Muted, TextAnchor.MiddleLeft, FontStyle.Normal);
            pt.horizontalOverflow = HorizontalWrapMode.Wrap;
            pt.resizeTextForBestFit = true; pt.resizeTextMinSize = 36; pt.resizeTextMaxSize = NameFieldHintFont;   // 좁은 폰에서도 한 줄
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
            SetRect(RT(cb), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-(FieldMicRight + MicW), 0), new Vector2(ClearW, ClearW));
            Img(cb, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var clear = Ensure<Button>(cb);
            clear.transition = Selectable.Transition.None;
            var cnav = clear.navigation; cnav.mode = Navigation.Mode.None; clear.navigation = cnav;
            EditorUtility.SetDirty(clear);
            var cg = FindOrCreate(cb.transform, "Glyph");
            SetRect(RT(cg), c, c, c, Vector2.zero, new Vector2(44, 44));   // × 44 (칸 140 에 맞게)
            Img(cg, Spr("r0926_i_close"), Soft, Image.Type.Simple).raycastTarget = false;
            Ensure<UITouchForwarder>(cb);
            cb.SetActive(false);   // 글이 있을 때만 (R0926ListSearch)

            // 마이크 — 맨 오른쪽. 듣는 동안 분홍 원(Ring)이 소리 크기만큼 커지고 마이크는 흰색 (R0926ListSearch.PaintVoice)
            var mb = FindOrCreate(bar.transform, "Mic");
            SetRect(RT(mb), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-FieldMicRight, 0), new Vector2(MicW, MicW));
            Img(mb, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = true;
            var micBtn = Ensure<Button>(mb);
            micBtn.transition = Selectable.Transition.None;
            var mnav = micBtn.navigation; mnav.mode = Navigation.Mode.None; micBtn.navigation = mnav;
            EditorUtility.SetDirty(micBtn);
            var ring = FindOrCreate(mb.transform, "Ring");
            SetRect(RT(ring), c, c, c, Vector2.zero, new Vector2(FieldMicRing, FieldMicRing));
            var ringImg = Img(ring, Spr("r0926_circle"), new Color(Pink.r, Pink.g, Pink.b, 0f), Image.Type.Simple);
            ringImg.raycastTarget = false;
            var mg = FindOrCreate(mb.transform, "Glyph");
            SetRect(RT(mg), c, c, c, Vector2.zero, new Vector2(FieldMicGlyph, FieldMicGlyph));   // 마이크 그림 80 (장소 이름 칸 마이크와 같게)
            var mgImg = Img(mg, Spr("r0926_i_mic"), Muted, Image.Type.Simple);
            mgImg.preserveAspect = true;
            mgImg.raycastTarget = false;
            Ensure<UITouchForwarder>(mb);
            mb.SetActive(true);

            var mirror = ListSearchMirror(root, input, log);

            var ls = Ensure<R0926ListSearch>(bar);
            var so = new SerializedObject(ls);
            so.FindProperty("input").objectReferenceValue = input;
            so.FindProperty("clear").objectReferenceValue = clear;
            so.FindProperty("group").objectReferenceValue = group;
            so.FindProperty("mic").objectReferenceValue = micBtn;
            so.FindProperty("micGlyph").objectReferenceValue = mgImg;
            so.FindProperty("micRing").objectReferenceValue = ringImg;
            so.FindProperty("mirror").objectReferenceValue = mirror;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("목록 검색창: 제목줄 아래 · 높이 " + ListSearchH + " · 돋보기 · 「이름 · 초성으로 검색」 · × · 마이크(말로 찾기) · 누르면 키보드 위 입력줄" + (mirror != null ? "" : "(없음)") + " — 거리 막대 · 칩 · 요약 · 목록은 " + ListSearchBlock + " 아래로");
        }

        // 목록 창의 키보드 위 입력줄 — 줄 자체는 목록 창(ListPanel)의 자식 'UploadInputMirror' (틀 Clip0926 밖 — 틀이 자르지 않게 · 장소 추가 창과 같은 자리 잡기)
        private static UploadInputMirror ListSearchMirror(Transform root, InputField input, List<string> log)
        {
            var panel = Find(root, "ListPanel");
            if (panel == null || input == null) { log.Add("목록 검색창: 목록 창 · 칸 없음 — 키보드 위 입력줄 못 붙임"); return null; }
            var mbar = panel.transform.Find("UploadInputMirror");
            if (mbar == null)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UploadInputMirror.prefab");
                if (prefab != null)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, panel.transform);
                    inst.name = "UploadInputMirror";
                    mbar = inst.transform;
                }
            }
            if (mbar == null) { log.Add("목록 검색창: 입력줄 프리팹 없음"); return null; }
            mbar.SetAsLastSibling();
            mbar.gameObject.SetActive(false);
            var m = Ensure<UploadInputMirror>(panel);
            var mso = new SerializedObject(m);
            SetArray(mso.FindProperty("sourceInputs"), new[] { input });   // 검색칸 하나만 (지도 좌표 · 친구 검색칸은 칸 안에서 그대로)
            // 장소 추가 창의 입력줄과 같은 설정으로
            var page = Find(root, "UploadPage");
            var refM = page != null ? page.GetComponent<UploadInputMirror>() : null;
            if (refM != null)
            {
                var rso = new SerializedObject(refM);
                foreach (var p in new[] { "keyboardTopPadding", "lerpSpeed", "createBackdrop", "fillUnderBar" })
                {
                    var src = rso.FindProperty(p);
                    if (src != null && mso.FindProperty(p) != null) mso.CopyFromSerializedProperty(src);
                }
            }
            mso.ApplyModifiedPropertiesWithoutUndo();
            InputBar(mbar.gameObject, "TextInput", "SendButton", true, log);
            WireMirror(m, mbar, log);
            // 지금 쓰는 칸 테두리 · 쓸어내려 키보드 내리기 — 입력줄 목록은 ApplyReadable 이 앞에서 모았다 → 여기서 더한다
            foreach (var host in new MonoBehaviour[] { root.GetComponent<R0926InputFocus>(), root.GetComponent<R0926KeyboardSwipe>() })
            {
                if (host == null) continue;
                var hso = new SerializedObject(host);
                var arr = hso.FindProperty("mirrors");
                if (arr == null) continue;
                bool has = false;
                for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == m) has = true;
                if (has) continue;
                arr.arraySize++;
                arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = m;
                hso.ApplyModifiedPropertiesWithoutUndo();
            }
            return m;
        }
    }
}
