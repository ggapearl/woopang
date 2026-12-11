#import <UIKit/UIKit.h>
#import <ReplayKit/ReplayKit.h>
#import <Photos/Photos.h>
#import <AVFoundation/AVFoundation.h>
#import <CoreMedia/CoreMedia.h>

#if !__has_feature(objc_arc)
#error "WoopangRecord.mm 는 ARC 로 컴파일해야 한다 (전역에 담아 두는 녹화 객체가 풀리지 않게)"
#endif

// 화면 녹화 — 프로필 「화면녹화」 (12-10 대표님 「3,2,1 카운트 후 녹화 … 자동으로 갤러리, 사진첩에 저장 … 아이폰의 경우 기본설정이 오디오가 녹화가 안되는데
// 가능하면 화면녹화와 같이 오디오도 같이 녹화」). R0926ScreenRecord.cs 가 부른다.
//  · 화면 + 앱 소리: ReplayKit startCapture — 이 앱 화면만 (알림 · 다른 앱은 안 담긴다). 처음 한 번 「화면을 녹화하도록 허용」 창이 뜬다.
//  · 말소리: 마이크를 우리가 직접 받는다(AVCaptureSession). ReplayKit 마이크는 쓰지 않는다 — 12-11 대표님 「화면 소리는 나는데 내가 말하는 목소리는 안 들어가」:
//      ① Unity 앱에서 ReplayKit 마이크는 허락 창이 뜬 그 한 번만 담기고 다음부터는 빠지는 문제가 알려져 있고
//      ② ReplayKit 은 말소리를 따로 된 두 번째 소리 줄에 넣어, 카톡 · 인스타 같은 곳에 공유하면 그 줄이 버려진다.
//    그래서 화면 · 앱 소리 · 말소리를 우리가 파일에 쓰고, 끝나면 두 소리를 한 줄로 섞어 저장한다(영상은 다시 압축하지 않고 그대로 옮긴다).
//  · 무음 스위치를 켜 둬도 앱 소리가 담기게 녹화하는 동안만 오디오 세션을 PlayAndRecord(스피커)로 바꾸고 끝나면 되돌린다.
//    녹화 중에 Unity 가 세션을 되돌리면(허락 창이 닫힐 때 등) 다시 PlayAndRecord 로 맞추고 마이크를 다시 켠다.
//  · 마이크 권한이 없으면 처음 한 번 묻고, 거절했으면 말소리 없이 녹화한다(OnRecStarted("nomic")).
//  · 끝나면 mp4 를 사진첩에 저장(추가 권한만) · 임시 파일은 지운다.
// 결과는 UnitySendMessage("ScreenRecord0926", …) — OnRecStarted(mic|nomic) · OnRecFailed(이유) · OnRecSaved · OnRecSaveFailed(이유)

static const AVAudioSessionCategoryOptions kRecOptions =
    AVAudioSessionCategoryOptionDefaultToSpeaker | AVAudioSessionCategoryOptionMixWithOthers | AVAudioSessionCategoryOptionAllowBluetoothA2DP;

static NSString* gPrevCategory = nil;
static NSString* gPrevMode = nil;
static AVAudioSessionCategoryOptions gPrevOptions = 0;
static BOOL gSwitched = NO;                 // 메인에서만
static int gReasserts = 0;                  // 메인에서만 — 누가 계속 되돌리면 몇 번만 다시 맞추고 그만 (서로 주고받으며 끝없이 바꾸지 않게)

static AVCaptureSession* gMicSession = nil; // 메인에서만

// 아래는 gQ 에서만 만진다
static AVAssetWriter* gWriter = nil;
static AVAssetWriterInput* gVideoIn = nil;
static AVAssetWriterInput* gAppIn = nil;
static AVAssetWriterInput* gMicIn = nil;
static NSURL* gRawURL = nil;
static NSString* gName = nil;
static BOOL gAccept = NO;                   // 받는 중 (끝내기를 누르면 NO)
static BOOL gWantMic = NO;
static BOOL gWriteFailed = NO;
static CMTime gStartPTS;
static CMTime gFirstVideo;
static AudioStreamBasicDescription gAppFmt, gMicFmt;
static BOOL gHaveApp = NO, gHaveMic = NO;

static void Send(const char* method, NSString* arg)
{
    NSString* a = arg != nil ? arg : @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        UnitySendMessage("ScreenRecord0926", method, [a UTF8String]);
    });
}

