import Network
import SwiftUI
import UIKit
import WebKit

enum Shell {
    /// 앱이 여는 첫 화면 — 연결 화면이 기기 열쇠로 들어간 뒤 관리자 화면(/admin)으로 넘어간다 (서버 admin_m.py)
    static let startURL = URL(string: "https://woopang.com/admin/m/")!
    /// 관리자 화면 머리 막대 색 #14171A — 상태 표시줄 칸 · 불러오는 동안 바탕
    static let barUIColor = UIColor(red: 0x14 / 255.0, green: 0x17 / 255.0, blue: 0x1A / 255.0, alpha: 1)
    static let barColor = Color(uiColor: barUIColor)

    static func isOwn(_ url: URL) -> Bool {
        guard url.scheme == "https", let host = url.host?.lowercased() else { return false }
        return host == "woopang.com" || host == "www.woopang.com"
    }

    /// 연결 화면 주소. next = 들어간 뒤 갈 곳(/admin…) · out = 로그아웃한 뒤(저절로 다시 들어가지 않고 버튼을 보여 준다)
    static func connect(next: String? = nil, out: Bool = false) -> URL {
        var c = URLComponents(url: startURL, resolvingAgainstBaseURL: false)!
        var q: [URLQueryItem] = []
        if let next, next.hasPrefix("/admin") { q.append(URLQueryItem(name: "next", value: next)) }
        if out { q.append(URLQueryItem(name: "out", value: "1")) }
        c.queryItems = q.isEmpty ? nil : q
        return c.url ?? startURL
    }

    /// 앱이 대신 정하는 주소 (GET 만)
    ///  - 비밀번호 로그인 화면 → 연결 화면 (세션이 끝났거나 관리자 웹이 401 을 받았을 때). 「비밀번호로 들어가기」(pw=1)만 그대로
    ///  - 첫 화면(/) → 「로그아웃했어요」 (관리자 웹의 로그아웃은 / 로 보낸다)
    static func redirect(for url: URL) -> URL? {
        guard isOwn(url) else { return nil }
        let items = URLComponents(url: url, resolvingAgainstBaseURL: false)?.queryItems ?? []
        if url.path == "/admin/login" {
            if items.contains(where: { $0.name == "pw" && $0.value == "1" }) { return nil }
            return connect(next: items.first(where: { $0.name == "next" })?.value)
        }
        if url.path.isEmpty || url.path == "/" { return connect(out: true) }
        return nil
    }
}

/// 알림의 link(관리자 화면의 그 요청 — https://woopang.com/admin#edit/123 · #delete/45)를 연다 (1.1.0).
/// 관리자 화면이 떠 있으면 주소의 # 만 바꾼다 — 화면이 hashchange 로 새로 받고 그 요청을 연다(앱 화면을 다시 불러오지 않는다).
/// 그 밖이면 연결 화면을 거쳐서 — 세션이 끝났어도 기기 열쇠로 들어간 뒤 그 요청으로(next=/admin#edit/123).
/// 알림을 눌러 앱이 켜진 경우엔 화면이 아직 없다 → 화면이 생길 때(`attach`) 그 주소로 시작한다.
@MainActor
final class Router {
    static let shared = Router()
    private weak var webView: WKWebView?
    private var pending: String?

    func open(_ url: URL) {
        guard let next = Self.next(for: url) else { return }
        guard let wv = webView else { pending = next; return }
        if let cur = wv.url, Shell.isOwn(cur), cur.path == "/admin" || cur.path == "/admin/", let frag = url.fragment {
            wv.evaluateJavaScript("location.hash = '#\(frag)'", completionHandler: nil)      // frag 는 next(for:) 가 모양을 본 것
        } else {
            wv.load(URLRequest(url: Shell.connect(next: next)))
        }
    }

    /// 관리자 화면을 보고 있을 때 알림이 오면 — 화면이 바로 새로 받는다(앱으로 돌아올 때와 같은 길: visibilitychange → 요약 · 요청 목록).
    /// 예전엔 1분마다 새로 고칠 때까지 숫자 · 목록이 그대로였다 (12-05 「바로바로 확인할 수 있도록」)
    func refreshShown() {
        guard let wv = webView, let cur = wv.url, Shell.isOwn(cur), cur.path == "/admin" || cur.path == "/admin/" else { return }
        wv.evaluateJavaScript("document.dispatchEvent(new Event('visibilitychange'))", completionHandler: nil)
    }

