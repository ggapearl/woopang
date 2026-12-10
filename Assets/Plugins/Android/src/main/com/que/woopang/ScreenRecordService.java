package com.que.woopang;

import android.Manifest;
import android.app.Notification;
import android.app.NotificationChannel;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ServiceInfo;
import android.hardware.display.DisplayManager;
import android.hardware.display.VirtualDisplay;
import android.media.MediaRecorder;
import android.media.projection.MediaProjection;
import android.media.projection.MediaProjectionManager;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.provider.MediaStore;
import android.util.DisplayMetrics;
import android.view.WindowManager;
import java.io.File;
import java.io.FileInputStream;
import java.io.InputStream;
import java.io.OutputStream;
import java.text.SimpleDateFormat;
import java.util.Date;
import java.util.Locale;

/**
 * 화면 녹화 앞 서비스 — 안드로이드 10+ 는 화면을 담는 동안 「mediaProjection」 앞 서비스(알림)가 있어야 한다.
 * 화면 크기 그대로(짧은 쪽 1080 까지) · 30fps H.264 · 마이크 AAC. 알림의 「녹화 끝내기」로도 멈춘다.
 * 멈추면 갤러리(Movies/Woopang)에 넣고 임시 파일을 지운다.
 */
public class ScreenRecordService extends Service {
    static final String ACTION_START = "com.que.woopang.record.START";
    static final String ACTION_STOP = "com.que.woopang.record.STOP";
    static final String EXTRA_CODE = "code";
    static final String EXTRA_DATA = "data";
    static final String EXTRA_MIC = "mic";
    private static final String CHANNEL = "woopang_screen_record";
    private static final int NOTE_ID = 7312;

    private final Handler main = new Handler(Looper.getMainLooper());
    private MediaProjection projection;
    private MediaProjection.Callback projectionCallback;
    private VirtualDisplay display;
    private MediaRecorder recorder;
    private File file;
    private boolean stopping;

