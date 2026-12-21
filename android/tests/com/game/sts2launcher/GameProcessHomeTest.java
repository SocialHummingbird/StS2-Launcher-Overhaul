package com.game.sts2launcher;

import java.io.File;
import java.io.IOException;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

import static org.junit.Assert.*;

public class GameProcessHomeTest {
	@Rule public final TemporaryFolder temporary = new TemporaryFolder();

	@Test public void onlyGameStartupCreatesAHomeOutsideTheSyncedFiles() throws IOException {
		File privateRoot = temporary.newFolder("no_backup");
		assertNull(GameProcessHome.prepare(privateRoot, false));
		assertEquals(0, privateRoot.list().length);
		File first = GameProcessHome.prepare(privateRoot, true);
		assertEquals(privateRoot, first.getParentFile());
		File settings = new File(first, ".config");
		assertTrue(settings.isDirectory());
		File existing = new File(settings, "test-setting");
		assertTrue(existing.createNewFile());
		assertEquals(first, GameProcessHome.prepare(privateRoot, true));
		assertTrue(existing.isFile());
	}

	@Test public void unavailableStorageLeavesTheEnvironmentAlone() throws IOException {
		assertNull(GameProcessHome.prepare(null, true));
		assertNull(GameProcessHome.prepare(temporary.newFile("blocked"), true));
	}
}
