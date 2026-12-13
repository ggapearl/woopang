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
/// 12-12 밤 대표님 「견종까지 해서 견BTI 넣어서 보이도록」 · 「다른 사람이 봤을 때도 이 화면으로 … 나도, 다른사람들도 같이」 — 웹 공유 화면(woopang.com/pet/…)과 같은 차례:
/// 사진 → 「콩이의 견BTI는」 → 네 글자 → 유형 이름♥ → 한 줄 → 강아지 · 3살 · 남아 → 네 축 → 닮은 견종 → 우팡 성격 카드(카드 이름 · #태그 · 한마디) → 찰떡 친구 → 성격 · 키우기 ….
/// 카드 이름 · 한마디는 한 줄에 들게 글자를 줄이고(너무 길면 그때만 두 줄), #태그는 한 줄에 드는 것만 남긴다 (웹과 같은 규칙). 내 카드 · 남의 카드 모두 같은 모양.
/// 견BTI(breed_mix.bti)가 없는 옛 서버면 견BTI 칸만 감추고 이름을 크게 보인다.
/// </summary>
public class R0926PetCard : MonoBehaviour
{
    [SerializeField] private Text tagLabel;              // 「견BTI 카드」 · 견BTI 가 없으면 「닮은 견종 카드」 · 고양이 「닮은 고양이 카드」
    [SerializeField] private Text nickname;              // 「영리한 애교쟁이」 — 우팡 성격 카드 칸 안, 한 줄
    [SerializeField] private Text voiceHead;             // 「콩이의 한마디」
    [SerializeField] private Text voice;                 // 아이 목소리 두 줄 — 줄마다 한 줄에 들게
    [SerializeField] private Text traits;                // 성격 낱말 — 영리 · 활발 …
    [SerializeField] private Text story;                 // 닮은 견종을 섞은 글
    [SerializeField] private Text life;                  // 나이 · 에피소드 글 (없으면 감춘다)
    [SerializeField] private Text foot;                  // 맺음말 — 「닮은 견종 · 나이 · 이야기로 짐작한 성격이에요」 (견종을 모르면 「나이 · 이야기로」)
    [Tooltip("성격 카드가 없으면(견종을 아직 모름) 감출 것 — 우팡 성격 카드 · 성격 · 키우기 · 이렇게 키워 주세요 · 맺음말")]
    [SerializeField] private GameObject[] mixOnly;
    [Header("#태그 — 한 줄에 드는 것만")]
    [SerializeField] private GameObject[] tagChips;      // 알약 하나씩 (HorizontalLayoutGroup — 안쪽 여백은 그 padding)
    [SerializeField] private Text[] tagChipTexts;
    [SerializeField] private float tagGap = 16f;         // 알약 사이 (줄의 HorizontalLayoutGroup spacing 과 같게)
    [Header("한 줄 맞춤 — 글자 크기 범위")]
    [SerializeField] private int nickMaxSize = 60;
    [SerializeField] private int nickMinSize = 38;
    [SerializeField] private int voiceMaxSize = 44;
    [SerializeField] private int voiceMinSize = 32;
    [Header("견BTI (12-12 밤)")]
    [Tooltip("견BTI 가 있을 때만 보일 것 — 「콩이의 견BTI는」 · 네 글자 · 유형 이름 · 한 줄 · 네 축 · 찰떡 친구")]
    [SerializeField] private GameObject[] btiOnly;
    [Tooltip("견BTI 가 있으면 감출 것 — 큰 이름 (「콩이의 견BTI는」에 이름이 들어간다)")]
    [SerializeField] private GameObject nameRow;
    [SerializeField] private Text btiKick;               // 콩이의 견BTI는
    [SerializeField] private Text[] btiLetters;          // E · N · T · P
    [SerializeField] private Text btiName;               // 장난 천재 개그견♥
    [SerializeField] private Text btiLine;               // 새 장난감은 5분 만에 공략 완료. …
    [SerializeField] private Text[] axisLeft;            // E 인싸파 71%
    [SerializeField] private Text[] axisRight;           // 집콕파 I
    [SerializeField] private RectTransform[] axisFills;  // 고른 쪽 끝에서 % 만큼
    [SerializeField] private Text mateCode;              // INTJ  밀당 고수 전략견
    [SerializeField] private Text mateNote;              // 친구네 아이가 INTJ라면 찰떡궁합!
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
    [Header("열 때 움직임 (12-12 밤) — 네 글자는 한 장씩 돌며 나오고 · 막대는 차오르고 · % 는 0 부터 센다")]
    [SerializeField] private RectTransform[] breedFills; // 닮은 견종 막대 — R0926PetModal.FillBreeds 가 정한 넓이까지
    [SerializeField] private Text[] breedPcts;           // 48%
    [SerializeField] private float letterStart = 0.15f, letterStep = 0.16f, letterTime = 0.5f;
    [SerializeField] private float barStart = 0.8f, barStep = 0.09f, barTime = 0.9f;

