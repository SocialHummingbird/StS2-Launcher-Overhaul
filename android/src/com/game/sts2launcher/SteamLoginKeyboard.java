package com.game.sts2launcher;

final class SteamLoginKeyboard {
	private SteamLoginKeyboard() {}

	// adjustResize can already have removed some or all of the keyboard height.
	static int overlap(int scrollBottom, int visibleBottom) {
		return visibleBottom > 0 ? Math.max(0, scrollBottom - visibleBottom) : 0;
	}

	static int scrollDelta(int visibleTop, int visibleBottom, int fieldTop, int fieldBottom) {
		if (visibleBottom <= visibleTop) {
			return 0;
		}
		return Math.min(fieldTop - visibleTop, Math.max(0, fieldBottom - visibleBottom));
	}
}
