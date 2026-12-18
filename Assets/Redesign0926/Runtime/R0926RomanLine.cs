using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 장소 이름 아래에 로마자 읽는 법을 한 줄 더 보여 준다 — 기기 언어가 이름의 언어와 다를 때만
/// (한국어 기기 + 한글 이름이면 없음 · 1218 부터 일본어 · 중국어 · 태국어 이름도 서버가 준 읽는 줄로, R0926Romanizer.ReadFor).
/// 원래 이름 글자는 건드리지 않는다 — 수정 요청 등이 그 글자를 다시 읽기 때문.
/// </summary>
[RequireComponent(typeof(Text))]
public class R0926RomanLine : MonoBehaviour
{
    [SerializeField] private Text source;

    private Text self;
    private string last;
    private bool lastLand;
    private TextAnchor sourceAlign = TextAnchor.MiddleCenter;   // 이름 칸의 원래 맞춤 — 읽는 줄이 없으면 그대로 둔다 (한국어 기기 + 한글 이름)

    private void Awake()
    {
        self = GetComponent<Text>();
        self.text = "";
        if (source != null) sourceAlign = source.alignment;
    }

    private void LateUpdate()
    {
        if (source == null) return;
        string t = source.text;
        bool land = R0926Orientation.IsLandscape;
        if (t == last && land == lastLand) return;
        last = t;
        lastLand = land;
        string roman = R0926Romanizer.ReadFor(t);
        // 세로 화면의 이름 칸은 높고 가운데 맞춤이라 이 줄이 이름 위에 겹친다 — 이름을 칸 위쪽으로 올려 비켜 주고, 두 줄 이름은 자리가 없어 로마자를 뺀다
        if (!land && source.preferredHeight > source.fontSize * 1.6f) roman = null;
        source.alignment = !land && roman != null ? TextAnchor.UpperCenter : sourceAlign;
        self.text = roman ?? "";
    }
}
