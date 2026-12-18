#if ANDROID_NATIVE_WSS
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Threading;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;

namespace STS2Mobile.Patches;

// On Mono, invoking TargetMethods runs BaseLib's static character-count
// initializer before ModelDb contains the game's characters. Preserve the
// original processor, its Harmony owner and its targets until GameStartup ends.
internal static class BaseLibCharacterSelect
{
    private const BindingFlags All = BindingFlags.Public | BindingFlags.NonPublic
        | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
    private static Type deferredType;
    private static PatchClassProcessor pending;

    internal static bool Supports(AssemblyName name)
        => name.Name == "BaseLib" && name.Version == new Version(3, 4, 10, 0);

    internal static void Observe(Assembly assembly, Harmony launcher)
    {
        if (assembly == null || assembly.IsDynamic || !Supports(assembly.GetName())) return;
        try
        {
            Attach(launcher, assembly.GetType("BaseLib.Extensions.HarmonyExtensions", true),
                assembly.GetType("BaseLib.Patches.UI.ScrollCharSelectPatch", true));
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Mods] BaseLib timing hook unavailable: {ex.GetType().Name}");
        }
    }

    internal static void Attach(Harmony launcher, Type extensions, Type patch)
    {
        if (deferredType == patch) return;
        var apply = extensions.GetMethod("TryPatchAll", All, null,
            new[] { typeof(Harmony), typeof(Assembly), typeof(string) }, null);
        if (apply?.IsStatic != true) throw new MissingMethodException("BaseLib.TryPatchAll");
        launcher.Patch(apply, transpiler: new HarmonyMethod(typeof(BaseLibCharacterSelect), nameof(DeferModelLookup)));
        deferredType = patch;
        PatchHelper.Log("[Mods] Observed BaseLib 3.4.10 script registration and attached startup hook");
    }

    // Filter just the enumeration used by BaseLib's TryPatchAll. Do not hook
    // Harmony globally or depend on the compiler's implementation of delegates.
    private static IEnumerable<CodeInstruction> DeferModelLookup(IEnumerable<CodeInstruction> source)
    {
        var code = source.ToList();
        var getTypes = typeof(AccessTools).GetMethod(nameof(AccessTools.GetTypesFromAssembly), new[] { typeof(Assembly) });
        var call = code.Single(i => i.Calls(getTypes));
        code.InsertRange(code.IndexOf(call) + 1, new[] {
            new CodeInstruction(OpCodes.Ldarg_0), new CodeInstruction(OpCodes.Ldarg_2),
            new CodeInstruction(OpCodes.Call, typeof(BaseLibCharacterSelect).GetMethod(nameof(SelectEarlyPatches), All)),
        });
        return code;
    }

    private static Type[] SelectEarlyPatches(Type[] types, Harmony owner, string category)
    {
        var patch = deferredType;
        if (patch == null || category != null || !types.Contains(patch)) return types;
        var processor = owner.CreateClassProcessor(patch);
        if (Interlocked.CompareExchange(ref pending, processor, null) == null)
            PatchHelper.Log("[Mods] Deferred BaseLib character selection until game startup");
        return types.Where(type => type != patch).ToArray();
    }

    internal static void GameStarted()
    {
        if (pending == null) return;
        try
        {
            ApplyPending(typeof(ModManager).Assembly.GetType(
                "MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectScreen", true));
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"[Mods] BaseLib character selection failed: {ex.GetBaseException().GetType().Name}");
        }
    }

    internal static void ApplyPending(Type screen)
    {
        var processor = Interlocked.Exchange(ref pending, null);
        if (processor == null) return;
        processor.Patch();
        var ready = screen.GetMethod("_Ready", All, null, Type.EmptyTypes, null);
        var patches = ready == null ? null : Harmony.GetPatchInfo(ready);
        if (patches == null || !patches.Prefixes.Any(p => p.PatchMethod.DeclaringType == deferredType)
            || !patches.Postfixes.Any(p => p.PatchMethod.DeclaringType == deferredType))
            throw new InvalidOperationException("Character selection hooks are incomplete.");
        PatchHelper.Log("[Mods] Verified BaseLib character selection prefix and postfix");
    }
}
#endif
