using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// woopang_0926 씬 작업 도구 (에디터 전용 — 빌드에 안 들어간다. 2026-09-29 부터 0926 이 빌드 씬이라 함께 커밋).
    ///
    /// 트리거 파일(.redesign0926_trigger) 한 줄에 명령 하나:
    ///   apply                       → 시안 레이아웃 적용 (없으면 0529 를 복사해 씬부터 만든다)
    ///   capture:&lt;dir&gt;:main,list,...  → 상태별 UI 캡처 (끝나면 원상복구)
    ///   version:1.2.66              → 출시 버전을 정한다 (빌드의 하루 한 번 +1 은 손으로 정한 값을 그대로 쓴다)
    ///   buildandroid                → 검증 뒤 Play 용 .aab
    /// 결과 로그는 .redesign0926_result 에 남는다.
    ///
    /// 사용 중인 0529 씬은 건드리지 않는다: 0926 을 Additive 로 열어 작업하고 저장 후 닫는다.
    /// </summary>
    [InitializeOnLoad]
    public static class Redesign0926Tool
    {
        public const string SrcScene = "Assets/Scenes/woopang_0529.unity";
        public const string DstScene = "Assets/Scenes/woopang_0926.unity";

        private static string Root => Directory.GetCurrentDirectory();
        private static string TriggerPath => Path.Combine(Root, ".redesign0926_trigger");
        private static string ResultPath => Path.Combine(Root, ".redesign0926_result");
        private static bool waitLogged;
        private static int portraitTries;

        /// <summary>
        /// UI 바탕(캔버스)이 적용해도 되는 상태인지 — 문제가 있으면 그 이유, 괜찮으면 null.
        /// 세로여야 하고, 크기가 화면 맞춤(CanvasScaler) 계산과 맞아야 한다 (바탕 = 화면 / 2^lerp(log2(w/기준w), log2(h/기준h), 맞춤)).
        /// </summary>
        internal static string CanvasTrouble(Canvas cv, Vector2 size)
        {
            if (size.x >= size.y) return "세로가 아님";
            var sc = cv.GetComponent<CanvasScaler>();
            if (sc == null || sc.uiScaleMode != CanvasScaler.ScaleMode.ScaleWithScreenSize
                || sc.screenMatchMode != CanvasScaler.ScreenMatchMode.MatchWidthOrHeight) return null;
            Vector2 px = cv.pixelRect.size;
            if (px.x < 1f || px.y < 1f) return "화면 크기 0";
            float lw = Mathf.Log(px.x / sc.referenceResolution.x, 2f), lh = Mathf.Log(px.y / sc.referenceResolution.y, 2f);
            Vector2 want = px / Mathf.Pow(2f, Mathf.Lerp(lw, lh, sc.matchWidthOrHeight));
            if (Mathf.Abs(size.x - want.x) > 0.02f * want.x || Mathf.Abs(size.y - want.y) > 0.02f * want.y)
                return $"화면 {px.x:0}x{px.y:0} 과 배율이 안 맞음 (맞으면 {want.x:0}x{want.y:0})";
            return null;
        }

        static Redesign0926Tool()
        {
            EditorSceneManager.sceneOpened += OnSceneOpened;
            EditorApplication.update += PollTrigger;   // 스크립트가 다시 컴파일되지 않아도 트리거를 받는다
        }

        private static double nextPoll;

        private static void PollTrigger()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 3.0;
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (File.Exists(TriggerPath)) RunTrigger();
        }

        [DidReloadScripts]
        private static void OnScriptsReloaded()
        {
            // delayCall 은 에디터가 백그라운드일 때 돌지 않는다 → 리로드 직후 바로 실행 (DevViewCapture 와 같은 방식)
            if (File.Exists(TriggerPath)) RunTrigger();
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            // 대표님이 0926 을 직접 열었을 때도 최신 시안이 적용돼 있도록
            if (scene.path != DstScene) return;
            EditorApplication.delayCall += () =>
            {
                if (!scene.isLoaded || EditorApplication.isPlayingOrWillChangePlaymode) return;
                var log = new List<string>();
                if (Redesign0926Apply.ApplyIfOutdated(scene, log))
                    EditorSceneManager.MarkSceneDirty(scene);
            };
        }

        // ── 안드로이드 출시 빌드 (.aab) ─────────────────────────────
        // 서명 비밀번호는 코드·문서에 두지 않는다 — 에디터에 입력돼 있지 않으면 server/.env 의
        // ANDROID_KEYSTORE_PASS / ANDROID_KEYALIAS_PASS 에서만 읽고, 없으면 빌드하지 않는다 (CLAUDE.md 6.1).
        private static void BuildAndroidRelease(List<string> log)
        {
            int restored = global::Editor.BuildValidator.RestorePreloadedAssets();   // 빌드 뒤 저장 때 빠지곤 하는 AR 필수 항목
            if (restored > 0) log.Add("Preloaded Assets " + restored + "개 되살림");
            var issues = global::Editor.BuildValidator.Validate();
            if (issues.Count > 0)
            {
                log.Add("빌드 중단: 검증 실패\n" + string.Join("\n", issues));
                return;
            }
            log.Add("빌드 검증 통과 (다음 버전 " + global::Editor.BuildNumberAutoIncrement.PredictBundleVersion() + ")");

            if (string.IsNullOrEmpty(PlayerSettings.Android.keystorePass))
                PlayerSettings.Android.keystorePass = ReadEnv("ANDROID_KEYSTORE_PASS");
            if (string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass))
                PlayerSettings.Android.keyaliasPass = ReadEnv("ANDROID_KEYALIAS_PASS") ?? PlayerSettings.Android.keystorePass;
            if (!PlayerSettings.Android.useCustomKeystore || string.IsNullOrEmpty(PlayerSettings.Android.keystorePass))
            {
                log.Add("빌드 중단: 서명 비밀번호 없음 — server/.env 에 ANDROID_KEYSTORE_PASS(와 ANDROID_KEYALIAS_PASS)를 넣어야 한다");
                return;
            }

            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = true;   // Play 스토어는 .aab

            string output = global::Editor.BuildPipelineRunner.AndroidOutputPath("aab");   // D:\##WP_backup\apk_2026\<MMDD>\<HHmm>.aab
            var scenes = new List<string>();
            foreach (var s in EditorBuildSettings.scenes) if (s.enabled) scenes.Add(s.path);

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.ToArray(),
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            });
            var sum = report.summary;
            log.Add(sum.result == UnityEditor.Build.Reporting.BuildResult.Succeeded
                ? $"빌드 성공: {output} ({sum.totalSize / 1048576.0:F1} MB, {sum.totalTime.TotalMinutes:F1}분) · 버전 {PlayerSettings.bundleVersion} ({PlayerSettings.Android.bundleVersionCode}) · 씬 {string.Join(",", scenes)}"
                : $"빌드 실패: {sum.result} · 오류 {sum.totalErrors}건");
        }

        private static string ReadEnv(string key)
        {
            string path = Path.Combine(Root, "server", ".env");
            if (!File.Exists(path)) return null;
            foreach (var line in File.ReadAllLines(path))
            {
                var t = line.Trim();
                if (t.StartsWith(key + "=")) return t.Substring(key.Length + 1).Trim().Trim('"');
            }
            return null;
        }

        private static void DumpRect(Transform t, int depth, int maxDepth, List<string> log)
        {
            var rt = t as RectTransform;
            string r = rt == null ? "" : $" aMin{rt.anchorMin} aMax{rt.anchorMax} piv{rt.pivot} pos{rt.anchoredPosition} size{rt.sizeDelta} scale{rt.localScale}";
            log.Add(new string(' ', depth * 2) + (t.gameObject.activeSelf ? "" : "(off) ") + t.name + r);
            if (depth >= maxDepth) return;
            foreach (Transform c in t) DumpRect(c, depth + 1, maxDepth, log);
        }

        // pdump/dump+ 용 — 배치값에 더해 그림·글자·배치 부품 값까지 (프리팹 다시 꾸밀 때)
        private static void DumpDeep(Transform t, int depth, int maxDepth, List<string> log)
        {
            DumpRect(t, depth, 0, log);
            string pad = new string(' ', depth * 2 + 4);
            foreach (var c in t.GetComponents<Component>())
            {
                switch (c)
                {
                    case RectTransform _: break;
                    case Image im: log.Add(pad + $"Image {(im.sprite != null ? im.sprite.name : "-")} {im.type} col{im.color} ray{im.raycastTarget} ppu{im.pixelsPerUnitMultiplier}"); break;
                    case Text tx: log.Add(pad + $"Text '{(tx.text.Length > 30 ? tx.text.Substring(0, 30) : tx.text)}' {(tx.font != null ? tx.font.name : "-")} fs{tx.fontSize} {tx.fontStyle} {tx.alignment} col{tx.color} best{tx.resizeTextForBestFit} ls{tx.lineSpacing}"); break;
                    case HorizontalOrVerticalLayoutGroup lg: log.Add(pad + $"{lg.GetType().Name} pad({lg.padding.left},{lg.padding.right},{lg.padding.top},{lg.padding.bottom}) sp{lg.spacing} {lg.childAlignment} ctrl{lg.childControlWidth}/{lg.childControlHeight} exp{lg.childForceExpandWidth}/{lg.childForceExpandHeight}"); break;
                    case LayoutElement le: log.Add(pad + $"LayoutElement min{le.minWidth}/{le.minHeight} pref{le.preferredWidth}/{le.preferredHeight} flex{le.flexibleWidth}/{le.flexibleHeight} ignore{le.ignoreLayout}"); break;
                    case ContentSizeFitter f: log.Add(pad + $"Fitter {f.horizontalFit}/{f.verticalFit}"); break;
                    case Shadow sh: log.Add(pad + $"{sh.GetType().Name} col{sh.effectColor} d{sh.effectDistance}"); break;
                    case InputField inf: log.Add(pad + $"InputField fs{(inf.textComponent != null ? inf.textComponent.fontSize : 0)}"); break;
                    default: log.Add(pad + c.GetType().Name); break;
                }
            }
            if (depth >= maxDepth) return;
            foreach (Transform ch in t) DumpDeep(ch, depth + 1, maxDepth, log);
        }

        private static void RunTrigger()
        {
            if (!File.Exists(TriggerPath)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling)
            {
                if (!waitLogged)
                {
                    waitLogged = true;
                    Debug.Log($"[Redesign0926] 대기 — playing={EditorApplication.isPlayingOrWillChangePlaymode} compiling={EditorApplication.isCompiling}");
                }
                EditorApplication.delayCall += RunTrigger;
                return;
            }
            waitLogged = false;

            string[] cmds;
            try
            {
                cmds = File.ReadAllLines(TriggerPath);
                File.Delete(TriggerPath);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Redesign0926] 트리거 읽기 실패: " + e.Message);
                return;
            }

            var log = new List<string> { "run " + DateTime.Now.ToString("HH:mm:ss") };
            Scene scene = default;
            bool openedHere = false;
            try
            {
                if (!File.Exists(DstScene))
                {
                    if (!AssetDatabase.CopyAsset(SrcScene, DstScene))
                        throw new Exception("씬 복사 실패");
                    AssetDatabase.Refresh();
                    log.Add("copied " + SrcScene + " -> " + DstScene);
                }

                scene = SceneManager.GetSceneByPath(DstScene);
                if (!scene.IsValid() || !scene.isLoaded)
                {
                    scene = EditorSceneManager.OpenScene(DstScene, OpenSceneMode.Additive);
                    openedHere = true;
                }

                int ci = -1;
                foreach (var raw in cmds)
                {
                    ci++;
                    string cmd = raw.Trim();
                    if (cmd.Length == 0) continue;
                    if (EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        // 플레이 모드로 들고 나는 중에는 씬을 저장할 수 없다 — 남은 명령은 다시 트리거 파일로 돌려놓는다
                        File.WriteAllLines(TriggerPath, cmds);
                        log.Add("플레이 모드 전환 중 — 나중에 다시 실행");
                        EditorApplication.delayCall += RunTrigger;
                        break;
                    }
                    if (cmd == "apply")
                    {
                        // 창 모양은 UI 바탕(캔버스) 크기를 보고 고른다 — Unity 를 새로 켠 직후엔 숨은 Game 탭이 주 화면이라 바탕이 가로(2479x1859)였고,
                        // 그대로 적용해 창 12곳의 모양이 떼였다 (12-03). 세로가 아니면 시뮬레이터를 주 화면으로 맞추고 남은 명령을 다음 번(3초 뒤)으로 미룬다.
                        // 세 번 해도 가로면 그대로 적용한다 — 창 모양 단계만 스스로 건너뛴다 (ApplyWindowSkin)
                        var mainCv = Redesign0926Capture.FindMainCanvas(scene);
                        Vector2 cvs = mainCv != null ? ((RectTransform)mainCv.transform).rect.size : Vector2.zero;
                        // 12-04: 세로이긴 한데 배율이 어긋난 경우도 같다 — 가로 시험 뒤 화면은 1080x2338 인데 배율이 시뮬레이터 '창' 크기로 남아
                        // 바탕이 3811x8250 으로 잡혔고, 그대로 적용해 창 26곳의 모양이 떼였다 (CanvasTrouble)
                        string cvBad = mainCv != null ? CanvasTrouble(mainCv, cvs) : null;
                        if (cvBad != null && portraitTries < 3)
                        {
                            portraitTries++;
                            string how = Redesign0926PlayTest.SimulatorAsMainView();
                            Canvas.ForceUpdateCanvases();
                            EditorApplication.QueuePlayerLoopUpdate();
                            UnityEditorInternal.InternalEditorUtility.RepaintAllViews();
                            var rest = new string[cmds.Length - ci];
                            Array.Copy(cmds, ci, rest, 0, rest.Length);
                            File.WriteAllLines(TriggerPath, rest);
                            log.Add($"UI 바탕 {cvs.x:0}x{cvs.y:0} — {cvBad} · {how} · 다시 {portraitTries}/3");
                            break;
                        }
                        portraitTries = 0;
                        Redesign0926Apply.Apply(scene, log);
                        EditorSceneManager.MarkSceneDirty(scene);
                        EditorSceneManager.SaveScene(scene);
                        log.Add("saved");
                    }
                    else if (cmd == "buildscene")
                    {
                        // 빌드에 들어가는 씬을 0926 하나로 (2026-09-29 대표님 지시)
                        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(DstScene, true) };
                        AssetDatabase.SaveAssets();
                        log.Add("build scene → " + DstScene);
                    }
                    else if (cmd == "validate")
                    {
                        // 빌드 검증만 (메뉴는 대화상자를 띄워 에디터를 붙잡는다)
                        var issues = global::Editor.BuildValidator.Validate();
                        log.Add(issues.Count == 0 ? "빌드 검증 통과" : "빌드 검증 실패\n" + string.Join("\n", issues));
                    }
                    else if (cmd == "openscene")
                    {
                        // 끝나면 에디터에 0926 을 열어 둔다 (아래 finally 에서)
                    }
                    else if (cmd == "buildandroid")
                    {
                        BuildAndroidRelease(log);
                    }
                    else if (cmd.StartsWith("version:"))
                    {
                        // 대표님이 출시 번호를 정했을 때 (예: 11-05 「1.2.66 으로 안드로이드, iOS 모두」)
                        string v = cmd.Substring(8).Trim();
                        if (!System.Text.RegularExpressions.Regex.IsMatch(v, @"^\d+\.\d+\.\d+$"))
                            log.Add("version: 형식이 아님 — " + v);
                        else
                        {
                            PlayerSettings.bundleVersion = v;
                            AssetDatabase.SaveAssets();
                            log.Add("bundleVersion → " + PlayerSettings.bundleVersion + " · 다음 빌드 " + global::Editor.BuildNumberAutoIncrement.PredictBundleVersion());
                        }
                    }
                    else if (cmd.StartsWith("dump:"))
                    {
                        // dump:<이름> — 자식 배치값을 결과 파일에 적는다 (가로 배치 설계용)
                        var target = Redesign0926Capture.FindInCanvas(Redesign0926Capture.FindMainCanvas(scene).transform, cmd.Substring(5));
                        if (target == null) log.Add("dump: 없음 " + cmd.Substring(5));
                        else DumpRect(target.transform, 0, 3, log);
                    }
                    else if (cmd.StartsWith("dump+:"))
                    {
                        // dump+:<이름> — 부품 값까지 깊게
                        var target = Redesign0926Capture.FindInCanvas(Redesign0926Capture.FindMainCanvas(scene).transform, cmd.Substring(6));
                        if (target == null) log.Add("dump+: 없음 " + cmd.Substring(6));
                        else DumpDeep(target.transform, 0, 8, log);
                    }
                    else if (cmd.StartsWith("pdump:"))
                    {
                        // pdump:<Assets/…prefab> — 프리팹 에셋 안을 부품 값까지
                        var go = AssetDatabase.LoadAssetAtPath<GameObject>(cmd.Substring(6));
                        if (go == null) log.Add("pdump: 없음 " + cmd.Substring(6));
                        else DumpDeep(go.transform, 0, 8, log);
                    }
                    else if (cmd == "views")
                    {
                        // 플레이 화면 창들(Game · 시뮬레이터) — 어느 것이 주 화면인지 · 크기 · 탭이 보이는지 (시험 중 화면 크기가 바뀌는 까닭을 찾을 때 · 12-03)
                        const System.Reflection.BindingFlags VF = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                        var pmv = typeof(EditorWindow).Assembly.GetType("UnityEditor.PlayModeView");
                        PlayModeWindow.GetRenderingResolution(out uint rw, out uint rh);
                        log.Add($"보기 {PlayModeWindow.GetViewType()} · 렌더 {rw}x{rh} · Screen {Screen.width}x{Screen.height}");
                        object mainView = null;
                        try { mainView = pmv?.GetMethod("GetMainPlayModeView", VF)?.Invoke(null, null); } catch (Exception e) { log.Add("주 화면 읽기 실패 " + (e.InnerException ?? e).Message); }
                        if (pmv != null)
                            foreach (var v in Resources.FindObjectsOfTypeAll(pmv))
                            {
                                var w = (EditorWindow)v;
                                object ts = null, parent = null, shown = null;
                                try { ts = pmv.GetProperty("targetSize", VF)?.GetValue(v); } catch { }
                                try { parent = typeof(EditorWindow).GetField("m_Parent", VF)?.GetValue(w); } catch { }
                                try { shown = parent?.GetType().GetProperty("actualView", VF)?.GetValue(parent); } catch { }
                                log.Add($"{v.GetType().Name} '{w.titleContent.text}' 자리 {w.position.x:0},{w.position.y:0} {w.position.width:0}x{w.position.height:0} · 크기 {ts}"
                                        + (ReferenceEquals(mainView, v) ? " · 주 화면" : "") + (w.hasFocus ? " · 손이 간 창" : "") + (w.docked ? " · 붙음" : " · 따로 뜸")
                                        + (parent == null ? " · 창 없음" : ReferenceEquals(shown, v) ? " · 탭 보임" : " · 탭 뒤에 숨음 (" + (shown as EditorWindow)?.titleContent.text + ")"));
                            }
                        var mw = EditorGUIUtility.GetMainWindowPosition();
                        log.Add($"에디터 창 {mw.x:0},{mw.y:0} {mw.width:0}x{mw.height:0}");
                    }
                    else if (cmd == "order")
                    {
                        // 메인 캔버스 자식 순서 · 켜짐 · 따로 그리는 순서(override sorting) · 바탕이 터치를 받는지
                        var canvasT = Redesign0926Capture.FindMainCanvas(scene).transform;
                        for (int i = 0; i < canvasT.childCount; i++)
                        {
                            var ch = canvasT.GetChild(i);
                            var cv = ch.GetComponent<Canvas>();
                            var g = ch.GetComponent<Graphic>();
                            log.Add(i + " " + ch.name + (ch.gameObject.activeSelf ? "" : " (off)")
                                    + (cv != null && cv.overrideSorting ? " sort=" + cv.sortingOrder : "")
                                    + (g != null && g.raycastTarget ? " [touch]" : ""));
                        }
                    }
                    else if (cmd.StartsWith("listeners:"))
                    {
                        // listeners:<이름> — 그 버튼(들)이 눌리면 무엇을 하는지 (저장된 호출 + 코드에서 붙인 수)
                        var canvasT = Redesign0926Capture.FindMainCanvas(scene).transform;
                        foreach (var name in cmd.Substring(10).Split(','))
                            foreach (var b in canvasT.GetComponentsInChildren<Button>(true))
                            {
                                if (b.name != name.Trim()) continue;
                                log.Add(AnimationUtility.CalculateTransformPath(b.transform, canvasT) + " (" + b.onClick.GetPersistentEventCount() + ")");
                                for (int i = 0; i < b.onClick.GetPersistentEventCount(); i++)
                                {
                                    var tgt = b.onClick.GetPersistentTarget(i);
                                    string tn = tgt is Component c ? AnimationUtility.CalculateTransformPath(c.transform, canvasT) + ":" + c.GetType().Name
                                              : tgt is GameObject g ? AnimationUtility.CalculateTransformPath(g.transform, canvasT) : (tgt != null ? tgt.name : "null");
                                    var so = new SerializedObject(b);
                                    var call = so.FindProperty("m_OnClick.m_PersistentCalls.m_Calls").GetArrayElementAtIndex(i);
                                    var args = call.FindPropertyRelative("m_Arguments");
                                    string arg = args.FindPropertyRelative("m_BoolArgument").boolValue + "/" + args.FindPropertyRelative("m_IntArgument").intValue + "/" + args.FindPropertyRelative("m_StringArgument").stringValue;
                                    log.Add("  " + i + " " + tn + " . " + b.onClick.GetPersistentMethodName(i) + " (" + arg + ")");
                                }
                            }
                    }
                    else if (cmd == "inputs")
                    {
                        // 입력칸 전수 — 경로 · 자리표시 글이 어디 붙어 있는지 · 그 글 (다른 칸의 글을 가리키는 연결을 찾는다)
                        var canvasT = Redesign0926Capture.FindMainCanvas(scene).transform;
                        foreach (var f in canvasT.GetComponentsInChildren<UnityEngine.UI.InputField>(true))
                        {
                            var ph = f.placeholder;
                            string phPath = ph == null ? "-" : (ph.transform.IsChildOf(f.transform) ? "own" : "FOREIGN " + AnimationUtility.CalculateTransformPath(ph.transform, canvasT));
                            var loc = ph != null ? ph.GetComponent<R0926LocalizedText>() : null;
                            string txt = ph is UnityEngine.UI.Text t ? t.text : "";
                            log.Add(AnimationUtility.CalculateTransformPath(f.transform, canvasT) + " | ph " + phPath + " '" + txt + "'" + (loc != null ? " loc=" + loc.ko : ""));
                        }
                        foreach (var m in canvasT.GetComponentsInChildren<UploadInputMirror>(true))
                        {
                            log.Add("mirror @ " + AnimationUtility.CalculateTransformPath(m.transform, canvasT));
                            var so = new SerializedObject(m);
                            var it = so.GetIterator();
                            for (bool enter = true; it.NextVisible(enter); enter = false)
                            {
                                if (it.propertyType == SerializedPropertyType.ObjectReference)
                                {
                                    var o = it.objectReferenceValue;
                                    var tr = o is Component c ? c.transform : o is GameObject g ? g.transform : null;
                                    log.Add("  " + it.name + " = " + (tr != null ? AnimationUtility.CalculateTransformPath(tr, canvasT) : (o != null ? o.name : "null")));
                                }
                                else if (it.isArray && it.name == "sourceInputs")
                                    for (int i = 0; i < it.arraySize; i++)
                                    {
                                        var o = it.GetArrayElementAtIndex(i).objectReferenceValue as Component;
                                        log.Add("  sourceInputs[" + i + "] = " + (o != null ? AnimationUtility.CalculateTransformPath(o.transform, canvasT) : "null"));
                                    }
                            }
                        }
                    }
                    else if (cmd == "hangul")
                    {
                        // 다국어가 안 붙은 한글 글자 전수 — 경로 · 글 · 그 글을 코드에서 쥐고 있는 곳(실행 중에 바꿔 넣는지 가늠)
                        var canvasT = Redesign0926Capture.FindMainCanvas(scene).transform;
                        var refs = new Dictionary<UnityEngine.Object, List<string>>();
                        foreach (var rootGo in scene.GetRootGameObjects())
                            foreach (var mb in rootGo.GetComponentsInChildren<MonoBehaviour>(true))
                            {
                                if (mb == null || mb is UnityEngine.UI.Graphic || mb is R0926LocalizedText) continue;
                                var it = new SerializedObject(mb).GetIterator();
                                for (bool enter = true; it.NextVisible(enter); enter = it.propertyType != SerializedPropertyType.ObjectReference)
                                {
                                    if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null) continue;
                                    var o = it.objectReferenceValue;
                                    if (!refs.TryGetValue(o, out var l)) refs[o] = l = new List<string>();
                                    if (l.Count < 3) l.Add(mb.GetType().Name + "." + it.name);
                                }
                            }
                        int n = 0;
                        foreach (var t in canvasT.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                        {
                            if (t.GetComponent<R0926LocalizedText>() != null) continue;
                            bool han = false;
                            foreach (char ch in t.text) if (ch >= '가' && ch <= '힣') { han = true; break; }
                            if (!han) continue;
                            var who = new List<string>();
                            if (refs.TryGetValue(t, out var a)) who.AddRange(a);
                            if (refs.TryGetValue(t.gameObject, out var b)) who.AddRange(b);
                            log.Add((t.gameObject.activeInHierarchy ? "" : "(off) ") + AnimationUtility.CalculateTransformPath(t.transform, canvasT)
                                    + " | " + t.text.Replace("\n", "⏎").Substring(0, Math.Min(40, t.text.Length)) + " | " + string.Join(", ", who));
                            n++;
                        }
                        log.Add("hangul " + n);
                    }
                    else if (cmd.StartsWith("capture:"))
                    {
                        // capture:<dir>:<state,state>  — 드라이브 문자(C:)의 콜론을 피하려고 마지막 콜론으로 자른다
                        string body = cmd.Substring("capture:".Length);
                        int cut = body.LastIndexOf(':');
                        string dir = body.Substring(0, cut);
                        string[] states = body.Substring(cut + 1).Split(',');
                        Redesign0926Capture.CaptureStates(scene, dir, states, log);
                    }
                    else log.Add("unknown: " + cmd);
                }
            }
            catch (Exception e)
            {
                log.Add("ERROR " + e);
            }
            finally
            {
                if (openedHere && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                    if (Array.IndexOf(cmds, "openscene") >= 0 && !EditorApplication.isPlayingOrWillChangePlaymode)
                    {
                        // 컴파일 직후 콜백 안에서 씬을 열면 이후 컴파일이 멈추는 일이 있었다 → 한 박자 뒤에
                        EditorApplication.delayCall += () => EditorSceneManager.OpenScene(DstScene, OpenSceneMode.Single);
                        log.Add("editor scene → " + DstScene + " (곧 열림)");
                    }
                }
                else if (scene.IsValid() && scene.isLoaded && !EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    // 에디터에 0926 이 열려 있던 경우: 캡처가 켜고 끈 흔적(*)까지 저장한 뒤 디스크에서 다시 연다.
                    // 안 그러면 에디터에 "modified externally — Reload?" 창이 떠서 에디터 전체가 멈춘다.
                    try
                    {
                        EditorSceneManager.SaveScene(scene);
                        if (SceneManager.sceneCount == 1)
                            EditorApplication.delayCall += () => EditorSceneManager.OpenScene(DstScene, OpenSceneMode.Single);   // 콜백 밖에서
                        log.Add("editor scene synced");
                    }
                    catch (Exception e) { log.Add("sync 실패 " + e.Message); }
                }
                File.WriteAllLines(ResultPath, log);
            }
        }
    }
}
