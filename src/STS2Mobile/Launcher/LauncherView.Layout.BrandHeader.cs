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
        var name = Steam.SaveSyncService.CloudReadOnly ? "StS2 WSS Test" : "StS2 Launcher";
        var title = new StyledLabel(name,
            scale, fontSize: 18, align: HorizontalAlignment.Left)
        {
            Name = "LauncherTitle",
            AccessibilityName = name,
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
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        var font = status.GetThemeFont("font");
        var textWidth = font.GetStringSize("Steam • Connecting", fontSize: Px(13)).X;
        status.CustomMinimumSize = new Vector2(textWidth, 0);
        status.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        row.AddChild(status);
        header.AddChild(new ColorRect { Color = new Color("#ffffff16"), CustomMinimumSize = new Vector2(0, Px(1)) });
        return (header, row, mark, title, status);
    }

    private bool _shortHeader;

    // The same activity survives folding. Move the navigation, keeping the current destination and live controls.
    private void UpdateDashboardLayout(LauncherLayoutProfile profile)
    {
        var wide = profile.Mode == LauncherLayoutMode.Wide;
        Actions.SetDashboardLayout(wide, profile.ShortLandscape);
        _backdrop.SetWide(wide);
        var width = profile.ViewportSize.X / _scale;
        // With a landscape cutout, keep the navigation and Steam status intact.
        _brandTitle.Text = profile.ShortLandscape && width < 560
            ? (Steam.SaveSyncService.CloudReadOnly ? "WSS Test" : "StS2")
            : _brandTitle.AccessibilityName;
        var smallTitle = width < 325 || (profile.ShortLandscape && width < 650);
        var fontSize = smallTitle ? 15 : width < 360 || (profile.HeaderNavigation && width < 720) ? 16 : 18;
        _brandTitle.AddThemeFontSizeOverride("font_size", LauncherViewLayoutMetrics.ScaleInt(fontSize, _scale));
        var shortHeader = profile.HeaderNavigation && profile.ShortLandscape;
        if (_headerNavigation == profile.HeaderNavigation && shortHeader == _shortHeader)
            return;

        _headerNavigation = profile.HeaderNavigation;
        _shortHeader = shortHeader;
        _brandTitle.ClipText = !_headerNavigation;
        _brandTitle.TextOverrunBehavior = _headerNavigation ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis;
        _brandTitle.SizeFlagsHorizontal = _headerNavigation ? Control.SizeFlags.ShrinkBegin : Control.SizeFlags.ExpandFill;
        var parent = _headerNavigation ? (Container)_brandRow : _content;
        if (_destinationNavigationFrame.GetParent() != parent)
            _destinationNavigationFrame.Reparent(parent, false);
        if (_headerNavigation)
            parent.MoveChild(_destinationNavigationFrame, _steamStatus.GetIndex());
        for (var i = 0; i < _destinationButtons.Length; i++)
        {
            var button = _destinationButtons[i];
            ConfigureNavigationButton(button, i, _headerNavigation, _scale, shortHeader);
            ApplyDestinationButtonStyle(button, button.ButtonPressed);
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
