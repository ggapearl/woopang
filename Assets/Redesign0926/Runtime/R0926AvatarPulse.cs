using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 도크 프로필 사진의 테두리. 색은 ProfileManager 가 공개 상태에 따라 칠한다(분홍 = 전체공개 · 노랑 = 팔로잉만 · 회색 = 비공개).
/// 12-05 대표님 「우측하단에 있는 프로필 외곽 핑크색(다른색의 경우에도) 외곽선이 너무 두꺼운데 작게 해주고, 해당 상태가 번지는 느낌으로 애니메이션이 작동하도록 하지말고
/// pulse 효과로 해당 테두리의 색이 살짝 번지면서 커졌다가 작아졌다를 반복하는 느낌(천천히)」 · 「진하게 테두리가 있지 않고 적당히 투명도를 넣어서 자연스럽게」 —
///  · 그 색을 받아 얇은 반투명 선 + 옅은 빛(ring — R0926PulseRing 을 원으로)으로 그린다. 예전 굵은 그림 테(outline · r0926_ring_mini)는 색만 받는 자리로 두고 그리지 않는다
///  · 전체공개면 선과 빛이 천천히 살짝 커지며 진해졌다 돌아온다(숨 · period 초). 다른 상태에선 가만히 (숨 0)
///  · 4초마다 퍼지던 물결(ripple)은 끈다
/// ring 이 연결되지 않았으면 예전 그림 테를 그대로 둔다.
/// 12-07 대표님 「메세지탭 … 우측하단 동그라미 프로필 발생하는 것처럼 … (상대방의 위치공개상태 포함)」 — 대화 줄 사진에도 같은 테(Ring0926)를 붙인다.
///  · outline 이 없으면 ring 색을 그대로 본다 — MessagePanelManager 가 상대방 공개 범위 색을 ring 에 칠한다 (분홍이면 숨)
/// </summary>
public class R0926AvatarPulse : MonoBehaviour
{
    [SerializeField] private Image outline;         // ProfileManager 가 색을 칠하는 자리 (ring 이 있으면 그리지 않는다)
    [SerializeField] private Image ripple;          // 예전 퍼지는 물결 — 늘 끈다
    [SerializeField] private R0926PulseRing ring;   // 얇은 선 + 빛
    [SerializeField] private float period = 3.6f;

    private static readonly Color Pink = new Color(0.914f, 0.325f, 0.514f);

    public R0926PulseRing Ring => ring;

    private void OnDisable()
    {
        if (ring != null) ring.Breath = 0f;
        if (ripple != null) ripple.enabled = false;
    }

    private void LateUpdate()
    {
        if (ring == null) return;
        Color c = ring.color;
        if (outline != null)
        {
            if (outline.enabled) outline.enabled = false;
            c = outline.color;
            if (ring.color != c) ring.color = c;
        }
        if (ripple != null && ripple.enabled) ripple.enabled = false;
        bool pub = Mathf.Abs(c.r - Pink.r) < 0.12f && Mathf.Abs(c.g - Pink.g) < 0.12f && Mathf.Abs(c.b - Pink.b) < 0.12f;
        // 숨: 0 → 1 → 0 부드럽게 (코사인)
        ring.Breath = pub ? 0.5f - 0.5f * Mathf.Cos(Mathf.Repeat(Time.unscaledTime, period) / period * Mathf.PI * 2f) : 0f;
    }
}
