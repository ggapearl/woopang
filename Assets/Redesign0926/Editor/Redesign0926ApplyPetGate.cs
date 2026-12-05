using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v139: 12-01 대표님 반려동물 인증 — 앱 곳곳에 잇기 (창 자체는 ApplyPetModal).
    ///  · 하단 탭 「추가 · 보물찾기 · 메세지」 위 투명 덮개 (R0926PetLock — 인증 전이면 탭 대신 「반려동물 인증해야 사용 가능해요」 창)
    ///  · 내 프로필 아이디 옆 「반려동물 인증」 배지 (아이디 칸을 반으로 — 12-01 대표님 「아이디 입력칸이 너무 크니 그걸 반으로 줄이고 그 위치에」)
    ///  · 아이디 오른쪽 노란 인장 — 프로필 아이디 (12-03 대표님 「노란색 하이라이트 하는 것말고, 노란색 별표 느낌이 아이디 우측에 … 누르면 해당 '반려동물 카드'」 — 12-01 의 형광펜 줄을 바꿈)
    ///  · 프로필 편집 아이디 옆 「반려동물 인증 / 나의 반려동물」 칸 (ApplyProfileEdit 가 만든 Pet0926) 연결
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyPetGate(Transform root, List<string> log)
        {
            var host = Find(root, "PetAuth0926");
            var modal = host != null ? host.GetComponent<R0926PetModal>() : null;
            if (modal == null) { log.Add("반려동물 인증: 창 없음 (ApplyPetModal 먼저)"); return; }

            // ── 하단 탭 덮개 ──
            foreach (var n in new[] { "PlusButton", "Hunt_Button0926", "Message_Button" })
            {
                var b = Find(root, n);
                if (b == null) { log.Add("반려동물 인증: 도크 칸 없음 " + n); continue; }
                var l = FindOrCreate(b.transform, "PetLock0926");
                l.transform.SetAsLastSibling();
                l.transform.localScale = Vector3.one;
                Stretch(RT(l));
                Img(l, null, new Color(0, 0, 0, 0), Image.Type.Simple).raycastTarget = false;   // 켜고 끄는 건 R0926PetLock (인증 전에만 받는다)
                Ensure<R0926PetLock>(l);
                Ensure<LayoutElement>(l).ignoreLayout = true;
            }

            // ── 프로필 — 아이디 옆 배지(내 것 · 인증 전) · 인장(인증한 사람) ──
            var pm = Object.FindAnyObjectByType<ProfileManager>(FindObjectsInactive.Include);
            var uname = pm != null ? pm.usernameText : null;
            var lay = uname != null ? uname.GetComponentInParent<R0926ProfileLayout>(true) : null;
            if (uname == null || lay == null) log.Add("반려동물 인증: 프로필 아이디 · 배치 없음");
            else
            {
                uname.horizontalOverflow = HorizontalWrapMode.Wrap;
                uname.resizeTextForBestFit = true; uname.resizeTextMinSize = 50; uname.resizeTextMaxSize = uname.fontSize;
                EditorUtility.SetDirty(uname);
                var badge = FindOrCreate(uname.transform.parent, "PetBadge0926");
                badge.transform.SetSiblingIndex(uname.transform.GetSiblingIndex() + 1);
                badge.transform.localScale = Vector3.one;
                var bImg = Img(badge, Spr("r0926_pill"), new Color(PetGold.r, PetGold.g, PetGold.b, 0.16f), Image.Type.Sliced, 64f / 55f);
                bImg.raycastTarget = true;
                var bIc = FindOrCreate(badge.transform, "Icon0926");
                var bIcImg = Img(bIc, Spr("r0926_c_pet"), Color.white, Image.Type.Simple);
                bIcImg.raycastTarget = false; bIcImg.preserveAspect = true;
                SetRect(RT(bIc), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(34, 0), new Vector2(60, 60));
                var bLabel = PetText(badge.transform, "Label0926", "반려동물 인증", 42, PetGold, TextAnchor.MiddleCenter, FontStyle.Bold);
                bLabel.resizeTextForBestFit = true; bLabel.resizeTextMinSize = 30; bLabel.resizeTextMaxSize = 42;
                var blr = bLabel.rectTransform;
                blr.anchorMin = Vector2.zero; blr.anchorMax = Vector2.one; blr.offsetMin = new Vector2(104, 0); blr.offsetMax = new Vector2(-26, 0);
                EditorUtility.SetDirty(blr);
                PetButtonWire(badge, bImg, bLabel, modal);
                badge.SetActive(false);   // 내 프로필 · 인증 전에만 (ProfileManager.RefreshPet)

                var lso = new SerializedObject(lay);
                var items = lso.FindProperty("items");
                bool paired = false;
                for (int i = 0; i < items.arraySize; i++)
                {
                    var e = items.GetArrayElementAtIndex(i);
                    if (e.FindPropertyRelative("rt").objectReferenceValue != uname.rectTransform) continue;
                    e.FindPropertyRelative("pair").objectReferenceValue = RT(badge);
                    paired = true;
                }
                lso.ApplyModifiedPropertiesWithoutUndo();
                if (!paired) log.Add("반려동물 인증: 프로필 배치에 아이디 칸 없음");

                // 인증한 사람 — 아이디 오른쪽 노란 인장 (누르면 그 사람의 반려동물 카드). 인장만큼 아이디 칸을 좁혀 「아이디 + 인장」이 가운데 온다 (tail)
                var mark = PetMarkFor(uname, false, modal);
                lso.Update();
                for (int i = 0; i < items.arraySize; i++)
                {
                    var e = items.GetArrayElementAtIndex(i);
                    e.FindPropertyRelative("tail").objectReferenceValue = e.FindPropertyRelative("rt").objectReferenceValue == uname.rectTransform ? mark : null;
                }
                lso.ApplyModifiedPropertiesWithoutUndo();
                var pso = new SerializedObject(pm);
                pso.FindProperty("petNameMark").objectReferenceValue = mark;
                pso.FindProperty("petBadge").objectReferenceValue = badge;
                pso.ApplyModifiedPropertiesWithoutUndo();
            }

            // ── 12-01 의 형광펜 줄 치우기 — 도크 이름표(12-03 부터 이름표 자체를 안 보인다) · 프로필 편집 아이디 칸 ──
            var dockLabel = Object.FindAnyObjectByType<R0926ProfileLabel>(FindObjectsInactive.Include);
            var oldDock = dockLabel != null ? dockLabel.transform.parent.Find("PetMark0926") : null;
            if (oldDock != null) Object.DestroyImmediate(oldDock.gameObject);

            // ── 프로필 편집 — 아이디 옆 칸 ──
            var edit = Find(root, "FullProfilePanel");
            var idRow = edit != null ? Find(edit.transform, "IdRow0926") : null;
            var uIn = idRow != null ? idRow.transform.Find("Input")?.GetComponent<InputField>() : null;
            var petBtn = idRow != null ? idRow.transform.Find("Pet0926") : null;
            if (uIn == null || petBtn == null) log.Add("반려동물 인증: 프로필 편집 아이디 줄 없음");
            else
            {
                var oldIn = uIn.transform.Find("PetMark0926");
                if (oldIn != null) Object.DestroyImmediate(oldIn.gameObject);
                var lb = petBtn.Find("Label0926")?.GetComponent<Text>();
                PetButtonWire(petBtn.gameObject, petBtn.GetComponent<Image>(), lb, modal);
            }
            log.Add("pet gate ok");
        }

        private static void PetButtonWire(GameObject go, Image img, Text label, R0926PetModal modal)
        {
            var pb = Ensure<R0926PetButton>(go);
            var so = new SerializedObject(pb);
            so.FindProperty("label").objectReferenceValue = label;
            so.FindProperty("modal").objectReferenceValue = modal;
            so.ApplyModifiedPropertiesWithoutUndo();
            PetWire(go, img, pb.Click);
        }
    }
}
