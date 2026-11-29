using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Redesign0926
{
    /// <summary>
    /// 11-29 대표님 「'숙소' 로 했을 때 아무것도 발생하지 않는데」 → 「응 해얄 거 다 해」: 「숙소」를 고른 동안만 상가정보 숙박업을 넓게(10km · 100곳) 받는다.
    ///  · storestay : 내 PC 가짜 가게 서버(127.0.0.1:5795 · stores_stub.py)에서 받는다 — 운영 서버에 묻지 않는다.
    ///    '전체'에선 숙박업을 묻지 않음 / 「숙소」 → 한 번 물음(반경 10000 · 100곳) · 가까운 가게와 같은 번호는 한 번만 · AR · 목록에 숙박업 /
    ///    조금 움직여도(1km 안) 다시 묻지 않음 / 관광공사 숙박과 같은 곳(이름 같고 150m 안)은 뺌 / '전체'로 돌아가면 숙박업을 버림 /
    ///    애견동반을 켜면 숙박업도 숨김 · 버림 / 404 → 다시 묻지 않음(쉬기) · 가까운 가게는 그대로 / 500 → 잠시 쉼.
    ///    끝나면 가짜 서버 주소 · 분류 · 애견동반 · 칩 · 저장값을 되돌린다 (로그엔 번호 · 개수만)
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanStoreStay()
        {
            const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
            var storesF = typeof(FilterManager).GetField("filterStores", NP);
            var fullF = typeof(FilterManager).GetField("currentFullAllocations", NP);
            var indF = typeof(FilterManager).GetField("currentIndicatorAllocations", NP);
            var distF = typeof(PlaceListManager).GetField("maxDisplayDistance", NP);
            string[] stayIds = { "st_s1", "st_s2", "st_s3", "st_s4", "st_s5" };
            float[] stayDist = { 120f, 400f, 900f, 1600f, 2800f };   // stores_stub.py 와 같다
            const string FakeTour = "pt_storestay_tour";

            StoreManager stm = null;
            var catWas = FilterManager.CategoryFilterState.All;
            bool petWas = false, storesWas = true, stubOk = false;
            int stayHits = 0;
            float shown = 5000f;

            FilterManager Fm() => UnityEngine.Object.FindAnyObjectByType<FilterManager>();
            bool PetOn() => Fm() != null && Fm().PetState == FilterManager.PetFriendlyFilterState.OnlyPetFriendly;
            bool StoresOn() => Fm() != null && storesF?.GetValue(Fm()) is bool b && b;
            int StayHits() => int.TryParse(StoresDev("/dev/stayhits"), out int h) ? h : -1;
            int NearHits() => int.TryParse(StoresDev("/dev/hits"), out int h) ? h : -1;
            HashSet<string> Alloc(bool fullOnly)
            {
                var s = new HashSet<string>();
                var fm = Fm();
                if (fm == null) return s;
                foreach (var f in fullOnly ? new[] { fullF } : new[] { fullF, indF })
                    if (f?.GetValue(fm) is HashSet<string> set)
                        foreach (var u in set) if (u.StartsWith(StoreManager.Prefix)) s.Add(u.Substring(StoreManager.Prefix.Length));
                return s;
            }
            HashSet<string> Spawned()
            {
                var s = new HashSet<string>();
                if (stm == null) return s;
                foreach (var kv in stm.GetSpawnedObjects()) if (kv.Value != null && kv.Value.activeSelf) s.Add(kv.Key);
                foreach (var kv in stm.GetIndicatorOnlyObjects()) if (kv.Value != null && kv.Value.activeSelf) s.Add(kv.Key);
                return s;
            }
            string Ids(IEnumerable<string> s) => string.Join(",", s.OrderBy(x => x, StringComparer.Ordinal).Select(x => x.Replace("st_", "")));
            string RowIds() { var p = Plm(); return p == null ? "" : Ids(p.ShownEntries.Where(e => e.data is StoreData).Select(e => e.id)); }
            string Cache() => stm == null ? "" : Ids(stm.GetCachedPlaces().Select(c => c.rawId));
            bool AnyStayKept() => stm != null && stm.GetPlaceDataMap().Keys.Any(k => k.StartsWith("st_s"));
            // 보이는 거리(목록 슬라이더) 안의 숙박업 + 가까운 가게 숙소 4
            string Expect(params string[] skip)
            {
                var l = new List<string> { "st_t4" };
                for (int i = 0; i < stayIds.Length; i++) if (stayDist[i] <= shown && Array.IndexOf(skip, stayIds[i]) < 0) l.Add(stayIds[i]);
                return Ids(l);
            }
            void Realloc() { Fm()?.TriggerReallocation(); Plm()?.UpdateUI(); }
            void Cat(FilterManager.CategoryFilterState c) => Fm()?.SetCategory(c);
            void AskAgain() { var h = Fm() != null ? Fm().Here : Vector2.zero; stm.RefreshCache(h.x, h.y); }
            void After(Action a, Func<bool> until, string what)
            {
                Do(a);
                Sleep(0.6f);
                Do(Realloc);
                Wait(until, 12f, what);
                Do(() => Plm()?.UpdateUI());
                Sleep(0.3f);
            }

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Wait(() => DataManager.Instance != null && DataManager.Instance.GetSpawnedObjects().Count > 0, 40f, "주변 장소가 AR 에 뜸");
            Wait(() => { stm = StoreManager.Instance; return stm != null && stm.IsCacheReady && !stm.EditorFetching; }, 30f, "가게 매니저 준비됨");
            Wait(() => { var tm = TourAPIManager.Instance; return tm == null || (tm.IsCacheReady && tm.IsDataLoaded() && !TourFetching(tm)); }, 60f, "관광공사 자료 받기 끝남");
            Check(() => stm != null && storesF != null && fullF != null && indF != null && distF != null && TourAPIManager.Instance != null, "시험에 쓸 안쪽 값을 모두 찾음");
            Do(() =>
            {
                var fm = Fm();
                catWas = fm != null ? fm.CategoryState : FilterManager.CategoryFilterState.All;
                petWas = PetOn();
                storesWas = StoresOn();
                StashStoresPrefs();
                if (fm != null && catWas != FilterManager.CategoryFilterState.All) fm.SetCategory(FilterManager.CategoryFilterState.All);
                if (petWas) ClickToggle("PetFriendlyToggle");
                if (!storesWas) ClickToggle("StoresToggle");
                stubOk = StoresDev("/dev/reset") == "ok" && StoresDev("/dev/staymode?m=ok") == "ok";
                StoreManager.EditorBase = StoresStub;
                stm.EditorRefetch();
                shown = Plm() != null && distF.GetValue(Plm()) is float f ? f : 5000f;
                log.Add($"  시작 — 목록 보이는 거리 {shown:0}m · 숙박업 {stm.EditorStayCount}");
            });
            Check(() => stubOk, "가짜 가게 서버(5795)가 떠 있음");
            Wait(() => stm != null && !stm.EditorFetching && stm.GetCachedPlaces().Count == 6, 15f, "가짜 서버에서 가까운 가게 6곳 받음");
            Sleep(4f);   // 걸으며 따라가기(3초마다)가 한 번 돈다 — '전체'에선 숙박업을 묻지 않아야 한다
            Check(() => StayHits() == 0 && stm.EditorStayCount == -1 && Cache() == "t1,t2,t3,t4,t5,t6",
                  "'전체' — 숙박업은 묻지 않음 · 가까운 가게 6곳만");

            // 숙소 — 한 번 묻고 AR · 목록에 숙박업
            After(() => Cat(FilterManager.CategoryFilterState.Stay), () => stm.EditorStayCount > 0 && Ids(Alloc(false)) == Expect(), "「숙소」 — 숙박업을 받아 배분됨");
            Check(() =>
            {
                string last = StoresDev("/dev/staylast");
                log.Add($"  숙소 — 물은 횟수 {StayHits()} · 요청 {last} · 받은 숙박업 {stm.EditorStayCount} · 빛 캐시 {Cache()} · 배분 {Ids(Alloc(false))} · 3D {Ids(Alloc(true))} · 목록 {RowIds()}");
                return StayHits() == 1 && last == "radius=10000&limit=100" && stm.EditorStayCount == 6
                       && Cache() == "s1,s2,s3,s4,s5,t1,t2,t3,t4,t5,t6"
                       && stm.GetCachedPlaces().Count(c => c.rawId == "st_t4") == 1
                       && stm.GetCachedPlaces().All(c => c.sourceManager == "Store" && c.filterKey == "stores" && !c.petFriendly);
            }, "「숙소」 — 한 번 물음(반경 10000 · 100곳) · 가까운 가게와 같은 번호(숙소 4)는 한 번만 · 빛 캐시 = 가까운 가게 6 + 숙박업 5");
            Wait(() => { var f = Alloc(true); return f.Count > 0 && f.All(id => stm.GetSpawnedObjects().TryGetValue(id, out var g) && g != null && g.activeSelf); }, 20f,
                 "3D 로 고른 숙박업이 모두 뜸");
            Do(() => Plm()?.UpdateUI());
            Sleep(0.3f);
            Shot("storestay_ar");
            Check(() => Ids(Alloc(false)) == Expect() && Ids(Spawned()) == Expect() && RowIds() == Expect() && Alloc(true).Contains("st_s1"),
                  "「숙소」 — AR(3D · 화살표) · 목록에 숙박업이 보이는 거리 안에서 전부 (가까운 120m 호텔은 3D)");
            Check(() =>
            {
                var s1 = stm.GetPlaceDataMap().TryGetValue("st_s1", out var s) ? s : null;
                string ov = s1 != null ? StoreManager.Overview(s1) : "";
                return s1 != null && s1.category == "stay" && ov.StartsWith("호텔/리조트") && s1.tel == "02-000-0101";
            }, "숙박업 정보 — 업종(호텔/리조트) · 전화 · 출처는 가까운 가게와 같은 길");

            // 조금 움직여도(1km 안) · 배분이 다시 받아도 다시 묻지 않는다
            Do(AskAgain);
            Sleep(4f);
            Check(() => StayHits() == 1 && stm.EditorStayCount == 6, "같은 자리 — 다시 받기 · 걸으며 따라가기가 돌아도 숙박업은 다시 묻지 않음");

            // 관광공사 숙박과 같은 곳 — 관광공사 쪽만 (이름 띄어쓰기만 다르고 150m 안)
            Do(() =>
            {
                var s3 = stm.GetPlaceDataMap()["st_s3"];
                TourAPIManager.Instance.GetPlaceDataMap()[FakeTour] = new TourPlaceData
                {
                    contentid = FakeTour, contenttypeid = "32", title = "시험펜션 셋", mapy = s3.lat + 0.0004, mapx = s3.lon, petFriendly = false, stayOnly = true
                };
                stm.EditorStayRefetch();
            });
            Wait(() => StayHits() == 2 && !stm.EditorStayFetching, 10f, "숙박업 다시 받음");
            Sleep(0.6f);
            Do(Realloc);
            Wait(() => !Alloc(false).Contains("st_s3"), 10f, "관광공사와 같은 펜션이 빠짐");
            Check(() =>
            {
                log.Add($"  관광공사 같은 곳 — 빛 캐시 {Cache()} · 배분 {Ids(Alloc(false))}");
                return Cache() == "s1,s2,s4,s5,t1,t2,t3,t4,t5,t6" && Ids(Alloc(false)) == Expect("st_s3") && StoreManager.NameKey("시험 펜션 셋") == StoreManager.NameKey("시험펜션셋");
            }, "관광공사 숙박과 같은 곳(이름 같고 150m 안) — 상가정보 쪽은 뺌 (관광공사 쪽에 사진 · 소개가 있다)");
            Do(() =>
            {
                TourAPIManager.Instance.GetPlaceDataMap().Remove(FakeTour);
                stm.EditorStayRefetch();
            });
            Wait(() => StayHits() == 3 && !stm.EditorStayFetching && Cache().Contains("s3"), 10f, "관광공사 시험 숙박을 지우면 펜션이 돌아옴");

            // '전체' — 숙박업을 버린다 (가까운 가게만)
            After(() => Cat(FilterManager.CategoryFilterState.All), () => stm.EditorStayCount == -1 && Alloc(false).Count == 6 && !AnyStayKept(), "'전체' — 숙박업이 빠짐");
            Check(() => stm.EditorStayCount == -1 && Cache() == "t1,t2,t3,t4,t5,t6" && Ids(Alloc(false)) == "t1,t2,t3,t4,t5,t6" && !AnyStayKept() && !RowIds().Contains("s"),
                  "'전체'로 돌아가면 — 숙박업을 버림 · AR · 목록 · 정보에서 빠지고 가까운 가게 6곳 그대로");

            // 애견동반 — 숙박업도 숨기고 버린다
            After(() => Cat(FilterManager.CategoryFilterState.Stay), () => stm.EditorStayCount == 6 && Ids(Alloc(false)) == Expect(), "다시 「숙소」 — 숙박업 받음");
            After(() => ClickToggle("PetFriendlyToggle"), () => PetOn() && Alloc(false).Count == 0 && Spawned().Count == 0, "애견동반을 켜면 가게 · 숙박업이 빠짐");
            Check(() => PetOn() && stm.EditorStayCount == -1 && Alloc(false).Count == 0 && Spawned().Count == 0 && RowIds() == "",
                  "애견동반 — 숙박업 자료엔 애견동반이 없다 · AR · 목록에서 빠지고 받은 숙박업도 버림");
            After(() => ClickToggle("PetFriendlyToggle"), () => !PetOn() && stm.EditorStayCount == 6 && Ids(Alloc(false)) == Expect(), "애견동반을 끄면 숙박업을 다시 받음");

            // 404 — 서버에 숙박업 길이 없다 → 다시 묻지 않는다 · 가까운 가게는 그대로
            After(() => Cat(FilterManager.CategoryFilterState.All), () => stm.EditorStayCount == -1, "'전체'");
            Do(() => { StoresDev("/dev/staymode?m=404"); stayHits = StayHits(); });
            After(() => Cat(FilterManager.CategoryFilterState.Stay), () => StayHits() == stayHits + 1 && !stm.EditorStayFetching, "「숙소」 — 404 응답 받음");
            After(() => Cat(FilterManager.CategoryFilterState.All), () => stm.EditorStayCount == -1, "'전체'");
            After(() => Cat(FilterManager.CategoryFilterState.Stay), () => Ids(Alloc(false)) == "t4", "다시 「숙소」 — 가까운 가게 숙소만");
            Sleep(4f);
            Check(() =>
            {
                log.Add($"  404 — 물은 횟수 {StayHits() - stayHits} · 쉬는 중 {stm.EditorStayResting} · 배분 {Ids(Alloc(false))} · 목록 {RowIds()} · 가까운 가게 물은 횟수 {NearHits()}");
                return StayHits() == stayHits + 1 && stm.EditorStayResting && stm.EditorStayCount == -1 && Ids(Alloc(false)) == "t4" && RowIds() == "t4" && Cache() == "t1,t2,t3,t4,t5,t6";
            }, "404(서버에 숙소 길 없음 · 예전 서버) — 다시 「숙소」를 골라도 30분 동안 묻지 않음 · 가까운 가게 숙소는 그대로");

            // 500 — 잠시 쉰다 (받은 것 없음 · 가까운 가게 그대로)
            Do(() => { StoresDev("/dev/staymode?m=500"); stayHits = StayHits(); stm.EditorStayRefetch(); });
            Wait(() => StayHits() == stayHits + 1 && !stm.EditorStayFetching, 10f, "500 응답 받음");
            Do(AskAgain);
            Sleep(4f);
            Check(() => StayHits() == stayHits + 1 && stm.EditorStayResting && stm.EditorStayCount == -1 && Ids(Alloc(false)) == "t4",
                  "500(서버 오류) — 잠시(8초부터 늘려 가며) 묻지 않음 · 가까운 가게 숙소는 그대로");

            // 되돌리기
            Do(() =>
            {
                TourAPIManager.Instance?.GetPlaceDataMap().Remove(FakeTour);
                var fm = Fm();
                if (fm != null && fm.CategoryState != catWas) fm.SetCategory(catWas);
                if (PetOn() != petWas) ClickToggle("PetFriendlyToggle");
                if (StoresOn() != storesWas) ClickToggle("StoresToggle");
            });
            Sleep(0.6f);
            Do(() =>
            {
                StoresFinish();
                StoresDev("/dev/reset");
                Realloc();
                log.Add("  되돌림: 분류 " + Fm()?.CategoryState + " · 애견동반 " + (PetOn() ? "켜짐" : "꺼짐") + " · 공공데이터 칩 " + (StoresOn() ? "켜짐" : "꺼짐"));
            });
            Sleep(0.4f);
            Check(() => StoreManager.EditorBase == null && Fm() != null && Fm().CategoryState == catWas && PetOn() == petWas && StoresOn() == storesWas
                        && SessionState.GetString(StoresBackupKey, "") == "" && !TourAPIManager.Instance.GetPlaceDataMap().ContainsKey(FakeTour),
                  "되돌림 — 가짜 서버 주소 없앰 · 분류 · 애견동반 · 칩 · 저장값 처음대로 · 관광공사 시험 숙박 지움");
        }
    }
}
