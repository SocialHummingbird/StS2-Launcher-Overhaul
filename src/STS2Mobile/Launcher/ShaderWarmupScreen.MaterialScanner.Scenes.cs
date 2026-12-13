using System.Collections.Generic;
using System;
using System.Threading.Tasks;
using Godot;

namespace STS2Mobile.Launcher;
internal sealed partial class ShaderWarmupScreen
{
    private static partial class ShaderWarmupMaterialScanner
    {
        private static async Task ScanScenesAsync(WarmupMaterialCollection materials, SceneTree tree, ShaderWarmupProgress progress, LauncherMonotonicDeadline deadline, ShaderWarmupMaterialScanDiagnostics diagnostics)
        {
            var scenePaths = new List<string>();
            CollectScenePaths(SceneRoot, scenePaths, deadline, diagnostics);
            diagnostics.SceneCount = scenePaths.Count;
            PatchHelper.Log(Message.FoundScenes(scenePaths.Count));
            // Scenes can share large texture and animation dependencies. Load one graph at a time.
            foreach (var path in scenePaths)
            {
                if (deadline.IsExpired || materials.HasBoundedTarget) break;
                if (HasNoMaterialProperties(path))
                {
                    diagnostics.SkippedScenes++;
                }
                else
                {
                    var result = await LoadResourceAsync(tree, path, "PackedScene", deadline, diagnostics);
                    if (result.Resource is PackedScene packed)
                        await ExtractMaterialsAsync(packed, path, materials, tree, deadline, diagnostics);
                    else if (result.Outcome != LauncherThreadedLoadOutcome.DeadlineExceeded)
                        diagnostics.RecordSceneExtractionFailure(path, result.Failure ?? "Expected a PackedScene");
                }
                if (deadline.IsExpired) break;
                progress.ReportSceneScanProgress(++diagnostics.ScannedSceneCount, scenePaths.Count);
                if (diagnostics.ScannedSceneCount % 32 == 0 && !await LauncherAsyncYield.ProcessFrameAsync(tree, deadline))
                    break;
            }

            if (deadline.IsExpired)
            {
                PatchHelper.Log(Message.SceneScanStoppedByBudget(diagnostics.ScannedSceneCount, scenePaths.Count));
                diagnostics.SceneScanStoppedByBudget = true;
                diagnostics.MarkDeadlineReached();
            }
        }

        private static bool HasNoMaterialProperties(string path)
        {
            if (FileAccess.FileExists(path + RemapExtension)) return false;
            using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
            if (file == null || file.GetLength() > 256 * 1024) return false;
            var length = (int)file.GetLength();
            var contents = file.GetBuffer(length);
            return contents.Length == length && CanSkipScene(contents);
        }

        private static async Task ExtractMaterialsAsync(PackedScene packed, string scenePath, WarmupMaterialCollection materials, SceneTree tree, LauncherMonotonicDeadline deadline, ShaderWarmupMaterialScanDiagnostics diagnostics)
        {
            var state = packed.GetState();
            int nodeCount = state.GetNodeCount();
            for (int nodeIndex = 0; nodeIndex < nodeCount; nodeIndex++)
            {
                if (deadline.IsExpired)
                {
                    diagnostics.MarkDeadlineReached();
                    return;
                }

                int propertyCount = state.GetNodePropertyCount(nodeIndex);
                for (int propertyIndex = 0; propertyIndex < propertyCount; propertyIndex++)
                {
                    var propName = state.GetNodePropertyName(nodeIndex, propertyIndex).ToString();
                    if (!IsMaterialProperty(propName))
                        continue;
                    TryExtractMaterialProperty(state, scenePath, nodeIndex, propertyIndex, propName, materials, diagnostics);
                }

                if ((nodeIndex + 1) % 64 == 0 && !await LauncherAsyncYield.ProcessFrameAsync(tree, deadline))
                {
                    diagnostics.MarkDeadlineReached();
                    return;
                }
            }
        }

        private static bool IsMaterialProperty(string propName) => propName is "material" or "process_material" or "surface_material_override/0";
        private static void TryExtractMaterialProperty(SceneState state, string scenePath, int nodeIndex, int propertyIndex, string propName, WarmupMaterialCollection materials, ShaderWarmupMaterialScanDiagnostics diagnostics)
        {
            try
            {
                var val = state.GetNodePropertyValue(nodeIndex, propertyIndex);
                if (val.Obj is Resource resource)
                    materials.AddResource($"{scenePath}#node{nodeIndex}#{propName}", resource);
            }
            catch (Exception ex)
            {
                diagnostics.RecordPropertyReadFailure(propName, scenePath, ex);
            }
        }

        private static void CollectScenePaths(string dirPath, List<string> paths, LauncherMonotonicDeadline deadline, ShaderWarmupMaterialScanDiagnostics diagnostics)
        {
            VisitFiles(dirPath, (currentDir, fileName) =>
            {
                var cleanName = CleanResourceFileName(fileName);
                if (!IsSceneFile(cleanName))
                    return;
                var cleanPath = CleanResourcePath(currentDir, cleanName);
                if (ShouldSkipScenePathForWarmup(cleanPath))
                    return;
                paths.Add(cleanPath);
            }, deadline, diagnostics);
        }

        private static bool ShouldSkipScenePathForWarmup(string scenePath) => scenePath.Contains("/daily_run/", StringComparison.OrdinalIgnoreCase);
    }
}
