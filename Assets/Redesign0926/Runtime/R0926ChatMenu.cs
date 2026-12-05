using System.Collections;
using System.Reflection;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 대화방 '···' → 신고하기 · 차단하기 (애플 심사 1.2).
/// 12-03 대표님 「'신고하기' 눌렀을 때 사유 작성하도록 해줘. 그리고 '차단하기' 의 경우 한번 더 눌러서 차단확인하도록」 —
/// 신고하기는 사유 시트(R0926ChatReportSheet)를 열고, 차단하기는 처음 누르면 줄이 빨갛게 「한 번 더 누르면 차단」으로 바뀌어
/// blockArmSeconds 안에 다시 눌러야 차단한다 (메뉴를 닫거나 시간이 지나면 처음으로).
/// 상대 id 는 MessagePanelManager 의 현재 대화 상대(currentChatUserId)를 읽는다.
/// ⚠ 시안용: 확정되면 MessagePanelManager 에 공개 getter 를 두고 리플렉션을 걷어낼 것.
/// ⚠ 서버 /api/dm/send 가 아직 차단 관계를 검사하지 않는다 — 차단이 실제로 막히려면 서버 수정이 함께 필요.
/// </summary>
public class R0926ChatMenu : MonoBehaviour
{
    [SerializeField] private MessagePanelManager manager;
    [SerializeField] private GameObject popover;
    [SerializeField] private UnityEngine.UI.Button messageClose;   // 메시지 목록의 닫기(도크 X)
    [SerializeField] private R0926ChatReportSheet reportSheet;     // 신고 사유 시트 (12-03)
    [Header("차단하기 — 한 번 더 눌러 확인 (12-03)")]
    [SerializeField] private UnityEngine.UI.Text blockLabel;
    [SerializeField] private UnityEngine.UI.Image blockIcon;
    [Tooltip("처음 누른 뒤 이 시간(초) 안에 다시 누르면 차단 — 지나면 처음 글로")]
    [SerializeField] private float blockArmSeconds = 4f;
    [SerializeField] private Color blockColor = new Color(0.93f, 0.94f, 0.95f, 1f);
    [SerializeField] private Color armColor = new Color(1f, 0.42f, 0.42f, 1f);

    private static readonly FieldInfo PartnerField =
        typeof(MessagePanelManager).GetField("currentChatUserId", BindingFlags.NonPublic | BindingFlags.Instance);

    private bool busy;
    private float armedAt = -99f;

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 차단을 이 자리로 보낸다 (아무도 안 받는 내 PC 자리 — 운영 서버에 시험 차단을 남기지 않게)</summary>
    public static string EditorBase;
    private static string Base => string.IsNullOrEmpty(EditorBase) ? ApiConfig.MAIN_SERVER : EditorBase;
#else
    private static string Base => ApiConfig.MAIN_SERVER;
#endif

    private bool Armed => armedAt > 0f && Time.unscaledTime - armedAt <= blockArmSeconds;

    public void TogglePopover()
    {
        Arm(false);
        if (popover != null) popover.SetActive(!popover.activeSelf);
    }

    private void Update()
    {
        if (armedAt > 0f && (!Armed || popover == null || !popover.activeInHierarchy)) Arm(false);
    }

    private void Arm(bool on)
    {
        armedAt = on ? Time.unscaledTime : -99f;
        if (blockLabel != null)
        {
            blockLabel.text = on ? R0926LocalizedText.Say("한 번 더 누르면 차단", "Tap again to block", "もう一度押すとブロック", "再按一次即屏蔽", "Toca otra vez para bloquear")
                                 : R0926LocalizedText.Say("차단하기", "Block", "ブロック", "屏蔽", "Bloquear");
            blockLabel.color = on ? armColor : blockColor;
        }
        if (blockIcon != null) blockIcon.color = on ? armColor : blockColor;
    }

    /// <summary>
    /// 대화방 도크의 X — 대화방을 정리(CloseChatRoom: 폴링 멈춤·읽음 시간 등)한 뒤 메시지 목록까지 닫아 메인으로.
    /// (← 뒤로·안드로이드 뒤로가기는 CloseChatRoom 만 불러 목록으로 돌아간다)
    /// </summary>
    public void CloseToMain()
    {
        if (manager != null) manager.CloseChatRoom();
        if (messageClose != null) messageClose.onClick.Invoke();
    }

    private void OnDisable()
    {
        Arm(false);
        if (popover != null) popover.SetActive(false);
        if (reportSheet != null) reportSheet.Close();
    }

    private string Partner()
    {
        if (manager == null || PartnerField == null) return null;
        return PartnerField.GetValue(manager) as string;
    }

    public void Report()
    {
        string id = Partner();
        if (busy || string.IsNullOrEmpty(id)) return;
        Arm(false);
        if (popover != null) popover.SetActive(false);
        if (reportSheet != null) { reportSheet.Open(id); return; }   // 사유를 골라 · 적어 보낸다 (12-03)
        busy = true;
        StartCoroutine(ReportService.Send("user", id, "inappropriate", "dm", ok =>
        {
            busy = false;
            Toast(ok, ReportService.ResultMessage(ok));
        }));
    }

    public void Block()
    {
        string id = Partner();
        if (busy || string.IsNullOrEmpty(id)) return;
        if (!Armed) { Arm(true); return; }   // 처음 누름 — 「한 번 더 누르면 차단」
        Arm(false);
        busy = true;
        if (popover != null) popover.SetActive(false);
        StartCoroutine(SendBlock(id));
    }

    private IEnumerator SendBlock(string blockedId)
    {
        string me = LoginManager.Instance != null && LoginManager.Instance.CurrentUser != null
            ? LoginManager.Instance.CurrentUser.id : "";
        string json = "{\"blocker_id\":\"" + me + "\",\"blocked_id\":\"" + blockedId + "\",\"reason\":\"dm\"}";
        using (var req = new UnityWebRequest(Base + "/api/block", "POST"))
        {
            req.uploadHandler = new UploadHandlerRaw(System.Text.Encoding.UTF8.GetBytes(json));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(req);
            yield return req.SendWebRequest();

            bool ok = req.result == UnityWebRequest.Result.Success;
            Toast(ok, ok ? R0926LocalizedText.Say("차단했습니다. 이 사용자의 메시지를 더 받지 않습니다.", "Blocked. You won't get messages from this user.", "ブロックしました。このユーザーからのメッセージは届きません。", "已屏蔽，你将不再收到此用户的消息。", "Bloqueado. No recibirás mensajes de este usuario.")
                         : R0926LocalizedText.Say("차단하지 못했습니다. 로그인 상태를 확인해주세요.", "Could not block. Please check you are signed in.", "ブロックできませんでした。ログイン状態を確認してください。", "屏蔽失败，请确认登录状态。", "No se pudo bloquear. Comprueba que has iniciado sesión."));
        }
        busy = false;
    }

#if UNITY_EDITOR
    public bool EditorArmed => Armed;
    public bool EditorBusy => busy;
#endif

    private static void Toast(bool ok, string msg)
    {
        if (ToastManager.Instance == null) return;
        if (ok) ToastManager.Instance.ShowSuccess(msg);
        else ToastManager.Instance.ShowError(msg);
    }
}