    /// 화면이 생길 때 — 기다리던 요청이 있으면 그리로 가는 연결 화면 주소
    func attach(_ wv: WKWebView) -> URL? {
        webView = wv
        defer { pending = nil }
        return pending.map { Shell.connect(next: $0) }
    }

    /// 우팡 관리자 화면 주소만 · # 은 「칸」 또는 「칸/번호」 모양만 (예: edit/123) → "/admin#edit/123"
    private static func next(for url: URL) -> String? {
        guard Shell.isOwn(url), url.path == "/admin" || url.path == "/admin/" else { return nil }
        guard let frag = url.fragment, !frag.isEmpty else { return "/admin" }
        guard frag.range(of: "^[a-z]+(/[0-9]+)?$", options: .regularExpression) != nil else { return nil }
        return "/admin#" + frag
    }
}

/// 관리자 웹을 꽉 채워 보여 주는 WKWebView. 폰 기능은 `WoopangMNative`, 그 밖의 결정(주소 · 새 창 · 알림창 · 오프라인)은 여기서.
struct WebShell: UIViewRepresentable {
    let start: URL

    func makeCoordinator() -> Coordinator { Coordinator(start: start) }

    func makeUIView(context: Context) -> WKWebView {
        let cfg = WKWebViewConfiguration()
        cfg.websiteDataStore = .default()                           // 관리자 세션 쿠키(30일)가 앱을 껐다 켜도 남게
        cfg.allowsInlineMediaPlayback = true
        cfg.ignoresViewportScaleLimits = false                      // 11-19 N7 웹의 user-scalable=no 를 따른다 (기본값 — true 로 바꾸지 말 것)
        cfg.userContentController.addScriptMessageHandler(context.coordinator.native, contentWorld: .page, name: "woopangM")

        let wv = WKWebView(frame: .zero, configuration: cfg)
        wv.navigationDelegate = context.coordinator
        wv.uiDelegate = context.coordinator
        wv.allowsBackForwardNavigationGestures = true               // 밀어서 뒤로
        wv.scrollView.contentInsetAdjustmentBehavior = .never       // 아래(홈 막대) 비켜 앉기는 화면(CSS)이 한다
        // 11-19 N7 대표님 「앱 안 핀치 확대/축소로 화면이 커지거나 작아지지 않게」 — 두 손가락으로 벌려도 화면 그대로(늘었다 되돌아오는 것도 없이).
        // 지도는 웹(Leaflet)이 터치를 직접 받아 확대하므로 그대로 된다. 사진 크게(아래에서 올라오는 창)는 해당 없음 — 사진은 확대돼야 한다
        wv.scrollView.bouncesZoom = false
        wv.scrollView.delegate = context.coordinator
        wv.isOpaque = false
        wv.backgroundColor = Shell.barUIColor
        wv.scrollView.backgroundColor = Shell.barUIColor
        if #available(iOS 16.4, *) { wv.isInspectable = true }      // Mac 사파리 › 개발 메뉴로 들여다보기 (대표님 전용 앱)
        context.coordinator.webView = wv
        wv.load(URLRequest(url: Router.shared.attach(wv) ?? start))        // 알림을 눌러 켜졌으면 그 요청으로
        return wv
    }

    func updateUIView(_ uiView: WKWebView, context: Context) {}

    @MainActor
    final class Coordinator: NSObject, WKNavigationDelegate, WKUIDelegate, UIScrollViewDelegate {
        let start: URL
        let native = WoopangMNative()
        weak var webView: WKWebView?
        /// 안내 화면(닿지 못함)이 떠 있다 — 앱으로 돌아오거나 인터넷이 다시 되면 바로 다시 (1.1.0 · 12-05)
        private var failed = false
        /// 이어서 못 닿은 횟수 — 안내 화면이 저절로 다시 시도하는 간격(3 → 5 → 10 → 20 → 30초)
        private var tries = 0
        private let path = NWPathMonitor()

