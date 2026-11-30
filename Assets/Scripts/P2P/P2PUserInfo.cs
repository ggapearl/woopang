/**
 * P2PUserInfo.cs
 * P2P 사용자 아바타 - 터치(더블탭) → 프로필 열기, 프로필 사진 원(빌보드) 적용
 * 프로필에서 3D 로 보이게 한 사람은 사진 원 대신 GLB 모델 (드래그로 돌린다)
 * 0000_Cube.prefab의 DoubleTap3D 패턴을 참고하여 단순화
 */

using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using UnityEngine.Networking;
using System.Collections;

public class P2PUserInfo : MonoBehaviour
{
    // ============================================================
    // User Data (Initialize()로 설정됨)
    // ============================================================
    [HideInInspector] public string userId;
    [HideInInspector] public string username;
    [HideInInspector] public string avatarUrl;
    [HideInInspector] public string bio;
    [HideInInspector] public float distance;

    // ============================================================
    // 3D Avatar Renderer
    // ============================================================
    [Header("3D Avatar Renderer")]
    [Tooltip("사진 원의 MeshRenderer (프리팹에서 연결)")]
    [SerializeField] private MeshRenderer avatarRenderer;
    [Tooltip("사진이 없는 사람의 기본 얼굴 크기 (px)")]
    [SerializeField] private int defaultFaceSize = 256;

    // ============================================================
    // 크기 (m) — 11-30 대표님 「친구 보이는 동그라미 오브젝트 지금 만약 2m 지름의 원이라면 1m 로 사이즈를 줄여줘.
    // 프로필 glb 파일의 경우에도 적당히 최대 높이를 1.2m 로 정해서 너무 크지 않게 보이도록」
    // 예전엔 원 지름이 약 2.16m(템플릿 2 × 판 1.5 × 원 0.72) · 모델도 원과 같은 크기였다
    // ============================================================
    [Header("크기 (m · 핀치 줌 1배)")]
    [Tooltip("사진 원 지름 (m) — P2PManager 가 사람 오브젝트 크기를 이 값에 맞춘다 (템플릿 P2P_Avatar 의 값)")]
    [SerializeField] private float discM = 1f;
    [Tooltip("3D 프로필 모델의 가장 긴 변 (m) — 사람 모양이면 키 · 옆으로 긴 모델이면 폭 (키는 그보다 작다)")]
    [SerializeField] private float modelMaxM = 1.2f;

    // ============================================================
    // 3D Model (프로필에서 3D 로 보이게 한 사람)
    // ============================================================
    [Header("3D Model")]
    [Tooltip("누르기 칸이 모델보다 넉넉한 배율")]
    [SerializeField] private float modelTouchMargin = 1.1f;
    [Tooltip("누르기 칸의 가장 작은 변 — 얇은 모델도 누를 수 있게")]
    [SerializeField] private float modelTouchMin = 0.4f;
    [Tooltip("한꺼번에 띄우는 모델 수 — 넘치면 나머지는 사진 원으로 남는다 (서버가 가까운 사람부터 준다)")]
    [SerializeField] private int maxModels = 6;
    [Tooltip("못 불러왔을 때 다시 해 보는 간격 (초)")]
    [SerializeField] private float modelRetrySeconds = 60f;
    [Tooltip("사진 원이 옅어지는 시간 (초) — 모델이 나타나는 연출(GLBSpawnEffect)과 같이")]
    [SerializeField] private float discFadeSeconds = 1f;

    // ============================================================
    // OffScreen Indicator
    // ============================================================
    [Header("OffScreen Indicator")]
    [Tooltip("오프스크린 인디케이터 사용 여부")]
    public bool enableOffScreenIndicator = true;
    [Tooltip("인디케이터 색상 - P2P 사용자 색상 #E95383")]
    public Color indicatorColor = new Color(0.914f, 0.325f, 0.514f, 1f);

