using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 「단골가게」 줄 — 「단골가게                12곳 ›」 (12-03 대표님 「프로필에서 '단골가게' 를 공개할 건지 … 내가 팔로우하는 사람이
/// 직접 올렸거나 단골가게 리스트를 볼 수 있도록 … 'ㅇㅇㅇ님의 단골가게' 라고 리스트가 쭉 나오고 지도에서도 그 때는 그 리스트만」).
/// · 내 프로필: 내가 올린 장소 + 단골로 등록한 곳이 한 곳이라도 있으면 뜬다 (공개를 꺼 두어도 나는 본다 — 오른쪽에 「공개」 · 「나만 보기」).
/// · 남의 프로필: 그 사람이 공개했고 내가 팔로우할 때만 (서버 /api/regulars/peek 이 가린다 — 볼 수 없으면 줄도 없다).
/// 누르면 목록 시트가 그 사람의 단골가게만 보인다 (R0926Regulars.Open → R0926RegularView · 지도 R0926FriendsMap 도 그 목록만).
/// 줄은 카드 배치(R0926ProfileLayout)의 한 항목 — 꺼져 있으면 자리를 접는다.
/// (이름이 비슷한 「단골 가게 N곳 · 크레딧 …」 줄(R0926ShopProfile)은 선결제를 한 가게 — 다른 줄이다.)
/// </summary>
public class R0926RegularProfile : MonoBehaviour
{
    [SerializeField] private GameObject row;     // RegularRow0926 — 카드 배치 항목 (켜고 끈다)
    [SerializeField] private Button button;
    [SerializeField] private Text label;         // 왼쪽 「단골가게」
    [SerializeField] private Text value;         // 오른쪽 「12곳 ›」 · 내 프로필은 「12곳 · 공개 ›」

    private string shownId;
    private int gen, count;
    private bool visible, dirty, following;

    private void Awake()
    {
        AutoConnect();
        if (button != null)
        {
            button.onClick.RemoveListener(OnTap);
            button.onClick.AddListener(OnTap);
        }
        Show(false);
    }

    private void AutoConnect()
    {
        if (row == null)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == "RegularRow0926") { row = t.gameObject; break; }
        }
        if (row == null) return;
        if (button == null) button = row.GetComponent<Button>();
        if (label == null) label = row.transform.Find("Label")?.GetComponent<Text>();
        if (value == null) value = row.transform.Find("Value")?.GetComponent<Text>();
    }

    private void OnEnable() => R0926Regulars.Changed += OnChanged;

    private void OnDisable()
    {
        R0926Regulars.Changed -= OnChanged;
        Forget(null);
    }

    private void OnChanged() => dirty = true;

    private void Forget(string id)
    {
        shownId = id;
        gen++;
        count = 0;
        visible = dirty = false;
        Show(false);
    }

    private void Update()
    {
        var pm = ProfileManager.Instance;
        string id = pm != null ? pm.CurrentProfileId : null;
        // 「팔로우 중」 버튼이 켜져 있다 = 내가 그 사람을 팔로우한다 (ProfileManager.UpdateFollowButtonUI)
        bool follow = pm != null && pm.followedButton != null && pm.followedButton.gameObject.activeSelf;
        if (id != shownId)
        {
            Forget(id);
            following = follow;
            if (!string.IsNullOrEmpty(id)) Ask();
            return;
        }
        if (string.IsNullOrEmpty(id)) return;
        if (Mine())
        {
            R0926Regulars.Touch();   // 공개 여부는 내 목록과 같이 온다 — 받으면 Changed
            if (dirty) { dirty = false; Ask(); }   // 등록 · 해제 · 공개를 바꿨다 — 곳 수 · 「공개」 글을 새로
            return;
        }
        dirty = false;
        if (follow == following) return;
        following = follow;
        if (follow) Ask();   // 방금 팔로우했다 — 공개한 사람이면 줄이 생긴다
        else { gen++; visible = false; Show(false); }   // 팔로우를 끊었다 — 더는 볼 수 없다
    }

    private bool Mine()
    {
        var lm = LoginManager.Instance;
        return !string.IsNullOrEmpty(shownId) && lm != null && lm.IsLoggedIn && lm.CurrentUser != null && lm.CurrentUser.id == shownId;
    }

    private void Ask()
    {
        var rg = R0926Regulars.I;
        if (rg == null || !R0926ShopApi.LoggedIn) { gen++; visible = false; Show(false); return; }   // 로그인 전에는 남의 단골가게를 볼 수 없다
        int g = ++gen;
        StartCoroutine(rg.Peek(shownId, (ok, n) =>
        {
            if (g != gen) return;   // 그사이 다른 프로필 · 닫힘
            count = n;
            visible = ok && n > 0;
            if (visible) Write();
            Show(visible);
        }));
    }

    private void Write()
    {
        if (label != null) label.text = R0926Regulars.Word;
        string v = R0926Regulars.CountText(count);
        if (Mine() && R0926Regulars.MineLoaded)
            v += " · " + (R0926Regulars.Public ? R0926Regulars.L("공개", "Public", "公開", "公开", "Público")
                                               : R0926Regulars.L("나만 보기", "Only me", "自分のみ", "仅自己", "Solo yo"));
        if (value != null) value.text = v + " ›";
    }

    private void Show(bool on)
    {
        if (row != null && row.activeSelf != on) row.SetActive(on);
    }

    private void OnTap()
    {
        var rg = R0926Regulars.I;
        if (rg == null || !visible || string.IsNullOrEmpty(shownId)) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        rg.Open(shownId, null);   // 이름은 서버가 준다 (「ㅇㅇㅇ님의 단골가게」)
    }
}
