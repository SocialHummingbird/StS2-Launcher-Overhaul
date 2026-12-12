using System;
using System.Threading.Tasks;
using STS2Mobile.Patches;
using STS2Mobile;

namespace STS2Mobile.Launcher;
internal partial class LauncherModel
{
    // The claimed request describes the pack selected before Godot mounted it.
    // Disk files may be replaced while a failed launch is back at the launcher.
    internal LauncherRestartRequest MountedLaunch { get; }
    private readonly TaskCompletionSource<bool> _launchTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    internal Task<bool> WaitForLaunch() => _launchTcs.Task;
    internal void FailLauncherStartup(Exception error) => _launchTcs.TrySetException(error);

    internal LauncherLaunchHandoffResult Launch(LauncherLaunchReadiness readiness, LauncherModLaunchReadiness modReadiness, string launchSource, string attemptId, Func<LauncherLaunchAttemptTiming> timingSnapshot) => LaunchPrepared(safe: false, readiness, modReadiness, launchSource, attemptId, timingSnapshot);
    internal LauncherLaunchHandoffResult LaunchSafe(LauncherLaunchReadiness readiness, LauncherModLaunchReadiness modReadiness, string launchSource, string attemptId, Func<LauncherLaunchAttemptTiming> timingSnapshot) => LaunchPrepared(safe: true, readiness, modReadiness, launchSource, attemptId, timingSnapshot);
    private LauncherLaunchHandoffResult LaunchPrepared(bool safe, LauncherLaunchReadiness readiness, LauncherModLaunchReadiness modReadiness, string launchSource, string attemptId, Func<LauncherLaunchAttemptTiming> timingSnapshot)
    {
        var action = safe ? "safe" : "normal";
        LauncherLaunchMarkers.RecordPhase("launch model entered", action);
        if (!SelectedGameVersionReadyForLaunch(readiness, out var readinessProblem))
            return LauncherLaunchHandoffResult.Failed(LauncherLaunchAttemptPhases.BlockedInModel, readinessProblem, writePatchLog: true);
        if (modReadiness == null) throw new InvalidOperationException("Mod source preparation is missing.");
        STS2Mobile.Patches.ModLoaderPatches.Prepare(modReadiness.Plan, attemptId, readiness.GameIdentityId,
            readiness.RuntimeSlot.RuntimePack.PackId, readiness.RuntimeSlot.ReleaseInfoPath, readiness.Branch);
        timingSnapshot ??= LauncherLaunchAttemptTiming.NotMeasured;
        if (TrySignalInProcessLaunch(readiness, modReadiness, safe, launchSource, attemptId, timingSnapshot))
            return LauncherLaunchHandoffResult.Success(LauncherLaunchAttemptPhases.InProcessSignalled);
        LauncherLaunchMarkers.RecordPhase("launch restart requested", action);
        return RestartForLaunch(safe, readiness, modReadiness, launchSource, attemptId, timingSnapshot);
    }

