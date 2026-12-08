package com.hci.arfurniture;

import android.content.pm.ActivityInfo;
import com.unity3d.player.UnityPlayerGameActivity;

// Unity의 기본 화면(Activity)을 상속해서 방향 요청만 바꿔치기
public class OrientationFixActivity extends UnityPlayerGameActivity {
    @Override
    public void setRequestedOrientation(int requestedOrientation) {
        // Unity가 계산한 방향은 무시하고, 항상 "폰의 자동 회전 설정대로"
        super.setRequestedOrientation(ActivityInfo.SCREEN_ORIENTATION_FULL_USER);
    }
}