    // ============================================================
    // Touch Settings
    // ============================================================
    [Header("Touch Settings")]
    public bool enableTouch = true;
    public float doubleTapThreshold = 0.4f;

    // ============================================================
    // Avatar Colors
    // ============================================================
    [Header("Avatar Colors")]
    [SerializeField] private Color defaultAvatarColor = new Color(0.2f, 0.6f, 1f, 1f);
    [SerializeField] private Color followingAvatarColor = new Color(0.2f, 1f, 0.4f, 1f);
    [SerializeField] private Color highlightColor = new Color(1f, 0.9f, 0.2f, 1f);

    // ============================================================
    // Private
    // ============================================================
    private Target targetComponent;
    private Camera mainCamera;
    private Collider touchCollider;
    private bool isInitialized = false;
    private Color originalAvatarColor;
    private bool isFollowing = false;
    private Coroutine downloadCoroutine;

    // 받은 프로필 사진 — 바꿀 때·없어질 때 지운다. 같은 주소면 다시 받지 않는다
    // (예전엔 켜질 때마다 새로 받아 앞 사진을 지우지 않았고, 풀에서 다른 사람으로 다시 쓰이면 앞사람 사진이 그대로 보였다)
    private Texture2D avatarTexture;
    private string avatarTextureUrl;
    private Texture defaultAvatarTexture;   // 프리팹에 원래 붙어 있던 면 (공유 자산 — 지우지 않는다)
    private Material fallbackMaterial;      // _BaseMap/_MainTex 가 없는 셰이더일 때 한 번만 만든다

    private static readonly int GlobalAlpha = Shader.PropertyToID("_GlobalAlpha");
    private static readonly int DiscRadius = Shader.PropertyToID("_Radius");
    private static int modelsOut;           // 지금 떠 있거나 받는 중인 모델 수 (사람 전체)
    private string modelUrl = "";
    private GameObject modelHolder;
    private GameObject modelObject;
    private Coroutine modelCoroutine;
    private float modelRetryAt;
    private Vector3 discTouchSize;
    private P2PBillboard billboard;
    private CubeTouchRotator rotator;

    // 더블탭 감지
    private float lastTapTime = 0f;
    private bool waitingForSecondTap = false;

    /// <summary>사진 원 지름 (m · 핀치 줌 1배) — P2PManager 가 템플릿의 이 값으로 사람 오브젝트 크기를 맞춘다</summary>
    public float DiscM => Mathf.Max(0.05f, discM);

    /// <summary>사진 원 지름 (이 오브젝트 좌표) — 판(Quad) 폭 × 셰이더 원 반지름(_Radius · UV) × 2. 지금 템플릿 0.72</summary>
    public float DiscLocal
    {
        get
        {
            var mf = GetComponent<MeshFilter>();
            float w = mf != null && mf.sharedMesh != null ? mf.sharedMesh.bounds.size.x : 1f;
            var r = avatarRenderer != null ? avatarRenderer : GetComponent<MeshRenderer>();
            var mat = r != null ? r.sharedMaterial : null;
            float radius = mat != null && mat.HasProperty(DiscRadius) ? mat.GetFloat(DiscRadius) : 0.36f;
            return 2f * radius * w;
        }
    }

    void Awake()
    {
        mainCamera = Camera.main;

        // avatarRenderer 자동 연결
        if (avatarRenderer == null)
        {
            avatarRenderer = GetComponent<MeshRenderer>();
        }

        // 원래 아바타 색상 저장 및 적용
        originalAvatarColor = defaultAvatarColor;
        if (avatarRenderer != null)
        {
            Material shared = avatarRenderer.sharedMaterial;
            if (shared != null && shared.HasProperty("_BaseMap")) defaultAvatarTexture = shared.GetTexture("_BaseMap");
            else if (shared != null && shared.HasProperty("_MainTex")) defaultAvatarTexture = shared.GetTexture("_MainTex");
            avatarRenderer.material.color = originalAvatarColor;
        }

        // 터치 콜라이더 설정
        SetupTouchCollider();
        if (touchCollider is BoxCollider disc) discTouchSize = disc.size;
        billboard = GetComponent<P2PBillboard>();
        rotator = GetComponent<CubeTouchRotator>();

        // 오프스크린 인디케이터 설정
        SetupOffScreenIndicator();
    }

