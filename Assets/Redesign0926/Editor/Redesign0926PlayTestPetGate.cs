using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-01 반려동물 인증 시험 (petgate) — 대표님 「앱이 켜지고 10초 후 … 인증 / 나중에 … '추가 / 보물찾기 / 메세지' 기능을 안되도록 막는거야 …
    /// QR스캐너처럼 반려동물을 인식하는 듯한 카메라 애니메이션 … '이름 / 나이 / 성별 / 반려동물과의 에피소드' … 에피소드는 10자 이상 …
    /// 인증되면 프로필 아이디에 노란색으로 하이라이트 줄 … '프로필 편집' … '나의 반려동물' … QR스티커」.
    /// 12-03 대표님 「아이디에 노란색 하이라이트 하는 것말고, 노란색 별표 느낌이 아이디 우측에 … 누르면 해당 '반려동물 카드'」 · 「하단탭 프로필에 있는 아이디는 보이지 않도록 … 사진만 … 크게」
    /// — 형광펜 줄 대신 아이디 오른쪽 인장(내 것 → 나의 반려동물 · 남의 것 → 그 사람 카드) · 도크 프로필 칸은 사진만.
    /// 서버는 모두 에디터 가짜 (상태 · 알아보기 · 인증 · QR · 사진) — 운영 서버에 쓰지 않는다. 카메라는 가짜 그림.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string PgUid = "424242", PgName = "pet_tester";
        private const string PgOther = "424243", PgOtherName = "bori_mom", PgPlain = "424244";
        private const string PgRoot = "PetAuth0926/Panel0926";
        private static bool pgVerified, pgLogin;
        private static Dictionary<string, string> pgSent;
        private static string pgScanPet = "dog";
        private static byte[] pgJpg;
        private static string[] pgGiftBefore;   // 「선물로 숨기기」 켜기 전 칩 (12-12)
        private static bool pgGiftCode;
        private const string PgPc = "MyPet0926/Card0926/View0926/Viewport/Content/PetCard0926/";   // 12-12 저녁 — 성격 카드 한 장 (뒷면 없음)
        private const string PgBr = PgPc + "Breeds0926/";
        // 서버 pet_breed_info.mix 가 콩이(푸들 48 · 말티즈 31 · 포메라니안 12 · 3살 · 남아 · 「산책 나가면 꼭 같은 나무에 인사해요」)에 돌려주는 성격 카드 그대로 (12-12 저녁 — 이름 · 나이 · 에피소드 반영 · 12-12 밤 견BTI ENTP)
        private const string PgBreedMix = ",\"breed_mix\":{\"title\":\"눈치 빠른 애교 요정\",\"call\":\"콩이\",\"story\":\"푸들의 영리함에 말티즈의 애교가 더해졌어요. 새 놀이와 규칙을 금방 익히고, 애교로 가족을 사르르 녹여요. 포메라니안을 조금 닮아 늘 밝은 얼굴로 가족을 반겨요. 다만 낯선 소리엔 먼저 짖어 알릴 수 있어요.\",\"life\":\"콩이는 지금 3살, 성격이 자리 잡고 가족과 손발이 척척 맞는 시기예요. 콩이의 하루 중 가장 신나는 시간은 단연 산책이에요.\",\"voice\":[\"산책 가자는 말, 오늘은 언제 해 줄 거야?\",\"오늘도 같이 신나게 보내자!\"],\"tags\":[\"산책러버\",\"팔팔청춘\",\"애교쟁이\",\"우리집왕자\",\"에너자이저\"],\"traits\":[\"활발\",\"영리\",\"애교\",\"사람 좋아함\"],\"stage\":\"한창때\",\"energy\":3.5,\"shed\":1.4,\"third\":4.1,\"care\":[{\"k\":\"산책\",\"t\":\"하루 산책 1~2시간 — 공놀이 · 노즈워크로 힘을 빼 주세요\"},{\"k\":\"털 관리\",\"t\":\"털은 잘 안 빠지지만 계속 자라 엉키기 쉬워요 — 자주 빗질하고 4~6주마다 미용해 주세요\"},{\"k\":\"훈련\",\"t\":\"칭찬 · 간식으로 가르치면 잘 따라와요 — 하루 10분씩 꾸준히\"},{\"k\":\"나이\",\"t\":\"3살 · 한창때 — 가장 튼튼한 때예요. 1년에 한 번 건강검진 · 예방접종 · 치석 관리를 챙겨 두면 오래 건강해요\"},{\"k\":\"건강\",\"t\":\"푸들 · 말티즈 모두 무릎(슬개골)이 약한 편이에요 — 미끄럼 방지 매트를 깔고 높은 곳에서 뛰어내리지 않게 해 주세요\"}],\"bti\":{\"label\":\"견BTI\",\"code\":\"ENTP\",\"name\":\"장난 천재 개그견\",\"line\":\"새 장난감은 5분 만에 공략 완료. 머리 쓰는 장난이 특기예요.\",\"axes\":[{\"l\":\"E\",\"r\":\"I\",\"pick\":\"E\",\"pct\":71,\"lk\":\"인싸파\",\"rk\":\"집콕파\"},{\"l\":\"N\",\"r\":\"S\",\"pick\":\"N\",\"pct\":70,\"lk\":\"탐험파\",\"rk\":\"현실파\"},{\"l\":\"T\",\"r\":\"F\",\"pick\":\"T\",\"pct\":70,\"lk\":\"머리파\",\"rk\":\"마음파\"},{\"l\":\"J\",\"r\":\"P\",\"pick\":\"P\",\"pct\":92,\"lk\":\"루틴파\",\"rk\":\"즉흥파\"}],\"best\":\"INTJ\",\"best_name\":\"밀당 고수 전략견\",\"lang\":\"ko\"}}";
        private static R0926HuntCard PgHunt() => UnityEngine.Object.FindAnyObjectByType<R0926HuntCard>();
        private static readonly string[] PgGiftKeys = { "shape", "mode", "winners", "players", "visible", "audience", "start", "duration" };

        // 12-12 밤 — 서버가 영어(X-Lang en)로 만든 같은 아이 카드 (pet_breed_info.mix · Coco · 푸들 48 · 말티즈 31 · 포메라니안 12)
        private const string PgEnMix = ",\"breed_mix\":{\"title\":\"Brainy Charm Fairy\",\"call\":\"Coco\",\"story\":\"Poodle smarts with a dash of Maltese charm. Picks up new games and rules in no time, and melts the whole family with irresistible cuteness. Has a bit of Pomeranian in the mix, too, and greets the family with a sunny smile every time. Just a heads-up: unfamiliar sounds may set off a round of alert barking.\",\"life\":\"At 3, Coco is in the prime of life — healthy and strong, inside and out. The best part of Coco's day is, hands down, walk time.\",\"voice\":[\"Let's go all the way to the end of that street today!\",\"This is my prime. I can do anything!\"],\"tags\":[\"WalkLover\",\"InMyPrime\",\"CutiePie\",\"PuppyPrince\",\"LiveWire\"],\"traits\":[\"Lively\",\"Smart\",\"Charming\",\"Loves people\"],\"stage\":\"Prime Time\",\"energy\":3.5,\"shed\":1.4,\"third\":4.1,\"care\":[{\"id\":\"walk\",\"k\":\"Walks\",\"t\":\"1–2 hours of walking a day — burn off energy with fetch and nose work\"},{\"id\":\"coat\",\"k\":\"Coat\",\"t\":\"Sheds very little but keeps growing and tangles easily — brush often and groom every 4–6 weeks\"},{\"id\":\"teach\",\"k\":\"Training\",\"t\":\"Learns well with praise and treats — 10 minutes a day, every day\"},{\"id\":\"age\",\"k\":\"Age\",\"t\":\"Age 3 · Prime Time — At peak health. Keep up yearly checkups, vaccines and dental care for a long, healthy life\"},{\"id\":\"health\",\"k\":\"Health\",\"t\":\"From the Poodle · Maltese side: knees (kneecaps) tend to be weak — lay down non-slip mats and discourage jumping from high places\"}],\"plain\":false,\"lang\":\"en\",\"bti\":{\"label\":\"DogBTI\",\"code\":\"ENTP\",\"name\":\"Class Clown Genius\",\"line\":\"New toys get figured out in 5 minutes flat. Brainy mischief is the specialty.\",\"axes\":[{\"l\":\"E\",\"r\":\"I\",\"pick\":\"E\",\"pct\":71,\"lk\":\"Party animal\",\"rk\":\"Homebody\"},{\"l\":\"N\",\"r\":\"S\",\"pick\":\"N\",\"pct\":70,\"lk\":\"Explorer\",\"rk\":\"Down-to-earth\"},{\"l\":\"T\",\"r\":\"F\",\"pick\":\"T\",\"pct\":70,\"lk\":\"Brainy\",\"rk\":\"Big-hearted\"},{\"l\":\"J\",\"r\":\"P\",\"pick\":\"P\",\"pct\":92,\"lk\":\"Routine lover\",\"rk\":\"Free spirit\"}],\"best\":\"INTJ\",\"best_name\":\"Hard-to-Get Strategist\",\"lang\":\"en\"}}";
        private static R0926PetModal PgModal() => UnityEngine.Object.FindAnyObjectByType<R0926PetModal>(FindObjectsInactive.Include);
        private static string PgStep() { var m = PgModal(); return m != null ? m.EditorStep : "-"; }
        private static Text PgText(string path) => Find(PgRoot + "/" + path)?.GetComponent<Text>();

        private static void PlanPetGate()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(1.0f);
            Do(() =>
            {
                SessionState.SetBool(LoginReadyKey, true);
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                P2PManager.EditorBase = NmDeadStub;
                FirebaseNotification.EditorBase = NmDeadStub;
                R0926HuntApi.EditorBase = NmDeadStub;
                R0926Nearby.EditorBase = NmDeadStub;
                R0926FriendsMap.EditorBase = NmDeadStub;
                CommentManager.EditorBase = NmDeadStub;
                PlayerPrefs.DeleteKey("r0926_pet_" + PgUid);
                PlayerPrefs.DeleteKey("r0926_pet_" + PgUid + "_j");
                var tex = new Texture2D(96, 96, TextureFormat.RGB24, false);
                for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++) tex.SetPixel(x, y, new Color(0.85f, 0.6f + x / 400f, 0.35f + y / 300f));
                tex.Apply();
                pgJpg = tex.EncodeToJPG(85);
                UnityEngine.Object.DestroyImmediate(tex);
                pgVerified = false;
                pgSent = null;
                pgScanPet = "";
                R0926PetGate.EditorOn = true;
                R0926PetGate.EditorStatus = () => (200, pgVerified
                    ? "{\"ok\":true,\"required\":true,\"verified\":true,\"pet\":{\"species\":\"dog\",\"name\":\"콩이\",\"age\":3,\"gender\":\"male\",\"episode\":\"산책 나가면 꼭 같은 나무에 인사해요\",\"photo\":\"/api/pet/photo?v=1\",\"breeds\":[{\"n\":\"푸들\",\"p\":48},{\"n\":\"말티즈\",\"p\":31},{\"n\":\"포메라니안\",\"p\":12}]" + PgBreedMix + "}}"
                    : "{\"ok\":true,\"required\":true,\"verified\":false}");
                R0926PetModal.EditorFrame = () => pgJpg;
                R0926PetModal.EditorScan = () => (200, pgScanPet.Length > 0 ? "{\"ok\":true,\"pet\":\"" + pgScanPet + "\",\"score\":0.93}" : "{\"ok\":true,\"pet\":null,\"score\":0.1}");
                R0926PetModal.EditorVerify = f =>
                {
                    pgSent = new Dictionary<string, string>(f);
                    return (200, "{\"ok\":true,\"verified\":true,\"pet\":{\"species\":\"dog\",\"name\":\"" + f["name"] + "\",\"age\":" + f["age"] + ",\"gender\":\"" + f["gender"] + "\",\"episode\":\"" + f["episode"] + "\",\"photo\":\"/api/pet/photo?v=2\",\"breeds\":[{\"n\":\"푸들\",\"p\":48},{\"n\":\"말티즈\",\"p\":31},{\"n\":\"포메라니안\",\"p\":12}]" + PgBreedMix + "}}");
                };
                R0926PetModal.EditorShare = () => (200, "{\"ok\":true,\"qr\":\"/api/profile/qr.png\",\"url\":\"https://woopang.com/u/PetTok123456\"}");
                R0926PetModal.EditorQr = PgQrPng;
                R0926PetModal.EditorPhoto = () => pgJpg;
                SfLogin(true, PgUid);
                LoginManager.Instance.CurrentUser.username = PgName;
                pgLogin = true;
                ProfileManager.EditorMine = () => new ProfileData { id = PgUid, username = PgName };
                ProfileManager.EditorMineDelay = 0f;
                ProfileManager.Instance?.EditorForgetMine();
                R0926PetGate.Refresh();
            });
            Wait(() => R0926PetGate.Known && R0926PetGate.LoggedIn, 4f, "인증 상태 받음");
            Check(() => R0926PetGate.LoggedIn && R0926PetGate.Known && !R0926PetGate.Verified && !R0926PetGate.Allowed,
                "준비: 시험 아이디 로그인 · 인증 전 — 추가 · 보물찾기 · 메세지 막힘");
            Check(() => PgModal() != null && Find(PgRoot) != null && !Active(PgRoot), "준비: 인증 창(PetAuth0926) 있고 닫혀 있다");

            // 1) 자동 권유 — 열린 목록은 닫히고 권유 창만 (근처장소 · 하늘보기 등 다 사라지고)
            Do(() => Click("Dock0926/List_Button"));
            Wait(() => Active("ListPanel"), 3f, "목록 열림");
            Sleep(0.6f);
            Do(() => R0926PetGate.EditorAutoNow(0.2f));
            Wait(() => PgStep() == "Intro", 6f, "자동 권유 창");
            Sleep(0.6f);
            DfLive(() => PgStep() == "Intro" && !Active("ListPanel"), () => $"자동 권유 — 목록을 닫고 「인증 / 나중에」 창 (단계 {PgStep()} · 열린 창 {OpenPanels()})");
            Check(() => PgText("Intro0926/Card0926/Title0926")?.text == "반려동물 인증" && PgText("Intro0926/Card0926/Go0926/Label0926")?.text == "인증하기",
                "  └ 제목 「반려동물 인증」 · 버튼 「인증하기」");
            Shot("pet_intro_auto");

            // 2) 나중에 — 닫히고 막힌 것을 알려 준다
            Do(() => Click(PgRoot + "/Intro0926/Card0926/Later0926"));
            Sleep(0.3f);
            DfLive(() => !Active(PgRoot) && PsToast("반려동물 인증 후에"), () => $"「나중에」 — 창이 닫히고 「… 반려동물 인증 후에 쓸 수 있어요」 안내 (단계 {PgStep()})");
            Sleep(2.5f);

            // 3) 막힌 하단 탭 — 손가락으로 누르면(실제 맞히기) 탭 대신 「반려동물 인증해야 사용 가능해요」
            foreach (var slot in new[] { "PlusButton", "Hunt_Button0926", "Message_Button" })
            {
                string s = slot;
                DfLive(() => PgTopHit("Dock0926/" + s) == "PetLock0926", () => $"{s}: 맨 위에 덮개가 맞는다 (맞은 것 {PgTopHit("Dock0926/" + s)})");
                Do(() => PgTap("Dock0926/" + s));
                Wait(() => PgStep() == "Intro", 3f, s + " 막힘 창");
                Sleep(0.4f);
                DfLive(() => PgStep() == "Intro" && !Active("UploadPage") && !Active("MessagePanel")
                             && PgText("Intro0926/Card0926/Title0926")?.text == "반려동물 인증해야 사용 가능해요",
                    () => $"{s} 누름 — 탭은 열리지 않고 「반려동물 인증해야 사용 가능해요」 (열린 창 {OpenPanels()} · 추가 {Active("UploadPage")})");
                if (s == "PlusButton") Shot("pet_blocked");
                Back();
                Wait(() => !Active(PgRoot), 2f, "뒤로가기로 닫힘");
                Check(() => !Active(PgRoot), "  └ 뒤로가기 = 나중에 (창 닫힘)");
                Sleep(0.4f);
            }

            // 4) 코드로 여는 길도 막힌다 — 메세지 창 · 대화방 (WOOPANG 고객센터는 열린다)
            Do(() => UnityEngine.Object.FindAnyObjectByType<MessagePanelManager>(FindObjectsInactive.Include)?.OpenMessagePanel());
            Sleep(0.5f);
            DfLive(() => PgStep() == "Intro" && !Active("MessagePanel"), () => $"메세지 창 열기 — 막힘 창 (단계 {PgStep()} · 열린 창 {OpenPanels()})");
            Do(() => PgModal()?.Close());
            Sleep(0.3f);

            // 5) 내 프로필 — 아이디 옆 「반려동물 인증」 배지 (아이디 칸 반)
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing != null, 4f, "내 프로필 열림");
            Sleep(0.8f);
            DfLive(() => PgBadgeOk(out _), () => { PgBadgeOk(out string why); return "내 프로필 — 아이디 오른쪽에 「반려동물 인증」 배지 · 아이디 칸은 반 (" + why + ")"; });
            Check(() => !PgMarkOn(ProfileManager.Instance.petNameMark), "  └ 인증 전 — 아이디 옆 인장 없음");
            Shot("pet_profile_badge");
            Do(() => ProfileManager.Instance.petBadge.GetComponent<Button>().onClick.Invoke());
            Wait(() => PgStep() == "Intro", 3f, "배지 → 인증 창");
            Sleep(0.4f);
            DfLive(() => PgStep() == "Intro" && Active("FullProfilePanel") && PgText("Intro0926/Card0926/Title0926")?.text == "반려동물 인증",
                () => $"배지 누름 — 프로필 위에 「인증 / 나중에」 창 (단계 {PgStep()})");

            // 6) 인증하기 — 스캐너 (메인 화면은 감추고 카메라 그림만)
            Do(() => Click(PgRoot + "/Intro0926/Card0926/Go0926"));
            Wait(() => PgStep() == "Scan", 3f, "스캐너");
            Sleep(1.2f);
            DfLive(() => PgStep() == "Scan" && PgModal().EditorWorldHidden && PgMainAlpha() == 0f,
                () => $"인증하기 — 스캐너 · 메인 화면 감춤 (단계 {PgStep()} · 메인 투명도 {PgMainAlpha():0.00})");
            DfLive(() => PgScanFrameOk(out _), () => { PgScanFrameOk(out string why); return "스캐너 — 네모 · 네 모서리 · 어둡게 덮은 네 장이 네모를 빈틈없이 둘러싼다 (" + why + ")"; });
            Check(() => PgModal().EditorStatusText.Length > 0, "  └ 안내 줄이 있다");
            Shot("pet_scan");
            // 알아보면 — 두 번 연달아 같은 동물이면 찍고 소개 쓰기로
            Do(() => pgScanPet = "dog");
            Wait(() => PgStep() == "Form", 8f, "알아봄 → 소개 쓰기");
            Sleep(0.6f);
            DfLive(() => PgStep() == "Form" && PgText("Form0926/Card0926/View0926/Viewport/Content/PhotoRow0926/Species0926/Text0926")?.text == "강아지"
                         && Find(PgRoot + "/Form0926/Card0926/View0926/Viewport/Content/PhotoRow0926/Photo0926/Pic0926")?.GetComponent<RawImage>()?.texture != null,
                () => $"강아지를 알아봄 — 소개 쓰기 · 찍은 사진 · 「강아지」 (단계 {PgStep()})");
            DfLive(() => PgSameFrame(PgRoot + "/Form0926/Card0926", "FullProfilePanel/Content", out _),
                () => { PgSameFrame(PgRoot + "/Form0926/Card0926", "FullProfilePanel/Content", out string why); return "소개 쓰기 창 = 프로필 · 목록 창과 같은 틀 (" + why + ")"; });
            Shot("pet_form");
            // 12-13 대표님 「'이름' 옆에 그냥 바로 '나이'」 — 한 줄
            DfLive(() => PgNameAgeRow(out _), () => { PgNameAgeRow(out string why); return "이름 · 나이 한 줄 — 이름 칸 오른쪽에 나이 칸 · 「살」 · 같은 높이 · 안 겹침 · 창 안 (" + why + ")"; });

            // 7) 칸 확인 — 이름 · 나이 · 성별 · 에피소드 10자
            Do(() => Click(PgRoot + "/Form0926/Card0926/Save0926"));
            Sleep(0.2f);
            Check(() => PgModal().EditorMessage == "이름을 써 주세요" && pgSent == null, "빈 칸 저장 — 「이름을 써 주세요」 · 보내지 않음");
            Do(() =>
            {
                var m = PgModal();
                PgInput("Form0926/Card0926/View0926/Viewport/Content/NameAge0926/F_name/Input").text = "콩이";
                PgInput("Form0926/Card0926/View0926/Viewport/Content/NameAge0926/F_age/AgeRow0926/Input").text = "3";
                Click(PgRoot + "/Form0926/Card0926/Save0926");
            });
            Sleep(0.2f);
            Check(() => PgModal().EditorMessage == "성별을 골라 주세요", "성별 안 고름 — 「성별을 골라 주세요」");
            Do(() =>
            {
                Click(PgRoot + "/Form0926/Card0926/View0926/Viewport/Content/F_gender/GenderRow0926/Male0926");
                PgInput("Form0926/Card0926/View0926/Viewport/Content/F_episode/Input").text = "귀여워요 정말";
            });
            Sleep(0.2f);
            Check(() => PgModal().EditorGender == 0, "「남아」 고름");
            DfLive(() => (PgText("Form0926/Card0926/View0926/Viewport/Content/F_episode/Count0926")?.text ?? "").StartsWith("6자"),
                () => $"에피소드 글자 수 — 빈칸 빼고 셈 ({PgText("Form0926/Card0926/View0926/Viewport/Content/F_episode/Count0926")?.text})");
            Do(() => Click(PgRoot + "/Form0926/Card0926/Save0926"));
            Sleep(0.2f);
            Check(() => PgModal().EditorMessage == "에피소드를 10자 이상 써 주세요" && pgSent == null, "에피소드 6자 — 「에피소드를 10자 이상 써 주세요」 · 보내지 않음");
            Shot("pet_form_short");
            Do(() =>
            {
                PgInput("Form0926/Card0926/View0926/Viewport/Content/F_episode/Input").text = "산책 나가면 꼭 같은 나무에 인사해요";
                R0926PetReveal.EditorHoldOpen = 0.8f;   // 사진 — 터지는 순간 · 뒷면 · 뒤집히는 순간에 멈춰 찍는다
                R0926PetReveal.EditorHoldRise = 0.3f;
                Click(PgRoot + "/Form0926/Card0926/Save0926");
            });
            // 12-13 대표님 「인증 완료되면 바로 축하모션 발생하면서 카드가 짜잔 … '우리 아이의 견BTI가 도착했어요'」 — 완료 창 없이 바로 「나의 반려동물」 카드가 보물찾기 축하처럼
            Wait(() => PgStep() == "MyPet", 4f, "인증 완료 → 카드 짜잔");
            Sleep(0.25f);
            Shot("pet_reveal_burst");   // 번쩍 · 꽃가루 · 빛줄기 (카드는 아직 안 보임)
            DfLive(() => { var r = PgModal().EditorReveal; return r != null && r.EditorPhase != "None" && r.EditorPieces > 20 && r.EditorShade > 0.3f && R0926PetReveal.EditorBuzz >= 1 && !Active(PgRoot + "/Done0926"); },
                () => { var r = PgModal().EditorReveal; return $"짜잔 — 완료 창 없이 어둠 · 꽃가루 · 강한 진동 (단계 {r?.EditorPhase} · 꽃가루 {r?.EditorPieces} · 어둠 {r?.EditorShade:0.00} · 진동 {R0926PetReveal.EditorBuzz} · 완료 창 {Active(PgRoot + "/Done0926")})"; });
            DfLive(() => PgModal().EditorReveal?.EditorCardAlpha == 0f, () => $"  └ 터지는 동안 카드는 아직 안 보임 (투명도 {PgModal().EditorReveal?.EditorCardAlpha:0.00})");
            Do(() => R0926PetReveal.EditorHoldOpen = -1f);
            Wait(() => PgModal().EditorReveal?.EditorPhase == "Rise", 2f, "카드가 솟기 시작");
            Sleep(0.3f);
            DfLive(() => PgModal().EditorReveal.EditorBackFace && PgModal().EditorReveal.EditorCardAlpha == 1f,
                () => $"솟는 카드 — 처음엔 금박 뒷면 · 노란 별 인장 (뒷면 {PgModal().EditorReveal?.EditorBackFace})");
            Shot("pet_reveal_back");    // 솟으며 뒤집히기 전 — 금박 뒷면
            Do(() => R0926PetReveal.EditorHoldRise = 0.62f);
            Sleep(0.3f);
            DfLive(() => !PgModal().EditorReveal.EditorBackFace, () => "  └ 반쯤 돌면 앞면 (나의 반려동물 카드)");
            Shot("pet_reveal_flip");    // 뒤집히며 앞면
            Do(() => R0926PetReveal.EditorHoldRise = -1f);
            Wait(() => PgModal().EditorReveal?.EditorPhase == "Rest", 3f, "카드가 내려앉음");
            Sleep(0.3f);
            DfLive(() => pgSent != null && pgSent["name"] == "콩이" && pgSent["age"] == "3" && pgSent["gender"] == "male" && pgSent["episode"] == "산책 나가면 꼭 같은 나무에 인사해요",
                () => "보낸 칸 — 이름 · 나이 · 성별 · 에피소드 (" + (pgSent == null ? "-" : string.Join(" · ", pgSent.Values)) + ")");
            DfLive(() =>
            {
                var r = PgModal().EditorReveal;
                var card = Find(PgRoot + "/MyPet0926/Card0926") as RectTransform;
                var title = PgText("MyPet0926/Card0926/Title0926");
                return R0926PetGate.Verified && R0926PetGate.Allowed && PgModal().EditorPetCard != null && PgModal().EditorPetCard.EditorHasBti
                       && Active(PgRoot + "/MyPet0926/Card0926/Arrive0926") && PgText("MyPet0926/Card0926/Arrive0926")?.text == "우리 아이의 견BTI가 도착했어요"
                       && title != null && !title.enabled && !Active(PgRoot + "/MyPet0926/Card0926/RevealBackFace0926")
                       && card != null && Mathf.Abs(card.localScale.x - 1f) < 0.001f && Mathf.Abs(card.localScale.y - 1f) < 0.001f && Mathf.Abs(Mathf.DeltaAngle(card.localEulerAngles.z, 0f)) < 0.01f
                       && r.EditorMoved == Vector2.zero && r.EditorRays > 0.2f && R0926PetReveal.EditorBuzz >= 2 && r.EditorScrollTop > 0.99f;
            }, () =>
            {
                var r = PgModal().EditorReveal;
                var card = Find(PgRoot + "/MyPet0926/Card0926") as RectTransform;
                return $"카드가 내려앉음 — 제목 자리에 「{PgText("MyPet0926/Card0926/Arrive0926")?.text}」 · 견BTI 카드 · 뒷면 감춤 · 제자리 · 빛줄기 (인증 {R0926PetGate.Verified} · 크기 {card?.localScale} · 기울기 {card?.localEulerAngles.z:0.00} · 옮김 {r?.EditorMoved} · 빛 {r?.EditorRays:0.00} · 진동 {R0926PetReveal.EditorBuzz} · 스크롤 {r?.EditorScrollTop:0.00} — 1 이면 맨 위)";
            });
            DfLive(() => PgSameFrame(PgRoot + "/MyPet0926/Card0926", "FullProfilePanel/Content", out _),
                () => { PgSameFrame(PgRoot + "/MyPet0926/Card0926", "FullProfilePanel/Content", out string why); return "  └ 내려앉은 카드 = 프로필 · 목록 창과 같은 틀 (" + why + ")"; });
            DfLive(() => !ToastHas("인증 완료!"), () => "  └ 카드를 보는 동안엔 알림 없음 (안내 줄을 덮지 않게)");
            Shot("pet_reveal");
            Sleep(1.6f);
            Shot("pet_reveal_rest");    // 빛줄기가 옅어진 뒤 — 카드를 볼 때의 모습
            Do(() => pgVerified = true);
            Do(() => Click(PgRoot + "/MyPet0926/Card0926/Close0926"));
            Sleep(0.4f);
            DfLive(() => !Active(PgRoot) && !PgModal().EditorWorldHidden && PgMainAlpha() == 1f, () => $"‹ — 창 닫힘 · 메인 화면 다시 보임 (메인 투명도 {PgMainAlpha():0.00})");
            DfLive(() => ToastHas("인증 완료! 이제 추가 · 보물찾기 · 메세지를 쓸 수 있어요"), () => "  └ 닫으면 알림 — 「인증 완료! 이제 추가 · 보물찾기 · 메세지를 쓸 수 있어요」");
            DfLive(() =>
            {
                var r = PgModal().EditorReveal;
                var title = PgText("MyPet0926/Card0926/Title0926");
                return r != null && r.EditorPhase == "None" && r.EditorPieces == 0 && r.EditorRays == 0f && r.EditorShade == 0f && title != null && title.enabled
                       && !Active(PgRoot + "/MyPet0926/Card0926/Arrive0926");
            }, () => { var r = PgModal().EditorReveal; return $"  └ 닫으면 다 치움 — 꽃가루 · 빛줄기 · 어둠 · 안내 줄 (단계 {r?.EditorPhase} · 꽃가루 {r?.EditorPieces} · 빛 {r?.EditorRays:0.00} · 어둠 {r?.EditorShade:0.00})"; });

            // 8) 인증 뒤 — 프로필 아이디 오른쪽 노란 인장 · 배지 사라짐 · 도크 프로필 칸은 사진만
            Sleep(0.4f);
            DfLive(() => Active("FullProfilePanel") && !ProfileManager.Instance.petBadge.activeSelf && PgMarkOn(ProfileManager.Instance.petNameMark),
                () => $"인증 뒤 내 프로필 — 배지 사라지고 아이디 옆에 노란 인장 (배지 {ProfileManager.Instance?.petBadge?.activeSelf} · 인장 {PgMarkOn(ProfileManager.Instance?.petNameMark)})");
            DfLive(() => PgSealRight(out _), () => { PgSealRight(out string why); return "  └ 인장이 아이디 글자 바로 오른쪽 · 글줄 가운데 · 「아이디 + 인장」이 창 가운데 (" + why + ")"; });
            Shot("pet_profile_verified");
            DfLive(() => PgDockPhotoOnly(out _), () => { PgDockPhotoOnly(out string why); return "도크 프로필 칸 — 이름표 없이 사진만 크게 (" + why + ")"; });
            // 인장을 누르면(실제 맞히기) 「나의 반려동물」
            DfLive(() => PgHitAt(PgSeal(), out _)?.name == "PetMark0926", () => $"인장 자리를 누르면 인장이 맞는다 (맞은 것 {PgHitAt(PgSeal(), out _)?.name})");
            Do(() => PgTapAt(PgSeal()));
            Wait(() => PgStep() == "MyPet", 3f, "인장 → 나의 반려동물");
            Sleep(0.6f);
            DfLive(() => PgStep() == "MyPet" && PgText("MyPet0926/Card0926/Title0926")?.text == "나의 반려동물"
                         && !Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Sticker0926") && Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Redo0926")
                         && Active(PgRoot + "/" + PgPc.TrimEnd('/')),
                () => $"내 인장 누름 — 「나의 반려동물」 = 성격 카드 · 다시 인증하기 (QR 칸은 꺼짐 · 단계 {PgStep()} · 제목 {PgText("MyPet0926/Card0926/Title0926")?.text})");
            DfLive(() => PgModal().EditorReveal?.EditorPhase == "None" && PgText("MyPet0926/Card0926/Title0926")?.enabled == true && !Active(PgRoot + "/MyPet0926/Card0926/Arrive0926")
                         && PgModal().EditorReveal.EditorRays == 0f,
                () => $"  └ 다시 열면 짜잔 없이 그대로의 카드 (짜잔 {PgModal().EditorReveal?.EditorPhase} · 안내 줄 {Active(PgRoot + "/MyPet0926/Card0926/Arrive0926")})");
            Back();
            Wait(() => !Active(PgRoot), 2f, "뒤로가기로 닫힘");
            Sleep(0.3f);

            // 9) 프로필 편집 — 같은 틀 · 아이디 칸 반 + 「나의 반려동물」
            Do(() => ProfileManager.Instance?.editProfileButton?.onClick.Invoke());
            Wait(() => Active("FullProfilePanel/ProfileEdit0926"), 3f, "프로필 편집 열림");
            Sleep(0.8f);
            DfLive(() => PgSameFrame("FullProfilePanel/ProfileEdit0926/Card0926", "FullProfilePanel/Content", out _),
                () => { PgSameFrame("FullProfilePanel/ProfileEdit0926/Card0926", "FullProfilePanel/Content", out string why); return "프로필 편집 = 프로필 창과 같은 크기 · 같은 자리 (" + why + ")"; });
            DfLive(() => PgIdRowOk(out _), () => { PgIdRowOk(out string why); return "아이디 칸 반 · 오른쪽 「나의 반려동물」 (" + why + ")"; });
            Check(() => Find("FullProfilePanel/ProfileEdit0926/Card0926/Form0926/Viewport/Content/F_username/IdRow0926/Input/PetMark0926") == null,
                "  └ 편집 아이디 칸 — 예전 형광펜 줄 없음");
            Shot("pet_edit");
            Do(() => Click("FullProfilePanel/ProfileEdit0926/Card0926/Form0926/Viewport/Content/F_username/IdRow0926/Pet0926"));
            Wait(() => PgStep() == "MyPet", 3f, "나의 반려동물");
            // 12-12 밤 대표님 「퍼센티지 숫자바가 … 애니메이션으로 · ISTP 도 한장씩 돌아가면서」 — 열자마자는 네 글자 중 뒤쪽이 아직 옆으로 서 있고 막대 · % 는 0
            Sleep(0.25f);
            Check(() =>
            {
                var pc = PgModal().EditorPetCard;
                float a0 = pc != null ? pc.EditorLetterAngle(0) : -1f, a3 = pc != null ? pc.EditorLetterAngle(3) : -1f;
                var f0 = pc?.EditorAxisFill(0);
                var b0 = pc?.EditorBreedFill(0);
                log.Add($"  열고 0.25초: 움직이는 중 {pc?.EditorIntroRunning} · 글자 각도 {a0:0} … {a3:0} · 축 막대 {f0?.anchorMax.x:0.00} · 견종 막대 {b0?.anchorMax.x:0.00} · 축 글 {pc?.EditorAxis(0)}");
                return pc != null && pc.EditorIntroRunning && a3 > 60f && a0 < a3 && f0 != null && f0.anchorMax.x < 0.05f && b0 != null && b0.anchorMax.x < 0.05f
                       && pc.EditorAxis(0).Contains(">0%<");
            }, "열 때 — 네 글자는 왼쪽부터 한 장씩 돌며 나오는 중 · 막대 · % 는 아직 0 (12-12 밤)");
            Shot("pet_card_intro");
            Sleep(0.75f);
            Do(() =>
            {
                var pc = PgModal().EditorPetCard;
                log.Add($"  열고 1초: 글자 각도 {pc?.EditorLetterAngle(0):0} · {pc?.EditorLetterAngle(3):0} · 축 막대 {pc?.EditorAxisFill(0)?.anchorMax.x:0.00} · 축 글 {pc?.EditorAxis(0)}");
            });
            Shot("pet_card_intro2");
            Sleep(1.4f);
            Check(() =>
            {
                var pc = PgModal().EditorPetCard;
                return pc != null && !pc.EditorIntroRunning && Mathf.Abs(pc.EditorLetterAngle(0)) < 0.5f && Mathf.Abs(pc.EditorLetterAngle(3)) < 0.5f
                       && Mathf.Abs(pc.EditorAxisFill(0).anchorMax.x - 0.71f) < 0.001f && pc.EditorAxis(0).Contains(">71%<")
                       && Mathf.Abs(pc.EditorBreedFill(0).anchorMax.x - 0.48f) < 0.01f && PgText(PgBr + "Row00926/Pct0926")?.text == "48%";
            }, "  └ 다 끝나면 — 네 글자 앞면 · 막대 71% · 48% · 글도 그대로");
            Check(() => Find(PgRoot + "/" + PgPc + "Hero0926/Frame0926") == null && Active(PgRoot + "/" + PgPc + "Hero0926/Ring0926"),
                "사진 둘레 꺾쇠 틀 없음 · 금빛 테두리만 (12-12 밤 「인디케이터 들어갈 필요 없어」)");
            float twA = 0f;
            Do(() => twA = Find(PgRoot + "/" + PgPc + "Cover0926/Tw00926")?.GetComponent<Image>()?.color.a ?? -1f);
            Sleep(0.4f);
            Check(() =>
            {
                var tw = Find(PgRoot + "/" + PgPc + "Cover0926")?.GetComponent<R0926Twinkle>();
                float a = Find(PgRoot + "/" + PgPc + "Cover0926/Tw00926")?.GetComponent<Image>()?.color.a ?? -1f;
                log.Add($"  우주 바탕 별 {tw?.EditorStars} · 별똥별 {tw?.EditorHasShooting} · 첫 별 밝기 {twA:0.00} → {a:0.00}");
                return tw != null && tw.EditorStars == 16 && tw.EditorHasShooting && twA >= 0f && Mathf.Abs(a - twA) > 0.01f;
            }, "우주 바탕 — 별 16개가 반짝이고(밝기가 바뀐다) 별똥별 하나 (12-12 밤)");
            DfLive(() => PgStep() == "MyPet" && PgText(PgPc + "Name0926")?.text == "콩이" && (PgText(PgPc + "Facts0926")?.text ?? "") == "강아지 · 3살 · 남아"
                         && (PgText(PgPc + "Episode0926/Text0926")?.text ?? "") == "산책 나가면 꼭 같은 나무에 인사해요",
                () => $"「나의 반려동물」 카드 — 이름 · 강아지 · 3살 · 남아 · 보호자 이야기 (단계 {PgStep()} · {PgText(PgPc + "Facts0926")?.text} · {PgText(PgPc + "Episode0926/Text0926")?.text})");
            DfLive(() => Find(PgRoot + "/" + PgPc + "Hero0926/Photo0926/Pic0926")?.GetComponent<RawImage>()?.texture != null, () => "  └ 카드 사진이 들어왔다");
            // 12-12 저녁 「QR과 인디케이터 사이에 쓸데없이 여백이 많은데 … 내 프로필 QR이 필요할까?」 — QR 칸은 꺼 두고(받으러 가지도 않는다) 판은 QR 에 붙여 둔다
            DfLive(() =>
            {
                const string st = "MyPet0926/Card0926/View0926/Viewport/Content/Sticker0926/Paper0926/";
                var tile = Find(PgRoot + "/" + st + "Tile0926") as RectTransform;
                var qr = Find(PgRoot + "/" + st + "Tile0926/Qr0926") as RectTransform;
                return !Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Sticker0926") && tile != null && qr != null
                       && Mathf.Abs(tile.sizeDelta.x - 476f) < 0.5f && Mathf.Abs(qr.sizeDelta.x - 440f) < 0.5f && qr.GetComponent<RawImage>().texture == null;
            }, () => "  └ 「내 프로필 QR」 칸은 꺼짐 · QR 을 받지 않음 · 판 476 (QR 440 과 사이 18)");
            DfLive(() => PgModal().EditorBreedShown && PgText(PgBr + "Head0926")?.text == "닮은 견종"
                         && PgText(PgBr + "Row00926/Name0926")?.text == "푸들" && PgText(PgBr + "Row00926/Pct0926")?.text == "48%"
                         && PgText(PgBr + "Row10926/Name0926")?.text == "말티즈" && PgText(PgBr + "Row20926/Pct0926")?.text == "12%"
                         && Mathf.Abs((Find(PgRoot + "/" + PgBr + "Row00926/Track0926/Fill0926")?.GetComponent<RectTransform>()?.anchorMax.x ?? 0f) - 0.48f) < 0.01f,
                () => $"「나의 반려동물」 닮은 견종 세 줄 — 이름 · % · 막대 ({PgText(PgBr + "Row00926/Name0926")?.text} {PgText(PgBr + "Row00926/Pct0926")?.text} · "
                      + $"{PgText(PgBr + "Row10926/Name0926")?.text} · {PgText(PgBr + "Row20926/Name0926")?.text} {PgText(PgBr + "Row20926/Pct0926")?.text} · 막대 "
                      + $"{Find(PgRoot + "/" + PgBr + "Row00926/Track0926/Fill0926")?.GetComponent<RectTransform>()?.anchorMax.x:0.00})");
            Do(() =>
            {
                R0926Share.EditorLast = null;
                R0926PetModal.EditorPetShare = () => (200, "{\"ok\":true,\"url\":\"https://woopang.com/pet/PetTok12345?v=abc\",\"text\":\"콩이는 푸들을 48% 닮았어요♥ 🐾\",\"breeds\":[]}");
                Click(PgRoot + "/MyPet0926/Card0926/ShareTop0926");
            });
            Wait(() => R0926Share.EditorLast != null, 3f, "오른쪽 위 공유");
            Sleep(0.2f);
            DfLive(() =>
            {
                var top = Find(PgRoot + "/MyPet0926/Card0926/ShareTop0926") as RectTransform;
                var back = Find(PgRoot + "/MyPet0926/Card0926/Close0926") as RectTransform;
                var ic = Find(PgRoot + "/MyPet0926/Card0926/ShareTop0926/Icon0926")?.GetComponent<Image>();
                return R0926Share.EditorLast == "콩이는 푸들을 48% 닮았어요♥ 🐾\nhttps://woopang.com/pet/PetTok12345?v=abc"
                       && top != null && back != null && Mathf.Abs(ScreenRect(top).center.y - ScreenRect(back).center.y) < 2f && ScreenRect(top).center.x > ScreenRect(back).center.x
                       && ic != null && ic.color.a > 0.99f && TopHit(PgRoot + "/MyPet0926/Card0926/ShareTop0926").Contains("그 칸")
                       && !Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Share0926");
            }, () => $"오른쪽 위 공유 단추(‹ 와 같은 높이) — 서버가 준 글 ⏎ 링크를 공유 창으로 · 끝나면 그림 다시 진하게 · 가운데 예전 단추 없음 ({(R0926Share.EditorLast ?? "-").Replace("\n", " ⏎ ")} · 누름 {TopHit(PgRoot + "/MyPet0926/Card0926/ShareTop0926")})");
            Do(() => R0926PetModal.EditorPetShare = null);
            PgCardFront();
            Shot("pet_mypet");
            Do(() => PgScrollEnd(PgRoot + "/MyPet0926/Card0926/View0926"));
            Sleep(0.3f);
            Shot("pet_mypet_end");
            PgCardLang();
            Back();
            Wait(() => !Active(PgRoot), 2f, "뒤로가기로 닫힘");
            DfLive(() => !Active(PgRoot) && Active("FullProfilePanel/ProfileEdit0926"), () => "뒤로가기 — 나의 반려동물만 닫히고 편집은 그대로");
            Back();
            Wait(() => !Active("FullProfilePanel/ProfileEdit0926"), 2f, "편집 닫힘");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "프로필 닫힘");
            Sleep(0.4f);

            // 10) 인증 뒤 — 하단 탭 덮개는 맞지 않고 추가 창이 열린다
            DfLive(() => PgTopHit("Dock0926/PlusButton") != "PetLock0926", () => $"인증 뒤 — 「추가」 칸에 덮개가 맞지 않는다 (맞은 것 {PgTopHit("Dock0926/PlusButton")})");
            Do(() => PgTap("Dock0926/PlusButton"));
            Wait(() => Active("UploadPage"), 3f, "추가 열림");
            DfLive(() => Active("UploadPage") && !Active(PgRoot), () => $"인증 뒤 「추가」 — 그대로 열린다 (열린 창 {OpenPanels()} · 추가 {Active("UploadPage")})");
            Back();
            Wait(() => !Active("UploadPage"), 2f, "추가 닫힘");
            Sleep(0.4f);

            // 10-1) 다른 사람 프로필 — 인증한 사람이면 아이디 옆 인장 · 누르면 그 사람의 반려동물 카드 (QR 스티커 · 다시 인증하기는 없다)
            Do(() =>
            {
                ProfileManager.EditorProfile = id => id == PgOther ? new ProfileData { id = PgOther, username = PgOtherName, pet_verified = true }
                    : id == PgPlain ? new ProfileData { id = PgPlain, username = "no_pet_yet" }
                    : id == PgUid ? new ProfileData { id = PgUid, username = PgName, pet_verified = true } : null;
                R0926PetModal.EditorCard = id => id == PgOther
                    ? (200, "{\"ok\":true,\"pet\":{\"species\":\"cat\",\"name\":\"보리\",\"age\":5,\"gender\":\"female\",\"episode\":\"창가에서 하루 종일 새를 구경해요\",\"photo\":\"/api/pet/photo?user_id=" + PgOther + "&v=3\"}}")
                    : (404, "{\"ok\":false,\"error\":\"not_found\"}");
                ProfileManager.Instance.ShowProfile(PgOther);
            });
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgOther, 4f, "다른 사람 프로필 열림");
            Sleep(0.8f);
            DfLive(() => PgMarkOn(ProfileManager.Instance.petNameMark) && !ProfileManager.Instance.petBadge.activeSelf,
                () => $"인증한 다른 사람 프로필 — 아이디 옆 인장 · 「반려동물 인증」 배지는 없음 (인장 {PgMarkOn(ProfileManager.Instance?.petNameMark)} · 배지 {ProfileManager.Instance?.petBadge?.activeSelf})");
            DfLive(() => PgSealRight(out _), () => { PgSealRight(out string why); return "  └ 인장이 아이디 글자 바로 오른쪽 · 「아이디 + 인장」이 창 가운데 (" + why + ")"; });
            Shot("pet_other_profile");
            Do(() => PgTapAt(PgSeal()));
            Wait(() => PgStep() == "MyPet", 3f, "인장 → 그 사람의 반려동물 카드");
            Sleep(0.8f);
            DfLive(() => PgStep() == "MyPet" && PgText("MyPet0926/Card0926/Title0926")?.text == PgOtherName + "님의 반려동물"
                         && PgText(PgPc + "Name0926")?.text == "보리"
                         && (PgText(PgPc + "Facts0926")?.text ?? "") == "고양이 · 5살 · 여아"
                         && (PgText(PgPc + "Episode0926/Text0926")?.text ?? "") == "창가에서 하루 종일 새를 구경해요",
                () => $"다른 사람 인장 누름 — 「{PgOtherName}님의 반려동물」 · 보리 · 고양이 · 5살 · 여아 (단계 {PgStep()} · 제목 {PgText("MyPet0926/Card0926/Title0926")?.text} · {PgText(PgPc + "Facts0926")?.text})");
            DfLive(() => PgModal().EditorPetCard != null && !PgModal().EditorPetCard.EditorHas && PgModal().EditorPetCard.EditorTag == "닮은 고양이 카드"
                         && !Active(PgRoot + "/" + PgPc + "Pc0926") && !Active(PgRoot + "/" + PgPc + "Story0926") && !Active(PgRoot + "/" + PgPc + "Care0926")
                         && !Active(PgRoot + "/" + PgPc + "BtiKick0926") && !Active(PgRoot + "/" + PgPc + "Axes0926") && !Active(PgRoot + "/" + PgPc + "Mate0926")
                         && Active(PgRoot + "/" + PgPc + "Name0926") && !PgModal().EditorBreedShown && Active(PgRoot + "/" + PgPc + "Episode0926"),
                () => $"  └ 견종을 아직 모르는 카드 — 「닮은 고양이 카드」 · 사진 · 이름 · 이야기만 (성격 카드 · 견BTI · 닮은 견종 칸은 감춤 · 이름은 크게 · 띠 {PgModal().EditorPetCard?.EditorTag})");
            DfLive(() => !Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Sticker0926") && !Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Redo0926")
                         && !Active(PgRoot + "/MyPet0926/Card0926/ShareTop0926")
                         && Find(PgRoot + "/" + PgPc + "Hero0926/Photo0926/Pic0926")?.GetComponent<RawImage>()?.texture != null,
                () => "  └ 남의 카드 — QR 스티커 · 「다시 인증하기」 · 오른쪽 위 공유 없음 · 사진은 들어옴");
            Shot("pet_other_card");
            Back();
            Wait(() => !Active(PgRoot), 2f, "뒤로가기로 닫힘");
            DfLive(() => !Active(PgRoot) && Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgOther, () => "뒤로가기 — 카드만 닫히고 그 사람 프로필은 그대로");
            // 인증 안 한 사람 — 인장 없음
            Do(() => ProfileManager.Instance.ShowProfile(PgPlain));
            Wait(() => ProfileManager.Instance.EditorShowing?.id == PgPlain, 4f, "인증 안 한 사람 프로필");
            Sleep(0.6f);
            DfLive(() => !PgMarkOn(ProfileManager.Instance.petNameMark) && !ProfileManager.Instance.petBadge.activeSelf,
                () => $"인증 안 한 다른 사람 — 인장 · 배지 없음 (인장 {PgMarkOn(ProfileManager.Instance?.petNameMark)} · 배지 {ProfileManager.Instance?.petBadge?.activeSelf})");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "프로필 닫힘");
            Sleep(0.4f);
            // 10-2) 닮은 견종 카드 링크 화면의 「프로필 보기」(woopang://profile?t=…&pet=1) — 12-12 대표님 「우팡앱 들어오는 식으로 링크발생하고 해당 프로필 연동」:
            //       그 사람 프로필을 열고 그 위에 그 아이 카드. 뒤로가기는 카드만 닫고 프로필
            Do(() =>
            {
                R0926HuntPush.EditorResolve = tok => tok == "PetLinkTok0000ab"
                    ? (200, "{\"ok\":true,\"user_id\":\"" + PgOther + "\",\"username\":\"" + PgOtherName + "\"}")
                    : (404, "{\"ok\":false,\"error\":\"not_found\"}");
                R0926HuntPush.OpenProfileLink("woopang://profile?t=PetLinkTok0000ab&pet=1");
            });
            Wait(() => Active(PgRoot) && PgStep() == "MyPet", 8f, "링크 → 그 사람 프로필 + 반려동물 카드");
            Sleep(0.8f);
            DfLive(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgOther && Active(PgRoot) && PgStep() == "MyPet"
                         && PgText("MyPet0926/Card0926/Title0926")?.text == PgOtherName + "님의 반려동물"
                         && PgText(PgPc + "Name0926")?.text == "보리",
                () => $"닮은 견종 링크(…&pet=1) — 그 사람 프로필 위에 「{PgOtherName}님의 반려동물」 (프로필 {ProfileManager.Instance?.EditorShowing?.id} · 단계 {PgStep()} · 제목 {PgText("MyPet0926/Card0926/Title0926")?.text})");
            Shot("pet_link_card");
            Back();
            Wait(() => !Active(PgRoot), 2f, "카드 닫힘");
            DfLive(() => !Active(PgRoot) && Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgOther,
                () => "  └ 뒤로가기 — 카드만 닫히고 그 사람 프로필");
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "프로필 닫힘");
            Do(() => R0926HuntPush.EditorResolve = null);
            Sleep(0.4f);
            // 내 프로필로 돌아오면 다시 내 인장 (남의 아이디가 남아 남의 카드가 열리지 않는다)
            Do(() => Click("Dock0926/MiniProfile"));
            Wait(() => Active("FullProfilePanel") && ProfileManager.Instance.EditorShowing?.id == PgUid, 4f, "내 프로필 다시");
            Sleep(0.6f);
            Do(() => PgTapAt(PgSeal()));
            Wait(() => PgStep() == "MyPet", 3f, "내 인장 → 나의 반려동물");
            Sleep(0.4f);
            DfLive(() => PgStep() == "MyPet" && PgText("MyPet0926/Card0926/Title0926")?.text == "나의 반려동물" && PgText(PgPc + "Name0926")?.text == "콩이"
                         && Active(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Redo0926") && PgModal().EditorPetCard.EditorHas,
                () => $"남의 카드를 본 뒤 내 인장 — 다시 「나의 반려동물」 · 콩이 · 다시 인증하기 · 성격 카드 (제목 {PgText("MyPet0926/Card0926/Title0926")?.text} · 이름 {PgText(PgPc + "Name0926")?.text})");
            // 12-05 밤 — 카드 왼쪽 위 ‹ · 오른쪽으로 밀어 프로필로 (카드는 닫히고 프로필은 열린 채로 돌아온다)
            PlanPetSwipe();
            Back();
            Wait(() => !Active("FullProfilePanel"), 2f, "프로필 닫힘");
            Sleep(0.4f);

            // 12) 보물 선물하기 (12-12 대표님) — 선물 링크 읽기 · 숨기기 양식의 「선물로 숨기기」 켜기 · 끄기
            Check(() => R0926HuntPush.TryParseLink("woopang://hunt?id=5&c=ab12cd&g=1", out int gi, out string gc, out bool gg) && gi == 5 && gc == "AB12CD" && gg
                        && R0926HuntPush.TryParseLink("https://woopang.com/hunt/5?c=AB12CD", out _, out _, out bool gn) && !gn,
                "선물 링크 읽기 — g=1 이면 선물(받는 사람은 반려동물 인증 없이) · 없으면 보통 링크");
            Do(() => R0926HuntDock.Instance?.Open());
            Wait(() => PgHunt() != null, 4f, "보물찾기 카드 열림");
            Sleep(0.8f);
            Do(() =>
            {
                var c = PgHunt();
                pgGiftBefore = c != null ? System.Array.ConvertAll(PgGiftKeys, k => c.EditorPicked(k)) : null;
                pgGiftCode = c != null && c.EditorWithCode;
                c?.EditorToggleGift();
                c?.EditorOpenForm();
            });
            Sleep(0.8f);
            Shot("hunt_gift_on");
            DfLive(() =>
            {
                var c = PgHunt();
                return c != null && c.EditorGift && c.EditorPicked("shape") == "gift" && c.EditorPicked("mode") == "touch" && c.EditorPicked("winners") == "1"
                       && c.EditorPicked("players") == "10" && c.EditorPicked("visible") == "30" && c.EditorPicked("audience") == "code"
                       && c.EditorPicked("start") == "0" && c.EditorPicked("duration") == "1440" && c.EditorWithCode
                       && TextOf(HfForm + "Gift0926/Label") == "선물로 숨기기 · 켜짐" && TextOf(HfForm + "GiftNote0926").StartsWith("받는 사람 1명");
            }, () =>
            {
                var c = PgHunt();
                return c == null ? "「선물로 숨기기」 — 카드 없음"
                    : $"「선물로 숨기기」 켬 — 선물상자 · 먼저 터치 · 1명 · 참가 10명 · 30m · 참가 코드 · 바로 · 하루 ({string.Join(" · ", System.Array.ConvertAll(PgGiftKeys, k => c.EditorPicked(k)))} · 코드 {c.EditorWithCode} · {TextOf(HfForm + "Gift0926/Label")})";
            });
            Do(() => PgHunt()?.EditorToggleGift());
            Sleep(0.2f);
            DfLive(() =>
            {
                var c = PgHunt();
                return c != null && !c.EditorGift && pgGiftBefore != null && System.Linq.Enumerable.SequenceEqual(System.Array.ConvertAll(PgGiftKeys, k => c.EditorPicked(k)), pgGiftBefore)
                       && c.EditorWithCode == pgGiftCode && TextOf(HfForm + "Gift0926/Label") == "선물로 숨기기";
            }, () =>
            {
                var c = PgHunt();
                return c == null ? "「선물로 숨기기」 끔 — 카드 없음"
                    : $"「선물로 숨기기」 끔 — 켜기 전 칩으로 ({string.Join(" · ", System.Array.ConvertAll(PgGiftKeys, k => c.EditorPicked(k)))} ← {(pgGiftBefore == null ? "-" : string.Join(" · ", pgGiftBefore))})";
            });
            CloseUpload();
            Sleep(0.4f);

            // 11) 로그아웃 — 다시 막히고 「로그인하고 인증하기」
            Do(() => { SfLogin(false); pgLogin = false; });
            Sleep(0.3f);
            DfLive(() => !R0926PetGate.LoggedIn && !R0926PetGate.Allowed, () => $"로그아웃 — 다시 막힘 (로그인 {R0926PetGate.LoggedIn} · 허용 {R0926PetGate.Allowed})");
            Do(() => PgTap("Dock0926/Hunt_Button0926"));
            Wait(() => PgStep() == "Intro", 3f, "로그아웃 막힘 창");
            Sleep(0.3f);
            Check(() => PgText("Intro0926/Card0926/Go0926/Label0926")?.text == "로그인하고 인증하기", "  └ 버튼 「로그인하고 인증하기」");
            Shot("pet_logout");
            Back();
            Sleep(0.4f);

            // 끝 — 가짜를 떼고 원래대로
            Do(() =>
            {
                PgModal()?.Close();
                R0926PetGate.EditorOn = false;
                R0926PetGate.EditorStatus = null;
                R0926PetModal.EditorFrame = null; R0926PetModal.EditorScan = null; R0926PetModal.EditorVerify = null;
                R0926PetReveal.EditorHoldOpen = -1f; R0926PetReveal.EditorHoldRise = -1f;
                R0926PetModal.EditorShare = null; R0926PetModal.EditorQr = null; R0926PetModal.EditorPhoto = null; R0926PetModal.EditorCard = null;
                R0926HuntPush.EditorResolve = null;
                ProfileManager.EditorMine = null;
                ProfileManager.EditorProfile = null;
                ProfileManager.EditorMineDelay = 0f;
                if (pgLogin) { SfLogin(false); pgLogin = false; }
                PlayerPrefs.DeleteKey("r0926_pet_" + PgUid);
                PlayerPrefs.DeleteKey("r0926_pet_" + PgUid + "_j");
                log.Add("  끝: 열린 창 " + OpenPanels());
            });
        }

        // ── 도움 ──

        private static InputField PgInput(string path) => Find(PgRoot + "/" + path)?.GetComponent<InputField>();

        private static float PgMainAlpha()
        {
            var g = CanvasRoot()?.GetComponent<CanvasGroup>();
            return g != null ? g.alpha : -1f;
        }

        private static bool PgMarkOn(R0926PetMark m)
        {
            if (m == null || !m.isActiveAndEnabled) return false;
            var img = m.GetComponent<Image>();
            return img != null && img.enabled && ((RectTransform)m.transform).rect.width > 4f;
        }

        // 그 자리를 손가락으로 누르면 맨 위에 맞는 것
        private static string PgTopHit(string path)
        {
            var go = PgHit(path, out _);
            return go != null ? go.name : "-";
        }

        private static GameObject PgHit(string path, out Vector2 at) => PgHitAt(Find(path) as RectTransform, out at);

        private static RectTransform PgSeal()
        {
            var m = ProfileManager.Instance != null ? ProfileManager.Instance.petNameMark : null;
            return m != null ? (RectTransform)m.transform : null;
        }

        private static void PgTapAt(RectTransform rt)
        {
            var go = PgHitAt(rt, out var at);
            if (go == null) { log.Add("  누를 것 없음 " + (rt != null ? rt.name : "-")); return; }
            var h = ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);
            if (h == null) { log.Add("  누름 받는 것 없음 " + go.name); return; }
            ExecuteEvents.Execute(h, new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }

        private static string pgHitWhy = "";
        private static GameObject PgHitAt(RectTransform rt, out Vector2 at)
        {
            at = Vector2.zero;
            var es = EventSystem.current;
            pgHitWhy = es == null ? "EventSystem.current 없음" : rt == null ? "대상 없음" : "";
            if (rt == null || es == null) return null;
            var c = new Vector3[4];
            rt.GetWorldCorners(c);
            at = (c[0] + c[2]) / 2f;
            var hits = new List<RaycastResult>();
            es.RaycastAll(new PointerEventData(es) { position = at }, hits);
            pgHitWhy = $"맞은 수 {hits.Count} · 자리 {at.x:0},{at.y:0} · 화면 {Screen.width}×{Screen.height} · ES {es.name}";
            return hits.Count > 0 ? hits[0].gameObject : null;
        }

        private static void PgTap(string path)
        {
            var go = PgHit(path, out var at);
            if (go == null) { log.Add("  누를 것 없음 " + path); return; }
            var h = ExecuteEvents.GetEventHandler<IPointerClickHandler>(go);
            if (h == null) { log.Add("  누름 받는 것 없음 " + go.name); return; }
            ExecuteEvents.Execute(h, new PointerEventData(EventSystem.current) { position = at, button = PointerEventData.InputButton.Left }, ExecuteEvents.pointerClickHandler);
        }

        private static bool PgBadgeOk(out string why)
        {
            why = "-";
            var pm = ProfileManager.Instance;
            if (pm == null || pm.petBadge == null || pm.usernameText == null) return false;
            if (!pm.petBadge.activeInHierarchy) { why = "배지 꺼짐"; return false; }
            var a = PsRect(pm.usernameText.rectTransform);
            var b = PsRect((RectTransform)pm.petBadge.transform);
            bool right = b.xMin > a.xMax - 1f, sameY = Mathf.Abs(a.center.y - b.center.y) < 2f, half = Mathf.Abs(a.width - b.width) < 2f;
            why = $"아이디 {a.width:0} · 배지 {b.width:0} · 배지가 오른쪽 {right} · 같은 높이 {sameY}";
            return right && sameY && half;
        }

        // 인장 — 아이디 글자 바로 오른쪽 · 글줄 가운데 · 네모 · 글자 크기쯤 · 「아이디 + 인장」 묶음이 창 가운데
        private static bool PgSealRight(out string why)
        {
            why = "-";
            var seal = PgSeal();
            var t = ProfileManager.Instance?.usernameText;
            var card = Find("FullProfilePanel/Content") as RectTransform;
            if (seal == null || t == null || card == null) return false;
            const float k = 1f;   // PsRect 는 캔버스 단위 (화면 배율을 이미 나눴다)
            var a = PsRect(t.rectTransform);
            var s = PsRect(seal);
            var c = PsRect(card);
            float textW = Mathf.Min(t.preferredWidth, t.rectTransform.rect.width) * k;
            float textRight = a.center.x + textW / 2f, textLeft = a.center.x - textW / 2f;
            float gap = s.xMin - textRight;
            float fs = t.cachedTextGenerator.fontSizeUsedForBestFit > 0 && t.resizeTextForBestFit ? t.cachedTextGenerator.fontSizeUsedForBestFit / t.pixelsPerUnit : t.fontSize;
            bool right = gap > -2f * k && gap < fs * 0.5f * k;
            bool mid = Mathf.Abs(s.center.y - a.center.y) < fs * 0.3f * k;
            bool square = Mathf.Abs(s.width - s.height) < 1.5f && s.width > fs * 0.6f * k && s.width < fs * 1.4f * k;
            float groupMid = (textLeft + s.xMax) / 2f;
            bool centered = Mathf.Abs(groupMid - c.center.x) < 8f * k;
            why = $"글자 끝~인장 {gap / k:0} · 높이 차 {(s.center.y - a.center.y) / k:0} · 인장 {s.width / k:0}×{s.height / k:0} (글자 {fs:0}) · 묶음 가운데 − 창 가운데 {(groupMid - c.center.x) / k:0}";
            return right && mid && square && centered;
        }

        // 도크 프로필 칸 — 이름표가 안 보이고 사진이 예전(100)보다 크다 · 예전 형광펜 줄도 없다
        private static bool PgDockPhotoOnly(out string why)
        {
            why = "-";
            var mini = Find("Dock0926/MiniProfile");
            if (mini == null) return false;
            var label = mini.Find("Label0926");
            var mask = mini.Find("AvatarMask") as RectTransform;
            if (mask == null) { why = "사진 칸 없음"; return false; }
            bool noLabel = label == null || !label.gameObject.activeInHierarchy;
            bool noOld = mini.Find("PetMark0926") == null;
            float side = mask.rect.width;
            float off = Mathf.Abs(mask.anchoredPosition.y);
            why = $"이름표 {(noLabel ? "안 보임" : "보임")} · 사진 {side:0} · 가운데에서 {off:0} · 예전 줄 {(noOld ? "없음" : "있음")}";
            return noLabel && noOld && side >= 130f && off < 2f && mask.rect.height == side;
        }

        private static bool PgSameFrame(string a, string b, out string why)
        {
            why = "-";
            var ra = Find(a) as RectTransform;
            var rb = Find(b) as RectTransform;
            if (ra == null || rb == null) { why = "없음"; return false; }
            var x = PsRect(ra); var y = PsRect(rb);
            float d = Mathf.Max(Mathf.Abs(x.xMin - y.xMin), Mathf.Abs(x.xMax - y.xMax), Mathf.Abs(x.yMin - y.yMin), Mathf.Abs(x.yMax - y.yMax));
            why = $"{x.width:0}×{x.height:0} / {y.width:0}×{y.height:0} · 가장자리 차이 {d:0.0}";
            return d < 2f;
        }

        // 12-13 소개 쓰기 — 이름 칸 오른쪽에 나이 칸 · 「살」 (같은 높이 · 안 겹침 · 보이는 창 안 · 예전 아랫줄 칸 없음)
        private static bool PgNameAgeRow(out string why)
        {
            const string c = PgRoot + "/Form0926/Card0926/View0926/Viewport/Content/";
            var n = Find(c + "NameAge0926/F_name/Input") as RectTransform;
            var a = Find(c + "NameAge0926/F_age/AgeRow0926/Input") as RectTransform;
            var u = Find(c + "NameAge0926/F_age/AgeRow0926/Unit0926") as RectTransform;
            var vp = Find(PgRoot + "/Form0926/Card0926/View0926/Viewport") as RectTransform;
            if (n == null || a == null || u == null || vp == null) { why = "칸 없음"; return false; }
            var rn = PsRect(n); var ra = PsRect(a); var ru = PsRect(u); var rv = PsRect(vp);
            bool oldGone = Find(c + "F_name") == null && Find(c + "F_age") == null;
            why = $"이름 {rn.xMin:0}~{rn.xMax:0} · 나이 {ra.xMin:0}~{ra.xMax:0} · 살 {ru.xMin:0}~{ru.xMax:0} · 높이 {rn.center.y:0}/{ra.center.y:0} · 창 {rv.xMin:0}~{rv.xMax:0} · 예전 칸 {(oldGone ? "없음" : "남음")}";
            return oldGone && Mathf.Abs(rn.center.y - ra.center.y) < 1f && Mathf.Abs(rn.height - ra.height) < 1f
                   && rn.xMax <= ra.xMin - 10f && ra.xMax <= ru.xMin + 1f && ru.xMax <= rv.xMax + 1f && rn.xMin >= rv.xMin - 1f
                   && rn.width > ra.width * 2f && ra.width >= 200f;
        }

        private static bool PgIdRowOk(out string why)
        {
            why = "-";
            var row = Find("FullProfilePanel/ProfileEdit0926/Card0926/Form0926/Viewport/Content/F_username/IdRow0926");
            var input = row != null ? row.Find("Input") as RectTransform : null;
            var pet = row != null ? row.Find("Pet0926") as RectTransform : null;
            if (input == null || pet == null) { why = "줄 없음"; return false; }
            var a = PsRect(input); var b = PsRect(pet); var r = PsRect((RectTransform)row);
            string label = pet.Find("Label0926")?.GetComponent<Text>()?.text;
            bool half = Mathf.Abs(a.width - b.width) < 2f && a.width < r.width * 0.55f;
            why = $"아이디 칸 {a.width:0} · 옆 칸 {b.width:0} · 줄 {r.width:0} · 글 「{label}」";
            return half && b.xMin > a.xMax && label == "나의 반려동물";
        }

        // 스캐너 — 네 장이 네모 둘레를 빈틈없이
        private static bool PgScanFrameOk(out string why)
        {
            why = "-";
            var w = Find(PgRoot + "/Scan0926/Window0926") as RectTransform;
            if (w == null) return false;
            var r = PsRect(w);
            var names = new[] { "ShadeT0926", "ShadeB0926", "ShadeL0926", "ShadeR0926" };
            var sh = new Rect[4];
            for (int i = 0; i < 4; i++)
            {
                var t = Find(PgRoot + "/Scan0926/" + names[i]) as RectTransform;
                if (t == null) { why = names[i] + " 없음"; return false; }
                sh[i] = PsRect(t);
            }
            bool ok = Mathf.Abs(sh[0].yMin - r.yMax) < 1.5f && Mathf.Abs(sh[1].yMax - r.yMin) < 1.5f
                      && Mathf.Abs(sh[2].xMax - r.xMin) < 1.5f && Mathf.Abs(sh[3].xMin - r.xMax) < 1.5f
                      && Mathf.Abs(sh[2].yMin - r.yMin) < 1.5f && Mathf.Abs(sh[2].yMax - r.yMax) < 1.5f;
            // 12-07 — 모서리 넷(꺼 둠) 대신 꺾쇠 틀 한 장: 네모를 사방 40 씩 둘러싼다 (숨 쉬는 크기는 빼고 잰다)
            var f = Find(PgRoot + "/Scan0926/Window0926/Deco0926/Frame0926") as RectTransform;
            bool frameOk = f != null && f.gameObject.activeInHierarchy && f.GetComponent<Image>()?.sprite?.name == "r0926_scan_frame"
                           && Mathf.Abs(f.rect.width - (w.rect.width + 80f)) < 1f && Mathf.Abs(f.rect.height - (w.rect.height + 80f)) < 1f;
            int oldCorners = 0;
            foreach (var n in new[] { "CornerTL0926", "CornerTR0926", "CornerBR0926", "CornerBL0926" })
                if (Active(PgRoot + "/Scan0926/Window0926/Deco0926/" + n)) oldCorners++;
            why = $"네모 {r.width:0}×{r.height:0} · 꺾쇠 틀 {(frameOk ? "있음" : "없음")} · 예전 모서리 켜짐 {oldCorners}";
            return ok && frameOk && oldCorners == 0 && Mathf.Abs(r.width - r.height) < 1f;
        }

        // 12-12 저녁 대표님 「QR 안보여주고 바로 성격분석해서 카드 보여주는 게 앞면에 바로 (뒷면필요x) · 입력한 정보값을 반영해서 … 적절히 대화를」 —
        // 「나의 반려동물」을 열면 바로 성격 카드 한 장: 띠 · 사진 · 이름 · 카드 이름 · #태그 · 「콩이의 한마디」 · 닮은 견종 · 성격(+ 나이 · 에피소드 글) · 키우기 · 이렇게 키워 주세요(나이 줄) · 보호자 이야기
        private static void PgCardFront()
        {
            const string card = PgRoot + "/MyPet0926/Card0926";
            DfLive(() =>
            {
                var pc = PgModal().EditorPetCard;
                var photo = Find(PgRoot + "/" + PgPc + "Hero0926/Photo0926/Pic0926")?.GetComponent<RawImage>();
                return pc != null && pc.EditorHas && pc.EditorMixShown
                       && Find(card + "/BackView0926") == null && Find(PgRoot + "/" + PgBr + "Flip0926") == null
                       && Find(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/PhotoWrap0926") == null && Find(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content/Breeds0926") == null
                       && PgText("MyPet0926/Card0926/Title0926")?.text == "나의 반려동물"
                       && pc.EditorTag == "견BTI 카드" && pc.EditorNickname == "「눈치 빠른 애교 요정」"
                       && pc.EditorTags.StartsWith("#산책러버   #팔팔청춘") && pc.EditorTagWords == 5
                       && pc.EditorHasBti && pc.EditorBtiShown && !Active(PgRoot + "/" + PgPc + "Name0926")
                       && pc.EditorKick == "콩이의 견BTI는" && pc.EditorCode == "ENTP" && pc.EditorBtiName.StartsWith("장난 천재 개그견") && pc.EditorBtiLine.StartsWith("새 장난감은 5분 만에")
                       && pc.EditorAxis(0).StartsWith("E 인싸파 ") && pc.EditorAxis(0).Contains("71%") && pc.EditorAxis(0).EndsWith("|집콕파 I")
                       && pc.EditorAxis(3).StartsWith("J 루틴파|") && pc.EditorAxis(3).Contains("92%") && pc.EditorAxis(3).EndsWith("즉흥파 P")
                       && pc.EditorAxisFill(0) != null && Mathf.Abs(pc.EditorAxisFill(0).anchorMax.x - 0.71f) < 0.001f && pc.EditorAxisFill(0).anchorMin.x == 0f
                       && pc.EditorAxisFill(3) != null && Mathf.Abs(pc.EditorAxisFill(3).anchorMin.x - 0.08f) < 0.001f && pc.EditorAxisFill(3).anchorMax.x == 1f
                       && pc.EditorMate.Contains("INTJ") && pc.EditorMate.Contains("밀당 고수 전략견") && pc.EditorMate.EndsWith("친구네 아이가 INTJ라면 찰떡궁합!")
                       && pc.EditorFoot.StartsWith("견BTI는 닮은 견종")
                       && pc.EditorVoiceHead == "콩이의 한마디" && pc.EditorVoice == "\u201C산책 가자는 말, 오늘은 언제 해 줄 거야?\u201D\n\u201C오늘도 같이 신나게 보내자!\u201D"
                       && pc.EditorTraits == "활발  ·  영리  ·  애교  ·  사람 좋아함"
                       && pc.EditorStory.StartsWith("푸들의 영리함에 말티즈의 애교가 더해졌어요.") && pc.EditorLife == ("콩이는 지금 3살, 성격이 자리 잡고 가족과 손발이 척척 맞는 시기예요. 콩이의 하루 중 가장 신나는 시간은 단연 산책이에요.") && !pc.EditorStory.Contains("콩이는 지금")
                       && PgText(PgPc + "Meters0926/Meter00926/Label0926")?.text == "활동량" && PgText(PgPc + "Meters0926/Meter00926/Word0926")?.text == "활발"
                       && PgText(PgPc + "Meters0926/Meter10926/Word0926")?.text == "거의 없음" && PgText(PgPc + "Meters0926/Meter20926/Label0926")?.text == "훈련 쉬움"
                       && PgSegs(0) == 4 && PgSegs(1) == 1 && PgSegs(2) == 4
                       && pc.EditorCareCount == 5 && pc.EditorCare(0).StartsWith("산책|하루 산책 1~2시간")
                       && pc.EditorCare(3).StartsWith("나이|3살 · 한창때 — ") && pc.EditorCareIcon(3) != null && pc.EditorCareIcon(3).name == "r0926_f_party"
                       && pc.EditorCare(4).StartsWith("건강|푸들 · 말티즈 모두 무릎(슬개골)")
                       && photo != null && photo.texture != null;
            }, () =>
            {
                var pc = PgModal().EditorPetCard;
                return $"성격 카드 한 장 — 띠 「견BTI 카드」 · 콩이의 견BTI는 ENTP · 네 축 · 찰떡 친구 INTJ · 「눈치 빠른 애교 요정」 · #태그(한 줄) · 「콩이의 한마디」 두 줄 · 성격 낱말 · 섞은 글 + 나이 · 에피소드 글 · 칸 4·1·4 · 키우기 다섯(나이 줄) · 사진 "
                       + $"({pc?.EditorTag} · {pc?.EditorKick} {pc?.EditorCode} {pc?.EditorBtiName} · {pc?.EditorAxis(0)} · {pc?.EditorMate} · {pc?.EditorNickname} · {pc?.EditorTags} · {pc?.EditorVoiceHead} · {pc?.EditorVoice?.Replace("\n", " ⏎ ")} · {pc?.EditorTraits} · 칸 {PgSegs(0)}·{PgSegs(1)}·{PgSegs(2)} · 줄 {pc?.EditorCareCount} · {pc?.EditorCare(3)})";
            });
            DfLive(() =>
            {
                var cardRt = Find(PgRoot + "/" + PgPc.TrimEnd('/')) as RectTransform;
                float right = ScreenRect(cardRt).xMax, left = ScreenRect(cardRt).xMin;
                foreach (var t in cardRt.GetComponentsInChildren<Text>())
                {
                    var r = ScreenRect(t.rectTransform);
                    if (r.xMax > right + 1f || r.xMin < left - 1f) return false;
                    if (t.horizontalOverflow == HorizontalWrapMode.Overflow && t.preferredWidth > t.rectTransform.rect.width + 2f) return false;
                }
                var nick = PgText(PgPc + "Pc0926/Nick0926");
                var pcv = PgModal().EditorPetCard;
                var chips = Find(PgRoot + "/" + PgPc + "Pc0926/TagChips0926") as RectTransform;
                int chipsOn = 0; float lastRight = 0f;
                if (chips != null) for (int i = 0; i < chips.childCount; i++) { var c = chips.GetChild(i) as RectTransform; if (c.gameObject.activeSelf) { chipsOn++; lastRight = Mathf.Max(lastRight, ScreenRect(c).xMax); } }
                var vt = pcv != null ? pcv.EditorVoiceText : null;
                string[] order = { "Cover0926", "Top0926", "Hero0926", "Name0926", "BtiKick0926", "BtiCode0926", "BtiName0926", "BtiLine0926", "Facts0926", "Axes0926", "Breeds0926", "Pc0926", "Mate0926", "Story0926", "Meters0926", "Care0926", "Episode0926", "Foot0926" };
                bool ordered = true;
                for (int i = 1; i < order.Length; i++) { var a = cardRt.Find(order[i - 1]); var b = cardRt.Find(order[i]); if (a == null || b == null || a.GetSiblingIndex() >= b.GetSiblingIndex()) ordered = false; }
                var cover = Find(PgRoot + "/" + PgPc + "Cover0926") as RectTransform;
                var content = Find(PgRoot + "/MyPet0926/Card0926/View0926/Viewport/Content");
                return nick != null && nick.cachedTextGenerator.lineCount == 1 && ordered
                       && chips != null && chipsOn >= 2 && chipsOn <= 5 && lastRight <= ScreenRect(chips).xMax + 1f
                       && vt != null && vt.cachedTextGenerator.lineCount == 2 && vt.fontSize >= 32
                       && cover != null && Mathf.Abs(cover.rect.height / cover.rect.width - 1000f / 960f) < 0.01f
                       && cardRt.GetComponent<Mask>() != null && cardRt.GetComponent<R0926KeepSolid>() != null && cardRt.GetSiblingIndex() == 0
                       && content != null && content.GetChild(content.childCount - 1).name == "Redo0926";
            }, () => $"  └ 카드 글이 모두 카드 안 · 웹과 같은 차례 · 카드 이름 한 줄 · #태그 알약 한 줄({PgModal().EditorPetCard?.EditorTags}) · 한마디 두 줄(글자 {PgModal().EditorPetCard?.EditorVoiceText?.fontSize}) · 우주 바탕 비율 그대로 · 둥근 카드 안으로 잘림 · 물방울 모드에서도 제 색 · 맨 위 카드 · 맨 아래 「다시 인증하기」");
            Shot("pet_card");
            Do(() => PgScrollMid(PgRoot + "/MyPet0926/Card0926/View0926"));
            Sleep(0.3f);
            Shot("pet_card_mid");
        }

        // 12-12 밤 대표님 「영어 일본어 중국어 스페인어로 번역하자」 — 앱 언어를 영어로 두고 서버가 영어로 준 카드(진짜 서버 글 PgEnMix)를 채우면
        // 띠 · 「Coco says」 · 닮은 견종 머리 글 · 견종 이름(t) · 키우기 낱말 · 머리 글(R0926LocalizedText) · 맺음말이 모두 영어. 끝나면 한국어 · 콩이로 되돌린다
        private static object pgKoPet;   // SimpleJSON 이 두 어셈블리에 있어 에디터 쪽에선 이름으로 못 쓴다 — 반사로 넘긴다
        private static void PgMarkPet(object pet) => typeof(R0926PetGate).GetMethod("MarkVerified").Invoke(null, new[] { pet });
        private static object PgParse(string json) => typeof(R0926PetGate).Assembly.GetType("SimpleJSON.JSON").GetMethod("Parse", new[] { typeof(string) }).Invoke(null, new object[] { json });
        private static void PgCardLang()
        {
            Do(() =>
            {
                pgKoPet = R0926PetGate.Pet;
                AppLanguage.EditorOverride = "en";
                PgMarkPet(PgParse("{\"species\":\"dog\",\"name\":\"Coco\",\"age\":3,\"gender\":\"male\",\"episode\":\"Loves walks and always says hi to the same tree\",\"photo\":\"/api/pet/photo?v=1\","
                    + "\"breeds\":[{\"n\":\"푸들\",\"p\":48,\"t\":\"Poodle\"},{\"n\":\"말티즈\",\"p\":31,\"t\":\"Maltese\"},{\"n\":\"포메라니안\",\"p\":12,\"t\":\"Pomeranian\"}]" + PgEnMix + "}"));
                PgRefill();
            });
            Sleep(0.3f);
            DfLive(() =>
            {
                var pc = PgModal().EditorPetCard;
                return pc != null && pc.EditorHas && pc.EditorTag == "DogBTI card" && pc.EditorVoiceHead == "Coco says"
                       && pc.EditorKick == "Coco's DogBTI is" && pc.EditorBtiName.StartsWith("Class Clown Genius") && pc.EditorAxis(0).StartsWith("E Party animal ")
                       && pc.EditorMate.EndsWith("If a friend's pet is INTJ, it's a perfect match!") && PgText(PgPc + "Pc0926/Head0926")?.text == "WOOPANG personality card"
                       && PgText(PgPc + "Mate0926/Head0926")?.text == "Best match" && pc.EditorNickname == "\u201CBrainy Charm Fairy\u201D"
                       && PgText(PgBr + "Head0926")?.text == "Breed look-alikes" && PgText(PgBr + "Row00926/Name0926")?.text == "Poodle"
                       && PgText(PgPc + "Story0926/Head0926")?.text == "Personality" && PgText(PgPc + "Care0926/Head0926")?.text == "Care tips"
                       && PgText(PgPc + "Meters0926/Meter00926/Label0926")?.text == "Energy" && PgText(PgPc + "Meters0926/Meter20926/Label0926")?.text == "Trainability"
                       && pc.EditorFoot.StartsWith("DogBTI is a just-for-fun type based on look-alike breeds") && PgText("MyPet0926/Card0926/View0926/Viewport/Content/Redo0926/Label0926")?.text == "Verify again" && pc.EditorCareCount == 5 && pc.EditorCare(0).StartsWith("Walks|")
                       && pc.EditorCareIcon(3) != null && pc.EditorCareIcon(3).name == "r0926_f_party"
                       && !System.Text.RegularExpressions.Regex.IsMatch(pc.EditorNickname + pc.EditorTags + pc.EditorVoice + pc.EditorStory + pc.EditorLife + pc.EditorTraits + pc.EditorKick + pc.EditorBtiName + pc.EditorBtiLine + pc.EditorAxis(0) + pc.EditorAxis(1) + pc.EditorAxis(2) + pc.EditorAxis(3) + pc.EditorMate + pc.EditorFoot, "[가-힣]");
            }, () =>
            {
                var pc = PgModal().EditorPetCard;
                return $"영어 카드 — 띠 「DogBTI card」 · 「Coco's DogBTI is」 {pc?.EditorBtiName} · 네 축 {pc?.EditorAxis(0)} · 찰떡 친구 · 「Coco says」 · 견종 Poodle · 머리 글 · 키우기 · 맺음말 · 한글 없음 ({pc?.EditorTag} · {pc?.EditorVoiceHead} · {PgText(PgBr + "Row00926/Name0926")?.text} · {PgText(PgPc + "Story0926/Head0926")?.text} · {pc?.EditorMeter(0)} · {pc?.EditorFoot} · {pc?.EditorNickname})";
            });
            Do(() => PgScrollMid(PgRoot + "/MyPet0926/Card0926/View0926"));
            Sleep(0.3f);
            Shot("pet_card_en");
            Do(() => PgScrollEnd(PgRoot + "/MyPet0926/Card0926/View0926"));
            Sleep(0.3f);
            Shot("pet_card_en_end");
            Do(() =>
            {
                AppLanguage.EditorOverride = null;
                PgMarkPet(pgKoPet);
                PgRefill();
                PgScrollMid(PgRoot + "/MyPet0926/Card0926/View0926");
            });
            Sleep(0.3f);
            DfLive(() => PgModal().EditorPetCard.EditorTag == "견BTI 카드" && PgModal().EditorPetCard.EditorKick == "콩이의 견BTI는" && PgModal().EditorPetCard.EditorVoiceHead == "콩이의 한마디" && PgText(PgPc + "Story0926/Head0926")?.text == "성격",
                () => "  └ 한국어로 되돌림 — 「견BTI 카드」 · 「콩이의 견BTI는」 · 「콩이의 한마디」 · 「성격」");
        }

        // 나의 반려동물을 다시 채운다 (언어를 바꾼 뒤) — 머리 글(R0926LocalizedText)도 그 언어로
        private static void PgRefill()
        {
            var m = PgModal();
            typeof(R0926PetModal).GetMethod("FillMyPet", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.Invoke(m, null);
            foreach (var l in m.GetComponentsInChildren<R0926LocalizedText>(true)) l.Set(l.ko, l.en, l.ja, l.zh, l.es);
        }

        // 카드 키우기 줄 m 의 켜진 칸 수
        private static int PgSegs(int m)
        {
            int n = 0;
            for (int s = 0; s < 5; s++)
            {
                var img = Find(PgRoot + "/" + PgPc + "Meters0926/Meter" + m + "0926/Segs0926/Seg" + s + "0926")?.GetComponent<Image>();
                if (img != null && img.color.a > 0.5f) n++;
            }
            return n;
        }

        private static void PgScrollEnd(string path)
        {
            var sr = Find(path)?.GetComponent<ScrollRect>();
            if (sr != null) sr.verticalNormalizedPosition = 0f;
        }

        private static void PgScrollMid(string path)
        {
            var sr = Find(path)?.GetComponent<ScrollRect>();
            if (sr != null) sr.verticalNormalizedPosition = 0.5f;
        }

        // 진짜 QR 그림 — 서버 /u/<토큰>/qr.png 와 같은 모양 (qrcode · 오류 복원 H · box 16 · border 2 · 「https://woopang.com/u/AbCdEfGh12」 · 회색조 PNG).
        // 12-12 흰 QR + 가운데 사진으로 바꾸며 — 찍힌 화면을 다시 읽어 볼 수 있게 가짜 격자 대신 진짜 QR
        private const string PgQrB64 = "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";
        private static byte[] PgQrPng() => System.Convert.FromBase64String(PgQrB64);
    }
}
