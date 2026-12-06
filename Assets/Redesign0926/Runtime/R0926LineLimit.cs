using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 입력칸 줄 수 제한 (12-05 대표님 「'프로필 편집' 들어가서 '소개' 입력한 바에 있어서 3줄까지만 입력되는 …
/// 길게 치면 그냥 이게 적용되서 프로필아이디에 뭐 다 겹쳐보이고」).
/// 글이 보일 자리(measure — 프로필 카드 소개)와 같은 글꼴·크기·폭으로 재서 maxLines 줄을 넘는 끝 글자는 받지 않는다 (글자 수 제한처럼).
///  · 칸에 넣은 글(예전에 길게 저장된 소개를 불러올 때 포함)은 넣는 순간 줄인다
///  · 키보드 위 입력줄(UploadInputMirror)로 칠 때는 입력줄이 Clamp 로 같은 제한을 건다
/// </summary>
[RequireComponent(typeof(InputField))]
public class R0926LineLimit : MonoBehaviour
{
    [Tooltip("글이 보일 자리 — 이 글꼴·크기·줄 간격으로 잰다 (프로필 카드 소개 BioText)")]
    [SerializeField] private Text measure;
    [Tooltip("보일 자리의 폭 — 프로필 카드 배치(R0926ProfileLayout)의 소개 칸 폭과 같게")]
    [SerializeField] private float width = 1052f;
    [SerializeField] private int maxLines = 3;
    [Tooltip("더 칠 수 없을 때 잠깐 띄우는 안내")]
    [SerializeField] private string fullText = "3줄까지 쓸 수 있어요";

    private InputField field;
    private bool busy;
    private float saidAt = -10f;

    public int MaxLines => maxLines;

    /// <summary>maxLines 줄 안에 드는 앞부분 (넘치지 않으면 그대로)</summary>
    public string Clamp(string s)
    {
        if (string.IsNullOrEmpty(s) || maxLines <= 0) return s;
        if (measure != null && measure.font != null) return R0926TextFit.Fit(measure, s, width, maxLines);
        // 잴 글이 없으면 줄바꿈만 센다
        int n = 0;
        for (int i = 0; i < s.Length; i++)
            if (s[i] == '\n' && ++n >= maxLines) return s.Substring(0, i);
        return s;
    }

    /// <summary>더 칠 수 없다 — 잠깐 안내 (계속 치는 동안 한 번만)</summary>
    public void SayFull()
    {
        if (Time.unscaledTime - saidAt < 2.5f || string.IsNullOrEmpty(fullText)) return;
        saidAt = Time.unscaledTime;
        if (ToastManager.Instance != null)
            ToastManager.Instance.ShowInfo(R0926LocalizedText.Say(fullText,
                string.Format("Up to {0} lines", maxLines), string.Format("{0}行まで入力できます", maxLines),
                string.Format("最多可输入{0}行", maxLines), string.Format("Hasta {0} líneas", maxLines)));
    }

    private void Awake()
    {
        field = GetComponent<InputField>();
        if (field != null) field.onValueChanged.AddListener(OnChanged);
    }

    private void OnDestroy()
    {
        if (field != null) field.onValueChanged.RemoveListener(OnChanged);
    }

    private void OnChanged(string s)
    {
        if (busy || field == null) return;
        string c = Clamp(s);
        if (c == s) return;
        busy = true;
        field.text = c;
        busy = false;
    }
}
