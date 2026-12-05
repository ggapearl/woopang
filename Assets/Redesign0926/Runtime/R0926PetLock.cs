using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 반려동물 인증 전 — 하단 탭 「추가 · 보물찾기 · 메세지」 위 투명 덮개 (12-01 대표님 「'목록' 탭, '프로필' 탭 외에 '추가 / 보물찾기 / 메세지' 기능을 안되도록 막는거야 …
/// 해당 탭이 팝업만 발생하고 열리지 않도록」). 누르면 탭 대신 「반려동물 인증해야 사용 가능해요 — 인증 / 나중에」 창.
/// 버튼이 아니다(IPointerClickHandler) — 사용가이드 덮개가 도크의 Button 들에 다는 리스너에 걸리지 않게.
/// </summary>
[RequireComponent(typeof(Image))]
public class R0926PetLock : MonoBehaviour, IPointerClickHandler
{
    private Image hit;

    private void Awake()
    {
        hit = GetComponent<Image>();
        hit.color = new Color(0f, 0f, 0f, 0f);
    }

    private void Update()
    {
        bool want = !R0926PetGate.Allowed;
        if (hit.raycastTarget != want) hit.raycastTarget = want;
    }

    public void OnPointerClick(PointerEventData e)
    {
        if (R0926PetGate.Allowed) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        R0926PetGate.Prompt(R0926PetGate.Reason.Blocked);
    }
}
