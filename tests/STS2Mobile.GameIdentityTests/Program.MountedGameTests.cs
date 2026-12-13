using System;
using System.IO;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using STS2Mobile.Steam;
using STS2Mobile.Launcher;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static LauncherLaunchReadiness InstallLaunchFixture(GameInstallFixture fixture, ulong manifest)
    {
        var identity = fixture.WriteMatchingRuntimePack();
        PublishInitialReady(fixture, identity, manifest);
        var cachedAssembly = GameRuntimeSlot.FindActiveAndroidAssemblyPath(fixture.DataDir);
        Directory.CreateDirectory(Path.GetDirectoryName(cachedAssembly)!);
        File.Copy(Path.Combine(GameRuntimeSlot.RuntimePackDirectoryPath(fixture.DataDir, fixture.Branch), "sts2.dll"), cachedAssembly, true);
        var ready = LauncherLaunchReadiness.Evaluate(fixture.DataDir, fixture.Branch, "mount fixture");
        True(ready.Ready && ready.HasCurrentLaunchAuthorization(out _), ready.ReadinessProblem);
        return ready;
    }

    private static void MountedGameRequiresExactGeneration()
    {
        using var fixture = GameInstallFixture.Create(LauncherPreferences.ReadGameBranch());
        var first = InstallLaunchFixture(fixture, 1001);
        var request = LauncherRestartRequest.Create("first", false, first);
        using var model = new LauncherModel(fixture.DataDir, request);
        var signal = model.WaitForLaunch();
        fixture.WritePck(0x33);
        fixture.CompleteGeneration(1002);
        var current = InstallLaunchFixture(fixture, 1002);
        True(first.GameIdentityId != current.GameIdentityId, "Fixture did not replace the installed generation");
        True(!Signal(model, current, false), "A manual retry signalled a process still running the previous archive");
        True(!signal.IsCompleted, "The old game must stay blocked until restart");
    }

    private static void MountedGamePreservesLaunchMode()
    {
        using var fixture = GameInstallFixture.Create(LauncherPreferences.ReadGameBranch());
        var ready = InstallLaunchFixture(fixture, 1001);
        foreach (var safe in new[] { false, true })
        {
            var mount = LauncherRestartRequest.Create("mounted", safe, ready);
            using var model = new LauncherModel(fixture.DataDir, mount);
            True(!Signal(model, ready, !safe), "Changing renderer mode requires a new process");
            True(Signal(model, ready, safe), "A matching mount should accept the launch");
            Equal(safe, model.WaitForLaunch().Result, "Launch mode must travel with the signal");
            True(!Signal(model, ready, safe), "A completed game signal must not be reused after a failure");
        }
    }

    private static bool Signal(LauncherModel model, LauncherLaunchReadiness ready, bool safe)
        => model.TrySignalInProcessLaunch(ready, LauncherModLaunchReadiness.Vanilla("test"), safe, "manual", "attempt", LauncherLaunchAttemptTiming.NotMeasured);

    private static void MountedGameRejectsUnverifiedIdentity()
    {
        using var fixture = GameInstallFixture.Create(LauncherPreferences.ReadGameBranch());
        var ready = InstallLaunchFixture(fixture, 1001);
        var request = LauncherRestartRequest.Create("mounted", false, ready);
        foreach (var previous in new LauncherRestartRequest?[] {
            null, request with { Legacy = true }, request with { Branch = "different" },
            request with { RuntimePackId = "previous-pack" }, request with { Generation = "previous-generation" },
            request with { GameIdentityId = "previous-identity" }
        })
        {
            using var model = new LauncherModel(fixture.DataDir, previous);
            True(!Signal(model, ready, false), "An unknown or mismatched mount must restart");
        }
    }

    private static void RestoredSaveBoundaryReadsOnce()
    {
        foreach (var safe in new[] { true, false })
        {
            using var fixture = GameInstallFixture.Create();
            var remote = new DelayedSaveRemote();
            var service = new SaveSyncService(new AndroidLocalSaveStore(fixture.DataDir), remote);
            var reads = 0;
            var boundary = LauncherStartupFlow.RunPreloadSaveBoundaryAsync(
                () => LauncherStartupFlow.SynchronizeSavesBeforeLoadAsync(service, safe), () => reads++);
            if (!safe)
            {
                True(remote.Started.Task.Wait(TimeSpan.FromSeconds(10)), "Reconciliation must start");
                Equal(0, reads, "Game saves must not be read while the transport is active");
            }
            remote.Finish.SetResult(Array.Empty<SteamCloudTransport.RemoteFile>());
            boundary.WaitAsync(TimeSpan.FromSeconds(10)).GetAwaiter().GetResult();
            Equal(safe ? 0 : 1, remote.Calls, "Safe Start must stay local and normal startup must reconcile once");
            Equal(1, reads, "The settings must be loaded exactly once");
            if (safe) True(!service.AutomaticPushAllowed, "Safe Start must pause automatic upload");
        }
    }

    private sealed class DelayedSaveRemote : ISaveRemote
    {
        internal int Calls;
        internal readonly TaskCompletionSource<bool> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource<IReadOnlyList<SteamCloudTransport.RemoteFile>> Finish = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<IReadOnlyList<SteamCloudTransport.RemoteFile>> EnumerateAsync(CancellationToken token)
        {
            Calls++;
            Started.TrySetResult(true);
            return Finish.Task.WaitAsync(token);
        }
        public Task DownloadBatchAsync(IReadOnlyList<SteamCloudTransport.RemoteFile> files, Func<SteamCloudTransport.RemoteFile, byte[], CancellationToken, Task> receive, CancellationToken token) => throw Unexpected();
        public Task<int> UploadBatchAsync(IReadOnlyList<SteamCloudTransport.UploadFile> files, CancellationToken token, Action<SteamCloudTransport.UploadFile>? verified = null) => throw Unexpected();
        public Task DeleteAsync(string path, CancellationToken token) => throw Unexpected();
        private Exception Unexpected() { Calls++; return new InvalidOperationException("Unexpected save transfer"); }
        public void Dispose() { }
    }

    private static void RestoredLaunchAvoidsAutomaticSync()
    {
        using var fixture = GameInstallFixture.Create();
        using var launcher = new LauncherModel(fixture.DataDir);
        True(launcher.TryBeginAutomaticSaveSync(), "The standalone launcher should synchronize at login");
        True(!launcher.TryBeginAutomaticSaveSync(), "A late login callback cannot start another sync");
        foreach (var safe in new[] { false, true })
        {
            var request = new LauncherRestartRequest("attempt", "public", safe, "game", "pack", "generation", 1);
            using var restored = new LauncherModel(fixture.DataDir, request);
            True(!restored.TryBeginAutomaticSaveSync(), "Restored launches defer cloud decisions to the pre-load boundary");
            True(!restored.TryBeginAutomaticSaveSync(), "Restored login callbacks must stay suppressed");
        }
    }
}
