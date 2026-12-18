using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>
/// 장소 이름 아래 「읽는 줄」 (로마자) — 외국어 사용자가 현지 글자 이름을 읽을 수 있게 병기한다. 번역이 아니라 읽는 법.
/// · ReadFor(이름): 보여 줄 읽는 줄 — 기기 언어가 이름의 언어와 같으면 null (한국어 기기 + 한글 이름, 일본어 기기 + 일본어 이름).
///   서버가 보낸 값(Remember — name_read · name_lang)이 있으면 그것을 쓴다: 일본어 · 중국어 · 태국어 이름, 체인의 공식 영어(스타벅스 → Starbucks),
///   역 이름(서울역 → Seoul Station). 없으면 한글만 여기서 로마자로 바꾼다 (사용자 장소 등).
/// · Romanize(한글): 국어의 로마자 표기법 — 연음 · 비음화(종로 Jongno) · 유음화(신라 Silla) · 구개음화(같이 gachi) · ㅎ 축약.
///   명사의 ㄱ·ㄷ·ㅂ+ㅎ 은 ㅎ 을 밝혀 적는다(묵호 Mukho). 서버 server/place_names.py 의 read_ko 와 같은 규칙 — 고치면 둘 다 (1218).
/// </summary>
public static class R0926Romanizer
{
    // 초성 19 · 중성 21 · 종성 28 (유니코드 한글 음절 순서)
    private static readonly string[] IniR = { "g", "kk", "n", "d", "tt", "r", "m", "b", "pp", "s", "ss", "", "j", "jj", "ch", "k", "t", "p", "h" };
    private static readonly string[] MedR = { "a", "ae", "ya", "yae", "eo", "e", "yeo", "ye", "o", "wa", "wae", "oe", "yo", "u", "wo", "we", "wi", "yu", "eu", "ui", "i" };
    // 초성 번호
    private const int G = 0, N = 2, D = 3, R = 5, M = 6, B = 7, S = 9, O = 11, J = 12, CH = 14, K = 15, T = 16, H = 18;
    // 종성 번호
    private const int fG = 1, fGG = 2, fGS = 3, fN = 4, fNJ = 5, fNH = 6, fD = 7, fL = 8, fLG = 9, fLM = 10, fLB = 11, fLS = 12, fLT = 13, fLP = 14, fLH = 15,
                      fM = 16, fB = 17, fBS = 18, fS = 19, fSS = 20, fNG = 21, fJ = 22, fCH = 23, fK = 24, fT = 25, fP = 26, fH = 27;
    // 받침이 모음 앞으로 넘어갈 때의 초성 (홑받침)
    private static readonly int[] LinkIni = { -1, G, 1, -1, N, -1, -1, D, R, -1, -1, -1, -1, -1, -1, -1, M, B, -1, S, 10, -1, J, CH, K, T, 17, -1 };

    public static bool HasHangul(string s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        foreach (char c in s) if (c >= 0xAC00 && c <= 0xD7A3) return true;
        return false;
    }

    // ============================================================
    // 서버가 보낸 읽는 줄 — 이름 → (읽는 줄, 이름의 언어)
    // ============================================================
    private struct Read { public string read, lang; }
    private static readonly Dictionary<string, Read> remembered = new Dictionary<string, Read>();
    private const int RememberMax = 4000;

    /// <summary>매니저가 서버 자료를 받을 때 부른다 (name_read · name_lang). 값이 없으면 아무것도 하지 않는다</summary>
    public static void Remember(string name, string read, string lang)
    {
        if (string.IsNullOrEmpty(name) || lang == null) return;
        if (remembered.Count >= RememberMax && !remembered.ContainsKey(name)) remembered.Clear();
        remembered[name] = new Read { read = read ?? "", lang = lang };
    }

    /// <summary>이 기기에서 이름 아래 보여 줄 읽는 줄 — 없으면 null</summary>
    public static string ReadFor(string name)
    {
        if (string.IsNullOrEmpty(name) || AlreadyRead(name)) return null;
        if (remembered.TryGetValue(name, out var r))
        {
            if (string.IsNullOrEmpty(r.lang) || string.IsNullOrEmpty(r.read) || SameAsDevice(r.lang)) return null;
            return r.read;
        }
        string lang = ScriptLang(name);
        if (lang == null || SameAsDevice(lang)) return null;
        return lang == "ko" ? Romanize(name) : null;   // 일본어 · 중국어 · 태국어는 서버 값만 (사전이 커서 앱에 넣지 않는다)
    }

    /// <summary>기기(앱) 언어가 그 말인가 — 베트남어 · 태국어 기기는 Extra, 번체 중국어 기기는 "zh"</summary>
    private static bool SameAsDevice(string lang)
    {
        string me = AppLanguage.Extra ?? AppLanguage.Code;
        return me == lang;
    }

