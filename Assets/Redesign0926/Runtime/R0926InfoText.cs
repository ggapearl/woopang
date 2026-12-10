using System.Collections.Generic;
using System.Text.RegularExpressions;

/// <summary>
/// 장소 상세의 정보 글 쪽(사진 없는 장소 — 공공데이터 · 역 · 터미널 · 가게) 글 — 12-10 효딩쓰 전달
/// 「공공데이터 장소 상세(사진 없이 정보값만 나오는 화면, 예: 광명약국 마포점)의 디자인이 엉망」.
/// 「이름: 값」 한 줄씩 붙어 있던 것을 항목 이름(작은 회색) 아래 값(흰 글)으로 나누고, 항목 사이는 반 줄만 띄운다.
/// 개요 앞에 붙던 「(한국관광공사에서 제공한 정보입니다)」는 맨 아래 작은 회색 글로.
/// 판 모양(불투명 카드 · 얇은 스크롤 막대 · 위아래 흐림)은 Redesign0926ApplyInfoPage, 위로 밀어도 댓글이 열리지 않는 것은 DoubleTap3D.InfoScrollOwns
/// </summary>
public static class R0926InfoText
{
    public const string LabelOpen = "<size=38><color=#8C959DFF>";   // 앱 최소 글자 38 · 값은 48 (목록 이름과 같은 크기 — ApplyInfoPage)
    public const string LabelClose = "</color></size>\n";
    public const string Gap = "\n<size=24> </size>\n";
    private const int LabelMax = 14;   // 「이름: 값」의 이름은 짧다 — 문장 속 「: 」는 나누지 않는다

    public static string Build(string tel, string address, string intro, string overview, string petInfo)
    {
        var blocks = new List<string>();
        void Add(string label, string value)
        {
            value = value?.Trim();
            if (string.IsNullOrEmpty(value)) return;
            blocks.Add(string.IsNullOrEmpty(label) ? value : LabelOpen + label + LabelClose + value);
        }

        if (!string.IsNullOrEmpty(tel))
            Add(R0926LocalizedText.Say("전화번호", "Phone", "電話番号", "电话", "Teléfono"), tel);
        if (!string.IsNullOrEmpty(address))
            Add(R0926LocalizedText.Say("주소", "Address", "住所", "地址", "Dirección"), address);
        if (!string.IsNullOrEmpty(intro))
            foreach (string part in Regex.Split(intro.Trim(), @"\n\s*\n"))   // 「운영 시간: …」 「쉬는 날: …」 — TourAPIManager.IntroText 가 「이름: 값」을 빈 줄로 묶었다
            {
                int at = part.IndexOf(": ", System.StringComparison.Ordinal), nl = part.IndexOf('\n');
                if (at > 0 && at <= LabelMax && (nl < 0 || nl > at))   // 이름은 첫 줄에만
                    Add(part.Substring(0, at), part.Substring(at + 2));
                else
                    Add(null, part);
            }

        string note = null;
        if (!string.IsNullOrEmpty(overview))
        {
            string ov = overview.Trim();
            var m = Regex.Match(ov, @"^\(([^()\n]{2,60})\)\s*(?:\n|$)");   // 맨 앞 괄호 한 줄 = 제공처 표시
            if (m.Success) { note = m.Value.Trim(); ov = ov.Substring(m.Length).Trim(); }
            Add(R0926LocalizedText.Say("개요", "Overview", "概要", "简介", "Descripción"), ov);
        }
        if (!string.IsNullOrEmpty(petInfo))
            Add(R0926LocalizedText.Say("반려견 동반정보", "Pet Companion Info", "ペット同伴情報", "宠物同行信息", "Información para mascotas"), petInfo);
        if (note != null) blocks.Add(LabelOpen + note + "</color></size>");

        return string.Join(Gap, blocks);
    }
}