    @Override
    public IBinder onBind(Intent intent) { return null; }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        String action = intent != null ? intent.getAction() : null;
        if (ACTION_STOP.equals(action)) {
            finishRecording(true);
            return START_NOT_STICKY;
        }
        if (!ACTION_START.equals(action) || recorder != null) return START_NOT_STICKY;
        try {
            goForeground();
            begin(intent);
        } catch (Exception e) {
            cleanup();
            if (file != null) file.delete();
            ScreenRecord.recording = false;
            ScreenRecord.send("OnRecFailed", "start");
            stopSelfCompat();
        }
        return START_NOT_STICKY;
    }

    private void goForeground() {
        NotificationManager nm = (NotificationManager) getSystemService(Context.NOTIFICATION_SERVICE);
        if (Build.VERSION.SDK_INT >= 26 && nm != null && nm.getNotificationChannel(CHANNEL) == null) {
            NotificationChannel ch = new NotificationChannel(CHANNEL, "화면 녹화", NotificationManager.IMPORTANCE_LOW);
            ch.setShowBadge(false);
            nm.createNotificationChannel(ch);
        }
        int pf = PendingIntent.FLAG_UPDATE_CURRENT | PendingIntent.FLAG_IMMUTABLE;
        Intent stop = new Intent(this, ScreenRecordService.class).setAction(ACTION_STOP);
        PendingIntent stopPi = PendingIntent.getService(this, 1, stop, pf);
        Intent open = getPackageManager().getLaunchIntentForPackage(getPackageName());
        PendingIntent openPi = open != null ? PendingIntent.getActivity(this, 2, open, pf) : null;
        int icon = getResources().getIdentifier("ic_stat_woopang", "drawable", getPackageName());
        if (icon == 0) icon = getApplicationInfo().icon;
        Notification.Builder b = Build.VERSION.SDK_INT >= 26 ? new Notification.Builder(this, CHANNEL) : new Notification.Builder(this);
        b.setSmallIcon(icon)
         .setContentTitle("화면을 녹화하고 있어요")
         .setContentText("끝내면 갤러리에 저장돼요")
         .setOngoing(true)
         .addAction(new Notification.Action.Builder(null, "녹화 끝내기", stopPi).build());
        if (openPi != null) b.setContentIntent(openPi);
        Notification n = b.build();
        if (Build.VERSION.SDK_INT >= 29) startForeground(NOTE_ID, n, ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PROJECTION);
        else startForeground(NOTE_ID, n);
    }

    private void begin(Intent intent) throws Exception {
        int code = intent.getIntExtra(EXTRA_CODE, 0);
        Intent data = Build.VERSION.SDK_INT >= 33 ? intent.getParcelableExtra(EXTRA_DATA, Intent.class) : intent.getParcelableExtra(EXTRA_DATA);
        boolean mic = intent.getBooleanExtra(EXTRA_MIC, true)
                && checkSelfPermission(Manifest.permission.RECORD_AUDIO) == PackageManager.PERMISSION_GRANTED;
        MediaProjectionManager m = (MediaProjectionManager) getSystemService(MEDIA_PROJECTION_SERVICE);
        projection = m.getMediaProjection(code, data);
        if (projection == null) throw new IllegalStateException("projection");
        projectionCallback = new MediaProjection.Callback() {
            @Override
            public void onStop() {
                main.post(() -> { if (!stopping && recorder != null) finishRecording(true); });   // 알림 · 시스템이 담기를 끝냈다
            }
        };
        projection.registerCallback(projectionCallback, main);   // 안드로이드 14+ 는 가상 화면 전에 꼭

        DisplayMetrics dm = new DisplayMetrics();
        WindowManager wm = (WindowManager) getSystemService(Context.WINDOW_SERVICE);
        wm.getDefaultDisplay().getRealMetrics(dm);
        int w = dm.widthPixels, h = dm.heightPixels;
        float scale = Math.min(1f, 1080f / Math.max(1, Math.min(w, h)));
        w = Math.max(2, Math.round(w * scale) & ~1);
        h = Math.max(2, Math.round(h * scale) & ~1);

        recorder = Build.VERSION.SDK_INT >= 31 ? new MediaRecorder(this) : new MediaRecorder();
        if (mic) recorder.setAudioSource(MediaRecorder.AudioSource.MIC);
        recorder.setVideoSource(MediaRecorder.VideoSource.SURFACE);
        recorder.setOutputFormat(MediaRecorder.OutputFormat.MPEG_4);
        String stamp = new SimpleDateFormat("yyyyMMdd_HHmmss", Locale.US).format(new Date());
        file = new File(getCacheDir(), "woopang_" + stamp + ".mp4");
        recorder.setOutputFile(file.getAbsolutePath());
        recorder.setVideoEncoder(MediaRecorder.VideoEncoder.H264);
        recorder.setVideoSize(w, h);
        recorder.setVideoFrameRate(30);
        recorder.setVideoEncodingBitRate(Math.max(4_000_000, Math.min(12_000_000, w * h * 5)));
        if (mic) {
            recorder.setAudioEncoder(MediaRecorder.AudioEncoder.AAC);
            recorder.setAudioSamplingRate(44100);
            recorder.setAudioEncodingBitRate(128_000);
            recorder.setAudioChannels(1);
        }
        recorder.prepare();
        display = projection.createVirtualDisplay("WoopangRecord", w, h, dm.densityDpi,
                DisplayManager.VIRTUAL_DISPLAY_FLAG_AUTO_MIRROR, recorder.getSurface(), null, null);
        recorder.start();
        ScreenRecord.recording = true;
        ScreenRecord.send("OnRecStarted", mic ? "mic" : "");
    }

    private void finishRecording(boolean save) {
        if (stopping) return;
        stopping = true;
        boolean ok = recorder != null;
        if (recorder != null) {
            try { recorder.stop(); } catch (RuntimeException e) { ok = false; }   // 너무 짧으면 담긴 게 없다
        }
        cleanup();
        ScreenRecord.recording = false;
        stopForegroundCompat();
        final File f = file;
        if (!save || !ok || f == null || !f.exists() || f.length() == 0) {
            if (f != null) f.delete();
            ScreenRecord.send("OnRecSaveFailed", ok ? "empty" : "short");
            stopSelfCompat();
            return;
        }
        new Thread(() -> {
            boolean saved = toGallery(f);
            f.delete();
            ScreenRecord.send(saved ? "OnRecSaved" : "OnRecSaveFailed", saved ? "" : "save");
            main.post(this::stopSelfCompat);
        }, "WoopangRecordSave").start();
    }

    private boolean toGallery(File f) {
        ContentResolver r = getContentResolver();
        ContentValues v = new ContentValues();
        v.put(MediaStore.Video.Media.DISPLAY_NAME, f.getName());
        v.put(MediaStore.Video.Media.MIME_TYPE, "video/mp4");
        v.put(MediaStore.Video.Media.RELATIVE_PATH, Environment.DIRECTORY_MOVIES + "/Woopang");
        v.put(MediaStore.Video.Media.IS_PENDING, 1);
        Uri uri = null;
        try {
            uri = r.insert(MediaStore.Video.Media.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY), v);
            if (uri == null) return false;
            try (InputStream in = new FileInputStream(f); OutputStream out = r.openOutputStream(uri)) {
                if (out == null) throw new IllegalStateException("out");
                byte[] buf = new byte[1 << 16];
                int n;
                while ((n = in.read(buf)) > 0) out.write(buf, 0, n);
            }
            v.clear();
            v.put(MediaStore.Video.Media.IS_PENDING, 0);
            r.update(uri, v, null, null);
            return true;
        } catch (Exception e) {
            if (uri != null) { try { r.delete(uri, null, null); } catch (Exception ignored) { } }
            return false;
        }
    }

    private void cleanup() {
        if (recorder != null) { try { recorder.reset(); recorder.release(); } catch (Exception ignored) { } recorder = null; }
        if (display != null) { try { display.release(); } catch (Exception ignored) { } display = null; }
        if (projection != null) {
            try { if (projectionCallback != null) projection.unregisterCallback(projectionCallback); } catch (Exception ignored) { }
            try { projection.stop(); } catch (Exception ignored) { }
            projection = null;
        }
        projectionCallback = null;
    }

    private void stopForegroundCompat() {
        try {
            if (Build.VERSION.SDK_INT >= 24) stopForeground(STOP_FOREGROUND_REMOVE);
            else stopForeground(true);
        } catch (Exception ignored) { }
    }

    private void stopSelfCompat() {
        try { stopSelf(); } catch (Exception ignored) { }
    }

    @Override
    public void onDestroy() {
        if (recorder != null && !stopping) finishRecording(true);
        else cleanup();
        ScreenRecord.recording = false;
        super.onDestroy();
    }
}
