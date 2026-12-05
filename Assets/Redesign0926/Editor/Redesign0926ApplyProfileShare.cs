using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 내 프로필 오른쪽 위 「링크공유」 (R0926ProfileShare) — 11-30 대표님 「'프로필' 탭 우측상단 x버튼 없애고 '링크공유' 버튼으로 바꾸자」.
    /// X(CloseButton) 자리에 같은 유리색 알약(링크 그림 + 「링크공유」)을 두고, X 에는 CanvasGroup 을 달아 내 프로필에서만 투명 · 안 눌리게 한다.
    /// X 는 켜진 채라 뒤로가기 · 아래로 밀어 닫기 · 도크 X 는 그대로 닫는다. 크기 · 자리는 Inspector 에서 고칠 수 있다
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float ShareW = 330f, ShareH = 112f, ShareIcon = 52f, ShareGap = 14f;

        private static void ApplyProfileShare(Transform root, List<string> log)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var close = content != null ? content.Find("CloseButton") : null;
            var pm = Object.FindAnyObjectByType<ProfileManager>(FindObjectsInactive.Include);
            if (close == null || pm == null) { log.Add("링크공유: 프로필 X 또는 ProfileManager 없음"); return; }

            // X 와 같은 줄 — 오른쪽 끝을 X 오른쪽 끝에, 높이 가운데를 X 가운데에
            var crt = RT(close.gameObject);
            float right = crt.anchoredPosition.x + (1f - crt.pivot.x) * crt.sizeDelta.x;
            float midY = crt.anchoredPosition.y + (0.5f - crt.pivot.y) * crt.sizeDelta.y;
            var go = FindOrCreate(content, "ShareLink0926");
            go.transform.SetSiblingIndex(close.GetSiblingIndex() + 1);   // X 보다 나중에 그린다 — 같은 자리에서 누름을 먼저 받는다
            SetRect(RT(go), new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 0.5f), new Vector2(right, midY), new Vector2(ShareW, ShareH));
            Img(go, Spr("r0926_pill"), new Color(1, 1, 1, 0.12f), Image.Type.Sliced, 64f / (ShareH / 2f)).raycastTarget = true;
            var btn = Ensure<Button>(go);
            btn.transition = Selectable.Transition.ColorTint;
            var cb = btn.colors;
            cb.normalColor = Color.white; cb.highlightedColor = Color.white; cb.selectedColor = Color.white;
            cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
            btn.colors = cb;
            Ensure<UITouchForwarder>(go);   // 누르는 소리 (다른 버튼과 같게)

            // 링크 그림 + 글 — 가운데 한 묶음
            var row = FindOrCreate(go.transform, "Row0926");
            SetRect(RT(row), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ShareW - 48f, ShareH));
            var hl = Ensure<HorizontalLayoutGroup>(row);
            hl.childAlignment = TextAnchor.MiddleCenter;
            hl.spacing = ShareGap;
            hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            EditorUtility.SetDirty(hl);

            var ic = FindOrCreate(row.transform, "Icon0926");
            Img(ic, Spr("r0926_i_link"), Ink, Image.Type.Simple).raycastTarget = false;
            var icLe = Ensure<LayoutElement>(ic);
            icLe.preferredWidth = ShareIcon; icLe.preferredHeight = ShareIcon; icLe.minWidth = ShareIcon; icLe.minHeight = ShareIcon;
            EditorUtility.SetDirty(icLe);

            var lb = FindOrCreate(row.transform, "Label0926");
            var t = Txt(lb, "링크공유", 42, Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            EditorUtility.SetDirty(t);

            // X — 내 프로필에서 안 보이게만 (R0926ProfileShare.Refresh)
            var group = Ensure<CanvasGroup>(close.gameObject);
            group.alpha = 1f; group.blocksRaycasts = true; group.interactable = true;
            EditorUtility.SetDirty(group);

            var share = Ensure<R0926ProfileShare>(go);
            var so = new SerializedObject(share);
            so.FindProperty("button").objectReferenceValue = btn;
            so.FindProperty("closeGroup").objectReferenceValue = group;
            so.ApplyModifiedPropertiesWithoutUndo();
            ResetListeners(btn);
            UnityEventTools.AddPersistentListener(btn.onClick, share.Share);   // Inspector 에 보이게 — 코드로 따로 붙이지 않는다

            var pso = new SerializedObject(pm);
            pso.FindProperty("shareLink").objectReferenceValue = share;
            pso.ApplyModifiedPropertiesWithoutUndo();

            go.SetActive(false);   // 내 프로필을 그릴 때 켠다
            log.Add("링크공유: 프로필 X 자리 알약 · X 투명 처리 연결");
        }
    }
}
