using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;

/// <summary>
/// 전화번호 국가 번호 (11-30 대표님 「전화번호 기입하는 바에 있어서도 각 나라 번호(국가코드 ex. '+82 (KR)') 이 있고 그 다음에 번호가 위치하도록」).
/// 서버는 전화번호를 한 칸(phone · 20자 · 숫자와 + - ( ) 공백)으로만 둔다 — 앱은 「+82 1012345678」 꼴로 보낸다(앞의 0 은 뺀다).
/// 나라(ISO)는 서버에 없다 — +1(미국·캐나다…)·+7(러시아·카자흐스탄)처럼 번호를 같이 쓰는 나라는 이 폰에 마지막으로 저장한 나라를 기억한다.
/// 예전에 「010-…」처럼 국가 번호 없이 적어 둔 번호는 한국 휴대폰 꼴이면 한국, 아니면 앱 언어의 나라로 본다.
/// 나라 이름은 한글만 (2.0.7 — 번역은 대표님이 하라실 때만).
/// </summary>
public static class R0926DialCodes
{
    public readonly struct Country
    {
        public readonly string Iso, Code, Name;
        public Country(string iso, string code, string name) { Iso = iso; Code = code; Name = name; }
        public string Label => "+" + Code + " (" + Iso + ")";
    }

    /// <summary>목록 맨 위 '자주 찾는 나라'</summary>
    public static readonly string[] Top = { "KR", "US", "JP", "CN" };

    // 앞의 0 을 국가 번호 뒤에도 그대로 쓰는 나라 (이탈리아 유선 · 산마리노 · 코트디부아르 10자리)
    private static readonly HashSet<string> KeepZero = new HashSet<string> { "IT", "SM", "CI" };
    // 같은 번호를 쓰는 나라 — 기억한 나라가 없으면 이 나라로
    private static readonly Dictionary<string, string> SharedDefault = new Dictionary<string, string> { ["1"] = "US", ["7"] = "RU" };
    private static readonly Regex KrMobile = new Regex(@"^01[016789][0-9]{7,8}$");
    private const int NationalMax = 15;   // 「+998 」(5자) + 15 = 서버 phone 20자
    private const string RememberKey = "r0926_phone_iso_";

    private static Country C(string iso, string code, string name) => new Country(iso, code, name);

