using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using SteamKit2;
using SteamKit2.Discovery;

namespace STS2Mobile.Steam;

internal sealed class AndroidSteamDirectory(HttpClientFactory createClient) : IServerListProvider
{
    // SteamKit reads this before fetching. Each fetch is live and SteamKit caches the result.
    public DateTime LastServerListRefresh => DateTime.UtcNow;

    public Task UpdateServerListAsync(IEnumerable<ServerRecord> endpoints) => Task.CompletedTask;

    public async Task<IEnumerable<ServerRecord>> FetchServerListAsync()
    {
        using var client = createClient(HttpClientPurpose.WebAPI);
        client.BaseAddress = WebAPI.DefaultBaseAddress;
        var servers = new List<ServerRecord>();
        try
        {
            var result = await QueryAsync(client, "GetCMListForConnect/v1/?format=vdf&cellid=0&cmtype=netfilter")
                .ConfigureAwait(false);
            if (result["success"].AsBoolean())
            {
                foreach (var entry in result["serverlist"].Children)
                {
                    if (entry["type"].Value == "netfilter" && entry["endpoint"].Value is { Length: > 0 } endpoint)
                        servers.Add(ServerRecord.CreateDnsSocketServer(endpoint));
                }
            }
            if (servers.Count > 0)
                return servers;

            PatchHelper.Log("[Auth] Steam returned no TCP candidates. Trying GetCMList.");
        }
        catch (HttpRequestException ex) when ((int?)ex.StatusCode >= 500)
        {
            PatchHelper.Log($"[Auth] Steam directory HTTP {(int)ex.StatusCode}. Trying GetCMList.");
        }

        // GetCMList exposes socket addresses separately from WebSocket servers.
        var fallback = await QueryAsync(client, "GetCMList/v1/?format=vdf&cellid=0").ConfigureAwait(false);
        if (fallback["result"].AsInteger() != (int)EResult.OK)
            throw new InvalidOperationException("Steam GetCMList failed.");

        foreach (var entry in fallback["serverlist"].Children)
        {
            if (entry.Value != null && ServerRecord.TryCreateSocketServer(entry.Value, out var server))
                servers.Add(server);
        }
        if (servers.Count == 0)
            throw new InvalidOperationException("Steam GetCMList returned no TCP servers.");

        return servers;
    }

    internal static async Task<KeyValue> QueryAsync(HttpClient client, string path)
    {
        using var response = await client.GetAsync("ISteamDirectory/" + path, HttpCompletionOption.ResponseHeadersRead)
            .ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
        var result = new KeyValue();
        if (!result.ReadAsText(stream))
            throw new InvalidDataException("Invalid Steam directory response.");
        return result;
    }
}
