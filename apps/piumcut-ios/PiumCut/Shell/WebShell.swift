import SwiftUI
import UIKit
import WebKit

/// 앱이 여는 주소를 가려내는 곳 — 안드로이드 앱(PiumcutLinks.java)과 같은 규칙.
/// 피움컷 주소(https://piumcut.com)가 아닌 것은 웹 화면에 불러오지 않는다(바깥 링크는 사파리로).
enum Shell {
    static let host = "piumcut.com"
    static let hosts: Set<String> = ["piumcut.com", "www.piumcut.com"]
    static let startURL = URL(string: "https://\(host)/")!
    /// 로그인을 마치고 앱으로 돌아오는 주소의 scheme — Info.plist 의 CFBundleURLSchemes 와 같아야 한다
    static let scheme = "com.que.piumcut"
    static let version = Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "0"
    static let build = Bundle.main.object(forInfoDictionaryKey: "CFBundleVersion") as? String ?? "0"

    static func isOwn(_ url: URL) -> Bool {
        guard url.scheme?.lowercased() == "https", let h = url.host?.lowercased() else { return false }
        return hosts.contains(h)
    }

    /// com.que.piumcut://auth?t=<1회용 코드> → 코드 (모양이 틀리면 nil — 서버가 만드는 코드는 43자)
    static func authCode(_ url: URL) -> String? {
        guard url.scheme?.lowercased() == scheme, url.host?.lowercased() == "auth",
              let t = URLComponents(url: url, resolvingAgainstBaseURL: false)?
                .queryItems?.first(where: { $0.name == "t" })?.value,
              (30...100).contains(t.count),
              t.allSatisfy({ $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-" || $0 == "_") }) else { return nil }
        return t
    }

    /// 로그인 창을 연 호출이 없을 때(창에 있는 동안 앱이 꺼졌다 켜짐) — 웹(appBridge.js)이 이 주소를 보고 마저 로그인한다
    static func appLoginURL(_ code: String) -> URL {
        URL(string: "https://\(host)/#app-login=\(code)")!
    }

    static func isStore(_ url: URL) -> Bool {
        let h = url.host?.lowercased() ?? ""
        return h == "apps.apple.com" || h == "itunes.apple.com"
    }

    /// 웹 주소가 아닌 것(메일 mailto: · 전화 tel: · 앱스토어 itms-apps: 등)
    static func isAppLink(_ url: URL) -> Bool {
        let s = url.scheme?.lowercased() ?? ""
        return !["http", "https", "about", "blob", "data"].contains(s)
    }
}

/// 웹의 밝은/어두운 화면 — 웹은 아이폰 설정을 따르지 않고 기본이 밝은 화면이다(사이드 메뉴에서 따로 바꾼다).
/// 웹이 바꾸면 appBridge.js 가 PiumcutNative.theme({dark}) 로 알려 준다 → 상태 표시줄 글자색 · 바탕색. (바꾸는 곳은 메인 스레드뿐)
final class Look: ObservableObject {
    static let shared = Look()
    @Published var dark = false

    static let lightUIColor = UIColor(red: 0xE7 / 255.0, green: 0xE6 / 255.0, blue: 0xE2 / 255.0, alpha: 1)   // #E7E6E2
    static let darkUIColor = UIColor(red: 0x1C / 255.0, green: 0x1C / 255.0, blue: 0x1A / 255.0, alpha: 1)    // #1C1C1A
    var uiColor: UIColor { dark ? Self.darkUIColor : Self.lightUIColor }
    var background: Color { Color(uiColor: uiColor) }
}

/// 웹 화면 하나를 앱 곳곳(알림을 눌러 들어옴 · 로그인 복귀)에서 같은 길로 움직인다.
/// 화면이 아직 없으면(앱이 꺼져 있다 알림으로 켜짐) 주소를 들고 있다가 화면이 생길 때 첫 화면 대신 연다.
@MainActor
final class Router {
    static let shared = Router()
    private weak var webView: WKWebView?
    private var pending: URL?

    func open(_ url: URL) {
        guard Shell.isOwn(url) else { return }
        if let wv = webView { wv.load(URLRequest(url: url)) } else { pending = url }
    }

    /// 화면이 생길 때 — 기다리던 주소가 있으면 돌려준다
    func attach(_ wv: WKWebView) -> URL? {
        webView = wv
        defer { pending = nil }
        return pending
    }
}

/// 피움컷 웹을 꽉 채워 보여 주는 WKWebView. 폰 기능은 `PiumcutNative`, 그 밖의 결정(주소 · 새 창 · 알림창 · 받기 · 오프라인)은 여기서.
struct WebShell: UIViewRepresentable {
    let start: URL

    func makeCoordinator() -> Coordinator { Coordinator(start: start) }

    func makeUIView(context: Context) -> WKWebView {
        let cfg = WKWebViewConfiguration()
        cfg.websiteDataStore = .default()                           // 로그인(localStorage) 이 앱을 껐다 켜도 남게
        cfg.allowsInlineMediaPlayback = true
        // 기본값 "Mobile/15E148" 은 그대로 두고 뒤에 앱 표시만 붙인다 — 서버가 앱인지 알 수 있게(안드로이드는 "PiumcutApp")
        cfg.applicationNameForUserAgent = "Mobile/15E148 PiumcutApp/\(Shell.version)"
        let ucc = cfg.userContentController
        ucc.addUserScript(WKUserScript(source: ShellPages.bridgeJS, injectionTime: .atDocumentStart, forMainFrameOnly: true))
        ucc.addScriptMessageHandler(context.coordinator.native, contentWorld: .page, name: "piumcut")

        let wv = WKWebView(frame: .zero, configuration: cfg)
        wv.navigationDelegate = context.coordinator
        wv.uiDelegate = context.coordinator
        wv.allowsBackForwardNavigationGestures = true               // 화면 왼쪽 끝에서 밀면 앞 화면(#주문 → #첫 화면)
        wv.scrollView.contentInsetAdjustmentBehavior = .never       // 비켜 앉기는 화면(CSS env(safe-area-inset-*))이 한다
        wv.scrollView.bounces = false                               // 화면 전체가 고무줄처럼 끌려 내려가지 않게
        wv.isOpaque = false
        wv.backgroundColor = Look.lightUIColor
        wv.scrollView.backgroundColor = Look.lightUIColor
        #if DEBUG
        wv.isInspectable = true                                     // 개발 빌드만 — Mac 사파리 › 개발 메뉴로 들여다보기
        #endif
        context.coordinator.attach(wv)
        wv.load(URLRequest(url: Router.shared.attach(wv) ?? start))
        return wv
    }

    func updateUIView(_ uiView: WKWebView, context: Context) {}

    @MainActor
    final class Coordinator: NSObject, WKNavigationDelegate, WKUIDelegate {
        let start: URL
        let native = PiumcutNative()
        private weak var webView: WKWebView?

        init(start: URL) {
            self.start = start
            super.init()
            NotificationCenter.default.addObserver(self, selector: #selector(becameActive),
                                                   name: UIApplication.didBecomeActiveNotification, object: nil)
        }

        func attach(_ wv: WKWebView) {
            webView = wv
            native.webView = wv
        }

        /// 앱으로 돌아오면 아이콘의 알림 숫자를 지우고, 안내 화면(인터넷 안 됨)이 떠 있으면 다시 불러온다
        @objc private func becameActive() {
            Push.shared.clearBadge()
            guard let wv = webView else { return }
            if wv.url == nil || wv.url?.scheme == "about" { wv.load(URLRequest(url: start)) }
        }

        // 피움컷 주소는 앱 안에서. 바깥 주소(유튜브 · 약관 밖 링크 등)는 사파리로.
        func webView(_ webView: WKWebView, decidePolicyFor navigationAction: WKNavigationAction) async -> WKNavigationActionPolicy {
            guard let url = navigationAction.request.url else { return .cancel }
            let scheme = url.scheme?.lowercased() ?? ""
            if ["about", "blob", "data"].contains(scheme) { return .allow }
            // 로그인 복귀 주소가 화면 안에서 열림 → 웹이 마저 로그인하도록 #app-login=<코드> 로(맨 앞 화면에서)
            if let code = Shell.authCode(url) {
                if webView !== self.webView { close(webView) }
                Task { @MainActor in Router.shared.open(Shell.appLoginURL(code)) }
                return .cancel
            }
            // 메일 · 전화 · 앱스토어 → 그 앱으로
            if Shell.isAppLink(url) || Shell.isStore(url) {
                _ = await UIApplication.shared.open(url)
                return .cancel
            }
            if navigationAction.targetFrame?.isMainFrame == false { return .allow }     // 화면 안의 작은 틀(로그인 단추 등)
            if Shell.isOwn(url) { return .allow }
            _ = await UIApplication.shared.open(url)
            return .cancel
        }

        // 「받기」 링크(Content-Disposition: attachment · 웹 화면이 보여 줄 수 없는 파일)는 웹뷰가 스스로 받지 못한다 → 사파리로
        // (사파리가 「다운로드」 에 받는다). 웹의 받기 단추는 PiumcutNative.download 로 먼저 사파리에 넘긴다 — 이건 그 밖의 링크용.
        func webView(_ webView: WKWebView, decidePolicyFor navigationResponse: WKNavigationResponse) async -> WKNavigationResponsePolicy {
            let attachment = ((navigationResponse.response as? HTTPURLResponse)?
                .value(forHTTPHeaderField: "Content-Disposition") ?? "").lowercased().hasPrefix("attachment")
            if navigationResponse.isForMainFrame, attachment || !navigationResponse.canShowMIMEType,
               let url = navigationResponse.response.url, Shell.isOwn(url) {
                _ = await UIApplication.shared.open(url)
                return .cancel
            }
            return .allow
        }

        // target=_blank · window.open — 피움컷 주소(약관 · 개인정보처리방침)는 아래에서 올라오는 창에, 바깥 주소는 사파리로
        func webView(_ webView: WKWebView, createWebViewWith configuration: WKWebViewConfiguration,
                     for navigationAction: WKNavigationAction, windowFeatures: WKWindowFeatures) -> WKWebView? {
            guard let url = navigationAction.request.url else { return nil }
            if !Shell.isOwn(url) {
                if url.scheme?.lowercased() != "about" { UIApplication.shared.open(url) }
                return nil
            }
            guard let top = topController() else { return nil }
            let popup = WKWebView(frame: .zero, configuration: configuration)
            popup.navigationDelegate = self
            popup.uiDelegate = self
            popup.allowsBackForwardNavigationGestures = true
            popup.isOpaque = false
            popup.backgroundColor = Look.shared.uiColor
            popup.scrollView.backgroundColor = Look.shared.uiColor
            top.present(PopupController(web: popup), animated: true)
            return popup
        }

        // 새 창의 window.close()
        func webViewDidClose(_ webView: WKWebView) {
            if webView !== self.webView { close(webView) }
        }

        private func close(_ popup: WKWebView) {
            var vc = self.webView?.window?.rootViewController
            while let p = vc?.presentedViewController {
                if let pop = p as? PopupController, pop.web === popup { pop.dismiss(animated: true); return }
                vc = p
            }
        }

        // 웹의 alert · confirm · prompt (주문 취소 · 로그아웃 · 탈퇴 확인 등) — 받아 주지 않으면
        // WKWebView 는 아무것도 띄우지 않는다(confirm 은 늘 '아니오'). Objective-C 이름표: 이름이 어긋나면 빌드 때 드러난다.
        @objc(webView:runJavaScriptAlertPanelWithMessage:initiatedByFrame:completionHandler:)
        func webView(_ webView: WKWebView, runJavaScriptAlertPanelWithMessage message: String,
                     initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping () -> Void) {
            let answer = Answer<Void>((), { _ in completionHandler() })
            let a = UIAlertController(title: nil, message: message, preferredStyle: .alert)
            a.addAction(UIAlertAction(title: "확인", style: .default) { _ in answer(()) })
            if !present(a) { answer(()) }
        }

        @objc(webView:runJavaScriptConfirmPanelWithMessage:initiatedByFrame:completionHandler:)
        func webView(_ webView: WKWebView, runJavaScriptConfirmPanelWithMessage message: String,
                     initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (Bool) -> Void) {
            let answer = Answer<Bool>(false, completionHandler)
            let a = UIAlertController(title: nil, message: message, preferredStyle: .alert)
            a.addAction(UIAlertAction(title: "취소", style: .cancel) { _ in answer(false) })
            a.addAction(UIAlertAction(title: "확인", style: .default) { _ in answer(true) })
            if !present(a) { answer(false) }
        }

        @objc(webView:runJavaScriptTextInputPanelWithPrompt:defaultText:initiatedByFrame:completionHandler:)
        func webView(_ webView: WKWebView, runJavaScriptTextInputPanelWithPrompt prompt: String, defaultText: String?,
                     initiatedByFrame frame: WKFrameInfo, completionHandler: @escaping (String?) -> Void) {
            let answer = Answer<String?>(nil, completionHandler)
            let a = UIAlertController(title: nil, message: prompt, preferredStyle: .alert)
            a.addTextField { $0.text = defaultText }
            a.addAction(UIAlertAction(title: "취소", style: .cancel) { _ in answer(nil) })
            a.addAction(UIAlertAction(title: "확인", style: .default) { [weak a] _ in answer(a?.textFields?.first?.text ?? "") })
            if !present(a) { answer(nil) }
        }

        private func topController() -> UIViewController? {
            var vc = webView?.window?.rootViewController
            while let p = vc?.presentedViewController { vc = p }
            return vc
        }

        private func present(_ vc: UIViewController) -> Bool {
            guard let top = topController(), !top.isBeingDismissed else { return false }
            top.present(vc, animated: true)
            return true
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
            let failed = e.userInfo[NSURLErrorFailingURLErrorKey] as? URL
            let retry = failed.flatMap { Shell.isOwn($0) ? $0 : nil } ?? start
            webView.loadHTMLString(ShellPages.offlineHTML(retry: retry.absoluteString), baseURL: nil)
        }

        // 웹 화면 프로세스가 죽으면(메모리 부족 — 큰 영상을 고른 뒤 등) 보던 피움컷 화면을 다시 띄운다
        func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
            if webView === self.webView {
                let here = webView.url.flatMap { Shell.isOwn($0) ? $0 : nil } ?? start
                webView.load(URLRequest(url: here))
            } else {
                webView.reload()
            }
        }
    }
}

/// alert · confirm · prompt 의 답을 꼭 한 번만 보낸다 — 답 없이 버려지면(알림창이 그냥 사라짐) WebKit 이 앱을 끈다
private final class Answer<T> {
    private var reply: ((T) -> Void)?
    private let fallback: T

    init(_ fallback: T, _ reply: @escaping (T) -> Void) {
        self.fallback = fallback
        self.reply = reply
    }

    func callAsFunction(_ value: T) {
        reply?(value)
        reply = nil
    }

    deinit { reply?(fallback) }
}

/// 새 창(target=_blank — 약관 · 개인정보처리방침)을 아래에서 올라오는 창으로. 아래로 밀거나 「닫기」로 닫는다.
final class PopupController: UIViewController {
    let web: WKWebView

    init(web: WKWebView) {
        self.web = web
        super.init(nibName: nil, bundle: nil)
    }

    required init?(coder: NSCoder) { nil }

    override func viewDidLoad() {
        super.viewDidLoad()
        view.backgroundColor = web.backgroundColor
        let close = UIButton(type: .system)
        close.setTitle("닫기", for: .normal)
        close.titleLabel?.font = .systemFont(ofSize: 17, weight: .semibold)
        close.tintColor = UIColor(red: 0x8E / 255.0, green: 0x6C / 255.0, blue: 0xF0 / 255.0, alpha: 1)    // 꽃잎 보라 #8E6CF0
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
