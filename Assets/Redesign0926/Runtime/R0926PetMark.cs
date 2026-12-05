using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 아이디 오른쪽 노란 인장 — 반려동물 인증한 사람.
/// 12-03 대표님 「아이디에 노란색 하이라이트 하는 것말고, 노란색 별표 느낌이 아이디 우측에 위치하도록 해줘. 그럼 그거 누르면 해당 '반려동물 카드' 를 볼 수 있도록 …
/// 인스타그램에서 연예인, 유명인사 아이디 우측에 발생하는 파란색 별모양 인장? 배지 같은 거」 (12-01 의 형광펜 줄을 바꿈).
/// 글자와 같은 부모에 놓여, 첫 줄 글자 끝 바로 오른쪽 · 글줄 가운데에 글자 크기에 맞춰 선다. 글이 바뀌거나 칸이 움직여도 매 프레임 맞춘다.
/// 누르면 그 사람의 반려동물 카드 (내 것이면 「나의 반려동물」 — R0926PetModal). 창 안 장식(완료 창 · 스티커)은 눌리지 않게 clickable 을 끈다.
/// </summary>
[DefaultExecutionOrder(1000)]
[RequireComponent(typeof(Image))]
public class R0926PetMark : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Text target;
    [SerializeField] private bool shown;
    [Tooltip("켜면 내 인증 상태를 따른다 — 끄면 SetShown 으로 (남의 프로필 · 스티커)")]
    [SerializeField] private bool followGate;
    [Tooltip("인장 크기 (글자 크기 배)")]
    [SerializeField] private float size = 0.95f;
    [Tooltip("글자 끝과 인장 사이 (글자 크기 배)")]
    [SerializeField] private float gap = 0.14f;
    [Tooltip("글줄 가운데에서 위로 (글자 크기 배)")]
    [SerializeField] private float lift = 0f;
    [Tooltip("누르면 반려동물 카드를 연다")]
    [SerializeField] private bool clickable = true;
    [SerializeField] private R0926PetModal modal;
    [Tooltip("손가락이 닿는 자리를 인장보다 이만큼 넓게")]
    [SerializeField] private float hitPad = 30f;

    private Image img;
    private RectTransform rt;
    private string ownerId, ownerName;

    public bool Shown => shown;
    /// <summary>글자 끝에서 인장 끝까지 폭 — 아이디 칸을 이만큼 좁혀 「아이디 + 인장」이 가운데 오게 한다 (R0926ProfileLayout)</summary>
    public float Slot => img != null && img.enabled ? rt.rect.width * (1f + gap / Mathf.Max(0.01f, size)) : 0f;
    /// <summary>글자 크기가 fontSize 일 때의 Slot — 아이디 글씨를 줄일 때 미리 잰다 (인장이 따라 작아지기 전에 · R0926ProfileLayout)</summary>
    public float SlotAt(float fontSize) => img != null && img.enabled ? Mathf.Max(8f, size * fontSize) * (1f + gap / Mathf.Max(0.01f, size)) : 0f;

    private void Awake()
    {
        img = GetComponent<Image>();
        rt = (RectTransform)transform;
    }

    public void SetShown(bool on)
    {
        shown = on;
        if (img == null) Awake();
        LateUpdate();
    }

    /// <summary>누구의 인장인지 — 비우면 내 것 (나의 반려동물)</summary>
    public void SetOwner(string userId, string username)
    {
        ownerId = userId;
        ownerName = username;
    }

    private void LateUpdate()
    {
        if (img == null) return;
        if (followGate) shown = R0926PetGate.Verified;
        bool on = shown && target != null && target.isActiveAndEnabled && !string.IsNullOrEmpty(target.text);
        if (img.enabled != on) img.enabled = on;
        bool hit = on && clickable;
        if (img.raycastTarget != hit) img.raycastTarget = hit;
        if (!on) return;

        float fs = target.fontSize, right, cy;
        var t = target.rectTransform;
        var r = t.rect;
        var gen = target.cachedTextGenerator;
        float ppu = Mathf.Max(0.01f, target.pixelsPerUnit);
        int n = gen.characterCountVisible;
        if (n > 0 && gen.lineCount > 0)
        {
            // 그려진 글자에서 — 첫 줄 끝 · 글줄 가운데 (칸 기준 좌표). 맞춤 · 크기 줄이기(best fit)가 다 들어 있다
            if (target.resizeTextForBestFit) fs = gen.fontSizeUsedForBestFit / ppu;
            var lines = gen.lines;
            var chars = gen.characters;
            int end = Mathf.Min(gen.lineCount > 1 ? lines[1].startCharIdx : n, chars.Count);
            right = r.xMin;
            for (int i = 0; i < end; i++) right = Mathf.Max(right, (chars[i].cursorPos.x + chars[i].charWidth) / ppu);
            cy = (lines[0].topY - lines[0].height / 2f) / ppu;
        }
        else
        {
            // 아직 그려지기 전 한 프레임 — 글 폭으로 어림
            var a = target.alignment;
            float ax = a == TextAnchor.UpperLeft || a == TextAnchor.MiddleLeft || a == TextAnchor.LowerLeft ? 0f
                : a == TextAnchor.UpperRight || a == TextAnchor.MiddleRight || a == TextAnchor.LowerRight ? 1f : 0.5f;
            float w = Mathf.Min(target.preferredWidth, r.width);
            right = r.xMin + ax * r.width + (1f - ax) * w;
            cy = r.center.y;
        }

        float s = Mathf.Max(8f, size * fs);
        var local = new Vector3(right + gap * fs + s / 2f, cy + lift * fs, 0f);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(s, s);
        rt.localPosition = rt.parent.InverseTransformPoint(t.TransformPoint(local));
        var pad = new Vector4(-hitPad, -hitPad, -hitPad, -hitPad);
        if (img.raycastPadding != pad) img.raycastPadding = pad;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (!clickable || !shown) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        if (modal == null) modal = FindAnyObjectByType<R0926PetModal>(FindObjectsInactive.Include);
        if (modal != null) modal.OpenCard(ownerId, ownerName);
    }
}
