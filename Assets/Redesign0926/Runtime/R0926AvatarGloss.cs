using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 사진 왼쪽 위 빛 — 12-06 대표님 「각 프로필 사진도 왼쪽 위 빛번짐(우팡앱 로고마냥) 그거 살짝 넣어서 발생하도록 하자」.
/// 앱 아이콘 C안의 빛(왼쪽 위에서 퍼지는 빛 · 유리 반사 띠 · 테두리 윗빛)을 원에 맞춘 그림 한 장(r0926_avatar_gloss · 흰색 + 투명도)을 사진 위에 얹는다.
///  · 사진(Graphic)의 자식 Gloss0926 — 맨 위 · 누르기 안 받음 · 칸 안 정사각형 가운데. 사진을 자르는 원(Mask) 안이라 같이 잘린다
///  · 내 사진(도크) · 프로필 창 큰 사진은 3D 모델 모습까지 덮게 자르는 원(AvatarMask) 맨 위에 — Redesign0926 적용(ApplyAvatarGloss)이 만든다
///  · 그림은 ProfileManager(avatarGloss)가 켜질 때 넘겨준다. 줄을 다시 쓰는 목록은 사람이 아닌 줄에서 끈다 (Put(g, false))
/// </summary>
public static class R0926AvatarGloss
{
    public const string Name = "Gloss0926";
    public static Sprite Sprite;

    public static void Put(Graphic photo, bool on = true)
    {
        if (photo == null) return;
        var t = photo.transform.Find(Name);
        if (!on || Sprite == null)
        {
            if (t != null && t.gameObject.activeSelf) t.gameObject.SetActive(false);
            return;
        }
        if (t == null)
        {
            var go = new GameObject(Name, typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter), typeof(LayoutElement), typeof(R0926SkinIgnore));
            go.layer = photo.gameObject.layer;
            t = go.transform;
            t.SetParent(photo.transform, false);
            var rt = (RectTransform)t;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            var fit = go.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
            fit.aspectRatio = 1f;
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var img = go.GetComponent<Image>();
            img.sprite = Sprite;
            img.raycastTarget = false;
        }
        else if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
        if (t.GetSiblingIndex() != t.parent.childCount - 1) t.SetAsLastSibling();
    }
}
