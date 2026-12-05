#import <UIKit/UIKit.h>
#import <AuthenticationServices/AuthenticationServices.h>

// 앱 안 브라우저 — 웹 로그인 · 계정 관리(비밀번호 변경·계정 삭제) (R0926Web.Open, 11-02)
// ASWebAuthenticationSession: 페이지가 <scheme>://… 로 가면 시트가 닫히며 그 주소를 Unity 로 보낸다 (R0926Web.OnWebReturn).
// 사용자가 닫으면 빈 글. ephemeral(사파리와 쿠키를 나누지 않음)이면 「…로 로그인하려고 합니다」 확인 창도 뜨지 않는다.

extern UIViewController* UnityGetGLViewController();   // UnitySendMessage 는 Unity 머리 파일(Prefix.pch)에 있다 — NativeCamera.mm 처럼 그냥 부른다

@interface WoopangWebAnchor : NSObject <ASWebAuthenticationPresentationContextProviding>
@end

@implementation WoopangWebAnchor
- (ASPresentationAnchor)presentationAnchorForWebAuthenticationSession:(ASWebAuthenticationSession*)session
{
    return UnityGetGLViewController().view.window;
}
@end

// 끝날 때까지 쥐고 있어야 한다 — 놓으면 시트가 안 뜨거나 바로 닫힌다
static ASWebAuthenticationSession* s_session;
static WoopangWebAnchor* s_anchor;

extern "C" bool _WoopangWebOpen(const char* url, const char* scheme, bool ephemeral)
{
    if (url == NULL || scheme == NULL) return false;
    NSURL* u = [NSURL URLWithString:[NSString stringWithUTF8String:url]];
    NSString* sc = [NSString stringWithUTF8String:scheme];
    if (u == nil || sc.length == 0) return false;
    dispatch_async(dispatch_get_main_queue(), ^{
        if (s_session != nil) [s_session cancel];
        ASWebAuthenticationSession* session = [[ASWebAuthenticationSession alloc] initWithURL:u callbackURLScheme:sc
            completionHandler:^(NSURL* callbackURL, NSError* error) {
                NSString* back = callbackURL != nil ? callbackURL.absoluteString : @"";
                dispatch_async(dispatch_get_main_queue(), ^{
                    s_session = nil;
                    UnitySendMessage("R0926Web", "OnWebReturn", back.UTF8String);
                });
            }];
        if (s_anchor == nil) s_anchor = [WoopangWebAnchor new];
        session.presentationContextProvider = s_anchor;
        session.prefersEphemeralWebBrowserSession = ephemeral;
        s_session = session;
        if (![session start])
        {
            s_session = nil;
            UnitySendMessage("R0926Web", "OnWebFailed", u.absoluteString.UTF8String);
        }
    });
    return true;
}

// ───────────────────────────────────────────────────────────────
// 사장님 웹(가게 관리 woopang.com/shop…) — 아래 도구줄(뒤로 · 공유 · 새로 고침) 없는 앱 안 화면 (R0926Web.OpenPage)
// 12-05 대표님 「현재 iOS의 경우 '저장' 버튼이 이렇게 있고 그 아래 발생하는 버튼은 없어도 되는데 … (좌측하단 뒤로가기, 우측하단 공유 및 새로고침버튼)」
// ASWebAuthenticationSession 은 도구줄을 끌 수 없어 WKWebView 를 직접 띄운다. 위에 얇은 줄 하나 — 왼쪽 X(닫기) · 가운데 페이지 이름.
// 앞 페이지로는 왼쪽 끝에서 밀기. 결제 · 로그인은 예전 시트(_WoopangWebOpen) 그대로.
// woopang:// 로 가면 닫고 그 주소를, X 로 닫으면 빈 글을 R0926Web.OnWebReturn 으로 (시트와 같다). woopang.com 밖 주소 · tel: 같은 것은 바깥 앱으로.
#import <WebKit/WebKit.h>

static UIColor* WoopangDyn(UInt32 light, UInt32 dark)
{
    UIColor* (^rgb)(UInt32) = ^UIColor*(UInt32 v) {
        return [UIColor colorWithRed:((v >> 16) & 0xFF) / 255.0 green:((v >> 8) & 0xFF) / 255.0 blue:(v & 0xFF) / 255.0 alpha:1.0];
    };
    if (@available(iOS 13.0, *))
        return [UIColor colorWithDynamicProvider:^UIColor*(UITraitCollection* t) {
            return t.userInterfaceStyle == UIUserInterfaceStyleDark ? rgb(dark) : rgb(light);
        }];
    return rgb(light);
}

