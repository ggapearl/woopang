using System.Text;
using SimpleJSON;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 반려동물 카드 — 성격 카드 한 장 (12-12 대표님 「종만 나오는게 아니라 성격이나 … 활동량 등에 대한 정보값」 ·
/// 「카드 자체도 디자인을 해서 … 섞인 비율에 따라 … 어울리는 성격」 · 같은 날 저녁 「QR 안보여주고 바로 성격분석해서 카드 보여주는 게 앞면에 바로 (뒷면필요x) ·
/// 입력한 정보값을 반영해서 … 태그나 문장을 미리 … 계획해뒀다가 … 적절히 대화를」).
/// 「나의 반려동물」을 열면 바로 이 카드: 공유 카드와 같은 남색 우주 · 금빛 테두리 사진 · 이름 + 분홍 카드 이름 · 강아지 · 3살 · 남아 · #태그 ·
/// 「산들이의 한마디」 말풍선 · 닮은 견종 · 성격(닮은 견종을 섞은 글 + 나이 · 에피소드 글) · 키우기 다섯 칸 · 이렇게 키워 주세요 · 보호자가 들려준 이야기.
/// 글은 서버 breed_mix(pet_breed_info.mix — 미리 써 둔 문장 사전 pet_card_bank 에서 아이 정보로 고른 것). 사진 · 이름 · 나이 · 견종 막대 · 이야기는 R0926PetModal 이 채운다.
/// 성격 카드가 없으면(옛 서버 · 못 불러옴) 성격 쪽 칸만 감춘다. 견종을 모르면 서버가 기본 성격으로 만든다(plain — 닮은 견종 칸만 빠진다).
/// 12-12 대표님 「영어 일본어 중국어 스페인어로 번역하자」 — 서버 글은 앱 언어(X-Lang)로 오고, 여기 고정 글도 다섯 언어.
/// </summary>
public class R0926PetCard : MonoBehaviour
{
    [SerializeField] private Text tagLabel;              // 「닮은 견종 카드」 · 고양이 「닮은 고양이 카드」
    [SerializeField] private Text nickname;              // 「영리한 애교쟁이」
    [SerializeField] private Text tags;                  // #산책러버  #한창때 …
    [SerializeField] private Text voiceHead;             // 「콩이의 한마디」
    [SerializeField] private Text voice;                 // 아이 목소리 두 줄
    [SerializeField] private Text traits;                // 성격 낱말 — 영리 · 활발 …
    [SerializeField] private Text story;                 // 닮은 견종을 섞은 글
    [SerializeField] private Text life;                  // 나이 · 에피소드 글 (없으면 감춘다)
    [SerializeField] private Text foot;                  // 맺음말 — 「닮은 견종 · 나이 · 이야기로 짐작한 성격이에요」 (견종을 모르면 「나이 · 이야기로」)
    [Tooltip("성격 카드가 없으면(견종을 아직 모름) 감출 것 — 카드 이름 · 태그 · 한마디 · 성격 · 키우기 · 이렇게 키워 주세요 · 맺음말")]
    [SerializeField] private GameObject[] mixOnly;
    [Header("키우기")]
    [SerializeField] private Text[] meterLabels;         // 0 활동량 · 1 털 빠짐 · 2 훈련 쉬움 / 사람 좋아함
    [SerializeField] private Text[] meterWords;
    [SerializeField] private Image[] meterSegs;          // 줄마다 5칸 — 0~4 활동량 · 5~9 털 빠짐 · 10~14 셋째
    [Header("이렇게 키워 주세요")]
    [SerializeField] private GameObject[] careRows;      // 산책 · 털 관리 · 훈련 · 나이 · 건강 · 알아 두기
    [SerializeField] private Image[] careIcons;
    [SerializeField] private Text[] careKeys;
    [SerializeField] private Text[] careTexts;
    [SerializeField] private Sprite[] careSprites;       // 0 산책 · 놀이 / 1 털 관리 / 2 훈련 / 3 교감 / 4 건강 / 5 알아 두기 / 6 나이

    private static readonly Color SegOn = new Color(1f, 0.361f, 0.541f, 1f);          // #FF5C8A — 닮은 견종 첫 막대와 같은 색
    private static readonly Color SegOff = new Color(1f, 1f, 1f, 0.10f);

    // 키우기 막대 낱말 — 언어마다 (ko · en · ja · zh · es) × 1~5
    private static readonly string[][] EnergyWords = {
        new[] { "아주 느긋", "느긋", "보통", "활발", "아주 활발" },
        new[] { "Very mellow", "Mellow", "Moderate", "Active", "Very active" },
        new[] { "とてものんびり", "のんびり", "ふつう", "活発", "とても活発" },
        new[] { "非常悠闲", "悠闲", "一般", "活泼", "非常活泼" },
        new[] { "Muy baja", "Baja", "Media", "Alta", "Muy alta" } };
    private static readonly string[][] ShedWords = {
        new[] { "거의 없음", "적음", "보통", "많음", "아주 많음" },
        new[] { "Almost none", "Low", "Moderate", "High", "Very high" },
        new[] { "ほとんどなし", "少なめ", "ふつう", "多め", "とても多い" },
        new[] { "几乎不掉", "较少", "一般", "较多", "非常多" },
        new[] { "Casi nula", "Poca", "Media", "Mucha", "Muchísima" } };
    private static readonly string[][] TrainWords = {
        new[] { "아주 어려움", "고집 있음", "보통", "쉬움", "아주 쉬움" },
        new[] { "Very hard", "Stubborn", "Moderate", "Easy", "Very easy" },
        new[] { "とても難しい", "頑固", "ふつう", "やさしい", "とてもやさしい" },
        new[] { "非常难", "有点倔", "一般", "容易", "非常容易" },
        new[] { "Muy difícil", "Con carácter", "Normal", "Fácil", "Muy fácil" } };
    private static readonly string[][] SocialWords = {
        new[] { "혼자가 좋아", "낯가림", "보통", "다정", "애교 많음" },
        new[] { "Loves alone time", "Shy", "Moderate", "Affectionate", "Super cuddly" },
        new[] { "ひとりが好き", "人見知り", "ふつう", "甘えん坊", "とても甘えん坊" },
        new[] { "喜欢独处", "怕生", "一般", "亲人", "超级黏人" },
        new[] { "Ama su espacio", "Le cuesta abrirse", "Normal", "Le encanta el cariño", "Puro amor" } };

    private static string L(string ko, string en, string ja, string zh, string es) => R0926LocalizedText.Say(ko, en, ja, zh, es);

    private static int LangIndex()
    {
        switch (R0926LocalizedText.Lang()) { case "ko": return 0; case "ja": return 2; case "zh": return 3; case "es": return 4; default: return 1; }
    }

    private bool has;

    /// <summary>카드를 채울 때 (R0926PetModal.FillCard · 공유로 견종을 다시 받았을 때)</summary>
    public void Fill(JSONNode p)
    {
        var m = p != null ? p["breed_mix"] : null;
        has = m != null && m.IsObject && Str(m["title"]).Length > 0;
        bool cat = p != null && Str(p["species"]) == "cat";
        bool plain = has && m["plain"].AsBool;   // 견종을 모를 때 서버가 기본 성격으로 만든 카드
        if (tagLabel != null)
            tagLabel.text = plain ? L("우리 아이 성격 카드", "Personality card", "性格カード", "性格卡片", "Tarjeta de personalidad")
                : cat ? L("닮은 고양이 카드", "Cat look-alike card", "そっくり猫種カード", "相似猫咪卡片", "Tarjeta de gato parecido")
                : L("닮은 견종 카드", "Breed look-alike card", "そっくり犬種カード", "相似品种卡片", "Tarjeta de raza parecida");
        if (mixOnly != null) foreach (var g in mixOnly) if (g != null && g.activeSelf != has) g.SetActive(has);
        if (foot != null)
            foot.text = plain ? L("나이 · 이야기로 짐작한 성격이에요 · 아이마다 달라요", "Guessed from age and your story · every pet is unique",
                    "年齢・エピソードから推測した性格です・性格は一匹ずつ違います", "根据年龄和故事推测的性格 · 每只宝贝都不一样", "Personalidad estimada por edad e historia · cada mascota es única")
                : L("닮은 견종 · 나이 · 이야기로 짐작한 성격이에요 · 아이마다 달라요", "Guessed from look-alike breeds, age and your story · every pet is unique",
                    "似ている犬種・年齢・エピソードから推測した性格です・性格は一匹ずつ違います", "根据相似品种、年龄和故事推测的性格 · 每只宝贝都不一样", "Personalidad estimada por razas parecidas, edad e historia · cada mascota es única");
        if (!has) return;

        string call = Str(m["call"]);
        if (call.Length == 0) call = Str(p["name"]);
        if (nickname != null) nickname.text = Str(m["title"]);
        if (tags != null) tags.text = Join(m["tags"], "   ", "#");
        if (voiceHead != null)
        {
            string who = call.Length > 0 ? call : cat ? L("우리 고양이", "Your kitty", "うちの猫", "我家猫咪", "Tu gatito") : L("우리 아이", "Your pup", "うちの子", "我家宝贝", "Tu peludito");
            voiceHead.text = string.Format(call.Length > 0 ? L("{0}의 한마디", "{0} says", "{0}のひとこと", "{0}想说", "{0} dice") : L("{0} 한마디", "{0} says", "{0}のひとこと", "{0}想说", "{0} dice"), who);
        }
        if (voice != null) voice.text = Join(m["voice"], "\n", "", "“", "”");   // “산책 가자는 말, 오늘은 언제 해 줄 거야?”
        if (traits != null) traits.text = Join(m["traits"], "  ·  ", "");
        if (story != null) story.text = Str(m["story"]);
        if (life != null)
        {
            string t = Str(m["life"]);
            life.text = t;
            if (life.gameObject.activeSelf != (t.Length > 0)) life.gameObject.SetActive(t.Length > 0);
        }

        float[] lv = { m["energy"].AsFloat, m["shed"].AsFloat, m["third"].AsFloat };
        string[] names = { L("활동량", "Energy", "活動量", "活跃度", "Energía"), L("털 빠짐", "Shedding", "抜け毛", "掉毛", "Muda de pelo"),
            cat ? L("사람 좋아함", "Sociability", "人懐っこさ", "亲人程度", "Sociabilidad") : L("훈련 쉬움", "Trainability", "しつけやすさ", "易训练度", "Adiestramiento") };
        int li = LangIndex();
        string[][] words = { EnergyWords[li], ShedWords[li], cat ? SocialWords[li] : TrainWords[li] };
        for (int r = 0; r < 3; r++)
        {
            int v = Mathf.Clamp(Mathf.FloorToInt(lv[r] + 0.5f), 0, 5);   // 반올림 (RoundToInt 는 2.5 → 2 — 서버 산책 글과 어긋난다)
            if (meterLabels != null && r < meterLabels.Length && meterLabels[r] != null) meterLabels[r].text = names[r];
            if (meterWords != null && r < meterWords.Length && meterWords[r] != null) meterWords[r].text = v > 0 ? words[r][v - 1] : "";
            for (int s = 0; s < 5; s++)
            {
                int k = r * 5 + s;
                if (meterSegs != null && k < meterSegs.Length && meterSegs[k] != null) meterSegs[k].color = s < v ? SegOn : SegOff;
            }
        }

        var care = m["care"];
        for (int r = 0; careRows != null && r < careRows.Length; r++)
        {
            bool on = care != null && care.IsArray && r < care.Count;
            if (careRows[r] != null && careRows[r].activeSelf != on) careRows[r].SetActive(on);
            if (!on) continue;
            string key = Str(care[r]["k"]);
            if (careKeys != null && r < careKeys.Length && careKeys[r] != null) careKeys[r].text = key;
            if (careTexts != null && r < careTexts.Length && careTexts[r] != null) careTexts[r].text = Str(care[r]["t"]);
            string id = Str(care[r]["id"]);   // walk · play · coat · teach · talk · age · health · note (옛 서버는 없어 한국어 이름으로)
            if (id.Length == 0) id = key == "산책" ? "walk" : key == "놀이" ? "play" : key == "털 관리" ? "coat" : key == "훈련" ? "teach" : key == "교감" ? "talk" : key == "건강" ? "health" : key == "나이" ? "age" : "note";
            int si = id == "walk" || id == "play" ? 0 : id == "coat" ? 1 : id == "teach" ? 2 : id == "talk" ? 3 : id == "health" ? 4 : id == "age" ? 6 : 5;
            if (careIcons != null && r < careIcons.Length && careIcons[r] != null && careSprites != null && si < careSprites.Length) careIcons[r].sprite = careSprites[si];
        }
    }

    // 글 묶음 → 한 줄 — prefix 「#」면 띄어쓰기를 붙인다 (#사람좋아함). open · close 는 줄마다 감싸는 따옴표
    private static string Join(JSONNode a, string sep, string prefix, string open = "", string close = "")
    {
        var sb = new StringBuilder();
        for (int i = 0; a != null && a.IsArray && i < a.Count; i++)
        {
            string t = Str(a[i]);
            if (t.Length == 0) continue;
            if (sb.Length > 0) sb.Append(sep);
            sb.Append(open).Append(prefix).Append(prefix.Length > 0 ? t.Replace(" ", "") : t).Append(close);
        }
        return sb.ToString();
    }

    private static string Str(JSONNode n) => n == null || n.IsNull ? "" : n.Value;

#if UNITY_EDITOR
    public bool EditorHas => has;
    public string EditorTag => tagLabel != null ? tagLabel.text : "";
    public string EditorNickname => nickname != null ? nickname.text : "";
    public string EditorTags => tags != null ? tags.text : "";
    public string EditorVoiceHead => voiceHead != null ? voiceHead.text : "";
    public string EditorVoice => voice != null ? voice.text : "";
    public string EditorTraits => traits != null ? traits.text : "";
    public string EditorStory => story != null ? story.text : "";
    public string EditorLife => life != null && life.gameObject.activeSelf ? life.text : "";
    public string EditorFoot => foot != null ? foot.text : "";
    public string EditorMeter(int r) => meterLabels != null && r < meterLabels.Length && meterLabels[r] != null ? meterLabels[r].text + "|" + meterWords[r].text : "";
    public bool EditorMixShown { get { if (mixOnly != null) foreach (var g in mixOnly) if (g != null && !g.activeSelf) return false; return true; } }
    public int EditorCareCount { get { int c = 0; if (careRows != null) foreach (var r in careRows) if (r != null && r.activeSelf) c++; return c; } }
    public string EditorCare(int i) => careTexts != null && i < careTexts.Length && careTexts[i] != null ? careKeys[i].text + "|" + careTexts[i].text : "";
    public Sprite EditorCareIcon(int i) => careIcons != null && i < careIcons.Length && careIcons[i] != null ? careIcons[i].sprite : null;
#endif
}
