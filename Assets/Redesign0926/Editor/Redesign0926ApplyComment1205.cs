using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-05 대표님 댓글 세 가지.
    ///  · 사진 아래 미리보기 줄 — 하트 + 수를 R0926LikeLift 로: 수가 없으면 하트가 글 줄 가운데 (예전엔 수 자리 때문에 늘 30 위로 쏠려 있었다),
    ///    좋아요가 생기면 하트가 살짝 올라가고 그 아래 수. 댓글이 없으면 하트를 숨기는 건 DoubleTap3D.RefreshCommentPreview
    ///  · 댓글 창 줄의 하트는 CommentItem 이 실행 때 같은 부품을 붙인다 (프리팹 줄은 그때그때 만든다)
    ///  · 댓글 창 — 댓글이 하나도 없으면 목록 맨 위 「아직 댓글이 없습니다. 첫 댓글을 남겨보세요!」 (Scroll View/Viewport/Empty0926 · 보이기는 CommentManager)
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float PreviewHeartLift = 26f, PreviewCountBelow = 64f;

        private static void ApplyComment1205(Transform root, List<string> log)
        {
            var full = Find(root, "FullScreenPanel");
            var preview = full != null ? Find(full.transform, "CommentPreviewPanel") : null;
            var heart = preview != null ? preview.transform.Find("PreviewLike") : null;
            var count = preview != null ? preview.transform.Find("PreviewLikeCount") : null;
            if (heart != null && count != null)
            {
                var hr = (RectTransform)heart;
                var lift = Ensure<R0926LikeLift>(preview);
                lift.heart = hr;
                lift.count = count.GetComponent<Text>();
                lift.heartRest = new Vector2(hr.anchoredPosition.x, 0f);   // 글 줄 가운데 — 미리보기 글(PreviewText)은 줄 칸 세로 가운데
                lift.lift = PreviewHeartLift;
                lift.countBelow = PreviewCountBelow;
                hr.anchoredPosition = lift.heartRest;
                var cr = (RectTransform)count;
                cr.anchoredPosition = new Vector2(cr.anchoredPosition.x, lift.heartRest.y + PreviewHeartLift - PreviewCountBelow);
                EditorUtility.SetDirty(lift);
                EditorUtility.SetDirty(hr);
                EditorUtility.SetDirty(cr);
            }
            else log.Add("댓글 미리보기 하트: PreviewLike · PreviewLikeCount 없음");

            var cm = FindInScene<CommentManager>(root.gameObject);
            var viewport = cm != null && cm.commentContent != null ? cm.commentContent.parent : null;
            if (viewport != null)
            {
                var go = FindOrCreate(viewport, "Empty0926");
                SetRect(RT(go), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(-120f, 140f));
                var t = Txt(go, "아직 댓글이 없습니다. 첫 댓글을 남겨보세요!", 46, new Color(1f, 1f, 1f, 0.72f), TextAnchor.MiddleCenter, FontStyle.Normal);
                t.raycastTarget = false;   // 목록 끌기 · 입력칸 누르기를 막지 않게
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                go.transform.SetAsLastSibling();
                go.SetActive(false);
                cm.emptyText = t;
                EditorUtility.SetDirty(cm);
            }
            else log.Add("댓글 창 빈 안내: CommentManager · 목록(Content) 없음");
            log.Add("comment 1205 ok");
        }
    }
}