        init(start: URL) {
            self.start = start
            super.init()
            NotificationCenter.default.addObserver(self, selector: #selector(becameActive),
                                                   name: UIApplication.didBecomeActiveNotification, object: nil)
            // 12-05 대표님 「인터넷 연결 안 되거나 하면 … 포그라운드로 왔을 때 안 되던 것도 다시」 — 인터넷이 다시 되면 안내 화면을 걷고 다시 불러온다
            path.pathUpdateHandler = { [weak self] p in
                guard p.status == .satisfied else { return }
                Task { @MainActor in self?.retryIfFailed() }
            }
            path.start(queue: DispatchQueue(label: "woopangM.path"))
        }

        deinit { path.cancel() }

        /// 앱으로 돌아오면 — 안내 화면이 떠 있었으면 다시 불러온다(예전: 화면 주소가 비었을 때만이라, 서버 다시 켜는 동안 받은 502 화면에 머물렀다).
        /// 관리자 화면은 돌아오면 스스로 새로 고친다(visibilitychange · 못 받은 것까지). 알림 토큰을 아직 못 맡겼으면 다시
        @objc private func becameActive() {
            guard let wv = webView else { return }
            if failed || wv.url == nil || wv.url?.scheme == "about" { tries = 0; load(wv); return }
            if let u = wv.url, Shell.isOwn(u), u.path == "/admin" || u.path == "/admin/" { Push.shared.start() }   // 허용된 기기라야 관리자 화면이다
        }

        private func retryIfFailed() {
            guard failed, let wv = webView, UIApplication.shared.applicationState == .active else { return }
            load(wv)
        }

        private func load(_ wv: WKWebView) {
            failed = false
            wv.load(URLRequest(url: start))
        }

        // 11-19 N7 큰 화면은 확대할 것이 없다고 답한다 → 두 손가락 확대 · 두 번 톡 확대가 일어나지 않는다
        // (WKWebView 는 앱이 붙인 delegate 에도 같은 물음을 넘기고, 앱의 답을 쓴다)
        func viewForZooming(in scrollView: UIScrollView) -> UIView? { nil }

        // 그래도 확대가 시작되면 그 자리에서 끊는다
        func scrollViewWillBeginZooming(_ scrollView: UIScrollView, with view: UIView?) {
            scrollView.pinchGestureRecognizer?.isEnabled = false
        }

        // 우팡 주소는 앱 안에서(로그인·첫 화면은 연결 화면으로 바꿔서), 그 밖(카카오맵 등)은 바깥 앱으로
        func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction) async -> WKNavigationActionPolicy {
            guard let url = navigationAction.request.url else { return .cancel }
            if navigationAction.targetFrame?.isMainFrame == false { return .allow }      // 화면 안의 작은 틀
            if let s = url.scheme, ["about", "blob", "data"].contains(s) { return .allow }
            if Shell.isOwn(url) {
                if (navigationAction.request.httpMethod ?? "GET") == "GET", let to = Shell.redirect(for: url) {
                    DispatchQueue.main.async { webView.load(URLRequest(url: to)) }
                    return .cancel
                }
                return .allow
            }
            _ = await UIApplication.shared.open(url)
            return .cancel
        }

