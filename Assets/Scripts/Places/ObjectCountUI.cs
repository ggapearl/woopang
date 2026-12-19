using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// DataManager에서 발생하는 오브젝트 개수를 실시간으로 표시하는 UI
/// </summary>
public class ObjectCountUI : MonoBehaviour
{
    [Header("UI References")]
    [Tooltip("오브젝트 개수를 표시할 Text 컴포넌트")]
    public Text countText;

    [Header("Fade Settings")]
    [Tooltip("최종 완료 후 UI 표시 유지 시간 (초)")]
    public float displayDuration = 3f;

    [Tooltip("페이드아웃 시간 (초)")]
    public float fadeOutDuration = 0.5f;

    [Header("Text Display Settings")]
    [Tooltip("텍스트 변경 시 최소 표시 시간 (초)")]
    public float minDisplayTime = 3f;

    [Tooltip("데이터 없음 타임아웃 시간 (초)")]
    public float noDataTimeout = 10f;

    [Tooltip("장소 목록을 아직 못 받았을 때(인터넷 끊김·서버 응답 없음) '불러오는 중' 을 조용히 거두는 시간 (초, 표시 시작부터) — '주변에 없다' 고 하지 않는다")]
    public float notLoadedHideTimeout = 30f;

    private CanvasGroup canvasGroup;
    private DataManager dataManager;
    private float shownAt;
    private bool hiddenNotLoaded;   // 목록을 못 받아 조용히 거둔 상태 — 나중에 받아지면 'N곳을 찾았어요' 를 다시 보여 준다
    private int currentCount = 0;
    private bool isFinalCount = false;
    private Coroutine fadeOutCoroutine;
    private Coroutine timeoutCoroutine;
    private Coroutine delayedUpdateCoroutine;
    private float lastUpdateTime = 0f;

    // 지연 업데이트 큐: 가장 최신 값만 유지
    private int pendingCount = 0;
    private bool pendingIsFinal = false;
    private bool hasPendingUpdate = false;

    public int CurrentCount => currentCount;
    public bool ShowingNoData { get; private set; }

    // 다 센 뒤에 뜨는 곳 — 근처 가게 · 관광공사 · 교통 · 해외 장소는 DataManager 가 우팡 장소를 다 받아 센 뒤에(사진을 받고 · 한 프레임에 하나씩) 뜨기도 한다.
    // 알약이 보이는 동안 0.5초마다 모든 매니저를 다시 세어 늘었으면 바꾼다 (12-19 대표님 「한국에서도 API 불러오는 방식에 문제 있다면 잘 개선」 —
    // 해외에선 「1곳을 찾았어요」, 한국에선 늦게 뜬 가게 · 관광지가 빠진 수 · 떠 있는데 「주변에 없어요」가 나올 수 있었다)
    // 「주변에 없어요」를 띄운 뒤 30초 안에 장소가 뜨면 그 말이 틀렸던 것 — 알약이 걷혔어도 「N곳을 찾았어요」로 다시 보여 준다
    // (목록을 못 받아 조용히 거뒀다가 받아지면 다시 보여 주는 것과 같다 — hiddenNotLoaded)
    private const float NoDataRecheckSeconds = 30f;
    private float nextRecount;
    private float noDataAt = -999f;

    void Update()
    {
        if (canvasGroup == null || Time.unscaledTime < nextRecount) return;
        bool visibleFinal = isFinalCount && canvasGroup.alpha >= 0.01f;
        bool wrongNoData = ShowingNoData && Time.time - noDataAt <= NoDataRecheckSeconds;
        if (!visibleFinal && !wrongNoData) return;
        nextRecount = Time.unscaledTime + 0.5f;
        if (dataManager == null) dataManager = FindFirstObjectByType<DataManager>();
        if (dataManager == null) return;
        int total = dataManager.GetAllVisibleObjectCount();
        if (total <= currentCount) return;
        CancelDelayedUpdate();
        canvasGroup.alpha = 1f;   // 사라지던 중이거나 걷혔으면 다시 또렷하게 — 늘어난 수를 보여 주고 처음부터 다시 센다
        ApplyUpdate(total, true);
    }

