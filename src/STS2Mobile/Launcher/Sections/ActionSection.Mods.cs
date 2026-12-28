using Godot;
using System.Linq;
using STS2Mobile;
using STS2Mobile.Launcher;
using STS2Mobile.Launcher.Components;
using STS2Mobile.Steam;
using System;

namespace STS2Mobile.Launcher.Sections;
internal sealed partial class ActionSection
{
    private readonly Theme _modSwitchTheme = new();

    private void ConfigureModSwitches(float scale)
    {
        var on = LauncherIcons.Switch(true, scale);
        var off = LauncherIcons.Switch(false, scale);
        _modSwitchTheme.SetIcon("checked", "CheckButton", on);
        _modSwitchTheme.SetIcon("unchecked", "CheckButton", off);
        _modSwitchTheme.SetIcon("checked_disabled", "CheckButton", on);
        _modSwitchTheme.SetIcon("unchecked_disabled", "CheckButton", off);
    }

    private sealed class ModRowControls
    {
        internal ModRowControls(PanelContainer container, Label title, Label source, Label runtimeResult, CheckButton enabledToggle, Label lockedState)
        {
            Container = container;
            Title = title;
            Source = source;
            RuntimeResult = runtimeResult;
            EnabledToggle = enabledToggle;
            LockedState = lockedState;
        }

        internal PanelContainer Container { get; }
        internal Label Title { get; }
        internal Label Source { get; }
        internal Label RuntimeResult { get; }
        internal CheckButton EnabledToggle { get; }
        internal Label LockedState { get; }
        internal string Key { get; set; }
        internal bool CanChange { get; set; }
    }

    private void ShowModsControls()
    {
        // Selection and discovery are local state. Keep them available even when
        // account, download, or mod loading state prevents a normal launch.
        _modsGroup.Visible = true;
        _workshopSyncButton.Visible = true;
        _workshopClearButton.Visible = true;
    }

    internal void SetModsPresentationChecking()
    {
        // Keep the last measured height while the asynchronous scan replaces
        // the summary. A shorter placeholder would clamp the scroll offset.
        if (_modsLaunchSummaryLabel.IsVisibleInTree())
            _modsLaunchSummaryLabel.CustomMinimumSize = new Vector2(0, _modsLaunchSummaryLabel.Size.Y);
        _modsLaunchSummaryLabel.Text = "Checking mod files...";
        _homeSaveNamespace = LauncherModsPresentationState.PendingSaveNamespaceLabel;
        UpdateDashboardDetails();
        foreach (var row in _modRows)
        {
            if (row.RuntimeResult.IsVisibleInTree())
                row.RuntimeResult.CustomMinimumSize = new Vector2(0, row.RuntimeResult.Size.Y);
            row.RuntimeResult.Text = "Checking last launch result...";
        }
    }

    internal void SetModsPresentation(LauncherModsPresentation presentation)
    {
        if (presentation == null)
            return;
        _modsPresentation = presentation;
        var moddedMode = presentation.Mode == LauncherModPlayMode.Modded;
        var enabledModCount = presentation.EnabledCount == 1 ? "1 mod" : $"{presentation.EnabledCount} mods";
        var saveSummary = presentation.SaveNamespaceLabel is "Modded saves" or "Vanilla saves"
            ? "Uses " + presentation.SaveNamespaceLabel : presentation.SaveNamespaceLabel;
        _modsLaunchSummaryLabel.CustomMinimumSize = Vector2.Zero;
        _modsLaunchSummaryLabel.Text = presentation.NeedsModSelection ? LauncherModSelectionState.NoModsSelectedMessage
            : moddedMode ? $"{saveSummary} \u00B7 {enabledModCount} enabled" : saveSummary;
        _homeSaveNamespace = PresentationText(presentation.SaveNamespaceLabel, moddedMode
            ? LauncherModsPresentationState.PendingSaveNamespaceLabel : "Vanilla saves");
        RefreshModModeButtons(moddedMode);
        UpdateDashboardMods(presentation);
        ApplyContextualPlayLabel();
        RefreshModList(presentation.Mods);
        UpdateBranchHelpText();
    }

