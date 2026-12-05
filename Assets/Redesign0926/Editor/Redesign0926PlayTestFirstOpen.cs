using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-01 목록 · 추가를 처음 열 때 멈춤 재기 (firstopen) — 도크 칸을 처음 · 두 번째 눌렀을 때
    /// 버튼에 걸린 콜백을 하나씩 따로 불러 걸린 시간을 재고, 그 뒤 프레임 길이를 적는다. 화면은 고치지 않는다.
    /// ⚠ 프로파일러(ProfilerDriver)는 쓰지 않는다 — 플레이 중 profileEditor 를 바꾸자 편집기가 죽었다 (12-01 10:29).
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanFirstOpen()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(1.5f);
            FoMeasure("Dock0926/List_Button", "목록 처음");
            Back();
            Sleep(1.2f);
            FoMeasure("Dock0926/List_Button", "목록 두 번째");
            Back();
            Sleep(1.2f);
            FoMeasure("Dock0926/PlusButton", "추가 처음");
            Back();
            Sleep(1.2f);
            FoMeasure("Dock0926/PlusButton", "추가 두 번째");
            Back();
            Sleep(0.8f);
        }

        private static void FoMeasure(string path, string name)
        {
            var parts = new List<string>();
            var frames = new List<string>();
            long total = 0;
            int lastFrame = -1;
            Do(() =>
            {
                parts.Clear(); frames.Clear();
                var b = Find(path)?.GetComponent<Button>();
                if (b == null) { log.Add("  버튼 없음 " + path); return; }
                var sw = Stopwatch.StartNew();
                foreach (var (label, run) in FoCalls(b.onClick))
                {
                    var one = Stopwatch.StartNew();
                    run();
                    parts.Add($"{label} {one.Elapsed.TotalMilliseconds:0.0}");
                }
                total = sw.ElapsedMilliseconds;
                lastFrame = Time.frameCount;
            });
            // 누른 뒤 프레임 8개의 길이 (에디터 update 한 번 = 게임 프레임 한 번이 보통 — 프레임 번호가 바뀔 때만 적는다)
            steps.Enqueue(() =>
            {
                if (Time.frameCount != lastFrame) { frames.Add((Time.unscaledDeltaTime * 1000f).ToString("0")); lastFrame = Time.frameCount; }
                return frames.Count >= 8;
            });
            Do(() =>
            {
                log.Add($"  {name}: 콜백 합 {total}ms · 그 뒤 프레임(ms) {string.Join(" ", frames)}");
                foreach (var p in parts) log.Add("    " + p);
            });
        }

        // UnityEvent 에 걸린 콜백(장면에 저장된 것 + 코드로 붙인 것)을 하나씩 — 이름 · 부르기
        private static IEnumerable<(string, Action)> FoCalls(UnityEventBase ev)
        {
            var prep = typeof(UnityEventBase).GetMethod("PrepareInvoke", BindingFlags.NonPublic | BindingFlags.Instance);
            var list = prep?.Invoke(ev, null) as IList;
            if (list == null) { yield return ("전체", () => ((UnityEvent)ev).Invoke()); yield break; }
            var calls = new List<object>();
            foreach (var c in list) calls.Add(c);
            foreach (var c in calls)
            {
                var t = c.GetType();
                Delegate del = null;
                for (var k = t; k != null && del == null; k = k.BaseType)
                    del = k.GetField("Delegate", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(c) as Delegate;
                string label = del != null ? (del.Method.DeclaringType?.Name + "." + del.Method.Name) : t.Name;
                var inv = t.GetMethod("Invoke", new[] { typeof(object[]) });
                yield return (label, () => inv?.Invoke(c, new object[] { new object[0] }));
            }
        }
    }
}
