using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine.Networking;
using System;
using System.Text.RegularExpressions;
using Google.XR.ARCoreExtensions;
using UnityEngine.XR.ARSubsystems;

public class CubeUploadManager : MonoBehaviour
{
    [SerializeField] private InputField nameInput;
    [SerializeField] private InputField locationInput;
    [SerializeField] private Button mainPhotoButton;
    [SerializeField] private Image mainPhotoDisplay;
    [SerializeField] private Button subPhotosButton;
    [SerializeField] private GridLayoutGroup subPhotoGrid;
    [SerializeField] private Toggle petFriendlyToggle;
    [SerializeField] private Toggle separateRestroomToggle;
    [SerializeField] private Toggle instagramToggle;
    [SerializeField] private InputField instagramIDInput;
    [SerializeField] private Button submitButton;

    [Header("카테고리 설정")]
    [SerializeField] private Toggle categoryToggle;
    [SerializeField] private Text categoryToggleLabel;

    [SerializeField] private GameObject warningObj;
    [SerializeField] private GameObject uploadPage;
    [SerializeField] private GameObject disableObject;
    [SerializeField] private GameObject plusButton;

    [Header("Progress UI")]
    [SerializeField] private GameObject loadingPanel;
    [SerializeField] private Text loadingText;
    [SerializeField] private Image loadingSpinner;

    [Header("업로드")]
    [Tooltip("요청을 보낸 순간부터 잰다(사진 줄이기·인코딩 시간 제외). 넘으면 요청을 끊고 '시간 초과'")]
    [SerializeField] private float uploadTimeoutSeconds = 60f;

    [Header("ARCore Geospatial")]
    [SerializeField] private AREarthManager earthManager; // AREarthManager 컴포넌트 참조
    [SerializeField] private bool useGeospatialAPI = true; // Inspector에서 ON/OFF 가능

    [Header("Photo Dialogs")]
    [SerializeField] private PhotoSourceDialog photoSourceDialog; // 사진 선택 다이얼로그
    [SerializeField] private ContinueCaptureDialog continueCaptureDialog; // 연속 촬영 다이얼로그

    [Header("AR Preview")]
    [SerializeField] private ARPreviewController arPreviewController; // AR 미리보기 컨트롤러 (cubePrefab은 ARPreviewController에서 직접 연결)

    [Header("사진 불러오는 동안")]
    [SerializeField] private R0926PhotoLoading photoLoading; // 대표·추가 사진 칸에 빈 칸+원호 (Redesign0926Apply3 가 만들어 연결)

    [Header("추가 사진 칸 (10-26) — Redesign0926Apply3 이 만들어 연결")]
    [SerializeField] private Button subPhotoRemoveTemplate; // 칸마다 복제해 넣는 x (꺼 둔 본)
    [SerializeField] private R0926PhotoReorder subReorder;  // 사진을 꾹 눌러 끌면 보이는 순서가 바뀐다
    [SerializeField] private Button mainPhotoRemove;        // 대표 사진 오른쪽 위 x — '초기화' 를 없앤 대신 (10-27)

    [Header("자르기 · 올리는 중")]
    [SerializeField] private R0926PhotoCrop photoCrop; // 대표 사진 자르기 화면 (Redesign0926ApplyCrop 이 만들어 연결)
    [SerializeField] private R0926Busy busy;           // 올리는 동안 화면 가운데 카드 — 원호 + '업로드 중… N%' + 막대

    /// <summary>플레이 시험 — 올리기를 내 PC 시험 서버로 (운영에 시험 장소를 올리지 않게 · 올린 뒤 알림도 보내지 않는다)</summary>
    public static string EditorBase;
    private string serverUrl => string.IsNullOrEmpty(EditorBase) ? ApiConfig.UPLOAD : EditorBase + "/upload";
    private string modelServerUrl => string.IsNullOrEmpty(EditorBase) ? ApiConfig.CREATE_LOCATION_WITH_MODEL : EditorBase + "/create-location-with-model";

    private Texture2D mainPhoto;
    private bool mainPhotoAlpha;   // 대표 사진 바깥이 투명하다 (투명한 PNG · AI 작업 '투명하게' · 3D 캐릭터 정지 사진) — PNG 로 올린다
    private byte[] aiGlb;          // AI 작업 '3D 캐릭터' — 있으면 3D 모델 길(/create-location-with-model)로 올린다
    private Sprite mainSprite;   // 이 코드가 만든 대표 사진 스프라이트 — 장면에 놓인 기본 그림은 지우면 안 된다
    private List<Texture2D> subPhotos = new List<Texture2D>();
    private List<Image> subPhotoDisplays = new List<Image>();
    private string userName;
    private string instagramID;
    private bool showInstagram;
    // 위치는 double 그대로 — float(Vector3) 일 땐 유효숫자 7자리라 경도가 소수 4자리(약 9m)로 잘려 저장됐다 (10-26)
    private double gpsLat, gpsLon, gpsAlt;
    private bool HasGps => !(gpsLat == 0 && gpsLon == 0);

    // 카테고리 순환 (none → shop → food → cafe → park → toilet → sport → landmark → etc → none)
    // 11-19 대표님 L4 「'기타' 삭제 · 숙소 추가 — 숙소 = 지금 공원 자리 · 공원 = 지금 화장실 자리 · 화장실 = 지금 기타 자리」
    // 칩 두 줄: 샵 음식점 카페 숙소 / 공원 스포츠 랜드마크 화장실 — Redesign0926Apply3 의 values 와 순서가 같아야 칩이 맞는 분류를 누른다
    private static readonly string[] categoryValues = { "", "shop", "food", "cafe", "stay", "park", "sport", "landmark", "toilet" };
    private int currentCategoryIndex = 0;
    private string selectedCategory = "";
    private string locationText;
    private const int MAX_SUB_PHOTOS = 10;
    private bool isProcessing = false;
    // 고르기 창의 답을 기다리는 표 — 답을 잃으면(창이 못 뜸·앱 전환) 칸을 다시 눌러 푼다 (10-21)
    private readonly R0926PickerWait pick = new R0926PickerWait();
    private Coroutine locationRoutine;
    // 중복 방지 키 — 같은 내용을 다시 보내면(실패·시간 초과 뒤) 같은 값, 내용이 바뀌거나 성공·초기화 뒤엔 새 값
    private readonly UploadKey uploadKey = new UploadKey();

    // 스와이프 패널 상태 저장용
    private SwipePanelController swipePanelController;
    private int savedCurrentPanel = -1;

    // 연속 촬영 모드용
    private List<string> continuousCapturedPaths = new List<string>();

    public void ShowUploadPage()
    {
        if (uploadPage != null) uploadPage.SetActive(true);
        if (locationInput != null) locationInput.text = GetLocalizedText("loading_location");
        StartLocation();

        var modelManager = FindFirstObjectByType<ModelUploadManager>();
        if (modelManager != null)
        {
            modelManager.ShowUploadPage();
        }

        // 캐시 무효화 후 항상 새로 찾기
        swipePanelController = FindFirstObjectByType<SwipePanelController>();
        if (swipePanelController != null)
        {
            swipePanelController.ResetToFirstPanel();
        }
    }

    private void Awake()
    {
        int count = FindObjectsByType<CubeUploadManager>(FindObjectsSortMode.None).Length;

        if (count > 1)
        {
            Destroy(gameObject);
            return;
        }
        else
        {
            DontDestroyOnLoad(gameObject);
        }
    }

    void Start()
    {
        InitializeComponents();

#if !UNITY_EDITOR
        StartLocation();
#endif
    }


    private void AutoConnectFields()
    {
        if (categoryToggle == null && petFriendlyToggle != null)
        {
            // CategoryToggle은 PetFriendlyToggle과 같은 부모 패널에 있음
            Transform panel = petFriendlyToggle.transform.parent;
            if (panel != null)
            {
                Transform ct = panel.Find("CategoryToggle");
                if (ct != null) categoryToggle = ct.GetComponent<Toggle>();
            }
        }
        if (categoryToggleLabel == null && categoryToggle != null)
        {
            categoryToggleLabel = categoryToggle.GetComponentInChildren<Text>(true);
        }
        if (photoLoading == null && mainPhotoButton != null)
        {
            photoLoading = mainPhotoButton.transform.parent.GetComponent<R0926PhotoLoading>();
        }
        if (photoCrop == null) photoCrop = FindAnyObjectByType<R0926PhotoCrop>(FindObjectsInactive.Include);
        if (busy == null) busy = FindAnyObjectByType<R0926Busy>(FindObjectsInactive.Include);
    }

    private void InitializeComponents()
    {
        AutoConnectFields();

        // AREarthManager 자동 연결 (Inspector 미연결 시)
        if (earthManager == null)
        {
            earthManager = FindFirstObjectByType<AREarthManager>();
        }

        if (instagramToggle != null)
        {
            instagramToggle.onValueChanged.AddListener(OnInstagramToggleChanged);
            // 초기 상태: 토글 Off, 입력 필드 숨김
            instagramToggle.isOn = false;
            if (instagramIDInput != null)
            {
                instagramIDInput.gameObject.SetActive(false);
            }
        }
        if (mainPhotoButton != null) mainPhotoButton.onClick.AddListener(() => StartCoroutine(SelectAndCropMainPhoto()));
        if (subPhotosButton != null) subPhotosButton.onClick.AddListener(() => StartCoroutine(SelectSubPhotos()));
        if (mainPhotoRemove != null) mainPhotoRemove.onClick.AddListener(RemoveMain);
        if (submitButton != null) submitButton.onClick.AddListener(() => StartCoroutine(ValidateAndSubmit()));

        // 카테고리 토글 초기화
        if (categoryToggle != null)
        {
            categoryToggle.isOn = false;
            categoryToggle.onValueChanged.AddListener(OnCategoryToggleChanged);
            UpdateCategoryToggleUI();
        }

        if (locationInput != null)
        {
            locationInput.interactable = true;
            locationInput.image.color = Color.white;
        }

        SetUIActive(warningObj, false);
        SetUIActive(loadingPanel, false);

        InitializeObjectPool();

        if (uploadPage == null) Debug.LogError("UploadPage가 할당되지 않았습니다! Inspector에서 설정해주세요.");
        if (disableObject == null) Debug.LogError("DisableObject가 할당되지 않았습니다! Inspector에서 설정해주세요.");
    }

    #region HEIC Processing Methods

    /// <summary>
    /// 메인 사진 선택 및 처리 (2단계 HEIC 처리 포함)
    /// 카메라 촬영 또는 갤러리 선택 다이얼로그 표시
    /// </summary>
    private IEnumerator SelectAndCropMainPhoto()
    {
        if (!PickerFree()) yield break;

        // PhotoSourceDialog 표시
        if (photoSourceDialog != null)
        {
            photoSourceDialog.Show(
                LocalizationManager.Instance?.GetText("select_main_photo") ?? "Select Photo",
                onCamera: () => StartCoroutine(CaptureMainPhotoFromCamera()),
                onGallery: () => StartCoroutine(SelectMainPhotoFromGallery()),
                onCharacter: PickCharacter
            );
        }
        else
        {
            // Fallback: 다이얼로그 없으면 갤러리만 사용
            yield return StartCoroutine(SelectMainPhotoFromGallery());
        }

        yield break;
    }