static dispatch_queue_t Q()
{
    static dispatch_queue_t q;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ q = dispatch_queue_create("woopang.rec.write", DISPATCH_QUEUE_SERIAL); });
    return q;
}

// startRunning · stopRunning 은 오래 걸려 메인을 막으면 안 된다
static dispatch_queue_t SessQ()
{
    static dispatch_queue_t q;
    static dispatch_once_t once;
    dispatch_once(&once, ^{ q = dispatch_queue_create("woopang.rec.mic", DISPATCH_QUEUE_SERIAL); });
    return q;
}

// ============================================================
// 오디오 세션
// ============================================================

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
        [s setCategory:AVAudioSessionCategoryPlayAndRecord mode:AVAudioSessionModeDefault options:kRecOptions error:&e];
        [s setActive:YES error:nil];
        gSwitched = (e == nil);
        return;
    }
    if (!gSwitched) return;
    gSwitched = NO;
    if (gPrevCategory != nil) [s setCategory:gPrevCategory mode:(gPrevMode != nil ? gPrevMode : AVAudioSessionModeDefault) options:gPrevOptions error:nil];
    [s setActive:YES error:nil];
}

// 녹화 중에 누가(Unity) 세션을 바꿨거나 마이크가 멈췄으면 되돌린다 — 메인에서
static void Reassert()
{
    if (!gSwitched) return;
    AVAudioSession* s = [AVAudioSession sharedInstance];
    if (![s.category isEqualToString:AVAudioSessionCategoryPlayAndRecord] && gReasserts < 6)
    {
        gReasserts++;
        [s setCategory:AVAudioSessionCategoryPlayAndRecord mode:AVAudioSessionModeDefault options:kRecOptions error:nil];
        [s setActive:YES error:nil];
    }
    AVCaptureSession* m = gMicSession;
    if (m != nil && !m.isRunning) dispatch_async(SessQ(), ^{ [m startRunning]; });
}

static void WatchSession()
{
    static dispatch_once_t once;
    dispatch_once(&once, ^{
        NSNotificationCenter* nc = [NSNotificationCenter defaultCenter];
        NSOperationQueue* main = [NSOperationQueue mainQueue];
        [nc addObserverForName:AVAudioSessionRouteChangeNotification object:nil queue:main usingBlock:^(NSNotification* n) {
            NSUInteger why = [n.userInfo[AVAudioSessionRouteChangeReasonKey] unsignedIntegerValue];
            if (why == AVAudioSessionRouteChangeReasonCategoryChange) Reassert();
        }];
        [nc addObserverForName:AVAudioSessionInterruptionNotification object:nil queue:main usingBlock:^(NSNotification* n) {
            NSUInteger type = [n.userInfo[AVAudioSessionInterruptionTypeKey] unsignedIntegerValue];
            if (type == AVAudioSessionInterruptionTypeEnded) Reassert();
        }];
        [nc addObserverForName:UIApplicationDidBecomeActiveNotification object:nil queue:main usingBlock:^(NSNotification* n) {
            Reassert();
        }];
    });
}

// ============================================================
// 쓰기 (gQ)
// ============================================================

static void NoteFormat(CMSampleBufferRef sb, AudioStreamBasicDescription* f, BOOL* have)
{
    if (*have) return;
    CMAudioFormatDescriptionRef d = (CMAudioFormatDescriptionRef)CMSampleBufferGetFormatDescription(sb);
    const AudioStreamBasicDescription* a = d != NULL ? CMAudioFormatDescriptionGetStreamBasicDescription(d) : NULL;
    if (a == NULL || a->mSampleRate <= 0) return;
    *f = *a;
    *have = YES;
}

// 들어오는 소리와 같은 표본율 · 채널로 (바꾸는 일 없이). AAC 가 못 받는 표본율이면 44100
static NSDictionary* AacFor(BOOL have, const AudioStreamBasicDescription* f, int defCh)
{
    static const double rates[] = { 48000, 44100, 32000, 24000, 22050, 16000 };
    double r = 44100;
    if (have) for (double x : rates) if (fabs(f->mSampleRate - x) < 1) { r = x; break; }
    int ch = have ? (int)MIN(2u, MAX(1u, f->mChannelsPerFrame)) : defCh;
    AudioChannelLayout lay;
    memset(&lay, 0, sizeof(lay));
    lay.mChannelLayoutTag = ch == 1 ? kAudioChannelLayoutTag_Mono : kAudioChannelLayoutTag_Stereo;
    NSMutableDictionary* s = [@{ AVFormatIDKey: @(kAudioFormatMPEG4AAC),
                                 AVSampleRateKey: @(r),
                                 AVNumberOfChannelsKey: @(ch),
                                 AVChannelLayoutKey: [NSData dataWithBytes:&lay length:sizeof(lay)] } mutableCopy];
    if (r >= 32000) s[AVEncoderBitRatePerChannelKey] = @64000;
    return s;
}

