package com.game.sts2launcher;

import android.app.Activity;
import android.content.Intent;
import android.graphics.Color;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.SystemClock;
import android.util.Log;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.view.ViewTreeObserver;
import android.widget.FrameLayout;
import android.widget.ImageView;

import java.io.File;
import java.io.FileOutputStream;
import java.util.concurrent.Executor;
import java.util.concurrent.Executors;

import androidx.core.splashscreen.SplashScreen;

public class LauncherActivity extends Activity {
	private static final String TAG = "STS2Mobile";
	private static final String LAST_STARTUP_CONTEXT_FILE = "last_startup_context.txt";
	private static final String LAST_STARTUP_TIMELINE_FILE = "last_startup_timeline.txt";
	private static AndroidPreparedGameFiles preparedGameFiles;
	// Serialize cache promotion even if a routing activity is recreated during preparation.
	private static final Executor PREPARATION_WORKER = Executors.newSingleThreadExecutor(action -> {
		Thread thread = new Thread(action, "STS2-startup-preparation");
		thread.setDaemon(true);
		return thread;
	});
	private final Handler mainHandler = new Handler(Looper.getMainLooper());
	private final AndroidStartupPreparation<PreparedRoute> startupPreparation =
		new AndroidStartupPreparation<>(PREPARATION_WORKER, mainHandler::post, this::completeStartupRouting);
	private final AndroidStartupRouteGate routeGate =
		new AndroidStartupRouteGate();
	private final Runnable startupRouting = this::routeStartup;
	private View routingPlaceholder;
	private ViewTreeObserver.OnPreDrawListener startupRoutingPreDrawListener;
	private String handoffActivityLifecycle = "initializing";

	@Override
	protected void onCreate(Bundle savedInstanceState) {
		SplashScreen.installSplashScreen(this);
		super.onCreate(savedInstanceState);
		handoffActivityLifecycle = "created";
		routingPlaceholder = createRoutingPlaceholder();
		setContentView(routingPlaceholder);
		scheduleStartupRoutingAfterFirstFrame();
	}

	@Override
	protected void onDestroy() {
		handoffActivityLifecycle = "destroyed";
		startupPreparation.onDestroy();
		removeStartupRoutingPreDrawListener();
		if (routingPlaceholder != null) {
			routingPlaceholder.removeCallbacks(startupRouting);
			routingPlaceholder = null;
		}
		super.onDestroy();
	}

	@Override
	protected void onStart() {
		super.onStart();
		handoffActivityLifecycle = "started";
	}

	@Override
	protected void onResume() {
		super.onResume();
		handoffActivityLifecycle = "resumed";
		startupPreparation.onResume();
	}

	@Override
	protected void onPause() {
		handoffActivityLifecycle = "paused";
		startupPreparation.onPause();
		super.onPause();
	}

	@Override
	protected void onStop() {
		handoffActivityLifecycle = "stopped";
		super.onStop();
	}

	@Override
	public void onWindowFocusChanged(boolean hasFocus) {
		super.onWindowFocusChanged(hasFocus);
		if (!hasPendingGameLaunchRequest()) {
			return;
		}
		AndroidHandoffDiagnostics.record(
			getFilesDir(),
			hasFocus
				? AndroidHandoffEvent.WINDOW_FOCUS_GAINED
				: AndroidHandoffEvent.WINDOW_FOCUS_LOST,
			"",
			handoffActivityLifecycle,
			Boolean.toString(hasFocus),
			"true",
			"native_routing"
		);
	}

	private void scheduleStartupRoutingAfterFirstFrame() {
		View placeholder = routingPlaceholder;
		if (placeholder == null) {
			return;
		}

		startupRoutingPreDrawListener =
			new ViewTreeObserver.OnPreDrawListener() {
				@Override
				public boolean onPreDraw() {
					removeStartupRoutingPreDrawListener();
					View currentPlaceholder = routingPlaceholder;
					if (currentPlaceholder != null) {
						// Submit the mark before dispatching preparation to the worker.
						currentPlaceholder.postOnAnimation(startupRouting);
					}
					return true;
				}
			};
		placeholder
			.getViewTreeObserver()
			.addOnPreDrawListener(startupRoutingPreDrawListener);
	}

