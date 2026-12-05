using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 대표님 「대화창 우측상단 '...' 눌러서 '신고하기' 눌렀을 때 사유 작성하도록 해줘」 — 대화방 위에 뜨는 신고 사유 시트 (ChatReportSheet0926 · R0926ChatReportSheet).
    /// 모양은 댓글 신고 시트와 같은 바닥 카드 + 아래 취소 알약 — 카드 안: 제목 · 사유 넷(두 줄 두 칸) · 자세한 내용 칸(키보드 위 입력줄) · 안내 한 줄 · 「신고하기」.
    /// 바깥 누르기 · 끌어내리기 · 뒤로가기 = 취소. '···' 메뉴의 신고하기(R0926ChatMenu.reportSheet)가 연다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float CrHead = 130f, CrChipH = 104f, CrChipGap = 16f, CrDetailH = 230f, CrMsgH = 64f, CrSendH = 140f, CrPad = 36f, CrCancelH = 150f;

        private static void ApplyChatReport(Transform root, List<string> log)
        {
            var chat = Find(root, "ChatRoomPanel");
            var menu = chat != null ? chat.GetComponent<R0926ChatMenu>() : null;
            if (chat == null || menu == null) { log.Add("대화 신고 시트: 대화방 · 메뉴 없음"); return; }

            var sheet = FindOrCreate(chat.transform, "ChatReportSheet0926");
            sheet.transform.SetAsLastSibling();
            Img(sheet, null, new Color(0, 0, 0, 0.5f), Image.Type.Simple).raycastTarget = true;
            SetRect(RT(sheet), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var logic = Ensure<R0926ChatReportSheet>(sheet);

            string[][] reasons =
            {
                new[] { "스팸·광고", "Spam or ads", "スパム・広告", "垃圾广告", "Spam" },
                new[] { "욕설·비방", "Harassment or insults", "誹謗中傷", "辱骂诽谤", "Acoso o insultos" },
                new[] { "음란·혐오", "Sexual or hateful", "わいせつ・ヘイト", "色情或仇恨", "Sexual u odio" },
                new[] { "기타", "Other", "その他", "其他", "Otro" },
            };

            var cancel = FindOrCreate(sheet.transform, "Cancel0926");
            Img(cancel, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 56f).raycastTarget = true;
            SetRect(RT(cancel), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, OverDockY), new Vector2(-CardSide * 2, CrCancelH));
            Ensure<R0926SafeInset>(cancel).SetEdge(R0926SafeInset.Edge.Bottom);
            var cBtn = Ensure<Button>(cancel);
            ButtonLabel(cancel, CancelWords, Ink);
            ResetListeners(cBtn);
            UnityEventTools.AddPersistentListener(cBtn.onClick, logic.Close);

            float cardH = CrHead + CrChipH * 2 + CrChipGap + 28 + CrDetailH + 12 + CrMsgH + CrSendH + CrPad;
            var card = FindOrCreate(sheet.transform, "Card0926");
            Img(card, Spr("r0926_pill"), Card, Image.Type.Sliced, 64f / 56f).raycastTarget = true;
            SetRect(RT(card), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, OverDockY + CrCancelH + 16), new Vector2(-CardSide * 2, cardH));
            Ensure<R0926SafeInset>(card).SetEdge(R0926SafeInset.Edge.Bottom);
            Slide(card, 260f);
            Slide(cancel, 260f);

            var title = FindOrCreate(card.transform, "Title0926");
            var tt = Txt(title, "이 사람을 신고하는 이유", 40, Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            tt.horizontalOverflow = HorizontalWrapMode.Wrap; tt.verticalOverflow = VerticalWrapMode.Truncate;
            tt.resizeTextForBestFit = true; tt.resizeTextMinSize = 28; tt.resizeTextMaxSize = 40;
            SetRect(RT(title), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(-80, CrHead));
            Loc(title, "이 사람을 신고하는 이유", "Why are you reporting this person?", "このユーザーを報告する理由", "举报此用户的原因", "¿Por qué denuncias a esta persona?");

            // 사유 넷 — 두 줄 두 칸 (고르면 그 칸이 핑크)
            var chips = new Image[reasons.Length];
            var chipLabels = new Text[reasons.Length];
            for (int i = 0; i < reasons.Length; i++)
            {
                var w = reasons[i];
                int col = i % 2, line = i / 2;
                var chip = FindOrCreate(card.transform, "Reason" + i);
                var crt = RT(chip);
                crt.anchorMin = new Vector2(col / 2f, 1); crt.anchorMax = new Vector2((col + 1) / 2f, 1); crt.pivot = new Vector2(0.5f, 1);
                crt.sizeDelta = new Vector2(-(UP + 8), CrChipH);
                crt.anchoredPosition = new Vector2(col == 0 ? (UP - 8) / 2f : -(UP - 8) / 2f, -CrHead - line * (CrChipH + CrChipGap));   // 양 끝 UP · 가운데 틈 16
                EditorUtility.SetDirty(crt);
                chips[i] = Img(chip, Spr("r0926_pill"), new Color(1, 1, 1, 0.06f), Image.Type.Sliced, 64f / (CrChipH / 2f));
                chips[i].raycastTarget = true;
                var b = Ensure<Button>(chip);
                b.targetGraphic = chips[i];
                b.transition = Selectable.Transition.None;
                ResetListeners(b);
                UnityEventTools.AddIntPersistentListener(b.onClick, logic.Pick, i);
                var lb = FindOrCreate(chip.transform, "Label0926");
                Stretch(RT(lb)); RT(lb).offsetMin = new Vector2(20, 0); RT(lb).offsetMax = new Vector2(-20, 0);
                chipLabels[i] = OneLine(Txt(lb, w[0], 42, Ink, TextAnchor.MiddleCenter, FontStyle.Bold), 28);
                chipLabels[i].raycastTarget = false;
                Loc(lb, w[0], w[1], w[2], w[3], w[4]);
            }

            // 자세한 내용 — 키보드 위 입력줄 (프로필 편집 칸과 같은 모양)
            float detailTop = CrHead + CrChipH * 2 + CrChipGap + 28;
            var detail = PeInput(card.transform, "Detail0926", CrDetailH,
                new[] { "자세한 내용을 적어 주세요 ('기타'는 꼭)", "Tell us what happened ('Other' needs details)", "詳しい内容を書いてください（「その他」は必須）", "请填写详细内容（选择“其他”时必填）", "Cuéntanos qué pasó ('Otro' requiere detalles)" },
                true, 300, InputField.ContentType.Standard, TouchScreenKeyboardType.Default);
            SetRect(RT(detail.gameObject), new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -detailTop), new Vector2(-UP * 2, CrDetailH));

            var msg = FindOrCreate(card.transform, "Message0926");
            SetRect(RT(msg), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, CrPad + CrSendH), new Vector2(-UP * 2, CrMsgH));
            var msgText = OneLine(Txt(msg, "", 38, Pink, TextAnchor.MiddleCenter, FontStyle.Bold), 28);
            msgText.raycastTarget = false;
            msg.SetActive(false);

            var send = FindOrCreate(card.transform, "Send0926");
            SetRect(RT(send), new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, CrPad), new Vector2(-UP * 2, CrSendH));
            var sendImg = Img(send, Spr("r0926_pill"), new Color(1, 1, 1, 0.08f), Image.Type.Sliced, 64f / (CrSendH / 2f));
            sendImg.raycastTarget = true;
            var sBtn = Ensure<Button>(send);
            sBtn.targetGraphic = sendImg;
            sBtn.transition = Selectable.Transition.None;
            ResetListeners(sBtn);
            UnityEventTools.AddPersistentListener(sBtn.onClick, logic.Send);
            var sl = FindOrCreate(send.transform, "Label0926");
            Stretch(RT(sl));
            var sendLabel = OneLine(Txt(sl, "신고하기", 46, Muted, TextAnchor.MiddleCenter, FontStyle.Bold), 30);   // 글 · 색은 런타임 (번역 부품을 달지 않는다)
            sendLabel.raycastTarget = false;

            var so = new SerializedObject(logic);
            SetArray(so.FindProperty("chips"), chips);
            SetArray(so.FindProperty("chipLabels"), chipLabels);
            so.FindProperty("detail").objectReferenceValue = detail;
            so.FindProperty("message").objectReferenceValue = msgText;
            so.FindProperty("sendButton").objectReferenceValue = sBtn;
            so.FindProperty("sendFill").objectReferenceValue = sendImg;
            so.FindProperty("sendLabel").objectReferenceValue = sendLabel;
            so.FindProperty("wordOff").colorValue = Ink;
            so.FindProperty("wordOn").colorValue = Pink;
            so.FindProperty("sendOn").colorValue = Pink;
            so.FindProperty("sendWordOn").colorValue = Dark;
            so.FindProperty("sendWordOff").colorValue = Muted;
            so.ApplyModifiedPropertiesWithoutUndo();

            var mso = new SerializedObject(menu);
            mso.FindProperty("reportSheet").objectReferenceValue = logic;
            mso.ApplyModifiedPropertiesWithoutUndo();

            // 바깥(어두운 바탕) 누르기 · 아래로 끌기 · 뒤로가기 = 취소 — 댓글 신고 시트와 같은 길
            var tap = new SerializedObject(Ensure<R0926TapToClose>(sheet));
            tap.FindProperty("closeButton").objectReferenceValue = cBtn;
            tap.ApplyModifiedPropertiesWithoutUndo();
            BackCloses(cancel.transform, "대화 신고", log);
            string cardPath = AnimationUtility.CalculateTransformPath(card.transform, root);
            string cancelPath = AnimationUtility.CalculateTransformPath(cancel.transform, root);
            Swipe(root, cardPath, cancelPath, new[] { cancelPath }, log);
            Proxy(root, card.GetComponent<R0926SwipeDismiss>(), cancelPath, log);

            // 키보드 위 입력줄 — 장소 추가 창과 같은 줄 (반려동물 인증 창과 같은 방법)
            PetMirror(root, sheet, new[] { detail }, log);

            sheet.SetActive(false);
            log.Add("chat report sheet ok");
        }
    }
}
