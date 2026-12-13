using System;
using System.IO;
using System.Linq;
using STS2Mobile.Launcher;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void WarmupFiltersKnownTypes()
    {
        foreach (var type in new[] { "AtlasTexture", "SpineSkeletonDataResource", "FontVariation", "Theme", "LabelSettings" })
            True(ShaderWarmupScreen.CanSkipHeader($"[gd_resource type=\"{type}\" load_steps=2 format=3]"),
                $"Skip {type} before requesting any dependencies.");
        foreach (var header in new[] { "", "RSRC", "[gd_resource type=\"ModMaterial\" format=3]",
            "[gd_resource type=\"ShaderMaterial\" format=3]", "[gd_resource type=\"VisualShader\" format=3]",
            "[gd_resource type=\"AtlasTextureExt\" format=3]", "[gd_resource type=\"Resource\" script_class=\"AtlasTexture\"]" })
            True(!ShaderWarmupScreen.CanSkipHeader(header), $"Unknown and shader resources must still load: {header}");
    }

    private static void WarmupSceneFilter()
    {
        True(ShaderWarmupScreen.CanSkipScene("[gd_scene format=3]\n[node name=\"Empty\"]"u8),
            "A text scene without material properties has nothing for the scanner.");
        True(!ShaderWarmupScreen.CanSkipScene("RSRC"u8), "Load opaque scenes normally.");
        True(!ShaderWarmupScreen.CanSkipScene("[gd_scene format=3]\nprocess_material = SubResource(1)"u8),
            "Particle materials must still load.");
        True(!ShaderWarmupScreen.CanSkipScene("[gd_scene format=3]\nsurface_material_override/0 = ExtResource(1)"u8),
            "Surface overrides must still load.");
    }

    private static void WarmupMarkersMatchMountedGameAndRenderer()
    {
        using var fixture = GameInstallFixture.Create();
        var path = Path.Combine(fixture.DataDir, LauncherStorageNames.ShaderWarmupVersion);
        var first = new ShaderWarmupMarker(fixture.DataDir, "installed-a", "native");
        File.WriteAllText(path, "9");
        True(first.NeedsWarmup(), "A version by itself cannot prove which game or renderer was warmed");
        first.Record(limited: true);
        True(File.ReadAllText(path).StartsWith("limited|"), "A deadline reached before rendering is not a full warmup");
        True(!first.NeedsWarmup(), "A bounded warmup should not repeat every launch");
        True(new ShaderWarmupMarker(fixture.DataDir, "installed-b", "native").NeedsWarmup(), "Game identity changed");
        True(new ShaderWarmupMarker(fixture.DataDir, "installed-a", "angle").NeedsWarmup(), "Renderer changed");
        first.Record(limited: false);
        True(File.ReadAllText(path).StartsWith("complete|") && !first.NeedsWarmup(), "Completed warmup must be reusable");
        foreach (var status in new[] { "rendering", "rendering-batch", "watchdog-warning" })
        {
            File.WriteAllText(first.StatusPath, $"Status: {status}\n");
            True(first.NeedsWarmup() && first.Interrupted, "Interrupted rendering must still choose the crash recovery plan");
        }
    }

    private static void WarmupBatchCheckpoints()
    {
        var checkpoints = Enumerable.Range(0, 128).Where(ShaderWarmupMarker.ShouldCheckpoint).ToArray();
        True(checkpoints.SequenceEqual(new[] { 0, 16, 32, 48, 64, 80, 96, 112 }), "Persist the first batch and every sixteenth batch");
    }
}