    private static readonly Color SegOn = new Color(1f, 0.361f, 0.541f, 1f);          // #FF5C8A — 닮은 견종 첫 막대와 같은 색
    private static readonly Color SegOff = new Color(1f, 1f, 1f, 0.10f);
    private static readonly Color AxisOn = new Color(0.953f, 0.961f, 0.965f, 1f);     // 고른 쪽 — 카드 글자색
    private static readonly Color AxisOff = new Color(0.549f, 0.584f, 0.616f, 1f);    // 안 고른 쪽 — 회색
    private const string Pink = "#FF5C8A";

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

    private bool has, hasBti;
    private string[] tagWords = new string[0];
    private bool fitDirty;
    private float fitWidth = -1f;

    /// <summary>카드를 채울 때 (R0926PetModal.FillCard · 공유로 견종을 다시 받았을 때)</summary>
    public void Fill(JSONNode p)
    {
        var m = p != null ? p["breed_mix"] : null;
        has = m != null && m.IsObject && Str(m["title"]).Length > 0;
        bool cat = p != null && Str(p["species"]) == "cat";
        bool plain = has && m["plain"].AsBool;   // 견종을 모를 때 서버가 기본 성격으로 만든 카드
        var bt = has ? m["bti"] : null;
        hasBti = bt != null && bt.IsObject && Str(bt["code"]).Length == 4;
        string label = hasBti ? Str(bt["label"]) : "";
        if (tagLabel != null)
            tagLabel.text = hasBti ? string.Format(L("{0} 카드", "{0} card", "{0}カード", "{0}卡片", "Tarjeta {0}"), label)
                : plain ? L("우리 아이 성격 카드", "Personality card", "性格カード", "性格卡片", "Tarjeta de personalidad")
                : cat ? L("닮은 고양이 카드", "Cat look-alike card", "そっくり猫種カード", "相似猫咪卡片", "Tarjeta de gato parecido")
                : L("닮은 견종 카드", "Breed look-alike card", "そっくり犬種カード", "相似品种卡片", "Tarjeta de raza parecida");
        if (mixOnly != null) foreach (var g in mixOnly) if (g != null && g.activeSelf != has) g.SetActive(has);
        if (btiOnly != null) foreach (var g in btiOnly) if (g != null && g.activeSelf != hasBti) g.SetActive(hasBti);
        if (nameRow != null && nameRow.activeSelf == hasBti) nameRow.SetActive(!hasBti);
        if (foot != null)
            foot.text = hasBti
                ? string.Format(plain
                    ? L("{0}는 나이 · 이야기로 재미 삼아 본 성격 유형이에요 · 아이마다 달라요", "{0} is a just-for-fun type based on age and your story · every pet is unique",
                        "{0}は年齢・エピソードから楽しく占った性格タイプです・性格は一匹ずつ違います", "{0}是根据年龄和故事趣味推测的性格类型 · 每只宝贝都不一样", "El {0} es un tipo para divertirse, según la edad y su historia · cada mascota es única")
                    : L("{0}는 닮은 견종 · 나이 · 이야기로 재미 삼아 본 성격 유형이에요 · 아이마다 달라요", "{0} is a just-for-fun type based on look-alike breeds, age and your story · every pet is unique",
                        "{0}は似ている犬種・年齢・エピソードから楽しく占った性格タイプです・性格は一匹ずつ違います", "{0}是根据相似品种、年龄和故事趣味推测的性格类型 · 每只宝贝都不一样", "El {0} es un tipo para divertirse, según razas parecidas, edad e historia · cada mascota es única"), label)
                : plain ? L("나이 · 이야기로 짐작한 성격이에요 · 아이마다 달라요", "Guessed from age and your story · every pet is unique",
                    "年齢・エピソードから推測した性格です・性格は一匹ずつ違います", "根据年龄和故事推测的性格 · 每只宝贝都不一样", "Personalidad estimada por edad e historia · cada mascota es única")
                : L("닮은 견종 · 나이 · 이야기로 짐작한 성격이에요 · 아이마다 달라요", "Guessed from look-alike breeds, age and your story · every pet is unique",
                    "似ている犬種・年齢・エピソードから推測した性格です・性格は一匹ずつ違います", "根据相似品种、年龄和故事推测的性格 · 每只宝贝都不一样", "Personalidad estimada por razas parecidas, edad e historia · cada mascota es única");
        if (!has) return;

        string call = Str(m["call"]);
        if (call.Length == 0) call = Str(p["name"]);
        string who = call.Length > 0 ? call : cat ? L("우리 고양이", "Your kitty", "うちの猫", "我家猫咪", "Tu gatito") : L("우리 아이", "Your pup", "うちの子", "我家宝贝", "Tu peludito");
        if (hasBti) FillBti(bt, call.Length > 0 ? call : cat ? L("우리 고양이", "Your kitty", "うちの猫", "我家猫咪", "tu gatito") : L("우리 아이", "Your pup", "うちの子", "我家宝贝", "tu peludito"), label);   // 스페인어만 문장 가운데라 작은 글자

        if (nickname != null) nickname.text = string.Format(L("「{0}」", "“{0}”", "「{0}」", "「{0}」", "“{0}”"), Str(m["title"]));
        tagWords = Words(m["tags"]);
        for (int i = 0; tagChipTexts != null && i < tagChipTexts.Length; i++)
            if (tagChipTexts[i] != null) tagChipTexts[i].text = i < tagWords.Length ? "#" + tagWords[i] : "";
        if (voiceHead != null)
            voiceHead.text = string.Format(call.Length > 0 ? L("{0}의 한마디", "{0} says", "{0}のひとこと", "{0}想说", "{0} dice") : L("{0} 한마디", "{0} says", "{0}のひとこと", "{0}想说", "{0} dice"), who);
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
        fitDirty = true;
        Fit();   // 칸 넓이를 이미 알면 바로 (모르면 LateUpdate 가 레이아웃 뒤에)
        introPending = true;   // 같은 프레임의 LateUpdate 에서 — 닮은 견종 막대(FillBreeds)까지 채워진 뒤, 그리기 전에
    }

