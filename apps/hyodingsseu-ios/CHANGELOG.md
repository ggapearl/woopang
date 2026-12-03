# 효딩쓰 iOS — 바뀐 것

빌드 요청마다 맨 위에 한 덩어리씩 적는다. 빌드 세션은 여기서 「이번에 확인할 것」을 본다.

## 2.4.2 (15) — 2026-12-03 · 올리기 전 사진·영상을 한 장씩 — 폰에서 삭제 · 다시 올리기 · 영상 보기

대표님 12-03: 「업로드가 필요없는 영상일 수도 있잖아? 확인해서 보고 꾸욱 눌러서 '업로드 하지않음' '삭제' … 가능하면 폰에서도 삭제」.
「올리지 않음」은 PC 가 기억해서(화면 `2026-12-03c` · PC `photo_backup.py` 배포됨) 2.4.0 에서도 이미 된다. 이 빌드는 폰이 해야 하는 세 가지를 더한다.
- `Shell/PhotoBackup.swift`: `delete(lids:)`(백업 대상만 `PHAssetChangeRequest.deleteAssets` — iOS 확인 창 · 취소면 `cancelled`) · `forget(lids:)`(올린 기록에서 빼고 다시 훑기) · `play(lid:)`(`requestPlayerItem` → `AVPlayerViewController`) · `import AVKit`.
- `Shell/DeskNative.swift` · `Shell/ShellPages.swift`(bridgeJS): `backupDelete` · `backupForget` · `backupPlay` 세 이름. 화면은 이 이름이 있을 때만 「폰에서 삭제」·「다시 올리기」·영상 보기 단추를 보인다.
- `project.yml`: 2.4.2 (15). (14) 를 아직 안 올렸다면 건너뛰고 (15) 만 올리면 된다 — 2.4.1 의 변경(메뉴 한국어)이 그대로 들어 있다.
- Windows 에서 쓰고 **컴파일은 못 해 봤다.** 오류가 나면 `PhotoBackup.swift` 의 새 세 함수부터(`AVPlayerItem` 을 continuation 으로 넘기는 곳의 `Sendable` 경고 · `performChanges` 클로저가 잡는 `victims`).
- **이번에 확인할 것**: 업로드 성공 · 실기기(대표님): 사진첩 맨 위 올리는 줄에서 영상을 꾸욱 눌러 ① ▶ 로 재생 ② 「폰에서 삭제」→ iOS 확인 창 → 사진 앱 「최근 삭제된 항목」 ③ 확인 창에서 취소하면 그대로 다시 올라가는지 ④ ☁ 화면에서 빗금 구름 사진 → 「다시 올리기」.
- **빌드 결과 (Mac, 2026-12-03 23:39 KST 업로드)** — 커밋 `c733130`, Xcode 26.3. `xcodegen generate` → archive: **오류 0 · Swift 경고 0**(고친 곳 없음 — AppIntents 메타데이터 안내 한 줄뿐). 업로드 성공(IN_BETA_TESTING · 그룹 「대표님」) · export `aps-environment = production` · archive Info.plist 의 `UIBackgroundModes = [processing]` · `BGTaskSchedulerPermittedIdentifiers = [com.que.hyodingsseu.photobackup]` · `CFBundleLocalizations = [ko, en]` · `CFBundleAllowMixedLocalizations` · `CFBundleDevelopmentRegion = ko` · `PrivacyInfo.xcprivacy` 그대로. 심사 제출·외부 배포·스토어 페이지 없음. 기능 테스트는 하지 않음(대표님 실기기).

## 2.4.1 (14) — 2026-11-30 · 길게 눌러 뜨는 「Copy」·사진 고르기 메뉴를 기기 언어(한국어)로

대표님 11-30: 「길게 눌러서 복사하거나 사진첨부하거나 할 때 copy 라고 발생하지 않고 디바이스 언어에 맞게 한국어로 발생하도록」.
원인 — 앱이 지원 언어를 밝히지 않아 영어(개발 언어) 하나로 잡혀, WKWebView 가 띄우는 시스템 메뉴(복사 · 붙여넣기 · 찾아보기 · 번역 · 사진 보관함/사진 찍기/파일 선택)가 한국어 아이폰에서도 영어로 뜬다.
- `project.yml`: `options.developmentLanguage: ko` · 버전 2.4.1 (14). 번호는 (13) 이 이미 올라가 있어 14.
- `Hyodingsseu/Info.plist`: `CFBundleLocalizations = [ko, en]` · `CFBundleAllowMixedLocalizations = true`(일본어 등 그 밖의 기기 언어도 시스템 창은 그 언어로).
- **Swift 코드·화면(웹)은 바뀐 것이 없다.** `.lproj` 는 만들지 않았다(앱 화면은 한국어 한 벌 — 번역은 대표님이 시키실 때만).
- **이번에 확인할 것**: 업로드 성공 · archive 의 Info.plist 에 `CFBundleLocalizations`·`CFBundleAllowMixedLocalizations`·`CFBundleDevelopmentRegion = ko` 가 들어갔는지 · `aps-environment = production` · `UIBackgroundModes`·`BGTaskSchedulerPermittedIdentifiers` 그대로. 컴파일할 코드는 없다.
- 실기기 확인(대표님): 한국어 아이폰에서 채팅 글을 길게 눌러 「복사」·「찾아보기」·「번역」, 입력칸 길게 눌러 「붙여넣기」, 사진 버튼 → 「사진 보관함 / 사진 찍기 / 파일 선택」이 **한국어**로 뜨는지. 기기 언어를 영어로 바꾸면 영어로 뜨는 것도 정상.

## 2.4.0 (13) — 2026-11-27 · 첫 백업 기준을 「켠 시각」에서 「2026-11-27 0시」로