static BOOL WoopangOurHost(NSURL* u)
{
    NSString* h = u.host.lowercaseString;
    return h != nil && ([h isEqualToString:@"woopang.com"] || [h hasSuffix:@".woopang.com"]);
}

@interface WoopangPageController : UIViewController <WKNavigationDelegate, WKUIDelegate>
@property (nonatomic, strong) WKWebView* web;
@property (nonatomic, strong) NSURL* start;
@property (nonatomic, copy) NSString* scheme;
@property (nonatomic, strong) UILabel* titleLabel;
@property (nonatomic, strong) UIProgressView* bar;
@property (nonatomic) BOOL sent;
@end

@implementation WoopangPageController

- (void)viewDidLoad
{
    [super viewDidLoad];
    UIColor* bg = WoopangDyn(0xF6F4FB, 0x141022);     // 사장님 웹 바탕 (shop.html --bg)
    UIColor* ink = WoopangDyn(0x231A4A, 0xF1EEFA);
    UIColor* line = WoopangDyn(0xE4E0F0, 0x2F2847);
    self.view.backgroundColor = bg;

    UIView* top = [UIView new];
    top.translatesAutoresizingMaskIntoConstraints = NO;
    top.backgroundColor = bg;
    [self.view addSubview:top];

    UIButton* close = [UIButton buttonWithType:UIButtonTypeSystem];
    close.translatesAutoresizingMaskIntoConstraints = NO;
    close.tintColor = ink;
    if (@available(iOS 13.0, *))
        [close setImage:[UIImage systemImageNamed:@"xmark" withConfiguration:[UIImageSymbolConfiguration configurationWithPointSize:18 weight:UIImageSymbolWeightSemibold]] forState:UIControlStateNormal];
    else
        [close setTitle:@"닫기" forState:UIControlStateNormal];
    close.accessibilityLabel = @"닫기";
    [close addTarget:self action:@selector(onClose) forControlEvents:UIControlEventTouchUpInside];
    [top addSubview:close];

    self.titleLabel = [UILabel new];
    self.titleLabel.translatesAutoresizingMaskIntoConstraints = NO;
    self.titleLabel.textColor = ink;
    self.titleLabel.font = [UIFont systemFontOfSize:16 weight:UIFontWeightSemibold];
    self.titleLabel.textAlignment = NSTextAlignmentCenter;
    [top addSubview:self.titleLabel];

    UIView* rule = [UIView new];
    rule.translatesAutoresizingMaskIntoConstraints = NO;
    rule.backgroundColor = line;
    [top addSubview:rule];

    WKWebViewConfiguration* cfg = [WKWebViewConfiguration new];
    cfg.websiteDataStore = [WKWebsiteDataStore defaultDataStore];
    cfg.allowsInlineMediaPlayback = YES;
    self.web = [[WKWebView alloc] initWithFrame:CGRectZero configuration:cfg];
    self.web.translatesAutoresizingMaskIntoConstraints = NO;
    self.web.navigationDelegate = self;
    self.web.UIDelegate = self;
    self.web.allowsBackForwardNavigationGestures = YES;
    self.web.opaque = NO;
    self.web.backgroundColor = bg;
    self.web.scrollView.backgroundColor = bg;
    [self.view addSubview:self.web];

    self.bar = [[UIProgressView alloc] initWithProgressViewStyle:UIProgressViewStyleBar];
    self.bar.translatesAutoresizingMaskIntoConstraints = NO;
    self.bar.progressTintColor = [UIColor colorWithRed:0xE9 / 255.0 green:0x1E / 255.0 blue:0x63 / 255.0 alpha:1.0];   // --pink
    self.bar.trackTintColor = UIColor.clearColor;
    [self.view addSubview:self.bar];

    UILayoutGuide* safe = self.view.safeAreaLayoutGuide;
    [NSLayoutConstraint activateConstraints:@[
        [top.topAnchor constraintEqualToAnchor:safe.topAnchor],
        [top.leadingAnchor constraintEqualToAnchor:self.view.leadingAnchor],
        [top.trailingAnchor constraintEqualToAnchor:self.view.trailingAnchor],
        [top.heightAnchor constraintEqualToConstant:48],
        [close.leadingAnchor constraintEqualToAnchor:safe.leadingAnchor constant:6],
        [close.centerYAnchor constraintEqualToAnchor:top.centerYAnchor],
        [close.widthAnchor constraintEqualToConstant:44],
        [close.heightAnchor constraintEqualToConstant:44],
        [self.titleLabel.centerXAnchor constraintEqualToAnchor:top.centerXAnchor],
        [self.titleLabel.centerYAnchor constraintEqualToAnchor:top.centerYAnchor],
        [self.titleLabel.leadingAnchor constraintGreaterThanOrEqualToAnchor:close.trailingAnchor constant:6],
        [rule.leadingAnchor constraintEqualToAnchor:top.leadingAnchor],
        [rule.trailingAnchor constraintEqualToAnchor:top.trailingAnchor],
        [rule.bottomAnchor constraintEqualToAnchor:top.bottomAnchor],
        [rule.heightAnchor constraintEqualToConstant:1.0 / UIScreen.mainScreen.scale],
        [self.web.topAnchor constraintEqualToAnchor:top.bottomAnchor],
        [self.web.leadingAnchor constraintEqualToAnchor:self.view.leadingAnchor],
        [self.web.trailingAnchor constraintEqualToAnchor:self.view.trailingAnchor],
        [self.web.bottomAnchor constraintEqualToAnchor:self.view.bottomAnchor],
        [self.bar.topAnchor constraintEqualToAnchor:top.bottomAnchor],
        [self.bar.leadingAnchor constraintEqualToAnchor:self.view.leadingAnchor],
        [self.bar.trailingAnchor constraintEqualToAnchor:self.view.trailingAnchor],
    ]];
    // 줄 너비를 넘는 긴 이름은 가운데를 줄인다 (X 와 대칭이 되게 오른쪽도 같은 여백)
    [self.titleLabel.trailingAnchor constraintLessThanOrEqualToAnchor:top.trailingAnchor constant:-56].active = YES;

    [self.web addObserver:self forKeyPath:@"title" options:NSKeyValueObservingOptionNew context:nil];
    [self.web addObserver:self forKeyPath:@"estimatedProgress" options:NSKeyValueObservingOptionNew context:nil];
    [self.web loadRequest:[NSURLRequest requestWithURL:self.start]];
}

