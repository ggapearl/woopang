using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-19 삭제 요청 B안 (removereason) — 대표님 「삭제요청 B안으로 해줘」. 운영 서버에는 보내지 않는다(「삭제 요청」 단추를 누르지 않는다).
    ///  · 시부야(해외 장소 — 운영 서버 /api/world/near 읽기만)에서 상세 '···' › 삭제요청 → 창이 늘고 이름 · 출처 한 줄 · 사유 넷 · 입력 칸 · 안내 | 0/200 ·
    ///    칸을 누르면 핑크 · 다시 누르면 풀림 · 글을 적으면 글자 수 · 보낼 사유 「칸 — 글」 · 보낼 양식(target_id 0 · source world · ov_ 번호 · 자리 · 사유) ·
    ///    관광공사 · 가게 · 공공교통 자료도 출처 · 번호를 맞게 고름 · 취소로 닫힘.
    ///  · 내 장소(지우기)로 열면 칸 없이 예전 크기 · 정보 수정이 복제한 창(Strip)에서도 칸 · 입력줄이 떨어짐.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static void PlanRemoveReason()
        {
            const string More = "FullScreenPanel/FullScreenGuide/TopUIPanel/FixButton";
            const string Menu = "FullScreenPanel/FullScreenGuide/FixButtonPanel/MoreSheet0926/Tiles0926/";
            const string Box = "RemoveRequestPanel/Box0926";
            const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;
            var ownF = typeof(RemoveRequest).GetField("ownId", NP);

            WorldManager wm = null;
            DoubleTap3D dt = null;
            RemoveRequest rr = null;
            R0926RemoveReason why = null;
            GameObject clone = null;
            bool storesWas = true;
            object srcWas = null;

            FilterManager Fm() => UnityEngine.Object.FindAnyObjectByType<FilterManager>();
            bool StoresOn() => Fm() != null && typeof(FilterManager).GetField("filterStores", NP)?.GetValue(Fm()) is bool b && b;
            RectTransform Rt(string path) => Find(path) as RectTransform;
            Dictionary<string, string> FormOf(WWWForm f)
            {
                var d = new Dictionary<string, string>();
                foreach (var kv in System.Text.Encoding.UTF8.GetString(f.data).Split('&'))
                {
                    int i = kv.IndexOf('=');
                    if (i > 0) d[Uri.UnescapeDataString(kv.Substring(0, i))] = Uri.UnescapeDataString(kv.Substring(i + 1).Replace('+', ' '));
                }
                return d;
            }
            float Bottom(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return c[0].y; }
            float Top(RectTransform rt) { var c = new Vector3[4]; rt.GetWorldCorners(c); return c[1].y; }
            void Reopen()
            {
                var p = rr != null ? rr.Panel : null;
                if (p == null) return;
                p.SetActive(false);
                p.SetActive(true);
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
                storesWas = StoresOn();
                StashStoresPrefs();
                if (!storesWas) ClickToggle("StoresToggle");
                rr = UnityEngine.Object.FindAnyObjectByType<RemoveRequest>(FindObjectsInactive.Include);
                why = rr != null && rr.Panel != null ? rr.Panel.GetComponent<R0926RemoveReason>() : null;
            });
            Check(() => rr != null && why != null && ownF != null && Find(Box + "/Reason0926") != null && Find("RemoveRequestPanel/UploadInputMirror") != null,
                  "삭제 요청 창에 사유 칸(Reason0926) · 키보드 위 입력줄 · R0926RemoveReason 연결");
            Wait(() => { wm = WorldManager.Instance; return wm != null && wm.IsCacheReady && !wm.EditorFetching && wm.GetSpawnedObjects().Values.Any(g => g != null && g.activeSelf); }, 45f, "운영 서버에서 해외 장소를 받아 3D 로 띄움 (시부야)");

            // 상세 → '···' → 삭제요청
            Do(() =>
            {
                var go = wm.GetSpawnedObjects().Values.Where(g => g != null && g.activeSelf)
                           .OrderByDescending(g => g.GetComponentInChildren<DoubleTap3D>(true) is DoubleTap3D d && d.InfoSource is WorldData w ? (w.name ?? "").Length : 0).First();
                dt = go.GetComponentInChildren<DoubleTap3D>(true);
                log.Add($"  연 곳: {(dt.InfoSource is WorldData w ? w.name + " (" + w.id + ")" : "?")} · 열기 {dt.OpenInfo()}");
            });
            Wait(() => dt != null && DoubleTap3D.Shown == dt && Active(More), 6f, "해외 장소 상세 · '···' 보임");
            Sleep(0.6f);
            Do(() => Click(More));
            Sleep(0.6f);
            Do(() => Click(Menu + "RemovePlaceButton"));
            Wait(() => Active("RemoveRequestPanel"), 5f, "삭제 요청 창");
            Sleep(0.6f);
            Shot("removereason_open");
            Check(() =>
            {
                string want = dt.GetName() + " · 공공데이터";
                log.Add($"  창 높이 {why.EditorBoxHeight:0} · 이름 줄 「{why.EditorPlace}」 · 글자 수 「{why.EditorCounter}」 · 고른 칸 {why.EditorPicked} · 사유 「{why.Reason()}」");
                return why.Showing && Mathf.Abs(why.EditorBoxHeight - 1060f) < 1f && why.EditorPlace == want && why.EditorCounter == "0/200" && why.EditorPicked == -1 && why.Reason() == ""
                       && Active(Box + "/Reason0926/Note0926");
            }, "열면 — 창이 늘고 「이름 · 공공데이터」 · 사유 넷 · 「적지 않아도 요청할 수 있어요」 · 0/200 · 아무것도 안 고름");
            Check(() =>
            {
                var box = Rt(Box);
                var foot = Rt(Box + "/Reason0926/Count0926");
                var buttons = Rt(Box + "/Buttons0926");
                var ask = Rt(Box + "/Text");
                var place = Rt(Box + "/Reason0926/Place0926");
                var rows = new[] { "Place0926", "Head0926", "Why0", "Why1", "Why2", "Why3", "Detail0926", "Note0926", "Count0926" }.Select(n => Rt(Box + "/Reason0926/" + n)).ToList();
                bool inside = rows.All(r => r != null && Top(r) <= Top(box) + 0.5f && Bottom(r) >= Bottom(box) - 0.5f);
                bool order = Bottom(ask) >= Top(place) - 0.5f && Bottom(foot) > Top(buttons);
                log.Add($"  칸이 창 안 {inside} · 묻는 글 → 이름 줄 → … → 글자 수 → 단추 차례 {order}");
                return inside && order;
            }, "배치 — 모든 칸이 창 안 · 묻는 글 아래 이름 줄 · 맨 아래 줄이 「취소 | 삭제 요청」 위");

            // 칸 고르기 · 풀기 · 글
            Do(() => Click(Box + "/Reason0926/Why2"));
            Sleep(0.2f);
            Check(() => why.EditorPicked == 2 && Find(Box + "/Reason0926/Why2/Word0926").GetComponent<Text>().color == new Color(0.914f, 0.325f, 0.514f, 1f),
                  "「제 장소와 겹쳐요」를 누르면 그 칸이 핑크");
            Do(() => Click(Box + "/Reason0926/Why2"));
            Sleep(0.2f);
            Check(() => why.EditorPicked == -1 && why.Reason() == "", "같은 칸을 다시 누르면 풀림");
            Do(() => { Click(Box + "/Reason0926/Why2"); why.EditorDetail("제가 3층에 등록한 가게와 같아요"); });
            Sleep(0.3f);
            Shot("removereason_filled");
            Check(() =>
            {
                log.Add($"  글자 수 「{why.EditorCounter}」 · 사유 「{why.Reason()}」");
                return why.EditorCounter == "18/200" && why.Reason() == "제 장소와 겹쳐요 — 제가 3층에 등록한 가게와 같아요";
            }, "글을 적으면 18/200 · 보낼 사유 「제 장소와 겹쳐요 — 제가 3층에 등록한 가게와 같아요」");
            Check(() =>
            {
                bool ok = RemoveRequest.TryPublic(dt, out var pp);
                var f = FormOf(rr.BuildForm(0, pp));
                var w = dt.InfoSource as WorldData;
                log.Add("  보낼 양식: " + string.Join(" · ", new[] { "target_id", "remove_request", "source", "source_id", "name", "latitude", "longitude", "description" }.Select(k => k + "=" + (f.TryGetValue(k, out var v) ? v : "(없음)"))));
                return ok && w != null && f["target_id"] == "0" && f["remove_request"] == "true" && f["source"] == "world" && f["source_id"] == w.id && w.id.StartsWith("ov_")
                       && f["name"] == (w.name ?? dt.GetName()) && f["latitude"] == w.lat.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
                       && f["longitude"] == w.lon.ToString("F6", System.Globalization.CultureInfo.InvariantCulture)
                       && f["description"] == "제 장소와 겹쳐요 — 제가 3층에 등록한 가게와 같아요";
            }, "보낼 양식 — target_id 0 · source world · ov_ 번호 · 이름 · 자리 · 사유 (보내지는 않는다)");

            // 다른 공공 자료 — 출처 · 번호 · 이름 줄 (잠깐 바꿨다 되돌린다)
            Do(() => srcWas = dt.InfoSource);
            Check(() =>
            {
                var cases = new (object data, string src, string id, string tail)[]
                {
                    (new TourPlaceData { contentid = "126508", title = "경복궁", mapx = 126.977, mapy = 37.579 }, "tour", "126508", " · 공공데이터"),
                    (new StoreData { id = "st_MA0101", name = "바다커피", lat = 35.1587, lon = 129.1604 }, "store", "st_MA0101", " · 공공데이터"),
                    (new FacilityData { id = 4321, name = "서울역", latitude = 37.5547, longitude = 126.9707 }, "facility", "4321", " · 공공교통"),
                    (new FacilityData { id = 0, name = "옛 캐시 역", latitude = 37.5, longitude = 127.0 }, "facility", null, " · 공공교통"),
                };
                bool all = true;
                foreach (var c in cases)
                {
                    dt.InfoSource = c.data;
                    bool ok = RemoveRequest.TryPublic(dt, out var pp) && pp.source == c.src && pp.id == c.id && RemoveRequest.PlaceLine(dt) == dt.GetName() + c.tail;
                    log.Add($"  {c.src} — 번호 {pp.id ?? "(없음 — 보내지 않고 안내)"} · 이름 줄 「{RemoveRequest.PlaceLine(dt)}」 · {(ok ? "맞음" : "틀림")}");
                    all &= ok;
                }
                dt.InfoSource = null;
                bool none = !RemoveRequest.TryPublic(dt, out _) && RemoveRequest.PlaceLine(dt) == dt.GetName();
                log.Add($"  우팡 장소(자료 없음) — 공공 아님 {none}");
                return all && none;
            }, "관광공사 contentid · 가게 st_ · 공공교통 번호(옛 캐시 0 이면 보내지 않음) · 우팡 장소는 이름만");
            Do(() => dt.InfoSource = srcWas);

            // 취소
            Do(() => Click(Box + "/Buttons0926/Remove_NO"));
            Sleep(0.4f);
            Check(() => !Active("RemoveRequestPanel"), "취소 — 창이 닫힘 (보내지 않음)");

            // 내 장소(지우기)로 열면 칸 없이 예전 크기 — 다시 열면 고른 칸 · 글도 비움
            Do(() => { ownF.SetValue(rr, 7); Reopen(); });
            Sleep(0.3f);
            Shot("removereason_own");
            Check(() =>
            {
                var ask = Rt(Box + "/Text");
                log.Add($"  내 장소 — 칸 {why.Showing} · 창 높이 {why.EditorBoxHeight:0} · 묻는 글 앵커 {ask.anchorMin}~{ask.anchorMax}");
                return !why.Showing && Mathf.Abs(why.EditorBoxHeight - 560f) < 1f && ask.anchorMin == Vector2.zero && ask.anchorMax == Vector2.one && why.Reason() == "";
            }, "내 장소 '지우기' — 사유 칸 없이 예전 묻는 창 (높이 560 · 글 가운데)");
            Do(() => { ownF.SetValue(rr, 0); Reopen(); });
            Sleep(0.3f);
            Check(() => why.Showing && why.EditorPicked == -1 && why.EditorCounter == "0/200" && why.Reason() == "", "남의 장소로 다시 열면 — 칸이 다시 보이고 고른 칸 · 글은 비워짐");
            Do(() => rr.Panel.SetActive(false));

            // 정보 수정이 복제해 쓰는 창 — 칸 · 입력줄을 떼고 예전 크기
            Do(() =>
            {
                clone = UnityEngine.Object.Instantiate(rr.Panel, rr.Panel.transform.parent, false);
                clone.SetActive(false);
                R0926RemoveReason.Strip(clone);
            });
            Sleep(0.2f);
            Check(() =>
            {
                var b = clone.transform.Find("Box0926") as RectTransform;
                bool ok = clone.GetComponent<R0926RemoveReason>() == null && clone.GetComponent<UploadInputMirror>() == null && clone.transform.Find("UploadInputMirror") == null
                          && b != null && b.Find("Reason0926") == null && Mathf.Abs(b.sizeDelta.y - 560f) < 1f;
                log.Add($"  복제본 — 사유 칸 · 입력줄 · 부품 떨어짐 {ok}");
                return ok;
            }, "정보 수정의 「수정을 취소할까요?」(복제본) — 사유 칸 · 입력줄 없이 예전 크기");
            Do(() => { if (clone != null) UnityEngine.Object.Destroy(clone); DoubleTap3D.CloseShown(); });
            Sleep(0.4f);
            Do(() => { if (StoresOn() != storesWas) ClickToggle("StoresToggle"); });
            Sleep(0.3f);
            Do(StoresFinish);
        }
    }
}
