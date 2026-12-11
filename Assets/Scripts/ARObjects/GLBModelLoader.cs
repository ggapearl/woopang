using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using GLTFast;
using System;

public class GLBModelLoader : MonoBehaviour
{
    // 개발용 진단 로그 — WOOPANG_DEBUG 가 정의된 빌드에서만 호출이 남는다 (출시 빌드에서는 호출 자체가 빠짐)
    [System.Diagnostics.Conditional("WOOPANG_DEBUG")]
    private static void DbgLog(object message) => UnityEngine.Debug.Log(message);

    [SerializeField] private Transform glbContainer;
    private GameObject loadedModel;
    private bool isModelLoaded = false;
    
    [Header("Settings")]
    [SerializeField] private bool enableDetailedLogging = false; // 릴리즈 빌드에서 성능 향상을 위해 기본 비활성화
    [SerializeField] private int maxRetryAttempts = 2;
    [SerializeField] private float retryDelay = 2f;
    [SerializeField] private long maxFileSizeBytes = 10 * 1024 * 1024; // 10MB 제한

    [Header("Animation")]
    [Tooltip("로드 후 첫 애니메이션 클립을 자동 루프 재생. 정적 GLB는 자동 무시")]
    [SerializeField] private bool enableAnimation = true;

    [Header("Spawn Effect")]
    [Tooltip("로딩 스피너 → 디졸브 등장 연출. 끄면 로드 완료 시 즉시 표시")]
    [SerializeField] private bool enableSpawnEffect = true;
    private GLBSpawnEffect spawnEffect;

    [Header("Cache Management")]
    [Tooltip("같은 URL을 다시 받으면 RAM 캐시에서 즉시 반환 (dance_anim 재탭 UX). 5개 × ~3MB ≈ 15MB")]
    [SerializeField] private bool enableFileCache = true;
    [SerializeField] private int maxCachedFiles = 5;
    
    // 다운로드된 파일 추적
    private static Dictionary<string, byte[]> downloadedFiles = new Dictionary<string, byte[]>();
    private static Queue<string> downloadOrder = new Queue<string>();
    private string currentGLBUrl = "";
    private byte[] currentGLBData = null;

    /// <summary>외부에서 GLB 바이트를 캐시에 미리 주입 (DanceAnimController가 진행률 표시하며
    /// 직접 다운로드한 후 호출 → 후속 LoadGLB는 네트워크 안 거치고 즉시 사용).</summary>
    public static void PreloadCache(string url, byte[] data)
    {
        if (string.IsNullOrEmpty(url) || data == null || data.Length == 0) return;
        // 같은 URL이라도 항상 덮어쓰기 — 서버 GLB가 갱신된 경우 캐시가 stale하면 안 됨
        bool wasNew = !downloadedFiles.ContainsKey(url);
        downloadedFiles[url] = data;
        if (wasNew) downloadOrder.Enqueue(url);
        const int hardCap = 5;
        while (downloadOrder.Count > hardCap)
        {
            string old = downloadOrder.Dequeue();
            if (downloadedFiles.ContainsKey(old)) downloadedFiles.Remove(old);
        }
    }

    /// <summary>현재 GLB가 인스턴스화 + 모델 로드까지 완료됐는지.</summary>
    public bool IsModelLoaded => isModelLoaded;

    /// <summary>
    /// 보여 주기만 하는 모델 (사람 오브젝트·프로필 화면) — 로딩 고리는 띄우지 않고 콜라이더·회전도 붙이지 않는다.
    /// 터치는 바깥에서 받는다. 모델 크기대로 붙는 콜라이더는 작은 모델을 키우면 주변 터치를 가로챈다.
    /// </summary>
    [HideInInspector] public bool displayOnly;

    /// <summary>
    /// 11-19 대표님 L7 「3D 모델 — 기본은 움직임 없이(멈춤) · 누르면 그 모델이 가진 움직임을 10초 정도 하고 멈춤」.
    /// 켜 두면(장소 3D — DataManager.SetupGLBObject 가 받을 때마다 켠다) 받은 뒤 움직임의 첫 장면으로 멈춰 두고, 누를 때(DoubleTap3D → PlayMotion)만 움직인다.
    /// 끈 채로 쓰는 곳(사람 아바타 · AI 미리보기 · 보물 · 캐릭터)은 예전처럼 받자마자 늘 움직인다
    /// </summary>
    [HideInInspector] public bool motionOnTap;

    /// <summary>
    /// 11-19 P1 장소 3D (DataManager.SetupGLBObject 가 켠다) — 받는 동안 스피너를 띄우지 않고 모델을 다 받은 뒤에 나타난다.
    /// 앵커가 아직 보이게 하지 않았으면 모델을 숨겨 두었다가(원점에 먼저 보이지 않게) 보일 때 0.2초 동안 드러낸다 (GLBSpawnEffect.RevealWhenShown)
    /// </summary>
    [HideInInspector] public bool placeReveal;

    /// <summary>누르면 움직이는 시간 (L7 「10초 정도」) — 한 바퀴가 끝나는 자리에서 멈추게 이 값에 가장 가까운 바퀴 수만큼 돈다</summary>
    public const float MotionSeconds = 10f;

    private readonly List<string> motionClips = new List<string>();   // 누르면 움직일 클립 — 받을 때 고른 것 그대로 (파츠 분할형은 전부 · 스켈레톤형은 하나)
    private Coroutine motionRoutine;
    private bool poseOnEnable;

    /// <summary>누른 움직임이 도는 중 (시험용)</summary>
    public bool IsMoving => motionRoutine != null;
    /// <summary>누르면 움직일 클립 수 — 0 이면 움직임이 없는 모델 (시험용)</summary>
    public int MotionClipCount => motionClips.Count;