대표님 11-27: 「오늘 0시부터 하도록 해. 오늘 사진, 내일 사진 등 이제 핸드폰 사진첩에 있는 것들은 계속 업로드하도록」.
- `Shell/PhotoBackup.swift` 만 바뀜 — 처음 켜면 `since` = 2026-11-27 0시(폰의 현재 시간대, `firstSince`), 껐다 다시 켜면 그때 시각(꺼 둔 동안 찍은 건 올리지 않는다). 그 뒤 찍는 것은 계속 올린다. 나머지(조각 올리기·정리·화면 약속)는 (12) 와 같다.
- **빌드 번호 13 인 이유** — (12) 요청이 이미 Mac 에서 올라갔을 수 있어, 번호 충돌(같은 번호는 App Store Connect 가 거절)을 피하려 새로 올렸다. (12) 를 아직 안 올렸다면 건너뛰고 바로 (13) 으로 올리면 된다(번호가 연속일 필요는 없다).
- 화면(웹 `2026-11-27a`)의 안내 문구도 같이 바뀐다(「11월 27일 0시 이후 …」).
- **이번에 확인할 것**: (12) 와 같다 + 컴파일(`firstSince` 는 `DateComponents` → `Calendar.current.date(from:)`).
- **빌드 결과 (Mac, 2026-11-28 17:29 KST 업로드)** — 올린 것: **(13) 만**(12 는 올린 적 없어 건너뜀). Xcode 26.3. `xcodegen generate` → archive: **오류 0 · 경고 0**(`PhotoBackup.swift` 포함, 고친 곳 없음 — AppIntents 메타데이터 안내 한 줄뿐). 확인: 업로드 성공(IN_BETA_TESTING · 그룹 「대표님」) · `PrivacyInfo.xcprivacy` 앱 안에 있음 · `aps-environment = production`(export 로그) · archive Info.plist 에 `UIBackgroundModes = [processing]` · `BGTaskSchedulerPermittedIdentifiers = [com.que.hyodingsseu.photobackup]` · `NSPhotoLibraryUsageDescription` 있음 · `BGTaskScheduler.register`(`PhotoBackup.registerBackgroundTask()`)는 `didFinishLaunching` 안(`HyodingsseuApp.swift:39`). 기능 테스트는 하지 않음(대표님이 `PHOTO_BACKUP.md` 7항목).

## 2.4.0 (12) — 2026-11-21 · 폰 사진·영상 자동 백업 + 사진첩 정리 + 두 손가락 확대 끄기

**빌드 번호 12 인 이유** — 2.3.1 (11)(앱 목록 로고용, 11-21 22:51 업로드)이 11 을 먼저 썼다. 요청 때 적힌 「다음 빌드 번호는 12 이상」 대로 11 → 12 로 올렸다(코드는 같다). 이 빌드부터 다시 내부 전용(`ExportOptions.plist` 그대로).

대표님: 「구글 포토처럼 폰 사진·영상을 백업(LTE·Wi-Fi 상관없이), 올라간 건 ✓, 백업된 동영상·사진은 폰 사진첩에서 정리」. 화면(웹 2026-11-21a)·PC 서버(`photo_backup.py`)는 이미 배포·시험 끝. 이 빌드가 폰 사진첩을 읽고 올리는 쪽(PhotoKit)이다. 설명·약속·실기기 확인표는 **`PHOTO_BACKUP.md`**.
- `Shell/PhotoBackup.swift`(새 파일): 켠 시각 이후 사진·영상만 6MB 조각으로 이어 올리기(`photos/up`) · 사진첩 변경 감시 · 앱 열 때·백그라운드 시간(`BGProcessingTask`)에 올리기 · 정리(서버 `photos/up/verify` 재확인 → `PHAssetChangeRequest.deleteAssets`).
- `Shell/DeskNative.swift`: `backupStatus/Configure/Enable/Disable/Run/List/Thumb/CleanupPlan/Cleanup` 9개 + 사건 `'backup'`(`emitData`). `Shell/ShellPages.swift`(bridgeJS): 같은 9개 + 오류 글을 `Error` 로 감싸기. `Shell/WebShell.swift`: 앱이 앞으로 나올 때 `appBecameActive()` · `pinchGestureRecognizer` 끔. `App/HyodingsseuApp.swift`: `registerBackgroundTask()`.
- `Hyodingsseu/Info.plist`: `UIBackgroundModes = processing` · `BGTaskSchedulerPermittedIdentifiers`. `project.yml`: 2.4.0 (12) · `NSPhotoLibraryUsageDescription` 추가 · 쓰기 문구에서 「읽지는 않습니다」 삭제(이제 읽는다).
- Windows 에서 쓰고 **컴파일은 못 해 봤다** — Mac 에서 `xcodegen generate` → 빌드. 오류가 나면 `PhotoBackup.swift`(동시성 경고·`Sendable` 가능성)부터 고쳐 주세요. 새 파일은 `project.yml` 의 소스 폴더 안이라 xcodegen 이 자동으로 넣는다.
- **이번에 확인할 것**: 업로드 성공 · export 에서 `aps-environment = production` · archive Info.plist 에 `UIBackgroundModes`·`BGTaskSchedulerPermittedIdentifiers` 가 그대로 들어갔는지 · 실행하자마자 죽지 않는지(`BGTaskScheduler.register` 는 `didFinishLaunching` 안에서만). 사진 읽기·올리기·정리 동작 확인(실기기)은 대표님이 `PHOTO_BACKUP.md` 7개 항목으로 하신다 — Mac 세션은 기능 테스트를 하지 않는다.

## 2.3.1 (10) — 2026-11-20 · 키패드 위 ∧ ∨ ✓ 막대 없애기

대표님: 「채팅칠 때 키패드 위에 위아래·확인 버튼이 매번 떠서 불편. 어차피 안 쓴다」(아이폰 화면 캡처). 웹 화면(app.js)에서는 끌 수 없는 iOS 입력 도우미 막대라 앱(Swift)에서 끈다.
- `Shell/WebShell.swift`: `WKWebView.hideKeyboardAccessoryBar()` 추가 — 입력 뷰(`WKContentView`)의 클래스를 `inputAccessoryView == nil` 인 하위 클래스로 바꿔 끼운다. `makeUIView` 에서 한 번, `didFinish`(화면을 새로 불러온 뒤)에서 한 번 더 부른다. 다른 파일은 그대로.
- `project.yml`: 버전 2.3.1 (10).
- Windows 에서 쓰고 **컴파일은 못 해 봤다** — Mac 에서 `xcodegen generate` → 빌드. 오류가 나면 그 함수만 고치면 된다(런타임 API 라 `import` 는 이미 SwiftUI/WebKit 이 가져온다).
- **이번에 확인할 것(실기기 · 가장 중요)**: 채팅 입력칸을 눌렀을 때 키패드 위 막대(∧ ∨ ✓)가 **뜨지 않는지**. 아이폰 OS 가 26 이라 이 방식이 막지 못할 수 있다 — 막대가 그대로 뜨면 **고치려 애쓰지 말고** 결과에 「iOS 버전 · 막대 그대로」만 적어 주세요(그땐 다른 방법을 찾는다).
- 같이 확인: 입력칸을 눌러 글을 쓰고 보내기가 되는지 · 키보드 아래 「전송」 키(줄바꿈)가 정상인지 · 마이크/사진 버튼 · 입력 중 맞춤법 후보 줄(키패드 바로 위의 글자 후보)은 그대로 있어도 정상이다(그건 다른 막대).

