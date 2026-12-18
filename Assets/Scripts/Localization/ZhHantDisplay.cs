using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 대만 · 홍콩 기기에서만 켜지는 마지막 그물 (12-18) — 화면에 켜져 있는 글자 칸 중 간체가 남은 것을 번체로 바꾼다.
/// 문구 대부분은 고를 때(R0926LocalizedText.Say · R0926Tr · LocalizationManager.GetText) 이미 번체가 된다.
/// 여기서 잡는 것: 화면마다 따로 둔 번역(switch 문) · 서버에서 받은 중국어(견BTI 카드 · 보물찾기 규칙 · 광고).
/// · LateUpdate 맨 끝에서 돌아 같은 프레임에 그려진다(간체가 깜빡이지 않게). 칸 목록은 3프레임마다 새로 모은다.
/// · 사용자가 지금 입력 중인 칸(InputField 의 글자 칸)은 건드리지 않는다 — 치는 글자가 바뀌면 안 된다.
/// · 번체가 아닌 기기에서는 만들어지지도 않는다.
/// </summary>
[DefaultExecutionOrder(32000)]
public class ZhHantDisplay : MonoBehaviour
{
    private readonly Dictionary<int, string> lastOut = new Dictionary<int, string>();   // 칸 id → 마지막으로 확인한 글자 (같은 글자면 건너뛴다)
    private readonly HashSet<int> skip = new HashSet<int>();                            // 입력 칸
    private readonly HashSet<int> ok = new HashSet<int>();                              // 입력 칸이 아님을 확인한 칸
    private Text[] texts = new Text[0];
    private TMP_Text[] tmps = new TMP_Text[0];
    private int frame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (!AppLanguage.IsTraditional) return;
        var go = new GameObject("ZhHantDisplay");
        DontDestroyOnLoad(go);
        go.AddComponent<ZhHantDisplay>();
    }

    private void LateUpdate()
    {
        if ((frame++ % 3) == 0)
        {
            texts = FindObjectsByType<Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            tmps = FindObjectsByType<TMP_Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (lastOut.Count > 4000) { lastOut.Clear(); ok.Clear(); }
        }
        foreach (var t in texts)
        {
            if (t == null) continue;
            string s = t.text;
            int id = t.GetInstanceID();
            if (Same(id, s) || Skip(id, t)) continue;
            string c = ZhHant.Convert(s);
            if (!ReferenceEquals(c, s) && c != s) t.text = c;
            lastOut[id] = t.text;
        }
        foreach (var t in tmps)
        {
            if (t == null) continue;
            string s = t.text;
            int id = t.GetInstanceID();
            if (Same(id, s) || Skip(id, t)) continue;
            string c = ZhHant.Convert(s);
            if (!ReferenceEquals(c, s) && c != s) t.text = c;
            lastOut[id] = t.text;
        }
    }

    private bool Same(int id, string s) => lastOut.TryGetValue(id, out var last) && ReferenceEquals(last, s);

    private bool Skip(int id, Component t)
    {
        if (skip.Contains(id)) return true;
        if (ok.Contains(id)) return false;
        var f = t.GetComponentInParent<InputField>(true);
        var tf = t.GetComponentInParent<TMP_InputField>(true);
        if ((f != null && f.textComponent == t) || (tf != null && tf.textComponent == t))
        {
            skip.Add(id);
            return true;
        }
        ok.Add(id);
        return false;
    }
}