        // target=_blank (사진 크게 · 광고 관리 · DB 관리) — 우팡 주소는 같은 로그인으로 아래에서 올라오는 창에, 바깥은 바깥 앱으로
        func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                     for navigationAction: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
            guard let url = navigationAction.request.url else { return nil }
            guard Shell.isOwn(url), let top = topController() else {
                UIApplication.shared.open(url)
                return nil
            }
            let popup = WKWebView(frame: .zero, configuration: configuration)
            popup.navigationDelegate = self
            popup.uiDelegate = self
            popup.allowsBackForwardNavigationGestures = true
            popup.backgroundColor = Shell.barUIColor
            top.present(PopupController(web: popup), animated: true)
            return popup
        }

        func webViewDidClose(_ webView: WKWebView) {
            if webView !== self.webView { webView.window?.rootViewController?.presentedViewController?.dismiss(animated: true) }
        }

        // 관리자 웹의 alert · confirm · prompt — 받아 주지 않으면 WKWebView 는 아무것도 띄우지 않는다(confirm 은 늘 '아니오')
        func webView(_ webView: WKWebView, runJavaScriptAlertPanelWithMessage message: String,
                     initiatedByFrame frame: WKFrameInfo) async {
            await withCheckedContinuation { (k: CheckedContinuation<Void, Never>) in
                let a = UIAlertController(title: nil, message: message, preferredStyle: .alert)
                a.addAction(UIAlertAction(title: "확인", style: .default) { _ in k.resume() })
                if !present(a) { k.resume() }
            }
        }

        func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String,
                     initiatedByFrame frame: WKFrameInfo) async -> Bool {
            await withCheckedContinuation { (k: CheckedContinuation<Bool, Never>) in
                let a = UIAlertController(title: nil, message: message, preferredStyle: .alert)
                a.addAction(UIAlertAction(title: "취소", style: .cancel) { _ in k.resume(returning: false) })
                a.addAction(UIAlertAction(title: "확인", style: .default) { _ in k.resume(returning: true) })
                if !present(a) { k.resume(returning: false) }
            }
        }

        func webView(_ webView: WKWebView, runJavaScriptTextInputPanelWithPrompt prompt: String, defaultText: String?,
                     initiatedByFrame frame: WKFrameInfo) async -> String? {
            await withCheckedContinuation { (k: CheckedContinuation<String?, Never>) in
                let a = UIAlertController(title: nil, message: prompt, preferredStyle: .alert)
                a.addTextField { $0.text = defaultText }
                a.addAction(UIAlertAction(title: "취소", style: .cancel) { _ in k.resume(returning: nil) })
                a.addAction(UIAlertAction(title: "확인", style: .default) { [weak a] _ in
                    k.resume(returning: a?.textFields?.first?.text ?? "")
                })
                if !present(a) { k.resume(returning: nil) }
            }
        }

        private func topController() -> UIViewController? {
            var vc = webView?.window?.rootViewController
            while let p = vc?.presentedViewController { vc = p }
            return vc
        }

        private func present(_ vc: UIViewController) -> Bool {
            guard let top = topController() else { return false }
            top.present(vc, animated: true)
            return true
        }

        // 서버를 다시 켜는 동안 nginx 가 주는 502 · 503 · 504 — WKWebView 는 이것도 「불러오기 성공」으로 여겨 안내 화면이 안 뜨고
        // 글자 몇 줄짜리 nginx 화면에 멈췄다(12-05 21:20 실제). 큰 화면이 받은 우팡 응답이면 막고 안내 화면(저절로 다시 시도)으로
        func webView(_ webView: WKWebView, decidePolicyFor navigationResponse: WKNavigationResponse) async -> WKNavigationResponsePolicy {
            guard navigationResponse.isForMainFrame, let res = navigationResponse.response as? HTTPURLResponse,
                  (502...504).contains(res.statusCode), let url = res.url, Shell.isOwn(url) else { return .allow }
            let code = res.statusCode
            DispatchQueue.main.async { [weak self] in self?.showOffline(webView, reason: "서버 응답 \(code) — 서버를 다시 켜는 중일 수 있어요") }
            return .cancel      // 막으면 didFail(WebKitErrorDomain 102)이 오는데 showOffline(error:) 가 그건 건너뛴다 — 위에서 바로 띄운다
        }

        // 관리자 화면이 뜨면 — 알림 허락 · 기기 토큰 맡기기(Push — 맡길 때까지 화면이 뜰 때마다). 허용된 기기라야 관리자 화면까지 온다
        func webView(_ webView: WKWebView, didFinish navigation: WKNavigation!) {
            guard webView === self.webView, let url = webView.url, Shell.isOwn(url) else { return }
            failed = false
            tries = 0
            if url.path == "/admin" || url.path == "/admin/" { Push.shared.start() }
        }

        // 인터넷이 안 되면 — 안내 화면 + 다시 시도
        func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!, withError error: Error) {
            showOffline(webView, error)
        }

        func webView(_ webView: WKWebView, didFail navigation: WKNavigation!, withError error: Error) {
            showOffline(webView, error)
        }

        private func showOffline(_ webView: WKWebView, _ error: Error) {
            let e = error as NSError
            if e.code == NSURLErrorCancelled || e.domain == "WebKitErrorDomain" && e.code == 102 { return }   // 앱이 바꾼 주소 · 바깥으로 넘긴 것
            showOffline(webView, reason: e.localizedDescription)
        }

        // 안내 화면 — 큰 화면이면 저절로 다시 시도(간격은 늘려 가며) · 앱으로 돌아오거나 인터넷이 다시 되면 바로(failed)
        private func showOffline(_ webView: WKWebView, reason: String) {
            let main = webView === self.webView
            let retry = main ? start : (webView.url ?? start)
            if main { failed = true }
            let wait = main ? [3, 5, 10, 20, 30][min(tries, 4)] : 0
            if main { tries += 1 }
            webView.loadHTMLString(ShellPages.offlineHTML(retry: retry.absoluteString, reason: reason, autoRetry: wait), baseURL: nil)
        }

        // 웹 화면 프로세스가 죽으면(메모리 부족) 다시 띄운다
        func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
            if webView === self.webView { webView.load(URLRequest(url: start)) } else { webView.reload() }
        }
    }
}