**결과 (2026-11-21, Mac 빌드 세션)** — 업로드 성공, TestFlight 내부 테스트 `IN_BETA_TESTING`
- 버전 2.3.1 · 빌드 10 · 업로드 2026-11-21 22:22 KST · 커밋 `e9d5b08` · 앱 ID `6817952463`
- `xcodegen generate` 다시 → 컴파일(서명 없이) `BUILD SUCCEEDED` · 경고 0(AppIntents 안내 1줄뿐) · `hideKeyboardAccessoryBar` 포함 코드 고친 곳 없음
- archive Info.plist 2.3.1 / 10 · 업로드 export 에서 `aps-environment = production` · 그룹 `대표님`(자동 배포)에 들어감
- 키패드 위 ∧ ∨ ✓ 막대가 사라졌는지는 **실기기에서 확인하지 못했다**(Mac 세션은 기능 테스트를 하지 않는다) — 대표님 아이폰은 iOS 26.6.1 이라 이 방식이 막지 못할 수 있다. 막대가 그대로면 「iOS 26.6.1 · 막대 그대로」로 알려 주세요.
- 앱 목록 아이콘이 빈 격자인 건 1.0 버전 페이지(`PREPARE_FOR_SUBMISSION`)에 빌드가 안 붙어서다. 빌드 연결(`PATCH appStoreVersions/…/relationships/build`)은 409 `The specified pre-release build could not be added` — 이 앱 빌드가 TestFlight 내부 테스트 전용(`testFlightInternalTestingOnly`)이라 스토어 버전에는 붙일 수 없다. 심사 제출은 하지 않았다.

## 2.3.0 (9) — 2026-11-16 · 사진·영상을 사진첩에 바로 저장

대표님: 「파일함으로 가지 않고 그냥 다운로드 버튼 누르면 핸드폰 갤러리에 저장」. 화면(웹 2026-11-16a)은 이미 배포됨 — 옛 앱에서는 공유 창(파일만)으로 넘어가 「이미지 저장」을 누르게 한다.
- `DeskNative.swift`: `saveToPhotos({url, name})` 추가 — https://woopang.com/AI/doc/ 주소만 받아 임시 파일로 내려받고 `PHPhotoLibrary`(addOnly)로 사진첩에 넣는다. `import Photos`.
- `ShellPages.swift`(bridgeJS): `saveToPhotos` 한 줄. `project.yml`: `NSPhotoLibraryAddUsageDescription`, 버전 2.3.0 (9).
- Windows 에서 쓰고 **컴파일은 아직 못 해 봤다** — Mac 에서 xcodegen generate → 빌드 오류 나면 고쳐 주세요(`performChanges` async 판 · @MainActor 경고 가능성).
- 이번에 확인할 것: 사진 열어서 「저장」· 문서함 줄의 내려받기 → 사진 앱에 들어가는지(처음 한 번 사진 추가 허락 창) · 여러 장 줄에서 내려받기 · 동영상 · 사진이 아닌 파일(pdf 등)은 예전처럼 브라우저로 가는지.

**결과 (2026-11-16, Mac 빌드 세션)** — 업로드 성공, TestFlight 내부 테스트 `IN_BETA_TESTING`
- 버전 2.3.0 · 빌드 9 · 업로드 2026-11-16 20:01 KST · 커밋 `807e921` · 앱 ID `6817952463`
- 컴파일(서명 없이) `BUILD SUCCEEDED` · 경고 0(AppIntents 안내 1줄뿐) · `savePhoto` 포함 코드 고친 곳 없음
- 2-2 `PrivacyInfo.xcprivacy` 가 .app 안에 있음 · archive Info.plist 에 `NSPhotoLibraryAddUsageDescription` 들어감 · `ITSAppUsesNonExemptEncryption = NO`
- 알림 서명: archive 는 development, 업로드 export 에서 `aps-environment = production` 으로 재서명됨
- 그룹 `대표님`(내부 · 자동 배포) 에 들어감 · 수출 규정 질문 없음

## 2.2.0 (8) — 2026-10-31 · 아이패드에서 화면 가득

대표님: 「아이패드에서 발생할 때 적절히 사이즈 조절해서 잘 발생할 수 있도록」. 지금은 앱이 아이폰 전용(`TARGETED_DEVICE_FAMILY: "1"`)이라
아이패드가 폰 크기 호환 창(가운데 작은 창 + 확대 버튼)으로 띄운다.
- `project.yml`: `TARGETED_DEVICE_FAMILY "1,2"` + 아이패드 방향(세로·거꾸로·가로 둘). 코드는 그대로.
- 화면(웹 2026-10-31a)은 폭 700px 이상이면 가운데 한 줄(최대 780px)로 모아 그린다 — 이미 배포됨.
- 이번에 확인할 것: 아이패드에서 창이 아니라 화면 가득 뜨는지 · 세로/가로 돌려도 가운데 칸이 유지되는지 · 아이폰은 그대로인지.
  App Store Connect 에 아이패드 스크린샷(13인치 등)이 필요할 수 있다 — 심사 제출 때 요구하면 대표님께 알린다.

**결과** — 2026-11-01 Mac 빌드 세션 (Xcode 26.3 · iOS 26.2 SDK · xcodegen 2.46.0, 커밋 `27a152b`):
- **컴파일 성공, 고친 파일 없음** — 오류 0 · Swift 경고 0 (빌드 도구 안내 `Metadata extraction skipped. No AppIntents.framework dependency found.` 한 줄뿐). `PrivacyInfo.xcprivacy` 앱에 들어감.
- `xcodegen generate` → `TARGETED_DEVICE_FAMILY = "1,2"` · `MARKETING_VERSION 2.2.0` · `CURRENT_PROJECT_VERSION 8`.
  archive Info.plist: `UIDeviceFamily = [1, 2]` · 아이패드 방향 4개 · 아이폰 방향 세로.
- 서명: 로컬 export(업로드 안 함) 확인 — `aps-environment = production` · Apple Distribution · `beta-reports-active = 1` · `get-task-allow = 0` · export 된 IPA 의 `UIDeviceFamily = [1, 2]`.
  ⚠ 로컬 export 도 `-authenticationKey*` 3개 옵션이 있어야 한다(없으면 `No Accounts` 로 실패).
