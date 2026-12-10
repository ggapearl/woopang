# 우팡M iOS — 바뀐 것

빌드 요청마다 맨 위에 한 덩어리씩 적는다. 빌드 세션은 여기서 「이번에 확인할 것」을 본다.

## 1.2.0 (4) — 2026-12-11 · **빌드 요청** · 아이콘 빨간 숫자(배지)

> 효딩쓰 전달 (12-10 · 대표님 사진 9116): 「woopangM 에서 수정요청이 들어와도 홈 화면 앱 아이콘에 배지(빨간 숫자)가 안 뜹니다 …
> 수정요청 수신 시 아이콘 배지가 뜨도록(푸시에 badge 값, 앱 열었을 때 갱신)」 → 12-11 대표님 「그냥 여기서 하면 안돼?」

**왜 안 떴나**: 앱이 알림 허락을 `[.alert, .sound]` 로만 물었고(배지 없음), 서버 알림에도 `aps.badge` 가 없었다.

**서버 · 관리자 화면 (빌드 없이 12-11 00:15 운영 반영)**:
- `server/woopangm_push.py` — 알림마다 `aps.badge` = 처리 안 한 것 합계(`admin_app.todo_count()` — 승인 대기 + 수정 요청 + 삭제 요청(장소 수) + 열린 신고(대상 수), 관리자 화면 `badges()` 의 total 과 같은 셈). 못 세면 숫자를 싣지 않는다.
- `admin_app.html` `badges()` — 요약을 받을 때마다 `woopangM.postMessage({m: 'badge', n: total})` (앱이 이 기능을 모른다고 답하면 다시 묻지 않는다 — 1.1.0 · 브라우저는 그냥 지나감).

**앱 (이번 빌드)**:
- `Push.swift` — 알림 허락에 `.badge` 더함 · `setBadge(_:)` (`UNUserNotificationCenter.setBadgeCount` — iOS 17 대상이라 그대로).
- `WebShell.swift` `WoopangMNative` — `badge` 기능(관리자 화면 `/admin` 큰 화면에서만). `deviceKey` 는 예전처럼 `/admin/m…` 에서만.
- `WoopangMApp.swift` — 앱을 보고 있을 때 온 알림도 `.badge` 로 숫자를 올린다.
- `project.yml` — `MARKETING_VERSION 1.2.0` · `CURRENT_PROJECT_VERSION 4`.

**이번에 확인할 것**:
1. 컴파일 경고 0 — `setBadgeCount(max(0, n)) { _ in }`(완료 함수 쪽 · async 쪽과 헷갈림 경고가 나면 `Task { try? await … }` 로) · `(body["n"] as? NSNumber)?.intValue`.
2. 1.1.0 (3) 덩어리의 「이번에 확인할 것」 1 그대로(알림 capability · `aps-environment = production` · 언어 6개).
3. 대표님이 설치한 뒤:
   - 앱을 켜면 아이콘 숫자 = 관리자 화면 위 숫자 합(12-11 지금 열린 신고 3).
   - 앱을 닫아 두고 우팡 앱에서 정보수정 요청 → 알림과 함께 아이콘 숫자가 1 오른다.
   - 요청을 처리하고 나오면 숫자가 내려간다(0 이면 사라짐).
   - 숫자가 안 뜨면: 설정 › 알림 › woopangM › 「배지」가 켜져 있는지(이미 알림을 허락한 아이폰은 창 없이 더해진다).

### 결과 (Mac 빌드 세션, 2026-12-11) — **TestFlight 내부 테스트 업로드 완료 · 심사 제출 없음**

