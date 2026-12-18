using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// 베트남어 · 태국어 (12-18 대표님 「베트남, 태국, 인도어도 해놓자」 — 힌디어는 앱 글자 칸이 글자를 조합하지 못해 웹만).
/// 앱 문구는 다섯 말(ko/en/ja/zh/es) 묶음이라, 이 두 말의 기기는 영어를 고른 뒤 보여 주기 직전에 표로 바꾼다.
/// · 표: Resources/i18n_extra/vi.txt · th.txt — 한 줄에 영어 \t 번역. 글자 속 줄바꿈은 \n. # 줄은 메모.
///   (server/tools/extra_lang_build.py 가 앱 코드의 영어 문구를 모아 만든다.)
/// · {0} {1} 이 든 줄은 틀 — "12 places" 처럼 값이 끼워진 영어도 틀에 맞으면 바꾼다.
/// · 표에 없는 영어는 영어 그대로 (빠진 것은 영어로 보일 뿐 깨지지 않는다).
/// </summary>
public static class ExtraLang
{
    private static string code;          // 표를 읽은 말 (null = 아직)
    private static bool resolved;
    private static string extra;
    private static Dictionary<string, string> map;
    private static List<KeyValuePair<Regex, string>> templates;
    private static readonly Dictionary<string, string> cache = new Dictionary<string, string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() { resolved = false; extra = null; code = null; map = null; cache.Clear(); }   // 도메인 다시 읽기가 꺼져 있어도 플레이마다 새로

    /// <summary>지금 기기가 베트남어 · 태국어면 그 말("vi" · "th"), 아니면 null</summary>
    public static string Active
    {
        get
        {
            if (!resolved) { extra = AppLanguage.Extra; resolved = true; }
            return extra;
        }
    }

    /// <summary>영어 문구 → 기기 말 (베트남어 · 태국어 기기가 아니면 그대로)</summary>
    public static string Pick(string en)
    {
        if (string.IsNullOrEmpty(en)) return en;
        string c = Active;
        return c == null ? en : Translate(en, c);
    }

    public static string Translate(string en, string lang)
    {
        if (string.IsNullOrEmpty(en)) return en;
        Load(lang);
        if (map.TryGetValue(en, out var t)) return t;
        if (templates.Count == 0) return en;
        if (cache.TryGetValue(en, out t)) return t;
        t = en;
        foreach (var kv in templates)
        {
            var m = kv.Key.Match(en);
            if (!m.Success || Loose(kv.Key, m)) continue;
            t = kv.Value;
            for (int g = 1; g < m.Groups.Count; g++) t = t.Replace("{" + (g - 1) + "}", m.Groups[g].Value);
            break;
        }
        if (cache.Count > 3000) cache.Clear();
        cache[en] = t;
        return t;
    }

    private static void Load(string lang)
    {
        if (code == lang && map != null) return;
        code = lang;
        map = new Dictionary<string, string>(1600);
        templates = new List<KeyValuePair<Regex, string>>();
        shortTpl.Clear();
        cache.Clear();
        var ta = Resources.Load<TextAsset>("i18n_extra/" + lang);
        if (ta == null) { Debug.LogError("[ExtraLang] Resources/i18n_extra/" + lang + ".txt 없음"); return; }
        var tpl = new List<KeyValuePair<string, string>>();
        foreach (var raw in ta.text.Split('\n'))
        {
            string line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] == '#') continue;
            int tab = line.IndexOf('\t');
            if (tab <= 0 || tab == line.Length - 1) continue;
            string a = Unescape(line.Substring(0, tab)), b = Unescape(line.Substring(tab + 1));
            map[a] = b;
            if (a.Contains("{0}")) tpl.Add(new KeyValuePair<string, string>(a, b));
        }
        // 글자가 많이 박힌 틀부터 (짧은 틀이 긴 문장을 먼저 집어 가지 않게)
        tpl.Sort((x, y) => Fixed(y.Key).CompareTo(Fixed(x.Key)));
        foreach (var kv in tpl)
        {
            string rx = "^" + Regex.Replace(Regex.Escape(kv.Key), @"\\\{\d\}", "(.+?)") + "$";
            var re = new Regex(rx, RegexOptions.Singleline | RegexOptions.CultureInvariant);
            if (Regex.Replace(kv.Key, @"\{\d\}", " ").Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries).Length <= 1) shortTpl.Add(re);
            templates.Add(new KeyValuePair<Regex, string>(re, kv.Value));
        }
    }

    private static int Fixed(string s) => Regex.Replace(s, @"\{\d\}", "").Length;

    // 박힌 말이 한 단어뿐인 틀("{0} photos")이 영어 문구("Add place photos")를 집어 반만 바뀌는 것을 막는다 — 값이 영어 낱말 두 개 이상이면 틀이 아니다
    private static readonly Regex Words = new Regex(@"^[A-Za-z]+( [A-Za-z]+)+$", RegexOptions.CultureInvariant);
    private static readonly HashSet<Regex> shortTpl = new HashSet<Regex>();

    private static bool Loose(Regex rx, Match m)
    {
        if (!shortTpl.Contains(rx)) return false;
        for (int g = 1; g < m.Groups.Count; g++) if (Words.IsMatch(m.Groups[g].Value)) return true;
        return false;
    }

    private static string Unescape(string s)
    {
        if (s.IndexOf('\\') < 0) return s;
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == '\\' && i + 1 < s.Length)
            {
                char n = s[i + 1];
                if (n == 'n') { sb.Append('\n'); i++; continue; }
                if (n == 't') { sb.Append('\t'); i++; continue; }
                if (n == '\\') { sb.Append('\\'); i++; continue; }
            }
            sb.Append(s[i]);
        }
        return sb.ToString();
    }
}
