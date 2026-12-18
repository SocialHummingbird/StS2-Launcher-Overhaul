using System;
using System.Threading.Tasks;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher;

internal sealed partial class LauncherController
{
    private LauncherSaveSyncOperation _saveSync;
    private bool _saveSyncUiAvailable = true;
    private LauncherSaveSyncPresentation _saveSyncPresentation;
    private LauncherSaveSyncPresentation _saveSyncPresentationBeforeOperation;
    private bool _saveSyncPresentationInitialized;

    private void LaunchPressed()
        => LaunchAfterSaveSync(() => LaunchOrRepair(_launch.LaunchPressed));

    private void SafeLaunchPressed()
        => LaunchAfterSaveSync(() => LaunchOrRepair(_launch.SafeLaunchPressed));

    private async void LaunchOrRepair(Action launch)
    {
        var route = await _downloads.InspectSelectedAsync();
        if (!route.HasValue || _downloads.HandleRecovery(route.Value, launch)) return;
        launch();
    }

    private async void SessionRetryPressed()
    {
        try
        {
            var fastPathReady = await _session.RetryPressedAsync();
            if (!fastPathReady.HasValue)
                return;
            RefreshSaveSyncPresentation();
            if (fastPathReady.Value)
                StartAutomaticSaveSync();
        }
        catch (Exception error)
        {
            STS2Mobile.PatchHelper.Log($"[Launcher] Session retry failed: {error}");
            _view.SetStatus("Steam retry failed. Try again or create a support report.", LauncherStatusSeverity.Error);
            _view.AppendLog(error.GetBaseException().Message);
            _view.ShowRetry();
        }
    }

    internal void CancelSaveSyncForLauncherExit()
    {
        _saveSyncUiAvailable = false;
        _saveSync?.Cancel();
    }

    private void SaveSyncNowPressed()
        => StartSaveSync(SaveSyncService.SyncRequest.Reconcile, overwriteConfirmed: false);

    private void SavePullPressed()
        => StartSaveSync(SaveSyncService.SyncRequest.Pull, overwriteConfirmed: false);

    private void SavePushPressed()
        => StartSaveSync(SaveSyncService.SyncRequest.Push, overwriteConfirmed: false);

    private void StartAutomaticSaveSync()
    {
        if (!_model.TryBeginAutomaticSaveSync())
            return;

        StartSaveSync(
            SaveSyncService.SyncRequest.Reconcile,
            overwriteConfirmed: false
        );
    }

    private void RefreshSaveSyncPresentation()
    {
        if (_saveSync != null)
            return;

        ApplySaveSyncPresentation(
            LauncherSaveSyncPresentation.FromStatus(
                SaveSyncService.GetStatusSnapshot()
            )
        );
    }

    private void StartSaveSync(
        SaveSyncService.SyncRequest request,
        bool overwriteConfirmed
    )
    {
        if (_saveSync != null || !_saveSyncUiAvailable)
            return;

        if (!SaveSyncService.TryGetActive(out var service))
        {
            ApplySaveSyncPresentation(
                LauncherSaveSyncPresentation.FromStatus(
                    SaveSyncService.GetStatusSnapshot()
                )
            );
            return;
        }

        if (!_saveSyncPresentationInitialized)
        {
            ApplySaveSyncPresentation(
                LauncherSaveSyncPresentation.FromStatus(
                    SaveSyncService.GetStatusSnapshot()
                )
            );
        }
        _saveSyncPresentationBeforeOperation = _saveSyncPresentation;
        _view.SetSaveSyncControlsDisabled(true);
        ApplySaveSyncPresentation(
            LauncherSaveSyncPresentation.Syncing()
        );
        _saveSync = new LauncherSaveSyncOperation(_runOnMainThread, progress =>
            ApplySaveSyncPresentation(LauncherSaveSyncPresentation.Syncing(progress)));
        _ = RunSaveSyncAsync(service, request, overwriteConfirmed, _saveSync);
    }

    private async Task RunSaveSyncAsync(
        SaveSyncService service,
        SaveSyncService.SyncRequest request,
        bool overwriteConfirmed,
        LauncherSaveSyncOperation operation
    )
    {
        SaveSyncService.SyncResult result = default;
        try
        {
            result = await Task.Run(() => service.SyncAsync(request, overwriteConfirmed,
                localWritesAreStopped: true, operation.Token, operation.Report)).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Cloud] Manual synchronization task failed: {ex.GetType().Name}");
            SaveSyncService.ReportFailure(SaveSyncService.SyncFailureKind.Other);
        }

