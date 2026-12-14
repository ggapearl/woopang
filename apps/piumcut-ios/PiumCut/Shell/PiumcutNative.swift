import UIKit
import WebKit

/// 피움컷 화면(웹 src/services/appBridge.js)이 부르는 폰 기능. **피움컷 주소(https://piumcut.com)의 맨 위 화면**에서 부를 때만 준다.
/// 웹 쪽 이름은 `window.Capacitor.Plugins.PiumcutNative` (ShellPages.bridgeJS) — 안드로이드 PiumcutNativePlugin.java 와 같은 이름 · 같은 답:
///
///   pushRegister()        → {granted, token?, platform: 'ios', error?}   알림 허락(처음 한 번만 묻는다) · APNs 기기 토큰
///   pushStatus()          → {granted, asked}                             묻지 않고 지금 상태만
///   auth({url})           → {ok: true, code} | {ok: false, canceled: true}  로그인 — 시스템 브라우저 창(Auth.swift)으로 열고,
///                                                                         com.que.piumcut://auth?t=<code> 로 돌아오면 코드를 돌려준다
///   openExternal({url})   → {ok}                                         사파리 · 메일로
///   download({url, name}) → {ok, via: 'safari'}                          결과물 받기 — 웹뷰는 파일을 스스로 받지 못해 사파리로 넘긴다
///   openSettings()        → {ok}                                         아이폰 설정 › 피움컷 › 알림 (알림을 껐을 때 안내용)
///   theme({dark})         → {}                                           웹의 밝은/어두운 화면에 상태 표시줄을 맞춘다
///   info()                → {version, build, platform: 'ios'}
///
/// 폰 기능을 더하려면 여기와 안드로이드 플러그인에 같은 모양으로 넣는다(앱 다시 빌드).
@MainActor
final class PiumcutNative: NSObject, WKScriptMessageHandlerWithReply {
    weak var webView: WKWebView?

    func userContentController(_ userContentController: WKUserContentController,
                               didReceive message: WKScriptMessage) async -> (Any?, String?) {
        guard let body = message.body as? [String: Any], let method = body["m"] as? String else { return (nil, "잘못된 호출") }
        let args = body["a"] as? [String: Any] ?? [:]
        let origin = message.frameInfo.securityOrigin
        guard message.frameInfo.isMainFrame, origin.protocol == "https", Shell.hosts.contains(origin.host),
              let here = message.frameInfo.request.url, Shell.isOwn(here) else {
            return (nil, "이 화면에서는 쓸 수 없어요")
        }
        switch method {
        case "pushRegister":
            return (await Push.shared.register(), nil)

        case "pushStatus":
            return (await Push.shared.status(), nil)

        case "auth":
            guard let s = args["url"] as? String, let url = URL(string: s), Shell.isOwn(url) else {
                return (nil, "로그인 주소가 잘못됐어요")
            }
            switch await Auth.shared.start(url, window: webView?.window) {
            case .done(let back):
                guard let code = Shell.authCode(back) else { return (nil, "로그인을 마치지 못했어요") }
                return (["ok": true, "code": code], nil)
            case .canceled:
                return (["ok": false, "canceled": true], nil)
            case .failed(let why):
                return (nil, why)
            }

        case "openExternal":
            guard let s = args["url"] as? String, let url = URL(string: s),
                  let scheme = url.scheme?.lowercased(), ["https", "http", "mailto", "tel"].contains(scheme) else {
                return (nil, "열 수 없는 주소예요")
            }
            let ok = await UIApplication.shared.open(url)
            return (["ok": ok], nil)

        case "download":
            // 받기 링크는 서버가 잠깐만 쓰게 만든 피움컷 주소(/preview/api/…) — 사파리가 열면 「다운로드」 에 받는다
            guard let s = args["url"] as? String, let url = URL(string: s), Shell.isOwn(url) else {
                return (nil, "받을 수 없는 주소예요")
            }
            let ok = await UIApplication.shared.open(url)
            return (["ok": ok, "via": "safari"], nil)

        case "openSettings":
            guard let url = URL(string: UIApplication.openNotificationSettingsURLString) else { return (nil, "설정을 열 수 없어요") }
            let ok = await UIApplication.shared.open(url)
            return (["ok": ok], nil)

        case "theme":
            let dark = args["dark"] as? Bool ?? false
            Look.shared.dark = dark
            webView?.backgroundColor = Look.shared.uiColor
            webView?.scrollView.backgroundColor = Look.shared.uiColor
            return ([String: Any](), nil)

        case "info":
            return (["version": Shell.version, "build": Shell.build, "platform": "ios"], nil)

        default:
            return (nil, "모르는 기능: \(method)")
        }
    }
}
