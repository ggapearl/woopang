using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 프로필 숫자 줄의 「등록장소」 · 「단골가게」 칸 — 팔로잉 · 팔로워 · 등록장소 · 단골가게 · 보물찾기 (12-05 대표님 「프로필에서 '단골가게도
/// '팔로잉 / 팔로워 /단골가게 / 보물찾기' 이렇게 위에서 보이도록 … '단골등록' 한 가게와 '만든장소' 를 구분해서 보이도록 해서 총 5개 숫자가 …
/// '등록장소' 를 누르면 내가 등록한 장소가 쭉 나오도록 … 이것도 공개여부를 선택해서 사람들이 볼 수 있도록」).
/// 예전엔 버튼 아래 「단골가게  N곳 · 나만 보기 ›」 줄 하나에 올린 장소와 단골가게가 섞여 있었다.
/// · 내 프로필: 두 칸 다 숫자 (공개를 꺼 두어도 나는 본다). 누르면 「나의 등록장소」 · 「나의 단골가게」 — 목록 위 줄에 공개 스위치가 따로.
/// · 남의 프로필: 그 사람이 그 목록을 공개했고 내가 팔로우할 때만 숫자 (서버 /api/regulars/peek 이 가린다) — 아니면 「-」, 누르면 까닭을 알려 준다.
/// 누르면 목록 시트가 그 목록만 보인다 (R0926Regulars.Open → R0926RegularView · 지도 R0926FriendsMap 도 그 목록만).
/// (이름이 비슷한 「단골 가게 N곳 · 크레딧 …」 줄(R0926ShopProfile)은 선결제를 한 가게 — 다른 줄이다.)
/// </summary>
public class R0926RegularProfile : MonoBehaviour
{
    [SerializeField] private Button placesButton;    // PlacesStat0926 — 등록장소
    [SerializeField] private Text placesText;
    [SerializeField] private Button regularButton;   // RegularStat0926 — 단골가게
    [SerializeField] private Text regularText;

    private const string MutedHex = "#8C959D";   // 팔로잉 · 팔로워 칸의 이름 색 (R0926ProfileLayout)

    private string shownId;
    private int gen;
    private bool dirty, following, asked;
    private R0926Regulars.PeekPart places, regular;

    private void Awake()
    {
        Wire(placesButton, () => OnTap(true));
        Wire(regularButton, () => OnTap(false));
        Forget(null);
    }

    private static void Wire(Button b, System.Action a)
    {
        if (b == null) return;
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => a());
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
        dirty = asked = false;
        places = regular = new R0926Regulars.PeekPart();
        Write();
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
            if (dirty) { dirty = false; Ask(); }   // 등록 · 해제 · 공개를 바꿨다 — 숫자를 새로
            return;
        }
        dirty = false;
        if (follow == following) return;
        following = follow;
        Ask();   // 방금 팔로우했거나 끊었다 — 볼 수 있는지가 바뀐다
    }

    private bool Mine()
    {
        var lm = LoginManager.Instance;
        return !string.IsNullOrEmpty(shownId) && lm != null && lm.IsLoggedIn && lm.CurrentUser != null && lm.CurrentUser.id == shownId;
    }

    private void Ask()
    {
        var rg = R0926Regulars.I;
        int g = ++gen;
        if (rg == null || !R0926ShopApi.LoggedIn)   // 로그인 전에는 남의 목록을 볼 수 없다
        {
            asked = true;
            places = regular = new R0926Regulars.PeekPart { why = "login" };
            Write();
            return;
        }
        StartCoroutine(rg.Peek(shownId, (ok, reg, pl) =>
        {
            if (g != gen) return;   // 그사이 다른 프로필 · 닫힘
            asked = ok;
            regular = reg;
            places = pl;
            Write();
        }));
    }

    private void Write()
    {
        Paint(placesText, places, R0926Regulars.PlacesStatWord);     // 짧은 이름 — 다섯 칸에 겹치지 않게 (12-06)
        Paint(regularText, regular, R0926Regulars.RegularStatWord);
    }

    // 숫자 + 이름 — 팔로잉 · 팔로워 칸과 같은 크기 · 색. 볼 수 없으면 「-」
    private void Paint(Text t, R0926Regulars.PeekPart p, string word)
    {
        if (t == null) return;
        string n = !asked ? "0" : p.visible ? p.count.ToString() : "-";
        string s = R0926StatLabel.Make(t, n, word, 88, 46, MutedHex);   // 칸보다 긴 이름은 글씨만 줄인다
        if (t.text != s) t.text = s;
    }

    private void OnTap(bool placesTap)
    {
        var rg = R0926Regulars.I;
        if (rg == null || string.IsNullOrEmpty(shownId) || !asked) return;
        if (UIFeedbackManager.Instance != null) UIFeedbackManager.Instance.HandleTouchFeedbackDirect();
        var p = placesTap ? places : regular;
        if (p.why == "login") { R0926ShopApi.AskLogin(); return; }
        if (!p.visible) { R0926Regulars.SayHidden(p.why, placesTap); return; }
        rg.Open(shownId, null, placesTap);   // 이름은 서버가 준다 (「ㅇㅇㅇ님의 등록장소」 · 「ㅇㅇㅇ님의 단골가게」)
    }
}
