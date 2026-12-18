using System;
using System.IO;
using System.Linq;
using HarmonyLib;

namespace STS2Mobile.Steam;

internal static class TrialGameplayStore
{
    internal const string Marker = "wss-playtest-v2.enabled";

    internal static bool Enabled(string external)
        => !string.IsNullOrEmpty(external) && File.Exists(Path.Combine(external, Marker));

    internal static void TraceModHooks()
    {
        try
        {
            if (!OperatingSystem.IsAndroid() || !Enabled(AndroidGodotAppBridge.GetExternalFilesDirPath())) return;
            var names = AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic)
                .Select(a => a.GetName()).ToArray();
            if (!names.Any(n => n.Name == "HextechRunes")) return;
            var dxgi = names.FirstOrDefault(n => n.Name == "Vortice.DXGI");
            PatchHelper.Log($"[Playtest] DXGI version: {dxgi?.Version?.ToString() ?? "unloaded"}");
            foreach (var method in Harmony.GetAllPatchedMethods())
            {
                var info = Harmony.GetPatchInfo(method);
                if (info == null) continue;
                foreach (var patch in info.Prefixes.Concat(info.Postfixes).Concat(info.Transpilers).Concat(info.Finalizers))
                {
                    var hook = patch.PatchMethod;
                    if (hook?.DeclaringType?.Assembly.GetName().Name != "HextechRunes") continue;
                    var label = $"{hook.DeclaringType.Name}.{hook.Name}";
                    if (label.Contains("Hand", StringComparison.OrdinalIgnoreCase))
                        PatchHelper.Log($"[Playtest] Hextech hand hook: {label}");
                }
            }
        }
        catch (Exception ex) { PatchHelper.Log($"[Playtest] Hook check failed: {ex.GetType().Name}"); }
    }

    internal static AndroidLocalSaveStore Create(string root, string external, Action<string> committed)
    {
        if (!Enabled(external))
            return new AndroidLocalSaveStore(root, committed);

        // The sync manifest excludes .sts2-launcher. The opt-in marker can
        // select this fixed folder only and cannot supply a path or a payload.
        PatchHelper.Log("[Playtest] Using disposable gameplay saves");
        return new AndroidLocalSaveStore(Path.Combine(root, ".sts2-launcher", "wss-playtest-v2"));
    }
}
