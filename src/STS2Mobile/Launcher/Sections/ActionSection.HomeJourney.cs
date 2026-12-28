using Godot;
using STS2Mobile.Launcher.Components;
using System;
using System.Collections.Generic;

namespace STS2Mobile.Launcher.Sections;
internal sealed partial class ActionSection
{
    private static string PresentationText(string value, string fallback) => string.IsNullOrWhiteSpace(value) ? fallback : value.Trim();
    internal void ShowHomeHelpAction() => _homeHelpButton.Visible = true;
    private void BuildDestinationLayout()
    {
        GetChild<Control>(0).Visible = false;
        _homeDestination = BuildDestination(LauncherDestination.Home);
        _savesDestination = BuildDestination(LauncherDestination.Saves);
        _versionsDestination = BuildDestination(LauncherDestination.Versions);
        _modsDestination = BuildDestination(LauncherDestination.Mods);
        _helpDestination = BuildDestination(LauncherDestination.Help);
        BuildDashboard();
        MoveTo(_savesDestination, _saveSyncGroup);
        MoveTo(_versionsDestination, _versionSelectionGroup);
        MoveTo(_versionsDestination, _updateButton);
        MoveTo(_versionsDestination, _refreshVersionsButton);
        _versionMaintenanceGroup = BuildVersionMaintenanceGroup();
        _versionsDestination.AddChild(_versionMaintenanceGroup);
        MoveTo(_modsDestination, _modsGroup);
        _helpDestination.AddChild(BuildHelpRecoveryGuidance());
        MoveTo(_helpDestination, _safeLaunchButton);
        MoveTo(_helpDestination, _rendererGroup);
        var appUpdateLabel = new StyledLabel("App updates", _scale, fontSize: 14, align: HorizontalAlignment.Left);
        appUpdateLabel.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        _helpDestination.AddChild(appUpdateLabel);
        var appUpdate = new StyledButton("Check for app updates", _scale, height: LauncherSectionMetrics.SecondaryButtonHeight)
        {
            Name = "CheckAppUpdates",
            TooltipText = "Check for a newer launcher APK. Download and install without opening GitHub.",
        };
        LauncherButtonStyles.ApplySupportAction(appUpdate, _scale);
        appUpdate.Pressed += () => CheckAppUpdatesPressed?.Invoke();
        _helpDestination.AddChild(appUpdate);
#if ISOLATED_LAUNCHER
        appUpdateLabel.Text = "WSS test · Launcher updates disabled";
        appUpdate.Visible = false;
#endif
        _helpDestination.AddChild(BuildHelpDiagnosticsGroup());
        Visible = true;
        SetDestination(LauncherDestination.Home);
    }

    private VBoxContainer BuildVersionMaintenanceGroup()
    {
        var group = new VBoxContainer
        {
            Name = "SelectedVersionRepairGroup",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        group.AddThemeConstantOverride(LauncherViewLayoutMetrics.ThemeSeparation, LauncherViewLayoutMetrics.ScaleInt(6, _scale));
        var title = new StyledLabel("Selected version redownload", _scale, fontSize: _compact ? LauncherSectionMetrics.CompactVersionSummaryFontSize : LauncherSectionMetrics.ProgressFontSize, align: HorizontalAlignment.Left);
        title.Name = "SelectedVersionRepairLabel";
        title.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextSecondary);
        group.AddChild(title);
        var guidance = new StyledLabel("Redownload removes only the selected version's downloaded files. Saves and other versions stay in place.", _scale, fontSize: _compact ? 14 : 15, align: HorizontalAlignment.Left)
        {
            Name = "SelectedVersionRepairGuidance",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        guidance.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextSecondary);
        group.AddChild(guidance);
        var actions = new GridContainer
        {
            Name = "SelectedVersionRepairActions",
            Columns = 1,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        actions.AddThemeConstantOverride(LauncherViewLayoutMetrics.ThemeSeparation, LauncherViewLayoutMetrics.ScaleInt(6, _scale));
        MoveTo(actions, _redownloadButton);
        group.AddChild(actions);
        return group;
    }

    private Label BuildHelpRecoveryGuidance()
    {
        var guidance = new StyledLabel("If the game won’t open, try Safe Start. Repair files with Redownload selected version in Versions. Do not uninstall or clear app data. If it happens again, create a support report.", _scale, fontSize: _compact ? 15 : 16, align: HorizontalAlignment.Left)
        {
            Name = "HelpRecoveryGuidance",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        guidance.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextPrimary);
        return guidance;
    }

    private VBoxContainer BuildHelpDiagnosticsGroup()
    {
        var group = new VBoxContainer
        {
            Name = "HelpDiagnosticsGroup",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        group.AddThemeConstantOverride(LauncherViewLayoutMetrics.ThemeSeparation, LauncherViewLayoutMetrics.ScaleInt(6, _scale));
        var title = new StyledLabel("Diagnostics", _scale, fontSize: _compact ? LauncherSectionMetrics.CompactVersionSummaryFontSize : LauncherSectionMetrics.ProgressFontSize, align: HorizontalAlignment.Left)
        {
            Name = "HelpDiagnosticsLabel",
        };
        title.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextSecondary);
        group.AddChild(title);
        var actions = BuildActionGrid("HelpDiagnosticsActions");
        MoveTo(actions, _diagnosticsButton);
        _diagnosticsButton.Visible = true;
        var reportBug = new StyledButton("Report a bug on GitHub", _scale, height: LauncherSectionMetrics.SecondaryButtonHeight)
        {
            Name = "ReportBugOnGitHub",
            TooltipText = "Opens a new issue with a redacted log excerpt and copies the full redacted log. Review and submit on GitHub.",
            AccessibilityDescription = "Opens GitHub in your browser with launcher diagnostics prefilled. Nothing is submitted automatically.",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        LauncherButtonStyles.ApplySupportAction(reportBug, _scale);
        reportBug.Pressed += () => ReportBugPressed?.Invoke();
        actions.AddChild(reportBug);
        MoveTo(actions, _showLastErrorButton);
        MoveTo(actions, _copyRawLogButton);
        group.AddChild(actions);
        return group;
    }

    private void UpdateVersionMaintenanceVisibility()
    {
        if (_versionMaintenanceGroup == null)
            return;
        _refreshVersionsButton.Visible = true;
        _versionSelectionGroup.Visible = true;
        _versionMaintenanceGroup.Visible = true;
        UpdateVersionActionAvailability();
    }

    private readonly Dictionary<LauncherDestination, PanelContainer> _statusSlots = new();

    private Control StatusSlot(LauncherDestination destination, Label caption)
    {
        var slot = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, Px(46)),
            MouseFilter = MouseFilterEnum.Pass,
        };
        slot.AddThemeStyleboxOverride("panel", new StyleBoxEmpty());
        caption.VerticalAlignment = VerticalAlignment.Center;
        slot.AddChild(caption);
        _statusSlots.Add(destination, slot);
        return slot;
    }

