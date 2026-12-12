package com.game.sts2launcher;

import java.io.File;
import org.junit.Test;
import static org.junit.Assert.*;

public final class SteamBranchInfoTest {
    @Test public void installMarkerAcceptsBothOwnerAliasesButKeepsTheSlotAndProfile() {
        File owner = new File("/data/user/0/com.example/files");
        String legacy = "/data/data/com.example/files/game_versions/beta";
        assertTrue(SteamBranchInfo.matchesInstallDirectory(owner, "beta", "com.example", legacy + "/"));
        assertTrue(SteamBranchInfo.matchesInstallDirectory(new File("/data/data/com.example/files"),
            "beta", "com.example", "/data/user/0/com.example/files/game_versions/beta"));
        assertFalse(SteamBranchInfo.matchesInstallDirectory(owner, "public", "com.example", legacy));
        assertFalse(SteamBranchInfo.matchesInstallDirectory(owner, "beta", "com.example",
            "/data/data/com.example.other/files/game_versions/beta"));
        assertFalse(SteamBranchInfo.matchesInstallDirectory(new File("/data/user/10/com.example/files"),
            "beta", "com.example", legacy));
    }
}