- 아카이브는 Xcode Organizer 에 「효딩쓰 2.2.0 (8)」 로 있다.
- **TestFlight 업로드 성공** — 2.2.0 (8), 2026-11-01 20:27 KST. 처리 끝(VALID, 20:28) · 수출 규정 면제 · 자동 배포로 그룹 「대표님」 에 들어감(`IN_BETA_TESTING`) · 외부 `NOT_APPLICABLE` · 심사 제출 안 함. 만료 2027-01-30.
- 아이패드 스크린샷 요구: 내부 테스트(TestFlight)에서는 나오지 않았다. 심사 제출 때만 해당.
- 대표님 확인 남음: 위 「이번에 확인할 것」 (아이패드에서 창이 아니라 화면 가득 · 세로/가로 돌려도 가운데 칸 · 아이폰은 그대로).

## 2.1.0 (7) — 2026-10-19 · 알림을 누르면 그 말로

대표님: 「알림을 누르면 그 알림의 정확한 화면으로 가기 — 재빌드 해도 되니까 진행해」.
2.0.1 은 알림을 눌러도 앱이 그냥 열리고, 화면(웹)은 어느 알림을 눌렀는지 몰라 「안 읽은 첫 글」에 앉는다(10-18 웹만으로 한 것).
- 알림을 누르면 `AppDelegate.userNotificationCenter(_:didReceive:)` 가 그 알림의 글(`content.body`)과 PC 가 싣는 보낸 시각
  (`userInfo["at"]`, 초 단위 실수)을 `Push.shared.didOpen(body:at:)` 에 맡긴다 → 떠 있는 화면에는 `pushOpen` 사건을 보내고,
  화면은 새 폰 기능 **`pushOpened()`** 로 가져간다(앱을 처음 켤 때는 화면이 뜬 뒤 가져간다).
- 화면(웹 2026-10-19a)·PC(`push.py` 가 `at` 싣기)는 이미 고쳐 두었다. 2.0.1 에는 `pushOpened` 가 없어 예전처럼 안 읽은 첫 글로 간다 —
  이 빌드를 깔아야 「그 말로」가 된다.

약속 (웹·PC 와 맞춘 모양 — 바꾸지 말 것): `pushOpened()` → 누른 지 1분 안이면 `{at: <보낸 시각 초>, body: "<알림 글>", n: <누른 차례 1,2,…>}`,
아니면 `{}`. **가져가도 지우지 않는다** — 그 사이 화면이 새로 고쳐지면(새 화면 받기) 새 화면이 다시 가져가야 해서. 같은 `n` 은 웹이 거른다.
사건 `pushOpen`(데이터 `{}`) — 누를 때마다 한 번. APNs 페이로드: `{"aps": {…}, "at": 1760850000.3}`.

Windows 에서 미리 확인한 것: 다리 JS 를 node 로 돌려 `pushOpened()` 가 `{m: 'pushOpened', a: {}}` 로 넘어가고 답이 Promise 결과가 되는 것 ·
`__deskNativeEmit('pushOpen', {})` 이 `addListener` 로 전달되는 것 · 웹 시험 `apps/hyodingsseu-android/test/push_open_test.js` 26/26
(가짜 포장지로 — 꺼진 앱·내려 둔 앱·허락 카드·화면에 없는 예전 알림·새 화면 받기·예전 포장지) · `unread_test.js` 51/51 ·
PC 페이로드(애플에 보내지 않고 가로채서 `at` 확인). Swift 는 컴파일 못 함.

**이번에 확인할 것**:
1. 컴파일 — 바뀐 곳: `App/HyodingsseuApp.swift` 의 nonisolated `userNotificationCenter(_:didReceive:withCompletionHandler:)`
   (`content.userInfo["at"] as? NSNumber` · `completionHandler()` 를 먼저 부르고 `Task { @MainActor in Push.shared.didOpen(body:at:) }`) ·
   `Shell/Push.swift`(`opened`·`openedAt`·`openCount` · `var onOpen: (@MainActor () -> Void)?` · `didOpen(body:at:)` · `lastOpened()`) ·
   `Shell/DeskNative.swift`(`init` 의 `Push.shared.onOpen = { [weak self] in self?.emit("pushOpen") }` · `case "pushOpened"`) ·
   `Shell/ShellPages.swift` bridgeJS 의 `pushOpened`.
   ⚠ `didReceive` 에 "nearly matches" 경고가 나면 불리지 않는다는 뜻 — 이름표만 SDK 에 맞춘다(2.0.1 과 같은 함수, 몸통만 바뀜).
2. TestFlight 업로드 — **업데이트**로 2.1.0 (7). `TESTFLIGHT.md` 2절·3절만(capability·프로파일은 2.0.1 에서 이미 — 바뀐 것 없음).
3. 대표님 아이폰에서: TestFlight 「업데이트」 → 앱을 내려 둔 채 PC 쪽에서 알림 두세 개를 보내게 한 뒤
   (Windows 세션이나 효딩쓰가 `server/que_outbox.py` 의 `send()` 로) **가운데 알림**을 누른다
   → 앱이 열리며 그 말이 대화 윗머리에 앉고 잠깐 분홍으로 비치는지. 앱을 완전히 끈 상태(앱 전환기에서 위로 밀기)에서 눌러도 같은지.
   맨 아래나 첫 안 읽은 글로 가면 → Mac 사파리 › 개발 › (아이폰) › 효딩쓰 로 콘솔을 열고
   `Capacitor.Plugins.DeskNative.pushOpened()` 결과를 적어 보고(앱은 `isInspectable` 이 켜져 있다).

**결과** — 2026-10-19 Mac 빌드 세션 (Xcode 26.3 · iOS 26.2 SDK · xcodegen 2.46.0, 커밋 `9b9df5c`):
- **컴파일 성공, 고친 파일 없음** — 오류 0 · Swift 경고 0. "nearly matches" 경고 없음.
  (빌드 도구 안내 `Metadata extraction skipped. No AppIntents.framework dependency found.` 한 줄뿐 — 이 앱과 상관없음.)
  바이너리에 셀렉터 확인 — 모두 있음: `userNotificationCenter:didReceiveNotificationResponse:withCompletionHandler:` ·
  `userNotificationCenter:willPresentNotification:withCompletionHandler:` · `application:didRegisterForRemoteNotificationsWithDeviceToken:` · 다리 이름 `pushOpened`.
- `PrivacyInfo.xcprivacy` 앱에 들어감. 서명·프로파일은 2.0.1 그대로(바뀐 것 없음).
  archive `aps-environment = development` → 로컬 export(업로드 안 함, 2.0.1 결과의 방법) 에서 **`production`** · Apple Distribution · `beta-reports-active = 1`.
