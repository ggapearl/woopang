#import <Foundation/Foundation.h>
#import <AVFoundation/AVFoundation.h>
#import <Speech/Speech.h>

#if !__has_feature(objc_arc)
#error "WoopangVoice.mm 는 ARC 로 컴파일해야 한다 (전역에 담아 두는 인식 객체가 풀리지 않게)"
#endif

// 목록 검색창 마이크 — 말로 찾기 (12-11 대표님 「검색창 우측에 버튼 하나 만들어서 목소리가 바로 반영되어서 나오도록 … 디바이스 자체의 받아쓰기를 하도록 해도 좋고」).
// R0926Voice.cs 가 부른다. 아이폰 받아쓰기(SFSpeechRecognizer)로 말하는 동안 알아들은 글을 바로바로 보내고, 말이 멈추면 끝낸다.
//  · 지금 목록에 있는 이름들을 힌트(contextualStrings)로 줘서 가게 · 장소 이름을 더 잘 알아듣게 한다.
//  · 처음 한 번 「음성 인식」 · 「마이크」 허락 창이 뜬다 (Info.plist 문구는 IOSPermissionLocalization).
//  · 듣는 동안만 오디오 세션을 PlayAndRecord(스피커)로 바꾸고 끝나면 되돌린다. 화면 녹화 중이면 이미 PlayAndRecord 라 건드리지 않는다.
//  · 아무 말이 없으면 7초, 말이 1.4초 멈추면, 다 합쳐 20초가 지나면 끝낸다.
// 결과는 UnitySendMessage("Voice0926", …) — OnVoiceStarted · OnVoicePartial(글) · OnVoiceFinal(후보들, 줄바꿈으로) · OnVoiceFailed(이유) · OnVoiceLevel(0~1)

static const AVAudioSessionCategoryOptions kVoiceOptions =
    AVAudioSessionCategoryOptionDefaultToSpeaker | AVAudioSessionCategoryOptionMixWithOthers | AVAudioSessionCategoryOptionAllowBluetoothA2DP;

// 아래는 모두 메인에서만 만진다
static SFSpeechRecognizer* gRec = nil;
static SFSpeechAudioBufferRecognitionRequest* gReq = nil;
static SFSpeechRecognitionTask* gTask = nil;
static AVAudioEngine* gEngine = nil;
static NSTimer* gTimer = nil;
static NSString* gLast = @"";               // 지금까지 알아들은 글
static NSArray<NSString*>* gAlts = nil;     // 마지막 결과의 다른 후보들
static CFAbsoluteTime gStartAt = 0, gHeardAt = 0, gEndAt = 0;
static int gSerial = 0;                     // 이번 듣기 번호 — 끝난 듣기 · 취소한 듣기의 늦은 대답은 버린다
static BOOL gActive = NO;                   // 듣는 중 (OnVoiceFinal · OnVoiceFailed 를 보내면 NO)
static BOOL gEnding = NO;                   // 마이크를 닫고 마지막 결과를 기다리는 중

static NSString* gPrevCategory = nil;
static NSString* gPrevMode = nil;
static AVAudioSessionCategoryOptions gPrevOptions = 0;
static BOOL gSwitched = NO;

static void Send(const char* method, NSString* arg)
{
    NSString* a = arg != nil ? arg : @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        UnitySendMessage("Voice0926", method, [a UTF8String]);
    });
}

// ============================================================
// 오디오 세션
// ============================================================

static void AudioOn()
{
    AVAudioSession* s = [AVAudioSession sharedInstance];
    if ([s.category isEqualToString:AVAudioSessionCategoryPlayAndRecord]) { gSwitched = NO; [s setActive:YES error:nil]; return; }
    gPrevCategory = s.category;
    gPrevMode = s.mode;
    gPrevOptions = s.categoryOptions;
    NSError* e = nil;
    [s setCategory:AVAudioSessionCategoryPlayAndRecord mode:AVAudioSessionModeDefault options:kVoiceOptions error:&e];
    gSwitched = (e == nil);
    [s setActive:YES error:nil];
}

static void AudioOff()
{
    if (!gSwitched) return;
    gSwitched = NO;
    AVAudioSession* s = [AVAudioSession sharedInstance];
    if (gPrevCategory != nil) [s setCategory:gPrevCategory mode:(gPrevMode != nil ? gPrevMode : AVAudioSessionModeDefault) options:gPrevOptions error:nil];
    [s setActive:YES error:nil];
}

