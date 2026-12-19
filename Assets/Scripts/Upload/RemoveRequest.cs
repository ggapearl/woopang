using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using System;

public class RemoveRequest : MonoBehaviour
{
    [SerializeField] private Button removeButton;
    [SerializeField] private Button cancelButton;
    [SerializeField] private GameObject warningObj;
    [SerializeField] private GameObject removeRequestPanel;
    [SerializeField] private DoubleTap3D initialDoubleTap;

    [Header("Localized UI Texts")]
    [SerializeField] private Text titleText;
    [SerializeField] private Text removeButtonText;
    [SerializeField] private Text cancelButtonText;

    [Header("내 장소 지우기 (2026-10-26) — Redesign0926Apply10 이 연결")]
    [SerializeField] private R0926LocalizedText menuLabel;    // 장소 '···' 의 '삭제 요청' 칸 — 내 장소면 '삭제'
    [SerializeField] private R0926LocalizedText dialogText;   // 묻는 글
    [SerializeField] private R0926LocalizedText yesLabel;     // '삭제 요청' 단추 — 내 장소면 '지우기'

    [Header("삭제 사유 (12-19 B안) — Redesign0926ApplyRemoveReason 이 연결")]
    [SerializeField] private R0926RemoveReason reason;

    /// <summary>올린 사람이 장소를 지웠다 — 고치기 창이 그 장소를 열고 있었으면 닫는다</summary>
    public static event Action<int> PlaceDeleted;
    /// <summary>묻는 창 — 정보 수정의 '수정을 취소할까요?' 가 같은 모양을 복제해 쓴다 (CubeDataFixManager, 11-09)</summary>
    public GameObject Panel => removeRequestPanel;
    /// <summary>사유 칸을 보일까 — 내 장소의 '지우기'(바로 지움)에는 없다</summary>
    public bool AsksReason => ownId <= 0;
    /// <summary>지금 묻는 장소</summary>
    public DoubleTap3D Current => doubleTap;
    private int ownId;        // 지금 묻는 장소가 내 장소면 그 번호 (0 = 남의 장소 — 예전처럼 삭제 요청)
    private bool deleting;
    private bool requesting;  // 삭제 요청을 보내는 중 — 두 번 눌러 두 번 가지 않게
    private string[] menuReq, dialogReq, yesReq;   // 장면에 적힌 원래 문구 (남의 장소일 때)

    private DoubleTap3D doubleTap;
    private CanvasGroup fullscreenCanvasGroup;

    private string serverUrl => ApiConfig.FIX_UPLOAD;

    void Start()
    {
        doubleTap = initialDoubleTap;

        if (doubleTap != null)
        {
            fullscreenCanvasGroup = doubleTap.GetComponent<CanvasGroup>();
        }

        AutoConnectFields();
        menuReq = Words(menuLabel);
        dialogReq = Words(dialogText);
        yesReq = Words(yesLabel);

        if (removeButton != null)
            removeButton.onClick.AddListener(OnRemoveButtonClicked);

        if (cancelButton != null)
            cancelButton.onClick.AddListener(OnCancelButtonClicked);

        if (warningObj != null)
            warningObj.SetActive(false);

        LocalizeUI();

        if (removeRequestPanel != null)
            removeRequestPanel.SetActive(false);

        DoubleTap3D.OnDoubleTapEvent += HandleDoubleTap;
    }

    private void AutoConnectFields()
    {
        if (removeRequestPanel == null) return;

        if (titleText == null)
        {
            Text[] texts = removeRequestPanel.GetComponentsInChildren<Text>(true);
            foreach (Text t in texts)
            {
                if (t.transform.parent == removeRequestPanel.transform ||
                    (t.transform.parent != null && t.transform.parent.GetComponent<Button>() == null))
                {
                    titleText = t;
                    break;
                }
            }
        }

        if (removeButtonText == null && removeButton != null)
            removeButtonText = removeButton.GetComponentInChildren<Text>(true);

        if (cancelButtonText == null && cancelButton != null)
            cancelButtonText = cancelButton.GetComponentInChildren<Text>(true);

        if (dialogText == null && titleText != null) dialogText = titleText.GetComponent<R0926LocalizedText>();
        if (yesLabel == null && removeButtonText != null) yesLabel = removeButtonText.GetComponent<R0926LocalizedText>();
    }

    private void LocalizeUI()
    {
        if (titleText != null)
            titleText.text = GetLocalizedRemoveTitle();

        if (removeButtonText != null)
            removeButtonText.text = GetLocalizedRemoveButton();

        if (cancelButtonText != null)
            cancelButtonText.text = GetLocalizedCancelButton();
    }

