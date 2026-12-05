using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-05 밤 대표님 「'프로필 편집' 들어가서 '소개' 입력한 바에 있어서 3줄까지만 입력되는 내가 키패드에서 입력한게 길게 치면
        // 그냥 이게 적용되서 프로필아이디에 뭐 다 겹쳐보이고 하거든?」
        //  · 프로필 카드 소개 칸은 글 높이에 맞춰 1~3줄 — 넘치면 끝을 … 로 · 아이디 · 팔로잉 줄과 겹치지 않는다 (예전: 한 줄 칸에 글이 위아래로 넘쳐 그렸다)
        //  · 소개 입력(편집 칸 R0926LineLimit · 키보드 위 입력줄) — 카드에서 3줄을 넘는 끝 글자는 안 들어간다 (줄바꿈만 여러 번 쳐도) · 안내 한 번
        private const string BioLong = "안녕하세요 저는 우팡에서 동네 맛집과 산책길을 기록하는 사람입니다 주말마다 새로운 골목을 찾아다니고 "
                                     + "마음에 드는 가게를 발견하면 사진과 함께 남겨 둡니다 같이 걷고 싶은 분은 언제든 메세지 주세요 반가워요";

        private static void PlanBioLines()
        {
            ProfileManager pm = null;
            Text bio = null, uname = null;
            RectTransform stats = null;
            R0926ProfileEdit pe = null;
            InputField src = null;
            R0926LineLimit lim = null;
            UploadInputMirror mirror = null;
            var T = typeof(UploadInputMirror);
            Func<InputField> mi = () => mirror != null ? T.GetField("mirrorInput", NPI).GetValue(mirror) as InputField : null;
            Func<string, int> lines = s => R0926TextFit.Lines(bio, s, bio.rectTransform.rect.width, out _);
            Func<RectTransform, Rect> world = rt =>
            {
                var c = new Vector3[4];
                rt.GetWorldCorners(c);
                return Rect.MinMaxRect(c[0].x, c[0].y, c[2].x, c[2].y);
            };
            Func<string, bool> toastHas = part =>
            {
                var tm = ToastManager.Instance;
                var l = tm != null ? typeof(ToastManager).GetField("live", NPI)?.GetValue(tm) as System.Collections.IList : null;
                if (l == null) return false;
                foreach (var o in l) if ((o.GetType().GetField("message")?.GetValue(o) as string ?? "").Contains(part)) return true;
                return false;
            };
            // 아이디 · 소개 · 팔로잉 줄 자리 — 소개 칸이 아이디 밑 · 숫자 줄 위에 있고, 글이 칸 안에 다 든다
            Func<string, bool> apart = what =>
            {
                Rect b = world(bio.rectTransform), u = world(uname.rectTransform), s = world(stats);
                float need = bio.preferredHeight * bio.rectTransform.lossyScale.y;
                log.Add($"  {what}: 아이디 아래 {u.yMin:0} · 소개 {b.yMax:0}~{b.yMin:0} (칸 높이 {bio.rectTransform.rect.height:0} · 글 {bio.preferredHeight:0} · {lines(bio.text)}줄) · 숫자 위 {s.yMax:0}");
                return b.yMax <= u.yMin + 1f && b.yMin >= s.yMax - 1f && need <= b.height + 1f;
            };
            Action<string> setBio = s => { bio.text = s; };

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Do(() =>
            {
                pm = ProfileManager.Instance;
                bio = pm != null ? pm.bioText : null;
                uname = pm != null ? pm.usernameText : null;
                stats = BioFind(Find("FullProfilePanel/Content"), "FollowStats") as RectTransform;
                pe = UnityEngine.Object.FindAnyObjectByType<R0926ProfileEdit>(FindObjectsInactive.Include);
                src = Find(PfC + "F_bio/Input")?.GetComponent<InputField>();
                lim = src != null ? src.GetComponent<R0926LineLimit>() : null;
                mirror = Find("FullProfilePanel")?.GetComponent<UploadInputMirror>();
            });
            Check(() => bio != null && uname != null && stats != null && pe != null && src != null && lim != null && mirror != null && mi() != null,
                "준비: 카드 아이디 · 소개 · 팔로잉 줄 · 편집 소개 칸(줄 수 제한 R0926LineLimit) · 키보드 위 입력줄");
            Check(() => !bio.supportRichText && lim.MaxLines == 3, "소개는 꾸밈 글자 없이 글 그대로 · 3줄 제한");

            // ── 프로필 카드 — 긴 소개 (예전에 길게 저장된 소개 · 남의 프로필) ──
            Do(() =>
            {
                pm.fullProfilePanel.SetActive(true);
                uname.text = "bio_tester";
                setBio(BioLong);
            });
            Sleep(0.4f);
            Shot("bio_long");
            Check(() =>
            {
                int n = lines(bio.text);
                log.Add($"  보인 글: {bio.text.Replace("\n", "⏎")}");
                return n == 3 && bio.text.EndsWith("…") && BioLong.StartsWith(bio.text.TrimEnd('…').TrimEnd());
            }, "긴 소개 → 카드에 3줄 · 끝은 … (앞부분 그대로)");
            Check(() => apart("긴 소개"), "긴 소개 — 소개 칸이 3줄 높이로 늘어 아이디 · 팔로잉 줄과 겹치지 않음");

            // 줄바꿈만 여러 번
            Do(() => setBio("하나\n둘\n셋\n넷\n다섯"));
            Sleep(0.3f);
            Check(() => lines(bio.text) == 3 && bio.text.StartsWith("하나\n둘\n셋") && bio.text.EndsWith("…") && apart("줄바꿈 다섯"),
                "줄바꿈 다섯 줄 → 3줄 + … · 겹침 없음");

            // 짧은 소개 · 두 줄 — 칸은 글 높이 그대로 (한 줄은 예전 높이 66)
            Do(() => setBio("짧은 소개"));
            Sleep(0.3f);
            Shot("bio_short");
            Check(() => bio.text == "짧은 소개" && Mathf.Abs(bio.rectTransform.rect.height - 66f) < 1f && apart("한 줄"), "한 줄 소개 → 그대로 · 칸 높이 예전과 같음(66)");
            float oneLine = 0f;
            Do(() => oneLine = bio.rectTransform.rect.height);
            Do(() => setBio("첫 줄 소개\n둘째 줄 소개"));
            Sleep(0.3f);
            Check(() => bio.text == "첫 줄 소개\n둘째 줄 소개" && bio.rectTransform.rect.height > oneLine + 20f && apart("두 줄"), "두 줄 소개 → 그대로 · 칸이 두 줄만큼");

            // ── 아이디 — 길어도 한 줄 (12-05 검토: 스무 자 · 넓은 글자는 88 굵은 글씨로 두 줄이 되어 위 공개 알약 · 아래 소개와 겹쳤다) ──
            Func<int> nameLines = () => R0926TextFit.Lines(uname, uname.text, uname.rectTransform.rect.width, out _);
            Func<string, bool> nameOk = what =>
            {
                log.Add($"  {what}: 보인 「{uname.text}」 · 글씨 {uname.fontSize} · {nameLines()}줄 · 칸 폭 {uname.rectTransform.rect.width:0}");
                return nameLines() == 1 && apart(what);
            };
            bool badgeWas = false;
            Do(() => { badgeWas = pm.petBadge != null && pm.petBadge.activeSelf; if (pm.petBadge != null) pm.petBadge.SetActive(false); setBio("짧은 소개"); uname.text = "woopang_official_kr1"; });
            Sleep(0.3f);
            Shot("bio_name_long");
            Check(() => nameOk("스무 자 아이디") && uname.text == "woopang_official_kr1" && uname.fontSize <= 88 && uname.fontSize >= 48,
                "스무 자 아이디 → 한 줄 · 아이디 그대로(… 없음) · 위아래와 겹치지 않음");
            Do(() => uname.text = "mmmmmmmmmmmmmmmmmmmm");
            Sleep(0.3f);
            Check(() => nameOk("넓은 글자 스무 자") && uname.fontSize < 88 && uname.fontSize >= 48 && uname.text == "mmmmmmmmmmmmmmmmmmmm",
                "넓은 글자(m) 스무 자 → 글씨를 줄여 한 줄 · 아이디 그대로 (예전: 88 그대로 두 줄로 꺾여 위아래와 겹침)");
            Do(() => { if (pm.petBadge != null) pm.petBadge.SetActive(true); uname.text = "woopang_official_kr1"; });
            Sleep(0.3f);
            Shot("bio_name_badge");
            Check(() => pm.petBadge != null && nameOk("배지와 반씩"), "「반려동물 인증」 배지 옆(칸 반) — 스무 자 아이디도 한 줄");
            Do(() => { if (pm.petBadge != null) pm.petBadge.SetActive(false); pm.petNameMark?.SetShown(true); });
            Sleep(0.4f);
            Shot("bio_name_seal");
            Check(() => pm.petNameMark != null && nameOk("인장과 함께") && PgSealRight(out _), "노란 인장이 붙어도 한 줄 · 인장은 아이디 바로 오른쪽 · 「아이디 + 인장」 가운데");
            Do(() =>
            {
                pm.petNameMark?.SetShown(false);
                if (pm.petBadge != null) pm.petBadge.SetActive(badgeWas);
                uname.text = "bio_tester";
            });
            Sleep(0.3f);
            Check(() => uname.text == "bio_tester" && uname.fontSize == 88 && nameLines() == 1, "짧은 아이디 → 글씨 그대로(88)");

            // ── 소개 입력 — 3줄을 넘는 끝 글자는 안 들어감 ──
            Check(() =>
            {
                string c = lim.Clamp(BioLong);
                bool most = c.Length < BioLong.Length && lines(BioLong.Substring(0, c.Length + 1)) > 3;
                log.Add($"  {BioLong.Length}자 → {c.Length}자 · {lines(c)}줄");
                return lines(c) == 3 && BioLong.StartsWith(c) && most && !c.EndsWith("…");
            }, "제한: 긴 글 → 카드 3줄에 드는 데까지 (한 글자만 더 넣어도 4줄) · … 는 붙이지 않음");
            Check(() => lim.Clamp("가\n나\n다\n라\n마") == "가\n나\n다" && lim.Clamp("가\n나\n다\n") == "가\n나\n다" && lim.Clamp("짧은 소개") == "짧은 소개",
                "제한: 줄바꿈 넷 → 앞 3줄 · 셋째 줄 끝 줄바꿈도 안 들어감 · 짧은 글은 그대로");

            Do(() =>
            {
                pe.gameObject.SetActive(true);
                pe.transform.SetAsLastSibling();
                pe.EditorFill();
            });
            Sleep(0.4f);
            Do(() => src.text = BioLong);
            Check(() => lines(src.text) == 3 && BioLong.StartsWith(src.text), "편집 소개 칸에 긴 글을 넣으면(예전 소개를 불러올 때) 3줄까지만");
            Do(() =>
            {
                src.text = "";
                T.GetMethod("ActivateMirrorFor", NPI).Invoke(mirror, new object[] { src });
            });
            Sleep(0.3f);
            Do(() => mi().text = BioLong);
            Sleep(0.2f);
            Shot("bio_typing");
            Check(() => lines(mi().text) == 3 && src.text == mi().text && toastHas("3줄까지"),
                "키보드 위 입력줄에 길게 치면 → 입력줄도 3줄에서 멈춤 · 칸에도 같은 글 · 「소개는 3줄까지 쓸 수 있어요」");
            Do(() => mi().text = "가\n나\n다\n");
            Sleep(0.2f);
            Check(() => mi().text == "가\n나\n다", "입력줄 — 셋째 줄 끝에서 줄바꿈 → 안 들어감");
            Do(() => mi().text = BioLong);
            Do(() => T.GetMethod("OnCloseClicked", NPI).Invoke(mirror, null));
            Sleep(0.6f);
            Check(() => lines(src.text) == 3 && BioLong.StartsWith(src.text) && !Active("FullProfilePanel/UploadInputMirror"), "입력줄을 닫으면 칸에 3줄까지");
            Shot("bio_edit");

            Do(() =>
            {
                pe.Close();
                pm.fullProfilePanel.SetActive(false);
            });
        }

        private static Transform BioFind(Transform t, string name)
        {
            if (t == null) return null;
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = BioFind(c, name);
                if (r != null) return r;
            }
            return null;
        }
    }
}