    // ============================================================
    // 이름에 로마자 짝이 이미 있으면 읽는 줄은 같은 말 되풀이 — 서버 place_names.already_read 와 같은 규칙
    // · 괄호 짝: 「Seoul Station (서울역)」 「서울역 (Seoul Station)」 (「Point (…)」 의 Point 는 자리표시라 짝이 아니다)
    // · 나란히: 「法船咖啡 Fachuan cafe」 (현지 글자 한 덩어리 + 두 단어 이상 로마자 한 덩어리)
    // ============================================================
    private static readonly char[] Parens = { '(', ')', '（', '）' };
    private static readonly Regex LatChunk = new Regex(@"[A-Za-z0-9@][A-Za-z0-9@&'’.,\- À-ɏḀ-ỿ]*[A-Za-z0-9.'À-ɏḀ-ỿ]", RegexOptions.Compiled);
    private static readonly Regex SepOnly = new Regex(@"^[\s|｜/·・\-–—:：,、.。]*$", RegexOptions.Compiled);

    private static bool AlreadyRead(string s)
    {
        s = s.Trim();
        int n = s.Length;
        if (n > 2 && (s[n - 1] == ')' || s[n - 1] == '）'))
        {
            int open = System.Math.Max(s.LastIndexOf('('), s.LastIndexOf('（'));
            if (open >= 0)
            {
                string a = s.Substring(0, open).Trim(), b = s.Substring(open + 1, n - open - 2).Trim();
                if (b.IndexOfAny(Parens) < 0 && ((LatinName(a) && HasLocal(b)) || (LatinName(b) && HasLocal(a)))) return true;
            }
        }
        string lat = null;
        foreach (Match m in LatChunk.Matches(s))
        {
            string c = m.Value.Trim(' ', '.', ',', '-');
            if (LatinLetters(c) == 0) continue;
            if (lat != null) return false;
            lat = c;
        }
        if (lat == null || lat.Split((char[])null, System.StringSplitOptions.RemoveEmptyEntries).Length < 2
            || LatinLetters(lat) < 4 || lat.ToLowerInvariant() == "point") return false;
        int i = s.IndexOf(lat, System.StringComparison.Ordinal);
        string before = s.Substring(0, i), after = s.Substring(i + lat.Length);
        string local = SepOnly.IsMatch(before) ? after : SepOnly.IsMatch(after) ? before : null;
        return local != null && HasLocal(local) && LatinLetters(local) == 0;
    }

    private static bool LatinName(string x) =>
        x.Length > 0 && !HasLocal(x) && LatinLetters(x) >= 3 && x.Trim().ToLowerInvariant() != "point";

    private static bool IsLatinLetter(char c) =>
        (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= 0x00C0 && c <= 0x024F) || (c >= 0x1E00 && c <= 0x1EFF);

    private static int LatinLetters(string s)
    {
        int k = 0;
        foreach (char c in s) if (IsLatinLetter(c)) k++;
        return k;
    }

    // 로마자 · 문장부호 · 기호 · 이모지가 아닌 글자 (한글 · 한자 · 가나 · 태국 · 키릴 · 아랍 …) — 서버 NONLATIN
    private static bool HasLocal(string s)
    {
        foreach (char c in s)
        {
            if (c < 0x80 || (c >= 0x00A0 && c <= 0x024F) || (c >= 0x0300 && c <= 0x036F) || (c >= 0x1E00 && c <= 0x1EFF)
                || (c >= 0x2000 && c <= 0x206F) || (c >= 0x2100 && c <= 0x2BFF) || c == '・' || c == 'ー'
                || (c >= 0x3000 && c <= 0x303F) || (c >= 0xFF01 && c <= 0xFF65) || char.IsSurrogate(c)) continue;
            return true;
        }
        return false;
    }

    private static string ScriptLang(string s)
    {
        bool han = false;
        foreach (char c in s)
        {
            if (c >= 0xAC00 && c <= 0xD7A3) return "ko";
            if ((c >= 0x3040 && c <= 0x30FA) || (c >= 0xFF66 && c <= 0xFF9F)) return "ja";
            if (c >= 0x0E00 && c <= 0x0E7F) return "th";
            if ((c >= 0x3400 && c <= 0x9FFF) || (c >= 0xF900 && c <= 0xFAFF)) han = true;
        }
        return han ? "zh" : null;
    }

    // ============================================================
    // 한글 → 로마자
    // ============================================================

    /// <summary>한글이 없으면 null.</summary>
    public static string Romanize(string s)
    {
        if (!HasHangul(s)) return null;
        var sb = new StringBuilder(s.Length * 3);
        int i = 0;
        while (i < s.Length)
        {
            char c = s[i];
            if (c >= 0xAC00 && c <= 0xD7A3)
            {
                int j = i;
                while (j < s.Length && s[j] >= 0xAC00 && s[j] <= 0xD7A3) j++;
                string w = Word(s, i, j);
                // 한글 덩어리마다 대문자로 시작하는 낱말 하나 — 붙어 있는 영어 · 숫자와는 띄운다 (BHC치킨 → BHC Chikin · 2호선 → 2 Hoseon)
                if (i > 0 && char.IsLetterOrDigit(s[i - 1]) && !IsJamo(s[i - 1])) sb.Append(' ');
                if (w.Length > 0) sb.Append(char.ToUpperInvariant(w[0])).Append(w, 1, w.Length - 1);
                if (j < s.Length && char.IsLetterOrDigit(s[j]) && !IsJamo(s[j])) sb.Append(' ');
                i = j;
                continue;
            }
            sb.Append(IsJamo(c) ? ' ' : c);   // 홀로 쓴 자모(ㅋㅋ)는 읽지 않는다
            i++;
        }
        return Collapse(sb.ToString());
    }

