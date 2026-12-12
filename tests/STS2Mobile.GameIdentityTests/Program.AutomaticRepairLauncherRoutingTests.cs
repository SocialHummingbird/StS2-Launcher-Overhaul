using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using STS2Mobile.Launcher;
using STS2Mobile.Steam;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void AutomaticRepairRoutingSelectsOnlyLocalRepair()
    {
        using var repairable = CreateReadinessFixture(
            AndroidPckPreparationVersions.V1,
            ManagedReadinessEntries()
        );
        var original = File.ReadAllBytes(repairable.PckPath);
        Equal(LauncherInstallRoute.Repair, LauncherGameFiles.InspectInstall(repairable.DataDir, repairable.Branch),
            "A repairable installation must select local repair only");
        True(original.SequenceEqual(File.ReadAllBytes(repairable.PckPath)), "Inspecting the repair route must leave the archive alone");

        using var unrecoverable = CreateReadinessFixture(
            AndroidPckPreparationVersions.V1,
            ManagedReadinessEntries()
                .Where(entry => entry.Path != ManagedFmodPckForms.GameScenePath)
                .ToArray()
        );
        Equal(LauncherInstallRoute.Redownload, LauncherGameFiles.InspectInstall(unrecoverable.DataDir, unrecoverable.Branch),
            "Unrecoverable files require confirmation before redownload, without attempting automatic repair");
        True(File.Exists(unrecoverable.PckPath), "Routing must not reset files before confirmation");
    }

    private static void LauncherInstallRoutingRechecksChanges()
    {
        using var fixture = CreateReadinessFixture(AndroidPckPreparationVersions.V2, ManagedReadinessEntries());
        Equal(LauncherInstallRoute.Ready, LauncherGameFiles.InspectInstall(fixture.DataDir, fixture.Branch),
            "A complete installation must select Play");
        File.Delete(fixture.PckPath);
        Equal(LauncherInstallRoute.Download, LauncherGameFiles.InspectInstall(fixture.DataDir, fixture.Branch),
            "A later decision must discard the old route");
    }

    private static void AutomaticRepairModelUsesExistingGuardAndCompletion()
    {
        using var fixture = CreateReadinessFixture(
            AndroidPckPreparationVersions.V1,
            ManagedReadinessEntries(mixedRecognizedForms: true)
        );
        SeedDownloadState(fixture);
        var downloadStatePath = Path.Combine(
            SteamGameInstallPaths.DownloadStateDirectoryPath(
                fixture.DataDir,
                fixture.Branch
            ),
            "123.id"
        );
        var downloadStateBytes = File.ReadAllBytes(downloadStatePath);
        using var model = new LauncherModel(fixture.DataDir);
        LauncherDownloadResult? completion = null;
        LauncherBranchOperationFailure? failure = null;
        var steamSessionTransitions = 0;
        var progressMessages = new List<string>();
        model.DownloadCompleted += value => completion = value;
        model.DownloadFailed += value => failure = value;
        model.SessionStateChanged += _ => steamSessionTransitions++;
        model.DownloadProgressChanged += value => value.ApplyTo(
            (_, text) => progressMessages.Add(text)
        );

        Equal(
            InstalledGameVersionReadiness.AutomaticRepair,
            LocalPckRepairOperation.ClassifyForLauncherRouting(
                fixture.DataDir,
                fixture.Branch
            ),
            "The production-shaped v1 fixture must enter the real automatic-repair route."
        );

        model.StartDownloadAsync(fixture.Branch, LauncherGameFiles.InspectInstall(fixture.DataDir, fixture.Branch))
            .GetAwaiter()
            .GetResult();

        True(failure == null, $"Local repair unexpectedly failed: {failure?.Message}");
        True(completion != null, "Local repair must use the existing DownloadCompleted event.");
        Equal(fixture.Branch, completion!.Readiness.Branch, "Completion must carry the validated branch");
        Equal(fixture.Branch, completion.Completion.Branch, "Repair completion must identify the installed branch");
        Equal(
            0,
            steamSessionTransitions,
            "Normal launcher classification must start local repair without beginning a Steam session."
        );
        Equal(
            AndroidPckPreparationVersions.V2,
            BranchInstallStateStore.Current.Read(
                fixture.DataDir,
                fixture.Branch
            ).PckPreparationVersion,
            "Guarded local repair must publish v2 readiness."
        );
        True(File.Exists(fixture.PckPath), "Automatic repair must not delete the selected PCK.");
        True(
            downloadStateBytes.AsSpan().SequenceEqual(File.ReadAllBytes(downloadStatePath)),
            "Automatic repair must not invoke the redownload reset path."
        );
        True(
            progressMessages.Contains(LocalPckRepairOperation.ProgressMessage),
            "Automatic repair must publish the exact preparation progress text."
        );
    }

    private static void InterruptedRepairRoutesBackToAutomaticRepair()
    {
        using var fixture = CreateReadinessFixture(
            AndroidPckPreparationVersions.V1,
            ManagedReadinessEntries(mixedRecognizedForms: true)
        );
        using (BranchInstallUpdate.StartOrResume(
            fixture.DataDir,
            fixture.Branch,
            targetDepots: null,
            phase: LocalPckRepairOperation.StartingPhase
        ))
        {
        }

        Equal(
            InstalledGameVersionReadiness.AutomaticRepair,
            LocalPckRepairOperation.ClassifyForLauncherRouting(
                fixture.DataDir,
                fixture.Branch
            ),
            "An interrupted local repair must route back into the same automatic operation."
        );
    }
}
