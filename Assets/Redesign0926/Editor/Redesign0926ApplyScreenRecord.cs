using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v177: 12-10 대표님 「'프로필' 탭에서 '로그아웃' 좌측에 '화면녹화' 버튼을 하나 넣어서 화면녹화를 자연스럽게 할 수 있도록」 —
    /// 내 프로필 카드 맨 아래 줄을 「● 화면녹화 | 로그아웃」 두 칸으로 (R0926ProfileLayout 로그아웃 항목 → 화면녹화 + 나란히 로그아웃).
    /// 글 모양은 로그아웃과 같게(옅은 글 · 굵게), 글 왼쪽에 작은 빨간 점. 누름은 ProfileManager.screenRecordButton → R0926ScreenRecord.
    /// 프로필 카드 배치(Apply10)가 항목을 새로 깐 뒤에 돈다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float RecordRowW = 820f, RecordDot = 22f;
        private static readonly Color RecordDotColor = new Color(1f, 0.33f, 0.4f, 1f);

        private static void ApplyScreenRecord(Transform root, List<string> log)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var bottom = content != null ? content.Find("BottomPanel") : null;
            var lay = content != null ? content.GetComponent<R0926ProfileLayout>() : null;
            var logout = bottom != null ? bottom.Find("LogoutButton") : null;
            if (bottom == null || lay == null || logout == null) { log.Add("화면녹화: 프로필 카드 · 로그아웃 없음"); return; }
            var logoutText = logout.GetComponentInChildren<Text>(true);

            var btn = FindOrCreate(bottom, "ScreenRecordButton0926");
            int li = logout.GetSiblingIndex(), bi = btn.transform.GetSiblingIndex();
            btn.transform.SetSiblingIndex(bi < li ? li - 1 : li);
            var hit = Img(btn, null, new Color(1, 1, 1, 0), Image.Type.Simple);
            hit.raycastTarget = true;
            var lrt = (RectTransform)logout;
            RT(btn).anchorMin = lrt.anchorMin; RT(btn).anchorMax = lrt.anchorMax; RT(btn).pivot = lrt.pivot;
            RT(btn).sizeDelta = lrt.sizeDelta;
            RT(btn).localScale = Vector3.one;
            var b = Ensure<Button>(btn);
            b.transition = Selectable.Transition.None;
            b.targetGraphic = hit;
            EditorUtility.SetDirty(b);
            Ensure<UITouchForwarder>(btn);   // 누름 소리 — 다른 프로필 버튼과 같이

            var lb = FindOrCreate(btn.transform, "Label");
            Stretch(RT(lb));
            var lt = Txt(lb, "화면녹화", logoutText != null ? logoutText.fontSize : 50, logoutText != null ? logoutText.color : Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            if (logoutText != null && logoutText.font != null) lt.font = logoutText.font;
            lt.horizontalOverflow = HorizontalWrapMode.Overflow;
            lt.raycastTarget = false;
            var dot = FindOrCreate(btn.transform, "Dot");
            SetRect(RT(dot), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(RecordDot, RecordDot));
            var di = Img(dot, Spr("r0926_pill"), RecordDotColor, Image.Type.Sliced, 64f / (RecordDot / 2f));
            di.raycastTarget = false;

            var rb = Ensure<R0926ScreenRecordButton>(btn);
            var rso = new SerializedObject(rb);
            rso.FindProperty("label").objectReferenceValue = lt;
            rso.FindProperty("dot").objectReferenceValue = RT(dot);
            rso.ApplyModifiedPropertiesWithoutUndo();
            btn.SetActive(logout.gameObject.activeSelf);

            var pm = Object.FindAnyObjectByType<ProfileManager>(FindObjectsInactive.Include);
            if (pm != null)
            {
                var pso = new SerializedObject(pm);
                pso.FindProperty("screenRecordButton").objectReferenceValue = b;
                pso.ApplyModifiedPropertiesWithoutUndo();
            }

            // 카드 배치 — 로그아웃 항목을 「화면녹화 + 나란히 로그아웃」으로
            var lso = new SerializedObject(lay);
            var arr = lso.FindProperty("items");
            int at = -1;
            for (int i = 0; i < arr.arraySize; i++)
            {
                var o = arr.GetArrayElementAtIndex(i).FindPropertyRelative("rt").objectReferenceValue;
                if (o == lrt || o == RT(btn)) { at = i; break; }
            }
            if (at < 0) { log.Add("화면녹화: 카드 배치에 로그아웃 항목 없음"); return; }
            var it = arr.GetArrayElementAtIndex(at);
            it.FindPropertyRelative("rt").objectReferenceValue = RT(btn);
            it.FindPropertyRelative("activeIf").objectReferenceValue = null;
            it.FindPropertyRelative("width").floatValue = RecordRowW;
            it.FindPropertyRelative("pair").objectReferenceValue = lrt;
            lso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(lay);
            log.Add("화면녹화: 프로필 「● 화면녹화 | 로그아웃」");
        }
    }
}
