using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using UnityEngine;

namespace Redesign0926
{
    /// <summary>
    /// 11-30 하늘 랜드마크 — 대표님 「하늘랜드마크 500m 넘게 보이게 · 사이즈도 적절히 이 경우 크게 · 하늘에 있다는 느낌(명암 · 그림자)」
    /// · 「하늘로 띄우는 로직은 관리자만 — woopangM 버튼 하나로」.
    ///  · skyland : 둘레의 사진 상자 하나를 우팡M 이 띄운 것처럼(sky · 사이즈 50 · 땅 위 약 200m) 앱에 넣는 길(ApplyFreshPlaces)로
    ///              1.5km · 2.9km · 250m 에 두고 — 3D 가 켜져 있는지(거리로 끄는 스크립트 · 거리 필터) · 화면에 보이는 배율 · 누르는 칸 ·
    ///              카메라 가운데로 쏜 광선이 그 상자에 맞는지 · 배분(FilterManager)이 하늘 장소만 500m 밖에서도 3D 로 주는지 ·
    ///              하늘 표시를 끄면(풀에서 다른 장소로) 원래대로 돌아오는지 본다. 명암 · 빛무리 끈 것과 켠 것을 나란히 찍는다.
    /// 운영 서버에 쓰지 않는다 — 고친 값은 편집기 안에서만이고 끝나면 원래 값으로 되돌린다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanSkyLandmark()
        {
            const System.Reflection.BindingFlags PF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            const double UserLat = 36.6361, UserLon = 126.8280;   // CustomARGeospatialCreatorAnchor.EditorPlace 의 편집기 사용자 자리
            var privateNames = new HashSet<string> { "집", "우팡이네집", "엄빠집", "우팡이똥샷", "우팡이똥꼬샷" };
            Func<PlaceData, PlaceData> copy = pd => (PlaceData)typeof(object).GetMethod("MemberwiseClone", PF).Invoke(pd, null);
            Func<GameObject, Transform> boxOf = g => g != null ? g.GetComponentInChildren<DoubleTap3D>(true)?.transform : null;

            int id = -1, applied = -1;
            GameObject go = null;
            Transform box = null;
            BoxCollider col = null;
            Vector3 colWas = Vector3.zero, rootScaleWas = Vector3.one;
            PlaceData orig = null;
            R0926SkyLandmark sky = null;
            Func<Vector3> center = () => box.TransformPoint(box.GetComponent<MeshFilter>().sharedMesh.bounds.center);
            Func<float> edge = () => box.GetComponent<MeshFilter>().sharedMesh.bounds.size.y * Mathf.Abs(box.lossyScale.y);
            Func<bool> shown = () => go.activeInHierarchy && box.GetComponent<MeshRenderer>().enabled;
            Action<double, bool> place = (meters, on) =>
            {
                var p = copy(orig);
                p.sky = on;
                if (on)
                {
                    p.model_scale = 50f;
                    p.latitude = UserLat + meters / 111319.9;   // 북쪽으로
                    p.longitude = UserLon;
                    p.altitude = orig.altitude + 151.0;   // 우팡M 버튼과 같은 식 — 상자 가운데가 땅 위 약 200m
                }
                applied = DataManager.Instance.ApplyFreshPlaces(new List<PlaceData> { p });
            };
            Action aim = () =>
            {
                var cam = Camera.main;
                if (cam == null || box == null) return;
                foreach (var bh in cam.GetComponents<Behaviour>()) if (bh.GetType().Name.Contains("PoseDriver")) bh.enabled = false;
                cam.transform.rotation = Quaternion.LookRotation(center() - cam.transform.position, Vector3.up);
            };
            Func<string> state = () =>
            {
                var cam = Camera.main;
                float d = Vector3.Distance(cam.transform.position, center());
                float deg = 2f * Mathf.Atan(edge() * 0.5f / d) * Mathf.Rad2Deg;
                return $"거리 {d:0}m · 한 변 {edge():0}m · 실제 각도 {deg:0.0}° · 그리는 배율 {sky.LastBoost:0.00} · 누르는 칸 {col.size.x / Mathf.Max(colWas.x, 1e-6f):0.00}배";
            };
            Func<bool> rayHits = () =>
            {
                var cam = Camera.main;
                Physics.SyncTransforms();
                var hits = Physics.RaycastAll(cam.transform.position, (center() - cam.transform.position).normalized, Mathf.Infinity);
                foreach (var h in hits) if (h.collider == col) return true;
                return false;
            };

            Do(() => { Backdrop("bg_sky.png"); DeviceFov(); });
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Wait(() =>
            {
                var dm = DataManager.Instance;
                if (dm?.GetSpawnedObjects() == null) return false;
                foreach (var kv in dm.GetSpawnedObjects())
                {
                    if (kv.Value == null || !kv.Value.activeInHierarchy || boxOf(kv.Value) == null || boxOf(kv.Value) == kv.Value.transform) continue;
                    if (!dm.GetPlaceDataMap().TryGetValue(kv.Key, out var pd) || pd.model_type == "custom" || privateNames.Contains(pd.name?.Trim() ?? "")) continue;
                    if (boxOf(kv.Value).GetComponent<BoxCollider>() == null || boxOf(kv.Value).GetComponent<MeshFilter>() == null) continue;
                    id = kv.Key; go = kv.Value; orig = pd; box = boxOf(go); col = box.GetComponent<BoxCollider>();
                    return true;
                }
                return false;
            }, 40f, "우팡 장소 사진 상자");
            Sleep(1f);
            Do(() =>
            {
                colWas = col.size;
                rootScaleWas = go.transform.localScale;
                sky = go.GetComponent<R0926SkyLandmark>();
                log.Add($"  장소 {id} · 사이즈 {orig.model_scale:0.##} · 하늘 부품 {(sky != null ? (sky.enabled ? "켜짐" : "꺼진 채 붙어 있음") : "없음")}");
                foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude)) if (t.transform.root != go.transform.root) t.gameObject.SetActive(false);
                HideAddressLine();
            });
            Check(() => sky != null && !sky.enabled, "사진 상자 프리팹에 하늘 부품이 꺼진 채 붙어 있다 (보통 장소는 그대로)");

            // 1) 1.5km — 예전엔 500m 밖이라 3D 가 꺼졌다
            Do(() => place(1500, true));
            Sleep(1.6f);   // DistanceBasedVisibility 0.5초 · 처음 나타나는 중
            Do(() => { sky = go.GetComponent<R0926SkyLandmark>(); DataManager.Instance.UpdateDistanceFilter(500f, (float)UserLat, (float)UserLon); aim(); });
            Sleep(1.2f);
            Do(() => log.Add("  1.5km: " + state()));
            Check(() => applied == 1 && sky != null && sky.enabled, "우팡M 하늘 표시(sky) → 하늘 부품이 켜진다");
            Check(() => shown(), "1.5km 에서도 3D 가 켜져 있다 (거리 필터 500m · 거리로 끄는 스크립트를 넘는다)");
            Check(() => sky.LastBoost > 1.5f && Mathf.Abs(col.size.x / colWas.x - sky.LastBoost) < 0.05f * sky.LastBoost,
                "1.5km — 최소 각도까지 키워 그린다 · 누르는 칸도 같은 배율");
            Check(() => rayHits(), "1.5km — 화면 가운데(상자 쪽)로 누르면 그 상자에 맞는다");
            Check(() => GameObject.Find("SkyHalo0926") != null, "빛무리가 만들어졌다");
            float shadeWas = 1f, haloWas = 0f;
            Do(() =>
            {
                var t = typeof(R0926SkyLandmark);
                shadeWas = (float)t.GetField("shade", PF).GetValue(sky);
                haloWas = (float)t.GetField("haloSize", PF).GetValue(sky);
                t.GetField("shade", PF).SetValue(sky, 0f);
                t.GetField("haloSize", PF).SetValue(sky, 0f);
            });
            Sleep(0.4f);
            Shot("skyland_1500m_plain");   // 명암 · 빛무리 없이 (비교용)
            Do(() =>
            {
                var t = typeof(R0926SkyLandmark);
                t.GetField("shade", PF).SetValue(sky, shadeWas);
                t.GetField("haloSize", PF).SetValue(sky, haloWas);
            });
            Sleep(0.4f);
            Shot("skyland_1500m");

            // 2) 2.9km — 하늘 반경(3km) 끝
            Do(() => place(2900, true));
            Sleep(1.2f);
            Do(() => { DataManager.Instance.UpdateDistanceFilter(500f, (float)UserLat, (float)UserLon); aim(); });
            Sleep(1.0f);
            Do(() => log.Add("  2.9km: " + state()));
            Check(() => shown() && sky.LastBoost > 2.5f, "2.9km 에서도 보이고 더 키워 그린다 (달처럼 일정 크기 아래로 안 작아짐)");
            Check(() => rayHits(), "2.9km — 누르면 그 상자에 맞는다");
            Shot("skyland_2900m");

            // 3) 250m — 가까우면 실제 크기 그대로
            Do(() => place(250, true));
            Sleep(1.2f);
            Do(aim);
            Sleep(1.0f);
            Do(() => log.Add("  250m: " + state()));
            Check(() => shown() && Mathf.Abs(sky.LastBoost - 1f) < 0.001f && Mathf.Abs(col.size.x / colWas.x - 1f) < 0.001f,
                "250m — 실제 크기 그대로 그린다 (배율 1 · 누르는 칸도 그대로)");
            Check(() => (go.transform.localScale - rootScaleWas).sqrMagnitude < 1e-8f, "그리는 동안만 당기고 되돌린다 — 다른 코드가 보는 크기는 그대로");
            Shot("skyland_250m");

            // 4) 원래 장소로 (풀에서 다른 장소로 다시 쓰이는 것과 같은 길) — 하늘 부품 꺼짐 · 누르는 칸 원래대로
            Do(() => place(0, false));
            Sleep(0.8f);
            Check(() => applied == 1 && !sky.enabled && (col.size - colWas).sqrMagnitude < 1e-8f && GameObject.Find("SkyHalo0926") is var h && (h == null || !h.GetComponent<MeshRenderer>().enabled),
                "하늘 표시를 끄면 부품이 꺼지고 누르는 칸 · 빛무리도 원래대로");

            // 5) 배분 (맨 끝 — 배분을 다시 돌리면 시험한 오브젝트가 풀로 돌아간다) — 하늘 장소만 500m 밖에서도 3D 로 (거리 밀어 주기와 따로) · 끄면 보통 규칙
            Do(() =>
            {
                var fm = UnityEngine.Object.FindAnyObjectByType<FilterManager>();
                var cache = typeof(DataManager).GetField("lightCache", PF).GetValue(DataManager.Instance) as List<CachedPlaceData>;
                var full = typeof(FilterManager).GetField("currentFullAllocations", PF);
                var core = typeof(FilterManager).GetMethod("AllocateObjectsCore", PF);
                CachedPlaceData c = cache?.Find(x => x.uniqueId == "dm_" + id);
                if (fm == null || c == null) { log.Add("  배분 시험 못 함 — 캐시에 장소 없음"); return; }
                double la = c.latitude, lo = c.longitude;
                bool sk = c.sky;
                c.latitude = UserLat + 2000 / 111319.9; c.longitude = UserLon;
                c.sky = true;
                core.Invoke(fm, new object[] { (float)UserLat, (float)UserLon });
                bool on = ((HashSet<string>)full.GetValue(fm)).Contains(c.uniqueId);
                c.sky = false;
                core.Invoke(fm, new object[] { (float)UserLat, (float)UserLon });
                bool off = ((HashSet<string>)full.GetValue(fm)).Contains(c.uniqueId);
                c.latitude = la; c.longitude = lo; c.sky = sk;
                core.Invoke(fm, new object[] { (float)UserLat, (float)UserLon });
                log.Add($"  배분 2km: 하늘 표시 → 3D {(on ? "예" : "아니오")} · 표시 없음 → 3D {(off ? "예" : "아니오")}");
                skyAllocOk = on && !off;
            });
            Check(() => skyAllocOk, "배분 — 2km 하늘 장소는 3D · 같은 자리 보통 장소는 3D 아님 (500m 밖)");
        }

        private static bool skyAllocOk;
    }

    /// <summary>
    /// 12-07 하늘 랜드마크 「올려다보는」 캡처 — 대표님 「하늘 바라보는 느낌으로 캡쳐해서 보내줘」.
    ///  · 4번째 줄 = 운영 서버 /locations_detail 응답 JSON 파일 (실제 올린 장소 그대로 — 이름 · 대표 사진 · 사이즈 · sky).
    ///  · 둘레의 사진 상자 하나에 그 장소의 값을 넣고(ApplyFreshPlaces — 앱이 새 값을 받을 때와 같은 길) 편집기 사용자 자리에서
    ///    북동쪽 250m · 600m · 1.5km 에 두고, 땅 위 약 200m(우팡M 하늘 버튼과 같은 식)로 띄워 카메라를 올려 찍는다.
    /// 운영 서버에 쓰지 않는다 — 사진만 받아 온다. 고친 값은 편집기 안에서만이고 끝나면 원래 장소로 되돌린다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static string skyShotJson;

        private static void PlanSkyShot()
        {
            const System.Reflection.BindingFlags PF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            const double UserLat = 36.6361, UserLon = 126.8280;   // CustomARGeospatialCreatorAnchor.EditorPlace 의 편집기 사용자 자리
            const double Bearing = 32.0;                           // 북동쪽 — 상자 두 옆면과 밑면이 함께 보이게
            var privateNames = new HashSet<string> { "집", "우팡이네집", "엄빠집", "우팡이똥샷", "우팡이똥꼬샷" };
            Func<PlaceData, PlaceData> copy = pd => (PlaceData)typeof(object).GetMethod("MemberwiseClone", PF).Invoke(pd, null);
            Func<GameObject, Transform> boxOf = g => g != null ? g.GetComponentInChildren<DoubleTap3D>(true)?.transform : null;

            PlaceData real = null;
            int id = -1, applied = -1;
            GameObject go = null;
            Transform box = null;
            PlaceData orig = null;
            R0926SkyLandmark sky = null;
            Func<Vector3> center = () => box.TransformPoint(box.GetComponent<MeshFilter>().sharedMesh.bounds.center);
            Action<double> place = meters =>
            {
                var p = copy(real);
                p.id = orig.id;
                p.sky = true;
                double r = Bearing * Math.PI / 180.0;
                p.latitude = UserLat + meters * Math.Cos(r) / 111319.9;
                p.longitude = UserLon + meters * Math.Sin(r) / (111319.9 * Math.Cos(UserLat * Math.PI / 180.0));
                p.altitude = orig.altitude + (real.altitude - GroundOf(real));   // 땅 위 높이는 실제 장소와 같게
                applied = DataManager.Instance.ApplyFreshPlaces(new List<PlaceData> { p });
            };
            Action aim = () =>
            {
                var cam = Camera.main;
                if (cam == null || box == null) return;
                foreach (var bh in cam.GetComponents<Behaviour>()) if (bh.GetType().Name.Contains("PoseDriver")) bh.enabled = false;
                var look = Quaternion.LookRotation(center() - cam.transform.position, Vector3.up);
                cam.transform.rotation = look * Quaternion.Euler(6f, 0f, 0f);   // 상자가 화면 가운데보다 조금 위에 — 고개를 든 느낌
            };
            Func<string> state = () =>
            {
                var cam = Camera.main;
                Vector3 d = center() - cam.transform.position;
                float elev = Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
                return $"거리 {d.magnitude:0}m · 올려다보는 각도 {elev:0}° · 그리는 배율 {(sky != null ? sky.LastBoost : 0f):0.00}";
            };
            Func<bool> photoLoaded = () =>
            {
                var idc = go.GetComponentInChildren<ImageDisplayController>(true);
                if (idc == null) return false;
                var t = typeof(ImageDisplayController);
                return t.GetField("baseMapTexture", PF)?.GetValue(idc) is Texture2D tex && tex != null
                    && (t.GetField("baseMapUrl", PF)?.GetValue(idc) as string ?? "").Contains(real.main_photo.Replace("\\", "/"));
            };

            Do(() =>
            {
                real = JsonConvert.DeserializeObject<List<PlaceData>>(File.ReadAllText(skyShotJson))[0];
                log.Add($"  실제 장소 {real.id} 「{real.name}」 · 사이즈 {real.model_scale:0.##} · 고도 {real.altitude:0.#} · sky {real.sky}");
                Backdrop("bg_sky.png");
                DeviceFov();
            });
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Wait(() =>
            {
                var dm = DataManager.Instance;
                if (dm?.GetSpawnedObjects() == null) return false;
                foreach (var kv in dm.GetSpawnedObjects())
                {
                    if (kv.Value == null || !kv.Value.activeInHierarchy || boxOf(kv.Value) == null || boxOf(kv.Value) == kv.Value.transform) continue;
                    if (!dm.GetPlaceDataMap().TryGetValue(kv.Key, out var pd) || pd.model_type == "custom" || privateNames.Contains(pd.name?.Trim() ?? "")) continue;
                    if (boxOf(kv.Value).GetComponent<MeshFilter>() == null) continue;
                    id = kv.Key; go = kv.Value; orig = pd; box = boxOf(go);
                    return true;
                }
                return false;
            }, 40f, "우팡 장소 사진 상자");
            Sleep(1f);
            Do(() =>
            {
                foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude)) if (t.transform.root != go.transform.root) t.gameObject.SetActive(false);
                HideAddressLine();
                place(600);
            });
            Wait(photoLoaded, 20f, "대표 사진 받음");

            foreach (var m in new[] { 250.0, 600.0, 1500.0 })
            {
                double meters = m;
                Do(() => place(meters));
                Sleep(1.6f);
                Do(() => { sky = go.GetComponent<R0926SkyLandmark>(); DataManager.Instance.UpdateDistanceFilter(500f, (float)UserLat, (float)UserLon); aim(); });
                Sleep(1.2f);
                Do(aim);
                Sleep(0.4f);
                Do(() => log.Add($"  {meters:0}m: " + state()));
                Check(() => go.activeInHierarchy && box.GetComponent<MeshRenderer>().enabled && sky != null && sky.enabled, $"{meters:0}m — 하늘 상자가 보인다");
                Shot($"skyshot_{meters:0}m");
            }

            Do(() => DataManager.Instance.ApplyFreshPlaces(new List<PlaceData> { orig }));
        }

        // 실제 장소의 땅 높이 — 우팡M 하늘 버튼 식(고도 = 땅 + 200 − 사이즈 + 1)을 거꾸로
        private static double GroundOf(PlaceData p) => p.sky ? p.altitude - (200.0 - p.model_scale + 1.0) : p.altitude;
    }
}