    // 견BTI — 「콩이의 견BTI는」 · 네 글자 · 유형 이름♥ · 한 줄 · 네 축 · 찰떡 친구 (서버 pet_bti.of — 앱 언어)
    private void FillBti(JSONNode bt, string who, string label)
    {
        string code = Str(bt["code"]);
        if (btiKick != null) btiKick.text = string.Format(L("{0}의 {1}는", "{0}'s {1} is", "{0}の{1}は", "{0}的{1}是", "El {1} de {0} es"), who, label);
        for (int i = 0; btiLetters != null && i < btiLetters.Length; i++)
            if (btiLetters[i] != null) btiLetters[i].text = i < code.Length ? code[i].ToString() : "";
        if (btiName != null) btiName.text = Str(bt["name"]) + "<color=" + Pink + ">♥</color>";
        if (btiLine != null) btiLine.text = Str(bt["line"]);
        var axes = bt["axes"];
        for (int i = 0; i < 4; i++)
        {
            var a = axes != null && axes.IsArray && i < axes.Count ? axes[i] : null;
            if (a == null) continue;
            bool left = Str(a["pick"]) == Str(a["l"]);
            int pct = Mathf.Clamp(a["pct"].AsInt, 0, 100);
            string pctTxt = "<color=" + Pink + ">" + pct + "%</color>";
            if (axisLeft != null && i < axisLeft.Length && axisLeft[i] != null)
            {
                axisLeft[i].text = Str(a["l"]) + " " + Str(a["lk"]) + (left ? " " + pctTxt : "");
                axisLeft[i].color = left ? AxisOn : AxisOff;
            }
            if (axisRight != null && i < axisRight.Length && axisRight[i] != null)
            {
                axisRight[i].text = (left ? "" : pctTxt + " ") + Str(a["rk"]) + " " + Str(a["r"]);
                axisRight[i].color = left ? AxisOff : AxisOn;
            }
            if (axisFills != null && i < axisFills.Length && axisFills[i] != null)
            {
                var f = axisFills[i];
                float w = pct / 100f;
                f.anchorMin = new Vector2(left ? 0f : 1f - w, 0f);
                f.anchorMax = new Vector2(left ? w : 1f, 1f);
                f.offsetMin = f.offsetMax = Vector2.zero;
            }
        }
        string best = Str(bt["best"]);
        if (mateCode != null) mateCode.text = "<color=" + Pink + ">" + best + "</color>  " + Str(bt["best_name"]);
        if (mateNote != null)
            mateNote.text = string.Format(L("친구네 아이가 {0}라면 찰떡궁합!", "If a friend's pet is {0}, it's a perfect match!", "友だちの子が{0}なら相性ぴったり！",
                "朋友家的宝贝是{0}的话，就是天生一对！", "Si la mascota de un amigo es {0}, ¡son la pareja perfecta!"), best);
    }

