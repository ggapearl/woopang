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
    /// 12-19 해외 장소(WorldManager · Overture) — 대표님 「우리나라에서 필터링하는 것과 같이 분류해서 · 카테고리 선택해서 보이도록 하는 로직은 동일하게」.
    ///  · world : 시부야(35.6595, 139.7005)로 옮겨 운영 서버 /api/world/near 에서 받는다(읽기만 — 서버에 쓰지 않는다).
    ///    받기(8개 칩 분류만 · World · stores 칩 · world_ 번호) → AR 배분(음식점 · 카페 · 샵은 가게 한도 6 · 숙소는 숙박 한도 4) · 3D 앞면은 분류 스티커 ·
    ///    목록 줄 그림 · 분류를 고르면 그 분류만 · 「공공데이터」 칩 끄고 켜기 · 애견동반을 켜면 빠짐 ·
    ///    상세 「Presented by Overture Maps Foundation」 한 줄 · 출처 글.
    ///    끝나면 분류 · 애견동반 · 칩 · 저장값을 되돌린다
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanWorld()
        {
            const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
            var fullF = typeof(FilterManager).GetField("currentFullAllocations", NP);
            var indF = typeof(FilterManager).GetField("currentIndicatorAllocations", NP);
            var overviewF = typeof(DoubleTap3D).GetField("overview", NP);
            var photoKey = typeof(R0926PlaceRows).GetMethod("PhotoKey", NP);
            string[] chips = { "shop", "food", "cafe", "stay", "park", "sport", "landmark", "toilet" };

            WorldManager wm = null;
            DoubleTap3D dt = null;
            var catWas = FilterManager.CategoryFilterState.All;
            bool petWas = false, storesWas = true;

            FilterManager Fm() => UnityEngine.Object.FindAnyObjectByType<FilterManager>();
            bool FmBool(string f) => Fm() != null && typeof(FilterManager).GetField(f, NP)?.GetValue(Fm()) is bool b && b;
            bool PetOn() => Fm() != null && Fm().PetState == FilterManager.PetFriendlyFilterState.OnlyPetFriendly;
            bool StoreFocus() => FmBool("filterStores") && !FmBool("filterPublicData") && !FmBool("filterSubway") && !FmBool("filterTrain") && !FmBool("filterTerminal");
            HashSet<string> Alloc(bool fullOnly)
            {
                var s = new HashSet<string>();
                var fm = Fm();
                if (fm == null) return s;
                foreach (var f in fullOnly ? new[] { fullF } : new[] { fullF, indF })
                    if (f?.GetValue(fm) is HashSet<string> set)
                        foreach (var u in set) if (u.StartsWith(WorldManager.Prefix)) s.Add(u.Substring(WorldManager.Prefix.Length));
                return s;
            }
            HashSet<string> Visible()
            {
                var s = new HashSet<string>();
                if (wm == null) return s;
                foreach (var kv in wm.GetSpawnedObjects()) if (kv.Value != null && kv.Value.activeSelf) s.Add(kv.Key);
                foreach (var kv in wm.GetIndicatorOnlyObjects()) if (kv.Value != null && kv.Value.activeSelf) s.Add(kv.Key);
                return s;
            }
            string CatOf(string id) => wm != null && wm.GetPlaceDataMap().TryGetValue(id, out var w) ? w.category : "?";
            string ByCat(IEnumerable<string> ids) => string.Join(" · ", ids.GroupBy(CatOf).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count()));
            int CachedIn(string cat) => wm == null ? 0 : wm.GetCachedPlaces().Count(c => c.category == cat);
            List<PlaceListManager.ListEntry> Rows()
            {
                var p = Plm();
                return p == null ? new List<PlaceListManager.ListEntry>() : p.ShownEntries.Where(e => e.data is WorldData).ToList();
            }
            void Realloc() { Fm()?.TriggerReallocation(); Plm()?.UpdateUI(); }
            void After(Action a, Func<bool> until, string what)
            {
                Do(a);
                Sleep(0.6f);
                Do(Realloc);
                Wait(until, 10f, what);
                Do(() => Plm()?.UpdateUI());
                Sleep(0.3f);
            }
            bool StickerFace(GameObject go, string category)
            {
                var d = go != null ? go.GetComponentInChildren<ImageDisplayController>(true) : null;
                if (d == null || d.cubeRenderer == null || d.cubeRenderer.sharedMaterial == null) return false;
                var m = d.cubeRenderer.sharedMaterial;
                var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                var want = Resources.Load<Texture2D>(WorldManager.StickerPath(category));
                return want != null && tex == want;
            }
            // 그 분류를 골랐을 때 — 받은 것 중 그 분류가 있으면 배분이 모두 그 분류, 없으면 해외 장소 없음
            void CatCase(FilterManager.CategoryFilterState state, string cat)
            {
                After(() => Fm()?.SetCategory(state), () => { var a = Alloc(false); return CachedIn(cat) == 0 ? a.Count == 0 : a.Count > 0 && a.All(id => CatOf(id) == cat); }, cat + " 분류로 다시 배분");
                Check(() =>
                {
                    var a = Alloc(false);
                    var rows = Rows();
                    bool ok = CachedIn(cat) == 0 ? a.Count == 0 && rows.Count == 0
                            : a.Count > 0 && a.All(id => CatOf(id) == cat) && rows.Count > 0 && rows.All(r => (r.data as WorldData)?.category == cat);
                    log.Add($"  {cat} — 받은 것 {CachedIn(cat)} · 배분 {a.Count} ({ByCat(a)}) · 목록 {rows.Count}");
                    return ok;
                }, $"분류 {cat} — AR · 목록 모두 {cat} 해외 장소만");
            }

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() =>
            {
                if (Active("LoginPromptPanel")) BackNow();
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
            });
            Do(() => InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState()));
            Do(() =>
            {
                var fm = Fm();
                catWas = fm != null ? fm.CategoryState : FilterManager.CategoryFilterState.All;
                petWas = PetOn();
                storesWas = FmBool("filterStores");
                StashStoresPrefs();
                if (fm != null && catWas != FilterManager.CategoryFilterState.All) fm.SetCategory(FilterManager.CategoryFilterState.All);
                if (petWas) ClickToggle("PetFriendlyToggle");
                if (!storesWas) ClickToggle("StoresToggle");
                var h = fm != null ? fm.Here : Vector2.zero;
                log.Add($"  자리 {h.x:0.0000}, {h.y:0.0000} · 해외 매니저 {(WorldManager.Instance != null ? "있음" : "없음")}");
            });
            Check(() => fullF != null && indF != null && overviewF != null && photoKey != null && WorldManager.Instance != null, "시험에 쓸 안쪽 값 · 해외 매니저를 모두 찾음");
            Wait(() => { wm = WorldManager.Instance; return wm != null && wm.IsCacheReady && !wm.EditorFetching && wm.GetCachedPlaces().Count > 0; }, 45f, "운영 서버에서 해외 장소를 받음 (시부야)");
            Check(() =>
            {
                var c = wm.GetCachedPlaces();
                var map = wm.GetPlaceDataMap();
                log.Add($"  받은 것 {c.Count}곳 — {string.Join(" · ", c.GroupBy(x => x.category).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count()))} · 쉬는 중 {wm.EditorDormant}");
                return c.Count > 0 && c.All(x => x.sourceManager == WorldManager.SourceName && x.filterKey == "stores" && x.uniqueId == WorldManager.Prefix + x.rawId
                                                 && x.rawId.StartsWith("ov_") && chips.Contains(x.category) && !x.petFriendly && map.ContainsKey(x.rawId));
            }, "받기 — 8개 칩 분류만(종교 · 문화는 랜드마크) · World · 「공공데이터」 칩(stores) · world_ov_ 번호 · 애견동반 아님");

            // AR — 전체에서 한국과 같은 한도
            Wait(() => Alloc(false).Count > 0, 15f, "해외 장소가 배분됨");
            Wait(() => { var f = Alloc(true); return f.Count > 0 && f.All(id => wm.GetSpawnedObjects().TryGetValue(id, out var g) && g != null && g.activeSelf); }, 20f, "3D 로 고른 해외 장소가 모두 3D 로 뜸");
            Sleep(1.0f);
            Shot("world_ar");
            Check(() =>
            {
                var all = Alloc(false);
                var full = Alloc(true);
                int shop = all.Count(id => WorldManager.IsShopCategory(CatOf(id)));
                int stay = all.Count(id => CatOf(id) == "stay");
                bool focus = StoreFocus();
                log.Add($"  배분 {all.Count}곳 ({ByCat(all)}) · 3D {full.Count} · 화살표만 {all.Count - full.Count} · 보이는 {Visible().Count} · 가게류 {shop}{(focus ? " (공공데이터 칩만 켜져 한도 없음)" : " / 한도 6")} · 숙소 {stay} / 한도 4");
                return all.Count > 0 && (focus || shop <= 6) && stay <= 4 && Visible().SetEquals(all);
            }, "AR — 음식점 · 카페 · 샵은 근처 가게 한도(6) · 숙소는 숙박 한도(4) · 배분된 것만 보임");
            Check(() =>
            {
                var full = Alloc(true);
                var bad = full.Where(id => !(wm.GetSpawnedObjects().TryGetValue(id, out var go) && StickerFace(go, CatOf(id)))).ToList();
                log.Add($"  3D 앞면 스티커 아닌 것 {bad.Count}곳" + (bad.Count > 0 ? " — " + ByCat(bad) : ""));
                return full.Count > 0 && bad.Count == 0;
            }, "3D 앞면은 분류 스티커 (랜드마크는 새 금색 스티커)");
            ObjectCountUI Pill() => DataManager.Instance != null ? DataManager.Instance.objectCountUI : null;
            Wait(() => Pill() != null && Pill().CurrentCount >= Visible().Count, 20f, "위 알약이 떠 있는 해외 장소를 모두 셈");
            Check(() =>
            {
                var ui = Pill();
                log.Add($"  위 알약 — 수 {(ui != null ? ui.CurrentCount : -1)} · 떠 있는 해외 장소 {Visible().Count} · 「없어요」 {(ui != null && ui.ShowingNoData)} · 우팡 장소 {(DataManager.Instance != null ? DataManager.Instance.GetSpawnedObjects().Count : -1)}");
                return ui != null && ui.CurrentCount >= Visible().Count && Visible().Count > 0 && !ui.ShowingNoData;
            }, "위 알약 — 「주변에서 N곳을 찾았어요」 N 에 해외 장소가 다 들어감 (우팡 장소가 없어도 「불러오는 중」 · 「없어요」로 남지 않음)");
            Sleep(0.6f);
            Shot("world_ar_found");

            // 목록
            Do(() => Plm()?.UpdateUI());
            Sleep(0.3f);
            Check(() =>
            {
                var rows = Rows();
                var rk = UnityEngine.Object.FindAnyObjectByType<R0926PlaceRows>(FindObjectsInactive.Include);
                var bad = rows.Where(r => rk == null || photoKey.Invoke(rk, new object[] { r }) as string != "res:" + WorldManager.StickerPath(((WorldData)r.data).category)).ToList();
                log.Add($"  목록 해외 줄 {rows.Count} ({string.Join(" · ", rows.GroupBy(r => ((WorldData)r.data).category).OrderBy(g => g.Key, StringComparer.Ordinal).Select(g => g.Key + " " + g.Count()))}) · 그림이 스티커 아닌 줄 {bad.Count}");
                return rows.Count > 0 && rows.All(r => r.kind == PlaceListManager.EntryKind.Place && !r.pet) && bad.Count == 0;
            }, "목록 — 해외 장소 줄 · 줄 그림은 분류 스티커");

            // 분류
            CatCase(FilterManager.CategoryFilterState.Food, "food");
            CatCase(FilterManager.CategoryFilterState.Landmark, "landmark");
            CatCase(FilterManager.CategoryFilterState.Stay, "stay");
            Check(() => CachedIn("stay") <= 4 || Alloc(false).Count > 4, "숙소를 고르면 숙박 한도(4)가 풀림 (받은 숙소가 4곳보다 많을 때)");
            CatCase(FilterManager.CategoryFilterState.Park, "park");
            After(() => Fm()?.SetCategory(FilterManager.CategoryFilterState.All), () => Alloc(false).Count > 0 && Alloc(false).Select(CatOf).Distinct().Count() > 1, "전체로 돌아가면 여러 분류");

            // 칩 끄고 켜기 · 애견동반
            After(() => ClickToggle("StoresToggle"), () => Alloc(false).Count == 0 && Visible().Count == 0, "공공데이터 칩을 끄면 해외 장소가 AR 에서 빠짐");
            Check(() => Alloc(false).Count == 0 && Visible().Count == 0 && Rows().Count == 0 && wm.GetCachedPlaces().Count > 0, "칩 끔 — AR · 목록에서 빠짐 · 받은 목록은 그대로");
            After(() => ClickToggle("StoresToggle"), () => Alloc(false).Count > 0, "칩을 켜면 다시 배분됨");
            After(() => ClickToggle("PetFriendlyToggle"), () => PetOn() && Alloc(false).Count == 0, "애견동반을 켜면 해외 장소가 빠짐");
            Check(() => PetOn() && Alloc(false).Count == 0 && Rows().Count == 0, "애견동반 — AR · 목록에서 빠짐 (해외 자료엔 애견동반이 없다)");
            After(() => ClickToggle("PetFriendlyToggle"), () => !PetOn() && Alloc(false).Count > 0, "애견동반을 끄면 다시 배분됨");

            // 상세 — 이름이 가장 긴 3D 해외 장소를 연다
            Do(() =>
            {
                var go = Alloc(true).Select(id => wm.GetSpawnedObjects().TryGetValue(id, out var g) ? g : null).Where(g => g != null)
                                    .OrderByDescending(g => g.GetComponentInChildren<DoubleTap3D>(true) is DoubleTap3D d && d.InfoSource is WorldData w ? (w.name ?? "").Length : 0).FirstOrDefault();
                dt = go != null ? go.GetComponentInChildren<DoubleTap3D>(true) : null;
                bool opened = dt != null && dt.OpenInfo();
                log.Add($"  상세 연 곳: {(dt != null && dt.InfoSource is WorldData w ? w.name + " (" + w.category + ")" : "없음")} · 열기 {opened}");
            });
            Wait(() => dt != null && DoubleTap3D.Shown == dt && dt.fullscreenCanvasGroup != null && dt.fullscreenCanvasGroup.gameObject.activeSelf, 6f, "해외 장소 상세 열림");
            Sleep(0.9f);
            Shot("world_detail");
            Check(() =>
            {
                var cb = dt != null ? dt.createdByText : null;
                if (cb == null) return false;
                float w = cb.rectTransform.rect.width;
                log.Add($"  만든 사람 줄 「{cb.text}」 · 켜짐 {cb.gameObject.activeInHierarchy} · 글자 {cb.fontSize} · 글 폭 {cb.preferredWidth:0} / 칸 {w:0}");
                return cb.gameObject.activeInHierarchy && cb.text == "Presented by Overture Maps Foundation" && cb.preferredWidth <= w + 1f;
            }, "상세 — 「Presented by Overture Maps Foundation」 한 줄에 들어감 (넘치면 글자를 줄임)");
            Check(() =>
            {
                string ov = dt != null ? overviewF.GetValue(dt) as string ?? "" : "";
                log.Add("  상세 글: " + ov.Replace("\n", " / "));
                return ov.Contains("Overture Maps Foundation");
            }, "상세 글 — 종류 · 출처(Overture Maps Foundation)");
            Do(() => DoubleTap3D.CloseShown());
            Sleep(0.5f);

            // 되돌리기
            Do(() =>
            {
                var fm = Fm();
                if (fm != null && fm.CategoryState != catWas) fm.SetCategory(catWas);
                if (PetOn() != petWas) ClickToggle("PetFriendlyToggle");
                if (FmBool("filterStores") != storesWas) ClickToggle("StoresToggle");
            });
            Sleep(0.4f);
            Do(StoresFinish);
        }
    }
}
