using System;
using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher.Sections;

internal sealed partial class LoginSection
{
    private static Label CreateCredentialHelpLabel(float scale, bool compact)
    {
        var compactAndroid = compact && OperatingSystem.IsAndroid();
        var label = new StyledLabel(
            compactAndroid
                ? "Use your password manager or enter your details. The launcher never stores your password."
                : "The launcher never stores your Steam password.",
            scale,
            fontSize: LauncherSectionMetrics.ProgressFontSize,
            align: HorizontalAlignment.Left
        );
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.ClipText = false;
        label.VerticalAlignment = VerticalAlignment.Center;
        label.CustomMinimumSize = new Vector2(
            0,
            compactAndroid
                ? LauncherViewLayoutMetrics.ScaleInt(LauncherSectionMetrics.CompactCredentialHelpHeight, scale)
                : (compact ? 30f * scale : 38f * scale)
        );
        label.AddThemeColorOverride(
            LauncherViewLayoutMetrics.ThemeFontColor,
            LauncherComponentTheme.TextSecondary
        );
        return label;
    }
}
