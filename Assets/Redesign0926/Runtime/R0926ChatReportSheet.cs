using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 사유를 골라 적어 보내는 신고 시트 — 대화방 '···' › 신고하기(사람)와 장소 상세 '···' › 신고(장소)가 같이 쓴다.
/// 12-03 대표님 「대화창 우측상단 '...' 눌러서 '신고하기' 눌렀을 때 사유 작성하도록 해줘」 — 예전엔 누르자마자 사유 없이('inappropriate') 접수됐다.
/// 12-05 대표님 「장소신고의 경우에도 '사용자 신고' 와 같이 신고내용을 기입할 수 있도록 하고 해당 버튼도 동일하게」 — 장소도 같은 시트 (R0926ReportSheet 가 연다).
/// 사유 넷(reasons — 대화: 스팸·광고 · 욕설·비방 · 음란·혐오 · 기타 / 장소: 스팸·광고 · 부적절한 사진 · 없는 장소·잘못된 정보 · 기타) 중 하나를 고르고
/// 자세한 내용을 적어(키보드 위 입력줄 — 장소 추가 창과 같은 줄) 「신고하기」. '기타'는 내용을 꼭 적어야 한다.
/// 서버: POST /api/report {target_type, target_id, reason, detail: '꼬리표 · 적은 내용'} (ReportService) — 운영자에게 바로 알린다. 꼬리표 = 대화 'dm' · 장소는 그 이름.
/// 「신고하기」 오른쪽 「취소」(12-05 대표님 「'신고하기' 우측에 '취소' 버튼이 위치하도록」) · 바깥 누르기 · 끌어내리기 · 뒤로가기로 닫는다.
/// </summary>
public class R0926ChatReportSheet : MonoBehaviour
{
    [Tooltip("신고 대상 종류 — user(대화 상대) · location(장소)")]
    [SerializeField] private string targetType = "user";
    [Tooltip("서버에 보내는 사유 — 칸과 같은 차례 (마지막이 'other' = 내용 필수)")]
    [SerializeField] private string[] reasons = { "spam", "abuse", "sexual_hate", "other" };
    [Tooltip("자세한 내용 앞에 붙는 꼬리표 — 대화 'dm' (장소는 열 때 그 이름)")]
    [SerializeField] private string detailTag = "dm";
    [Tooltip("사유 칸 넷 (reasons 와 같은 차례)")]
    [SerializeField] private Image[] chips = new Image[0];
    [SerializeField] private Text[] chipLabels = new Text[0];
    [SerializeField] private InputField detail;
    [SerializeField] private Text message;              // '기타는 내용을 적어 주세요' · 서버 답
    [SerializeField] private Button sendButton;
    [SerializeField] private Image sendFill;
    [SerializeField] private Text sendLabel;
    [Header("색")]
    [SerializeField] private Color chipOff = new Color(1f, 1f, 1f, 0.06f);
    [SerializeField] private Color chipOn = new Color(0.914f, 0.325f, 0.514f, 0.22f);
    [SerializeField] private Color wordOff = new Color(0.93f, 0.94f, 0.95f, 1f);
    [SerializeField] private Color wordOn = new Color(0.914f, 0.325f, 0.514f, 1f);
    [SerializeField] private Color sendOn = new Color(0.914f, 0.325f, 0.514f, 1f);
    [SerializeField] private Color sendOff = new Color(1f, 1f, 1f, 0.08f);
    [SerializeField] private Color sendWordOn = new Color(0.07f, 0.07f, 0.09f, 1f);
    [SerializeField] private Color sendWordOff = new Color(0.549f, 0.584f, 0.616f, 1f);

    private int picked = -1;
    private string target, head;   // head = 자세한 내용 앞 꼬리표
    private bool sending;

    /// <summary>R0926ChatMenu — 지금 대화 상대를 신고한다</summary>
    public void Open(string userId) => OpenFor(userId, null);

    /// <summary>id 를 신고하는 시트를 연다 — label 은 자세한 내용 앞 꼬리표 (없으면 detailTag · 장소는 그 이름)</summary>
    public void OpenFor(string id, string label)
    {
        target = id;
        head = string.IsNullOrEmpty(label) ? detailTag : label;
        picked = -1;
        sending = false;
        if (detail != null)
        {
            bool was = detail.enabled;   // 키보드 위 입력줄이 맡은 칸은 꺼져 있다 — 잠깐 켜고 비운다
            if (!was) detail.enabled = true;
            detail.text = "";
            detail.ForceLabelUpdate();
            if (!was) detail.enabled = false;
        }
        Say("");
        transform.SetAsLastSibling();
        gameObject.SetActive(true);
        Paint();
    }

    /// <summary>사유 칸 (Inspector OnClick — reasons 차례 · 마지막 = 기타)</summary>
    public void Pick(int i)
    {
        if (sending || i < 0 || i >= reasons.Length) return;
        picked = i;
        Say("");
        Paint();
    }

    public void Send()
    {
        if (sending || string.IsNullOrEmpty(target)) return;
        if (picked < 0) { Say(T("신고하는 이유를 골라 주세요", "Please choose a reason", "理由を選んでください", "请选择举报原因", "Elige un motivo")); return; }
        string d = detail != null ? detail.text.Trim() : "";
        if (reasons[picked] == "other" && d.Length == 0)
        {
            Say(T("'기타'는 자세한 내용을 적어 주세요", "Please describe what happened for 'Other'", "「その他」は詳しい内容を書いてください", "选择“其他”时请填写详细内容", "Para 'Otro', describe lo ocurrido"));
            return;
        }
        sending = true;
        Say("");
        Paint();
        StartCoroutine(ReportService.Send(targetType, target, reasons[picked], d.Length > 0 ? head + " · " + d : head, ok =>
        {
            if (this == null) return;
            sending = false;
            Toast(ok, ReportService.ResultMessage(ok));
            if (ok) Close();
            else Paint();
        }));
    }

    public void Close() => gameObject.SetActive(false);

    private void Paint()
    {
        for (int i = 0; i < chips.Length; i++)
        {
            bool on = i == picked;
            if (chips[i] != null) chips[i].color = on ? chipOn : chipOff;
            if (i < chipLabels.Length && chipLabels[i] != null) chipLabels[i].color = on ? wordOn : wordOff;
        }
        bool ready = picked >= 0 && !sending;
        if (sendFill != null) sendFill.color = ready ? sendOn : sendOff;
        if (sendLabel != null)
        {
            sendLabel.color = ready ? sendWordOn : sendWordOff;
            sendLabel.text = sending ? T("보내는 중…", "Sending…", "送信中…", "正在发送…", "Enviando…") : T("신고하기", "Report", "報告する", "举报", "Denunciar");
        }
        if (sendButton != null) sendButton.interactable = !sending;
    }

    private void Say(string text)
    {
        if (message == null) return;
        message.text = text;
        message.gameObject.SetActive(!string.IsNullOrEmpty(text));
    }

    private static string T(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    private static void Toast(bool ok, string msg)
    {
        if (ToastManager.Instance == null) return;
        if (ok) ToastManager.Instance.ShowSuccess(msg);
        else ToastManager.Instance.ShowError(msg);
    }

#if UNITY_EDITOR
    public int EditorPicked => picked;
    public string EditorTarget => target;
    public string EditorType => targetType;
    public bool EditorSending => sending;
    public string EditorMessage => message != null && message.gameObject.activeSelf ? message.text : "";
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
