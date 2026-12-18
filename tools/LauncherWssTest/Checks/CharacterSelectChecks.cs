using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using STS2Mobile.Patches;

internal static class CharacterSelectChecks
{
    private static bool modelsReady;
    private static int before, after, ordinary;

    internal static void Run(Action<bool, string> test)
    {
        var launcher = new Harmony("trial.startup.test");
        var mod = new Harmony("trial.mod.test");
        test(BaseLibCharacterSelect.Supports(new AssemblyName("BaseLib, Version=3.4.10.0"))
            && !BaseLibCharacterSelect.Supports(new AssemblyName("BaseLib, Version=3.4.11.0"))
            && !BaseLibCharacterSelect.Supports(new AssemblyName("Other, Version=3.4.10.0")),
            "The timing change is confined to BaseLib 3.4.10");
        BaseLibCharacterSelect.Attach(launcher, typeof(Fixture), typeof(NeedsModels));
        var select = new CharacterSelect();
        Fixture.TryPatchAll(mod, typeof(Fixture).Assembly, null);
        select._Ready();
        test(ordinary == 1 && before == 0 && after == 0,
            "Unrelated patches run while the character catalog is still empty");
        modelsReady = true;
        BaseLibCharacterSelect.ApplyPending(typeof(CharacterSelect));
        BaseLibCharacterSelect.ApplyPending(typeof(CharacterSelect));
        select._Ready();
        test(before == 1 && after == 1 && ordinary == 2,
            "Both original character-select hooks run once after startup");
    }

    private static class Fixture
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void TryPatchAll(Harmony owner, Assembly assembly, string? category)
        {
            foreach (var type in AccessTools.GetTypesFromAssembly(assembly))
                if (type == typeof(NeedsModels) || type == typeof(Ordinary))
                    owner.CreateClassProcessor(type).Patch();
        }
    }

    private sealed class CharacterSelect
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void _Ready() { }
    }

    [HarmonyPatch]
    private static class NeedsModels
    {
        [HarmonyTargetMethods]
        private static IEnumerable<MethodBase> Targets()
        {
            if (!modelsReady) throw new KeyNotFoundException("CHARACTER.IRONCLAD");
            return [typeof(CharacterSelect).GetMethod(nameof(CharacterSelect._Ready))!];
        }

        [HarmonyPrefix] private static void Prefix() => before++;
        [HarmonyPostfix] private static void Postfix() => after++;
    }

    [HarmonyPatch(typeof(CharacterSelect), nameof(CharacterSelect._Ready))]
    private static class Ordinary
    {
        [HarmonyPrefix] private static void Prefix() => ordinary++;
    }
}