    private string GetLocalizedRemoveTitle()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "삭제 요청하시겠습니까?";
            case SystemLanguage.Japanese:
                return "削除をリクエストしますか？";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return "请求删除此地点？";
            case SystemLanguage.Spanish:
                return "¿Solicitar eliminación del lugar?";
            default:
                return "Request place removal?";
        }
    }

    private string GetLocalizedRemoveButton()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "삭제요청";
            case SystemLanguage.Japanese:
                return "削除リクエスト";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return "请求删除";
            case SystemLanguage.Spanish:
                return "Solicitar eliminación";
            default:
                return "Request Removal";
        }
    }

    private string GetLocalizedCancelButton()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "취소";
            case SystemLanguage.Japanese:
                return "キャンセル";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional:
                return "取消";
            case SystemLanguage.Spanish:
                return "Cancelar";
            default:
                return "Cancel";
        }
    }

    void OnDisable()
    {
        requesting = false;   // 보내는 도중 꺼지면 코루틴이 멈춘다 — 다음에 다시 보낼 수 있게
    }

    void OnDestroy()
    {
        DoubleTap3D.OnDoubleTapEvent -= HandleDoubleTap;
    }

    private void HandleDoubleTap(DoubleTap3D tappedDoubleTap)
    {
        doubleTap = tappedDoubleTap;
        PlaceData p = DataManager.Instance != null ? DataManager.Instance.PlaceOf(tappedDoubleTap) : null;
        SetOwn(LooksMine(p) ? p.id : 0);   // 내 장소면 '삭제'(바로 지운다) — 서버가 한 번 더 확인한다
    }

    /// <summary>내가 올린 장소로 보이나 — 앱은 이름만 본다 (이름을 바꾼 뒤·같은 이름의 옛 계정 장소는 서버가 가린다)</summary>
    public static bool LooksMine(PlaceData p)
    {
        if (p == null || string.IsNullOrEmpty(p.username)) return false;
        LoginManager lm = LoginManager.Instance;
        return lm != null && lm.IsLoggedIn && p.username == lm.CurrentUsername;
    }

    // 메뉴 칸 · 묻는 글 · 단추를 내 장소(바로 지우기) / 남의 장소(삭제 요청)에 맞게
    private void SetOwn(int id)
    {
        ownId = id;
        if (id > 0)
        {
            Put(menuLabel, new[] { "삭제", "Delete", "削除", "删除", "Eliminar" });
            Put(dialogText, new[] { "이 장소를 지울까요?\n사진과 댓글도 함께 지워져요", "Delete this place?\nIts photos and comments go too", "この場所を削除しますか？\n写真とコメントも消えます", "要删除这个地点吗？\n照片和评论也会一起删除", "¿Eliminar este lugar?\nTambién se borran sus fotos y comentarios" });
            Put(yesLabel, new[] { "지우기", "Delete", "削除する", "删除", "Eliminar" });
        }
        else
        {
            Put(menuLabel, menuReq);
            Put(dialogText, dialogReq);
            Put(yesLabel, yesReq);
        }
    }

    private static string[] Words(R0926LocalizedText t) => t != null ? new[] { t.ko, t.en, t.ja, t.zh, t.es } : null;

    private static void Put(R0926LocalizedText t, string[] w)
    {
        if (t != null && w != null) t.Set(w[0], w[1], w[2], w[3], w[4]);
    }

    private void OnRemoveButtonClicked()
    {
        if (ownId > 0)
        {
            if (!deleting) StartCoroutine(DeleteOwnPlace(ownId));
            return;
        }

        if (requesting) return;
        if (doubleTap == null)
        {
            ShowWarning(LocalizationManager.Instance.GetText("no_object_selected"));
            return;
        }

        // 공공 장소(관광공사 · 가게 · 공공교통 · 해외)는 우팡 장소 번호가 없다 — 출처 · 번호 · 자리를 보낸다 (12-19).
        // 예전엔 관광공사 contentid 를 우팡 장소 번호로 보내 엉뚱한 장소에 요청이 붙었고, 가게 · 교통 · 해외는 '번호 없음'으로 막혔다
        bool pub = TryPublic(doubleTap, out PublicPlace pp);
        int id = pub ? 0 : doubleTap.GetId();
        if (pub ? string.IsNullOrEmpty(pp.id) : id <= 0)
        {
            ShowWarning(LocalizationManager.Instance.GetText("valid_id_not_found"));
            return;
        }

        // 로그인 전엔 서버가 받지 않는다 — 「서버 오류」 대신 바로 안내 (11-26 대표님)
        if (LoginManager.Instance == null || !LoginManager.Instance.IsLoggedIn)
        {
            ShowWarning(LoginNeeded());
            return;
        }

        StartCoroutine(SendRemoveRequest(id, pub ? pp : (PublicPlace?)null));
    }

    /// <summary>공공 장소 — 서버 public_hide 의 출처 이름 · 번호 (가게 'st_…' · 해외 'ov_…' 는 서버가 앞을 뗀다)</summary>
    public struct PublicPlace
    {
        public string source, id, name;
        public double lat, lon;
    }

    public static bool TryPublic(DoubleTap3D dt, out PublicPlace p)
    {
        p = default;
        switch (dt != null ? dt.InfoSource : null)
        {
            case TourPlaceData t: p = new PublicPlace { source = "tour", id = t.contentid, name = t.title, lat = t.mapy, lon = t.mapx }; break;
            case StoreData s: p = new PublicPlace { source = "store", id = s.id, name = s.name, lat = s.lat, lon = s.lon }; break;
            case WorldData w: p = new PublicPlace { source = "world", id = w.id, name = w.name, lat = w.lat, lon = w.lon }; break;
            case FacilityData f: p = new PublicPlace { source = "facility", id = f.id > 0 ? f.id.ToString() : null, name = f.name, lat = f.latitude, lon = f.longitude }; break;
            default: return false;
        }
        if (string.IsNullOrEmpty(p.name)) p.name = dt.GetName();
        return true;
    }

    /// <summary>묻는 창의 「이름 · 출처」 한 줄 — 우팡 장소는 이름만</summary>
    public static string PlaceLine(DoubleTap3D dt)
    {
        if (dt == null) return "";
        string name = dt.GetName();
        if (!TryPublic(dt, out PublicPlace p)) return name ?? "";
        if (string.IsNullOrEmpty(name)) name = p.name ?? "";
        return name + " · " + (p.source == "facility" ? "공공교통" : "공공데이터");
    }

    private void OnCancelButtonClicked()
    {
        if (removeRequestPanel != null)
            removeRequestPanel.SetActive(false);

        if (fullscreenCanvasGroup != null)
            fullscreenCanvasGroup.gameObject.SetActive(false);
    }

    /// <summary>삭제 요청 양식 — 우팡 장소는 target_id, 공공 장소는 target_id 0 + 출처 · 번호 · 이름 · 자리. 사유는 묻는 창의 칸(비면 "")</summary>
    public WWWForm BuildForm(int id, PublicPlace? pub)
    {
        WWWForm formData = new WWWForm();
        formData.AddField("target_id", pub.HasValue ? "0" : id.ToString());
        formData.AddField("remove_request", "true");
        formData.AddField("username", "");
        formData.AddField("name", pub.HasValue ? (pub.Value.name ?? "") : "");
        formData.AddField("pet_friendly", "false");
        formData.AddField("separate_restroom", "false");
        formData.AddField("instagram_id", "");
        // 12-19 B안 — 예전엔 늘 'Remove request submitted via button' 이었다 (우팡M 은 그 글을 '사유 없음'으로 읽는다)
        formData.AddField("description", reason != null ? reason.Reason() : "");
        if (pub.HasValue)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            formData.AddField("source", pub.Value.source);
            formData.AddField("source_id", pub.Value.id);
            formData.AddField("latitude", pub.Value.lat.ToString("F6", inv));
            formData.AddField("longitude", pub.Value.lon.ToString("F6", inv));
        }
        formData.AddField("timezone", GetTimezone());
        formData.AddField("timezone_offset", GetTimezoneOffset());
        formData.AddField("folder", $"remove_{DateTime.Now:yyyyMMdd_HHmmss}");
        formData.AddField("main_photo", "");
        return formData;
    }

    private IEnumerator SendRemoveRequest(int id, PublicPlace? pub)
    {
        requesting = true;
        WWWForm formData = BuildForm(id, pub);

        using (UnityWebRequest www = UnityWebRequest.Post(serverUrl, formData))
        {
            LoginManager.ApplyAuth(www);
            www.timeout = 20;
            yield return www.SendWebRequest();
            requesting = false;

            if (www.result == UnityWebRequest.Result.Success)
            {
                string responseText = www.downloadHandler.text;

                if (responseText.Contains("Fix Upload Succeeded!") || www.responseCode == 200)
                {
                    if (removeRequestPanel != null)
                        removeRequestPanel.SetActive(false);

                    if (fullscreenCanvasGroup != null)
                        fullscreenCanvasGroup.gameObject.SetActive(false);

                    // 앱 공통 알림(머리줄 안) — 12-19 B안 시안 「삭제 요청을 보냈어요」 (다른 언어는 예전 문구 그대로)
                    string sent = R0926LocalizedText.Say("삭제 요청을 보냈어요", "Delete request submitted successfully!", "削除リクエストが正常に送信されました！",
                        "删除请求已成功提交！", "¡Solicitud de eliminación enviada exitosamente!");
                    if (ToastManager.Instance != null) ToastManager.Instance.ShowSuccess(sent);
                    else ShowWarning(sent);
                }
                else
                {
                    ShowWarning(LocalizationManager.Instance.GetText("server_error"));
                }
            }
            else if (www.responseCode == 401)
            {
                LoginManager.CheckUnauthorized(www);   // 로그인이 풀렸다 (토큰 만료 등)
                ShowWarning(LoginNeeded());
            }
            else
            {
                ShowWarning(LocalizationManager.Instance.GetText("server_error"));
            }
        }
    }

    private static string LoginNeeded() =>
        R0926LocalizedText.Say("로그인이 필요합니다", "Please log in", "ログインが必要です", "请先登录", "Inicia sesión");

    // 내 장소 지우기 — 서버가 올린 사람인지 다시 확인한다 (아니면 403 → 예전처럼 삭제 요청으로)
    private IEnumerator DeleteOwnPlace(int id)
    {
        deleting = true;
        using (UnityWebRequest www = UnityWebRequest.Delete(CubeDataFixManager.PlaceUrl(id)))
        {
            www.downloadHandler = new DownloadHandlerBuffer();
            LoginManager.ApplyAuth(www);
            www.timeout = 20;
            yield return www.SendWebRequest();
            deleting = false;

            PlaceEditResponse res = PlaceEditResponse.Parse(www.downloadHandler.text);
            if (res != null && (res.ok || res.error == "not_found"))
            {
                if (DataManager.Instance != null) DataManager.Instance.RemovePlace(id);
                SetOwn(0);
                if (removeRequestPanel != null) removeRequestPanel.SetActive(false);
                if (fullscreenCanvasGroup != null) fullscreenCanvasGroup.gameObject.SetActive(false);
                PlaceDeleted?.Invoke(id);
                ShowWarning(res.ok
                    ? R0926LocalizedText.Say("지웠어요", "Deleted", "削除しました", "已删除", "Eliminado")
                    : R0926LocalizedText.Say("이미 지워진 장소예요", "This place was already deleted", "この場所はすでに削除されています", "该地点已被删除", "Este lugar ya fue eliminado"));
                yield break;
            }
            if (res != null && res.error == "not_owner")
            {
                SetOwn(0);   // 이름만 같은 남의 장소 — 예전처럼 삭제 요청으로 보낸다 ('삭제 요청이 완료되었습니다')
                yield return SendRemoveRequest(id, null);
                yield break;
            }

            LoginManager.CheckUnauthorized(www);
            Debug.LogWarning($"[RemoveRequest] 지우기 실패 id={id}: {www.responseCode} {res?.error} {www.error}");
            ShowWarning(res != null && res.error == "login_required" || www.responseCode == 401
                ? LoginNeeded()
                : LocalizationManager.Instance.GetText("server_error"));
        }
    }

    private string GetTimezone()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "Asia/Seoul";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
                return "Asia/Shanghai";
            case SystemLanguage.Japanese:
                return "Asia/Tokyo";
            case SystemLanguage.Spanish:
                return "Europe/Madrid";
            case SystemLanguage.English:
            default:
                return "UTC";
        }
    }

    private string GetTimezoneOffset()
    {
        switch (AppLanguage.AsSystemLanguage())
        {
            case SystemLanguage.Korean:
                return "+09:00";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
                return "+08:00";
            case SystemLanguage.Japanese:
                return "+09:00";
            case SystemLanguage.Spanish:
                return "+01:00";
            case SystemLanguage.English:
            default:
                return "+00:00";
        }
    }

    private void ShowWarning(string message)
    {
        Text warningText = warningObj?.GetComponentInChildren<Text>();
        if (warningText != null)
        {
            warningText.text = message;
        }
        if (warningObj != null)
        {
            warningObj.SetActive(true);
            CancelInvoke("HideWarning");
            Invoke("HideWarning", 2f); // 2�� �� ��� �޽��� ����
        }
    }

    private void HideWarning()
    {
        if (warningObj != null)
        {
            warningObj.SetActive(false);
        }
    }
}