    // 12-10 대표님 「'장소추가' 에서도 '사진 촬영 / 갤러리' 만 있는데 여기서 '3D캐릭터 추가' 버튼도 하나 만들어서 그냥 이렇게 우리가 미리 만들어둔 캐릭터를 추가할 수도 있도록」
    // 3D 모음에서 고른다 → 대표 사진 = 캐릭터 정지 사진 → 미리보기에 그 캐릭터가 선다(R0926AiWorkPanel.Arm) → 추가하기 = 3D 모델 길 (AI 작업 04 와 같다)
    private void PickCharacter()
    {
        if (isProcessing) return;
        R0926CharPickPage.Open((item, glb) => StartCoroutine(UseCharacter(item, glb)));   // 못 열면 그쪽이 알린다
    }

    private IEnumerator UseCharacter(R0926CharLibrary.Item item, byte[] glb)
    {
        if (isProcessing || glb == null) yield break;
        isProcessing = true;
        MainLoading(true);
        byte[] png = null;
        yield return R0926ModelSnapshot.Capture(glb, 512, b => png = b);
        MainLoading(false);
        isProcessing = false;
        Texture2D still = StillTexture(png), copy = StillTexture(png);
        if (still == null || copy == null)
        {
            if (still != null) Destroy(still);
            if (copy != null) Destroy(copy);
            ShowWarning("캐릭터를 세우지 못했어요 — 다시 골라 주세요");
            yield break;
        }
        if (mainPhoto != null) Destroy(mainPhoto);
        mainPhoto = still;
        ClearAi();
        mainPhotoAlpha = true;
        SetMainSprite(mainPhoto);
        SetMainPhotoUIState(true);
        var result = new R0926AiWork.Result { Tex = copy, Alpha = true, Glb = glb, Label = item.Label, Style = R0926AiWork.Style.Character };
        if (arPreviewController != null)
        {
            R0926AiWorkPanel.Arm(result);
            StartARPreview(mainPhoto);
        }
        else
        {
            Destroy(copy);
            aiGlb = glb;   // 미리보기가 없으면 바로 3D 모델 길로
        }
    }

