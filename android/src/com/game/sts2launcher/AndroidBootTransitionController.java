package com.game.sts2launcher;

import android.animation.Animator;
import android.animation.AnimatorListenerAdapter;
import android.animation.AnimatorSet;
import android.animation.ValueAnimator;
import android.app.Activity;
import android.os.Build;
import android.os.Handler;
import android.os.Looper;
import android.provider.Settings;
import android.util.Log;
import android.view.View;
import android.view.ViewGroup;
import android.view.animation.LinearInterpolator;
import android.view.inputmethod.InputMethodManager;
import android.widget.FrameLayout;

final class AndroidBootTransitionController {
	private static final String TAG = "STS2Mobile";
	private static final long WATCHDOG_MS = 30_000L;
	private static final int ROUTING_MARK_DP = 144;
	private static boolean processTransitionConsumed;

	interface TimelineLogger {
		void record(String phase, String detail);
	}

	private final Activity activity;
	private final TimelineLogger logger;
	private final Handler mainHandler = new Handler(Looper.getMainLooper());
	private final AndroidBootTransitionPolicy.Decision decision;
	private final AndroidBootTransitionPolicy.ReadinessGate readinessGate =
		new AndroidBootTransitionPolicy.ReadinessGate();
	private final boolean reducedMotion;
	private final Runnable presentationCleanup;
	private final Runnable watchdog = this::handleWatchdog;

	private FrameLayout overlay;
	private AndroidBootIdentityView identityView;
	private AnimatorSet animation;
	private AndroidBootSequence.Phase activeSequencePhase;
	private int markX;
	private int markY;
	private int markSize;
	private boolean destroyed;
	private boolean launcherReadyLogged;
	private boolean presentationCleanupNotified;

	static AndroidBootTransitionController create(
		Activity activity,
		boolean pendingNormalLaunch,
		boolean pendingSafeLaunch,
		boolean explicitSkip,
		Runnable presentationCleanup,
		TimelineLogger logger
	) {
		AndroidBootTransitionPolicy.Decision decision;
		synchronized (AndroidBootTransitionController.class) {
			decision = AndroidBootTransitionPolicy.resolve(
				pendingNormalLaunch,
				pendingSafeLaunch,
				explicitSkip,
				processTransitionConsumed
			);
			if (decision.shouldPlay()) {
				processTransitionConsumed = true;
			}
		}

		return new AndroidBootTransitionController(
			activity,
			decision,
			logger,
			presentationCleanup
		);
	}

	private AndroidBootTransitionController(
		Activity activity,
		AndroidBootTransitionPolicy.Decision decision,
		TimelineLogger logger,
		Runnable presentationCleanup
	) {
		this.activity = activity;
		this.decision = decision;
		this.logger = logger;
		this.presentationCleanup = presentationCleanup;
		this.reducedMotion = detectReducedMotion(activity);
	}

	boolean isPresenting() {
		return overlay != null;
	}

	// LauncherActivity owns the system splash. GodotApp can open without a splash exit callback.
	void attachToWindow() {
		if (!decision.shouldPlay()) {
			logger.record("boot transition skipped", decision.reason());
			return;
		}

		logger.record(
			"boot transition installed",
			"policy=" + decision.reason() + "; reducedMotion=" + reducedMotion
		);
		if (reducedMotion) {
			logger.record("boot transition reduced-motion", "directFadeMs=200");
		}
		try {
			attachOverlay();
		} catch (RuntimeException error) {
			mainHandler.removeCallbacks(watchdog);
			removeOverlay();
			notifyPresentationCleanup();
			Log.e(TAG, "Boot transition overlay installation failed", error);
			logger.record("boot transition skipped", "overlay-install-failed:" + error.getClass().getSimpleName());
		}
	}

	void notifyLauncherReady(int x, int y, int size) {
		mainHandler.post(() -> {
			if (destroyed || launcherReadyLogged) {
				return;
			}
			launcherReadyLogged = true;
			markX = x;
			markY = y;
			markSize = size;
			suppressInputMethod();
			logger.record(
				"boot transition launcher-ready",
				decision.shouldPlay() ? "readiness cached or consumed" : "transition inactive"
			);
			if (decision.shouldPlay()
				&& readinessGate.onLauncherReady() == AndroidBootTransitionPolicy.Event.START) {
				startAnimation();
			}
		});
	}

	void destroy() {
		destroyed = true;
		mainHandler.removeCallbacks(watchdog);
		cancelAnimation();
		removeOverlay();
	}

	private void attachOverlay() {
		if (destroyed || readinessGate.isTerminal() || overlay != null) {
			return;
		}

		overlay = new FrameLayout(activity);
		overlay.setBackgroundColor(activity.getColor(R.color.sts2_launch_background));
		overlay.setClickable(true);
		overlay.setFocusable(true);
		overlay.setFocusableInTouchMode(true);
		overlay.setContentDescription("Skip intro");
		overlay.setOnClickListener(view -> {
			if (animation != null) {
				cancelAnimation();
				completeAnimation("skipped-by-tap");
			}
		});
		overlay.setElevation(1000.0f);

		identityView = new AndroidBootIdentityView(activity);
		identityView.setGodotContainerSizePx(Math.round(
			ROUTING_MARK_DP * activity.getResources().getDisplayMetrics().density
		));
		overlay.addView(
			identityView,
			new FrameLayout.LayoutParams(
				ViewGroup.LayoutParams.MATCH_PARENT,
				ViewGroup.LayoutParams.MATCH_PARENT
			)
		);

		ViewGroup decor = (ViewGroup) activity.getWindow().getDecorView();
		decor.addView(
			overlay,
			new ViewGroup.LayoutParams(
				ViewGroup.LayoutParams.MATCH_PARENT,
				ViewGroup.LayoutParams.MATCH_PARENT
			)
		);
		overlay.bringToFront();
		suppressInputMethod();
		mainHandler.post(this::suppressInputMethod);
		mainHandler.postDelayed(watchdog, WATCHDOG_MS);

		if (readinessGate.onOverlayAttached() == AndroidBootTransitionPolicy.Event.START) {
			startAnimation();
		}
	}

