using UnityEngine;

/// <summary>
/// 장소 신고 — 상세 '···' › 신고가 Open() 을 부른다. 어떤 장소인지는 마지막으로 연 장소(DoubleTap3D)를 쓴다 — RemoveRequest 와 같은 방식.
/// 12-05 대표님 「장소신고의 경우에도 '사용자 신고' 와 같이 신고내용을 기입할 수 있도록 하고 해당 버튼도 동일하게 … 지금은 뭐 기입하는 창이 없이 그냥 버튼만 누르면 바로 신고되고 있거든?」 —
/// 예전엔 사유 줄을 누르자마자 접수됐다. 이제 대화 신고와 같은 시트(sheet · R0926ChatReportSheet)를 연다: 사유 넷 + 자세한 내용 + 「신고하기 | 취소」.
/// 서버엔 {target_type: location, target_id: 장소 번호(없으면 이름), detail: '장소 이름 · 적은 내용'}.
/// </summary>
public class R0926ReportSheet : MonoBehaviour
{
    [SerializeField] private R0926ChatReportSheet sheet;   // 같은 오브젝트의 사유 · 내용 시트

    private static DoubleTap3D lastPlace;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Track()
    {
        DoubleTap3D.OnDoubleTapEvent -= Remember;
        DoubleTap3D.OnDoubleTapEvent += Remember;
    }

    private static void Remember(DoubleTap3D d) => lastPlace = d;

    /// <summary>상세 '···' › 신고 (Inspector OnClick)</summary>
    public void Open()
    {
        if (sheet == null) return;
        if (lastPlace == null)
        {
            Toast(R0926LocalizedText.Say("신고할 장소를 찾지 못했습니다.", "Could not find the place to report.", "報告する場所が見つかりませんでした。", "未找到要举报的地点。", "No se encontró el lugar a denunciar."));
            return;
        }
        int id = lastPlace.GetId();
        string name = lastPlace.GetName();
        sheet.OpenFor(id > 0 ? id.ToString() : name, name);
    }

    public void Close() => gameObject.SetActive(false);

    private static void Toast(string msg)
    {
        if (ToastManager.Instance != null) ToastManager.Instance.ShowError(msg);
    }
}
