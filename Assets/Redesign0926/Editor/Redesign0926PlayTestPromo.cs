using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-17 피움컷 홍보 영상 촬영본 (promovideo) — 대표님 「앱 사용하는 장면 인상적인 걸 위주로 피움컷에 화면 내용을 보여주고 앱의 장점을 편집 의뢰」.
    /// 스토어 사진(storeshots)과 같은 준비(광화문 가상 위치 · 흐린 도시 배경 · 앱 쪽에만 넣는 축제 · 보물찾기 · 근처 친구)에서
    /// 시작화면 → 거리의 3D 보물상자가 다가와 열림 → 근처 목록 · 지도 → 하늘로 고개를 들면 날씨 → 가게 메뉴 담기 · 주문 · 사장님 주문함을
    /// 끊지 않고 돌리며 매 프레임 그림을 저장한다(30프레임 고정 — petvideo 와 같은 PvTick). 운영 DB 에 아무것도 만들지 않는다(가게 메뉴는 읽기만, 주문은 넣지 않는다).
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static RawImage promoFade;

        // n 프레임 동안 k(0→1, 부드럽게)를 넘겨 준다
        private static void PromoTween(int frames, Action<float> set)
        {
            int start = -1;
            steps.Enqueue(() =>
            {
                if (start < 0) start = Time.frameCount;
                float k = Mathf.Clamp01((Time.frameCount - start) / (float)frames);
                set(k * k * (3f - 2f * k));
                if (k < 1f) return false;
                start = -1;
                return true;
            });
        }

        // 배경 그림을 n 프레임에 걸쳐 바꾼다 — 같은 캔버스 위에 새 그림을 겹쳐 서서히 드러낸 뒤 바닥 그림으로 넘긴다
        private static void PromoBackdropFade(string file, int frames)
        {
            Do(() =>
            {
                if (backdrop == null) { Backdrop(file); return; }
                if (promoFade == null)
                {
                    var go = new GameObject("PromoFade", typeof(RectTransform), typeof(RawImage));
                    go.transform.SetParent(backdrop.transform.parent, false);
                    var rt = (RectTransform)go.transform;
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                    promoFade = go.GetComponent<RawImage>();
                    promoFade.raycastTarget = false;
                }
                var tex = new Texture2D(2, 2);
                tex.LoadImage(File.ReadAllBytes(Path.Combine(storeSrc, file)));
                promoFade.texture = tex;
                promoFade.color = new Color(1f, 1f, 1f, 0f);
                promoFade.gameObject.SetActive(true);
            });
            PromoTween(frames, k => { if (promoFade != null) promoFade.color = new Color(1f, 1f, 1f, k); });
            Do(() =>
            {
                if (promoFade == null || backdrop == null) return;
                backdrop.texture = promoFade.texture;
                promoFade.gameObject.SetActive(false);
            });
        }

        private static void PromoRec(bool on)
        {
            Do(() =>
            {
                if (on) { Time.captureFramerate = 30; pvRec = true; EditorApplication.update -= PvTick; EditorApplication.update += PvTick; }
                else { pvRec = false; EditorApplication.update -= PvTick; Time.captureFramerate = 0; }
            });
        }

        private static void PlanPromoVideo()
        {
            const string huntTitle = "광화문 가을 보물찾기", prize = "아메리카노 기프티콘";
            FilterManager Fm() => UnityEngine.Object.FindAnyObjectByType<FilterManager>();
            P2PUserFilterPanel Pp() => UnityEngine.Object.FindAnyObjectByType<P2PUserFilterPanel>();
            R0926ShopMenuPage Menu() => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926ShopMenuPage : null;
            R0926ShopCartPage Cart() => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926ShopCartPage : null;
            var p2pWas = UserFilterMode.All;
            var catWas = FilterManager.CategoryFilterState.All;
            bool festWas = false;
            GameObject chestGo = null; R0926HuntChest chest = null;
            Vector3 chestFar = Vector3.zero, chestNear = Vector3.zero;
            ScrollRect listScroll = null;
            Action fill = () =>
            {
                StoreFestivals(false);
                SkyTakeHunts(StoreHuntJson(false, huntTitle, prize));
                P2PManager.Instance?.InjectTestUsersData(HomeFriends("하늘이", "바다"));
            };

            // 0) 시작화면부터 녹화
            Do(() =>
            {
                pvDir = dir;
                SessionState.SetBool(LoginReadyKey, true);   // 플레이를 끄면 덜어 둔 로그인 저장값을 되돌린다
                Backdrop("bg_city.png");
                DeviceFov();
                foreach (var id in CardHide) HiddenPlaces.Hide(id);
                R0926Nearby.EditorBase = R0926HuntApi.EditorBase = "http://127.0.0.1:9";
                R0926HuntApi.EditorTestUser = "hunt_test_store";   // 보물찾기 목록을 받아 두게 — 주소가 닿지 않아 아무 데도 안 간다
            });
            PromoRec(true);
            Wait(() => !BootOverlay.Showing, 40f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                R0926ShopCart.Clear();
                shRun = true;   // 끝나면 ShFinish 가 가게 화면 · 가짜 대답을 정리
            });
            PromoRec(false);   // 주변 장소를 받는 동안은 찍지 않는다
            Sleep(8f);
            Do(() =>
            {
                HidePrivatePlaces();
                HideAddressLine();
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                P2PManager.Instance?.RemoveTestUserAvatar("3");
                var fp = Pp();
                if (fp != null) { p2pWas = fp.GetCurrentFilterMode(); fp.SetFilterModeExternal(UserFilterMode.All); }
                catWas = Fm() != null ? Fm().CategoryState : catWas;
                Fm()?.SetCategory(FilterManager.CategoryFilterState.All);
                fill();
                AimCamera(-3f, 0f);
                // 거리에 놓인 3D 보물상자 — 멀리서 시작
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Redesign0926/Prefabs/HuntTreasure0926.prefab");
                chestGo = prefab != null ? UnityEngine.Object.Instantiate(prefab) : null;
                chest = chestGo != null ? chestGo.GetComponentInChildren<R0926HuntChest>() : null;
                var cam = Camera.main;
                if (chestGo != null && cam != null)
                {
                    Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
                    chestFar = cam.transform.position + f * 9.5f + Vector3.down * 0.9f + cam.transform.right * 0.6f;
                    chestNear = cam.transform.position + f * 4.2f + Vector3.down * 0.55f;
                    chestGo.transform.position = chestFar;
                }
            });
            Sleep(1.0f);

            // 1) 거리의 보물상자가 다가온다 → 열림 → 찾은 보물 카드
            PromoRec(true);
            PvFrames(30);
            PromoTween(75, k => { if (chestGo != null) chestGo.transform.position = Vector3.Lerp(chestFar, chestNear, k); });
            PvFrames(30);
            Do(() =>
            {
                if (chest != null)
                {
                    chestGo.transform.Find("Twinkle")?.SetParent(chest.transform, true);
                    chest.transform.SetParent(null, true);
                    UnityEngine.Object.Destroy(chestGo);
                }
                R0926HuntCelebrate.EditorHoldOpen = 0.6f;
                R0926HuntCelebrate.Show(0, huntTitle, 1, 30, false, prize, "우팡", "chest", null, chest);
            });
            Wait(() => R0926HuntCelebrate.EditorPhase == "Open", 8f, "두근두근 → 짜잔");
            Do(() => R0926HuntCelebrate.EditorHoldOpen = -1f);
            Wait(() => R0926HuntCelebrate.EditorPhase == "Done", 12f, "찾은 보물 카드");
            PvFrames(100);
            Do(CloseCelebrate);
            PvFrames(20);
            PromoRec(false);

            // 2) 근처 목록 — 축제 · 보물찾기 · 근처 친구 · 가게 → 천천히 내려 보기 → 지도
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.2f);
            Do(() => { festWas = ChipOn("FestivalToggle"); if (!festWas) ClickToggle("FestivalToggle"); fill(); });
            Wait(() => Shown(PlaceListManager.EntryKind.Festival) >= 3 && NearHuntRows() >= 2 && Shown(PlaceListManager.EntryKind.Person) > 0, 15f, "축제 · 근처 보물찾기 · 근처 친구");
            Sleep(1.0f);
            Do(fill);
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            Sleep(1.2f);
            PromoRec(true);
            PvFrames(20);
            Do(() => Click("Dock0926/List_Button"));
            PvFrames(70);
            Do(() =>
            {
                var lp = Find("ListPanel");
                listScroll = null;
                if (lp != null)
                    foreach (var sr in lp.GetComponentsInChildren<ScrollRect>(false))
                        if (sr.vertical && (listScroll == null || ((RectTransform)sr.transform).rect.height > ((RectTransform)listScroll.transform).rect.height)) listScroll = sr;
                log.Add("  목록 스크롤 " + (listScroll != null ? listScroll.name : "없음"));
            });
            PromoTween(90, k => { if (listScroll != null) listScroll.verticalNormalizedPosition = Mathf.Lerp(1f, 0.55f, k); });
            PvFrames(30);
            PromoTween(45, k => { if (listScroll != null) listScroll.verticalNormalizedPosition = Mathf.Lerp(0.55f, 1f, k); });
            PvFrames(20);
            Do(() => Modes()?.Show(1));
            PvFrames(120);
            Do(() => Modes()?.Show(0));
            PvFrames(15);
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            PvFrames(30);
            PromoRec(false);
            Do(() =>
            {
                if (!festWas && ChipOn("FestivalToggle")) ClickToggle("FestivalToggle");
                Pp()?.SetFilterModeExternal(p2pWas);
                Fm()?.SetCategory(catWas);
                InjectWeather();
            });
            Sleep(1.0f);

            // 3) 하늘로 고개를 들면 날씨판
            PromoRec(true);
            PvFrames(20);
            PromoTween(80, k => AimCamera(Mathf.Lerp(-3f, -45f, k), 0f));
            PromoBackdropFade("bg_sky.png", 30);
            PvFrames(110);
            PromoRec(false);

            // 4) 가게 — 메뉴판 → 담기 → 장바구니(매장 · 포장) → 사장님 주문함
            Do(() => { AimCamera(-3f, 0f); Backdrop("bg_city.png"); });
            Do(() => R0926ShopSheet.I?.Push(new R0926ShopMenuPage(SsShop, SsShopName)));
            Wait(() => Menu() != null && Menu().Menu != null && !R0926ShopSheet.Locked, 12f, "메뉴판");
            Sleep(3.5f);   // 사진을 받을 틈
            Do(() => R0926ShopSheet.I?.CloseAll());
            Sleep(1.0f);
            PromoRec(true);
            PvFrames(15);
            Do(() => R0926ShopSheet.I?.Push(new R0926ShopMenuPage(SsShop, SsShopName)));
            Wait(() => Menu() != null && Menu().Menu != null && !R0926ShopSheet.Locked, 12f, "메뉴판 다시");
            PvFrames(60);
            for (int pick = 0; pick < 2; pick++)
            {
                int want = pick;
                Do(() =>
                {
                    var m = Menu()?.Menu;
                    int n = 0;
                    if (m != null)
                        foreach (var it in m.items)
                        {
                            if (it.groups.Count > 0 || it.Soldout) continue;
                            if (n++ != want) continue;
                            R0926ShopCart.Add(SsShop, SsShopName, new R0926ShopLine { id = it.id, name = it.name, photo = it.thumb, basePrice = it.price, unit = it.price, qty = 1 });
                            break;
                        }
                    log.Add("  담음 " + R0926ShopCart.Count + "개 · " + R0926ShopApi.Won(R0926ShopCart.Total));
                });
                PvFrames(35);
            }
            PvFrames(20);
            Do(() => Menu()?.OpenCart());
            Wait(() => Cart() != null && !R0926ShopSheet.Locked, 5f, "장바구니");
            PvFrames(60);
            Do(() =>
            {
                var seg = Cart()?.Body.Find("Segment");
                foreach (var b in seg != null ? seg.GetComponentsInChildren<Button>(false) : new Button[0])
                    if (b.GetComponentInChildren<Text>(false)?.text == "포장주문") { b.onClick.Invoke(); break; }
            });
            PvFrames(50);
            Do(() => { R0926ShopSheet.I?.CloseAll(); R0926ShopCart.Clear(); });
            PvFrames(25);
            PromoRec(false);

            Do(() =>
            {
                R0926HuntCelebrate.EditorHoldOpen = -1f;
                foreach (var id in CardHide) HiddenPlaces.Unhide(id);
                P2PManager.Instance?.RemoveTestUserAvatar("hl_f1");
                P2PManager.Instance?.RemoveTestUserAvatar("hl_f2");
                R0926Nearby.EditorBase = null;
                R0926HuntApi.EditorBase = null;
                R0926HuntApi.EditorTestUser = null;
                if (promoFade != null) { UnityEngine.Object.Destroy(promoFade.gameObject); promoFade = null; }
                log.Add("PASS 홍보 촬영본 프레임 저장 끝 — " + pvDir);
            });
        }
    }
}
