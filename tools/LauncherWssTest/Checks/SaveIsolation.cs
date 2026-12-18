using STS2Mobile.Steam;
using static STS2Mobile.Steam.SaveSyncService;

sealed class SaveIsolation : ISaveRemote
{
    private const string Name = "profile1/saves/progress.save";
    private readonly byte[] original = [1, 2, 3];
    private int writes;

    internal static async Task Check(Action<bool, string> assert)
    {
        SteamConnection.CheckCloudMethod("EnumerateUserFiles");
        SteamConnection.CheckCloudMethod("ClientFileDownload");
        foreach (var method in new[] { "ClientBeginFileUpload", "ClientCommitFileUpload", "ClientDeleteFile", "Unknown" })
        {
            bool refused = false;
            try { SteamConnection.CheckCloudMethod(method); }
            catch (InvalidOperationException) { refused = true; }
            assert(refused, "Cloud network boundary blocks " + method);
        }
        var root = Directory.CreateTempSubdirectory("wss-save-test-");
        try
        {
            var remote = new SaveIsolation();
            var local = new AndroidLocalSaveStore(root.FullName);
            var service = new SaveSyncService(local, remote);
            var pull = await service.SyncAsync(SyncRequest.Pull, true, true, default);
            var path = Path.Combine(root.FullName, Name);
            assert(pull.Success && File.ReadAllBytes(path).SequenceEqual(remote.original),
                "Steam Cloud pull into the isolated store still works");
            string external = Directory.CreateDirectory(Path.Combine(root.FullName, "trial-external")).FullName;
            int notifications = 0;
            var standard = TrialGameplayStore.Create(root.FullName, external, _ => notifications++);
            assert(standard.RootPath == local.RootPath, "Ordinary trial gameplay uses the trial's own store");
            File.WriteAllText(Path.Combine(external, TrialGameplayStore.Marker), "");
            var sandbox = TrialGameplayStore.Create(root.FullName, external, _ => notifications++);
            assert(sandbox.RootPath != standard.RootPath, "Opt-in gameplay is isolated from downloaded progress");
            MegaCrit.Sts2.Core.Saves.ISaveStore game = sandbox;
            game.WriteFile(Name, new byte[] { 6, 5, 4 });
            game.WriteFile("modded/" + Name, new byte[] { 4, 5, 6 });
            var unchanged = await service.SyncAsync(SyncRequest.Reconcile, false, true, default);
            assert(unchanged.Success && unchanged.Outcome == SyncOutcome.NoChange && notifications == 0 &&
                   remote.writes == 0 && File.ReadAllBytes(path).SequenceEqual(remote.original),
                "Trial runs never modify the synced store, generate Cloud mutations or enter its manifest");
            File.Delete(Path.Combine(external, TrialGameplayStore.Marker));
            assert(TrialGameplayStore.Create(root.FullName, external, null!).RootPath == local.RootPath,
                "Removing the playtest marker restores the trial's original store");
            assert(!service.AutomaticPushAllowed, "Successful pulls cannot enable automatic uploads");
            File.WriteAllBytes(path, [9, 8, 7]);
            foreach (var request in new[] { SyncRequest.Reconcile, SyncRequest.Push })
            {
                var result = await service.SyncAsync(request, true, true, default);
                assert(!result.Success && remote.writes == 0 && File.ReadAllBytes(path)[0] == 9,
                    request + " leaves the local fixture and remote saves untouched");
            }
            File.Delete(path);
            await service.SyncAsync(SyncRequest.Push, true, true, default);
            assert(remote.writes == 0, "Deleting a test save cannot delete a remote save");
        }
        finally { root.Delete(true); }
    }

    public Task<IReadOnlyList<SteamCloudTransport.RemoteFile>> EnumerateAsync(CancellationToken token)
        => Task.FromResult<IReadOnlyList<SteamCloudTransport.RemoteFile>>(
            [new(Name, original.Length, DateTimeOffset.UnixEpoch, Convert.ToHexString(ManagedSha1.Hash(original)))]);
    public async Task DownloadBatchAsync(IReadOnlyList<SteamCloudTransport.RemoteFile> files,
        Func<SteamCloudTransport.RemoteFile, byte[], CancellationToken, Task> receive, CancellationToken token)
    {
        foreach (var file in files) await receive(file, original.ToArray(), token);
    }
    public Task<int> UploadBatchAsync(IReadOnlyList<SteamCloudTransport.UploadFile> files, CancellationToken token,
        Action<SteamCloudTransport.UploadFile>? verified = null)
    {
        writes++;
        throw new InvalidOperationException("Unexpected upload");
    }
    public Task DeleteAsync(string path, CancellationToken token)
    {
        writes++;
        throw new InvalidOperationException("Unexpected delete");
    }
    public void Dispose() { }
}
