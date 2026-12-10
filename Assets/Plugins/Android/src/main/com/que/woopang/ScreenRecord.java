package com.que.woopang;

import android.app.Activity;
import android.content.Context;
import android.content.Intent;
import com.unity3d.player.UnityPlayer;

/**
 * 화면 녹화 — 프로필 「화면녹화」 (12-10 대표님 「3,2,1 카운트 후 녹화 … 그 화면이 자동으로 갤러리, 사진첩에 저장」). R0926ScreenRecord.cs 가 부른다.
 *  start: 녹화 허락 창(ScreenRecordActivity) → 허락하면 ScreenRecordService 가 앞 서비스(알림 「화면을 녹화하고 있어요」)로 녹화한다.
 *  stop:  녹화를 멈추고 갤러리 Movies/Woopang 에 mp4 로 넣는다.
 *  소리는 마이크(허락했을 때) — 휴대폰 스피커 소리 · 말소리가 함께 담긴다.
 * 결과는 UnitySendMessage("ScreenRecord0926", …) — OnRecStarted · OnRecFailed(이유) · OnRecSaved · OnRecSaveFailed(이유)
 */
public final class ScreenRecord {
    static final String UNITY_OBJECT = "ScreenRecord0926";
    static volatile boolean recording;
    static volatile boolean wantMic;

    private ScreenRecord() { }

    public static void start(Activity activity, boolean mic) {
        if (activity == null) return;
        if (recording) { send("OnRecStarted", ""); return; }
        wantMic = mic;
        try {
            Intent i = new Intent(activity, ScreenRecordActivity.class);
            i.addFlags(Intent.FLAG_ACTIVITY_NO_ANIMATION);
            activity.startActivity(i);
        } catch (Exception e) {
            send("OnRecFailed", "unavailable");
        }
    }

    public static void stop(Context context) {
        if (context == null) return;
        if (!recording) { send("OnRecSaveFailed", "not_recording"); return; }
        try {
            Intent i = new Intent(context, ScreenRecordService.class);
            i.setAction(ScreenRecordService.ACTION_STOP);
            context.startService(i);
        } catch (Exception e) {
            send("OnRecSaveFailed", "stop");
        }
    }

    public static boolean isRecording() {
        return recording;
    }

    static void send(String method, String arg) {
        try { UnityPlayer.UnitySendMessage(UNITY_OBJECT, method, arg == null ? "" : arg); } catch (Throwable ignored) { }
    }
}
