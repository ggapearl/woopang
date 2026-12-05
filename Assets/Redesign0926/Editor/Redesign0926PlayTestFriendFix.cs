using System;
using System.Collections;
using System.Reflection;
using UnityEngine;

namespace Redesign0926
{
    /// <summary>
    /// 12-05 대표님 「친구의 오프스크린인디케이터는 발생하는데 이미지는 발생하지 않고 있거든?」 · 「앱 껐다 켜니까 0m 로 나오면서 친구가 바로 근처에 있는 걸로
    /// 발생했다가 내가 '사용자' 필터를 눌러서 바꾸니까 제대로 자리를 잡았는데」 · 「한번 딜레이를 주고 정확한 DB를 불러올 수 있도록」.
    ///  · friendfix : ① 앵커 자리가 없는 동안(기기에서 앵커를 만들고 아직 추적 전 — 오브젝트가 AR 원점 = 앱을 켠 자리에 있다) 목록 거리는 오브젝트가 아니라
    ///                  GPS 로 잰다 (예전엔 「0m」) · 인디케이터 박스도 없다 / 자리가 생기면 다시 오브젝트까지 잰다
    ///                ② 앱으로 돌아오면 바로가 아니라 잠깐(2초) 뒤에 친구 자리를 서버에서 새로 받고 AR 친구를 다시 맞춘다
    ///    친구 자리는 운영 서버에 묻지 않는다 (R0926FriendsMap.EditorBase 를 닫힌 포트로 — 넣은 자료로만).
    ///    추적 전 · 추적 뒤 앵커의 자리 판정(HasWorldPose)은 h3ind ③ 에서 본다
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanFriendFix()
        {
            const BindingFlags SF = BindingFlags.NonPublic | BindingFlags.Static;
            const BindingFlags IF = BindingFlags.NonPublic | BindingFlags.Instance;
            const string Fid = "ff_one";
            const float Dist = 40f;
            var fm = typeof(R0926FriendsMap);
            var searched = typeof(Target).GetField("_geoAnchorSearched", IF);
            var pause = typeof(P2PManager).GetMethod("OnApplicationPause", IF);
            P2PManager pm = null;
            string me = "ff_me", idWas = null, nameWas = null;
            var filterWas = UserFilterMode.All;
            GameObject av = null;
            Target avt = null;
            CustomARGeospatialCreatorAnchor added = null;
            float mark = 0f, resumed = 0f;

            float SharedAt() => (float)fm.GetField("sharedAt", SF).GetValue(null);
            // 목록의 시험 친구 줄 (ListEntry 는 구조체 — 없으면 null)
            PlaceListManager.ListEntry? Row()
            {
                var p = Plm();
                if (p != null) foreach (var e in p.ShownEntries) if (e.kind == PlaceListManager.EntryKind.Person && e.id == Fid) return e;
                return null;
            }
            float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
            string Ind(Target t) => t == null ? "없음(지워짐)" : t.indicator == null || !t.indicator.Active ? "없음" : t.indicator.Type == IndicatorType.BOX ? "박스" : "화살표";
            // 진단 — 인디케이터가 그 타겟을 보고 있는지 · 앵커 상태
            string Diag()
            {
                var osi = UnityEngine.Object.FindAnyObjectByType<OffScreenIndicator>();
                var ot = typeof(OffScreenIndicator);
                var list = osi != null ? ot.GetField("targets", IF)?.GetValue(osi) as System.Collections.Generic.List<Target> : null;
                bool sup = osi != null && (bool)(ot.GetField("suppressNormalIndicators", IF)?.GetValue(osi) ?? false);
                var cached = avt != null ? typeof(Target).GetField("_cachedGeoAnchor", IF).GetValue(avt) as CustomARGeospatialCreatorAnchor : null;
                int nT = av != null ? av.GetComponentsInChildren<Target>(true).Length : -1;
                int nA = av != null ? av.GetComponentsInChildren<CustomARGeospatialCreatorAnchor>(true).Length : -1;
                return $"fallback {osi?.IsFallbackMode} · 억제 {sup} · 목록에 {(list != null && avt != null ? list.Contains(avt).ToString() : "?")} · 켜짐 {avt?.isActiveAndEnabled}"
                     + $" · 칸 갱신 {(avt?.indicator != null ? (Time.frameCount - avt.indicator.lastUpdatedFrame).ToString() : "-")}프레임 전 · 칸 주인 {(avt?.indicator != null ? (avt.indicator.ownerTarget == avt).ToString() : "-")}"
                     + $" · Target {nT}개 · 앵커 {nA}개 · 찾아 둔 앵커 {(cached == null ? "없음" : cached == added ? "사람 앵커" : "다른 것")}"
                     + $" · 사람 앵커 나침반 {added?.CompassPlaced} · 자리 {added?.HasWorldPose} · 기기 규칙 {CustomARGeospatialCreatorAnchor.EditorDeviceRule} · 아바타 켜짐 {av?.activeSelf}";
            }

            Do(() => R0926FriendsMap.EditorBase = "http://127.0.0.1:9");   // 친구 자리 받기는 닫힌 포트로 — 받으려 해도 실패하고 넣은 자료가 남는다
            NmBoot(false);
            Do(() =>
            {
                pm = P2PManager.Instance;
                if (pm == null || VirtualLocation.Instance == null || Camera.main == null) throw new Exception("P2PManager · 가상 위치 · 카메라 없음");
                idWas = typeof(P2PManager).GetField("currentUserId", IF).GetValue(pm) as string;
                nameWas = typeof(P2PManager).GetField("currentUsername", IF).GetValue(pm) as string;
                SfLogin(true, me);   // 지도 친구는 로그인한 사람만 — 시험 아이디만 (토큰 없이)
                pm.SetTestUserId(me, me);
                filterWas = pm.GetUserFilterMode();
                if (filterWas != UserFilterMode.All) pm.SetUserFilterMode(UserFilterMode.All);   // 플레이 동안만 (저장값은 그대로)
                // 카메라 앞(수평) 40m 에 지도 친구 하나 — 서버가 준 것처럼 (R0926FriendsMap.Publish 와 같은 결과)
                Vector3 f = Camera.main.transform.forward;
                f.y = 0f;
                f = f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized;
                double la = VirtualLocation.Instance.Latitude, lo = VirtualLocation.Instance.Longitude;
                var shared = (IList)fm.GetField("shared", SF).GetValue(null);
                shared.Clear();
                shared.Add(new R0926FriendsMap.SharedFriend
                {
                    id = Fid, name = Fid, avatar = "",
                    lat = la + f.z * Dist / 111320.0,
                    lon = lo + f.x * Dist / (111320.0 * Math.Cos(la * Math.PI / 180.0)),
                    seenAt = (DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds - 120,
                });
                fm.GetField("sharedAt", SF).SetValue(null, Time.realtimeSinceStartup);
                fm.GetField("sharedUser", SF).SetValue(null, me);
                (fm.GetField("SharedChanged", SF).GetValue(null) as Action)?.Invoke();
            });
            Wait(() => pm.GetActiveAvatars().TryGetValue(Fid, out av) && av != null && av.activeInHierarchy, 6f, "지도 친구가 AR 에 뜬다");
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.0f);
            Do(() => Modes()?.Show(0));
            Wait(() => { var r = Row(); return r.HasValue && r.Value.target != null; }, 8f, "목록에 친구 줄 — AR 오브젝트와 이어짐");
            Check(() =>
            {
                var r = Row();
                if (!r.HasValue || r.Value.target == null) return false;
                log.Add($"  자리 있음(에디터 = 추적된 것과 같음) — 목록 {r.Value.distance:0.0}m · 오브젝트까지 {Flat(r.Value.target.transform.position, Camera.main.transform.position):0.0}m");
                return Mathf.Abs(r.Value.distance - Dist) < 3f;
            }, "자리가 있으면 목록 거리는 오브젝트까지 (약 40m)");

            // ① 기기 규칙으로 — 사람 틀 뿌리의 앵커(기기에선 P2PAvatarPlacer 가 이것으로 앵커를 만든다)에 자리가 없는 동안(추적 전)
            //    오브젝트를 AR 원점(앱을 켠 자리 — 카메라 바로 밑)에 둔다
            Do(() =>
            {
                CustomARGeospatialCreatorAnchor.EditorDeviceRule = true;
                added = av.GetComponent<CustomARGeospatialCreatorAnchor>();
                avt = Row()?.target;
                searched.SetValue(avt, false);
                var cam = Camera.main.transform.position;
                av.transform.position = new Vector3(cam.x, av.transform.position.y, cam.z);
            });
            Sleep(0.5f);   // 목록 · 인디케이터가 바뀐 상태로 몇 프레임 그린 뒤에 본다
            float rowAtOrigin = -1f, objAtOrigin = -1f;
            Wait(() =>
            {
                var cam = Camera.main.transform.position;
                av.transform.position = new Vector3(cam.x, av.transform.position.y, cam.z);   // 에디터가 친구 자리를 다시 맞춰도 매번 원점으로
                var r = Row();
                if (!r.HasValue || r.Value.target == null) return false;
                rowAtOrigin = r.Value.distance;
                objAtOrigin = Flat(r.Value.target.transform.position, cam);
                return objAtOrigin < 1.5f && Mathf.Abs(rowAtOrigin - Dist) < 3f;
            }, 3f, "추적 전 앵커 — 목록은 GPS 거리");
            Check(() =>
            {
                log.Add($"  추적 전(원점) — 오브젝트까지 {objAtOrigin:0.0}m · 목록 {rowAtOrigin:0.0}m · 인디케이터 {Ind(avt)} · 앵커 자리 {(avt.IsAnchorReady ? "있음" : "없음")}");
                return !avt.IsAnchorReady && objAtOrigin < 1.5f && Mathf.Abs(rowAtOrigin - Dist) < 3f;
            }, "앵커 자리가 없는 동안 목록 거리는 GPS 로 (약 40m) — 오브젝트가 원점에 있어도 「0m」가 아니다");
            Check(() => { log.Add("  " + Diag()); return avt.indicator == null || !avt.indicator.Active; }, "인디케이터 박스도 없다 — 사진 없이 「0m」 박스만 뜨지 않는다");
            Shot("friendfix_origin");

            // 자리가 생기면(나침반 자리 · 기기에선 첫 추적) 다시 오브젝트까지 잰다 — 카메라 앞 12m
            Vector3 placedAt = Vector3.zero;
            Do(() =>
            {
                Vector3 f = Camera.main.transform.forward;
                f.y = 0f;
                placedAt = av.transform.position + (f.sqrMagnitude < 1e-4f ? Vector3.forward : f.normalized) * 12f;
                added.CompassPlace(placedAt, av.transform.rotation);
            });
            float rowPlaced = -1f, objPlaced = -1f;
            Wait(() =>
            {
                av.transform.position = placedAt;   // 에디터가 친구 자리를 다시 맞춰도 매번 그 자리로
                var r = Row();
                if (!r.HasValue || r.Value.target == null) return false;
                rowPlaced = r.Value.distance;
                objPlaced = Flat(r.Value.target.transform.position, Camera.main.transform.position);
                return avt.IsAnchorReady && Mathf.Abs(rowPlaced - objPlaced) < 1f;
            }, 3f, "자리가 생기면 목록은 오브젝트까지");
            Check(() =>
            {
                log.Add($"  자리 생김 — 오브젝트까지 {objPlaced:0.0}m · 목록 {rowPlaced:0.0}m");
                log.Add("  " + Diag());
                return avt.IsAnchorReady && Mathf.Abs(rowPlaced - objPlaced) < 1f && rowPlaced < Dist - 10f;
            }, "자리가 생기면 다시 오브젝트까지 잰다 (1cm 단위로 매끄럽게)");

            // ② 앱으로 돌아오기 — 잠깐 뒤에 친구 자리를 새로 받는다
            Do(() =>
            {
                typeof(CustomARGeospatialCreatorAnchor).GetField("_compassPlaced", IF).SetValue(added, false);   // 나침반 자리를 거둔다 (에디터 자리 옮기기 없이)
                CustomARGeospatialCreatorAnchor.EditorDeviceRule = false;
                P2PManager.EditorRevalidate = true;
                fm.GetField("sharedAt", SF).SetValue(null, Time.realtimeSinceStartup);   // 방금 받은 것으로 — 목록(1분)·AR(3분)의 정기 받기가 끼지 않게
                mark = SharedAt();
                pause.Invoke(pm, new object[] { true });
                pause.Invoke(pm, new object[] { false });
                resumed = Time.realtimeSinceStartup;
            });
            Sleep(1.0f);
            Check(() =>
            {
                log.Add($"  돌아오고 1초 — 마지막 받기 {(SharedAt() > mark ? "새로 받음" : "그대로")}");
                return SharedAt() <= mark;
            }, "돌아오자마자 받지 않는다 — 내 자리를 확인하고 잠깐 기다린다");
            Wait(() => SharedAt() > resumed, 4f, "잠깐 뒤 친구 자리를 서버에서 새로 받는다");
            Check(() =>
            {
                float dt = SharedAt() - resumed;
                log.Add($"  돌아온 뒤 {dt:0.0}초에 새로 받기 시작");
                return dt >= 1.9f && dt < 4f;
            }, "돌아온 뒤 약 2초에 친구 자리를 새로 받는다 (예전엔 3분 간격의 다음 차례까지)");
            Wait(() => pm.GetActiveAvatars().TryGetValue(Fid, out var go) && go != null && Mathf.Abs(Flat(go.transform.position, Camera.main.transform.position) - Dist) < 3f, 3f, "다시 맞춘 친구가 제자리");
            Check(() => pm.GetActiveAvatars().ContainsKey(Fid), "받기에 실패해도 있던 친구는 그대로 다시 맞춘다 (제자리 약 40m)");

            // 되돌리기 — 사람 칩 · 시험 사람 · 넣은 친구 자리 · 로그인 · 서버 주소(NmFinish)
            Do(() =>
            {
                P2PManager.EditorRevalidate = false;
                CustomARGeospatialCreatorAnchor.EditorDeviceRule = false;
                if (added != null) typeof(CustomARGeospatialCreatorAnchor).GetField("_compassPlaced", IF).SetValue(added, false);
                if (pm.GetUserFilterMode() != filterWas) pm.SetUserFilterMode(filterWas);
                ((IList)fm.GetField("shared", SF).GetValue(null)).Clear();
                fm.GetField("sharedAt", SF).SetValue(null, float.NegativeInfinity);
                (fm.GetField("SharedChanged", SF).GetValue(null) as Action)?.Invoke();
                pm.RemoveTestUserAvatar(Fid);
                pm.SetTestUserId(idWas, nameWas);
                SfLogin(false);
            });
            Back();
            Sleep(0.5f);
            Do(NmFinish);
        }
    }
}
