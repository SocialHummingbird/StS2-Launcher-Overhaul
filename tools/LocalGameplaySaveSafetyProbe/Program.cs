#nullable enable

using System.Text;
using System.Text.Json;
using MegaCrit.Sts2.Core.Saves;
using SteamKit2;
using STS2Mobile;
using STS2Mobile.Launcher;
using STS2Mobile.Steam;
using STS2Mobile.Steam.Workshop;

namespace LocalGameplaySaveSafetyProbe;

internal static class Program
{
    private static int _passed;
    private static async Task Main(string[] args)
    {
        if (args.Length != 0)
            throw new ArgumentException("The focused probe does not accept arguments.");
        await RunAsync(
            "local save paths stay contained",
            LocalSavePathsStayContainedAsync
        );
        await RunAsync(
            "local save writes are atomic",
            LocalSaveWritesAreAtomicAsync
        );
        await RunAsync(
            "synchronization makes four deterministic decisions",
            SynchronizationMakesFourDecisionsAsync
        );
        await RunAsync(
            "save status presentation distinguishes four truthful states",
            SaveStatusPresentationDistinguishesFourTruthfulStatesAsync
        );
        await RunAsync(
            "sync failures log the stage and safe error codes",
            SyncFailureDiagnosticsAsync
        );
        await RunAsync("support reports distinguish progress transfers from gameplay", ProgressDiagnosticsAsync);
        await RunAsync(
            "interrupted Pull leaves local saves intact",
            InterruptedPullLeavesLocalSavesIntactAsync
        );
        await RunAsync(
            "failed Push stays dirty and retryable",
            FailedPushStaysDirtyAndRetryableAsync
        );
        await RunAsync(
            "Pull completes before save loading",
            PullCompletesBeforeSaveLoadingAsync
        );
        await RunAsync(
            "a local save queues Push without the launcher",
            LocalSaveQueuesPushWithoutLauncherAsync
        );
        await RunAsync(
            "manual Push and Pull use one synchronization service",
            ManualPushAndPullUseOneServiceAsync
        );
        await RunAsync(
            "mod selection and discovery survive restart",
            ModSelectionAndDiscoverySurviveRestartAsync
        );
        await RunAsync(
            "selected game version survives restart and drives launch readiness",
            SelectedGameVersionSurvivesRestartAndDrivesLaunchReadinessAsync
        );
        await RunAsync(
            "Android startup guard stays alive after main-menu preparation",
            AndroidStartupGuardStaysAliveAfterMainMenuPreparationAsync
        );

        await RunAsync("partial upload batch preserves baseline and gates deletions", PartialUploadBatchPreservesRecoveryAsync);
        await RunAsync("gameplay changes during upload batch stay pending", GameplayChangesDuringBatchAsync);
        await RunAsync("credential refresh waits for upload batch", CredentialsWaitForBatchAsync);
        Console.WriteLine($"Focused local-save, synchronization, mod, version, and startup probe passed {_passed} scenarios.");
        Console.WriteLine(
            "Scope: FakeSaveRemote validates deterministic synchronization behavior only; it does not prove Steam Cloud or Android transport."
        );
        Console.WriteLine(
            "Scope: the representative mod is a desktop fixture; it does not prove Android mod activation or an in-game effect."
        );
    }

