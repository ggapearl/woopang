package com.que.woopang;

import android.app.Activity;
import android.content.Intent;
import android.media.projection.MediaProjectionManager;
import android.os.Build;
import android.os.Bundle;

/** 화면 녹화 허락 창만 띄우는 투명 화면 — 허락하면 ScreenRecordService 를 앞 서비스로 켜고 바로 닫힌다 (ScreenRecord.start) */
public class ScreenRecordActivity extends Activity {
    private static final int REQUEST = 7311;
    private boolean asked;

    @Override
    protected void onCreate(Bundle state) {
        super.onCreate(state);
        if (state != null) asked = state.getBoolean("asked", false);
        if (asked) return;
        asked = true;
        try {
            MediaProjectionManager m = (MediaProjectionManager) getSystemService(MEDIA_PROJECTION_SERVICE);
            startActivityForResult(m.createScreenCaptureIntent(), REQUEST);
        } catch (Exception e) {
            ScreenRecord.send("OnRecFailed", "unavailable");
            close();
        }
    }

    @Override
    protected void onSaveInstanceState(Bundle out) {
        super.onSaveInstanceState(out);
        out.putBoolean("asked", asked);
    }

    @Override
    protected void onActivityResult(int request, int code, Intent data) {
        super.onActivityResult(request, code, data);
        if (request != REQUEST) return;
        if (code == RESULT_OK && data != null) {
            try {
                Intent s = new Intent(this, ScreenRecordService.class);
                s.setAction(ScreenRecordService.ACTION_START);
                s.putExtra(ScreenRecordService.EXTRA_CODE, code);
                s.putExtra(ScreenRecordService.EXTRA_DATA, data);
                s.putExtra(ScreenRecordService.EXTRA_MIC, ScreenRecord.wantMic);
                if (Build.VERSION.SDK_INT >= 26) startForegroundService(s); else startService(s);
            } catch (Exception e) {
                ScreenRecord.send("OnRecFailed", "service");
            }
        } else {
            ScreenRecord.send("OnRecFailed", "declined");
        }
        close();
    }

    private void close() {
        finish();
        overridePendingTransition(0, 0);
    }
}
