using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// v6: 거리별 흐림(큐브·GLB) + 가로 화면 배치.
    /// 가로 배치값은 여기서 계산해 R0926Orientation 에 넣는다 (세로 배치값 = 지금 씬 값). 반드시 다른 단계 뒤에 실행.
    /// 가로 캔버스 ≈ 3160 × 1458.
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float RailW = DockHeight;   // 가로 도크 막대 폭
        private const float RailH = 1040f;   // 다섯 칸 (11-09 보물찾기 칸 · 예전 네 칸 920)
        private const float RailMargin = 40f;
        private const float LandChipY = 76f;   // 가로 위치 칩 바닥 — 도크 막대 아래 빈 자리(≈ 209) 안, 홈 막대 자리(≈ 78) 위
        private const float LandCardW = 1500f;
        private const float LandSheetW = 1400f;
        // 가로에서 세로 막대 칸 위치 (위→아래: 목록 · 추가 · 메시지 · 프로필)
        private static float LandSlotY(float portraitX) => 1f - portraitX;

        private static void ApplyFadeAndLandscape(Transform root, List<string> log)
        {
            // ── 거리별 흐림 + 대기 원근 ──
            var marker = Find(root, "Redesign0926Marker");
            if (marker != null) Ensure<R0926DistanceFade>(marker);   // 실행 때 FilterManager 반경(500m)에 맞춰 흐림·안개·카메라 거리(650m)를 다시 잡는다

            // ── 인디케이터 박스 X (이 기기에서 숨기기) ──
            if (marker != null)
            {
                var close = Ensure<R0926IndicatorClose>(marker);
                var closeSo = new SerializedObject(close);
                closeSo.FindProperty("icon").objectReferenceValue = Spr("r0926_x_glyph");     // 박스 색으로 칠하는 흰 X
                closeSo.FindProperty("boxCut").objectReferenceValue = Spr("r0926_box_cut");   // 오른쪽 위 꺾쇠를 뺀 박스
                closeSo.ApplyModifiedPropertiesWithoutUndo();
            }
            // 씬 안개 켜기 — RenderSettings 는 '활성 씬' 것만 바뀌므로 0926 을 잠깐 활성으로 (빌드 때 안개 변형이 남도록)
            var scene = root.gameObject.scene;
            var prevActive = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene))
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 60f;
                RenderSettings.fogEndDistance = 1200f;   // = 3D 오브젝트 반경 500m × 2.4 (R0926DistanceFade 와 같은 값)
                RenderSettings.fogColor = new Color(0.77f, 0.81f, 0.85f, 1f);
                UnityEngine.SceneManagement.SceneManager.SetActiveScene(prevActive);
            }

            // ── 가로 배치 ──
            var host = marker != null ? marker : root.gameObject;
            var orient = Ensure<R0926Orientation>(host);
            var slots = new List<R0926Orientation.Slot>();

            void Add(GameObject go, R0926Orientation.Snap land, float fitHeight = 0f,
                     R0926SafeInset.Edge pEdge = R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge lEdge = R0926SafeInset.Edge.Bottom)
            {
                if (go == null) return;
                var rt = RT(go);
                slots.Add(new R0926Orientation.Slot
                {
                    target = rt,
                    portrait = SnapOf(rt),
                    landscape = land,
                    fitHeight = fitHeight,
                    inset = go.GetComponent<R0926SafeInset>(),
                    portraitEdge = pEdge,
                    landscapeEdge = lEdge,
                });
            }

            R0926Orientation.Snap Rail() => S(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-RailMargin, 0), new Vector2(RailW, RailH));
            R0926Orientation.Snap RailSlot(float px) => S(new Vector2(0.5f, LandSlotY(px)), new Vector2(0.5f, LandSlotY(px)), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(RailW, RailH / 5f));
            R0926Orientation.Snap LeftCard() => S(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(60, 0), new Vector2(LandCardW, -80));
            // 틀(Clip0926) 없이 패널에 바로 놓인 카드 — 목록 카드(틀 위아래 20 + 카드 -80)와 같은 자리
            R0926Orientation.Snap ClipCard() => S(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(60, 20), new Vector2(LandCardW, -120));
            R0926Orientation.Snap BottomSheet(float h, float y) => S(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, y), new Vector2(LandSheetW, h));

            // 도크 + 버튼
            Add(Find(root, "Dock0926"), Rail(), 0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Right);
            Add(Find(root, "List_Button"), RailSlot(SlotList));
            Add(Find(root, "PlusButton"), RailSlot(SlotAdd));
            Add(Find(root, "Hunt_Button0926"), RailSlot(SlotHunt));
            Add(Find(root, "Message_Button"), RailSlot(SlotMsg));
            Add(Find(root, "MiniProfile"), RailSlot(SlotProfile));

            // 패널별 도크 거울 + 닫기 버튼
            foreach (var (panelName, closeName, slot) in new[]
            {
                ("ListPanel", "XButton_List", SlotList),
                ("MessagePanel", "CloseButton", SlotMsg),
                ("ChatRoomPanel", "CloseButton", SlotMsg),
                ("UploadPage", "XButton_Upload", SlotAdd),
                ("FullProfilePanel", "ProfileToggle0926", SlotProfile),
                ("FollowPanel", "DockClose0926", SlotProfile),
            })
            {
                var panel = Find(root, panelName);
                var mirror = panel != null ? panel.transform.Find("DockMirror0926") : null;
                if (mirror == null) continue;
                Add(mirror.gameObject, Rail(), 0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Right);
                var close = mirror.Find(closeName);
                if (close != null) Add(close.gameObject, RailSlot(slot));
            }

            // 위치 칩 → 오른쪽 아래, 도크 막대 밑 (12-01 대표님 「'지역명' 의 경우 우측하단 탭버튼 위치한 아래에 위치하도록」 · 예전: 왼쪽 아래 60, 90)
            // 오른쪽 끝을 막대와 맞추고 글이 길면 왼쪽으로 자란다 · 막대와 같이 오른쪽 안전영역을 따른다
            Add(Find(root, "LocationManagerPanel"),
                S(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), new Vector2(-RailMargin, LandChipY), new Vector2(600, 100)),
                0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Right);

            // 카드 → 왼쪽 열
            Add(Find(root, "Sheet0926"), LeftCard(), 0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Left);
            foreach (var n in new[] { "MessagePanel", "ChatRoomPanel", "FollowPanel" })
            {
                var p = Find(root, n);
                var bg = p != null ? (p.transform.Find("Background") ?? p.transform.Find("Clip0926/Background")) : null;
                if (bg != null) Add(bg.gameObject, LeftCard(), 0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Left);
            }
            // 0930 도크 윗선 틀 — 가로에서는 도크가 오른쪽 막대라 아래를 비워 둘 필요가 없다
            foreach (var n in new[] { "ListPanel", "MessagePanel", "ChatRoomPanel", "UploadPage", "FollowPanel" })
            {
                var p = Find(root, n);
                var clip = p != null ? p.transform.Find("Clip0926") : null;
                if (clip != null) Add(clip.gameObject, S(Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(0, -40)));
            }
            // 프로필 카드 · 프로필 편집 — 12-01 목록 창과 같은 틀 → 가로도 목록 카드처럼 왼쪽 열 (넘치는 내용은 R0926ProfileLayout 이 줄여 담는다)
            var prof = Find(root, "FullProfilePanel");
            var content = prof != null ? prof.transform.Find("Content") : null;
            if (content != null) Add(content.gameObject, ClipCard(), 0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Left);
            var peCard = prof != null ? prof.transform.Find("ProfileEdit0926/Card0926") : null;
            if (peCard != null) Add(peCard.gameObject, ClipCard(), 0, R0926SafeInset.Edge.Bottom, R0926SafeInset.Edge.Left);
            // 12-12 대표님 「모델추가, 보물찾기 등도 … 가로화면에서도 사용할 수 있도록」 — 추가 창(장소 · 3D 모델 · 보물찾기 카드가 옆으로 이어진 시트)도 목록 카드처럼 왼쪽 열.
            // 시트 폭 = 카드 폭 + 88(좌우 44) → 세 카드 모두 목록 카드와 같은 자리 · 폭(60 · LandCardW).
            // 옆 카드는 화면 밖에 둔다 (SwipePanelController 가 가로에선 화면 폭만큼 띄움 — 세로처럼 살짝 보이게 하면 화면 가운데에 통째로 보였다)
            // 칸이 카드보다 길면 카드 안에서 위아래로 넘긴다 (R0926LandScroll — LandScroll)
            var upSheet = Find(root, "UploadPage")?.transform.Find("Clip0926/UploadSheet0926");
            if (upSheet != null)
            {
                Add(upSheet.gameObject, S(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(16, 0), new Vector2(LandCardW + 88f, -80)));
                foreach (var n in new[] { "CubeUploadPage", "ModelUploadPage", "HuntUploadPage" })
                {
                    var c = upSheet.Find(n);
                    if (c == null) continue;
                    var crt = (RectTransform)c;   // 세로 폭(시트 − 194 · 보물찾기는 목록 여백)만 가로 폭으로 — 위아래는 세로 그대로
                    Add(c.gameObject, S(new Vector2(0.5f, crt.anchorMin.y), new Vector2(0.5f, crt.anchorMax.y), crt.pivot,
                        new Vector2(0, crt.anchoredPosition.y), new Vector2(LandCardW, crt.sizeDelta.y)));
                }
            }
            // 정보 수정 카드 — 장소 상세 위에 뜨는 창이라 가운데 (도크 막대에 닿지 않는 폭)
            var fixCard = Find(root, "Fixpage")?.transform.Find("FixUploadPage");
            if (fixCard != null) Add(fixCard.gameObject, S(new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(LandCardW, -80)));

            // 아래 시트들 → 가운데 폭 제한
            var more = Find(root, "MoreSheet0926");
            if (more != null) Add(more, BottomSheet(MoreSheetH, 40));   // 취소는 카드 안 칸 (v30)
            var rep = Find(root, "ReportSheet0926");
            var repCard = rep != null ? rep.transform.Find("Card0926") : null;   // 12-05 취소는 카드 안 「신고하기」 오른쪽
            if (repCard != null) Add(repCard.gameObject, BottomSheet(RT(repCard.gameObject).sizeDelta.y, 40));
            var askSheet = Find(root, "AskAISheet0926");
            if (askSheet != null)
            {
                var card = askSheet.transform.Find("Card0926");
                var cancel = askSheet.transform.Find("Cancel0926");
                if (card != null) Add(card.gameObject, BottomSheet(RT(card.gameObject).sizeDelta.y, 40 + 150 + 16));
                if (cancel != null) Add(cancel.gameObject, BottomSheet(150, 40));
            }
            foreach (var n in new[] { "PhotoSourceDialog", "ContinueCaptureDialog" })
            {
                var d = Find(root, n);
                var cc = d != null ? Find(d.transform, "ContentCard") : null;
                if (cc != null) Add(cc, BottomSheet(RT(cc).sizeDelta.y, 40));
            }
            // 숨긴 뒤 '되돌리기' 알림은 가로도 세로와 같은 화면 가운데 — 기본 알림 팝업(WarningText)처럼 옮기지 않는다 (11-19 L2 · 예전엔 아래쪽이라 가로 자리가 따로 있었다)
            var net = Find(root, "NetBanner0926");
            if (net != null) Add(net, S(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(LandSheetW, 220)), 0,
                R0926SafeInset.Edge.Top, R0926SafeInset.Edge.Top);

            // 장소 상세(FullScreenPanel) — 가로: 사진은 왼쪽 30% 자리, 글·버튼은 오른쪽 열 (도크 막대와 겹치지 않게)
            // 사진은 anchoredPosition(0,-200)을 DoubleTap3D 가 처음 열 때 기억해 넘김 애니메이션에 쓰므로 '앵커'만 옮긴다.
            // 앵커 y 0.637 = 가운데 + 200/1458 → 사진 중심이 화면 가운데.
            var full = Find(root, "FullScreenPanel");
            if (full != null)
            {
                const float colX = 0.72f;
                var photoSnap = S(new Vector2(0.3f, 0.637f), new Vector2(0.3f, 0.637f), new Vector2(0.5f, 0.5f), new Vector2(0, -200), new Vector2(1000, 1300));
                Add(Find(full.transform, "FullScreenImage"), photoSnap);
                Add(Find(full.transform, "PlaceInfoTextPanel"), photoSnap);
                Add(Find(full.transform, "Button_Previous"), S(new Vector2(0.3f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(1, 0.5f), new Vector2(-510, 0), new Vector2(150, 150)));
                Add(Find(full.transform, "Button_Next"), S(new Vector2(0.3f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(0, 0.5f), new Vector2(510, 0), new Vector2(150, 150)));
                Add(Find(full.transform, "TopUIPanel"), S(new Vector2(colX, 1), new Vector2(colX, 1), new Vector2(0.5f, 1), new Vector2(DetailRowX, 230), new Vector2(1400, 1000)));   // 「길안내」가 든 줄 가운데 (ApplyDetailGuide)
                Add(Find(full.transform, "PlaceName"), S(new Vector2(colX, 1), new Vector2(colX, 1), new Vector2(0.5f, 1), new Vector2(0, -300), new Vector2(1000, 200)));
                Add(Find(full.transform, "Roman0926"), S(new Vector2(colX, 1), new Vector2(colX, 1), new Vector2(0.5f, 1), new Vector2(0, -480), new Vector2(1000, 60)));
                var byText = S(new Vector2(colX, 1), new Vector2(colX, 1), new Vector2(0.5f, 1), new Vector2(0, -540), new Vector2(1000, 100));
                Add(Find(full.transform, "CreatedByText"), byText);
                Add(Find(full.transform, "TourAPI_Description"), byText);
                Add(Find(full.transform, "CommentPreviewPanel"), S(new Vector2(0.56f, 0), new Vector2(0.88f, 0), new Vector2(0.5f, 0), new Vector2(0, 190), new Vector2(0, 200)));
                // Button_Close — 12-03 부터 보이지 않는다 (ApplyDetailLift · 뒤로가기용으로만 남음) → 가로 자리도 두지 않는다

                // 가로 배치가 생겼으니 '세로로 돌려 주세요' 안내는 뺀다 (스마트 안경은 돌릴 수가 없다)
                var ph = full.GetComponent<R0926PortraitHint>();
                if (ph != null) Object.DestroyImmediate(ph);
                var hintObj = full.transform.Find("PortraitHint0926");
                if (hintObj != null) Object.DestroyImmediate(hintObj.gameObject);
            }

            var so = new SerializedObject(orient);
            var arr = so.FindProperty("slots");
            arr.arraySize = slots.Count;
            for (int i = 0; i < slots.Count; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                var sl = slots[i];
                e.FindPropertyRelative("target").objectReferenceValue = sl.target;
                WriteSnap(e.FindPropertyRelative("portrait"), sl.portrait);
                WriteSnap(e.FindPropertyRelative("landscape"), sl.landscape);
                e.FindPropertyRelative("fitHeight").floatValue = sl.fitHeight;
                e.FindPropertyRelative("inset").objectReferenceValue = sl.inset;
                e.FindPropertyRelative("portraitEdge").enumValueIndex = (int)sl.portraitEdge;
                e.FindPropertyRelative("landscapeEdge").enumValueIndex = (int)sl.landscapeEdge;
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            // 12-12 대표님 「가로화면에서도 사용할 수 있도록 … 레이아웃 잘 정리」 — 추가 · 정보 수정도 가로 자리가 생겼으니(위 · 넘겨 보는 판) '세로로 돌려 주세요' 안내는 뺀다
            foreach (var n in new[] { "UploadPage", "Fixpage" })
            {
                var hp = Find(root, n);
                if (hp == null) continue;
                var hph = hp.GetComponent<R0926PortraitHint>();
                if (hph != null) Object.DestroyImmediate(hph);
                var hobj = hp.transform.Find("PortraitHint0926");
                if (hobj != null) Object.DestroyImmediate(hobj.gameObject);
            }
            LandScroll(root, log);

            log.Add($"fade + landscape ok (slots {slots.Count})");
        }

        private static void PortraitHint(GameObject panel)
        {
            if (panel == null) return;
            var hint = FindOrCreate(panel.transform, "PortraitHint0926");
            hint.transform.SetAsLastSibling();
            Img(hint, null, new Color(0, 0, 0, 0.72f), Image.Type.Simple).raycastTarget = true;
            SetRect(RT(hint), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            OnTop(hint);
            var card = FindOrCreate(hint.transform, "Card0926");
            Img(card, Spr("r0926_pill"), new Color(Sheet.r, Sheet.g, Sheet.b, 0.98f), Image.Type.Sliced, 64f / 56f).raycastTarget = false;
            SetRect(RT(card), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1100, 360));
            var t = FindOrCreate(card.transform, "Label0926");
            Txt(t, "이 화면은 세로에서 쓰기 편해요\n휴대폰을 세로로 돌려 주세요", 44, Ink, TextAnchor.MiddleCenter, FontStyle.Bold).lineSpacing = 1.25f;
            var lrt = RT(t); lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one; lrt.offsetMin = new Vector2(60, 40); lrt.offsetMax = new Vector2(-60, -40);
            Loc(t, "이 화면은 세로에서 쓰기 편해요\n휴대폰을 세로로 돌려 주세요",
                "This screen works best upright\nPlease rotate your phone",
                "この画面は縦向きが使いやすいです\nスマホを縦にしてください",
                "此页面竖屏使用更方便\n请将手机竖过来",
                "Esta pantalla funciona mejor en vertical\nGira el teléfono");
            hint.SetActive(false);
            var ph = Ensure<R0926PortraitHint>(panel);
            var so = new SerializedObject(ph);
            so.FindProperty("hint").objectReferenceValue = hint;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static R0926Orientation.Snap SnapOf(RectTransform rt) => new R0926Orientation.Snap
        {
            anchorMin = rt.anchorMin, anchorMax = rt.anchorMax, pivot = rt.pivot,
            anchoredPosition = rt.anchoredPosition, sizeDelta = rt.sizeDelta,
        };

        private static R0926Orientation.Snap S(Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size) => new R0926Orientation.Snap
        {
            anchorMin = aMin, anchorMax = aMax, pivot = pivot, anchoredPosition = pos, sizeDelta = size,
        };

        private static void WriteSnap(SerializedProperty p, R0926Orientation.Snap s)
        {
            p.FindPropertyRelative("anchorMin").vector2Value = s.anchorMin;
            p.FindPropertyRelative("anchorMax").vector2Value = s.anchorMax;
            p.FindPropertyRelative("pivot").vector2Value = s.pivot;
            p.FindPropertyRelative("anchoredPosition").vector2Value = s.anchoredPosition;
            p.FindPropertyRelative("sizeDelta").vector2Value = s.sizeDelta;
        }
    }
}