- **1.2.0 (4)** (커밋 `b627255`) · Xcode 26.3 · 고친 코드 없음.
- 업로드 00:19 KST → `VALID` → 그룹 `대표님` `IN_BETA_TESTING`(00:21) · 테스터 1명 · 공개 링크 없음 · 내부 전용(`testFlightInternalTestingOnly`).
- 확인할 것 1: 컴파일 성공 · Swift 경고 0(`setBadgeCount` · `NSNumber` 줄 경고 없음 · 도구가 내는 AppIntents 안내 한 줄뿐).
- 확인할 것 2: `aps-environment = production`(export 로그) · 언어 6개(ko · en · ja · zh-Hans · zh-Hant · es) · `PrivacyInfo.xcprivacy` 포함.
- 서버 `https://woopang.com/admin/m/` = 200.
- 확인할 것 3(아이콘 숫자)은 실기기에서 대표님 확인.

## 1.1.0 (3) — 2026-12-05 · **TestFlight 업로드함** · 요청 알림을 우팡M 으로 · 끊겨도 저절로 다시 (아래 11-19 · 11-17 덩어리까지 이 빌드에 함께)

> 대표님 (12-05): 「인터넷 연결 안 되거나 하면 이게 자동으로 다시 백그라운드에서 포그라운드로 왔을 때 안 되던 것도 다시 발생하고 해야는데
> 수정요청 왔는데 푸시 알림도 안 오거든? … 바로바로 확인할 수 있도록 정리해줘」

**왜 그랬나** (12-05 Windows 세션이 서버 기록으로 확인):
- 알림 코드(아래 11-17 덩어리)는 **빌드한 적이 없다** — 폰의 우팡M 은 1.0.0 이라 서버에 알림 토큰을 맡긴 적이 없다
  (`logs/woopangm_devices.json` 에 토큰 없음 · nginx 기록에 `/admin/m/push` 0건). 그래서 12-05 수정 요청 #20 · #21 알림은 효딩쓰 앱으로 갔다.
- 12-05 21:20 서버(8080)를 다시 켜는 사이 앱이 nginx 502 화면을 받았다. WKWebView 는 502 도 「불러오기 성공」으로 여겨
  안내 화면도 다시 시도도 없이 그 화면에 멈췄다 — 앱을 껐다 켜야 했다.

**앱 (이번 빌드)**:
- `WebShell.swift`
  - 큰 화면이 받은 우팡 주소의 502 · 503 · 504 는 막고 안내 화면으로 (`webView(_:decidePolicyFor navigationResponse:) async`)
  - 안내 화면이 떠 있으면 **앱으로 돌아올 때 · 인터넷이 다시 될 때**(`NWPathMonitor`) 바로 다시 불러온다 (예전: 화면 주소가 비었을 때만)
  - 알림 토큰은 서버가 받을 때까지 관리자 화면이 뜰 때 · 관리자 화면으로 돌아올 때마다 다시 맡긴다 (예전: 켤 때 한 번)
  - `Router.refreshShown()` — 관리자 화면을 보고 있을 때 알림이 오면 화면이 바로 새로 받는다 (`AppDelegate` 의 willPresent 에서)
- `ShellPages.swift` — 안내 화면이 3 → 5 → 10 → 20 → 30초 간격으로 저절로 다시 시도(남은 초 표시) · `online` 이면 바로 · 「다시 시도」 그대로
- `Push.swift` — `start()` 가 켤 때 한 번이 아니라 `sent == nil` 인 동안 매번(겹치지 않게 `busy`)
- `project.yml` — `CURRENT_PROJECT_VERSION 3` (2 는 아래 1.0.0 (2) 로고용이 썼다)

**서버 · 관리자 화면 (빌드 없이 12-05 21:57 운영 반영 — 지금 깔린 1.0.0 에도 바로)**:
- `admin_app.html`: 요청마다 15초 제한(사진 올리기 2분) · 끊기면 「연결이 끊겼습니다 — 다시 연결되면 저절로 불러옵니다」 + 2 · 5 · 10 · 30초 뒤 저절로 ·
  앱으로 돌아올 때 · `online` · 뒤로 가기 복원 때 바로(끊겨서 못 받은 칸까지) · 알림으로 연 요청은 목록을 못 받았으면 기다렸다가 연다 ·
  로그인이 끝났으면 그 요청(`#edit/123`)으로 돌아온다. Windows 브라우저(422 · 390 · 375 · 360px)에서 502 · 끊김 · 401 을 흉내 내 확인함.