    internal bool TrySignalInProcessLaunch(LauncherLaunchReadiness readiness, LauncherModLaunchReadiness modReadiness, bool safe, string launchSource, string attemptId, Func<LauncherLaunchAttemptTiming> timingSnapshot)
    {
        if (MountedLaunch == null)
            return false;
        var selectedBranch = readiness.Branch;
        if (safe != MountedLaunch.Safe || !MountedLaunch.MatchesMountedRuntime(readiness))
        {
            LauncherLaunchMarkers.RecordPhase("launch requires restart", "The game identity, runtime or renderer mode changed.");
            return false;
        }

        if (readiness.RuntimeSlot?.RequiresProcessRestartForPreparedRuntime == true)
        {
            var slot = readiness.RuntimeSlot;
            var detail = $"branch={selectedBranch}; activeAndroidAssemblySha256={slot.ActiveAndroidAssemblySha256}; preparedAndroidAssemblySha256={slot.PreparedAndroidAssemblySha256}";
            LauncherLaunchMarkers.RecordPhase("launch requires restart", detail);
            PatchHelper.Log("[Launcher] Prepared Android game-code runtime does not match the assembly loaded by the current process; " + $"restarting so Godot loads runtime pack {slot.RuntimePack?.PackId ?? "<unknown>"}. " + $"active={slot.ActiveAndroidAssemblySha256} prepared={slot.PreparedAndroidAssemblySha256}");
            return false;
        }

        if (!_launchTcs.TrySetResult(safe))
        {
            LauncherLaunchMarkers.RecordPhase("in-process launch signal failed", $"branch={selectedBranch}");
            LauncherLaunchMarkers.WriteLaunchAttempt(LauncherLaunchAttemptPhases.InProcessSignalFailed, safe ? "safe" : "normal", launchSource, attemptId, readiness, modReadiness, preparedReadinessUsed: true, timingSnapshot(), "Launch signal could not be delivered to current game process; restart fallback will be requested.");
            return false;
        }

        LauncherLaunchMarkers.RecordPhase("in-process launch signalled", $"branch={selectedBranch}");
        LauncherLaunchMarkers.WriteLaunchAttempt(LauncherLaunchAttemptPhases.InProcessSignalled, safe ? "safe" : "normal", launchSource, attemptId, readiness, modReadiness, preparedReadinessUsed: true, timingSnapshot(), "Launch signal delivered to current game process from prepared readiness");
        return true;
    }

    private static bool SelectedGameVersionReadyForLaunch(LauncherLaunchReadiness readiness, out string problem)
    {
        if (readiness == null)
        {
            problem = "Launch blocked: selected game version readiness was not prepared.";
            LauncherLaunchMarkers.RecordPhase("launch model blocked", problem);
            return false;
        }

        var authorizationProblem = string.Empty;
        if (readiness.Ready && readiness.HasCurrentLaunchAuthorization(out authorizationProblem))
        {
            problem = "";
            return true;
        }

        problem = readiness.Ready ? $"Launch blocked: {authorizationProblem}" : readiness.ReadinessProblem;
        LauncherLaunchMarkers.RecordPhase("launch model blocked", problem);
        return false;
    }

    private LauncherLaunchHandoffResult RestartForLaunch(bool safe, LauncherLaunchReadiness readiness, LauncherModLaunchReadiness modReadiness, string launchSource, string attemptId, Func<LauncherLaunchAttemptTiming> timingSnapshot)
    {
        PatchHelper.Log(RestartMessage(safe));
        if (readiness?.Ready != true)
        {
            return LauncherLaunchHandoffResult.Failed(LauncherLaunchAttemptPhases.RestartRequestedWithoutReadyFiles, "Launch blocked because selected files were not ready in final bridge check", writePatchLog: true);
        }

        var acceptance = AndroidGodotAppBridge.RequestLaunchRestart(LauncherRestartRequest.Create(attemptId, safe, readiness));
        if (!acceptance.Accepted)
            return LauncherLaunchHandoffResult.Failed(LauncherLaunchAttemptPhases.LaunchHandoffFailed, string.IsNullOrWhiteSpace(acceptance.Error) ? "Android rejected the restart request." : acceptance.Error, writePatchLog: true);
        WriteBridgeLaunchAttempt(LauncherLaunchAttemptPhases.RestartRequested, safe ? "safe" : "normal", launchSource, attemptId, readiness, modReadiness, timingSnapshot(), "Android accepted the durable restart request");
        AndroidGodotAppBridge.FinishLaunchRestart(attemptId);
        return LauncherLaunchHandoffResult.Success(LauncherLaunchAttemptPhases.RestartRequested);
    }

    private static string RestartMessage(bool safe) => safe ? "[Launcher] Restarting app for safe game launch" : "[Launcher] Restarting app to launch game files";
    private static void WriteBridgeLaunchAttempt(string phase, string action, string source, string attemptId, LauncherLaunchReadiness readiness, LauncherModLaunchReadiness modReadiness, LauncherLaunchAttemptTiming timing, string detail)
    {
        LauncherLaunchMarkers.WriteLaunchAttempt(phase, action, source, attemptId, readiness, modReadiness, preparedReadinessUsed: true, timing, detail);
    }
}