- 아카이브는 Xcode Organizer 에 「효딩쓰 2.1.0 (7)」 로 있다(`~/Library/Developer/Xcode/Archives/2026-10-19/`).
- **TestFlight 업로드 성공** — 2.1.0 (7), 2026-10-19 11:56 KST. 처리 끝(VALID) · 수출 규정 면제 ·
  자동 배포로 그룹 「대표님」 에 들어감(`IN_BETA_TESTING`) · 외부 상태 `NOT_APPLICABLE` · 심사 제출 안 함. 만료 2027-01-17.
- 이상한 점 없음. 대표님 확인 남음: 위 3번 (가운데 알림을 눌러 그 말로 가는지 · 앱을 완전히 끈 상태에서도).

## 2.0.1 (6) — 2026-10-01 · 알림(푸시)

대표님: 「아이폰 설정 › 알림 에 효딩쓰가 없다」 — 앱이 알림 허락을 한 번도 묻지 않고 APNs 에 등록하지도 않아서였다.
- 새 폰 기능 **`pushRegister()`** — 알림 허락을 묻고(처음 한 번) → 허락하면 APNs 기기 토큰을 웹에 돌려준다(`Shell/Push.swift`).
  웹이 그 토큰을 PC 데스크 API `push` 로 보내고, PC 가 팀 키(.p8)로 APNs 에 **직접** 보낸다. Firebase·다른 SDK 없음.
- 앱을 보고 있을 때 온 알림은 띄우지 않는다(대화가 이미 화면에 있다). 알림을 누르면 앱이 대화 화면으로 열린다. 앱을 열면 아이콘 숫자(배지)를 지운다.
- 서명에 알림 권한 `aps-environment` 가 들어간다(`Hyodingsseu/Hyodingsseu.entitlements` — 정본은 `project.yml` 의 `entitlements`) → App ID 에 Push Notifications capability 가 필요하다(아래 2번).
- 화면(웹)·서버 주소는 그대로. 웹 쪽(허락을 묻는 시점·토큰 보내기)과 PC 쪽(APNs 보내기)은 Windows PC 세션이 아래 약속대로 고친다.

약속 (웹·PC 와 맞춘 모양 — 바꾸지 말 것): `pushRegister()` →
허락 `{granted: true, token: "<소문자 16진수>", platform: "ios"}` · 거절 `{granted: false, platform: "ios"}` ·
허락했지만 토큰 실패·10초 넘김 `{granted: true, platform: "ios", error: "<이유>"}`. **거절해도 Promise 는 깨지지 않는다.**

Windows 에서 미리 확인한 것: 다리 JS 를 node 로 돌려 `pushRegister()` 가 `{m: 'pushRegister', a: {}}` 로 넘어가고 답이 그대로 Promise 결과가 되는 것 ·
`project.yml`(YAML) · `Hyodingsseu.entitlements`(plist) 파싱. Swift 는 컴파일 못 함.

**이번에 확인할 것**:
1. 컴파일 — 새로 쓴 곳: `Shell/Push.swift`(`@MainActor final class Push` · `static let shared` · `register() async -> [String: Any]` ·
   `requestAuthorization(options:)` async · `withCheckedContinuation` + `Task.sleep(for: .seconds(10))` 시간 제한 · `didRegister(_:)`/`didFail(_:)` · `clearBadge()` 의 `setBadgeCount(0, withCompletionHandler: nil)` · `PushError: LocalizedError`)·
   `App/HyodingsseuApp.swift` 의 `@UIApplicationDelegateAdaptor(AppDelegate.self)` 와 `@MainActor final class AppDelegate`(`didFinishLaunchingWithOptions` ·
   `didRegisterForRemoteNotificationsWithDeviceToken` · `didFailToRegisterForRemoteNotificationsWithError` ·
   nonisolated `userNotificationCenter(_:willPresent:withCompletionHandler:)` · nonisolated `userNotificationCenter(_:didReceive:withCompletionHandler:)`)·
   `DeskNative` 의 `case "pushRegister"` · `WebShell.Coordinator.becameActive()` 의 `Push.shared.clearBadge()` · `ShellPages.bridgeJS` 의 `pushRegister`.
   ⚠ `UNUserNotificationCenterDelegate` 두 함수에 "nearly matches" 경고가 나면 **불리지 않는다는 뜻**이다(2.0.0 의 마이크 함수와 같은 일) — 이름표만 SDK 에 맞춘다.
   `xcodegen generate` 뒤 빌드 설정에 `CODE_SIGN_ENTITLEMENTS = Hyodingsseu/Hyodingsseu.entitlements` 가 들어갔는지도.
2. 서명 — App ID `com.que.hyodingsseu` 에 이제 **Push Notifications capability** 가 필요하다
   (지금까지는 capability 가 없어 와일드카드(`*`) 팀 프로파일로 서명됐다 — 1.0.3 (4) 결과 참고. 이번엔 이 앱 전용 프로파일이 새로 생긴다).
   자동 서명 + `-allowProvisioningUpdates` 면 Xcode 가 App ID 에 켜고 프로파일을 만든다.
   archive/export 가 `aps-environment` · 프로비저닝 프로파일 오류로 실패하면 개발자 사이트(Certificates, IDs & Profiles › Identifiers ›
   `com.que.hyodingsseu` › Push Notifications 체크) 또는 App Store Connect API(`POST /v1/bundleIdCapabilities`, `capabilityType: PUSH_NOTIFICATIONS`)로 켠 뒤
   `TESTFLIGHT.md` 2-3 부터 다시. APNs 인증서(.p12)는 만들지 않는다 — PC 는 팀 키(.p8) 토큰 방식으로 보낸다.
   확인: 2-4 뒤 `build/export/DistributionSummary.plist` 의 entitlements 에 `aps-environment = production` 이 들었는지 — archive 는 development, TestFlight 용 export 에서 production 으로 바뀐다
   (PC 는 production(`api.push.apple.com`)부터 보낸다).
3. TestFlight 업로드 — **업데이트**로 2.0.1 (6). `TESTFLIGHT.md` 1절(앱 기록·내부 테스트 그룹)은 이미 했다 → 건너뛰고 2절·3절만.
4. 대표님 아이폰에서: TestFlight 「업데이트」 → 짝 지은 뒤 앱이 알림 허락을 **한 번** 묻는다 → 허락 → 설정 › 알림 에 「효딩쓰」가 보인다.
   PC 가 보낸 알림이 잠금 화면에 뜨는지 · 앱을 보고 있을 땐 배너가 안 뜨는지 · 알림을 누르면 대화 화면으로 열리는지 · 열면 아이콘 숫자가 지워지는지.
   (허락을 묻는 시점은 웹이 정한다 — 웹이 아직 `pushRegister()` 를 안 부르면 묻지 않는다. 그건 앱 문제가 아니다.)