// ============================================================
// 허락
// ============================================================

static void AskSpeech(void (^done)(BOOL))
{
    switch ([SFSpeechRecognizer authorizationStatus])
    {
        case SFSpeechRecognizerAuthorizationStatusAuthorized: done(YES); return;
        case SFSpeechRecognizerAuthorizationStatusDenied:
        case SFSpeechRecognizerAuthorizationStatusRestricted: done(NO); return;
        default:
            [SFSpeechRecognizer requestAuthorization:^(SFSpeechRecognizerAuthorizationStatus st) {
                dispatch_async(dispatch_get_main_queue(), ^{ done(st == SFSpeechRecognizerAuthorizationStatusAuthorized); });
            }];
    }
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
// 끝내기
// ============================================================

static void StopEngine()
{
    AVAudioEngine* e = gEngine;
    gEngine = nil;
    if (e == nil) return;
    [e.inputNode removeTapOnBus:0];
    [e stop];
}

static void Teardown()
{
    [gTimer invalidate];
    gTimer = nil;
    StopEngine();
    if (gReq != nil) { [gReq endAudio]; gReq = nil; }
    if (gTask != nil) { [gTask cancel]; gTask = nil; }
    gRec = nil;
    gActive = NO;
    gEnding = NO;
    AudioOff();
}

// 알아들은 글을 보낸다 — 가장 그럴듯한 것 먼저, 다른 후보는 아래 줄에
static void Deliver()
{
    if (!gActive) return;
    NSMutableArray<NSString*>* lines = [NSMutableArray array];
    if (gLast.length > 0) [lines addObject:gLast];
    for (NSString* a in gAlts) if (a.length > 0 && ![lines containsObject:a]) [lines addObject:a];
    Teardown();
    if (lines.count == 0) Send("OnVoiceFailed", @"nospeech");
    else Send("OnVoiceFinal", [lines componentsJoinedByString:@"\n"]);
}

static void Fail(NSString* why)
{
    if (!gActive) return;
    Teardown();
    Send("OnVoiceFailed", why);
}

// 마이크를 닫고 마지막 결과를 기다린다 (2초 안에 안 오면 지금까지 알아들은 것으로)
static void End()
{
    if (!gActive || gEnding) return;
    gEnding = YES;
    gEndAt = CFAbsoluteTimeGetCurrent();
    StopEngine();
    [gReq endAudio];
}

static void Tick()
{
    if (!gActive) return;
    CFAbsoluteTime now = CFAbsoluteTimeGetCurrent();
    if (gEnding) { if (now - gEndAt > 2.0) Deliver(); return; }
    if (gLast.length == 0) { if (now - gStartAt > 7.0) Fail(@"nospeech"); return; }
    if (now - gHeardAt > 1.4 || now - gStartAt > 20.0) End();
}

// 소리 크기 0~1 — 1초에 열두 번쯤 (오디오 스레드에서)
static void Level(AVAudioPCMBuffer* buf)
{
    static CFAbsoluteTime last = 0;
    CFAbsoluteTime now = CFAbsoluteTimeGetCurrent();
    if (now - last < 0.08) return;
    last = now;
    float* const* ch = buf.floatChannelData;
    AVAudioFrameCount n = buf.frameLength;
    if (ch == NULL || n == 0) return;
    double sum = 0;
    for (AVAudioFrameCount i = 0; i < n; i++) { float x = ch[0][i]; sum += x * x; }
    double rms = sqrt(sum / n);
    double db = 20.0 * log10(MAX(rms, 1e-6));
    double lvl = MIN(1.0, MAX(0.0, (db + 50.0) / 40.0));
    Send("OnVoiceLevel", [NSString stringWithFormat:@"%.2f", lvl]);
}

// ============================================================
// 듣기 시작
// ============================================================

static void Begin(NSString* loc, NSString* hints)
{
    SFSpeechRecognizer* rec = [[SFSpeechRecognizer alloc] initWithLocale:[NSLocale localeWithLocaleIdentifier:loc]];
    if (rec == nil) rec = [[SFSpeechRecognizer alloc] init];
    if (rec == nil || !rec.isAvailable) { Send("OnVoiceFailed", @"unavailable"); return; }
    rec.queue = [NSOperationQueue mainQueue];

    AudioOn();
    AVAudioEngine* engine = [[AVAudioEngine alloc] init];
    AVAudioInputNode* input = engine.inputNode;
    AVAudioFormat* fmt = [input outputFormatForBus:0];
    if (fmt == nil || fmt.sampleRate <= 0 || fmt.channelCount == 0) { AudioOff(); Send("OnVoiceFailed", @"mic"); return; }

    SFSpeechAudioBufferRecognitionRequest* req = [[SFSpeechAudioBufferRecognitionRequest alloc] init];
    req.shouldReportPartialResults = YES;
    req.taskHint = SFSpeechRecognitionTaskHintSearch;
    if (hints.length > 0)
    {
        NSMutableArray<NSString*>* list = [NSMutableArray array];
        for (NSString* h in [hints componentsSeparatedByString:@"\n"]) if (h.length > 0) [list addObject:h];
        if (list.count > 0) req.contextualStrings = list;
    }
    if (@available(iOS 16.0, *)) req.addsPunctuation = NO;

    [input installTapOnBus:0 bufferSize:1024 format:fmt block:^(AVAudioPCMBuffer* buf, AVAudioTime* when) {
        [req appendAudioPCMBuffer:buf];
        Level(buf);
    }];
    [engine prepare];
    NSError* e = nil;
    if (![engine startAndReturnError:&e])
    {
        [input removeTapOnBus:0];
        AudioOff();
        Send("OnVoiceFailed", @"mic");
        return;
    }

    gRec = rec;
    gReq = req;
    gEngine = engine;
    gActive = YES;
    gEnding = NO;
    gLast = @"";
    gAlts = nil;
    gStartAt = gHeardAt = CFAbsoluteTimeGetCurrent();
    int serial = gSerial;
    gTask = [rec recognitionTaskWithRequest:req resultHandler:^(SFSpeechRecognitionResult* result, NSError* error) {
        if (serial != gSerial || !gActive) return;
        if (result != nil)
        {
            NSString* t = result.bestTranscription.formattedString ?: @"";
            if (t.length > 0 && ![t isEqualToString:gLast])
            {
                gLast = t;
                gHeardAt = CFAbsoluteTimeGetCurrent();
                Send("OnVoicePartial", t);
            }
            if (result.isFinal)
            {
                NSMutableArray<NSString*>* alts = [NSMutableArray array];
                for (SFTranscription* tr in result.transcriptions)
                {
                    if (tr.formattedString.length > 0) [alts addObject:tr.formattedString];
                    if (alts.count >= 5) break;
                }
                gAlts = alts;
                Deliver();
                return;
            }
        }
        if (error != nil)
        {
            if (gLast.length > 0) Deliver();
            else Fail([error.domain isEqualToString:NSURLErrorDomain] ? @"network" : @"nospeech");
        }
    }];
    gTimer = [NSTimer scheduledTimerWithTimeInterval:0.2 repeats:YES block:^(NSTimer* timer) { Tick(); }];
    Send("OnVoiceStarted", @"");
}

// ============================================================
// Unity 에서 부르는 것
// ============================================================

extern "C" bool _WoopangVoiceAvailable()
{
    return [SFSpeechRecognizer class] != nil;
}

// hints: 줄바꿈으로 이은 이름들
extern "C" void _WoopangVoiceStart(const char* locale, const char* hints)
{
    NSString* loc = locale != NULL ? [NSString stringWithUTF8String:locale] : nil;
    NSString* h = hints != NULL ? [NSString stringWithUTF8String:hints] : nil;
    if (loc.length == 0) loc = @"ko-KR";
    if (h == nil) h = @"";
    dispatch_async(dispatch_get_main_queue(), ^{
        if (gActive) Teardown();
        int serial = ++gSerial;
        AskSpeech(^(BOOL speechOk) {
            if (serial != gSerial) return;
            if (!speechOk) { Send("OnVoiceFailed", @"denied_speech"); return; }
            AskMic(^(BOOL micOk) {
                if (serial != gSerial) return;
                if (!micOk) { Send("OnVoiceFailed", @"denied_mic"); return; }
                Begin(loc, h);
            });
        });
    });
}

// 다 말했어요 — 마이크를 닫고 알아들은 것을 보낸다
extern "C" void _WoopangVoiceStop()
{
    dispatch_async(dispatch_get_main_queue(), ^{ End(); });
}

// 그만 — 아무것도 보내지 않는다 (화면을 떠날 때 · 다시 누를 때)
extern "C" void _WoopangVoiceCancel()
{
    dispatch_async(dispatch_get_main_queue(), ^{
        gSerial++;
        if (gActive) Teardown();
    });
}