/// 새 창(target=_blank)을 아래에서 올라오는 창으로 — 같은 로그인(쿠키)을 쓴다. 아래로 밀거나 「닫기」로 닫는다.
final class PopupController: UIViewController {
    private let web: WKWebView

    init(web: WKWebView) {
        self.web = web
        super.init(nibName: nil, bundle: nil)
    }

    required init?(coder: NSCoder) { nil }

    override func viewDidLoad() {
        super.viewDidLoad()
        view.backgroundColor = Shell.barUIColor
        let close = UIButton(type: .system)
        close.setTitle("닫기", for: .normal)
        close.titleLabel?.font = .systemFont(ofSize: 17, weight: .semibold)
        close.tintColor = .white
        close.addAction(UIAction { [weak self] _ in self?.dismiss(animated: true) }, for: .touchUpInside)
        close.translatesAutoresizingMaskIntoConstraints = false
        web.translatesAutoresizingMaskIntoConstraints = false
        view.addSubview(web)
        view.addSubview(close)
        NSLayoutConstraint.activate([
            close.topAnchor.constraint(equalTo: view.safeAreaLayoutGuide.topAnchor, constant: 6),
            close.trailingAnchor.constraint(equalTo: view.safeAreaLayoutGuide.trailingAnchor, constant: -16),
            close.heightAnchor.constraint(equalToConstant: 36),
            web.topAnchor.constraint(equalTo: close.bottomAnchor, constant: 6),
            web.leadingAnchor.constraint(equalTo: view.leadingAnchor),
            web.trailingAnchor.constraint(equalTo: view.trailingAnchor),
            web.bottomAnchor.constraint(equalTo: view.bottomAnchor),
        ])
    }
}

/// 웹이 부르는 폰 기능 — 우팡 주소의 큰 화면에서만.
///   기기 열쇠: 연결 화면(https://woopang.com/admin/m…)에서만 — postMessage({m: 'deviceKey'}) → Promise {key, name}
///   아이콘 빨간 숫자: 관리자 화면(/admin)이 처리 안 한 것 합계를 받을 때마다 — postMessage({m: 'badge', n: 3}) → Promise true (1.2.0 · 12-11)
/// 폰 기능을 더하려면 여기에 같은 모양으로 넣는다(앱 다시 빌드).
@MainActor
final class WoopangMNative: NSObject, WKScriptMessageHandlerWithReply {
    func userContentController(_ userContentController: WKUserContentController,
                               didReceive message: WKScriptMessage) async -> (Any?, String?) {
        guard let body = message.body as? [String: Any], let method = body["m"] as? String else { return (nil, "잘못된 호출") }
        let origin = message.frameInfo.securityOrigin
        let path = message.frameInfo.request.url?.path ?? ""
        guard message.frameInfo.isMainFrame, origin.protocol == "https",
              origin.host == "woopang.com" || origin.host == "www.woopang.com" else {
            return (nil, "이 화면에서는 쓸 수 없어요")
        }
        switch method {
        case "deviceKey":
            guard path.hasPrefix("/admin/m") else { return (nil, "이 화면에서는 쓸 수 없어요") }
            guard let key = DeviceKey.current() else { return (nil, "기기 열쇠를 만들지 못했어요 (Keychain)") }
            return (["key": key, "name": DeviceKey.label()], nil)
        case "badge":
            guard path == "/admin" || path == "/admin/" else { return (nil, "이 화면에서는 쓸 수 없어요") }
            guard let n = (body["n"] as? NSNumber)?.intValue else { return (nil, "잘못된 호출") }
            Push.shared.setBadge(n)
            return (true, nil)
        default:
            return (nil, "모르는 기능: \(method)")
        }
    }
}