    // ============================================================
    // Initialize — P2PManager에서 호출
    // ============================================================
    public void Initialize(string uid, string uname, string avatar, string userBio, float dist)
    {
        if (uid != userId) ClearAvatarTexture();   // 풀에서 다른 사람으로 다시 쓰인다 — 앞사람 사진을 내린다
        userId = uid;
        username = uname;
        avatarUrl = avatar;
        bio = userBio;
        distance = dist;
        isInitialized = true;

        // 오프스크린 인디케이터 업데이트
        if (targetComponent == null)
        {
            SetupOffScreenIndicator();
        }
        if (targetComponent != null)
        {
            targetComponent.PlaceName = username;
            targetComponent.placeId = userId;
            targetComponent.TargetColor = indicatorColor;
            targetComponent.OnIndicatorTapped = () =>
            {
                if (!string.IsNullOrEmpty(userId) && ProfileManager.Instance != null)
                {
                    ProfileManager.Instance.ShowProfile(userId);
                }
            };
        }

        // 텍스처 로딩은 OnEnable에서 처리 (오브젝트가 활성화될 때). 풀이 비어 새로 만든 것은 이미 켜져 있어 OnEnable 이 다시 오지 않는다
        if (gameObject.activeInHierarchy) LoadProfileTexture();
    }

    void OnEnable()
    {
        EnhancedTouchSupport.Enable();

        if (isInitialized)
        {
            LoadProfileTexture();
            SetAvatarModel(modelUrl);
        }
    }

    void OnDisable()
    {
        EnhancedTouchSupport.Disable();

        if (downloadCoroutine != null)
        {
            StopCoroutine(downloadCoroutine);
            downloadCoroutine = null;
        }
        ClearModel();   // 풀로 돌아간다 — 모델은 메모리를 많이 쓴다 (다시 켜지면 다시 붙인다)
    }

    // ============================================================
    // Profile Texture Loading
    // ============================================================

    /// <summary>
    /// 프로필 사진 로딩 → 사진 원에 텍스처 적용
    /// avatarUrl이 비어있으면 서버에서 userId로 프로필 조회 후 avatar_url을 가져옴
    /// </summary>
    private void LoadProfileTexture()
    {
        if (avatarRenderer == null) return;
        if (!gameObject.activeInHierarchy) return;
        if (avatarTexture != null && !string.IsNullOrEmpty(avatarUrl) && avatarUrl == avatarTextureUrl) return;   // 이미 붙어 있다

        if (avatarTexture == null) ApplyDefaultFace();   // 사진이 오기 전 · 사진이 없는 사람
        if (downloadCoroutine != null) StopCoroutine(downloadCoroutine);

        if (!string.IsNullOrEmpty(avatarUrl))
        {
            // avatar_url이 있으면 바로 다운로드
            downloadCoroutine = StartCoroutine(DownloadTexture(avatarUrl));
        }
        else if (!string.IsNullOrEmpty(userId))
        {
            // avatar_url이 없으면 서버에서 프로필 조회 후 다운로드
            downloadCoroutine = StartCoroutine(FetchAvatarUrlAndDownload());
        }
    }

