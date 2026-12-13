using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SteamKit2.Internal;
using STS2Mobile.Steam;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void CloudSnapshotAtFileLimit()
    {
        var (result, _) = ReconcileCloudHistory(10_000);
        Equal(SaveSyncService.SyncPrompt.ChooseSource, result.Prompt,
            "A full run history must still let the player resolve different local and Steam saves.");
    }

    private static void CloudSnapshotOverFileLimit()
    {
        var (result, log) = ReconcileCloudHistory(10_001);
        Equal(SaveSyncService.SyncPrompt.None, result.Prompt, "Never offer a partial snapshot for reconciliation.");
        Contains(log, "stage=remote-snapshot", "Identify which side exceeded the limit.");
        Contains(log, "SaveFileLimitExceeded", "Distinguish too many saves from download failures.");
        Contains(log, "limit=10000", "Include the enforced limit in the failure line.");
    }

    private static void CloudSnapshotMetadataFailures()
    {
        foreach (var (appId, size, reason) in new[]
        {
            (0u, 0u, "DownloadAppMismatch"),
            (SteamGameApp.AppId, 1u, "DownloadHostMissing")
        })
        {
            var (_, log) = ReconcileCloudHistory(1, new CCloud_ClientFileDownload_Response
            {
                appid = appId, file_size = size, raw_file_size = size, url_path = "/private-url"
            });
            Contains(log, "stage=remote-snapshot", "Missing hashes require download metadata before reconciliation.");
            Contains(log, reason, "Report why the download metadata was rejected.");
            True(!log.Contains("private-"), "A failure must not expose the save path or download URL.");
        }
    }

    private static (SaveSyncService.SyncResult Result, string Log) ReconcileCloudHistory(
        int count, CCloud_ClientFileDownload_Response? metadata = null)
    {
        var root = Directory.CreateTempSubdirectory();
        var messages = new List<string>();
        PatchHelper.LogEmitted += messages.Add;
        try
        {
            var save = Path.Combine(root.FullName, "settings.save");
            File.WriteAllText(save, "local");
            using var transport = new SteamCloudTransport(new HistoryClient(count, metadata),
                new HttpClient(), TimeSpan.FromSeconds(10));
            var service = new SaveSyncService(new AndroidLocalSaveStore(root.FullName), transport);
            var result = service.SyncAsync(SaveSyncService.SyncRequest.Reconcile, false, true, default)
                .GetAwaiter().GetResult();
            True(!result.Success && !service.AutomaticPushAllowed && result.FilesTransferred == 0,
                "A conflict or incomplete snapshot must keep automatic uploads paused.");
            Equal("local", File.ReadAllText(save), "Preserve local saves until the conflict is resolved.");
            return (result, string.Join('\n', messages.Where(line => line.StartsWith("[Cloud]", StringComparison.Ordinal))));
        }
        finally
        {
            PatchHelper.LogEmitted -= messages.Add;
            root.Delete(recursive: true);
        }
    }

    private sealed class HistoryClient(int count, CCloud_ClientFileDownload_Response? metadata) : ICloudMessageClient
    {
        public void BeginOperation() { }
        public void EndOperation() { }
        public void Dispose() { }

        public Task<TResult> SendCloudAsync<TRequest, TResult>(string method, TRequest request, CancellationToken token)
            where TRequest : ProtoBuf.IExtensible, new() where TResult : ProtoBuf.IExtensible, new()
        {
            token.ThrowIfCancellationRequested();
            if (request is CCloud_ClientFileDownload_Request && metadata != null)
                return Task.FromResult((TResult)(object)metadata);
            if (request is not CCloud_EnumerateUserFiles_Request page)
                throw new NotSupportedException(method);

            var response = new CCloud_EnumerateUserFiles_Response();
            var hash = metadata == null ? new string('A', 40) : "";
            for (var i = page.start_index; i < count && i < page.start_index + page.count; i++)
                response.files.Add(new()
                {
                    filename = $"private-profile/history/{i}.run",
                    file_size = metadata?.file_size ?? 1,
                    file_sha = hash
                });
            return Task.FromResult((TResult)(object)response);
        }
    }
}