static void Discard()
{
    if (gWriter != nil && gWriter.status == AVAssetWriterStatusWriting) [gWriter cancelWriting];
    if (gRawURL != nil) [[NSFileManager defaultManager] removeItemAtURL:gRawURL error:nil];
    gWriter = nil; gVideoIn = nil; gAppIn = nil; gMicIn = nil; gRawURL = nil;
}

static void ResetWrite(BOOL wantMic)
{
    Discard();
    gAccept = YES;
    gWantMic = wantMic;
    gWriteFailed = NO;
    gHaveApp = NO;
    gHaveMic = NO;
    gStartPTS = kCMTimeInvalid;
    gFirstVideo = kCMTimeInvalid;
    NSDateFormatter* f = [[NSDateFormatter alloc] init];
    f.dateFormat = @"yyyyMMdd_HHmmss";
    gName = [NSString stringWithFormat:@"woopang_%@.mp4", [f stringFromDate:[NSDate date]]];
}

static BOOL MakeWriter(int w, int h)
{
    NSString* dir = [NSTemporaryDirectory() stringByAppendingPathComponent:@"woopang_rec"];
    [[NSFileManager defaultManager] createDirectoryAtPath:dir withIntermediateDirectories:YES attributes:nil error:nil];
    gRawURL = [NSURL fileURLWithPath:[dir stringByAppendingPathComponent:gName]];
    [[NSFileManager defaultManager] removeItemAtURL:gRawURL error:nil];
    NSError* e = nil;
    AVAssetWriter* wr = [AVAssetWriter assetWriterWithURL:gRawURL fileType:AVFileTypeMPEG4 error:&e];
    if (wr == nil) return NO;

    w &= ~1;
    h &= ~1;
    long bitrate = MAX(4000000L, MIN((long)w * h * 3L, 16000000L));
    NSDictionary* vs = @{ AVVideoCodecKey: AVVideoCodecTypeH264, AVVideoWidthKey: @(w), AVVideoHeightKey: @(h),
                          AVVideoCompressionPropertiesKey: @{ AVVideoAverageBitRateKey: @(bitrate),
                                                              AVVideoMaxKeyFrameIntervalKey: @60,
                                                              AVVideoExpectedSourceFrameRateKey: @60,
                                                              AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel } };
    if (![wr canApplyOutputSettings:vs forMediaType:AVMediaTypeVideo])
        vs = @{ AVVideoCodecKey: AVVideoCodecTypeHEVC, AVVideoWidthKey: @(w), AVVideoHeightKey: @(h) };
    AVAssetWriterInput* vi = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:vs];
    vi.expectsMediaDataInRealTime = YES;
    if (![wr canAddInput:vi]) return NO;
    [wr addInput:vi];

    AVAssetWriterInput* ai = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio outputSettings:AacFor(gHaveApp, &gAppFmt, 2)];
    ai.expectsMediaDataInRealTime = YES;
    if ([wr canAddInput:ai]) [wr addInput:ai]; else ai = nil;

    AVAssetWriterInput* mi = nil;
    if (gWantMic)
    {
        mi = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio outputSettings:AacFor(gHaveMic, &gMicFmt, 1)];
        mi.expectsMediaDataInRealTime = YES;
        if ([wr canAddInput:mi]) [wr addInput:mi]; else mi = nil;
    }
    gWriter = wr; gVideoIn = vi; gAppIn = ai; gMicIn = mi;
    return YES;
}

