import Foundation

/// 웹 화면에 넣는 짧은 JS 와, 인터넷이 안 될 때 보여 줄 안내 화면.
enum ShellPages {
    /// 웹(appBridge.js)이 안드로이드(Capacitor)와 같은 이름으로 폰 기능을 부르게 하는 다리 —
    /// `window.Capacitor.Plugins.PiumcutNative` (PiumcutNative.swift). 아이폰 앱은 Capacitor 가 아니라 필요한 모양만 흉내 낸다.
    /// 뒤로가기 단추는 아이폰에 없다 → App.addListener('backButton') 는 아무것도 안 한다(화면 왼쪽 끝 밀기로 앞 화면).
    /// 피움컷 주소(https://piumcut.com)에서만 만든다 — 바깥 화면에는 없다(앱 쪽도 한 번 더 막는다).
    static var bridgeJS: String {
        """
        (function () {
          if (window.Capacitor) return;
          var h = location.hostname;
          if (location.protocol !== 'https:' || (h !== 'piumcut.com' && h !== 'www.piumcut.com')) return;
          var mh = window.webkit && window.webkit.messageHandlers && window.webkit.messageHandlers.piumcut;
          if (!mh) return;
          var native = {};
          ['pushRegister', 'pushStatus', 'auth', 'openExternal', 'download', 'openSettings', 'theme', 'info'].forEach(function (m) {
            native[m] = function (a) { return mh.postMessage({ m: m, a: a || {} }); };
          });
          var app = {
            addListener: function () { return Promise.resolve({ remove: function () { return Promise.resolve(); } }); },
            exitApp: function () { return Promise.resolve(); }
          };
          window.Capacitor = Object.freeze({
            isNativePlatform: function () { return true; },
            getPlatform: function () { return 'ios'; },
            Plugins: Object.freeze({ PiumcutNative: Object.freeze(native), App: Object.freeze(app) }),
            piumcut: Object.freeze({ version: '\(Shell.version)', build: '\(Shell.build)' })
          });
        })();
        """
    }

    static func offlineHTML(retry: String) -> String {
        func esc(_ s: String) -> String {
            s.replacingOccurrences(of: "&", with: "&amp;").replacingOccurrences(of: "<", with: "&lt;")
                .replacingOccurrences(of: ">", with: "&gt;").replacingOccurrences(of: "\"", with: "&quot;")
        }
        return """
        <!doctype html><html lang="ko"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1,viewport-fit=cover">
        <style>
        html,body{height:100%}
        body{margin:0;display:flex;align-items:center;justify-content:center;background:#E7E6E2;color:#252420;
          font:16px/1.6 -apple-system,"Apple SD Gothic Neo",sans-serif;text-align:center;padding:24px;box-sizing:border-box;
          word-break:keep-all;overflow-x:hidden}
        h1{font-size:20px;margin:14px 0 8px}p{margin:0;color:#5D5A52}
        a{display:inline-block;margin-top:20px;padding:12px 28px;border-radius:99px;background:#252420;color:#fff;
          text-decoration:none;font-weight:700}
        </style></head><body><div>
        <svg width="56" height="56" viewBox="0 0 40 40" aria-hidden="true">
          <g transform="translate(20 20)" fill-opacity=".92">
            <ellipse cx="0" cy="-8.5" rx="6.2" ry="9" fill="#8E6CF0"/>
            <ellipse cx="0" cy="-8.5" rx="6.2" ry="9" fill="#EE4D7A" transform="rotate(72)"/>
            <ellipse cx="0" cy="-8.5" rx="6.2" ry="9" fill="#FF7B54" transform="rotate(144)"/>
            <ellipse cx="0" cy="-8.5" rx="6.2" ry="9" fill="#FFB627" transform="rotate(216)"/>
            <ellipse cx="0" cy="-8.5" rx="6.2" ry="9" fill="#3A9EEA" transform="rotate(288)"/>
            <circle r="4.6" fill="#252420" fill-opacity="1"/>
          </g>
        </svg>
        <h1>인터넷에 연결되지 않았어요</h1>
        <p>연결을 확인한 뒤 다시 시도해 주세요.</p>
        <a href="\(esc(retry))">다시 시도</a>
        </div></body></html>
        """
    }
}
