package com.que.woopang;

import android.app.Activity;
import android.content.Intent;
import android.os.Bundle;
import android.speech.RecognitionListener;
import android.speech.RecognizerIntent;
import android.speech.SpeechRecognizer;
import com.unity3d.player.UnityPlayer;
import java.util.ArrayList;

/**
 * 목록 검색창 마이크 — 말로 찾기 (12-11 대표님 「검색창 우측에 버튼 하나 만들어서 목소리가 바로 반영되어서 나오도록 … 디바이스 자체의 받아쓰기」).
 * R0926Voice.cs 가 부른다. 휴대폰 받아쓰기(SpeechRecognizer — 보통 구글 음성 인식)로 말하는 동안 알아들은 글을 바로바로 보내고, 말이 멈추면 끝낸다.
 *  · 안드로이드 13 이상은 지금 목록의 이름들을 힌트(EXTRA_BIASING_STRINGS)로 줘서 가게 · 장소 이름을 더 잘 알아듣게 한다.
 *  · 마이크 권한은 R0926Voice.cs 가 먼저 묻는다. 매니페스트(RECORD_AUDIO · 인식 서비스 찾기)는 WoopangVoice.androidlib.
 * 결과는 UnitySendMessage("Voice0926", …) — OnVoiceStarted · OnVoicePartial(글) · OnVoiceFinal(후보들, 줄바꿈으로) · OnVoiceFailed(이유) · OnVoiceLevel(0~1)
 */
public final class VoiceSearch {
    private static final String UNITY_OBJECT = "Voice0926";
    private static final String EXTRA_BIASING_STRINGS = "android.speech.extra.BIASING_STRINGS";   // 안드로이드 13 (API 33)

    // 아래는 UI 스레드에서만 만진다
    private static SpeechRecognizer recognizer;
    private static int serial;          // 이번 듣기 번호 — 끝난 듣기 · 취소한 듣기의 늦은 대답은 버린다
    private static String last = "";
    private static long levelAt;

    private VoiceSearch() { }

    public static boolean available(Activity activity) {
        try { return activity != null && SpeechRecognizer.isRecognitionAvailable(activity); }
        catch (Exception e) { return false; }
    }

