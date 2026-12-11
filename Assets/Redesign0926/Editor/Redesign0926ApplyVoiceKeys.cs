using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 대화방 · 댓글 입력칸 마이크 — 말로 쓰기 (v185 · 12-11 대표님 「다른 채팅창에서도 마이크 버튼 있어서 입력을 말로 할 수 있도록 해줘.
    /// 누르고 그냥 입력되면 떼는 식으로 하면 돼. (지금 검색창에서 발생하는 것처럼)」). 동작은 R0926VoiceKey (목록 검색창 마이크와 같게).
    /// 자리는 입력칸 안 오른쪽 아래 — 이모지 단추(ApplyEmoji · EmojiKey) 바로 왼쪽 · 같은 크기. 칸 글은 두 단추 앞에서 끝난다.
    /// 이모지 단추 · 글 자리를 다시 잡은 뒤(ApplyEmoji 다음)에 돌아야 한다.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float VoiceKeyGlyph = InputBarEmojiIcon, VoiceKeyRing = 96f;   // 그림은 옆 이모지 그림과 같은 크기

        private static void ApplyVoiceKeys(Transform root, List<string> log)
        {
            var room = root.Find("ChatRoomPanel");
            var area = root.Find("ChatRoomPanel/Clip0926/Background/InputArea") ?? root.Find("ChatRoomPanel/Background/InputArea");
            var chatInput = area != null ? area.Find("ChatInput")?.GetComponent<InputField>() : null;
            if (room != null && chatInput != null) VoiceKey(chatInput, room.GetComponent<MobileKeyboardHandler>(), "듣고 있어요 — 보낼 말을 해 주세요");
            else log.Add("마이크: 대화 입력칸 없음");

            var cm = FindInScene<CommentManager>(root.gameObject);
            var field = cm != null ? cm.commentInputField : null;
            if (field != null && cm.commentPanel != null) VoiceKey(field, cm.commentPanel.GetComponent<MobileKeyboardHandler>(), "듣고 있어요 — 댓글을 말해 주세요");
            else log.Add("마이크: 댓글 입력칸 없음");
            log.Add("입력칸 마이크(말로 쓰기): 대화 " + (chatInput != null ? "있음" : "없음") + " · 댓글 " + (field != null ? "있음" : "없음") + " — 이모지 단추 왼쪽");
        }

        private static void VoiceKey(InputField field, MobileKeyboardHandler kb, string hint)
        {
            float size = InputBarEmojiKey, pad = InputBarEmojiPad;
            var key = FindOrCreate(field.transform, "VoiceButton0926");
            var corner = new Vector2(1, 0);   // 칸 안 오른쪽 아래 — 여러 줄로 늘어나도 맨 아래 줄 옆 (이모지 단추와 같게)
            SetRect(RT(key), corner, corner, corner, new Vector2(-(pad + size), pad), new Vector2(size, size));
            var hit = Img(key, null, new Color(0, 0, 0, 0), Image.Type.Simple);
            hit.raycastTarget = true;
            var b = Ensure<Button>(key);
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.targetGraphic = hit;
            ResetListeners(b);   // 누름은 R0926VoiceKey 가 직접
            var c = new Vector2(0.5f, 0.5f);
            var ring = FindOrCreate(key.transform, "Ring");
            SetRect(RT(ring), c, c, c, Vector2.zero, new Vector2(VoiceKeyRing, VoiceKeyRing));
            var ringImg = Img(ring, Spr("r0926_circle"), new Color(Pink.r, Pink.g, Pink.b, 0f), Image.Type.Simple);
            ringImg.raycastTarget = false;
            var g = FindOrCreate(key.transform, "Glyph");
            SetRect(RT(g), c, c, c, Vector2.zero, new Vector2(VoiceKeyGlyph, VoiceKeyGlyph));
            var gImg = Img(g, Spr("r0926_i_mic"), EmojiIcon, Image.Type.Simple);
            gImg.raycastTarget = false;
            gImg.preserveAspect = true;
            key.SetActive(true);

            var vk = Ensure<R0926VoiceKey>(key);
            var so = new SerializedObject(vk);
            so.FindProperty("input").objectReferenceValue = field;
            so.FindProperty("keyboard").objectReferenceValue = kb;
            so.FindProperty("glyph").objectReferenceValue = gImg;
            so.FindProperty("ring").objectReferenceValue = ringImg;
            so.FindProperty("listeningHint").stringValue = hint;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 글이 두 단추 밑으로 들어가지 않게 — 이모지 단추만 있을 때(EmojiKey: pad + size + 4)보다 단추 하나만큼 더
            float textRight = pad + size * 2f + 4f;
            foreach (var t in new[] { field.textComponent, field.placeholder as Text })
            {
                if (t == null) continue;
                var trt = t.rectTransform;
                trt.offsetMax = new Vector2(-textRight, trt.offsetMax.y);
                EditorUtility.SetDirty(trt);
            }
        }
    }
}