static void AppendVideo(CMSampleBufferRef sb)
{
    if (!gAccept || gWriteFailed) return;
    CVImageBufferRef px = CMSampleBufferGetImageBuffer(sb);
    if (px == NULL) return;
    CMTime pts = CMSampleBufferGetPresentationTimeStamp(sb);
    if (gWriter == nil)
    {
        // 앱 소리 모양(표본율 · 채널)을 알 때까지 잠깐(0.4초) 기다렸다가 파일을 연다 — 소리가 없는 화면이면 그냥 연다
        if (!CMTIME_IS_VALID(gFirstVideo)) gFirstVideo = pts;
        if (!gHaveApp && CMTimeGetSeconds(CMTimeSubtract(pts, gFirstVideo)) < 0.4) return;
        if (!MakeWriter((int)CVPixelBufferGetWidth(px), (int)CVPixelBufferGetHeight(px)) || ![gWriter startWriting])
        {
            gWriteFailed = YES;
            return;
        }
        [gWriter startSessionAtSourceTime:pts];
        gStartPTS = pts;
    }
    if (gWriter.status != AVAssetWriterStatusWriting) { gWriteFailed = YES; return; }
    if (gVideoIn.readyForMoreMediaData) [gVideoIn appendSampleBuffer:sb];
}

static void AppendAudio(BOOL mic, CMSampleBufferRef sb)
{
    if (!gAccept || gWriteFailed) return;
    if (mic) NoteFormat(sb, &gMicFmt, &gHaveMic); else NoteFormat(sb, &gAppFmt, &gHaveApp);
    AVAssetWriterInput* in = mic ? gMicIn : gAppIn;
    if (gWriter == nil || in == nil || gWriter.status != AVAssetWriterStatusWriting) return;
    if (CMTIME_COMPARE_INLINE(CMSampleBufferGetPresentationTimeStamp(sb), <, gStartPTS)) return;
    if (in.readyForMoreMediaData) [in appendSampleBuffer:sb];
}

// ============================================================
// 마이크
// ============================================================

@interface WoopangRecMic : NSObject <AVCaptureAudioDataOutputSampleBufferDelegate>
@end

@implementation WoopangRecMic
- (void)captureOutput:(AVCaptureOutput*)output didOutputSampleBuffer:(CMSampleBufferRef)sb fromConnection:(AVCaptureConnection*)connection
{
    AppendAudio(YES, sb);   // 이미 gQ
}
@end

static WoopangRecMic* gMicDelegate = nil;

static BOOL StartMic()
{
    AVCaptureDevice* dev = [AVCaptureDevice defaultDeviceWithMediaType:AVMediaTypeAudio];
    if (dev == nil) return NO;
    NSError* e = nil;
    AVCaptureDeviceInput* input = [AVCaptureDeviceInput deviceInputWithDevice:dev error:&e];
    if (input == nil) return NO;
    AVCaptureSession* s = [[AVCaptureSession alloc] init];
    s.automaticallyConfiguresApplicationAudioSession = NO;   // 우리가 맞춘 PlayAndRecord(스피커) 그대로
    s.usesApplicationAudioSession = YES;
    AVCaptureAudioDataOutput* out = [[AVCaptureAudioDataOutput alloc] init];
    if (gMicDelegate == nil) gMicDelegate = [[WoopangRecMic alloc] init];
    [out setSampleBufferDelegate:gMicDelegate queue:Q()];
    if (![s canAddInput:input] || ![s canAddOutput:out]) return NO;
    [s addInput:input];
    [s addOutput:out];
    gMicSession = s;
    dispatch_async(SessQ(), ^{ [s startRunning]; });
    return YES;
}

static void StopMic()
{
    AVCaptureSession* s = gMicSession;
    gMicSession = nil;
    if (s != nil) dispatch_async(SessQ(), ^{ [s stopRunning]; });
}

static void AskMic(void (^done)(BOOL))
{
    AVAudioSession* s = [AVAudioSession sharedInstance];
    switch (s.recordPermission)
    {
        case AVAudioSessionRecordPermissionGranted: done(YES); return;
        case AVAudioSessionRecordPermissionDenied: done(NO); return;
        default:
            [s requestRecordPermission:^(BOOL granted) {
                dispatch_async(dispatch_get_main_queue(), ^{ done(granted); });
            }];
    }
}

// ============================================================
// 끝난 뒤 — 두 소리를 한 줄로 섞고 사진첩에
// ============================================================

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

static void Pump(AVAssetWriterInput* in, AVAssetReaderOutput* src, dispatch_group_t g, dispatch_queue_t q)
{
    dispatch_group_enter(g);
    __block BOOL ended = NO;
    [in requestMediaDataWhenReadyOnQueue:q usingBlock:^{
        while (!ended && in.readyForMoreMediaData)
        {
            CMSampleBufferRef sb = [src copyNextSampleBuffer];
            BOOL ok = sb != NULL && [in appendSampleBuffer:sb];
            if (sb != NULL) CFRelease(sb);
            if (!ok)
            {
                ended = YES;
                [in markAsFinished];
                dispatch_group_leave(g);
            }
        }
    }];
}

