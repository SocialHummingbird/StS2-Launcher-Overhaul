#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.Loader;
using System.Threading.Tasks;
using Godot;
using STS2Mobile.Launcher;
using STS2Mobile.Steam;

namespace LauncherUiPreview;

public partial class PreviewRoot : Control
{
    private readonly Dictionary<string, string> _arguments = new(
        StringComparer.OrdinalIgnoreCase
    );

    private LauncherView _previewView = null!;
    private Control _previewRoot = null!;

    public override async void _Ready()
    {
        try
        {
            await RunAsync();
        }
        catch (Exception ex)
        {
            GD.PushError($"Launcher UI preview failed: {ex}");
            GetTree().Quit(1);
        }
    }

    private async Task RunAsync()
    {
        System.Environment.SetEnvironmentVariable("STS2_LAUNCHER_PREVIEW", "1");
        ParseArguments(OS.GetCmdlineUserArgs());

        if (ReadBool("asset-preload-test", false))
        {
            var context = AssemblyLoadContext.GetLoadContext(typeof(PreviewRoot).Assembly)
                ?? AssemblyLoadContext.Default;
            var directory = ReadRequiredDirectory("managed-runtime-directory");
            Assembly? Resolve(AssemblyLoadContext loadContext, AssemblyName requestedName)
                => ResolveManagedRuntimeDependency(loadContext, requestedName, directory);
            context.Resolving += Resolve;
            try { await AssetPreloadRuntimeTest.RunAsync(this, !ReadBool("unpatched", false)); }
            finally { context.Resolving -= Resolve; }
            GetTree().Quit();
            return;
        }

        if (ReadBool("mod-runtime-test", false))
        {
            var context = AssemblyLoadContext.GetLoadContext(typeof(PreviewRoot).Assembly)
                ?? AssemblyLoadContext.Default;
            var managedRuntimeDirectory = ReadRequiredDirectory(
                "managed-runtime-directory"
            );
            Assembly? ResolveFromManagedRuntime(
                AssemblyLoadContext loadContext,
                AssemblyName requestedName
            ) => ResolveManagedRuntimeDependency(
                loadContext,
                requestedName,
                managedRuntimeDirectory
            );

            context.Resolving += ResolveFromManagedRuntime;
            try
            {
                LoadManagedRuntimeDependency(
                    context,
                    ReadRequiredPath("steamworks-net-path"),
                    "Steamworks.NET"
                );
                var scenario = Read("mod-runtime-scenario", "active");
                if (scenario is "contracts" or "fault" or "native-lifecycle")
                {
                    var data = ReadRequiredPath("runtime-data-dir");
                    var assembly = ReadRequiredPath("game-assembly-path");
                    await ModFrameworkContractTest.RunAsync(data, ReadRequiredPath("base-game-pck-path"), assembly, scenario);
                    File.WriteAllText(Path.Combine(data, "framework-result.json"), System.Text.Json.JsonSerializer.Serialize(new
                    {
                        passed = true,
                        scenario,
                        gameAssemblySha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(assembly))),
                    }));
                }
                else await ModRuntimeActivationTest.RunAsync(
                    ReadRequiredPath("runtime-data-dir"),
                    ReadRequiredPath("base-game-pck-path"),
                    ReadRequiredPath("import-vanilla-saves-root"),
                    Read("base-lib-root", ""),
                    Read("mod-runtime-scenario", "active"),
                    ReadRequiredPath("game-assembly-path"),
                    Read("aram-root", ""),
                    Read("quick-restart-root", ""),
                    Read("additional-mod-root", "")
                );
            }
            finally
            {
                context.Resolving -= ResolveFromManagedRuntime;
            }
            GetTree().Quit();
            return;
        }

        if (ReadBool("layout-test", false))
        {
            var outputDirectory = Path.GetFullPath(Read("output", "layout"));
            var failures = new List<string>();
            var profiles = 0;
            var screenshots = 0;
            foreach (var (widthPx, heightPx, dpi) in new[]
            {
                (360, 800, 0), (390, 900, 0), (412, 915, 0), (900, 900, 0),
                (1280, 800, 0), (915, 412, 0), (320, 640, 0), (740, 360, 0),
                (640, 360, 0), (600, 960, 0), (1080, 2400, 480), (2448, 1848, 480),
            })
            {
                var size = new Vector2I(widthPx, heightPx);
                var profile = LauncherLayoutProfile.ForViewport(size, touchOptimized: true, dpi);
                var viewport = BuildFixture(profile);
                try
                {
                    var session = new LauncherUiInteractionTest.LayoutSession(
                        _previewView, _previewRoot, viewport, profile, outputDirectory, failures, ApplyFixture);
                    await session.RunAsync();
                    profiles++;
                    screenshots += session.Captures;
                }
                finally
                {
                    viewport.QueueFree();
                    await NextFrames(2);
                }
            }
            foreach (var failure in failures.Distinct())
                GD.Print("LAYOUT_FAILURE=" + failure);
            if (failures.Count > 0)
                throw new InvalidOperationException($"{failures.Distinct().Count()} layout regressions. See LAYOUT_FAILURE above.");
            var resultDirectory = Read("runtime-data-dir", "");
            if (!string.IsNullOrWhiteSpace(resultDirectory))
                File.WriteAllText(Path.Combine(resultDirectory, "layout-result.json"),
                    System.Text.Json.JsonSerializer.Serialize(new { profiles, screenshots }));
            GD.Print("PREVIEW_LAYOUT=passed");
            GetTree().Quit();
            return;
        }

        var width = ReadInt("width", 1280);
        var height = ReadInt("height", 800);
        var previewProfile = LauncherLayoutProfile.ForViewport(new Vector2I(width, height), ReadBool("touch", true));
        var previewViewport = BuildFixture(previewProfile);
        ApplyFixture(_previewView, Read("fixture", "ready"));
        _previewView.SelectDestination(ReadDestination(Read("destination", "home")));
        await NextFrames(20);
        RenderingServer.ForceSync();
        RenderingServer.ForceDraw(swapBuffers: false, frameStep: 0d);
        await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        RenderingServer.ForceSync();

        if (ReadBool("interaction-test", false))
        {
            LauncherUiInteractionTest.AssertDashboardGeometry(_previewRoot, previewProfile);
            await LauncherUiInteractionTest.RunAsync(_previewView, _previewRoot);
            await LauncherUiInteractionTest.AssertDownloadProgressMetricsFitAsync(_previewView, _previewRoot);
            await LauncherUiInteractionTest.AssertModsRefreshRejectsStaleCompletionAsync(_previewView, _previewRoot);
            await LauncherUiInteractionTest.AssertModsScrollAfterListGrowthAsync(_previewView, _previewRoot);
            await LauncherUiInteractionTest.AssertTabletModsScrollingAsync(this);
            foreach (var fixture in new[] { "ready", "saved-login", "modded", "error", "signed-out", "guard", "download" })
            {
                ApplyFixture(_previewView, fixture);
                _previewView.SetStatus("The selected version must be redownloaded before it can launch. " + new string('x', 180), LauncherStatusSeverity.Warning);
                _previewView.AppendLog("Long diagnostic identity: " + new string('a', 256));
                foreach (var destination in Enum.GetValues<LauncherDestination>())
                {
                    _previewView.SelectDestination(destination);
                    if (destination == LauncherDestination.Help)
                        _previewView.ShowDiagnosticsConsole();
                    await NextFrames(8);
                    AssertHorizontalFit((ScrollContainer)_previewRoot.FindChild("LauncherPrimaryScroll", true, false));
                }
            }
            GD.Print("PREVIEW_INTERACTION=passed");
        }

        var output = Read("output", "");
        if (!string.IsNullOrWhiteSpace(output))
        {
            var fullPath = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            var error = previewViewport.GetTexture().GetImage().SavePng(fullPath);
            if (error != Error.Ok)
                throw new InvalidOperationException(
                    $"Failed to save preview screenshot: {error}"
                );
            GD.Print($"PREVIEW_SCREENSHOT={fullPath}");
        }

        previewViewport.RenderTargetUpdateMode = SubViewport.UpdateMode.Disabled;
        previewViewport.QueueFree();
        await NextFrames(2);
        GetTree().Quit();
    }

    private static void AssertHorizontalFit(ScrollContainer scroll)
    {
        var bounds = scroll.GetGlobalRect();
        AssertChildrenFit(scroll, bounds);
        scroll.ScrollHorizontal = 100;
        if (scroll.ScrollHorizontal != 0)
            throw new InvalidOperationException("Launcher still permits horizontal scrolling.");
    }

    private static void AssertChildrenFit(Node parent, Rect2 bounds)
    {
        foreach (var child in parent.GetChildren())
        {
            if (child is Control control && control.IsVisibleInTree())
            {
                var rect = control.GetGlobalRect();
                if (rect.Position.X < bounds.Position.X - 2 || rect.End.X > bounds.End.X + 2)
                    throw new InvalidOperationException($"Horizontal overflow: {control.GetPath()} {rect} outside {bounds}");
                AssertChildrenFit(control, bounds);
            }
        }
    }

    private SubViewport BuildFixture(LauncherLayoutProfile profile)
    {
        var viewportSize = (Vector2I)profile.ViewportSize;
        var previewViewport = new SubViewport
        {
            Size = viewportSize,
            Disable3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
        };
        AddChild(previewViewport);

        var previewRoot = new Control
        {
            CustomMinimumSize = new Vector2(viewportSize.X, viewportSize.Y),
            Size = new Vector2(viewportSize.X, viewportSize.Y),
        };
        previewViewport.AddChild(previewRoot);
        previewRoot.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);

        var view = new LauncherView(previewRoot, profile);
        _previewView = view;
        _previewRoot = previewRoot;
        if (ReadBool("interaction-test", false))
            LauncherUiInteractionTest.AssertSupportBeforeSignIn(view, previewRoot);
        GD.Print($"PREVIEW_PROFILE={profile}");
        return previewViewport;
    }

    private static void ApplyFixture(LauncherView view, string fixture)
    {
        fixture = fixture.Trim().ToLowerInvariant();
        switch (fixture)
        {
            case "signed-out":
                view.SetSteamState(LauncherModel.SessionState.Disconnected);
                view.SetStatus("Sign in to continue.", LauncherStatusSeverity.Warning);
                view.HideActions();
                view.SetLoginFormVisible(visible: true, disabled: false);
                break;
            case "guard":
                view.SetStatus("Enter your Steam Guard code.", LauncherStatusSeverity.Warning);
                view.ShowCodePrompt(wasIncorrect: false);
                break;
            case "download":
                view.SetSteamState(LauncherModel.SessionState.LoggedIn);
                view.SetStatus("Downloading...", LauncherStatusSeverity.Working);
                view.ShowDownloadAction("Download Game");
                view.ShowDownloadProgress("Downloading public game files...");
                DepotDownloader.DownloadProgress.Chunks(new DepotChunkTransferProgress(
                    TotalContentBytes: 9L * 1024 * 1024 * 1024,
                    ReusedBytes: 6L * 1024 * 1024 * 1024,
                    ResumedBytes: 1L * 1024 * 1024 * 1024,
                    PlannedDownloadBytes: 2L * 1024 * 1024 * 1024,
                    DownloadedBytes: 860L * 1024 * 1024,
                    Phase: "Downloading"
                )).ApplyTo(view.SetDownloadProgress);
                view.SetDownloadPauseAvailable(true);
                break;
            case "error":
                view.SetStatus("Download required.", LauncherStatusSeverity.Warning);
                view.ShowRetry();
                break;
            case "ready":
            case "saved-login":
            case "modded":
                if (fixture == "saved-login")
                    view.ShowSavedSteamLogin();
                else
                    view.SetSteamState(LauncherModel.SessionState.LoggedIn);
                ApplyReadyFixture(view, modded: fixture == "modded");
                break;
            default:
                throw new ArgumentException($"Unknown preview fixture: {fixture}");
        }
    }

    private static void ApplyReadyFixture(LauncherView view, bool modded)
    {
        view.SetActionPreferences(
            new LauncherPreferences.ActionPreferences(
                gameBranch: "public",
                rendererMode: LauncherRendererMode.Auto
            ),
            new[]
            {
                new LauncherBranchCatalog.BranchOption(
                    "public",
                    source: "local install",
                    isInstalled: true
                ),
                new LauncherBranchCatalog.BranchOption(
                    "beta",
                    metadataVisible: true,
                    windowsManifestDepotCount: 1,
                    passwordRequired: "false",
                    source: "Steam app-info"
                ),
            }
        );
        view.SetSaveSyncPresentation(
            new LauncherSaveSyncPresentation(
                LauncherSaveSyncState.UpToDate,
                "Up to date · Last synced 9 Aug 2026, 10:30",
                "Synced",
                "Up to date",
                "Up to date"
            )
        );
        view.SetStatus("Ready to play.", LauncherStatusSeverity.Ready);
        view.ShowLaunchActions("Play", showUpdate: true);
        view.SetModsPresentation(ReadyModsPresentation(modded));
    }

    private static LauncherModsPresentation ReadyModsPresentation(bool modded)
    {
        var importer = WorkshopMod("3747503308", "ImportVanillaSaves", "Import Vanilla Saves", false);
        LauncherModPresentationItem[] mods = modded
            ? [WorkshopMod("base", "BaseLib", "BaseLib", true), WorkshopMod("restart", "QuickRestart", "Quick Restart 2", true),
               importer, WorkshopMod("aram", "ARAM", "ARAM: Mayhem", false)]
            : [importer];
        return new LauncherModsPresentation(
            modded ? LauncherModPlayMode.Modded : LauncherModPlayMode.Vanilla,
            selectionFingerprint: modded ? "preview-modded" : "preview-vanilla",
            saveNamespaceLabel: modded ? "Modded saves" : "Vanilla saves",
            mods: mods,
            installedCount: mods.Length,
            enabledCount: mods.Count(mod => mod.Enabled),
            hasStaleLastLaunchResult: false
        );

        static LauncherModPresentationItem WorkshopMod(string key, string id, string title, bool enabled)
            => new($"workshop:{key}", id, title, "Workshop", Installed: true, Enabled: enabled, CanChange: true,
                LastLaunchState: LauncherModLastLaunchState.NotTestedYet, IsLastLaunchStale: false,
                Detail: "No matching result from the last launch.");
    }

    private async Task NextFrames(int count)
    {
        for (var i = 0; i < count; i++)
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private static LauncherDestination ReadDestination(string value)
        => value.Trim().ToLowerInvariant() switch
        {
            "home" => LauncherDestination.Home,
            "saves" => LauncherDestination.Saves,
            "versions" => LauncherDestination.Versions,
            "mods" => LauncherDestination.Mods,
            "help" => LauncherDestination.Help,
            _ => throw new ArgumentException($"Unknown preview destination: {value}"),
        };

    private void ParseArguments(string[] args)
    {
        foreach (var argument in args)
        {
            var normalized = argument.TrimStart('-');
            var separator = normalized.IndexOf('=');
            if (separator <= 0)
                continue;
            _arguments[normalized[..separator]] = normalized[(separator + 1)..];
        }
    }

    private string Read(string name, string fallback)
        => _arguments.TryGetValue(name, out var value) ? value : fallback;

    private int ReadInt(string name, int fallback)
        => int.TryParse(Read(name, ""), out var value) ? value : fallback;

    private bool ReadBool(string name, bool fallback)
        => bool.TryParse(Read(name, ""), out var value) ? value : fallback;

    private string ReadRequiredPath(string name)
    {
        var value = Read(name, "");
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException($"Missing required preview argument: --{name}=<path>");

        return Path.GetFullPath(value);
    }

    private string ReadRequiredDirectory(string name)
    {
        var path = ReadRequiredPath(name);
        if (!Directory.Exists(path))
            throw new DirectoryNotFoundException(
                $"Required preview directory was not found: {path}"
            );

        return path;
    }

    private static Assembly? ResolveManagedRuntimeDependency(
        AssemblyLoadContext context,
        AssemblyName requestedName,
        string managedRuntimeDirectory
    )
    {
        var simpleName = requestedName.Name;
        if (string.IsNullOrWhiteSpace(simpleName)
            || !string.Equals(simpleName, Path.GetFileName(simpleName), StringComparison.Ordinal))
        {
            return null;
        }

        var dependencyPath = Path.Combine(managedRuntimeDirectory, simpleName + ".dll");
        return File.Exists(dependencyPath)
            ? LoadManagedRuntimeDependency(
                context,
                dependencyPath,
                simpleName
            )
            : null;
    }

    private static Assembly LoadManagedRuntimeDependency(
        AssemblyLoadContext context,
        string path,
        string expectedAssemblyName
    )
    {
        if (!File.Exists(path))
            throw new FileNotFoundException(
                $"Required managed preview dependency was not found: {path}",
                path
            );

        var assembly = context.Assemblies.FirstOrDefault(candidate =>
            string.Equals(
                candidate.GetName().Name,
                expectedAssemblyName,
                StringComparison.Ordinal
            )
        ) ?? context.LoadFromAssemblyPath(path);
        if (!string.Equals(
                assembly.GetName().Name,
                expectedAssemblyName,
                StringComparison.Ordinal
            ))
        {
            throw new InvalidDataException(
                $"Expected managed dependency '{expectedAssemblyName}', loaded '{assembly.GetName().Name}'."
            );
        }
        return assembly;
    }
}
