using UnityEditor;
#if UNITY_ANDROID
using UnityEditor.Android;
#endif
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEngine;

// 우팡 앱 아이콘 — 12-05 대표님 「로고 파비콘은 C안으로 하자」 (해질녘 우주 + 검정 티베탄마스티프 + 왼쪽 위 빛).
// 기본(iOS · 모든 크기) = 꽉 찬 네모, 안드로이드 = 적응형(바탕 우주 / 앞 강아지). (Unity 6 은 둥근 · 예전형 아이콘을 쓰지 않는다)
// 에디터가 켜지거나 스크립트 컴파일이 끝나면 저절로 확인해, 다르면 맞춘다(메뉴로 손으로 돌리지 않는다 — docs/claude/unity-app.md).
// 그림 원본 · 다시 그리는 법: C:\woopang-app\mockups\우팡로고_1205\최종_C (woopang_logo_c_build.py).
// 예전 아이콘(Assets/sou/UI/logo/우팡_확대.png)은 앱 안 관리자 프로필 그림으로도 쓰여 그대로 둔다.
// 안드로이드 적응형 부분은 #if UNITY_ANDROID 안 — AndroidPlatformIconKind 는 Android Build Support 모듈에만 있어
// 그 모듈이 없는 맥(iOS 빌드)에서 컴파일이 깨졌다(12-06 iOS 1.2.80). 안드로이드로 빌드하는 Windows 에디터에선 그대로 맞춘다.
[InitializeOnLoad]
public static class WoopangAppIconSetup
{
    const string Dir = "Assets/sou/UI/logo/AppIcon_C/";
    const string Full = Dir + "woopang_icon_c.png";
    const string AdaptiveBg = Dir + "woopang_icon_c_adaptive_bg.png";
    const string AdaptiveFg = Dir + "woopang_icon_c_adaptive_fg.png";

    static WoopangAppIconSetup() => EditorApplication.delayCall += ApplyIfNeeded;

    [DidReloadScripts]
    static void OnScriptsReloaded() => EditorApplication.delayCall += ApplyIfNeeded;

    static void ApplyIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.playModeStateChanged -= OnPlayMode;
            EditorApplication.playModeStateChanged += OnPlayMode;
            Debug.Log("[WoopangAppIcon] 플레이 중 — 플레이를 끝내면 아이콘을 맞춘다");
            return;
        }
        if (EditorApplication.isUpdating || EditorApplication.isCompiling)
        {
            EditorApplication.delayCall += ApplyIfNeeded;
            return;
        }

        Prepare(Full, false);
        Prepare(AdaptiveBg, false);
        Prepare(AdaptiveFg, true);

        var full = Load(Full);
        var bg = Load(AdaptiveBg);
        var fg = Load(AdaptiveFg);
        if (full == null || bg == null || fg == null)
            return;

        var current = PlayerSettings.GetIcons(NamedBuildTarget.Unknown, IconKind.Any);
        bool fullOk = current.Length > 0 && current[0] == full;
#if UNITY_ANDROID
        var android = NamedBuildTarget.Android;
        var adaptive = PlayerSettings.GetPlatformIcons(android, AndroidPlatformIconKind.Adaptive);
        bool adaptiveOk = AllSet(adaptive, bg, fg);
#else
        bool adaptiveOk = true;
#endif
        if (fullOk && adaptiveOk)
            return;

        if (!fullOk) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Any);
        string done = fullOk ? "" : "기본 1";
#if UNITY_ANDROID
        if (!adaptiveOk)
        {
            foreach (var icon in adaptive) icon.SetTextures(bg, fg);
            PlayerSettings.SetPlatformIcons(android, AndroidPlatformIconKind.Adaptive, adaptive);
            done += (done.Length > 0 ? " · " : "") + $"안드로이드 적응형 {adaptive.Length}";
        }
#endif
        AssetDatabase.SaveAssets();
        Debug.Log($"[WoopangAppIcon] C안 적용 — {done}");
    }

    static void OnPlayMode(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.EnteredEditMode) return;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorApplication.delayCall += ApplyIfNeeded;
    }

    static bool AllSet(PlatformIcon[] icons, params Texture2D[] layers)
    {
        foreach (var icon in icons)
        {
            var tex = icon.GetTextures();
            if (tex.Length < layers.Length) return false;
            for (int i = 0; i < layers.Length; i++)
                if (tex[i] != layers[i]) return false;
        }
        return icons.Length > 0;
    }

    static void Prepare(string path, bool alpha)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter ti))
        {
            Debug.LogError($"[WoopangAppIcon] 그림 없음: {path}");
            return;
        }
        bool changed = ti.textureType != TextureImporterType.Default || ti.mipmapEnabled || ti.alphaIsTransparency != alpha
                       || ti.textureCompression != TextureImporterCompression.Uncompressed || ti.maxTextureSize != 1024
                       || ti.npotScale != TextureImporterNPOTScale.None;
        if (!changed) return;
        ti.textureType = TextureImporterType.Default;
        ti.mipmapEnabled = false;
        ti.alphaIsTransparency = alpha;
        ti.textureCompression = TextureImporterCompression.Uncompressed;
        ti.maxTextureSize = 1024;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.SaveAndReimport();
    }

    static Texture2D Load(string path)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) Debug.LogError($"[WoopangAppIcon] 불러오지 못함: {path}");
        return tex;
    }
}
