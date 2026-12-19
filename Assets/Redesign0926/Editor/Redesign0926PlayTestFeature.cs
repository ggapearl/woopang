using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-18 피움컷 기능 소개 롱폼 촬영본 (featurevideo) — 대표님 「AR 로 근처 장소 · 반려동물 인증 견BTI · 강아지와 갈 수 있는 곳 · 친구와 메세지 ·
    /// 3D 모델로 꾸미기 · AR 에서 친구 · 가고 싶은 곳 길안내 · 하늘을 보면 날씨 · 축제 · 친구 … 기능을 소개하는 롱폼영상 더빙」.
    /// 홍보 촬영본(promovideo)과 같은 준비(광화문 가상 위치 · 흐린 도시 배경)에서 기능마다 폴더를 나눠 매 프레임 그림을 저장한다(30프레임 고정 — PvTick).
    /// 운영 DB 에 아무것도 쓰지 않는다 — 메세지 · 친구 지도 · 광고 기록은 이 PC 의 가짜 서버(5097)가 받고, 보호소 · 핫플 · 장소 · 3D 캐릭터는 읽기만 한다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static bool fvRun, fvFiltSaved, fvSubway, fvTerminal, fvPublic, fvPet;
        private static FilterManager.CategoryFilterState fvCat;
        private static string fvRoot, fvMapView;
        private static readonly HashSet<string> fvWant = new HashSet<string>();   // 비었으면 전부 · 계획 파일 넷째 줄 「F01,F06」
        private static bool FvWant(string seg) => fvWant.Count == 0 || fvWant.Contains(seg);
        private const string FvStub = "http://127.0.0.1:5097", FvDead = "http://127.0.0.1:9", FvMe = "fv_me";
        // 0 보물 1 상품 2 둘째 보물 3~5 축제 6~7 근처 친구 8 주최 — 12월이라 겨울 이름으로
        private static readonly string[] FvWords = { "광화문 겨울 보물찾기", "아메리카노 기프티콘", "청계천 선물상자 찾기", "한강 겨울 불꽃 축제", "겨울 빛 축제", "겨울 바다 꽃게 축제", "하늘이", "바다", "우팡" };

        private static void FvFinish()
        {
            if (!fvRun) return;
            fvRun = false;
            pvRec = false; EditorApplication.update -= PvTick; Time.captureFramerate = 0;
            R0926GuideArrow.Stop();
            R0926Notch.EditorHeading = null;
            R0926HuntApi.EditorFake = null;
            R0926AiWork.UseLibrary = true;
            R0926HuntCelebrate.EditorHoldOpen = -1f;
            foreach (var id in CardHide) HiddenPlaces.Unhide(id);
            if (cardDog != null) UnityEngine.Object.Destroy(cardDog);
            var pm = P2PManager.Instance;
            if (pm != null) foreach (var id in new[] { "fv_a1", "fv_a2", "fv_a3" }) pm.RemoveTestUserAvatar(id);
            if (promoFade != null) { UnityEngine.Object.Destroy(promoFade.gameObject); promoFade = null; }
            if (fvMapView != null) { if (fvMapView.Length > 0) PlayerPrefs.SetString("R0926Map.View", fvMapView); else PlayerPrefs.DeleteKey("R0926Map.View"); fvMapView = null; }
            FvFilters(false);
        }

        // 필터는 저장되는 값이라 처음 것을 덜어 두고 끝에 되돌린다
        private static void FvFilters(bool save)
        {
            var fm = CardFm();
            if (fm == null) return;
            var f = fm.GetActiveFilters();
            if (save)
            {
                fvSubway = f["subway"]; fvTerminal = f["terminal"]; fvPublic = f["publicData"]; fvPet = CardPetOn(); fvCat = fm.CategoryState;
                fvFiltSaved = true;
                return;
            }
            if (!fvFiltSaved) return;
            fvFiltSaved = false;
            if (CardPetOn() != fvPet) ClickToggle("PetFriendlyToggle");
            if (f["subway"] != fvSubway) ClickToggle("MetroToggle");
            if (f["terminal"] != fvTerminal) ClickToggle("TerminalToggle");
            if (f["publicData"] != fvPublic) ClickToggle("PublicDataToggle");
            fm.SetCategory(fvCat);
        }

        // 카메라와 노치 나침반을 같이 돌린다 (시험은 나침반 방위를 고정해 두므로 — 길안내 화살표가 카메라 방향을 따라오게)
        private static void FvAim(float pitch, float yaw)
        {
            AimCamera(pitch, yaw);
            R0926Notch.EditorHeading = Mathf.Repeat(yaw, 360f);
        }

        // 에디터는 앵커를 해발 높이 그대로 세운다 — 광화문 우팡 장소(해발 약 38m)가 머리 위로 뜨지 않게 땅 높이만큼 내린다
        // (관광공사 · 가게는 높이 0 이라 그대로 · 실제 기기는 지구 추적 높이를 쓴다)
        private const double FvGroundAlt = 38.5;
        private static int FvGround()
        {
            var cam = Camera.main;
            if (cam == null) return 0;
            int n = 0;
            foreach (var a in CustomARGeospatialCreatorAnchor.All)
            {
                if (a == null || !a.HasCoordinates || a.Altitude < 5) continue;
                var p = a.transform.position;
                a.transform.position = new Vector3(p.x, cam.transform.position.y + Mathf.Clamp((float)(a.Altitude - FvGroundAlt), -6f, 12f), p.z);
                n++;
            }
            return n;
        }

        // 조건이 맞을 때만 n 프레임 기다린다
        private static void FvFramesIf(Func<bool> cond, int n)
        {
            int target = -1;
            steps.Enqueue(() =>
            {
                if (target < 0) { if (!cond()) return true; target = Time.frameCount + n; }
                if (Time.frameCount < target) return false;
                target = -1;
                return true;
            });
        }

        private static void FvSeg(string name) => Do(() =>
        {
            pvDir = Path.Combine(fvRoot, name);
            Directory.CreateDirectory(pvDir);
            log.Add("  [촬영] " + name);
        });

        private static void PlanFeatureVideo()
        {
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            const System.Reflection.BindingFlags SF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            const string Bc = "ARPreviewPanel/MessageContainer/ButtonContainer/";
            const string Row = "PhotoSourceDialog/DialogPanel/BottomContainer/ContentCard/ButtonRow/";
            const string ListX = "ListPanel/DockMirror0926/XButton_List/ClosePx0926";
            var ic = CultureInfo.InvariantCulture;
            string huntTitle = FvWords[0], prize = FvWords[1];
            string avDir = Path.Combine(Application.temporaryCachePath, "featvid");
            Func<string, string> av = f => new Uri(Path.Combine(avDir, f)).AbsoluteUri;
            Func<string, Texture2D> pic = f => { var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(Path.Combine(storeSrc, f))); return t; };
            FilterManager Fm() => UnityEngine.Object.FindAnyObjectByType<FilterManager>();
            P2PUserFilterPanel Pp() => UnityEngine.Object.FindAnyObjectByType<P2PUserFilterPanel>();
            var p2pWas = UserFilterMode.All;

            // 가상 위치에서 북쪽 · 동쪽으로 몇 m (카메라 0° = 북쪽 · 노치 방위도 0)
            void At(double north, double east, out double lat, out double lon)
            {
                var v = VirtualLocation.Instance;
                lat = v.Latitude + north / 111320.0;
                lon = v.Longitude + east / (111320.0 * Math.Cos(v.Latitude * Math.PI / 180.0));
            }
            // 근처 사람 (5초마다 오는 목록처럼 — 한 번에 온 사람만 남는다)
            string People(params (string id, string name, string file, double north, double east)[] us)
            {
                var sb = new System.Text.StringBuilder("{\"users\":[");
                for (int i = 0; i < us.Length; i++)
                {
                    At(us[i].north, us[i].east, out double la, out double lo);
                    if (i > 0) sb.Append(',');
                    sb.Append(string.Format(ic,
                        "{{\"user_id\":\"{0}\",\"username\":\"{1}\",\"latitude\":{2:0.0000000},\"longitude\":{3:0.0000000},\"altitude\":0,\"avatar_url\":\"{4}\",\"distance\":{5:0.0},\"visibility_mode\":\"public\"}}",
                        us[i].id, us[i].name, la, lo, av(us[i].file), Math.Sqrt(us[i].north * us[i].north + us[i].east * us[i].east)));
                }
                return sb.Append("]}").ToString();
            }
            Func<string, int> face = id =>
            {
                foreach (var u in UnityEngine.Object.FindObjectsByType<P2PUserInfo>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (u.userId != id) continue;
                    var mr = u.GetComponent<MeshRenderer>();
                    var tx = mr != null ? mr.material.GetTexture("_BaseMap") : null;
                    return tx != null ? tx.width : 0;
                }
                return 0;
            };
            // 에디터는 근처 사람을 모두 카메라 높이에 세운다 — 보기 좋게 높낮이만 (실제 기기는 저마다의 고도)
            Action<(string id, float up)[]> lift = list =>
            {
                var cam = Camera.main;
                var act = P2PManager.Instance != null ? typeof(P2PManager).GetField("activeUserAvatars", F)?.GetValue(P2PManager.Instance) as Dictionary<string, GameObject> : null;
                if (cam == null || act == null) return;
                foreach (var (id, up) in list)
                    if (act.TryGetValue(id, out var go) && go != null)
                    {
                        var p = go.transform.position;
                        go.transform.position = new Vector3(p.x, cam.transform.position.y + up, p.z);
                    }
            };
            var lift3 = new[] { ("fv_a1", 1.4f), ("fv_a2", 2.4f), ("fv_a3", -1.0f) };
            // 친구 지도 응답 — 하늘 옆 장 '친구' · 지도 핀이 같은 답을 쓴다
            Func<string> mapJson = () =>
            {
                double lat = VirtualLocation.Instance.Latitude, lon = VirtualLocation.Instance.Longitude;
                Func<string, string, string, double, double, int, string> fr = (id, name, file, dLat, dLon, ago) => string.Format(ic,
                    "{{\"user_id\":\"{0}\",\"username\":\"{1}\",\"avatar_url\":\"{2}\",\"lat\":{3:0.000000},\"lon\":{4:0.000000},\"ago\":{5},\"precise\":true}}", id, name, av(file), lat + dLat, lon + dLon, ago);
                return "{\"status\":\"ok\",\"sharing\":true,\"mutual\":3,\"friends\":["
                    + fr("fv_f1", "하늘이", "av_cat.png", 0.003414, -0.004761, 2) + ","
                    + fr("fv_f2", "바다", "av_bear.png", -0.002695, 0.004307, 600) + ","
                    + fr("fv_f3", "구름", "av_bunny.png", 0.004671, 0.001700, 2400) + "],"
                    + "\"nearby\":{\"ok\":true,\"prefs\":{\"enabled\":true},\"host_rules\":{\"accepted\":true,\"version\":1},\"hosted\":[],\"joined\":[],\"hunts\":[]}}";
            };
            Func<string, bool> stubPost = json =>
            {
                using (var wc = new System.Net.WebClient())
                {
                    wc.Encoding = System.Text.Encoding.UTF8;
                    wc.Headers.Add("Content-Type", "application/json");
                    try { return wc.UploadString(FvStub + "/stub/fmap", json).Contains("\"ok\": true"); }
                    catch (System.Net.WebException e) { log.Add("  가짜 서버 실패: " + e.Message); return false; }
                }
            };
            Action fill = () =>
            {
                StoreFestivals(FvWords);
                SkyTakeHunts(StoreHuntJson(FvWords, huntTitle, prize));
            };
            // 손으로 누른 것과 같게 — 그 화면 자리에 맞는 맨 위 것에 누름 (부모 버튼까지)
            Func<Vector2, string> tapScreen = pos =>
            {
                var es = EventSystem.current;
                if (es == null) return "-";
                var ped = new PointerEventData(es) { button = PointerEventData.InputButton.Left, position = pos };
                var hits = new List<RaycastResult>();
                es.RaycastAll(ped, hits);
                if (hits.Count == 0) return "없음";
                ped.pointerCurrentRaycast = hits[0];
                ped.pointerPressRaycast = hits[0];
                ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, ped, ExecuteEvents.pointerClickHandler);
                return hits[0].gameObject.name;
            };
            Func<Transform, Vector2> namePoint = row =>
            {
                var rt = (RectTransform)row;
                var r = rt.rect;
                return RectTransformUtility.WorldToScreenPoint(null, rt.TransformPoint(new Vector3(r.xMin + r.width * 0.3f, r.center.y, 0f)));
            };
            // 목록에서 안내할 장소 줄 (사람 · 보물찾기 · 축제 · 보호소 · 방향 없는 줄은 빼고, 화면 위쪽에 보이는 것)
            Func<int> guideRow = () =>
            {
                var p = Plm();
                var rows = ListRows();
                if (p == null) return -1;
                for (int i = 0; i < rows.Count && i < p.ShownEntries.Count; i++)
                {
                    var e = p.ShownEntries[i];
                    if (e.noDirection || e.kind == PlaceListManager.EntryKind.Person || e.kind == PlaceListManager.EntryKind.Hunt
                        || e.kind == PlaceListManager.EntryKind.Festival || e.kind == PlaceListManager.EntryKind.Shelter) continue;
                    var es = EventSystem.current;
                    var hits = new List<RaycastResult>();
                    if (es != null) es.RaycastAll(new PointerEventData(es) { position = namePoint(rows[i]) }, hits);
                    if (hits.Count > 0 && hits[0].gameObject.transform.IsChildOf(rows[i])) return i;
                }
                return -1;
            };
            var hiddenTargets = new List<GameObject>();
            Action hidePlaces = () =>
            {
                foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude))
                    if (t.GetComponentInParent<P2PUserInfo>() == null && !t.transform.root.name.StartsWith("0000_Cube")) { t.gameObject.SetActive(false); hiddenTargets.Add(t.gameObject); }
            };
            Action showPlaces = () => { foreach (var g in hiddenTargets) if (g != null) g.SetActive(true); hiddenTargets.Clear(); };
            // 장소가 가장 많이 모인 방향 (±40° 안 · 400m 안)
            float panYaw = 0f;
            DoubleTap3D detail = null;
            float detailYaw = 0f;
            R0926GuideArrow ga = null;
            float guideYaw = 0f;
            CubeUploadManager cum = null;
            ModelUploadManager mum = null;
            ARPreviewController prev = null;
            R0926AiWorkPanel aiPanel = null;
            Func<R0926CharPickPage> charPage = () => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926CharPickPage : null;
            Func<RectTransform> charGrid = () => charPage()?.Body?.Find("CharGrid") as RectTransform;
            Func<Button> charTile = () => { var g = charGrid(); return g != null && g.childCount > 0 ? g.GetChild(0).GetComponent<Button>() : null; };
            R0926SkyWeather sky = null;
            R0926SkyPages pg = null;
            ScrollRect listScroll = null;
            Action findListScroll = () =>
            {
                var lp = Find("ListPanel");
                listScroll = null;
                if (lp != null)
                    foreach (var sr in lp.GetComponentsInChildren<ScrollRect>(false))
                        if (sr.vertical && (listScroll == null || ((RectTransform)sr.transform).rect.height > ((RectTransform)listScroll.transform).rect.height)) listScroll = sr;
            };
            void TypeIn(Func<InputField> field, string text, int frames)
            {
                PromoTween(frames, k => { var f = field(); if (f != null) f.text = text.Substring(0, Mathf.Clamp(Mathf.RoundToInt(text.Length * k), 0, text.Length)); });
            }

            // ── 준비 ──
            Do(() =>
            {
                fvRun = true;
                fvRoot = dir;
                SessionState.SetBool(LoginReadyKey, true);   // 플레이를 끄면 덜어 둔 로그인 저장값을 되돌린다
                Directory.CreateDirectory(avDir);
                foreach (var f in new[] { "av_cat.png", "av_bear.png", "av_bunny.png", "av_chick.png" })
                    File.Copy(Path.Combine(storeSrc, f), Path.Combine(avDir, f), true);
                (typeof(R0926FriendsMap).GetField("avatarCache", SF)?.GetValue(null) as Dictionary<string, Texture2D>)?.Clear();
                Backdrop("bg_city.png");
                DeviceFov();
                foreach (var id in CardHide) HiddenPlaces.Hide(id);
                // 서버를 부르는 쪽은 전부 가짜 서버로 (운영 DB 에 아무것도 쓰지 않게) — 근처 사람 목록은 닿지 않는 곳(넣어 둔 사람이 지워지지 않게)
                MessagePanelManager.EditorBase = FvStub;
                ProfileManager.EditorBase = FvStub;
                FollowManager.EditorBase = FvStub;
                FirebaseNotification.EditorBase = FvStub;
                R0926FriendsMap.EditorBase = FvStub;
                R0926Nearby.EditorBase = FvStub;
                R0926Nearby.EditorOpened = new List<string>();   // 줄을 눌러도 바깥 쪽은 열지 않는다
                P2PManager.EditorBase = FvDead;
                R0926HuntApi.EditorBase = FvDead;
                R0926HuntApi.EditorTestUser = "hunt_test_store";
                StashSkyPrefs();
                StashWoopangPrefs();   // 에디터에 남은 시험 알림 줄 — 끝나면 RestoreWoopangPrefs 가 되돌린다
                skyPagesRun = true;   // 끝나면(끊겨도) SkyPagesCleanup 이 시험 주소 · 로그인 흉내 · 하늘 설정을 되돌린다
            });
            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Do(() => UnityEngine.InputSystem.InputSystem.QueueStateEvent(UnityEngine.InputSystem.Keyboard.current, new UnityEngine.InputSystem.LowLevel.KeyboardState()));
            // 가상 위치를 광화문으로 옮기기 전 자리로 받아 둔 장소 — 광화문 기준으로 처음부터 다시 받는다
            Do(() => { HiddenPlaces.Hide("dm_26206"); DataManager.Instance?.FullRefreshFromNewLocation(); });
            Wait(() =>
            {
                var cam = Camera.main;
                if (cam == null) return false;
                int n = 0;
                foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude))
                    if (t.GetComponentInParent<P2PUserInfo>() == null && (t.transform.position - cam.transform.position).magnitude < 300f) n++;
                return n >= 8;
            }, 40f, "광화문 300m 안 장소 8곳 이상");
            Sleep(4f);   // 나머지 장소 · 사진
            Do(() =>
            {
                HidePrivatePlaces();
                HideAddressLine();
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                P2PManager.Instance?.RemoveTestUserAvatar("3");
                var fp = Pp();
                if (fp != null) { p2pWas = fp.GetCurrentFilterMode(); fp.SetFilterModeExternal(UserFilterMode.All); }
                FvFilters(true);
                Fm()?.SetCategory(FilterManager.CategoryFilterState.All);
                fill();
                SfLogin(true, FvMe);
                stubPost(mapJson());
                R0926Notch.EditorHeading = 0f;
                var cam = Camera.main;
                log.Add("  땅 높이로 내린 장소 " + FvGround());
                // 장소가 가장 많이 모인 방향
                int best = -1;
                for (int yaw = 0; yaw < 360; yaw += 10)
                {
                    int n = 0;
                    foreach (var t in UnityEngine.Object.FindObjectsByType<Target>(FindObjectsInactive.Exclude))
                    {
                        if (t.GetComponentInParent<P2PUserInfo>() != null) continue;
                        Vector3 v = t.transform.position - cam.transform.position;
                        if (v.magnitude > 400f) continue;
                        float b = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                        if (Mathf.Abs(Mathf.DeltaAngle(b, yaw)) <= 40f) n++;
                    }
                    if (n > best) { best = n; panYaw = yaw; }
                }
                log.Add("  장소가 많이 모인 방향 " + panYaw + "° (" + best + "곳)");
                AimCamera(-3f, panYaw);
                LogTargets();
            });
            Sleep(1.5f);

            // ── F01 AR 로 근처 장소 — 둘러보기 → 가까운 장소를 두 번 눌러 열기 ──
            if (FvWant("F01"))
            {
                FvSeg("F01_AR_근처장소");
                Do(() =>
                {
                    // 열 장소부터 고른다 — 실제 사진이 있는 곳(관광공사 사진 · 사진 여러 장)을 먼저, 그다음 가까운 것 (공공 아이콘 한 장뿐인 곳은 뒤로)
                    FvGround();
                    detail = null;
                    var cam = Camera.main;
                    float bestD = float.MaxValue, bestScore = float.MaxValue;
                    foreach (var d in UnityEngine.Object.FindObjectsByType<DoubleTap3D>(FindObjectsInactive.Exclude))
                    {
                        if (d == null || !d.IsReady) continue;
                        var u = DsUrls(d);
                        if (u == null || u.Count < 1 || d.GetComponentInParent<P2PUserInfo>() != null) continue;
                        Vector3 v = d.transform.position - cam.transform.position;
                        if (v.magnitude > 260f || v.magnitude < 15f) continue;
                        bool real = u.Exists(x => x != null && (x.Contains("visitkorea") || x.Contains("/uploads/")));
                        float b = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                        log.Add("    후보 " + DsField(d, "placeName") + " " + v.magnitude.ToString("0") + "m @" + Mathf.Repeat(b, 360f).ToString("0") + "° · 사진 " + u.Count + (real ? " · 실사진" : "") + " · " + (u[0] ?? "").Split('?')[0].Substring(0, Math.Min(70, (u[0] ?? "").Split('?')[0].Length)));
                        float score = (real ? 0f : u.Count >= 3 ? 500f : 2000f) + v.magnitude;
                        if (score < bestScore) { bestScore = score; bestD = v.magnitude; detail = d; detailYaw = b; }
                    }
                    if (detail != null) panYaw = detailYaw;
                    log.Add("  열 장소 " + (detail != null ? DsField(detail, "placeName") + " " + bestD.ToString("0") + "m · 사진 " + DsUrls(detail).Count + "장" : "없음"));
                    FvAim(-3f, panYaw - 55f);
                });
                Sleep(0.8f);
                PromoRec(true);
                PvFrames(20);
                PromoTween(240, k => { FvGround(); FvAim(-3f, Mathf.Lerp(panYaw - 55f, panYaw + 30f, k)); });
                PvFrames(15);
                PromoTween(50, k => FvAim(-3f, Mathf.LerpAngle(panYaw + 30f, panYaw, k)));
                PvFrames(25);
                Do(() =>
                {
                    if (detail == null) return;
                    typeof(DoubleTap3D).GetField("isCooldown", DsF).SetValue(detail, false);
                    typeof(DoubleTap3D).GetMethod("OnDoubleTapCube", DsF).Invoke(detail, null);
                });
                PvFrames(160);
                Do(() => { if (detail != null && detail.closeButton != null) detail.closeButton.onClick.Invoke(); });
                PvFrames(30);
                PromoRec(false);
            }

            // ── F02 반려견과 함께 갈 수 있는 곳 — 목록 애견동반 칩 · 보호소 · AR 에 강아지 3D ──
            if (FvWant("F02"))
            {
                FvSeg("F02_애견동반_장소");
                Do(() => AimCamera(-3f, panYaw));
                Sleep(0.6f);
                PromoRec(true);
                PvFrames(15);
                Do(() => Click("Dock0926/List_Button"));
                PvFrames(50);
                Do(() =>
                {
                    var f = CardFm().GetActiveFilters();
                    if (f["subway"]) ClickToggle("MetroToggle");
                    if (f["terminal"]) ClickToggle("TerminalToggle");
                    if (ChipOn("FestivalToggle")) ClickToggle("FestivalToggle");
                });
                PvFrames(25);
                Do(() => { if (!CardPetOn()) ClickToggle("PetFriendlyToggle"); });
                Wait(() => Shown(PlaceListManager.EntryKind.Shelter) >= 1, 15f, "애견동반 · 가까운 보호소");
                PvFrames(75);
                Do(findListScroll);
                PromoTween(100, k => { if (listScroll != null) listScroll.verticalNormalizedPosition = Mathf.Lerp(1f, 0.6f, k); });
                PvFrames(30);
                PromoTween(40, k => { if (listScroll != null) listScroll.verticalNormalizedPosition = Mathf.Lerp(0.6f, 1f, k); });
                Do(() => Click(ListX));
                PvFrames(30);
                PromoRec(false);
                Sleep(4f);   // 애견동반 아닌 3D 가 걷힐 틈
                Do(() => { HideAddressLine(); AimCamera(-4f, panYaw); });
                CardDogLoad();
                Do(() => CardPlace(cardDog, 13f, 1.2f, 20f));
                Sleep(0.8f);
                PromoRec(true);
                PvFrames(25);
                PromoTween(150, k => CardPlace(cardDog, Mathf.Lerp(13f, 10f, k), 1.2f, Mathf.Lerp(20f, 200f, k)));
                PvFrames(35);
                PromoRec(false);
                Do(() =>
                {
                    if (cardDog != null) UnityEngine.Object.Destroy(cardDog);
                    if (CardPetOn()) ClickToggle("PetFriendlyToggle");
                    var f = CardFm().GetActiveFilters();
                    if (f["subway"] != fvSubway) ClickToggle("MetroToggle");
                    if (f["terminal"] != fvTerminal) ClickToggle("TerminalToggle");
                });
                Sleep(4f);   // 장소가 다시 설 틈
                Do(() => { HidePrivatePlaces(); HideAddressLine(); });
            }

            // ── F04 친구와 메세지 — 목록 → 대화방 → 쓰고 보내기 → 답장 ──
            if (FvWant("F04"))
            {
                FvSeg("F04_메시지");
                Do(() => Convs()?.RemoveAll(c => c.isSystemMessage || c.isAdminBroadcast || c.userId == MessagePanelManager.WoopangId));
                PromoRec(true);
                PvFrames(15);
                Do(() => Click("Dock0926/Message_Button"));
                Wait(() => SfRow("하늘이") != null, 10f, "대화 목록");
                PvFrames(80);
                Do(() =>
                {
                    var r = SfRow("하늘이");
                    var content = r != null ? r.Find("Content") : null;
                    Button b = content != null ? content.GetComponent<Button>() : null;
                    if (b == null && r != null) b = r.GetComponent<Button>();
                    if (b != null) b.onClick.Invoke(); else log.Add("  하늘이 줄 버튼 없음");
                });
                Wait(() => ChatBubbleTexts().Count >= 4, 10f, "대화방 말풍선");
                PvFrames(60);
                TypeIn(ChatInputField, "좋아요! 토요일 오후 2시 어때요?", 45);
                PvFrames(20);
                Do(() =>
                {
                    var f = ChatInputField();
                    var send = f != null ? f.transform.parent.Find("SendButton")?.GetComponent<Button>() : null;
                    if (send != null) send.onClick.Invoke(); else log.Add("  보내기 버튼 없음");
                });
                Wait(() => ChatBubbleTexts().Exists(t => t.Contains("콩이랑")), 15f, "답장");
                PvFrames(90);
                Do(() => Mpm()?.CloseChatRoom());
                PvFrames(30);
                Do(() => Mpm()?.CloseMessagePanel());
                PvFrames(25);
                PromoRec(false);
                Do(() => log.Add("  대화방 말풍선: " + string.Join(" / ", ChatBubbleTexts())));
            }

            // ── F06 3D 로 꾸미기 — 사진 한 장 → 3D 큐브 · 3D 캐릭터 고르기 · 3D 모델 파일 ──
            if (FvWant("F06"))
            {
                FvSeg("F06_3D_꾸미기");
                Do(() =>
                {
                    hidePlaces();
                    AimCamera(-14f, panYaw);
                    R0926HuntApi.EditorTestUser = "playtest";
                    R0926HuntApi.EditorFake = CpFake;
                    R0926AiWork.UseLibrary = true;
                    R0926AiWork.Provider = null;
                });
                Sleep(0.6f);
                PromoRec(true);
                PvFrames(15);
                Do(() => Click("Dock0926/PlusButton"));
                PvFrames(45);
                Do(() =>
                {
                    cum = UnityEngine.Object.FindAnyObjectByType<CubeUploadManager>(FindObjectsInactive.Include);
                    mum = UnityEngine.Object.FindAnyObjectByType<ModelUploadManager>(FindObjectsInactive.Include);
                    prev = UnityEngine.Object.FindAnyObjectByType<ARPreviewController>(FindObjectsInactive.Include);
                    aiPanel = UnityEngine.Object.FindAnyObjectByType<R0926AiWorkPanel>(FindObjectsInactive.Include);
                });
                PvFrames(20);
                TypeIn(() => cum != null ? (InputField)typeof(CubeUploadManager).GetField("nameInput", F).GetValue(cum) : null, "우팡 카페", 25);
                Do(() =>
                {
                    var subs = (List<Texture2D>)typeof(CubeUploadManager).GetField("subPhotos", F).GetValue(cum);
                    subs.Clear();
                    subs.Add(pic("sub_store.png"));
                    subs.Add(pic("sub_cake.png"));
                    typeof(CubeUploadManager).GetMethod("UpdateSubPhotoGrid", F).Invoke(cum, null);
                    Click("UploadPage/Clip0926/UploadSheet0926/CubeUploadPage/Panel/Chips0926/Chip_cafe");
                    ((Toggle)typeof(CubeUploadManager).GetField("petFriendlyToggle", F).GetValue(cum)).isOn = true;
                });
                PvFrames(25);
                Do(() =>
                {
                    var main = pic("cafe.png");
                    typeof(CubeUploadManager).GetField("mainPhoto", F).SetValue(cum, main);
                    typeof(CubeUploadManager).GetMethod("SetMainSprite", F).Invoke(cum, new object[] { main });
                    typeof(CubeUploadManager).GetMethod("SetMainPhotoUIState", F).Invoke(cum, new object[] { true });
                });
                PvFrames(60);
                Do(() => (typeof(CubeUploadManager).GetField("mainPhotoButton", F).GetValue(cum) as Button)?.onClick.Invoke());
                PvFrames(30);
                Do(() => Find(Row + "CharacterButton")?.GetComponent<Button>()?.onClick.Invoke());
                Wait(() => charPage() != null && charTile() != null, 20f, "3D 캐릭터 고르기 격자");
                PvFrames(50);
                Do(() => { var input = charPage()?.Body.Find("CharSearch")?.GetComponent<InputField>(); if (input != null) input.text = "흰 진돗개"; });
                Wait(() => charGrid() != null && charGrid().childCount == 5, 10f, "찾기 「흰 진돗개」");
                PvFrames(45);
                Do(() => charTile()?.onClick.Invoke());
                Wait(() => charPage() == null && prev != null && prev.CubeReady, 30f, "미리보기");
                Wait(() => aiPanel != null && aiPanel.Model != null && !aiPanel.Working, 30f, "캐릭터가 선다");
                PvFrames(120);
                Do(() => Click(Bc + "CancelButton"));
                PvFrames(25);
                Do(() => UnityEngine.Object.FindAnyObjectByType<SwipePanelController>(FindObjectsInactive.Include)?.SwitchToPanel(1));
                PvFrames(40);
                Do(() =>
                {
                    string glb = Path.Combine(Application.temporaryCachePath, "kongi_3d.glb");
                    File.Copy(CardDogFile, glb, true);
                    typeof(ModelUploadManager).GetMethod("ProcessSelectedFile", F).Invoke(mum, new object[] { glb });
                });
                PvFrames(15);
                TypeIn(() => mum != null ? (InputField)typeof(ModelUploadManager).GetField("nameInput", F).GetValue(mum) : null, "콩이네 산책길", 25);
                PvFrames(60);
                Do(() => Click("UploadPage/DockMirror0926/XButton_Upload"));
                PvFrames(30);
                PromoRec(false);
                Do(() =>
                {
                    showPlaces();
                    R0926HuntApi.EditorFake = null;
                    R0926HuntApi.EditorTestUser = "hunt_test_store";
                });
                Sleep(1.0f);
                Do(() => { HidePrivatePlaces(); HideAddressLine(); });
            }

            // ── F07 AR 에서 친구 보기 · 친구에게 길안내 → 만났어요 · 목록에서 가고 싶은 곳 → 길안내 ──
            if (FvWant("F07"))
            {
                FvSeg("F07_AR_친구_길안내");
                Do(() =>
                {
                    FvAim(-3f, 0f);
                    P2PManager.Instance?.InjectTestUsersData(People(("fv_a1", "하늘이", "av_cat.png", 14, -2.5), ("fv_a2", "바다", "av_bear.png", 19, 3.2), ("fv_a3", "구름", "av_bunny.png", 10, 0.4)));
                });
                Wait(() => face("fv_a1") == 512 && face("fv_a2") == 512 && face("fv_a3") == 512, 12f, "친구 프로필 셋");
                Sleep(0.6f);
                Do(() => lift(lift3));
                PromoRec(true);
                PromoTween(75, k => lift(lift3));
                // 하늘이가 오른쪽(동쪽) 35m 로 걸어갔다 — 길안내
                Do(() =>
                {
                    P2PManager.Instance?.InjectTestUsersData(People(("fv_a1", "하늘이", "av_cat.png", 6, 35), ("fv_a2", "바다", "av_bear.png", 19, 3.2), ("fv_a3", "구름", "av_bunny.png", 10, 0.4)));
                    At(6, 35, out double la, out double lo);
                    R0926GuideArrow.GuidePerson("fv_a1", (float)la, (float)lo, "@하늘이");
                    ga = R0926GuideArrow.Instance;
                });
                PromoTween(45, k => lift(lift3));
                PromoTween(70, k => { FvAim(-3f, Mathf.Lerp(0f, 80f, k)); lift(lift3); });
                foreach (var (n, e) in new[] { (5.0, 26.0), (4.0, 18.0), (3.0, 11.0), (2.0, 6.0) })
                {
                    double nn = n, ee = e;
                    Do(() => P2PManager.Instance?.InjectTestUsersData(People(("fv_a1", "하늘이", "av_cat.png", nn, ee), ("fv_a2", "바다", "av_bear.png", 19, 3.2), ("fv_a3", "구름", "av_bunny.png", 10, 0.4))));
                    PromoTween(24, k => lift(new[] { ("fv_a1", 0.3f) }));
                }
                Wait(() => ga != null && ga.EditorArrived, 5f, "하늘이님을 만났어요");
                PromoTween(80, k => lift(new[] { ("fv_a1", 0.3f) }));
                Do(() => log.Add("  만남 글 「" + System.Text.RegularExpressions.Regex.Replace(ga != null ? ga.EditorLabel ?? "" : "", "<[^>]+>", "") + "」"));
                Do(() => R0926GuideArrow.Stop());
                PvFrames(20);
                PromoRec(false);
                Do(() =>
                {
                    foreach (var id in new[] { "fv_a1", "fv_a2", "fv_a3" }) P2PManager.Instance?.RemoveTestUserAvatar(id);
                    FvAim(-3f, 0f);
                });
                Sleep(0.8f);
                // 목록에서 가고 싶은 곳 → 「○○으로 안내할까요?」 → 안내
                PromoRec(true);
                PvFrames(15);
                Do(() => Click("Dock0926/List_Button"));
                PvFrames(45);
                Wait(() => guideRow() >= 0, 15f, "안내할 장소 줄");
                PvFrames(20);
                Do(() => { int i = guideRow(); if (i >= 0) log.Add("  누른 줄 " + tapScreen(namePoint(ListRows()[i]))); });
                PvFrames(50);
                Do(() => Click("GuideAsk0926/Box0926/Buttons0926/Guide_YES"));
                PvFrames(45);
                Do(() => { ga = R0926GuideArrow.Instance; guideYaw = ga != null ? ga.EditorYaw : 0f; log.Add("  장소 안내 방향 " + guideYaw.ToString("0") + "° · " + (ga != null ? ga.EditorMeters.ToString("0") : "-") + "m"); });
                PvFrames(30);
                PromoTween(75, k => FvAim(-3f, Mathf.LerpAngle(0f, guideYaw, k)));
                PvFrames(90);
                Do(() => R0926GuideArrow.Stop());
                PvFrames(15);
                PromoRec(false);
            }

            // ── F09 지도 — 위치를 공유한 친구 ──
            if (FvWant("F09"))
            {
                FvSeg("F09_지도_친구");
                Do(() =>
                {
                    R0926MapTiles.EditorBase = null;   // 지도 타일은 운영 서버에서 읽기만
                    typeof(R0926MapTiles).GetField("info", SF)?.SetValue(null, null);
                    typeof(R0926MapTiles).GetField("infoRetryAt", SF)?.SetValue(null, 0f);
                    fvMapView = PlayerPrefs.HasKey("R0926Map.View") ? PlayerPrefs.GetString("R0926Map.View") : "";
                    PlayerPrefs.DeleteKey("R0926Map.View");   // 처음 열면 친구가 다 보이게
                    stubPost(mapJson());
                });
                Do(() => Click("Dock0926/List_Button"));
                Sleep(1.2f);
                Do(() => Modes()?.Show(1));
                Sleep(5f);   // 친구 핀 · 지도 타일
                Do(() => Modes()?.Show(0));
                Sleep(0.6f);
                Do(() => Click(ListX));
                Sleep(1.0f);
                // 미리 열 때는 타일이 오기 전이라 나라 전체로 맞춰 그 자리를 적어 둔다 — 지우고 다시 열면 타일 기준(동네)으로 맞춘다
                Do(() => PlayerPrefs.DeleteKey("R0926Map.View"));
                PromoRec(true);
                PvFrames(15);
                Do(() => Click("Dock0926/List_Button"));
                PvFrames(40);
                Do(() => Modes()?.Show(1));
                PvFrames(150);
                Do(() => Modes()?.Show(0));
                PvFrames(15);
                Do(() => Click(ListX));
                PvFrames(25);
                PromoRec(false);
            }

            // ── F08 하늘을 보면 — 날씨 → 근처 보물찾기 · 축제 · 핫플 · 친구 ──
            if (FvWant("F08"))
            {
                FvSeg("F08_하늘_날씨_축제_친구");
                Do(() =>
                {
                    foreach (var k in new[] { "Sky_Enabled", "Sky_Weather", "Sky_Events" }) PlayerPrefs.SetInt(k, 1);
                    PlayerPrefs.SetInt("Sky_Angle", 1);
                    foreach (var k in new[] { "Sky_StartCollapsed", "Sky_Swiped", "Sky_PinUsed" }) PlayerPrefs.SetInt(k, 0);
                    sky = UnityEngine.Object.FindAnyObjectByType<R0926SkyWeather>(FindObjectsInactive.Include);
                    pg = UnityEngine.Object.FindAnyObjectByType<R0926SkyPages>(FindObjectsInactive.Include);
                    if (sky != null) typeof(R0926SkyWeather).GetField("collapsed", F)?.SetValue(sky, false);
                    if (pg != null) typeof(R0926SkyPages).GetField("nextFriends", F)?.SetValue(pg, 0f);
                    fill();
                    InjectWeather();
                    AimCamera(-3f, 0f);
                });
                Sleep(1.0f);
                PromoRec(true);
                PvFrames(20);
                PromoTween(80, k => AimCamera(Mathf.Lerp(-3f, -45f, k), 0f));
                PromoBackdropFade("bg_sky.png", 30);
                Wait(() => pg != null && pg.EditorPageCount >= 4, 12f, "하늘 판 · 옆 장");
                PvFrames(90);
                foreach (var kind in new[] { R0926SkyPages.Kind.Hunt, R0926SkyPages.Kind.Festival, R0926SkyPages.Kind.Hot, R0926SkyPages.Kind.Friends })
                {
                    var kk = kind;
                    if (kk == R0926SkyPages.Kind.Hot) { Do(() => { if (R0926Nearby.HotPlaces.Count > 0) pg?.EditorGo(kk); }); FvFramesIf(() => R0926Nearby.HotPlaces.Count > 0, 80); continue; }
                    Do(() => pg?.EditorGo(kk));
                    PvFrames(80);
                }
                Do(() => pg?.EditorGo(R0926SkyPages.Kind.Weather));
                PvFrames(30);
                PromoTween(60, k => AimCamera(Mathf.Lerp(-45f, -3f, k), 0f));
                PromoBackdropFade("bg_city.png", 20);
                PvFrames(20);
                PromoRec(false);
                Do(() => log.Add("  하늘 장 " + (pg != null ? pg.EditorPageCount : -1) + " · 핫플 " + R0926Nearby.HotPlaces.Count + " · 축제 " + R0926Nearby.Festivals.Count + " · 보물찾기 " + R0926HuntList.Nearby.Count));
            }

            Do(() =>
            {
                Pp()?.SetFilterModeExternal(p2pWas);
                FvFinish();
                log.Add("PASS 기능 소개 촬영본 프레임 저장 끝 — " + fvRoot);
            });
        }
    }
}
