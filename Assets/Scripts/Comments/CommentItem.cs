using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Networking;
using System.Collections;
using System.Text;

/// <summary>
/// 댓글 아이템.
/// - 좋아요: LikeButton(Button.onClick) + ContentArea 더블탭(IPointerClickHandler)
/// - 스와이프: 내 댓글은 '삭제', 남의 댓글은 '신고' — SwipeToDeleteHandler를 CommentManager에서 런타임 부착
/// - 스크롤: 드래그 이벤트를 부모 ScrollRect로 전파
/// - 요청은 CommentManager 에서 돌린다 — 그사이 댓글 창을 닫아도 끝까지 가고, 사진 아래 미리보기도 바뀐다
/// </summary>
public class CommentItem : MonoBehaviour
{
    public Text usernameText;
    public Text contentText;
    public Text dateText;
    public Text likeCountText;
    public Button likeButton;
    public Button contentButton; // For "Read More"

    [Header("Like Icon Settings")]
    [Tooltip("빈 하트 스프라이트 (좋아요 안 눌렀을 때 기본값)")]
    public Sprite likeIcon;

    [Tooltip("채워진 하트 스프라이트 (좋아요 눌렀을 때)")]
    public Sprite likedSprite;

    private int commentId;
    private string commentUserId;
    private bool isLiked;
    private int likeCount;
    private bool isExpanded = false;
    private bool isMyComment = false;
    private R0926LikeLift likeLift;   // 하트 + 수 — 수가 없으면 하트가 줄 가운데, 생기면 살짝 올라가고 그 아래 수 (12-05)

    private const float HeartSize = 60f, CountHeight = 50f, HeartLift = 28f, CountBelow = 58f;

    // 더블터치 감지는 CommentDoubleTapHandler에 위임

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (likeButton != null && likeIcon != null)
        {
            Image heartIcon = likeButton.GetComponentInChildren<Image>();
            if (heartIcon != null && heartIcon.gameObject != likeButton.gameObject)
            {
                heartIcon.sprite = likeIcon;
                heartIcon.color = Color.white;
            }
        }
    }