	private void startAnimation() {
		if (destroyed || overlay == null || animation != null) {
			return;
		}

		identityView.setHeaderTarget(markX, markY, markSize);
		animation = reducedMotion ? createReducedMotionAnimation() : createFullAnimation();
		animation.addListener(new AnimatorListenerAdapter() {
			@Override
			public void onAnimationEnd(Animator animator) {
				completeAnimation(reducedMotion
					? "reduced-motion; durationMs=" + AndroidBootSequence.REDUCED_MOTION_DURATION_MS
					: "full-sequence; durationMs=" + AndroidBootSequence.FULL_DURATION_MS);
			}
		});
		animation.start();
	}

	private AnimatorSet createReducedMotionAnimation() {
		ValueAnimator fade = ValueAnimator.ofInt(
			0,
			(int) AndroidBootSequence.REDUCED_MOTION_DURATION_MS
		);
		fade.setDuration(AndroidBootSequence.REDUCED_MOTION_DURATION_MS);
		fade.setInterpolator(new LinearInterpolator());
		fade.addUpdateListener(animator -> {
			if (overlay != null) {
				overlay.setAlpha(AndroidBootSequence.reducedMotionOverlayOpacity(
					(Integer) animator.getAnimatedValue()
				));
			}
		});
		AnimatorSet result = new AnimatorSet();
		result.play(fade);
		return result;
	}

	private AnimatorSet createFullAnimation() {
		activeSequencePhase = null;
		applySequenceFrame(AndroidBootSequence.frameAt(0L));
		ValueAnimator timeline = ValueAnimator.ofInt(0, (int) AndroidBootSequence.FULL_DURATION_MS);
		timeline.setDuration(AndroidBootSequence.FULL_DURATION_MS);
		timeline.setInterpolator(new LinearInterpolator());
		timeline.addUpdateListener(animator -> applySequenceFrame(
			AndroidBootSequence.frameAt((Integer) animator.getAnimatedValue())
		));
		AnimatorSet result = new AnimatorSet();
		result.play(timeline);
		return result;
	}

	private void applySequenceFrame(AndroidBootSequence.Frame frame) {
		if (identityView == null || overlay == null) {
			return;
		}
		if (activeSequencePhase != frame.phase()) {
			activeSequencePhase = frame.phase();
			logger.record(
				"boot transition phase",
				frame.phase().timelineName() + "; timelineMs=" + frame.phase().startMs()
			);
		}

		identityView.setFrame(frame);
		overlay.setAlpha(frame.overlayOpacity());
	}

	private void completeAnimation(String detail) {
		if (readinessGate.onCompleted() != AndroidBootTransitionPolicy.Event.COMPLETED) {
			return;
		}
		mainHandler.removeCallbacks(watchdog);
		removeOverlay();
		notifyPresentationCleanup();
		animation = null;
		activeSequencePhase = null;
		logger.record("boot transition completed", detail);
	}

	private void handleWatchdog() {
		if (destroyed
			|| readinessGate.onTimeout() != AndroidBootTransitionPolicy.Event.TIMED_OUT) {
			return;
		}
		cancelAnimation();
		removeOverlay();
		notifyPresentationCleanup();
		logger.record("boot transition timeout", "watchdogMs=" + WATCHDOG_MS);
	}

	private void cancelAnimation() {
		if (animation == null) {
			return;
		}
		animation.removeAllListeners();
		animation.cancel();
		animation = null;
	}

	private void removeOverlay() {
		if (overlay != null) {
			ViewParentCompat.removeFromParent(overlay);
		}
		overlay = null;
		identityView = null;
		activeSequencePhase = null;
	}

	private void notifyPresentationCleanup() {
		if (presentationCleanupNotified || presentationCleanup == null) {
			return;
		}
		presentationCleanupNotified = true;
		presentationCleanup.run();
	}

	private void suppressInputMethod() {
		if (overlay == null) {
			return;
		}
		overlay.requestFocus();
		InputMethodManager inputMethodManager = activity.getSystemService(InputMethodManager.class);
		if (inputMethodManager != null && overlay.getWindowToken() != null) {
			inputMethodManager.hideSoftInputFromWindow(overlay.getWindowToken(), 0);
		}
	}

	private static boolean detectReducedMotion(Activity activity) {
		float animatorScale = 1.0f;
		try {
			animatorScale = Settings.Global.getFloat(
				activity.getContentResolver(),
				Settings.Global.ANIMATOR_DURATION_SCALE,
				1.0f
			);
		} catch (Exception ignored) {
			// ValueAnimator remains the authoritative fallback.
		}
		boolean animatorsEnabled = Build.VERSION.SDK_INT < Build.VERSION_CODES.O
			|| ValueAnimator.areAnimatorsEnabled();
		return AndroidBootTransitionPolicy.isReducedMotion(animatorScale, animatorsEnabled);
	}

	private static final class ViewParentCompat {
		private ViewParentCompat() {
		}

		static void removeFromParent(View view) {
			if (view.getParent() instanceof ViewGroup) {
				((ViewGroup) view.getParent()).removeView(view);
			}
		}
	}
}
