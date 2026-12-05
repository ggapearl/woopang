using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 꾸욱 누르기 — 사장님이 손님 메뉴판에서 메뉴를 고치거나 지우고, 분류 순서를 끌어 바꾼다
/// (12-05 대표님 「가게등록한 사람이 '사용자 보는 시점' 에 있어서도 꾸욱 눌러서 버튼발생하면 삭제하거나 편집할 수 있도록 …
/// '메뉴카테고리' 에 있어서는 꾸욱 누른 채로 스와이프하면 위아래 보이는 바의 목록을 메뉴랑 같이 다 바꿀 수 있도록」).
/// · 짧게 누르면 원래 누름(Button) 그대로 · 누른 채 먼저 움직이면 몸통 굴리기(ScrollRect)로 넘기고 손을 뗄 때의 누름은 삼킨다.
/// · 가만히 seconds 를 채우면 Held — 손을 뗄 때의 누름은 삼킨다 (메뉴 상세가 같이 열리지 않게).
/// · Dragging 이 있으면 꾸욱 누른 뒤의 움직임은 Dragging · 손을 떼면 Dropped (분류 끌어 옮기기).
/// · 손가락 떨림은 봐준다 — 12-05 저녁 대표님 「각 메뉴는 아예 꾸욱 눌러도 해당 로직이 발생을 안해」: 유니티 끌기 문턱(10px)은 휴대폰에서 1mm 남짓이라
///   0.5초 누르는 동안 손가락이 조금만 떨려도 굴리기로 넘어가 꾸욱이 사라졌다 (에디터 시험은 손이 안 떨려 통과). 이제 slop(화면 폭 비율)을 넘게 움직여야 굴리기.
/// </summary>
public class R0926ShopPress : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IInitializePotentialDragHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public float seconds = 0.5f;
    [Tooltip("이만큼(화면 폭 비율) 넘게 움직여야 꾸욱이 아니라 굴리기 — 그 안의 떨림은 꾸욱을 기다린다 (iOS 길게 누르기 허용 10pt 쯤)")]
    public float slop = 0.025f;
    public Action Held;
    public Action<PointerEventData> Dragging;
    public Action Dropped;

    /// <summary>마지막 손가락 자리 (화면 좌표) · 그 카메라 — Held 때 자리를 잡는 데 쓴다</summary>
    public Vector2 Point { get; private set; }
    public Camera Cam { get; private set; }
    public bool IsHeld => held;

    private ScrollRect scroll;
    private Button button;
    private bool pressing, held, scrolling, swallow, pending;
    private float pressAt;
    private Vector2 downAt;
    private int pointer = int.MinValue;

    private ScrollRect Scroll
    {
        get
        {
            if (scroll == null && transform.parent != null) scroll = transform.parent.GetComponentInParent<ScrollRect>();
            return scroll;
        }
    }

    private void Awake() => button = GetComponent<Button>();

    private void OnDisable()
    {
        pressing = held = scrolling = pending = false;
        if (swallow && button != null) button.enabled = true;
        swallow = false;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (pressing) return;
        pressing = true;
        held = scrolling = pending = false;
        pressAt = Time.unscaledTime;
        pointer = e.pointerId;
        Point = downAt = e.position;
        Cam = e.pressEventCamera;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != pointer || !pressing) return;
        pressing = false;
        if (held && !scrolling) Dropped?.Invoke();
    }

    private void Update()
    {
        if (!pressing || held || scrolling || Time.unscaledTime - pressAt < seconds) return;
        held = true;
        if (button != null) { button.enabled = false; swallow = true; }   // 손을 뗄 때 짧은 누름으로 치지 않게
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        Held?.Invoke();
    }

    private void LateUpdate()
    {
        if (!swallow || pressing) return;
        swallow = false;
        if (button != null) button.enabled = true;
    }

    public void OnInitializePotentialDrag(PointerEventData e)
    {
        if (Scroll != null) Scroll.OnInitializePotentialDrag(e);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        Point = e.position;
        if (held) return;   // 꾸욱 누른 뒤 — 몸통은 그대로 (끌기는 OnDrag 가 받는다)
        pending = true;     // 움직이기 시작했다 — 떨림 안이면 꾸욱을 계속 기다린다
        if (Far(e.position)) StartScroll(e);
    }

    public void OnDrag(PointerEventData e)
    {
        Point = e.position;
        if (scrolling) { if (Scroll != null) Scroll.OnDrag(e); return; }
        if (held) { Dragging?.Invoke(e); return; }
        if (pending && Far(e.position)) StartScroll(e);
    }

    private float SlopPx => Mathf.Max(EventSystem.current != null ? EventSystem.current.pixelDragThreshold : 10f, Mathf.Min(Screen.width, Screen.height) * slop);

    private bool Far(Vector2 p) => (p - downAt).sqrMagnitude > SlopPx * SlopPx;

    // 떨림보다 크게 움직였다 — 꾸욱은 없던 일, 몸통 굴리기로 넘긴다
    private void StartScroll(PointerEventData e)
    {
        pending = false;
        scrolling = true;
        // 누름과 끌기를 같은 오브젝트가 받으면 유니티는 끈 뒤에도 누름을 보낸다 — 굴리고 손을 떼면 메뉴 상세가 열리던 것 (12-05 시험)
        if (button != null) { button.enabled = false; swallow = true; }
        if (Scroll != null) Scroll.OnBeginDrag(e);
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (scrolling && Scroll != null) Scroll.OnEndDrag(e);
    }

    /// <summary>가게 화면 손가락(옆으로 밀어 뒤로 · 메뉴판 끌어 닫기 — R0926ShopSheet)이 이 누름을 가져갔다 — 꾸욱은 없던 일 · 손을 뗄 때의 누름도 삼킨다</summary>
    public void Cancel()
    {
        if (!pressing || held) return;
        pending = false;
        scrolling = true;
        if (button != null) { button.enabled = false; swallow = true; }
    }
}