    // ── 한 줄 맞춤 (웹 공유 화면의 fit · tags 와 같은 규칙) ──

    private void LateUpdate()
    {
        if (!has) return;
        if (introPending) StartIntro();
        if (introStart >= 0f) StepIntro();
        float w = nickname != null ? nickname.rectTransform.rect.width : 0f;
        if (fitDirty || (w > 10f && Mathf.Abs(w - fitWidth) > 1f)) Fit();
    }

    // ── 열 때 움직임 (12-12 밤 대표님 「퍼센티지 숫자바가 그냥 발생하는게 아니라 애니메이션으로 · ISTP 도 한장씩 돌아가면서 애니메이션으로」) ──
    // 창을 열 때마다 한 번: 네 글자 알약이 왼쪽부터 한 장씩 옆으로 돌며 나타나고(살짝 튀었다 자리), 네 축 · 닮은 견종 막대가 고른 쪽 끝에서 차오르며 % 가 0 부터 센다.
    // 보는 중에 같은 내용으로 다시 채워지면(공유로 다시 받음 등) 다시 하지 않는다.

    private class Grow { public RectTransform rt; public float target; public bool fromLeft; public float at; }
    private class Count { public Text t; public string text; public int index, len, value, shown = -1; public float at; }
    private readonly System.Collections.Generic.List<Grow> grows = new System.Collections.Generic.List<Grow>();
    private readonly System.Collections.Generic.List<Count> counts = new System.Collections.Generic.List<Count>();
    private static readonly System.Text.RegularExpressions.Regex PctRx = new System.Text.RegularExpressions.Regex(@"(\d+)%");
    private bool introPending;
    private float introStart = -1f, introEnd;
    private string playedKey;

    private void OnEnable()
    {
        playedKey = null;
        if (has) introPending = true;
    }

    private void OnDisable() => FinishIntro();

