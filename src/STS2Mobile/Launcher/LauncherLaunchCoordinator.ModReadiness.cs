using System;
using System.Threading.Tasks;
namespace STS2Mobile.Launcher;

internal sealed partial class LauncherLaunchCoordinator
{
    private async Task<LauncherModLaunchReadiness> EvaluateModReadinessAsync(
        LauncherStartGamePlan plan,
        LaunchAttemptContext attempt,
        LauncherLaunchReadiness readiness,
        LauncherPreparationOverlay interactionLock
    )
    {
        LauncherModLaunchReadiness modReadiness = null;
        LauncherLaunchMarkers.RecordPhase(
            $"{plan.ModReadinessPhase}: entered",
            $"branch={attempt.Branch}"
        );
        LauncherLaunchMarkers.WriteLaunchAttempt(
            LauncherLaunchAttemptPhases.ModReadinessChecking,
            plan.Action,
            plan.Source,
            attempt.AttemptId,
            readiness,
            modReadiness: null,
            preparedReadinessUsed: true,
            attempt.ReadyTiming(),
            "Checking mod launch readiness before launch handoff."
        );
        attempt.StartModReadinessTiming();
        var checkingAuthorization = false;
        try
        {
            using var stage = new LauncherStartupStageScope(_view.LaunchLifetimeHost,
                LauncherHandoffStateOwner.Shared.GetOperation(attempt.AttemptId), TimeSpan.FromSeconds(60));
            var preparation = Task.Run(() =>
            {
                var selection = LauncherModSelectionState.Load();
                var mods = LauncherModSelectionState.IsModdedModeFor(selection)
                    ? LauncherModLaunchReadiness.Evaluate(plan.ModReadinessPhase, selection)
                    : LauncherModLaunchReadiness.Vanilla(plan.ModReadinessPhase);
                // Reconfirm after scanning mods, while preparation still owns the files.
                checkingAuthorization = true;
                if (!readiness.HasCurrentLaunchAuthorization(out var problem))
                    throw new InvalidOperationException($"Launch blocked: {problem}");
                return mods;
            });
            modReadiness = await LauncherPreparationLifetime.RunAsync(preparation, stage.WaitAsync,
                () => ShowPreparationDraining(interactionLock), ObservePreparationFailure);
            if (!IsCurrentAttempt(attempt)) return null;
            if (LauncherPreferences.ReadGameBranch() != attempt.Branch)
                throw new InvalidOperationException("The selected game version changed before handoff.");
        }
        catch (Exception ex)
        {
            if (!IsCurrentAttempt(attempt)) return null;
            attempt.StopModReadinessTiming();
            attempt.StopAttemptTiming();
            var problem = LaunchExceptionProblem("final launch check failed", ex);
            FinishFailedLaunchAttempt(
                plan,
                checkingAuthorization ? "final authorization failed" : "launch mod readiness failed",
                problem,
                readiness,
                modReadiness: null,
                preparedReadinessUsed: true,
                attempt.FailedTiming(),
                checkingAuthorization ? LauncherLaunchAttemptPhases.Blocked : LauncherLaunchAttemptPhases.ModReadinessFailed,
                problem,
                attempt.AttemptId,
                writePatchLog: true
            );
            return null;
        }
        attempt.StopModReadinessTiming();
        LauncherLaunchMarkers.RecordPhase(
            $"{plan.ModReadinessPhase}: passed",
            modReadiness.Summary
        );
        return modReadiness;
    }
}