    private static Texture2D StillTexture(byte[] png)
    {
        if (png == null || png.Length == 0) return null;
        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false) { name = "CharacterStill", wrapMode = TextureWrapMode.Clamp };
        if (tex.LoadImage(png)) return tex;
        Destroy(tex);
        return null;
    }

    /// <summary>
    /// 카메라로 메인 사진 촬영
    /// </summary>
    private IEnumerator CaptureMainPhotoFromCamera()
    {
        if (isProcessing) yield break;
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.Camera)) { ShowWarning(R0926PickerWait.BusyText); yield break; }
        isProcessing = true;

        MainLoading(true);
        bool isLoading = true;
        string capturedPath = null;
        bool permissionDenied = false;

        // NativeCamera로 사진 촬영 (내부적으로 권한 처리)
        int t = pick.Begin(R0926PickerWait.Source.Camera);
        NativeCamera.TakePicture((path) =>
        {
            if (!pick.End(t)) return;   // 버린 표에 늦게 온 답
            if (string.IsNullOrEmpty(path))
            {
                // 권한 거부 또는 취소
                permissionDenied = true;
            }
            capturedPath = path;
            isLoading = false;
        }, maxSize: 2048);

        yield return new WaitUntil(() => !isLoading || !pick.Holds(t));
        if (isLoading) yield break;   // 표를 버렸다 — 정리는 버린 쪽(PickerFree)이 했다

        if (permissionDenied)
        {
            // 찍지 않고 닫아도 경로가 비어 온다 — 권한이 없을 때만 알린다 (예전엔 닫기만 해도 '권한이 필요합니다')
            if (!NativeCamera.CheckPermission(true)) ShowWarning(R0926LocalizedText.Say("카메라 권한이 필요합니다.", "Camera permission is required.", "カメラの許可が必要です。", "需要相机权限。", "Se necesita permiso de cámara."));
            MainLoading(false);
            isProcessing = false;
            yield break;
        }

        if (!string.IsNullOrEmpty(capturedPath))
        {
            yield return StartCoroutine(ProcessMainPhotoWithFallback(capturedPath, () => { }));
        }
        else
        {
            ShowWarning(LocalizationManager.Instance.GetText("photo_selection_failed"));
            SetMainPhotoUIState(mainPhoto != null);
        }

        MainLoading(false);
        isProcessing = false;
    }

    /// <summary>
    /// 갤러리에서 메인 사진 선택
    /// </summary>
    private IEnumerator SelectMainPhotoFromGallery()
    {
        if (isProcessing) yield break;
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.Gallery)) { ShowWarning(R0926PickerWait.BusyText); yield break; }
        isProcessing = true;

        MainLoading(true);
        bool isLoading = true;
        bool answered = false;
        int t = pick.Begin(R0926PickerWait.Source.Gallery);

        try
        {
            NativeGallery.GetImageFromGallery((path) =>
            {
                if (!pick.End(t)) return;   // 버린 표에 늦게 온 답
                answered = true;
                if (!string.IsNullOrEmpty(path))
                {
                    StartCoroutine(ProcessMainPhotoWithFallback(path, () => { isLoading = false; }));
                }
                else
                {
                    // 고르지 않고 닫았다 — 실패 안내 없이, 이미 넣어 둔 사진은 그대로 (예전엔 '선택 실패'가 뜨고 있던 사진 칸까지 비었다)
                    SetMainPhotoUIState(mainPhoto != null);
                    isLoading = false;
                }
            }, LocalizationManager.Instance.GetText("select_main_photo"), "image/*");
        }
        catch (System.Exception)
        {
            pick.End(t);
            answered = true;
            ShowWarning(LocalizationManager.Instance.GetText("photo_selection_failed"));
            SetMainPhotoUIState(mainPhoto != null);
            isLoading = false;
        }

        yield return new WaitUntil(() => answered || !pick.Holds(t));
        if (!answered) yield break;   // 표를 버렸다 — 정리는 버린 쪽(PickerFree)이 했다
        yield return new WaitUntil(() => !isLoading);
        MainLoading(false);
        isProcessing = false;
    }

    /// <summary>
    /// 2단계 이미지 처리: 1차 네이티브 시도 → 2차 수동 변환
    /// </summary>
    private IEnumerator ProcessMainPhotoWithFallback(string imagePath, System.Action onComplete)
    {
        Texture2D loadedTexture = null;
        bool processingComplete = false;
        bool step1Success = false;

        MainLoading(true);
        yield return null;   // 사진 칸의 빈 칸이 먼저 그려지게 — 사진 읽기(LoadImageAtPath)는 그동안 화면을 멈춘다

        // 1단계: NativeGallery의 LoadImageAtPath 시도 (가장 빠름)
        try
        {
            loadedTexture = NativeGallery.LoadImageAtPath(imagePath, 
                maxSize: 2048, 
                markTextureNonReadable: false, 
                generateMipmaps: false);

            if (loadedTexture != null)
            {
                step1Success = true;
            }
        }
        catch (System.Exception)
        {
            // 1단계 실패 시 2단계 수동 변환 시도
        }

        if (step1Success)
        {
            ProcessCropAndDisplay(loadedTexture, () => {
                processingComplete = true;
                onComplete?.Invoke();
            });
            
            yield return new WaitUntil(() => processingComplete);
            yield break;
        }

        // 2단계: 수동 HEIC 변환 (안전장치)
        yield return StartCoroutine(LoadImageWithConversion(imagePath, (texture) =>
        {
            if (texture != null)
            {
                ProcessCropAndDisplay(texture, () => {
                    processingComplete = true;
                    onComplete?.Invoke();
                });
            }
            else
            {
                ShowWarning(LocalizationManager.Instance.GetText("photo_selection_failed"));
                SetMainPhotoUIState(false);
                processingComplete = true;
                onComplete?.Invoke();
            }
        }));

        yield return new WaitUntil(() => processingComplete);
    }

    /// <summary>
    /// 대표 사진 자르기 → 사진 칸에 넣고 AR 미리보기. 자르는 동안 UploadPage 는 숨긴다
    /// (10-20 자르기 화면을 R0926PhotoCrop 으로 — 예전 ImageCropper 는 작은 네모를 모서리로 줄이는 방식이라 쓰기 불편했다)
    /// </summary>
    private void ProcessCropAndDisplay(Texture2D texture, System.Action onComplete)
    {
        if (texture == null)
        {
            onComplete?.Invoke();
            return;
        }

        if (photoCrop == null)
        {
            Debug.LogError("[CubeUploadManager] PhotoCrop 이 연결되지 않았습니다");
            Destroy(texture);
            ShowWarning(LocalizationManager.Instance.GetText("main_photo_crop_failed"));
            SetMainPhotoUIState(mainPhoto != null);
            onComplete?.Invoke();
            return;
        }

        // 크롭 시작 전에 현재 패널 상태 저장
        SaveCurrentPanelState();

        photoCrop.Open(texture, cropped =>
        {
            bool arPreviewStarted = false;
            try
            {
                if (cropped != null)
                {
                    if (mainPhoto != null) Destroy(mainPhoto);
                    mainPhoto = cropped;
                    ClearAi();
                    mainPhotoAlpha = R0926PhotoAlpha.Has(cropped);   // 투명한 PNG(로고 등)는 PNG 로 올린다 (11-24 — 예전엔 JPG 로 투명한 곳이 검게)
                    SetMainSprite(mainPhoto);
                    SetMainPhotoUIState(true);

                    // AR Preview 모드 시작 (메인 사진 크롭 직후)
                    if (arPreviewController != null)
                    {
                        StartARPreview(cropped);
                        arPreviewStarted = true;
                    }
                }
                else
                {
                    ShowWarning(LocalizationManager.Instance.GetText("main_photo_crop_failed"));
                    SetMainPhotoUIState(mainPhoto != null);
                }
            }
            finally
            {
                Destroy(texture);   // 원본 — 자른 것만 남긴다
                if (!arPreviewStarted) ShowUploadPageAgain();
                onComplete?.Invoke();
            }
        }, () =>
        {
            // 취소 — 고른 사진은 버리고 넣어 둔 대표 사진은 그대로 (예전엔 취소해도 '자르기 실패'가 떴다)
            Destroy(texture);
            SetMainPhotoUIState(mainPhoto != null);
            ShowUploadPageAgain();
            onComplete?.Invoke();
        });

        StartCoroutine(HideUploadPageDelayed());
    }

    private void ShowUploadPageAgain()
    {
        if (uploadPage != null) uploadPage.SetActive(true);
        RestoreCurrentPanelState();
    }

    /// <summary>
    /// AR Preview 모드 시작 (메인 사진 크롭 직후)
    /// "이곳에 오브젝트를 추가하시겠습니까?" 메시지와 함께 AR Preview 표시
    /// </summary>
    private void StartARPreview(Texture2D mainPhotoTexture)
    {
        if (arPreviewController == null)
        {
            return;
        }

        // UploadPage 비활성화
        if (uploadPage != null)
            uploadPage.SetActive(false);

        // AR Preview 시작 (확인/취소 콜백 포함)
        arPreviewController.StartPreview(
            mainPhotoTexture,
            onConfirmCallback: () =>
            {
                // 확인 버튼 클릭 → UploadPage 복귀하여 서브 사진 추가 진행 (AI 작업으로 손봤으면 그 결과가 대표 사진)
                TakeAiResult();
                if (uploadPage != null)
                    uploadPage.SetActive(true);
            },
            onCancelCallback: () =>
            {
                // 취소 버튼 클릭 → 메인 사진 초기화 후 UploadPage 복귀
                R0926AiWorkPanel.Discard();
                ClearAi();
                if (mainPhoto != null)
                {
                    Destroy(mainPhoto);
                    mainPhoto = null;
                }
                SetMainSprite(null);
                SetMainPhotoUIState(false);

                if (uploadPage != null)
                    uploadPage.SetActive(true);
            }
        );
    }

    /// <summary>
    /// 서브 사진 선택 및 처리
    /// 카메라 연속 촬영 또는 갤러리 다중 선택 다이얼로그 표시
    /// </summary>
    private IEnumerator SelectSubPhotos()
    {
        if (!PickerFree()) yield break;
        // 11-17 B7 — 10장이 다 찼으면 촬영/갤러리 창을 열지 않고 바로 알린다 (11-16 대표님 「10장이 초과되는 사진은 안내와 함께 선택이 되지 않도록」)
        if (subPhotos.Count >= MAX_SUB_PHOTOS) { ShowWarning(MaxSubText); yield break; }

        // PhotoSourceDialog 표시
        if (photoSourceDialog != null)
        {
            photoSourceDialog.Show(
                LocalizationManager.Instance.GetText("select_sub_photos"),
                onCamera: () => StartCoroutine(StartContinuousCaptureMode()),
                onGallery: () => StartCoroutine(SelectSubPhotosFromGallery())
            );
        }
        else
        {
            // Fallback: 다이얼로그 없으면 갤러리만 사용
            yield return StartCoroutine(SelectSubPhotosFromGallery());
        }

        yield break;
    }

    /// <summary>
    /// 연속 촬영 모드 시작 (Sub 사진들을 여러 장 연속 촬영)
    /// </summary>
    private IEnumerator StartContinuousCaptureMode()
    {
        continuousCapturedPaths.Clear();

        yield return StartCoroutine(CaptureNextSubPhoto());
    }

    /// <summary>
    /// 다음 Sub 사진 촬영 (연속 촬영 모드)
    /// 촬영 즉시 리스트에 반영하고 그리드 업데이트
    /// </summary>
    private IEnumerator CaptureNextSubPhoto()
    {
        int remainingSlots = MAX_SUB_PHOTOS - subPhotos.Count;

        if (remainingSlots <= 0)
        {
            // 최대 개수 도달 → 촬영 종료
            ShowWarning(MaxSubText);
            yield break;
        }
        if (isProcessing) yield break;
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.Camera)) { ShowWarning(R0926PickerWait.BusyText); yield break; }

        bool captureDone = false;
        string capturedPath = null;
        bool permissionDenied = false;

        isProcessing = true;   // 찍고 불러오는 동안 — '계속 촬영?' 을 띄우기 전에 푼다
        SubLoading(1);   // 카메라를 닫고 돌아오면 그 자리에 빈 칸이 돌고 있게
        // NativeCamera로 사진 촬영 (내부적으로 권한 처리)
        int t = pick.Begin(R0926PickerWait.Source.Camera);
        NativeCamera.TakePicture((path) =>
        {
            if (!pick.End(t)) return;   // 버린 표에 늦게 온 답
            if (string.IsNullOrEmpty(path))
            {
                // 권한 거부 또는 취소
                permissionDenied = true;
            }
            capturedPath = path;
            captureDone = true;
        }, maxSize: 2048);

        // 촬영 완료 대기
        yield return new WaitUntil(() => captureDone || !pick.Holds(t));
        if (!captureDone) yield break;   // 표를 버렸다 — 정리는 버린 쪽(PickerFree)이 했다

        if (permissionDenied)
        {
            SubLoading(0);
            isProcessing = false;
            // 찍지 않고 닫아도 경로가 비어 온다 — 권한이 없을 때만 알린다
            if (!NativeCamera.CheckPermission(true)) ShowWarning(R0926LocalizedText.Say("카메라 권한이 필요합니다.", "Camera permission is required.", "カメラの許可が必要です。", "需要相机权限。", "Se necesita permiso de cámara."));
            else if (subPhotos.Count > 0) ShowWarning(SubPhotosTakenText());
            yield break;
        }

        if (!string.IsNullOrEmpty(capturedPath))
        {
            yield return null;   // 빈 칸이 먼저 그려지게 — 사진 읽기는 그동안 화면을 멈춘다
            // 촬영 성공 → 즉시 로드하여 리스트에 추가
            Texture2D texture = null;
            try
            {
                texture = NativeGallery.LoadImageAtPath(capturedPath,
                    maxSize: 1024,
                    markTextureNonReadable: false,
                    generateMipmaps: false);
            }
            catch (System.Exception) { }   // 파일이 없으면 던진다 — 아래 2단계로 (처리 중 표시가 남지 않게)

            if (texture != null)
            {
                subPhotos.Add(texture);
                UpdateSubPhotoGrid();
            }
            else
            {
                // 1단계 실패 시 2단계 수동 변환 시도
                bool conversionComplete = false;
                Texture2D convertedTexture = null;

                yield return StartCoroutine(LoadImageWithConversion(capturedPath, (result) =>
                {
                    convertedTexture = result;
                    conversionComplete = true;
                }));

                yield return new WaitUntil(() => conversionComplete);

                if (convertedTexture != null)
                {
                    subPhotos.Add(convertedTexture);
                    UpdateSubPhotoGrid();
                }
            }
            SubLoading(0);
            isProcessing = false;

            // "계속 촬영하시겠습니까?" 다이얼로그 표시
            int currentCount = subPhotos.Count;
            string message = R0926LocalizedText.Say($"현재 {currentCount}/{MAX_SUB_PHOTOS}장\n계속 촬영하시겠습니까?", $"{currentCount}/{MAX_SUB_PHOTOS} photos\nKeep taking photos?",
                $"現在 {currentCount}/{MAX_SUB_PHOTOS}枚\n撮影を続けますか？", $"当前 {currentCount}/{MAX_SUB_PHOTOS} 张\n继续拍摄吗？", $"{currentCount}/{MAX_SUB_PHOTOS} fotos\n¿Seguir tomando fotos?");

            if (continueCaptureDialog != null)
            {
                continueCaptureDialog.Show(
                    message,
                    onYes: () => StartCoroutine(CaptureNextSubPhoto()), // 다시 촬영
                    onNo: () => {
                        ShowWarning(SubPhotosTakenText());
                    }
                );
            }
            else
            {
                // Fallback: 다이얼로그 없으면 자동 종료
            }
        }
        else
        {
            // 촬영 취소
            SubLoading(0);
            isProcessing = false;
            if (subPhotos.Count > 0)
                ShowWarning(SubPhotosTakenText());
        }
    }

    // 추가 사진 10장 — 촬영 · 갤러리 · + 칸 모두 같은 말로 (11-17 B7 · 장소 수정 · 3D 모델 올리기도 이 말)
    internal static string MaxSubText => R0926LocalizedText.Say($"최대 {MAX_SUB_PHOTOS}장까지만 추가할 수 있습니다.", $"You can add up to {MAX_SUB_PHOTOS} photos.", $"最大{MAX_SUB_PHOTOS}枚まで追加できます。", $"最多可添加 {MAX_SUB_PHOTOS} 张照片。", $"Puedes añadir hasta {MAX_SUB_PHOTOS} fotos.");

    private string SubPhotosTakenText()
    {
        int total = subPhotos.Count;
        return R0926LocalizedText.Say($"Sub 사진 촬영 완료! (총 {total}/{MAX_SUB_PHOTOS}장)", $"Photos taken! ({total}/{MAX_SUB_PHOTOS})",
            $"写真を撮影しました！（{total}/{MAX_SUB_PHOTOS}枚）", $"拍摄完成！（共 {total}/{MAX_SUB_PHOTOS} 张）", $"¡Fotos tomadas! ({total}/{MAX_SUB_PHOTOS})");
    }

    /// <summary>
    /// 연속 촬영한 모든 사진을 Sub Photos에 추가
    /// </summary>
    private IEnumerator LoadContinuousCapturedPhotos()
    {
        if (continuousCapturedPaths.Count == 0)
        {
            yield break;
        }

        isProcessing = true;
        int n = continuousCapturedPaths.Count;
        ShowSpinner(R0926LocalizedText.Say($"사진 {n}장 로딩 중...", $"Loading {n} photos...", $"写真{n}枚を読み込み中...", $"正在加载 {n} 张照片...", $"Cargando {n} fotos..."));

        // 연속 촬영한 모든 사진을 Sub Photos에 추가
        yield return StartCoroutine(LoadMultipleImagesWithFallback(continuousCapturedPaths.ToArray(), () => { }));

        HideSpinner();
        int total = subPhotos.Count;
        ShowWarning(R0926LocalizedText.Say($"Sub 사진 {n}장 추가 완료! (총 {total}/{MAX_SUB_PHOTOS}장)", $"Added {n} photos ({total}/{MAX_SUB_PHOTOS})",
            $"写真を{n}枚追加しました（{total}/{MAX_SUB_PHOTOS}枚）", $"已添加 {n} 张照片（共 {total}/{MAX_SUB_PHOTOS} 张）", $"{n} fotos añadidas ({total}/{MAX_SUB_PHOTOS})"));

        continuousCapturedPaths.Clear();
        isProcessing = false;
    }

    /// <summary>
    /// 갤러리에서 Sub 사진들 선택 (여러 장 동시 선택)
    /// </summary>
    private IEnumerator SelectSubPhotosFromGallery()
    {
        if (isProcessing) yield break;
        int room = MAX_SUB_PHOTOS - subPhotos.Count;
        if (room <= 0) { ShowWarning(MaxSubText); yield break; }
        if (!R0926PickerWait.PluginFree(R0926PickerWait.Source.Gallery)) { ShowWarning(R0926PickerWait.BusyText); yield break; }
        isProcessing = true;

        SubLoading(1);   // 고르는 동안 한 칸 — 몇 장인지는 고른 뒤에 안다
        bool isLoading = true;
        bool answered = false;
        int t = pick.Begin(R0926PickerWait.Source.Gallery);

        try
        {
            NativeGallery.MediaPickMultipleCallback picked = (paths) =>
            {
                if (!pick.End(t)) return;   // 버린 표에 늦게 온 답
                answered = true;
                if (paths != null && paths.Length > 0)
                {
                    // 남은 칸보다 많이 골라도 들어가는 만큼은 넣는다 — 넘친 장수는 LoadMultipleImagesWithFallback 가 알린다
                    // (예전엔 한 장만 넘쳐도 하나도 안 넣고 처음부터 다시 고르게 했다)
                    StartCoroutine(LoadMultipleImagesWithFallback(paths, () => { isLoading = false; }));
                }
                else
                {
                    // 고르지 않고 닫았다 — 실패 안내는 띄우지 않는다
                    isLoading = false;
                }
            };
            string title = LocalizationManager.Instance.GetText("select_sub_photos");
            // 11-17 B7 — 아이폰 고르기 창은 남은 칸까지만 고르게 한다(한 칸 남으면 한 장 고르기 창). 안드로이드 창은 장수 제한을 받지 않는다 — 넘친 건 LoadMultipleImagesWithFallback 가 빼고 알린다
            // (에디터의 한 장 고르기는 파일 창(모달)을 띄워 플레이 시험이 멈춘다 — 에디터는 예전대로)
            if (room == 1 && !Application.isEditor)
                NativeGallery.GetImageFromGallery(p => picked(string.IsNullOrEmpty(p) ? null : new[] { p }), title, "image/*");
            else
                NativeGallery.GetImagesFromGallery(picked, title, "image/*", room);
        }
        catch (System.Exception)
        {
            pick.End(t);
            answered = true;
            ShowWarning(LocalizationManager.Instance.GetText("photo_selection_failed"));
            isLoading = false;
        }

        yield return new WaitUntil(() => answered || !pick.Holds(t));
        if (!answered) yield break;   // 표를 버렸다 — 정리는 버린 쪽(PickerFree)이 했다
        yield return new WaitUntil(() => !isLoading);
        SubLoading(0);
        UpdateSubPhotoGrid();
        isProcessing = false;
    }

    /// <summary>
    /// 다중 이미지 로드 (2단계 처리)
    /// </summary>
    private IEnumerator LoadMultipleImagesWithFallback(string[] paths, System.Action onComplete)
    {
        // iOS PHPickerViewController는 비동기 처리로 선택 순서가 보장되지 않음
        // 임시 파일명에 포함된 인덱스 번호로 정렬하여 선택 순서 복원
        SortPathsByFileIndex(paths);

        // 들어갈 장수만큼 빈 칸을 먼저 깔고 한 프레임 — 사진 읽기(LoadImageAtPath)는 그동안 화면을 멈춘다
        bool capped = paths.Length >= MAX_SUB_PHOTOS - subPhotos.Count;   // 남은 칸을 다 채우거나 넘치게 골랐다
        int left = Mathf.Min(paths.Length, MAX_SUB_PHOTOS - subPhotos.Count);
        SubLoading(left);
        yield return null;

        foreach (string path in paths)
        {
            if (subPhotos.Count >= MAX_SUB_PHOTOS)
            {
                ShowWarning(MaxSubText);
                break;
            }

            // 1단계: NativeGallery.LoadImageAtPath 시도
            Texture2D texture = NativeGallery.LoadImageAtPath(path, 
                maxSize: 1024,  // 서브사진은 더 작게
                markTextureNonReadable: false,
                generateMipmaps: false);
            
            if (texture != null)
            {
                subPhotos.Add(texture);
            }
            else
            {
                // 2단계: 수동 변환 시도
                bool conversionComplete = false;
                Texture2D convertedTexture = null;

                yield return StartCoroutine(LoadImageWithConversion(path, (result) =>
                {
                    convertedTexture = result;
                    conversionComplete = true;
                }));

                yield return new WaitUntil(() => conversionComplete);

                if (convertedTexture != null)
                {
                    subPhotos.Add(convertedTexture);
                }
                else
                {
                    string file = Path.GetFileName(path);
                    ShowWarning(R0926LocalizedText.Say($"이미지 로드 실패: {file}", $"Couldn't load image: {file}", $"画像を読み込めませんでした: {file}", $"图片加载失败：{file}", $"No se pudo cargar la imagen: {file}"));
                }
            }

            // 한 장 들어올 때마다 빈 칸 하나가 사진으로 바뀐다
            SubLoading(--left);
            UpdateSubPhotoGrid();
            yield return null; // 한 프레임 대기
        }

        SubLoading(0);
        UpdateSubPhotoGrid();
        // 11-17 B7 — 10장이 다 찼다: 아이폰은 고르기 창이 거기서 막았고 안드로이드는 넘친 걸 뺐다 — 왜 더 못 넣는지 알린다 (연속 촬영은 끝에 '추가 완료 (10/10)' 이 덮는다)
        if (capped && subPhotos.Count >= MAX_SUB_PHOTOS) ShowWarning(MaxSubText);
        onComplete?.Invoke();
    }

    /// <summary>
    /// iOS PHPickerViewController 비동기 반환 경로를 선택 순서대로 정렬
    /// 임시 파일명 패턴: {basePath}{index}.{ext} (예: /tmp/ngallery1.jpg, /tmp/ngallery2.png)
    /// </summary>
    private void SortPathsByFileIndex(string[] paths)
    {
        if (paths == null || paths.Length <= 1) return;
        if (Application.platform != RuntimePlatform.IPhonePlayer) return;

        System.Array.Sort(paths, (a, b) =>
        {
            int indexA = ExtractFileIndex(a);
            int indexB = ExtractFileIndex(b);
            return indexA.CompareTo(indexB);
        });
    }

    private int ExtractFileIndex(string path)
    {
        if (string.IsNullOrEmpty(path)) return int.MaxValue;
        string fileName = Path.GetFileNameWithoutExtension(path);
        // 파일명 끝의 숫자 추출 (예: "ngallery3" → 3)
        var match = Regex.Match(fileName, @"(\d+)$");
        return match.Success ? int.Parse(match.Groups[1].Value) : int.MaxValue;
    }

    /// <summary>
    /// iOS에서 HEIC 변환이 필요한지 확인
    /// </summary>
    private bool NeedsHEICConversion(string filePath)
    {
        if (Application.platform != RuntimePlatform.IPhonePlayer) return false;
        
        string extension = Path.GetExtension(filePath).ToLower();
        return extension == ".heic" || extension == ".heif";
    }

    /// <summary>
    /// 수동 이미지 변환 (HEIC → JPG)
    /// </summary>
    private IEnumerator LoadImageWithConversion(string imagePath, System.Action<Texture2D> onComplete)
    {
        if (!NeedsHEICConversion(imagePath))
        {
            // HEIC가 아니면 일반 로드 시도
            yield return StartCoroutine(LoadImageDirect(imagePath, onComplete));
            yield break;
        }

        // iOS HEIC 변환 시작

#if UNITY_IOS && !UNITY_EDITOR
        // iOS에서 네이티브 변환 시도
        yield return StartCoroutine(ConvertHEICToJPG(imagePath, onComplete));
#else
        // 에디터나 다른 플랫폼에서는 직접 로드 시도
        yield return StartCoroutine(LoadImageDirect(imagePath, onComplete));
#endif
    }

    /// <summary>
    /// 직접 이미지 로드 (JPG, PNG 등)
    /// </summary>
    private IEnumerator LoadImageDirect(string imagePath, System.Action<Texture2D> onComplete)
    {
        Texture2D texture = null;

        try
        {
            byte[] imageBytes = File.ReadAllBytes(imagePath);
            texture = new Texture2D(2, 2, TextureFormat.RGB24, false);

            if (!texture.LoadImage(imageBytes))
            {
                if (texture != null) Destroy(texture);
                texture = null;
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[HEIC] 직접 로드 예외: {e.Message}");
            if (texture != null) Destroy(texture);
            texture = null;
        }
        
        onComplete?.Invoke(texture);
        yield return null;
    }

#if UNITY_IOS && !UNITY_EDITOR
    /// <summary>
    /// iOS 네이티브 HEIC → JPG 변환
    /// </summary>
    private IEnumerator ConvertHEICToJPG(string heicPath, System.Action<Texture2D> onComplete)
    {
        Texture2D result = null;
        
        try
        {
            // 원본 HEIC 파일 읽기
            byte[] heicBytes = File.ReadAllBytes(heicPath);
            Texture2D tempTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            
            // Unity로 직접 로드 시도 (실패할 가능성 높음)
            if (tempTexture.LoadImage(heicBytes))
            {
                result = tempTexture;
            }
            else
            {
                // 실패 시 JPG 변환
                Destroy(tempTexture);
                
                // 실제 변환은 NativeGallery 내부 로직에 의존
                // 여기서는 기본 변환 시도
                byte[] jpgBytes = ConvertToJPGBytes(heicBytes);
                
                if (jpgBytes != null && jpgBytes.Length > 0)
                {
                    string directory = Path.GetDirectoryName(heicPath);
                    string fileName = Path.GetFileNameWithoutExtension(heicPath);
                    string jpgPath = Path.Combine(directory, $"{fileName}_converted.jpg");
                    
                    File.WriteAllBytes(jpgPath, jpgBytes);
                    
                    Texture2D convertedTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
                    if (convertedTexture.LoadImage(jpgBytes))
                    {
                        result = convertedTexture;
                        
                        // 임시 파일 삭제
                        try { File.Delete(jpgPath); } catch { }
                    }
                    else
                    {
                        Destroy(convertedTexture);
                    }
                }
                
                // result remains null if conversion failed
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[HEIC] 변환 중 예외: {e.Message}");
            result = null;
        }
        
        onComplete?.Invoke(result);
        yield return null;
    }

    /// <summary>
    /// HEIC 바이트를 JPG 바이트로 변환 (iOS 네이티브 구현 필요)
    /// </summary>
    private byte[] ConvertToJPGBytes(byte[] heicBytes)
    {
        // 실제 구현에서는 iOS 네이티브 플러그인 호출 필요
        // 현재는 기본 Unity 변환 시도
        try
        {
            Texture2D tempTexture = new Texture2D(2, 2, TextureFormat.RGB24, false);
            if (tempTexture.LoadImage(heicBytes))
            {
                byte[] jpgBytes = tempTexture.EncodeToJPG(90);
                Destroy(tempTexture);
                return jpgBytes;
            }
            Destroy(tempTexture);
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[HEIC] 바이트 변환 실패: {e.Message}");
        }
        
        return null;
    }
#endif

    #endregion

    #region UI State Management

    // 칸을 눌렀을 때 — 처리 중이면 그대로 둔다. 단 고르기 창의 답이 끝내 안 온 것이면(창이 못 떴거나 앱 전환으로 잃음)
    // 기다림을 버리고 새로 연다. 예전엔 답 하나를 잃으면 앱을 다시 켤 때까지 사진 칸이 아무 반응이 없었다 (10-21)
    private bool PickerFree()
    {
        if (!isProcessing) return true;
        if (!pick.Waiting) return false;   // 사진을 읽거나 자르는 중
        if (!pick.TryAbandon())
        {
            ShowWarning(R0926PickerWait.BusyText);
            return false;
        }
        MainLoading(false);
        SubLoading(0);
        SetMainPhotoUIState(mainPhoto != null);
        isProcessing = false;
        return true;
    }

    private void SetMainPhotoUIState(bool hasPhoto)
    {
        if (mainPhotoDisplay != null) mainPhotoDisplay.gameObject.SetActive(hasPhoto);
    }

    private void SetUIActive(GameObject uiElement, bool active)
    {
        if (uiElement != null) uiElement.SetActive(active);
    }

    private void SetUIText(Text uiText, string text)
    {
        if (uiText != null) uiText.text = text;
    }

    public void ShowWarning(string message)
    {
        Text warningText = warningObj?.GetComponentInChildren<Text>();
        if (warningText != null)
        {
            warningText.text = message;
        }
        SetUIActive(warningObj, true);
        CancelInvoke("HideWarning");
        Invoke("HideWarning", 2f);
    }

    private void HideWarning()
    {
        SetUIActive(warningObj, false);
    }

    private void ShowSpinner(string message)
    {
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(true);
        }
        
        if (loadingText != null)
        {
            loadingText.text = message;
        }
        
        if (loadingSpinner != null)
        {
            StartCoroutine(SpinnerAnimation());
        }
    }
    
    private void HideSpinner()
    {
        if (loadingPanel != null)
        {
            loadingPanel.SetActive(false);
        }
        
        // 스피너 애니메이션 코루틴 안전하게 정지
        try
        {
            StopCoroutine(SpinnerAnimation());
        }
        catch (System.Exception)
        {
            // 코루틴이 이미 정지된 경우 무시
        }
    }
    
    private IEnumerator SpinnerAnimation()
    {
        while (loadingPanel && loadingPanel.activeInHierarchy && loadingSpinner)
        {
            loadingSpinner.transform.Rotate(0, 0, -90 * Time.deltaTime);
            yield return null;
        }
    }

    #endregion

    #region Location Services

    // 위치 읽기 루프는 하나만 — 예전엔 앱으로 돌아올 때마다(사진 고르기 포함)·추가 창을 열 때마다 루프가 하나씩 더 붙었고,
    // 위치가 잠깐 꺼질 때마다 루프마다 새 루프를 낳아 갈수록 늘었다 (10-21)
    private void StartLocation()
    {
        if (locationRoutine != null) StopCoroutine(locationRoutine);
        locationRoutine = StartCoroutine(InitializeLocationService());
    }

    private IEnumerator InitializeLocationService()
    {
        while (true)
        {
            if (!Input.location.isEnabledByUser)
            {
                UpdateLocationDisplay();
                yield break;
            }

            Input.location.Start();
            int maxWait = 10;
            while (Input.location.status == LocationServiceStatus.Initializing && maxWait > 0)
            {
                yield return new WaitForSeconds(1);
                maxWait--;
            }

            UpdateLocationDisplay();
            if (Input.location.status == LocationServiceStatus.Failed) yield break;

            // 켜져 있는 동안 10초마다 다시 읽고, 꺼지면 처음부터 다시 켠다
            do
            {
                yield return new WaitForSeconds(10f);
                if (Input.location.status == LocationServiceStatus.Running) UpdateLocationDisplay();
            } while (Input.location.status == LocationServiceStatus.Running);
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        R0926PickerWait.NoteFocus(hasFocus);
        if (hasFocus)
        {
            if (locationInput != null) locationInput.text = GetLocalizedText("loading_location");
            StartLocation();
        }
    }

    private void OnDestroy()
    {
        Input.location.Stop();
    }

    // ARCore Geospatial 우선(AR 앵커와 같은 기준) → 휴대폰 위치 + 고도 보정 — GeoHere 가 정보 수정·보물찾기와 같은 차례로 읽는다
    private void UpdateLocationDisplay()
    {
        if (GeoHere.TryGet(out gpsLat, out gpsLon, out gpsAlt, earthManager, useGeospatialAPI))
            locationText = "Lat:" + GeoHere.Show(gpsLat) + ",Lon:" + GeoHere.Show(gpsLon) + ",Alt:" + gpsAlt.ToString("F2", System.Globalization.CultureInfo.InvariantCulture);
        else
        {
            gpsLat = gpsLon = gpsAlt = 0;
            locationText = LocalizationManager.Instance.GetText("no_location_data");
        }

        if (locationInput != null) locationInput.text = locationText;
    }

    // GetGeoidOffset → GeoidHelper.GetGeoidOffset() 으로 통합됨

    #endregion

    #region Instagram and UI Events

    private void OnInstagramToggleChanged(bool value)
    {
        showInstagram = value;
        if (instagramIDInput != null)
        {
            // 토글 상태에 따라 입력 필드 표시/숨김
            instagramIDInput.gameObject.SetActive(value);
            if (!value) instagramIDInput.text = "";
        }
    }

    // ============================================================
    // 카테고리 토글 — 누를 때마다 순환 (none → shop → food → cafe → stay → park → sport → landmark → toilet → none)
    // ============================================================

    private void OnCategoryToggleChanged(bool value)
    {
        // 토글 isOn 상태와 무관하게 클릭할 때마다 순환
        currentCategoryIndex = (currentCategoryIndex + 1) % categoryValues.Length;
        selectedCategory = categoryValues[currentCategoryIndex];
        UpdateCategoryToggleUI();

        // 토글을 항상 On 상태로 유지 (0번 인덱스 = 미선택일 때만 Off)
        if (categoryToggle != null)
        {
            categoryToggle.onValueChanged.RemoveListener(OnCategoryToggleChanged);
            categoryToggle.isOn = currentCategoryIndex != 0;
            categoryToggle.onValueChanged.AddListener(OnCategoryToggleChanged);
        }
    }

    private void UpdateCategoryToggleUI()
    {
        Color bgColor = GetCategoryColor(selectedCategory);

        // 토글 Background + Checkmark 색상 변경
        if (categoryToggle != null)
        {
            // Background 자식 오브젝트의 Image 찾기
            Transform bgTf = categoryToggle.transform.Find("Background");
            if (bgTf != null)
            {
                Image bgImg = bgTf.GetComponent<Image>();
                if (bgImg != null) bgImg.color = bgColor;

                // Checkmark도 동일 색상
                Transform checkTf = bgTf.Find("Checkmark");
                if (checkTf != null)
                {
                    Image checkImg = checkTf.GetComponent<Image>();
                    if (checkImg != null) checkImg.color = bgColor;
                }
            }

            // Graphic (toggle.graphic) 색상도 동기화
            if (categoryToggle.graphic != null)
                categoryToggle.graphic.color = bgColor;
        }

        // 라벨 텍스트 + 색상 업데이트
        if (categoryToggleLabel != null)
        {
            if (string.IsNullOrEmpty(selectedCategory))
                categoryToggleLabel.text = LocalizationManager.Instance.GetText("category_select");
            else
                categoryToggleLabel.text = LocalizationManager.Instance.GetText("category_" + selectedCategory);

            // 라벨 색상도 카테고리 색상으로 변경 (미선택 시 흰색)
            categoryToggleLabel.color = string.IsNullOrEmpty(selectedCategory) ? Color.white : bgColor;
        }
    }

    /// <summary>
    /// 분류 색 — AR 인디케이터·목록·필터 칩과 같은 값 (DataManager 하나).
    /// 예전엔 이 화면만 인스펙터 색이라 스포츠가 주황·랜드마크가 하늘로 올라갔다 (10-25)
    /// </summary>
    public Color GetCategoryColor(string category) => DataManager.GetCategoryColor(category);

    #endregion

    #region Photo Management

    private void InitializeObjectPool()
    {
        if (subPhotoGrid == null)
        {
            Debug.LogError("subPhotoGrid가 할당되지 않았습니다!");
            return;
        }

        subPhotoDisplays = new List<Image>();
        for (int i = 0; i < MAX_SUB_PHOTOS; i++)
        {
            GameObject imageObj = new GameObject($"SubPhoto_{i}");
            imageObj.transform.SetParent(subPhotoGrid.transform, false);
            Image img = imageObj.AddComponent<Image>();
            img.preserveAspect = true;
            subPhotoDisplays.Add(img);
            if (subPhotoRemoveTemplate != null)
            {
                // 칸마다 오른쪽 위 x — 그 사진만 뺀다 (뒤 사진이 한 칸씩 당겨진다 · 장소 정보 수정과 같은 모양)
                Button x = Instantiate(subPhotoRemoveTemplate, imageObj.transform, false);
                x.name = "RemoveX0926";
                x.gameObject.SetActive(true);
                int k = i;
                x.onClick.AddListener(() => RemoveSub(k));
            }
            imageObj.SetActive(false);
        }
        if (subReorder != null) subReorder.Bind(subPhotoDisplays, () => subPhotos.Count, MoveSub, () => isProcessing);
    }

    /// <summary>추가 사진 x — 그 사진만 빼고 뒤 사진을 당긴다 (올릴 때 한 장은 있어야 한다 — '등록하기' 가 알린다)</summary>
    private void RemoveSub(int i)
    {
        if (isProcessing || i < 0 || i >= subPhotos.Count || (subReorder != null && subReorder.Engaged)) return;
        Destroy(subPhotos[i]);
        subPhotos.RemoveAt(i);
        UpdateSubPhotoGrid();
    }

    /// <summary>꾹 눌러 옮기기 — from 자리 사진을 to 자리로 (사이 사진은 한 칸씩 밀린다). 올리는 순서도 이대로</summary>
    private void MoveSub(int from, int to)
    {
        if (from == to || from < 0 || to < 0 || from >= subPhotos.Count || to >= subPhotos.Count) return;
        var tex = subPhotos[from];
        subPhotos.RemoveAt(from);
        subPhotos.Insert(to, tex);
        UpdateSubPhotoGrid();
    }

    /// <summary>대표 사진 x — 대표 사진만 비운다 (올릴 때 대표 사진은 꼭 있어야 한다 — '등록하기' 가 알린다)</summary>
    private void RemoveMain()
    {
        if (isProcessing) return;
        if (mainPhoto != null)
        {
            Destroy(mainPhoto);
            mainPhoto = null;
        }
        ClearAi();
        SetMainSprite(null);
        SetMainPhotoUIState(false);
    }

    private void UpdateSubPhotoGrid()
    {
        for (int i = 0; i < subPhotoDisplays.Count; i++)
        {
            // 같은 사진이면 스프라이트를 그대로 둔다 — 예전엔 부를 때마다 모든 칸의 스프라이트를 새로 만들어 쌓았다 (10-20)
            Image img = subPhotoDisplays[i];
            Texture2D tex = i < subPhotos.Count ? subPhotos[i] : null;
            if (img.sprite != null && (tex == null || img.sprite.texture != tex))
            {
                Destroy(img.sprite);
                img.sprite = null;
            }
            if (tex != null && img.sprite == null) img.sprite = ThumbSprite(tex);
            img.gameObject.SetActive(tex != null);
        }
    }

    // 미리보기 「AI 작업」(R0926AiWorkPanel)으로 손본 대표 사진 · 3D 캐릭터 — 추가하기를 누를 때 넘겨받는다 (손보지 않았으면 그대로)
    private void TakeAiResult()
    {
        var ai = R0926AiWorkPanel.Take();
        if (ai == null || ai.Tex == null) return;
        if (mainPhoto != null && mainPhoto != ai.Tex) Destroy(mainPhoto);
        mainPhoto = ai.Tex;
        mainPhotoAlpha = ai.Alpha;
        aiGlb = ai.Glb;
        SetMainSprite(mainPhoto);
        SetMainPhotoUIState(true);
    }

    private void ClearAi()
    {
        mainPhotoAlpha = false;
        aiGlb = null;
    }

    private void SetMainSprite(Texture2D tex)
    {
        if (mainSprite != null) Destroy(mainSprite);
        mainSprite = tex != null ? GetOrCreateSprite(tex) : null;
        if (mainPhotoDisplay != null) mainPhotoDisplay.sprite = mainSprite;
    }

    private void MainLoading(bool on)
    {
        if (photoLoading != null) photoLoading.SetMain(on);
    }

    private void SubLoading(int count)
    {
        if (photoLoading != null) photoLoading.SetSub(count);
    }

    private Sprite GetOrCreateSprite(Texture2D texture)
    {
        return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // 추가 사진 칸은 가운데를 정사각형으로 잘라 칸을 채운다 — 세로로 긴 사진이 가는 띠로 보였다 (10-20)
    private static Sprite ThumbSprite(Texture2D texture)
    {
        int side = Mathf.Min(texture.width, texture.height);
        var rect = new Rect((texture.width - side) / 2, (texture.height - side) / 2, side, side);
        return Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    #endregion

    #region Validation and Upload

    private IEnumerator ValidateAndSubmit()
    {
        if (!PickerFree()) yield break;
        isProcessing = true;

        userName = R0926Emoji.ToReal(nameInput?.text.Trim() ?? "");   // 우팡 이모지 글자 → 진짜 이모지
        instagramID = showInstagram ? instagramIDInput?.text.Trim() ?? "" : "";
        UpdateLocationDisplay();   // 누른 순간의 자리 — 10초마다 읽던 값은 그사이 걸었으면 몇 m 뒤처져 있다
        locationText = locationInput?.text.Trim() ?? "";

        if (string.IsNullOrEmpty(userName))
        {
            ShowWarning(LocalizationManager.Instance.GetText("enter_name"));
            isProcessing = false;
            yield break;
        }

        // 에디터는 가상 위치(VirtualLocation)를 쓴다 — GeoHere
#if !UNITY_EDITOR
        if (Input.location.status != LocationServiceStatus.Running || !HasGps)
        {
            ShowWarning(LocalizationManager.Instance.GetText(Input.location.isEnabledByUser ? "location_not_ready" : "enable_location_service"));
            isProcessing = false;
            yield break;
        }
#endif

        if (mainPhoto == null)
        {
            ShowWarning(LocalizationManager.Instance.GetText("upload_logo_photo"));
            isProcessing = false;
            yield break;
        }

        if (subPhotos.Count == 0)
        {
            ShowWarning(LocalizationManager.Instance.GetText("upload_min_one_photo"));
            isProcessing = false;
            yield break;
        }

        if (showInstagram && string.IsNullOrEmpty(instagramID))
        {
            ShowWarning(LocalizationManager.Instance.GetText("enter_instagram_id"));
            isProcessing = false;
            yield break;
        }

        if (showInstagram && !Regex.IsMatch(instagramID, @"^[a-zA-Z0-9_.]+$"))
        {
            ShowWarning(LocalizationManager.Instance.GetText("instagram_id_invalid"));
            isProcessing = false;
            yield break;
        }

        // 분류는 고르지 않아도 된다 — 분류 없는 장소는 흰색 (10-25 대표님)

        // 검증 통과 → 업로드 (시간 제한은 요청을 보낸 뒤부터)
        yield return StartCoroutine(ProcessAndUploadImages(
            this, userName, instagramID, showInstagram, gpsLat, gpsLon, gpsAlt,
            petFriendlyToggle?.isOn ?? false, separateRestroomToggle?.isOn ?? false));

        if (!isProcessing)
        {
            yield return new WaitForSeconds(2f);
        }
        isProcessing = false;
    }

    /// <summary>
    /// 요청을 보내고 끝날 때까지 기다린다. 시간은 보낸 순간부터 재고, 넘으면 Abort 로 요청을 실제로 끊는다
    /// (코루틴만 멈추면 요청은 계속 가서 장소가 올라간 채 '시간 초과'가 뜨고, 다시 누르면 중복 장소가 생긴다).
    /// onProgress: 보낸 비율 0~99(%) — 다 보낸 뒤 서버 처리 중엔 99 에 머물고 1초마다 다시 알린다. onDone(시간 초과 여부).
    /// </summary>
    public static IEnumerator SendRequestWithTimeout(UnityWebRequest www, float timeoutSeconds, Action<int> onProgress, Action<bool> onDone)
    {
        float limit = Mathf.Max(5f, timeoutSeconds);
        www.timeout = Mathf.CeilToInt(limit) + 5;   // 코루틴이 끊겨도 요청이 남지 않게 (보통은 아래 Abort 가 먼저)
        www.SendWebRequest();

        float sentAt = Time.realtimeSinceStartup;
        float shownAt = 0f;
        int shown = -1;
        while (!www.isDone)
        {
            float now = Time.realtimeSinceStartup;
            if (now - sentAt >= limit)
            {
                www.Abort();
                onDone?.Invoke(true);
                yield break;
            }

            int pct = Mathf.Clamp(Mathf.FloorToInt(www.uploadProgress * 100f), 0, 99);
            if (pct != shown || now - shownAt >= 1f)
            {
                shown = pct;
                shownAt = now;
                onProgress?.Invoke(pct);
            }
            yield return null;
        }
        // 앱이 멈춰 있던 사이 Unity 쪽 timeout 이 먼저 끊은 경우도 '시간 초과'로
        onDone?.Invoke(www.result != UnityWebRequest.Result.Success && Time.realtimeSinceStartup - sentAt >= limit);
    }

    // 올리는 동안 화면 가운데 카드 — 예전엔 2초짜리 경고 글에 퍼센트만 떴고, 스피너(LoadingPanel)는 UploadPage 뒤에 가려 안 보였다
    private void ShowUploadProgress(int percent)
    {
        if (busy != null) busy.Show(R0926LocalizedText.Say("업로드 중…", "Uploading…", "アップロード中…", "上传中…", "Subiendo…") + " " + percent + "%", percent / 100f);
        else ShowWarning(GetLocalizedText("submitting_countdown").Replace("{0}", percent + "%"));
    }

    private void HideBusy()
    {
        if (busy != null) busy.Hide();
    }

    private IEnumerator ProcessAndUploadImages(
        CubeUploadManager form, string placeName, string instagramID, bool showInstagram,
        double lat, double lon, double alt, bool petFriendly, bool separateRestroom)
    {
        ShowUploadProgress(0);
        yield return null;   // 카드가 먼저 그려지게 — 사진 줄이기·인코딩은 그동안 화면을 멈춘다

        WWWForm formData = new WWWForm();

        // 로그인된 사용자의 username 사용 (로그인 안됐으면 빈 문자열)
        string loggedInUsername = "";
        if (LoginManager.Instance != null && LoginManager.Instance.IsLoggedIn)
        {
            loggedInUsername = LoginManager.Instance.CurrentUsername ?? "";
        }

        formData.AddField("username", loggedInUsername);
        formData.AddField("name", placeName);  // 장소명
        formData.AddField("latitude", GeoHere.Save(lat));    // 소수 6자리 (약 0.1m)
        formData.AddField("longitude", GeoHere.Save(lon));
        formData.AddField("altitude", alt.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));  // iOS는 이미 +20m 보정됨 (Android 기준 통일)
        formData.AddField("pet_friendly", petFriendly ? "true" : "false");
        formData.AddField("separate_restroom", separateRestroom ? "true" : "false");
        formData.AddField("instagram_id", showInstagram ? instagramID : "");
        formData.AddField("category", selectedCategory);

        // 카테고리 색상을 HEX로 직접 전송 (서버가 locations.color에 저장) — 분류가 없으면 보내지 않는다(서버 NULL → 흰색)
        if (!string.IsNullOrEmpty(selectedCategory))
            formData.AddField("color", ColorUtility.ToHtmlStringRGB(GetCategoryColor(selectedCategory)));   // 6자리 RGB (#없이)

        // status는 서버에서 AUTO_APPROVE 설정에 따라 결정
        formData.AddField("device_id", SystemInfo.deviceUniqueIdentifier);  // 업로더 추적용

        formData.AddField("timezone", GetTimezone());
        formData.AddField("timezone_offset", GetTimezoneOffset());

        // 폴더명: 날짜_시간_사용자명 (로그인 안됐으면 장소명 사용)
        string folderName = !string.IsNullOrEmpty(loggedInUsername) ? loggedInUsername : placeName;
        string folder = $"{DateTime.Now:yyyyMMdd_HHmmss}_{folderName}";
        formData.AddField("folder", folder);

        Texture2D mainPhoto = GetMainPhoto();
        if (mainPhoto != null)
        {
            Texture2D squareMain = mainPhoto.width == mainPhoto.height ? mainPhoto : R0926PhotoAlpha.Square(mainPhoto, false, 1024);   // 늘려 넣어 찌그러지지 않게 (11-26 13번)
            Texture2D resizedMainPhoto = ResizeTextureWithRenderTexture(squareMain, 444, 444, mainPhotoAlpha);
            if (squareMain != mainPhoto) Destroy(squareMain);
            // 바깥이 투명한 대표 사진(AI 작업)은 PNG — JPG 는 투명한 곳을 검게 메운다. 서버 /thumb 이 투명을 알아보고 PNG 로 내준다
            byte[] mainPhotoBytes = mainPhotoAlpha ? resizedMainPhoto.EncodeToPNG() : resizedMainPhoto.EncodeToJPG(50);
            if (mainPhotoBytes.Length == 0)
            {
                ShowWarning(LocalizationManager.Instance.GetText("main_photo_upload_failed"));
                HideBusy();
                yield break;
            }
            string mainPath = mainPhotoAlpha ? "main.png" : "main.jpg";
            formData.AddBinaryData("main_photo", mainPhotoBytes, mainPath, mainPhotoAlpha ? "image/png" : "image/jpeg");
            Destroy(resizedMainPhoto);

            // 중복 방지 키 — 서버는 같은 upload_id 를 다시 받으면 새로 만들지 않고 성공으로 답해야 한다.
            // 이름·분류·대표 사진 등이 바뀌면(다른 장소) 새 키 (위치는 다시 잡을 때마다 조금씩 달라 넣지 않는다)
            ulong content = UploadKey.Mix(UploadKey.Seed, string.Join("|", placeName, selectedCategory, petFriendly, separateRestroom,
                showInstagram ? instagramID : "", GetSubPhotos().Count));
            ulong key = UploadKey.Mix(content, mainPhotoBytes);
            if (aiGlb != null) key = UploadKey.Mix(key, aiGlb);
            formData.AddField("upload_id", uploadKey.For(key));
        }
        else
        {
            ShowWarning(LocalizationManager.Instance.GetText("upload_logo_photo"));
            HideBusy();
            yield break;
        }

        // AI 작업 '3D 캐릭터' — 3D 모델 올리기(ModelUploadManager)와 같은 길 · 같은 값. 앱은 model_type 'custom' 만 모델로 띄운다
        if (aiGlb != null)
        {
            formData.AddField("model_type", "custom");
            formData.AddField("model_scale", "1.0");
            formData.AddField("model_rotation_x", "0.0");
            formData.AddField("model_rotation_y", "0.0");
            formData.AddField("model_rotation_z", "0.0");
            formData.AddField("animation_speed", "1.0");
            formData.AddField("animation_loop", "true");
            formData.AddField("animation_auto_play", "true");
            formData.AddBinaryData("model_file", aiGlb, "character.glb", "model/gltf-binary");
        }

        List<Texture2D> subPhotos = GetSubPhotos();
        for (int i = 1; i <= subPhotos.Count; i++)
        {
            if (i > MAX_SUB_PHOTOS) break;
            Texture2D subPhoto = subPhotos[i - 1];
            Texture2D resizedSubPhoto = ResizeTextureKeepAspectWithRenderTexture(subPhoto, 800, 800);
            bool subPng = R0926PhotoAlpha.Has(resizedSubPhoto);   // 투명한 PNG 는 PNG 로 (11-24)
            byte[] subPhotoBytes = R0926PhotoAlpha.Encode(resizedSubPhoto, 50);
            if (subPhotoBytes.Length == 0)
            {
                ShowWarning(LocalizationManager.Instance.GetText("sub_photo_upload_failed"));
                Destroy(resizedSubPhoto);
                continue;
            }
            string subPath = subPng ? $"sub_{i}.png" : $"sub_{i}.jpg";
            formData.AddBinaryData("sub_photos", subPhotoBytes, subPath, subPng ? "image/png" : "image/jpeg");
            Destroy(resizedSubPhoto);
        }

        using (UnityWebRequest www = UnityWebRequest.Post(aiGlb != null ? modelServerUrl : serverUrl, formData))
        {
            LoginManager.ApplyAuth(www);
            bool timedOut = false;
            yield return StartCoroutine(SendRequestWithTimeout(www, uploadTimeoutSeconds, ShowUploadProgress, t => timedOut = t));

            HideBusy();

            if (timedOut)
            {
                // 입력은 그대로 — 그대로 다시 누르면 같은 키로 보내 서버가 중복을 거른다
                Debug.LogWarning($"[CubeUploadManager] 업로드 시간 초과 ({uploadTimeoutSeconds}s) — 요청 중단");
                isProcessing = true;
                ShowWarning(GetLocalizedText("request_timeout"));
                yield break;
            }

            if (www.result == UnityWebRequest.Result.Success)
            {
                string responseText = www.downloadHandler.text;

                if (responseText.Contains("Upload Succeeded!") || www.responseCode == 200)
                {
                    isProcessing = false;
                    ShowWarning(LocalizationManager.Instance.GetText("upload_success"));

                    // FullReset 먼저 수행 (StopAllCoroutines + uploadPage.SetActive(false) 포함)
                    FullReset();

                    // ★ 중요: FullReset 후 uploadPage가 비활성화되면 CubeUploadManager의
                    //   StartCoroutine이 InvalidOperationException으로 실패함.
                    //   → 영속 싱글톤 DataManager.Instance 위에서 코루틴 실행
                    //   (업로드 완료 후 간헐적 미리프레쉬 버그 근본 수정)
                    MonoBehaviour host = DataManager.Instance != null
                        ? (MonoBehaviour)DataManager.Instance
                        : this;
                    host.StartCoroutine(RefreshDataAfterUpload(1f));
                    if (string.IsNullOrEmpty(EditorBase)) host.StartCoroutine(SendUploadNotificationDelayed(10f));

                    yield break;
                }
                else
                {
                    isProcessing = true;
                    ShowWarning(LocalizationManager.Instance.GetText("server_error"));
                }
            }
            else
            {
                Debug.LogError($"[CubeUploadManager] 업로드 실패: {www.error} (응답 코드: {www.responseCode})");
                isProcessing = true;
                ShowWarning(LocalizationManager.Instance.GetText("server_error"));
            }
        }
    }

    #endregion

    #region Utility Methods

    /// <summary>
    /// 업로드 성공 후 AR 오브젝트 + PlaceList 즉시 새로고침
    /// + 캐시 수신 후 FilterManager 즉시 재배분 트리거 1회 (AllocationLoop가 이후 자동 처리)
    /// </summary>
    private IEnumerator RefreshDataAfterUpload(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);

        if (DataManager.Instance != null)
            DataManager.Instance.RefreshData();

        PlaceListManager plm = FindFirstObjectByType<PlaceListManager>();
        if (plm != null)
            plm.UpdateUI();

        // 라이트 캐시 수신 후 1회만 즉시 재배분 (이후는 AllocationLoop가 자동 처리)
        yield return new WaitForSeconds(2f);
        TriggerImmediateAllocation();
    }

    /// <summary>
    /// FilterManager 즉시 재배분 — 업로드 직후 / 백그라운드 복귀 / 필터 변경 시 사용
    /// </summary>
    private void TriggerImmediateAllocation()
    {
        FilterManager fm = FindFirstObjectByType<FilterManager>();
        if (fm != null) fm.TriggerReallocation();
    }

    /// <summary>
    /// 업로드 성공 후 지정된 시간(초) 뒤에 업로더에게 FCM 알림 발송
    /// </summary>
    private IEnumerator SendUploadNotificationDelayed(float delaySeconds)
    {
        yield return new WaitForSeconds(delaySeconds);

        // device_id 가져오기 (로그인 여부와 관계없이 알림 가능)
        string deviceId = SystemInfo.deviceUniqueIdentifier;

        // 현재 위치 가져오기
        float latitude = 0f, longitude = 0f;
        if (Input.location.status == LocationServiceStatus.Running)
        {
            latitude = Input.location.lastData.latitude;
            longitude = Input.location.lastData.longitude;
        }

        // 콘텐츠 이름
        string contentName = "AR 콘텐츠";

        // JSON body 생성
        var requestData = new System.Collections.Generic.Dictionary<string, object>
        {
            { "device_id", deviceId },
            { "latitude", latitude },
            { "longitude", longitude },
            { "content_name", contentName }
        };

        string jsonBody = JsonUtility.ToJson(new UploadNotificationRequest
        {
            device_id = deviceId,
            latitude = latitude,
            longitude = longitude,
            content_name = contentName
        });

        // 서버에 푸시 알림 요청
        string url = $"{ApiConfig.MAIN_SERVER}/api/upload-notification";

        using (UnityWebRequest request = new UnityWebRequest(url, "POST"))
        {
            byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");
            request.timeout = 10;
            yield return request.SendWebRequest();
            // 실패해도 무시 - 업로드 자체는 이미 성공
        }
    }

    [System.Serializable]
    private class UploadNotificationRequest
    {
        public string device_id;
        public float latitude;
        public float longitude;
        public string content_name;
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
                return "America/Madrid";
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

    private void FullReset()
    {
        if (mainPhoto != null)
        {
            Destroy(mainPhoto);
            mainPhoto = null;
        }
        foreach (var photo in subPhotos)
        {
            Destroy(photo);
        }
        subPhotos.Clear();
        ClearAi();

        ResetToInitialState();

        StopAllCoroutines();
        StartLocation();
    }

    private void ResetToInitialState()
    {
        if (uploadPage != null)
        {
            uploadPage.SetActive(false);
        }

        // PlusButton 다시 활성화 (OnClick에서 자기 자신을 SetActive(false)로 숨기므로)
        if (plusButton != null)
        {
            plusButton.SetActive(true);
        }

        SetMainPhotoUIState(false);
        SetMainSprite(null);
        MainLoading(false);
        SubLoading(0);
        
        if (subPhotoGrid != null)
        {
            foreach (var display in subPhotoDisplays)
            {
                if (display.sprite != null) Destroy(display.sprite);
                display.sprite = null;
                display.gameObject.SetActive(false);
            }
        }

        if (nameInput != null) nameInput.text = "";
        if (instagramIDInput != null) instagramIDInput.text = "";
        if (locationInput != null)
        {
            locationInput.text = LocalizationManager.Instance.GetText("loading_location");
            locationInput.interactable = true;
            locationInput.image.color = Color.white;
        }

        if (petFriendlyToggle != null) petFriendlyToggle.isOn = false;
        if (separateRestroomToggle != null) separateRestroomToggle.isOn = false;
        if (instagramToggle != null)
        {
            instagramToggle.isOn = false;
            showInstagram = false;
            if (instagramIDInput != null)
            {
                instagramIDInput.gameObject.SetActive(false);
                instagramIDInput.text = "";
            }
        }

        // 카테고리 초기화
        currentCategoryIndex = 0;
        selectedCategory = "";
        if (categoryToggle != null)
        {
            categoryToggle.onValueChanged.RemoveListener(OnCategoryToggleChanged);
            categoryToggle.isOn = false;
            categoryToggle.onValueChanged.AddListener(OnCategoryToggleChanged);
        }
        UpdateCategoryToggleUI();

        userName = "";
        instagramID = "";
        gpsLat = gpsLon = gpsAlt = 0;
        isProcessing = false;
        uploadKey.Reset();
    }

    private Texture2D ResizeTextureWithRenderTexture(Texture2D source, int targetWidth, int targetHeight, bool alpha = false)
    {
        RenderTexture rt = RenderTexture.GetTemporary(targetWidth, targetHeight);
        RenderTexture.active = rt;
        Graphics.Blit(source, rt);
        Texture2D result = new Texture2D(targetWidth, targetHeight, alpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
        result.ReadPixels(new Rect(0, 0, targetWidth, targetHeight), 0, 0);
        result.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        return result;
    }

    private Texture2D ResizeTextureKeepAspectWithRenderTexture(Texture2D source, int maxWidth, int maxHeight)
    {
        int width = source.width;
        int height = source.height;
        float aspect = (float)width / height;

        int newWidth, newHeight;
        if (aspect > 1)
        {
            newWidth = Mathf.Min(maxWidth, width);
            newHeight = Mathf.RoundToInt(newWidth / aspect);
        }
        else
        {
            newHeight = Mathf.Min(maxHeight, height);
            newWidth = Mathf.RoundToInt(newHeight * aspect);
        }

        RenderTexture rt = RenderTexture.GetTemporary(newWidth, newHeight);
        RenderTexture.active = rt;
        Graphics.Blit(source, rt);
        Texture2D result = R0926PhotoAlpha.Read(newWidth, newHeight, R0926PhotoAlpha.CanHave(source));   // 투명한 곳이 있으면 RGBA32 (11-24)
        result.Apply();
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(rt);
        return result;
    }

    #endregion

    #region Public Getters

    public Texture2D GetMainPhoto() => mainPhoto;
    public List<Texture2D> GetSubPhotos() => subPhotos;
    public string GetLocationText() => locationText;

    #endregion
    
    #region Panel State Management
    
    /// <summary>
    /// 크롭 시작 전 현재 패널 상태 저장
    /// </summary>
    private void SaveCurrentPanelState()
    {
        if (swipePanelController != null)
        {
            savedCurrentPanel = swipePanelController.GetCurrentPanel();
        }
    }

    /// <summary>
    /// 자르기 화면이 그려진 뒤 uploadPage를 숨김 (깜빡임 방지)
    /// </summary>
    private IEnumerator HideUploadPageDelayed()
    {
        // 2프레임 대기: 자르기 화면이 완전히 그려진 후 숨김 (그 사이 닫혔으면 그대로)
        yield return null;
        yield return null;
        if (uploadPage != null && photoCrop != null && photoCrop.IsOpen)
            uploadPage.SetActive(false);
    }
    
    /// <summary>
    /// 크롭 완료 후 저장된 패널 상태 복원
    /// </summary>
    private void RestoreCurrentPanelState()
    {
        if (swipePanelController != null && savedCurrentPanel >= 0)
        {
            // 약간의 딜레이 후 복원 (UI 업데이트 대기)
            StartCoroutine(RestoreCurrentPanelStateDelayed());
        }
    }
    
    /// <summary>
    /// 딜레이를 두고 패널 상태 복원
    /// </summary>
    private IEnumerator RestoreCurrentPanelStateDelayed()
    {
        yield return new WaitForSeconds(0.1f); // 짧은 딜레이
        
        if (swipePanelController != null && savedCurrentPanel >= 0)
        {
            swipePanelController.SetCurrentPanel(savedCurrentPanel);
            savedCurrentPanel = -1; // 복원 후 초기화
        }
    }
    
    #endregion

    #region Localization

    private string GetLocalizedText(string key)
    {
        if (LocalizationManager.Instance != null)
        {
            return LocalizationManager.Instance.GetText(key);
        }

        SystemLanguage lang = AppLanguage.AsSystemLanguage();
        switch (key)
        {
            case "loading_location":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "위치 정보 불러오는 중...";
                    case SystemLanguage.Japanese: return "位置情報を読み込み中...";
                    case SystemLanguage.Chinese: return "正在加载位置信息...";
                    case SystemLanguage.ChineseSimplified: return "正在加载位置信息...";
                    case SystemLanguage.Spanish: return "Cargando información de ubicación...";
                    default: return "Loading location...";
                }

            case "loading_main_photo":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "메인 사진 로딩 중...";
                    case SystemLanguage.Japanese: return "メイン写真を読み込み中...";
                    case SystemLanguage.Chinese: return "正在加载主照片...";
                    case SystemLanguage.ChineseSimplified: return "正在加载主照片...";
                    case SystemLanguage.Spanish: return "Cargando foto principal...";
                    default: return "Loading main photo...";
                }

            case "loading_sub_photos":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "서브 사진 로딩 중...";
                    case SystemLanguage.Japanese: return "サブ写真を読み込み中...";
                    case SystemLanguage.Chinese: return "正在加载子照片...";
                    case SystemLanguage.ChineseSimplified: return "正在加载子照片...";
                    case SystemLanguage.Spanish: return "Cargando sub fotos...";
                    default: return "Loading sub photos...";
                }

            case "uploading_object":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "오브젝트를 업로드 중입니다...";
                    case SystemLanguage.Japanese: return "オブジェクトをアップロード中です...";
                    case SystemLanguage.Chinese: return "正在上传对象...";
                    case SystemLanguage.ChineseSimplified: return "正在上传对象...";
                    case SystemLanguage.Spanish: return "Subiendo objeto...";
                    default: return "Uploading object...";
                }

            case "file_not_selected":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "3D 모델 파일을 먼저 선택해주세요";
                    case SystemLanguage.Japanese: return "3Dモデルファイルを先に選択してください";
                    case SystemLanguage.Chinese: return "请先选择3D模型文件";
                    case SystemLanguage.ChineseSimplified: return "请先选择3D模型文件";
                    case SystemLanguage.Spanish: return "Por favor seleccione primero el archivo del modelo 3D";
                    default: return "Please select a 3D model file first";
                }

            case "enter_name":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "모델 이름을 입력해주세요";
                    case SystemLanguage.Japanese: return "モデル名を入力してください";
                    case SystemLanguage.Chinese: return "请输入模型名称";
                    case SystemLanguage.ChineseSimplified: return "请输入模型名称";
                    case SystemLanguage.Spanish: return "Por favor ingrese el nombre del modelo";
                    default: return "Please enter model name";
                }

            case "enter_instagram_id":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "인스타그램 ID를 입력해주세요";
                    case SystemLanguage.Japanese: return "インスタグラムIDを入力してください";
                    case SystemLanguage.Chinese: return "请输入Instagram ID";
                    case SystemLanguage.ChineseSimplified: return "请输入Instagram ID";
                    case SystemLanguage.Spanish: return "Por favor ingrese el ID de Instagram";
                    default: return "Please enter Instagram ID";
                }

            case "instagram_id_invalid":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "유효하지 않은 인스타그램 ID입니다";
                    case SystemLanguage.Japanese: return "無効なインスタグラムIDです";
                    case SystemLanguage.Chinese: return "无效的Instagram ID";
                    case SystemLanguage.ChineseSimplified: return "无效的Instagram ID";
                    case SystemLanguage.Spanish: return "ID de Instagram inválido";
                    default: return "Invalid Instagram ID";
                }

            case "upload_logo_photo":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "대표 사진을 업로드해주세요";
                    case SystemLanguage.Japanese: return "代表写真をアップロードしてください";
                    case SystemLanguage.Chinese: return "请上传代表照片";
                    case SystemLanguage.ChineseSimplified: return "请上传代表照片";
                    case SystemLanguage.Spanish: return "Sube una foto representativa";
                    default: return "Please upload a representative photo";
                }

            case "upload_min_one_photo":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "최소 1장의 사진을 업로드해주세요";
                    case SystemLanguage.Japanese: return "最低1枚の写真をアップロードしてください";
                    case SystemLanguage.Chinese: return "请至少上传1张照片";
                    case SystemLanguage.ChineseSimplified: return "请至少上传1张照片";
                    case SystemLanguage.Spanish: return "Por favor suba al menos 1 foto";
                    default: return "Please upload at least 1 photo";
                }

            case "max_sub_photos_exceeded":
                switch (lang)
                {
                    case SystemLanguage.Korean: return $"최대 {MAX_SUB_PHOTOS}장까지만 선택 가능합니다";
                    case SystemLanguage.Japanese: return $"最大{MAX_SUB_PHOTOS}枚まで選択可能です";
                    case SystemLanguage.Chinese: return $"最多只能选择{MAX_SUB_PHOTOS}张";
                    case SystemLanguage.ChineseSimplified: return $"最多只能选择{MAX_SUB_PHOTOS}张";
                    case SystemLanguage.Spanish: return $"Solo se pueden seleccionar hasta {MAX_SUB_PHOTOS} fotos";
                    default: return $"Maximum {MAX_SUB_PHOTOS} photos can be selected";
                }

            case "photo_selection_failed":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "사진 선택에 실패했습니다";
                    case SystemLanguage.Japanese: return "写真の選択に失敗しました";
                    case SystemLanguage.Chinese: return "照片选择失败";
                    case SystemLanguage.ChineseSimplified: return "照片选择失败";
                    case SystemLanguage.Spanish: return "Falló la selección de fotos";
                    default: return "Photo selection failed";
                }

            case "main_photo_crop_failed":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "사진 크롭에 실패했습니다";
                    case SystemLanguage.Japanese: return "写真のクロップに失敗しました";
                    case SystemLanguage.Chinese: return "照片裁剪失败";
                    case SystemLanguage.ChineseSimplified: return "照片裁剪失败";
                    case SystemLanguage.Spanish: return "Error al recortar la foto";
                    default: return "Photo crop failed";
                }

            case "enable_location_service":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "위치 서비스를 활성화해주세요";
                    case SystemLanguage.Japanese: return "位置サービスを有効にしてください";
                    case SystemLanguage.Chinese: return "请启用位置服务";
                    case SystemLanguage.ChineseSimplified: return "请启用位置服务";
                    case SystemLanguage.Spanish: return "Por favor active el servicio de ubicación";
                    default: return "Please enable location service";
                }

            case "file_too_large":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "파일 크기가 10MB를 초과합니다";
                    case SystemLanguage.Japanese: return "ファイルサイズが10MBを超えています";
                    case SystemLanguage.Chinese: return "文件大小超过10MB";
                    case SystemLanguage.ChineseSimplified: return "文件大小超过10MB";
                    case SystemLanguage.Spanish: return "El tamaño del archivo excede 10MB";
                    default: return "File size exceeds 10MB";
                }

            case "upload_success":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "업로드 성공!";
                    case SystemLanguage.Japanese: return "アップロード成功！";
                    case SystemLanguage.Chinese: return "上传成功！";
                    case SystemLanguage.ChineseSimplified: return "上传成功！";
                    case SystemLanguage.Spanish: return "¡Subida exitosa!";
                    default: return "Upload successful!";
                }

            case "server_error":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "서버 오류가 발생했습니다";
                    case SystemLanguage.Japanese: return "サーバーエラーが発生しました";
                    case SystemLanguage.Chinese: return "发生服务器错误";
                    case SystemLanguage.ChineseSimplified: return "发生服务器错误";
                    case SystemLanguage.Spanish: return "Error del servidor";
                    default: return "Server error occurred";
                }

            case "request_timeout":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "요청 시간이 초과되었습니다";
                    case SystemLanguage.Japanese: return "リクエストがタイムアウトしました";
                    case SystemLanguage.Chinese: return "请求超时";
                    case SystemLanguage.ChineseSimplified: return "请求超时";
                    case SystemLanguage.Spanish: return "Tiempo de espera agotado";
                    default: return "Request timeout";
                }

            case "no_location_data":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "위치 정보 없음";
                    case SystemLanguage.Japanese: return "位置情報がありません";
                    case SystemLanguage.Chinese: return "无位置信息";
                    case SystemLanguage.ChineseSimplified: return "无位置信息";
                    case SystemLanguage.Spanish: return "Sin información de ubicación";
                    default: return "No location data";
                }

            case "submitting_countdown":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "제출 중... {0}";
                    case SystemLanguage.Japanese: return "送信中... {0}";
                    case SystemLanguage.Chinese: return "提交中... {0}";
                    case SystemLanguage.ChineseSimplified: return "提交中... {0}";
                    case SystemLanguage.Spanish: return "Enviando... {0}";
                    default: return "Submitting... {0}";
                }

            case "permission_denied":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "저장소 권한이 거부되었습니다";
                    case SystemLanguage.Japanese: return "ストレージ権限が拒否されました";
                    case SystemLanguage.Chinese: return "存储权限被拒绝";
                    case SystemLanguage.ChineseSimplified: return "存储权限被拒绝";
                    case SystemLanguage.Spanish: return "Permiso de almacenamiento denegado";
                    default: return "Storage permission denied";
                }

            case "login_required_for_upload":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "업로드하려면 로그인이 필요합니다";
                    case SystemLanguage.Japanese: return "アップロードするにはログインが必要です";
                    case SystemLanguage.Chinese: return "上传需要登录";
                    case SystemLanguage.ChineseSimplified: return "上传需要登录";
                    case SystemLanguage.Spanish: return "Inicie sesión para subir";
                    default: return "Login required to upload";
                }

            case "daily_upload_limit_reached":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "오늘 업로드 횟수를 초과했습니다 (하루 1회)";
                    case SystemLanguage.Japanese: return "本日のアップロード回数を超過しました（1日1回）";
                    case SystemLanguage.Chinese: return "已超过今日上传次数（每日1次）";
                    case SystemLanguage.ChineseSimplified: return "已超过今日上传次数（每日1次）";
                    case SystemLanguage.Spanish: return "Límite de carga diaria alcanzado (1 vez al día)";
                    default: return "Daily upload limit reached (once per day)";
                }

            case "main_photo_upload_failed":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "메인 사진 업로드에 실패했습니다";
                    case SystemLanguage.Japanese: return "メイン写真のアップロードに失敗しました";
                    case SystemLanguage.Chinese: return "主照片上传失败";
                    case SystemLanguage.ChineseSimplified: return "主照片上传失败";
                    case SystemLanguage.Spanish: return "Falló la carga de la foto principal";
                    default: return "Main photo upload failed";
                }

            case "sub_photo_upload_failed":
                switch (lang)
                {
                    case SystemLanguage.Korean: return "서브 사진 업로드에 실패했습니다";
                    case SystemLanguage.Japanese: return "サブ写真のアップロードに失敗しました";
                    case SystemLanguage.Chinese: return "子照片上传失败";
                    case SystemLanguage.ChineseSimplified: return "子照片上传失败";
                    case SystemLanguage.Spanish: return "Falló la carga de la foto secundaria";
                    default: return "Sub photo upload failed";
                }

            default:
                return key;
        }
    }

    #endregion
}