    private void StartIntro()
    {
        introPending = false;
        string key = IntroKey();
        if (key == playedKey) return;
        playedKey = key;
        grows.Clear(); counts.Clear();
        float last = 0f;
        for (int i = 0; i < 4; i++)
        {
            if (!hasBti || axisFills == null || i >= axisFills.Length) break;
            float at = barStart + i * barStep;
            if (AddGrow(axisFills[i], at)) last = at;
            AddCount(axisLeft != null && i < axisLeft.Length ? axisLeft[i] : null, at);
            AddCount(axisRight != null && i < axisRight.Length ? axisRight[i] : null, at);
        }
        for (int i = 0; breedFills != null && i < breedFills.Length; i++)
        {
            float at = barStart + 0.3f + i * barStep;
            if (AddGrow(breedFills[i], at)) last = Mathf.Max(last, at);
            AddCount(breedPcts != null && i < breedPcts.Length ? breedPcts[i] : null, at);
        }
        introStart = Time.unscaledTime;
        introEnd = Mathf.Max(hasBti ? letterStart + 3 * letterStep + letterTime : 0f, last + barTime);
        StepIntro();   // 첫 모습(글자 숨김 · 막대 0)을 이 프레임에 바로 — 다 찬 모습이 한 번 비치지 않게
    }

    private string IntroKey()
    {
        var sb = new StringBuilder(CodeText());
        if (axisLeft != null) foreach (var t in axisLeft) if (t != null) sb.Append('|').Append(t.text);
        if (breedPcts != null) foreach (var t in breedPcts) if (t != null && t.gameObject.activeInHierarchy) sb.Append('|').Append(t.text);
        return sb.ToString();
    }

    private string CodeText()
    {
        var sb = new StringBuilder();
        if (hasBti && btiLetters != null) foreach (var t in btiLetters) if (t != null) sb.Append(t.text);
        return sb.ToString();
    }

    private bool AddGrow(RectTransform rt, float at)
    {
        if (rt == null || !rt.gameObject.activeInHierarchy) return false;
        bool fromLeft = rt.anchorMin.x <= 0.0005f;   // 왼쪽 축 · 닮은 견종은 왼쪽 끝에서, 오른쪽 축은 오른쪽 끝에서
        grows.Add(new Grow { rt = rt, fromLeft = fromLeft, target = fromLeft ? rt.anchorMax.x : rt.anchorMin.x, at = at });
        return true;
    }

    private void AddCount(Text t, float at)
    {
        if (t == null || !t.gameObject.activeInHierarchy) return;
        var m = PctRx.Match(t.text);
        if (!m.Success) return;
        var g = m.Groups[1];
        counts.Add(new Count { t = t, text = t.text, index = g.Index, len = g.Length, value = int.Parse(g.Value), at = at });
    }

    private void StepIntro()
    {
        float t = Time.unscaledTime - introStart;
        bool done = t >= introEnd;
        for (int i = 0; hasBti && btiLetters != null && i < btiLetters.Length; i++)
        {
            var chip = btiLetters[i] != null ? btiLetters[i].transform.parent : null;
            if (chip == null) continue;
            float p = done ? 1f : Mathf.Clamp01((t - letterStart - i * letterStep) / letterTime);
            chip.localRotation = Quaternion.Euler(0f, 90f * (1f - BackOut(p)), 0f);   // 옆으로 서 있다(안 보임) → 돌아 앞면 · 살짝 지나쳤다 제자리
            chip.localScale = Vector3.one * (1f + 0.14f * Mathf.Sin(Mathf.PI * p));
        }
        foreach (var g in grows)
        {
            float p = done ? 1f : CubicOut(Mathf.Clamp01((t - g.at) / barTime));
            if (g.fromLeft) g.rt.anchorMax = new Vector2(g.target * p, g.rt.anchorMax.y);
            else g.rt.anchorMin = new Vector2(1f - (1f - g.target) * p, g.rt.anchorMin.y);
        }
        foreach (var c in counts)
        {
            int v = done ? c.value : Mathf.RoundToInt(c.value * CubicOut(Mathf.Clamp01((t - c.at) / barTime)));
            if (v == c.shown) continue;
            c.shown = v;
            c.t.text = c.text.Substring(0, c.index) + v + c.text.Substring(c.index + c.len);
        }
        if (done) introStart = -1f;
    }

