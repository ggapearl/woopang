using System;
using System.Globalization;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「친구 보이는 동그라미 오브젝트 지금 만약 2m 지름의 원이라면 1m 로 사이즈를 줄여줘. 프로필 glb 파일의 경우에도 적당히 최대 높이를 1.2m 로 정해서
        //  너무 크지 않게 보이도록 해야할 것 같아」 — AR 사람 원 지름 1m (예전 약 2.16m) · 3D 프로필 모델의 가장 긴 변 1.2m (사람 모양이면 키). 핀치 줌은 그대로 곱한다.
        //  모델은 GLB 대신 기본 도형으로 — P2PUserInfo.EditorShowModel 이 불러온 뒤와 같은 맞춤 길을 탄다. 시험 서버 없이
        private static void PlanPersonDisc()
        {
            const string Dead = "http://127.0.0.1:9";
            const string Id = "pd_one";
            const float Dist = 5f;
            var inv = CultureInfo.InvariantCulture;
            P2PManager pm = null;
            ARObjectZoomController zc = null;
            P2PUserInfo info = null, tplInfo = null;
            GameObject tall = null, wide = null;
            var filterWas = UserFilterMode.All;
            var discField = typeof(P2PUserInfo).GetField("discM", BindingFlags.NonPublic | BindingFlags.Instance);

            float Zoom() => zc != null ? zc.GetZoomLevel() : 1f;
            // 사진 원 지름 (m) — 시험이 따로 잰다: 판 폭 × 셰이더 반지름(UV) × 2 × 실제 크기
            float DiscWorld()
            {
                float w = info.GetComponent<MeshFilter>().sharedMesh.bounds.size.x;
                float r = info.GetComponent<MeshRenderer>().sharedMaterial.GetFloat("_Radius");
                return 2f * r * w * info.transform.lossyScale.x;
            }
            // 화면에서 원 지름 (px) — 원 가운데 좌우 끝을 화면으로
            float DiscPx()
            {
                var cam = Camera.main;
                Vector3 c = info.transform.position, side = cam.transform.right * (DiscWorld() * 0.5f);
                return Vector3.Distance(cam.WorldToScreenPoint(c - side), cam.WorldToScreenPoint(c + side));
            }
            // 모델의 실제 변 길이 (m) — 원(Cube)의 좌우 · 위아래 · 앞뒤 축으로. 메시 경계 여덟 꼭짓점을 월드로
            Vector3 Sides(GameObject model)
            {
                Vector3[] ax = { info.transform.right, info.transform.up, info.transform.forward };
                var lo = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
                var hi = -lo;
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>())
                {
                    var b = mf.sharedMesh.bounds;
                    for (int i = 0; i < 8; i++)
                    {
                        var p = mf.transform.TransformPoint(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                        for (int k = 0; k < 3; k++) { float d = Vector3.Dot(p, ax[k].normalized); lo[k] = Mathf.Min(lo[k], d); hi[k] = Mathf.Max(hi[k], d); }
                    }
                }
                return hi - lo;
            }
            Bounds WorldBounds(GameObject model)
            {
                var rs = model.GetComponentsInChildren<Renderer>();
                var b = rs[0].bounds;
                foreach (var r in rs) b.Encapsulate(r.bounds);
                return b;
            }
            // 기본 도형 모델 — 뿌리(크기 1) 밑에 늘인 도형 하나. 누르기 칸은 사람 오브젝트 것을 쓰니 도형 콜라이더는 뗀다
            GameObject Model(string name, PrimitiveType type, Vector3 scale, Color color)
            {
                var root = new GameObject(name);
                var g = GameObject.CreatePrimitive(type);
                UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
                g.transform.SetParent(root.transform, false);
                g.transform.localScale = scale;
                var mr = g.GetComponent<MeshRenderer>();
                mr.material.color = color;
                return root;
            }
            string V3(Vector3 v) => v.x.ToString("0.000", inv) + " × " + v.y.ToString("0.000", inv) + " × " + v.z.ToString("0.000", inv);

            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Sleep(0.6f);
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Sleep(0.4f);
            Do(InputSystemRelease);
            Wait(() => P2PManager.Instance != null && VirtualLocation.Instance != null && Camera.main != null, 20f, "근처 사람 · 가상 위치 · 카메라 준비");
            Do(() =>
            {
                pm = P2PManager.Instance;
                P2PManager.EditorBase = Dead;
                R0926FriendsMap.EditorBase = Dead;
                R0926HuntApi.EditorBase = Dead;
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                pm.RemoveTestUserAvatar("3");
                zc = UnityEngine.Object.FindAnyObjectByType<ARObjectZoomController>(FindObjectsInactive.Include);
                filterWas = pm.GetUserFilterMode();
                if (filterWas != UserFilterMode.All) pm.SetUserFilterMode(UserFilterMode.All);   // 플레이 동안만 (저장값은 그대로)
                var tpl = new SerializedObject(pm).FindProperty("userAvatarPrefab").objectReferenceValue as GameObject;
                tplInfo = tpl != null ? tpl.GetComponentInChildren<P2PUserInfo>(true) : null;
                AimCamera(0f, 0f);
                // 카메라 앞 5m
                Vector3 f = Camera.main.transform.forward;
                f.y = 0f;
                f = f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
                double la = VirtualLocation.Instance.Latitude + f.z * Dist / 111320.0;
                double lo = VirtualLocation.Instance.Longitude + f.x * Dist / (111320.0 * Math.Cos(VirtualLocation.Instance.Latitude * Math.PI / 180.0));
                pm.InjectTestUsersData(string.Format(inv,
                    "{{\"users\":[{{\"user_id\":\"{0}\",\"username\":\"{0}\",\"latitude\":{1:0.0000000},\"longitude\":{2:0.0000000},\"altitude\":0,\"avatar_url\":\"\",\"avatar_glb_url\":\"\",\"distance\":{3:0.0}}}]}}", Id, la, lo, Dist));
            });
            Sleep(0.8f);
            Do(() =>
            {
                var av = pm.GetActiveAvatars();
                info = av != null && av.TryGetValue(Id, out var go) && go != null && go.activeInHierarchy ? go.GetComponentInChildren<P2PUserInfo>() : null;
            });
            Check(() => info != null && tplInfo != null, "준비: 카메라 앞 5m 에 근처 사람 하나 (P2P_Avatar 템플릿의 사진 원)");

            // 1) Inspector 칸 — m 단위 · 기본값
            Check(() =>
            {
                var so = new SerializedObject(tplInfo);
                var d = so.FindProperty("discM");
                var m = so.FindProperty("modelMaxM");
                log.Add($"  템플릿 Inspector: 원 지름 {(d != null ? d.floatValue.ToString("0.00", inv) : "없음")}m · 모델 가장 긴 변 {(m != null ? m.floatValue.ToString("0.00", inv) : "없음")}m · 옛 칸 modelSize {(so.FindProperty("modelSize") != null ? "남음" : "없음")}");
                return d != null && Mathf.Approximately(d.floatValue, 1f) && m != null && Mathf.Approximately(m.floatValue, 1.2f) && so.FindProperty("modelSize") == null;
            }, "Inspector — 사진 원 지름 1m · 3D 모델 가장 긴 변 1.2m (m 단위 칸 · 예전 칸 modelSize 는 없앰)");

            // 2) 사진 원 지름
            Do(() =>
            {
                var root = info.transform.parent;
                log.Add($"  줌 {Zoom().ToString("0.00", inv)}배 · 뿌리 크기 {root.localScale.x.ToString("0.000", inv)} (예전엔 템플릿 {tplInfo.transform.parent.localScale.x.ToString("0", inv)} 그대로) · 판 {info.transform.localScale.x.ToString("0.0", inv)}"
                        + $" · 원 지름 {DiscWorld().ToString("0.000", inv)}m · 화면 {DiscPx():0}px (5m 앞)");
            });
            Sleep(3f);   // 시작 화면의 화살표가 날아드는 연출이 끝난 뒤
            Shot("persondisc_1m");
            Check(() => Mathf.Abs(DiscWorld() / Zoom() - 1f) <= 0.01f, "사람 사진 원 지름 1m (핀치 줌 1배 기준) — 예전 약 2.16m");
            Check(() =>
            {
                var box = info.GetComponent<BoxCollider>();
                float touch = box.size.x * info.transform.lossyScale.x / Zoom();
                log.Add($"  누르기 칸 {touch.ToString("0.00", inv)}m (원 + 숨쉬는 테두리)");
                return touch >= 1f && touch <= 1.2f;
            }, "누르기 칸도 원을 따라 작아진다 (원보다 조금 크게 · 1~1.2m)");
            Do(() => pm.ApplyZoom(2f));
            Check(() =>
            {
                log.Add($"  핀치 줌 2배 — 원 지름 {DiscWorld().ToString("0.000", inv)}m");
                return Mathf.Abs(DiscWorld() - 2f) <= 0.02f;
            }, "핀치 줌은 그대로 곱한다 — 2배면 원 2m");
            Do(() => pm.ApplyZoom(Zoom()));
            Check(() => Mathf.Abs(DiscWorld() / Zoom() - 1f) <= 0.01f, "줌을 되돌리면 다시 1m");

            // 예전 크기와 견줘 보기 — 템플릿 칸만 잠깐 2.16m 로 (그림만 · 바로 되돌린다)
            Do(() => { discField.SetValue(tplInfo, 2.16f); pm.ApplyZoom(Zoom()); });
            Sleep(0.3f);
            Do(() => log.Add($"  (견줘 보기) 예전 크기 — 원 지름 {DiscWorld().ToString("0.00", inv)}m · 화면 {DiscPx():0}px"));
            Shot("persondisc_old_216");
            Do(() => { discField.SetValue(tplInfo, 1f); pm.ApplyZoom(Zoom()); });
            Check(() => Mathf.Abs(DiscWorld() / Zoom() - 1f) <= 0.01f, "Inspector 값을 바꾸면 바로 그 크기 (2.16 → 1m 로 되돌림)");

            // 3) 3D 프로필 모델 — 키 큰 모델(사람 모양): 키 1.2m
            Do(() =>
            {
                tall = Model("PdTall", PrimitiveType.Capsule, new Vector3(0.6f, 1.5f, 0.6f), new Color(0.35f, 0.75f, 1f));   // 0.6 × 3.0 × 0.6
                info.EditorShowModel(tall);
            });
            Sleep(1.4f);   // 사진 원이 옅어진 뒤
            Do(() =>
            {
                var b = WorldBounds(tall);
                log.Add($"  키 큰 모델 — 변 {V3(Sides(tall))}m · 높이 {b.size.y.ToString("0.000", inv)}m · 가운데 어긋남 {Vector3.Distance(b.center, info.transform.position).ToString("0.000", inv)}m · 사진 원 {(info.GetComponent<MeshRenderer>().forceRenderingOff ? "숨김" : "보임")}");
            });
            Shot("persondisc_glb_tall");
            Check(() => Mathf.Abs(WorldBounds(tall).size.y / Zoom() - 1.2f) <= 0.02f, "키 큰 3D 모델(사람 모양) — 키 1.2m (예전엔 원과 같은 약 2.16m)");
            Check(() => { var s = Sides(tall) / Zoom(); return s.x <= 1.2f + 0.02f && s.z <= 1.2f + 0.02f; }, "그 모델의 폭 · 두께도 1.2m 아래");
            Check(() => Vector3.Distance(WorldBounds(tall).center, info.transform.position) <= 0.02f && info.GetComponent<MeshRenderer>().forceRenderingOff,
                "모델은 사진 원 자리 한가운데 · 사진 원은 옅어져 숨는다");
            Do(() => pm.ApplyZoom(2f));
            Check(() =>
            {
                float h = WorldBounds(tall).size.y;
                log.Add($"  핀치 줌 2배 — 모델 키 {h.ToString("0.000", inv)}m");
                return Mathf.Abs(h - 2.4f) <= 0.04f;
            }, "모델도 핀치 줌을 그대로 곱한다 — 2배면 2.4m");
            Do(() => pm.ApplyZoom(Zoom()));

            // 4) 옆으로 긴 모델 — 폭이 1.2m, 키는 그보다 작다 (최대 높이 1.2m 를 넘지 않음)
            Do(() =>
            {
                wide = Model("PdWide", PrimitiveType.Cube, new Vector3(3f, 0.5f, 0.8f), new Color(1f, 0.6f, 0.25f));
                info.EditorShowModel(wide);   // 키 큰 모델은 내려간다
            });
            Sleep(1.4f);
            Do(() =>
            {
                var s = Sides(wide);
                log.Add($"  옆으로 긴 모델 — 변 {V3(s)}m · 높이 {WorldBounds(wide).size.y.ToString("0.000", inv)}m · 앞 모델 {(tall == null ? "내려감" : "남음")}");
            });
            Shot("persondisc_glb_wide");
            Check(() => { var s = Sides(wide) / Zoom(); return Mathf.Abs(Mathf.Max(s.x, Mathf.Max(s.y, s.z)) - 1.2f) <= 0.02f && s.y <= 1.2f && Mathf.Abs(s.y - 0.2f) <= 0.02f; },
                "옆으로 긴 3D 모델 — 가장 긴 변(폭) 1.2m · 키 0.2m (어떤 모델도 1.2m 를 넘지 않는다)");
            Check(() => tall == null, "새 모델을 띄우면 앞 모델은 내려간다");

            // 정리
            Do(() =>
            {
                info.SetAvatarModel("");
                pm.ApplyZoom(Zoom());
            });
            Sleep(0.3f);
            Check(() =>
            {
                var mr = info.GetComponent<MeshRenderer>();
                var bb = info.GetComponent<P2PBillboard>();
                return wide == null && !mr.forceRenderingOff && bb != null && bb.enabled && Mathf.Abs(DiscWorld() / Zoom() - 1f) <= 0.01f;
            }, "모델을 내리면 사진 원(1m)으로 돌아온다 — 정면 보기(빌보드) 다시 켜짐");
            Do(() =>
            {
                pm.RemoveTestUserAvatar(Id);
                if (filterWas != UserFilterMode.All) pm.SetUserFilterMode(filterWas);
                P2PManager.EditorBase = null;
                R0926FriendsMap.EditorBase = null;
                R0926HuntApi.EditorBase = null;
            });
            Sleep(0.3f);
            Check(() => pm.GetActiveAvatars() == null || !pm.GetActiveAvatars().ContainsKey(Id), "정리 — 시험 사람이 AR 에 남지 않는다");
        }
    }
}
