import Foundation

/// 인터넷이 안 될 때 · 서버를 다시 켜는 동안 보여 줄 안내 화면 (관리자 화면과 같은 어두운 색).
/// autoRetry 초 뒤 저절로 다시 시도하고, 그사이 인터넷이 다시 되거나 앱으로 돌아오면 바로 (12-05 — 예전엔 「다시 시도」를 눌러야 했다)
enum ShellPages {
    static func offlineHTML(retry: String, reason: String, autoRetry: Int = 0) -> String {
        let esc: (String) -> String = {
            $0.replacingOccurrences(of: "&", with: "&amp;").replacingOccurrences(of: "<", with: "&lt;")
                .replacingOccurrences(of: "\"", with: "&quot;")
        }
        return """
        <!doctype html><html lang="ko"><head><meta charset="utf-8">
        <meta name="viewport" content="width=device-width,initial-scale=1,maximum-scale=1,user-scalable=no,viewport-fit=cover">
        <style>
        body{margin:0;min-height:100vh;display:grid;place-items:center;background:#14171A;color:#F3F5F6;
          font:16px/1.6 -apple-system,"Apple SD Gothic Neo",sans-serif;text-align:center;padding:24px;box-sizing:border-box;word-break:keep-all}
        h1{font-size:20px;margin:0 0 8px}p{margin:0 0 6px;color:#8C959D}small{color:#6E777F;font-size:12px}
        a{display:inline-block;margin-top:18px;padding:12px 28px;border-radius:99px;background:#E95383;color:#fff;
          text-decoration:none;font-weight:700;-webkit-touch-callout:none;-webkit-user-select:none}
        </style></head><body><div>
        <h1>우팡 관리자에 닿지 못했어요</h1>
        <p>인터넷 연결을 확인한 뒤 다시 시도해 주세요.</p>
        <small>\(esc(reason))</small><br>
        <a id="go" href="\(esc(retry))">다시 시도</a>
        <p id="auto" style="margin-top:14px;font-size:13px"></p>
        </div>
        <script>
        (function () {
          var wait = \(max(0, autoRetry)), go = document.getElementById('go'), auto = document.getElementById('auto'), left = wait, t = 0;
          function again() { clearInterval(t); location.replace(go.getAttribute('href')); }
          if (wait > 0) {
            auto.textContent = left + '초 뒤에 저절로 다시 시도합니다';
            t = setInterval(function () { left -= 1; if (left <= 0) { again(); return; } auto.textContent = left + '초 뒤에 저절로 다시 시도합니다'; }, 1000);
          }
          window.addEventListener('online', again);
        })();
        </script>
        </body></html>
        """
    }
}
