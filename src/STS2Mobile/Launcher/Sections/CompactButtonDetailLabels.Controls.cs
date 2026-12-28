using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher.Sections;

internal static partial class CompactButtonDetailLabels
{
    private static (VBoxContainer Body, StyledLabel Title, StyledLabel Detail) Ensure(
        Button button,
        float scale,
        CompactButtonDetailLabelSpec spec
    )
    {
        var body = button.GetNodeOrNull<VBoxContainer>(new NodePath(spec.BodyName));
        if (body != null)
        {
            return (
                body,
                body.GetNode<StyledLabel>(new NodePath(spec.TitleName)),
                body.GetNode<StyledLabel>(new NodePath(spec.DetailName))
            );
        }

        body = BuildBody(scale, spec);
        var title = BuildLabel(spec.TitleName, spec.TitleFontSize, scale, LauncherComponentTheme.TextPrimary);
        var detail = BuildLabel(spec.DetailName, spec.DetailFontSize, scale, LauncherComponentTheme.TextSecondary);

        body.AddChild(title);
        body.AddChild(detail);
        button.AddChild(body);
        if (button.HasMeta("launcher_primary_action"))
        {
            // Child labels don't inherit the button's enabled/disabled colours.
            void RefreshInk()
            {
                var ink = button.Disabled ? LauncherComponentTheme.TextSecondary : LauncherComponentTheme.DarkInk;
                if (title.GetThemeColor("font_color") == ink)
                    return;
                title.AddThemeColorOverride("font_color", ink);
                detail.AddThemeColorOverride("font_color", ink);
            }
            RefreshInk();
            button.Draw += RefreshInk;
        }
        return (body, title, detail);
    }

    private static VBoxContainer BuildBody(float scale, CompactButtonDetailLabelSpec spec)
    {
        var body = new VBoxContainer
        {
            Name = spec.BodyName,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Alignment = BoxContainer.AlignmentMode.Center,
        };
        body.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        body.OffsetLeft = LauncherViewLayoutMetrics.ScaleInt(spec.HorizontalMargin, scale);
        body.OffsetRight = -LauncherViewLayoutMetrics.ScaleInt(spec.HorizontalMargin, scale);
        body.OffsetTop = LauncherViewLayoutMetrics.ScaleInt(spec.VerticalMargin, scale);
        body.OffsetBottom = -LauncherViewLayoutMetrics.ScaleInt(spec.VerticalMargin, scale);
        body.AddThemeConstantOverride(LauncherViewLayoutMetrics.ThemeSeparation, 0);
        return body;
    }

    private static StyledLabel BuildLabel(
        string name,
        int fontSize,
        float scale,
        Color color
    )
    {
        var label = new StyledLabel(
            "",
            scale,
            fontSize: fontSize,
            align: HorizontalAlignment.Center
        )
        {
            Name = name,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        label.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, color);
        return label;
    }
}