#endif

    void Awake()
    {
        // 프리팹의 기존 DeleteButton 제거 (SwipeToDeleteHandler가 자체 생성)
        Transform oldDeleteBtn = transform.Find("DeleteButton");
        if (oldDeleteBtn != null)
            Destroy(oldDeleteBtn.gameObject);

        EnsureLayoutComponents();
        SetupDoubleTapOnContent();
    }

    /// <summary>
    /// 루트/자식 레이아웃 컴포넌트의 설정을 런타임에 보장.
    /// </summary>
    private void EnsureLayoutComponents()
    {
        // 루트 HorizontalLayoutGroup
        HorizontalLayoutGroup hlg = GetComponent<HorizontalLayoutGroup>();
        if (hlg != null)
        {
            hlg.childControlHeight = true;
            hlg.childForceExpandHeight = false;
        }

        // ★ 루트 Image의 raycastTarget을 false로 — LikeButton 클릭이 가로채지 않도록
        Image rootImg = GetComponent<Image>();
        if (rootImg != null)
        {
            rootImg.raycastTarget = false;
        }

        // ContentArea의 VerticalLayoutGroup
        Transform contentArea = transform.Find("ContentArea");
        if (contentArea != null)
        {
            VerticalLayoutGroup vlg = contentArea.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.childControlHeight = true;
                vlg.childControlWidth = true;
            }
        }

        // 루트에 ContentSizeFitter가 있는지 확인
        ContentSizeFitter csf = GetComponent<ContentSizeFitter>();
        if (csf != null)
        {
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        // LikeButton에 Image(raycast 수신용)와 TargetGraphic 보장
        if (likeButton != null)
        {
            Image likeImg = likeButton.GetComponent<Image>();
            if (likeImg == null)
            {
                likeImg = likeButton.gameObject.AddComponent<Image>();
                likeImg.color = new Color(0, 0, 0, 0);
            }
            likeImg.raycastTarget = true;
            if (likeButton.targetGraphic == null)
                likeButton.targetGraphic = likeImg;

            // LikeButton을 레이아웃에서 분리 → 우측 중앙 고정
            LayoutElement likeLe = likeButton.GetComponent<LayoutElement>();
            if (likeLe != null) likeLe.ignoreLayout = true;

            RectTransform likeRect = likeButton.GetComponent<RectTransform>();
            if (likeRect != null)
            {
                likeRect.anchorMin = new Vector2(1, 0.5f);
                likeRect.anchorMax = new Vector2(1, 0.5f);
                likeRect.pivot = new Vector2(1, 0.5f);
                likeRect.anchoredPosition = new Vector2(-5, 0);
                likeRect.sizeDelta = new Vector2(100, 120);   // 하트가 올라가고 그 아래 수가 생겨도 누르는 칸 안 (12-05 · 예전 80×100)
            }
            SetupLikeLift();
        }
    }

    /// <summary>
    /// 하트와 수를 세로로 쌓던 VerticalLayoutGroup 을 끄고 R0926LikeLift 가 자리를 잡는다 — 12-05 대표님 「빈하트 위치가 가운데 있지 않고(숫자 발생하는 것 때문에)
    /// 살짝 위로 쏠려있는데」: 빈 수 글도 한 줄 자리를 차지해 하트가 늘 위로 밀려 있었다. 이제 수가 없으면 하트가 줄 가운데, 수가 생기면 하트가 살짝 올라가고 그 아래 수
    /// </summary>
    private void SetupLikeLift()
    {
        var vlg = likeButton.GetComponent<VerticalLayoutGroup>();
        if (vlg != null) vlg.enabled = false;
        Transform heartT = likeButton.transform.Find("HeartIcon");
        var center = new Vector2(0.5f, 0.5f);
        if (heartT is RectTransform hr)
        {
            hr.anchorMin = hr.anchorMax = hr.pivot = center;
            hr.sizeDelta = new Vector2(HeartSize, HeartSize);
            var img = hr.GetComponent<Image>();
            if (img != null) { img.preserveAspect = true; img.raycastTarget = false; }   // 누름은 LikeButton 이 받는다
        }
        if (likeCountText != null)
        {
            var cr = likeCountText.rectTransform;
            cr.anchorMin = cr.anchorMax = cr.pivot = center;
            cr.sizeDelta = new Vector2(120f, CountHeight);
            cr.anchoredPosition = new Vector2(0f, cr.anchoredPosition.y);
            likeCountText.alignment = TextAnchor.MiddleCenter;
            likeCountText.horizontalOverflow = HorizontalWrapMode.Overflow;
            likeCountText.raycastTarget = false;
        }
        likeLift = likeButton.GetComponent<R0926LikeLift>();
        if (likeLift == null) likeLift = likeButton.gameObject.AddComponent<R0926LikeLift>();
        likeLift.heart = heartT as RectTransform;
        likeLift.count = likeCountText;
        likeLift.heartRest = Vector2.zero;
        likeLift.lift = HeartLift;
        likeLift.countBelow = CountBelow;
    }

    /// <summary>
    /// ContentArea에 더블탭 감지용 핸들러를 설치.
    /// CommentDoubleTapHandler(IPointerClickHandler만 구현)를 사용하여
    /// 드래그 이벤트가 부모(SwipeToDeleteHandler/ScrollRect)로 정상 전파됨.
    /// </summary>
    private void SetupDoubleTapOnContent()
    {
        Transform contentArea = transform.Find("ContentArea");
        if (contentArea == null) return;

        // ContentArea에 Image (raycast target) 보장
        Image caImg = contentArea.GetComponent<Image>();
        if (caImg == null)
        {
            caImg = contentArea.gameObject.AddComponent<Image>();
            caImg.color = new Color(0, 0, 0, 0);
        }
        caImg.raycastTarget = true;

        // CommentDoubleTapHandler 부착 (IPointerClickHandler만 — 드래그 버블링 OK)
        CommentDoubleTapHandler doubleTap = contentArea.GetComponent<CommentDoubleTapHandler>();
        if (doubleTap == null)
            doubleTap = contentArea.gameObject.AddComponent<CommentDoubleTapHandler>();

        doubleTap.Initialize(() => OnLikeClicked());
    }

    public void Setup(CommentData data)
    {
        commentId = data.id;
        commentUserId = data.user_id;

        if (LoginManager.Instance != null && LoginManager.Instance.CurrentUser != null)
        {
            isMyComment = LoginManager.Instance.CurrentUser.id == data.user_id;
        }

        if (usernameText != null)
        {
            usernameText.text = data.username;
        }

        if (contentText != null)
        {
            contentText.text = R0926Emoji.ToDisplay(data.content);
            contentText.verticalOverflow = VerticalWrapMode.Truncate;

            RectTransform contentRect = contentText.GetComponent<RectTransform>();
            if (contentRect != null)
            {
                LayoutElement layoutElement = contentText.GetComponent<LayoutElement>();
                if (layoutElement == null)
                    layoutElement = contentText.gameObject.AddComponent<LayoutElement>();

                layoutElement.preferredHeight = -1;
                layoutElement.minHeight = 20;
            }
        }

        if (contentButton != null)
        {
            contentButton.onClick.RemoveAllListeners();
            contentButton.onClick.AddListener(ToggleExpand);
        }

        if (dateText != null)
        {
            dateText.text = GetRelativeTime(data.created_at);
        }

        likeCount = data.like_count;
        isLiked = data.is_liked;

        UpdateLikeUI(false);

        if (likeButton != null)
        {
            likeButton.onClick.RemoveAllListeners();
            likeButton.onClick.AddListener(OnLikeClicked);
        }

        StartCoroutine(ForceLayoutUpdate());
    }

    /// <summary>
    /// 내 댓글인지 여부 반환 (SwipeToDeleteHandler 설정용)
    /// </summary>
    public bool IsMyComment => isMyComment;

    /// <summary>
    /// 댓글 ID 반환 (삭제 API용) — 보내는 중인 내 댓글은 -1
    /// </summary>
    public int CommentId => commentId;

    /// <summary>어느 장소의 댓글인지 — 바뀌면 그 장소의 미리보기를 다시 불러온다</summary>
    public int LocationId { get; set; }

    /// <summary>보낸 댓글이 서버에 올라가 번호를 받았다</summary>
    public void AssignServerId(int id) => commentId = id;

    /// <summary>목록에서만 뺀다 (신고한 댓글 — 서버도 나에게는 다시 주지 않는다)</summary>
    public void RemoveLocally()
    {
        if (isActiveAndEnabled) StartCoroutine(AnimateAndDestroy());
        else Destroy(gameObject);
    }

    private void Run(IEnumerator routine)
    {
        if (CommentManager.Instance != null) CommentManager.Instance.StartCoroutine(routine);
        else if (isActiveAndEnabled) StartCoroutine(routine);
    }

    private IEnumerator ForceLayoutUpdate()
    {
        yield return null;
        RebuildAllLayouts();
        yield return null;
        yield return null;
        RebuildAllLayouts();
    }

    private void RebuildAllLayouts()
    {
        var fitters = GetComponentsInChildren<ContentSizeFitter>(true);
        foreach (var fitter in fitters)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(fitter.GetComponent<RectTransform>());
        }

        LayoutRebuilder.ForceRebuildLayoutImmediate(transform as RectTransform);

        if (transform.parent != null)
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(transform.parent as RectTransform);
        }
    }

    private void ToggleExpand()
    {
        isExpanded = !isExpanded;
        if (contentText != null)
        {
            contentText.verticalOverflow = isExpanded ? VerticalWrapMode.Overflow : VerticalWrapMode.Truncate;

            LayoutElement layoutElement = contentText.GetComponent<LayoutElement>();
            if (layoutElement != null)
            {
                layoutElement.preferredHeight = isExpanded ? -1 : -1;
            }

            StartCoroutine(ForceLayoutUpdate());
        }
    }

    private string GetRelativeTime(string dateStr)
    {
        if (!System.DateTime.TryParse(dateStr, out System.DateTime date)) return dateStr;

        return AppTimeText.Ago(date, System.DateTime.Now);
    }

    /// <param name="animate">좋아요를 누르거나 서버 답으로 수가 바뀔 때 — 하트가 살짝 올라가며 수가 나타난다 (처음 그릴 때는 바로)</param>
    private void UpdateLikeUI(bool animate)
    {
        string countText = likeCount > 0 ? FormatLikeCount(likeCount) : "";
        if (likeLift != null) likeLift.Set(countText, animate);
        else if (likeCountText != null) likeCountText.text = countText;

        if (likeButton != null)
        {
            Transform heartIconTransform = likeButton.transform.Find("HeartIcon");
            Image likeIconImage = null;

            if (heartIconTransform != null)
            {
                likeIconImage = heartIconTransform.GetComponent<Image>();
            }
            else
            {
                foreach (Transform child in likeButton.transform)
                {
                    Image img = child.GetComponent<Image>();
                    if (img != null && child.GetComponent<Button>() == null)
                    {
                        likeIconImage = img;
                        break;
                    }
                }
            }

            if (likeIconImage != null)
            {
                likeIconImage.sprite = isLiked ? likedSprite : likeIcon;
                likeIconImage.color = Color.white;
            }
        }
    }

    private string FormatLikeCount(int count)
    {
        if (count < 1000) return count.ToString();

        SystemLanguage lang = AppLanguage.AsSystemLanguage();

        if (lang == SystemLanguage.Korean)
        {
            if (count >= 100000000) return $"{(count / 100000000f):0.#}억";
            if (count >= 10000) return $"{(count / 10000f):0.#}만";
            return $"{(count / 1000f):0.#}천";
        }
        else if (lang == SystemLanguage.Japanese)
        {
            if (count >= 100000000) return $"{(count / 100000000f):0.#}億";
            if (count >= 10000) return $"{(count / 10000f):0.#}万";
            return count.ToString();
        }
        else if (lang == SystemLanguage.Chinese || lang == SystemLanguage.ChineseSimplified || lang == SystemLanguage.ChineseTraditional)
        {
            if (count >= 100000000) return $"{(count / 100000000f):0.#}亿";
            if (count >= 10000) return $"{(count / 10000f):0.#}万";
            return count.ToString();
        }
        else
        {
            if (count >= 1000000) return $"{(count / 1000000f):0.#}m";
            return $"{(count / 1000f):0.#}k";
        }
    }

    public void OnLikeClicked()
    {
        if (LoginManager.Instance == null || !LoginManager.Instance.IsLoggedIn)
        {
            if (LoginManager.Instance != null) LoginManager.Instance.ShowLoginRequirementPopup();
            return;
        }
        if (commentId <= 0) return;   // 아직 보내는 중인 내 댓글

        // Optimistic UI Update
        isLiked = !isLiked;
        likeCount += isLiked ? 1 : -1;
        UpdateLikeUI(true);

        Run(ToggleLike());
    }

    private IEnumerator ToggleLike()
    {
        string url = CommentManager.Api(ApiConfig.COMMENTS_LIKE);
        LikePostData data = new LikePostData { comment_id = commentId, user_id = LoginManager.Instance.CurrentUser.id };
        string json = JsonUtility.ToJson(data);

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(json);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            LoginManager.ApplyAuth(request);

            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                CommentManager.NotifyChanged(LocationId);
                if (this == null) yield break;
                var response = JsonUtility.FromJson<CommentLikeResponse>(request.downloadHandler.text);
                isLiked = response.action == "liked";
                likeCount = response.like_count;
                UpdateLikeUI(true);
            }
            else
            {
                LoginManager.CheckUnauthorized(request);
                if (this == null) yield break;
                isLiked = !isLiked;
                likeCount += isLiked ? 1 : -1;
                UpdateLikeUI(true);
                Debug.LogError($"Like failed: {request.error}");
            }
        }
    }

    /// <summary>
    /// 댓글 삭제 API 호출 후 애니메이션 삭제
    /// </summary>
    public void DeleteThisComment()
    {
        if (!isMyComment || commentId <= 0 || deleting) return;
        deleting = true;
        Run(DeleteComment());
    }

    private bool deleting;

    private IEnumerator DeleteComment()
    {
        string url = CommentManager.Api($"{ApiConfig.MAIN_SERVER}/comments/{commentId}");

        if (LoginManager.Instance == null || LoginManager.Instance.CurrentUser == null)
        {
            Debug.LogError("[CommentItem] 로그인이 필요합니다.");
            deleting = false;
            yield break;
        }

        string userId = LoginManager.Instance.CurrentUser.id;
        int location = LocationId;

        using (UnityWebRequest request = UnityWebRequest.Delete(url + $"?user_id={userId}"))
        {
            LoginManager.ApplyAuth(request);
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                CommentManager.NotifyChanged(location);
                if (this != null) RemoveLocally();
            }
            else
            {
                Debug.LogError($"[CommentItem] 댓글 삭제 실패: {request.error}");
                LoginManager.CheckUnauthorized(request);
                if (ToastManager.Instance != null)
                    ToastManager.Instance.ShowError(R0926LocalizedText.Say("댓글을 지우지 못했습니다. 잠시 후 다시 해 주세요.", "Couldn't delete the comment. Please try again.", "コメントを削除できませんでした。もう一度お試しください。", "评论删除失败，请稍后重试。", "No se pudo eliminar el comentario. Inténtalo de nuevo."));
                if (this == null) yield break;
                deleting = false;
                // SwipeToDeleteHandler 복원
                var handler = GetComponent<SwipeToDeleteHandler>();
                if (handler != null) handler.ResetPosition();
            }
        }
    }

    private IEnumerator AnimateAndDestroy()
    {
        CanvasGroup canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
            canvasGroup = gameObject.AddComponent<CanvasGroup>();

        float duration = 0.3f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            canvasGroup.alpha = 1 - (elapsed / duration);
            yield return null;
        }

        Destroy(gameObject);
    }
}

[System.Serializable]
public class CommentLikeResponse
{
    public string action;
    public int like_count;
}
