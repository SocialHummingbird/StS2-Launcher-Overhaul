package org.fmod;

import android.app.Application;
import android.content.Context;
import android.content.pm.PackageManager;
import android.content.res.AssetManager;
import android.media.AudioDeviceInfo;
import android.media.AudioManager;
import android.os.Build;

public final class FMOD {
	private static boolean initialized;
	private static Application application;

	static {
		System.loadLibrary("fmod");
		System.loadLibrary("sts2fmodbridge");
	}

	private FMOD() {
	}

	public static void init(Context context) {
		application = context == null ? null : (Application) context.getApplicationContext();
		nativeInit(context);
		initialized = true;
	}

	public static void close() {
		try {
			nativeClose();
		} finally {
			initialized = false;
			application = null;
		}
	}

	public static boolean checkInit() {
		return initialized;
	}

	public static AssetManager getAssetManager() {
		Application activeContext = application;
		return activeContext == null ? null : activeContext.getAssets();
	}

	public static boolean supportsLowLatency() {
		Application activeContext = application;
		return activeContext != null
			&& activeContext.getPackageManager().hasSystemFeature(PackageManager.FEATURE_AUDIO_LOW_LATENCY);
	}

	public static boolean supportsAAudio() {
		return Build.VERSION.SDK_INT >= Build.VERSION_CODES.O;
	}

	public static AudioDeviceInfo[] getAudioDevices(int flags) {
		Application app = application;
		AudioManager audio = app == null ? null : app.getSystemService(AudioManager.class);
		return audio == null ? new AudioDeviceInfo[0] : audio.getDevices(flags);
	}

	private static native void nativeInit(Context context);

	private static native void nativeClose();
}
