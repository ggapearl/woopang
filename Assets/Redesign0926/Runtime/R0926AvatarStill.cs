using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// 하단 탭 프로필 칸의 3D 모델 모습 — 12-03 대표님 「하단탭 프로필에 있는 아이디는 보이지 않도록 … 그냥 사진만 있고(3D모델일 경우 모델이 있고) … 프로필이 크게」.
/// 늘 떠 있는 칸이라 모델을 계속 돌리지 않고, 한 번 찍은 정지 사진(R0926ModelSnapshot · 바탕 투명)을 띄운다.
///  · 찍은 사진은 기기에 둔다 (모델 주소마다 한 장) — 다음에 켤 땐 모델을 받지 않고 바로 뜬다. 모델을 바꾸면 주소가 바뀌어 새로 찍는다
///  · 받는 동안 · 못 찍으면 칸을 비워 둔다 — 밑의 사진이 보인다
/// </summary>
public class R0926AvatarStill : MonoBehaviour
{
    [SerializeField] private RawImage view;
    [Tooltip("모델 뒤 바탕 — 사진을 가린다")]
    [SerializeField] private Graphic backdrop;
    [Tooltip("찍는 크기 (px)")]
    [SerializeField] private int side = 256;

    private const string Folder = "avatar_still";
    private string url = "";
    private Texture2D tex;
    private Coroutine loading;

    /// <summary>모델 모습이 떠 있다</summary>
    public bool Showing { get; private set; }

    /// <summary>이 모델의 모습을 띄운다 — 빈 값이면 치운다 (사진이 보인다)</summary>
    public void Show(string modelUrl)
    {
        modelUrl = modelUrl ?? "";
        if (modelUrl == url && (Showing || loading != null)) return;
        Clear();
        url = modelUrl;
        if (url.Length > 0 && isActiveAndEnabled) loading = StartCoroutine(Load(url));
    }

    private void OnEnable()
    {
        if (url.Length > 0 && !Showing && loading == null) loading = StartCoroutine(Load(url));
    }

    private void OnDisable()
    {
        if (loading != null) { StopCoroutine(loading); loading = null; }   // 다시 켜지면 이어서 받는다
    }

    private void OnDestroy()
    {
        if (tex != null) Destroy(tex);
    }

    private void Clear()
    {
        if (loading != null) { StopCoroutine(loading); loading = null; }
        Showing = false;
        if (view != null) { view.enabled = false; view.texture = null; }
        if (backdrop != null) backdrop.enabled = false;
        if (tex != null) { Destroy(tex); tex = null; }
    }

    private IEnumerator Load(string modelUrl)
    {
        string dir = Path.Combine(Application.persistentDataPath, Folder);
        string path = Path.Combine(dir, Hash128.Compute(modelUrl) + "_" + side + ".png");
        byte[] png = null;
        try { if (File.Exists(path)) png = File.ReadAllBytes(path); } catch (Exception) { png = null; }
        if (png == null)
        {
            byte[] glb = null;
#if UNITY_EDITOR
            if (EditorGlb != null) { yield return null; glb = EditorGlb(modelUrl); }
            else
#endif
            using (var req = UnityWebRequest.Get(modelUrl))
            {
                req.timeout = 30;
                yield return req.SendWebRequest();
                if (req.result == UnityWebRequest.Result.Success) glb = req.downloadHandler.data;
            }
            if (glb != null && glb.Length >= 12) yield return R0926ModelSnapshot.Capture(glb, side, p => png = p);
            if (png == null) { loading = null; yield break; }
            try
            {
                // 한 사람 것만 둔다 — 예전 모델 사진은 지운다
                if (Directory.Exists(dir)) foreach (var f in Directory.GetFiles(dir, "*.png")) File.Delete(f);
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(path, png);
            }
            catch (Exception) { }
        }
        loading = null;
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!t.LoadImage(png)) { Destroy(t); yield break; }
        t.wrapMode = TextureWrapMode.Clamp;
        tex = t;
        if (backdrop != null) backdrop.enabled = true;
        if (view != null) { view.texture = t; view.enabled = true; }
        Showing = true;
    }

#if UNITY_EDITOR
    /// <summary>플레이 시험 — 모델 받기 대신 (주소 → GLB 바이트)</summary>
    public static Func<string, byte[]> EditorGlb;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void EditorReset() { EditorGlb = null; }
#endif
}
