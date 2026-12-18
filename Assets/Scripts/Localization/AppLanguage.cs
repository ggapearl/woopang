using UnityEngine;

/// <summary>
/// 앱 전체가 같은 기준으로 언어를 고르게 하는 한 곳 (ko / en / ja / zh / es).
/// LocalizationManager 설정을 먼저 보고, 아직 없으면 기기 언어로 정한다.
/// 예전엔 화면마다 systemLanguage · CultureInfo · LocalizationManager 를 섞어 써서
/// 중국어 기기(아이폰은 '간체 중국어'로 알려 줌)에서 영어가 나오는 등 화면마다 언어가 달랐다.
/// · 번체(대만 · 홍콩) 기기도 Code 는 "zh" — 문구는 간체 한 벌이고, 보여 줄 때 ZhHant 가 번체로 바꾼다 (12-18).
/// · 베트남어 · 태국어 기기는 Code 가 "en" — 영어 문구를 고른 뒤 ExtraLang 이 그 말로 바꿔 보여 준다 (Extra, 12-18).
/// · 그 밖의 언어(힌디어 …)는 영어. 힌디어는 웹 화면(가입 · 약관)만 힌디어 (WebCode).
/// </summary>
public static class AppLanguage
{
#if UNITY_EDITOR
    /// <summary>에디터 시험용 기기 언어 (ko/en/ja/zh/zh-Hant/es/vi/th) — 플레이 시험 'lang' 이 플레이를 켜기 전에 넣는다 (도메인 다시 읽기가 꺼져 있어 플레이 안까지 남는다)</summary>
    public static string EditorOverride;
#endif

    public const string HantCode = "zh-Hant";

    /// <summary>에디터 시험 언어 → 문구를 고를 다섯 말 (zh-Hant → zh, vi · th → en)</summary>
    public static string BaseOf(string code) => code == HantCode ? "zh" : code == "vi" || code == "th" ? "en" : code;

    public static string Code
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorOverride)) return BaseOf(EditorOverride);
#endif
            if (LocalizationManager.Instance != null)
            {
                string l = LocalizationManager.Instance.GetCurrentLanguage();
                if (!string.IsNullOrEmpty(l)) return l;
            }
            return FromSystem(Application.systemLanguage);
        }
    }

    /// <summary>기기가 번체 중국어(대만 · 홍콩 · 마카오)인가 — 이때만 중국어 문구를 번체로 바꿔 보여 준다</summary>
    public static bool IsTraditional
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorOverride)) return EditorOverride == HantCode;
#endif
            return Application.systemLanguage == SystemLanguage.ChineseTraditional && Code == "zh";
        }
    }

    /// <summary>영어 문구 위에 덧씌울 말 — 베트남어 "vi" · 태국어 "th", 아니면 null (ExtraLang 이 쓴다)</summary>
    public static string Extra
    {
        get
        {
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorOverride)) return EditorOverride == "vi" || EditorOverride == "th" ? EditorOverride : null;
#endif
            if (Code != "en") return null;
            switch (Application.systemLanguage)
            {
                case SystemLanguage.Vietnamese: return "vi";
                case SystemLanguage.Thai: return "th";
                default: return null;
            }
        }
    }

    /// <summary>웹 화면(가입 · 약관 · 프로필 편집)에 넘기는 언어 — 번체 zh-Hant · 베트남어 vi · 태국어 th · 힌디어 hi (서버가 그 말로 그린다)</summary>
    public static string WebCode
    {
        get
        {
            if (IsTraditional) return HantCode;
            string x = Extra;
            if (x != null) return x;
#if UNITY_EDITOR
            if (!string.IsNullOrEmpty(EditorOverride)) return EditorOverride;
#endif
            return Code == "en" && Application.systemLanguage == SystemLanguage.Hindi ? "hi" : Code;
        }
    }

    public static string FromSystem(SystemLanguage s)
    {
        switch (s)
        {
            case SystemLanguage.Korean: return "ko";
            case SystemLanguage.Japanese: return "ja";
            case SystemLanguage.Chinese:
            case SystemLanguage.ChineseSimplified:
            case SystemLanguage.ChineseTraditional: return "zh";
            case SystemLanguage.Spanish: return "es";
            default: return "en";
        }
    }

    /// <summary>SystemLanguage 로 된 번역표용. 중국어는 표마다 키가 달라(Chinese / ChineseSimplified) 고를 수 있게 한다.</summary>
    public static SystemLanguage AsSystemLanguage(bool chineseSimplified = false)
    {
        switch (Code)
        {
            case "ko": return SystemLanguage.Korean;
            case "ja": return SystemLanguage.Japanese;
            case "zh": return chineseSimplified ? SystemLanguage.ChineseSimplified : SystemLanguage.Chinese;
            case "es": return SystemLanguage.Spanish;
            default: return SystemLanguage.English;
        }
    }
}
