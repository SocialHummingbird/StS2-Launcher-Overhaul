package com.game.sts2launcher;

import org.junit.Test;

import static com.game.sts2launcher.AndroidBootSequence.frameAt;
import static org.junit.Assert.*;

public final class AndroidBootSequenceTest {
	@Test
	public void keyFollowsCloudAndLandsBeforeDashboardIsFullyVisible() {
		assertEquals(2_100, AndroidBootSequence.FULL_DURATION_MS);
		assertEquals(1f, frameAt(0).godot(), 0);
		assertEquals(0f, frameAt(0).cloud(), 0);
		assertTrue(frameAt(215).cloud() > 0);
		assertEquals(0f, frameAt(215).key(), 0);
		assertEquals(1f, frameAt(1_000).key(), 0);
		assertEquals(1f, frameAt(1_000).wordmark(), 0);
		assertEquals(0f, frameAt(1_350).flight(), 0);
		assertEquals(0f, frameAt(1_680).wordmark(), 0);
		assertEquals(1f, frameAt(1_680).overlayOpacity(), 0);
		assertEquals(1f, frameAt(1_930).flight(), 0);
		assertTrue(frameAt(1_930).overlayOpacity() > 0);
		assertEquals(0f, frameAt(2_100).overlayOpacity(), 0);
	}

	@Test
	public void motionNeverReversesAndReducedMotionOnlyFades() {
		assertEquals(200, AndroidBootSequence.REDUCED_MOTION_DURATION_MS);
		assertEquals(0.5f, AndroidBootSequence.reducedMotionOverlayOpacity(100), 0);
		assertEquals(0f, AndroidBootSequence.reducedMotionOverlayOpacity(200), 0);
		var previous = frameAt(-1);
		for (int i = 0; i <= 2_101; i++) {
			var next = frameAt(i);
			assertTrue(next.cloud() >= previous.cloud() && next.key() >= previous.key());
			assertTrue(next.flight() >= previous.flight() && next.overlayOpacity() <= previous.overlayOpacity());
			previous = next;
		}
	}

	@Test
	public void readinessAndSkipPolicyStillGuardTheTransition() {
		assertTrue(AndroidBootTransitionPolicy.resolve(false, false, false, false).shouldPlay());
		assertFalse(AndroidBootTransitionPolicy.resolve(true, false, false, false).shouldPlay());
		assertFalse(AndroidBootTransitionPolicy.resolve(false, true, false, false).shouldPlay());
		assertFalse(AndroidBootTransitionPolicy.resolve(false, false, true, false).shouldPlay());
		assertFalse(AndroidBootTransitionPolicy.resolve(false, false, false, true).shouldPlay());
		for (boolean overlayFirst : new boolean[] { true, false }) {
			var gate = new AndroidBootTransitionPolicy.ReadinessGate();
			assertEquals(AndroidBootTransitionPolicy.Event.NONE, overlayFirst ? gate.onOverlayAttached() : gate.onLauncherReady());
			assertEquals(AndroidBootTransitionPolicy.Event.START, overlayFirst ? gate.onLauncherReady() : gate.onOverlayAttached());
			assertEquals(AndroidBootTransitionPolicy.Event.COMPLETED, gate.onCompleted());
			assertEquals(AndroidBootTransitionPolicy.Event.NONE, gate.onCompleted());
			assertEquals(AndroidBootTransitionPolicy.Event.NONE, gate.onOverlayAttached());
		}
	}
}
