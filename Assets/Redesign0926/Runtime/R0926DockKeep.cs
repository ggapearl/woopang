using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 하단 탭(도크)이 어떤 창이 떠도 제자리에 보이게 — 11-30 대표님 「메인사진 촬영할 때 '하단탭' 'x닫기' 버튼이 아예 사라지거든? …
/// 이전에도 다른 창 발생했을 때 하단 탭버튼 사라지는 이슈 … 터치는 안되더라도 잘 위치하도록 해야해」
///  · 화면을 통째로 덮는 창(사진 자르기 · 사진 크게 보기)이 열려 있는 동안 도크와 열린 창의 도크 X 를 그 창 위로 올린다 (Lift / Drop).
///    올린 도크는 그려지기만 하고 손가락은 받지 않는다 — 덧붙인 Canvas 에 GraphicRaycaster 를 달지 않는다. 창이 닫히면 Canvas 를 걷어 원래대로
///  · 덮는 창은 도크 자리를 비워 둔다 (Reserve) — 세로는 도크 윗선 위, 가로는 오른쪽 막대 왼쪽
///  · 추가 창이 사진 자르기 · AR 미리보기 동안 잠깐 꺼져도 (CubeUploadManager) 추가 칸에 X '닫기'를 그대로 둔다 (HeldX0926) — 예전엔 + 도 X 도 없는 빈칸.
///    그동안 도크 칸은 누르지 않는다 (Away · R0926DockSlotSwap) — 미리보기 위에 다른 창이 열리지 않게
/// </summary>
public class R0926DockKeep : MonoBehaviour
{
    [Tooltip("추가 칸이 비는 동안 그 자리에 보여 줄 X '닫기' (도크 안 · 누름 없음)")]
    [SerializeField] private RectTransform heldX;
    [Tooltip("HeldX 의 그림 · 글자 — 추가 창 X 의 모양(색 · 글자)을 그대로 따라 그린다")]
    [SerializeField] private Image heldIcon;
    [SerializeField] private Text heldLabel;
    [Tooltip("모양을 따올 추가 창 X 의 그림 · 글자 (XButton_Upload/Icon0926 · Label0926)")]
    [SerializeField] private Image lookIcon;
    [SerializeField] private Text lookLabel;
    [Tooltip("도크의 '추가'(+) 칸 — 추가 창을 열면 스스로 숨는다")]
    [SerializeField] private RectTransform plusSlot;
    [Tooltip("추가 창 (UploadPage)")]
    [SerializeField] private GameObject page;
    [Tooltip("추가 창을 잠깐 가져가는 화면 — 사진 자르기 · AR 미리보기 카드. 이게 떠 있고 추가 창 · + 가 다 꺼져 있으면 X 를 지킨다")]
    [SerializeField] private GameObject[] takers = new GameObject[0];
    [Tooltip("창들의 도크 거울 (X 가 든 틀) — 덮는 창 위로 도크와 같이 올린다")]
    [SerializeField] private RectTransform[] mirrors = new RectTransform[0];
    [Tooltip("덮는 창이 도크에서 띄울 간격 (캔버스 단위)")]
    [SerializeField] private float gap = 24f;

    private static R0926DockKeep live;
    private static readonly Dictionary<Object, int> holds = new Dictionary<Object, int>();
    private static readonly List<Object> gone = new List<Object>();
    private static readonly Vector3[] wc = new Vector3[4];
    private readonly List<Canvas> raised = new List<Canvas>();
    private Canvas root;

    /// <summary>추가 창이 자르기 · AR 미리보기에 가 있다 — 도크 칸을 누르지 않는다</summary>
    public static bool Away { get; private set; }

    /// <summary>덮는 창 위로 올라가 있다 (그려지기만 · 누름 없음)</summary>
    public static bool Lifted => live != null && live.raised.Count > 0;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { live = null; holds.Clear(); Away = false; }

    /// <summary>owner 창(캔버스 순서 order)이 떠 있는 동안 도크를 그 위로. owner 가 꺼지면 저절로 내린다</summary>
    public static void Lift(Component owner, int order)
    {
        if (owner == null) return;
        holds[owner] = order;
        if (live != null) live.Raise();
    }

    public static void Drop(Component owner)
    {
        if (owner == null || !holds.Remove(owner)) return;
        if (live != null) live.Raise();
    }

