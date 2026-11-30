using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 11-30 대표님 「목록창 분류에서 '전체' 가 아닌 다른 탭을 터치했을 때 '모든 사람' 등 팔로우하는 사람이 보이지 않도록 되어있는
        //  분류랑 사람은 상관없으니 그냥 보이도록 해도 돼 (현재는 아예 닫혀서 카테고리를 하나 선택하면 사용자 자체가 발생을 안함)」
        //  분류(음식점 · 랜드마크)를 골라도 사람 칩은 잠기지 않고 이름 그대로 · 근처 사람이 목록 · AR 자료에 그대로 →
        //  분류를 고른 채 사람 칩을 눌러 '주변 사람'(숨기기) · '팔로잉만' · '모든 사람'으로 바꿀 수 있음 → '전체'로 돌아와도 그대로.
        //  시험 서버 없이 — 근처 사람 · 친구 지도 · 보물찾기 서버 주소는 닫힌 포트, 로그인은 이벤트 없이 시험 아이디만
        private static void PlanCatPeople()
        {
            const string Dead = "http://127.0.0.1:9";
            const string ModeKey = "P2PUserFilterMode";
            const string IdA = "cp_near_1", IdB = "cp_near_2";
            FilterManager Fm() => UnityEngine.Object.FindAnyObjectByType<FilterManager>();
            P2PUserFilterPanel Panel() => UnityEngine.Object.FindAnyObjectByType<P2PUserFilterPanel>(FindObjectsInactive.Include);
            Toggle PeopleChip() => Chip("P2PUserToggle")?.GetComponent<Toggle>();
            var catWas = FilterManager.CategoryFilterState.All;
            var modeWas = UserFilterMode.All;
            int prefWas = 1;
            bool petWas = false;

            List<string> People()
            {
                var l = new List<string>();
                var pl = Plm();
                if (pl != null) foreach (var e in pl.ShownEntries) if (e.kind == PlaceListManager.EntryKind.Person && (e.id == IdA || e.id == IdB)) l.Add(e.id);
                l.Sort(System.StringComparer.Ordinal);
                return l;
            }
            string Rows() => string.Join(",", People());
            string Near()
            {
                if (P2PManager.Instance == null) return "-";
                var ids = P2PManager.Instance.GetFilteredNearbyUsers().ConvertAll(u => u.user_id).FindAll(x => x == IdA || x == IdB);
                ids.Sort(System.StringComparer.Ordinal);
                return string.Join(",", ids);
            }
            float ChipAlpha() { var b = Chip("P2PUserToggle")?.GetComponent<Image>(); return b != null ? b.color.a : -1f; }
            bool ChipOpen() { var t = PeopleChip(); return t != null && t.interactable; }
            void Inject()
            {
                double lat = VirtualLocation.Instance != null ? VirtualLocation.Instance.Latitude : 36.6593;
                double lon = VirtualLocation.Instance != null ? VirtualLocation.Instance.Longitude : 126.673;
                string U(string id, string name, double dLat, int d) =>
                    "{\"user_id\":\"" + id + "\",\"username\":\"" + name + "\",\"latitude\":" + (lat + dLat).ToString("R", System.Globalization.CultureInfo.InvariantCulture)
                    + ",\"longitude\":" + lon.ToString("R", System.Globalization.CultureInfo.InvariantCulture) + ",\"altitude\":0,\"distance\":" + d + "}";
                P2PManager.Instance.InjectTestUsersData("{\"users\":[" + U(IdA, "cp_near_one", 0.0001, 12) + "," + U(IdB, "cp_near_two", 0.0003, 35) + "]}");
            }
            void Refresh() { Inject(); Plm()?.UpdateUI(); }
            void Diag(string at) => log.Add("  [" + at + "] 분류 " + Fm()?.CategoryState + " · 사람 칩 '" + ChipLabel("P2PUserToggle") + "' "
                                            + (ChipOpen() ? "누를 수 있음" : "잠김") + " · 모드 " + P2PManager.Instance?.GetUserFilterMode()
                                            + " · AR 자료 '" + Near() + "' · 목록 '" + Rows() + "'");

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
            Wait(() => P2PManager.Instance != null && Plm() != null && Fm() != null && Panel() != null, 20f, "근처 사람 · 목록 준비");   // 사람 칩은 목록을 연 뒤에 보인다
            Do(() =>
            {
                P2PManager.EditorBase = Dead;
                R0926FriendsMap.EditorBase = Dead;
                R0926HuntApi.EditorBase = Dead;
                // 에디터의 가상 사용자(1초마다 근처 사람을 넣는다)가 시험이 넣은 근처 사람을 덮어쓰지 않게
                var vt = UnityEngine.Object.FindAnyObjectByType<P2PVirtualUserTester>();
                if (vt != null) { vt.StopSimulation(); vt.StopAllCoroutines(); }
                SfLogin(true, "cp_me");
                catWas = Fm().CategoryState;
                modeWas = Panel().GetCurrentFilterMode();
                prefWas = PlayerPrefs.GetInt(ModeKey, 1);
                petWas = Fm().PetState == FilterManager.PetFriendlyFilterState.OnlyPetFriendly;
                if (petWas) ClickToggle("PetFriendlyToggle");
                if (catWas != FilterManager.CategoryFilterState.All) Fm().SetCategory(FilterManager.CategoryFilterState.All);
                Panel().SetFilterModeExternal(UserFilterMode.All);
                Inject();
            });
            Do(() => Click("Dock0926/List_Button"));
            Sleep(1.2f);
            Do(Refresh);
            Sleep(0.8f);
            Do(() => Diag("전체"));
            Check(() => Rows() == IdA + "," + IdB && Near() == IdA + "," + IdB && ChipOpen(), "'전체' — 근처 사람 둘이 목록 · AR 자료에 · 사람 칩 '모든 사람'");

            // 분류를 고른다 — 사람 칩은 잠기지 않고 근처 사람도 그대로
            Do(() => Fm().SetCategory(FilterManager.CategoryFilterState.Food));
            Sleep(0.5f);
            Do(Refresh);
            Sleep(0.8f);
            Do(() => Diag("음식점"));
            Shot("catpeople_food");
            Check(() => ChipOpen() && ChipAlpha() > 0.2f && (ChipLabel("P2PUserToggle") == "모든 사람" || ChipLabel("P2PUserToggle") == "Everyone"),
                "'음식점'을 골라도 사람 칩은 잠기지 않음 · 흐려지지 않음 · 이름 '모든 사람' 그대로 (예전엔 잠기고 '주변 사람')");
            Check(() => P2PManager.Instance.GetUserFilterMode() == UserFilterMode.All && Near() == IdA + "," + IdB, "'음식점'을 골라도 AR 에 띄울 근처 사람 둘 그대로 (예전엔 숨기기로 바뀌어 아무도 안 떴다)");
            Check(() => Rows() == IdA + "," + IdB, "'음식점' 목록에도 근처 사람 둘 (예전엔 분류를 고르면 사람 줄이 빠졌다)");

            Do(() => Fm().SetCategory(FilterManager.CategoryFilterState.Landmark));
            Sleep(0.5f);
            Do(Refresh);
            Sleep(0.8f);
            Do(() => Diag("랜드마크"));
            Check(() => Rows() == IdA + "," + IdB && Near() == IdA + "," + IdB && ChipOpen(), "다른 분류('랜드마크')로 바꿔도 근처 사람 둘 · 사람 칩 누를 수 있음");

            // 분류를 고른 채 사람 칩을 누른다 — 모든 사람 → 주변 사람(숨기기) → 팔로잉만 → 모든 사람
            Do(() => ClickToggle("P2PUserToggle"));
            Sleep(0.4f);
            Do(Refresh);
            Sleep(0.6f);
            Do(() => Diag("사람 칩 한 번"));
            Shot("catpeople_hidden");
            Check(() => P2PManager.Instance.GetUserFilterMode() == UserFilterMode.None && Rows() == "" && Near() == ""
                     && (ChipLabel("P2PUserToggle") == "주변 사람" || ChipLabel("P2PUserToggle") == "Nearby people"),
                "분류를 고른 채 사람 칩을 누르면 '주변 사람'(숨기기) — 목록 · AR 에서 빠짐");
            Do(() => ClickToggle("P2PUserToggle"));
            Sleep(0.4f);
            Do(Refresh);
            Sleep(0.6f);
            Do(() => Diag("사람 칩 두 번"));
            Check(() => P2PManager.Instance.GetUserFilterMode() == UserFilterMode.FollowingOnly && Rows() == ""
                     && (ChipLabel("P2PUserToggle") == "팔로잉만" || ChipLabel("P2PUserToggle") == "Following only"),
                "한 번 더 — '팔로잉만' (팔로우하지 않은 시험 사람 둘은 빠짐)");
            Do(() => ClickToggle("P2PUserToggle"));
            Sleep(0.4f);
            Do(Refresh);
            Sleep(0.6f);
            Do(() => Diag("사람 칩 세 번"));
            Check(() => P2PManager.Instance.GetUserFilterMode() == UserFilterMode.All && Rows() == IdA + "," + IdB && Near() == IdA + "," + IdB,
                "한 번 더 — '모든 사람' · 근처 사람 둘이 다시 (분류 '랜드마크' 그대로)");
            Check(() => Fm().CategoryState == FilterManager.CategoryFilterState.Landmark, "사람 칩을 눌러도 분류는 '랜드마크' 그대로");

            // '전체'로 돌아와도 사람은 고른 그대로
            Do(() => Fm().SetCategory(FilterManager.CategoryFilterState.All));
            Sleep(0.5f);
            Do(Refresh);
            Sleep(0.8f);
            Do(() => Diag("다시 전체"));
            Check(() => Rows() == IdA + "," + IdB && Near() == IdA + "," + IdB && ChipOpen() && P2PManager.Instance.GetUserFilterMode() == UserFilterMode.All,
                "'전체'로 돌아와도 근처 사람 둘 · 사람 칩 '모든 사람'");

            Do(() =>
            {
                Fm().SetCategory(catWas);
                if (petWas) ClickToggle("PetFriendlyToggle");
                Panel().SetFilterModeExternal(modeWas);
                PlayerPrefs.SetInt(ModeKey, prefWas);
                PlayerPrefs.Save();
                P2PManager.Instance.RemoveTestUserAvatar(IdA);
                P2PManager.Instance.RemoveTestUserAvatar(IdB);
                SfLogin(false);
                P2PManager.EditorBase = null;
                R0926FriendsMap.EditorBase = null;
                R0926HuntApi.EditorBase = null;
                Plm()?.UpdateUI();
            });
            Sleep(0.6f);
            Check(() => Rows() == "", "정리 — 시험 사람 줄이 남지 않는다");
            Do(() => Click("ListPanel/DockMirror0926/XButton_List/ClosePx0926"));
            Sleep(0.5f);
        }
    }
}
