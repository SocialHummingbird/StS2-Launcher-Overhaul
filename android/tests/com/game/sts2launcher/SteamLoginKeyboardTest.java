package com.game.sts2launcher;

import org.junit.Test;

import static org.junit.Assert.assertEquals;

public final class SteamLoginKeyboardTest {
	@Test
	public void keyboardPaddingOnlyCoversThePartStillOverlappingTheScrollView() {
		assertEquals(889, SteamLoginKeyboard.overlap(1848, 959));
		assertEquals(0, SteamLoginKeyboard.overlap(959, 959));
		assertEquals(0, SteamLoginKeyboard.overlap(912, 959));
		assertEquals(0, SteamLoginKeyboard.overlap(1848, 0));
	}

	@Test
	public void switchingBetweenVisibleFieldsDoesNotMoveTheForm() {
		assertEquals(0, SteamLoginKeyboard.scrollDelta(20, 923, 400, 528));
		assertEquals(0, SteamLoginKeyboard.scrollDelta(20, 923, 795, 923));
	}

	@Test
	public void onlyTheClippedPartOfTheFieldScrollsIntoView() {
		assertEquals(40, SteamLoginKeyboard.scrollDelta(20, 923, 835, 963));
		assertEquals(-12, SteamLoginKeyboard.scrollDelta(20, 923, 8, 136));
		assertEquals(0, SteamLoginKeyboard.scrollDelta(20, 0, 835, 963));
	}
}
