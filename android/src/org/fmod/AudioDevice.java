package org.fmod;

import android.media.AudioDeviceInfo;

// The native FMOD library also looks up this class by name.
public final class AudioDevice {
	private AudioDevice() {
	}

	public static AudioDeviceInfo[] getAudioDevices(int flags) {
		return FMOD.getAudioDevices(flags);
	}
}
