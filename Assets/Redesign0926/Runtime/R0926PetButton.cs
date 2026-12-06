using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「반려동물 인증」 · 「나의 반려동물」 버튼 (12-01 대표님) — 프로필 아이디 옆 배지 · 프로필 편집 아이디 옆 칸.
/// 인증 전이면 「인증 / 나중에」 창, 인증했으면 나의 반려동물 카드(기입한 내용 + 내 아이디 QR 스티커).
/// </summary>
public class R0926PetButton : MonoBehaviour
{
    [SerializeField] private Text label;
    [SerializeField] private string before = "반려동물 인증";
    [SerializeField] private string after = "나의 반려동물";
    [SerializeField] private R0926PetModal modal;

    private void OnEnable()
    {
        R0926PetGate.Changed += Paint;
        Paint();
    }

    private void OnDisable() => R0926PetGate.Changed -= Paint;

    private void Paint()
    {
        // 한국어는 Inspector 값 그대로 · 다른 언어는 기기 언어로 (12-06)
        if (label != null)
            label.text = R0926PetGate.Verified
                ? R0926LocalizedText.Say(after, "My pet", "マイペット", "我的宠物", "Mi mascota")
                : R0926LocalizedText.Say(before, "Verify pet", "ペット認証", "宠物认证", "Verificar mascota");
    }

    public void Click()
    {
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        if (modal == null) return;
        if (R0926PetGate.Verified) modal.OpenMyPet();
        else R0926PetGate.Prompt(R0926PetGate.Reason.Profile);
    }
}
