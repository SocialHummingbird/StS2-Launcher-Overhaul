#if ANDROID_NATIVE_WSS
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SteamKit2;
using SteamKit2.Discovery;

namespace STS2Mobile.Steam;

// SmartCMServerList ranks bad endpoints before applying directory order. Keep
// TCP separate so it cannot beat a fresh WSS attempt on a later reconnect.
internal sealed class AndroidWssDirectory(HttpClientFactory createClient) : IServerListProvider
{
    private ServerRecord[] tcp = Array.Empty<ServerRecord>();
    private int nextTcp = -1;
    public DateTime LastServerListRefresh => DateTime.UtcNow;
    public Task UpdateServerListAsync(IEnumerable<ServerRecord> endpoints) => Task.CompletedTask;

    private HttpClient DirectoryClient(HttpClientPurpose purpose)
    {
        var client = createClient(purpose);
        client.Timeout = TimeSpan.FromSeconds(5);
        return client;
    }

    public async Task<IEnumerable<ServerRecord>> FetchServerListAsync()
    {
        var webSockets = new List<ServerRecord>();
        var sockets = new List<ServerRecord>();
        using var client = DirectoryClient(HttpClientPurpose.WebAPI);
        client.BaseAddress = WebAPI.DefaultBaseAddress;
        try
        {
            var result = await AndroidSteamDirectory.QueryAsync(client,
                "GetCMListForConnect/v1/?format=vdf&cellid=0").ConfigureAwait(false);
            if (result["success"].AsBoolean())
            {
                foreach (var item in result["serverlist"].Children)
                {
                    if (item["endpoint"].Value is not { Length: > 0 } address) continue;
                    try
                    {
                        switch (item["type"].Value)
                        {
                            case "websockets":
                                var record = ServerRecord.CreateWebSocketServer(address);
                                if (record.EndPoint is DnsEndPoint dns && dns.Port > 0 &&
                                    Uri.CheckHostName(dns.Host) == UriHostNameType.Dns)
                                    webSockets.Add(record);
                                break;
                            case "netfilter":
                                sockets.Add(ServerRecord.CreateDnsSocketServer(address));
                                break;
                        }
                    }
                    catch (ArgumentException) { /* Skip malformed records individually. */ }
                }
            }
        }
        catch (Exception e) when (e is TaskCanceledException or InvalidDataException ||
            e is HttpRequestException http && (http.StatusCode == null || (int)http.StatusCode >= 500))
        {
            PatchHelper.Log("[Transport] Combined Steam directory unavailable.");
        }
        tcp = sockets.ToArray();
        if (webSockets.Count > 0) return webSockets;
        PatchHelper.Log("[Transport] No WSS endpoints. Using SteamKit encrypted TCP.");
        if (sockets.Count > 0) return sockets;
        return await new AndroidSteamDirectory(DirectoryClient).FetchServerListAsync().ConfigureAwait(false);
    }

    internal async Task<EndPoint> TcpServerAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var candidates = tcp;
        if (candidates.Length == 0)
        {
            var fallback = new AndroidSteamDirectory(DirectoryClient);
            var records = await fallback.FetchServerListAsync().WaitAsync(TimeSpan.FromSeconds(7), token)
                .ConfigureAwait(false);
            candidates = tcp = records.ToArray();
        }
        token.ThrowIfCancellationRequested();
        return candidates[(uint)Interlocked.Increment(ref nextTcp) % candidates.Length].EndPoint;
    }
}
#endif