    // 북한(+850)은 넣지 않는다 · 바티칸은 이탈리아(+39)와 같다
    private static readonly Country[] Raw =
    {
        C("GH", "233", "가나"), C("GA", "241", "가봉"), C("GY", "592", "가이아나"), C("GM", "220", "감비아"), C("GT", "502", "과테말라"),
        C("GU", "1", "괌"), C("GD", "1", "그레나다"), C("GR", "30", "그리스"), C("GN", "224", "기니"), C("GW", "245", "기니비사우"),
        C("NA", "264", "나미비아"), C("NR", "674", "나우루"), C("NG", "234", "나이지리아"), C("SS", "211", "남수단"), C("ZA", "27", "남아프리카 공화국"),
        C("NL", "31", "네덜란드"), C("NP", "977", "네팔"), C("NO", "47", "노르웨이"), C("NZ", "64", "뉴질랜드"), C("NC", "687", "뉴칼레도니아"),
        C("NE", "227", "니제르"), C("NI", "505", "니카라과"),
        C("TW", "886", "대만"), C("KR", "82", "대한민국"), C("DK", "45", "덴마크"), C("DO", "1", "도미니카 공화국"), C("DM", "1", "도미니카 연방"),
        C("DE", "49", "독일"), C("TL", "670", "동티모르"),
        C("LA", "856", "라오스"), C("LR", "231", "라이베리아"), C("LV", "371", "라트비아"), C("RU", "7", "러시아"), C("LB", "961", "레바논"),
        C("LS", "266", "레소토"), C("RO", "40", "루마니아"), C("LU", "352", "룩셈부르크"), C("RW", "250", "르완다"), C("LY", "218", "리비아"),
        C("LT", "370", "리투아니아"), C("LI", "423", "리히텐슈타인"),
        C("MG", "261", "마다가스카르"), C("MH", "692", "마셜 제도"), C("MO", "853", "마카오"), C("MW", "265", "말라위"), C("MY", "60", "말레이시아"),
        C("ML", "223", "말리"), C("MX", "52", "멕시코"), C("MC", "377", "모나코"), C("MA", "212", "모로코"), C("MU", "230", "모리셔스"),
        C("MR", "222", "모리타니"), C("MZ", "258", "모잠비크"), C("ME", "382", "몬테네그로"), C("MD", "373", "몰도바"), C("MV", "960", "몰디브"),
        C("MT", "356", "몰타"), C("MN", "976", "몽골"), C("US", "1", "미국"), C("MM", "95", "미얀마"), C("FM", "691", "미크로네시아"),
        C("VU", "678", "바누아투"), C("BH", "973", "바레인"), C("BB", "1", "바베이도스"), C("BS", "1", "바하마"), C("BD", "880", "방글라데시"),
        C("BJ", "229", "베냉"), C("VE", "58", "베네수엘라"), C("VN", "84", "베트남"), C("BE", "32", "벨기에"), C("BY", "375", "벨라루스"),
        C("BZ", "501", "벨리즈"), C("BA", "387", "보스니아 헤르체고비나"), C("BW", "267", "보츠와나"), C("BO", "591", "볼리비아"), C("BI", "257", "부룬디"),
        C("BF", "226", "부르키나파소"), C("BT", "975", "부탄"), C("MK", "389", "북마케도니아"), C("BG", "359", "불가리아"), C("BR", "55", "브라질"),
        C("BN", "673", "브루나이"),
        C("WS", "685", "사모아"), C("SA", "966", "사우디아라비아"), C("MP", "1", "사이판 (북마리아나 제도)"), C("SM", "378", "산마리노"), C("ST", "239", "상투메 프린시페"),
        C("SN", "221", "세네갈"), C("RS", "381", "세르비아"), C("SC", "248", "세이셸"), C("LC", "1", "세인트루시아"), C("VC", "1", "세인트빈센트 그레나딘"),
        C("KN", "1", "세인트키츠 네비스"), C("SO", "252", "소말리아"), C("SB", "677", "솔로몬 제도"), C("SD", "249", "수단"), C("SR", "597", "수리남"),
        C("LK", "94", "스리랑카"), C("SE", "46", "스웨덴"), C("CH", "41", "스위스"), C("ES", "34", "스페인"), C("SK", "421", "슬로바키아"),
        C("SI", "386", "슬로베니아"), C("SY", "963", "시리아"), C("SL", "232", "시에라리온"), C("SG", "65", "싱가포르"),
        C("AE", "971", "아랍에미리트"), C("AM", "374", "아르메니아"), C("AR", "54", "아르헨티나"), C("IS", "354", "아이슬란드"), C("HT", "509", "아이티"),
        C("IE", "353", "아일랜드"), C("AZ", "994", "아제르바이잔"), C("AF", "93", "아프가니스탄"), C("AD", "376", "안도라"), C("AL", "355", "알바니아"),
        C("DZ", "213", "알제리"), C("AO", "244", "앙골라"), C("AG", "1", "앤티가 바부다"), C("ER", "291", "에리트레아"), C("SZ", "268", "에스와티니"),
        C("EE", "372", "에스토니아"), C("EC", "593", "에콰도르"), C("ET", "251", "에티오피아"), C("SV", "503", "엘살바도르"), C("GB", "44", "영국"),
        C("YE", "967", "예멘"), C("OM", "968", "오만"), C("AT", "43", "오스트리아"), C("HN", "504", "온두라스"), C("JO", "962", "요르단"),
        C("UG", "256", "우간다"), C("UY", "598", "우루과이"), C("UZ", "998", "우즈베키스탄"), C("UA", "380", "우크라이나"), C("IQ", "964", "이라크"),
        C("IR", "98", "이란"), C("IL", "972", "이스라엘"), C("EG", "20", "이집트"), C("IT", "39", "이탈리아"), C("IN", "91", "인도"),
        C("ID", "62", "인도네시아"), C("JP", "81", "일본"),
        C("JM", "1", "자메이카"), C("ZM", "260", "잠비아"), C("GQ", "240", "적도 기니"), C("GE", "995", "조지아"), C("CN", "86", "중국"),
        C("CF", "236", "중앙아프리카 공화국"), C("DJ", "253", "지부티"), C("ZW", "263", "짐바브웨"),
        C("TD", "235", "차드"), C("CZ", "420", "체코"), C("CL", "56", "칠레"),
        C("CM", "237", "카메룬"), C("CV", "238", "카보베르데"), C("KZ", "7", "카자흐스탄"), C("QA", "974", "카타르"), C("KH", "855", "캄보디아"),
        C("CA", "1", "캐나다"), C("KE", "254", "케냐"), C("KM", "269", "코모로"), C("XK", "383", "코소보"), C("CR", "506", "코스타리카"),
        C("CI", "225", "코트디부아르"), C("CO", "57", "콜롬비아"), C("CG", "242", "콩고 공화국"), C("CD", "243", "콩고 민주 공화국"), C("CU", "53", "쿠바"),
        C("KW", "965", "쿠웨이트"), C("HR", "385", "크로아티아"), C("KG", "996", "키르기스스탄"), C("KI", "686", "키리바시"), C("CY", "357", "키프로스"),
        C("TJ", "992", "타지키스탄"), C("TZ", "255", "탄자니아"), C("TH", "66", "태국"), C("TG", "228", "토고"), C("TO", "676", "통가"),
        C("TM", "993", "투르크메니스탄"), C("TV", "688", "투발루"), C("TN", "216", "튀니지"), C("TR", "90", "튀르키예"), C("TT", "1", "트리니다드 토바고"),
        C("PA", "507", "파나마"), C("PY", "595", "파라과이"), C("PK", "92", "파키스탄"), C("PG", "675", "파푸아뉴기니"), C("PW", "680", "팔라우"),
        C("PS", "970", "팔레스타인"), C("PE", "51", "페루"), C("PT", "351", "포르투갈"), C("PL", "48", "폴란드"), C("PR", "1", "푸에르토리코"),
        C("FR", "33", "프랑스"), C("PF", "689", "프랑스령 폴리네시아"), C("FJ", "679", "피지"), C("FI", "358", "핀란드"), C("PH", "63", "필리핀"),
        C("HU", "36", "헝가리"), C("AU", "61", "호주"), C("HK", "852", "홍콩"),
    };

