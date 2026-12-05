using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 하트 + 좋아요 수 — 12-05 대표님 「빈하트 위치가 가운데 있지 않고(숫자 발생하는 것 때문에) 살짝 위로 쏠려있는데 댓글과 일치하는 라인에
/// 빈하트가 위치하도록 하고, 하트를 본인이나 다른 사람이 눌렀을 때 하트가 살짝 올라가면서 좋아요 숫자가 그 아래 발생하도록」.
/// 수가 없으면 하트는 제자리(글 줄 가운데) · 수가 생기면 하트가 lift 만큼 올라가고 그 아래에 수가 살며시 올라오며 나타난다 (수가 없어지면 거꾸로).
/// 사진 아래 댓글 미리보기 줄(DoubleTap3D)과 댓글 창의 댓글 줄(CommentItem)이 같이 쓴다. 하트와 수는 같은 부모 · 같은 앵커여야 한다 (위아래 자리만 옮긴다).
/// </summary>
public class R0926LikeLift : MonoBehaviour
{
    [Tooltip("하트 그림")] public RectTransform heart;
    [Tooltip("좋아요 수 글")] public Text count;
    [Tooltip("하트 제자리 — 수가 없을 때 (글 줄 가운데)")] public Vector2 heartRest;
    [Tooltip("수가 있을 때 하트가 올라가는 만큼")] public float lift = 26f;
    [Tooltip("올라간 하트 가운데에서 수 가운데까지 (아래로)")] public float countBelow = 64f;
    [Tooltip("수가 나타날 때 아래에서 올라오는 만큼")] public float countRise = 10f;
    [Tooltip("움직이는 시간(초)")] public float time = 0.24f;

    private float now, goal;          // 0 = 수 없음 · 1 = 수 있음
    private string showing = "";      // 걷히는 동안에도 마지막 수를 보인다

    public bool Raised => goal > 0f;
    public float Progress => now;

    /// <summary>수를 바꾼다 — 빈 글이면 수 없음. animate=false 면 바로 그 모습 (창을 새로 열 때 — 미리보기 줄은 장소마다 같이 쓴다)</summary>
    public void Set(string text, bool animate)
    {
        bool has = !string.IsNullOrEmpty(text);
        if (has) showing = text;
        goal = has ? 1f : 0f;
        if (!animate || !isActiveAndEnabled) now = goal;
        Lay();
    }

    private void Update()
    {
        if (Mathf.Approximately(now, goal)) return;
        now = Mathf.MoveTowards(now, goal, Time.unscaledDeltaTime / Mathf.Max(0.01f, time));
        Lay();
    }

    private void Lay()
    {
        float e = 1f - (1f - now) * (1f - now);   // 끝에서 부드럽게 멈춘다
        if (heart != null) heart.anchoredPosition = heartRest + new Vector2(0f, lift * e);
        if (count == null) return;
        count.text = goal > 0f || now > 0f ? showing : "";
        var rt = count.rectTransform;
        rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, heartRest.y + lift - countBelow - countRise * (1f - e));   // 옆 자리는 그대로
        count.canvasRenderer.SetAlpha(e);
    }
}