    void Awake()
    {
        canvasGroup = GetComponent<CanvasGroup>();
        if (canvasGroup == null)
        {
            canvasGroup = gameObject.AddComponent<CanvasGroup>();
        }

        // alpha=0으로 숨김 (SetActive(false)하면 ResetUI 호출 시 Awake가 다시 비활성화하는 문제 발생)
        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
    }

    /// <summary>
    /// 오브젝트 개수 업데이트
    /// </summary>
    /// <param name="count">현재 오브젝트 개수</param>
    /// <param name="isFinal">마지막 Tier 완료 여부</param>
    public void UpdateObjectCount(int count, bool isFinal)
    {
        if (canvasGroup == null)
        {
            return;
        }

        // isFinal은 항상 즉시 처리 (지연 시 noDataTimeout과 충돌 가능)
        if (isFinal)
        {
            CancelDelayedUpdate();
            ApplyUpdate(count, true);
            return;
        }

        // 개수가 0→양수로 변할 때도 즉시 처리 ("찾고 있습니다" → "N개 찾았습니다" 전환)
        if (count > 0 && currentCount == 0 && !hasPendingUpdate)
        {
            CancelDelayedUpdate();
            ApplyUpdate(count, false);
            return;
        }

        float timeSinceLastUpdate = Time.time - lastUpdateTime;

        if (timeSinceLastUpdate < minDisplayTime)
        {
            // 이전 지연 업데이트가 있으면 최신 값으로 교체 (코루틴은 하나만 유지)
            pendingCount = count;
            pendingIsFinal = isFinal;
            hasPendingUpdate = true;

            if (delayedUpdateCoroutine == null)
            {
                delayedUpdateCoroutine = StartCoroutine(DelayedUpdate(minDisplayTime - timeSinceLastUpdate));
            }
        }
        else
        {
            CancelDelayedUpdate();
            ApplyUpdate(count, isFinal);
        }
    }

    private void CancelDelayedUpdate()
    {
        if (delayedUpdateCoroutine != null)
        {
            StopCoroutine(delayedUpdateCoroutine);
            delayedUpdateCoroutine = null;
        }
        hasPendingUpdate = false;
    }

    private IEnumerator DelayedUpdate(float delay)
    {
        yield return new WaitForSeconds(delay);

        delayedUpdateCoroutine = null;

        if (hasPendingUpdate)
        {
            hasPendingUpdate = false;
            ApplyUpdate(pendingCount, pendingIsFinal);
        }
    }

    private void ApplyUpdate(int count, bool isFinal)
    {
        currentCount = count;
        isFinalCount = isFinal;
        lastUpdateTime = Time.time;
        ShowingNoData = false;

        // 데이터가 1개라도 들어오면 타임아웃 중단
        if (count > 0 && timeoutCoroutine != null)
        {
            StopCoroutine(timeoutCoroutine);
            timeoutCoroutine = null;
        }

        UpdateText(count, isFinal);

        // 최종 완료 시 페이드아웃 시작 (데이터가 있는 경우)
        if (isFinal && count > 0)
        {
            if (hiddenNotLoaded)
            {
                hiddenNotLoaded = false;
                canvasGroup.alpha = 1f;
            }
            if (fadeOutCoroutine != null)
            {
                StopCoroutine(fadeOutCoroutine);
            }
            fadeOutCoroutine = StartCoroutine(FadeOutAfterDelay());
        }
        // 최종 완료인데 데이터가 0개인 경우
        else if (isFinal && count == 0)
        {
            if (timeoutCoroutine != null) StopCoroutine(timeoutCoroutine);
            timeoutCoroutine = StartCoroutine(HandleNoData());
        }
    }

    private void UpdateText(int count, bool isFinal)
    {
        if (countText == null) return;

        if (count == 0)
        {
            countText.text = LocalizationManager.Instance.GetText("searching_objects");
        }
        else
        {
            string template = LocalizationManager.Instance.GetText("found_objects");
            countText.text = string.Format(template, count);
        }
    }

    private IEnumerator CheckForNoDataTimeout()
    {
        yield return new WaitForSeconds(noDataTimeout);

        // 타임아웃 후에도 여전히 0개이고 최종 완료가 아니라면
        if (currentCount == 0 && !isFinalCount)
        {
            yield return StartCoroutine(HandleNoData());
        }
    }

