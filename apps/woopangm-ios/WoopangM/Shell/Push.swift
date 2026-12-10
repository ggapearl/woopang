import UIKit
import UserNotifications

/// 우팡M 알림(APNs) — 수정·삭제 요청이 들어오면 바로 (1.1.0 · 2026-11-17 대표님 「수정 요청 알림 — 효딩쓰앱 말고 우팡M 알림으로 (바로 고칠 수 있게)」).
/// Firebase 없이 Apple 에 직접. 효딩쓰 iOS 2.0.1 · 우기의 Push.swift 와 같은 방식(검증됨).
///
/// 관리자 화면(/admin)이 뜨면 앱이 켜져 있는 동안 한 번: 알림 허락을 묻고(창은 처음 한 번만 뜬다) → 허락했으면 기기 토큰을 받아
/// 기기 열쇠와 함께 서버에 맡긴다(`POST /admin/m/push` — 허용된 기기 열쇠만 받는다). 서버는 요청이 들어오면 이 토큰으로 보낸다
/// (server/woopangm_push.py). 알림을 끄거나 거절하면 서버가 예전처럼 효딩쓰 앱으로 보낸다.
/// 알림을 누르면 그 요청이 열린다 — link 예: https://woopang.com/admin#edit/123 (`Router`).
@MainActor
final class Push {
    static let shared = Push()

    private static let endpoint = URL(string: "https://woopang.com/admin/m/push")!
    /// 서버가 받은 토큰 — 같은 토큰을 또 보내지 않는다(켤 때마다 한 번은 보낸다: 토큰은 앱을 다시 깔거나 복원하면 바뀔 수 있다)
    private var sent: String?
    private var busy = false

    /// 관리자 화면이 뜰 때 · 앱으로 돌아올 때 부른다 — 서버가 토큰을 받을 때까지 매번 다시(12-05: 예전엔 켤 때 한 번만이라
    /// 서버를 다시 켜는 순간에 한 번 실패하면 다음에 앱을 새로 켤 때까지 알림이 효딩쓰로 갔다). 허락 창은 iOS 가 처음 한 번만 띄운다
    func start() {
        guard sent == nil, !busy else { return }
        busy = true
        Task {
            defer { busy = false }
            // .badge — 12-11 「수정요청이 와도 아이콘에 빨간 숫자가 안 뜬다」: 1.1.0 은 배지를 묻지 않아 서버가 숫자를 실어도 안 보였다.
            // 이미 알림을 허락한 아이폰은 창 없이 배지가 더해진다(안 보이면 설정 › 알림 › woopangM › 배지)
            let granted = (try? await UNUserNotificationCenter.current().requestAuthorization(options: [.alert, .sound, .badge])) ?? false
            guard granted else { return }
            UIApplication.shared.registerForRemoteNotifications()
        }
    }

    /// 아이콘 빨간 숫자 — 관리자 화면이 처리 안 한 것 합계를 받을 때마다(WoopangMNative 'badge'). 0 이면 지운다.
    /// 앱이 꺼져 있을 때는 서버가 알림에 실은 aps.badge 가 올린다(server/woopangm_push.py)
    func setBadge(_ n: Int) {
        UNUserNotificationCenter.current().setBadgeCount(max(0, n)) { _ in }
    }

    /// 알림을 눌러 들어옴 — 서버가 실은 link(관리자 화면의 그 요청)로 간다
    func didOpen(link: String?) {
        guard let link, let url = URL(string: link) else { return }
        Router.shared.open(url)
    }

    // MARK: AppDelegate 가 부른다

    func didRegister(_ deviceToken: Data) {
        let hex = deviceToken.map { String(format: "%02x", $0) }.joined()
        guard hex != sent, let key = DeviceKey.current() else { return }
        Task { await upload(hex, key: key) }
    }

    /// 시뮬레이터 · 알림 capability 없는 서명 등 — 알림은 효딩쓰로 간다(서버가 알아서)
    func didFail(_ error: Error) {}

    // MARK: -

    private func upload(_ hex: String, key: String) async {
        var req = URLRequest(url: Self.endpoint)
        req.httpMethod = "POST"
        req.timeoutInterval = 15
        req.setValue("application/json", forHTTPHeaderField: "Content-Type")
        req.setValue("1", forHTTPHeaderField: "X-Admin-App")
        req.httpBody = try? JSONSerialization.data(withJSONObject: ["key": key, "token": hex])
        guard let (_, res) = try? await URLSession.shared.data(for: req) else { return }
        if (res as? HTTPURLResponse)?.statusCode == 200 { sent = hex }
    }
}
