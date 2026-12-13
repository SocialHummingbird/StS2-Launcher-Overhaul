using Godot;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher.Components;

internal sealed partial class SaveSyncProgressView : VBoxContainer
{
    private readonly StyledProgressBar _bar;

    internal SaveSyncProgressView(float scale, bool compact = false)
    {
        Name = "SteamSync";
        Visible = false;
        _bar = new StyledProgressBar(scale, compact) { Name = "SaveSyncProgress", ShowPercentage = false };
        AddChild(_bar);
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
