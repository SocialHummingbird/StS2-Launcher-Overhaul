namespace STS2Mobile.Launcher;

internal sealed partial class LauncherLaunchCoordinator
{
    internal void ShowReadyToLaunch(
        string status,
        LaunchUpdateAction updateAction,
        LauncherStatusSeverity severity
    )
    {
        STS2Mobile.PatchHelper.Log("[Launcher] Ready-to-launch UI phase: set status");
        _view.SetStatus(status, severity);
        STS2Mobile.PatchHelper.Log("[Launcher] Ready-to-launch UI phase complete: set status");
        STS2Mobile.PatchHelper.Log("[Launcher] Ready-to-launch UI phase: show launch actions");
        ShowLaunchActions(updateAction);
        STS2Mobile.PatchHelper.Log("[Launcher] Ready-to-launch UI phase complete: show launch actions");
        STS2Mobile.PatchHelper.Log("[Launcher] Ready-to-launch UI phase: previous launch warning");
        _diagnostics.ShowPreviousLaunchWarningIfNeeded();
        STS2Mobile.PatchHelper.Log("[Launcher] Ready-to-launch UI phase complete: previous launch warning");
    }

    internal void ShowLaunchActions(LaunchUpdateAction updateAction)
    {
        _view.ShowLaunchActions(
            "Play",
            updateAction == LaunchUpdateAction.Visible
        );
    }

    internal const string ReadyMessage = "Ready to play. Runtime preparation is checked before launch.";
}