    private void OnPlayPressed()
    {
        if (_modsPresentation?.NeedsModSelection == true)
            HomeDestinationPressed?.Invoke(LauncherDestination.Mods);
        else
            LaunchPressed?.Invoke();
    }

    private void ApplyContextualPlayLabel()
    {
        SetCompactActionButtonText(_launchButton, _modsPresentation?.NeedsModSelection == true ? "Choose mods"
            : _modsPresentation?.Mode == LauncherModPlayMode.Modded ? "Play Modded" : "Play Vanilla");
    }

    private void RefreshModModeButtons(bool moddedMode)
    {
        _homeVanilla.SetPressedNoSignal(!moddedMode);
        _homeModded.SetPressedNoSignal(moddedMode);
        ApplyToggle(_playVanillaButton, !moddedMode, "Vanilla");
        ApplyToggle(_playModdedButton, moddedMode, "Modded");
        _playVanillaButton.AccessibilityName = "Vanilla";
        _playVanillaButton.AccessibilityDescription = !moddedMode ? "Selected mode" : "";
        _playModdedButton.AccessibilityName = "Modded";
        _playModdedButton.AccessibilityDescription = moddedMode ? "Selected mode" : "";
    }

    private void RefreshModList(System.Collections.Generic.IReadOnlyList<LauncherModPresentationItem> mods)
    {
        PatchHelper.Log("[Launcher] Mods refresh phase: update truthful mod rows");
        var visibleMods = (mods ?? System.Array.Empty<LauncherModPresentationItem>()).ToArray();
        EnsureModToggleSlots(visibleMods.Length);
        // Hiding a reused row makes Godot drop keyboard and gamepad focus.
        for (var i = visibleMods.Length; i < _modRows.Count; i++)
        {
            var row = _modRows[i];
            row.Key = null;
            row.CanChange = false;
            row.Container.Visible = false;
            row.Container.TooltipText = "";
            row.EnabledToggle.AccessibilityDescription = "";
        }

        var index = 0;
        foreach (var mod in visibleMods)
        {
            if (index >= _modRows.Count)
                break;
            var row = _modRows[index];
            var title = string.IsNullOrWhiteSpace(mod.Title) ? mod.Id : mod.Title;
            var source = string.IsNullOrWhiteSpace(mod.Source) ? "Unknown source" : mod.Source;
            if (!mod.Installed)
                source += " \u00B7 files missing";
            var result = RuntimeResultText(mod);
            if (row.Key != mod.Key && row.EnabledToggle.HasFocus())
                row.EnabledToggle.ReleaseFocus();
            row.Key = mod.Key;
            row.CanChange = mod.CanChange;
            row.Container.Visible = true;
            row.Title.Text = title;
            row.Source.Text = source;
            row.RuntimeResult.CustomMinimumSize = Vector2.Zero;
            row.RuntimeResult.Text = result;
            var failed = !mod.IsLastLaunchStale && mod.LastLaunchState is
                LauncherModLastLaunchState.Failed or LauncherModLastLaunchState.AssemblyFailed or LauncherModLastLaunchState.LoadedWithErrors;
            row.RuntimeResult.AddThemeColorOverride("font_color",
                failed ? LauncherComponentTheme.OrangeHot : LauncherComponentTheme.TextSecondary);
            row.EnabledToggle.Visible = mod.CanChange;
            row.EnabledToggle.SetPressedNoSignal(mod.Enabled);
            row.EnabledToggle.Text = mod.Enabled ? "Enabled" : "Disabled";
            row.EnabledToggle.AccessibilityName = title;
            var detail = PresentationText(mod.Detail, result);
            row.EnabledToggle.AccessibilityDescription = $"{row.EnabledToggle.Text} for Modded mode. {source}. {result}. {detail}";
            row.LockedState.Visible = !mod.CanChange;
            row.LockedState.Text = mod.LockedState;
            row.LockedState.AccessibilityDescription = $"{title}. {source}. {result}. {detail}";
            row.Container.TooltipText = detail;
            index++;
        }

        ApplyContextControlsDisabled();
        PatchHelper.Log($"[Launcher] Mods refresh phase: truthful mod rows complete count={index}");
    }