    private IEnumerator HandleNoData()
    {
        // 장소 목록을 아직 못 받았거나 지금 연결이 끊겨 있으면 '주변에 없다' 고 하지 않는다 (끊김 안내는 R0926NetworkBanner).
        // 받을 때까지 기다리다가 notLoadedHideTimeout 이 지나면 '불러오는 중' 만 조용히 거둔다.
        bool waitedForLoad = false;
        while (!IsPlaceListLoaded() || IsOffline())
        {
            if (currentCount > 0) yield break;   // 그 사이 다른 경로로 찾았다
            if (Time.time - shownAt >= notLoadedHideTimeout)
            {
                hiddenNotLoaded = canvasGroup.alpha > 0f;   // 보이던 '불러오는 중' 을 거둔 경우만
                if (fadeOutCoroutine != null) StopCoroutine(fadeOutCoroutine);
                fadeOutCoroutine = StartCoroutine(FadeOutAfterDelay(0f));
                yield break;
            }
            waitedForLoad = true;
            yield return new WaitForSeconds(0.5f);
        }
        // 막 받았으면 배분·스폰할 시간을 준다
        if (waitedForLoad) yield return new WaitForSeconds(noDataTimeout);
        if (currentCount > 0) yield break;

        string noDataText = LocalizationManager.Instance != null
            ? LocalizationManager.Instance.GetText("no_objects_nearby")
            : "No places to show nearby";

        if (countText != null)
        {
            countText.text = noDataText;
        }
        ShowingNoData = true;
        noDataAt = Time.time;

        while (BootOverlay.Showing) yield return null;
        yield return new WaitForSeconds(3f);
        if (currentCount > 0 && isFinalCount) yield break;   // 그 사이 'N곳을 찾았어요' 로 바뀌었다 — 그쪽 페이드에 맡긴다

        if (fadeOutCoroutine != null) StopCoroutine(fadeOutCoroutine);
        fadeOutCoroutine = StartCoroutine(FadeOutAfterDelay(0f));
    }

    private bool IsPlaceListLoaded()
    {
        if (dataManager == null) dataManager = FindFirstObjectByType<DataManager>();
        return dataManager != null && dataManager.IsCacheReady;
    }

    private static bool IsOffline()
        => Application.internetReachability == NetworkReachability.NotReachable || ServerHealth.Down;

    private IEnumerator FadeOutAfterDelay(float delay = -1f)
    {
        float waitTime = (delay < 0) ? displayDuration : delay;

        // 시작 화면에 가려진 채로 사라지지 않게 — 시작 화면이 걷힌 뒤부터 센다
        while (BootOverlay.Showing) yield return null;

        if (waitTime > 0)
        {
            yield return new WaitForSeconds(waitTime);
        }

        float elapsed = 0f;
        float startAlpha = canvasGroup.alpha;

        while (elapsed < fadeOutDuration)
        {
            elapsed += Time.deltaTime;
            float t = elapsed / fadeOutDuration;
            canvasGroup.alpha = Mathf.Lerp(startAlpha, 0f, t);
            yield return null;
        }

        canvasGroup.alpha = 0f;
        canvasGroup.blocksRaycasts = false;
        fadeOutCoroutine = null;
        timeoutCoroutine = null;
    }

    /// <summary>
    /// UI를 다시 표시 (새로운 로드 시작 시)
    /// </summary>
    public void ResetUI()
    {
        // 부모가 비활성이면 활성화 시도
        if (!gameObject.activeInHierarchy)
        {
            // 부모 체인을 순회하며 비활성 부모 활성화
            Transform t = transform;
            while (t != null)
            {
                if (!t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(true);
                }
                t = t.parent;
            }
            gameObject.SetActive(true);
        }

        StopAllCoroutines();
        fadeOutCoroutine = null;
        timeoutCoroutine = null;
        delayedUpdateCoroutine = null;
        hasPendingUpdate = false;

        currentCount = 0;
        isFinalCount = false;
        lastUpdateTime = 0f;
        ShowingNoData = false;
        hiddenNotLoaded = false;
        shownAt = Time.time;
        UpdateText(0, false);

        if (canvasGroup != null)
        {
            canvasGroup.alpha = 1f;
            canvasGroup.blocksRaycasts = false;
        }

        timeoutCoroutine = StartCoroutine(CheckForNoDataTimeout());
    }
}
