import SwiftUI
import UserNotifications

/// 피움컷 iOS — 「포장지」 앱 (1.0.0, 2026-12-13).
///
/// 화면은 웹이다: https://piumcut.com/ (nginx → 미리보기 서버 5555). 화면·기능을 고치면 서버에서 바로 바뀌므로
/// **앱을 다시 빌드하지 않는다**. 다시 빌드하는 건 폰 기능(`PiumcutNative` — 알림 · 로그인 창 · 결과물 받기)을 바꿀 때와
/// TestFlight 90일 만료 전뿐. 안드로이드 판은 apps/piumcut-android (Capacitor) — 웹이 부르는 이름 · 답 모양이 같다.
@main
struct PiumcutApp: App {
    // 알림(APNs) 기기 토큰·알림 처리 — 아래 AppDelegate · Push.swift
    @UIApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate
    // 웹의 밝은/어두운 화면(사이드 메뉴 「어두운 화면」 — 아이폰 설정과 따로) — 상태 표시줄 글자색 · 바탕색
    @StateObject private var look = Look.shared

    var body: some Scene {
        WindowGroup {
            WebShell(start: Shell.startURL)
                // 노치·홈 막대 쪽은 화면(CSS)이 env(safe-area-inset-*) 로 직접 비켜 앉는다(viewport-fit=cover — 사파리와 같다).
                // 키보드는 비켜 간다(.container 만 무시) — 입력칸이 키보드에 가려지지 않는다(우기 iOS 와 같은 방식)
                .ignoresSafeArea(.container)
                .background(look.background.ignoresSafeArea())
                .preferredColorScheme(look.dark ? .dark : .light)
                // ① 로그인을 시스템 브라우저 쪽에서 마치고 돌아옴: com.que.piumcut://auth?t=<1회용 코드>
                //    로그인 창을 연 호출(PiumcutNative.auth)이 기다리고 있으면 거기서 끝나고, 없으면(그 사이 앱이 꺼졌다 켜짐)
                //    https://piumcut.com/#app-login=<코드> 를 열어 웹(appBridge.js)이 마저 로그인한다
                // ② 그 밖의 피움컷 주소는 그대로 앱 안에서
                .onOpenURL { url in
                    if let code = Shell.authCode(url) {
                        if !Auth.shared.finish(with: url) { Router.shared.open(Shell.appLoginURL(code)) }
                        return
                    }
                    if Shell.isOwn(url) { Router.shared.open(url) }
                }
        }
    }
}

/// 알림(APNs) — 기기 토큰을 받아 `Push` 에 넘기고, 알림이 왔을 때 어떻게 보일지 정한다.
@MainActor
final class AppDelegate: NSObject, UIApplicationDelegate, UNUserNotificationCenterDelegate {
    func application(_ application: UIApplication,
                     didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        UNUserNotificationCenter.current().delegate = self
        return true
    }

    func application(_ application: UIApplication, didRegisterForRemoteNotificationsWithDeviceToken deviceToken: Data) {
        Push.shared.didRegister(deviceToken)
    }

    func application(_ application: UIApplication, didFailToRegisterForRemoteNotificationsWithError error: Error) {
        Push.shared.didFail(error)
    }

    // 소리 없는 알림(UIBackgroundModes remote-notification) — 지금은 보내지 않는다. 받으면 바로 끝낸다
    func application(_ application: UIApplication, didReceiveRemoteNotification userInfo: [AnyHashable: Any],
                     fetchCompletionHandler completionHandler: @escaping (UIBackgroundFetchResult) -> Void) {
        completionHandler(.noData)
    }

    // 앱을 보고 있을 때 온 알림도 위에 띄운다 — 「분석이 끝났어요」 「편집이 끝났어요」는 지금 보는 화면과 다른 소식이라
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                            withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void) {
        completionHandler([.banner, .sound, .list])
    }

    // 알림을 눌러 들어옴 — 서버가 실은 link(예: https://piumcut.com/#edit-orders/<주문>)로 간다
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
                                            withCompletionHandler completionHandler: @escaping () -> Void) {
        let link = response.notification.request.content.userInfo["link"] as? String
        completionHandler()
        Task { @MainActor in Push.shared.didOpen(link: link) }
    }
}