- (void)dealloc
{
    // 관찰은 viewDidLoad 에서만 건다 — 화면이 한 번도 안 떴으면 web 이 nil 이라 풀 것도 없다.
    // (Unity Xcode 프로젝트는 Objective-C 예외가 꺼져 있어 @try 를 못 쓴다 — 12-05 Mac 빌드 오류 WoopangWeb.mm:180)
    if (self.web != nil)
    {
        [self.web removeObserver:self forKeyPath:@"title"];
        [self.web removeObserver:self forKeyPath:@"estimatedProgress"];
        self.web.navigationDelegate = nil;
        self.web.UIDelegate = nil;
    }
}

- (void)observeValueForKeyPath:(NSString*)keyPath ofObject:(id)object change:(NSDictionary*)change context:(void*)context
{
    if ([keyPath isEqualToString:@"title"]) self.titleLabel.text = self.web.title;
    else if ([keyPath isEqualToString:@"estimatedProgress"])
    {
        float p = (float)self.web.estimatedProgress;
        [self.bar setProgress:p animated:p > self.bar.progress];
        self.bar.hidden = p >= 1.0f;
    }
}

- (UIInterfaceOrientationMask)supportedInterfaceOrientations { return UIInterfaceOrientationMaskPortrait; }   // 앱과 같이 세로만

- (void)finish:(NSString*)back
{
    if (self.sent) return;
    self.sent = YES;
    NSString* b = back ?: @"";
    [self.presentingViewController dismissViewControllerAnimated:YES completion:^{
        UnitySendMessage("R0926Web", "OnWebReturn", b.UTF8String);
    }];
}

- (void)onClose { [self finish:@""]; }

- (void)webView:(WKWebView*)webView decidePolicyForNavigationAction:(WKNavigationAction*)action decisionHandler:(void (^)(WKNavigationActionPolicy))decisionHandler
{
    NSURL* u = action.request.URL;
    NSString* sc = u.scheme.lowercaseString;
    if (sc != nil && [sc isEqualToString:self.scheme.lowercaseString])
    {
        decisionHandler(WKNavigationActionPolicyCancel);
        [self finish:u.absoluteString];
        return;
    }
    if ([sc isEqualToString:@"about"] || [sc isEqualToString:@"blob"] || [sc isEqualToString:@"data"]) { decisionHandler(WKNavigationActionPolicyAllow); return; }
    BOOL web = [sc isEqualToString:@"http"] || [sc isEqualToString:@"https"];
    BOOL main = action.targetFrame == nil || action.targetFrame.isMainFrame;
    if (web && (WoopangOurHost(u) || !main)) { decisionHandler(WKNavigationActionPolicyAllow); return; }
    decisionHandler(WKNavigationActionPolicyCancel);   // 바깥 주소 · tel: · mailto: → 바깥 앱
    if (u != nil) [[UIApplication sharedApplication] openURL:u options:@{} completionHandler:nil];
}

