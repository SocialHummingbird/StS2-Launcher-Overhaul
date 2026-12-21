#if ANDROID_NATIVE_WSS
using System;
using System.Reflection;

namespace STS2Mobile.Patches;

// The Android launcher starts GameStartup after NGame.Ready. This revision of
// Mod Launch Manager needs a future Ready signal to present its desktop overlay.
// Release its hold before the next TryLoadMod, while the native list is intact.
internal static class ManagerStartup
{
    private static readonly Guid TestedModule = new("694238e1-8b95-44f2-80cf-1528c5e734a0");
    private const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    internal static void AfterLoad(Assembly assembly)
    {
        try
        {
            if (assembly.ManifestModule.ModuleVersionId != TestedModule) return;
            if (ResumeSelection(assembly.GetType("ModLaunchManager.StartupGate"),
                assembly.GetType("ModLaunchManager.DeferredModLoader"),
                MegaCrit.Sts2.Core.Nodes.NGame.Instance?.IsNodeReady() == true))
                PatchHelper.Log("[Mods] Mod Launch Manager released the remaining Android selection");
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Mods] Mod Launch Manager startup integration unavailable: {ex.GetBaseException().GetType().Name}");
        }
    }

    internal static bool ResumeSelection(Type gate, Type loader, bool rootReady)
    {
        if (!rootReady || gate == null || loader == null) return false;
        var waiting = gate.GetMethod("ShouldSuspend", Static, null, Type.EmptyTypes, null);
        var release = gate.GetMethod("FailOpen", Static, null, new[] { typeof(string) }, null);
        var resume = loader.GetMethod("DisableDeferral", Static, null, Type.EmptyTypes, null);
        if (waiting?.ReturnType != typeof(bool) || release?.ReturnType != typeof(void)
            || resume?.ReturnType != typeof(void) || waiting.Invoke(null, null) is not true) return false;
        resume.Invoke(null, null);
        release.Invoke(null, new object[] { "Android game root already ready. Using the launcher's mod selection" });
        return true;
    }
}
#endif
