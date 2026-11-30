using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Redesign0926
{
    /// <summary>
    /// 하늘 랜드마크 (11-30) — 장면 밖 자산만 맞춘다 (없을 때만 만들고, 있으면 건드리지 않는다):
    ///  · Resources/R0926SkyHalo.mat — 빛무리 재질 (R0926SkyHalo 셰이더 · 빌드에 들어가게 Resources)
    ///  · Prefab/0000_Cube.prefab 맨 위에 R0926SkyLandmark (꺼진 채) + 빛무리 재질 연결 — DataManager 가 하늘 장소에만 켠다.
    ///    다른 모양(3D 장소 등)은 하늘 장소가 되면 런타임에 붙인다 (재질은 Resources 에서).
    /// 크기 · 각도 · 명암은 프리팹의 R0926SkyLandmark Inspector.
    /// </summary>
    [InitializeOnLoad]
    public static class Redesign0926SkyLandmarkSetup
    {
        private const string HaloShader = "Universal Render Pipeline/R0926SkyHalo";
        private const string HaloPath = "Assets/Redesign0926/Resources/R0926SkyHalo.mat";
        private const string CubePath = "Assets/Prefab/0000_Cube.prefab";

        static Redesign0926SkyLandmarkSetup()
        {
            EditorApplication.update += Poll;   // delayCall 은 에디터가 백그라운드일 때 돌지 않는다 (Redesign0926Tool 과 같은 방식)
        }

        [DidReloadScripts]
        private static void OnReload() => Run(true);   // 리로드 직후엔 isUpdating 이 켜져 있어도 자산을 만들 수 있다 (Redesign0926Tool 과 같은 방식)

        private static double nextPoll;
        private static bool done;

        private static void Poll()
        {
            if (done) { EditorApplication.update -= Poll; return; }
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 3.0;
            Run(false);
        }

        private static void Run(bool reload)
        {
            if (done || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (!reload && EditorApplication.isUpdating) return;
            var mat = EnsureHalo();
            EnsureCube(mat);
            done = mat != null;   // 셰이더를 아직 못 읽었으면 다음 번에 다시
        }

        private static Material EnsureHalo()
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(HaloPath);
            if (mat != null) return mat;
            var sh = Shader.Find(HaloShader);
            if (sh == null) return null;   // 셰이더를 아직 못 읽음 — 다음 컴파일 뒤에
            mat = new Material(sh) { name = "R0926SkyHalo" };
            AssetDatabase.CreateAsset(mat, HaloPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[Redesign0926] 하늘 랜드마크 빛무리 재질 만듦 — " + HaloPath);
            return mat;
        }

        private static void EnsureCube(Material halo)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CubePath);
            if (asset == null) return;
            var have = asset.GetComponent<R0926SkyLandmark>();
            if (have != null && (halo == null || new SerializedObject(have).FindProperty("haloMaterial").objectReferenceValue != null)) return;

            var root = PrefabUtility.LoadPrefabContents(CubePath);
            try
            {
                var sky = root.GetComponent<R0926SkyLandmark>();
                if (sky == null)
                {
                    sky = root.AddComponent<R0926SkyLandmark>();
                    sky.enabled = false;   // 하늘 장소에만 DataManager 가 켠다
                }
                if (halo != null)
                {
                    var so = new SerializedObject(sky);
                    so.FindProperty("haloMaterial").objectReferenceValue = halo;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                PrefabUtility.SaveAsPrefabAsset(root, CubePath);
                Debug.Log("[Redesign0926] 0000_Cube 프리팹에 하늘 랜드마크(R0926SkyLandmark · 꺼진 채) 연결");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }
    }
}
