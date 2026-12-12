package com.game.sts2launcher;

import java.io.File;
import java.nio.file.Files;
import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

import static org.junit.Assert.*;

public final class AndroidStartupTimelineTest {
    @Rule public TemporaryFolder directory = new TemporaryFolder();

    @Test public void rotateOnlyOnStandaloneStartup() throws Exception {
        File current = directory.newFile("last_startup_timeline.txt");
        File previous = new File(directory.getRoot(), "previous_startup_timeline.txt");
        Files.write(current.toPath(), "launcher requested Play".getBytes(java.nio.charset.StandardCharsets.UTF_8));
        LauncherActivity.beginStartupTimeline(directory.getRoot(), true);
        assertFalse(previous.exists());
        assertEquals("launcher requested Play", new String(Files.readAllBytes(current.toPath()), java.nio.charset.StandardCharsets.UTF_8));

        LauncherActivity.beginStartupTimeline(directory.getRoot(), false);
        assertFalse(current.exists());
        assertEquals("launcher requested Play", new String(Files.readAllBytes(previous.toPath()), java.nio.charset.StandardCharsets.UTF_8));
    }
}