**결과** — 2026-10-01 Mac 빌드 세션 (Xcode 26.3 · iOS 26.2 SDK · xcodegen 2.46.0):
- **컴파일 성공, 고친 파일 없음** — 오류 0 · 경고 0. "nearly matches" 경고 없음.
  경고는 이름이 *비슷할 때만* 나와서, 바이너리에 ObjC 셀렉터가 들어갔는지 따로 확인했다 — 모두 있음:
  `userNotificationCenter:willPresentNotification:withCompletionHandler:` · `userNotificationCenter:didReceiveNotificationResponse:withCompletionHandler:` ·
  `application:didRegisterForRemoteNotificationsWithDeviceToken:` · `application:didFailToRegisterForRemoteNotificationsWithError:` ·
  `application:didFinishLaunchingWithOptions:`(여기서 `UNUserNotificationCenter.current().delegate = self`) · 마이크 · 다리(`didReceiveScriptMessage:replyHandler:`).
- `xcodegen generate` → `CODE_SIGN_ENTITLEMENTS = Hyodingsseu/Hyodingsseu.entitlements` (Debug·Release 둘 다). entitlements 파일은 커밋된 내용 그대로.
- **서명 · capability**: 자동 서명 + `-allowProvisioningUpdates` 가 App ID 에 **Push Notifications 를 켰다**
  (빌드 전 `IN_APP_PURCHASE` 만 → 뒤 `IN_APP_PURCHASE, PUSH_NOTIFICATIONS`). API·개발자 사이트 손댈 필요 없었다. APNs 인증서(.p12) 안 만듦.
  이번부터 와일드카드 대신 이 앱 전용 프로파일: 개발 `iOS Team Provisioning Profile: com.que.hyodingsseu`, 배포 `iOS Team Store Provisioning Profile: com.que.hyodingsseu`
  (capability 가 바뀌며 예전 배포 프로파일이 INVALID 가 됐고 export 때 새로 만들어져 ACTIVE).
  archive 는 `aps-environment = development`, TestFlight 용 export 는 **`production`**.
- ⚠ `build/export/DistributionSummary.plist` — Xcode 26 은 `ExportOptions.plist` 가 `destination: upload` 면 `-exportPath` 폴더를 **만들지 않는다**(업로드만 함).
  그래서 같은 아카이브를 `destination: export` 로 바꾼 임시 설정으로 **로컬 export 만 한 번 더**(업로드 안 함, 원본 `ExportOptions.plist` 는 그대로) 해서 확인:
  `DistributionSummary.plist` 와 IPA 서명 모두 `aps-environment = production` · Apple Distribution · `get-task-allow = 0`.
  다음부터 이 확인이 필요하면 같은 방법으로.
- **TestFlight 업로드 성공** — 2.0.1 (6), 2026-10-01 23:19 KST. 처리 끝(VALID) · 수출 규정 자동 면제 ·
  자동 배포로 그룹 「대표님」 에 들어감(`IN_BETA_TESTING`) · 외부 상태 `NOT_APPLICABLE` · 그룹은 「대표님」(내부) 하나 · 심사 제출 안 함.
- 대표님 확인 남음: 위 4번 (TestFlight 「업데이트」 → 알림 허락 → 설정 › 알림 에 효딩쓰 · 잠금 화면 알림 · 앱 보는 중 배너 없음 · 탭하면 대화 화면 · 배지 지워짐).

## 2.0.0 (5) — 2026-10-01 · **「포장지」 앱으로 바꿈** (올리는 법: `TESTFLIGHT.md`)

대표님 결정: 「농민닷컴처럼 포장지를 만들어 놓고 실제 개발은 웹으로 — 매번 새로 빌드하지 않게(폰 기능 개발할 때만 빼고)」.
- 화면은 **웹** `https://woopang.com/hyodingsseu/` — 안드로이드 앱과 같은 화면(`apps/hyodingsseu-android/web`). 화면을 고쳐도 다시 빌드하지 않는다.
- 이 앱은 WKWebView + 폰 기능 다리 `DeskNative`(아이폰 목소리 읽기·진동·바깥 링크·기기 이름) + 마이크 허락 + 오프라인 안내 화면만 (README 「파일」).
- 1.x 의 SwiftUI 화면 코드는 지웠다(커밋 `d4a47df` 에 있다). 번들 ID 그대로 → TestFlight 에서 업데이트로 덮어쓴다.
- 상태 표시줄 글자는 늘 흰색(화면 맨 위 막대가 남색) — `UIStatusBarStyleLightContent`.
- ⚠ 1.x 의 연결(Keychain)은 넘어오지 않는다 → 처음 한 번 PC 창 ☰ → 휴대폰 앱 → 새 코드로 다시 연결.
- 1.0.3 (4) 가 2026-10-01 08:20 TestFlight 에 올라가 있다(아래 결과) → **앱 기록·내부 테스트 그룹·자동 배포가 이미 있으니**
  `TESTFLIGHT.md` 1절은 건너뛰고 2절(빌드·업로드)만. 대표님 아이폰은 TestFlight 에서 「업데이트」.

Windows 에서 미리 확인한 것: 다리 JS(`ShellPages.bridgeJS`)를 실제 `woopang.com/hyodingsseu/` 에 넣고 아이폰 크기(390×844) Edge 로 열어 —
웹이 폰 기능을 알아보고(`getPlatform()=ios`, 시작하자마자 `setBars` 를 다리로 부름) 연결 화면이 오류·가로 넘침 없이 뜸. Swift 는 컴파일 못 함.

**이번에 확인할 것**:
1. 컴파일 — 새로 쓴 곳: `WebShell`(UIViewRepresentable · `@MainActor` Coordinator · async `decidePolicyFor` · async `requestMediaCapturePermissionFor`)·
   `DeskNative`(`WKScriptMessageHandlerWithReply` 의 async `userContentController(_:didReceive:)` · `AVSpeechSynthesizerDelegate` nonisolated)·`ShellPages`
2. TestFlight 업로드 → 대표님 아이폰에서 설치(1.x 위에 덮어쓰기)
3. 대표님이 쓰시면서: 연결 코드로 짝 짓기 · 마이크로 말해서 시키기(처음에 마이크 허락 한 번) · 답 「읽기」(아이폰 목소리) ·
   답 속 문서 경로·기사 링크가 사파리로 열리는지 · 키보드가 입력칸을 가리지 않는지 · 비행기 모드에서 안내 화면 → 다시 시도

