using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v178: 12-10 대표님 「'장소추가' 에서도 '사진 촬영 / 갤러리' 만 있는데 여기서 '3D캐릭터 추가' 버튼도 하나 만들어서 그냥 이렇게 우리가 미리 만들어둔 캐릭터를 추가할 수도 있도록」 —
    /// 사진 고르기 시트(PhotoSourceDialog) 한 줄 큰 칸에 「3D캐릭터」 칸(CharacterButton)을 갤러리 칸과 같은 모양으로 둔다 (취소 앞).
    /// 평소엔 꺼 두고, 장소추가 대표 사진(CubeUploadManager.PickCharacter)이 Show 에 onCharacter 를 줄 때만 켜져 네 칸으로 나눈다 (PhotoSourceDialog.LayoutTiles).
    /// 누르면 R0926CharPickPage(3D 모음 고르기 시트). 사진 시트 모양(Apply3 SheetTile)이 정해진 뒤에 돈다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyCharPick(Transform root, List<string> log)
        {
            var dialogGo = Find(root, "PhotoSourceDialog");
            var dialog = dialogGo != null ? dialogGo.GetComponent<PhotoSourceDialog>() : null;
            var card = dialogGo != null ? Find(dialogGo.transform, "ContentCard") : null;
            var gallery = card != null ? Find(card.transform, "GalleryButton") : null;
            var cancel = card != null ? Find(card.transform, "CancelButton") : null;
            if (dialog == null || gallery == null || cancel == null) { log.Add("3D캐릭터 칸: 사진 고르기 시트 · 갤러리 · 취소 칸 없음"); return; }

            var row = gallery.transform.parent;
            var btn = row.Find("CharacterButton") != null ? row.Find("CharacterButton").gameObject : null;
            if (btn == null)
            {
                btn = Object.Instantiate(gallery, row, false);
                btn.name = "CharacterButton";
            }
            btn.transform.SetSiblingIndex(cancel.transform.GetSiblingIndex());   // 취소 바로 앞

            // 갤러리 칸에서 옮겨 온 글 — 이름표만 바꾸고, 그 글을 갤러리 말로 되돌리는 번역 부품은 뺀다 (새 문구는 한국어만 · 2.0.7)
            foreach (var l in btn.GetComponentsInChildren<R0926LocalizedText>(true)) Object.DestroyImmediate(l);
            var b = btn.GetComponent<Button>();
            if (b != null)
            {
                b.onClick = new Button.ButtonClickedEvent();   // 갤러리 칸에 저장된 누름이 따라오지 않게
                EditorUtility.SetDirty(b);
            }
            SheetTile(btn, 2, 4, "r0926_i_ai_char", Ink, null, false);
            foreach (var t in btn.GetComponentsInChildren<Text>(true))
            {
                t.text = "3D캐릭터";
                EditorUtility.SetDirty(t);
            }
            btn.SetActive(false);

            var so = new SerializedObject(dialog);
            so.FindProperty("characterButton").objectReferenceValue = b;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.Add("3D캐릭터 칸: 사진 고르기 시트에 「3D캐릭터」 (장소추가 대표 사진만)");
        }
    }
}
