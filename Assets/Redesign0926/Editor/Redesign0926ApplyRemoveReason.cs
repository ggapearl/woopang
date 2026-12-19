using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-19 대표님 「삭제요청 B안으로 해줘」 — 삭제 요청 묻는 창(RemoveRequestPanel/Box0926)에 「삭제 사유 (선택)」 칸 (R0926RemoveReason).
    /// 시안 C:\woopang-app\mockups\우팡_삭제요청_사유_1219.html 의 안 B: 묻는 글 · 이름 · 출처 한 줄 · 사유 넷(두 줄 두 칸) · 자세한 내용(200자 · 키보드 위 입력줄) ·
    /// 「적지 않아도 요청할 수 있어요 | 0/200」 · 「취소 | 삭제 요청」(묻는 창 단추 그대로). 칸은 꺼 둔 채 두고, 남의 장소 · 공공 장소를 물을 때만 R0926RemoveReason 이 켜고 창을 늘린다.
    /// 새 글은 한국어만 (CLAUDE.md 번역 규칙 — 다른 언어에서도 한국어로 보인다).
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float RrAskTop = 50f, RrAskH = 100f, RrPlaceTop = 150f, RrPlaceH = 56f, RrHeadTop = 236f, RrHeadH = 54f,
            RrChipTop = 304f, RrChipH = 96f, RrChipGap = 16f, RrDetailTop = 534f, RrDetailH = 230f, RrFootTop = 778f, RrFootH = 54f, RrBoxH = 1060f;

        // 고른 칸의 글이 그대로 서버로 간다 — 우팡M 이 앞에 붙은 이 글을 꼬리표로 보여 준다 (admin_app.html REMOVE_WHY)
        private static readonly string[] RemoveReasons = { "문을 닫았어요", "위치가 달라요", "제 장소와 겹쳐요", "기타" };

        private static void ApplyRemoveReason(Transform root, List<string> log)
        {
            var panel = Find(root, "RemoveRequestPanel");
            var box = panel != null ? panel.transform.Find("Box0926") : null;
            var ask = box != null ? box.Find("Text") : null;
            var rr = FindInScene<RemoveRequest>(root.gameObject);
            if (box == null || ask == null || rr == null) { log.Add("삭제 사유: 묻는 창 · RemoveRequest 없음"); return; }

            var logic = Ensure<R0926RemoveReason>(panel);
            var group = FindOrCreate(box, "Reason0926");
            Stretch(RT(group));
            var buttons = box.Find("Buttons0926");
            if (buttons != null) group.transform.SetSiblingIndex(buttons.GetSiblingIndex());

            var place = FindOrCreate(group.transform, "Place0926");
            TopRow(RT(place), RrPlaceTop, RrPlaceH, UP, UP);
            var placeText = OneLine(Txt(place, "", 38, Muted, TextAnchor.MiddleCenter, FontStyle.Normal), 30);

            var head = FindOrCreate(group.transform, "Head0926");
            TopRow(RT(head), RrHeadTop, RrHeadH, UP, UP);
            var headText = Txt(head, "삭제 사유 <color=#8C959D>(선택)</color>", 40, Soft, TextAnchor.MiddleLeft, FontStyle.Bold);
            headText.supportRichText = true;

            // 사유 넷 — 두 줄 두 칸 (신고 시트와 같은 칸 · 고르면 그 칸이 핑크 · 다시 누르면 풀림)
            var chips = new Image[RemoveReasons.Length];
            var chipLabels = new Text[RemoveReasons.Length];
            for (int i = 0; i < RemoveReasons.Length; i++)
            {
                var chip = FindOrCreate(group.transform, "Why" + i);
                HalfCell(RT(chip), i % 2, RrChipH, 1, -(RrChipTop + i / 2 * (RrChipH + RrChipGap)));
                chips[i] = Img(chip, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / (RrChipH / 2f));
                chips[i].raycastTarget = true;
                var b = Ensure<Button>(chip);
                b.targetGraphic = chips[i];
                b.transition = Selectable.Transition.None;
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, logic.Pick, i);
                var lb = FindOrCreate(chip.transform, "Word0926");
                Stretch(RT(lb)); RT(lb).offsetMin = new Vector2(20, 0); RT(lb).offsetMax = new Vector2(-20, 0);
                chipLabels[i] = OneLine(Txt(lb, RemoveReasons[i], 40, Ink, TextAnchor.MiddleCenter, FontStyle.Bold), 30);
                chipLabels[i].raycastTarget = false;
            }

            // 자세한 내용 — 키보드 위 입력줄 (장소 추가 창 · 신고 시트와 같은 줄)
            const string ph = "자세히 적어 주시면 확인이 빨라져요";
            var detail = PeInput(group.transform, "Detail0926", RrDetailH, new[] { ph, ph, "", "", "" }, true, 200, InputField.ContentType.Standard, TouchScreenKeyboardType.Default);
            var phLoc = detail.placeholder != null ? detail.placeholder.GetComponent<R0926LocalizedText>() : null;
            if (phLoc != null) Object.DestroyImmediate(phLoc);   // 한국어만 — 번역 부품 없이 그대로
            TopRow(RT(detail.gameObject), RrDetailTop, RrDetailH, UP, UP);
            var detailBg = detail.GetComponent<Image>();   // 입력칸 기본 바탕(InputBg)은 이 창 색과 같아 칸이 안 보인다 — 사유 칸과 같은 밝기로
            detailBg.color = new Color(1, 1, 1, 0.06f);
            EditorUtility.SetDirty(detailBg);

            var note = FindOrCreate(group.transform, "Note0926");
            TopRow(RT(note), RrFootTop, RrFootH, UP + 8, UP + 220);
            OneLine(Txt(note, "적지 않아도 요청할 수 있어요", 38, Muted, TextAnchor.MiddleLeft, FontStyle.Normal), 30);
            var count = FindOrCreate(group.transform, "Count0926");
            TopRow(RT(count), RrFootTop, RrFootH, UP, UP + 8);
            var countText = Txt(count, "0/200", 38, Muted, TextAnchor.MiddleRight, FontStyle.Normal);

            var lso = new SerializedObject(logic);
            lso.FindProperty("owner").objectReferenceValue = rr;
            lso.FindProperty("box").objectReferenceValue = RT(box.gameObject);
            lso.FindProperty("ask").objectReferenceValue = RT(ask.gameObject);
            lso.FindProperty("group").objectReferenceValue = group;
            lso.FindProperty("place").objectReferenceValue = placeText;
            SetArray(lso.FindProperty("chips"), chips);
            SetArray(lso.FindProperty("chipLabels"), chipLabels);
            lso.FindProperty("detail").objectReferenceValue = detail;
            lso.FindProperty("counter").objectReferenceValue = countText;
            lso.FindProperty("plainHeight").floatValue = RT(box.gameObject).sizeDelta.y;   // 묻는 창 모양(ApplyDialogs · StyleDialog)이 정한 높이
            lso.FindProperty("reasonHeight").floatValue = RrBoxH;
            lso.FindProperty("askPlainMin").vector2Value = RT(ask.gameObject).offsetMin;
            lso.FindProperty("askPlainMax").vector2Value = RT(ask.gameObject).offsetMax;
            lso.FindProperty("askTop").floatValue = RrAskTop;
            lso.FindProperty("askHeight").floatValue = RrAskH;
            lso.FindProperty("askSide").floatValue = 70f;
            lso.FindProperty("wordOff").colorValue = Ink;
            lso.FindProperty("wordOn").colorValue = Pink;
            lso.ApplyModifiedPropertiesWithoutUndo();

            var rso = new SerializedObject(rr);
            rso.FindProperty("reason").objectReferenceValue = logic;
            rso.ApplyModifiedPropertiesWithoutUndo();

            PetMirror(root, panel, new[] { detail }, log);
            group.SetActive(false);   // 켜는 것은 창이 열릴 때 R0926RemoveReason
            log.Add("삭제 사유 칸 ok");
        }

        // 위에서 top 만큼 내려온 한 줄 — 양옆 left · right 여백 (창 높이가 바뀌어도 위 기준 자리 그대로)
        private static void TopRow(RectTransform rt, float top, float h, float left, float right)
        {
            rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.pivot = new Vector2(0.5f, 1);
            rt.sizeDelta = new Vector2(-(left + right), h);
            rt.anchoredPosition = new Vector2((left - right) / 2f, -top);
            rt.localScale = Vector3.one;
            EditorUtility.SetDirty(rt);
        }
    }
}
