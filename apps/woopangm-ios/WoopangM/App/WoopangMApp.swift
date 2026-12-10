import SwiftUI
import UserNotifications

/// 우팡M — 대표님 전용 우팡 관리자 앱 (1.0, 2026-11-14 · 1.1 알림, 11-17).
///
/// 화면은 웹이다: https://woopang.com/admin (관리자 웹 — 수정·삭제 요청 · 신고 · 알림 보내기). 앱은 그 화면을 꽉 채워 띄우는
/// 「포장지」라 관리자 화면을 고쳐도 **다시 빌드하지 않는다**. 다시 빌드하는 건 폰 기능(Shell/)을 바꿀 때와 TestFlight 90일 만료 전뿐.
///
/// 비밀번호 없이 — 처음 켜면 Keychain 에 기기 열쇠를 만들고(`DeviceKey`), 연결 화면(/admin/m/)이 그 열쇠로 들어간다.
/// 처음 한 번만 효딩쓰 앱으로 온 허용 링크에서 [허용] → 그 뒤로는 켜자마자 관리자 화면. 오프닝 없음(검은 실행 화면 → 바로 화면).
/// 수정·삭제 요청이 들어오면 우팡M 알림 → 누르면 그 요청이 바로 열린다(`Push` · `Router`).
@main
struct WoopangMApp: App {
    // 알림(APNs) 기기 토큰 · 알림 처리 — Push.swift
    @UIApplicationDelegateAdaptor(AppDelegate.self) private var appDelegate

    var body: some Scene {
        WindowGroup {
            WebShell(start: Shell.startURL)
                // 위(상태 표시줄)는 비켜 앉아 관리자 머리 막대 색으로 채우고, 아래(홈 막대)는 화면이 env(safe-area-inset-bottom) 으로 비켜 앉는다.
                // 키보드는 비켜 간다(.container 만 무시) — 입력칸이 가려지지 않게
                .ignoresSafeArea(.container, edges: .bottom)
                .background(Shell.barColor.ignoresSafeArea())
                .preferredColorScheme(.dark)
        }
    }
}

/// 알림(APNs) — 기기 토큰을 받아 `Push` 에 넘기고, 알림이 왔을 때 어떻게 보일지 정한다. 우기 iOS 의 AppDelegate 와 같은 모양.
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

    // 관리자 화면을 보고 있을 때 온 요청 알림도 위에 띄운다 — 누르면 그 요청으로. 보고 있던 화면은 바로 새로 받는다(12-05).
    // 아이콘 숫자도 알림에 실린 대로(.badge — 12-11). 화면이 새로 받으면 같은 합계로 다시 맞춘다
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification,
                                            withCompletionHandler completionHandler: @escaping (UNNotificationPresentationOptions) -> Void) {
        completionHandler([.banner, .sound, .list, .badge])
        Task { @MainActor in Router.shared.refreshShown() }
    }

    // 알림을 눌러 들어옴 — 서버가 실은 link(예: https://woopang.com/admin#edit/123)로 간다
    nonisolated func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse,
                                            withCompletionHandler completionHandler: @escaping () -> Void) {
        let link = response.notification.request.content.userInfo["link"] as? String
        completionHandler()
        Task { @MainActor in Push.shared.didOpen(link: link) }
    }
}
