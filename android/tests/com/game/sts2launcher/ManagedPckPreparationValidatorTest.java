package com.game.sts2launcher;

import static org.junit.Assert.assertArrayEquals;
import static org.junit.Assert.assertEquals;
import static org.junit.Assert.assertFalse;
import static org.junit.Assert.assertTrue;

import org.junit.Rule;
import org.junit.Test;
import org.junit.rules.TemporaryFolder;

import java.io.File;
import java.nio.ByteBuffer;
import java.nio.ByteOrder;
import java.nio.charset.StandardCharsets;
import java.nio.file.Files;
import java.nio.file.attribute.FileTime;
import java.util.LinkedHashMap;
import java.util.Map;

public final class ManagedPckPreparationValidatorTest {
	@Rule public final TemporaryFolder directory = new TemporaryFolder();

	private static final String FMOD_PROJECT_SETTING =
		"FmodManager=\"*res://addons/fmod/FmodManager.gd\"";
	private static final String DISABLED_FMOD_PROJECT_SETTING =
		";modManager=\"*res://addons/fmod/FmodManager.gd\"";
	private static final String FMOD_BINARY_AUTOLOAD = "autoload/FmodManager";
	private static final String DISABLED_FMOD_BINARY_AUTOLOAD =
		"disabled/FmodManager";
	private static final String FMOD_EXTENSION =
		"res://addons/fmod/fmod.gdextension";
	private static final String[] FMOD_SCENE_SETTINGS = new String[] {
		"[ext_resource type=\"Script\" uid=\"uid://c6blhu0io0iwp\" path=\"res://src/gdscript/audio_manager_proxy.gd\" id=\"3_xfu11\"]",
		"[node name=\"FmodBankLoader\" type=\"FmodBankLoader\" parent=\".\"]",
		"bank_paths = [\"res://banks/desktop/Master.strings.bank\", \"res://banks/desktop/Master.bank\", \"res://banks/desktop/sfx.bank\", \"res://banks/desktop/temp_sfx.bank\", \"res://banks/desktop/ambience.bank\"]",
		"script = ExtResource(\"3_xfu11\")",
		"[node name=\"FmodListener2D\" type=\"FmodListener2D\" parent=\"AudioManager\"]",
	};

	@Test
	public void checksPreparationForTheSelectedArchitecture() throws Exception {
		ManagedPckPreparationValidator.Result arm64 = inspect(arm64Entries(), false);
		assertTrue(arm64.problem(), arm64.isValid());
		ManagedPckPreparationValidator.Result x86 = inspect(x86Entries(), true);
		assertTrue(x86.problem(), x86.isValid());
		assertFalse(inspect(x86Entries(), false).isValid());
	}

	@Test
	public void staleArm64PreparationWithDisabledFmodManagerIsRejected() throws Exception {
		Map<String, byte[]> textStateEntries = arm64Entries();
		textStateEntries.put("project.godot", bytes(DISABLED_FMOD_PROJECT_SETTING));
		ManagedPckPreparationValidator.Result textState = inspect(textStateEntries, false);
		assertFalse(textState.isValid());
		assertTrue(textState.problem(), textState.problem().contains("project.godot"));

		Map<String, byte[]> binaryStateEntries = arm64Entries();
		binaryStateEntries.put("project.binary", bytes(DISABLED_FMOD_BINARY_AUTOLOAD));
		ManagedPckPreparationValidator.Result binaryState = inspect(binaryStateEntries, false);
		assertFalse(binaryState.isValid());
		assertTrue(binaryState.problem(), binaryState.problem().contains("project.binary"));
		assertTrue(binaryState.problem(), binaryState.problem().contains("FmodManager"));
	}

	@Test
	public void recognizedPresentProjectGodotIsAccepted() throws Exception {
		Map<String, byte[]> arm64 = arm64Entries();
		arm64.put("project.godot", bytes(FMOD_PROJECT_SETTING));
		ManagedPckPreparationValidator.Result arm64Result = inspect(arm64, false);
		assertTrue(arm64Result.problem(), arm64Result.isValid());

		Map<String, byte[]> x86 = x86Entries();
		x86.put("project.godot", bytes(DISABLED_FMOD_PROJECT_SETTING));
		ManagedPckPreparationValidator.Result x86Result = inspect(x86, true);
		assertTrue(x86Result.problem(), x86Result.isValid());
	}