	private void removeStartupRoutingPreDrawListener() {
		View placeholder = routingPlaceholder;
		ViewTreeObserver.OnPreDrawListener listener =
			startupRoutingPreDrawListener;
		startupRoutingPreDrawListener = null;
		if (placeholder == null || listener == null) {
			return;
		}

		ViewTreeObserver observer = placeholder.getViewTreeObserver();
		if (observer.isAlive()) {
			observer.removeOnPreDrawListener(listener);
		}
	}

	private void routeStartup() {
		boolean nativeRecoveryRequest = consumeNativeRecoveryRequest();
		boolean pendingGameLaunch =
			!nativeRecoveryRequest && hasPendingGameLaunchRequest();
		startupPreparation.start(() -> {
			try {
				return prepareStartupRouting(pendingGameLaunch);
			} catch (RuntimeException error) {
				Log.e(TAG, "Native startup preparation failed", error);
				return new PreparedRoute(NativeFallbackActivity.class,
					AndroidAssemblyBootstrapper.Result.failure(Log.getStackTraceString(error)),
					pendingGameLaunch, "bootstrap_failed", null);
			}
		});
	}

	// Only accessed by the serial preparation worker. Activity recreation is still the same launch.
	private static boolean timelineStarted;

	static void beginStartupTimeline(File directory, boolean pendingGameLaunch) {
		if (pendingGameLaunch) return;
		File current = new File(directory, LAST_STARTUP_TIMELINE_FILE);
		if (current.isFile() && !current.renameTo(new File(directory, "previous_startup_timeline.txt"))) {
			Log.w(TAG, "Unable to rotate startup timeline");
		}
	}

	private PreparedRoute prepareStartupRouting(boolean pendingGameLaunch) {
		if (!timelineStarted) {
			timelineStarted = true;
			beginStartupTimeline(getFilesDir(), pendingGameLaunch);
		}
		recordStartupPhase("native launcher activity onCreate", "pendingGameLaunch=" + pendingGameLaunch);

		if (shouldUseNativeX86Fallback()) {
			return new PreparedRoute(NativeFallbackActivity.class, null, pendingGameLaunch, "native_fallback", null);
		}

		String selectedBranch = readSelectedBranch();
		File gameDirectory = SteamBranchInfo.gameDirectory(getFilesDir(), selectedBranch);
		AndroidAssemblyBootstrapper assemblyBootstrapper =
			new AndroidAssemblyBootstrapper(
				this,
				gameDirectory,
				selectedBranch,
				pendingGameLaunch,
				this::recordStartupPhase
			);
		AndroidPreparedGameFiles gameFiles = null;
		if (pendingGameLaunch) {
			recordStartupPhase("native game file validation", "Hashing selected game files off the UI thread");
			gameFiles = AndroidPreparedGameFiles.prepare(gameDirectory, selectedBranch, isX86Runtime());
			recordStartupPhase("native game file validation complete", "Selected game file snapshot prepared");
		}
		AndroidAssemblyBootstrapper.Result assemblyResult = assemblyBootstrapper.prepare(gameFiles);
		return assemblyResult.isSuccess()
			? new PreparedRoute(GodotApp.class, null, pendingGameLaunch, "bootstrap_accepted", gameFiles)
			: new PreparedRoute(NativeFallbackActivity.class, assemblyResult, pendingGameLaunch, "bootstrap_failed", null);
	}

	private void completeStartupRouting(PreparedRoute prepared) {
		if (isFinishing() || isDestroyed()) {
			return;
		}
		if (prepared.pendingGameLaunch) {
			AndroidHandoffDiagnostics.record(
				getFilesDir(),
				prepared.target == GodotApp.class
					? AndroidHandoffEvent.NATIVE_BOOTSTRAP_ACCEPTED
					: AndroidHandoffEvent.HANDOFF_FAILED,
				"",
				handoffActivityLifecycle,
				Boolean.toString(hasWindowFocus()),
				"true",
				prepared.readiness
			);
		}

		preparedGameFiles = prepared.gameFiles;
		routeOnce(prepared.target, prepared.failure);
	}

