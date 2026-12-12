package com.game.sts2launcher;

import android.content.Context;
import android.graphics.Canvas;
import android.graphics.Paint;
import android.graphics.Path;
import android.graphics.PathMeasure;
import android.graphics.RadialGradient;
import android.graphics.Shader;
import android.graphics.Typeface;
import android.graphics.drawable.Drawable;
import android.view.View;

import java.util.Objects;

final class AndroidBootIdentityView extends View {
	private final Drawable godotMark;
	private final Drawable key;
	private final Drawable emblem;
	private final Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
	private final Paint title = new Paint(Paint.ANTI_ALIAS_FLAG);
	private final Paint subtitle = new Paint(Paint.ANTI_ALIAS_FLAG);
	private final Paint halo = new Paint();
	private final PathMeasure cloud;
	private final Path trace = new Path();
	private final String wordmark;
	private AndroidBootSequence.Frame frame = AndroidBootSequence.frameAt(0);
	private float unit;
	private int targetX, targetY, targetSize;

	AndroidBootIdentityView(Context context) {
		super(context);
		godotMark = Objects.requireNonNull(context.getDrawable(R.drawable.godot_boot_mark)).mutate();
		key = Objects.requireNonNull(context.getDrawable(R.drawable.sts2_boot_mark_orange)).mutate();
		emblem = Objects.requireNonNull(context.getDrawable(R.drawable.sts2_boot_mark_full)).mutate();
		key.setBounds(-60, -60, 60, 60);
		emblem.setBounds(-60, -60, 60, 60);
		// The cloud follows the same cubic outline as the 120-unit launcher vector.
		Path outline = new Path();
		outline.moveTo(-37, 17);
		outline.rCubicTo(-4.8f, 0, -8.7f, -4, -8.7f, -8.9f);
		outline.rCubicTo(0, -7.7f, 6.2f, -13.9f, 13.9f, -13.9f);
		outline.rCubicTo(2.4f, 0, 4.7f, 0.6f, 6.7f, 1.7f);
		outline.rCubicTo(1.5f, -10, 10.1f, -17.7f, 20.6f, -17.7f);
		outline.rCubicTo(11, 0, 20, 8.4f, 20.8f, 19.2f);
		outline.rCubicTo(1.8f, -0.8f, 3.9f, -1.2f, 6, -1.2f);
		outline.rCubicTo(8, 0, 14.4f, 6.5f, 14.4f, 14.5f);
		outline.rCubicTo(0, 1.9f, -0.4f, 3.8f, -1.1f, 5.4f);
		cloud = new PathMeasure(outline, false);
		halo.setShader(new RadialGradient(0, 0, 220, 0x35de8844, 0x00de8844, Shader.TileMode.CLAMP));
		wordmark = context.getString(R.string.sts2_boot_wordmark);
		title.setTextAlign(Paint.Align.CENTER);
		title.setTypeface(Typeface.create("serif", Typeface.BOLD));
		title.setTextSize(42);
		title.setColor(context.getColor(R.color.sts2_boot_wordmark));
		subtitle.setTextAlign(Paint.Align.CENTER);
		subtitle.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
		subtitle.setLetterSpacing(0.3f);
		subtitle.setTextSize(14);
		subtitle.setColor(0xffffdba1);
		setImportantForAccessibility(View.IMPORTANT_FOR_ACCESSIBILITY_NO);
	}

	void setGodotContainerSizePx(int size) {
		godotMark.setBounds(-size / 2, -size / 2, size / 2, size / 2);
	}

	void setHeaderTarget(int x, int y, int size) {
		targetX = x;
		targetY = y;
		targetSize = size;
	}

	void setFrame(AndroidBootSequence.Frame next) {
		frame = next;
		invalidate();
	}

	@Override
	protected void onSizeChanged(int w, int h, int oldW, int oldH) {
		float density = getResources().getDisplayMetrics().density;
		unit = Math.min(Math.min(w / 300f, h / 375f), density * (w / density >= 720 ? 1.08f : 1f));
	}

