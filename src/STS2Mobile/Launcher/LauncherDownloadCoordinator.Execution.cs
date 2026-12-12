using System;
using System.Threading.Tasks;
using STS2Mobile.Patches;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher;

internal sealed partial class LauncherDownloadCoordinator
{
    internal async Task<LauncherInstallRoute?> InspectSelectedAsync()
    {
        var branch = LauncherPreferences.ReadGameBranch();
        var overlay = _view.LockPreparationInteraction();
        try
        {
            LauncherInstallRoute? current = null;
            LauncherInstallRoute route = default;
            var publish = _model.BindCurrentDownloadCallback(() => current = route);
            route = await Task.Run(() => LauncherGameFiles.InspectInstall(_model.DataDir, branch));
            if (LauncherPreferences.ReadGameBranch() == branch && !_model.SelectedVersionOperationIsRunning)
                publish();
            return current;
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Launcher] Installed game inspection failed: {ex}");
            _view.SetStatus("Game files could not be checked. Try again.", LauncherStatusSeverity.Error);
            _view.ShowRetry();
            return null;
        }
        finally
        {
            overlay.Release();
        }
    }

    internal bool HandleRecovery(LauncherInstallRoute route, Action afterRepair = null)
    {
        switch (route)
        {
            case LauncherInstallRoute.Repair:
                DownloadViewUpdate.AutomaticRepairStarted().Apply(_view, _launch);
                _automaticRepairContinuation = afterRepair;
                _ = RunSelectedVersionOperationAsync(LauncherPreferences.ReadGameBranch(), route);
                return true;
            case LauncherInstallRoute.Resume:
                _view.HideActions();
                _view.SetStatus("The selected version has an unfinished download. Resume to keep downloaded progress.", LauncherStatusSeverity.Information);
                DownloadViewUpdate.Ready(ResumeDownloadButtonText).Apply(_view, _launch);
                return true;
            case LauncherInstallRoute.Redownload:
                _view.HideActions();
                _view.SetStatus(RedownloadRequiredStatus, LauncherStatusSeverity.Warning);
                ShowRedownloadSelectedVersionAction();
                return true;
            default:
                return false;
        }
    }

    internal async Task ShowSelectedVersionAsync()
    {
        var route = await InspectSelectedAsync();
        if (!route.HasValue || HandleRecovery(route.Value)) return;
        if (route == LauncherInstallRoute.Ready)
        {
            _launch.ShowReadyToLaunch(LauncherLaunchCoordinator.ReadyMessage, LaunchUpdateAction.Visible, LauncherStatusSeverity.Ready);
            return;
        }

        _view.SetStatus("Download the selected branch to continue.", LauncherStatusSeverity.Warning);
        _view.HideActions();
        DownloadViewUpdate.Ready(DownloadGameFilesButtonText).Apply(_view, _launch);
    }

    private async Task RunSelectedVersionOperationAsync(
        string branch,
        LauncherInstallRoute route
    )
    {
        var automaticRepairOnly = route == LauncherInstallRoute.Repair;
        try
        {
            LauncherLaunchMarkers.RecordPhase(
                automaticRepairOnly
                    ? "automatic PCK repair requested"
                    : "game download requested",
                $"branch={branch}; localRepairOnly={automaticRepairOnly}"
            );
            LauncherLaunchReadinessCache.Clear(
                automaticRepairOnly
                    ? "automatic PCK repair requested"
                    : "game download requested"
            );
            if (!automaticRepairOnly)
                _view.ShowDownloadProgress("Connecting to Steam...");
            var operation = _model.StartDownloadAsync(branch, route);
            _view.SetDownloadPauseAvailable(_model.CanPauseDownload);
            await operation;
        }
        catch (Exception ex)
        {
            LauncherLaunchMarkers.RecordPhase(
                automaticRepairOnly
                    ? "automatic PCK repair handler failed"
                    : "game download handler failed",
                ex.GetBaseException().Message
            );
            PatchHelper.Log(
                automaticRepairOnly
                    ? $"[Launcher] Automatic PCK repair handler failed: {ex}"
                    : $"[Launcher] Download handler failed: {ex}"
            );
            FailDownload(new LauncherBranchOperationFailure(branch, ex.GetBaseException().Message));
        }
    }

    internal void UpdateDownloadProgress(DepotDownloader.DownloadProgress progress)
    {
        progress.ApplyTo(_view.SetDownloadProgress);
        _view.SetDownloadPauseAvailable(_model.CanPauseDownload);
    }

    internal void PausePressed() => _ = PauseAsync();

    private async Task PauseAsync()
    {
        if (_pauseRequested || !_model.CanPauseDownload)
            return;
        _pauseRequested = true;
        _view.ShowDownloadPausePending();
        _view.SetStatus("Pausing download. Finishing active requests…", LauncherStatusSeverity.Working);
        try
        {
            await _model.PauseDownloadAsync();
        }
        catch (Exception error)
        {
            PatchHelper.Log($"[Launcher] Pausing download failed: {error}");
            FailDownload(new LauncherBranchOperationFailure(LauncherPreferences.ReadGameBranch(), error.Message));
        }
        finally
        {
            _pauseRequested = false;
        }
    }

    internal void CompleteDownload(LauncherDownloadResult result)
    {
        var (completion, readiness) = result;
        var automaticRepairContinuation = _automaticRepairContinuation;
        _automaticRepairContinuation = null;
        var branch = completion.Branch;
        LauncherLaunchMarkers.RecordPhase(
            "game download completed",
            $"branch={branch}; gameIdentity={completion.GameIdentity.Id}; transaction={completion.TransactionId:D}"
        );
        _refreshGameBranchOptions();
        var readinessProblem = readiness.Ready
            ? readiness.ReadinessProblem
            : "Download finished, but game preparation failed. Redownload the selected version. If it happens again, create a new support report.";
        DownloadViewUpdate.Completed(
            readiness.Ready,
            readinessProblem,
            STS2Mobile.Steam.SteamGameBranch.DisplayName(branch)
        ).Apply(_view, _launch);
        if (!readiness.Ready && !string.IsNullOrWhiteSpace(readiness.ReadinessProblem))
            _view.AppendLog($"Preparation diagnostics: {readiness.ReadinessProblem}");
        var integritySummary = LauncherGameFiles.BranchIntegritySummary(_model.DataDir, branch);
        if (!string.IsNullOrWhiteSpace(integritySummary))
            _view.AppendLog(integritySummary);
        if (readiness.Ready)
            automaticRepairContinuation?.Invoke();
    }

    internal void FailDownload(LauncherBranchOperationFailure failure)
    {
        _automaticRepairContinuation = null;
        var branch = failure.Branch;
        var message = failure.Message;
        LauncherLaunchMarkers.RecordPhase("game download failed", message);
        _refreshGameBranchOptions();
        DownloadViewUpdate.Failed(
            LauncherBranchAvailabilityStatus.CompactFailureMessage(_model.DataDir, message),
            STS2Mobile.Steam.SteamGameBranch.DisplayName(branch)
        ).Apply(_view, _launch);
    }

    internal void CancelDownload(string branch)
    {
        _automaticRepairContinuation = null;
        LauncherLaunchMarkers.RecordPhase("game download cancelled", $"branch={branch}");
        DownloadViewUpdate.Cancelled().Apply(_view, _launch);
    }

    internal void ShowDownloadReadyAction()
        => DownloadViewUpdate.Ready(
            LauncherPendingDownload.Inspect(_model.DataDir, LauncherPreferences.ReadGameBranch()).CanResume
                ? ResumeDownloadButtonText
                : DownloadGameFilesButtonText
        ).Apply(_view, _launch);

    internal void ShowRedownloadSelectedVersionAction()
        => DownloadViewUpdate.Ready(RedownloadSelectedVersionButtonText).Apply(_view, _launch);
}
