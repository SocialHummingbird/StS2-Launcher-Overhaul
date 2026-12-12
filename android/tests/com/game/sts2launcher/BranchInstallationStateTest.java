package com.game.sts2launcher;

import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import org.junit.Test;
import org.junit.Rule;

import org.junit.rules.TemporaryFolder;
import java.io.File;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;

public final class BranchInstallationStateTest {
	private static final String SHA256 =
		"0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

	@Rule public final TemporaryFolder directory = new TemporaryFolder();

	@Test
	public void missingCorruptOrStalePreparationRequiresAnUpdate() throws Exception {
		for (String evidence : new String[] {
			"",
			",\"pckPreparationVersion\":37",
			",\"pckPreparationVersion\":\"android-pck-v1\""
		}) {
			BranchInstallationState.Result result = inspect(evidence);
			String context = evidence + " -> " + result.summary();
			assertFalse(context, result.isReady());
			assertTrue(context, result.summary().contains("evidence is missing"));
			assertTrue(context, result.summary().contains("android-pck-v2"));
			assertTrue(context, result.summary().contains("Update selected version"));
		}
	}

	@Test
	public void currentManagedPckPreparationEvidenceIsAccepted() throws Exception {
		BranchInstallationState.Result result = inspect(",\"pckPreparationVersion\":\"android-pck-v2\"");
		assertTrue(result.summary(), result.isReady());
	}

	private BranchInstallationState.Result inspect(String preparationEvidence) throws Exception {
		File filesDirectory = directory.newFolder();
		File stateFile = LauncherArtifactLayout.installationStateFile(
			filesDirectory,
			"public"
		);
		Files.createDirectories(stateFile.getParentFile().toPath());
		String state = "{\"schemaVersion\":1,\"branch\":\"public\",\"status\":\"ready\""
			+ preparationEvidence
			+ ",\"gameIdentity\":{\"schemaVersion\":1,\"branch\":\"public\""
			+ ",\"installGeneration\":\"" + SHA256 + "\""
			+ ",\"pckSha256\":\"" + SHA256 + "\""
			+ ",\"sourceAssemblySha256\":\"" + SHA256 + "\"}}";
		Files.write(stateFile.toPath(), state.getBytes(StandardCharsets.UTF_8));
		return BranchInstallationState.inspect(filesDirectory, "public");
	}
}
