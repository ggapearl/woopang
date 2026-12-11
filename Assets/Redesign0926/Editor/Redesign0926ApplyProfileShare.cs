using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 내 프로필 오른쪽 위 공유 단추 (R0926ProfileShare) — 11-30 대표님 「'프로필' 탭 우측상단 x버튼 없애고 '링크공유' 버튼으로 바꾸자」.
    /// 12-05 대표님 「링크공유의 경우 한글로 저렇게 있지 않고 그냥 '공유이모지' 만 … '근처장소' 모달 발생할 때처럼 좌측상단에 x표시, 우측상단에 공유이모지 …
    /// x표시의 경우에도 프로필에 있는 거 말고 '근처장소' 모달에서 있는 걸로」 — 알약(링크 그림 + 「링크공유」) → 근처장소 창과 같은 동그라미 공유 단추,
    /// 프로필 X 도 근처장소 창의 X 와 같은 동그라미(옅은 원 + 테 + 흰 X). 내 프로필에선 X 가 왼쪽 위로 간다 (R0926ProfileShare.Refresh).
    /// X 는 켜진 채라 뒤로가기 · 아래로 밀어 닫기 · 도크 X 는 그대로 닫는다
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float ProfileCorner = 97f;   // 근처장소 창의 × · 공유 단추와 같은 자리 (카드 모서리에서)
        private const float ProfileGuideGap = 130f;    // 공유 가운데에서 길안내 가운데까지 (12-09 팔로우 자리 그대로)

        private static void ApplyProfileShare(Transform root, List<string> log)
        {
            var panel = Find(root, "FullProfilePanel");
            var content = panel != null ? panel.transform.Find("Content") : null;
            var close = content != null ? content.Find("CloseButton") : null;
            var pm = Object.FindAnyObjectByType<ProfileManager>(FindObjectsInactive.Include);
            if (close == null || pm == null) { log.Add("링크공유: 프로필 X 또는 ProfileManager 없음"); return; }

            // X — 근처장소 창의 × 와 같은 모양 · 자리 (오른쪽 위 — 내 프로필에선 R0926ProfileShare 가 왼쪽 위로 뒤집는다)
            var c = new Vector2(0.5f, 0.5f);
            SetRect(RT(close.gameObject), new Vector2(1, 1), new Vector2(1, 1), c, new Vector2(-ProfileCorner, -ProfileCorner), new Vector2(NearHit, NearHit));
            var hit = Img(close.gameObject, null, new Color(1, 1, 1, 0), Image.Type.Simple);
            hit.raycastTarget = true;
            hit.canvasRenderer.cullTransparentMesh = false;   // 투명해도 눌리게
            var cb0 = close.GetComponent<Button>();
            if (cb0 != null) { cb0.transition = Selectable.Transition.None; EditorUtility.SetDirty(cb0); }
            var disc = FindOrCreate(close, "Disc");
            disc.transform.SetSiblingIndex(0);
            SetRect(RT(disc), c, c, c, Vector2.zero, new Vector2(100, 100));
            Img(disc, Spr("r0926_circle"), new Color(1, 1, 1, 0.22f), Image.Type.Simple).raycastTarget = false;
            NearRing(disc.transform, 0.4f, 50f);
            var xIcon = close.Find("Icon0926");   // 그림은 Apply2 가 만든 것을 그대로 — 원 위에 흰 X
            if (xIcon != null)
            {
                xIcon.SetSiblingIndex(disc.transform.GetSiblingIndex() + 1);
                SetRect(RT(xIcon.gameObject), c, c, c, Vector2.zero, new Vector2(52, 52));
                var xi = xIcon.GetComponent<Image>();
                if (xi != null) { xi.color = Color.white; xi.preserveAspect = true; EditorUtility.SetDirty(xi); }
            }

            // 공유 단추 — 근처장소 창의 공유 단추와 같은 동그라미 (X 가 비운 오른쪽 위)
            var btn = NearButton(content, "ShareLink0926", new Vector2(1, 1), new Vector2(-ProfileCorner, -ProfileCorner), 100f, 0.22f, 0.4f, "r0926_i_share", 50f, 0f);
            var go = btn.gameObject;
            go.transform.SetSiblingIndex(close.GetSiblingIndex() + 1);   // X 보다 나중에 그린다 — 같은 자리에서 누름을 먼저 받는다
            var oldRow = go.transform.Find("Row0926");   // 예전 알약 안의 링크 그림 + 「링크공유」
            if (oldRow != null) Object.DestroyImmediate(oldRow.gameObject);
            Ensure<UITouchForwarder>(go);   // 누르는 소리 (다른 버튼과 같게)

            // X — 내 프로필에서 안 보이게만 (R0926ProfileShare.Refresh)
            var group = Ensure<CanvasGroup>(close.gameObject);
            group.alpha = 1f; group.blocksRaycasts = true; group.interactable = true;
            EditorUtility.SetDirty(group);

            // 길안내 동그라미 — 남의 프로필 · 위치공개 중인 사람만. 12-09 「팔로우버튼 (우측상단 / 공유버튼 좌측)」으로 만든 것을
            // 12-11 대표님 「'팔로우' 버튼은 길안내 버튼을 말한거였어 … 사용자의 경우에는 길안내 버튼이 없는 상태여서 그걸 만들어달라고 한거야」 — 길안내로 바꿈 (v184).
            // 공유와 같은 모양 · 공유 왼쪽 (가운데 사이 130 — 누르는 자리는 공유와 겹치지 않게 폭 110) · 그림은 장소 상세 「길안내」와 같은 화살표(오른쪽 위 45°)
            var oldFollow = content.Find("FollowTop0926");
            if (oldFollow != null) Object.DestroyImmediate(oldFollow.gameObject);
            var gb = NearButton(content, "GuideTop0926", new Vector2(1, 1), new Vector2(-ProfileCorner - ProfileGuideGap, -ProfileCorner), 100f, 0.22f, 0.4f, "r0926_i_navarrow", 50f, -45f);
            RT(gb.gameObject).sizeDelta = new Vector2((ProfileGuideGap - NearHit / 2f) * 2f, NearHit);   // 폭 110 — 오른쪽 끝이 공유 누르는 자리 왼쪽 끝과 맞닿는다
            gb.transform.SetSiblingIndex(go.transform.GetSiblingIndex());
            Ensure<UITouchForwarder>(gb.gameObject);
            var gIcon = gb.transform.Find("Disc/Icon") as RectTransform;
            if (gIcon != null) { gIcon.anchoredPosition = new Vector2(3.8f, 3.8f); EditorUtility.SetDirty(gIcon); }   // 45° 돌린 화살표의 눈 가운데를 원 가운데로 (장소 상세 4.9 × 50/64)

            var share = Ensure<R0926ProfileShare>(go);
            var so = new SerializedObject(share);
            so.FindProperty("button").objectReferenceValue = btn;
            so.FindProperty("closeGroup").objectReferenceValue = group;
            so.FindProperty("guide").objectReferenceValue = gb;
            so.ApplyModifiedPropertiesWithoutUndo();
            ResetListeners(btn);
            UnityEventTools.AddPersistentListener(btn.onClick, share.Share);   // Inspector 에 보이게 — 코드로 따로 붙이지 않는다
            ResetListeners(gb);
            UnityEventTools.AddPersistentListener(gb.onClick, share.Guide);
            gb.gameObject.SetActive(false);   // 위치공개 중인 남의 프로필일 때만 (R0926ProfileShare.ShowGuide)

            var pso = new SerializedObject(pm);
            pso.FindProperty("shareLink").objectReferenceValue = share;
            pso.ApplyModifiedPropertiesWithoutUndo();

            go.SetActive(false);   // 내 프로필을 그릴 때 켠다
            log.Add("링크공유: 프로필 왼쪽 위 X · 오른쪽 위 공유 동그라미 (근처장소 모달과 같은 모양) · 공유 왼쪽 길안내 동그라미 (남의 프로필 · 위치공개 중) 연결");
        }
    }
}