	@Override
	protected void onDraw(Canvas canvas) {
		float x = getWidth() * 0.5f;
		float y = getHeight() * 0.42f;
		if (frame.godot() > 0) {
			canvas.save();
			canvas.translate(x, getHeight() * 0.5f);
			godotMark.setAlpha(alpha(frame.godot()));
			godotMark.draw(canvas);
			canvas.restore();
		}
		if (frame.rings() > 0) {
			canvas.save();
			canvas.translate(x, y);
			canvas.scale(unit, unit);
			drawOrbit(canvas);
			drawWordmark(canvas);
			canvas.restore();
		}

		// An activity resize can invalidate the header bounds measured on the first frame.
		boolean valid = targetSize > 0 && targetX > 0 && targetX < getWidth() && targetY > 0 && targetY < getHeight();
		float travel = valid ? frame.flight() : 0;
		float scale = 1.26f * unit + (targetSize / 108f - 1.26f * unit) * travel;
		canvas.save();
		canvas.translate(x + (targetX - x) * travel, y + (targetY - y) * travel);
		canvas.scale(scale, scale);
		if (frame.key() >= 1) {
			emblem.draw(canvas);
		} else {
			trace.rewind();
			cloud.getSegment(0, cloud.getLength() * frame.cloud(), trace, true);
			paint.setStyle(Paint.Style.STROKE);
			paint.setStrokeWidth(3.2f);
			paint.setStrokeCap(Paint.Cap.ROUND);
			paint.setColor(0xff28dff0);
			canvas.drawPath(trace, paint);
			canvas.clipRect(-60, 60 - 120 * frame.key(), 60, 60);
			key.draw(canvas);
		}
		canvas.restore();
	}

	private void drawOrbit(Canvas canvas) {
		float opacity = frame.rings();
		halo.setAlpha(alpha(opacity));
		canvas.drawCircle(0, 0, 220, halo);
		paint.setColor(0xffffc67a);
		paint.setStyle(Paint.Style.STROKE);
		paint.setStrokeWidth(0.9f);
		paint.setAlpha(alpha(opacity * 0.65f));
		canvas.drawArc(-96, -96, 96, 96, 90, 360 * frame.ease(60, 870), false, paint);
		paint.setAlpha(alpha(opacity * 0.32f));
		canvas.drawCircle(0, 0, 89, paint);
		paint.setStyle(Paint.Style.FILL);
		paint.setAlpha(alpha(opacity));
		canvas.save();
		for (int i = 0; i < 8; i++) {
			float size = i % 2 == 0 ? 1 : 0.55f;
			canvas.drawOval(-2.5f * size, -96 - 9 * size, 2.5f * size, -96 + 9 * size, paint);
			canvas.rotate(45);
		}
		canvas.restore();
		for (int i = 0; i < 27; i++) {
			float p = (frame.ms - i * 29) / 1230f;
			if (p < 0 || p > 1) continue;
			float radius = 125 + (i * 53 % 110);
			float x = (float) Math.cos(i * 2.4) * radius;
			float y = (float) Math.sin(i * 2.4) * radius + 72 - p * (115 + i * 17 % 72);
			paint.setAlpha(alpha(opacity * (float) Math.sin(p * Math.PI)));
			canvas.drawCircle(x, y, 1 + (i % 3) * 0.45f, paint);
		}
		float spark = frame.ease(660, 820) * (1 - frame.ease(820, 1_160));
		paint.setAlpha(alpha(spark));
		canvas.drawOval(-2, -60 - spark * 19, 2, -60 + spark * 19, paint);
		canvas.drawOval(-spark * 17, -61.5f, spark * 17, -58.5f, paint);
	}

	private void drawWordmark(Canvas canvas) {
		float opacity = frame.wordmark();
		title.setAlpha(alpha(opacity));
		subtitle.setAlpha(alpha(opacity));
		float y = 157 + 12 * (1 - opacity);
		canvas.drawText("StS2", 0, y, title);
		canvas.drawText(wordmark, 0, y + 31, subtitle);
		paint.setAlpha(alpha(opacity * 0.7f));
		canvas.drawLine(-99, y + 26, -74, y + 26, paint);
		canvas.drawLine(74, y + 26, 99, y + 26, paint);
	}

	private static int alpha(float value) {
		return Math.round(value * 255);
	}
}
