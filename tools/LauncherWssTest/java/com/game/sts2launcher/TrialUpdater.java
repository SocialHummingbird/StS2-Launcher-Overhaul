package com.game.sts2launcher;

import android.app.Activity;
import android.widget.Toast;

// The trial has no production updater, installer permission or APK download path.
final class AndroidLauncherUpdater {
    private final Activity activity;
    AndroidLauncherUpdater(Activity activity) { this.activity = activity; }
    void setLauncherActive(boolean active) {}
    void resume() {}
    void pause() {}
    void destroy() {}
    void check(boolean manual) {
        if (manual) Toast.makeText(activity, "Launcher updates are disabled in the WSS test.",
                Toast.LENGTH_SHORT).show();
    }
}