    private void FinishIntro()
    {
        if (introStart < 0f) return;
        introStart = float.NegativeInfinity;   // StepIntro 가 「다 끝남」으로 — 제자리 · 다 찬 막대 · 원래 글
        introEnd = 0f;
        StepIntro();
        introStart = -1f;
    }

    private static float CubicOut(float x) { x = 1f - x; return 1f - x * x * x; }
    private static float BackOut(float x) { const float s = 1.7f; x -= 1f; return 1f + x * x * ((s + 1f) * x + s); }

    private void Fit()
    {
        float w = nickname != null ? nickname.rectTransform.rect.width : 0f;
        if (w <= 10f) return;   // 아직 레이아웃 전
        fitDirty = false;
        fitWidth = w;
        FitLines(nickname, nickMaxSize, nickMinSize);
        FitLines(voice, voiceMaxSize, voiceMinSize);
        FitChips();
    }

    // 줄마다 한 줄에 들 때까지 글자를 줄인다 — 가장 작게 해도 넘치면 그때만 줄을 바꾼다
    private static void FitLines(Text t, int max, int min)
    {
        if (t == null || max <= 0) return;
        float w = t.rectTransform.rect.width;
        if (w <= 10f) return;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        string[] lines = t.text.Split('\n');
        int size = max;
        for (; size > min; size--)
        {
            t.fontSize = size;
            if (Widest(t, lines) <= w) break;
        }
        t.fontSize = size;
    }

    private static float Widest(Text t, string[] lines)
    {
        var s = t.GetGenerationSettings(Vector2.zero);
        s.horizontalOverflow = HorizontalWrapMode.Overflow;
        s.resizeTextForBestFit = false;
        float ppu = t.pixelsPerUnit > 0f ? t.pixelsPerUnit : 1f;
        float most = 0f;
        foreach (var line in lines) most = Mathf.Max(most, t.cachedTextGeneratorForLayout.GetPreferredWidth(line, s) / ppu);
        return most;
    }

