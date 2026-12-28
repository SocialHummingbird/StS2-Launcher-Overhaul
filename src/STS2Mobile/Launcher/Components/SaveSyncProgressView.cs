using Godot;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher.Components;

internal sealed partial class SaveSyncProgressView : VBoxContainer
{
    private readonly StyledProgressBar _bar;

    internal SaveSyncProgressView(float scale, bool compact = false, bool inline = false)
    {
        Name = "SteamSync";
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        _bar = new StyledProgressBar(scale, compact, showPercentage: false) { Name = "SaveSyncProgress" };
        _bar.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(_bar);
        if (inline)
        {
            _bar.CustomMinimumSize = new Vector2(0, LauncherComponentTheme.ScaleInt(scale, 5));
            return;
        }
        var hint = new StyledLabel("Keep the launcher open until sync finishes.", scale,
            fontSize: 13, align: HorizontalAlignment.Left)
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        hint.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        AddChild(hint);
    }

    internal void UpdateProgress(SaveSyncProgress progress)
    {
        Visible = progress != null;
        if (!Visible) return;
        _bar.Indeterminate = progress.Total == 0;
        _bar.MaxValue = progress.Total > 0 ? progress.Total : 1;
        _bar.Value = progress.Completed;
        _bar.AccessibilityDescription = progress.Detail;
    }
}
