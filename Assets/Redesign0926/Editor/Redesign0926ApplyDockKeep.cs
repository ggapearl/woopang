using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 하단 탭이 덮는 창 아래로 사라지지 않게 (R0926DockKeep) — 11-30 대표님 「메인사진 촬영할 때 '하단탭' 'x닫기' 버튼이 아예 사라지거든? …
    /// 이전에도 다른 창 발생했을 때 하단 탭버튼 사라지는 이슈 … 터치는 안되더라도 잘 위치하도록」
    ///  · 도크에 R0926DockKeep — 사진 자르기 · 사진 크게 보기가 열리면 도크와 창들의 도크 X 틀을 그 위로 올린다 (누름 없음)
    ///  · 도크 안 HeldX0926 — 추가 창이 자르기 · AR 미리보기에 가 있는 동안 추가 칸에 X '닫기' (누름 없음 · 모양은 추가 창 X 를 따라 그린다)
    /// 자르기 화면(ApplyCrop) · 사진 보기(ApplyChatPhoto) 가 만들어진 뒤에 부른다
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static readonly string[] DockKeepMirrors = { "ListPanel", "MessagePanel", "ChatRoomPanel", "UploadPage", "FullProfilePanel", "FollowPanel" };

        private static void ApplyDockKeep(Transform root, List<string> log)
        {
            var dock = Find(root, "Dock0926");
            var plus = Find(root, "PlusButton");
            var page = Find(root, "UploadPage");
            if (dock == null || plus == null || page == null) { log.Add("도크 유지: 도크 · + · 추가 창 없음"); return; }
            var xBtn = page.transform.Find("DockMirror0926/XButton_Upload");

            // 추가 칸 자리의 X '닫기' — 처음엔 꺼 둔다
            var held = FindOrCreate(dock.transform, "HeldX0926");
            held.transform.SetSiblingIndex(plus.transform.GetSiblingIndex() + 1);
            var hrt = RT(held);
            var prt = RT(plus);
            hrt.localScale = Vector3.one;
            SetRect(hrt, prt.anchorMin, prt.anchorMax, prt.pivot, prt.anchoredPosition, prt.sizeDelta);
            var icon = FindOrCreate(held.transform, "Icon0926");
            var iImg = Img(icon, Spr("r0926_i_close"), Ink, Image.Type.Simple);
            iImg.raycastTarget = false;
            SetRect(RT(icon), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, DockIconY), new Vector2(DockIcon, DockIcon));
            var lb = FindOrCreate(held.transform, "Label0926");
            var lText = Txt(lb, "닫기", DockLabel, Soft, TextAnchor.MiddleCenter, FontStyle.Bold);
            lText.raycastTarget = false;
            SetRect(RT(lb), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, DockLabelY), new Vector2(280, DockLabelBox));
            lb.SetActive(DockLabels);
            held.SetActive(false);

            var takers = new List<GameObject>();
            var crop = Find(root, "PhotoCrop0926");
            if (crop != null) takers.Add(crop);
            var preview = FindInScene<ARPreviewController>(root.gameObject);
            var pp = preview != null ? new SerializedObject(preview).FindProperty("previewPanel").objectReferenceValue as GameObject : null;
            if (pp != null) takers.Add(pp);
            else log.Add("도크 유지: AR 미리보기 카드 없음 — 자르기 동안만 X 를 지킨다");

            var mirrors = new List<RectTransform>();
            foreach (var n in DockKeepMirrors)
            {
                var p = Find(root, n);
                var m = p != null ? p.transform.Find("DockMirror0926") : null;
                if (m != null) mirrors.Add((RectTransform)m);
            }

            var keep = Ensure<R0926DockKeep>(dock);
            var so = new SerializedObject(keep);
            so.FindProperty("heldX").objectReferenceValue = hrt;
            so.FindProperty("heldIcon").objectReferenceValue = iImg;
            so.FindProperty("heldLabel").objectReferenceValue = lText;
            so.FindProperty("lookIcon").objectReferenceValue = xBtn != null ? xBtn.Find("Icon0926")?.GetComponent<Image>() : null;
            so.FindProperty("lookLabel").objectReferenceValue = xBtn != null ? xBtn.Find("Label0926")?.GetComponent<Text>() : null;
            so.FindProperty("plusSlot").objectReferenceValue = prt;
            so.FindProperty("page").objectReferenceValue = page;
            var tp = so.FindProperty("takers");
            tp.arraySize = takers.Count;
            for (int i = 0; i < takers.Count; i++) tp.GetArrayElementAtIndex(i).objectReferenceValue = takers[i];
            var mp = so.FindProperty("mirrors");
            mp.arraySize = mirrors.Count;
            for (int i = 0; i < mirrors.Count; i++) mp.GetArrayElementAtIndex(i).objectReferenceValue = mirrors[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(keep);
            log.Add($"dock keep ok (덮는 화면 {takers.Count} · X 틀 {mirrors.Count}{(xBtn == null ? " · 추가 창 X 없음" : "")})");
        }
    }
}
