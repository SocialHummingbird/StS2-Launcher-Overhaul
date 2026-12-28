using Godot;
using STS2Mobile.Launcher.Components;

namespace STS2Mobile.Launcher.Sections;

internal sealed partial class ActionSection
{
    private SaveSyncProgressView _saveProgress;
    private SaveSyncProgressView _homeSaveProgress;
    private StyledLabel _saveInstructions;
    private static string SaveInstructions => Steam.SaveSyncService.CloudReadOnly
        ? "WSS test · Steam Cloud is download-only. New progress stays in this app. Vanilla and modded saves remain separate."
        : "Vanilla and modded saves are separate. Both sync automatically.";

    private (
        VBoxContainer Group,
        Button SyncNowButton,
        Button PullButton,
        Button PushButton,
        Label Status,
        GridContainer Details,
        Label LocalState,
        Label SteamState
    ) BuildSaveSyncControls(float scale, bool compact)
    {
        var group = BuildActionGroup(scale);
        group.Name = "SaveSyncPresentation";
        AddChild(group);

        var summary = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
        var surface = LauncherStyleBoxes.MakeFilled(LauncherComponentTheme.ButtonNormal, Px(12));
        surface.SetContentMarginAll(Px(14));
        summary.AddThemeStyleboxOverride("panel", surface);
        var content = Column("SaveSummary", 6);
        summary.AddChild(content);
        group.AddChild(summary);
        _saveInstructions = new StyledLabel(
            SaveInstructions,
            scale,
            fontSize: compact ? 12 : 13,
            align: HorizontalAlignment.Left
        )
        {
            Name = "SaveNamespaceExplanation",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _saveInstructions.AddThemeColorOverride(
            "font_color",
            LauncherComponentTheme.TextSecondary
        );
        content.AddChild(_saveInstructions);

        var status = new StyledLabel(
            "Not synced yet",
            scale,
            fontSize: compact ? 15 : 16,
            align: HorizontalAlignment.Left
        )
        {
            Name = "SaveSyncHeadline",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        status.AddThemeColorOverride("font_color", LauncherComponentTheme.TextPrimary);
        content.AddChild(status);
        // Leave room for two lines on a phone and for the progress track in
        // both states. Longer warnings still increase the natural minimum.
        _saveInstructions.ReserveWrapSpace(Px(430));
        status.ReserveWrapSpace(Px(430));
        var track = new Control { CustomMinimumSize = new Vector2(0, Px(5)), MouseFilter = MouseFilterEnum.Ignore };
        content.AddChild(track);
        _saveProgress = new SaveSyncProgressView(scale, compact, inline: true);
        track.AddChild(_saveProgress);
        _saveProgress.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var details = BuildStateRows(scale);
        details.Name = "SaveSyncDetails";
        details.Visible = false;
        group.AddChild(details);
        var localState = AddStateRow(
            details,
            "This device",
            "Checking...",
            "SaveLocalState",
            scale,
            compact
        );
        var steamState = AddStateRow(
            details,
            "Steam Cloud",
            "Checking...",
            "SaveSteamState",
            scale,
            compact
        );

        var actions = BuildActionGroup(scale);
        actions.Name = "SaveSyncActions";
        group.AddChild(actions);

        var syncNow = AddActionButton(
            actions,
            "Sync now",
            scale,
            () => SaveSyncNowPressed?.Invoke()
        );
        syncNow.AccessibilityName = "Sync now";
        LauncherButtonStyles.ApplyPrimaryAction(syncNow, scale);

        var manualActions = BuildActionGrid("SaveManualActions");
        actions.AddChild(manualActions);

        var pull = AddActionButton(
            manualActions,
            "Get saves from Steam",
            scale,
            () => SavePullPressed?.Invoke()
        );
        pull.AccessibilityName = "Get saves from Steam";
        LauncherButtonStyles.ApplySupportAction(pull, scale);

        var push = AddActionButton(
            manualActions,
            "Send saves to Steam",
            scale,
            () => SavePushPressed?.Invoke()
        );
        push.AccessibilityName = "Send saves to Steam";
        if (Steam.SaveSyncService.CloudReadOnly) push.Visible = false;
        LauncherButtonStyles.ApplySupportAction(push, scale);

        return (
            group,
            syncNow,
            pull,
            push,
            status,
            details,
            localState,
            steamState
        );
    }

    internal void SetSaveSyncControlsDisabled(bool disabled)
    {
        _saveSyncNowButton.Disabled = disabled;
        _homeSaveSync.Disabled = disabled;
        _savePullButton.Disabled = disabled;
        _savePushButton.Disabled = disabled || Steam.SaveSyncService.CloudReadOnly;
    }

    internal void SetSaveSyncPresentation(LauncherSaveSyncPresentation presentation)
    {
        _saveInstructions.Text = presentation.Progress != null && !Steam.SaveSyncService.CloudReadOnly
            ? "Keep the launcher open until sync finishes." : SaveInstructions;
        _saveSyncStatus.Text = PresentationText(
            presentation.Summary,
            "Not synced yet"
        );
        _saveSyncStatus.SetMeta("save_sync_state", presentation.State.ToString());
        _saveSyncDetails.Visible = presentation.ShowEndpointDetails;
        _saveProgress.UpdateProgress(presentation.Progress);
        _homeSaveProgress.UpdateProgress(presentation.Progress);
        _saveLocalState.Text = PresentationText(
            presentation.LocalState,
            "Saved locally"
        );
        _saveSteamState.Text = PresentationText(
            presentation.SteamState,
            "Not checked"
        );
        // A percentage stays readable on narrow displays even for large save histories.
        // The full file counts remain on Saves and in the accessible progress description.
        _homeSyncState = PresentationText(presentation.HomeState, "Not synced yet");
        if (presentation.Progress is { Total: > 0 } progress)
        {
            var stage = progress.Stage switch
            {
                "Downloading saves" => "Downloading",
                "Uploading saves" => "Uploading",
                _ => progress.Stage,
            };
            _homeSyncState = $"{stage} · {100L * progress.Completed / progress.Total}%";
        }
        UpdateDashboardDetails();
    }

    private static GridContainer BuildStateRows(float scale)
    {
        var rows = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        rows.AddThemeConstantOverride(
            "h_separation",
            LauncherViewLayoutMetrics.ScaleInt(12, scale)
        );
        rows.AddThemeConstantOverride(
            "v_separation",
            LauncherViewLayoutMetrics.ScaleInt(8, scale)
        );
        return rows;
    }

    private static Label AddStateRow(
        GridContainer rows,
        string title,
        string value,
        string valueName,
        float scale,
        bool compact
    )
    {
        var titleLabel = new StyledLabel(
            title,
            scale,
            fontSize: compact ? 12 : 13,
            align: HorizontalAlignment.Left
        );
        titleLabel.AddThemeColorOverride("font_color", LauncherComponentTheme.TextSecondary);
        rows.AddChild(titleLabel);

        var valueLabel = new StyledLabel(
            value,
            scale,
            fontSize: compact ? 12 : 13,
            align: HorizontalAlignment.Left
        )
        {
            Name = valueName,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        valueLabel.AddThemeColorOverride("font_color", LauncherComponentTheme.TextPrimary);
        rows.AddChild(valueLabel);
        return valueLabel;
    }
}