**이번에 확인할 것**:
1. 아래 11-17 덩어리의 1 ~ 4 (알림 capability · 컴파일 · 언어 6개 · `aps-environment = production`) 와 11-19 덩어리의 1 (확대 막기 경고 0) 그대로.
2. 컴파일 — 새로 쓴 곳 **경고 0 인지**: `import Network`(`NWPathMonitor` · `pathUpdateHandler` 안의 `Task { @MainActor in … }`) ·
   `webView(_:decidePolicyFor navigationResponse:) async -> WKNavigationResponsePolicy`(`nearly matches optional requirement` 가 나면 불리지 않는다) ·
   `Router.refreshShown()` · `ShellPages.offlineHTML(retry:reason:autoRetry:)` 문자열 안의 `\(max(0, autoRetry))`
3. 대표님이 설치한 뒤 (11-17 의 5 에 더해):
   - 비행기 모드로 앱 켜기 → 안내 화면 「3초 뒤에 저절로 다시 시도합니다」 → 비행기 모드를 끄면 몇 초 안에 관리자 화면
   - 관리자 화면에서 홈으로 나갔다가 비행기 모드를 켜고 돌아오기 → 위에 「연결이 끊겼습니다 — 다시 연결되면 저절로 불러옵니다」 → 끄면 저절로 걷힌다
   - 관리자 화면을 보고 있을 때 우팡 앱에서 정보수정 요청 → 위에 우팡M 알림 + 「수정 요청」 숫자 · 목록이 바로 바뀐다

**결과 (2026-12-05, Mac 빌드 세션)** — 업로드 성공, TestFlight 내부 테스트 `IN_BETA_TESTING`
- 버전 1.1.0 · 빌드 3 · 커밋 `37948b2` · Xcode 26.3 · 업로드 12-05 22:16 KST → 처리 VALID · 배포 22:24 쯤.
- Push Notifications: 번들 ID `com.que.woopangm` 에 **없어서 새로 켬**(API, 있던 것은 In-App Purchase 하나). APNs 인증서(.p12) 안 만듦.
- 컴파일(서명 없이) `BUILD SUCCEEDED` · Swift 경고 0(AppIntents 메타데이터 안내 한 줄뿐) · 고친 코드 없음. 바이너리에 `decidePolicyForNavigationResponse` · `didFinishNavigation` · `viewForZoomingInScrollView` · `scrollViewWillBeginZooming` · 알림 받기/누르기/토큰 셀렉터 있음.
- archive: `CFBundleDevelopmentRegion = ko` · `InfoPlist.strings` 6개 언어 · `CFBundleDisplayName = woopangM` · Dark · `ITSAppUsesNonExemptEncryption = NO` · `PrivacyInfo.xcprivacy` 있음.
- `aps-environment = production` — export 로그에서 확인(올리기 export 는 `DistributionSummary.plist` 를 남기지 않음).
- 3-2 `https://woopang.com/admin/m/` → 200. 그룹 `대표님`(내부) 자동 배포 · 「테스트할 내용」 한국어. 외부 테스트 · 공개 링크 · 심사 제출 없음 · 1.0 버전 페이지 안 바꿈.
- xcodegen 이 만든 `WoopangM.entitlements` 는 커밋하지 않음(정본은 `project.yml`).
- 남은 일: 대표님이 설치 후 처음 켤 때 알림 「허용」 → Windows 세션이 `woopangm_pair.py list` 로 「알림 켜짐」 확인 · 90일 만료 기록(Windows): 우팡M 1.1.0 (3) · 2026-12-05. 위 「이번에 확인할 것」 3(실기기)은 확인하지 않음.

## (1.1.0 (3) 에 함께) — 2026-11-19 · 화면 확대 막기

> 대표님 (11-17): 「앱 안 핀치 확대/축소로 화면이 커지거나 작아지지 않게」

