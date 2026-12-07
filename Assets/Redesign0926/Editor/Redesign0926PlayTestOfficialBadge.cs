using System;
using UnityEngine;
using UnityEngine.UI;

namespace Redesign0926
{
    /// <summary>
    /// 12-03 우팡 공식 배지 (officialbadge) — R0926ChatTitle.Row · Paint.
    /// 대표님 「'woopang' 이거 관리자 아이디라서 그런가 채팅창 보면 옆에 핑크색 배지 붙어있는데 대화방에는 없거든? 해당 로직 발생하는 바에 있어서는 동일하게」.
    /// 메세지 목록 줄 · 검색 줄 이름 옆에도 대화방 제목과 같은 분홍 체크 배지 · 프로필 · 검색 · 알림으로 연 woopang 방(isAdmin 아님)도 제목 옆 배지.
    /// 서버 없이 줄을 직접 그려 본다.
    /// </summary>
    public static partial class Redesign0926PlayTest
    {
        private static MessagePanelManager obMpm;
        private static GameObject obOfficial, obPeer;

        private static void PlanOfficialBadge()
        {
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                SfLogin(true);   // 메세지 탭은 로그인해야 열린다 — 로그인 저장값에 기대지 않는다 (12-04 · 안 하면 로그인 창이 뜬다)
                obMpm = UnityEngine.Object.FindAnyObjectByType<MessagePanelManager>(FindObjectsInactive.Include);
            });
            Sleep(0.5f);
            Check(() => obMpm != null && obMpm.conversationItemPrefab != null && obMpm.conversationItemPrefab.transform.Find("Content/UsernameText/Badge0926") != null,
                "준비: 대화 줄 프리팹 이름 밑에 공식 배지(Badge0926)");

            // 1) 메세지 목록 줄 — 공식(WOOPANG)만 이름 바로 옆에 배지
            Do(() => Click("Dock0926/Message_Button"));
            Wait(() => Active("MessagePanel") || Active("MessagesPanel") || obMpm.conversationListContent != null && obMpm.conversationListContent.gameObject.activeInHierarchy, 4f, "메세지 창");
            Do(() =>
            {
                obOfficial = ObRow(new ConversationSummary { userId = MessagePanelManager.WoopangId, username = "WOOPANG", isAdminBroadcast = true, isSystemMessage = true, lastMessage = "우팡 공지" });
                obPeer = ObRow(new ConversationSummary { userId = "ob_peer", username = "연남동이웃", lastMessage = "안녕하세요" });
                if (obOfficial != null) obOfficial.transform.SetAsFirstSibling();
                if (obPeer != null) obPeer.transform.SetSiblingIndex(1);
                Canvas.ForceUpdateCanvases();
            });
            Sleep(0.4f);
            Shot("officialbadge_list");
            Check(() =>
            {
                bool ok = ObBadgeOk(obOfficial, out string n) && !ObBadgeOn(obPeer);
                log.Add("  목록: " + n + " · 일반 줄 배지 " + ObBadgeOn(obPeer));
                return ok;
            }, "메세지 목록 — WOOPANG 줄 이름 바로 옆에 분홍 체크 배지 · 일반 줄은 없음");
            Do(() =>
            {
                if (obOfficial != null) UnityEngine.Object.Destroy(obOfficial);
                if (obPeer != null) UnityEngine.Object.Destroy(obPeer);
            });

