using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-05 대표님 댓글 세 가지 —
        //  ① 댓글이 없으면 사진 아래 미리보기 줄에 하트가 없다 (안내 줄에는 누를 것이 없다)
        //  ② 하트는 글 줄 가운데 — 좋아요가 생기면 살짝 올라가고 그 아래 수 (미리보기 줄 · 댓글 창 줄), 좋아요를 거두면 제자리
        //  ③ 댓글이 없으면 댓글 창 목록 맨 위에 「아직 댓글이 없습니다. 첫 댓글을 남겨보세요!」 — 입력칸을 눌러 창이 올라와도
        // 운영 서버 대신 이 PC 의 가짜 댓글 서버(127.0.0.1:5098 — 세션 scratchpad 의 comment_stub.py)가 대답한다. 시험 아이디로 로그인한 척만 한다
        private const string CuStub = "http://127.0.0.1:5098";

        private static string CuPost(string path, string json)
        {
            using (var wc = new System.Net.WebClient())
            {
                wc.Encoding = System.Text.Encoding.UTF8;
                wc.Headers.Add("Content-Type", "application/json");
                try { return wc.UploadString(CuStub + path, json); }
                catch (System.Net.WebException e) { log.Add("  가짜 댓글 서버 " + path + " 실패: " + e.Message); return ""; }
            }
        }

        private static void PlanCommentUi()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            const string Me = "cume";
            CommentManager cm = null;
            DoubleTap3D dt = null;
            int id = -1, cid = -1;
            Func<int, GameObject> spawned = k => DataManager.Instance != null && DataManager.Instance.GetSpawnedObjects().TryGetValue(k, out var go) ? go : null;
            Func<int, DoubleTap3D> dtOf = k => spawned(k) != null ? spawned(k).GetComponentInChildren<DoubleTap3D>(true) : null;
            Func<DoubleTap3D, bool> open = d => d != null && d.fullscreenCanvasGroup != null && d.fullscreenCanvasGroup.gameObject.activeSelf;
            Func<string> none = () => R0926LocalizedText.Say("아직 댓글이 없습니다. 첫 댓글을 남겨보세요!", "No comments yet. Be the first to comment!",
                "コメントはまだありません。最初の一言をどうぞ！", "暂无评论。快来抢沙发吧！", "Aún no hay comentarios. ¡Sé el primero en comentar!");
            Func<string> preview = () => dt != null && dt.previewText != null ? dt.previewText.text : null;
            Func<List<CommentItem>> items = () =>
            {
                var l = new List<CommentItem>();
                if (cm != null && cm.commentContent != null)
                    foreach (Transform c in cm.commentContent)
                    {
                        var it = c.GetComponent<CommentItem>();
                        if (it != null && c.gameObject.activeSelf) l.Add(it);
                    }
                return l;
            };
            Func<R0926LikeLift> pLift = () => dt != null && dt.commentPreviewPanel != null ? dt.commentPreviewPanel.GetComponent<R0926LikeLift>() : null;
            Func<R0926LikeLift> iLift = () => items().Count > 0 && items()[0].likeButton != null ? items()[0].likeButton.GetComponent<R0926LikeLift>() : null;
            Func<bool> emptyShown = () => cm != null && cm.emptyText != null && cm.emptyText.gameObject.activeInHierarchy && cm.emptyText.text == none();
            // 두 칸 가운데의 높이 차 (화면 단위 → 부모 단위 — 하트는 제 크기를 0.5 로 줄여 쓰므로 제 배율이 아니라 부모 배율로 나눈다)
            Func<RectTransform, RectTransform, float> dy = (a, b) =>
            {
                var ca = new Vector3[4]; var cb = new Vector3[4];
                a.GetWorldCorners(ca); b.GetWorldCorners(cb);
                float scale = a.parent != null ? a.parent.lossyScale.y : a.lossyScale.y;
                return ((ca[0].y + ca[1].y) - (cb[0].y + cb[1].y)) * 0.5f / Mathf.Max(0.0001f, scale);
            };
            Action<string> seed = json => CuPost("/stub/seed", json);

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Wait(() =>
            {
                if (DataManager.Instance == null) return false;
                var map = DataManager.Instance.GetPlaceDataMap();
                foreach (var kv in DataManager.Instance.GetSpawnedObjects())
                    if (kv.Value != null && kv.Value.activeInHierarchy && map.ContainsKey(kv.Key) && dtOf(kv.Key) != null) { id = kv.Key; return true; }
                return false;
            }, 40f, "장면에 뜬 우팡 장소");
            Do(() =>
            {
                SessionState.SetBool(LoginReadyKey, true);   // 플레이를 끄면 덜어 둔 로그인 저장값을 되돌린다
                CommentManager.EditorBase = CuStub;
                cm = CommentManager.Instance;
                dt = dtOf(id);
                seed("{\"location_id\":" + id + ",\"comments\":[]}");
                SfLogin(true, "777001");
                LoginManager.Instance.CurrentUser.username = "hunt_test_" + Me;
            });
            Check(() => cm != null && dt != null && LoginManager.Instance.IsLoggedIn && CuPost("/stub/seed", "{\"location_id\":" + id + ",\"comments\":[]}").Contains("\"ok\""),
                  "준비: 가짜 댓글 서버(5098) · 시험 아이디 · 댓글 없는 장소");
            Check(() => pLift() != null && pLift().heart == (RectTransform)dt.previewLikeIcon.transform && pLift().count == dt.previewLikeCount && cm.emptyText != null,
                  "연결: 미리보기 줄 하트 + 수 (R0926LikeLift) · 댓글 창 빈 안내 (Empty0926)");

            // ① 댓글 없음 — 미리보기 줄에 하트도 수도 없다
            Do(() => typeof(DoubleTap3D).GetMethod("OnDoubleTapCube", F).Invoke(dt, null));
            Wait(() => open(dt), 10f, "장소 상세 열림");
            Wait(() => preview() == none(), 10f, "미리보기 — 댓글 없음");
            Sleep(0.4f);
            Shot("cu_preview_empty");
            Check(() =>
            {
                bool heart = dt.previewLikeIcon != null && dt.previewLikeIcon.gameObject.activeInHierarchy;
                string n = dt.previewLikeCount != null ? dt.previewLikeCount.text : "";
                log.Add($"  미리보기 하트 {(heart ? "보임" : "없음")} · 수 「{n}」");
                return !heart && string.IsNullOrEmpty(n);
            }, "① 댓글이 없으면 미리보기 줄에 하트 · 수 없음 (12-05)");

            // ③ 댓글 창 — 목록 맨 위 빈 안내 · 입력칸을 눌러 창이 올라와도
            Do(() => typeof(DoubleTap3D).GetMethod("OnCommentPreviewClicked", F).Invoke(dt, null));
            Wait(() => cm.IsPanelOpen && cm.commentPanel.activeInHierarchy, 5f, "댓글 창 열림");
            Wait(emptyShown, 6f, "빈 안내");
            Sleep(0.5f);
            Shot("cu_panel_empty");
            Check(() =>
            {
                var vp = cm.commentContent.parent as RectTransform;
                var c1 = new Vector3[4]; var c2 = new Vector3[4];
                vp.GetWorldCorners(c1); cm.emptyText.rectTransform.GetWorldCorners(c2);
                float fromTop = (c1[1].y - c2[1].y) / Mathf.Max(0.0001f, vp.lossyScale.y);
                log.Add($"  빈 안내 「{cm.emptyText.text}」 · 목록 위끝에서 {fromTop:0} 아래 · 댓글 줄 {items().Count}");
                return emptyShown() && items().Count == 0 && fromTop >= 0f && fromTop < 200f;
            }, "③ 댓글이 없으면 댓글 창 목록 맨 위에 「아직 댓글이 없습니다. 첫 댓글을 남겨보세요!」");
            Do(() => cm.ClosePanel());
            Wait(() => !cm.IsPanelOpen && !cm.commentPanel.activeInHierarchy, 5f, "댓글 창 닫힘");

            // ② 남의 댓글 하나 (좋아요 0) — 줄 하트는 줄 가운데 · 수 없음 · 빈 안내 사라짐
            Do(() =>
            {
                string r = CuPost("/stub/seed", "{\"location_id\":" + id + ",\"comments\":[{\"user_id\":\"777002\",\"username\":\"hunt_test_cuo1\",\"content\":\"좋아요를 눌러 볼 댓글\"}]}");
                var m = System.Text.RegularExpressions.Regex.Match(r ?? "", "\"ids\"\\s*:\\s*\\[(\\d+)");
                cid = m.Success ? int.Parse(m.Groups[1].Value) : -1;
                typeof(DoubleTap3D).GetMethod("OnCommentPreviewClicked", F).Invoke(dt, null);
            });
            Wait(() => items().Count == 1 && items()[0].CommentId == cid, 10f, "댓글 한 줄");
            Sleep(0.6f);
            Check(() => !emptyShown(), "댓글이 생기면 빈 안내는 사라진다");
            Check(() =>
            {
                var it = items()[0]; var lift = iLift();
                var heart = it.likeButton.transform.Find("HeartIcon") as RectTransform;
                float off = heart != null ? dy(heart, (RectTransform)it.likeButton.transform) : 999f;
                log.Add($"  줄 하트 — 누르는 칸 가운데와 {off:0.0} 차이 · 수 「{it.likeCountText.text}」 · 올라감 {(lift != null && lift.Raised ? "예" : "아니오")}");
                return lift != null && !lift.Raised && Mathf.Abs(off) < 2f && string.IsNullOrEmpty(it.likeCountText.text);
            }, "② 좋아요 0 — 댓글 줄 하트는 줄 가운데 (수 자리 때문에 위로 쏠리지 않음) · 수 없음");
            Do(() => items()[0].OnLikeClicked());
            Wait(() => iLift() != null && iLift().Raised && iLift().Progress >= 1f, 3f, "줄 하트 올라감");
            Wait(() => items()[0].likeCountText.text == "1", 5f, "서버 답 — 1");
            Sleep(0.3f);
            Shot("cu_item_liked");
            Check(() =>
            {
                var it = items()[0]; var lift = iLift();
                var heart = it.likeButton.transform.Find("HeartIcon") as RectTransform;
                float up = dy(heart, (RectTransform)it.likeButton.transform);
                float countDy = dy(it.likeCountText.rectTransform, heart);
                float a = it.likeCountText.canvasRenderer.GetAlpha();
                log.Add($"  좋아요 1 — 하트 {up:0.0} 올라감 · 수 「{it.likeCountText.text}」 하트보다 {-countDy:0.0} 아래 · 수 투명도 {a:0.00}");
                return up > lift.lift * 0.9f && countDy < -30f && a > 0.95f && it.likeCountText.text == "1";
            }, "② 좋아요를 누르면 하트가 살짝 올라가고 그 아래 수 「1」");
            Do(() => cm.ClosePanel());
            Wait(() => !cm.IsPanelOpen && !cm.commentPanel.activeInHierarchy, 5f, "댓글 창 닫힘");

            // ② 미리보기 줄 — 좋아요 1 인 댓글: 하트가 올라가고 그 아래 수
            Wait(() => preview() != null && preview().Contains("좋아요를 눌러 볼 댓글") && pLift() != null && pLift().Raised && pLift().Progress >= 1f, 10f, "미리보기 — 좋아요 1");
            Sleep(0.3f);
            Shot("cu_preview_liked");
            Check(() =>
            {
                var lift = pLift();
                var text = dt.previewText.rectTransform;
                float up = dy((RectTransform)dt.previewLikeIcon.transform, text);
                float countDy = dy(dt.previewLikeCount.rectTransform, (RectTransform)dt.previewLikeIcon.transform);
                float a = dt.previewLikeCount.canvasRenderer.GetAlpha();
                log.Add($"  미리보기 하트 — 글 줄 가운데보다 {up:0.0} 위 · 수 「{dt.previewLikeCount.text}」 하트보다 {-countDy:0.0} 아래 · 투명도 {a:0.00} · 하트 {(dt.previewLikeIcon.gameObject.activeInHierarchy ? "보임" : "없음")}");
                return dt.previewLikeIcon.gameObject.activeInHierarchy && up > lift.lift * 0.9f && up < lift.lift * 1.1f && countDy < -30f && a > 0.95f && dt.previewLikeCount.text == "1";
            }, "② 미리보기 줄 — 좋아요가 있으면 하트가 살짝 위 · 그 아래 수 「1」");

            // 좋아요를 거두면 — 하트는 다시 글 줄 가운데 · 수는 사라진다 (미리보기 줄도 바로)
            // 다시 열면 예전 줄을 지우고(그 프레임 끝에 사라진다) 새로 받는다 — 지워지기 직전의 예전 줄을 새 목록으로 보지 않게
            CommentItem oldItem = null;
            Do(() => { oldItem = items().Count > 0 ? items()[0] : null; typeof(DoubleTap3D).GetMethod("OnCommentPreviewClicked", F).Invoke(dt, null); });
            Wait(() => items().Count == 1 && items()[0] != oldItem && iLift() != null && iLift().Raised, 10f, "다시 연 댓글 창 (새로 받은 줄 · 좋아요 1)");
            Sleep(0.4f);
            Do(() => items()[0].OnLikeClicked());
            Wait(() => iLift() != null && !iLift().Raised && iLift().Progress <= 0f, 3f, "줄 하트 내려옴");
            Wait(() => string.IsNullOrEmpty(items()[0].likeCountText.text), 5f, "수 사라짐");
            Check(() =>
            {
                var it = items()[0];
                var heart = it.likeButton.transform.Find("HeartIcon") as RectTransform;
                float off = dy(heart, (RectTransform)it.likeButton.transform);
                log.Add($"  좋아요 거둠 — 줄 하트 {off:0.0} · 수 「{it.likeCountText.text}」");
                return Mathf.Abs(off) < 2f && string.IsNullOrEmpty(it.likeCountText.text);
            }, "② 좋아요를 거두면 줄 하트는 다시 줄 가운데 · 수 사라짐");
            Do(() => cm.ClosePanel());
            Wait(() => !cm.IsPanelOpen && pLift() != null && !pLift().Raised && pLift().Progress <= 0f, 10f, "미리보기 하트 내려옴");
            Sleep(0.3f);
            Shot("cu_preview_unliked");
            Check(() =>
            {
                float off = dy((RectTransform)dt.previewLikeIcon.transform, dt.previewText.rectTransform);
                log.Add($"  미리보기 하트 — 글 줄 가운데와 {off:0.0} 차이 · 수 「{dt.previewLikeCount.text}」");
                return dt.previewLikeIcon.gameObject.activeInHierarchy && Mathf.Abs(off) < 2f && string.IsNullOrEmpty(dt.previewLikeCount.text);
            }, "② 좋아요 0 — 미리보기 하트는 글 줄 가운데 (예전엔 30 위로 쏠림) · 수 없음");

            // ③ 다시 댓글이 없는 장소 — 입력칸을 눌러 창이 올라와도 빈 안내는 맨 위에 (에디터 키보드 흉내가 남아 미리보기 줄을 가리므로 맨 끝에)
            CommentItem lastItem = null;
            Do(() =>
            {
                lastItem = items().Count > 0 ? items()[0] : null;
                CuPost("/stub/seed", "{\"location_id\":" + id + ",\"comments\":[]}");
                typeof(DoubleTap3D).GetMethod("OnCommentPreviewClicked", F).Invoke(dt, null);
            });
            Wait(() => cm.IsPanelOpen && (lastItem == null || !lastItem.gameObject.activeInHierarchy) && items().Count == 0 && emptyShown(), 10f, "다시 연 빈 댓글 창");
            KbUpFor(CommentMkh);   // 기기처럼 키보드 높이까지 — 입력줄이 키보드 위로 올라온다
            Sleep(0.4f);
            Shot("cu_panel_empty_typing");
            Check(() => emptyShown() && items().Count == 0, "③ 입력칸을 눌러 창이 올라와도 빈 안내는 맨 위에 그대로");
            Check(() =>
            {
                var k = CommentMkh();
                if (k == null || k.inputAreaRect == null || cm.emptyText == null) return false;
                Rect bar = ScreenRect(k.inputAreaRect), msg = ScreenRect(cm.emptyText.rectTransform);
                float kb = k.editorKeyboardPreviewObj != null ? ScreenRect((RectTransform)k.editorKeyboardPreviewObj.transform).yMax : 0f;
                log.Add($"  키보드 위 {kb:0} · 입력줄 y {bar.yMin:0}~{bar.yMax:0} x {bar.xMin:0}~{bar.xMax:0} · 빈 안내 y {msg.yMin:0}~{msg.yMax:0} (화면 {Screen.width}x{Screen.height})");
                return KbUp(k) && bar.yMin >= kb - 1f && msg.yMin > bar.yMax && msg.yMax <= Screen.height && bar.xMin >= -1f && bar.xMax <= Screen.width + 1f;
            }, "③ 키보드 위에 입력줄 · 그 위에 빈 안내 (입력줄은 화면 안)");
            Do(KeyboardDown);

            Do(() =>
            {
                if (cm != null && cm.IsPanelOpen) cm.ClosePanel();
                DoubleTap3D.CloseShown();
                CommentManager.EditorBase = null;
                SfLogin(false);
            });
        }
    }
}
