using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「메인사진 촬영할 때 '하단탭' 'x닫기' 버튼이 아예 사라지거든? … 다른 창 발생했을 때 하단 탭버튼 사라지는 이슈 … 터치는 안되더라도 잘 위치하도록」
        //  · 사진 자르기: 도크가 자르기 화면 위에 그대로 보임(누름 없음) · 추가 칸에 X '닫기' · 아래 세 칸은 도크 위
        //  · AR 미리보기: 추가 칸에 X '닫기' · 도크 칸은 안 눌림 → 닫으면 원래대로
        //  · 사진 고르기 · 계속 촬영 시트는 도크 위 · 「계속 촬영」은 오른쪽
        //  · 사진 크게 보기: 도크가 그 위에 그대로 · 아래 알약은 도크 위 → 닫으면 도크를 다시 누를 수 있음
        private static void PlanDockKeep()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            CubeUploadManager cum = null;
            R0926PhotoCrop crop = null;
            R0926PhotoView view = null;
            R0926DockKeep keep = null;
            bool completed = false;

            Func<Texture2D> quad = () =>
            {
                const int w = 800, h = 600;
                var src = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var px = new Color32[w * h];
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                        px[y * w + x] = y < h / 2 ? (x < w / 2 ? new Color32(255, 0, 0, 255) : new Color32(0, 255, 0, 255)) : (x < w / 2 ? new Color32(0, 0, 255, 255) : new Color32(255, 255, 0, 255));
                src.SetPixels32(px);
                src.Apply();
                return src;
            };
            Func<Vector2, GameObject> topAt = p =>
            {
                var es = UnityEngine.EventSystems.EventSystem.current;
                var hits = new List<UnityEngine.EventSystems.RaycastResult>();
                es.RaycastAll(new UnityEngine.EventSystems.PointerEventData(es) { position = p }, hits);
                return hits.Count > 0 ? hits[0].gameObject : null;
            };
            Func<RectTransform> dock = () => Find("Dock0926") as RectTransform;
            Func<RectTransform> held = () => Find("Dock0926/HeldX0926") as RectTransform;
            Func<Canvas> dockCanvas = () => dock() != null ? dock().GetComponent<Canvas>() : null;
            Func<string, bool> slotHit = n =>
            {
                var cg = Find("Dock0926/" + n)?.GetComponent<CanvasGroup>();
                return cg != null && cg.blocksRaycasts;
            };
            // 도크 칸 가운데를 누르면 무엇이 받는지 — 도크 밖(덮는 화면)이 받거나 도크 바탕이면 '안 눌림'
            Func<string, string> pressAt = n =>
            {
                var rt = Find("Dock0926/" + n) as RectTransform;
                if (rt == null) return "칸 없음";
                var hit = topAt(ScreenRect(rt).center);
                return hit == null ? "없음" : hit.transform.IsChildOf(rt) ? "그 칸" : hit.name;
            };
            Func<string> heldDesc = () =>
            {
                var h = held();
                var plus = Find("Dock0926/PlusButton") as RectTransform;
                if (h == null || plus == null) return "X 없음";
                var icon = h.Find("Icon0926")?.GetComponent<Image>();
                return $"X {(h.gameObject.activeInHierarchy ? "보임" : "숨음")} · 자리 {(h.anchoredPosition - plus.anchoredPosition).magnitude:0.#} 차 · 그림 {(icon != null && icon.sprite != null ? icon.sprite.name : "-")}";
            };
            Func<bool> heldAtPlus = () =>
            {
                var h = held();
                var plus = Find("Dock0926/PlusButton") as RectTransform;
                var icon = h != null ? h.Find("Icon0926")?.GetComponent<Image>() : null;
                var look = Find("UploadPage/DockMirror0926/XButton_Upload/Icon0926")?.GetComponent<Image>();
                return h != null && plus != null && h.gameObject.activeInHierarchy && (h.anchoredPosition - plus.anchoredPosition).magnitude < 1f
                    && h.anchorMin == plus.anchorMin && h.sizeDelta == plus.sizeDelta && icon != null && look != null && icon.sprite == look.sprite;
            };
            Func<float> dockTop = () => ScreenRect(dock()).yMax;

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Do(() =>
            {
                cum = UnityEngine.Object.FindAnyObjectByType<CubeUploadManager>(FindObjectsInactive.Include);
                crop = UnityEngine.Object.FindAnyObjectByType<R0926PhotoCrop>(FindObjectsInactive.Include);
                view = Mpm() != null ? Mpm().photoView : null;
                keep = UnityEngine.Object.FindAnyObjectByType<R0926DockKeep>(FindObjectsInactive.Include);
            });

            // 0) 연결
            Check(() =>
            {
                Func<string, object> kf = n => typeof(R0926DockKeep).GetField(n, F).GetValue(keep);
                var takers = keep != null ? (GameObject[])kf("takers") : null;
                var mirrors = keep != null ? (RectTransform[])kf("mirrors") : null;
                string tk = takers == null ? "-" : string.Join(",", Array.ConvertAll(takers, t => t != null ? t.name : "null"));
                log.Add($"  연결: 도크 {(keep != null && keep.transform == dock() ? "O" : "X")} · X {(held() != null ? held().name : "없음")}({(held() != null && held().gameObject.activeSelf ? "켜짐" : "꺼짐")}) · 가져가는 화면 [{tk}] · X 틀 {(mirrors != null ? mirrors.Length : 0)} · 사진 보기 {(view != null ? "O" : "X")}");
                return keep != null && keep.transform == dock() && held() != null && !held().gameObject.activeSelf && kf("plusSlot") != null && kf("page") != null
                    && kf("lookIcon") != null && takers != null && takers.Length == 2 && Array.IndexOf(takers, crop.gameObject) >= 0
                    && mirrors != null && mirrors.Length == 6 && Array.IndexOf(mirrors, null) < 0 && view != null;
            }, "연결: 도크에 R0926DockKeep · 추가 칸 X(꺼짐) · 자르기 · AR 미리보기 · X 틀 6");
            Check(() => dockCanvas() == null && slotHit("List_Button") && slotHit("PlusButton"), "처음: 도크는 원래 캔버스 그대로 · 칸이 눌림");

            // 1) 장소 추가 → 대표 사진 → 자르기 화면
            Do(() => Click("Dock0926/PlusButton"));
            Sleep(1.2f);
            Do(() => { completed = false; typeof(CubeUploadManager).GetMethod("ProcessCropAndDisplay", F).Invoke(cum, new object[] { quad(), (Action)(() => completed = true) }); });
            Sleep(0.8f);
            Shot("dk_crop");
            Check(() =>
            {
                var dc = dockCanvas();
                var cc = crop.GetComponent<Canvas>();
                bool ray = dock().GetComponent<GraphicRaycaster>() != null;
                log.Add($"  자르기: 열림 {crop.IsOpen} · 추가 창 {(Active("UploadPage") ? "보임" : "숨음")} · 도크 순서 {(dc != null ? (dc.overrideSorting ? dc.sortingOrder.ToString() : "덮지 않음") : "없음")} / 자르기 {(cc != null ? cc.sortingOrder : -1)} · 누름 받개 {(ray ? "있음" : "없음")} · {heldDesc()}");
                return crop.IsOpen && !Active("UploadPage") && dc != null && dc.overrideSorting && cc != null && dc.sortingOrder > cc.sortingOrder && !ray && R0926DockKeep.Lifted;
            }, "자르기: 도크가 자르기 화면 위로 (누름 받개 없음)");
            Check(() => heldAtPlus(), "자르기: 추가 칸 자리에 X '닫기' (추가 창 X 와 같은 그림)");
            Check(() =>
            {
                string a = pressAt("List_Button"), b = pressAt("Message_Button"), c = pressAt("Hunt_Button0926");
                log.Add($"  자르기 중 도크 칸 누름: 목록→{a} · 메세지→{b} · 보물찾기→{c}");
                return a != "그 칸" && b != "그 칸" && c != "그 칸";
            }, "자르기: 도크 칸은 보이기만 하고 안 눌림");
            Check(() =>
            {
                var bar = (RectTransform)typeof(R0926PhotoCrop).GetField("bar", F).GetValue(crop);
                var frame = (RectTransform)typeof(R0926PhotoCrop).GetField("frame", F).GetValue(crop);
                Rect br = ScreenRect(bar), fr = ScreenRect(frame);
                // 화면 높이는 UI 바탕(루트 캔버스)으로 — 시험 중 Screen.height 가 잠깐 엉뚱하게(20) 읽힐 때가 있다
                Rect sr = ScreenRect((RectTransform)bar.GetComponentInParent<Canvas>().rootCanvas.transform);
                log.Add($"  자르기 배치: 도크 윗선 {dockTop():0} · 세 칸 카드 ({br.yMin:0}~{br.yMax:0}) · 틀 ({fr.yMin:0}~{fr.yMax:0}) · UI 바탕 높이 {sr.yMax:0}");
                return br.yMin > dockTop() && fr.yMin > br.yMax && fr.yMax <= sr.yMax && Mathf.Abs(fr.width - fr.height) < 2f;
            }, "자르기: 아래 세 칸은 도크 위 · 틀은 그 위 (정사각형 · 화면 안)");

            // 2) 취소 → 추가 창 · 도크는 원래대로
            Do(() => crop.Cancel());
            Sleep(0.5f);
            Check(() =>
            {
                log.Add($"  취소 뒤: 추가 창 {(Active("UploadPage") ? "보임" : "숨음")} · 도크 캔버스 {(dockCanvas() != null ? "남음" : "걷힘")} · {heldDesc()}");
                return Active("UploadPage") && dockCanvas() == null && !held().gameObject.activeSelf && !R0926DockKeep.Lifted && !R0926DockKeep.Away;
            }, "취소: 추가 창으로 · 도크 캔버스 걷힘 · X 는 추가 창 것만");

            // 3) 다시 자르기 → 완료 → AR 미리보기 — 추가 칸 X 를 지키고 도크 칸은 잠금
            Do(() => { completed = false; typeof(CubeUploadManager).GetMethod("ProcessCropAndDisplay", F).Invoke(cum, new object[] { quad(), (Action)(() => completed = true) }); });
            Sleep(0.8f);
            Do(() => crop.Done());
            Wait(() => completed, 6f, "자르기 끝");
            Sleep(1.0f);
            Shot("dk_preview");
            Check(() =>
            {
                bool preview = Active("ARPreviewPanel");
                log.Add($"  AR 미리보기: {(preview ? "보임" : "없음")} · 추가 창 {(Active("UploadPage") ? "보임" : "숨음")} · {heldDesc()} · 도크 캔버스 {(dockCanvas() != null ? "있음" : "없음")} · 잠금 {R0926DockKeep.Away}");
                return preview && !Active("UploadPage") && heldAtPlus() && dockCanvas() == null && R0926DockKeep.Away;
            }, "AR 미리보기: 추가 칸에 X '닫기' 그대로 (예전엔 빈칸)");
            Check(() =>
            {
                string a = pressAt("List_Button"), b = pressAt("Message_Button"), c = pressAt("Hunt_Button0926");
                log.Add($"  미리보기 중 도크 칸 누름: 목록→{a} · 메세지→{b} · 보물찾기→{c}");
                return !slotHit("List_Button") && !slotHit("Message_Button") && !slotHit("Hunt_Button0926") && a != "그 칸" && b != "그 칸" && c != "그 칸";
            }, "AR 미리보기: 도크 칸은 보이기만 하고 안 눌림 (미리보기 위에 다른 창이 열리지 않게)");
            Do(() => Click("ARPreviewPanel/MessageContainer/ButtonContainer/CancelButton"));
            Sleep(1.2f);
            Check(() =>
            {
                log.Add($"  미리보기 닫은 뒤: 추가 창 {(Active("UploadPage") ? "보임" : "숨음")} · {heldDesc()} · 잠금 {R0926DockKeep.Away} · 목록 칸 눌림 {slotHit("List_Button")}");
                return Active("UploadPage") && !held().gameObject.activeSelf && !R0926DockKeep.Away && slotHit("List_Button");
            }, "미리보기를 닫으면: 추가 창 · X 는 추가 창 것 · 도크 칸 다시 눌림");

            // 4) 사진 고르기 시트 · 계속 촬영 시트 — 도크 위
            Do(() => UnityEngine.Object.FindAnyObjectByType<PhotoSourceDialog>(FindObjectsInactive.Include).Show("대표 사진", () => { }, () => { }));
            Sleep(0.6f);
            Shot("dk_photosource");
            Check(() =>
            {
                var card = Find("PhotoSourceDialog/DialogPanel/BottomContainer/ContentCard") as RectTransform;
                Rect cr = card != null ? ScreenRect(card) : default;
                log.Add($"  사진 고르기 시트: 카드 ({cr.yMin:0}~{cr.yMax:0}) · 도크 윗선 {dockTop():0}");
                return card != null && card.gameObject.activeInHierarchy && cr.yMin > dockTop();
            }, "사진 고르기 시트: 도크 위에 뜸 (도크가 가려지지 않음)");
            Do(() => Click("PhotoSourceDialog/DialogPanel/BottomContainer/ContentCard/ButtonRow/CancelButton"));
            Sleep(0.6f);
            Do(() => UnityEngine.Object.FindAnyObjectByType<ContinueCaptureDialog>(FindObjectsInactive.Include).Show("추가 사진 1/10", () => { }, () => { }));
            Sleep(0.6f);
            Shot("dk_continue");
            Check(() =>
            {
                var dlg = UnityEngine.Object.FindAnyObjectByType<ContinueCaptureDialog>(FindObjectsInactive.Include);
                var card = dlg != null ? Find("ContinueCaptureDialog/DialogPanel/BottomContainer/ContentCard") as RectTransform : null;
                var yes = dlg != null ? typeof(ContinueCaptureDialog).GetField("yesButton", F).GetValue(dlg) as Button : null;
                var no = dlg != null ? typeof(ContinueCaptureDialog).GetField("noButton", F).GetValue(dlg) as Button : null;
                Rect cr = card != null ? ScreenRect(card) : default;
                string yt = (typeof(ContinueCaptureDialog).GetField("yesButtonText", F).GetValue(dlg) as Text)?.text, nt = (typeof(ContinueCaptureDialog).GetField("noButtonText", F).GetValue(dlg) as Text)?.text;
                string wy = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText("yes_continue") : "Continue", wn = LocalizationManager.Instance != null ? LocalizationManager.Instance.GetText("no_finish") : "Done";
                Rect yr = yes != null ? ScreenRect((RectTransform)yes.transform) : default, nr = no != null ? ScreenRect((RectTransform)no.transform) : default;
                log.Add($"  계속 촬영 시트: 카드 ({cr.yMin:0}~{cr.yMax:0}) · 도크 윗선 {dockTop():0} · 왼쪽 「{nt}」({nr.center.x:0}) · 오른쪽 「{yt}」({yr.center.x:0})");
                return card != null && cr.yMin > dockTop() && yr.center.x > nr.center.x && yt == wy && nt == wn;
            }, "계속 촬영 시트: 도크 위 · 「계속 촬영」은 오른쪽 · 「완료」는 왼쪽 (기기 언어 글자)");
            Do(() =>
            {
                var dlg = UnityEngine.Object.FindAnyObjectByType<ContinueCaptureDialog>(FindObjectsInactive.Include);
                (typeof(ContinueCaptureDialog).GetField("noButton", F).GetValue(dlg) as Button)?.onClick.Invoke();
            });
            Sleep(0.6f);
            Do(() => Click("UploadPage/DockMirror0926/XButton_Upload"));
            Sleep(1.0f);
            Check(() => !Active("UploadPage") && Active("Dock0926/PlusButton") && slotHit("PlusButton"), "추가 창 닫힘 · + 칸 다시");

            // 5) 사진 크게 보기 — 도크가 그 위에 그대로 · 아래 알약은 도크 위 (받을 곳이 없는 주소 — 운영 서버에 묻지 않는다)
            Do(() =>
            {
                var t = quad();
                var r = new R0926ChatPhoto.Ref { url = "http://127.0.0.1:9/dk_none.jpg", file = "dk_none_800x600.jpg", w = 800, h = 600 };
                typeof(R0926PhotoView).GetMethod("Show", F).Invoke(view, new object[] { new[] { r }, new Texture[] { t }, 0, false });
            });
            Sleep(0.8f);
            Shot("dk_view");
            Check(() =>
            {
                var dc = dockCanvas();
                var vc = view.GetComponent<Canvas>();
                var bar = (RectTransform)typeof(R0926PhotoView).GetField("bar", F).GetValue(view);
                var frame = (RectTransform)typeof(R0926PhotoView).GetField("frame", F).GetValue(view);
                Rect br = ScreenRect(bar), fr = ScreenRect(frame);
                string a = pressAt("List_Button");
                log.Add($"  사진 보기: 열림 {view.IsOpen} · 도크 순서 {(dc != null ? dc.sortingOrder.ToString() : "없음")} / 보기 {(vc != null ? vc.sortingOrder : -1)} · 도크 윗선 {dockTop():0} · 알약 ({br.yMin:0}~{br.yMax:0}) · 사진 자리 ({fr.yMin:0}~{fr.yMax:0}) · 목록 칸 누름→{a}");
                return view.IsOpen && dc != null && vc != null && dc.overrideSorting && dc.sortingOrder > vc.sortingOrder && br.yMin > dockTop() && fr.yMin > br.yMax && a != "그 칸";
            }, "사진 크게 보기: 도크가 위에 그대로 (안 눌림) · 아래 알약 · 사진은 도크 위");
            Do(() => view.Close());
            Sleep(0.5f);
            Check(() =>
            {
                log.Add($"  보기 닫은 뒤: 도크 캔버스 {(dockCanvas() != null ? "남음" : "걷힘")} · 목록 칸 누름→{pressAt("List_Button")}");
                return !view.IsOpen && dockCanvas() == null && pressAt("List_Button") == "그 칸";
            }, "사진 보기를 닫으면: 도크 캔버스 걷힘 · 도크 칸 다시 눌림");
        }
    }
}