    private static Country[] sorted;
    private static Dictionary<string, Country> byIso;
    private static HashSet<string> codes;

    /// <summary>모든 나라 — 가나다 순</summary>
    public static Country[] All
    {
        get
        {
            if (sorted == null)
            {
                sorted = (Country[])Raw.Clone();
                Array.Sort(sorted, (a, b) => string.CompareOrdinal(a.Name, b.Name));
            }
            return sorted;
        }
    }

    private static void Index()
    {
        if (byIso != null) return;
        byIso = new Dictionary<string, Country>();
        codes = new HashSet<string>();
        foreach (var c in Raw) { byIso[c.Iso] = c; codes.Add(c.Code); }
    }

    public static bool TryFind(string iso, out Country c)
    {
        Index();
        c = default;
        return !string.IsNullOrEmpty(iso) && byIso.TryGetValue(iso, out c);
    }

    public static string Label(string iso) => TryFind(iso, out var c) ? c.Label : "";

    /// <summary>가나다 묶음 첫 글자 (ㄱ ㄴ ㄷ … ㅎ — 된소리는 예사소리 묶음으로) · 한글이 아니면 '\0'</summary>
    public static char Initial(string name)
    {
        if (string.IsNullOrEmpty(name)) return '\0';
        int s = name[0] - 0xAC00;
        if (s < 0 || s > 11171) return '\0';
        const string plain = "ㄱㄱㄴㄷㄷㄹㅁㅂㅂㅅㅅㅇㅈㅈㅊㅋㅌㅍㅎ";   // 첫소리 19개 차례 (ㄲ ㄸ ㅃ ㅆ ㅉ 는 앞 글자 묶음)
        return plain[s / 588];
    }