    void Start()
    {
        
        if (glbContainer == null)
        {
            Transform container = transform.Find("GLBContainer");
            if (container != null)
            {
                glbContainer = container;
            }
            else
            {
                GameObject containerObj = new GameObject("GLBContainer");
                containerObj.transform.SetParent(transform);
                containerObj.transform.localPosition = Vector3.zero;
                containerObj.transform.localRotation = Quaternion.identity;
                containerObj.transform.localScale = Vector3.one;
                glbContainer = containerObj.transform;
            }
        }
        
        // 디바이스 정보 로깅
        
        if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3)
        {
        }
        else if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Metal)
        {
        }
        else if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Vulkan)
        {
        }
    }

    public IEnumerator LoadGLBModelCoroutine(string url, float scale, System.Action<bool> onComplete)
    {
        DbgLog($"[dbg-GLB] LoadGLBModelCoroutine START url={url} scale={scale} cacheHas={downloadedFiles.ContainsKey(url)}");

        // 로딩 연출 시작 — 모델이 준비될 때까지 스피너가 자리를 지킨다
        if (enableSpawnEffect)
        {
            if (spawnEffect == null)
                spawnEffect = GetComponent<GLBSpawnEffect>() ?? gameObject.AddComponent<GLBSpawnEffect>();
            if (!displayOnly && !placeReveal) spawnEffect.BeginLoading(glbContainer != null ? glbContainer : transform);
        }

        if (string.IsNullOrEmpty(url))
        {
            Debug.LogError("[GLBModelLoader] URL 비어있음");
            onComplete?.Invoke(false);
            yield break;
        }

        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            Debug.LogWarning($"[GLBModelLoader] 네트워크 NotReachable — 캐시도 없으면 실패. cacheHas={downloadedFiles.ContainsKey(url)}");
            // 캐시에 있으면 네트워크 없어도 진행 가능하므로 ContinueIf 캐시
            if (!downloadedFiles.ContainsKey(url))
            {
                onComplete?.Invoke(false);
                yield break;
            }
            DbgLog("[dbg-GLB] 캐시 사용 가능 — 네트워크 없어도 진행");
        }
        
        ClearModel();
        
        // 재시도 로직
        bool loadSuccess = false;
        for (int attempt = 0; attempt < maxRetryAttempts && !loadSuccess; attempt++)
        {
            if (attempt > 0)
            {
                LogDebug($"[GLBModelLoader] 재시도 {attempt + 1}/{maxRetryAttempts}: {url}");
                yield return new WaitForSeconds(retryDelay);
            }
            
            if (!gameObject.activeInHierarchy)
            {
                onComplete?.Invoke(false);
                yield break;
            }

            yield return StartCoroutine(AttemptGLBLoad(url, scale, (success) => {
                loadSuccess = success;
            }));
        }
        
        LogDebug($"[GLBModelLoader] 최종 로딩 결과: {loadSuccess}");
        onComplete?.Invoke(loadSuccess);
    }

    private IEnumerator AttemptGLBLoad(string url, float scale, System.Action<bool> onComplete)
    {
        // 재질은 Resources 의 URP/Unlit 으로 직접 만든다 — 기본 셰이더 그래프가 빌드에 없어 모델이 흰색으로 뜨던 것 (11-12)
        var gltf = new GltfImport(materialGenerator: GlbUnlitMaterialGenerator.Instance);
        bool loadStarted = false;
        bool loadSuccess = false;
        
        StartCoroutine(LoadGLTFAsync(gltf, url, scale, (success) => {
            loadSuccess = success;
            loadStarted = true;
        }));
        
        // 타임아웃 처리 (30초)
        float timeout = 30f;
        float elapsed = 0f;
        while (!loadStarted && elapsed < timeout)
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
        
        onComplete?.Invoke(loadStarted && loadSuccess);
    }

    private IEnumerator LoadGLTFAsync(GltfImport gltf, string url, float scale, System.Action<bool> onComplete)
    {
        
        currentGLBUrl = url;
        
        // URL 구조 분석
        System.Uri uri = new System.Uri(url);
        
        // 캐시에서 먼저 확인
        byte[] glbData = null;
        if (enableFileCache && downloadedFiles.ContainsKey(url))
        {
            glbData = downloadedFiles[url];
            DbgLog($"[dbg-GLB] 캐시 HIT {glbData.Length:N0} bytes — 네트워크 스킵");
        }
        else
        {
            // 파일 다운로드
            UnityEngine.Networking.UnityWebRequest request = UnityEngine.Networking.UnityWebRequest.Get(url);
            
            // 캐시 비활성화 (메모리 절약)
            request.SetRequestHeader("Cache-Control", "no-cache");
            request.SetRequestHeader("Pragma", "no-cache");
            
            // 타임아웃 설정
            request.timeout = 20;
            
            yield return request.SendWebRequest();
            
            if (request.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
            {
                LogError($"[GLBModelLoader] GLB 파일 다운로드 실패: {url}");
                LogError($"[GLBModelLoader] HTTP 상태: {request.responseCode}, 에러: {request.error}");
                LogError($"[GLBModelLoader] 네트워크 연결 상태: {Application.internetReachability}");
                LogError($"[GLBModelLoader] Response Headers:");
                
                // 응답 헤더 분석
                var headers = request.GetResponseHeaders();
                if (headers != null)
                {
                    foreach (var header in headers)
                    {
                        LogError($"[GLBModelLoader] Header: {header.Key} = {header.Value}");
                    }
                }
                
                request.Dispose(); // 요청 리소스 해제
                onComplete?.Invoke(false);
                yield break;
            }
            
            glbData = request.downloadHandler.data;
            
            // 응답 헤더 확인
            var responseHeaders = request.GetResponseHeaders();
            if (responseHeaders != null)
            {
                foreach (var header in responseHeaders)
                {
                    
                    if (header.Key.ToLower() == "content-type")
                    {
                        if (!header.Value.Contains("application/octet-stream") && 
                            !header.Value.Contains("model/gltf-binary") &&
                            !header.Value.Contains("application/gltf"))
                        {
                            LogError($"[GLBModelLoader] 잘못된 Content-Type: {header.Value} (예상: application/octet-stream 또는 model/gltf-binary)");
                        }
                    }
                }
            }
            
            // 요청 리소스 즉시 해제
            request.Dispose();
            
            // 선택적 캐시 저장
            if (enableFileCache)
            {
                CacheGLBFile(url, glbData);
            }
        }
        
        // 현재 파일 데이터 저장 (정리용)
        currentGLBData = glbData;
        
        // 파일 크기 검증
        if (glbData.Length > maxFileSizeBytes)
        {
            LogError($"[GLBModelLoader] 파일 크기 초과: {glbData.Length} bytes (최대: {maxFileSizeBytes})");
            onComplete?.Invoke(false);
            yield break;
        }
        
        if (glbData.Length < 100)
        {
            LogError($"[GLBModelLoader] GLB 파일 크기가 너무 작음: {glbData.Length} bytes");
            onComplete?.Invoke(false);
            yield break;
        }
        
        // GLB 매직 넘버 검증 및 파일 내용 분석
        if (glbData.Length >= 4)
        {
            string magic = System.Text.Encoding.ASCII.GetString(glbData, 0, 4);
            
            if (magic != "glTF")
            {
                LogError($"[GLBModelLoader] GLB 매직 넘버 불일치: {magic}");
                
                // 파일 시작 부분 분석 (처음 200바이트)
                int previewLength = Mathf.Min(200, glbData.Length);
                string filePreview = System.Text.Encoding.UTF8.GetString(glbData, 0, previewLength);
                LogError($"[GLBModelLoader] 파일 내용 미리보기: {filePreview}");
                
                // HTML 에러 페이지인지 확인
                if (filePreview.ToLower().Contains("<html") || filePreview.ToLower().Contains("<!doctype"))
                {
                    LogError("[GLBModelLoader] 서버에서 HTML 에러 페이지 반환됨");
                    LogError("[GLBModelLoader] - GLB 파일 경로가 잘못되었거나 파일이 존재하지 않음");
                }
                else if (filePreview.ToLower().Contains("404") || filePreview.ToLower().Contains("not found"))
                {
                    LogError("[GLBModelLoader] 서버에서 404 Not Found 에러 반환됨");
                }
                else if (filePreview.ToLower().Contains("403") || filePreview.ToLower().Contains("forbidden"))
                {
                    LogError("[GLBModelLoader] 서버에서 403 Forbidden 에러 반환됨");
                }
                else
                {
                    LogError("[GLBModelLoader] 알 수 없는 파일 형식");
                    // 바이너리 데이터인지 확인
                    bool isBinary = false;
                    for (int i = 0; i < Mathf.Min(50, glbData.Length); i++)
                    {
                        if (glbData[i] < 32 && glbData[i] != 10 && glbData[i] != 13 && glbData[i] != 9)
                        {
                            isBinary = true;
                            break;
                        }
                    }
                    LogError($"[GLBModelLoader] 파일 형식: {(isBinary ? "바이너리" : "텍스트")}");
                }
                
                onComplete?.Invoke(false);
                yield break;
            }
            else
            {
            }
        }
        
        // 메모리 검사
        long availableMemory = SystemInfo.systemMemorySize * 1024L * 1024L;
        if (glbData.Length > availableMemory / 4)
        {
            LogError($"[GLBModelLoader] 모바일 디바이스 메모리 부족으로 로드 취소. 파일: {glbData.Length}, 가용메모리: {availableMemory/4}");
            onComplete?.Invoke(false);
            yield break;
        }
        
        
        // GLB 원본 색상 정보 추출
        Color originalColor = ExtractColorFromGLB(glbData);
        
        // GLTFast 파싱
        var loadTask = gltf.Load(glbData);
        
        while (!loadTask.IsCompleted)
        {
            yield return null;
        }
        
        bool parseSuccess = false;
        try
        {
            parseSuccess = loadTask.Result;
        }
        catch (System.Exception ex)
        {
            LogError($"[GLBModelLoader] GLTFast 파싱 예외: {ex.Message}");
            LogError($"[GLBModelLoader] GLTFast 에러 상세:");
            LogError($"[GLBModelLoader] - 지원되지 않는 Extensions 확인 필요");
            LogError($"[GLBModelLoader] - KHR_materials_specular extension 지원 문제 가능성");
            LogError($"[GLBModelLoader] - OpenGL ES 제한으로 인한 실패 가능성");
            onComplete?.Invoke(false);
            yield break;
        }
        
        
        if (!parseSuccess)
        {
            LogError("[GLBModelLoader] GLB 파일 로딩 실패");
            LogError("[GLBModelLoader] - 텍스처 압축 실패 가능성");
            LogError("[GLBModelLoader] - 셰이더 컴파일 실패 가능성");
            LogError("[GLBModelLoader] - 메시 데이터 손상 가능성");
            onComplete?.Invoke(false);
            yield break;
        }
        
        // 씬 인스턴스화 — 로딩 고리(GLBSpawnEffect)가 먼저 이 칸에 들어 있으므로 새로 붙는 쪽이 모델이다
        int childrenBefore = glbContainer.childCount;
        // 장소 3D (11-19 P1) — 인스턴스화가 여러 프레임에 걸치는 동안(휴대폰) 덜 만든 모델이 0.2초 드러내기 전에 먼저 보이지 않게 칸을 꺼 둔다.
        // 다 만든 프레임에 다시 켜고, 같은 프레임 안에서 아래 RevealWhenShown 이 투명하게(앵커 전이면 숨겨) 받는다. 끊겨도 ClearModel 이 다시 켠다
        bool hideWhileBuilding = placeReveal && glbContainer.gameObject.activeSelf;
        if (hideWhileBuilding) glbContainer.gameObject.SetActive(false);
        var instantiateTask = gltf.InstantiateMainSceneAsync(glbContainer);
        
        while (!instantiateTask.IsCompleted)
        {
            yield return null;
        }
        if (hideWhileBuilding && glbContainer != null) glbContainer.gameObject.SetActive(true);
        
        bool instantiateSuccess = false;
        try
        {
            instantiateSuccess = instantiateTask.Result;
        }
        catch (System.Exception ex)
        {
            LogError($"[GLBModelLoader] 인스턴스화 예외: {ex.Message}");
            LogError("[GLBModelLoader] - 모바일 디바이스에서 인스턴스화 지원 문제 가능성");
            onComplete?.Invoke(false);
            yield break;
        }
        
        
        if (instantiateSuccess && glbContainer.childCount > childrenBefore)
        {
            // 예전엔 GetChild(0) — 09-07 로딩 고리가 생긴 뒤로 고리를 모델로 집어 배율·등장 연출·콜라이더·애니메이션이 고리에 걸리고,
            // 고리가 지워지면 모델을 잃어 다음 ClearModel 이 진짜 모델을 못 지웠다 (10-24 보물 3D 모델 시험에서 발견)
            loadedModel = glbContainer.GetChild(glbContainer.childCount - 1).gameObject;
            
            
            // 모델 변환 설정
            loadedModel.transform.localScale = Vector3.one * scale;
            loadedModel.transform.localPosition = Vector3.zero;
            loadedModel.transform.localRotation = Quaternion.identity;
            
            
            isModelLoaded = true;
            
            // 렌더러 정보 로깅
            MeshRenderer[] renderers = loadedModel.GetComponentsInChildren<MeshRenderer>();
            
            // 즉시 셰이더 분석 실행
            AnalyzeGLBMaterials(renderers);
            
            // ⚠️ 순서 중요: 색 보존을 먼저 해야 함.
            // OptimizeMaterialsWithOriginalColor는 GLB JSON에서 추출한 단일 색을 모든 머터리얼에
            // 똑같이 덮어써서 4색 → 1색 단색이 되는 버그가 있음. 비활성화.
            //   if (false) OptimizeMaterialsWithOriginalColor(renderers, originalColor);

            // URP에서 glTFast Built-In 셰이더 InternalErrorShader 폴백 → GLB JSON에서 직접 색 파싱 후 URP/Lit 적용
            FixMaterialsFromJsonColors(gltf, glbData);

            // glTFast가 import한 AnimationClip을 Animation 컴포넌트에 직접 attach
            // (glTFast 기본 instantiator는 자동 attach 안 함 → 우리 측에서 처리)
            AttachAnimationClips(gltf);

            // 애니메이션 자동 재생 (dance_anim 카테고리용 — 정적 GLB는 자동 무시)
            TryPlayAnimation();

            // 메시 데이터 분석
            MeshFilter[] meshFilters = loadedModel.GetComponentsInChildren<MeshFilter>();
            
            // 모델 조각마다 붙이던 콜라이더(볼록 MeshCollider)와 모델 뿌리의 1×1×1 상자는 붙이지 않는다 (11-26 대표님 12 · 19번) —
            // 손가락은 칸(GLBContainer)의 누르는 상자 하나만 받아야 하는데, 그것들이 앞에 걸리면 레이캐스트가 거기서 멈춰 아무것도 열리지 않았다
            // (「3D오브젝트가 터치가 … 간혹가다가 안되는 경우」). 예전 SetupModelCollidersAsync 는 부르지 않는다
            
            // DoubleTap3D 연결 설정
            if (!displayOnly) SetupDoubleTap3DIntegration(scale);

            // 3D 모델은 끌어서 돌리지 않는다 — 큐브만 (11-26 대표님 「3D모델의 경우 기본오브젝트처럼 움직이는 로직은 없애자. (드래그 해서 오브젝트 움직이는 것)」 —
            // 모양이 고정돼 있어야 누르는 자리가 정확하고 옆 오브젝트를 가로막지 않는다). 예전 SetupTouchRotator 는 부르지 않는다
            var rotator = glbContainer.GetComponent<CubeTouchRotator>();
            if (rotator != null) rotator.enabled = false;
            
            // 로딩 후 메모리 정리
            MemoryOptimizationAfterLoading();

            if (placeReveal)
            {
                // 장소 3D — 앵커가 아직 보이게 하지 않았으면 숨겨 둔다 (보일 때가 되면 앵커가 켠다)
                var anchor = GetComponentInParent<CustomARGeospatialCreatorAnchor>(true);
                if (anchor == null) anchor = GetComponentInChildren<CustomARGeospatialCreatorAnchor>(true);
                if (anchor != null && !anchor.MayShow)
                    foreach (var r in loadedModel.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
                if (enableSpawnEffect && spawnEffect != null) spawnEffect.RevealWhenShown(loadedModel);
            }
            // 스피너를 걷어내며 모델을 서서히 드러낸다 (머터리얼 확정 후 실행)
            else if (enableSpawnEffect && spawnEffect != null)
                spawnEffect.RevealModel(loadedModel);
            
            onComplete?.Invoke(true);
        }
        else
        {
            if (!instantiateSuccess)
            {
                LogError("[GLBModelLoader] GLB 씬 인스턴스화 실패");
                LogError("[GLBModelLoader] - 모바일 디바이스에서 인스턴스화 지원 문제");
            }
            else
            {
                LogError("[GLBModelLoader] GLB 씬 인스턴스화 후 자식 오브젝트가 없음");
                LogError("[GLBModelLoader] - GLBContainer에 모델이 생성되지 않음");
            }
            onComplete?.Invoke(false);
        }
    }

    /// <summary>
    /// GLB JSON에서 materials[]의 name + pbrMetallicRoughness.baseColorFactor를 (이름, 색) 쌍으로
    /// glTF 배열 순서 그대로 파싱. glTFast가 URP에서 InternalErrorShader로 폴백하면 머터리얼
    /// 자체 색을 못 읽으므로 JSON에서 원본 직접 추출.
    /// 이름까지 같이 뽑는 이유: glTFast는 Unity Material.name을 gltfMaterial.name 그대로 설정
    /// (BuiltInMaterialGenerator.cs:220) → 이름 매칭이 위치 기반보다 훨씬 안정적.
    /// </summary>
    private System.Collections.Generic.List<(string name, Color color)> ParseColorsFromGLBJson(byte[] glbData)
    {
        var list = new System.Collections.Generic.List<(string, Color)>();
        try
        {
            if (glbData == null || glbData.Length < 20) return list;
            // GLB 헤더: magic(4)+version(4)+length(4) = 12, 그 다음 JSON chunk header(8)
            int jsonLen = System.BitConverter.ToInt32(glbData, 12);
            string json = System.Text.Encoding.UTF8.GetString(glbData, 20, jsonLen);

            // "materials":[ 위치 찾기
            // ⚠️ 리터럴 "\"materials\":[" 로 찾으면 안 된다.
            // glTF exporter마다 공백 스타일이 다르다 — Blender 압축 출력은 공백이 없지만
            // FBX 경유로 만들어진 GLB는 "\"materials\": [" 처럼 pretty-print라 매칭에 실패하고,
            // 그러면 색 추출이 0건이 되어 모델 전체가 흰색으로 렌더링된다.
            var matsKey = System.Text.RegularExpressions.Regex.Match(json, "\"materials\"\\s*:\\s*\\[");
            if (!matsKey.Success) return list;
            int materialsStart = matsKey.Index + matsKey.Length;

            // 머터리얼 배열 끝 찾기 (대괄호 중첩 추적)
            int depth = 1;
            int matsEnd = materialsStart;
            while (matsEnd < json.Length && depth > 0)
            {
                if (json[matsEnd] == '[') depth++;
                else if (json[matsEnd] == ']') depth--;
                if (depth > 0) matsEnd++;
            }
            string matsArr = json.Substring(materialsStart, matsEnd - materialsStart);

            // 개별 머터리얼 객체 단위로 분리 (중괄호 중첩 추적) — name과 baseColorFactor를
            // 같은 객체 범위 안에서 짝지어야 순서가 어긋나지 않음.
            int i = 0;
            while (i < matsArr.Length)
            {
                if (matsArr[i] != '{') { i++; continue; }
                int objStart = i;
                int objDepth = 1;
                i++;
                while (i < matsArr.Length && objDepth > 0)
                {
                    if (matsArr[i] == '{') objDepth++;
                    else if (matsArr[i] == '}') objDepth--;
                    i++;
                }
                string obj = matsArr.Substring(objStart, i - objStart);

                string matName = null;
                var nameMatch = System.Text.RegularExpressions.Regex.Match(obj, "\"name\"\\s*:\\s*\"([^\"]*)\"");
                if (nameMatch.Success) matName = nameMatch.Groups[1].Value;

                var colorMatch = System.Text.RegularExpressions.Regex.Match(
                    obj, "\"baseColorFactor\"\\s*:\\s*\\[([^\\]]+)\\]");
                Color color = new Color(1f, 1f, 1f, 1f); // glTF 기본값(미지정 시 흰색)
                if (colorMatch.Success)
                {
                    string[] parts = colorMatch.Groups[1].Value.Split(',');
                    if (parts.Length >= 3 &&
                        float.TryParse(parts[0].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float r) &&
                        float.TryParse(parts[1].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float g) &&
                        float.TryParse(parts[2].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float b))
                    {
                        float a = 1f;
                        if (parts.Length > 3) float.TryParse(parts[3].Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out a);   // JSON 은 늘 '.' — 기기 언어(스페인어 등)로 읽으면 0.255 가 255 가 된다
                        color = new Color(r, g, b, a);
                    }
                }
                list.Add((matName, color));
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning($"[GLBModelLoader] JSON 색 파싱 예외: {ex.Message}");
        }
        return list;
    }

    /// <summary>v4 GLB 머터리얼 색 매핑 (GameObject 이름 → baseColorFactor).</summary>
    private static readonly System.Collections.Generic.Dictionary<string, Color> V4PartColors =
        new System.Collections.Generic.Dictionary<string, Color>(System.StringComparer.OrdinalIgnoreCase)
        {
            {"BodyMesh",   new Color(0.42f, 0.24f, 0.10f)}, // Fur
            {"HeadMesh",   new Color(0.42f, 0.24f, 0.10f)}, // Fur
            {"ChestMesh",  new Color(0.88f, 0.78f, 0.65f)}, // Chest
            {"BlackMesh",  new Color(0.05f, 0.04f, 0.04f)}, // Black
            {"TongueMesh", new Color(0.85f, 0.45f, 0.45f)}, // Pink
            {"TailMesh1",  new Color(0.42f, 0.24f, 0.10f)}, // Fur
            {"TailMesh2",  new Color(0.42f, 0.24f, 0.10f)}, // Fur
        };

    /// <summary>
    /// URP에서 glTFast가 머터리얼을 InternalErrorShader로 폴백 + 렌더러마다 클론해서 참조 매칭이
    /// 안 됨. GameObject 이름 기반 색 매핑(v4 GLB 전용)으로 정확히 적용 + JSON 색을 fallback으로
    /// 모든 렌더러에 강제 URP/Lit 변환.
    /// </summary>
    private void FixMaterialsFromJsonColors(GltfImport gltf, byte[] glbData)
    {
        if (loadedModel == null) return;
        bool isURP = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null &&
                     UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("Universal");
        if (!isURP) return;

        // ⚠️ 셰이더 확보는 Shader.Find에 의존하면 안 된다. 코드에서만 참조하는 셰이더는 빌드에서
        // stripped되어 Find가 null을 반환 → 원본 머터리얼(Built-In glTF 셰이더)이 그대로 남아 magenta.
        // 가장 확실한 방법은 Resources 폴더의 머터리얼 에셋을 경유하는 것 —
        // Resources 하위 에셋은 무조건 빌드에 포함되므로 그 셰이더도 함께 살아남는다.
        //   1순위: 재질 생성기의 템플릿 셰이더 — Resources/GLBSunUnlit(우팡 햇빛 명암, 12-11) → 못 쓰면 GLBFallbackUnlit(URP/Unlit)
        //   2~4순위: Shader.Find 체인 (에디터/구버전 대비)
        // 라이트 없는 AR 씬이므로 Unlit이 기본. Lit로 떨어지면 Emission으로 발색을 보정한다.
        Shader targetShader = null;
        bool useEmission = false;

        var tmplMat = GlbUnlitMaterialGenerator.Template;
        if (tmplMat != null)
        {
            targetShader = tmplMat.shader;
        }
        else
        {
            Debug.LogWarning("[GLBModelLoader] Resources/GLBFallbackUnlit 로드 실패 → Shader.Find 체인 사용");
            foreach (var candidate in new[] { "Universal Render Pipeline/Unlit",
                                              "Universal Render Pipeline/Lit",
                                              "Unlit/Color", "Sprites/Default" })
            {
                var s = Shader.Find(candidate);
                if (s != null && s.isSupported)
                {
                    targetShader = s;
                    useEmission = candidate.EndsWith("/Lit");
                    Debug.LogWarning($"[GLBModelLoader] 폴백 셰이더 채택: {candidate}");
                    break;
                }
            }
        }
        if (targetShader == null)
        {
            Debug.LogError("[GLBModelLoader] 사용 가능한 셰이더를 하나도 못 찾음 — 원본 머터리얼 유지(magenta 가능)");
            return;
        }
        DbgLog($"[dbg-GLB] 셰이더 확보: '{targetShader.name}' (emission보정={useEmission})");

        // JSON에서 (머터리얼이름, 색) 쌍 추출 — glTF 배열 순서 보존
        var jsonColorList = ParseColorsFromGLBJson(glbData);
        DbgLog($"[dbg-GLB] JSON에서 {jsonColorList.Count}개 머터리얼 (이름,색) 추출");
        var jsonColorsByName = new System.Collections.Generic.Dictionary<string, Color>(System.StringComparer.OrdinalIgnoreCase);
        bool bakedShade = false;
        foreach (var pair in jsonColorList)
        {
            if (!string.IsNullOrEmpty(pair.name) && !jsonColorsByName.ContainsKey(pair.name))
                jsonColorsByName[pair.name] = pair.color;
            if (IsBakedShadeName(pair.name)) bakedShade = true;
        }

        int byMatName = 0, byGoName = 0, byPosition = 0;
        foreach (var r in loadedModel.GetComponentsInChildren<Renderer>(true))
        {
            string goName = r.gameObject.name;

            // 머터리얼 공유 방지: r.materials (clone 인스턴스 배열)을 사용해 렌더러마다 고유 머터리얼 강제.
            // sharedMaterials면 같은 머터리얼을 참조하는 여러 렌더러가 서로의 SetColor를 덮어씀.
            var mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null) continue;

                // 색 결정은 렌더러가 아니라 "머터리얼 슬롯" 단위 — 렌더러 1개가 여러 머터리얼을
                // 갖는 일반적인 glTF(외부 제작 캐릭터 에셋 등)에서 슬롯 전체가 단색으로 덮이는 것 방지.
                Color color;
                // 1순위: glTF 머터리얼 이름 매칭. glTFast는 Material.name = gltfMaterial.name으로
                // 설정(BuiltInMaterialGenerator.cs:220) → 원본 이름 그대로 살아있어 가장 신뢰도 높음.
                string baseMatName = mats[i].name.Replace(" (Instance)", "");
                if (jsonColorsByName.TryGetValue(baseMatName, out color))
                {
                    byMatName++;
                }
                // 2순위: GameObject 이름 매핑 — v4 절차적 GLB 전용 안전망 (렌더러당 머터리얼 1개 구조에서만 유효)
                else if (V4PartColors.TryGetValue(goName, out color))
                {
                    byGoName++;
                }
                // 3순위: 슬롯 위치 기반 — 머터리얼 이름 정보가 없는 GLB용 최후 수단
                else if (jsonColorList.Count > 0)
                {
                    color = jsonColorList[i % jsonColorList.Count].color;
                    byPosition++;
                }
                else
                {
                    color = Color.white;
                }

                // 바탕 그림은 그대로 옮긴다 — 셰이더만 바꾸면 glTF 텍스처가 떨어져 그림 입힌 모델이 흰 덩어리가 된다 (10-24)
                Texture baseTex = BaseColorTexture(mats[i]);
                mats[i].shader = targetShader;
                mats[i].SetColor("_BaseColor", color.gamma);   // glTF 색은 선형 — SetColor 는 감마로 받으므로 감마로 넘긴다 (선형 그대로면 AR 에서 어둡게 보였다 · 11-13)
                if (baseTex != null) mats[i].SetTexture("_BaseMap", baseTex);
                if (!mats[i].IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT")) mats[i].SetFloat("_Surface", 0); // Opaque — 반투명(BLEND) 재질은 생성기가 맞춰 둔 그대로
                if (mats[i].HasProperty(SunOffId)) mats[i].SetFloat(SunOffId, bakedShade ? 1f : 0f);   // 명암을 미리 칠한 모델은 햇빛을 끈다 (두 번 어두워지지 않게)
                if (useEmission)
                {
                    // URP/Lit 폴백 — 라이트 없는 AR 이라 발광을 기본색과 같게 (감마로 넘기면 그 색 그대로 보인다.
                    // 예전 3배는 선형 값을 감마처럼 넘겨 어두워진 것을 메우던 것)
                    Color emColor = color.gamma;
                    emColor.a = 1f;
                    mats[i].SetColor("_EmissionColor", emColor);
                    mats[i].EnableKeyword("_EMISSION");
                    mats[i].globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
            }
            r.materials = mats; // 강제 인스턴스 적용 (슬롯 전부 처리 후 1회)

            // 진단: 렌더러의 전체 슬롯 출력 (머터리얼 인스턴스 ID로 공유 여부 확정 가능)
            var finalMats = r.materials;
            for (int i = 0; i < finalMats.Length; i++)
            {
                if (finalMats[i] == null) continue;
                bool hasEmKw = false;
                if (finalMats[i].shaderKeywords != null)
                {
                    foreach (var k in finalMats[i].shaderKeywords) { if (k == "_EMISSION") { hasEmKw = true; break; } }
                }
                DbgLog($"[dbg-GLB-mat] r='{goName}' slot={i} matID={finalMats[i].GetInstanceID()} name='{finalMats[i].name}' shader='{finalMats[i].shader.name}' base={finalMats[i].GetColor("_BaseColor")} em={finalMats[i].GetColor("_EmissionColor")} hasEmKw={hasEmKw}");
            }
        }
        DbgLog($"[dbg-GLB] {(useEmission ? "URP/Lit+Em" : "URP/Unlit")} 적용: 재질이름매칭={byMatName} GO이름매칭={byGoName} 위치폴백={byPosition}");
    }

    private static readonly int SunOffId = Shader.PropertyToID("_SunOff");

    // 명암을 미리 칠해 만든 모델의 재질 이름 — 벤처포럼 3D 로고(12-11, build_logo3d.py)는 c<색6자리>_cap · _up · _mid · _down,
    // 앞으로 손으로 칠한 모델은 이름에 _baked 를 넣는다 (docs/claude/3d-generation.md)
    private static readonly System.Text.RegularExpressions.Regex BakedShadeName =
        new System.Text.RegularExpressions.Regex(@"^c[0-9A-Fa-f]{6}_(cap|up|mid|down)$|_baked", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    public static bool IsBakedShadeName(string name) => !string.IsNullOrEmpty(name) && BakedShadeName.IsMatch(name);

    private static Texture BaseColorTexture(Material m)
    {
        foreach (var p in new[] { "baseColorTexture", "_BaseMap", "_MainTex" })
            if (m.HasProperty(p) && m.GetTexture(p) != null) return m.GetTexture(p);
        return null;
    }

    /// <summary>
    /// glTFast가 import한 AnimationClip을 loadedModel의 Animation 컴포넌트에 attach.
    /// glTFast 기본 instantiator는 자동 attach 안 함 → 수동 처리 필수.
    /// </summary>
    private void AttachAnimationClips(GltfImport gltf)
    {
        motionClips.Clear();
        if (loadedModel == null || gltf == null) return;

        // 진단: glTFast가 wrap 했는지, loadedModel이 실제 어떤 노드인지 확인
        {
            int cc = loadedModel.transform.childCount;
            string firstName = cc > 0 ? loadedModel.transform.GetChild(0).name : "<none>";
            string allChildren = "";
            for (int i = 0; i < cc; i++)
            {
                if (i > 0) allChildren += ",";
                allChildren += loadedModel.transform.GetChild(i).name;
            }
            DbgLog($"[dbg-GLB] loadedModel='{loadedModel.name}' childCount={cc} firstChild='{firstName}' allChildren=[{allChildren}]");
        }

        // ⚠️ #if UNITY_ANIMATION 가드 제거. UNITY_ANIMATION은 glTFast asmdef 안에서만 정의되고
        // Assembly-CSharp(우리 코드)에선 미정의이므로 가드를 걸면 항상 false → 안무 코드 죽음.
        // com.unity.modules.animation 패키지가 있으면 메서드는 컴파일 시점에 존재 → 직접 호출 안전.
        AnimationClip[] clips = null;
        try { clips = gltf.GetAnimationClips(); }
        catch (System.Exception ex) { Debug.LogError($"[GLBModelLoader] GetAnimationClips 예외: {ex.Message}"); return; }

        if (clips == null || clips.Length == 0)
        {
            DbgLog("[dbg-GLB] gltf.GetAnimationClips() 0개 — 정적 GLB");
            return;
        }

        // ⚠️ 핵심: glTFast의 CreateAnimationPath는 노드 path를 루트까지 "/"로 이어 만듦
        // (예: HeadMesh → "Root/HeadMesh"). loadedModel 자신이 "Root"이므로 Animation을
        // loadedModel에 붙이면 "Root"를 자기 자식에서 찾아 못 찾음 → 모든 클립 path 미해결.
        // → Animation을 glbContainer(loadedModel의 부모)에 부착해야 path가 매칭됨.
        Animation anim = glbContainer.GetComponent<Animation>();
        if (anim == null) anim = glbContainer.gameObject.AddComponent<Animation>();
        anim.wrapMode = WrapMode.Loop;

        int attachedCount = 0;
        foreach (var clip in clips)
        {
            if (clip == null) continue;
            try { clip.legacy = true; } catch { /* 일부 클립은 legacy 변경 불가 */ }
            clip.wrapMode = WrapMode.Loop;
            if (anim.GetClip(clip.name) == null) anim.AddClip(clip, clip.name);
            attachedCount++;
        }

        // ⚠️ 클립 패턴 2종 구분 — 전부 동시 레이어 재생하면 안 되는 경우가 있음:
        //  A) 파츠 분할형 (우리 절차적 v4 GLB): glTFast가 하나의 안무를 노드별로 쪼개 클립명이
        //     실제 GameObject 이름과 1:1 일치(Root/HeadMesh/TailMesh1/TailMesh2). 각 클립이 서로
        //     다른 파츠만 움직이므로 레이어별 동시 재생이 정확히 의도대로 합쳐짐.
        //  B) 완제 스켈레톤형 (Quaternius 등 외부 리깅 애셋): 클립명이 의미적 동작 이름(Walk/Attack/
        //     Idle)이고 각 클립이 스켈레톤 전체(조인트 다수)를 움직임. 이런 클립을 전부 같은 스켈레톤에
        //     동시 재생하면 Animation(legacy)은 weight=1 여러 layer 중 마지막 layer만 사실상 승리해
        //     화면엔 한 클립만 보이면서 CPU는 N배로 낭비됨(화면 끊김 원인). → 이 경우 클립 1개만 선택 재생.
        var nodeNames = new System.Collections.Generic.HashSet<string>(System.StringComparer.OrdinalIgnoreCase);
        foreach (var t in loadedModel.GetComponentsInChildren<Transform>(true)) nodeNames.Add(t.name);
        bool isPartSplitPattern = true;
        foreach (var clip in clips)
        {
            if (clip == null) continue;
            if (!nodeNames.Contains(clip.name)) { isPartSplitPattern = false; break; }
        }

        if (isPartSplitPattern)
        {
            // A) 파츠 분할형 — 전부 다른 layer에 동시 재생
            int layer = 0;
            foreach (var clip in clips)
            {
                if (clip == null) continue;
                var state = anim[clip.name];
                if (state != null)
                {
                    state.layer = layer;
                    state.weight = 1f;
                    state.wrapMode = WrapMode.Loop;
                    state.enabled = true;
                }
                motionClips.Add(clip.name);
                if (!motionOnTap) anim.Play(clip.name, PlayMode.StopSameLayer);
                layer++;
            }
            DbgLog($"[dbg-GLB] 파츠분할형 감지 — {attachedCount}개 클립 attach + {layer}개 layer로 동시 재생");
        }
        else
        {
            // B) 완제 스켈레톤형 — 자연스러운 동작 1개만 우선순위대로 선택 재생.
            // 공격/죽음처럼 어색한 클립은 기본 표시로 부적절 → 걷기/뛰기/평온 동작 우선.
            string[] preferredNames = { "Walk", "Gallop", "Dance", "Run", "Idle_2", "Idle" };
            AnimationClip chosen = null;
            foreach (var pref in preferredNames)
            {
                foreach (var clip in clips)
                {
                    if (clip != null && clip.name.IndexOf(pref, System.StringComparison.OrdinalIgnoreCase) >= 0
                        && clip.name.IndexOf('|') < 0) // "Armature|Walk" 같은 중복본 제외, 순수 이름 우선
                    {
                        chosen = clip;
                        break;
                    }
                }
                if (chosen != null) break;
            }
            if (chosen == null)
            {
                foreach (var clip in clips) { if (clip != null) { chosen = clip; break; } }
            }
            if (chosen != null)
            {
                var state = anim[chosen.name];
                if (state != null) { state.layer = 0; state.weight = 1f; state.wrapMode = WrapMode.Loop; state.enabled = true; }
                motionClips.Add(chosen.name);
                if (!motionOnTap) anim.Play(chosen.name, PlayMode.StopAll);
            }
            DbgLog($"[dbg-GLB] 완제스켈레톤형 감지 — {attachedCount}개 클립 중 '{chosen?.name}' 1개만 선택 재생");
        }

        // 11-19 L7 누르면 움직이는 모델(장소 3D) — 받자마자 돌리지 않고 움직임 첫 장면으로 멈춰 둔다 (위에서 켠 클립도 같이 끈다)
        if (motionOnTap) PoseStill(anim);
    }

    /// <summary>
    /// 로드된 GLB의 첫 애니메이션 클립을 루프 재생.
    /// GLTFast는 기본적으로 Legacy `Animation` 컴포넌트를 자동 부착함.
    /// 정적 GLB(애니 클립 0개)는 안전하게 무시. dance_anim 카테고리 자동 재생용.
    /// </summary>
    private void TryPlayAnimation()
    {
        if (!enableAnimation || loadedModel == null)
        {
            DbgLog($"[dbg-GLB] TryPlayAnimation skip — enabled={enableAnimation} loaded={loadedModel != null}");
            return;
        }
        if (motionOnTap) return;   // 11-19 L7 장소 3D 는 누를 때만 움직인다 (PlayMotion) — 첫 장면으로 멈춰 둔 것을 여기서 다시 돌리지 않게

        // 1차: Legacy Animation 컴포넌트 — AttachAnimationClips가 glbContainer에 부착했으므로 거기부터 확인
        Animation anim = glbContainer.GetComponent<Animation>();
        if (anim == null) anim = loadedModel.GetComponentInChildren<Animation>(true);
        if (anim != null && anim.GetClipCount() > 0)
        {
            // ⚠️ AttachAnimationClips가 이미 올바른 클립을 골라 재생 중일 수 있음 (완제 스켈레톤형은
            // Walk/Gallop 등을 우선순위로 선택). 여기서 무조건 "첫 attach 클립"을 재생하면 그 선택을
            // 덮어써 Attack처럼 부적절한 클립으로 되돌아감 → 이미 재생 중이면 재트리거하지 않음.
            if (anim.isPlaying)
            {
                string playingName = null;
                foreach (AnimationState s in anim) { if (anim.IsPlaying(s.name)) { playingName = s.name; break; } }
                DbgLog($"[dbg-GLB] Animation(legacy) 이미 재생 중: '{playingName}' — 재트리거 스킵");
                StartCoroutine(VerifyAnimRunning(anim, playingName ?? ""));
                return;
            }

            AnimationClip first = null;
            foreach (AnimationState s in anim) { first = s.clip; break; }
            if (first != null)
            {
                first.wrapMode = WrapMode.Loop;
                anim.wrapMode = WrapMode.Loop;
                anim.Play(first.name);
                DbgLog($"[dbg-GLB] Animation(legacy) 재생: '{first.name}' (length={first.length:F2}s)");
                StartCoroutine(VerifyAnimRunning(anim, first.name));
                return;
            }
        }

        // 2차: Animator (Mecanim) — glTFast가 이걸로 import하는 경우 다수
        Animator animator = loadedModel.GetComponentInChildren<Animator>(true);
        if (animator != null)
        {
            // 클립 직접 탐색 (controller가 비어있는 경우 다수)
            AnimationClip[] clips = animator.runtimeAnimatorController != null
                ? animator.runtimeAnimatorController.animationClips
                : null;
            if (clips == null || clips.Length == 0)
            {
                // GLB 메시 전체에서 클립 직접 찾기
                var anyAnim = loadedModel.GetComponentInChildren<Animation>(true);
                if (anyAnim == null)
                {
                    // legacy Animation 컴포넌트 추가해서 직접 재생
                    var found = new System.Collections.Generic.List<AnimationClip>();
                    foreach (var c in loadedModel.GetComponentsInChildren<AnimationClip>(true)) found.Add(c);
                    if (found.Count > 0)
                    {
                        DbgLog($"[dbg-GLB] Animator empty controller — AnimationClip {found.Count}개 발견. Animation 컴포넌트 추가해 재생");
                        var legacyAnim = animator.gameObject.AddComponent<Animation>();
                        found[0].legacy = true;
                        legacyAnim.AddClip(found[0], found[0].name);
                        legacyAnim.wrapMode = WrapMode.Loop;
                        legacyAnim.Play(found[0].name);
                        return;
                    }
                }
            }
            else
            {
                // Animator로 첫 클립 재생
                animator.Play(clips[0].name);
                DbgLog($"[dbg-GLB] Animator 재생: '{clips[0].name}' (length={clips[0].length:F2}s)");
                return;
            }
        }

        Debug.LogWarning($"[GLBModelLoader] Animation/Animator/Clip 어느 것도 못 찾음 — 정적 GLB로 표시됨");
    }

    /// <summary>
    /// 누르면 그 모델이 가진 움직임을 10초 정도 (11-19 L7 · DoubleTap3D 한 번 누르기) — 받을 때 고른 클립 그대로, 한 바퀴가 끝나는 자리에서 첫 장면으로 멈춘다.
    /// 짧은 동작(걷기 1초쯤)은 10초에 가장 가까운 바퀴 수 · 10초보다 긴 동작은 한 바퀴. 움직이는 중에 또 누르면 그 자리부터 다시 센다
    /// </summary>
    public void PlayMotion()
    {
        if (!motionOnTap || !enableAnimation || !isModelLoaded || motionClips.Count == 0 || glbContainer == null || !isActiveAndEnabled) return;
        Animation anim = glbContainer.GetComponent<Animation>();
        if (anim == null) return;
        if (motionRoutine != null) StopCoroutine(motionRoutine);
        motionRoutine = StartCoroutine(MotionFor(anim));
    }

    private IEnumerator MotionFor(Animation anim)
    {
        AnimationState lead = null;   // 가장 긴 클립 — 바퀴는 이걸로 센다
        foreach (var n in motionClips)
        {
            AnimationState st = anim[n];
            if (st == null) continue;
            st.wrapMode = WrapMode.Loop;
            st.weight = 1f;
            if (!st.enabled) { st.time = 0f; st.enabled = true; }   // 멈춰 있던 것은 첫 장면부터 · 도는 중이면 그대로 잇는다
            if (st.length > 0f && (lead == null || st.length > lead.length)) lead = st;
        }
        if (lead != null)
        {
            // 지금 바퀴 안의 자리부터 10초에 가장 가까운 바퀴 끝까지(한 바퀴 이상) — 마지막 바퀴의 한가운데까지 기다렸다가 끝을 맺는다
            // (바퀴 경계에서 남은 시간을 재면 프레임 한 장 차이로 한 바퀴가 통째로 빠진다 — 11-19 시험에서 10.42초가 9.37초로 멈춘 것)
            float cycle = lead.length;
            float pos = Mathf.Repeat(lead.time, cycle);
            float laps = Mathf.Max(1f, Mathf.Round((pos + MotionSeconds) / cycle));
            float wait = (laps - 0.5f) * cycle - pos;
            if (wait > 0f) yield return new WaitForSeconds(wait);
            // 마지막 바퀴 — 클립마다 제 끝까지 가서 서 있다가(ClampForever) 다 같이 첫 장면으로 (중간에 뚝 끊겨 튀지 않게)
            float left = 0f;
            foreach (var n in motionClips)
            {
                AnimationState st = anim[n];
                if (st == null || st.length <= 0f) continue;
                st.time = Mathf.Repeat(st.time, st.length);
                st.wrapMode = WrapMode.ClampForever;
                left = Mathf.Max(left, st.length - st.time);
            }
            yield return new WaitForSeconds(left);
        }
        motionRoutine = null;
        PoseStill(anim);
    }

    /// <summary>움직임 첫 장면으로 멈춰 둔다 (L7 — 받은 직후 · 누른 움직임이 끝난 뒤) — 모든 클립을 끄고 고른 클립의 0초를 한 번만 찍는다</summary>
    private void PoseStill(Animation anim)
    {
        if (anim == null) return;
        anim.Stop();
        if (motionClips.Count == 0) return;
        foreach (var n in motionClips)
        {
            AnimationState st = anim[n];
            if (st == null) continue;
            st.wrapMode = WrapMode.Loop;
            st.weight = 1f;
            st.time = 0f;
            st.enabled = true;
        }
        anim.Sample();
        foreach (var n in motionClips)
        {
            AnimationState st = anim[n];
            if (st != null) st.enabled = false;
        }
    }

    // 누른 움직임 중에 꺼지면(숨김 · 반납) 코루틴만 죽고 클립은 켜진 채라 다시 켜질 때 끝없이 돈다 — 꺼질 때 멈추고, 다시 켜질 때 첫 장면으로
    void OnDisable()
    {
        if (motionRoutine == null) return;
        motionRoutine = null;
        poseOnEnable = true;
        Animation anim = glbContainer != null ? glbContainer.GetComponent<Animation>() : null;
        if (anim != null) anim.Stop();
    }

    void OnEnable()
    {
        if (!poseOnEnable) return;
        poseOnEnable = false;
        if (motionOnTap && isModelLoaded && glbContainer != null) PoseStill(glbContainer.GetComponent<Animation>());
    }

    /// <summary>0.5초 후 Animation 컴포넌트가 실제로 재생 중이고 transform이 변하는지 sample 1회 확인.</summary>
    private IEnumerator VerifyAnimRunning(Animation anim, string clipName)
    {
        // 초기 transform 캐시 (loadedModel 자체 + 첫 자식들 일부)
        Vector3 rootPos0 = loadedModel != null ? loadedModel.transform.localPosition : Vector3.zero;
        Vector3 rootRot0 = loadedModel != null ? loadedModel.transform.localEulerAngles : Vector3.zero;
        var childSamples = new System.Collections.Generic.List<(string name, Vector3 pos, Vector3 rot)>();
        if (loadedModel != null)
        {
            int cc = loadedModel.transform.childCount;
            for (int i = 0; i < cc && i < 4; i++)
            {
                var c = loadedModel.transform.GetChild(i);
                childSamples.Add((c.name, c.localPosition, c.localEulerAngles));
            }
        }

        yield return new WaitForSeconds(0.5f);

        if (anim == null || loadedModel == null)
        {
            DbgLog("[dbg-GLB] VerifyAnim 0.5s: anim/loadedModel null");
            yield break;
        }

        var state = anim[clipName];
        float clipTime = state != null ? state.time : -1f;
        float clipWeight = state != null ? state.weight : -1f;
        bool stateEnabled = state != null ? state.enabled : false;
        Vector3 rootPos1 = loadedModel.transform.localPosition;
        Vector3 rootRot1 = loadedModel.transform.localEulerAngles;
        bool rootMoved = (rootPos1 - rootPos0).sqrMagnitude > 0.0001f || (rootRot1 - rootRot0).sqrMagnitude > 0.0001f;
        DbgLog($"[dbg-GLB] VerifyAnim 0.5s: isPlaying={anim.isPlaying} clipTime={clipTime:F2} weight={clipWeight:F2} enabled={stateEnabled} rootMoved={rootMoved} (pos {rootPos0}->{rootPos1})");

        // 첫 자식들도 비교
        for (int i = 0; i < childSamples.Count && i < loadedModel.transform.childCount; i++)
        {
            var c = loadedModel.transform.GetChild(i);
            var s0 = childSamples[i];
            bool childMoved = (c.localPosition - s0.pos).sqrMagnitude > 0.0001f || (c.localEulerAngles - s0.rot).sqrMagnitude > 0.0001f;
            DbgLog($"[dbg-GLB] VerifyAnim child[{i}]='{c.name}' moved={childMoved} (pos {s0.pos}->{c.localPosition} rot {s0.rot}->{c.localEulerAngles})");
        }

        // 등록된 모든 클립의 상태도 보고
        int idx = 0;
        foreach (AnimationState s in anim)
        {
            DbgLog($"[dbg-GLB] VerifyAnim state[{idx}]='{s.name}' layer={s.layer} time={s.time:F2} weight={s.weight:F2} enabled={s.enabled}");
            idx++;
        }
    }

    private void AnalyzeGLBMaterials(MeshRenderer[] renderers)
    {

        foreach (var renderer in renderers)
        {
            if (renderer.materials != null)
            {
                for (int i = 0; i < renderer.materials.Length; i++)
                {
                    Material material = renderer.materials[i];
                    if (material != null)
                    {
                        
                        // GLTFast가 어떤 셰이더를 사용했는지 상세 분석
                        AnalyzeShaderType(material);
                        
                        // 셰이더가 지원되지 않는 경우
                        if (!material.shader.isSupported)
                        {
                            LogError($"[GLBModelLoader] 지원되지 않는 셰이더: {material.shader.name}");
                            LogError("[GLBModelLoader] - Android/iPhone에서 해당 셰이더 지원 안됨");
                            LogError("[GLBModelLoader] - GLTFast 셰이더 호환성 문제");
                            LogError("[GLBModelLoader] - 대체 셰이더로 교체 필요");
                        }
                        
                        // 텍스처 분석
                        AnalyzeTextures(material);
                        
                        // 색상 분석
                        AnalyzeMaterialColors(material);
                        
                    }
                    else
                    {
                        LogError($"[GLBModelLoader] GLTFast Null 머티리얼 생성: {renderer.name} - Index {i}");
                    }
                }
            }
            else
            {
                LogError($"[GLBModelLoader] GLTFast 머티리얼 배열 생성 실패: {renderer.name}");
            }
        }
    }

    private void AnalyzeShaderType(Material material)
    {
        if (material.shader.name.Contains("glTF"))
        {
            if (material.shader.name.Contains("pbrMetallicRoughness"))
            {
            }
            else if (material.shader.name.Contains("pbrSpecularGlossiness"))
            {
            }
            else if (material.shader.name.Contains("Unlit"))
            {
            }
        }
        else if (material.shader.name.Contains("Universal Render Pipeline"))
        {
        }
        else if (material.shader.name.Contains("Standard"))
        {
        }
        else
        {
        }
    }

    private void AnalyzeTextures(Material material)
    {
        // 메인 텍스처 확인
        if (material.mainTexture != null)
        {
        }
        else
        {
            LogError($"[GLBModelLoader] GLTFast 메인 텍스처 할당 실패: {material.name}");
        }
        
        // PBR 텍스처들 확인
        CheckPBRTextures(material);
    }

    private void AnalyzeMaterialColors(Material material)
    {
        CheckMaterialColors(material);
    }

    private void CheckPBRTextures(Material material)
    {
        // 다양한 PBR 텍스처 프로퍼티 체크
        string[] metallicProps = { "_MetallicGlossMap", "_MetallicMap", "_Metallic" };
        string[] normalProps = { "_BumpMap", "_NormalMap", "_Normal" };
        string[] aoProps = { "_OcclusionMap", "_AO", "_AmbientOcclusion" };
        string[] emissionProps = { "_EmissionMap", "_Emission" };
        
        foreach (string prop in metallicProps)
        {
            if (material.HasProperty(prop))
            {
                var tex = material.GetTexture(prop);
                break;
            }
        }
        
        foreach (string prop in normalProps)
        {
            if (material.HasProperty(prop))
            {
                var tex = material.GetTexture(prop);
                break;
            }
        }
        
        foreach (string prop in aoProps)
        {
            if (material.HasProperty(prop))
            {
                var tex = material.GetTexture(prop);
                break;
            }
        }
        
        foreach (string prop in emissionProps)
        {
            if (material.HasProperty(prop))
            {
                var tex = material.GetTexture(prop);
                break;
            }
        }
    }

    private void CheckMaterialColors(Material material)
    {
        // 다양한 색상 프로퍼티 체크
        string[] colorProps = { "_Color", "_BaseColor", "_Albedo", "_MainColor" };
        
        foreach (string prop in colorProps)
        {
            if (material.HasProperty(prop))
            {
                Color color = material.GetColor(prop);
                
                // 핑크색 체크 (Missing Shader 기본 색상)
                if (Mathf.Approximately(color.r, 1f) && 
                    Mathf.Approximately(color.g, 0f) && 
                    Mathf.Approximately(color.b, 1f))
                {
                    LogError($"[GLBModelLoader] 핑크색 머티리얼 감지 - GLTFast 셰이더 문제: {material.name}");
                }
                break;
            }
        }
        
        // 메탈릭/러프니스 값 확인
        string[] metallicValueProps = { "_Metallic", "_MetallicFactor" };
        string[] smoothnessProps = { "_Glossiness", "_Smoothness", "_Roughness" };
        
        foreach (string prop in metallicValueProps)
        {
            if (material.HasProperty(prop))
            {
                float value = material.GetFloat(prop);
                break;
            }
        }
        
        foreach (string prop in smoothnessProps)
        {
            if (material.HasProperty(prop))
            {
                float value = material.GetFloat(prop);
                break;
            }
        }
    }

    private IEnumerator SetupModelCollidersAsync()
    {
        if (loadedModel == null) yield break;
        
        
        MeshRenderer[] renderers = loadedModel.GetComponentsInChildren<MeshRenderer>();
        int processedCount = 0;
        
        foreach (var renderer in renderers)
        {
            MeshCollider collider = renderer.GetComponent<MeshCollider>();
            if (collider == null)
            {
                collider = renderer.gameObject.AddComponent<MeshCollider>();
                collider.convex = true;
            }
            
            processedCount++;
            
            // 5개마다 프레임 양보
            if (processedCount % 5 == 0)
            {
                yield return null;
            }
        }
        
        // 전체 모델에 BoxCollider 추가
        BoxCollider boxCollider = loadedModel.GetComponent<BoxCollider>();
        if (boxCollider == null)
        {
            boxCollider = loadedModel.AddComponent<BoxCollider>();
        }
        
        
        // DoubleTap3D 연동 확인
        DoubleTap3D doubleTap = glbContainer.GetComponent<DoubleTap3D>();
        if (doubleTap == null)
        {
            doubleTap = glbContainer.GetComponentInChildren<DoubleTap3D>();
        }
        
        if (doubleTap != null)
        {
        }
        else
        {
            LogError("[GLBModelLoader] DoubleTap3D 컴포넌트를 GLBContainer에서 찾을 수 없음");
        }
        
        // 로드된 모델에 추가 터치 컴포넌트 설정 (선택사항)
        SetupModelTouchComponents();
    }

    private void SetupModelTouchComponents()
    {
        if (loadedModel == null) return;
        
        
        // 로드된 모델의 모든 MeshRenderer에 개별 콜라이더 확인
        MeshRenderer[] renderers = loadedModel.GetComponentsInChildren<MeshRenderer>();
        foreach (var renderer in renderers)
        {
            // MeshCollider가 있는지 확인
            MeshCollider meshCollider = renderer.GetComponent<MeshCollider>();
            if (meshCollider != null)
            {
            }
        }
        
    }

    private IEnumerator OptimizeMaterialsForMobile()
    {
        if (loadedModel == null) yield break;
        
        
        MeshRenderer[] renderers = loadedModel.GetComponentsInChildren<MeshRenderer>();
        int optimizedCount = 0;
        
        foreach (var renderer in renderers)
        {
            if (renderer.materials != null)
            {
                for (int i = 0; i < renderer.materials.Length; i++)
                {
                    Material material = renderer.materials[i];
                    if (material != null)
                    {
                        // 지원되지 않는 셰이더 체크
                        if (!material.shader.isSupported)
                        {
                            
                            // 렌더 파이프라인에 따른 셰이더 선택
                            Shader targetShader = null;
                            bool isURP = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null && 
                                        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("Universal");
                            
                            if (isURP)
                            {
                                
                                // GLTFast 6.13.0 + URP 호환성 문제 해결
                                // 1순위: GLTFast 자체 URP 셰이더
                                targetShader = Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness");
                                if (targetShader == null || !targetShader.isSupported)
                                {
                                    // 2순위: URP Lit 셰이더
                                    targetShader = Shader.Find("Universal Render Pipeline/Lit");
                                }
                                if (targetShader == null || !targetShader.isSupported)
                                {
                                    // 3순위: URP/Lit (구버전 URP)
                                    targetShader = Shader.Find("URP/Lit");
                                }
                                if (targetShader == null || !targetShader.isSupported)
                                {
                                    // 4순위: Unlit (최후의 수단)
                                    targetShader = Shader.Find("Universal Render Pipeline/Unlit");
                                    LogError("[GLBModelLoader] URP Lit 셰이더 모두 실패, Unlit으로 대체");
                                }
                                if (targetShader == null)
                                {
                                    // 5순위: 기본 Unlit
                                    targetShader = Shader.Find("Unlit/Color");
                                    LogError("[GLBModelLoader] 모든 URP 셰이더 실패, 기본 Unlit 사용");
                                }
                            }
                            else
                            {
                                targetShader = Shader.Find("Standard");
                                if (targetShader == null)
                                {
                                    LogError("[GLBModelLoader] Standard 셰이더를 찾을 수 없음");
                                    targetShader = Shader.Find("Legacy Shaders/Diffuse");
                                }
                            }
                            
                            if (targetShader != null)
                            {
                                // 기존 텍스처와 색상 정보 백업
                                Texture mainTex = material.mainTexture;
                                Color materialColor = material.HasProperty("_Color") ? material.GetColor("_Color") : Color.white;
                                Color baseColor = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : Color.white;
                                
                                
                                // 셰이더 교체
                                material.shader = targetShader;
                                
                                // 텍스처와 색상 복원
                                if (mainTex != null)
                                {
                                    if (material.HasProperty("_MainTex"))
                                    {
                                        material.SetTexture("_MainTex", mainTex);
                                    }
                                    else if (material.HasProperty("_BaseMap"))
                                    {
                                        material.SetTexture("_BaseMap", mainTex);
                                    }
                                }
                                
                                // 색상 설정
                                Color finalColor = (baseColor != Color.white) ? baseColor : materialColor;
                                if (finalColor != Color.white)
                                {
                                    if (material.HasProperty("_Color"))
                                    {
                                        material.SetColor("_Color", finalColor);
                                    }
                                    else if (material.HasProperty("_BaseColor"))
                                    {
                                        material.SetColor("_BaseColor", finalColor);
                                    }
                                }
                                
                                optimizedCount++;
                            }
                            else
                            {
                                LogError("[GLBModelLoader] 사용 가능한 대체 셰이더를 찾을 수 없음");
                            }
                        }
                        
                        // 핑크색 머티리얼 수정
                        if (material.HasProperty("_Color"))
                        {
                            Color color = material.GetColor("_Color");
                            if (Mathf.Approximately(color.r, 1f) && 
                                Mathf.Approximately(color.g, 0f) && 
                                Mathf.Approximately(color.b, 1f))
                            {
                                material.color = Color.white; // 흰색으로 변경
                                optimizedCount++;
                            }
                        }
                    }
                    
                    // 5개마다 프레임 양보
                    if (optimizedCount % 5 == 0)
                    {
                        yield return null;
                    }
                }
            }
        }
        
    }

    private void OptimizeMaterialsImmediate(MeshRenderer[] renderers)
    {
        
        int optimizedCount = 0;
        
        foreach (var renderer in renderers)
        {
            if (renderer.materials != null)
            {
                for (int i = 0; i < renderer.materials.Length; i++)
                {
                    Material material = renderer.materials[i];
                    if (material != null)
                    {
                        
                        // Built-in Standard 셰이더를 URP 셰이더로 강제 교체
                        if (material.shader.name.Contains("Standard") || !material.shader.isSupported)
                        {
                            
                            // 렌더 파이프라인 확인
                            bool isURP = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null && 
                                        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("Universal");
                            
                            if (isURP)
                            {
                                
                                // 기존 정보 백업 (더 광범위하게)
                                Texture mainTex = material.mainTexture;
                                Color materialColor = Color.white;
                                
                                // 다양한 색상 프로퍼티에서 색상 정보 수집
                                if (material.HasProperty("_Color"))
                                {
                                    materialColor = material.GetColor("_Color");
                                }
                                else if (material.HasProperty("_BaseColor"))
                                {
                                    materialColor = material.GetColor("_BaseColor");
                                }
                                
                                // GLB 파일의 실제 색상이 흰색인지 확인
                                if (materialColor == Color.white || 
                                    (Mathf.Approximately(materialColor.r, 1f) && 
                                     Mathf.Approximately(materialColor.g, 1f) && 
                                     Mathf.Approximately(materialColor.b, 1f)))
                                {
                                    
                                    // GLB 모델별 기본 색상 설정 (모델명에 따라)
                                    if (material.name.ToLower().Contains("lion"))
                                    {
                                        materialColor = new Color(0.8f, 0.6f, 0.2f, 1f); // 갈색 (사자)
                                    }
                                    else if (material.name.ToLower().Contains("love") || material.name.ToLower().Contains("heart"))
                                    {
                                        materialColor = new Color(1f, 0.2f, 0.4f, 1f); // 핑크/빨강 (하트)
                                    }
                                    else
                                    {
                                        // 일반적인 기본 색상
                                        materialColor = new Color(0.7f, 0.7f, 0.7f, 1f); // 연한 회색
                                    }
                                }
                                
                                // 추가 텍스처 정보 백업
                                Texture metallicTex = material.GetTexture("_MetallicGlossMap");
                                Texture normalTex = material.GetTexture("_BumpMap");
                                Texture occlusionTex = material.GetTexture("_OcclusionMap");
                                Texture emissionTex = material.GetTexture("_EmissionMap");
                                
                                // PBR 값들 백업
                                float metallicValue = material.HasProperty("_Metallic") ? material.GetFloat("_Metallic") : 0f;
                                float smoothnessValue = material.HasProperty("_Glossiness") ? material.GetFloat("_Glossiness") : 0.5f;
                                
                                
                                // URP Lit 셰이더로 교체
                                Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
                                if (urpShader != null && urpShader.isSupported)
                                {
                                    material.shader = urpShader;
                                    
                                    // === 색상 우선 설정 (가장 중요) ===
                                    material.SetColor("_BaseColor", materialColor);
                                    
                                    // === 텍스처 복원 ===
                                    if (mainTex != null)
                                    {
                                        material.SetTexture("_BaseMap", mainTex);
                                        
                                        // 텍스처가 있으면 색상을 약간 조정 (텍스처와 색상 조합)
                                        Color tintedColor = materialColor * 0.8f; // 약간 어둡게
                                        tintedColor.a = materialColor.a; // 알파는 유지
                                        material.SetColor("_BaseColor", tintedColor);
                                    }
                                    else
                                    {
                                        // 텍스처가 없으면 색상을 더 진하게
                                        Color pureColor = materialColor * 1.2f;
                                        pureColor.a = materialColor.a;
                                        // 값이 1을 넘지 않도록 클램프
                                        pureColor.r = Mathf.Clamp01(pureColor.r);
                                        pureColor.g = Mathf.Clamp01(pureColor.g);
                                        pureColor.b = Mathf.Clamp01(pureColor.b);
                                        material.SetColor("_BaseColor", pureColor);
                                    }
                                    
                                    // 추가 텍스처들 복원
                                    if (metallicTex != null)
                                    {
                                        material.SetTexture("_MetallicGlossMap", metallicTex);
                                    }
                                    
                                    if (normalTex != null)
                                    {
                                        material.SetTexture("_BumpMap", normalTex);
                                    }
                                    
                                    if (occlusionTex != null)
                                    {
                                        material.SetTexture("_OcclusionMap", occlusionTex);
                                    }
                                    
                                    if (emissionTex != null)
                                    {
                                        material.SetTexture("_EmissionMap", emissionTex);
                                    }
                                    
                                    // === 색상 복원 ===
                                    material.SetColor("_BaseColor", materialColor);
                                    
                                    // PBR 값들 복원
                                    material.SetFloat("_Metallic", metallicValue);
                                    material.SetFloat("_Smoothness", smoothnessValue);
                                    
                                    // 알파 블렌딩 설정 (투명도 지원)
                                    if (materialColor.a < 1.0f)
                                    {
                                        material.SetFloat("_Surface", 1); // Transparent
                                        material.SetFloat("_Blend", 0); // Alpha
                                    }
                                    
                                    optimizedCount++;
                                }
                                else
                                {
                                    LogError("[GLBModelLoader] URP Lit 셰이더를 찾을 수 없거나 지원되지 않음");
                                    
                                    // Fallback: Unlit 셰이더
                                    Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit");
                                    if (unlitShader != null)
                                    {
                                        material.shader = unlitShader;
                                        optimizedCount++;
                                    }
                                }
                            }
                        }
                        
                        // 핑크색 머티리얼 수정
                        if (material.HasProperty("_Color"))
                        {
                            Color color = material.GetColor("_Color");
                            if (Mathf.Approximately(color.r, 1f) && 
                                Mathf.Approximately(color.g, 0f) && 
                                Mathf.Approximately(color.b, 1f))
                            {
                                material.color = Color.white;
                                optimizedCount++;
                            }
                        }
                        else if (material.HasProperty("_BaseColor"))
                        {
                            Color color = material.GetColor("_BaseColor");
                            if (Mathf.Approximately(color.r, 1f) && 
                                Mathf.Approximately(color.g, 0f) && 
                                Mathf.Approximately(color.b, 1f))
                            {
                                material.SetColor("_BaseColor", Color.white);
                                optimizedCount++;
                            }
                        }
                    }
                }
            }
        }
        
    }

    private Color ExtractColorFromGLB(byte[] glbData)
    {
        try
        {
            
            // GLB 파일에서 JSON 부분 찾기
            string jsonContent = "";
            
            // GLB 헤더 건너뛰기 (12바이트)
            if (glbData.Length > 20)
            {
                // JSON chunk 길이 읽기 (4바이트, 오프셋 12)
                int jsonLength = System.BitConverter.ToInt32(glbData, 12);
                
                // 안전성 검사
                if (jsonLength > 0 && jsonLength < glbData.Length && glbData.Length > (20 + jsonLength))
                {
                    try
                    {
                        jsonContent = System.Text.Encoding.UTF8.GetString(glbData, 20, jsonLength);
                    }
                    catch (System.Exception ex)
                    {
                        LogError($"[GLBModelLoader] JSON 인코딩 실패: {ex.Message}");
                    }
                }
                else
                {
                    LogError($"[GLBModelLoader] 잘못된 JSON 청크 길이: {jsonLength}");
                }
            }
            
            if (!string.IsNullOrEmpty(jsonContent))
            {
                // baseColorFactor 찾기 (여러 패턴 시도)
                string[] searchPatterns = {
                    "\"baseColorFactor\":[",
                    "\"baseColorFactor\" : [",
                    "baseColorFactor\":[",
                    "baseColorFactor\" : ["
                };
                
                foreach (string searchKey in searchPatterns)
                {
                    int startIndex = jsonContent.IndexOf(searchKey);
                    
                    if (startIndex != -1)
                    {
                        startIndex += searchKey.Length;
                        int endIndex = jsonContent.IndexOf(']', startIndex);
                        
                        if (endIndex != -1)
                        {
                            string colorArray = jsonContent.Substring(startIndex, endIndex - startIndex);
                            
                            // 색상 값 파싱
                            try
                            {
                                string[] values = colorArray.Split(',');
                                if (values.Length >= 3)
                                {
                                    float r = float.Parse(values[0].Trim());
                                    float g = float.Parse(values[1].Trim());
                                    float b = float.Parse(values[2].Trim());
                                    float a = values.Length > 3 ? float.Parse(values[3].Trim()) : 1.0f;
                                    
                                    Color extractedColor = new Color(r, g, b, a);
                                    return extractedColor;
                                }
                            }
                            catch (System.Exception ex)
                            {
                                LogError($"[GLBModelLoader] 색상 값 파싱 실패: {ex.Message}");
                                continue; // 다음 패턴 시도
                            }
                        }
                    }
                }
                
            }
            else
            {
                LogError("[GLBModelLoader] GLB JSON 추출 실패");
            }
        }
        catch (System.Exception ex)
        {
            LogError($"[GLBModelLoader] GLB 색상 추출 예외: {ex.Message}");
        }
        
        // 기본값 반환 (Heart.glb의 실제 색상)
        Color defaultHeartColor = new Color(0.427f, 0.023f, 0.023f, 1f);
        return defaultHeartColor;
    }

    private void OptimizeMaterialsWithOriginalColor(MeshRenderer[] renderers, Color originalColor)
    {
        
        int optimizedCount = 0;
        
        foreach (var renderer in renderers)
        {
            if (renderer.materials != null)
            {
                for (int i = 0; i < renderer.materials.Length; i++)
                {
                    Material material = renderer.materials[i];
                    if (material != null)
                    {
                        
                        // Built-in Standard 셰이더를 URP 셰이더로 강제 교체
                        if (material.shader.name.Contains("Standard") || !material.shader.isSupported)
                        {
                            
                            // 렌더 파이프라인 확인
                            bool isURP = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline != null && 
                                        UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline.GetType().Name.Contains("Universal");
                            
                            if (isURP)
                            {
                                
                                // 기존 텍스처 백업
                                Texture mainTex = material.mainTexture;
                                
                                // URP Lit 셰이더로 교체
                                Shader urpShader = Shader.Find("Universal Render Pipeline/Lit");
                                if (urpShader != null && urpShader.isSupported)
                                {
                                    material.shader = urpShader;
                                    
                                    // === 원본 색상 적용 (최우선) ===
                                    material.SetColor("_BaseColor", originalColor);
                                    
                                    // 텍스처 복원
                                    if (mainTex != null)
                                    {
                                        material.SetTexture("_BaseMap", mainTex);
                                    }
                                    
                                    // PBR 설정
                                    material.SetFloat("_Metallic", 0f); // Heart.glb는 metallic 0
                                    material.SetFloat("_Smoothness", 0.45f); // roughness 0.55 → smoothness 0.45
                                    
                                    // 표면 타입 설정 (불투명)
                                    material.SetFloat("_Surface", 0); // Opaque
                                    
                                    optimizedCount++;
                                }
                                else
                                {
                                    LogError("[GLBModelLoader] URP Lit 셰이더를 찾을 수 없거나 지원되지 않음");
                                }
                            }
                        }
                        else
                        {
                            // 이미 올바른 셰이더인 경우에도 원본 색상 적용
                            if (material.HasProperty("_BaseColor"))
                            {
                                material.SetColor("_BaseColor", originalColor);
                                optimizedCount++;
                            }
                            else if (material.HasProperty("_Color"))
                            {
                                material.SetColor("_Color", originalColor);
                                optimizedCount++;
                            }
                        }
                    }
                }
            }
        }
        
    }


    /// <summary>
    /// 큐브(0000_Cube.prefab)와 동일한 드래그 회전을 GLB에도 적용.
    /// glbContainer에 붙이는 이유: CubeTouchRotator가 hit.collider == myCollider 로
    /// 자기 것인지 판별하므로, DoubleTap3D가 쓰는 BoxCollider와 같은 GameObject여야 한다.
    /// 풀에서 재사용될 때 중복 부착되지 않도록 존재 여부를 먼저 확인한다.
    /// </summary>
    private void SetupTouchRotator()
    {
        if (glbContainer == null) return;

        // 콜라이더가 없으면 회전 판정이 불가능하므로 부착하지 않는다
        if (glbContainer.GetComponent<Collider>() == null)
        {
            Debug.LogWarning("[GLBModelLoader] glbContainer에 Collider 없음 — 스와이프 회전 미적용");
            return;
        }

        var rotator = glbContainer.GetComponent<CubeTouchRotator>();
        if (rotator == null)
        {
            glbContainer.gameObject.AddComponent<CubeTouchRotator>();
            DbgLog("[dbg-GLB] 스와이프 회전 부착 완료 (glbContainer)");
        }
        else
        {
            rotator.enabled = true;
        }
    }

    public void ClearModel()
    {
        // 풀에서 재사용될 때 이전 오브젝트의 회전이 남아 새 장소가 비뚤어져 보이는 것 방지
        if (glbContainer != null)
        {
            glbContainer.localRotation = Quaternion.identity;
            if (!glbContainer.gameObject.activeSelf) glbContainer.gameObject.SetActive(true);   // 장소 3D 를 만드는 도중 끊겨 꺼진 채 남은 칸 (11-19 P1)
        }

        // 누른 움직임을 멈추고 앞 모델의 움직임 클립도 뗀다 (11-19 L7) — 남겨 두면 풀에서 다른 장소로 다시 쓸 때 이름이 같은 클립(Walk · Root/HeadMesh 등)은
        // 새 모델 것으로 바뀌지 않아(AttachAnimationClips 는 같은 이름이 있으면 붙이지 않는다) 앞 모델 움직임이 나오고, 움직임 없는 모델에서도 앞 클립이 돈다
        if (motionRoutine != null) { StopCoroutine(motionRoutine); motionRoutine = null; }
        poseOnEnable = false;
        motionClips.Clear();
        Animation oldAnim = glbContainer != null ? glbContainer.GetComponent<Animation>() : null;
        if (oldAnim != null)
        {
            oldAnim.Stop();
            var oldClips = new List<string>();
            foreach (AnimationState s in oldAnim) oldClips.Add(s.name);
            foreach (var n in oldClips) oldAnim.RemoveClip(n);
        }

        bool hadModel = loadedModel != null;
        if (loadedModel != null)
        {
            
            // 메모리 집약적 정리
            CleanupModelResources(loadedModel);
            
            DestroyImmediate(loadedModel);
            loadedModel = null;
        }
        
        // 다운로드된 파일 데이터 해제
        ClearCurrentGLBData();

        // 누르는 상자도 프리팹 크기로 — 풀에서 다른 장소로 다시 쓸 때 앞 모델 크기가 남지 않게 (11-26)
        ResetTapBox();
        
        isModelLoaded = false;
        
        // 메모리 전체 정리는 모아서 잠잠해진 뒤 한 번 (11-14 · 예전엔 여기서 매번 UnloadUnusedAssets + 강제 GC 두 번 — 모델이 없어도)
        if (hadModel) GlbMemoryJanitor.Request();
        
    }

    private void ClearCurrentGLBData()
    {
        if (currentGLBData != null)
        {
            currentGLBData = null;
        }
        
        if (!string.IsNullOrEmpty(currentGLBUrl))
        {
            currentGLBUrl = "";
        }
    }

    private void CacheGLBFile(string url, byte[] data)
    {
        if (data == null || data.Length == 0) return;
        
        
        // 캐시 크기 제한
        while (downloadedFiles.Count >= maxCachedFiles && downloadOrder.Count > 0)
        {
            string oldestUrl = downloadOrder.Dequeue();
            if (downloadedFiles.ContainsKey(oldestUrl))
            {
                byte[] oldData = downloadedFiles[oldestUrl];
                downloadedFiles.Remove(oldestUrl);
                oldData = null; // 명시적 해제
            }
        }
        
        // 새 파일 캐시
        downloadedFiles[url] = data;
        downloadOrder.Enqueue(url);
        
    }

    public static void ClearAllCache()
    {
        
        int totalSize = 0;
        foreach (var data in downloadedFiles.Values)
        {
            if (data != null)
            {
                totalSize += data.Length;
            }
        }
        
        downloadedFiles.Clear();
        downloadOrder.Clear();
        
        
        // 강제 GC
        System.GC.Collect();
    }

    public static void ClearCacheForUrl(string url)
    {
        if (downloadedFiles.ContainsKey(url))
        {
            byte[] data = downloadedFiles[url];
            downloadedFiles.Remove(url);
            data = null;
        }
    }

    public static int GetCachedFileCount()
    {
        return downloadedFiles.Count;
    }

    public static long GetCachedDataSize()
    {
        long totalSize = 0;
        foreach (var data in downloadedFiles.Values)
        {
            if (data != null)
            {
                totalSize += data.Length;
            }
        }
        return totalSize;
    }

    private void CleanupModelResources(GameObject model)
    {
        if (model == null) return;
        
        
        // 모든 MeshRenderer의 머티리얼 정리
        MeshRenderer[] renderers = model.GetComponentsInChildren<MeshRenderer>();
        foreach (var renderer in renderers)
        {
            if (renderer.materials != null)
            {
                foreach (var material in renderer.materials)
                {
                    if (material != null)
                    {
                        // 텍스처 해제
                        if (material.mainTexture != null)
                        {
                        }
                        
                        // 머티리얼 파괴 (인스턴스만)
                        if (material.name.Contains("(Instance)"))
                        {
                            DestroyImmediate(material);
                        }
                    }
                }
            }
        }
        
        // 모든 MeshFilter의 메시 정리
        MeshFilter[] meshFilters = model.GetComponentsInChildren<MeshFilter>();
        foreach (var meshFilter in meshFilters)
        {
            if (meshFilter.mesh != null)
            {
                // 메시 메모리 해제
                meshFilter.mesh.Clear();
            }
        }
        
        // 모든 MeshCollider 정리
        MeshCollider[] meshColliders = model.GetComponentsInChildren<MeshCollider>();
        foreach (var collider in meshColliders)
        {
            if (collider.sharedMesh != null)
            {
            }
        }
        
    }

    private void MemoryOptimizationAfterLoading()
    {
        
        // GLB 메시를 읽기 불가능으로 만들어 메모리 절약
        if (loadedModel != null)
        {
            MeshFilter[] meshFilters = loadedModel.GetComponentsInChildren<MeshFilter>();
            foreach (var meshFilter in meshFilters)
            {
                if (meshFilter.mesh != null)
                {
                    // 메시를 읽기 불가능으로 설정 (GPU 메모리로 이동)
                    meshFilter.mesh.UploadMeshData(true);
                }
            }
            
        }
        
        // 사용하지 않는 리소스 해제 — 모아서 한 번 (GlbMemoryJanitor · 11-14)
        GlbMemoryJanitor.Request();
        
    }

    private const float TapMargin = 1.1f;     // 누르는 상자 = 모델 크기 × 1.1
    private const float TapMinRatio = 0.3f;   // 얇은 모델(판 · 막대)도 가장 긴 변의 30% 두께는 남긴다
    private bool tapBox0Saved;
    private Vector3 tapBoxCenter0, tapBoxSize0;   // 프리팹의 누르는 상자 (모델을 지우면 이걸로)

    private void SetupDoubleTap3DIntegration(float modelScale)
    {
        if (loadedModel == null || glbContainer == null) return;
        if (glbContainer.GetComponent<DoubleTap3D>() == null) return;   // 누를 데가 없다
        FitTapBox(modelScale);
    }

    /// <summary>
    /// 누르는 상자(GLBContainer 의 BoxCollider)를 모델에 맞게 — 렌더러마다 자기 좌표의 상자 여덟 꼭짓점을 칸 좌표로 옮겨 감싼다 (R0926HuntChest.Fit 과 같은 방식).
    /// 11-26 대표님 「3D 모델링한 오브젝트의 경우 해당 오브젝트의 터치범위가 명확히 산정이 안되서 엉뚱한 곳을 터치해서 열리다보니」 —
    /// 예전엔 월드 경계(AABB) 크기를 칸 좌표에 그대로 넣어, 앵커가 돌아 있으면(최대 √2배) · 핀치로 키워 두면(최대 3배) 상자가 모델보다 훨씬 커져
    /// 옆을 눌러도 열렸고 뒤의 다른 오브젝트를 가로챘다. 줄여 두면(0.5배) 모델보다 작아졌다.
    /// 모델 배율은 등장 연출 중인 지금 값이 아니라 끝 값(modelScale)으로 잰다
    /// </summary>
    private void FitTapBox(float modelScale)
    {
        if (glbContainer == null || loadedModel == null) return;
        BoxCollider box = glbContainer.GetComponent<BoxCollider>();
        if (box == null) box = glbContainer.gameObject.AddComponent<BoxCollider>();
        if (!tapBox0Saved)
        {
            tapBoxCenter0 = box.center;
            tapBoxSize0 = box.size;
            tapBox0Saved = true;
        }
        Transform mt = loadedModel.transform;
        Matrix4x4 toBox = Matrix4x4.TRS(mt.localPosition, mt.localRotation, Vector3.one * modelScale) * mt.worldToLocalMatrix;
        bool any = false;
        var b = new Bounds();
        foreach (var r in loadedModel.GetComponentsInChildren<Renderer>(true))
        {
            Bounds lb = r.localBounds;
            if (lb.extents == Vector3.zero) continue;
            var smr = r as SkinnedMeshRenderer;
            Matrix4x4 m = toBox * (smr != null && smr.rootBone != null ? smr.rootBone : r.transform).localToWorldMatrix;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = m.MultiplyPoint3x4(lb.center + Vector3.Scale(lb.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f)));
                if (any) b.Encapsulate(c); else { b = new Bounds(c, Vector3.zero); any = true; }
            }
        }
        if (!any) return;
        Vector3 size = b.size * TapMargin;
        float floor = Mathf.Max(size.x, Mathf.Max(size.y, size.z)) * TapMinRatio;
        box.center = b.center;
        box.size = new Vector3(Mathf.Max(size.x, floor), Mathf.Max(size.y, floor), Mathf.Max(size.z, floor));
    }

    private void ResetTapBox()
    {
        BoxCollider box = glbContainer != null ? glbContainer.GetComponent<BoxCollider>() : null;
        if (box == null || !tapBox0Saved) return;
        box.center = tapBoxCenter0;
        box.size = tapBoxSize0;
    }

    /// <summary>
    /// 관리자 사이즈만 바뀌었을 때 (11-16 우팡M — DataManager.ApplyFreshPlaces) — 다시 받지 않고 지금 모델 크기만.
    /// 떠 있지 않아도 된다(다시 받기는 꺼진 오브젝트에서 실패해 큐브로 바뀐다). 누르는 칸도 같은 배율 — 모델은 칸 가운데를 축으로 커진다
    /// </summary>
    public void SetModelScale(float scale)
    {
        if (loadedModel == null || scale <= 0f) return;
        loadedModel.transform.localScale = Vector3.one * scale;
        FitTapBox(scale);
    }

    public bool HasLoadedModel()
    {
        return isModelLoaded && loadedModel != null;
    }

    public GameObject GetLoadedModel()
    {
        return loadedModel;
    }

    private void LogDebug(string message)
    {
        if (enableDetailedLogging)
        {
        }
    }

    private void LogError(string message)
    {
    }

    void OnDestroy()
    {
        ClearModel();
    }
}