using System;
using Godot;
using STS2Mobile.Patches;

namespace STS2Mobile.Launcher;

internal sealed partial class LauncherUI
{
    internal void Initialize()
    {
        LauncherLaunchMarkers.RecordPhase("launcher ui initialize", "Building managed launcher UI");
        ZIndex = LauncherZIndex;
        AndroidBridgeDispatcher.RegisterCurrentThread();
        if (OperatingSystem.IsAndroid())
        {
            AndroidGodotAppBridge.NotifyLauncherUiActive(true);
#if ISOLATED_LAUNCHER
            if (Steam.TrialGameplayStore.Enabled(AndroidGodotAppBridge.GetExternalFilesDirPath()))
                PatchHelper.Log("[Playtest] Disposable saves enabled for this trial");
#endif
            _launcherImeActiveSignalled = true;
        }

        var viewportSize = GetViewportSize();
        _lastViewportSize = viewportSize;
        SetAnchorsPreset(LayoutPreset.FullRect);
        Size = viewportSize;
        var layoutProfile = LauncherLayoutProfile.ForViewport(viewportSize);
        var dataDir = ResolveLauncherDataDirectory();
        var powerVrCompatibility = LauncherGraphicsDeviceEvidence.CaptureAndApplyCompatibility(dataDir);
        var mountedLaunch = _inGameMode && OperatingSystem.IsAndroid()
            ? LauncherRestartRequest.ConsumeRestored()
            : null;
        _model = new LauncherModel(dataDir, mountedLaunch);
        _view = new LauncherView(this, layoutProfile);
        _view.SetPowerVrCompatibility(powerVrCompatibility);
        _controller = new LauncherController(
            _model,
            _view,
            EnqueueMainThreadAction
        );

        LauncherLaunchMarkers.RecordPhase("launcher ui ready", layoutProfile.ToString());
        PatchHelper.Log($"LauncherUI initialized. {layoutProfile}");

        var tree = GetTree();
        tree.AutoAcceptQuit = false;
        tree.ProcessFrame += OnProcessFrame;
        TreeExiting += OnExitTree;
#if ANDROID_NATIVE_WSS
        PatchHelper.LogEmitted += AppendTransportStatus;
#endif
        Callable.From(StartControllerSafely).CallDeferred();
    }

    private async void StartControllerSafely()
    {
        try
        {
            LauncherLaunchMarkers.RecordPhase("launcher controller starting");
            PatchHelper.Log("Launcher controller starting");
            await _controller.StartAsync();
            LauncherLaunchMarkers.RecordPhase("launcher controller started");
            PatchHelper.Log("Launcher controller started");
        }
        catch (Exception ex)
        {
            LauncherLaunchMarkers.RecordPhase("launcher controller failed", ex.GetBaseException().Message);
            if (_inGameMode)
                _model.FailLauncherStartup(ex);
            else
                LauncherStartupRecoveryControlPanel.ShowInitializationFailure(GetParent(), ex);
        }
    }

#if ANDROID_NATIVE_WSS
    private void AppendTransportStatus(string message)
    {
        if (message?.StartsWith("[Transport] ", StringComparison.Ordinal) == true)
            EnqueueMainThreadAction(() => _view.AppendLog(message));
    }
#endif

    private void OnExitTree()
    {
#if ANDROID_NATIVE_WSS
        PatchHelper.LogEmitted -= AppendTransportStatus;
#endif
        _controller?.CancelSaveSyncForLauncherExit();
        if (_launcherImeActiveSignalled)
        {
            AndroidGodotAppBridge.NotifyLauncherUiActive(false);
            _launcherImeActiveSignalled = false;
        }
        var tree = GetTree();
        tree.ProcessFrame -= OnProcessFrame;
        tree.AutoAcceptQuit = true;
        _model?.Dispose();
        if (!_inGameMode)
            AndroidBridgeDispatcher.UnregisterCurrentThread();
    }
}