	static AndroidPreparedGameFiles takePreparedGameFiles() {
		AndroidPreparedGameFiles result = preparedGameFiles;
		preparedGameFiles = null;
		return result;
	}

	private static final class PreparedRoute {
		final Class<?> target;
		final AndroidAssemblyBootstrapper.Result failure;
		final boolean pendingGameLaunch;
		final String readiness;
		final AndroidPreparedGameFiles gameFiles;

		PreparedRoute(Class<?> target, AndroidAssemblyBootstrapper.Result failure,
			boolean pendingGameLaunch, String readiness, AndroidPreparedGameFiles gameFiles) {
			this.target = target;
			this.failure = failure;
			this.pendingGameLaunch = pendingGameLaunch;
			this.readiness = readiness;
			this.gameFiles = gameFiles;
		}
	}

	private View createRoutingPlaceholder() {
		FrameLayout root = new FrameLayout(this);
		root.setBackgroundColor(Color.rgb(14, 20, 29));
		root.setLayoutParams(new ViewGroup.LayoutParams(
			ViewGroup.LayoutParams.MATCH_PARENT,
			ViewGroup.LayoutParams.MATCH_PARENT
		));

		ImageView mark = new ImageView(this);
		mark.setImageResource(R.drawable.godot_boot_mark);
		mark.setScaleType(ImageView.ScaleType.CENTER_INSIDE);
		int size = Math.round(
			144 * getResources().getDisplayMetrics().density
		);
		FrameLayout.LayoutParams markParameters =
			new FrameLayout.LayoutParams(size, size, Gravity.CENTER);
		root.addView(mark, markParameters);
		return root;
	}

	private void routeOnce(
		Class<?> target,
		AndroidAssemblyBootstrapper.Result assemblyFailure
	) {
		if (!routeGate.tryClaim()) {
			Log.e(TAG, "Ignoring duplicate native startup route to " + target.getSimpleName());
			recordStartupPhase("native duplicate route blocked", target.getSimpleName());
			return;
		}

		recordStartupPhase("native route selected", target.getSimpleName());
		Intent intent = new Intent(this, target);
		Intent sourceIntent = getIntent();
		if (sourceIntent != null && sourceIntent.getExtras() != null) {
			intent.putExtras(sourceIntent);
		}
		attachAssemblyFailure(intent, assemblyFailure);
		intent.addFlags(Intent.FLAG_ACTIVITY_NO_ANIMATION);
		startActivity(intent);
		recordStartupPhase("native route started", target.getSimpleName());
		finish();
	}

	private void attachAssemblyFailure(
		Intent intent,
		AndroidAssemblyBootstrapper.Result assemblyFailure
	) {
		if (
			intent == null
				|| assemblyFailure == null
				|| assemblyFailure.isSuccess()
		) {
			return;
		}
		intent.putExtra(
			NativeFallbackActivity.EXTRA_REASON_TITLE,
			assemblyFailure.title()
		);
		intent.putExtra(
			NativeFallbackActivity.EXTRA_REASON_MESSAGE,
			assemblyFailure.message()
		);
		intent.putExtra(
			NativeFallbackActivity.EXTRA_REASON_DIAGNOSTICS,
			assemblyFailure.diagnostics()
		);
	}