// 소리 줄이 둘(앱 소리 · 말소리)이면 한 줄로 섞은 새 파일을, 아니면 그대로를 넘긴다. 영상은 다시 압축하지 않는다.
static void MixDown(NSURL* raw, NSString* name, void (^done)(NSURL*))
{
    AVURLAsset* asset = [AVURLAsset URLAssetWithURL:raw options:nil];
    AVAssetTrack* vt = [asset tracksWithMediaType:AVMediaTypeVideo].firstObject;
    NSMutableArray<AVAssetTrack*>* audio = [NSMutableArray array];
    for (AVAssetTrack* t in [asset tracksWithMediaType:AVMediaTypeAudio])
        if (CMTimeGetSeconds(t.timeRange.duration) > 0.05) [audio addObject:t];
    if (vt == nil || audio.count < 2) { done(raw); return; }

    NSError* e = nil;
    AVAssetReader* rd = [AVAssetReader assetReaderWithAsset:asset error:&e];
    AVAssetReaderTrackOutput* vo = [AVAssetReaderTrackOutput assetReaderTrackOutputWithTrack:vt outputSettings:nil];
    AVAssetReaderAudioMixOutput* ao = [AVAssetReaderAudioMixOutput assetReaderAudioMixOutputWithAudioTracks:audio
        audioSettings:@{ AVFormatIDKey: @(kAudioFormatLinearPCM), AVSampleRateKey: @44100, AVNumberOfChannelsKey: @2,
                         AVLinearPCMBitDepthKey: @16, AVLinearPCMIsFloatKey: @NO, AVLinearPCMIsBigEndianKey: @NO,
                         AVLinearPCMIsNonInterleaved: @NO }];
    if (rd == nil || ![rd canAddOutput:vo] || ![rd canAddOutput:ao]) { done(raw); return; }
    [rd addOutput:vo];
    [rd addOutput:ao];

    NSURL* out = [NSURL fileURLWithPath:[NSTemporaryDirectory() stringByAppendingPathComponent:name]];
    [[NSFileManager defaultManager] removeItemAtURL:out error:nil];
    AVAssetWriter* wr = [AVAssetWriter assetWriterWithURL:out fileType:AVFileTypeMPEG4 error:&e];
    CMFormatDescriptionRef fmt = (__bridge CMFormatDescriptionRef)vt.formatDescriptions.firstObject;
    AVAssetWriterInput* vi = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeVideo outputSettings:nil sourceFormatHint:fmt];
    vi.transform = vt.preferredTransform;
    AudioStreamBasicDescription stereo;
    memset(&stereo, 0, sizeof(stereo));
    stereo.mSampleRate = 44100;
    stereo.mChannelsPerFrame = 2;
    AVAssetWriterInput* ai = [AVAssetWriterInput assetWriterInputWithMediaType:AVMediaTypeAudio outputSettings:AacFor(YES, &stereo, 2)];
    if (wr == nil || ![wr canAddInput:vi] || ![wr canAddInput:ai]) { done(raw); return; }
    [wr addInput:vi];
    [wr addInput:ai];
    if (![rd startReading] || ![wr startWriting])
    {
        [rd cancelReading];
        if (wr.status == AVAssetWriterStatusWriting) [wr cancelWriting];
        [[NSFileManager defaultManager] removeItemAtURL:out error:nil];
        done(raw);
        return;
    }
    [wr startSessionAtSourceTime:vt.timeRange.start];

    dispatch_queue_t q = dispatch_queue_create("woopang.rec.mix", DISPATCH_QUEUE_SERIAL);
    dispatch_group_t g = dispatch_group_create();
    Pump(vi, vo, g, q);
    Pump(ai, ao, g, q);
    dispatch_group_notify(g, q, ^{
        if (rd.status == AVAssetReaderStatusFailed)
        {
            [wr cancelWriting];
            [[NSFileManager defaultManager] removeItemAtURL:out error:nil];
            done(raw);
            return;
        }
        [wr finishWritingWithCompletionHandler:^{
            if (wr.status == AVAssetWriterStatusCompleted)
            {
                [[NSFileManager defaultManager] removeItemAtURL:raw error:nil];
                done(out);
            }
            else
            {
                [[NSFileManager defaultManager] removeItemAtURL:out error:nil];
                done(raw);   // 섞지 못하면 두 줄 그대로라도 저장
            }
        }];
    });
}

