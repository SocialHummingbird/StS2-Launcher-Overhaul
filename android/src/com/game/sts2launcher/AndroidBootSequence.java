package com.game.sts2launcher;

final class AndroidBootSequence {
	static final long FULL_DURATION_MS = 2_100L;
	static final long REDUCED_MOTION_DURATION_MS = 200L;

	enum Phase {
		CLOUD_TRACE("cloud-trace", 0),
		KEY_REVEAL("key-reveal", 230),
		WORDMARK("wordmark", 510),
		LAUNCHER_HANDOFF("launcher-handoff", 1_350);

		private final String name;
		private final int start;

		Phase(String name, int start) {
			this.name = name;
			this.start = start;
		}

		String timelineName() { return name; }
		int startMs() { return start; }
	}

	private AndroidBootSequence() {}

	static Frame frameAt(long elapsed) {
		return new Frame(Math.max(0, Math.min(FULL_DURATION_MS, elapsed)));
	}

	static float reducedMotionOverlayOpacity(long elapsed) {
		return 1 - Math.max(0f, Math.min(1f, (float) elapsed / REDUCED_MOTION_DURATION_MS));
	}

	static final class Frame {
		final long ms;

		private Frame(long ms) {
			this.ms = ms;
		}

		Phase phase() {
			if (ms >= Phase.LAUNCHER_HANDOFF.start) return Phase.LAUNCHER_HANDOFF;
			if (ms >= Phase.WORDMARK.start) return Phase.WORDMARK;
			if (ms >= Phase.KEY_REVEAL.start) return Phase.KEY_REVEAL;
			return Phase.CLOUD_TRACE;
		}

		float ease(int start, long end) {
			float t = Math.max(0f, Math.min(1f, (float) (ms - start) / (end - start)));
			return t * t * (3f - 2f * t);
		}

		float godot() { return 1f - ease(0, 220); }
		float cloud() { return ease(95, 705); }
		float key() { return ease(Phase.KEY_REVEAL.start, 810); }
		float wordmark() { return ease(Phase.WORDMARK.start, 920) * (1f - ease(1_280, 1_550)); }
		float rings() { return ease(100, 550) * (1f - ease(1_240, 1_520)); }
		float flight() { return ease(Phase.LAUNCHER_HANDOFF.start, 1_930); }
		float overlayOpacity() { return 1f - ease(1_680, FULL_DURATION_MS); }
	}
}
