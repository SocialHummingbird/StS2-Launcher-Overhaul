using System;
using System.Collections.Generic;
using Godot;
using STS2Mobile.Launcher.Components;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher.Sections;

internal sealed partial class ActionSection
{
    private Control _homePlaySpacer;
    private BoxContainer _homeJourney;
    private Control _titleRule;
    private Label _homeTitle;
    private VBoxContainer _homeWorkshop;
    private HBoxContainer _homeModes;
    private Button _homeVanilla;
    private Button _homeModded;
    private Button _homeCheck;
    private Button _homeSaveSync;
    private Button _homeWorkshopSync;
    private DashboardCard _homeSaveDetail;
    private DashboardCard _homeVersionDetail;
    private DashboardCard _homeModDetail;
    private Button _homeModLink;
    private VBoxContainer _homeWorkshopRows;
    private Label _homeEmptyMods;
    private readonly List<CheckButton> _homeMods = new();

    private int Px(int size) => LauncherViewLayoutMetrics.ScaleInt(size, _scale);

    private void BuildDashboard()
    {
        _homeTitle = new StyledLabel("Slay the Spire 2", _scale, fontSize: 32, align: HorizontalAlignment.Left)
        {
            Name = "HomeDestinationTitle",
            ClipText = true,
        };
        _homeTitle.AddThemeFontOverride("font", new SystemFont
        {
            FontNames = ["Georgia", "Noto Serif", "Times New Roman", "serif"],
            FontWeight = 700,
        });
        _homeTitle.AddThemeColorOverride("font_color", new Color("#fff2d9"));
        var header = Column("HomeDestinationHeader", 8);
        _homeDestination.AddChild(header);
        header.AddChild(_homeTitle);
        var rule = new Control { CustomMinimumSize = new Vector2(0, Px(13)), MouseFilter = MouseFilterEnum.Ignore };
        rule.Draw += () =>
        {
            var gold = LauncherComponentTheme.OrangeAccent;
            var y = rule.Size.Y / 2;
            rule.DrawLine(new Vector2(0, y), new Vector2(Px(28), y), gold, _scale);
            var center = new Vector2(Px(39), y);
            rule.DrawColoredPolygon([center + Vector2.Up * Px(4), center + Vector2.Right * Px(4),
                center + Vector2.Down * Px(4), center + Vector2.Left * Px(4)], gold);
            rule.DrawLine(new Vector2(Px(50), y), new Vector2(Px(185), y), new Color(gold, 0.5f), _scale);
        };
        header.AddChild(rule);
        _titleRule = rule;

        var journey = _homeJourney = new BoxContainer
        {
            Name = "HomeJourney", Vertical = true, SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        journey.AddThemeConstantOverride("separation", Px(12));
        var top = DashboardColumns();
        top.AddChild(journey);
        _homePlaySpacer = new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        top.AddChild(_homePlaySpacer);
        _homeModes = new HBoxContainer { Name = "HomePlayMode", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _homeModes.AddThemeConstantOverride("separation", Px(4));
        _homeVanilla = Mode("Vanilla", LauncherModPlayMode.Vanilla, 5);
        _homeModded = Mode("Modded", LauncherModPlayMode.Modded, 6);
        _homeVanilla.SetPressedNoSignal(true);
        journey.AddChild(_homeModes);
        var primary = LauncherStyleBoxes.MakeFilled(new Color("#ffca76"), Px(13));
        primary.SetBorderWidthAll(Px(1));
        primary.BorderColor = new Color("#ffdea2");
        _launchButton.AddThemeStyleboxOverride("normal", primary);
        CenterIconAndText(_launchButton, 7, 19, LauncherComponentTheme.DarkInk);
        MoveTo(journey, _launchButton);
        MoveTo(journey, _retryButton);
        _homeHelpButton = AddSecondaryHiddenButton(journey, "Open Help", _scale, () => HomeHelpPressed?.Invoke());
        LauncherButtonStyles.ApplySupportAction(_homeHelpButton, _scale);

        var overview = Column("HomeShortcuts", 12);
        var columns = DashboardColumns();
        columns.AddChild(overview);
        overview.AddChild(StatusSlot(LauncherDestination.Home, Heading("Game overview")));
        _homeSaveDetail = Card(overview, LauncherDestination.Saves, "Steam Cloud", "HomeSaveDetail", "#67ddc8");
        _homeSaveProgress = new SaveSyncProgressView(_scale, _compact, inline: true);
        _homeSaveDetail.Button.AddChild(_homeSaveProgress);
        _homeSaveProgress.SetAnchorsAndOffsetsPreset(LayoutPreset.BottomWide);
        _homeSaveProgress.OffsetLeft = Px(15);
        _homeSaveProgress.OffsetRight = -Px(15);
        _homeSaveProgress.OffsetTop = -Px(10);
        _homeSaveProgress.OffsetBottom = -Px(5);
        _homeSaveSync = QuickAction(overview, "HomeSaveSync", "Sync now", () => SaveSyncNowPressed?.Invoke());
        _homeVersionDetail = Card(overview, LauncherDestination.Versions, "Game version", "HomeVersionDetail", "#82bbff");
        _homeCheck = QuickAction(overview, "HomeCheckVersion", "Check for updates", InvokeVersionPrimaryAction);
        _homeModDetail = Card(overview, LauncherDestination.Mods, "Workshop mods", "HomeModDetail", "#bea0ff");
        _homeWorkshop = BuildWorkshopOverview();
        columns.AddChild(_homeWorkshop);
    }

    internal void SetDashboardLayout(bool wide, bool shortLandscape)
    {
        _homeJourney.Vertical = !shortLandscape;
        _titleRule.Visible = !shortLandscape;
        _homePlaySpacer.Visible = wide;
        _homeWorkshop.Visible = wide;
        _homeModDetail.Button.Visible = !wide;
        _homeTitle.AddThemeFontSizeOverride("font_size", Px(wide ? 46 : shortLandscape ? 26 : 32));
        UpdateDashboardActions();
    }

    private void UpdateDashboardActions()
    {
        _homeModes.Visible = _launchButton.Visible;
        var quickActions = _homeWorkshop.Visible && _launchButton.Visible;
        _homeCheck.Visible = quickActions && _updateButton.Visible;
        _homeSaveSync.Visible = _homeWorkshopSync.Visible = _homeWorkshopRows.Visible = quickActions;
    }

    private HBoxContainer DashboardColumns()
    {
        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", Px(26));
        _homeDestination.AddChild(columns);
        return columns;
    }

    private VBoxContainer Column(string name, int gap)
    {
        var group = new VBoxContainer { Name = name, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        group.AddThemeConstantOverride("separation", Px(gap));
        return group;
    }

    private StyledLabel Heading(string text) => new(text, _scale, fontSize: _compact ? 19 : 20, align: HorizontalAlignment.Left)
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        CustomMinimumSize = new Vector2(0, Px(32)),
        VerticalAlignment = VerticalAlignment.Center,
    };

    private void CenterIconAndText(Button button, int icon, int size, Color tint)
    {
        var texture = LauncherIcons.Create(icon, Px(size) / 24f);
        var slot = texture.GetWidth() + Px(8);
        // Centre the native label in the remaining space. Keep the same inset
        // for every state so pressing or disabling the button cannot shift it.
        foreach (var state in new[] { "normal", "hover", "pressed", "hover_pressed", "disabled" })
        {
            if (button.HasThemeStyleboxOverride(state))
            {
                var style = button.GetThemeStylebox(state);
                style.ContentMarginLeft = slot + Px(4);
                style.ContentMarginRight = Px(4);
            }
        }
        button.Draw += () =>
        {
            var font = button.GetThemeFont("font");
            var width = font.GetStringSize(button.Text, fontSize: button.GetThemeFontSize("font_size")).X;
            var x = Math.Max(Px(4), (button.Size.X - width - slot) / 2);
            var color = button.Disabled ? LauncherComponentTheme.TextMuted
                : button.ButtonPressed && button.ToggleMode ? LauncherComponentTheme.OrangeAccent : tint;
            button.DrawTexture(texture, new Vector2(x, (button.Size.Y - texture.GetHeight()) / 2).Round(), color);
        };
    }

    private Button Mode(string title, LauncherModPlayMode mode, int icon)
    {
        var button = new StyledButton(title, _scale, fontSize: 15, height: 49)
        {
            Name = "Home" + title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ToggleMode = true,
        };
        var selected = LauncherStyleBoxes.MakeFilled(new Color("#2c3a4c"), Px(11));
        selected.SetBorderWidthAll(Px(1));
        selected.BorderColor = new Color("#ffffff35");
        button.AddThemeStyleboxOverride("normal", LauncherStyleBoxes.MakeFilled(new Color("#0b1119ef"), Px(11)));
        button.AddThemeStyleboxOverride("pressed", selected);
        button.AddThemeStyleboxOverride("hover_pressed", selected);
        CenterIconAndText(button, icon, 19, LauncherComponentTheme.TextSecondary);
        button.AddThemeColorOverride("font_pressed_color", LauncherComponentTheme.TextPrimary);
        button.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        button.Pressed += () =>
        {
            // Persist through the same selection path used by the Mods tab.
            _homeVanilla.SetPressedNoSignal(mode == LauncherModPlayMode.Vanilla);
            _homeModded.SetPressedNoSignal(mode == LauncherModPlayMode.Modded);
            SetModPlayMode(mode);
        };
        _homeModes.AddChild(button);
        return button;
    }

    private sealed record DashboardCard(Button Button, Label Detail)
    {
        internal void Set(string text) => Button.AccessibilityDescription = Detail.Text = text;
    }

    private DashboardCard Card(Container parent, LauncherDestination destination, string title, string detailName, string color)
    {
        var button = new StyledButton("", _scale, height: _compact ? 88 : 86)
        {
            Name = $"HomeShortcut{destination}",
            AccessibilityName = title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        var card = LauncherStyleBoxes.MakeFilled(new Color("#192331f2"), Px(15));
        card.SetBorderWidthAll(Px(1));
        card.BorderColor = new Color("#a8bcdd30");
        button.AddThemeStyleboxOverride("normal", card);
        button.Pressed += () => HomeDestinationPressed?.Invoke(destination);
        parent.AddChild(button);

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        button.AddChild(row);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = Px(15);
        row.OffsetRight = -Px(15);
        row.OffsetTop = Px(14);
        row.OffsetBottom = -Px(14);
        row.AddThemeConstantOverride("separation", Px(14));
        var iconBox = new PanelContainer
        {
            CustomMinimumSize = new Vector2(Px(44), Px(44)),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        iconBox.AddThemeStyleboxOverride("panel", LauncherStyleBoxes.MakeFilled(new Color(new Color(color), 0.1f), Px(12)));
        iconBox.AddChild(new TextureRect
        {
            Texture = LauncherIcons.Create(destination == LauncherDestination.Mods ? 6 : (int)destination, _scale),
            StretchMode = TextureRect.StretchModeEnum.KeepCentered,
            Modulate = new Color(color),
            MouseFilter = MouseFilterEnum.Ignore,
        });
        row.AddChild(iconBox);
        var copy = Column("Copy", 2);
        copy.SizeFlagsVertical = SizeFlags.Fill;
        copy.MouseFilter = MouseFilterEnum.Ignore;
        var heading = new StyledLabel(title, _scale, fontSize: _compact ? 16 : 17, align: HorizontalAlignment.Left);
        heading.MouseFilter = MouseFilterEnum.Ignore;
        copy.AddChild(heading);
        var detail = new StyledLabel("Checking…", _scale, fontSize: 13, align: HorizontalAlignment.Left)
        {
            Name = detailName,
            CustomMinimumSize = new Vector2(0, Px(28)),
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MaxLinesVisible = 2,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        detail.AddThemeConstantOverride("line_spacing", 0);
        detail.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        copy.AddChild(detail);
        row.AddChild(copy);
        row.AddChild(new StyledLabel("›", _scale, fontSize: 22) { MouseFilter = MouseFilterEnum.Ignore });
        return new DashboardCard(button, detail);
    }

    private Button QuickAction(Container parent, string name, string title, Action action)
    {
        var button = new StyledButton(title, _scale, fontSize: 14, height: 46)
        {
            Name = name,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        LauncherButtonStyles.ApplySupportAction(button, _scale);
        CenterIconAndText(button, 8, 16, LauncherComponentTheme.TextSecondary);
        button.Pressed += action;
        parent.AddChild(button);
        return button;
    }

    private VBoxContainer BuildWorkshopOverview()
    {
        var group = Column("HomeWorkshop", 12);
        var header = new HBoxContainer { CustomMinimumSize = new Vector2(0, Px(46)) };
        group.AddChild(header);
        header.AddChild(Heading("Workshop mods"));
        _homeModLink = new StyledButton("Manage ›", _scale, fontSize: 14, height: 32)
        {
            Name = "HomeShortcutMods",
            AccessibilityName = "Manage mods",
            ClipText = false,
            TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming,
        };
        _homeModLink.AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        _homeModLink.AddThemeColorOverride("font_color", LauncherComponentTheme.OrangeAccent);
        _homeModLink.Pressed += () => HomeDestinationPressed?.Invoke(LauncherDestination.Mods);
        header.AddChild(_homeModLink);
        _homeWorkshopRows = Column("HomeWorkshopRows", 3);
        _homeWorkshopRows.Theme = _modSwitchTheme;
        group.AddChild(_homeWorkshopRows);
        _homeEmptyMods = new StyledLabel("Checking mod files…", _scale, fontSize: 15, align: HorizontalAlignment.Left)
        {
            CustomMinimumSize = new Vector2(0, Px(62)),
        };
        _homeWorkshopRows.AddChild(_homeEmptyMods);
        _homeWorkshopSync = QuickAction(group, "HomeWorkshopSync", "Sync Workshop", () => WorkshopSyncPressed?.Invoke());
        return group;
    }

    private void UpdateDashboardMods(LauncherModsPresentation presentation)
    {
        string status = presentation.Mode == LauncherModPlayMode.Modded
            ? $"{presentation.EnabledCount} enabled" : "Off in Vanilla";
        _homeModDetail.Set($"{presentation.InstalledCount} installed · {status}");
        _homeModLink.Text = $"{status}  ›";
        int count = Math.Min(4, presentation.Mods.Count);
        _homeEmptyMods.Visible = count == 0;
        _homeEmptyMods.Text = "No mods installed";
        while (_homeMods.Count < count)
        {
            int slot = _homeMods.Count;
            var toggle = new CheckButton
            {
                Name = $"HomeMod{slot}",
                MouseFilter = MouseFilterEnum.Pass,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                CustomMinimumSize = new Vector2(0, Px(57)),
                FocusMode = FocusModeEnum.All,
                Icon = LauncherIcons.Create(6, _scale * 0.85f),
            };
            toggle.AddThemeFontSizeOverride("font_size", Px(15));
            toggle.AddThemeConstantOverride("h_separation", Px(9));
            var surface = LauncherStyleBoxes.MakeFilled(LauncherComponentTheme.ButtonNormal, Px(10));
            surface.ContentMarginLeft = surface.ContentMarginRight = Px(15);
            toggle.AddThemeStyleboxOverride("normal", surface);
            toggle.AddThemeStyleboxOverride("pressed", surface);
            toggle.AddThemeColorOverride("icon_normal_color", new Color("#bea0ff"));
            toggle.Pressed += () => ToggleModAtIndex(slot);
            _homeWorkshopRows.AddChild(toggle);
            _homeMods.Add(toggle);
        }
        for (int i = 0; i < _homeMods.Count; i++)
        {
            var toggle = _homeMods[i];
            toggle.Visible = i < count;
            if (!toggle.Visible)
                continue;
            var mod = presentation.Mods[i];
            var title = string.IsNullOrWhiteSpace(mod.Title) ? mod.Id : mod.Title;
            toggle.Text = mod.CanChange ? title : $"{title} · {mod.LockedState}";
            if (mod.LastLaunchState == LauncherModLastLaunchState.AssemblyFailed && !mod.IsLastLaunchStale)
                toggle.Text = "DLL failed · " + toggle.Text;
            toggle.AccessibilityName = toggle.Text;
            toggle.TooltipText = toggle.AccessibilityDescription = PresentationText(mod.Detail, RuntimeResultText(mod));
            toggle.SetPressedNoSignal(mod.Enabled);
        }
    }

    private void UpdateDashboardDetails()
    {
        var name = SteamGameBranch.Normalize(_gameBranch) switch
        {
            SteamGameBranch.Public => "Public",
            SteamGameBranch.Beta => "Beta",
            _ => SteamGameBranch.DisplayName(_gameBranch),
        };
        _homeSaveDetail.Set(_homeSaveProgress.Visible ? _homeSyncState : $"{_homeSyncState} · {_homeSaveNamespace}");
        var status = _versionCheckOutcome switch
        {
            LauncherVersionCheckOutcome.UpToDate => "Up to date",
            LauncherVersionCheckOutcome.UpdateAvailable => "Update available",
            _ => _selectedVersionInstalled ? "Installed" : "Not installed",
        };
        _homeVersionDetail.Set($"{name} · {status}");
    }
}