	private void recordStartupPhase(String phase, String detail) {
		String safePhase = sanitizeStartupMarkerValue(phase);
		String safeDetail = sanitizeStartupMarkerValue(detail);
		long elapsedMs = SystemClock.elapsedRealtime();
		long utcMillis = System.currentTimeMillis();
		String context =
			"StS2 Launcher native launcher routing context\n" +
			"UTC millis: " + utcMillis + "\n" +
			"Elapsed realtime ms: " + elapsedMs + "\n" +
			"Phase: " + safePhase + "\n" +
			"Detail: " + safeDetail + "\n" +
			"Package: " + getPackageName() + "\n" +
			"Version: " + BuildConfig.VERSION_NAME + " (" + BuildConfig.VERSION_CODE + ")\n" +
			"Selected branch: " + readSelectedBranch() + "\n";
		writeInternalTextFile(LAST_STARTUP_CONTEXT_FILE, context);
		appendInternalTextFile(
			LAST_STARTUP_TIMELINE_FILE,
			utcMillis + "\telapsedRealtimeMs=" + elapsedMs + "\tphase=" + safePhase + "\tdetail=" + safeDetail + "\n"
		);
		Log.i(TAG, "Native startup phase: elapsedRealtimeMs=" + elapsedMs + " phase=" + safePhase + " detail=" + safeDetail);
	}

	private String sanitizeStartupMarkerValue(String value) {
		if (value == null || value.trim().isEmpty()) {
			return "<none>";
		}
		return value.replace('\r', ' ').replace('\n', ' ').trim();
	}

	private void writeInternalTextFile(String name, String text) {
		try (FileOutputStream out = new FileOutputStream(new File(getFilesDir(), name))) {
			out.write(text.getBytes("UTF-8"));
		} catch (Exception e) {
			Log.w(TAG, "Failed to write " + name, e);
		}
	}

	private void appendInternalTextFile(String name, String text) {
		try (FileOutputStream out = new FileOutputStream(new File(getFilesDir(), name), true)) {
			out.write(text.getBytes("UTF-8"));
		} catch (Exception e) {
			Log.w(TAG, "Failed to append " + name, e);
		}
	}

	private boolean shouldUseNativeX86Fallback() {
		boolean fallback = isX86Runtime();
		if (fallback) {
			Log.w(TAG, "Routing to native x86 fallback; Godot/.NET runtime crashes Android x86 emulator.");
		}
		return fallback;
	}

	private boolean hasPendingGameLaunchRequest() {
		return AndroidPendingLaunchStateAdapter.hasPendingGameLaunch(
			this,
			getIntent()
		);
	}

	private boolean consumeNativeRecoveryRequest() {
		Intent intent = getIntent();
		if (
			intent == null
				|| !intent.getBooleanExtra(
					AndroidPendingLaunchState.NATIVE_RECOVERY_INTENT_EXTRA,
					false
				)
		) {
			return false;
		}

		intent.removeExtra(
			AndroidPendingLaunchState.NATIVE_RECOVERY_INTENT_EXTRA
		);
		AndroidPendingLaunchState.ClearResult clearedState =
			AndroidPendingLaunchStateAdapter.clearForRecovery(this, intent);
		String detail = clearedState.summary();
		Log.i(
			TAG,
			"Consumed native fallback recovery before startup routing: "
				+ detail
		);
		recordStartupPhase("native recovery state cleared", detail);
		return true;
	}

	private boolean isX86Runtime() {
		for (String abi : android.os.Build.SUPPORTED_ABIS) {
			if (abi != null && abi.contains("x86")) {
				return true;
			}
		}
		return false;
	}

	private String readSelectedBranch() {
		File branchFile = LauncherArtifactLayout.selectedBranchFile(getFilesDir());
		if (!branchFile.exists() || !branchFile.isFile()) {
			return "public";
		}
		try (java.io.FileInputStream in = new java.io.FileInputStream(branchFile);
				java.io.ByteArrayOutputStream out = new java.io.ByteArrayOutputStream()) {
			byte[] buffer = new byte[128];
			int read;
			while ((read = in.read(buffer)) > 0) {
				out.write(buffer, 0, read);
			}
			String branch = out.toString("UTF-8").trim();
			return branch.isEmpty() ? "public" : branch;
		} catch (Exception e) {
			Log.w(TAG, "Could not read selected game branch", e);
			return "public";
		}
	}

}
