using System.Linq;
using static STS2Mobile.StartupPatchOrchestrator;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void StartupPatchFailureUsesExplicitResults()
    {
        var afterCritical = false;
        var result = Apply(null!, new[]
        {
            new PatchGroup("optional", false, new PatchStep[]
            {
                new("message", _ => PatchHelper.Log("FAILED message that is not a patch result")),
                new("missing property", harmony => PatchHelper.PatchGetter(harmony, typeof(Program), "UnknownSetting", null!)),
            }),
            new PatchGroup("required", true, new PatchStep[]
            {
                new("missing method", harmony => PatchHelper.Patch(harmony, typeof(Program), "MissingMethod")),
                new("critical", harmony => PatchHelper.PatchCritical(harmony, typeof(Program), "MissingCriticalMethod")),
            }),
            new PatchGroup("late", false, new PatchStep[] { new("late", _ => afterCritical = true) }),
        });
        Equal(1, result.AppliedPatchCount, "Log text must not determine success");
        Equal(3, result.FailedPatchCount, "Missing methods and getters must be counted");
        True(result.CriticalFailed && !afterCritical, "A critical failure must prevent later groups");
        True(result.FailureMessages().Any(message => message.Contains("MissingCriticalMethod")), "Failure evidence must name the missing symbol");
    }

    private static void DeferredExperimentAbsentByDefault()
    {
        var assembly = typeof(StartupPatchOrchestrator).Assembly;
        True(assembly.GetType("STS2Mobile.Patches.DeferredPreloadExperimentPatches") == null,
            "Ordinary builds must not ship the deferred preload hooks");
    }
}