- 웹 쪽은 서버에서 막는다(앱 빌드 없이 — 8080 재시작 뒤 운영): 관리자 화면 `/admin` 은 11-17 부터 viewport `user-scalable=no` ·
  `touch-action: pan-x pan-y` · `gesturestart` 막기, 11-19 에 두 손가락 터치(`touchstart`·`touchmove`)·`gesturechange`·`gestureend` 막기를 더했다.
  연결 화면 `/admin/m/` 도 같은 viewport 로.
- 앱(`WebShell.swift`): 큰 화면의 `scrollView` 가 확대할 화면이 없다고 답한다(`viewForZooming(in:) → nil`) · `bouncesZoom = false` ·
  그래도 확대가 시작되면 핀치 인식을 끈다(`scrollViewWillBeginZooming`). `ignoresViewportScaleLimits = false` 는 기본값을 적어 둔 것.
  「인터넷 안 됨」 안내 화면(`ShellPages`)도 `user-scalable=no`.
- 사진 크게(아래에서 올라오는 창)는 그대로 확대된다 — 사진을 자세히 보는 곳이라 일부러 뺐다.

**이번에 확인할 것**:
1. 컴파일 — `Coordinator` 에 `UIScrollViewDelegate` 를 붙이고 `viewForZooming(in:)` · `scrollViewWillBeginZooming(_:with:)` 두 함수 —
   **경고 0 인지**(`nearly matches optional requirement` 가 나면 그 함수는 불리지 않는다)
2. 대표님이 설치한 뒤: 관리자 화면 어디서든 두 손가락으로 벌리기·오므리기 → 화면 그대로 · 지도 칸에서는 지도만 확대·축소 ·
   사진을 눌러 연 창은 확대됨 · 밀어서 뒤로 · 아래로 당겨 새로 고침 등 나머지는 그대로

## (1.1.0 (3) 에 함께) — 2026-11-17 · 수정·삭제 요청 알림 · 아이폰 창을 기기 언어로 — 빌드한 적 없음(번호 2 는 1.0.0 (2) 가 썼다)

> 대표님 (11-16): 「수정 요청 알림 — 효딩쓰앱 말고 우팡M 알림으로 (바로 고칠 수 있게)」 ·
> 「권한요청, 사진촬영 등 기본 디바이스 언어에 따라 해당 언어로 … 디바이스 팝업이 발생하도록」

- **알림(APNs)** — 관리자 화면이 뜨면 알림 허락 → 기기 토큰을 `POST /admin/m/push {key, token}` 으로 맡긴다(`Push.swift` 새 파일).
  앱에서 수정·삭제 요청이 들어오면 서버가 우팡M 으로 보내고, 누르면 **그 요청이 바로 열린다**(`Router` — link `https://woopang.com/admin#edit/<요청 번호>`).
  알림 켠 우팡M 이 없으면 서버가 예전처럼 효딩쓰로 보낸다(1.0.0 앱 · 거절해도 요청을 놓치지 않는다). 서버·관리자 화면 쪽은 Windows 에서 만들고 시험했다.
- **아이폰 창 언어** — `developmentLanguage: ko` + `WoopangM/<ko·en·ja·zh-Hans·zh-Hant·es>.lproj/InfoPlist.strings`(위치 · 카메라 · 사진 저장 문구).
  1.0.0 은 영어 앱으로 잡혀 한국어 아이폰에서도 허락 창이 영어로 떴을 것이다(우기 1.0.0 (2) 와 같은 고침).
- 위치 문구를 지금 쓰임새로 — 지역 알림 + 장소 고치기의 「현재 위치」 버튼.
- `project.yml`: `entitlements`(`aps-environment: development`) · `MARKETING_VERSION 1.1.0` · `CURRENT_PROJECT_VERSION`(12-05 에 3).

