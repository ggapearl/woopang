#import <UIKit/UIKit.h>
#import <ReplayKit/ReplayKit.h>
#import <Photos/Photos.h>
#import <AVFoundation/AVFoundation.h>

// 화면 녹화 — 프로필 「화면녹화」 (12-10 대표님 「3,2,1 카운트 후 녹화 … 자동으로 갤러리, 사진첩에 저장 … 아이폰의 경우 기본설정이 오디오가 녹화가 안되는데
// 가능하면 화면녹화와 같이 오디오도 같이 녹화」). R0926ScreenRecord.cs 가 부른다.
//  · ReplayKit — 이 앱 화면만 녹화 (알림 · 다른 앱은 안 담긴다). 처음 한 번 「화면을 녹화하도록 허용」 창이 뜬다.
//  · 소리: 앱 소리 + 마이크. 무음 스위치를 켜 둬도 앱 소리가 담기게 녹화하는 동안만 오디오 세션을 PlayAndRecord(스피커)로 바꾸고 끝나면 되돌린다.
//  · 끝나면 mp4 를 사진첩에 저장(추가 권한만) · 임시 파일은 지운다.
// 결과는 UnitySendMessage("ScreenRecord0926", …) — OnRecStarted · OnRecFailed(이유) · OnRecSaved · OnRecSaveFailed(이유)

static NSString* gPrevCategory = nil;
static NSString* gPrevMode = nil;
static AVAudioSessionCategoryOptions gPrevOptions = 0;
static BOOL gSwitched = NO;

static void Send(const char* method, NSString* arg)
{
    NSString* a = arg != nil ? arg : @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        UnitySendMessage("ScreenRecord0926", method, [a UTF8String]);
    });
}

static void AudioForRecording(BOOL on)
{
    AVAudioSession* s = [AVAudioSession sharedInstance];
    NSError* e = nil;
    if (on)
    {
        if (gSwitched) return;
        gPrevCategory = s.category;
        gPrevMode = s.mode;
        gPrevOptions = s.categoryOptions;
        [s setCategory:AVAudioSessionCategoryPlayAndRecord mode:AVAudioSessionModeDefault
               options:(AVAudioSessionCategoryOptionDefaultToSpeaker | AVAudioSessionCategoryOptionMixWithOthers | AVAudioSessionCategoryOptionAllowBluetoothA2DP)
                 error:&e];
        [s setActive:YES error:nil];
        gSwitched = (e == nil);
        return;
    }
    if (!gSwitched) return;
    gSwitched = NO;
    if (gPrevCategory != nil) [s setCategory:gPrevCategory mode:(gPrevMode != nil ? gPrevMode : AVAudioSessionModeDefault) options:gPrevOptions error:nil];
    [s setActive:YES error:nil];
}

extern "C" bool _WoopangRecAvailable()
{
    return [RPScreenRecorder sharedRecorder].isAvailable;
}

extern "C" bool _WoopangRecRecording()
{
    return [RPScreenRecorder sharedRecorder].isRecording;
}

extern "C" void _WoopangRecStart(bool mic)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        RPScreenRecorder* r = [RPScreenRecorder sharedRecorder];
        if (!r.isAvailable) { Send("OnRecFailed", @"unavailable"); return; }
        if (r.isRecording) { Send("OnRecStarted", @""); return; }
        AudioForRecording(YES);
        r.microphoneEnabled = mic;
        r.cameraEnabled = NO;
        [r startRecordingWithHandler:^(NSError* error) {
            if (error != nil)
            {
                dispatch_async(dispatch_get_main_queue(), ^{ AudioForRecording(NO); });
                Send("OnRecFailed", error.code == RPRecordingErrorUserDeclined ? @"declined" : error.localizedDescription);
                return;
            }
            Send("OnRecStarted", r.isMicrophoneEnabled ? @"mic" : @"");
        }];
    });
}

static void SaveToPhotos(NSURL* url)
{
    void (^save)(void) = ^{
        [[PHPhotoLibrary sharedPhotoLibrary] performChanges:^{
            [PHAssetChangeRequest creationRequestForAssetFromVideoAtFileURL:url];
        } completionHandler:^(BOOL ok, NSError* error) {
            [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
            if (ok) Send("OnRecSaved", @"");
            else Send("OnRecSaveFailed", error != nil ? error.localizedDescription : @"save");
        }];
    };
    PHAuthorizationStatus st = [PHPhotoLibrary authorizationStatusForAccessLevel:PHAccessLevelAddOnly];
    if (st == PHAuthorizationStatusAuthorized || st == PHAuthorizationStatusLimited) { save(); return; }
    if (st == PHAuthorizationStatusNotDetermined)
    {
        [PHPhotoLibrary requestAuthorizationForAccessLevel:PHAccessLevelAddOnly handler:^(PHAuthorizationStatus s) {
            if (s == PHAuthorizationStatusAuthorized || s == PHAuthorizationStatusLimited) save();
            else { [[NSFileManager defaultManager] removeItemAtURL:url error:nil]; Send("OnRecSaveFailed", @"photos"); }
        }];
        return;
    }
    [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
    Send("OnRecSaveFailed", @"photos");
}

extern "C" void _WoopangRecStop()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        RPScreenRecorder* r = [RPScreenRecorder sharedRecorder];
        if (!r.isRecording) { AudioForRecording(NO); Send("OnRecSaveFailed", @"not_recording"); return; }
        NSDateFormatter* f = [[NSDateFormatter alloc] init];
        f.dateFormat = @"yyyyMMdd_HHmmss";
        NSString* name = [NSString stringWithFormat:@"woopang_%@.mp4", [f stringFromDate:[NSDate date]]];
        NSURL* url = [NSURL fileURLWithPath:[NSTemporaryDirectory() stringByAppendingPathComponent:name]];
        [[NSFileManager defaultManager] removeItemAtURL:url error:nil];
        [r stopRecordingWithOutputURL:url completionHandler:^(NSError* error) {
            dispatch_async(dispatch_get_main_queue(), ^{ AudioForRecording(NO); });
            if (error != nil) { Send("OnRecSaveFailed", error.localizedDescription); return; }
            SaveToPhotos(url);
        }];
    });
}
