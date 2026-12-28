using System;
using Godot;

namespace STS2Mobile.Launcher.Components;

internal sealed class StyledPanel : CenterContainer
{
    private const int CompactPanelHorizontalMargin = 20;
    private const int CompactPanelTopMargin = 20;
    private const int CompactPanelBottomMargin = 12;
    private const float MaxWidth = 1400f;
    private const float MaxHeight = 2200f;

    private VBoxContainer Content { get; }

    internal StyledPanel(float scale, float widthRatio = 0.7f, bool compact = false, bool launcher = false)
    {
        _scale = scale;
        SetAnchorsPreset(LayoutPreset.FullRect);

        var vpSize = new Vector2(1920, 1080); // fallback, overridden after AddChild
        var panelContainer = new PanelContainer();
        panelContainer.CustomMinimumSize = new Vector2(vpSize.X * widthRatio, 0);

        _panelStyle = BuildStyle(scale, compact);
        if (compact && launcher)
        {
            _panelStyle.ContentMarginLeft = _panelStyle.ContentMarginRight = LauncherComponentTheme.ScaleInt(scale, 8);
            _panelStyle.ContentMarginTop = LauncherComponentTheme.ScaleInt(scale, 10);
            _panelStyle.ContentMarginBottom = LauncherComponentTheme.ScaleInt(scale, 6);
        }
        panelContainer.AddThemeStyleboxOverride(LauncherComponentTheme.Panel, _panelStyle);
        AddChild(panelContainer);

        Content = new VBoxContainer();
        Content.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        Content.AddThemeConstantOverride("separation", (int)(10 * scale));
        panelContainer.AddChild(Content);

        // Defer viewport-based sizing until in tree
        _panelContainer = panelContainer;
        _widthRatio = widthRatio;
        _compact = compact;
        _baseContentMarginLeft = _panelStyle.ContentMarginLeft;
        _baseContentMarginRight = _panelStyle.ContentMarginRight;
        _baseContentMarginTop = _panelStyle.ContentMarginTop;
        _baseContentMarginBottom = _panelStyle.ContentMarginBottom;
    }

    private readonly PanelContainer _panelContainer;
    private readonly StyleBoxFlat _panelStyle;
    private readonly float _widthRatio;
    private readonly bool _compact;
    private readonly float _scale;
    private readonly float _baseContentMarginLeft;
    private readonly float _baseContentMarginRight;
    private readonly float _baseContentMarginTop;
    private readonly float _baseContentMarginBottom;

    internal PanelContainer Surface => _panelContainer;

    internal void AddContent(Control control)
        => Content.AddChild(control);

    internal void OnPanelGuiInput(Action<InputEvent> handler)
        => _panelContainer.GuiInput += input => handler(input);

    internal void UpdateSafeAreaContentInsets(Vector4 insets)
    {
        _panelStyle.ContentMarginLeft = _baseContentMarginLeft + insets.X;
        _panelStyle.ContentMarginTop = _baseContentMarginTop + insets.Y;
        _panelStyle.ContentMarginRight = _baseContentMarginRight + insets.Z;
        _panelStyle.ContentMarginBottom = _baseContentMarginBottom + insets.W;
    }

    internal void UpdateSizeFromViewport(Vector2 vpSize)
        => _panelContainer.CustomMinimumSize = new Vector2(
            ConstrainWidth(vpSize),
            ConstrainHeight(vpSize, 0.85f)
        );

    internal void UpdateSizeFromViewport(Vector2 vpSize, float heightRatio)
        => _panelContainer.CustomMinimumSize = new Vector2(
            ConstrainWidth(vpSize),
            ConstrainHeight(vpSize, heightRatio)
        );

    private float ConstrainWidth(Vector2 vpSize)
        => _compact
            ? vpSize.X * _widthRatio
            : Math.Min(vpSize.X * _widthRatio, MaxWidth * _scale);

    private float ConstrainHeight(Vector2 vpSize, float heightRatio)
        => _compact
            ? vpSize.Y * heightRatio
            : Math.Min(vpSize.Y * heightRatio, MaxHeight);

    private static StyleBoxFlat BuildStyle(float scale)
        => BuildStyle(scale, compact: false);

    private static StyleBoxFlat BuildStyle(float scale, bool compact)
    {
        var style = LauncherStyleBoxes.MakeFilled(
            LauncherComponentTheme.PanelBackground,
            LauncherComponentTheme.ScaleInt(scale, LauncherComponentTheme.PanelRadius)
        );
        style.BorderColor = LauncherComponentTheme.ButtonHover;
        style.SetBorderWidthAll(compact ? 0 : 1);
        if (compact) style.SetCornerRadiusAll(0);
        var horizontalMargin = compact ? CompactPanelHorizontalMargin : LauncherComponentTheme.PanelHorizontalMargin;
        var topMargin = compact ? CompactPanelTopMargin : LauncherComponentTheme.PanelTopMargin;
        var bottomMargin = compact ? CompactPanelBottomMargin : LauncherComponentTheme.PanelBottomMargin;
        style.ContentMarginLeft = LauncherComponentTheme.ScaleInt(scale, horizontalMargin);
        style.ContentMarginRight = LauncherComponentTheme.ScaleInt(scale, horizontalMargin);
        style.ContentMarginTop = LauncherComponentTheme.ScaleInt(scale, topMargin);
        style.ContentMarginBottom = LauncherComponentTheme.ScaleInt(scale, bottomMargin);
        return style;
    }
}
