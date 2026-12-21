package com.game.sts2launcher;

import java.io.File;

final class GameProcessHome {
	private GameProcessHome() {}

	// Android's default home can be /data. Mono maps ApplicationData to
	// $HOME/.config. Keep it outside both the save tree and Workshop packages.
	static File prepare(File privateRoot, boolean gameLaunch) {
		if (!gameLaunch || privateRoot == null) return null;
		File home = new File(privateRoot, "game-home");
		File config = new File(home, ".config");
		return (config.mkdirs() || config.isDirectory()) && config.canWrite() ? home : null;
	}
}
