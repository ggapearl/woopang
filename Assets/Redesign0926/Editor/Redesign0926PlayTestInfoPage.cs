using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Redesign0926
{
    public static partial class Redesign0926PlayTest
    {
        // 12-10 효딩쓰 전달 「사진 9107 — 공공데이터 장소 상세(사진 없이 정보값만 나오는 화면, 예: 광명약국 마포점)의 디자인이 엉망입니다.
        //  우측 스크롤바 모양, 왼쪽 글자 잘림·겹침, 배경 위로 글이 비치는 문제를 새로 디자인해서 고쳐 주세요. 아래에서 위로 스와이프하면
        //  이 사진처럼 댓글창이 상세 글 위에 겹쳐 뜨는 것도 같이 고쳐 주세요(스와이프 영역·스크롤 충돌 확인)」
        //  · 판: 짙은 불투명 카드 · 둥근 모서리 · 글은 판 안쪽 여백 안 · 얇은 둥근 막대(넘칠 때만)
        //  · 글: 항목 이름(작은 회색) 아래 값 · 관광공사 제공 표시는 맨 아래
        //  · 긴 글 위에서 위로 밀면 글만 내려가고 댓글은 안 열림 · 글 중간에서 아래로 밀면 닫히지 않고 글이 올라감 · 맨 위에서 아래로 밀면 닫힘
        //  · 판 바깥에서 위로 밀면 예전처럼 댓글 · 짧은 글(다 보임)은 판 위에서 위로 밀어도 예전처럼 댓글 · 다른 장소는 글 맨 위부터
        private static InputSettings.EditorInputBehaviorInPlayMode ipFocusWas;
        private static bool ipFinger;

        private static void PlanInfoPage()
        {
            const string Long = "IP 시험약국 마포점";
            DoubleTap3D host = null;
            ScrollRect sr = null;
            Text txt = null;
            bool opened = false;
            float posAfterUp = -1f;

            string Para(int n)
            {
                var b = new System.Text.StringBuilder();
                for (int i = 0; i < n; i++) b.Append("시험약국은 이름처럼 동네의 건강을 지키는 마음으로 정직하게 조제합니다. 숙련된 약사의 깊이 있는 지식과 친절한 설명으로 주민들이 안심하고 건강을 관리하도록 돕습니다. ");
                return b.ToString().Trim();
            }
            void Fill(string name, bool longText)
            {
                var f = new FacilityData { type = "subway", name = name, address = "시험 주소" };
                opened = R0926PlaceInfo.Fill(host, f);
                string intro = longText ? "장 서는 날: 월-토요일\n\n판매 품목: 의약품/의료용 기기\n\n주차: 불가능\n\n신용카드: 가능\n\n문의: 0507-0000-0000" : null;
                string ov = longText ? "(한국관광공사에서 제공한 정보입니다)\n\n" + Para(3) : "짧은 개요";
                host.SetInfoImages(null, null, false, false, null, name, -1, "WOOPANG", null,
                    longText ? "02-0000-0000" : null, longText ? "서울특별시 마포구 양화로 000 (시험동)" : "시험 주소 9", ov, null, intro);
                opened = opened && host.OpenInfo();
                sr = host.placeInfoTextPanel != null ? host.placeInfoTextPanel.GetComponentInChildren<ScrollRect>(true) : null;
                txt = sr != null && sr.content != null ? sr.content.GetComponentInChildren<Text>(true) : null;
            }
            bool Open() => host != null && host.fullscreenCanvasGroup != null && host.fullscreenCanvasGroup.gameObject.activeSelf && DoubleTap3D.Shown == host;
            bool Closed() => host == null || host.fullscreenCanvasGroup == null || !host.fullscreenCanvasGroup.gameObject.activeSelf;
            bool CommentsOpen() => CommentManager.Instance != null && CommentManager.Instance.IsPanelOpen;
            Rect Panel() => host != null && host.placeInfoTextPanel != null ? ScreenRect((RectTransform)host.placeInfoTextPanel.transform) : default;
            Vector2? OnText(float yFrac) { var r = Panel(); return r.width > 0 ? new Vector2(r.center.x, Mathf.Lerp(r.yMin, r.yMax, yFrac)) : (Vector2?)null; }
            float Pos() => sr != null ? sr.verticalNormalizedPosition : -1f;

            // 0) 관광공사 숙소 소개가 새 모양으로 — 앱의 소개 줄 만들기(TourAPIManager.IntroText)에 숙박 응답을 넣고, 관광 소개 시험(tourintro)이 보는 것과 같은 기준
            //    (그 시험은 시험 관광공사 서버(5800)가 있어야 돈다 — 여기서는 서버 없이 글 모양 길만)
            Check(() =>
            {
                const string json = "{\"response\":{\"body\":{\"items\":{\"item\":[{\"checkintime\":\"15:00\",\"checkouttime\":\"11:00\",\"chkcooking\":\"가능\","
                    + "\"parkinglodging\":\"가능<br>(10대)\",\"reservationlodging\":\"전화 예약\",\"reservationurl\":\"https://example.com/stay\","
                    + "\"infocenterlodging\":\"010-0000-0000\",\"roomtype\":\"\",\"subfacility\":\"\",\"pickup\":\"&nbsp;\"}]}}}}";
                string intro = TourAPIManager.IntroText(json, "") + "\n\n홈페이지: https://example.com";
                string s = InfoFlat(R0926InfoText.Build("", "시험 주소 1", intro, "(한국관광공사에서 제공한 정보입니다)\n\n시험 개요\n둘째 줄", ""));
                int At(string part) => s.IndexOf(part, System.StringComparison.Ordinal);
                bool has = true;
                foreach (var p in new[] { "주소: 시험 주소 1", "체크인: 15:00", "체크아웃: 11:00", "객실 취사: 가능", "주차: 가능\n(10대)", "예약: 전화 예약",
                                          "예약 사이트: https://example.com/stay", "문의: 010-0000-0000", "홈페이지: https://example.com", "개요: 시험 개요\n둘째 줄" })
                    has &= s.Contains(p);
                bool clean = !s.Contains("<") && !s.Contains("&nbsp;") && !s.Contains("픽업") && !s.Contains("부대시설") && !s.Contains("객실:");
                bool order = At("시험 주소 1") < At("체크인:") && At("체크인:") < At("홈페이지:") && At("홈페이지:") < At("시험 개요") && s.EndsWith("(한국관광공사에서 제공한 정보입니다)");
                log.Add("  숙소 소개 → 새 모양(태그 뺀 글): " + s.Replace("\n", " ⏎ "));
                return has && clean && order;
            }, "관광공사 숙소 소개(체크인 · 체크아웃 · 취사 · 주차 · 예약 · 문의 · 홈페이지) · 개요가 항목 이름 아래 값으로 — 순서 · 빈 칸 없음 · 제공처는 맨 아래");

            Wait(() => !BootOverlay.Showing, 25f, "시작화면 끝");
            Do(() => { if (Active("LoginPromptPanel")) BackNow(); });
            Do(() =>
            {
                var g = Object.FindAnyObjectByType<FirstTimeGuide>(FindObjectsInactive.Include);
                if (g != null && g.Showing) Object.FindAnyObjectByType<R0926GuideOverlay>(FindObjectsInactive.Include)?.Skip();
                host = R0926PlaceInfo.Host();
            });
            Wait(() => host != null && host.IsReady, 10f, "대리 정보 창 준비");
            Do(() =>
            {
                ipFocusWas = InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                ptTouch = InputSystem.AddDevice<Touchscreen>("PlayTestFinger");
                ipFinger = true;
            });

            // 1) 긴 글 (광명약국 같은 공공데이터 — 사진 없음)
            Do(() => Fill(Long, true));
            Wait(() => Open(), 5f, "긴 글 정보 창 열림");
            Sleep(0.9f);
            Shot("infopage_long");
            Check(() =>
            {
                var img = host.placeInfoTextPanel.GetComponent<Image>();
                bool skin = host.placeInfoTextPanel.GetComponent<R0926WindowSkin>() != null;
                bool card = img != null && img.color.a >= 0.999f && img.sprite != null && img.sprite.name == "r0926_pill" && !skin;
                log.Add($"  판: 색 알파 {(img != null ? img.color.a : -1):0.00} · 그림 {(img != null && img.sprite != null ? img.sprite.name : "없음")} · 창 테(물방울 · 네온) {(skin ? "붙음" : "없음")}");
                return opened && card;
            }, "판은 짙은 불투명 카드(뒤 AR 글자가 비치지 않음 · 물방울 모드에서도) · 사진과 같은 둥근 모서리 · 창 테 없음");
            Check(() =>
            {
                Rect p = Panel(), v = ScreenRect(sr.viewport);
                float s = Screen.width / 1440f;
                float left = (v.xMin - p.xMin) / s, right = (p.xMax - v.xMax) / s, top = (p.yMax - v.yMax) / s, bottom = (v.yMin - p.yMin) / s;
                bool soft = sr.viewport.GetComponent<RectMask2D>() != null && sr.viewport.GetComponent<Mask>() == null;
                log.Add($"  글 칸 안쪽 여백(캔버스 단위): 왼 {left:0} · 오 {right:0} · 위 {top:0} · 아래 {bottom:0} · 흐린 가리개 {(soft ? "예" : "아니오")}");
                return left >= 60f && right >= 60f && top >= 12f && bottom >= 12f && soft;
            }, "글은 판 안쪽 여백 안 (왼쪽 · 위끝에 붙어 잘리지 않음) · 위아래 흐린 가리개");
            Check(() =>
            {
                var bar = sr.verticalScrollbar;
                var h = bar != null ? bar.handleRect : null;
                var track = bar != null ? bar.GetComponent<Image>() : null;
                var hi = h != null ? h.GetComponent<Image>() : null;
                float w = h != null ? ScreenRect(h).width / (Screen.width / 1440f) : -1;
                bool inside = bar != null && ScreenRect((RectTransform)bar.transform).xMax <= Panel().xMax - 10f;
                log.Add($"  막대: 보임 {(bar != null && bar.gameObject.activeInHierarchy ? "예" : "아니오")} · 손잡이 폭 {w:0} · 그림 {(hi != null && hi.sprite != null ? hi.sprite.name : "없음")} · 홈 알파 {(track != null ? track.color.a : -1):0.00} · 판 안쪽 {(inside ? "예" : "아니오")}");
                return bar != null && bar.gameObject.activeInHierarchy && w > 0 && w <= 14f && hi != null && hi.sprite != null && hi.sprite.name == "r0926_pill" && track != null && track.color.a < 0.01f && inside;
            }, "긴 글: 판 안쪽 오른쪽에 얇은 둥근 막대 (예전 흰 네모 · 회색 홈 아님)");
            Check(() =>
            {
                string s = txt != null ? txt.text : "";
                string L(string n) => R0926InfoText.LabelOpen + n + R0926InfoText.LabelClose;
                bool items = s.Contains(L("전화번호") + "02-0000-0000") && s.Contains(L("주소") + "서울특별시") && s.Contains(L("장 서는 날") + "월-토요일")
                             && s.Contains(L("주차") + "불가능") && s.Contains(L("개요") + "시험약국은");
                bool note = s.EndsWith(R0926InfoText.LabelOpen + "(한국관광공사에서 제공한 정보입니다)</color></size>");
                bool noOld = !s.Contains("주소: ") && !s.Contains("개요: (");
                log.Add($"  글 크기 {(txt != null ? txt.fontSize : -1)} · 항목 이름 아래 값 {(items ? "예" : "아니오")} · 제공처 맨 아래 {(note ? "예" : "아니오")} · 예전 「이름: 값」 {(noOld ? "없음" : "남음")}");
                return items && note && noOld && txt.fontSize >= 44 && txt.fontSize <= 50 && R0926InfoText.LabelOpen.Contains("size=38");
            }, "글: 항목 이름(작은 회색) 아래 값 · 관광공사 제공 표시는 맨 아래 작은 글");
            Check(() =>
            {
                bool owns = host.InfoScrollOwns(OnText(0.5f).Value, out bool top);
                log.Add($"  글 높이 {sr.content.rect.height:0} · 보이는 칸 {sr.viewport.rect.height:0} · 판 위 손가락은 글 몫 {(owns ? "예" : "아니오")} · 맨 위 {(top ? "예" : "아니오")}");
                return owns && top && sr.content.rect.height > sr.viewport.rect.height;
            }, "긴 글은 판보다 길다 — 판 위 손가락은 글 몫 · 처음엔 맨 위");

            // 2) 긴 글 위에서 위로 밀기 → 글만 내려가고 댓글은 안 열림 (사진 9107)
            Finger(() => OnText(0.35f), new[] { new Vector2(0f, 560f) }, 14, null, "infopage_swipeup");
            Sleep(0.8f);
            Shot("infopage_scrolled");
            Check(() =>
            {
                posAfterUp = Pos();
                log.Add($"  위로 민 뒤: 글 자리 {posAfterUp:0.00} (1 = 맨 위) · 댓글 창 {(CommentsOpen() ? "열림" : "안 열림")} · 정보 창 {(Open() ? "그대로" : "닫힘")}");
                return !CommentsOpen() && Open() && posAfterUp < 0.95f;
            }, "긴 글 위에서 위로 밀면 글만 내려간다 — 댓글 창이 글 위에 겹쳐 뜨지 않음");

            // 3) 글 중간에서 아래로 밀기 → 닫히지 않고 글이 올라감
            Finger(() => OnText(0.65f), new[] { new Vector2(0f, -260f) }, 10, null, null);
            Sleep(0.8f);
            Check(() =>
            {
                log.Add($"  글 중간에서 아래로: 글 자리 {Pos():0.00} (앞 {posAfterUp:0.00}) · 정보 창 {(Open() ? "그대로" : "닫힘")}");
                return Open() && Pos() > posAfterUp + 0.02f && !CommentsOpen();
            }, "글 중간에서 아래로 밀면 닫히지 않고 글이 위로 돌아간다");

            // 4) 맨 위에서 아래로 밀기 → 예전처럼 닫힘
            Do(() => { sr.StopMovement(); sr.verticalNormalizedPosition = 1f; });
            Sleep(0.3f);
            Finger(() => OnText(0.5f), new[] { new Vector2(0f, -420f) }, 10, null, null);
            Wait(() => Closed(), 4f, "맨 위에서 아래로 밀어 닫힘");
            Check(() => Closed() && !CommentsOpen(), "글이 맨 위일 때 아래로 밀면 예전처럼 닫힌다");

            // 5) 판 바깥(이름 줄 쪽)에서 위로 밀기 → 예전처럼 댓글
            Do(() => Fill(Long, true));
            Wait(() => Open(), 5f, "다시 열림");
            Sleep(0.8f);
            Check(() =>
            {
                log.Add($"  다시 연 글 자리 {Pos():0.00} · 글 위치 y {sr.content.anchoredPosition.y:0}");
                return Pos() >= 0.995f;
            }, "다시 열면 글은 맨 위부터");
            Finger(() => { var r = Panel(); return r.width > 0 ? new Vector2(r.center.x, Mathf.Min(Screen.height - 10f, r.yMax + Screen.height * 0.06f)) : (Vector2?)null; },
                   new[] { new Vector2(0f, 300f) }, 10, null, null);
            Wait(() => CommentsOpen(), 3f, "판 바깥에서 위로 밀어 댓글");
            Check(() => CommentsOpen(), "판 바깥(이름 줄 쪽)에서 위로 밀면 예전처럼 댓글 창");
            Do(() => CommentManager.Instance?.ClosePanel());
            Wait(() => !CommentsOpen(), 3f, "댓글 닫힘");
            Do(() => DoubleTap3D.CloseShown());
            Wait(() => Closed(), 5f, "정보 창 닫힘");

            // 6) 짧은 글 (다 보임) — 막대 없음 · 판 위에서 위로 밀면 예전처럼 댓글
            Do(() => Fill("IP 시험역", false));
            Wait(() => Open(), 5f, "짧은 글 정보 창 열림");
            Sleep(0.9f);
            Shot("infopage_short");
            Check(() =>
            {
                var bar = sr.verticalScrollbar;
                bool owns = host.InfoScrollOwns(OnText(0.5f).Value, out _);
                log.Add($"  짧은 글: 글 높이 {sr.content.rect.height:0} · 보이는 칸 {sr.viewport.rect.height:0} · 막대 {(bar != null && bar.gameObject.activeInHierarchy ? "보임" : "숨음")} · 판 위 손가락 글 몫 {(owns ? "예" : "아니오")}");
                return (bar == null || !bar.gameObject.activeInHierarchy) && !owns;
            }, "짧은 글: 막대 없음 · 판 위 손가락은 예전처럼 창 몫");
            Finger(() => OnText(0.4f), new[] { new Vector2(0f, 300f) }, 10, null, null);
            Wait(() => CommentsOpen(), 3f, "짧은 글 위로 밀어 댓글");
            Check(() => CommentsOpen(), "짧은 글은 판 위에서 위로 밀어도 예전처럼 댓글 창");
            Do(() => CommentManager.Instance?.ClosePanel());
            Wait(() => !CommentsOpen(), 3f, "댓글 닫힘");

            Do(IpFinish);
        }

        /// <summary>정보 글을 예전 「이름: 값」 모양 글로 (꾸밈 태그 빼고) — 글 내용을 보는 시험(관광 소개 · 교통)이 쓴다</summary>
        private static string InfoFlat(string rich)
        {
            if (string.IsNullOrEmpty(rich)) return rich;
            string s = rich.Replace(R0926InfoText.Gap, "\n\n");
            s = System.Text.RegularExpressions.Regex.Replace(s, System.Text.RegularExpressions.Regex.Escape(R0926InfoText.LabelOpen) + "(.*?)" + System.Text.RegularExpressions.Regex.Escape(R0926InfoText.LabelClose), "$1: ");
            return System.Text.RegularExpressions.Regex.Replace(s, "</?(size|color)[^>]*>", "");
        }

        private static void IpFinish()
        {
            if (!ipFinger) return;
            ipFinger = false;
            if (CommentManager.Instance != null && CommentManager.Instance.IsPanelOpen) CommentManager.Instance.ClosePanel();
            DoubleTap3D.CloseShown();
            var host = R0926PlaceInfo.Host();
            if (host != null) { host.ResetData(); DataManager.Instance?.ConfigureInfo(host, null); }
            if (ptTouch != null && ptTouch.added) InputSystem.RemoveDevice(ptTouch);
            ptTouch = null;
            InputSystem.settings.editorInputBehaviorInPlayMode = ipFocusWas;
        }
    }
}