            // 2) 프로필 · 검색 · 알림으로 연 woopang 방 (isAdmin 아님) — 제목 옆 배지
            Do(() => obMpm.OpenChatRoom(MessagePanelManager.WoopangId, "woopang", null));
            Wait(() => Active("ChatRoomPanel"), 4f, "woopang 대화방");
            Sleep(0.6f);
            Shot("officialbadge_room");
            Check(() =>
            {
                var t = obMpm.chatRoomTitle;
                var b = t != null ? t.transform.Find("Badge0926") as RectTransform : null;
                log.Add($"  대화방 제목 '{(t != null ? t.text : "-")}' · 배지 {(b != null && b.gameObject.activeInHierarchy)}");
                if (t == null || b == null || !b.gameObject.activeInHierarchy) return false;
                Rect tr = ScreenRect(t.rectTransform), br = ScreenRect(b);
                float textEnd = tr.center.x + t.preferredWidth * 0.5f * (tr.width / Mathf.Max(1f, t.rectTransform.rect.width));
                return br.xMin > textEnd && br.xMin - textEnd < 40f && Mathf.Abs(br.center.y - tr.center.y) < 6f;
            }, "프로필 · 검색으로 연 woopang 방도 제목 바로 옆에 같은 배지 (예전엔 목록에서 연 공지 방만)");
            Do(() => BackNow());
            Sleep(0.6f);
            Do(() => obMpm.OpenChatRoom("ob_peer", "연남동이웃", null, false));
            Sleep(0.6f);
            Check(() =>
            {
                var b = obMpm.chatRoomTitle != null ? obMpm.chatRoomTitle.transform.Find("Badge0926") : null;
                return b != null && !b.gameObject.activeInHierarchy;
            }, "일반 대화방 제목엔 배지 없음");
            Do(() => BackNow());
            Sleep(0.4f);
            Do(() => BackNow());
            Sleep(0.4f);
            Do(() =>
            {
                MessagePanelManager.EditorBase = null;
                ProfileManager.EditorBase = null;
                FollowManager.EditorBase = null;
                SfLogin(false);
                log.Add("  끝: 열린 창 " + OpenPanels());
            });
        }

        private static GameObject ObRow(ConversationSummary c)
        {
            if (obMpm == null || obMpm.conversationItemPrefab == null || obMpm.conversationListContent == null) return null;
            var go = UnityEngine.Object.Instantiate(obMpm.conversationItemPrefab, obMpm.conversationListContent);
            go.name = "OfficialBadgeTest_" + c.userId;
            var m = typeof(MessagePanelManager).GetMethod("SetupConversationItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            if (m == null) { log.Add("  SetupConversationItem 없음"); return go; }
            m.Invoke(obMpm, new object[] { go, c });
            return go;
        }

        private static bool ObBadgeOn(GameObject row)
        {
            var b = row != null ? row.transform.Find("Content/UsernameText/Badge0926") : null;
            return b != null && b.gameObject.activeInHierarchy;
        }

        // 배지가 켜져 있고 · 이름 글 끝 바로 오른쪽(40px 안) · 세로 가운데가 같다
        private static bool ObBadgeOk(GameObject row, out string note)
        {
            note = "줄 없음";
            if (row == null) return false;
            var t = row.transform.Find("Content/UsernameText")?.GetComponent<Text>();
            var b = row.transform.Find("Content/UsernameText/Badge0926") as RectTransform;
            if (t == null || b == null || !b.gameObject.activeInHierarchy) { note = "배지 꺼짐"; return false; }
            Rect tr = ScreenRect(t.rectTransform), br = ScreenRect(b);
            float s = tr.width / Mathf.Max(1f, t.rectTransform.rect.width);
            float textEnd = tr.xMin + t.preferredWidth * s;
            note = $"글 끝 {textEnd:0} · 배지 {br.xMin:0}~{br.xMax:0} · 세로 차 {Mathf.Abs(br.center.y - tr.center.y):0.0}";
            return br.xMin > textEnd && br.xMin - textEnd < 40f && Mathf.Abs(br.center.y - tr.center.y) < 6f;
        }

        // ────────────────────────────────────────────────────────────
        // 12-07 (dmscan1207) — 대표님 「메세지탭에 발생하는 각 원 모양이 동그랗지 않고, 약간 픽셀화 … 우측하단 동그라미 프로필 발생하는 것처럼 …
        // (상대방의 위치공개상태 포함)」 · 「우팡앱의 경우 사진이 아예 발생않는데 … 파비콘」 · 「반려동물 스캔할 때 QR 화면의 외곽이 조금씩 어긋나 …
        // 흰색 인디케이터로 있다가, 잘 안될 때는 회색, 애매할 때 노란색, 잘됐을 때 파스텔 짙은 녹색」.
        //  1) 메세지 줄 다섯 — WOOPANG(앱 아이콘 · 옅은 흰 테) · 전체공개(분홍 · 숨) · 팔로잉(금색) · 비공개(회색) · 모름(옅은 흰 테). 자르는 원 = r0926_circle
        //  2) 스캐너 — 처음 흰색 → 어두움(회색 + 「조금 어두워요」) → 애매(노랑) → 알아봄(녹색) · 꺾쇠 틀이 네모를 사방 40 씩 둘러싼다
        // 서버 없이 줄을 직접 그리고, 알아보기는 에디터 가짜 응답.
        // ────────────────────────────────────────────────────────────
        private static string dsResp = "";
        private static Sprite dsFace;

        private static void PlanDmScan1207()
        {
            var rows = new System.Collections.Generic.List<GameObject>();
            var want = new (string id, string name, string vis, bool photo)[]
            {
                (MessagePanelManager.WoopangId, "WOOPANG", null, false),
                ("ds_pub", "goosoon", "public", true),
                ("ds_fol", "gogle", "followingonly", true),
                ("ds_pri", "연남동이웃", "private", true),
                ("ds_unk", "새친구", null, false),
            };
            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = UnityEngine.Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) UnityEngine.Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                MessagePanelManager.EditorBase = NmDeadStub;
                ProfileManager.EditorBase = NmDeadStub;
                FollowManager.EditorBase = NmDeadStub;
                P2PManager.EditorBase = NmDeadStub;
                SfLogin(true);
                obMpm = UnityEngine.Object.FindAnyObjectByType<MessagePanelManager>(FindObjectsInactive.Include);
                // 사진 한 장 — 고양이 (가장자리 계단을 보려고 실제 사진 · 밉맵 포함)
                var bytes = System.IO.File.ReadAllBytes(@"C:\woopang-app\mockups\광태생일\cat_src.png");
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                t.LoadImage(bytes);
                int side = Mathf.Min(t.width, t.height);
                dsFace = Sprite.Create(t, new Rect((t.width - side) / 2f, (t.height - side) / 2f, side, side), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            });
            Sleep(0.5f);
            Check(() => obMpm != null && obMpm.conversationItemPrefab != null
                        && obMpm.conversationItemPrefab.transform.Find("Content/Ring0926")?.GetComponent<R0926PulseRing>() != null
                        && obMpm.conversationItemPrefab.transform.Find("Content/Avatar")?.GetComponent<Image>()?.sprite?.name == "r0926_circle",
                "준비: 대화 줄 프리팹 — 자르는 원 r0926_circle · 사진 뒤 테두리 Ring0926");
            Check(() => obMpm.woopangAvatarSprite != null && obMpm.woopangAvatarSprite.name == "r0926_woopang_avatar", "준비: WOOPANG 줄 사진 = 앱 아이콘 (r0926_woopang_avatar)");
            Check(() =>
            {
                string Spr(GameObject pf, string path) { var t = pf != null ? pf.transform.Find(path) : null; var i = t != null ? t.GetComponent<Image>() : null; return i != null && i.sprite != null ? i.sprite.name : "-"; }
                string other = Spr(obMpm.otherMessageBubblePrefab, "AvatarContainer"), admin = Spr(obMpm.adminMessageBubblePrefab, "AvatarContainer"), notice = Spr(obMpm.adminNoticePrefab, "Content/Avatar");
                bool ring = obMpm.adminNoticePrefab != null && obMpm.adminNoticePrefab.transform.Find("Content/Ring0926")?.GetComponent<R0926PulseRing>() != null;
                var banner = Find("NotificationBanner/Card0926/AvatarMask");
                string bn = banner != null ? banner.GetComponent<Image>()?.sprite?.name ?? "-" : "없음";
                log.Add($"  자르는 원 — 상대 말풍선 {other} · 관리자 말풍선 {admin} · WOOPANG 줄 {notice}(테 {ring}) · 알림 배너 {bn} · 코드가 만드는 칸 {(ProfileManager.AvatarCircle != null ? ProfileManager.AvatarCircle.name : "-")}");
                return other == "r0926_circle" && admin == "r0926_circle" && notice == "r0926_circle" && ring && bn == "r0926_circle" && ProfileManager.AvatarCircle != null && ProfileManager.AvatarCircle.name == "r0926_circle";
            }, "사진을 자르는 원 — Unity 기본 Knob(작은 그림) 남은 곳 없음 (말풍선 · WOOPANG 줄 · 알림 배너 · 코드가 만드는 칸)");

            float pollWas = 10f;
            Do(() => { pollWas = obMpm.pollIntervalForeground; obMpm.pollIntervalForeground = 999f; Click("Dock0926/Message_Button"); });   // 시험 동안 10초마다 다시 받기가 시험 줄을 지우지 않게
            Wait(() => obMpm.conversationListContent != null && obMpm.conversationListContent.gameObject.activeInHierarchy, 4f, "메세지 창");
            Sleep(2.5f);   // 서버 목록 받기(시험은 막힌 주소)가 끝나 목록을 한 번 다시 그린 뒤에 — 그 전에 넣은 줄은 지워졌다
            Do(() =>
            {
                // 서버 목록이 그린 줄은 잠깐 감추고 시험 줄만 — 끄는 동안 스스로 지워지는 줄(로딩 뼈대)이 있어 먼저 목록을 떠 둔다
                string at = "목록 떠 두기";
                try
                {
                var olds = new System.Collections.Generic.List<GameObject>();
                foreach (Transform c in obMpm.conversationListContent) olds.Add(c.gameObject);
                at = "줄 끄기";
                foreach (var o in olds) if (o != null) o.SetActive(false);
                foreach (var w in want)
                {
                    at = "줄 " + w.name;
                    var conv = new ConversationSummary
                    {
                        userId = w.id, username = w.name, visibilityMode = w.vis, lastMessage = w.photo ? "사진" : "안녕하세요",
                        isAdminBroadcast = w.id == MessagePanelManager.WoopangId, isSystemMessage = w.id == MessagePanelManager.WoopangId,
                    };
                    GameObject go;
                    if (w.id == MessagePanelManager.WoopangId)
                    {
                        // 앱과 같은 길 — WOOPANG 은 CreateConversationItem 이 AdminNoticeItem 으로 그린다 (12-07: 대화 줄로만 시험해 실제 줄을 놓쳤다)
                        typeof(MessagePanelManager).GetMethod("CreateConversationItem", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
                            .Invoke(obMpm, new object[] { conv });
                        var ct = obMpm.conversationListContent;
                        go = ct.childCount > 0 ? ct.GetChild(ct.childCount - 1).gameObject : null;
                    }
                    else go = ObRow(conv);
                    if (go == null) continue;
                    go.SetActive(true);
                    go.transform.SetSiblingIndex(rows.Count);
                    rows.Add(go);
                }
                Canvas.ForceUpdateCanvases();
                }
                catch (Exception e)
                {
                    var lines = e.ToString().Split((char)10);
                    log.Add("  실패 위치: " + at + " — " + string.Join(" | ", lines, 0, Mathf.Min(8, lines.Length)));
                    throw;
                }
            });
            Sleep(0.3f);
            Do(() =>
            {
                // 사진 있는 줄 — 받아 온 사진처럼 넣는다 (왼쪽 위 빛 포함)
                for (int i = 0; i < rows.Count; i++)
                {
                    if (rows[i] == null) { log.Add("  시험 줄이 지워짐: " + want[i].name); continue; }
                    if (!want[i].photo) continue;
                    var img = rows[i].transform.Find("Content/Avatar/AvatarImage")?.GetComponent<Image>();
                    if (img == null) continue;
                    img.sprite = dsFace; img.color = Color.white;
                    R0926AvatarGloss.Put(img);
                }
            });
            Sleep(2.0f);   // 분홍 테가 한 번 숨 쉬는 동안
            Shot("dm_rings_list");
            Check(() =>
            {
                bool ok = rows.Count == want.Length;
                for (int i = 0; i < rows.Count && ok; i++)
                {
                    if (rows[i] == null) { log.Add("  시험 줄이 지워짐: " + want[i].name); ok = false; break; }
                    var ring = rows[i].transform.Find("Content/Ring0926")?.GetComponent<R0926PulseRing>();
                    Color expect = want[i].vis == null ? obMpm.avatarRingUnknown : ProfileManager.OutlineColor(want[i].vis);
                    bool same = ring != null && ring.isActiveAndEnabled && Mathf.Abs(ring.color.r - expect.r) < 0.02f && Mathf.Abs(ring.color.g - expect.g) < 0.02f && Mathf.Abs(ring.color.b - expect.b) < 0.02f && Mathf.Abs(ring.color.a - expect.a) < 0.02f;
                    log.Add($"  {want[i].name}: 테 {(ring != null ? "#" + ColorUtility.ToHtmlStringRGBA(ring.color) : "없음")} (기대 #{ColorUtility.ToHtmlStringRGBA(expect)}) · 숨 {(ring != null ? ring.Breath : -1f):0.00}");
                    ok = same;
                }
                return ok;
            }, "메세지 줄 사진 테두리 — 상대방 공개 범위 색 (전체공개 분홍 · 팔로잉 금색 · 비공개 회색 · 모름/WOOPANG 옅은 흰색)");
            Check(() =>
            {
                var img = rows.Count > 0 && rows[0] != null ? rows[0].transform.Find("Content/Avatar/AvatarImage")?.GetComponent<Image>() : null;
                var gloss = img != null ? img.transform.Find(R0926AvatarGloss.Name) : null;
                log.Add($"  WOOPANG 사진 {(img != null && img.sprite != null ? img.sprite.name : "-")} · 빛 {(gloss != null && gloss.gameObject.activeSelf)}");
                return img != null && img.sprite != null && img.sprite.name == "r0926_woopang_avatar" && (gloss == null || !gloss.gameObject.activeSelf);
            }, "WOOPANG 줄 사진 = 앱 아이콘 (아이콘에 빛이 있어 왼쪽 위 빛은 끔)");
            Check(() =>
            {
                var pulse = rows.Count > 1 && rows[1] != null ? rows[1].transform.Find("Content/Ring0926")?.GetComponent<R0926PulseRing>() : null;
                var still = rows.Count > 2 && rows[2] != null ? rows[2].transform.Find("Content/Ring0926")?.GetComponent<R0926PulseRing>() : null;
                return pulse != null && still != null && still.Breath < 0.01f;
            }, "  └ 팔로잉 · 비공개 테는 가만히 (전체공개만 숨)");
            Do(() =>
            {
                foreach (var r in rows) if (r != null) UnityEngine.Object.Destroy(r);
                rows.Clear();
                obMpm.pollIntervalForeground = pollWas;
                var back = new System.Collections.Generic.List<GameObject>();
                foreach (Transform c in obMpm.conversationListContent) back.Add(c.gameObject);
                foreach (var o in back) if (o != null) o.SetActive(true);
                BackNow();
            });
            Sleep(0.8f);

            // 2) 스캐너 — 흰 → 회 → 노랑 → 녹색
            Do(() =>
            {
                // 반려동물 인증은 숫자 아이디만 로그인으로 본다 — petgate 시험과 같은 시험 아이디
                PlayerPrefs.DeleteKey("r0926_pet_" + PgUid);
                PlayerPrefs.DeleteKey("r0926_pet_" + PgUid + "_j");
                SfLogin(true, PgUid);
                LoginManager.Instance.CurrentUser.username = PgName;
                ProfileManager.EditorMine = () => new ProfileData { id = PgUid, username = PgName };
                ProfileManager.EditorMineDelay = 0f;
                R0926PetGate.EditorOn = true;
                R0926PetGate.EditorStatus = () => (200, "{\"ok\":true,\"required\":true,\"verified\":false}");
                var tex = new Texture2D(96, 96, TextureFormat.RGB24, false);
                for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++) tex.SetPixel(x, y, new Color(0.85f, 0.6f + x / 400f, 0.35f + y / 300f));
                tex.Apply();
                var jpg = tex.EncodeToJPG(85);
                UnityEngine.Object.DestroyImmediate(tex);
                R0926PetModal.EditorFrame = () => jpg;
                dsResp = "";
                R0926PetModal.EditorScan = () => (dsResp.Length == 0 ? 0L : 200L, dsResp.Length == 0 ? "{}" : dsResp);
                R0926PetGate.Refresh();
            });
            Wait(() => R0926PetGate.Known && R0926PetGate.LoggedIn, 4f, "인증 상태 받음");
            Do(() => { dsResp = "{\"ok\":true,\"pet\":null,\"score\":0.02,\"level\":\"none\",\"tips\":[]}"; PgModal()?.StartScan(); });
            Wait(() => PgStep() == "Scan", 3f, "스캐너");
            Sleep(0.35f);   // 첫 알아보기(0.5초 뒤) 전 — 흰색
            Shot("scan_idle_white");
            Check(() => PgModal().EditorLook == "Idle", "처음 — 흰색 틀 · 요령 한 줄 「밝은 곳에서 · 얼굴이 정면으로 · 몸까지 네모 안에」");
            Check(() =>
            {
                var w = Find(PgRoot + "/Scan0926/Window0926") as RectTransform;
                var root = Find(PgRoot + "/Scan0926") as RectTransform;
                float side = w != null ? w.rect.width : 0f, full = root != null ? root.rect.width : 0f;
                log.Add($"  네모 {side:0} · 화면 폭 {full:0} · 틀 포함 {side + 80f:0}");
                return side >= 1239f && side + 80f <= full - 40f;
            }, "스캐너 네모 1240 (예전 1000) · 꺾쇠 틀까지 화면 안 (12-07 「스캐너 사이즈 더 크면」)");
            DfLive(() => PgScanFrameOk(out _), () => { PgScanFrameOk(out string why); return "스캐너 틀 — 꺾쇠 틀 한 장이 네모를 사방 40 씩 · 예전 모서리 꺼짐 (" + why + ")"; });
            Check(() => PgText("Scan0926/Window0926/Guide0926")?.text == "밝은 곳에서 · 얼굴이 정면으로 · 몸까지 네모 안에", "  └ 요령 한 줄");
            Check(() =>
            {
                var deco = Find(PgRoot + "/Scan0926/Window0926/Deco0926");
                int outside = 0, inside = 0;
                if (deco != null)
                {
                    foreach (Transform k in deco.transform) if (k.name == "Sweep0926") outside++;
                    var clip = deco.transform.Find("ScanClip0926");
                    if (clip != null) foreach (Transform k in clip) if (k.name == "Sweep0926") inside++;
                }
                log.Add($"  훑는 빛 — 가림 안 {inside} · 가림 밖 {outside}");
                return inside == 1 && outside == 0;
            }, "  └ 훑는 빛은 가림(ScanClip0926) 안에 하나 — 네모 밖으로 튀어나온 금색 막대 없음");

            Do(() => dsResp = "{\"ok\":true,\"pet\":null,\"score\":0.03,\"level\":\"none\",\"tips\":[\"dark\"]}");
            Wait(() => PgModal().EditorLook == "Miss", 4f, "어두움 → 회색");
            Sleep(0.6f);
            Shot("scan_dark_gray");
            Check(() => PgModal().EditorLook == "Miss" && PgModal().EditorStatusText.StartsWith("조금 어두워요"), "어두우면 — 회색 · 「조금 어두워요 — 더 밝은 곳에서 비춰 주세요」");

            Do(() => dsResp = "{\"ok\":true,\"pet\":null,\"score\":0.2,\"level\":\"maybe\",\"tips\":[]}");
            Wait(() => PgModal().EditorLook == "Maybe", 4f, "애매 → 노랑");
            Sleep(0.6f);
            Shot("scan_maybe_yellow");
            Check(() => PgModal().EditorLook == "Maybe" && PgModal().EditorStatusText.StartsWith("거의 다 됐어요"), "애매하면 — 노란색 · 「거의 다 됐어요 — 조금 더 가까이, 얼굴이 정면으로 …」");

            Do(() => dsResp = "{\"ok\":true,\"pet\":null,\"score\":0.4,\"level\":\"maybe\",\"tips\":[\"far\"],\"box\":[0.05,0.7,0.25,0.88]}");   // RT-DETR 가 작게 찾음
            Wait(() => PgModal().EditorStatusText.StartsWith("조금 더 가까이"), 4f, "작게 찾음 → 노랑 + 더 가까이");
            Check(() => PgModal().EditorLook == "Maybe" && PgModal().EditorStatusText.StartsWith("조금 더 가까이"), "작게 찍혔으면 — 노란색 · 「조금 더 가까이 와 주세요 …」 (서버 RT-DETR 자리)");
            Do(() => dsResp = "{\"ok\":true,\"pet\":null,\"score\":0.02}");   // 예전 서버 (level 없음) — 점수로 셈
            Wait(() => PgModal().EditorLook == "Miss" || PgModal().EditorLook == "Idle", 4f, "예전 서버 응답");
            Wait(() => PgModal().EditorLook == "Miss", 4f, "연달아 못 알아봄 → 회색");
            Check(() => PgModal().EditorLook == "Miss" && PgModal().EditorStatusText.StartsWith("우리 아이가 잘 안 보여요"), "level 없는 예전 서버 · 연달아 못 알아보면 — 회색 · 「우리 아이가 잘 안 보여요 …」");

            Do(() => dsResp = "{\"ok\":true,\"pet\":\"dog\",\"score\":0.91,\"level\":\"good\",\"tips\":[]}");
            Wait(() => PgModal().EditorLook == "Good", 4f, "알아봄 → 녹색");
            Sleep(0.25f);
            Shot("scan_good_green");
            Check(() => PgModal().EditorLook == "Good", "알아보면 — 파스텔 짙은 녹색");
            Wait(() => PgStep() == "Form", 8f, "두 번 연달아 → 소개 쓰기");
            Check(() => PgStep() == "Form", "  └ 두 번 연달아 알아보면 찍고 소개 쓰기로 (예전 그대로)");
            Do(() =>
            {
                PgModal()?.Close();
                R0926PetGate.EditorOn = false;
                R0926PetGate.EditorStatus = null;
                R0926PetModal.EditorFrame = null;
                R0926PetModal.EditorScan = null;
                ProfileManager.EditorMine = null;
            });
            Sleep(0.4f);

            // 3) 인터넷 안내 (12-07 「'연결되었습니다' 문구가 작은데 쓸데없이 박스는 크거든? … 일정한 사이즈로」) — 끊김 · 서버 · 다시 연결
            var nbF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            Func<R0926NetworkBanner> nb = () => UnityEngine.Object.FindAnyObjectByType<R0926NetworkBanner>(FindObjectsInactive.Include);
            Action<string, object> setF = (n, v) => typeof(R0926NetworkBanner).GetField(n, nbF).SetValue(nb(), v);
            Action<string, object[]> callM = (n, a) => typeof(R0926NetworkBanner).GetMethod(n, nbF).Invoke(nb(), a);
            var heights = new System.Collections.Generic.Dictionary<string, float>();
            foreach (var state in new[] { "offline", "server", "back" })
            {
                string st = state;
                Do(() =>
                {
                    setF("nextCheck", Time.unscaledTime + 999f);   // 실제 연결 검사가 상태를 덮지 않게
                    setF("showingOffline", st == "offline");
                    setF("showingServer", st == "server");
                    setF("backOnlineUntil", st == "back" ? Time.unscaledTime + 999f : 0f);
                    if (st == "server") callM("SetServerTexts", new object[0]); else callM("SetTexts", new object[] { st == "offline" });
                });
                Sleep(1.2f);
                Do(() => heights[st] = ((RectTransform)nb().transform).sizeDelta.y);
                Shot("net_" + st);
            }
            Check(() =>
            {
                var t = nb().transform;
                var title = t.Find("Title0926").GetComponent<Text>();
                log.Add($"  상자 높이 — 끊김 {heights["offline"]:0} · 서버 {heights["server"]:0} · 다시 연결 {heights["back"]:0} · 마지막 제목 '{title.text}'");
                return Mathf.Abs(heights["offline"] - 160f) < 1f && Mathf.Abs(heights["server"] - 160f) < 1f && Mathf.Abs(heights["back"] - 112f) < 1f
                       && !t.Find("Body0926").gameObject.activeSelf && title.alignment == TextAnchor.MiddleLeft;
            }, "인터넷 안내 — 본문 있으면 160 · 「다시 연결됐어요」 만이면 112 (예전 늘 220) · 글은 세로 가운데");
            Do(() =>
            {
                setF("showingOffline", false); setF("showingServer", false); setF("backOnlineUntil", 0f); setF("nextCheck", 0f);
            });
            Sleep(0.6f);

            // 4) 주문 화면 계좌이체 칸 (12-07 「계좌번호는 주문시 노출해서 이체도 가능할 수 있도록 … 사장이 계좌노출을 응했을 때만」) — 서버가 실은 bank 를 그린다
            Do(() =>
            {
                string json = ("{\"ok\":true,\"order\":{\"no\":\"OTEST1207\",\"call_no\":\"A-007\",\"status\":\"paid\",\"how\":\"takeout\",\"how_text\":\"포장\","
                    + "\"shop\":{\"id\":\"pl_1\",\"name\":\"우팡이네집\"},\"items\":[{\"name\":\"아메리카노\",\"qty\":2}],\"subtotal\":9000,\"pay_amount\":9000,"
                    + "\"pay_at\":\"counter\",\"pay_text\":\"카운터에서 9,000원 내 주세요\",\"paid_at\":\"2026-12-07T12:00:00+09:00\",\"test\":true,\"can_cancel\":true,"
                    + "\"bank\":{\"code\":\"090\",\"name\":\"카카오뱅크\",\"account\":\"3333012345678\",\"holder\":\"우팡이네집\",\"amount\":9000}}}");
                // 편집기 어셈블리에는 SimpleJSON 이 두 벌(TextMateSharp)이라 앱 쪽 것을 리플렉션으로 부른다
                var asm = typeof(R0926ShopOrderPage).Assembly;
                object parsed = asm.GetType("SimpleJSON.JSONNode").GetMethod("Parse", new[] { typeof(string) }).Invoke(null, new object[] { json });
                typeof(R0926ShopOrderPage).GetMethod("Show").Invoke(null, new object[] { R0926ShopSheet.I, parsed });
            });
            Sleep(1.5f);
            Shot("order_bank");
            Check(() =>
            {
                var sheet = R0926ShopSheet.I;
                bool found = false;
                if (sheet != null) foreach (var t in sheet.GetComponentsInChildren<Text>(true)) if (t.isActiveAndEnabled && t.text == "계좌이체로도 낼 수 있어요") found = true;
                return found;
            }, "주문 화면 — 사장님이 켠 가게면 「계좌이체로도 낼 수 있어요」 · 은행 · 계좌 · 예금주 · 복사");
            Do(() => BackNow());
            Sleep(0.5f);
        }
    }
}
