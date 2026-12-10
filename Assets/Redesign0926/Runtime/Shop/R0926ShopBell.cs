using System.Collections;
using SimpleJSON;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// B10 진동벨 — 주문이 준비되면 다른 창보다 위에 큰 번호를 띄우고 bellRingFor 초 동안 bellEvery 마다 진동(+ 소리)한다.
/// [받았어요] = 서버에 받음 알림(가게 화면의 「받았어요」와 같다) · [잠깐 멈추기] · 뒤로 = 멈추고 bellAgainAfter 뒤에 다시.
/// 테이블 주문은 울리지 않는다 (사장님이 자리로 가져다 준다 — 알림 한 줄만).
/// </summary>
public class R0926ShopBell : R0926ShopPage
{
    private static R0926ShopBell current;

    /// <summary>진동벨이 떠 있다</summary>
    public static bool Showing => current != null && !current.Closed;

    private JSONNode order;
    private string no;
    private Coroutine ringing;
    private bool sending;

    private R0926ShopBell(JSONNode o)
    {
        order = o;
        no = R0926ShopApi.Str(o["no"]);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => current = null;

    /// <summary>울린다 — 같은 주문이 이미 떠 있으면 처음부터 다시 울린다</summary>
    public static void Ring(JSONNode o)
    {
        if (o == null) return;
        var sheet = R0926ShopSheet.I;
        string n = R0926ShopApi.Str(o["no"]);
        if (sheet == null)
        {
            Buzz();
            R0926ShopApi.Info(string.Format(L("{0} 다 됐어요 — 받으러 오세요", "{0} is ready — come pick it up", "{0} できあがりました — 受け取りに来てください", "{0} 已做好 — 请来取餐", "{0} está listo — ven a recogerlo"), R0926ShopApi.Str(o["call_no"])));
            return;
        }
        if (Showing && current.no == n)
        {
            current.order = o;
            current.Rebuild();
            current.StartRing();
            return;
        }
        if (Showing) current.Close();
        sheet.Push(new R0926ShopBell(o));
    }

    /// <summary>그 주문을 받았다 · 닫혔다 — 떠 있으면 닫는다</summary>
    public static void StopFor(string orderNo)
    {
        if (Showing && current.no == orderNo) current.Close();
    }

    public override bool Bare => true;
    public override bool OnTop => true;

    protected override void Build()
    {
        R0926ShopUI.SafeInsets(Root, out float top, out float bottom);
        var col = R0926ShopUI.Column(Body, S.gap, S.side, top + S.gap, bottom + S.bottomPad, TextAnchor.MiddleCenter);
        col.childForceExpandHeight = false;

        R0926ShopUI.Flex(R0926ShopUI.Space(Body, 0f));
        R0926ShopUI.Label(Body, R0926ShopApi.Str(order["shop"]["name"]), S.headSize, S.sub, TextAnchor.MiddleCenter);
        R0926ShopUI.Label(Body, L("준비됐어요!", "Ready!", "できました！", "已做好！", "¡Listo!"), S.bellTitleSize, S.ink, TextAnchor.MiddleCenter, true, FontStyle.Bold);
        var num = R0926ShopUI.Label(Body, R0926ShopApi.Str(order["call_no"]), S.bigNumSize, S.gold, TextAnchor.MiddleCenter, false, FontStyle.Bold);
        R0926ShopUI.Size(num, -1f, S.bigNumSize * 1.25f);
        R0926ShopUI.Label(Body, L("카운터에서 번호를 말해 주세요", "Tell the counter your number", "カウンターで番号をお伝えください", "请在柜台报出号码", "Di tu número en el mostrador"), S.bodySize, S.sub, TextAnchor.MiddleCenter);
        string items = Lines();
        if (!string.IsNullOrEmpty(items)) Small(Body, items).alignment = TextAnchor.MiddleCenter;
        R0926ShopUI.Flex(R0926ShopUI.Space(Body, 0f));

        // 「잠깐 멈추기」와 「받았어요」를 한 줄에 (12-10 대표님) — 멈추기는 왼쪽 · 받았어요는 오른쪽 넓게
        var row = R0926ShopUI.Make("Btns", Body);
        R0926ShopUI.Row(row, S.rowGap, 0f, 0f, TextAnchor.MiddleCenter);
        R0926ShopUI.Fit(R0926ShopUI.Ghost(row, L("잠깐 멈추기", "Snooze", "一時停止", "暂停提醒", "Pausar"), S.sub, Snooze, S.ctaH), 1f).name = "Snooze";
        R0926ShopUI.Fit(R0926ShopUI.Cta(row, L("받았어요", "Got it", "受け取りました", "已取餐", "Recibido"), S.pink, Color.white, Received), 1.4f).name = "Received";
    }

    private string Lines()
    {
        var arr = R0926ShopApi.Arr(order["items"]);
        if (arr.Count == 0) return "";
        string first = R0926ShopApi.Str(arr[0]["name"]);
        int qty = 0;
        foreach (JSONNode it in arr) qty += Mathf.Max(1, it["qty"].AsInt);
        return qty > 1 ? string.Format(L("{0} 외 {1}개", "{0} +{1} more", "{0} ほか{1}点", "{0} 等{1}件", "{0} +{1} más"), first, qty - 1) : first;
    }

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    protected override void Shown(bool first)
    {
        current = this;
        if (first) StartRing();
    }

    protected override void Closing()
    {
        if (current == this) current = null;
        StopRing();
    }

    public override bool Back()
    {
        R0926ShopOrders.Snoozed(no);
        return false;
    }

    private void StartRing()
    {
        StopRing();
        ringing = Run(RingLoop());
    }

    private void StopRing()
    {
        if (ringing != null && Host != null) Host.StopCoroutine(ringing);
        ringing = null;
        var a = Audio();
        if (a != null && a.isPlaying) a.Stop();
    }

    private IEnumerator RingLoop()
    {
        float until = Time.realtimeSinceStartup + Mathf.Max(1f, S.bellRingFor);
        var a = Audio();
        while (!Closed && Time.realtimeSinceStartup < until)
        {
            Buzz();
            if (a != null && S.bellSound != null && !a.isPlaying) a.PlayOneShot(S.bellSound);
            yield return new WaitForSecondsRealtime(Mathf.Max(0.3f, S.bellEvery));
        }
        ringing = null;
    }

    private AudioSource Audio() => Host != null ? Host.GetComponent<AudioSource>() : null;

    private static void Buzz()
    {
#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private void Snooze()
    {
        R0926ShopOrders.Snoozed(no);
        Close();
    }

    private void Received()
    {
        if (sending) return;
        sending = true;
        StopRing();
        Post("/api/shop/orders/" + UnityWebRequest.EscapeURL(no) + "/received", null, (code, j) =>
        {
            sending = false;
            if (R0926ShopApi.Ok(code, j))
            {
                R0926ShopOrders.Track(j["order"]);
                Close();
                return;
            }
            R0926ShopApi.Warn(code, j);
        }, true);
    }
}
