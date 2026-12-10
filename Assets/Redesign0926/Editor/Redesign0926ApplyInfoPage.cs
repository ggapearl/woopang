using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 장소 상세의 정보 글 쪽(PlaceInfoTextPanel — 사진 없는 공공데이터 · 역 · 터미널 · 가게) 새 모양 — 12-10 효딩쓰 전달
    /// 「공공데이터 장소 상세(사진 없이 정보값만 나오는 화면, 예: 광명약국 마포점)의 디자인이 엉망입니다. 우측 스크롤바 모양, 왼쪽 글자 잘림·겹침,
    ///  배경 위로 글이 비치는 문제를 새로 디자인해서 고쳐 주세요」.
    ///  · 판: 검정 78%(뒤 AR 글자 · 인디케이터가 글 사이로 비쳤다) → 시트와 같은 짙은 색 불투명 · 사진과 같은 둥근 모서리 + 옅은 테두리
    ///    (97% 도 해 봤다 — 리니어 색 공간이라 밝은 초록 · 주황 글자가 3% 로도 판 위에 또렷이 비쳤다)
    ///  · 글 칸: 판 위끝 · 왼쪽 끝에 붙어 첫 줄 · 첫 글자가 잘리던 것 → 좌우 72 · 위아래 56 안쪽 여백 · 가리개를 RectMask2D(위아래 40 흐림)로
    ///  · 스크롤 막대: 유니티 기본 흰 네모 막대(20 폭 · 회색 홈 · 늘 보임) → 판 안쪽 오른쪽 10 폭 둥근 막대(흰 26%) · 글이 넘칠 때만
    ///  · 글: 60 → 48(목록 이름과 같은 크기) · 줄 간격 1.18 · 항목 이름은 작은 회색 + 값은 그 아래 (R0926InfoText)
    /// 위로 밀어도 댓글이 열리지 않는 것은 DoubleTap3D.InfoScrollOwns (글이 넘칠 때 그 판 위에서 시작한 손가락)
    /// </summary>
    public static partial class Redesign0926Apply
    {
        private const float InfoPadX = 72f, InfoPadY = 56f, InfoBarW = 10f, InfoBarInset = 24f, InfoBarEnds = 64f;
        private const int InfoFade = 40, InfoFont = 48;
        private static readonly Color InfoBarColor = new Color(1f, 1f, 1f, 0.26f);

        private static void ApplyInfoPage(Transform root, List<string> log)
        {
            var full = Find(root, "FullScreenPanel");
            var panel = full != null ? Find(full.transform, "PlaceInfoTextPanel") : null;
            if (panel == null) { log.Add("정보 글 판: PlaceInfoTextPanel 없음"); return; }
            var pt = panel.transform;
            var c = new Vector2(0.5f, 0.5f);

            Img(panel, Spr("r0926_pill"), new Color(Sheet.r, Sheet.g, Sheet.b, 1f), Image.Type.Sliced, 1f).raycastTarget = true;   // 판 위 손가락은 이 창 몫 (OwnsTouch)
            var ring = FindOrCreate(pt, "Ring0926");
            ring.transform.SetAsFirstSibling();
            SetRect(RT(ring), Vector2.zero, Vector2.one, c, Vector2.zero, Vector2.zero);
            Img(ring, Spr("r0926_pill_ring"), new Color(1f, 1f, 1f, 0.08f), Image.Type.Sliced, 1f).raycastTarget = false;

            var sv = Find(pt, "Scroll View");
            var sr = sv != null ? sv.GetComponent<ScrollRect>() : null;
            if (sr == null || sr.viewport == null || sr.content == null) { log.Add("정보 글 판: Scroll View 없음"); return; }
            SetRect(RT(sv), Vector2.zero, Vector2.one, c, Vector2.zero, Vector2.zero);   // 예전엔 아래 150 을 비우고 위끝에 붙었다

            var vp = sr.viewport.gameObject;
            var mask = vp.GetComponent<Mask>();
            if (mask != null) Object.DestroyImmediate(mask);
            var rm = Ensure<RectMask2D>(vp);
            rm.softness = new Vector2Int(0, InfoFade);
            rm.padding = Vector4.zero;
            EditorUtility.SetDirty(rm);
            var vpImg = vp.GetComponent<Image>();
            if (vpImg != null) { vpImg.color = new Color(1f, 1f, 1f, 0f); vpImg.sprite = null; vpImg.raycastTarget = true; EditorUtility.SetDirty(vpImg); }   // 글 사이 빈 곳도 끌어 읽게
            var vrt = RT(vp);
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.pivot = new Vector2(0.5f, 1f);
            vrt.offsetMin = new Vector2(InfoPadX, InfoPadY - InfoFade);
            vrt.offsetMax = new Vector2(-InfoPadX, -(InfoPadY - InfoFade));
            EditorUtility.SetDirty(vrt);

            var content = sr.content.gameObject;
            var crt = RT(content);
            crt.anchorMin = new Vector2(0f, 1f); crt.anchorMax = new Vector2(1f, 1f); crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero; crt.sizeDelta = new Vector2(0f, crt.sizeDelta.y);
            EditorUtility.SetDirty(crt);
            var vlg = Ensure<VerticalLayoutGroup>(content);
            vlg.padding = new RectOffset(0, 0, InfoFade, InfoFade + 24);   // 흐린 띠만큼 안쪽에서 시작 — 맨 위 · 맨 아래 줄은 또렷하게
            vlg.childAlignment = TextAnchor.UpperLeft;
            vlg.childControlWidth = true; vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true; vlg.childForceExpandHeight = false;
            vlg.spacing = 0f;
            EditorUtility.SetDirty(vlg);
            var fit = Ensure<ContentSizeFitter>(content);
            fit.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            EditorUtility.SetDirty(fit);

            var tgo = Find(content.transform, "PlaceInfoText");
            if (tgo != null)
            {
                var t = Txt(tgo, null, InfoFont, Soft, TextAnchor.UpperLeft, FontStyle.Normal);
                t.lineSpacing = 1.18f;
                t.supportRichText = true;
                t.horizontalOverflow = HorizontalWrapMode.Wrap;
                t.verticalOverflow = VerticalWrapMode.Overflow;
                t.resizeTextForBestFit = false;
                t.raycastTarget = true;   // 글 위에서 끌어 읽는다
                EditorUtility.SetDirty(t);
            }
            else log.Add("정보 글 판: PlaceInfoText 없음");

            sr.horizontal = false; sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;   // 끝에서 살짝 늘어났다 돌아온다 — 더 없다는 느낌 (예전엔 딱 멈춤)
            sr.elasticity = 0.1f;
            sr.inertia = true; sr.decelerationRate = 0.135f;
            sr.scrollSensitivity = 30f;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;   // 다 보이는 글엔 막대가 없다

            var bar = sr.verticalScrollbar;
            if (bar != null)
            {
                var brt = RT(bar.gameObject);
                brt.anchorMin = new Vector2(1f, 0f); brt.anchorMax = new Vector2(1f, 1f); brt.pivot = new Vector2(1f, 0.5f);
                brt.offsetMin = new Vector2(-InfoBarInset - InfoBarW, InfoBarEnds);
                brt.offsetMax = new Vector2(-InfoBarInset, -InfoBarEnds);
                EditorUtility.SetDirty(brt);
                var track = bar.GetComponent<Image>();
                if (track != null) { track.color = new Color(1f, 1f, 1f, 0f); track.sprite = null; track.raycastTarget = false; EditorUtility.SetDirty(track); }
                var area = bar.handleRect != null ? bar.handleRect.parent as RectTransform : null;
                if (area != null) { area.offsetMin = Vector2.zero; area.offsetMax = Vector2.zero; EditorUtility.SetDirty(area); }
                if (bar.handleRect != null)
                {
                    bar.handleRect.offsetMin = Vector2.zero; bar.handleRect.offsetMax = Vector2.zero;
                    EditorUtility.SetDirty(bar.handleRect);
                    Img(bar.handleRect.gameObject, Spr("r0926_pill"), InfoBarColor, Image.Type.Sliced, 63f / (InfoBarW / 2f)).raycastTarget = false;
                }
                bar.transition = Selectable.Transition.None;
                bar.interactable = false;   // 보기만 — 끌기는 글 위에서
                EditorUtility.SetDirty(bar);
            }
            EditorUtility.SetDirty(sr);
            log.Add("정보 글 판: 짙은 카드 불투명 · 둥근 모서리 · 안쪽 여백 72/56 · 위아래 흐림 · 얇은 둥근 막대(넘칠 때만) · 글 48 · 항목 이름 38");
        }
    }
}