    /** hints: 줄바꿈으로 이은 이름들 */
    public static void start(final Activity activity, final String locale, final String hints) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try { begin(activity, locale, hints); }
                catch (Exception e) { release(); send("OnVoiceFailed", "unavailable"); }
            }
        });
    }

    /** 다 말했어요 — 마이크를 닫고 알아들은 것을 보낸다 */
    public static void stop(Activity activity) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() {
                try { if (recognizer != null) recognizer.stopListening(); } catch (Exception ignored) { }
            }
        });
    }

    /** 그만 — 아무것도 보내지 않는다 (화면을 떠날 때 · 다시 누를 때) */
    public static void cancel(Activity activity) {
        if (activity == null) return;
        activity.runOnUiThread(new Runnable() {
            @Override public void run() { serial++; release(); }
        });
    }

    private static void begin(Activity activity, String locale, String hints) {
        release();
        if (!SpeechRecognizer.isRecognitionAvailable(activity)) { send("OnVoiceFailed", "unavailable"); return; }
        final int mine = ++serial;
        last = "";
        recognizer = SpeechRecognizer.createSpeechRecognizer(activity);
        recognizer.setRecognitionListener(new Listener(mine));

        Intent i = new Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH);
        i.putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_WEB_SEARCH);
        if (locale != null && locale.length() > 0) {
            i.putExtra(RecognizerIntent.EXTRA_LANGUAGE, locale);
            i.putExtra(RecognizerIntent.EXTRA_LANGUAGE_PREFERENCE, locale);
        }
        i.putExtra(RecognizerIntent.EXTRA_PARTIAL_RESULTS, true);
        i.putExtra(RecognizerIntent.EXTRA_MAX_RESULTS, 5);
        i.putExtra(RecognizerIntent.EXTRA_CALLING_PACKAGE, activity.getPackageName());
        if (android.os.Build.VERSION.SDK_INT >= 33 && hints != null && hints.length() > 0) {
            ArrayList<String> list = new ArrayList<>();
            for (String h : hints.split("\n")) if (h.length() > 0) list.add(h);
            if (!list.isEmpty()) i.putStringArrayListExtra(EXTRA_BIASING_STRINGS, list);
        }
        recognizer.startListening(i);
    }

    private static void release() {
        SpeechRecognizer r = recognizer;
        recognizer = null;
        if (r == null) return;
        try { r.cancel(); } catch (Exception ignored) { }
        try { r.destroy(); } catch (Exception ignored) { }
    }

    private static void send(String method, String arg) {
        try { UnityPlayer.UnitySendMessage(UNITY_OBJECT, method, arg != null ? arg : ""); } catch (Exception ignored) { }
    }

    private static final class Listener implements RecognitionListener {
        private final int mine;
        Listener(int mine) { this.mine = mine; }
        private boolean stale() { return mine != serial || recognizer == null; }

        @Override public void onReadyForSpeech(Bundle params) { if (!stale()) send("OnVoiceStarted", ""); }
        @Override public void onBeginningOfSpeech() { }
        @Override public void onBufferReceived(byte[] buffer) { }
        @Override public void onEndOfSpeech() { }
        @Override public void onEvent(int eventType, Bundle params) { }

        // 대략 -2 ~ 10 dB — 0~1 로, 1초에 열두 번쯤
        @Override public void onRmsChanged(float rmsdB) {
            if (stale()) return;
            long now = android.os.SystemClock.uptimeMillis();
            if (now - levelAt < 80) return;
            levelAt = now;
            float v = Math.max(0f, Math.min(1f, (rmsdB + 2f) / 12f));
            send("OnVoiceLevel", String.format(java.util.Locale.US, "%.2f", v));
        }

        @Override public void onPartialResults(Bundle partial) {
            if (stale()) return;
            String t = first(partial);
            if (t.length() == 0 || t.equals(last)) return;
            last = t;
            send("OnVoicePartial", t);
        }

        @Override public void onResults(Bundle results) {
            if (stale()) return;
            ArrayList<String> list = results != null ? results.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION) : null;
            StringBuilder b = new StringBuilder();
            ArrayList<String> seen = new ArrayList<>();
            if (list != null)
                for (String s : list) {
                    if (s == null || s.trim().length() == 0 || seen.contains(s)) continue;
                    seen.add(s);
                    if (b.length() > 0) b.append('\n');
                    b.append(s);
                }
            if (b.length() == 0 && last.length() > 0) b.append(last);
            release();
            if (b.length() == 0) send("OnVoiceFailed", "nospeech");
            else send("OnVoiceFinal", b.toString());
        }

        @Override public void onError(int error) {
            if (stale()) return;
            String heard = last;
            release();
            if (heard.length() > 0) { send("OnVoiceFinal", heard); return; }
            send("OnVoiceFailed", reason(error));
        }

        private static String first(Bundle b) {
            if (b == null) return "";
            ArrayList<String> list = b.getStringArrayList(SpeechRecognizer.RESULTS_RECOGNITION);
            if (list == null || list.isEmpty() || list.get(0) == null) return "";
            return list.get(0).trim();
        }

        private static String reason(int error) {
            switch (error) {
                case SpeechRecognizer.ERROR_NO_MATCH:
                case SpeechRecognizer.ERROR_SPEECH_TIMEOUT: return "nospeech";
                case SpeechRecognizer.ERROR_INSUFFICIENT_PERMISSIONS: return "denied_mic";
                case SpeechRecognizer.ERROR_NETWORK:
                case SpeechRecognizer.ERROR_NETWORK_TIMEOUT:
                case SpeechRecognizer.ERROR_SERVER: return "network";
                case SpeechRecognizer.ERROR_RECOGNIZER_BUSY: return "busy";
                case 12: case 13: return "language";   // ERROR_LANGUAGE_NOT_SUPPORTED · ERROR_LANGUAGE_UNAVAILABLE (안드로이드 12)
                default: return "error" + error;
            }
        }
    }
}