**결과** — 2026-10-01 Mac 빌드 세션 (Xcode 26.3 · iOS 26.2 SDK · xcodegen 2.46.0):
- **컴파일 성공** — 오류 0. 처음 빌드에서 경고 1건이 **마이크 허락 함수가 불리지 않는다**는 뜻이라 고쳤다(아래). 고친 뒤 경고 0.
  `decidePolicyFor`·`createWebViewWith`·`DeskNative` 의 async `didReceive`·nonisolated `didFinish`·`ShellPages`·`.ignoresSafeArea(.container)` 는 그대로 통과
  (바이너리에 ObjC 셀렉터가 들어간 것까지 확인).
- `PrivacyInfo.xcprivacy` 가 `.app` 안에 들어감.
- **TestFlight 업로드 성공** — 2.0.0 (5), 2026-10-01 18:56 KST. 처리 끝(VALID) · 수출 규정 자동 면제 ·
  자동 배포로 그룹 「대표님」 에 들어감(`IN_BETA_TESTING`) · 외부 상태 `NOT_APPLICABLE` · 그룹은 「대표님」(내부) 하나 · 심사 제출 안 함.
- **고친 파일 2곳** (뜻은 그대로, 적어 둔 의도대로 실제 동작하게):
  1. `Shell/WebShell.swift` — 마이크 허락 함수의 이름표.
     async 판 Swift 이름은 `webView(_:decideMediaCapturePermissionsFor:initiatedBy:type:)` 인데(SDK 의 `WK_SWIFT_ASYNC_NAME`, iOS 15+),
     콜백 판 이름표(`requestMediaCapturePermissionFor:initiatedByFrame:`)로 적혀 있어 컴파일러가 "nearly matches" 경고를 냈다.
     이대로면 WebKit 이 이 함수를 **부르지 않아** 「구현 안 함 = 매번 묻기(Prompt)」가 된다 → 주석의 의도(웹이 한 번 더 묻지 않게)와 반대.
     이름표 두 개만 바꿨다. 본문(woopang.com 만 `.grant`, 그 밖은 `.deny`)은 그대로.
  2. `project.yml` + 새 파일 `Hyodingsseu/Info.plist` — 상태 표시줄 흰 글자.
     `INFOPLIST_KEY_UIViewControllerBasedStatusBarAppearance: NO` 는 Xcode 가 자동 생성을 **지원하지 않는 키**라
     (Xcode 26 의 `CoreBuildSystem.xcspec` 에는 `UIStatusBarHidden`·`UIStatusBarStyle` 만 있다) 앱 Info.plist 에서 **조용히 빠졌다.**
     빠지면 `UIStatusBarStyleLightContent` 가 무시되고, `setBars` 는 아이폰에서 아무 일도 안 하므로 라이트 모드에서 남색 막대 위 시계·배터리가 검게 나온다.
     → 그 키 하나만 담은 `Hyodingsseu/Info.plist` 를 두고 `INFOPLIST_FILE` 로 연결(`GENERATE_INFOPLIST_FILE: YES` 는 그대로 — Xcode 가 빌드 때 합친다).
     합친 결과에 자동 생성 키(이름·버전·마이크 문구·실행 화면·씬·세로 고정·수출 규정)가 모두 남아 있는 것 확인. 앞으로 INFOPLIST_KEY_ 로 안 되는 키는 이 파일에.
- 대표님 확인 남음: TestFlight 에서 「업데이트」 → 위 「이번에 확인할 것」 3번 + 상태 표시줄 글자가 라이트·다크 모두 흰색인지 · 마이크 첫 사용 때 허락을 한 번만 묻는지.

## 1.0.3 (4) — 2026-09-30 · **TestFlight 첫 업로드** (2026-10-01 08:20 올라감 — 1.x 마지막 SwiftUI 판)

1.0.2 (3) 는 준비만 하고 올린 기록이 없다 → **이번이 첫 업로드**라 `TESTFLIGHT.md` 1절(App Store Connect 앱 기록 · 내부 테스트 그룹)이 필요하다.
1.0.2 (3) 의 바뀐 것(아래 덩어리)도 이번 빌드에 모두 들어 있다.

2026-09-30 Windows 세션이 고침:
- **말풍선마다 받은 시각** — 텔레그램처럼 작게: 오늘이면 「오후 10:51」, 아니면 「9/28 오후 10:51」(`StampText`).
  PC 가 사건(`user`·`text`·`incoming`)마다 붙여 주는 `ts`(유닉스 초)를 `ChatItem.time` 에 담는다(`DeskStore.time`). `ts` 가 없는 예전 사건은 시각을 안 그린다.
  대표님 말은 말풍선 오른쪽 아래(흰색 66%), 효딩쓰 답은 이름 옆, 알림 말풍선은 오른쪽 아래. 「읽기」(소리)에는 안 들어간다(본문만 읽음).
  PC 창·안드로이드 앱은 이미 같은 모양으로 나간다(서버 쪽 반영 끝).

**이번에 확인할 것**:
1. 컴파일 — Windows 에서 컴파일하지 못했다. 새로 쓴 곳: `StampText`(View · `if let` 본문 · DateFormatter `a h:mm`)·
   `ChatItem.time`/`init(time:)`·`DeskStore.time(_:)`·`text` 사건의 `update` 클로저(`item.time = at`)·
   `UserBubble`/`AIMessage`/`InboxBubble` 의 `time` 인자(기본값 nil 이라 다른 호출은 그대로)
2. 1.0.2 (3) 의 「이번에 확인할 것」 1~4 도 같이 (아래)
3. TestFlight 업로드 → 대표님 아이폰에서 설치 → 말풍선에 시각이 보이는지

**결과** — 2026-10-01 Mac 빌드 세션 (Xcode 26.3 · iOS 26.2 SDK · xcodegen 2.46.0):
- **컴파일 성공, 고친 파일 없음.** 서명 없이 build 한 번에 통과 — 이 앱 소스에서 오류 0 · 경고 0.
  위 확인 대상(`StampText` · `ChatItem.time`/`init(time:)` · `DeskStore.time(_:)` · `text` 사건 `update` 클로저 ·
  `UserBubble`/`AIMessage`/`InboxBubble` 의 `time` 인자)과 1.0.2 (3) 의 `DocLinks` · `AttachmentStrip` · `handleLink`(nonisolated) · `FileLink` 모두 그대로.
