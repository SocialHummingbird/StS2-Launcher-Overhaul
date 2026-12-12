#nullable enable

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using SteamKit2;
using SteamKit2.CDN;

namespace STS2Mobile.Steam;

internal sealed partial class SteamConnection
{
    internal Client CreateCdnClient()
        => new(_client);

    internal Task<IReadOnlyCollection<Server>> LoadCdnServersAsync(CancellationToken ct)
        => ContentServerDirectoryService.LoadAsync(_client.Configuration, ct);

    internal async Task<byte[]> GetDepotDecryptionKeyAsync(uint depotId)
    {
        var result = await RunConnectedAsync(
            async () => await _steamApps.GetDepotDecryptionKey(depotId, SteamGameApp.AppId)
        ).ConfigureAwait(false);
        if (result.Result != EResult.OK)
            throw new InvalidOperationException(
                $"Failed to get depot key for {depotId}: {result.Result}"
            );

        return result.DepotKey;
    }

    internal async Task<ulong> GetManifestRequestCodeAsync(
        uint depotId,
        ulong manifestId,
        string branch
    )
    {
        return await RunConnectedAsync(
            async () => await _steamContent.GetManifestRequestCode(
                depotId,
                SteamGameApp.AppId,
                manifestId,
                branch
            )
        ).ConfigureAwait(false);
    }

    internal async Task<string?> GetCdnAuthTokenAsync(uint depotId, string host)
    {
        var result = await RunConnectedAsync(
            async () => await _steamContent.GetCDNAuthToken(
                SteamGameApp.AppId,
                depotId,
                host
            )
        ).ConfigureAwait(false);
        return result.Result == EResult.OK ? result.Token : null;
    }

    internal async Task<SteamApps.PICSProductInfoCallback.PICSProductInfo?> GetAppInfoAsync(
        uint appId,
        ulong accessToken
    )
    {
        var infoResult = await RunConnectedAsync(
            async () => await _steamApps.PICSGetProductInfo(
                new[] { new SteamApps.PICSRequest(appId, accessToken) },
                Enumerable.Empty<SteamApps.PICSRequest>()
            )
        ).ConfigureAwait(false);

        if (infoResult.Results == null)
            return null;

        foreach (var cb in infoResult.Results)
            if (cb.Apps.TryGetValue(appId, out var info))
                return info;

        return null;
    }

    private async Task<TResult> RunConnectedAsync<TResult>(Func<Task<TResult>> operation)
    {
        EnsureConnected();

        await _sendLock.WaitAsync().ConfigureAwait(false);
        try
        {
            ThrowIfDisposing();
            return await operation().ConfigureAwait(false);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    private void ThrowIfDisposing()
    {
        if (_disposing || _disposed)
            throw new ObjectDisposedException(nameof(SteamConnection));
    }
}