    private static bool IsJamo(char c) => c >= 0x3131 && c <= 0x318E;

    private static string Collapse(string s)
    {
        var sb = new StringBuilder(s.Length);
        bool sp = false;
        foreach (char c in s)
        {
            if (c == ' ') { if (!sp && sb.Length > 0) sb.Append(' '); sp = true; }
            else { sb.Append(c); sp = false; }
        }
        return sb.ToString().TrimEnd();
    }

    // 붙어 있는 한글 덩어리 하나 — 음절 사이 소리 바뀜을 반영해 읽는다
    private static string Word(string s, int from, int to)
    {
        int n = to - from;
        var ini = new int[n];
        var med = new int[n];
        var fin = new int[n];
        for (int k = 0; k < n; k++)
        {
            int code = s[from + k] - 0xAC00;
            ini[k] = code / 588; med[k] = (code % 588) / 28; fin[k] = code % 28;
        }
        for (int k = 0; k < n - 1; k++)
        {
            int f = fin[k], nx = ini[k + 1];
            if (f == 0) continue;
            if (nx == O)                                         // 연음
            {
                if (f == fNG) continue;
                if (f == fH) { fin[k] = 0; continue; }
                switch (f)
                {
                    case fGS: fin[k] = fG; ini[k + 1] = S; continue;
                    case fNJ: fin[k] = fN; ini[k + 1] = J; continue;
                    case fNH: fin[k] = 0; ini[k + 1] = N; continue;
                    case fLG: fin[k] = fL; ini[k + 1] = G; continue;
                    case fLM: fin[k] = fL; ini[k + 1] = M; continue;
                    case fLB: fin[k] = fL; ini[k + 1] = B; continue;
                    case fLS: fin[k] = fL; ini[k + 1] = S; continue;
                    case fLT: fin[k] = fL; ini[k + 1] = T; continue;
                    case fLP: fin[k] = fL; ini[k + 1] = 17; continue;
                    case fLH: fin[k] = 0; ini[k + 1] = R; continue;
                    case fBS: fin[k] = fB; ini[k + 1] = S; continue;
                }
                if ((f == fD || f == fT) && med[k + 1] == 20) ini[k + 1] = f == fD ? J : CH;   // 구개음화 (굳이 · 같이)
                else ini[k + 1] = LinkIni[f];
                fin[k] = 0;
                continue;
            }
            if (f == fH || f == fNH || f == fLH)                 // ㅎ 받침 + ㄱㄷㅈ → ㅋㅌㅊ
            {
                if (nx == G) ini[k + 1] = K; else if (nx == D) ini[k + 1] = T; else if (nx == J) ini[k + 1] = CH;
                fin[k] = f == fNH || (f == fH && nx == N) ? fN : f == fLH ? fL : 0;
                continue;
            }
            int r = Rep(f);
            if (nx == R && (r == fM || r == fNG || r == fG || r == fD || r == fB)) { ini[k + 1] = N; nx = N; }   // 종로 → 종노 · 독립 → 동닙
            if ((nx == N || nx == M) && (r == fG || r == fD || r == fB)) r = r == fG ? fNG : r == fD ? fN : fM;  // 국물 → 궁물
            if (r == fN && nx == R) r = fL;                                                                     // 신라 → 실라
            else if (r == fL && nx == N) ini[k + 1] = R;                                                        // 설날 → 설랄
            fin[k] = r;
        }
        var sb = new StringBuilder(n * 3);
        int prevFin = 0;
        for (int k = 0; k < n; k++)
        {
            sb.Append(ini[k] == R && prevFin == fL ? "l" : IniR[ini[k]]).Append(MedR[med[k]]);
            int r = Rep(fin[k]);
            sb.Append(r == fG ? "k" : r == fN ? "n" : r == fD ? "t" : r == fL ? "l" : r == fM ? "m" : r == fB ? "p" : r == fNG ? "ng" : "");
            prevFin = r;
        }
        return sb.ToString();
    }

    // 받침 대표음
    private static int Rep(int f)
    {
        switch (f)
        {
            case fG: case fGG: case fK: case fGS: case fLG: return fG;
            case fD: case fS: case fSS: case fJ: case fCH: case fT: case fH: return fD;
            case fB: case fP: case fBS: case fLP: return fB;
            case fN: case fNJ: case fNH: return fN;
            case fL: case fLB: case fLS: case fLT: case fLH: return fL;
            case fM: case fLM: return fM;
            case fNG: return fNG;
            default: return 0;
        }
    }
}
