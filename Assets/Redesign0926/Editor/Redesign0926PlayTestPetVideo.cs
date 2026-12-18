using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-13 바이럴 영상 (petvideo) — 대표님 「반려동물 인증 화면을 녹화해서 이름 '우팡' '6살' 성향 나오는 거 … 인스타그램」.
    /// 인증 시험(petgate)과 같은 틀에서 가짜 서버만 실제 서버가 우팡 사진으로 낸 값(견종 · 견BTI · 성격 카드)으로 바꿔 돌리고,
    /// 게임 시간을 30프레임으로 고정(Time.captureFramerate)해 매 프레임 그림을 저장한다 — ffmpeg 가 이어 붙인다. 운영 서버에 쓰지 않는다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static bool pvRec;
        private static string pvDir;
        private static int pvLast = -1;

        private static void PvTick()
        {
            if (!pvRec || !EditorApplication.isPlaying) return;
            if (Time.frameCount == pvLast) return;
            pvLast = Time.frameCount;
            ScreenCapture.CaptureScreenshot(Path.Combine(pvDir, "f_" + Time.frameCount.ToString("D6") + ".png"));
        }

        private static void PvFrames(int n)
        {
            int target = -1;
            steps.Enqueue(() =>
            {
                if (target < 0) target = Time.frameCount + n;
                if (Time.frameCount < target) return false;
                target = -1;
                return true;
            });
        }

        private static void PvType(string path, string text, int every)
        {
            for (int i = 1; i <= text.Length; i++)
            {
                int k = i;
                Do(() => PgInput(path).text = text.Substring(0, k));
                PvFrames(every);
            }
        }

        private static void PvScroll(string viewPath, float to, int frames)
        {
            float from = 1f; int start = -1;
            steps.Enqueue(() =>
            {
                var sr = Find(viewPath)?.GetComponent<ScrollRect>();
                if (sr == null) return true;
                if (start < 0) { start = Time.frameCount; from = sr.verticalNormalizedPosition; }
                float k = Mathf.Clamp01((Time.frameCount - start) / (float)frames);
                sr.verticalNormalizedPosition = Mathf.Lerp(from, to, k * k * (3f - 2f * k));
                if (k < 1f) return false;
                start = -1;
                return true;
            });
        }

        private static void PlanPetVideo()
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
            // 실제 서버가 우팡 사진으로 낸 값 — 사진 · 견종(티베탄 마스티프) · 견BTI · 성격 카드
            Do(() =>
            {
                string pet = File.ReadAllText(@"C:\woopang\.pet_video_wooPang.json");
                pgJpg = File.ReadAllBytes(@"C:\woopang\server\pet_photos\6_zthGa3QMZuvk.jpg");
                R0926PetGate.EditorStatus = () => (200, pgVerified
                    ? "{\"ok\":true,\"required\":true,\"verified\":true,\"pet\":" + pet + "}"
                    : "{\"ok\":true,\"required\":true,\"verified\":false}");
                R0926PetModal.EditorVerify = f =>
                {
                    pgSent = new Dictionary<string, string>(f);
                    return (200, "{\"ok\":true,\"verified\":true,\"pet\":" + pet + "}");
                };
                pvDir = dir;
            });
            Do(() => R0926PetGate.EditorAutoNow(0.2f));
            Wait(() => PgStep() == "Intro", 20f, "권유 창");
            Do(() => { Time.captureFramerate = 30; pvRec = true; EditorApplication.update += PvTick; });
            PvFrames(50);
            Do(() => Click(PgRoot + "/Intro0926/Card0926/Go0926"));
            Wait(() => PgStep() == "Scan", 30f, "스캐너");
            PvFrames(60);
            Do(() => pgScanPet = "dog");
            Wait(() => PgStep() == "Form", 120f, "알아봄 → 소개 쓰기");
            PvFrames(45);
            const string C = "Form0926/Card0926/View0926/Viewport/Content/";
            PvFrames(8);
            PvType(C + "NameAge0926/F_name/Input", "우팡", 6);
            PvFrames(14);
            PvFrames(8);
            PvType(C + "NameAge0926/F_age/AgeRow0926/Input", "6", 6);
            PvFrames(16);
            Do(() => Click(PgRoot + "/" + C + "F_gender/GenderRow0926/Female0926"));
            PvFrames(16);
            PvFrames(8);
            PvType(C + "F_episode/Input", "사랑함. 매우매우 사랑함", 3);
            PvFrames(30);
            Do(() => Click(PgRoot + "/Form0926/Card0926/Save0926"));
            Wait(() => PgStep() == "MyPet", 20f, "인증 완료 → 카드 짜잔");
            Wait(() => PgModal().EditorReveal?.EditorPhase == "Rest", 60f, "카드가 내려앉음");
            PvFrames(75);
            PvScroll(PgRoot + "/MyPet0926/Card0926/View0926", 0.0f, 330);
            PvFrames(60);
            Do(() => { pvRec = false; EditorApplication.update -= PvTick; Time.captureFramerate = 0; });
            PvFrames(30);
            Do(() => { Do2(); });
        }

        private static void Do2() { log.Add("PASS 영상 프레임 저장 끝 — " + pvDir); }
    }
}
