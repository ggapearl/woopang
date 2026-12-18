using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 베트남어 · 태국어 기기에서만 켜지는 마지막 그물 (12-18) — 화면에 켜진 글자 칸 중 표에 있는 영어가 남은 것을 그 말로 바꾼다.
/// 문구 대부분은 고를 때(R0926LocalizedText.Say · R0926Tr · LocalizationManager.GetText) 이미 바뀐다.
/// 여기서 잡는 것: 화면마다 따로 둔 번역(switch 문 · 다섯 칸 배열)이 고른 영어.
/// · LateUpdate 맨 끝에서 돌아 같은 프레임에 그려진다(영어가 깜빡이지 않게). 칸 목록은 3프레임마다 새로 모은다.
/// · 입력 칸(InputField 의 글자 칸)은 건드리지 않는다. 다른 기기에서는 만들어지지도 않는다.
/// </summary>
[DefaultExecutionOrder(32000)]
public class ExtraLangDisplay : MonoBehaviour
{
    private readonly Dictionary<int, string> lastOut = new Dictionary<int, string>();
    private readonly HashSet<int> skip = new HashSet<int>();
    private readonly HashSet<int> ok = new HashSet<int>();
    private Text[] texts = new Text[0];
    private TMP_Text[] tmps = new TMP_Text[0];
    private string lang;
    private int frame;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        string l = ExtraLang.Active;
        if (l == null) return;
        var go = new GameObject("ExtraLangDisplay");
        DontDestroyOnLoad(go);
        go.AddComponent<ExtraLangDisplay>().lang = l;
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
            if (Latin(s))
            {
                string c = ExtraLang.Translate(s, lang);
                if (!ReferenceEquals(c, s) && c != s) t.text = c;
            }
            lastOut[id] = t.text;
        }
        foreach (var t in tmps)
        {
            if (t == null) continue;
            string s = t.text;
            int id = t.GetInstanceID();
            if (Same(id, s) || Skip(id, t)) continue;
            if (Latin(s))
            {
                string c = ExtraLang.Translate(s, lang);
                if (!ReferenceEquals(c, s) && c != s) t.text = c;
            }
            lastOut[id] = t.text;
        }
    }

    // 영어 글자가 하나라도 있는 칸만 표를 찾는다 (숫자 · 이모지 · 한글만인 칸은 건너뛴다)
    private static bool Latin(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s) if ((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z')) return true;
        return false;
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