    /// <summary>국가 번호를 고른 적이 없을 때 — 이 폰에 기억한 나라 · 없으면 앱 언어의 나라</summary>
    public static string DefaultIso(string uid)
    {
        string r = Remembered(uid);
        if (r != null) return r;
        switch (R0926LocalizedText.Lang())
        {
            case "ja": return "JP";
            case "zh": return "CN";
            case "es": return "ES";
            case "en": return "US";
            default: return "KR";
        }
    }

    public static void Remember(string uid, string iso)
    {
        if (string.IsNullOrEmpty(uid) || !TryFind(iso, out _)) return;
        try { PlayerPrefs.SetString(RememberKey + uid, iso); PlayerPrefs.Save(); }
        catch (Exception) { }
    }

    private static string Remembered(string uid)
    {
        if (string.IsNullOrEmpty(uid)) return null;
        string r = PlayerPrefs.GetString(RememberKey + uid, "");
        return TryFind(r, out _) ? r : null;
    }

    /// <summary>
    /// 서버에 있는 번호 → 나라 + 칸에 넣을 번호. 「+82 10…」은 국가 번호를 떼고, 「010-…」(예전 꼴)은 나라를 짐작해 앞의 0 을 뗀다
    /// </summary>
    public static void Parse(string stored, string uid, out string iso, out string national)
    {
        string s = (stored ?? "").Trim();
        string d = Digits(s);
        if (s.StartsWith("+") && TryCode(d, uid, out iso, out int len))
        {
            national = National(iso, d.Substring(len));
            return;
        }
        iso = KrMobile.IsMatch(d) ? "KR" : DefaultIso(uid);
        national = National(iso, d);
    }

    // 「+」 뒤 숫자의 맨 앞 국가 번호 — 국가 번호끼리는 서로의 앞부분이 되지 않아(ITU) 긴 것부터 하나만 맞는다
    private static bool TryCode(string d, string uid, out string iso, out int len)
    {
        Index();
        for (len = Math.Min(3, d.Length); len >= 1; len--)
        {
            string code = d.Substring(0, len);
            if (!codes.Contains(code)) continue;
            string r = Remembered(uid);
            iso = r != null && byIso[r].Code == code ? r : IsoOf(code);
            return true;
        }
        iso = null;
        len = 0;
        return false;
    }

    /// <summary>칸에 쓴 번호 → 국가 번호 뒤에 붙일 번호 (숫자만 · 앞의 0 하나는 뗀다 · 15자리까지)</summary>
    public static string National(string iso, string text)
    {
        string d = Digits(text);
        if (d.Length > 0 && d[0] == '0' && !KeepZero.Contains(iso ?? "")) d = d.Substring(1);
        return d.Length > NationalMax ? d.Substring(0, NationalMax) : d;
    }

    /// <summary>서버로 보낼 값 — 「+82 1012345678」 · 번호가 없으면 빈 글(국가만 바꾼 건 보내지 않는다)</summary>
    public static string Compose(string iso, string text)
    {
        string n = National(iso, text);
        return n.Length == 0 || !TryFind(iso, out var c) ? "" : "+" + c.Code + " " + n;
    }

    /// <summary>칸에 「+82 10…」처럼 국가 번호째 쓰거나 붙여 넣었다 — 그 나라와 남은 번호 (아니면 false)</summary>
    public static bool TryInternational(string text, string uid, out string iso, out string national)
    {
        national = null;
        string d = Digits(text);
        if (string.IsNullOrEmpty(text) || !text.TrimStart().StartsWith("+") || !TryCode(d, uid, out iso, out int len)) { iso = null; return false; }
        national = National(iso, d.Substring(len));
        return true;
    }

    private static string IsoOf(string code)
    {
        if (SharedDefault.TryGetValue(code, out var iso)) return iso;
        foreach (var c in Raw) if (c.Code == code) return c.Iso;
        return null;
    }

    private static string Digits(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        foreach (char ch in s) if (ch >= '0' && ch <= '9') sb.Append(ch);
        return sb.ToString();
    }
}
