using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 우팡 햇빛 미리보기 (12-11) — 장소 큐브(사진)와 3D 모델(견본 강아지)을 햇빛 끔 · 낮 · 해 질 녘 · 밤 · 흐린 낮으로 찍어
/// 프로젝트 Temp/SunPreview/*.png 로 남긴다. 세기 · 방향을 바꿔 볼 때 실기기 없이 먼저 본다. 플레이 중이 아닐 때만.
/// 큐브 사진: Temp/SunPreview/photo.jpg 를 넣어 두면 그것, 없으면 흰 큐브.
/// </summary>
public static class R0926SunPreview
{
    private const int Layer = 31, W = 720, H = 480;
    private static readonly Vector3 At = new Vector3(5000f, 5000f, 5000f);

    [MenuItem("WOOPANG/우팡 햇빛 미리보기 (Temp/SunPreview)")]
    public static async void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogWarning("[SunPreview] 플레이 중에는 찍지 않는다"); return; }
        string outDir = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/SunPreview"));
        Directory.CreateDirectory(outDir);

        var root = new GameObject("SunPreviewRoot") { hideFlags = HideFlags.HideAndDontSave };
        root.transform.position = At;
        GLTFast.GltfImport gltf = null;
        RenderTexture rt = null;
        Texture2D photo = null;
        Material cubeMat = null;
        bool fog = RenderSettings.fog;
        try
        {
            // 장소 큐브 — 실제 큐브 재질(0000_Cube) 사본에 사진
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(cube.GetComponent<Collider>());
            cube.hideFlags = HideFlags.HideAndDontSave;
            cube.transform.SetParent(root.transform, false);
            cube.transform.localPosition = new Vector3(-0.85f, 0.55f, 0f);
            cube.transform.localRotation = Quaternion.Euler(0f, 30f, 0f);
            cubeMat = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/sou/Materials/0000_Cube.mat"));
            string photoPath = Path.Combine(outDir, "photo.jpg");
            if (File.Exists(photoPath))
            {
                photo = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                if (photo.LoadImage(File.ReadAllBytes(photoPath))) cubeMat.SetTexture("_BaseMap", photo);
            }
            cube.GetComponent<MeshRenderer>().sharedMaterial = cubeMat;

            // 3D 모델 — 견본 강아지 GLB 를 앱과 같은 재질 생성기로
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Redesign0926/Meshes/HuntSampleMastiff.bytes");
            if (ta != null && GlbUnlitMaterialGenerator.Instance != null)
            {
                // 에디터(플레이 아님)에선 기본 나눠 읽기 도우미가 DontDestroyOnLoad 를 불러 실패한다 — 한 번에 읽기
                gltf = new GLTFast.GltfImport(deferAgent: new GLTFast.UninterruptedDeferAgent(), materialGenerator: GlbUnlitMaterialGenerator.Instance);
                if (await gltf.Load(ta.bytes))
                {
                    var holder = new GameObject("Model") { hideFlags = HideFlags.HideAndDontSave };
                    holder.transform.SetParent(root.transform, false);
                    await gltf.InstantiateMainSceneAsync(holder.transform);
                    Fit(holder.transform, new Vector3(0.8f, 0f, 0f), 1.15f);
                    holder.transform.localRotation = Quaternion.Euler(0f, 210f, 0f);
                }
            }
            foreach (var t in root.GetComponentsInChildren<Transform>(true)) { t.gameObject.layer = Layer; t.gameObject.hideFlags = HideFlags.HideAndDontSave; }

            var camGo = new GameObject("SunPreviewCam") { hideFlags = HideFlags.HideAndDontSave };
            camGo.transform.SetParent(root.transform, false);
            camGo.transform.localPosition = new Vector3(0f, 1.6f, -3.6f);
            camGo.transform.LookAt(At + new Vector3(0f, 0.5f, 0f));
            var cam = camGo.AddComponent<Camera>();
            cam.cullingMask = 1 << Layer;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.69f, 0.78f);
            cam.fieldOfView = 36f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 50f;
            rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            RenderSettings.fog = false;

            Shot(cam, rt, outDir, "0_off", () => R0926Sun.Off());
            Shot(cam, rt, outDir, "1_day", () => R0926Sun.Apply(45f, false));
            Shot(cam, rt, outDir, "2_golden", () => R0926Sun.Apply(3f, false));
            Shot(cam, rt, outDir, "3_night", () => R0926Sun.Apply(-20f, false));
            Shot(cam, rt, outDir, "4_cloudy", () => R0926Sun.Apply(45f, true));
            Debug.Log("[SunPreview] " + outDir + " 에 5장");
        }
        finally
        {
            RenderSettings.fog = fog;
            R0926Sun.Off();
            Object.DestroyImmediate(root);
            if (rt != null) { rt.Release(); Object.DestroyImmediate(rt); }
            if (photo != null) Object.DestroyImmediate(photo);
            if (cubeMat != null) Object.DestroyImmediate(cubeMat);
            gltf?.Dispose();
        }
    }

    private static void Shot(Camera cam, RenderTexture rt, string dir, string name, System.Action setup)
    {
        setup();
        R0926Sun.AimAt(cam);
        cam.Render();
        var prev = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        RenderTexture.active = prev;
        File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
    }

    // 모델을 키 h 로 맞추고 바닥 가운데를 pos 에
    private static void Fit(Transform t, Vector3 pos, float h)
    {
        var rs = t.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return;
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        float k = b.size.y > 1e-4f ? h / b.size.y : 1f;
        t.localScale *= k;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        t.position += (At + pos) - new Vector3(b.center.x, b.min.y, b.center.z);
    }
}
