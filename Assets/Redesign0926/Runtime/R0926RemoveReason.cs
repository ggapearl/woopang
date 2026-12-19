using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 삭제 요청 창의 「삭제 사유 (선택)」 — 12-19 대표님 「삭제요청 B안으로 해줘」 (시안 C:\woopang-app\mockups\우팡_삭제요청_사유_1219.html).
/// 묻는 글 아래에 장소 이름 · 출처 한 줄 + 사유 칸 넷(하나만 · 한 번 더 누르면 풀림) + 자세한 내용(200자 · 키보드 위 입력줄) + 안내 · 글자 수.
/// 적지 않아도 보낼 수 있다. 남의 장소 · 공공 장소의 「삭제 요청」에만 — 내 장소의 「지우기」는 칸을 접고 창을 원래 크기로 둔다.
/// 정보 수정의 「수정을 취소할까요?」는 이 창을 복제해 쓰므로 복제본에서는 Strip 으로 떼어 낸다 (CubeDataFixManager.BuildDiscard).
/// 칸 · 연결은 Redesign0926ApplyRemoveReason 이 만든다.
/// </summary>
public class R0926RemoveReason : MonoBehaviour
{
    [SerializeField] private RemoveRequest owner;
    [SerializeField] private RectTransform box;       // Box0926
    [SerializeField] private RectTransform ask;       // Box0926/Text — 묻는 글
    [SerializeField] private GameObject group;        // Box0926/Reason0926
    [SerializeField] private Text place;              // 이름 · 출처
    [Tooltip("사유 칸 — 고른 글이 그대로 서버로 간다 (우팡M 에 보이는 글)")]
    [SerializeField] private Image[] chips = new Image[0];
    [SerializeField] private Text[] chipLabels = new Text[0];
    [SerializeField] private InputField detail;
    [SerializeField] private Text counter;
    [Header("크기 — 사유 칸이 없을 때는 예전 묻는 창 그대로")]
    [SerializeField] private float plainHeight = 560f;
    [SerializeField] private float reasonHeight = 1060f;
    [SerializeField] private Vector2 askPlainMin = new Vector2(70f, 210f);
    [SerializeField] private Vector2 askPlainMax = new Vector2(-70f, -50f);
    [SerializeField] private float askTop = 50f;
    [SerializeField] private float askHeight = 100f;
    [SerializeField] private float askSide = 70f;
    [Header("색")]
    [SerializeField] private Color chipOff = new Color(1f, 1f, 1f, 0.06f);
    [SerializeField] private Color chipOn = new Color(0.914f, 0.325f, 0.514f, 0.22f);
    [SerializeField] private Color wordOff = new Color(0.953f, 0.961f, 0.965f, 1f);
    [SerializeField] private Color wordOn = new Color(0.914f, 0.325f, 0.514f, 1f);

    private int picked = -1;
    private int shownLen = -1;

    public bool Showing => group != null && group.activeSelf;

    void OnEnable()
    {
        bool on = owner != null && owner.AsksReason;
        Clear();
        Layout(on);
        if (on && place != null) place.text = RemoveRequest.PlaceLine(owner.Current);
    }

    void Update()
    {
        if (!Showing || detail == null || counter == null) return;
        int n = detail.text.Length;
        if (n == shownLen) return;
        shownLen = n;
        counter.text = n + "/" + (detail.characterLimit > 0 ? detail.characterLimit : 200);
    }

    /// <summary>사유 칸 (Inspector OnClick) — 같은 칸을 다시 누르면 풀린다</summary>
    public void Pick(int i)
    {
        if (i < 0 || i >= chips.Length) return;
        picked = picked == i ? -1 : i;
        Paint();
    }

    /// <summary>서버로 보낼 사유 — 「칸 — 적은 글」 · 칸만 · 글만 · 없으면 ""</summary>
    public string Reason()
    {
        if (!Showing) return "";
        string chip = picked >= 0 && picked < chipLabels.Length && chipLabels[picked] != null ? chipLabels[picked].text : "";
        string d = detail != null ? detail.text.Trim() : "";
        if (chip.Length > 0 && d.Length > 0) return chip + " — " + d;
        return chip.Length > 0 ? chip : d;
    }

    private void Clear()
    {
        picked = -1;
        shownLen = -1;
        if (detail != null)
        {
            bool was = detail.enabled;   // 키보드 위 입력줄이 맡은 칸은 꺼져 있다 — 잠깐 켜고 비운다
            if (!was) detail.enabled = true;
            detail.text = "";
            detail.ForceLabelUpdate();
            if (!was) detail.enabled = false;
        }
        Paint();
    }

    private void Paint()
    {
        for (int i = 0; i < chips.Length; i++)
        {
            bool on = i == picked;
            if (chips[i] != null) chips[i].color = on ? chipOn : chipOff;
            if (i < chipLabels.Length && chipLabels[i] != null) chipLabels[i].color = on ? wordOn : wordOff;
        }
    }

    // 사유 칸이 있으면 창을 늘리고 묻는 글을 위로 — 없으면 예전 묻는 창 (글이 가운데 · 높이 560)
    private void Layout(bool on)
    {
        if (group != null) group.SetActive(on);
        if (box != null) box.sizeDelta = new Vector2(box.sizeDelta.x, on ? reasonHeight : plainHeight);
        if (ask == null) return;
        if (on)
        {
            ask.anchorMin = new Vector2(0f, 1f); ask.anchorMax = new Vector2(1f, 1f); ask.pivot = new Vector2(0.5f, 1f);
            ask.anchoredPosition = new Vector2(0f, -askTop);
            ask.sizeDelta = new Vector2(-askSide * 2f, askHeight);
        }
        else
        {
            ask.anchorMin = Vector2.zero; ask.anchorMax = Vector2.one; ask.pivot = new Vector2(0.5f, 0.5f);
            ask.offsetMin = askPlainMin; ask.offsetMax = askPlainMax;
        }
    }

    /// <summary>복제한 묻는 창에서 사유 칸 · 키보드 위 입력줄을 떼고 예전 크기로 (정보 수정의 「수정을 취소할까요?」)</summary>
    public static void Strip(GameObject clone)
    {
        var r = clone != null ? clone.GetComponent<R0926RemoveReason>() : null;
        if (r == null) return;
        r.Layout(false);
        if (r.group != null) Destroy(r.group);
        var bar = clone.transform.Find("UploadInputMirror");
        if (bar != null) Destroy(bar.gameObject);
        var mirror = clone.GetComponent<UploadInputMirror>();
        if (mirror != null) Destroy(mirror);
        Destroy(r);
    }

#if UNITY_EDITOR
    public int EditorPicked => picked;
    public string EditorPlace => place != null ? place.text : "";
    public string EditorCounter => counter != null ? counter.text : "";
    public float EditorBoxHeight => box != null ? box.rect.height : 0f;
    public void EditorDetail(string text)
    {
        if (detail == null) return;
        bool was = detail.enabled;
        if (!was) detail.enabled = true;
        detail.text = text;
        if (!was) detail.enabled = false;
    }
#endif
}
