using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher.Sections;

internal sealed partial class LoginSection
{
    private static Button CreateNativeLoginButton(float scale)
    {
        var button = new StyledButton("Sign in with Steam", scale, fontSize: LauncherSectionMetrics.PrimaryButtonFontSize)
        {
            AccessibilityDescription = "Opens the Android sign-in form.",
        };
        LauncherButtonStyles.ApplyPrimaryAction(button, scale);
        return button;
    }
}