// target=_blank · window.open — 같은 화면에서 연다 (QR 인쇄 PDF 등 · 왼쪽 끝에서 밀면 돌아온다)
- (WKWebView*)webView:(WKWebView*)webView createWebViewWithConfiguration:(WKWebViewConfiguration*)configuration forNavigationAction:(WKNavigationAction*)action windowFeatures:(WKWindowFeatures*)windowFeatures
{
    if (action.request.URL != nil) [webView loadRequest:action.request];
    return nil;
}

- (void)webViewWebContentProcessDidTerminate:(WKWebView*)webView { [webView reload]; }

// alert · confirm · prompt — WKWebView 는 직접 띄워 줘야 한다 (안 하면 confirm 이 늘 '아니오')
- (void)webView:(WKWebView*)webView runJavaScriptAlertPanelWithMessage:(NSString*)message initiatedByFrame:(WKFrameInfo*)frame completionHandler:(void (^)(void))done
{
    UIAlertController* a = [UIAlertController alertControllerWithTitle:nil message:message preferredStyle:UIAlertControllerStyleAlert];
    [a addAction:[UIAlertAction actionWithTitle:@"확인" style:UIAlertActionStyleDefault handler:^(UIAlertAction* x) { done(); }]];
    [self presentViewController:a animated:YES completion:nil];
}

- (void)webView:(WKWebView*)webView runJavaScriptConfirmPanelWithMessage:(NSString*)message initiatedByFrame:(WKFrameInfo*)frame completionHandler:(void (^)(BOOL))done
{
    UIAlertController* a = [UIAlertController alertControllerWithTitle:nil message:message preferredStyle:UIAlertControllerStyleAlert];
    [a addAction:[UIAlertAction actionWithTitle:@"취소" style:UIAlertActionStyleCancel handler:^(UIAlertAction* x) { done(NO); }]];
    [a addAction:[UIAlertAction actionWithTitle:@"확인" style:UIAlertActionStyleDefault handler:^(UIAlertAction* x) { done(YES); }]];
    [self presentViewController:a animated:YES completion:nil];
}

- (void)webView:(WKWebView*)webView runJavaScriptTextInputPanelWithPrompt:(NSString*)prompt defaultText:(NSString*)text initiatedByFrame:(WKFrameInfo*)frame completionHandler:(void (^)(NSString*))done
{
    UIAlertController* a = [UIAlertController alertControllerWithTitle:nil message:prompt preferredStyle:UIAlertControllerStyleAlert];
    [a addTextFieldWithConfigurationHandler:^(UITextField* f) { f.text = text; }];
    __weak UIAlertController* wa = a;
    [a addAction:[UIAlertAction actionWithTitle:@"취소" style:UIAlertActionStyleCancel handler:^(UIAlertAction* x) { done(nil); }]];
    [a addAction:[UIAlertAction actionWithTitle:@"확인" style:UIAlertActionStyleDefault handler:^(UIAlertAction* x) { done(wa.textFields.firstObject.text); }]];
    [self presentViewController:a animated:YES completion:nil];
}

@end

extern "C" bool _WoopangPageOpen(const char* url, const char* scheme)
{
    if (url == NULL || scheme == NULL) return false;
    NSURL* u = [NSURL URLWithString:[NSString stringWithUTF8String:url]];
    NSString* sc = [NSString stringWithUTF8String:scheme];
    if (u == nil || sc.length == 0) return false;
    dispatch_async(dispatch_get_main_queue(), ^{
        UIViewController* host = UnityGetGLViewController();
        while (host.presentedViewController != nil) host = host.presentedViewController;
        if ([host isKindOfClass:[WoopangPageController class]])   // 이미 열려 있다 — 그 화면에서 새 주소로
        {
            [((WoopangPageController*)host).web loadRequest:[NSURLRequest requestWithURL:u]];
            return;
        }
        WoopangPageController* vc = [WoopangPageController new];
        vc.start = u;
        vc.scheme = sc;
        vc.modalPresentationStyle = UIModalPresentationFullScreen;   // 끌어내려 닫히지 않게 — 고치던 것이 날아가지 않는다 (닫기는 X)
        [host presentViewController:vc animated:YES completion:nil];
    });
    return true;
}