	@Test
	public void missingProductionEntryIsRejected() throws Exception {
		for (String required : new String[] {
			"project.binary",
			".godot/extension_list.cfg",
			"scenes/game.tscn",
		}) {
			Map<String, byte[]> entries = arm64Entries();
			entries.remove(required);
			ManagedPckPreparationValidator.Result result = inspect(entries, false);
			assertFalse(result.isValid());
			assertTrue(result.problem(), result.problem().contains(required));
		}
	}

	@Test
	public void unrecognizedPresentProjectGodotIsRejected() throws Exception {
		Map<String, byte[]> entries = arm64Entries();
		entries.put(
			"project.godot",
			bytes("FmodManager=\"*res://addons/fmod/unknown.gd\"")
		);
		ManagedPckPreparationValidator.Result result = inspect(entries, false);
		assertFalse(result.isValid());
		assertTrue(
			result.problem(),
			result.problem().contains("project.godot")
		);
	}

	private ManagedPckPreparationValidator.Result inspect(Map<String, byte[]> entries, boolean x86) throws Exception {
		File pck = directory.newFile();
		byte[] original = pckBytes(entries);
		Files.write(pck.toPath(), original);
		FileTime modified = Files.getLastModifiedTime(pck.toPath());

		ManagedPckPreparationValidator.Result result = ManagedPckPreparationValidator.inspect(pck, x86);
		assertArrayEquals(original, Files.readAllBytes(pck.toPath()));
		assertEquals(modified, Files.getLastModifiedTime(pck.toPath()));
		return result;
	}

	static Map<String, byte[]> arm64Entries() {
		Map<String, byte[]> entries = new LinkedHashMap<>();
		entries.put("project.binary", bytes(FMOD_BINARY_AUTOLOAD));
		entries.put(".godot/extension_list.cfg", bytes(FMOD_EXTENSION));
		entries.put("scenes/game.tscn", bytes(String.join("\n", FMOD_SCENE_SETTINGS)));
		return entries;
	}

	private static Map<String, byte[]> x86Entries() {
		Map<String, byte[]> entries = new LinkedHashMap<>();
		entries.put("project.binary", bytes(DISABLED_FMOD_BINARY_AUTOLOAD));
		entries.put(".godot/extension_list.cfg", bytes(FMOD_EXTENSION));
		String[] disabledSceneSettings = new String[FMOD_SCENE_SETTINGS.length];
		for (int index = 0; index < FMOD_SCENE_SETTINGS.length; index++) {
			disabledSceneSettings[index] = ";" + FMOD_SCENE_SETTINGS[index].substring(1);
		}
		entries.put("scenes/game.tscn", bytes(String.join("\n", disabledSceneSettings)));
		return entries;
	}

	static byte[] pckBytes(Map<String, byte[]> entries) {
		int directoryBytes = 4;
		for (Map.Entry<String, byte[]> entry : entries.entrySet()) {
			directoryBytes += 4
				+ entry.getKey().getBytes(StandardCharsets.UTF_8).length
				+ 8 + 8 + 16 + 4;
		}
		int contentOffset = 104 + directoryBytes;
		int totalBytes = contentOffset;
		for (byte[] content : entries.values()) {
			totalBytes += content.length;
		}

		ByteBuffer pck = ByteBuffer.allocate(totalBytes).order(ByteOrder.LITTLE_ENDIAN);
		pck.putInt(0x43504447);
		pck.putInt(3); // format version
		pck.putInt(4);
		pck.putInt(5);
		pck.putInt(0);
		pck.putInt(0); // absolute offsets
		pck.putLong(0);
		pck.putLong(104);
		for (int index = 0; index < 16; index++) {
			pck.putInt(0);
		}

		pck.putInt(entries.size());
		int nextContentOffset = contentOffset;
		for (Map.Entry<String, byte[]> entry : entries.entrySet()) {
			byte[] path = entry.getKey().getBytes(StandardCharsets.UTF_8);
			byte[] content = entry.getValue();
			pck.putInt(path.length);
			pck.put(path);
			pck.putLong(nextContentOffset);
			pck.putLong(content.length);
			pck.put(new byte[16]);
			pck.putInt(0);
			nextContentOffset += content.length;
		}
		for (byte[] content : entries.values()) {
			pck.put(content);
		}
		return pck.array();
	}

	private static byte[] bytes(String value) {
		return value.getBytes(StandardCharsets.UTF_8);
	}
}
