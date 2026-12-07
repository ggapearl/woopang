using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-06 대표님 「각 프로필 사진도 왼쪽 위 빛번짐(우팡앱 로고마냥) 그거 살짝 넣어서 발생하도록 하자」 — 앱 아이콘 C안의 빛을 원에 맞춘 그림 r0926_avatar_gloss.
    ///  · ProfileManager.avatarGloss 에 그림 — 목록 · 대화 · 차단 · 편집 사진은 R0926AvatarGloss.Put 이 런타임에 사진 위에 얹는다
    ///  · 도크 내 사진 · 프로필 창 큰 사진은 자르는 원(AvatarMask) 맨 위에 Gloss0926 — 사진과 3D 모델 모습(Model0926) 둘 다 덮는다
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyAvatarGloss(List<string> log)
        {
            var gloss = Spr("r0926_avatar_gloss");
            var pm = Object.FindAnyObjectByType<ProfileManager>(FindObjectsInactive.Include);
            if (gloss == null || pm == null) { log.Add("프로필 사진 빛: 빠진 것 — " + (gloss == null ? "r0926_avatar_gloss" : "ProfileManager")); return; }
            var so = new SerializedObject(pm);
            so.FindProperty("avatarGloss").objectReferenceValue = gloss;
            so.ApplyModifiedPropertiesWithoutUndo();

            int made = 0;
            foreach (var photo in new Image[] { pm.miniAvatarImage, pm.avatarImage })
            {
                var box = photo != null ? photo.transform.parent : null;
                if (box == null || box.GetComponent<Mask>() == null) continue;
                var go = FindOrCreate(box, R0926AvatarGloss.Name);
                go.transform.SetAsLastSibling();   // 사진 · 3D 모델 모습 위
                go.transform.localScale = Vector3.one;
                Stretch(RT(go));
                var img = Img(go, gloss, Color.white, Image.Type.Simple);
                img.raycastTarget = false;
                img.preserveAspect = true;
                Ensure<R0926SkinIgnore>(go);
                Ensure<LayoutElement>(go).ignoreLayout = true;
                go.SetActive(true);
                EditorUtility.SetDirty(go);
                made++;
            }
            log.Add(made == 2 ? "avatar gloss ok" : "프로필 사진 빛: 자르는 원 " + made + "/2");

            // 대화 목록 WOOPANG 줄 사진 — 앱 아이콘 C안 (12-07 대표님 「우팡앱의 경우 사진이 아예 발생않는데 이거 우팡앱 파비콘 사용하면 돼」)
            var mpm = Object.FindAnyObjectByType<MessagePanelManager>(FindObjectsInactive.Include);
            var wp = Spr("r0926_woopang_avatar");
            if (mpm != null && wp != null)
            {
                var mso = new SerializedObject(mpm);
                mso.FindProperty("woopangAvatarSprite").objectReferenceValue = wp;
                mso.ApplyModifiedPropertiesWithoutUndo();
            }
            else log.Add("WOOPANG 줄 사진: 빠진 것 — " + (mpm == null ? "MessagePanelManager" : "r0926_woopang_avatar"));
        }
    }
}