**이번에 확인할 것**:
1. **1절 「알림 켜기」** — 번들 ID `com.que.woopangm` 에 Push Notifications capability(없으면 archive 서명이 `aps-environment` 로 실패). APNs 인증서는 만들지 않는다.
2. 컴파일 — Windows 에서 컴파일하지 못했다. 우기 1.0.0 (1)(경고 0)의 `Push`·`AppDelegate`·`Router` 와 같은 모양으로 썼고, 새로 쓴 곳:
   - `Push.swift`: `requestAuthorization` async · `URLSession.shared.data(for:)` (`guard let (_, res) = try? await …`) · `JSONSerialization`
   - `WebShell.swift`: `Router`(`url.fragment` · `range(of:options: .regularExpression)` · `evaluateJavaScript(_:completionHandler: nil)`) ·
     Coordinator 에 `webView(_:didFinish:)` 하나 더 — **경고 0 인지**(`nearly matches optional requirement` 가 나면 그 함수는 불리지 않는다 → 알림 허락을 묻지 않는다)
   - `WoopangMApp.swift`: `@UIApplicationDelegateAdaptor` + `AppDelegate`(우기와 같은 모양, 간편로그인 없음)
3. archive Info.plist: `CFBundleDevelopmentRegion = ko` · .app 안에 `ko.lproj`·`en.lproj`·`ja.lproj`·`zh-Hans.lproj`·`zh-Hant.lproj`·`es.lproj` 의 `InfoPlist.strings` 6개
4. export 뒤 `DistributionSummary.plist` 의 entitlements `aps-environment = production`
5. 대표님이 설치한 뒤:
   - 켜면 바로 관리자 화면 → **「알림을 보내도 될까요」 창이 한국어로** → [허용]
   - PC 에서 `python server\launchers\woopangm_pair.py list` → 그 기기 줄에 「알림 켜짐」 (Windows 세션이 확인)
   - 우팡 앱에서 아무 장소나 정보수정 요청 → 우팡M 알림 「수정 요청」 → 누르면 그 요청 창이 바로 열린다
     (앱을 완전히 끈 상태 · 관리자 화면을 보고 있는 상태 둘 다). 같은 알림을 다시 눌러도 열린다
   - 알림 보내기 화면 「사진 넣기」 → 사진 보관함·카메라 고르기 창이 **한국어**인지

**1.0.0 (2) — 앱 목록 로고용 (2026-11-21, 대표님 직접 지시 「효딩쓰/woopangM 로고만 붙여봐」)**
- 1.0.0 (1) 과 **같은 코드**에서 빌드 번호만 2 로 올려, **내부 전용 표시(`testFlightInternalTestingOnly`)를 끄고** 업로드(22:47 KST)했다. 1.0 버전 페이지(`PREPARE_FOR_SUBMISSION`)의 「빌드」에 이 빌드를 붙여 앱 목록에 로고가 나오게 했다. **심사 제출 없음 · 외부 테스터 없음 · 공개 링크 없음.**
- 관리자 앱이라 외부로 넘기면 안 된다 — 이 빌드(1.0.0 (2)) 하나만 내부 전용이 아니다. `ExportOptions.plist` 는 그대로 내부 전용(`true`)이라 **다음 빌드부터는 다시 내부 전용**. 다음 빌드 번호는 **3 이상**.
- 기능은 (1) 과 같다.

## 1.0.0 (1) — 2026-11-15 · **첫 업로드** (올리는 법: `TESTFLIGHT.md` — 1절 처음 한 번 포함)

대표님 전용 우팡 관리자 앱. 화면은 웹(`https://woopang.com/admin`), 앱은 「포장지」 — 기기 열쇠로 비밀번호 없이 들어간다(README).
서버 쪽(`/admin/m/` 연결 화면 · `POST /admin/m/session` · 효딩쓰 허용 링크 · 기기 관리 CLI)은 Windows 에서 만들고 시험했다(33/33 · 실제 브라우저 E2E).