    // #태그 — 앞에서부터 한 줄에 드는 만큼만 (적어도 하나)
    private void FitChips()
    {
        if (tagChips == null || tagChips.Length == 0 || tagChips[0] == null) return;
        var row = tagChips[0].transform.parent as RectTransform;
        float w = row != null ? row.rect.width : 0f;
        float used = 0f;
        bool full = false;
        int shown = 0;
        for (int i = 0; i < tagChips.Length; i++)
        {
            var chip = tagChips[i];
            if (chip == null) continue;
            bool on = false;
            if (!full && i < tagWords.Length && tagChipTexts != null && i < tagChipTexts.Length && tagChipTexts[i] != null)
            {
                var hl = chip.GetComponent<HorizontalLayoutGroup>();
                float cw = tagChipTexts[i].preferredWidth + (hl != null ? hl.padding.horizontal : 0);
                float next = used + (shown > 0 ? tagGap : 0f) + cw;
                if (shown == 0 || w <= 10f || next <= w) { on = true; used = next; shown++; }
                else full = true;
            }
            if (chip.activeSelf != on) chip.SetActive(on);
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

    // #태그 낱말 — 띄어쓰기를 붙여서 (#사람좋아함)
    private static string[] Words(JSONNode a)
    {
        var list = new System.Collections.Generic.List<string>();
        for (int i = 0; a != null && a.IsArray && i < a.Count; i++)
        {
            string t = Str(a[i]).Replace(" ", "");
            if (t.Length > 0) list.Add(t);
        }
        return list.ToArray();
    }

    private static string Str(JSONNode n) => n == null || n.IsNull ? "" : n.Value;

    /// <summary>마지막으로 채운 카드에 견BTI(냥BTI)가 있나 — 인증 직후 「우리 아이의 견BTI가 도착했어요」 (R0926PetModal.Arrive)</summary>
    public bool HasBti => hasBti;

#if UNITY_EDITOR
    public bool EditorHas => has;
    public bool EditorHasBti => hasBti;
    public string EditorTag => tagLabel != null ? tagLabel.text : "";
    public string EditorNickname => nickname != null ? nickname.text : "";
    /// <summary>보이는 #태그 — 한 줄에 든 것만 「#a   #b」</summary>
    public string EditorTags
    {
        get
        {
            var sb = new StringBuilder();
            for (int i = 0; tagChips != null && i < tagChips.Length; i++)
                if (tagChips[i] != null && tagChips[i].activeSelf && tagChipTexts[i] != null) { if (sb.Length > 0) sb.Append("   "); sb.Append(tagChipTexts[i].text); }
            return sb.ToString();
        }
    }
    public int EditorTagWords => tagWords.Length;
    public string EditorVoiceHead => voiceHead != null ? voiceHead.text : "";
    public string EditorVoice => voice != null ? voice.text : "";
    public Text EditorVoiceText => voice;
    public Text EditorNickText => nickname;
    public string EditorTraits => traits != null ? traits.text : "";
    public string EditorStory => story != null ? story.text : "";
    public string EditorLife => life != null && life.gameObject.activeSelf ? life.text : "";
    public string EditorFoot => foot != null ? foot.text : "";
    public string EditorKick => btiKick != null ? btiKick.text : "";
    public string EditorCode { get { var sb = new StringBuilder(); if (btiLetters != null) foreach (var t in btiLetters) if (t != null) sb.Append(t.text); return sb.ToString(); } }
    public string EditorBtiName => btiName != null ? btiName.text : "";
    public string EditorBtiLine => btiLine != null ? btiLine.text : "";
    public string EditorAxis(int i) => axisLeft != null && i < axisLeft.Length && axisLeft[i] != null ? axisLeft[i].text + "|" + axisRight[i].text : "";
    public RectTransform EditorAxisFill(int i) => axisFills != null && i < axisFills.Length ? axisFills[i] : null;
    public string EditorMate => mateCode != null ? mateCode.text + "|" + (mateNote != null ? mateNote.text : "") : "";
    public bool EditorBtiShown { get { if (btiOnly == null || btiOnly.Length == 0) return false; foreach (var g in btiOnly) if (g != null && !g.activeSelf) return false; return true; } }
    public string EditorMeter(int r) => meterLabels != null && r < meterLabels.Length && meterLabels[r] != null ? meterLabels[r].text + "|" + meterWords[r].text : "";
    public bool EditorMixShown { get { if (mixOnly != null) foreach (var g in mixOnly) if (g != null && !g.activeSelf) return false; return true; } }
    public int EditorCareCount { get { int c = 0; if (careRows != null) foreach (var r in careRows) if (r != null && r.activeSelf) c++; return c; } }
    public string EditorCare(int i) => careTexts != null && i < careTexts.Length && careTexts[i] != null ? careKeys[i].text + "|" + careTexts[i].text : "";
    public Sprite EditorCareIcon(int i) => careIcons != null && i < careIcons.Length && careIcons[i] != null ? careIcons[i].sprite : null;
    public bool EditorIntroRunning => introStart >= 0f;
    /// <summary>네 글자 알약 i 의 돌아간 각도(0 = 앞면) — 열 때 움직임 시험</summary>
    public float EditorLetterAngle(int i) { var c = btiLetters != null && i < btiLetters.Length && btiLetters[i] != null ? btiLetters[i].transform.parent : null; if (c == null) return -1f; float y = c.localEulerAngles.y; return y > 180f ? y - 360f : y; }
    public RectTransform EditorBreedFill(int i) => breedFills != null && i < breedFills.Length ? breedFills[i] : null;
#endif
}
