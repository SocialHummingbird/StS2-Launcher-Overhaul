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
    private static void CloudDownloadsOverlap(bool cancel)
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var client = new HistoryClient(8, new CCloud_ClientFileDownload_Response
            {
                appid = SteamGameApp.AppId, raw_file_size = 1, file_size = 1, url_host = "fixture.invalid", url_path = "/save"
            });
            using var http = new DownloadGate();
            using var transport = new SteamCloudTransport(client, new HttpClient(http), TimeSpan.FromSeconds(10));
            var service = new SaveSyncService(new AndroidLocalSaveStore(root.FullName), transport);
            using var cancellation = new CancellationTokenSource();
            var pull = service.SyncAsync(SaveSyncService.SyncRequest.Reconcile, false, true, cancellation.Token);
            var overlapped = http.ThreeStarted.Task.Wait(TimeSpan.FromSeconds(3));
            if (cancel) cancellation.Cancel();
            else http.Release.TrySetResult();
            var result = pull.GetAwaiter().GetResult();
            True(overlapped && http.Peak == 3, "Three Cloud bodies should overlap without launching the entire history.");
            if (cancel)
            {
                True(result.Canceled && http.Requests == 3 && http.Active == 0 && !service.AutomaticPushAllowed,
                    "Cancellation should drain active downloads and stop scheduling new ones.");
                True(!Directory.EnumerateFiles(root.FullName, "*.run", SearchOption.AllDirectories).Any(),
                    "Never apply a partial batch.");
                return;
            }
            True(result.Success && http.Requests == 8, "Missing hashes must not download the same body twice.");
            Equal(8, Directory.GetFiles(root.FullName, "*.run", SearchOption.AllDirectories).Length,
                "Apply all received runs and remove staging.");
        }
        finally { root.Delete(true); }
    }

    private sealed class DownloadGate : HttpMessageHandler
    {
        internal readonly TaskCompletionSource ThreeStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal readonly TaskCompletionSource Release = new(TaskCreationOptions.RunContinuationsAsynchronously);
        internal int Active, Peak, Requests;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            lock (this)
            {
                Requests++;
                Peak = Math.Max(Peak, ++Active);
                if (Active == 3) ThreeStarted.TrySetResult();
            }
            try
            {
                await Release.Task.WaitAsync(token);
                return new HttpResponseMessage { Content = new ByteArrayContent([7]) };
            }
            finally { lock (this) Active--; }
        }
    }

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