    /// <summary>
    /// 서버에서 userId로 프로필 조회 → avatar_url을 가져와 텍스처 다운로드
    /// </summary>
    private IEnumerator FetchAvatarUrlAndDownload()
    {
        string profileUrl = $"{ProfileManager.ServerBase}/api/user/profile?user_id={userId}";

        using (UnityWebRequest request = UnityWebRequest.Get(profileUrl))
        {
            request.timeout = 10;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                string fetchedUrl = null;
                try
                {
                    var json = JsonUtility.FromJson<ProfileResponse>(request.downloadHandler.text);
                    if (!string.IsNullOrEmpty(json.avatar_url))
                    {
                        fetchedUrl = json.avatar_url;
                        if (fetchedUrl.StartsWith("/"))
                        {
                            fetchedUrl = ApiConfig.MAIN_SERVER + fetchedUrl;
                        }
                    }
                }
                catch (System.Exception) { }

                if (!string.IsNullOrEmpty(fetchedUrl))
                {
                    avatarUrl = fetchedUrl;
                    yield return StartCoroutine(DownloadTexture(avatarUrl));
                }
            }
        }

        downloadCoroutine = null;
    }

    [System.Serializable]
    private class ProfileResponse
    {
        public string avatar_url;
    }

    /// <summary>주변 사용자 갱신 때 — 사진을 바꾼 사람은 다시 받는다. 빈 주소는 넘긴다(사진이 없는 사람은 FetchAvatarUrlAndDownload 가 이미 물어봤다)</summary>
    public void UpdateAvatarUrl(string url)
    {
        if (string.IsNullOrEmpty(url) || url == avatarUrl) return;
        avatarUrl = url;
        LoadProfileTexture();
    }

    private IEnumerator DownloadTexture(string url)
    {
        using (UnityWebRequest request = ProfileManager.AvatarRequest(url))   // 밉맵 — 멀리서 작게 보여도 자글거리지 않게. 읽기 전용이라 CPU 쪽 사본도 없다
        {
            request.timeout = 15;
            yield return request.SendWebRequest();

            if (request.result == UnityWebRequest.Result.Success)
            {
                Texture2D texture = DownloadHandlerTexture.GetContent(request);
                if (texture != null)
                {
                    ApplyProfileTextureToAvatar(texture);
                    avatarTextureUrl = url;
                }
            }
        }

        downloadCoroutine = null;
    }

    /// <summary>
    /// 프로필 사진을 원에 적용 — 정사각형이 아니면 가운데를 잘라 원을 채운다
    /// </summary>
    private void ApplyProfileTextureToAvatar(Texture2D texture)
    {
        if (texture == null || avatarRenderer == null) return;

        if (avatarTexture != null && avatarTexture != texture) Destroy(avatarTexture);
        avatarTexture = texture;

        Material mat = avatarRenderer.material;

        if (mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", texture);
            float w = texture.width, h = texture.height;
            Vector2 crop = w >= h ? new Vector2(h / w, 1f) : new Vector2(1f, w / h);
            mat.SetTextureScale("_BaseMap", crop);
            mat.SetTextureOffset("_BaseMap", (Vector2.one - crop) * 0.5f);
            mat.color = Color.white;
        }
        else if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", texture);
            mat.color = Color.white;
        }
        else
        {
            if (fallbackMaterial == null)
            {
                fallbackMaterial = new Material(Shader.Find("Unlit/Texture"));
                if (fallbackMaterial.shader == null || fallbackMaterial.shader.name == "Hidden/InternalErrorShader")
                {
                    Destroy(fallbackMaterial);
                    fallbackMaterial = new Material(Shader.Find("Standard"));
                }
                avatarRenderer.material = fallbackMaterial;
            }
            fallbackMaterial.mainTexture = texture;
            fallbackMaterial.color = Color.white;
        }
    }

    /// <summary>사진이 없을 때의 얼굴 — 프로필 화면과 같은 기본 아바타 (이름마다 색이 정해져 있다)</summary>
    private void ApplyDefaultFace()
    {
        Sprite face = ProfileManager.GenerateDefaultAvatarSprite(username, defaultFaceSize);
        ApplyProfileTextureToAvatar(face.texture);   // 텍스처는 avatarTexture 가 갖는다 — 사진이 오면 지워진다
        Destroy(face);
    }

    /// <summary>받은 프로필 사진을 내리고 프리팹 원래 면·색으로 되돌린다</summary>
    private void ClearAvatarTexture()
    {
        if (downloadCoroutine != null)
        {
            StopCoroutine(downloadCoroutine);
            downloadCoroutine = null;
        }
        avatarTextureUrl = null;
        if (avatarTexture == null) return;

        if (avatarRenderer != null)
        {
            Material mat = avatarRenderer.material;
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", defaultAvatarTexture);
            else if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", defaultAvatarTexture);
            mat.color = originalAvatarColor;
        }
        Destroy(avatarTexture);
        avatarTexture = null;
    }

    // ============================================================
    // 3D Model
    // ============================================================

    /// <summary>
    /// 주변 사용자 갱신 때마다 부른다 — 빈 주소면 사진 원. 받는 동안은 사진 원이 자리를 지키고,
    /// 못 받으면 사진 원으로 남아 잠시 뒤 다시 해 본다. 켜지기 전에 불리면 주소만 기억해 둔다.
    /// </summary>
    public void SetAvatarModel(string url)
    {
        url = url ?? "";
        if (url != modelUrl)
        {
            ClearModel();
            modelUrl = url;
            modelRetryAt = 0f;
        }
        if (modelHolder != null || modelUrl.Length == 0 || !isActiveAndEnabled) return;
        if (Time.unscaledTime < modelRetryAt || modelsOut >= maxModels) return;
        modelCoroutine = StartCoroutine(LoadModel(modelUrl));
    }

    private IEnumerator LoadModel(string url)
    {
        modelsOut++;
        modelHolder = new GameObject("Model");
        modelHolder.transform.SetParent(transform, false);
        var loader = modelHolder.AddComponent<GLBModelLoader>();
        loader.displayOnly = true;
        yield return null;   // 불러오기 칸(GLBContainer)은 GLBModelLoader.Start 가 만든다

        bool ok = false;
        yield return loader.LoadGLBModelCoroutine(url, 1f, r => ok = r);
        modelCoroutine = null;
        if (!ok || !loader.HasLoadedModel())
        {
            ClearModel();
            modelRetryAt = Time.unscaledTime + modelRetrySeconds;
            yield break;
        }

        modelObject = loader.GetLoadedModel();
        FitModel();
        modelCoroutine = StartCoroutine(FadeOutDisc());
    }

    // 불러온 모델을 사진 원 자리에 세운다 — 가장 긴 변이 modelMaxM (m · 크기 머리 주석 11-30).
    // 원 지름(discM)과의 비로 맞춰 핀치 줌 · 템플릿 크기와 상관없다 (원이 discM m 이면 모델은 modelMaxM m)
    private void FitModel()
    {
        Vector3 fitted = R0926HuntChest.Fit(modelHolder.transform, modelObject.transform, DiscLocal * modelMaxM / DiscM);
        if (touchCollider is BoxCollider box)
        {
            box.size = Vector3.Max(fitted * modelTouchMargin, Vector3.one * modelTouchMin);
        }
        if (billboard != null) billboard.enabled = false;
        if (rotator != null) rotator.enabled = true;
        if (mainCamera != null)
        {
            Vector3 toCamera = mainCamera.transform.position - transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(toCamera, Vector3.up);
        }
    }