    private void EnsureModToggleSlots(int count)
    {
        while (_modRows.Count < count)
        {
            var slot = _modRows.Count;
            var panel = new PanelContainer
            {
                Name = "ModRow",
                // Let the enclosing ScrollContainer receive drags over the card.
                MouseFilter = Control.MouseFilterEnum.Pass,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                Visible = false,
            };
            var surface = LauncherStyleBoxes.MakeFilled(LauncherComponentTheme.ButtonNormal, Px(12));
            panel.AddThemeStyleboxOverride(LauncherComponentTheme.Panel, surface);
            var margin = new MarginContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            var horizontalMargin = Px(12);
            var verticalMargin = Px(10);
            margin.AddThemeConstantOverride("margin_left", horizontalMargin);
            margin.AddThemeConstantOverride("margin_right", horizontalMargin);
            margin.AddThemeConstantOverride("margin_top", verticalMargin);
            margin.AddThemeConstantOverride("margin_bottom", verticalMargin);
            panel.AddChild(margin);
            var content = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            content.AddThemeConstantOverride("separation", LauncherViewLayoutMetrics.ScaleInt(3, _scale));
            margin.AddChild(content);
            var header = new HBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            };
            header.AddThemeConstantOverride("separation", LauncherViewLayoutMetrics.ScaleInt(8, _scale));
            content.AddChild(header);
            var identity = Column("ModIdentity", 2);
            identity.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            header.AddChild(identity);
            var title = new StyledLabel("", _scale, fontSize: 15, align: HorizontalAlignment.Left)
            {
                Name = "ModName",
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            title.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextPrimary);
            identity.AddChild(title);
            var enabledToggle = new CheckButton
            {
                Name = "ModEnabledToggle",
                CustomMinimumSize = new Vector2(0, Px(48)),
                MouseFilter = Control.MouseFilterEnum.Pass,
                ToggleMode = true,
                FocusMode = Control.FocusModeEnum.All,
            };
            enabledToggle.AddThemeFontSizeOverride(LauncherComponentTheme.FontSize, LauncherViewLayoutMetrics.ScaleInt(_compact ? 13 : 14, _scale));
            enabledToggle.Pressed += () => ToggleModAtIndex(slot);
            header.AddChild(enabledToggle);
            var lockedState = new StyledLabel("", _scale, fontSize: _compact ? 13 : 14)
            {
                Name = "ModLockedState",
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            lockedState.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.CyanAccent);
            header.AddChild(lockedState);
            var source = new StyledLabel("", _scale, fontSize: 12, align: HorizontalAlignment.Left)
            {
                Name = "ModSource",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            source.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextMuted);
            identity.AddChild(source);
            var runtimeResult = new StyledLabel("", _scale, fontSize: 13, align: HorizontalAlignment.Left)
            {
                Name = "ModRuntimeResult",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
            };
            runtimeResult.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextSecondary);
            content.AddChild(runtimeResult);
            _modsList.AddChild(panel);
            _modRows.Add(new ModRowControls(panel, title, source, runtimeResult, enabledToggle, lockedState));
        }
    }

    private static string RuntimeResultText(LauncherModPresentationItem mod) => mod.IsLastLaunchStale ? "Not run with this setup" : mod.LastLaunchState switch
    {
        LauncherModLastLaunchState.LoadedLastLaunch => "Loaded last launch",
        LauncherModLastLaunchState.LoadedWithErrors => "Loaded with errors last launch",
        LauncherModLastLaunchState.AssemblyFailed => "DLL failed to initialize last launch. Check for a compatible update.",
        LauncherModLastLaunchState.Failed => "Failed last launch",
        LauncherModLastLaunchState.Skipped => "Skipped last launch",
        LauncherModLastLaunchState.NotRun => "Not run last launch",
        _ => "Not run with this setup",
    };
    private void SetModPlayMode(LauncherModPlayMode mode)
    {
        LauncherModSelectionState.SetPlayMode(mode);
        ModsSelectionChanged?.Invoke();
    }

    private void ToggleMod(string key, bool enabled)
    {
        LauncherModSelectionState.SetModEnabled(key, enabled);
        ModsSelectionChanged?.Invoke();
    }

    private void ToggleModAtIndex(int index)
    {
        if (index < 0 || index >= _modRows.Count)
            return;
        var row = _modRows[index];
        var key = row.Key;
        if (string.IsNullOrWhiteSpace(key) || !row.CanChange)
            return;
        var selection = LauncherModSelectionState.Load();
        var selected = selection.EnabledMods.TryGetValue(key, out var enabled) && enabled;
        ToggleMod(key, !selected);
    }

    private readonly record struct ModsControls(
        VBoxContainer Group,
        Button PlayVanillaButton,
        Button PlayModdedButton,
        Label LaunchSummaryLabel,
        VBoxContainer ModsList,
        Button WorkshopBrowseButton,
        Button WorkshopSyncButton,
        Button WorkshopClearButton
    );

    private ModsControls BuildModsControls(float scale, bool compact)
    {
        var group = BuildActionGroup(scale);
        group.Name = "ModsControls";
        group.Visible = false;
        var modeParent = new HBoxContainer();
        modeParent.AddThemeConstantOverride("separation", Px(6));
        group.AddChild(modeParent);
        var playVanillaButton = AddActionButton(modeParent, "Vanilla", scale, () => SetModPlayMode(LauncherModPlayMode.Vanilla));
        LauncherButtonStyles.ApplySupportAction(playVanillaButton, scale);
        var playModdedButton = AddActionButton(modeParent, "Modded", scale, () => SetModPlayMode(LauncherModPlayMode.Modded));
        LauncherButtonStyles.ApplySupportAction(playModdedButton, scale);
        var launchSummaryLabel = new StyledLabel("Uses Vanilla saves", scale, fontSize: compact ? 14 : 15, align: HorizontalAlignment.Left)
        {
            Name = "ModsLaunchSummary",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        launchSummaryLabel.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextPrimary);
        group.AddChild(launchSummaryLabel);

        var workshopUrl = $"https://steamcommunity.com/workshop/browse/?appid={SteamGameApp.AppId}";
        var browse = AddActionButton(group, "Browse Steam Workshop ↗", scale,
            () => WorkshopBrowseRequested?.Invoke(workshopUrl));
        browse.AccessibilityName = "Browse Steam Workshop";
        browse.AccessibilityDescription = "Open the Slay the Spire 2 Workshop on Steam.";
        browse.TooltipText = workshopUrl;
        LauncherButtonStyles.ApplySupportAction(browse, scale);
        var hint = new StyledLabel(
            "Subscribe on Steam with the same account, then return here and tap Update Workshop mods.",
            scale, fontSize: compact ? 14 : 15, align: HorizontalAlignment.Left)
        {
            Name = "WorkshopSubscriptionHint",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        hint.AddThemeColorOverride(LauncherViewLayoutMetrics.ThemeFontColor, LauncherComponentTheme.TextSecondary);
        group.AddChild(hint);

        var modsList = new VBoxContainer
        {
            Name = "ModsList",
            Theme = _modSwitchTheme,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        modsList.AddThemeConstantOverride("separation", Px(8));
        var workshopSyncButton = AddActionButton(group, "Update Workshop mods", scale, () => WorkshopSyncPressed?.Invoke());
        workshopSyncButton.AccessibilityName = "Update Workshop mods";
        LauncherButtonStyles.ApplyPrimaryAction(workshopSyncButton, scale);
        SetCompactActionButtonText(workshopSyncButton, workshopSyncButton.Text);
        group.AddChild(modsList);
        var workshopClearButton = AddActionButton(group, "Remove Workshop files…", scale, () => WorkshopClearPressed?.Invoke());
        LauncherButtonStyles.ApplySupportAction(workshopClearButton, scale);
        workshopClearButton.AddThemeColorOverride("font_color", new Color("#ffb4a5"));
        workshopClearButton.AccessibilityName = "Remove downloaded Workshop mods\u2026";
        workshopClearButton.TooltipText = "Review before removing downloaded Workshop mods.";
        workshopClearButton.AccessibilityDescription = workshopClearButton.TooltipText;
        AddChild(group);
        return new ModsControls(group, playVanillaButton, playModdedButton, launchSummaryLabel, modsList, browse, workshopSyncButton, workshopClearButton);
    }
}
