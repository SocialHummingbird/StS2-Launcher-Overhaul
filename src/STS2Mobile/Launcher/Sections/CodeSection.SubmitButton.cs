using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher.Sections;

internal sealed partial class CodeSection
{
    private static Button CreateCodeSubmitButton(float scale)
    {
        var button = new StyledButton("Verify code", scale, fontSize: LauncherSectionMetrics.PrimaryButtonFontSize)
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        LauncherButtonStyles.ApplyPrimaryAction(button, scale);
        return button;
    }
}
