using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Platform;
using MegaCrit.Sts2.Core.Saves;
using STS2Mobile.Launcher;
using STS2Mobile.Steam;
using System;
using System.Threading.Tasks;

namespace STS2Mobile.Patches;

// Installs Harmony hooks for the mobile launcher and Android startup behavior.
internal static class LauncherPatches
{
    internal static void Apply(Harmony harmony)
    {
        ApplyGamePatches(harmony);
        GameSceneReadinessPatches.Apply(harmony);
        ApplySaveManagerPatches(harmony);
    }

    private static void ApplyGamePatches(Harmony harmony)
    {
        PatchHelper.PatchCritical(
            harmony,
            typeof(NGame),
            "GameStartupWrapper",
            prefix: PatchHelper.Method(
                typeof(LauncherPatches),
                nameof(GameStartupWrapper)
            )
        );

        PatchHelper.PatchGetter(
            harmony,
            typeof(NGame),
            "StartOnMainMenu",
            prefix: PatchHelper.Method(
                typeof(LauncherPatches),
                nameof(StartOnMainMenu)
            )
        );
    }

    internal static void ApplySaveManagerPatches(Harmony harmony)
    {
        PatchHelper.PatchCritical(
            harmony,
            typeof(SaveManager),
            "ConstructDefault",
            prefix: PatchHelper.Method(
                typeof(LauncherPatches),
                nameof(ConstructDefault)
            )
        );
        foreach (var method in new[] { "GetAccountScopedBasePath", "GetProfileScopedBasePath", "GetProfileScopedPath" })
            PatchHelper.PatchCritical(harmony, typeof(UserDataPathProvider), method,
                postfix: PatchHelper.Method(typeof(LauncherPatches), nameof(NormalizeUserDataPath)));
    }

    internal static void ApplySaveDiagnostics(Harmony harmony)
    {
        PatchHelper.Patch(harmony, typeof(SaveManager), nameof(SaveManager.InitProgressData),
            prefix: PatchHelper.Method(typeof(LauncherPatches), nameof(BeforeProgressLoad)),
            postfix: PatchHelper.Method(typeof(LauncherPatches), nameof(AfterProgressLoad)));
    }

    private static void BeforeProgressLoad() => SaveDiagnostics.LastProgressRead = null;

    private static void AfterProgressLoad(SaveManager __instance, ReadSaveResult<SerializableProgress> __result)
    {
        try
        {
            var mode = UserDataPathProvider.IsRunningModded ? "modded" : "vanilla";
            var source = __result.Success && __result.SaveData != null
                ? SaveDiagnostics.LastProgressRead ?? "unobserved"
                : "none";
            SaveDiagnostics.Record(Godot.OS.GetUserDataDir(),
                $"game load profile={__instance.CurrentProfileId} mode={mode} status={__result.Status} source={source}");
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Save] Progress load diagnostics unavailable: {ex.GetType().Name}");
        }
    }

    private static bool GameStartupWrapper(object __instance, ref Task __result)
    {
        __result = LauncherStartupFlow.RunAsync(__instance);
        return false;
    }

    private static bool StartOnMainMenu(ref bool __result)
    {
        if (!OperatingSystem.IsAndroid())
            return true;

        __result = true;
        return false;
    }

    private static bool ConstructDefault(ref SaveManager __result)
    {
        if (!OperatingSystem.IsAndroid())
            return true;

        PatchHelper.Log("[Save] Constructing Android gameplay SaveManager");
        __result = new SaveManager(
#if ISOLATED_LAUNCHER
            TrialGameplayStore.Create(Godot.OS.GetUserDataDir(),
                AndroidGodotAppBridge.GetExternalFilesDirPath(), SaveSyncService.NotifyGameplayMutationCommitted)
#else
            new AndroidLocalSaveStore(
                SaveSyncService.NotifyGameplayMutationCommitted
            )
#endif
        );
        return false;
    }

    private static void NormalizeUserDataPath(ref string __result, PlatformType? platformOverride, ulong? userIdOverride)
    {
        if (!OperatingSystem.IsAndroid()) return;
        var platform = PlatformUtil.PrimaryPlatform;
        var userId = PlatformUtil.GetLocalPlayerId(platform);
        var otherAccount = (platformOverride.HasValue && platformOverride.Value != platform)
            || (userIdOverride.HasValue && userIdOverride.Value != userId);
        var account = $"user://{UserDataPathProvider.GetPlatformDirectoryName(platform)}/{userId}";
        __result = AndroidSavePathNormalizer.Normalize(__result, account, otherAccount);
    }
}
