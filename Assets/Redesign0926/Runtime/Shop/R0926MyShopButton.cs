using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 내 프로필 「내 가게」 버튼 — 「프로필 편집」 바로 위 (12-08 대표님 「'내 가게' 버튼을 '프로필' 에서 '프로필 편집' 위에 '내 가게' 버튼을 하나 만들어서
/// 거기서 페이지를 들어갈 수 있도록 … 가게 페이지는 '프로필' 에서 '내 가게' 들어가서 보도록 하고 '사장' 만 설정이나 뭐 다른 걸 바꿀 수 있도록」).
///  · 내 프로필에서만 · 내가 사장님 · 직원인 가게가 있을 때만 (R0926ShopInbox) — 없으면 카드 배치(R0926ProfileLayout)에서 자리를 접는다.
///  · 받기 전 주문이 있으면 「내 가게 · 새 주문 2」.
///  · 누르면 가게 관리(사장님 웹 /shop) — 직원은 볼 수만 있고 바꾸기는 사장님만 (서버가 막는다 · core.staff_no). 주문은 메세지 탭의 가게 대화방에서.
/// Redesign0926 적용(ApplyMyShop)이 프로필 카드 Content 에 붙이고 버튼을 잇는다.
/// </summary>
public class R0926MyShopButton : MonoBehaviour
{
    [SerializeField] private GameObject row;     // MyShopButton0926 — 카드 배치 항목 (켜고 끈다)
    [SerializeField] private Button button;
    [SerializeField] private Text label;

    private void Awake()
    {
        if (row == null)
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "MyShopButton0926") { row = t.gameObject; break; }
        if (row != null && button == null) button = row.GetComponent<Button>();
        if (row != null && label == null) label = row.GetComponentInChildren<Text>(true);
        if (button != null)
        {
            button.onClick.RemoveListener(OnTap);
            button.onClick.AddListener(OnTap);
        }
        Paint();
    }

    private void OnEnable()
    {
        R0926ShopInbox.Changed += Paint;
        R0926ShopInbox.Poke();   // 프로필을 열었다 — 가게가 생겼을 수도 (직원 초대를 막 받았다)
        Paint();
    }

    private void OnDisable() => R0926ShopInbox.Changed -= Paint;

    private string shownId;

    private void Update()
    {
        var pm = ProfileManager.Instance;
        string id = pm != null ? pm.CurrentProfileId : null;
        if (id != shownId) { shownId = id; Paint(); }
    }

    private bool Mine()
    {
        var lm = LoginManager.Instance;
        return !string.IsNullOrEmpty(shownId) && lm != null && lm.IsLoggedIn && lm.CurrentUser != null && lm.CurrentUser.id == shownId;
    }

    private void Paint()
    {
        bool on = Mine() && R0926ShopInbox.Shops.Count > 0;
        if (label != null)
        {
            int n = R0926ShopInbox.TotalNew;
            label.text = n > 0 ? "내 가게  ·  새 주문 " + n : "내 가게";
        }
        if (row != null && row.activeSelf != on) row.SetActive(on);
    }

    private void OnTap()
    {
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        R0926ShopWindow.OwnerWeb("/shop");
    }
}
