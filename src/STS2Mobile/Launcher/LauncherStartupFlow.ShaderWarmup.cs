using System.Threading.Tasks;
using STS2Mobile.Patches;

namespace STS2Mobile.Launcher;

internal static partial class LauncherStartupFlow
{
    private static async Task RunShaderWarmupIfNeededAsync(StartupContext startup)
    {
        if (startup.Safe)
        {
            startup.ShowShaderWarmupSkipped();
            return;
        }

        var marker = ShaderWarmupMarker.ForCurrentDevice(startup.GameIdentity);
        if (!marker.NeedsWarmup()) return;

        startup.SetPhase(PhaseShaderWarmup, "Warming shaders...");
        var presentation = startup.ShowShaderWarmup();
        await ShaderWarmupPresentationRun.ExecuteAsync(
            () => presentation.RunAsync(marker),
            presentation.QueueFree
        );
    }
}
