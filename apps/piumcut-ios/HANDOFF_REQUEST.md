<!-- 이 블록은 맥에 보낼 때 C:\nongmin-app\IOS_BUILD_HANDOFF.md 맨 위(첫 줄 안내 아래)에 그대로 옮기고, `<커밋>` 을 코드 커밋으로 바꾼 뒤
     그 파일만 커밋 · 푸시 → `python -I C:\woopang\server\voice\desk\ios_handoff.py send piumcut`. (2026-12-13 Windows 세션이 미리 써 둠 —
     지금 nongmin-app 맨 위 요청(우팡 1.2.94)이 맥에서 진행 중이라 그 파일은 건드리지 않았다) -->

## 🔔 지금 요청 — **피움컷(PiumCut) iOS 1.0.0 (1) · 첫 빌드 → TestFlight** (심사 제출은 하지 않는다) · 커밋 **`<커밋>`** (2026-12-13, Windows 세션 작성)

> **새 앱이다** — 번들 `com.que.piumcut` · 화면은 https://piumcut.com/ (웹). 우팡 · 농민닷컴 · 우기 요청과 순서 상관없다(서로 건드리지 않는다).
> 코드: 공개 저장소 `github.com/ggapearl/woopang` 의 **`apps/piumcut-ios`** — `git fetch origin && git checkout --detach <커밋>`. 우기 iOS(`apps/woogy-ios`)와 같은 **SwiftUI + WKWebView + XcodeGen** 구조라 Unity · Capacitor · CocoaPods 가 필요 없다.

### 대표님 지시
「안드로이드 출시까지 · iOS 도 (편집이 끝나면 등) 알림을 받을 수 있게 제대로 빌드해서 효딩쓰를 통해 출시까지」 (2026-12-13). 이번 요청은 **TestFlight 까지** — App Store 심사 제출은 대표님이 「출시」 하신 뒤 다음 요청으로.

### 0. 먼저 확인 (안 돼 있으면 빌드하지 말고 효딩쓰 앱으로 「피움컷 iOS — ○○ 이 필요함」 한 줄)
- App Store Connect 에 앱 「피움컷」(번들 com.que.piumcut)이 있다 — 앱 만들기는 대표님 몫(API 로 안 됨).
- 디스크 정리(상시 규칙): `DerivedData` · 지난 빌드 출력.

### 1. 만들기
```
# 우기 iOS 를 빌드하던 woopang 저장소 폴더에서
git fetch origin && git checkout --detach <커밋>
cd apps/piumcut-ios && xcodegen generate && open PiumCut.xcodeproj
```
- Xcode 26.x · 팀 `DDX8R79VU2` 자동 서명 — App ID 에 Push Notifications 가 켜져야 서명된다(자동 서명이 켠다).
- Version **1.0.0** · Build **1** (`project.yml` 의 `MARKETING_VERSION` · `CURRENT_PROJECT_VERSION`).
- **Swift 는 Windows 에서 컴파일해 보지 못했다**(맥에서 처음 컴파일). 오류가 이름 · 타입 · import 같은 작은 것이면 고쳐서 빌드하고 **고친 줄을 결과에 그대로** 적는다. 동작이 바뀌어야 하는 오류면 고치지 말고 오류 글을 효딩쓰 앱으로.

### 2. 올리기
- Archive → `xcodebuild -exportArchive -archivePath <아카이브> -exportOptionsPlist ExportOptions.plist -exportPath <폴더>` (destination upload) → TestFlight.
- TestFlight 내부 테스트 그룹 「piumcut」 을 새로 만들고 대표님을 넣는다. 「테스트할 내용」(한국어만):
  「피움컷 첫 빌드 — 로그인(카카오 · 구글 · 애플), 주문 화면에서 알림 허락, 편집이 끝나면 알림이 오고 누르면 그 주문 화면으로 가는지 봐 주세요.」

### 3. 확인 (아카이브 `.app` 에서 — 못 한 것은 못 했다고)
- `Info.plist`: `CFBundleDevelopmentRegion = en` · `CFBundleLocalizations` = en, ko, ja, es, zh-Hans · `CFBundleURLTypes` 에 `com.que.piumcut` · `UIBackgroundModes` = remote-notification · `UILaunchScreen`(LaunchBackground · LaunchLogo) · `ITSAppUsesNonExemptEncryption = NO`.
- `.app` 안 `en/ko/ja/es/zh-Hans.lproj/InfoPlist.strings` 5개 — `ko` 의 `CFBundleDisplayName = 피움컷`, 카메라 · 마이크 · 사진 문구.
- 서명 entitlements `aps-environment = production` · `PrivacyInfo.xcprivacy` 들어감 · 앱 아이콘 1024 알파 없음.

### 4. 대표님 실기기에서 볼 것 (TestFlight — 맥은 목록만 결과에 남긴다)
- 한국어 폰: 홈 화면 이름 「피움컷」 · 꾹 눌러 나오는 메뉴(복사 · 공유 · 전체 선택) 한글 · 촬영본 올리기 › 「비디오 찍기」 를 누를 때 카메라 · 마이크 창이 한글.
- 로그인: 사람 아이콘 › 카카오/구글/애플 → 시스템 로그인 창 → 끝나면 창이 닫히고 앱이 로그인돼 있다.
- 알림: 주문 화면에 처음 가면 알림 허락 → 분석 · 편집이 끝나면 알림 → 누르면 그 주문 화면.
- 받기: 결과물 받기 → 사파리가 열려 다운로드.
- **4K 영상을 사진 보관함에서 골라 올렸을 때 서버에 원본 해상도로 들어가는지** — 사진 보관함 선택은 iOS 가 영상을 줄여서 넘길 수 있다. 줄었으면 「파일」에서 고르기를 안내하거나 앱이 직접 고르는 창을 넣어야 한다(다음 판).
- 좌우로 끌어도 화면이 밀리지 않는다 · 화면 왼쪽 끝에서 밀면 앞 화면.

### 5. 결과
- 끝나면(또는 막히면) 효딩쓰 앱으로 대표님께 짧게. 결과는 이 요청 아래 「### 결과 (맥 세션, 날짜)」 로 적고 **이 파일만** 커밋 · 푸시(`git pull --rebase` 먼저).
- Version · Build · TestFlight 배포 시각 · Xcode 버전 · 고친 Swift 줄(있으면).
- App Store 페이지(설명 · 스크린샷 `apps/piumcut-ios/store/` · 앱 개인정보 · 심사 메모)는 다음 요청에서 — 문안은 `apps/piumcut-android/store/store_guide.html` 6절.
