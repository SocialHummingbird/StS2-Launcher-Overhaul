using System;
using SteamKit2;

namespace STS2Mobile.Steam;

internal sealed partial class SteamConnection
{
#if ANDROID_NATIVE_WSS
    // SteamKit otherwise derives the same login ID from IPAddress.None for
    // every native WebSocket. Assign once per logical client, across retries.
    private static int nextLoginId = Random.Shared.Next(1, int.MaxValue);
    private readonly uint _loginId = unchecked((uint)System.Threading.Interlocked.Increment(ref nextLoginId));
#endif
    private void RegisterCallbacks()
    {
        _callbackManager.Subscribe<SteamClient.ConnectedCallback>(_ =>
        {
            if (_disposing || _disposed)
                return;

            _steamUser.LogOn(CreateLogOnDetails());
        });

        _callbackManager.Subscribe<SteamClient.DisconnectedCallback>(cb =>
        {
            if (_disposing || _disposed)
                return;

#if ANDROID_NATIVE_WSS
            // A queued callback can arrive after the next attempt has begun.
            if (cb.UserInitiated)
                return;
#endif
            if (IsConnected)
            {
                PatchHelper.Log("[Connection] Dropped unexpectedly");
                EnterBackoff();
            }
        });

        _callbackManager.Subscribe<SteamUser.LoggedOnCallback>(cb =>
        {
            if (_disposing || _disposed)
                return;

            if (cb.Result == EResult.OK)
            {
                _connectedGate.Set();
                return;
            }

            _connectError = new SteamLogonFailedException(cb.Result);
            _connectedGate.Set();
        });
    }

    private SteamUser.LogOnDetails CreateLogOnDetails()
    {
        var details = new SteamUser.LogOnDetails
        {
#if ANDROID_NATIVE_WSS
            LoginID = _loginId,
#endif
            Username = _accountName,
            AccessToken = _refreshToken,
            ShouldRememberPassword = true,
        };

        if (OperatingSystem.IsAndroid())
        {
            details.ClientOSType = EOSType.AndroidUnknown;
            details.MachineName = "StS2 Launcher Android";
        }

        return details;
    }
}
