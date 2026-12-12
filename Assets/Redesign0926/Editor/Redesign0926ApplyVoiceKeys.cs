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
        // 칸 오른쪽 끝 마이크 (목록 검색창 · 장소 · 3D 모델 이름 칸) — 12-13 대표님 「마이크 버튼 ㅇ너무 우측에 있고 좀 작은데 사이즈 더 키워주고 살짝 왼쪽으로 와도 돼」
        //  · 칸 오른쪽 끝에서 22 안쪽 · 누르는 칸 120 · 그림 80 (그림이 가늘어 비율을 지키면 상자보다 작아 보인다) · 듣는 동안 분홍 원 112
        internal const float FieldMicBox = 120f, FieldMicGlyph = 80f, FieldMicRing = 112f, FieldMicRight = 22f;
        internal const string ListeningHintText = "듣고 있어요";   // 12-13 대표님 「텍스트입력필드에 마이크 버튼 누르면 '듣고 있어요' 만 나오도록」

        private static void ApplyVoiceKeys(Transform root, List<string> log)
        {
            var room = root.Find("ChatRoomPanel");
            var area = root.Find("ChatRoomPanel/Clip0926/Background/InputArea") ?? root.Find("ChatRoomPanel/Background/InputArea");
            var chatInput = area != null ? area.Find("ChatInput")?.GetComponent<InputField>() : null;
            if (room != null && chatInput != null) VoiceKey(chatInput, room.GetComponent<MobileKeyboardHandler>(), ListeningHintText);
            else log.Add("마이크: 대화 입력칸 없음");

            var cm = FindInScene<CommentManager>(root.gameObject);
            var field = cm != null ? cm.commentInputField : null;
            if (field != null && cm.commentPanel != null) VoiceKey(field, cm.commentPanel.GetComponent<MobileKeyboardHandler>(), ListeningHintText);
            else log.Add("마이크: 댓글 입력칸 없음");
            log.Add("입력칸 마이크(말로 쓰기): 대화 " + (chatInput != null ? "있음" : "없음") + " · 댓글 " + (field != null ? "있음" : "없음") + " — 이모지 단추 왼쪽");
            UploadNameMics(root, log);
        }

        // 장소 추가 · 3D 모델 추가의 이름 칸 마이크 — 12-13 대표님 「장소이름 추가할 때도 여기 마이크 버튼 달아서 타이핑 하도록 하자 … (3D모델 추가 포함)」.
        // 목록 검색창 마이크와 같은 자리 · 크기(칸 오른쪽 끝). 이 칸은 누르면 키보드 위 입력줄(UploadPage 의 UploadInputMirror)로 치므로 마이크를 누르면 그 줄을 닫고 듣는다
        private static void UploadNameMics(Transform root, List<string> log)
        {
            var page = root.Find("UploadPage");
            var mirror = page != null ? page.GetComponent<UploadInputMirror>() : null;
            int n = 0;
            foreach (var path in new[] { "Clip0926/UploadSheet0926/CubeUploadPage/Panel/NameInput", "Clip0926/UploadSheet0926/ModelUploadPage/Panel/NameInput" })
            {
                var f = page != null ? page.Find(path)?.GetComponent<InputField>() : null;
                if (f == null) { log.Add("마이크: 이름 칸 없음 — " + path); continue; }
                FieldMic(f, mirror);
                n++;
            }
            log.Add("이름 칸 마이크(말로 쓰기): 장소 · 3D 모델 " + n + "칸 · 칸 오른쪽 끝 · 듣는 동안 「" + ListeningHintText + "」" + (mirror != null ? "" : " — 키보드 위 입력줄 없음"));
        }

        private static R0926VoiceKey FieldMic(InputField field, UploadInputMirror mirror)
        {
            var c = new Vector2(0.5f, 0.5f);
            var right = new Vector2(1, 0.5f);
            var key = FindOrCreate(field.transform, "VoiceButton0926");
            key.transform.SetAsLastSibling();
            SetRect(RT(key), right, right, right, new Vector2(-FieldMicRight, 0), new Vector2(FieldMicBox, FieldMicBox));
            var hit = Img(key, null, new Color(0, 0, 0, 0), Image.Type.Simple);
            hit.raycastTarget = true;
            var b = Ensure<Button>(key);
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            b.targetGraphic = hit;
            ResetListeners(b);   // 누름은 R0926VoiceKey 가 직접
            var ring = FindOrCreate(key.transform, "Ring");
            SetRect(RT(ring), c, c, c, Vector2.zero, new Vector2(FieldMicRing, FieldMicRing));
            var ringImg = Img(ring, Spr("r0926_circle"), new Color(Pink.r, Pink.g, Pink.b, 0f), Image.Type.Simple);
            ringImg.raycastTarget = false;
            var g = FindOrCreate(key.transform, "Glyph");
            SetRect(RT(g), c, c, c, Vector2.zero, new Vector2(FieldMicGlyph, FieldMicGlyph));
            var gImg = Img(g, Spr("r0926_i_mic"), Muted, Image.Type.Simple);
            gImg.raycastTarget = false;
            gImg.preserveAspect = true;
            Ensure<UITouchForwarder>(key);
            key.SetActive(true);

            var vk = Ensure<R0926VoiceKey>(key);
            var so = new SerializedObject(vk);
            so.FindProperty("input").objectReferenceValue = field;
            so.FindProperty("keyboard").objectReferenceValue = null;
            so.FindProperty("glyph").objectReferenceValue = gImg;
            so.FindProperty("ring").objectReferenceValue = ringImg;
            so.FindProperty("mirror").objectReferenceValue = mirror;
            so.FindProperty("listeningHint").stringValue = ListeningHintText;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 글이 마이크 밑으로 들어가지 않게
            float textRight = FieldMicRight + FieldMicBox + 8f;
            foreach (var t in new[] { field.textComponent, field.placeholder as Text })
            {
                if (t == null) continue;
                var trt = t.rectTransform;
                trt.offsetMax = new Vector2(-textRight, trt.offsetMax.y);
                EditorUtility.SetDirty(trt);
            }
            return vk;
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