        _runOnMainThread(() =>
        {
            _saveSync = null;
            if (_saveSyncUiAvailable)
            {
                FinishSaveSync(request, result);
                if (!result.Success && operation.LaunchPending)
                    _view.SetStatus("Play paused. Check Steam Cloud in Saves, then press Play again.", LauncherStatusSeverity.Warning);
            }
            operation.Finish(_saveSyncUiAvailable && result.Success);
        });
    }

    private void FinishSaveSync(
        SaveSyncService.SyncRequest request,
        SaveSyncService.SyncResult result
    )
    {
        _view.SetSaveSyncControlsDisabled(false);

        if (SaveSyncService.CloudReadOnly && result.Outcome == SaveSyncService.SyncOutcome.Push)
        {
            ApplySaveSyncPresentation(LauncherSaveSyncPresentation.ChangesQueued(
                SaveSyncService.GetStatusSnapshot()));
            return;
        }

        if (result.Prompt == SaveSyncService.SyncPrompt.ChooseSource)
        {
            ApplySaveSyncPresentation(
                LauncherSaveSyncPresentation.Conflict(
                    SaveSyncService.GetStatusSnapshot()
                )
            );
            if (SaveSyncService.CloudReadOnly)
            {
                _view.ShowGetSavesOverwriteConfirmation(
                    () => StartSaveSync(SaveSyncService.SyncRequest.Pull, overwriteConfirmed: true),
                    RestoreSaveSyncPresentationBeforeOperation
                );
                return;
            }
            _view.ShowSaveSyncConflict(
                () => StartSaveSync(
                    SaveSyncService.SyncRequest.Pull,
                    overwriteConfirmed: true
                ),
                () => StartSaveSync(
                    SaveSyncService.SyncRequest.Push,
                    overwriteConfirmed: true
                )
            );
            return;
        }

        if (result.Prompt == SaveSyncService.SyncPrompt.ConfirmOverwrite)
        {
            RestoreSaveSyncPresentationBeforeOperation();
            if (request == SaveSyncService.SyncRequest.Pull)
            {
                _view.ShowGetSavesOverwriteConfirmation(
                    () => StartSaveSync(request, overwriteConfirmed: true),
                    RestoreSaveSyncPresentationBeforeOperation
                );
            }
            else
            {
                _view.ShowSendSavesOverwriteConfirmation(
                    () => StartSaveSync(request, overwriteConfirmed: true),
                    RestoreSaveSyncPresentationBeforeOperation
                );
            }
            return;
        }

        if (result.Canceled)
        {
            RestoreSaveSyncPresentationBeforeOperation();
            return;
        }

        if (!result.Success)
        {
            ApplySaveSyncPresentation(
                result.FailureKind == SaveSyncService.SyncFailureKind.Offline
                    ? LauncherSaveSyncPresentation.Offline(
                        SaveSyncService.GetStatusSnapshot()
                    )
                    : result.FailureKind
                        == SaveSyncService.SyncFailureKind.Authentication
                        ? LauncherSaveSyncPresentation.SignInRequired()
                        : LauncherSaveSyncPresentation.SyncFailed(
                        SaveSyncService.GetStatusSnapshot()
                    )
            );
            return;
        }

        ApplySaveSyncPresentation(
            LauncherSaveSyncPresentation.FromStatus(
                SaveSyncService.GetStatusSnapshot()
            )
        );
    }


    private void ApplySaveSyncPresentation(LauncherSaveSyncPresentation presentation)
    {
        _saveSyncPresentation = presentation;
        _saveSyncPresentationInitialized = true;
        _view.SetSaveSyncPresentation(presentation);
    }

    private void RestoreSaveSyncPresentationBeforeOperation()
        => ApplySaveSyncPresentation(_saveSyncPresentationBeforeOperation);

    private void LaunchAfterSaveSync(Action launch)
    {
        if (_saveSync == null)
        {
            launch();
            return;
        }

        _saveSync.LaunchWhenReady(launch);
        _view.SetStatus("Keep the launcher open. Play will start when saves finish syncing.", LauncherStatusSeverity.Working);
    }
}
