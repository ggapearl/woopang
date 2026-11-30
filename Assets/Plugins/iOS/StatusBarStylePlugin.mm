#import <UIKit/UIKit.h>

extern UIViewController* UnityGetGLViewController();   // UnitySendMessage 는 Unity 머리 파일(Prefix.pch)에 있다 — WoopangWeb.mm 처럼 그냥 부른다

// R0926Notch — 다이내믹 아일랜드 양옆에 하늘 장(날씨 · 기온)이 떠 있는 동안 상태 막대 줄을 누르면 하늘 판을 편다 (11-30).
// 그 줄 안은 아이폰이 손가락을 앱에 넘기지 않는다 — 대신 상태 막대를 누를 때 아이폰이 '맨 위로'를 묻는 스크롤 판(공식 scrollsToTop)을 하나 깔아 그 물음을 받는다.
// 판은 화면 맨 위 1pt 줄(어차피 상태 막대 안)이라 앱의 손가락을 가로채지 않고, 늘 '맨 위가 아님'(1pt 내려 둠)으로 두고 NO 를 돌려줘 누를 때마다 다시 묻게 한다
@interface WoopangStatusTap : NSObject <UIScrollViewDelegate>
@end

@implementation WoopangStatusTap
- (BOOL)scrollViewShouldScrollToTop:(UIScrollView*)scrollView
{
    UnitySendMessage("Notch0926", "OnStatusBarTap", "");
    return NO;
}
@end

static WoopangStatusTap* s_statusTap;
static UIScrollView* s_statusTapView;

extern "C" {
    void _SetStatusBarStyle(bool lightContent) {
        dispatch_async(dispatch_get_main_queue(), ^{
            #pragma clang diagnostic push
            #pragma clang diagnostic ignored "-Wdeprecated-declarations"
            UIStatusBarStyle style = lightContent ? UIStatusBarStyleLightContent : UIStatusBarStyleDefault;
            [[UIApplication sharedApplication] setStatusBarStyle:style animated:YES];
            #pragma clang diagnostic pop
        });
    }

    // R0926Notch — 노치 옆에 날씨 · 안내가 떠 있는 동안 시계 · 배터리를 숨긴다 (노치 양옆 같은 자리에 그려져 겹친다)
    void _SetStatusBarHidden(bool hidden) {
        dispatch_async(dispatch_get_main_queue(), ^{
            #pragma clang diagnostic push
            #pragma clang diagnostic ignored "-Wdeprecated-declarations"
            [[UIApplication sharedApplication] setStatusBarHidden:hidden withAnimation:UIStatusBarAnimationFade];
            #pragma clang diagnostic pop
        });
    }

    // R0926Notch.StatusTap — 아일랜드 양옆에 하늘 장이 뜨면 켜고 사라지면 끈다 (위 WoopangStatusTap)
    void _WoopangStatusTap(bool on) {
        dispatch_async(dispatch_get_main_queue(), ^{
            if (!on) {
                [s_statusTapView removeFromSuperview];
                s_statusTapView = nil;
                return;
            }
            UIView* root = UnityGetGLViewController().view;
            if (root == nil || s_statusTapView.superview == root) return;
            if (s_statusTap == nil) s_statusTap = [WoopangStatusTap new];
            CGFloat w = root.bounds.size.width;
            UIScrollView* v = [[UIScrollView alloc] initWithFrame:CGRectMake(0, 0, w, 1)];
            v.autoresizingMask = UIViewAutoresizingFlexibleWidth;
            v.backgroundColor = UIColor.clearColor;
            v.showsVerticalScrollIndicator = NO;
            v.showsHorizontalScrollIndicator = NO;
            v.contentInsetAdjustmentBehavior = UIScrollViewContentInsetAdjustmentNever;   // 안전영역만큼 맨 위가 밀리지 않게 — 늘 1pt 내려 둔 채
            v.contentSize = CGSizeMake(w, 3);
            v.contentOffset = CGPointMake(0, 1);
            v.scrollsToTop = YES;
            v.delegate = s_statusTap;
            [root addSubview:v];
            s_statusTapView = v;
        });
    }
}
