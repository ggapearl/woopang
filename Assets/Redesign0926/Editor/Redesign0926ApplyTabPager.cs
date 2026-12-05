using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 하단 탭 옆으로 넘기기 (R0926TabPager) — 11-30 대표님 「하단각 탭에 있어서 발생한 후에 좌우측으로 스와이프하면 해당 하단탭이 이어서 슬라이드로 발생할 수 있도록 …
    /// 우측 끝(프로필) 에서는 더이상 우측스와이프가 작동하지 않도록 하고 (왼쪽으로는 가능) 마찬가지로 '목록'탭이 열려있는 상태에서는 좌측으로 스와이프를 해도 더이상 창이 이동하지 않는거지」.
    /// 도크에 R0926TabPager 를 붙이고 도크 순서(목록 · 추가 · 보물찾기 · 메세지 · 프로필)대로 칸 버튼 · 창 · 밀 시트 · 막는 창을 잇는다.
    /// 3D모델 ↔ 보물찾기는 같은 추가 창이라 카드 넘기기(SwipePanelController)가 잇는다 — 여기선 카드 넘기기만 알려 준다
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private static void ApplyTabPager(Transform root, List<string> log)
        {
            var dock = Find(root, "Dock0926");
            if (dock == null) { log.Add("탭 넘기기: 도크 없음"); return; }

            var missing = new List<string>();
            GameObject Need(string name)
            {
                var go = Find(root, name);
                if (go == null) missing.Add(name);
                return go;
            }
            R0926SwipeDismiss Sheet(GameObject panel, string path)
            {
                var t = panel != null ? panel.transform.Find(path) : null;
                var s = t != null ? t.GetComponent<R0926SwipeDismiss>() : null;
                if (s == null) missing.Add((panel != null ? panel.name : "?") + "/" + path);
                return s;
            }
            Button Btn(string name)
            {
                var go = Need(name);
                return go != null ? go.GetComponent<Button>() : null;
            }

            var list = Need("ListPanel");
            var upload = Need("UploadPage");
            var message = Need("MessagePanel");
            var profile = Need("FullProfilePanel");
            var chatRoom = Need("ChatRoomPanel");
            var follow = Need("FollowPanel");
            var profileEdit = profile != null ? profile.transform.Find("ProfileEdit0926")?.gameObject : null;
            if (profileEdit == null) missing.Add("FullProfilePanel/ProfileEdit0926");
            var uploadSheet = Sheet(upload, "Clip0926/UploadSheet0926");

            var pages = new[]
            {
                (kind: R0926TabPager.Kind.List, open: Btn("List_Button"), root: list, sheet: Sheet(list, "Clip0926/Sheet0926"), blockers: new GameObject[0], login: false, pet: false),
                (kind: R0926TabPager.Kind.Add, open: Btn("PlusButton"), root: upload, sheet: uploadSheet, blockers: new GameObject[0], login: false, pet: true),
                (kind: R0926TabPager.Kind.Hunt, open: Btn("Hunt_Button0926"), root: upload, sheet: uploadSheet, blockers: new GameObject[0], login: false, pet: true),
                (kind: R0926TabPager.Kind.Message, open: Btn("Message_Button"), root: message, sheet: Sheet(message, "Clip0926/Background"), blockers: new[] { chatRoom }, login: true, pet: true),
                (kind: R0926TabPager.Kind.Profile, open: (Button)null, root: profile, sheet: Sheet(profile, "Content"), blockers: new[] { follow, profileEdit, chatRoom }, login: true, pet: false),
            };

            var modes = list != null ? list.GetComponentInChildren<R0926SheetModes>(true) : null;
            if (modes == null) missing.Add("R0926SheetModes");
            var cards = FindInScene<SwipePanelController>(root.gameObject);
            if (cards == null) missing.Add("SwipePanelController");

            var pager = Ensure<R0926TabPager>(dock);
            var so = new SerializedObject(pager);
            var pp = so.FindProperty("pages");
            pp.arraySize = pages.Length;
            for (int i = 0; i < pages.Length; i++)
            {
                var p = pages[i];
                var e = pp.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("kind").enumValueIndex = (int)p.kind;
                e.FindPropertyRelative("open").objectReferenceValue = p.open;
                e.FindPropertyRelative("root").objectReferenceValue = p.root;
                e.FindPropertyRelative("sheet").objectReferenceValue = p.sheet;
                e.FindPropertyRelative("needsLogin").boolValue = p.login;
                e.FindPropertyRelative("needsPet").boolValue = p.pet;   // 12-01 반려동물 인증 전엔 추가 · 보물찾기 · 메세지로 넘어가지 않는다
                var bp = e.FindPropertyRelative("blockers");
                var bl = new List<GameObject>();
                foreach (var b in p.blockers) if (b != null) bl.Add(b);
                bp.arraySize = bl.Count;
                for (int k = 0; k < bl.Count; k++) bp.GetArrayElementAtIndex(k).objectReferenceValue = bl[k];
            }
            so.FindProperty("listModes").objectReferenceValue = modes;
            so.FindProperty("cards").objectReferenceValue = cards;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pager);
            log.Add(missing.Count == 0 ? "tab pager ok (탭 5칸)" : "tab pager — 없음: " + string.Join(", ", missing));
        }
    }
}
