using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 씬에 한글로 구워 둔 고정 글자(에디터 Apply 스크립트가 만든 칸 · 옛 씬 오브젝트)를 기기 언어로 바꾸는 번역표.
/// (12-06 대표님 「디바이스 언어가 다른 언어로 되어 있을 때 한글로 발생하지 않고 해당 언어로 다 발생해야 … 설정에서도 그렇고 반려동물 인증하라는 모달 안내에서도」)
/// · 표: Resources/i18n/*.txt — 한 줄에 ko \t en \t ja \t zh \t es. 글자 안의 줄바꿈은 \n, 탭은 \t 로 적는다. # 로 시작하는 줄은 메모.
/// · 씬을 다 읽은 뒤 한 번 — 켜 두지 않은 칸까지 글자가 표의 한국어와 똑같으면 바꿔 끼운다. 한국어 기기는 아무것도 안 한다.
/// · 코드가 넣는 문구는 지금처럼 R0926LocalizedText.Say(…) 로. R0926LocalizedText 가 붙은 칸은 그쪽이 그리므로 건너뛴다.
/// · 에디터: 표에 없는 한글 칸을 프로젝트 폴더의 .r0926_tr_missing.tsv 에 적는다 (경로 \t 글자) — 번역을 채울 목록.
/// </summary>
public static class R0926Tr
{
    private static Dictionary<string, string[]> map;

    /// <summary>표의 한국어 → 지금 언어. 없으면 그대로</summary>
    public static string T(string ko)
    {
        if (string.IsNullOrEmpty(ko)) return ko;
        string lang = AppLanguage.Code;
        if (lang == "ko") return ko;
        Load();
        return map.TryGetValue(ko, out var row) ? Pick(row, lang) : ko;
    }

    private static string Pick(string[] row, string lang)
    {
        int i = lang == "ja" ? 1 : lang == "zh" ? 2 : lang == "es" ? 3 : 0;
        string s = row[i];
        if (string.IsNullOrEmpty(s)) return row[0];
        return lang == "zh" ? ZhHant.Hant(s) : i == 0 ? ExtraLang.Pick(s) : s;   // 대만 · 홍콩 기기는 번체로 · 베트남어 · 태국어 기기는 그 말로 (12-18)
    }

    private static void Load()
    {
        if (map != null) return;
        map = new Dictionary<string, string[]>();
        foreach (var ta in Resources.LoadAll<TextAsset>("i18n"))
        {
            foreach (var raw in ta.text.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line[0] == '#') continue;
                var cols = line.Split('\t');
                if (cols.Length < 2) continue;
                var row = new string[4];
                for (int c = 0; c < 4; c++) row[c] = cols.Length > c + 1 ? Unescape(cols[c + 1]) : "";
                map[Unescape(cols[0])] = row;
            }
        }
    }

    private static string Unescape(string s) => s.IndexOf('\\') < 0 ? s : s.Replace("\\n", "\n").Replace("\\t", "\t");

    /// <summary>root 아래(켜 두지 않은 칸 포함)의 고정 글자를 바꾼다 — 나중에 프리팹을 만들어 붙인 곳에서 불러도 된다</summary>
    public static void Apply(Transform root)
    {
        if (root == null || AppLanguage.Code == "ko") return;
        foreach (var t in root.GetComponentsInChildren<Text>(true)) One(t, null);
    }

    private static void ApplyAll()
    {
        string lang = AppLanguage.Code;
        if (lang == "ko") return;
        Load();
#if UNITY_EDITOR
        var miss = new StringBuilder();
#else
        StringBuilder miss = null;
#endif
        foreach (var t in Object.FindObjectsByType<Text>(FindObjectsInactive.Include, FindObjectsSortMode.None)) One(t, miss);
#if UNITY_EDITOR
        try { System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "../.r0926_tr_missing.tsv"), miss.ToString()); }
        catch (System.Exception) { }
#endif
    }

    private static void One(Text t, StringBuilder miss)
    {
        if (t == null) return;
        Load();
        var lc = t.GetComponent<R0926LocalizedText>();
        if (lc != null) { Fill(lc, t, miss); return; }
        if (string.IsNullOrEmpty(t.text) || !HasHangul(t.text)) return;
        if (map.TryGetValue(t.text, out var row)) { t.text = Pick(row, AppLanguage.Code); return; }
        if (miss != null) miss.Append(Path(t.transform)).Append('\t').Append(t.text.Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n")).Append('\n');
    }

    /// <summary>번역 부품이 붙었는데 지금 언어 칸이 한글인 것 (에디터가 「새 글은 한국어만」으로 다섯 칸에 한국어를 넣어 둔 칸) — 표로 그 칸을 채운다.
    /// 칸에 넣어 두면 켜 두지 않은 칸이 나중에 켜질 때(Start)도 번역으로 그린다</summary>
    private static void Fill(R0926LocalizedText lc, Text t, StringBuilder miss)
    {
        string lang = AppLanguage.Code;
        string cur = lang == "ja" ? lc.ja : lang == "zh" ? lc.zh : lang == "es" ? lc.es : lc.en;
        if (string.IsNullOrEmpty(cur)) cur = lc.en;
        if (!string.IsNullOrEmpty(cur) && !HasHangul(cur)) return;
        if (string.IsNullOrEmpty(lc.ko) || !map.TryGetValue(lc.ko, out var row))
        {
            if (miss != null && !string.IsNullOrEmpty(lc.ko)) miss.Append(Path(t.transform)).Append('\t').Append(lc.ko.Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n")).Append('\n');
            return;
        }
        string v = Pick(row, lang);
        switch (lang)
        {
            case "ja": lc.ja = v; break;
            case "zh": lc.zh = v; break;
            case "es": lc.es = v; break;
            default: lc.en = v; break;
        }
        t.text = v;
    }

    private static bool HasHangul(string s)
    {
        foreach (char c in s) if (c >= '\uAC00' && c <= '\uD7A3') return true;
        return false;
    }

    private static string Path(Transform t)
    {
        string p = t.name;
        for (var x = t.parent; x != null; x = x.parent) p = x.name + "/" + p;
        return p;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        map = null;   // 도메인 다시 읽기가 꺼져 있어도 표를 새로
        ApplyAll();
        SceneManager.sceneLoaded -= OnScene;
        SceneManager.sceneLoaded += OnScene;
    }

    private static void OnScene(Scene s, LoadSceneMode m) => ApplyAll();
}
