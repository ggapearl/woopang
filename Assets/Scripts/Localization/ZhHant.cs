using System.Collections.Generic;
using System.Text;
using UnityEngine;

/// <summary>
/// 간체 → 번체(대만식). 12-18 대표님 「각 디바이스에 맞게 … 레이아웃을 해치지 않는 선에서 중국어 번체」.
/// 앱의 중국어 문구는 모두 간체 한 벌(zh)이라, 대만 · 홍콩 기기(AppLanguage.IsTraditional)에서만 보여 주기 직전에 바꾼다.
/// · 표: Resources/zh_hant/zh_hant.txt (server/tools/zh_hant_build.py 가 만든다 — 서버 가입 화면과 같은 표)
/// · 낱말을 먼저(긴 것부터: 登录→登入 · 后面→後面), 없으면 글자 하나씩. 글자 수가 같거나 줄어드는 것만 있어 칸이 넘치지 않는다.
/// · 가나가 든 글(일본어)은 건드리지 않는다.
/// </summary>
public static class ZhHant
{
    private static Dictionary<char, char> chars;
    private static Dictionary<string, string> phrases;
    private static int maxLen = 1;

    /// <summary>번체로 바꿔야 하는 기기면 바꾸고, 아니면 그대로</summary>
    public static string Hant(string s) => AppLanguage.IsTraditional ? Convert(s) : s;

    public static string Convert(string s)
    {
        if (string.IsNullOrEmpty(s) || !NeedsConvert(s)) return s;
        var sb = new StringBuilder(s.Length);
        int i = 0, n = s.Length;
        while (i < n)
        {
            char c = s[i];
            if (c >= '一' && c <= '鿿')
            {
                bool hit = false;
                for (int len = Mathf.Min(maxLen, n - i); len >= 2; len--)
                {
                    if (phrases.TryGetValue(s.Substring(i, len), out var t)) { sb.Append(t); i += len; hit = true; break; }
                }
                if (hit) continue;
                sb.Append(chars.TryGetValue(c, out var tc) ? tc : c);
            }
            else sb.Append(c);
            i++;
        }
        return sb.ToString();
    }

    /// <summary>바꿀 글자가 하나라도 있나 — 한글 · 영어만인 글은 여기서 끝난다</summary>
    public static bool NeedsConvert(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        Load();
        bool han = false;
        foreach (char c in s)
        {
            if (c >= '぀' && c <= 'ヿ') return false;   // 일본어
            if (!han && c >= '一' && c <= '鿿' && (chars.ContainsKey(c) || firsts.Contains(c))) han = true;
        }
        return han;
    }

    private static HashSet<char> firsts;

    private static void Load()
    {
        if (chars != null) return;
        chars = new Dictionary<char, char>(2400);
        phrases = new Dictionary<string, string>(400);
        firsts = new HashSet<char>();
        var ta = Resources.Load<TextAsset>("zh_hant/zh_hant");
        if (ta == null) { Debug.LogError("[ZhHant] Resources/zh_hant/zh_hant.txt 없음"); return; }
        foreach (var raw in ta.text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            string a = line.Substring(0, tab), b = line.Substring(tab + 1);
            if (a.Length == 1 && b.Length == 1) chars[a[0]] = b[0];
            else if (a.Length > 1)
            {
                phrases[a] = b;
                firsts.Add(a[0]);
                if (a.Length > maxLen) maxLen = a.Length;
            }
        }
    }
}
