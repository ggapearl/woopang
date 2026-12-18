using UnityEngine;
using UnityEngine.UI;

/// <summary>고정 문구 다국어 표시 (ko/en/ja/zh/es). 언어는 LocalizationManager → 기기 언어 순.</summary>
[RequireComponent(typeof(Text))]
public class R0926LocalizedText : MonoBehaviour
{
    public string ko;
    public string en;
    public string ja;
    public string zh;
    public string es;

    private void Start()
    {
        GetComponent<Text>().text = Pick(Lang());
    }

    public static string Lang() => AppLanguage.Code;

    /// <summary>같은 칸의 문구를 바꿔 끼운다 ('수정 요청' ↔ '수정하기' 등) — Start 보다 먼저 불려도 Start 가 이 문구로 그린다</summary>
    public void Set(string ko, string en, string ja, string zh, string es)
    {
        this.ko = ko; this.en = en; this.ja = ja; this.zh = zh; this.es = es;
        GetComponent<Text>().text = Pick(Lang());
    }

    private string Pick(string lang) => Say(ko, en, ja, zh, es, lang);

    /// <summary>코드에서 바꿔 넣는 문구 (자르는 중… · 올리는 중… 등) — 언어는 위와 같은 순서로 고른다</summary>
    public static string Say(string ko, string en, string ja, string zh, string es) => Say(ko, en, ja, zh, es, Lang());

    private static string Say(string ko, string en, string ja, string zh, string es, string lang)
    {
        string s = lang switch
        {
            "ko" => ko,
            "ja" => ja,
            "zh" => ZhHant.Hant(zh),   // 대만 · 홍콩 기기는 번체로 (12-18)
            "es" => es,
            _ => ExtraLang.Pick(en)   // 베트남어 · 태국어 기기는 그 말로 (12-18)
        };
        return string.IsNullOrEmpty(s) ? en : s;
    }
}
