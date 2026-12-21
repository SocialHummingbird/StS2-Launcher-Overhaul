using System;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using HarmonyLib;

namespace STS2Mobile.Steam;

internal static class TrialModTrace
{
    private static Func<ulong?> _currentItem;
    private static Action<string> _write;

    internal static bool Enable(Harmony harmony, Func<ulong?> currentItem)
    {
        try
        {
            if (!OperatingSystem.IsAndroid() || !TrialGameplayStore.Enabled(AndroidGodotAppBridge.GetExternalFilesDirPath()))
                return false;
            var logger = typeof(MegaCrit.Sts2.Core.Modding.ModManager).Assembly.GetType("MegaCrit.Sts2.Core.Logging.Log");
            var method = logger?.GetMethod("Error", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                null, new[] { typeof(string), typeof(int) }, null);
            if (method == null) PatchHelper.Log("[Playtest] Game error logger unavailable");
            else Attach(harmony, method, currentItem, PatchHelper.Log);
            return true;
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Playtest] Mod trace unavailable: {ex.GetType().Name}");
            return false;
        }
    }

    internal static void Attach(Harmony harmony, MethodInfo target, Func<ulong?> currentItem, Action<string> write)
    {
        _currentItem = currentItem;
        _write = write;
        harmony.Patch(target, prefix: new HarmonyMethod(typeof(TrialModTrace), nameof(ObserveError)));
    }

    // The game's initializer catches reflection exceptions before TryLoadMod returns.
    // Extract type and method names only. Never forward arbitrary mod log messages.
    private static void ObserveError(string __0)
    {
        try
        {
            if (_currentItem() is not ulong id || string.IsNullOrEmpty(__0)) return;
            var text = __0[..Math.Min(__0.Length, 8192)];
            var types = Regex.Matches(text, @"(?:^|[ >:])([A-Za-z_][\w.]{0,140}Exception):")
                .Select(m => m.Groups[1].Value).Take(5).ToArray();
            if (types.Length == 0) return;
            var methods = Regex.Matches(text, @"(?m)^[ \t]*at +([\w+.<>]{1,150})\s*\(")
                .Select(m => m.Groups[1].Value).Take(4);
            _write($"[Playtest] Workshop {id} exceptions={string.Join(" -> ", types)} methods={string.Join(", ", methods)}");
        }
        catch (Exception) { /* Diagnostics must never affect the game's logger. */ }
    }
}
