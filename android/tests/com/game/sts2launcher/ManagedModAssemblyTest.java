package com.game.sts2launcher;

import static com.game.sts2launcher.AndroidAssemblyBootstrapper.shouldCopyGameAssemblyFile;
import java.util.Set;
import org.junit.Test;
import static org.junit.Assert.*;

public final class ManagedModAssemblyTest {
    @Test public void stagesManagedGraphicsReferencesFromSelectedGame() {
        for (String file : new String[] { "Vortice.DXGI.dll", "Vortice.DirectX.dll",
                "Vortice.Mathematics.dll", "SharpGen.Runtime.dll", "SharpGen.Runtime.COM.dll" }) {
            assertTrue(file, shouldCopyGameAssemblyFile(file, Set.of()));
            assertFalse(file, shouldCopyGameAssemblyFile(file, Set.of(file)));
        }
    }

    @Test public void stillExcludesWindowsRuntimeBinaries() {
        for (String file : new String[] { "steam_api64.dll", "hostfxr.dll", "coreclr.dll",
                "clrjit.dll", "System.IO.Compression.Native.dll", "createdump.exe" })
            assertFalse(file, shouldCopyGameAssemblyFile(file, Set.of()));
    }
}