**이번에 확인할 것**:
1. 컴파일 — Windows 에서 컴파일하지 못했다. 효딩쓰 2.x 의 `WebShell`·`DeskNative` 와 같은 모양으로 썼고, 그 밖에 새로 쓴 곳:
   - `WebShell.swift`: async `runJavaScriptAlertPanel`/`ConfirmPanel`/`TextInputPanel`(`withCheckedContinuation` + `UIAlertController`) ·
     `createWebViewWith` → `PopupController`(아래에서 올라오는 창) · `webViewDidClose` · `Shell.redirect(for:)`/`connect(next:out:)`(`URLComponents`)
   - `WoopangMNative`: `message.frameInfo.securityOrigin.protocol`/`.host` · `frameInfo.request.url?.path`
   - `DeviceKey.swift`: Keychain(`SecItemCopyMatching`/`SecItemAdd`, `kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly`) · `SecRandomCopyBytes` · `utsname` 기기 모델
   - **경고 0 인지** — 특히 `nearly matches optional requirement` 경고가 하나라도 있으면 그 함수는 WebKit 에 **불리지 않는다**(효딩쓰 2.0.0 마이크 함수처럼).
     async alert/confirm/prompt 세 함수가 불려야 알림 보내기 화면의 「전송 완료」 같은 alert 가 뜬다 → 경고가 나면 이름표만 SDK 에 맞추고(본문 그대로) 바이너리에 셀렉터가 들어갔는지 확인
2. archive Info.plist: `CFBundleDisplayName = woopangM` · `UIUserInterfaceStyle = Dark` · 세로만 · `ITSAppUsesNonExemptEncryption = NO` · 위치/카메라/사진 저장 문구 3개 · `PrivacyInfo.xcprivacy` 가 .app 안에
3. 첫 업로드라 `TESTFLIGHT.md` 1절 — 번들 ID `com.que.woopangm` 등록 → **대표님께 앱 기록 만들기 부탁**(이름 `woopangM` · SKU `woopangm`) → 그룹 `대표님`·자동 배포
4. `TESTFLIGHT.md` 3-2 — `https://woopang.com/admin/m/` 가 200 인지(404 면 Windows 서버 재시작 전 — 보고에 적기)
5. 대표님이 설치한 뒤: 아이콘이 검정 바탕 흰 강아지 · 켜면 오프닝 없이 바로 연결 화면 → 4자리 코드 → 효딩쓰 링크 [허용] → 3초 안에 관리자 화면 · 껐다 켜면 바로 관리자 화면
   · 알림 보내기 화면의 「사진 넣기」 → 사진 보관함·카메라 고르기가 뜨는지 (WKWebView 기본 `<input type=file>` — 앱 코드 없음, 카메라 문구는 Info.plist 에 있음)

**결과 (2026-11-15, Mac 빌드 세션)** — 업로드 성공, TestFlight 내부 테스트 `IN_BETA_TESTING`
- 버전 1.0.0 · 빌드 1 · 업로드 2026-11-15 22:23 KST · App Store Connect 앱 ID `6835093584`
- 컴파일(서명 없이) `BUILD SUCCEEDED` · 경고 0 (async alert/confirm/prompt 이름표 수정 없음) · 코드 고친 곳 없음
- archive Info.plist: `CFBundleDisplayName = woopangM` · `UIUserInterfaceStyle = Dark` · `ITSAppUsesNonExemptEncryption = NO` · `PrivacyInfo.xcprivacy` 가 .app 안에 있음
- 번들 ID `com.que.woopangm` 등록 → 대표님이 앱 기록 생성 → 첫 export 는 `Error Downloading App Information`(Apple 약관 만료 403 이 겹쳤다 — 약관 동의 후 해결) → 재시도로 `EXPORT SUCCEEDED`
- 그룹 `대표님`(내부 · 모든 빌드 자동 배포 · 공개 링크 끔) + 테스터 대표님 Apple ID. 기존 betaTester 레코드는 앱마다 따로라 새 앱 그룹에 붙지 않는다(409 `Tester(s) cannot be assigned`) → `POST /v1/betaTesters` 로 이 그룹에 새로 만들어 해결
- 3-2 `https://woopang.com/admin/m/` → 200
- 90일 만료 기록(Windows): 우팡M 1.0.0 (1) · 2026-11-15
