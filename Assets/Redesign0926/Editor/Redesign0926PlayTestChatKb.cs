using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「메세지입력창에 포커싱이 되었을 때(키패드가 발생한 상황에서) 뒤로가기 눌러서 '메세지창' 으로 다시 갈 때 해당 친구창이
        // 우측으로 바로 슬라이드로 사라지는게 아니라 우측으로 갔다가 다시 살짝 왼쪽으로 이동하는 느낌이 있다가 사라지거든?」
        //  메시지 목록에서 친구 대화방을 열고 키패드를 띄운 채 ‹ · 뒤로가기 — 대화방 왼쪽 끝이 매 프레임 오른쪽으로만 가는지 ·
        //  끝까지 빠지는지 · 키패드가 같이 내려가는지 · 목록이 제자리인지 · 다시 열면 대화방이 제 크기 제자리인지 (세로 · 가로)
        private static void PlanChatKbBack()
        {
            const string Sheet = "ChatRoomPanel/Clip0926/Background";
            const string BackPx = Sheet + "/Header/BackButton/ClosePx0926";
            const string MsgSheet = "MessagePanel/Clip0926/Background";
            var xs = new List<float>();
            var clipOff = new List<bool>();
            var msgPos = Vector2.zero;
            var rest = default(Rect);
            float x0 = 0f, w0 = 0f, ax = 0f;
            double until = -1;
            int n = 0;

            RectTransform Rt() => Find(Sheet) as RectTransform;
            RectMask2D Clip() => Find("ChatRoomPanel/Clip0926")?.GetComponent<RectMask2D>();
            string R(Rect r) => $"{r.xMin:0}~{r.xMax:0} × {r.yMin:0}~{r.yMax:0}";

            // 로그인 안 된 시험이라 ‹ 뒤 목록을 다시 열 때(메시지 단추) 로그인 안내가 목록 뒤에 남는다 — 뒤로가기 키로 닫으면
            // 그 키가 새로 연 대화방 ‹ 로 가 버려서, 안내는 직접 닫는다
            void CloseLoginPrompt() { if (Active("LoginPromptPanel")) LoginManager.Instance?.CloseLoginPrompt(); }

            void OpenFromList(string tag)
            {
                Do(() => { var m = Mpm(); if (m != null && m.messagePanel != null && !m.messagePanel.activeSelf) m.messagePanel.SetActive(true); });
                Do(CloseLoginPrompt);
                Sleep(1.0f);
                Do(() => { var rt = Find(MsgSheet) as RectTransform; if (rt != null) msgPos = rt.anchoredPosition; log.Add($"  [{tag}] 열기 전 열린 창: {OpenPanels()}"); });
                Do(() => Mpm()?.OpenChatRoom("chatlook_peer", "연남동이웃", null, false));
                Sleep(1.2f);
                Do(() => { log.Add($"  [{tag}] 연 뒤 열린 창: {OpenPanels()}"); CloseLoginPrompt(); });
                Sleep(0.3f);
                Do(() => FillSampleChat(false));
                Sleep(0.6f);
                Check(() => Active("ChatRoomPanel") && !Active("MessagePanel"), $"{tag}: 목록에서 대화방으로 넘어감");
            }

            // 대화방이 열렸을 때만 키패드를 띄운다 (안 열렸는데 띄우면 에디터 키보드 그림이 목록 위에 남는다)
            void KbUpChat()
            {
                Do(() =>
                {
                    var k = Mkh();
                    var c = CanvasRoot() as RectTransform;
                    if (!Active("ChatRoomPanel") || k == null || c == null || k.targetInputField == null) { log.Add("  대화방이 안 열려 키패드를 띄우지 않음"); return; }
                    k.targetInputField.Select();
                    k.targetInputField.ActivateInputField();
                    k.EditorPreviewKeyboard(c.rect.height * 0.40f);
                });
                Sleep(1.4f);
            }

            // 누른 뒤 대화방이 꺼질 때까지 매 프레임 왼쪽 끝을 적는다
            void Track(string tag, System.Action press, System.Action nextFrame = null)
            {
                bool nextDone = false;
                Do(() =>
                {
                    xs.Clear(); clipOff.Clear(); until = -1; nextDone = false;
                    var r = ScreenRect(Rt());
                    x0 = r.xMin; w0 = r.width;
                    log.Add($"  [{tag}] 누르기 전: 대화방 {R(r)} · 틀 {(Clip() != null ? R(ScreenRect((RectTransform)Clip().transform)) : "없음")} · 틀 잘림 {(Clip() != null && Clip().enabled ? "켜짐" : "꺼짐")}");
                    press();
                });
                steps.Enqueue(() =>
                {
                    if (nextFrame != null && !nextDone) { nextDone = true; nextFrame(); }   // 뒤로가기 키는 다음 프레임에 뗀다
                    if (until < 0) until = EditorApplication.timeSinceStartup + 1.5;
                    var rt = Rt();
                    if (rt != null && rt.gameObject.activeInHierarchy) { xs.Add(ScreenRect(rt).xMin); clipOff.Add(Clip() != null && !Clip().enabled); }
                    return !Active("ChatRoomPanel") || EditorApplication.timeSinceStartup >= until;
                });
                Check(() =>
                {
                    float back = 0f;
                    for (int i = 1; i < xs.Count; i++) back = Mathf.Max(back, xs[i - 1] - xs[i]);
                    float travel = xs.Count > 0 ? xs[xs.Count - 1] - x0 : 0f;
                    log.Add($"  [{tag}] 프레임 {xs.Count} · 왼쪽 끝 {x0:0} → " + string.Join(" ", xs.ConvertAll(x => x.ToString("0")))
                        + $" · 왼쪽으로 되돌아온 최대 {back:0.0}px · 빠진 거리 {travel:0} (폭 {w0:0}) · 틀 잘림 꺼진 프레임 {clipOff.FindAll(b => b).Count}");
                    return xs.Count >= 3 && back < 1f && travel >= w0 * 0.9f;
                }, $"{tag}: 대화방이 오른쪽으로만 끝까지 빠진다 (왼쪽으로 되돌아오지 않음)");
                Check(() =>
                {
                    var k = Mkh();
                    log.Add($"  [{tag}] 키패드 {(k != null && k.KeyboardUp ? "떠 있음" : "내려감")} · 입력칸 커서 {(k != null && k.targetInputField != null && k.targetInputField.isFocused ? "있음" : "없음")} · 에디터 키보드 {(k != null && k.editorKeyboardPreviewObj != null ? "남음" : "없음")}");
                    return KbDown(k) && k.editorKeyboardPreviewObj == null;
                }, $"{tag}: 키패드도 같이 내려감");
                Check(() => Active("MessagePanel") && !Active("ChatRoomPanel"), $"{tag}: 메세지 목록만 켜짐");
                Check(() =>
                {
                    var rt = Find(MsgSheet) as RectTransform;
                    log.Add($"  [{tag}] 목록 자리: 처음 {msgPos} · 지금 {(rt != null ? rt.anchoredPosition.ToString() : "-")}");
                    return rt != null && Vector2.Distance(rt.anchoredPosition, msgPos) < 1f;
                }, $"{tag}: 목록이 제자리");
            }

            void Case(string tag, string shot)
            {
                OpenFromList(tag);
                Do(() => { rest = ScreenRect(Rt()); log.Add($"  [{tag}] 대화방 제자리 {R(rest)}"); });
                Shot($"ckb_{shot}_chat");
                KbUpChat();
                Shot($"ckb_{shot}_kb");
                Check(() => { var r = ScreenRect(Rt()); log.Add($"  [{tag}] 키패드 뜬 대화방 {R(r)} · 틀 잘림 {(Clip() != null && Clip().enabled ? "켜짐" : "꺼짐")}"); return KbUp(Mkh()); }, $"{tag}: 키패드가 떠 있고 입력칸에 커서");

                // 키보드 처리기만 — 키패드가 떠 있는 동안 다른 스크립트가 옆으로 옮긴 몫을 당기지 않는다
                Do(() => { ax = Rt().anchoredPosition.x; n = 0; });
                steps.Enqueue(() =>
                {
                    var rt = Rt();
                    if (rt == null) return true;
                    if (n < 10) rt.anchoredPosition += new Vector2(20f, 0f);
                    return ++n >= 25;
                });
                Check(() => { float d = Rt().anchoredPosition.x - ax; log.Add($"  [{tag}] 키패드 뜬 채 옆으로 200 옮김 → 15 프레임 뒤 {d:0.0}"); return Mathf.Abs(d - 200f) < 1f; },
                    $"{tag}: 키패드가 떠 있어도 옆으로 옮긴 만큼은 키보드 처리기가 당기지 않음");
                Do(() => { var rt = Rt(); rt.anchoredPosition -= new Vector2(200f, 0f); });
                Sleep(0.3f);
                Check(() => Mathf.Abs(Rt().anchoredPosition.x - ax) < 1f && KbUp(Mkh()), $"{tag}: … 되돌리면 제자리 · 키패드 그대로");

                Track($"{tag} ‹", () => Click(BackPx));
                Shot($"ckb_{shot}_back");

                OpenFromList($"{tag} 다시 열기");
                Check(() =>
                {
                    var r = ScreenRect(Rt());
                    log.Add($"  [{tag}] 다시 연 대화방 {R(r)} · 처음 {R(rest)}");
                    return Mathf.Abs(r.xMin - rest.xMin) < 1f && Mathf.Abs(r.xMax - rest.xMax) < 1f && Mathf.Abs(r.yMin - rest.yMin) < 1f && Mathf.Abs(r.yMax - rest.yMax) < 1f;
                }, $"{tag}: 다시 열면 대화방이 처음과 같은 크기 · 자리 (옆으로 밀린 몫 · 키패드 몫이 남지 않음)");

                // 빠지는 도중 모습
                KbUpChat();
                Check(() => KbUp(Mkh()), $"{tag} 다시 열기: 키패드가 떠 있음");
                Do(() => Click(BackPx));
                Sleep(0.1f);
                Shot($"ckb_{shot}_pop_mid");
                Sleep(0.9f);
                Check(() => Active("MessagePanel") && !Active("ChatRoomPanel") && KbDown(Mkh()) && Mkh().editorKeyboardPreviewObj == null, $"{tag}: 빠지는 도중 사진 뒤 — 목록으로 · 키패드 내려감");
                Do(KeyboardDown);   // 혹시 남은 에디터 키보드 그림은 다음 장면 전에 치운다
            }

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                if (Active("LoginPromptPanel")) BackNow();
            });
            Do(() => InputSystemRelease());
            Sleep(0.6f);

            Case("세로", "port");

            // 안드로이드 뒤로가기
            OpenFromList("뒤로가기");
            KbUpChat();
            Check(() => KbUp(Mkh()), "뒤로가기: 키패드가 떠 있음");
            Track("세로 뒤로가기", BackNow, InputSystemRelease);
            Shot("ckb_port_android_back");
            Do(KeyboardDown);

            Do(() => Rotate(true));
            Wait(() => Turned(true), 8f, "가로로 돌림");
            Sleep(1.0f);
            Case("가로", "land");
            Do(() => Rotate(false));
            Wait(() => Turned(false), 8f, "세로로 되돌림");
            Sleep(0.6f);
        }
    }
}
