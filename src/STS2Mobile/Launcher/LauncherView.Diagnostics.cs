using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher;
internal sealed partial class LauncherView
{
    internal void ShowDiagnosticsConsole()
    {
        DiagnosticsDrawer.Visible = true;
        SetDiagnosticsToggleText(DiagnosticsToggle, _profile, visible: true);
        // The user explicitly asked to see the log. Wait for its height to
        // be included in the scroll range and leave the tab alone if closed.
        var request = ++_scrollRequest;
        RenderingServer.Singleton.Connect(RenderingServer.SignalName.FramePostDraw, Callable.From(() =>
        {
            if (request != _scrollRequest || !GodotObject.IsInstanceValid(Log) || !Log.IsVisibleInTree())
                return;
            var bounds = PrimaryScroll.GetGlobalRect();
            var log = Log.GetGlobalRect();
            var delta = Mathf.Min(log.Position.Y - bounds.Position.Y, Mathf.Max(0, log.End.Y - bounds.End.Y));
            PrimaryScroll.ScrollVertical += Mathf.CeilToInt(delta);
        }), (uint)GodotObject.ConnectFlags.OneShot);
    }

    private const int CompactDiagnosticsLogFontSize = 15;
    private const int CompactDiagnosticsLogMarginHorizontal = 12;
    private const int CompactDiagnosticsLogMarginVertical = 10;
    internal void AppendLog(string msg) => AppendLogLine(Log, msg);
    internal void AppendColoredLog(string msg, Godot.Color color) => AppendColoredLogLine(Log, msg, color);
    private static RichTextLabel BuildLogView(LauncherLayoutProfile profile)
    {
        var scale = profile.Scale;
        var compact = profile.Compact;
        var log = new RichTextLabel
        {
            Name = "TechnicalDetailsLog",
            CustomMinimumSize = new Vector2(0, LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.LogHeight)),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ScrollFollowing = true,
            BbcodeEnabled = true,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        log.AddThemeFontSizeOverride(LauncherComponentTheme.NormalFontSize, LauncherComponentTheme.ScaleInt(scale, compact ? CompactDiagnosticsLogFontSize : LauncherComponentTheme.LogFontSize));
        log.AddThemeColorOverride(LauncherComponentTheme.DefaultColor, LauncherComponentTheme.LogText);
        log.AddThemeStyleboxOverride(LauncherComponentTheme.StateNormal, BuildLogStyle(scale, compact));
        return log;
    }

    private static void AppendLogLine(RichTextLabel log, string msg) => log.AddText(msg + "\n");
    private static void AppendColoredLogLine(RichTextLabel log, string msg, Color color)
    {
        log.PushColor(color);
        log.AddText(msg + "\n");
        log.Pop();
    }

    private static StyleBoxFlat BuildLogStyle(float scale, bool compact)
    {
        var background = new StyleBoxFlat();
        background.BgColor = LauncherComponentTheme.LogBackground;
        background.SetCornerRadiusAll(LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.LogRadius));
        var horizontalMargin = compact ? CompactDiagnosticsLogMarginHorizontal : LauncherComponentTheme.LogMarginHorizontal;
        var verticalMargin = compact ? CompactDiagnosticsLogMarginVertical : LauncherComponentTheme.LogMarginVertical;
        background.ContentMarginLeft = LauncherComponentTheme.ScaleInt(scale, horizontalMargin);
        background.ContentMarginRight = LauncherComponentTheme.ScaleInt(scale, horizontalMargin);
        background.ContentMarginTop = LauncherComponentTheme.ScaleInt(scale, verticalMargin);
        background.ContentMarginBottom = LauncherComponentTheme.ScaleInt(scale, verticalMargin);
        return background;
    }
}
