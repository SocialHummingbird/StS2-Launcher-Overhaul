package com.game.sts2launcher;

/** One atomic poll covers the intro, editing, submission, and cancellation. */
final class SteamLoginHandoff {
	private static final long RESULT_TTL_MS = 60_000L;
	private boolean editing;
	private String result;
	private long expiresAt;

	synchronized void begin() {
		close();
		editing = true;
	}

	synchronized boolean isEditing() {
		return editing;
	}

	synchronized boolean submit(String encodedResult, long now) {
		if (!editing) return false;
		editing = false;
		result = encodedResult;
		expiresAt = now + RESULT_TTL_MS;
		return true;
	}

	synchronized String poll(long now) {
		if (editing) return "waiting";
		if (result == null) return "";
		String value = now >= expiresAt ? "expired" : result;
		close();
		return value;
	}

	synchronized void close() {
		editing = false;
		result = null;
		expiresAt = 0;
	}
}