    /// <summary>
    /// space(화면을 덮는 창의 뿌리) 기준으로 도크가 차지하는 자리 — x: 오른쪽에서 (가로 막대), y: 아래에서 (세로 줄). 간격 포함, 도크가 없으면 0
    /// </summary>
    public static Vector2 Reserve(RectTransform space)
    {
        if (live == null || space == null || !live.isActiveAndEnabled) return Vector2.zero;
        ((RectTransform)live.transform).GetWorldCorners(wc);
        Vector2 bl = space.InverseTransformPoint(wc[0]), tr = space.InverseTransformPoint(wc[2]);
        Rect r = space.rect;
        if (tr.x - bl.x >= tr.y - bl.y) return new Vector2(0f, Mathf.Max(0f, tr.y - r.yMin + live.gap));
        return new Vector2(Mathf.Max(0f, r.xMax - bl.x + live.gap), 0f);
    }

    /// <summary>올라가 있는 도크가 덮은 화면 점 — 덮는 창이 그 자리에서 시작한 손가락으로 사진을 움직이지 않게</summary>
    public static bool Covers(Vector2 screen)
        => Lifted && live.isActiveAndEnabled && RectTransformUtility.RectangleContainsScreenPoint((RectTransform)live.transform, screen, null);

    private void Awake() => live = this;

    private void OnEnable() => live = this;

    private void OnDisable()
    {
        Away = false;
        Lower();
        if (heldX != null) heldX.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (live == this) live = null;
    }

    private void LateUpdate()
    {
        Raise();
        bool away = plusSlot != null && page != null && !plusSlot.gameObject.activeSelf && !page.activeInHierarchy && Taken();
        Away = away;
        if (heldX == null) return;
        if (heldX.gameObject.activeSelf != away) heldX.gameObject.SetActive(away);
        if (!away) return;
        // 추가 칸 자리 그대로 (가로 화면이면 오른쪽 막대의 그 칸)
        heldX.anchorMin = plusSlot.anchorMin;
        heldX.anchorMax = plusSlot.anchorMax;
        heldX.pivot = plusSlot.pivot;
        heldX.anchoredPosition = plusSlot.anchoredPosition;
        heldX.sizeDelta = plusSlot.sizeDelta;
        if (heldIcon != null && lookIcon != null)
        {
            heldIcon.sprite = lookIcon.sprite;
            heldIcon.color = lookIcon.color;
            heldIcon.material = lookIcon.material;
        }
        if (heldLabel != null && lookLabel != null)
        {
            bool on = lookLabel.gameObject.activeSelf;
            if (heldLabel.gameObject.activeSelf != on) heldLabel.gameObject.SetActive(on);
            heldLabel.text = lookLabel.text;
            heldLabel.color = lookLabel.color;
        }
    }

    private bool Taken()
    {
        foreach (var t in takers)
            if (t != null && t.activeInHierarchy) return true;
        return false;
    }

    // 떠 있는 덮는 창 가운데 맨 위 것 바로 위로 — 도크 +1, 창의 도크 X 틀 +2 (도크 칸 위에 X)
    private void Raise()
    {
        int top = int.MinValue;
        gone.Clear();
        foreach (var kv in holds)
        {
            var c = kv.Key as Component;
            if (c == null || !c.gameObject.activeInHierarchy) { gone.Add(kv.Key); continue; }
            if (kv.Value > top) top = kv.Value;
        }
        foreach (var k in gone) holds.Remove(k);
        if (top == int.MinValue || !isActiveAndEnabled) { Lower(); return; }
        if (root == null)
        {
            var c = GetComponentInParent<Canvas>(true);
            root = c != null ? c.rootCanvas : null;
        }
        Put(gameObject, top + 1);
        foreach (var m in mirrors)
            if (m != null && m.gameObject.activeInHierarchy) Put(m.gameObject, top + 2);
    }

    private void Put(GameObject go, int order)
    {
        var c = go.GetComponent<Canvas>();
        if (c == null)
        {
            c = go.AddComponent<Canvas>();
            raised.Add(c);
        }
        else if (!raised.Contains(c)) return;   // 원래 있던 캔버스는 건드리지 않는다
        if (!c.overrideSorting) c.overrideSorting = true;
        if (c.sortingOrder != order) c.sortingOrder = order;
        if (root != null && c.additionalShaderChannels != root.additionalShaderChannels) c.additionalShaderChannels = root.additionalShaderChannels;
    }

    private void Lower()
    {
        foreach (var c in raised)
            if (c != null) Destroy(c);
        raised.Clear();
    }
}
