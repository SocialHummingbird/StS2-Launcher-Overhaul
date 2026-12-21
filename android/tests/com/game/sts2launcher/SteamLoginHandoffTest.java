package com.game.sts2launcher;

import org.junit.Test;

import static org.junit.Assert.*;

public class SteamLoginHandoffTest {
	private final SteamLoginHandoff handoff = new SteamLoginHandoff();

	@Test public void pendingIntroAndLongEditingDoNotLoseTheSubmission() {
		handoff.begin();
		for (int i = 0; i < 1200; i++) {
			assertEquals("waiting", handoff.poll(250L * i));
		}
		assertTrue(handoff.submit("example", 300000L));
		assertFalse(handoff.submit("second", 300001L));
		assertEquals("example", handoff.poll(300200L));
		assertEquals("", handoff.poll(300400L));
	}

	@Test public void cancellingOrReopeningCannotReplayAnOldResult() {
		handoff.begin();
		handoff.close();
		assertFalse(handoff.submit("late", 1));
		assertEquals("", handoff.poll(2));
		handoff.begin();
		assertTrue(handoff.submit("old", 3));
		handoff.begin();
		assertEquals("waiting", handoff.poll(4));
		assertTrue(handoff.submit("unused", 5));
		handoff.close();
		assertEquals("", handoff.poll(6));
	}

	@Test public void submittedResultsStillExpireAfterOneMinute() {
		handoff.begin();
		assertTrue(handoff.submit("unused", 900000L));
		assertEquals("expired", handoff.poll(960001L));
		assertEquals("", handoff.poll(960002L));
	}
}