    private static Task SelectedGameVersionSurvivesRestartAndDrivesLaunchReadinessAsync()
    {
        var root = NewTempDirectory();
        try
        {
            WithPreviewDataDirectory(root, () =>
            {
                const string selectedBranch = "beta";
                LauncherPreferences.SaveGameBranch(selectedBranch);

                var fresh = LauncherPreferences.ReadActionPreferences();
                Expect(
                    fresh.GameBranch == selectedBranch,
                    "The selected game version did not survive a fresh preference load."
                );

                var slotDirectory = SteamGameInstallPaths.VersionSlotDirectory(
                    root,
                    selectedBranch
                );
                var gameDirectory = SteamGameInstallPaths.GameDirectory(
                    root,
                    selectedBranch
                );
                var pckPath = Path.Combine(gameDirectory, LauncherStorageNames.GamePck);
                var sourceAssemblyPath = Path.Combine(
                    gameDirectory,
                    "data_sts2_windows_x86_64",
                    "sts2.dll"
                );
                Directory.CreateDirectory(Path.GetDirectoryName(sourceAssemblyPath)!);
                WriteValidFixturePck(pckPath);
                File.WriteAllBytes(sourceAssemblyPath, new byte[] { 1 });
                // File publication precedes the completion marker, as in an
                // installed generation. Identity rejects files newer than it.
                File.SetLastWriteTimeUtc(pckPath, DateTime.UtcNow.AddMinutes(-2));
                File.SetLastWriteTimeUtc(sourceAssemblyPath, DateTime.UtcNow.AddMinutes(-2));
                File.WriteAllLines(
                    SteamGameInstallPaths.BranchMarkerPath(root, selectedBranch),
                    new[]
                    {
                        $"{LauncherBranchMarkerFields.Branch} {selectedBranch}",
                        $"{LauncherBranchMarkerFields.DepotManifestCount} 1",
                        $"{LauncherBranchMarkerFields.DepotManifestRow} depot=2868840 manifest=123 branch={selectedBranch} manifestSource=selected",
                        $"{LauncherBranchMarkerFields.DepotsMatchingPublic} 0",
                        $"{LauncherBranchMarkerFields.DepotsDifferingFromPublic} 1",
                        $"{LauncherBranchMarkerFields.DepotsWithoutPublicComparison} 0",
                        $"{LauncherBranchMarkerFields.DepotsInheritedFromPublic} 0",
                        $"{LauncherBranchMarkerFields.DepotsMissingSelectedManifest} 0",
                        $"{LauncherBranchMarkerFields.InstallSlotKind} {SteamGameInstallPaths.VersionSlotKind(selectedBranch)}",
                        $"{LauncherBranchMarkerFields.InstallSlotDirectory} {slotDirectory}",
                    }
                );

                var identity = GameIdentityReader.ReadInstalled(root, selectedBranch);
                var depots = new[] { new BranchInstallDepot(2868840, 123, "selected") };
                var transactionId = Guid.NewGuid();
                BranchInstallStateStore.Current.BeginUpdating(
                    root, selectedBranch, transactionId, "selected-version-probe", depots
                );
                BranchInstallStateStore.Current.CommitReady(
                    root, selectedBranch, transactionId, identity, depots,
                    AndroidPckPreparationVersions.V2
                );

                var readiness = LauncherLaunchReadiness.EvaluateDownloadedState(
                    root,
                    fresh.GameBranch,
                    "focused selected-version test"
                );
                Expect(
                    readiness.Ready && readiness.Branch == selectedBranch,
                    $"Fresh version selection did not reach launch readiness: {readiness.ReadinessProblem}"
                );
                var discovered = LauncherBranchCatalog.ReadSelectableBranches(root);
                Expect(
                    discovered.Single(option => option.Branch == selectedBranch).IsInstalled,
                    "Valid downloaded evidence did not mark the selected version as installed."
                );
                Expect(
                    string.Equals(
                        LauncherGameFiles.PckPath(root, fresh.GameBranch),
                        pckPath,
                        StringComparison.OrdinalIgnoreCase
                    )
                        && Path.GetFullPath(pckPath).StartsWith(
                            Path.GetFullPath(slotDirectory) + Path.DirectorySeparatorChar,
                            StringComparison.OrdinalIgnoreCase
                        )
                        && !File.Exists(
                            LauncherGameFiles.PckPath(root, SteamGameBranch.Public)
                        ),
                    "Launch readiness widened the selected beta version to the public slot."
                );
            });

            return Task.CompletedTask;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task AndroidStartupGuardStaysAliveAfterMainMenuPreparationAsync()
    {
        var preparationCompleted = NewSignal();
        var releasePreparation = NewSignal();
        var startupObserved = NewSignal();
        var lifetimeAnchorEntered = NewSignal();
        var releaseLifetimeAnchor = NewSignal();

        async Task<bool> PrepareMainMenuAsync()
        {
            await releasePreparation.Task;
            preparationCompleted.TrySetResult(true);
            return true;
        }

        void MarkStartupObserved()
        {
            Expect(
                preparationCompleted.Task.IsCompletedSuccessfully,
                "Startup was observed before main-menu preparation completed."
            );
            startupObserved.TrySetResult(true);
        }

        Task HoldStartupLifetimeAsync()
        {
            Expect(
                startupObserved.Task.IsCompletedSuccessfully,
                "The startup lifetime guard ran before startup was observed."
            );
            lifetimeAnchorEntered.TrySetResult(true);
            return LauncherGameStartupRecovery.HoldAndroidStartupTaskAfterObservedAsync(
                isAndroid: true,
                releaseLifetimeAnchor.Task
            );
        }

        var handoff = LauncherGameStartupRecovery.CompleteMainMenuHandoffAsync(
            PrepareMainMenuAsync,
            MarkStartupObserved,
            HoldStartupLifetimeAsync
        );
        releasePreparation.TrySetResult(true);
        await preparationCompleted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await startupObserved.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await lifetimeAnchorEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Expect(
            !handoff.IsCompleted,
            "The Android startup task returned when main-menu preparation completed."
        );

        releaseLifetimeAnchor.TrySetResult(true);
        await handoff.WaitAsync(TimeSpan.FromSeconds(2));
    }

    private static Task LocalSavePathsStayContainedAsync()
    {
        var container = NewTempDirectory();
        var root = Path.Combine(container, "saves");
        try
        {
            ISaveStore store = new AndroidLocalSaveStore(root);
            store.WriteFile("profile1/saves/progress.save", "nested");
            store.WriteFile("user://settings.save", "user-data");

            Expect(
                File.ReadAllText(
                    Path.Combine(root, "profile1", "saves", "progress.save")
                ) == "nested",
                "A valid nested save was not written below the local root."
            );
            Expect(
                File.ReadAllText(Path.Combine(root, "settings.save")) == "user-data",
                "A user:// save was not written below the local root."
            );

            ExpectWriteRejected(
                store,
                "../escape.save",
                Path.Combine(container, "escape.save")
            );
            ExpectWriteRejected(
                store,
                Path.Combine(root, "rooted.save"),
                Path.Combine(root, "rooted.save")
            );
            return Task.CompletedTask;
        }
        finally
        {
            Directory.Delete(container, recursive: true);
        }
    }

    private static async Task LocalSaveWritesAreAtomicAsync()
    {
        var root = NewTempDirectory();
        try
        {
            const string progress = "profile1/saves/progress.save";
            // A blocked diagnostic destination must not prevent the save or its upload notification.
            Directory.CreateDirectory(SaveDiagnostics.LogPath(root));
            var callbackSawCommittedBytes = false;
            ISaveStore store = new AndroidLocalSaveStore(
                root,
                path =>
                {
                    if (path == progress)
                    {
                        callbackSawCommittedBytes =
                            File.ReadAllText(Path.Combine(root, path)) == "committed";
                    }
                }
            );
            store.WriteFile(progress, "committed");
            Expect(
                callbackSawCommittedBytes && store.ReadFile(progress) == "committed",
                "A diagnostic failure blocked the commit, read or notification."
            );

            var destination = Path.Combine(root, "current_run.save");
            File.WriteAllText(destination, "original");
            using var cancellation = new CancellationTokenSource();
            var canceled = false;
            try
            {
                await CancellableAtomicFile.WriteAsync(
                    destination,
                    overwrite: true,
                    async (stagingPath, token) =>
                    {
                        await File.WriteAllTextAsync(stagingPath, "replacement", token);
                        cancellation.Cancel();
                    },
                    cancellation.Token
                );
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }

            Expect(canceled, "The interrupted atomic replacement did not cancel.");
            Expect(
                File.ReadAllText(destination) == "original",
                "The interrupted replacement changed the committed save."
            );
            Expect(
                !Directory.EnumerateFiles(
                    root,
                    "*.sts2-atomic-*.tmp",
                    SearchOption.AllDirectories
                ).Any(),
                "The interrupted replacement left a staging file behind."
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static Task SynchronizationMakesFourDecisionsAsync()
    {
        var baseline = Manifest(('A', "settings.save"));
        var localChange = Manifest(('B', "settings.save"));
        var remoteChange = Manifest(('C', "settings.save"));
        var state = new SaveSyncService.SyncState
        {
            LastLocalManifest = baseline,
            LastRemoteManifest = baseline,
        };

        ExpectDecision(
            state,
            baseline,
            baseline,
            SaveSyncService.SyncOutcome.NoChange,
            SaveSyncService.SyncPrompt.None
        );
        ExpectDecision(
            state,
            localChange,
            baseline,
            SaveSyncService.SyncOutcome.Push,
            SaveSyncService.SyncPrompt.None
        );
        ExpectDecision(
            state,
            baseline,
            remoteChange,
            SaveSyncService.SyncOutcome.Pull,
            SaveSyncService.SyncPrompt.None
        );
        ExpectDecision(
            state,
            localChange,
            remoteChange,
            SaveSyncService.SyncOutcome.Conflict,
            SaveSyncService.SyncPrompt.ChooseSource
        );
        return Task.CompletedTask;
    }

    private static async Task SaveStatusPresentationDistinguishesFourTruthfulStatesAsync()
    {
        var completedAt = new DateTimeOffset(2026, 8, 9, 9, 30, 0, TimeSpan.Zero);
        var upToDate = LauncherSaveSyncPresentation.FromStatus(
            new SaveSyncService.StatusSnapshot(
                HasCredentials: true,
                HasSuccessfulSync: true,
                LastSuccessfulSyncUtc: completedAt,
                ChangesQueued: false,
                RetryRequired: false,
                Availability: SaveSyncService.SyncAvailability.Available
            )
        );
        Expect(
            upToDate.State == LauncherSaveSyncState.UpToDate
                && upToDate.Summary.StartsWith(
                    "Up to date · Last synced ",
                    StringComparison.Ordinal
                )
                && !upToDate.ShowEndpointDetails,
            "A completed reconciliation did not map to the compact Up to date state."
        );

        var notSynced = LauncherSaveSyncPresentation.FromStatus(
            new SaveSyncService.StatusSnapshot(
                HasCredentials: true,
                HasSuccessfulSync: false,
                LastSuccessfulSyncUtc: null,
                ChangesQueued: false,
                RetryRequired: false,
                Availability: SaveSyncService.SyncAvailability.Available
            )
        );
        Expect(
            notSynced.State == LauncherSaveSyncState.NotSyncedYet
                && notSynced.Summary == "Not synced yet"
                && !notSynced.ShowEndpointDetails,
            "A credentialed first use did not map to Not synced yet."
        );

        var failed = LauncherSaveSyncPresentation.FromStatus(
            new SaveSyncService.StatusSnapshot(
                HasCredentials: true,
                HasSuccessfulSync: true,
                LastSuccessfulSyncUtc: completedAt,
                ChangesQueued: false,
                RetryRequired: false,
                Availability: SaveSyncService.SyncAvailability.Available,
                LastFailureKind: SaveSyncService.SyncFailureKind.Other
            )
        );
        Expect(
            failed.State == LauncherSaveSyncState.SyncFailed
                && failed.Summary == "Sync failed"
                && failed.ShowEndpointDetails,
            "A failed latest attempt was hidden behind an older successful sync."
        );

        var offline = LauncherSaveSyncPresentation.FromStatus(
            new SaveSyncService.StatusSnapshot(
                HasCredentials: true,
                HasSuccessfulSync: true,
                LastSuccessfulSyncUtc: completedAt,
                ChangesQueued: true,
                RetryRequired: false,
                Availability: SaveSyncService.SyncAvailability.Unavailable
            )
        );
        Expect(
            offline.State == LauncherSaveSyncState.Offline
                && offline.Summary == "Offline"
                && offline.ShowEndpointDetails,
            "Explicit connection unavailability did not map to Offline."
        );

        var queued = LauncherSaveSyncPresentation.FromStatus(
            new SaveSyncService.StatusSnapshot(
                HasCredentials: true,
                HasSuccessfulSync: true,
                LastSuccessfulSyncUtc: completedAt,
                ChangesQueued: true,
                RetryRequired: false,
                Availability: SaveSyncService.SyncAvailability.Available
            )
        );
        Expect(
            queued.State == LauncherSaveSyncState.ChangesQueued,
            "Queued local changes were falsely presented as Offline."
        );
        Expect(
            SaveSyncService.FailureKindFor(
                new SteamLogonFailedException(
                    EResult.InvalidPassword
                )
            ) == SaveSyncService.SyncFailureKind.Authentication,
            "A rejected password did not require new authentication."
        );
        Expect(
            SaveSyncService.FailureKindFor(
                new SteamLogonFailedException(
                    EResult.ServiceUnavailable
                )
            ) == SaveSyncService.SyncFailureKind.Other,
            "A transient Steam service failure was mislabeled as bad credentials."
        );
        Expect(
            SaveSyncService.FailureKindFor(
                new System.Net.Sockets.SocketException(
                    (int)System.Net.Sockets.SocketError.NetworkDown
                )
            ) == SaveSyncService.SyncFailureKind.Offline,
            "An explicit network-down socket result did not map to Offline."
        );
        Expect(
            SaveSyncService.FailureKindFor(
                new System.Net.Sockets.SocketException(
                    (int)System.Net.Sockets.SocketError.ConnectionRefused
                )
            ) == SaveSyncService.SyncFailureKind.Other,
            "A reachable-network socket failure was mislabeled Offline."
        );
        var root = NewTempDirectory();
        try
        {
            var remote = new FakeSaveRemote();
            var service = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            );
            var completed = await ReconcileAsync(service);
            Expect(completed.Success, "The status fixture did not complete reconciliation.");

            var statusPath = Directory.GetFiles(
                root,
                SaveSyncService.StatusFileName,
                SearchOption.AllDirectories
            ).Single();
            var persisted = JsonSerializer.Deserialize<SaveSyncService.SyncStatus>(
                File.ReadAllText(statusPath)
            );
            Expect(
                persisted?.LastSuccessfulSyncUtc != null
                    && persisted.LastFailureKind == SaveSyncService.SyncFailureKind.None,
                "A successful reconciliation did not persist its completion truth."
            );

            remote.FailNextEnumerationOffline();
            var unavailable = await ReconcileAsync(service);
            Expect(
                !unavailable.Success
                    && unavailable.FailureKind == SaveSyncService.SyncFailureKind.Offline,
                "An explicit socket-unavailable failure did not produce Offline."
            );
            persisted = JsonSerializer.Deserialize<SaveSyncService.SyncStatus>(
                File.ReadAllText(statusPath)
            );
            Expect(
                persisted?.LastFailureKind == SaveSyncService.SyncFailureKind.Offline,
                "The latest failed attempt was not persisted over the earlier success."
            );

            File.Delete(statusPath);
            var missingStatus = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            ).GetCurrentStatusSnapshot();
            Expect(
                missingStatus.SyncStatusUnknown
                    && LauncherSaveSyncPresentation.FromStatus(missingStatus).State
                        == LauncherSaveSyncState.StatusUnknown,
                "A baseline without its completion record falsely appeared current."
            );

            var recovered = await ReconcileAsync(service);
            Expect(recovered.Success, "The disagreement fixture did not restore status.");
            File.WriteAllText(
                FindSyncStatePath(root),
                "{ not valid sync state"
            );
            var missingBaseline = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            ).GetCurrentStatusSnapshot();
            Expect(
                missingBaseline.SyncStatusUnknown
                    && LauncherSaveSyncPresentation.FromStatus(missingBaseline).State
                        == LauncherSaveSyncState.StatusUnknown,
                "A completion record without a valid baseline falsely appeared current."
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task SyncFailureDiagnosticsAsync()
    {
        var root = NewTempDirectory();
        var messages = new List<string>();
        PatchHelper.LogEmitted += messages.Add;
        try
        {
            const string path = "private-profile/secret.save";
            var remote = new FakeSaveRemote((path, Bytes("private-save-data")));
            var service = new SaveSyncService(new AndroidLocalSaveStore(root), remote);
            remote.FailNextEnumerationOffline();
            var offline = await ReconcileAsync(service);
            Expect(offline.FailureKind == SaveSyncService.SyncFailureKind.Offline
                && messages.Any(line => line.Contains("stage=enumerate") && line.Contains("NetworkDown")),
                "A failed listing must identify the socket error and enumeration stage.");

            messages.Clear();
            remote.InterruptNextDownload(path, new IOException("private-account", new HttpRequestException(
                "https://example.invalid/?token=secret-token", null, System.Net.HttpStatusCode.Forbidden)));
            var failed = await ReconcileAsync(service);
            Expect(!failed.Success && messages.Any(line => line.Contains("request=Reconcile")
                && line.Contains("stage=pull") && line.Contains("http=403")),
                "An automatic choice to pull must identify the transfer and nested HTTP failure.");
            var log = string.Join('\n', messages);
            Expect(!log.Contains("private-") && !log.Contains("secret") && !log.Contains("example.invalid"),
                "Failure diagnostics must omit save paths, contents, account details and signed URLs.");

            messages.Clear();
            remote.InterruptNextDownload(path, new SteamLogonFailedException(EResult.Expired));
            var expired = await ReconcileAsync(service);
            Expect(expired.FailureKind == SaveSyncService.SyncFailureKind.Authentication
                && messages.Any(line => line.Contains("steam=Expired")),
                "An expired Steam login must retain its result code and sign-in prompt.");
        }
        finally
        {
            PatchHelper.LogEmitted -= messages.Add;
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task ProgressDiagnosticsAsync()
    {
        var root = NewTempDirectory();
        try
        {
            const string path = "modded/profile2/saves/progress.save";
            const string unrelated = "private-name/profile2/saves/progress.save";
            var remote = new FakeSaveRemote((path, Bytes("old")), (path + ".backup", Bytes("backup")),
                (unrelated, Bytes("private-content")), ("profile1/saves/history/123.run", Bytes("history")));
            var service = new SaveSyncService(new AndroidLocalSaveStore(root), remote);
            Expect((await ReconcileAsync(service)).Success, "Initial progress download failed.");
            remote.SetFile(path, Bytes("new"));
            Expect((await ReconcileAsync(service)).Success, "Updated progress download failed.");
            ISaveStore game = new AndroidLocalSaveStore(root, service.NotifyLocalMutationCommitted);
            Expect(game.ReadFile(path) == "new" && await game.ReadFileAsync(path + ".backup") == "backup",
                "The game must receive unmodified primary and backup files.");
            game.ReadFile(unrelated);
            var report = Report();
            Expect(report.Contains("local=" + Stamp("old")) && report.Contains("steam=" + Stamp("new"))
                && report.Contains($"pull verified {path} {Stamp("new")}"),
                "The report must distinguish same-size changes and show the verified on-disk result.");
            Expect(report.Contains($"game read {path} {Stamp("new")}")
                && report.Contains($"game read {path}.backup {Stamp("backup")}")
                && !report.Contains("game write") && !report.Contains("private-") && !report.Contains("123.run"),
                "Only gameplay reads of known progress files belong in the trace. Pulls are not gameplay writes.");

            remote.FailNextUpload();
            game.WriteFile(path, "local-secret");
            Expect(service.FlushAutomaticPush(TimeSpan.FromSeconds(5)) && service.HasPendingLocalChanges(),
                "The failed automatic upload must stay pending.");
            report = Report();
            Expect(report.Contains($"game write {path} {Stamp("local-secret")}") && report.Contains("stage=push")
                && !report.Contains("upload verified") && !report.Contains("local-secret"),
                "A committed local write is not a verified upload. Save contents must stay private.");
            Expect((await ReconcileAsync(service)).Success && Report().Contains($"upload verified {path} {Stamp("local-secret")}"),
                "A verified retry should identify exactly which version reached Steam.");

            string Report()
            {
                var text = new StringBuilder();
                WithPreviewDataDirectory(root, () => LauncherDiagnostics.AppendDiagnosticReportFiles(text, root));
                return text.ToString();
            }
            static string Stamp(string text) => $"{Bytes(text).Length}B sha1={Convert.ToHexString(System.Security.Cryptography.SHA1.HashData(Bytes(text)))}";
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task InterruptedPullLeavesLocalSavesIntactAsync()
    {
        var root = NewTempDirectory();
        try
        {
            WriteSave(root, "a.save", "local-a");
            WriteSave(root, "b.save", "local-b");
            var remote = new FakeSaveRemote(
                ("a.save", Bytes("local-a")),
                ("b.save", Bytes("local-b"))
            );
            var service = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            );
            Expect(
                (await ReconcileAsync(service)).Success,
                "The interrupted-Pull fixture did not establish a baseline."
            );
            remote.SetFile("a.save", Bytes("steam-a"));
            remote.SetFile("b.save", Bytes("steam-b"));
            remote.SetFile("c.save", Bytes("steam-c"));
            remote.SetFile("d.save", Bytes("steam-d"));
            remote.InterruptNextDownload("d.save");
            var savesBefore = SnapshotLocalFiles(root);
            var statePath = FindSyncStatePath(root);
            var stateBefore = File.ReadAllBytes(statePath);

            var result = await service.SyncAsync(
                SaveSyncService.SyncRequest.Pull,
                overwriteConfirmed: true,
                localWritesAreStopped: true,
                cancellationToken: CancellationToken.None
            );

            Expect(!result.Success, "A Pull interrupted during staging reported success.");
            Expect(
                FileSetsEqual(savesBefore, SnapshotLocalFiles(root)),
                "An interrupted Pull changed the complete local file set."
            );
            Expect(
                File.ReadAllBytes(statePath).SequenceEqual(stateBefore),
                "An interrupted Pull changed sync-state.json."
            );
            var staged = Directory.EnumerateDirectories(root, "pull-staging", SearchOption.AllDirectories).SingleOrDefault();
            Expect(staged != null, "An interrupted pull discarded verified progress.");
            Expect(File.ReadAllText(Path.Combine(staged!, "incoming", "a.save")) == "steam-a",
                "Only a verified file should be available for resumption.");

            File.WriteAllText(Path.Combine(staged!, "incoming", "b.save"), "damaged");
            remote.SetFile("c.save", Bytes("newest!"));
            remote.ResetTransferCounts();
            var restarted = new SaveSyncService(new AndroidLocalSaveStore(root), remote);
            var progress = new List<SaveSyncProgress>();
            var retry = await restarted.SyncAsync(SaveSyncService.SyncRequest.Reconcile, false, true, default, progress.Add);
            Expect(retry.Success && remote.DownloadCount == 3, "Retry must fetch the damaged, changed and unfinished saves.");
            Expect(progress.Any(p => p.Total == 4 && p.Completed == 4 && p.Reused == 1),
                "Progress must count the one verified, unchanged file as resumed.");
            Expect(File.ReadAllText(Path.Combine(root, "a.save")) == "steam-a"
                && File.ReadAllText(Path.Combine(root, "b.save")) == "steam-b"
                && File.ReadAllText(Path.Combine(root, "c.save")) == "newest!"
                && File.ReadAllText(Path.Combine(root, "d.save")) == "steam-d"
                && !Directory.Exists(staged), "Apply all verified files and retire staging on success.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task PartialUploadBatchPreservesRecoveryAsync()
    {
        foreach (var unrelatedChange in new[] { false, true })
        {
            var root = NewTempDirectory();
            try
            {
                var old = Bytes("old");
                var updated = Bytes("updated");
                foreach (var path in new[] { "a.save", "b.save", "obsolete.save" }) WriteSave(root, path, old);
                var remote = new FakeSaveRemote(("a.save", old), ("b.save", old), ("obsolete.save", old));
                var service = new SaveSyncService(new AndroidLocalSaveStore(root), remote);
                Expect((await ReconcileAsync(service)).Success, "Batch baseline must establish.");
                var baseline = JsonSerializer.Serialize(ReadSyncState(root).LastRemoteManifest);
                WriteSave(root, "a.save", updated);
                WriteSave(root, "b.save", updated);
                File.Delete(SavePath(root, "obsolete.save"));
                service.MarkLocalChangesPending();
                remote.FailUploadAt = 2;
                var failed = await ReconcileAsync(service);
                Expect(!failed.Success && remote.UploadCount == 2 && remote.DeleteCount == 0, "Partial upload must stop before deletion.");
                var state = ReadSyncState(root);
                Expect(state.InterruptedTransferMustBeRetried && state.LocalChangesWaitingToUpload
                    && JsonSerializer.Serialize(state.LastRemoteManifest) == baseline, "Partial success must preserve the completed baseline and dirty state.");
                Expect(remote.ReadFile("a.save").SequenceEqual(updated) && remote.ReadFile("b.save").SequenceEqual(old), "Fixture must contain a real partial remote blend.");
                if (unrelatedChange) remote.SetFile("a.save", Bytes("another-client"));
                var retry = await ReconcileAsync(new SaveSyncService(new AndroidLocalSaveStore(root), remote));
                if (unrelatedChange)
                    Expect(retry.Outcome == SaveSyncService.SyncOutcome.Conflict && remote.DeleteCount == 0, "Unrelated remote edits must remain conflicts.");
                else
                    Expect(retry.Success && remote.ReadFile("b.save").SequenceEqual(updated)
                        && remote.DeleteCount == 1 && remote.LastBatchCount == 1, "Retry must upload only the missing file before deletion.");
            }
            finally { Directory.Delete(root, recursive: true); }
        }
    }

    private static async Task GameplayChangesDuringBatchAsync()
    {
        var root = NewTempDirectory();
        try
        {
            WriteSave(root, "settings.save", "old");
            var remote = new FakeSaveRemote(("settings.save", Bytes("old")));
            var service = new SaveSyncService(new AndroidLocalSaveStore(root), remote);
            Expect((await ReconcileAsync(service)).Success, "Gameplay batch baseline must establish.");
            remote.HoldNextUpload();
            ISaveStore gameplay = new AndroidLocalSaveStore(root, service.NotifyLocalMutationCommitted);
            try
            {
                gameplay.WriteFile("settings.save", Bytes("first"));
                await remote.UploadEntered.WaitAsync(TimeSpan.FromSeconds(3));
                gameplay.WriteFile("settings.save", Bytes("second"));
                Expect(service.HasPendingLocalChanges(), "A gameplay write during upload must stay dirty.");
            }
            finally { remote.ReleaseUpload(); }
            Expect(service.FlushAutomaticPush(TimeSpan.FromSeconds(5)), "Follow-up gameplay batch must drain.");
            Expect(remote.ReadFile("settings.save").SequenceEqual(Bytes("second")) && !service.HasPendingLocalChanges(), "The follow-up batch must publish the latest gameplay save.");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static async Task CredentialsWaitForBatchAsync()
    {
        var root = NewTempDirectory();
        try
        {
            WriteSave(root, "settings.save", "old");
            var remote = new FakeSaveRemote(("settings.save", Bytes("old")));
            var service = new SaveSyncService(new AndroidLocalSaveStore(root), remote);
            Expect((await ReconcileAsync(service)).Success, "Credential batch baseline must establish.");
            WriteSave(root, "settings.save", "new");
            service.MarkLocalChangesPending();
            remote.HoldNextUpload();
            var batch = ReconcileAsync(service);
            try
            {
                await remote.UploadEntered.WaitAsync(TimeSpan.FromSeconds(3));
                typeof(SaveSyncService).GetMethod("TryUpdateCredentials", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                    .Invoke(service, new object[] { "contract-account", "refreshed-token" });
                Expect(!remote.WasDisposed, "Credential refresh must not dispose an active transport.");
            }
            finally { remote.ReleaseUpload(); }
            Expect((await batch).Success, "The original batch must finish safely.");
            await ReconcileAsync(service);
            Expect(remote.WasDisposed, "Deferred credentials must apply at the next reconciliation boundary.");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    private static async Task FailedPushStaysDirtyAndRetryableAsync()
    {
        var root = NewTempDirectory();
        try
        {
            const string path = "profile1/saves/current_run.save";
            var original = Bytes("run-old");
            var changed = Bytes("run-new");
            WriteSave(root, path, original);
            var remote = new FakeSaveRemote((path, original));
            var service = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            );
            var baseline = await ReconcileAsync(service);
            Expect(baseline.Success, "The failed-Push fixture did not establish a baseline.");

            remote.FailNextUpload();
            ISaveStore gameplayStore = new AndroidLocalSaveStore(
                root,
                service.NotifyLocalMutationCommitted
            );
            gameplayStore.WriteFile(path, changed);
            Expect(
                service.FlushAutomaticPush(TimeSpan.FromSeconds(5)),
                "The failed Push worker did not settle."
            );

            var failedState = ReadSyncState(root);
            Expect(
                failedState.LocalChangesWaitingToUpload
                    && failedState.InterruptedTransferMustBeRetried,
                "The failed Push cleared its durable dirty or retry marker."
            );

            var restarted = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            );
            Expect(
                restarted.HasPendingLocalChanges(),
                "A new service instance did not load the durable dirty marker."
            );
            var retry = await ReconcileAsync(restarted);
            Expect(
                retry.Success && retry.Outcome == SaveSyncService.SyncOutcome.Push,
                "The durable failed Push was not retryable."
            );
            Expect(
                remote.ReadFile(path).SequenceEqual(changed)
                    && !restarted.HasPendingLocalChanges(),
                "The successful retry did not upload the save and clear dirty state."
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task PullCompletesBeforeSaveLoadingAsync()
    {
        var syncStarted = NewSignal();
        var releaseSync = NewSignal();
        var savesLoaded = false;
        var boundary = LauncherStartupFlow.RunPreloadSaveBoundaryAsync(
            async () =>
            {
                syncStarted.TrySetResult(true);
                await releaseSync.Task;
            },
            () => savesLoaded = true
        );

        await syncStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        Expect(
            !savesLoaded && !boundary.IsCompleted,
            "Save loading started before Pull completed."
        );
        releaseSync.TrySetResult(true);
        await boundary.WaitAsync(TimeSpan.FromSeconds(2));
        Expect(savesLoaded, "Save loading did not run after Pull completed.");
    }

    private static async Task LocalSaveQueuesPushWithoutLauncherAsync()
    {
        var root = NewTempDirectory();
        try
        {
            const string path = "settings.save";
            var original = Bytes("settings-old");
            var changed = Bytes("settings-new");
            WriteSave(root, path, original);
            var remote = new FakeSaveRemote((path, original));
            var service = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            );
            var baseline = await ReconcileAsync(service);
            Expect(baseline.Success, "The automatic-Push fixture did not establish a baseline.");

            remote.HoldNextUpload();
            ISaveStore gameplayStore = new AndroidLocalSaveStore(
                root,
                service.NotifyLocalMutationCommitted
            );
            try
            {
                await Task.Run(() => gameplayStore.WriteFile(path, changed))
                    .WaitAsync(TimeSpan.FromSeconds(2));
                await remote.UploadEntered.WaitAsync(TimeSpan.FromSeconds(2));
                Expect(
                    ReadSyncState(root).LocalChangesWaitingToUpload,
                    "The local save returned before its queued state was durable."
                );
            }
            finally
            {
                remote.ReleaseUpload();
            }

            Expect(
                service.FlushAutomaticPush(TimeSpan.FromSeconds(5)),
                "The queued gameplay Push did not finish."
            );
            Expect(
                remote.ReadFile(path).SequenceEqual(changed)
                    && !service.HasPendingLocalChanges(),
                "The gameplay save was not pushed and cleared in the game process."
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task ManualPushAndPullUseOneServiceAsync()
    {
        await AccountBaselinesStayIsolatedAsync();
        var root = NewTempDirectory();
        try
        {
            const string path = "profile1/saves/progress.save";
            var original = Bytes("progress-old");
            var localChange = Bytes("progress-device");
            var remoteChange = Bytes("progress-steam");
            WriteSave(root, path, original);
            var remote = new FakeSaveRemote((path, original));
            for (var index = 0; index < 200; index++)
            {
                var historyPath = $"profile1/saves/history/{index:D3}.run";
                var history = Bytes($"history-{index:D3}");
                WriteSave(root, historyPath, history);
                remote.SetFile(historyPath, history);
            }
            var service = new SaveSyncService(
                new AndroidLocalSaveStore(root),
                remote
            );
            Expect(
                (await ReconcileAsync(service)).Success,
                "The manual-sync fixture did not establish a baseline."
            );

            remote.ResetTransferCounts();
            WriteSave(root, path, localChange);
            var pushPrompt = await service.SyncAsync(
                SaveSyncService.SyncRequest.Push,
                overwriteConfirmed: false,
                localWritesAreStopped: true,
                cancellationToken: CancellationToken.None
            );
            Expect(
                !pushPrompt.Success
                    && pushPrompt.Prompt == SaveSyncService.SyncPrompt.ConfirmOverwrite
                    && remote.UploadCount == 0
                    && remote.ReadFile(path).SequenceEqual(original),
                "Manual Send changed Steam saves before replacement confirmation."
            );
            var push = await service.SyncAsync(
                SaveSyncService.SyncRequest.Push,
                overwriteConfirmed: true,
                localWritesAreStopped: true,
                cancellationToken: CancellationToken.None
            );
            Expect(
                push.Success
                    && push.Outcome == SaveSyncService.SyncOutcome.Push
                    && remote.ReadFile(path).SequenceEqual(localChange)
                    && remote.UploadCount == 1,
                "Manual Push did not use the synchronization service."
            );

            remote.SetFile(path, remoteChange);
            remote.ResetTransferCounts();
            var pullPrompt = await service.SyncAsync(
                SaveSyncService.SyncRequest.Pull,
                overwriteConfirmed: false,
                localWritesAreStopped: true,
                cancellationToken: CancellationToken.None
            );
            Expect(
                !pullPrompt.Success
                    && pullPrompt.Prompt == SaveSyncService.SyncPrompt.ConfirmOverwrite
                    && remote.DownloadCount == 0
                    && File.ReadAllBytes(SavePath(root, path)).SequenceEqual(localChange),
                "Manual Get changed device saves before replacement confirmation."
            );
            var pull = await service.SyncAsync(
                SaveSyncService.SyncRequest.Pull,
                overwriteConfirmed: true,
                localWritesAreStopped: true,
                cancellationToken: CancellationToken.None
            );
            Expect(
                pull.Success
                    && pull.Outcome == SaveSyncService.SyncOutcome.Pull
                    && File.ReadAllBytes(SavePath(root, path)).SequenceEqual(remoteChange)
                    && remote.DownloadCount == 1,
                "Manual Pull did not use the same synchronization service."
            );
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static async Task AccountBaselinesStayIsolatedAsync()
    {
        var root = NewTempDirectory();
        try
        {
            const string path = "profile1/saves/progress.save";
            var original = Bytes("account-original");
            var changed = Bytes("account-local-change");
            WriteSave(root, path, original);
            var remoteA = new FakeSaveRemote();
            var remoteB = new FakeSaveRemote((path, original));
            var local = new AndroidLocalSaveStore(root);

            // Use the existing credential constructor with offline transports; don't
            // expose a new production interface just for an account-scoping fixture.
            var constructor = typeof(SaveSyncService).GetConstructor(
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance,
                null,
                new[] { typeof(AndroidLocalSaveStore), typeof(string), typeof(string), typeof(Func<ISaveRemote>) },
                null
            )!;
            SaveSyncService ForAccount(string account, ISaveRemote remote)
                => (SaveSyncService)constructor.Invoke(new object[]
                {
                    local, account, "fixture-token", new Func<ISaveRemote>(() => remote),
                });

            Expect((await ReconcileAsync(ForAccount("fixture-account-a", remoteA))).Success,
                "Account A must establish its own synchronization baseline.");
            var stateA = Directory.GetFiles(root, SaveSyncService.StateFileName, SearchOption.AllDirectories).Single();
            var stateBytes = File.ReadAllBytes(stateA);
            WriteSave(root, path, changed);

            var accountB = await ReconcileAsync(ForAccount("fixture-account-b", remoteB));
            Expect(!accountB.Success && accountB.Prompt == SaveSyncService.SyncPrompt.ChooseSource
                && remoteB.UploadCount == 0 && remoteB.ReadFile(path).SequenceEqual(original),
                "Account B must not borrow A's baseline and silently overwrite its remote saves.");
            Expect(File.ReadAllBytes(stateA).SequenceEqual(stateBytes),
                "A different account must preserve the first account's baseline.");
            Expect(File.ReadAllBytes(SavePath(root, path)).SequenceEqual(changed),
                "An account conflict must preserve the local save.");

            var accountA = await ReconcileAsync(ForAccount("fixture-account-a", remoteA));
            Expect(accountA.Success && accountA.Outcome == SaveSyncService.SyncOutcome.Push
                && remoteA.ReadFile(path).SequenceEqual(changed)
                && remoteB.ReadFile(path).SequenceEqual(original),
                "Returning to account A must use its own persisted baseline and remote.");
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static Task ModSelectionAndDiscoverySurviveRestartAsync()
    {
        const ulong workshopId = 3747503308;
        const string selectionKey = "workshop:3747503308";
        const string manifestId = "ImportVanillaSaves";

        var root = NewTempDirectory();
        try
        {
            var fixtureRoot = Path.Combine(root, "workshop", workshopId.ToString());
            var manifestPath = Path.Combine(fixtureRoot, manifestId + ".json");
            var dllPath = Path.Combine(fixtureRoot, manifestId + ".dll");
            var pckPath = Path.Combine(fixtureRoot, manifestId + ".pck");
            const string validManifest =
                """
                {
                  "id": "ImportVanillaSaves",
                  "name": "Import Vanilla Saves",
                  "version": "v0.2.1",
                  "author": "offline fixture",
                  "description": "One representative desktop fixture.",
                  "affects_gameplay": false,
                  "has_dll": true,
                  "has_pck": true,
                  "dependencies": []
                }
                """;
            WriteFixtureFile(manifestPath, validManifest);
            WriteFixtureFile(dllPath, "representative-dll");
            WriteFixtureFile(pckPath, "representative-pck");

            var workshopManifest = SteamWorkshopSyncManifest.Empty(
                Path.Combine(root, "downloads"),
                Path.Combine(root, "workshop")
            );
            var packageFiles = SteamWorkshopPackageInventory.Capture(fixtureRoot);
            workshopManifest.Items.Add(new SteamWorkshopSyncManifestItem
            {
                PublishedFileId = workshopId,
                Installed = new SteamWorkshopInstallation
                {
                    Generation = "save-safety-fixture",
                    Directory = fixtureRoot,
                    Files = packageFiles,
                    ContentSha256 = SteamWorkshopPackageInventory.ContentSha256(packageFiles),
                },
                Title = "Import Vanilla Saves",
                SourceDirectory = fixtureRoot,
                StagedDirectory = fixtureRoot,
                Status = "staged",
                FileCount = 3,
                HasPck = true,
            });
            workshopManifest.SubscribedItemCount = 1;
            workshopManifest.TotalItemCount = 1;

            var selectionPath = Path.Combine(root, "state", "mod_selection.json");
            var selected = new LauncherModSelectionDocument
            {
                PlayMode = LauncherModSelectionState.ModdedModeName,
                EnabledMods = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
                {
                    [selectionKey] = true,
                },
            };
            LauncherModSelectionState.Save(selectionPath, selected);

            // Mutate the source object so the next assertions can only pass by
            // reading the atomically persisted document through a fresh call.
            selected.PlayMode = LauncherModSelectionState.VanillaModeName;
            selected.EnabledMods.Clear();
            var reloaded = LauncherModSelectionState.Load(selectionPath);
            var discovered = LauncherModSelectionState.DiscoverKnownMods(
                reloaded,
                workshopManifest,
                Path.Combine(root, "manual")
            );
            var resolution = LauncherModLaunchPlan.Resolve(reloaded, discovered);
            Expect(
                reloaded.PlayMode == LauncherModSelectionState.ModdedModeName
                    && reloaded.EnabledMods.Count == 1
                    && reloaded.EnabledMods.TryGetValue(selectionKey, out var enabled)
                    && enabled,
                "A fresh load lost the persisted Modded mode or enabled importer."
            );
            Expect(
                discovered.Count == 1
                    && discovered[0].Key == selectionKey
                    && discovered[0].Enabled,
                "The representative Workshop fixture did not resolve to one enabled discovery."
            );
            Expect(
                resolution.Success
                    && resolution.Plan.Mode == LauncherModPlayMode.Modded
                    && resolution.Plan.Sources.Length == 1
                    && resolution.Plan.Roots.Length == 1,
                $"The representative launch plan failed: {resolution.Error?.Message}"
            );
            var plannedMod = resolution.Plan.Sources[0];
            Expect(
                plannedMod.WorkshopId == workshopId && plannedMod.ManifestPath == null
                    && plannedMod.SelectionKey == selectionKey
                    && string.Equals(
                        plannedMod.RootPath,
                        Path.GetFullPath(fixtureRoot),
                        StringComparison.OrdinalIgnoreCase
                    ),
                "The representative launch plan resolved the wrong identity or root."
            );

            var afterRestart = LauncherModSelectionState.Load(selectionPath);
            var restarted = LauncherModLaunchPlan.Resolve(
                afterRestart,
                LauncherModSelectionState.DiscoverKnownMods(
                    afterRestart,
                    workshopManifest,
                    Path.Combine(root, "manual")
                )
            );
            Expect(
                restarted.Success
                    && restarted.Plan.Fingerprint == resolution.Plan.Fingerprint
                    && restarted.Plan.Mode == resolution.Plan.Mode
                    && restarted.Plan.Sources.Length == 1
                    && restarted.Plan.Sources[0].WorkshopId == workshopId
                    && string.Equals(
                        restarted.Plan.Sources[0].RootPath,
                        plannedMod.RootPath,
                        StringComparison.OrdinalIgnoreCase
                    ),
                "The exact selection was not visible after the simulated restart boundary."
            );

            ExpectTruthfulModsPresentation(afterRestart, discovered, root);

            var disabled = new LauncherModSelectionDocument
            {
                PlayMode = LauncherModSelectionState.ModdedModeName,
                EnabledMods = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
                {
                    [selectionKey] = false,
                },
            };
            var disabledResolution = LauncherModLaunchPlan.Resolve(disabled, discovered);
            Expect(
                disabledResolution.Success
                    && disabledResolution.Plan.Mode == LauncherModPlayMode.Modded
                    && disabledResolution.Plan.Sources.IsEmpty
                    && disabledResolution.Plan.Roots.IsEmpty,
                "Disabling every source must preserve Modded mode and pass no sources to the framework."
            );

            var vanilla = new LauncherModSelectionDocument
            {
                PlayMode = LauncherModSelectionState.VanillaModeName,
                EnabledMods = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase)
                {
                    [selectionKey] = true,
                },
            };
            var vanillaResolution = LauncherModLaunchPlan.Resolve(vanilla, discovered);
            Expect(
                vanillaResolution.Success
                    && vanillaResolution.Plan.Mode == LauncherModPlayMode.Vanilla
                    && vanillaResolution.Plan.Sources.IsEmpty
                    && vanillaResolution.Plan.Roots.IsEmpty,
                "Vanilla mode produced a loadable mod plan."
            );

            WriteFixtureFile(manifestPath, "{ malformed");
            var badManifest = LauncherModLaunchPlan.Resolve(
                afterRestart,
                LauncherModSelectionState.DiscoverKnownMods(
                    afterRestart,
                    workshopManifest,
                    Path.Combine(root, "manual")
                )
            );
            Expect(badManifest.Success && badManifest.Plan.Fingerprint != restarted.Plan.Fingerprint
                && badManifest.Plan.Sources.Single().InstalledGeneration == plannedMod.InstalledGeneration,
                "A changed manifest must produce a new live configuration while native parsing retains its errors and the downloaded revision stays stable.");

            WriteFixtureFile(manifestPath, validManifest);
            File.Delete(pckPath);
            var badPayload = LauncherModLaunchPlan.Resolve(
                afterRestart,
                LauncherModSelectionState.DiscoverKnownMods(
                    afterRestart,
                    workshopManifest,
                    Path.Combine(root, "manual")
                )
            );
            Expect(badPayload.Success && badPayload.Plan.Fingerprint != restarted.Plan.Fingerprint
                && badPayload.Plan.Sources.Single().InstalledGeneration == plannedMod.InstalledGeneration,
                "A removed payload must change the live configuration without replacing the native framework's load decision.");

            return Task.CompletedTask;
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static void ExpectTruthfulModsPresentation(
        LauncherModSelectionDocument selection,
        IReadOnlyList<LauncherKnownMod> discoveredMods,
        string fixtureRoot
    )
    {
        var resolution = LauncherModLaunchPlan.Resolve(selection, discoveredMods);
        Expect(resolution.Success, "The presentation fixture source must prepare.");
        var plan = resolution.Plan;
        var source = plan.Sources.Single();
        var dataDir = Path.Combine(fixtureRoot, "results", "ui-states");
        WithPreviewDataDirectory(dataDir, () =>
        {
            const string attempt = "save-safety-attempt";
            const string gameIdentity = "save-safety-game";
            const string runtimePack = "save-safety-runtime";
            LauncherModsPresentation ReadCurrent(string runtime = runtimePack)
                => LauncherModsPresentationState.Build(
                    selection, discoveredMods, AppPaths.AppPrivateLastModLaunchPath,
                    gameIdentityId: gameIdentity, runtimePackId: runtime, currentAttemptId: attempt,
                    configurationId: LauncherModLaunchResultStore.ConfigurationId(plan, gameIdentity, runtime));

            LauncherModsPresentation WriteAndRead(string nativeState, bool nativeError = false,
                LauncherModSelectionDocument? markerSelection = null)
            {
                LauncherModLaunchResultStore.WriteCompletion(
                    plan, attempt, gameIdentity, runtimePack,
                    LauncherModSelectionState.SelectionFingerprint(markerSelection ?? selection),
                    new[]
                    {
                        new LauncherModLaunchResultDocumentItem
                        {
                            SelectionKey = source.SelectionKey,
                            PackageGeneration = source.InstalledGeneration,
                            RelativeManifestPath = "ImportVanillaSaves.json",
                            Id = "ImportVanillaSaves",
                            Name = "Import Vanilla Saves",
                            NativeState = nativeState,
                            NativeErrors = nativeError
                                ? [new() { LocTable = "mod_ui", LocEntryKey = "SAVE_SAFETY_FIXTURE_ERROR" }]
                                : [],
                        },
                    }, nativeIsRunningModded: nativeState is "Loaded" or "Failed");
                return ReadCurrent();
            }

            var current = WriteAndRead("Loaded");
            var importer = current.Mods.Single(mod => mod.Key == "workshop:3747503308");
            Expect(current.Mode == LauncherModPlayMode.Modded
                && current.SaveNamespaceLabel == "Modded saves"
                && current.EnabledCount == 1 && importer.Enabled
                && importer.LastLaunchState == LauncherModLastLaunchState.LoadedLastLaunch,
                "A matching native Loaded result was not surfaced as Loaded last launch.");

            Expect(WriteAndRead("Loaded", nativeError: true).Mods.Single().LastLaunchState
                == LauncherModLastLaunchState.LoadedWithErrors,
                "Native errors on a loaded mod must remain visible.");
            Expect(WriteAndRead("Failed").Mods.Single().LastLaunchState
                == LauncherModLastLaunchState.Failed,
                "A native loading failure must be surfaced as Failed.");
            Expect(WriteAndRead("Skipped").Mods.Single().LastLaunchState
                == LauncherModLastLaunchState.Skipped,
                "A native skipped result must remain distinguishable from loading failure.");
            Expect(WriteAndRead("None").Mods.Single().LastLaunchState
                == LauncherModLastLaunchState.NotRun,
                "A native source that never ran must remain distinguishable from a loaded mod.");

            WriteAndRead("Loaded");
            var staleRuntime = ReadCurrent("different-runtime");
            Expect(staleRuntime.HasStaleLastLaunchResult
                && staleRuntime.Mods.Single().LastLaunchState == LauncherModLastLaunchState.NotTestedYet,
                "A different runtime must make the previous native result stale.");

            var differentSelection = new LauncherModSelectionDocument
            {
                PlayMode = LauncherModSelectionState.ModdedModeName,
                EnabledMods = new Dictionary<string, bool>(selection.EnabledMods, StringComparer.OrdinalIgnoreCase)
                {
                    ["manual:different-selection"] = true,
                },
            };
            var stale = WriteAndRead("Loaded", markerSelection: differentSelection);
            Expect(stale.HasStaleLastLaunchResult && stale.Mods.Single().IsLastLaunchStale
                && stale.Mods.Single().LastLaunchState == LauncherModLastLaunchState.NotTestedYet,
                "A different selection must make the previous native result stale.");

            File.Delete(AppPaths.AppPrivateLastModLaunchPath);
            var missing = ReadCurrent();
            Expect(!missing.HasStaleLastLaunchResult
                && missing.Mods.Single().LastLaunchState == LauncherModLastLaunchState.NotTestedYet,
                "A missing completion result must be surfaced as Not tested yet.");
        });
    }
    private static void WithPreviewDataDirectory(string dataDir, Action action)
    {
        const string previewModeVariable = "STS2_LAUNCHER_PREVIEW";
        var previousPreviewMode = Environment.GetEnvironmentVariable(previewModeVariable);
        var previousDataDir = Environment.GetEnvironmentVariable(
            AppPaths.LauncherPreviewDataDirEnvironmentVariable
        );
        try
        {
            Environment.SetEnvironmentVariable(previewModeVariable, "1");
            Environment.SetEnvironmentVariable(
                AppPaths.LauncherPreviewDataDirEnvironmentVariable,
                Path.GetFullPath(dataDir)
            );
            action();
        }
        finally
        {
            Environment.SetEnvironmentVariable(previewModeVariable, previousPreviewMode);
            Environment.SetEnvironmentVariable(
                AppPaths.LauncherPreviewDataDirEnvironmentVariable,
                previousDataDir
            );
        }
    }

    private static void WriteFixtureFile(string path, string contents)
    {
        var parent = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(parent))
            Directory.CreateDirectory(parent);
        File.WriteAllText(path, contents);
    }

    private static void WriteValidFixturePck(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write(0x43504447u);
        writer.Write(3u);
        writer.Write(0u);
        writer.Write(0u);
        writer.Write(0u);
        writer.Write(0u);
        writer.Write(0L);
        writer.Write(96L);
        stream.Position = 96;
        writer.Write(1u);
    }

    private static Task<SaveSyncService.SyncResult> ReconcileAsync(
        SaveSyncService service
    )
        => service.SyncAsync(
            SaveSyncService.SyncRequest.Reconcile,
            overwriteConfirmed: false,
            localWritesAreStopped: true,
            cancellationToken: CancellationToken.None
        );

    private static SaveSyncService.SaveManifest Manifest(
        params (char Hash, string Path)[] files
    )
        => SaveSyncService.CreateManifest(
            files.Select(file => new SaveSyncService.ManifestEntry
            {
                Path = file.Path,
                Size = 1,
                ContentHash = new string(file.Hash, 40),
            })
        );

    private static void ExpectDecision(
        SaveSyncService.SyncState state,
        SaveSyncService.SaveManifest local,
        SaveSyncService.SaveManifest remote,
        SaveSyncService.SyncOutcome outcome,
        SaveSyncService.SyncPrompt prompt
    )
    {
        var actual = SaveSyncService.Decide(
            state,
            local,
            remote,
            SaveSyncService.SyncRequest.Reconcile,
            overwriteConfirmed: false
        );
        Expect(
            actual.Outcome == outcome && actual.Prompt == prompt,
            $"Expected {outcome}/{prompt}, got {actual.Outcome}/{actual.Prompt}."
        );
    }

    private static void ExpectWriteRejected(
        ISaveStore store,
        string requestedPath,
        string forbiddenPath
    )
    {
        var rejected = false;
        try
        {
            store.WriteFile(requestedPath, "escape");
        }
        catch (IOException)
        {
            rejected = true;
        }

        Expect(rejected, $"Unsafe save path was accepted: {requestedPath}");
        Expect(
            !File.Exists(forbiddenPath),
            $"Unsafe save path escaped the local root: {requestedPath}"
        );
    }

    private static SaveSyncService.SyncState ReadSyncState(string root)
    {
        var statePath = FindSyncStatePath(root);
        return JsonSerializer.Deserialize<SaveSyncService.SyncState>(
                File.ReadAllText(statePath)
            )
            ?? throw new InvalidDataException("sync-state.json was empty.");
    }

    private static string FindSyncStatePath(string root)
        => Directory.EnumerateFiles(
            root,
            SaveSyncService.StateFileName,
            SearchOption.AllDirectories
        ).Single();

    private static Dictionary<string, byte[]> SnapshotLocalFiles(string root)
        => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
            .Where(path => !Path.GetRelativePath(root, path).StartsWith(".sts2-launcher" + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            .Where(path =>
                Path.GetFileName(path) is var fileName
                    && !string.Equals(
                        fileName,
                        SaveSyncService.StateFileName,
                        StringComparison.Ordinal
                    )
                    && !string.Equals(
                        fileName,
                        SaveSyncService.StatusFileName,
                        StringComparison.Ordinal
                    )
            )
            .ToDictionary(
                path => Path.GetRelativePath(root, path).Replace('\\', '/'),
                File.ReadAllBytes,
                StringComparer.Ordinal
            );

    private static bool FileSetsEqual(
        IReadOnlyDictionary<string, byte[]> expected,
        IReadOnlyDictionary<string, byte[]> actual
    )
        => expected.Count == actual.Count
            && expected.All(pair =>
                actual.TryGetValue(pair.Key, out var bytes)
                && pair.Value.SequenceEqual(bytes)
            );

    private static void WriteSave(string root, string path, string content)
        => WriteSave(root, path, Bytes(content));

    private static void WriteSave(string root, string path, byte[] bytes)
    {
        var destination = SavePath(root, path);
        var parent = Path.GetDirectoryName(destination);
        if (!string.IsNullOrEmpty(parent))
            Directory.CreateDirectory(parent);
        File.WriteAllBytes(destination, bytes);
    }

    private static string SavePath(string root, string path)
        => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

    private static byte[] Bytes(string value) => Encoding.UTF8.GetBytes(value);

    private static string NewTempDirectory()
    {
        var path = Path.Combine(
            Path.GetTempPath(),
            $"sts2-save-probe-{Guid.NewGuid():N}"
        );
        Directory.CreateDirectory(path);
        return path;
    }

    private static TaskCompletionSource<bool> NewSignal()
        => new(TaskCreationOptions.RunContinuationsAsynchronously);

    private static async Task RunAsync(string name, Func<Task> scenario)
    {
        try
        {
            await scenario();
            _passed++;
            Console.WriteLine($"PASS: {name}");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"FAIL: {name}: {ex.Message}", ex);
        }
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    private sealed class FakeSaveRemote : ISaveRemote
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);
        private (string Path, Exception Error)? _interruptedDownload;
        private bool _failNextUpload;
        private bool _failNextEnumerationOffline;
        private bool _holdNextUpload;
        private int _downloadCount;
        private int _uploadCount;
        internal int FailUploadAt = -1, DeleteCount, LastBatchCount;
        internal bool WasDisposed;
        private TaskCompletionSource<bool> _uploadEntered = NewSignal();
        private TaskCompletionSource<bool> _releaseUpload = NewSignal();

        internal FakeSaveRemote(params (string Path, byte[] Bytes)[] files)
        {
            foreach (var file in files)
                SetFile(file.Path, file.Bytes);
        }

        internal Task UploadEntered
        {
            get
            {
                lock (_gate)
                    return _uploadEntered.Task;
            }
        }

        internal int DownloadCount
        {
            get
            {
                lock (_gate)
                    return _downloadCount;
            }
        }

        internal int UploadCount
        {
            get
            {
                lock (_gate)
                    return _uploadCount;
            }
        }

        internal void SetFile(string path, byte[] bytes)
        {
            lock (_gate)
                _files[Canonical(path)] = bytes.ToArray();
        }

        internal byte[] ReadFile(string path)
        {
            lock (_gate)
                return _files[Canonical(path)].ToArray();
        }

        internal void FailNextUpload()
        {
            lock (_gate)
                _failNextUpload = true;
        }

        internal void FailNextEnumerationOffline()
        {
            lock (_gate)
                _failNextEnumerationOffline = true;
        }

        internal void InterruptNextDownload(string path, Exception? error = null)
        {
            lock (_gate)
                _interruptedDownload = (Canonical(path), error ?? new IOException("Fake staged-download interruption"));
        }

        internal void HoldNextUpload()
        {
            lock (_gate)
            {
                _holdNextUpload = true;
                _uploadEntered = NewSignal();
                _releaseUpload = NewSignal();
            }
        }

        internal void ReleaseUpload()
        {
            lock (_gate)
                _releaseUpload.TrySetResult(true);
        }

        internal void ResetTransferCounts()
        {
            lock (_gate)
            {
                _downloadCount = 0;
                _uploadCount = 0;
            }
        }

        public Task<IReadOnlyList<SteamCloudTransport.RemoteFile>> EnumerateAsync(
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                if (_failNextEnumerationOffline)
                {
                    _failNextEnumerationOffline = false;
                    throw new System.Net.Sockets.SocketException(
                        (int)System.Net.Sockets.SocketError.NetworkDown
                    );
                }
                IReadOnlyList<SteamCloudTransport.RemoteFile> files = _files
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .Select(pair => new SteamCloudTransport.RemoteFile(
                        pair.Key,
                        pair.Value.LongLength,
                        DateTimeOffset.UnixEpoch,
                        Convert.ToHexString(ManagedSha1.Hash(pair.Value))
                    ))
                    .ToArray();
                return Task.FromResult(files);
            }
        }

        public async Task DownloadBatchAsync(
            IReadOnlyList<SteamCloudTransport.RemoteFile> files,
            Func<SteamCloudTransport.RemoteFile, byte[], CancellationToken, Task> receive,
            CancellationToken cancellationToken)
        {
            foreach (var file in files)
                await receive(file, Download(file, cancellationToken), cancellationToken);
        }

        private byte[] Download(
            SteamCloudTransport.RemoteFile file,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                _downloadCount++;
                var path = Canonical(file.Path);
                if (_interruptedDownload is { } failure && failure.Path == path)
                {
                    _interruptedDownload = null;
                    throw failure.Error;
                }
                return _files[path].ToArray();
            }
        }

        public async Task<int> UploadBatchAsync(IReadOnlyList<SteamCloudTransport.UploadFile> files, CancellationToken cancellationToken, Action<SteamCloudTransport.UploadFile>? verified = null)
        {
            LastBatchCount = files.Count;
            var changed = 0;
            foreach (var file in files)
            {
                if (await UploadFixtureFileAsync(file, cancellationToken)) changed++;
                verified?.Invoke(file);
            }
            return changed;
        }

        private async Task<bool> UploadFixtureFileAsync(
            SteamCloudTransport.UploadFile file,
            CancellationToken cancellationToken
        )
        {
            Task? heldUpload = null;
            lock (_gate)
            {
                _uploadCount++;
                if (_holdNextUpload)
                {
                    _holdNextUpload = false;
                    _uploadEntered.TrySetResult(true);
                    heldUpload = _releaseUpload.Task;
                }
            }

            if (heldUpload != null)
                await heldUpload.WaitAsync(cancellationToken);

            lock (_gate)
            {
                if (_failNextUpload || _uploadCount == FailUploadAt)
                {
                    _failNextUpload = false;
                    throw new IOException("Fake upload failure");
                }

                var path = Canonical(file.Path);
                var changed = !_files.TryGetValue(path, out var existing)
                    || !existing.SequenceEqual(file.Bytes);
                _files[path] = file.Bytes.ToArray();
                return changed;
            }
        }

        public Task DeleteAsync(string path, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            lock (_gate)
            {
                DeleteCount++;
                _files.Remove(Canonical(path));
            }
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            WasDisposed = true;
        }

        private static string Canonical(string path)
            => SteamCloudTransport.CanonicalizePath(path);
    }
}
