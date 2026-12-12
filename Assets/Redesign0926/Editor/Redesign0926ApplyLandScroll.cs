using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v188: 12-12 대표님 「모델추가, 보물찾기 등도 현재 가로화면 작동 안되도록 되어잇는데 그냥 가로화면에서도 사용할 수 있도록 해줘. 레이아웃 잘 정리해서」 ·
    /// 「좌우측 화면 확대되는 폴더블 폰의 경우에도 대응」 — 장소 추가 · 3D 모델 추가 · 정보 수정 카드에 넘겨 보는 판(R0926LandScroll).
    /// 카드가 칸 높이보다 낮을 때(가로 · 펼친 폴더블 · 16:9 폰)만 판이 위아래로 넘어가고, 넉넉하면(보통 세로 폰) 예전 그대로다.
    /// 가로 자리(추가 시트 왼쪽 열 · 정보 수정 가운데)와 '세로로 돌려 주세요' 안내 빼기는 가로 배치(Apply4) 쪽.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void LandScroll(Transform root, List<string> log)
        {
            var page = Find(root, "UploadPage");
            var fix = Find(root, "Fixpage");
            string[] upHeads = { "TITLE", "Seg0926", "Grab0926" };
            int done = 0;
            // 판 높이 — 맨 아래 칸(인스타그램 · 정보 수정은 계정 칸) 아래 40 + 「등록하기」(아래 48 · 높이 150)
            foreach (var (host, cardName, height, head, heads) in new (GameObject, string, float, float, string[])[]
            {
                (page, "CubeUploadPage", 2460f, 250f, upHeads),     // 탭(Seg0926) 아래 -240 · 첫 칸 -276
                (page, "ModelUploadPage", 2460f, 250f, upHeads),
                (fix, "FixUploadPage", 2430f, 150f, new[] { "TITLE", "XButton_FixUpload", "Grab0926", "FixAi0926" }),   // 제목 아래 -128 · 첫 칸 -170
            })
            {
                var card = host != null ? Find(host.transform, cardName) : null;
                var panel = card != null ? card.transform.Find("Panel") as RectTransform : null;
                if (panel == null) { log.Add("넘겨 보는 판: 없음 " + cardName); continue; }

                var sr = Ensure<ScrollRect>(card);
                sr.content = panel;
                sr.viewport = null;
                sr.horizontal = false;
                sr.vertical = true;
                sr.movementType = ScrollRect.MovementType.Clamped;
                sr.inertia = true;
                sr.decelerationRate = 0.135f;
                sr.scrollSensitivity = 30f;
                sr.horizontalScrollbar = null;
                sr.verticalScrollbar = null;
                sr.enabled = false;   // 카드가 낮을 때만 R0926LandScroll 이 켠다
                EditorUtility.SetDirty(sr);
                var mk = Ensure<RectMask2D>(card);
                mk.padding = Vector4.zero;
                mk.enabled = false;
                EditorUtility.SetDirty(mk);

                var ls = Ensure<R0926LandScroll>(card);
                var so = new SerializedObject(ls);
                so.FindProperty("content").objectReferenceValue = panel;
                so.FindProperty("contentHeight").floatValue = height;
                so.FindProperty("headHeight").floatValue = head;
                var list = new List<Object>();
                foreach (var hn in heads) { var t = card.transform.Find(hn); if (t != null) list.Add(t); }
                var arr = so.FindProperty("heads");
                arr.arraySize = list.Count;
                for (int i = 0; i < list.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
                so.ApplyModifiedPropertiesWithoutUndo();

                // 저장되는 판은 세로 화면 그대로 (카드에 꽉 차게) — 낮은 카드에서는 실행 중에 R0926LandScroll 이 바꾼다
                panel.anchorMin = Vector2.zero; panel.anchorMax = Vector2.one; panel.pivot = new Vector2(0.5f, 0.5f);
                panel.sizeDelta = Vector2.zero; panel.anchoredPosition = Vector2.zero;
                EditorUtility.SetDirty(panel);
                done++;
            }
            log.Add($"land scroll ok ({done})");
        }
    }
}