- `PrivacyInfo.xcprivacy` 가 `.app` 안에 들어감 (UserDefaults · CA92.1). 아이콘 1024 · 알파 없음.
- **TestFlight 업로드 성공** — 1.0.3 (4), 2026-10-01 08:20 KST. 처리 끝(VALID) · 수출 규정 질문 없음(자동 면제).
- 내부 테스트 그룹 **「대표님」**: 자동 배포 켬 · 공개 링크 꺼짐 · 테스터 `ggapearl@gmail.com`(계정 소유자, 초대 메일 나감) · 이 빌드 들어감(`IN_BETA_TESTING`).
  외부 그룹 없음 · 외부 상태 `NOT_APPLICABLE`(내부 테스트 전용 업로드라 외부로 못 넘김) · 심사 제출 안 함.
- 첫 업로드라 생긴 일 (`TESTFLIGHT.md` 1절):
  - 이 앱은 capability(푸시 등)가 없어 archive 가 **와일드카드(`*`) 팀 프로파일**로 서명됐고, 그래서 1-1 의 전제와 달리
    App ID 가 자동 등록되지 않았다 → App Store Connect API 로 `com.que.hyodingsseu` 를 직접 등록.
  - 앱 기록은 API 로 만들 수 없어 대표님이 브라우저에서 만듦(효딩쓰 · SKU `hyodingsseu`).
    앱 기록 없이 2-4 를 돌리면 `Error Downloading App Information`(`missingApp`)으로 실패한다.
  - 그룹·테스터·자동 배포는 브라우저 대신 API 로 만들었다.
- 대표님 확인 남음: 아이폰 TestFlight 에서 설치 · 말풍선에 시각이 보이는지 · 1.0.2 (3) 「이번에 확인할 것」 4번.

## 1.0.2 (3) — 2026-09-28 · TestFlight 준비 (올리지 않음 — 1.0.3 (4) 로 올린다)

2026-09-28 Windows 세션이 고침 — 안드로이드 앱(`apps/hyodingsseu-android`)과 기능을 맞췄다. 서버 쪽은 이미 반영돼 있다.

- **TestFlight 준비**: 버전 1.0.2 (3) · `ITSAppUsesNonExemptEncryption = NO`(수출 규정 질문 없음) ·
  `PrivacyInfo.xcprivacy`(UserDefaults 사유 CA92.1 — `project.yml` 에서 resources 로 명시) · `ExportOptions.plist`(내부 테스트 전용 업로드)
- **PC 문서 경로 누르면 열기**: 답 속 `C:\que-desk\…` 경로가 링크로 보이고(`DocLinks` → hyodoc://), 누르면 PC 에 서명 링크(`GET doc?path=`)를 받아
  사파리로 연다(`DeskStore.handleLink`/`openDoc`, `HyodingsseuApp` 의 openURL). 폰에서 md 는 읽기 좋게, 폴더는 그림 목록으로 열린다
- **그림·파일 붙임**: `user`·`incoming` 사건의 `images`(서명 링크 배열)·`files`([{name,url}]) 를 말풍선 아래 작은 그림·파일 링크로(`AttachmentStrip`)
  — 대표님이 텔레그램으로 보낸 사진, 휴대폰으로 나간 카드뉴스가 대화에 보인다
- 새 사건 종류 `incoming` kind `phone_out` 이름 「📱 휴대폰으로 보냄」 — 텔레그램으로 나간 것(효딩쓰·AI Office)이 대화에도 한 줄로
- 「읽기」(아이폰 목소리): 괄호 안·#번호·60d563 같은 6자리 번호·파일 경로는 읽지 않고, 9/29 는 「9월 29일」로 (`Audio.swift` SpeechText —
  대표님 지시: 기계용 내용은 괄호 안에, 소리로는 건너뛴다. PC `voice.for_speech` 와 같은 규칙)
- 켜자마자 「PC 창과 연결됨」 — 예전엔 지금까지 대화를 받고도 첫 긴 폴링(최대 25초)이 끝날 때까지 「연결하는 중」이었다
- 연결 화면 안내: 「☰ → 아이폰 앱」 → 「☰ → 휴대폰 앱」 (PC 창 메뉴 이름이 바뀜 — 안드로이드 앱도 같은 창구를 쓴다)

**이번에 확인할 것**:
1. 컴파일 — 새로 쓴 곳: `DocLinks`(raw 문자열 정규식)·`AttachmentStrip`·`handleLink`(nonisolated, `OpenURLAction` — HyodingsseuApp 에서 store 를 잡아 부름)·`FileLink`
2. `.app` 안에 `PrivacyInfo.xcprivacy` 가 들었는지 (`TESTFLIGHT.md` 2-2)
3. TestFlight 업로드 성공 → 대표님 아이폰에 설치
4. 대표님이 쓰시면서: 연결 코드로 짝 짓기 · 말로 시키기 · 「읽기」로 괄호가 든 답을 읽혀 괄호 안이 빠지는지 · 답 속 `C:\que-desk\…` 경로를 누르면 사파리에서 열리는지

## 1.0.1 (2) — 2026-09-26

- 앱 아이콘·머리 구슬을 **빨간 고양이(큰 눈망울)** 로 — `Assets.xcassets/Cat.imageset`, `AppIcon` 교체
- 답마다 **「읽기」 버튼** — 누르면 그 답을 끝까지 읽고, 읽는 중에 누르면 멈춤 (`DeskStore.readAloud`)
- 서버 쪽(이미 반영): 모델은 Opus 5.5 하나로 고정 — 설정의 「생각의 깊이」 선택지는 하나만 보인다(정상)

**이번에 확인할 것**: 컴파일 · 새 아이콘이 홈 화면에 보이는지 · 상단 고양이 · 「읽기」 버튼으로 소리 나는지

## 1.0.0 (1) — 2026-09-26 첫 버전

- PC 효딩쓰와 같은 대화 (지금까지 대화 받아오기 + 긴 폴링으로 실시간 · 글자 단위로 흘러나옴)
- 글로 시키기 · 말로 시키기(누르고 말하고 다시 누르기 → PC 가 받아적음)
- 허락 카드(허락 / 계속 허락 / 거절) · 선택 카드
- ☰ 대화 상대: 효딩쓰 · AI Office 직원 15명(일하는 중이면 분홍 고리) · 설정 · 새 대화
- 직원과 따로 대화 (지시 → 답 올 때까지 3초마다 확인)
- 답을 소리로: 아이폰 목소리(바로) 또는 PC 소희 목소리 · 말 빠르기 0.8~1.6배
- 생각의 깊이(빠르게·보통·깊게) · 연결 끊기(PC 쪽 열쇠도 지움)
- 라이트·다크 둘 다 (PC 창과 같은 농핑크·남색)

**이번에 확인할 것**: 컴파일 · 연결 코드로 짝 짓기 · 말로 시키기(마이크 권한) · 허락 카드 버튼 · ☰ 에서 직원 대화
