using System;
using System.Threading.Tasks;

namespace STS2Mobile.Launcher;

internal sealed partial class LauncherSessionCoordinator
{
    internal void HandleFastPath(LauncherModel.FastPathOutcome outcome)
    {
        switch (outcome)
        {
            case LauncherModel.FastPathOutcome.ReadyToLaunch:
                _view.ShowSavedSteamLogin();
                if (_downloads.TryStartAutomaticRepair()
                    || _downloads.TryShowDownloadRecovery())
                {
                    break;
                }
                _launch.ShowReadyToLaunch(
                    "Ready to play",
                    LaunchUpdateAction.Visible,
                    LauncherStatusSeverity.Ready
                );
                break;

            case LauncherModel.FastPathOutcome.AutoConnect:
                StartAutoConnect();
                break;

            case LauncherModel.FastPathOutcome.ShowLogin:
                _view.SetSteamState(LauncherModel.SessionState.Disconnected);
                ShowLogin();
                break;
        }
    }

    private void StartAutoConnect()
        => StartObservedLauncherTask(
            "Saved Steam credential auto-connect",
            RunAutoConnectAsync,
            ex => LoginFormFailure.AutoConnect().Show(_view, ex)
        );

    private async Task RunAutoConnectAsync()
    {
        var connectTask = _model.ConnectAsync();
        _model.StartConnectionTimeout(StartConnectionTimeout);

        try
        {
            await connectTask;
        }
        catch (Exception ex)
        {
            LoginFormFailure.AutoConnect().Show(_view, ex);
        }
    }
}
