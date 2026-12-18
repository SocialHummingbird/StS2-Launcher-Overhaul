using System.IO;
using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher;

internal sealed partial class LauncherView
{
    private static (Control Root, HBoxContainer Row, TextureRect Mark, Label Title, Label Status) BuildBrandHeader(LauncherLayoutProfile profile, Control navigation)
    {
        var scale = profile.Scale;
        int Px(int size) => LauncherViewLayoutMetrics.ScaleInt(size, scale);
        var header = new VBoxContainer();
        var row = new HBoxContainer { CustomMinimumSize = new Vector2(0, Px(profile.Compact ? 38 : 52)) };
        row.AddThemeConstantOverride("separation", Px(8));
        header.AddChild(row);
        using var reader = new StreamReader(typeof(LauncherView).Assembly.GetManifestResourceStream("Launcher.Mark"));
        using var image = new Image();
        image.LoadSvgFromString(reader.ReadToEnd(), scale * 0.5f);
        var diameter = Px(profile.Compact ? 35 : 39);
        var mark = new TextureRect
        {
            Name = "LauncherMark",
            Texture = ImageTexture.CreateFromImage(image),
            CustomMinimumSize = new Vector2(diameter, diameter),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        };
        row.AddChild(mark);
        var title = new StyledLabel(Steam.SaveSyncService.CloudReadOnly ? "StS2 WSS Test" : "StS2 Launcher",
            scale, fontSize: 18, align: HorizontalAlignment.Left)
        {
            SizeFlagsHorizontal = profile.Compact ? Control.SizeFlags.ExpandFill : Control.SizeFlags.ShrinkBegin,
            ClipText = profile.Compact,
            TextOverrunBehavior = profile.Compact ? TextServer.OverrunBehavior.TrimEllipsis : TextServer.OverrunBehavior.NoTrimming,
        };
        row.AddChild(title);
        if (!profile.Compact)
            row.AddChild(navigation);
        var status = new StyledLabel("Steam", scale, fontSize: 13)
        {
            Name = "SteamStatus",
            VerticalAlignment = VerticalAlignment.Center,
        };
        status.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        row.AddChild(status);
        header.AddChild(new ColorRect { Color = new Color("#ffffff16"), CustomMinimumSize = new Vector2(0, Px(1)) });
        return (header, row, mark, title, status);
    }

    // The same activity survives folding. Move the navigation, keeping the current destination and live controls.
    private void UpdateDashboardLayout(Vector2 size)
    {
        var profile = LauncherLayoutProfile.ForViewport(size, _profile.TouchOptimized);
        var width = size.X / _scale;
        var wide = !profile.Compact && width >= 740;
        _brandTitle.AddThemeFontSizeOverride("font_size", LauncherViewLayoutMetrics.ScaleInt(width < 360 ? 16 : 18, _scale));
        if (_wideDashboard == wide)
            return;

        _wideDashboard = wide;
        _brandTitle.ClipText = !wide;
        _brandTitle.TextOverrunBehavior = wide ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis;
        _brandTitle.SizeFlagsHorizontal = wide ? Control.SizeFlags.ShrinkBegin : Control.SizeFlags.ExpandFill;
        var parent = wide ? (Container)_brandRow : _content;
        _destinationNavigationFrame.Reparent(parent, false);
        if (wide)
            parent.MoveChild(_destinationNavigationFrame, _steamStatus.GetIndex());
        else if (_destinationSafeAreaSpacer != null)
            parent.MoveChild(_destinationNavigationFrame, _destinationSafeAreaSpacer.GetIndex());
        for (var i = 0; i < _destinationButtons.Length; i++)
        {
            var button = _destinationButtons[i];
            ConfigureNavigationButton(button, i, wide, _scale);
            ApplyDestinationButtonStyle(button, button.ButtonPressed);
        }
        Actions.SetDashboardWidth(wide);
        _backdrop.SetWide(wide);
        _systemSafeAreaInsets = new Vector4(-1, -1, -1, -1);
        if (wide && _destinationSafeAreaSpacer != null)
        {
            _destinationSafeAreaSpacer.CustomMinimumSize = Vector2.Zero;
            _panel.UpdateSafeAreaContentInsets(0, 0, 0);
        }
    }

    internal void ShowSavedSteamLogin() => SetSteamStatus("Saved login");

    internal void SetSteamState(LauncherModel.SessionState state)
    {
        var status = state switch
        {
            LauncherModel.SessionState.LoggedIn => "Online",
            LauncherModel.SessionState.Connecting or LauncherModel.SessionState.Authenticating or
                LauncherModel.SessionState.VerifyingOwnership => "Connecting",
            _ => "Offline",
        };
        SetSteamStatus(status, online: state == LauncherModel.SessionState.LoggedIn);
    }

    private void SetSteamStatus(string status, bool online = false)
    {
        _steamStatus.Text = $"Steam • {status}";
        _steamStatus.AddThemeColorOverride("font_color", online ? new Color("#74e4bb") : LauncherComponentTheme.TextSecondary);
    }
}