    internal void ShowInlineStatus(Control banner, bool visible)
    {
        // Trade the page subtitle for progress in the same space. Errors can
        // still expand to their full height, including on the narrowest phone.
        var slot = _statusSlots[_destination];
        if (banner.GetParent() is PanelContainer previous && previous != slot)
        {
            previous.GetChild<Label>(0).Visible = true;
            banner.Reparent(slot, false);
        }
        else if (banner.GetParent() == null)
            slot.AddChild(banner);
        slot.GetChild<Label>(0).Visible = !visible;
        banner.Visible = visible;
    }

    private VBoxContainer BuildDestination(LauncherDestination page)
    {
        var title = page.ToString();
        var destination = new VBoxContainer
        {
            Name = $"{title}Destination",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            Visible = false,
        };
        destination.AddThemeConstantOverride(LauncherViewLayoutMetrics.ThemeSeparation, LauncherViewLayoutMetrics.ScaleInt(_compact ? 10 : 12, _scale));
        AddChild(destination);
        if (title == "Home")
            return destination;
        var heading = new VBoxContainer
        {
            Name = $"{title}DestinationHeader",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        heading.AddThemeConstantOverride("separation", 0);
        var titleLabel = new StyledLabel(title, _scale, fontSize: _compact ? 28 : 34, align: HorizontalAlignment.Left);
        titleLabel.Name = $"{title}DestinationTitle";
        titleLabel.AddThemeColorOverride("font_color", LauncherComponentTheme.TextPrimary);
        heading.AddChild(titleLabel);
        var description = title switch
        {
            "Saves" => "Manage your Steam Cloud saves.",
            "Versions" => "Choose the version Play will launch.",
            "Mods" => "Choose which mods load in Modded mode.",
            _ => "Recovery, graphics and support.",
        };
        var subtitle = new StyledLabel(description, _scale, fontSize: 14, align: HorizontalAlignment.Left)
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        subtitle.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        heading.AddChild(StatusSlot(page, subtitle));
        destination.AddChild(heading);
        return destination;
    }

    private static void MoveTo(Node destination, Node child)
    {
        child.GetParent()?.RemoveChild(child);
        destination.AddChild(child);
    }

    internal void SetDestination(LauncherDestination destination)
    {
        _destination = destination;
        ApplyDestinationVisibility();
    }

    private void ApplyDestinationVisibility()
    {
        _homeDestination.Visible = _destination == LauncherDestination.Home && (_launchButton.Visible || _retryButton.Visible);
        UpdateDashboardActions();
        _savesDestination.Visible = _destination == LauncherDestination.Saves;
        _versionsDestination.Visible = _destination == LauncherDestination.Versions;
        _modsDestination.Visible = _destination == LauncherDestination.Mods;
        _helpDestination.Visible = _destination == LauncherDestination.Help;
    }

    internal event Action<LauncherDestination> HomeDestinationPressed;
}