#if UNITY_EDITOR
    // 시험용 — GLB 를 받은 셈 치고 그 모델로 LoadModel 과 같은 길(맞춤 · 사진 원 옅어짐)을 탄다. SetAvatarModel("") 로 내린다
    public void EditorShowModel(GameObject model)
    {
        ClearModel();
        modelUrl = "editor:" + model.name;
        modelsOut++;
        modelHolder = new GameObject("Model");
        modelHolder.transform.SetParent(transform, false);
        model.transform.SetParent(modelHolder.transform, false);
        modelObject = model;
        FitModel();
        modelCoroutine = StartCoroutine(FadeOutDisc());
    }
#endif

    private IEnumerator FadeOutDisc()
    {
        if (avatarRenderer == null) yield break;
        Material mat = avatarRenderer.material;
        for (float t = 0f; t < discFadeSeconds; t += Time.deltaTime)
        {
            mat.SetFloat(GlobalAlpha, 1f - t / discFadeSeconds);
            yield return null;
        }
        mat.SetFloat(GlobalAlpha, 1f);
        avatarRenderer.forceRenderingOff = true;
        modelCoroutine = null;
    }

    /// <summary>모델을 내리고 사진 원으로 되돌린다</summary>
    private void ClearModel()
    {
        if (modelHolder == null) return;
        if (modelCoroutine != null)
        {
            StopCoroutine(modelCoroutine);
            modelCoroutine = null;
        }
        Destroy(modelHolder);
        modelHolder = null;
        modelObject = null;
        modelsOut--;

        if (touchCollider is BoxCollider box) box.size = discTouchSize;
        if (billboard != null) billboard.enabled = true;
        if (rotator != null) rotator.enabled = false;
        if (avatarRenderer != null)
        {
            avatarRenderer.forceRenderingOff = false;
            avatarRenderer.material.SetFloat(GlobalAlpha, 1f);
        }
    }

    void OnDestroy()
    {
        if (avatarTexture != null) Destroy(avatarTexture);
        if (fallbackMaterial != null) Destroy(fallbackMaterial);
    }

    // ============================================================
    // Touch Input
    // ============================================================
    void Update()
    {
        if (!isInitialized) return;

        if (mainCamera == null) mainCamera = Camera.main;

        // 거리·필터는 사진 원의 enabled 로 정해진다 — 모델이 따라간다 (DistanceBasedVisibility 는 뼈대 모델을 못 끈다)
        if (modelObject != null && avatarRenderer != null && modelObject.activeSelf != avatarRenderer.enabled)
            modelObject.SetActive(avatarRenderer.enabled);

        if (enableTouch && !R0926GuideOverlay.BlocksWorld)   // 첫 사용 안내 중에는 누르지 않는다
        {
            HandleTouchInput();
        }
    }

    private void HandleTouchInput()
    {
        // EnhancedTouch 패턴 (DoubleTap3D와 동일)
        if (Touch.activeTouches.Count != 1) return;

        var touch = Touch.activeTouches[0];
        if (touch.phase != UnityEngine.InputSystem.TouchPhase.Began) return;

        Vector2 touchPosition = touch.screenPosition;

        // 덮은 UI 밑이면 무시 (WorldTouch — 3D 오브젝트 누름 판단 한 곳)
        if (!WorldTouch.Free(touchPosition))
            return;

        if (mainCamera == null) mainCamera = Camera.main;
        if (mainCamera == null) return;

        Ray ray = mainCamera.ScreenPointToRay(touchPosition);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, 1000f))
        {
            if (hit.collider.gameObject == gameObject || hit.transform.IsChildOf(transform))
            {
                OnUserTapped();
            }
        }
    }

    /// <summary>
    /// 싱글탭 → 더블탭 확인
    /// </summary>
    private void OnUserTapped()
    {
        float currentTime = Time.time;

        if (waitingForSecondTap && (currentTime - lastTapTime) <= doubleTapThreshold)
        {
            waitingForSecondTap = false;
            OnUserDoubleTapped();
        }
        else
        {
            waitingForSecondTap = true;
            lastTapTime = currentTime;
        }
    }

    /// <summary>
    /// 더블탭 → ProfileManager로 프로필 열기
    /// </summary>
    public void OnUserDoubleTapped()
    {
        if (ProfileManager.Instance != null)
        {
            ProfileManager.Instance.ShowProfile(userId);
        }
    }

    /// <summary>
    /// 외부에서 강제로 프로필 열기
    /// </summary>
    public void OnUserTouched()
    {
        OnUserDoubleTapped();
    }

    // ============================================================
    // OffScreen Indicator
    // ============================================================

    private void SetupOffScreenIndicator()
    {
        if (!enableOffScreenIndicator) return;

        targetComponent = GetComponent<Target>();
        if (targetComponent == null)
        {
            targetComponent = gameObject.AddComponent<Target>();
        }

        indicatorColor = new Color(0.914f, 0.325f, 0.514f, 1f); // #E95383
        targetComponent.TargetColor = indicatorColor;
        targetComponent.PlaceName = username;
        targetComponent.placeId = userId;

        targetComponent.NeedBoxIndicator = true;
        targetComponent.NeedArrowIndicator = true;
        targetComponent.NeedDistanceText = true;

        targetComponent.OnIndicatorTapped = () =>
        {
            if (!string.IsNullOrEmpty(userId) && ProfileManager.Instance != null)
            {
                ProfileManager.Instance.ShowProfile(userId);
            }
        };
    }

    // ============================================================
    // Touch Collider
    // ============================================================

    private void SetupTouchCollider()
    {
        if (!enableTouch) return;

        touchCollider = GetComponent<Collider>();
        if (touchCollider == null)
        {
            BoxCollider box = gameObject.AddComponent<BoxCollider>();
            box.size = Vector3.one;
            box.center = Vector3.zero;
            box.isTrigger = false;
            touchCollider = box;
        }

        if (touchCollider is BoxCollider boxCol)
        {
            boxCol.isTrigger = false;
        }

        gameObject.layer = LayerMask.NameToLayer("P2PUser") != -1
            ? LayerMask.NameToLayer("P2PUser")
            : LayerMask.NameToLayer("Default");
    }

    // ============================================================
    // Visual State
    // ============================================================

    public void SetHighlight(bool highlighted)
    {
        if (avatarRenderer != null)
        {
            if (highlighted)
            {
                avatarRenderer.material.color = highlightColor;
            }
            else
            {
                avatarRenderer.material.color = originalAvatarColor;
            }
        }
    }

    public void SetFollowing(bool following)
    {
        isFollowing = following;
        originalAvatarColor = following ? followingAvatarColor : defaultAvatarColor;

        if (avatarRenderer != null)
        {
            avatarRenderer.material.color = originalAvatarColor;
        }
    }

    /// <summary>
    /// P2P 사용자 완전히 숨기기 (필터가 None일 때)
    /// </summary>
    public void HideCompletely()
    {
        if (avatarRenderer != null)
            avatarRenderer.enabled = false;

        if (targetComponent != null)
            targetComponent.enabled = false;

        if (touchCollider != null)
            touchCollider.enabled = false;
    }

    /// <summary>
    /// P2P 사용자 다시 표시 (필터 해제 시)
    /// </summary>
    public void ShowAgain()
    {
        if (targetComponent != null)
            targetComponent.enabled = true;

        if (touchCollider != null)
            touchCollider.enabled = true;

        if (avatarRenderer != null)
            avatarRenderer.enabled = true;
    }

    // ============================================================
    // Distance Update
    // ============================================================

    public void UpdateDistance(float newDistance)
    {
        distance = newDistance;
    }

    // ============================================================
    // Getters
    // ============================================================

    public string GetUserId()
    {
        return userId;
    }

    public (string userId, string username, string bio, float distance) GetUserInfo()
    {
        return (userId, username, bio, distance);
    }

    // ============================================================
    // Helpers
    // ============================================================

    private IEnumerator ResetHighlightAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        SetHighlight(false);
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0, 1, 0, 0.2f);
        Gizmos.DrawWireSphere(transform.position, 500f);
    }
#endif
}
