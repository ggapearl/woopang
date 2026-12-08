using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v176: 12-08 대표님 「'내 가게' 버튼을 '프로필' 에서 '프로필 편집' 위에 '내 가게' 버튼을 하나 만들어서 거기서 페이지를 들어갈 수 있도록」 —
    /// 내 프로필 카드 「프로필 편집」 바로 위 MyShopButton0926 (같은 폭 · 같은 높이의 알약, 분홍 빛). 켜고 끄기 · 누름은 R0926MyShopButton (내 가게가 있을 때만).
    /// 카드 배치(R0926ProfileLayout) 항목 — 「프로필 편집」 항목 바로 앞. 꺼져 있으면 자리를 접는다.
    /// 프로필 카드 배치(Apply10 이 항목을 새로 깐다) · 가게(ApplyShop) 뒤에 돈다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float MyShopW = 1052f, MyShopH = 170f, MyShopGap = 60f;

        private static void ApplyMyShop(Transform root, List<string> log)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var bottom = content != null ? content.Find("BottomPanel") : null;
            var lay = content != null ? content.GetComponent<R0926ProfileLayout>() : null;
            var edit = bottom != null ? bottom.Find("EditProfileButton") : null;
            if (bottom == null || lay == null || edit == null) { log.Add("내 가게: 프로필 카드 · 「프로필 편집」 없음"); return; }
            var style = R0926ShopStyleIn(root);

            var btn = FindOrCreate(bottom, "MyShopButton0926");
            int ei = edit.GetSiblingIndex(), bi = btn.transform.GetSiblingIndex();
            btn.transform.SetSiblingIndex(bi < ei ? ei - 1 : ei);
            var bg = Img(btn, Spr("r0926_pill"), new Color(style.pink.r, style.pink.g, style.pink.b, 0.2f), Image.Type.Sliced, 64f / (MyShopH / 2f));
            bg.raycastTarget = true;
            RT(btn).sizeDelta = new Vector2(MyShopW, MyShopH);
            Ensure<R0926SkinIgnore>(btn);
            var b = Ensure<Button>(btn);
            b.transition = Selectable.Transition.ColorTint;
            b.targetGraphic = bg;
            EditorUtility.SetDirty(b);
            Ensure<UITouchForwarder>(btn);   // 누름 소리 — 「프로필 편집」과 같이
            var lb = FindOrCreate(btn.transform, "Label");
            Stretch(RT(lb));
            var lt = Txt(lb, "내 가게", 54, style.ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            lt.horizontalOverflow = HorizontalWrapMode.Overflow;
            lt.raycastTarget = false;
            btn.SetActive(false);

            var mb = Ensure<R0926MyShopButton>(content.gameObject);
            var so = new SerializedObject(mb);
            so.FindProperty("row").objectReferenceValue = btn;
            so.FindProperty("button").objectReferenceValue = b;
            so.FindProperty("label").objectReferenceValue = lt;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 카드 배치 — 「프로필 편집」 항목 바로 앞에 한 줄
            var lso = new SerializedObject(lay);
            var arr = lso.FindProperty("items");
            int at = -1, editAt = -1;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var o = arr.GetArrayElementAtIndex(i).FindPropertyRelative("rt").objectReferenceValue;
                if (o == RT(btn)) at = i;
                if (o == edit) editAt = i;
            }
            if (editAt < 0) { log.Add("내 가게: 카드 배치에 「프로필 편집」 항목 없음"); return; }
            if (at >= 0 && at != editAt - 1)
            {
                arr.DeleteArrayElementAtIndex(at);
                if (editAt > at) editAt--;
                at = -1;
            }
            if (at < 0) { arr.InsertArrayElementAtIndex(editAt); at = editAt; }
            var it = arr.GetArrayElementAtIndex(at);
            it.FindPropertyRelative("rt").objectReferenceValue = RT(btn);
            it.FindPropertyRelative("activeIf").objectReferenceValue = null;
            it.FindPropertyRelative("height").floatValue = MyShopH;
            it.FindPropertyRelative("width").floatValue = MyShopW;
            it.FindPropertyRelative("gapBefore").floatValue = MyShopGap;
            it.FindPropertyRelative("companion").objectReferenceValue = null;
            it.FindPropertyRelative("pair").objectReferenceValue = null;
            it.FindPropertyRelative("maxLines").intValue = 0;
            it.FindPropertyRelative("minFont").intValue = 0;
            it.FindPropertyRelative("tail").objectReferenceValue = null;
            lso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lay);
            log.Add("내 가게: 프로필 「프로필 편집」 위 버튼");
        }
    }
}