// gQ 에서
static void Finish()
{
    gAccept = NO;
    AVAssetWriter* w = gWriter;
    if (w == nil || !CMTIME_IS_VALID(gStartPTS)) { Discard(); Send("OnRecSaveFailed", @"empty"); return; }
    if (gWriteFailed || w.status != AVAssetWriterStatusWriting)
    {
        NSString* why = w.error != nil ? w.error.localizedDescription : @"writer";
        Discard();
        Send("OnRecSaveFailed", why);
        return;
    }
    [gVideoIn markAsFinished];
    [gAppIn markAsFinished];
    [gMicIn markAsFinished];
    NSURL* raw = gRawURL;
    NSString* name = gName;
    gWriter = nil; gVideoIn = nil; gAppIn = nil; gMicIn = nil; gRawURL = nil;
    [w finishWritingWithCompletionHandler:^{
        if (w.status != AVAssetWriterStatusCompleted)
        {
            [[NSFileManager defaultManager] removeItemAtURL:raw error:nil];
            Send("OnRecSaveFailed", w.error != nil ? w.error.localizedDescription : @"writer");
            return;
        }
        dispatch_async(dispatch_get_global_queue(QOS_CLASS_USER_INITIATED, 0), ^{
            MixDown(raw, name, ^(NSURL* url) { SaveToPhotos(url); });
        });
    }];
}

// ============================================================
// C# 이 부르는 것
// ============================================================

extern "C" bool _WoopangRecAvailable()
{
    return [RPScreenRecorder sharedRecorder].isAvailable;
}

extern "C" bool _WoopangRecRecording()
{
    return [RPScreenRecorder sharedRecorder].isRecording;
}

static void Begin(BOOL withMic)
{
    RPScreenRecorder* r = [RPScreenRecorder sharedRecorder];
    WatchSession();
    gReasserts = 0;
    AudioForRecording(YES);
    dispatch_sync(Q(), ^{ ResetWrite(withMic); });
    BOOL micOn = withMic && StartMic();
    r.microphoneEnabled = NO;   // 말소리는 위 마이크로 따로 받는다
    r.cameraEnabled = NO;
    [r startCaptureWithHandler:^(CMSampleBufferRef sb, RPSampleBufferType type, NSError* error) {
        if (error != nil || sb == NULL || !CMSampleBufferDataIsReady(sb)) return;
        dispatch_sync(Q(), ^{
            if (type == RPSampleBufferTypeVideo) AppendVideo(sb);
            else if (type == RPSampleBufferTypeAudioApp) AppendAudio(NO, sb);
        });
    } completionHandler:^(NSError* error) {
        if (error != nil)
        {
            dispatch_async(dispatch_get_main_queue(), ^{ StopMic(); AudioForRecording(NO); });
            dispatch_async(Q(), ^{ gAccept = NO; Discard(); });
            Send("OnRecFailed", error.code == RPRecordingErrorUserDeclined ? @"declined" : error.localizedDescription);
            return;
        }
        dispatch_async(dispatch_get_main_queue(), ^{ Reassert(); });
        Send("OnRecStarted", micOn ? @"mic" : @"nomic");
    }];
}

extern "C" void _WoopangRecStart(bool mic)
{
    dispatch_async(dispatch_get_main_queue(), ^{
        RPScreenRecorder* r = [RPScreenRecorder sharedRecorder];
        if (!r.isAvailable) { Send("OnRecFailed", @"unavailable"); return; }
        if (r.isRecording) { Send("OnRecStarted", @""); return; }
        if (!mic) { Begin(NO); return; }
        AskMic(^(BOOL granted) { Begin(granted); });
    });
}

extern "C" void _WoopangRecStop()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        RPScreenRecorder* r = [RPScreenRecorder sharedRecorder];
        void (^after)(void) = ^{
            dispatch_async(dispatch_get_main_queue(), ^{ StopMic(); AudioForRecording(NO); });
            dispatch_async(Q(), ^{ Finish(); });
        };
        if (!r.isRecording)
        {
            // 앱을 떠나 ReplayKit 이 먼저 멈췄어도 쓰던 것은 저장한다 (쓴 게 없으면 Finish 가 empty)
            after();
            return;
        }
        [r stopCaptureWithHandler:^(NSError* error) { after(); }];
    });
}
