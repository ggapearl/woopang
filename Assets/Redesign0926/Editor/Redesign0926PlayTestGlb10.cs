using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「glb 파일 프로필로 만들려고 할 때 60mb 까지 된다고 있는데 10mb 까지 가능하도록 해줘」
        //  프로필 편집 3D 모델 칸 안내가 다섯 언어 모두 10MB · 10MB 를 1바이트 넘으면 보내지 않고 '너무 커요' · 딱 10MB 는 크기로 막지 않는다.
        //  시험 서버 없이 — 프로필 서버 주소는 아무도 받지 않는 내 PC 자리로 돌려 운영 서버에는 아무것도 묻지 않는다
        private static void PlanGlb10()
        {
            const string Row = PfC + "Model0926";
            R0926ProfileEdit pe = null;
            R0926Busy busy = null;
            GameObject profilePanel = null;
            bool panelWas = false;

            bool ToastHas(string part)
            {
                var tm = ToastManager.Instance;
                var l = tm != null ? typeof(ToastManager).GetField("live", NPI)?.GetValue(tm) as System.Collections.IList : null;
                if (l == null) return false;
                foreach (var o in l) if ((o.GetType().GetField("message")?.GetValue(o) as string ?? "").Contains(part)) return true;
                return false;
            }
            void ToastClear()
            {
                var tm = ToastManager.Instance;
                var l = tm != null ? typeof(ToastManager).GetField("live", NPI)?.GetValue(tm) as System.Collections.IList : null;
                if (l == null) return;
                foreach (var o in l) o.GetType().GetField("message")?.SetValue(o, "");
            }
            byte[] Bytes(int n, bool glbHead)
            {
                var b = new byte[n];
                if (glbHead) { b[0] = (byte)'g'; b[1] = (byte)'l'; b[2] = (byte)'T'; b[3] = (byte)'F'; }
                return b;
            }

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                if (Active("LoginPromptPanel")) LoginManager.Instance?.CloseLoginPrompt();
            });
            Sleep(0.6f);
            Do(() =>
            {
                ProfileManager.EditorBase = "http://127.0.0.1:5099";
                SfLogin(true, PfId);
                pe = UnityEngine.Object.FindAnyObjectByType<R0926ProfileEdit>(FindObjectsInactive.Include);
                busy = pe != null ? typeof(R0926ProfileEdit).GetField("busy", NPI).GetValue(pe) as R0926Busy : null;
                var fp = Find("FullProfilePanel");
                profilePanel = fp != null ? fp.gameObject : null;
                panelWas = profilePanel != null && profilePanel.activeSelf;
                if (profilePanel != null) profilePanel.SetActive(true);
                pe?.Open(null);
            });
            Sleep(1.5f);
            Shot("glb10_sheet");
            Check(() =>
            {
                var t = Find(Row + "/Sub0926")?.GetComponent<Text>();
                var l = Find(Row + "/Sub0926")?.GetComponent<R0926LocalizedText>();
                log.Add($"  3D 모델 칸 안내: {(t != null ? t.text : "-")} | {(l != null ? l.en + " | " + l.ja + " | " + l.zh + " | " + l.es : "-")}");
                return t != null && l != null && t.text.StartsWith("GLB 파일 10MB까지") && l.ko.StartsWith("GLB 파일 10MB까지")
                    && l.en.Contains("10 MB") && l.ja.Contains("10MB") && l.zh.Contains("10MB") && l.es.Contains("10 MB");
            }, "3D 모델 칸 안내 — 다섯 언어 모두 10MB");

            Do(() => { ToastClear(); pe.EditorPickModel(Bytes(10 * 1024 * 1024 + 1, true)); });
            Sleep(0.3f);
            Shot("glb10_too_big");
            Check(() => ToastHas("파일이 너무 커요") && (busy == null || !busy.Showing), "10MB 를 1바이트 넘는 GLB → 보내지 않고 '파일이 너무 커요'");

            Do(() => { ToastClear(); pe.EditorPickModel(Bytes(10 * 1024 * 1024, false)); });
            Sleep(0.3f);
            Check(() => ToastHas("GLB 파일만") && !ToastHas("파일이 너무 커요") && (busy == null || !busy.Showing),
                "딱 10MB 는 크기로 막지 않는다 (머리표가 GLB 가 아니라 거기서 멈춤 — 보내지 않음)");

            Do(() =>
            {
                if (pe != null) pe.gameObject.SetActive(false);
                if (profilePanel != null) profilePanel.SetActive(panelWas);
                SfLogin(false);
                ProfileManager.EditorBase = null;
            });
            Sleep(0.3f);
        }
    }
}
