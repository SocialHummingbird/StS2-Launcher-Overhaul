using System;
using Godot;

namespace STS2Mobile.Launcher;

internal readonly struct LauncherLayoutProfile
{
    private const float ReferenceShortEdge = 900f;
    private const float CompactScaleFloor = 0.94f;
    private const float AndroidCompactTouchScaleFloor = 1.06f;
    private const float WideScaleFloor = 0.82f;
    private const float CompactStackedActionRowsWidth = 560f;

    private LauncherLayoutProfile(Vector2 viewportSize, float scale, bool touchOptimized, bool compact)
    {
        ViewportSize = viewportSize;
        Scale = scale;
        TouchOptimized = touchOptimized;
        Compact = compact;
        PanelWidthRatio = compact ? 1f : 0.78f;
        PanelHeightRatio = compact ? 1f : 0.88f;
        var panelWidth = compact ? viewportSize.X : Math.Min(viewportSize.X * PanelWidthRatio, 1400f * scale);
        ContentMaxWidth = Math.Max(1, (int)(panelWidth - (compact ? 56f : 72f) * scale));

        // Physical pixels alone say little about the room available to a folded
        // or high-density display. Fit navigation and dashboard columns separately.
        var width = panelWidth / scale;
        var height = viewportSize.Y * PanelHeightRatio / scale;
        var wide = width >= 780 && height >= 500;
        ShortLandscape = width >= 500 && height < 500;
        HeaderNavigation = wide || ShortLandscape;
        Mode = wide ? LauncherLayoutMode.Wide
            : viewportSize.Y >= viewportSize.X ? LauncherLayoutMode.PhonePortrait
            : LauncherLayoutMode.PhoneLandscape;
    }

    internal Vector2 ViewportSize { get; }
    internal float Scale { get; }
    internal float PanelWidthRatio { get; }
    internal float PanelHeightRatio { get; }
    internal int ContentMaxWidth { get; }
    internal LauncherLayoutMode Mode { get; }
    internal bool TouchOptimized { get; }
    internal bool Compact { get; }
    internal bool ShortLandscape { get; }
    internal bool HeaderNavigation { get; }
    internal bool CompactStackedActionRows => !ShortLandscape && ContentMaxWidth < MathF.Round(CompactStackedActionRowsWidth * Scale);

    internal static LauncherLayoutProfile ForViewport(Vector2 viewportSize)
        => ForViewport(viewportSize, OperatingSystem.IsAndroid());

    internal static LauncherLayoutProfile ForViewport(Vector2 viewportSize, bool touchOptimized)
        => ForViewport(viewportSize, touchOptimized,
            OperatingSystem.IsAndroid() && touchOptimized ? DisplayServer.ScreenGetDpi() : 0);

    internal static LauncherLayoutProfile ForViewport(Vector2 viewportSize, bool touchOptimized, int dpi)
    {
        var size = viewportSize == Vector2.Zero ? new Vector2(1920, 1080) : viewportSize;
        var shortEdge = Math.Max(1f, Math.Min(size.X, size.Y));
        var compact = touchOptimized || size.X < 900f;
        var scaleFloor = compact
            ? (touchOptimized ? AndroidCompactTouchScaleFloor : CompactScaleFloor)
            : WideScaleFloor;
        var viewportScale = Math.Clamp(shortEdge / ReferenceShortEdge, scaleFloor, compact ? 1.34f : 1.22f);
        var scale = touchOptimized ? Math.Clamp(dpi / 160f, viewportScale, 3f) : viewportScale;
        return new LauncherLayoutProfile(size, scale, touchOptimized, compact);
    }

    // Existing controls retain their font and target sizes while folding or rotating.
    internal LauncherLayoutProfile WithSize(Vector2 size) => new(size, Scale, TouchOptimized, Compact);

    public override string ToString()
        => $"Viewport={ViewportSize} Scale={Scale:0.00} Mode={Mode} Touch={TouchOptimized} CompactStackedActionRows={CompactStackedActionRows}";
}
