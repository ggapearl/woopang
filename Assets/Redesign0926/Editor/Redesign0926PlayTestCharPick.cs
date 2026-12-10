using System;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-10 대표님 「검색을 하고 만들기를 눌러도 다 비슷하게 나오는데 … 검색에 맞게」 · 「'장소추가' 에서도 … '3D캐릭터 추가' 버튼」 —
    /// ① 만들기(R0926AiWork)가 3D 모음(/api/chars)에서 먼저 고른다: 「흰 진돗개」 → 백구 · 다시 만들기 → 다음 것 · 「강아지」 → 모음에서 아무거나 · 「고양이」 → 폰 안에서 (사진 팻말 없이)
    /// ② 장소추가 대표 사진 시트 「3D캐릭터」 칸 → 고르기 시트(찾기 · 격자 · 더 보기) → 누르면 미리보기에 그 캐릭터가 선다 → 추가하기 = 3D 모델 길
    /// ③ 추가 사진 시트에는 「3D캐릭터」 칸이 없다.
    /// 서버 대신 이 PC 의 모음 목록(server/uploads/_chars/catalog.json)으로 대답하고, 모델 · 정지 사진은 실제 woopang.com 에서 받는다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private const string CpCatalog = @"C:\woopang\server\uploads\_chars\catalog.json";
        private static int cpAsked;

        private static void CpFinish()
        {
            R0926HuntApi.EditorFake = null;
            R0926HuntApi.EditorTestUser = null;
            R0926AiWork.UseLibrary = true;
        }

        // /api/chars 대답 — 서버(chars_lib.search)를 줄여 옮긴 것: 견종 이름이 맞으면 그것만(흰 · 앉 순), 강아지 · 빈 검색어면 전부, 그 밖은 없음
        private static KeyValuePair<long, string>? CpFake(string method, string path, string body)
        {
            if (method != "GET" || !path.StartsWith("/api/chars")) return null;
            cpAsked++;
            string q = "";
            int qi = path.IndexOf("q=", StringComparison.Ordinal);
            if (qi >= 0) q = Uri.UnescapeDataString(path.Substring(qi + 2).Split('&')[0]).Trim();
            var cat = JObject.Parse(System.IO.File.ReadAllText(CpCatalog));
            var hits = new List<(int score, JToken it)>();
            bool breed = false;
            foreach (var it in cat["items"])
            {
                string ko = (string)it["ko"], color = (string)it["color_ko"], pose = (string)it["pose_ko"];
                if (!string.IsNullOrEmpty(ko) && q.Contains(ko)) breed = true;
            }
            foreach (var it in cat["items"])
            {
                string ko = (string)it["ko"], color = (string)it["color_ko"], pose = (string)it["pose_ko"];
                bool hit = breed ? q.Contains(ko) : (q == "" || q.Contains("강아지"));
                if (!hit) continue;
                int s = 0;
                if (q.Contains("흰") && (color == "백구" || color == "흰색")) s += 15;
                if (q.Contains("앉") && pose == "앉기") s += 8;
                hits.Add((s, it));
            }
            hits.Sort((a, b) => b.score != a.score ? b.score - a.score : (int)a.it["order"] - (int)b.it["order"]);
            var items = new JArray();
            foreach (var h in hits)
                items.Add(new JObject
                {
                    ["id"] = h.it["id"], ["label"] = h.it["ko"] + " · " + h.it["color_ko"] + " · " + h.it["pose_ko"],
                    ["ko"] = h.it["ko"], ["color_ko"] = h.it["color_ko"], ["pose"] = h.it["pose"], ["pose_ko"] = h.it["pose_ko"],
                    ["glb"] = "https://woopang.com" + h.it["glb"], ["thumb"] = "https://woopang.com/thumb/256/" + h.it["png"], ["kb"] = h.it["kb"],
                });
            var j = new JObject { ["ok"] = true, ["items"] = items, ["total"] = items.Count, ["breed"] = breed };
            return new KeyValuePair<long, string>(200, j.ToString(Newtonsoft.Json.Formatting.None));
        }

        private static int CpImages(byte[] glb)
        {
            if (glb == null || glb.Length < 20) return -1;
            int len = BitConverter.ToInt32(glb, 12);
            string json = System.Text.Encoding.UTF8.GetString(glb, 20, len);
            var j = JObject.Parse(json);
            return j["images"] is JArray a ? a.Count : 0;
        }

        private static void PlanCharPick()
        {
            const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
            const BindingFlags FS = BindingFlags.NonPublic | BindingFlags.Static;
            const string Row = "PhotoSourceDialog/DialogPanel/BottomContainer/ContentCard/ButtonRow/";
            const string Bc = "ARPreviewPanel/MessageContainer/ButtonContainer/";
            CubeUploadManager cum = null;
            R0926AiWorkPanel panel = null;
            ARPreviewController prev = null;
            var got = new List<R0926AiWork.Result>();
            bool done = false;
            byte[] picked = null;
            Func<MonoBehaviour> runner = () => R0926ShopSheet.I;
            Action<Func<Action<R0926AiWork.Result>, System.Collections.IEnumerator>> make = f =>
            {
                done = false;
                runner().StartCoroutine(f(r => { got.Add(r); done = true; }));
            };
            Func<R0926AiWork.Result> last = () => got.Count > 0 ? got[got.Count - 1] : null;
            Func<bool> isGlb = () => last() != null && last().Glb != null && last().Glb.Length > 20 && last().Glb[0] == (byte)'g' && last().Glb[1] == (byte)'l';
            Func<R0926CharPickPage> page = () => R0926ShopSheet.I != null ? R0926ShopSheet.I.Top as R0926CharPickPage : null;
            Func<RectTransform> grid = () => page()?.Body?.Find("CharGrid") as RectTransform;
            Func<Button> tileBtn = () => { var g = grid(); return g != null && g.childCount > 0 ? g.GetChild(0).GetComponent<Button>() : null; };
            var heldF = typeof(R0926AiWorkPanel).GetField("held", FS);

            Wait(() => !BootOverlay.Showing && Camera.main != null && R0926ShopSheet.I != null, 40f, "장면 준비");
            Do(() =>
            {
                R0926HuntApi.EditorTestUser = "playtest";
                R0926HuntApi.EditorFake = CpFake;
                R0926AiWork.UseLibrary = true;
                R0926AiWork.Provider = null;
                make(cb => R0926AiWork.Character("흰 진돗개", 0, cb));
            });
            Wait(() => done, 40f, "「흰 진돗개」 만들기");
            Check(() =>
            {
                log.Add($"  「흰 진돗개」 → '{last()?.Label}' · 모델 {(last()?.Glb?.Length ?? 0) / 1024}KB · 물음 {cpAsked}");
                return isGlb() && last().Label == "진돗개 · 백구 · 앉기";
            }, "만들기 「흰 진돗개」 → 3D 모음의 진돗개 · 백구 · 앉기 (폰 안 도형 캐릭터가 아니다)");
            Do(() => make(cb => R0926AiWork.Character("흰 진돗개", 1, cb)));
            Wait(() => done, 40f, "다시 만들기");
            Check(() => { log.Add($"  다시 만들기 → '{last()?.Label}'"); return isGlb() && last().Label == "진돗개 · 백구 · 서기"; }, "같은 요청 다시 만들기 → 다음으로 맞는 것 (백구 · 서기)");
            Do(() => make(cb => R0926AiWork.Character("갈색 푸들", 0, cb)));
            Wait(() => done, 40f, "「갈색 푸들」");
            Check(() => { log.Add($"  「갈색 푸들」 → '{last()?.Label}'"); return isGlb() && last().Label.StartsWith("푸들 · "); }, "「갈색 푸들」 → 푸들");
            var dogs = new List<string>();
            for (int i = 0; i < 3; i++)
            {
                Do(() => make(cb => R0926AiWork.Character("강아지", 0, cb)));
                Wait(() => done, 40f, "「강아지」");
                Do(() => dogs.Add(last()?.Label ?? "-"));
            }
            Check(() =>
            {
                log.Add("  「강아지」 세 번 → " + string.Join(" / ", dogs));
                return dogs.TrueForAll(d => d.Contains(" · ")) && (dogs[0] != dogs[1] || dogs[1] != dogs[2]);
            }, "「강아지」 → 모음에서 골고루 (바로 전 것과 다르게)");
            Do(() => make(cb => R0926AiWork.Character("빨간 모자 쓴 고양이", 0, cb)));
            Wait(() => done, 40f, "「고양이」");
            Check(() =>
            {
                int imgs = CpImages(last()?.Glb);
                log.Add($"  「빨간 모자 쓴 고양이」 → '{last()?.Label}' · 그림 {imgs}");
                return last() != null && last().Glb != null && last().Label != null && !last().Label.Contains("진돗개") && last().Label.Contains("고양이");
            }, "모음에 없는 「고양이」 → 폰 안에서 짓는다 (빈 결과로 끝나지 않는다)");

            // 사진이 있는 장소추가 04 — 모음 캐릭터 · 사진 팻말 없이
            Texture2D photo = null;
            Do(() =>
            {
                photo = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                var px = new Color32[64 * 64];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32((byte)(i % 64 * 4), 120, 200, 255);
                photo.SetPixels32(px); photo.Apply();
                make(cb => R0926AiWork.Run(photo, false, R0926AiWork.Style.Character, "흰 진돗개", 0, cb));
            });
            Wait(() => done, 40f, "사진 + 「흰 진돗개」");
            Check(() => { log.Add($"  사진 + 「흰 진돗개」 → '{last()?.Label}' · 대표 사진 자리 {(last()?.Tex != null ? last().Tex.width + "px" : "없음")}"); return isGlb() && last().Label == "진돗개 · 백구 · 앉기" && last().Tex != null; },
                "사진이 있어도 캐릭터는 모음에서 (대표 사진 자리는 남긴다)");
            Do(() =>
            {
                R0926AiWork.UseLibrary = false;
                make(cb => R0926AiWork.Run(photo, false, R0926AiWork.Style.Character, "빨간 모자 쓴 고양이", 0, cb));
            });
            Wait(() => done, 40f, "폰 안 캐릭터 + 사진");
            Check(() =>
            {
                var spec = R0926AiCharacter.Parse("빨간 모자 쓴 고양이", 1);
                int bare = CpImages(R0926AiCharacter.Build(spec));
                int signed = CpImages(R0926AiCharacter.Build(spec, new Color32[64 * 64], 64, false));
                int now = CpImages(last()?.Glb);
                log.Add($"  폰 안 캐릭터 그림 수: 지금 {now} · 팻말 없음 {bare} · 팻말 있음 {signed}");
                return now == bare && signed > bare;
            }, "폰 안에서 지어도 사진 팻말을 들지 않는다 (12-10 「사진 없이 애니메이션만」)");
            Do(() => { R0926AiWork.UseLibrary = true; foreach (var r in got) if (r?.Tex != null) UnityEngine.Object.Destroy(r.Tex); got.Clear(); });

            // ── 장소추가 시트 「3D캐릭터」 ──
            Do(() =>
            {
                ptFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                AimCamera(-14f, 0f);
                Click("Dock0926/PlusButton");
            });
            Sleep(1.2f);
            Do(() =>
            {
                cum = UnityEngine.Object.FindAnyObjectByType<CubeUploadManager>(FindObjectsInactive.Include);
                prev = UnityEngine.Object.FindAnyObjectByType<ARPreviewController>(FindObjectsInactive.Include);
                panel = UnityEngine.Object.FindAnyObjectByType<R0926AiWorkPanel>(FindObjectsInactive.Include);
                (typeof(CubeUploadManager).GetField("mainPhotoButton", F).GetValue(cum) as Button)?.onClick.Invoke();
            });
            Sleep(0.8f);
            Check(() =>
            {
                var names = new[] { "CameraButton", "GalleryButton", "CharacterButton", "CancelButton" };
                var card = ScreenRect(Find("PhotoSourceDialog/DialogPanel/BottomContainer/ContentCard") as RectTransform);
                var rs = new List<Rect>();
                foreach (var n in names) { var t = Find(Row + n) as RectTransform; if (t == null || !t.gameObject.activeInHierarchy) { log.Add("  꺼짐/없음 " + n); return false; } rs.Add(ScreenRect(t)); }
                var lb = Find(Row + "CharacterButton")?.GetComponentInChildren<Text>(true);
                float need = lb != null ? lb.cachedTextGenerator.GetPreferredWidth(lb.text, lb.GetGenerationSettings(lb.rectTransform.rect.size)) / lb.pixelsPerUnit : 0f;
                log.Add($"  칸 폭 {string.Join(" · ", rs.ConvertAll(r => r.width.ToString("F0")))} · 글 '{lb?.text}' {lb?.fontSize} 필요 {need:F0} / 칸 {lb?.rectTransform.rect.width:F0} · 카드 {card.xMin:F0}~{card.xMax:F0}");
                bool same = rs.TrueForAll(r => Mathf.Abs(r.width - rs[0].width) < 2f);
                bool order = rs[0].center.x < rs[1].center.x && rs[1].center.x < rs[2].center.x && rs[2].center.x < rs[3].center.x;
                bool inside = rs.TrueForAll(r => r.xMin >= card.xMin - 1f && r.xMax <= card.xMax + 1f);
                return same && order && inside && lb != null && lb.text == "3D캐릭터" && need <= lb.rectTransform.rect.width + 1f;
            }, "대표 사진 시트: 촬영 · 갤러리 · 3D캐릭터 · 취소 — 네 칸 같은 폭 · 카드 안 · 글이 칸에 든다");
            Shot("charpick_sheet");
            Do(() => Find(Row + "CharacterButton").GetComponent<Button>().onClick.Invoke());
            Wait(() => page() != null && tileBtn() != null, 20f, "고르기 시트 · 격자");
            Sleep(1.5f);   // 정지 사진
            Check(() =>
            {
                var g = grid();
                var body = page().Body;
                var more = body.Find("CharFoot/CharMore");
                var info = body.Find("CharInfo")?.GetComponent<Text>();
                var gr = ScreenRect(g);
                int pics = 0;
                foreach (var raw in g.GetComponentsInChildren<RawImage>(true)) if (raw.enabled && raw.texture != null) pics++;
                log.Add($"  격자 칸 {g.childCount} · 사진 뜬 칸 {pics} · 더 보기 {(more != null ? more.GetComponentInChildren<Text>().text : "없음")} · 안내 '{info?.text}' · 격자 {gr.xMin:F0}~{gr.xMax:F0} / 화면 {Screen.width}");
                return g.childCount == 24 && more != null && pics >= 3 && gr.xMin >= 0f && gr.xMax <= Screen.width && info != null && info.text.Contains("150");
            }, "「3D캐릭터」 → 고르기 시트: 처음 24칸 · 더 보기 · 정지 사진 · 화면 밖으로 안 넘친다");
            Shot("charpick_grid");
            Do(() =>
            {
                var input = page().Body.Find("CharSearch").GetComponent<InputField>();
                input.text = "흰 진돗개";
            });
            Wait(() => grid() != null && grid().childCount == 5, 10f, "찾기 「흰 진돗개」");
            Sleep(1.2f);
            Check(() =>
            {
                var g = grid();
                log.Add($"  찾기 → {g.childCount}칸 · 첫 칸 {g.GetChild(0).name}");
                return g.childCount == 5 && g.GetChild(0).name == "Char_jindo_white_sit" && page().Body.Find("CharFoot/CharMore") == null;
            }, "찾기 「흰 진돗개」 → 진돗개 다섯 · 백구 앉기가 맨 앞 · 더 보기 없음");
            Shot("charpick_search");
            Do(() => tileBtn().onClick.Invoke());
            Wait(() => page() == null && prev != null && prev.CubeReady, 30f, "미리보기 큐브");
            Wait(() => panel != null && panel.Model != null && !panel.Working, 30f, "캐릭터가 선다");
            Sleep(0.6f);
            Check(() =>
            {
                var held = heldF.GetValue(null) as R0926AiWork.Result;
                var aiBg = Find(Bc + "AiButton0926")?.GetComponent<Image>();
                bool cubeHidden = true;
                foreach (var r in prev.CubeRenderers) if (r != null && r.enabled) cubeHidden = false;
                var main = typeof(CubeUploadManager).GetField("mainPhoto", F).GetValue(cum) as Texture2D;
                picked = held?.Glb;
                log.Add($"  미리보기: 캐릭터 {(panel.Model != null)} · 큐브 숨김 {cubeHidden} · 결과 '{held?.Label}' 모델 {(held?.Glb?.Length ?? 0) / 1024}KB · AI 버튼 분홍 {(aiBg != null && aiBg.color.a > 0.9f)} · 대표 사진 {(main != null ? main.width + "x" + main.height : "없음")}");
                return held != null && held.Glb != null && held.Label == "진돗개 · 백구 · 앉기" && cubeHidden && aiBg != null && aiBg.color.a > 0.9f && main != null;
            }, "고르면 → 대표 사진 = 캐릭터 정지 사진 · 미리보기 큐브 자리에 그 캐릭터 · AI 작업 분홍");
            Shot("charpick_ar");
            Do(() => Find(Bc + "ConfirmButton").GetComponent<Button>().onClick.Invoke());
            Sleep(0.8f);
            Check(() =>
            {
                var glb = typeof(CubeUploadManager).GetField("aiGlb", F).GetValue(cum) as byte[];
                bool alpha = (bool)typeof(CubeUploadManager).GetField("mainPhotoAlpha", F).GetValue(cum);
                log.Add($"  추가하기 → 올릴 모델 {(glb?.Length ?? 0) / 1024}KB · 같은 모델 {glb == picked} · 투명 PNG {alpha}");
                return glb != null && glb == picked && alpha;
            }, "추가하기 → 그 캐릭터가 3D 모델 길로 올라간다 (대표 사진은 투명 PNG)");
            Shot("charpick_added");

            // 추가 사진 시트엔 「3D캐릭터」가 없다
            Do(() => (typeof(CubeUploadManager).GetField("subPhotosButton", F).GetValue(cum) as Button)?.onClick.Invoke());
            Sleep(0.8f);
            Check(() =>
            {
                bool off = Find(Row + "CharacterButton") != null && !Find(Row + "CharacterButton").gameObject.activeSelf;
                var a = ScreenRect(Find(Row + "CameraButton") as RectTransform);
                var c = ScreenRect(Find(Row + "CancelButton") as RectTransform);
                log.Add($"  추가 사진 시트: 3D캐릭터 꺼짐 {off} · 촬영 폭 {a.width:F0} · 취소 폭 {c.width:F0}");
                return Active("PhotoSourceDialog/DialogPanel") && off && Mathf.Abs(a.width - c.width) < 2f;
            }, "추가 사진 시트는 촬영 · 갤러리 · 취소 세 칸 그대로");
            Do(() => Click(Row + "CancelButton"));
            Sleep(0.6f);
        }
    }
}
