using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using SteamKit2.Authentication;
using SteamKit2;
using SteamKit2.Internal;

namespace STS2Mobile.Steam;
internal sealed partial class SteamAuth
{
    private const int CredentialAuthRetryCount = 3;

    internal async Task<LoginCredentials> LoginWithCredentialsAsync(string username, string password, string guardData)
    {
        await EnsureConnectedForLoginAsync();
        _credentialAuthStarted = true;
        try
        {
            Log($"Authenticating as '{username}'...");
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await AuthenticateCredentialsOnceAsync(username, password, guardData);
                }
                catch (Exception ex) when (
                    attempt < CredentialAuthRetryCount && !_disposed && ex is not AuthenticationException
                    && (NeedsAuthReconnect || IsTransientAndroidAuthFailure(ex)))
                {
                    Log($"Steam authentication interrupted ({ex.Message}). Retrying.");
                    await PrepareForAuthRetryAsync(ex);
                }
            }
        }
        finally
        {
            _credentialAuthStarted = false;
        }
    }

    private async Task<LoginCredentials> AuthenticateCredentialsOnceAsync(string username, string password, string guardData)
    {
        var authSession = await BeginCredentialAuthSessionAsync(username, password, guardData);
        var pollResponse = await PollForAuthResultAndMaintainConnectionAsync(authSession);
        Log($"Authentication successful for '{pollResponse.AccountName}'");
        return new LoginCredentials(pollResponse.AccountName, pollResponse.RefreshToken, pollResponse.NewGuardData ?? guardData);
    }

    private Task<AuthPollResult> PollForAuthResultAndMaintainConnectionAsync(CredentialsAuthSession authSession) => new AuthConnectionWatch<AuthPollResult>(authSession.PollingWaitForResultAsync(), () => ShouldReconnectWhilePolling, AuthPollingReconnectRetryMessage).WaitAsync(this);
    private bool ShouldReconnectWhilePolling => NeedsAuthReconnect && !_waitingForAuthCode;

    private async Task PrepareForAuthRetryAsync(Exception ex)
    {
        if (!OperatingSystem.IsAndroid())
        {
            await ReconnectForAuthAsync();
        }
        else if (IsSteamConnectionInvalidOperation(ex))
        {
            await ForceReconnectForLoginRetryAsync("Reconnecting before retrying Android sign-in");
        }
        else
        {
            await EnsureConnectedForLoginAsync();
        }
    }

    private static bool IsTransientAndroidAuthFailure(Exception ex)
    {
        if (!OperatingSystem.IsAndroid())
            return false;
        return (ex is TimeoutException or TaskCanceledException or HttpRequestException or IOException) || IsSteamConnectionInvalidOperation(ex);
    }

    private static bool IsSteamConnectionInvalidOperation(Exception ex) => ex is InvalidOperationException && ex.Message.IndexOf("connect", StringComparison.OrdinalIgnoreCase) >= 0;

    private async Task EnsureConnectedForLoginAsync()
    {
        if (_connectedGate.IsSet || await ConnectWithRetriesAsync())
            return;
        if (!_connectStarted)
            throw new IOException("Could not connect to Steam before authentication began.");
        throw new TimeoutException("Could not establish a Steam auth connection. Check Steam status and try again.");
    }

    private const string AndroidDeviceFriendlyName = "StS2 Launcher Android";
    private const string SteamClientWebsiteId = "Client";
    private Task<CredentialsAuthSession> BeginCredentialAuthSessionAsync(string username, string password, string guardData) => _client.Authentication.BeginAuthSessionViaCredentialsAsync(CreateAuthSessionDetails(username, password, guardData));
    private AuthSessionDetails CreateAuthSessionDetails(string username, string password, string guardData)
    {
        var details = new AuthSessionDetails
        {
            Username = username,
            Password = password,
            IsPersistentSession = true,
            GuardData = guardData,
            Authenticator = this,
        };
        if (OperatingSystem.IsAndroid())
        {
            details.DeviceFriendlyName = AndroidDeviceFriendlyName;
            details.PlatformType = EAuthTokenPlatformType.k_EAuthTokenPlatformType_SteamClient;
            details.ClientOSType = EOSType.AndroidUnknown;
            details.WebsiteID = SteamClientWebsiteId;
        }

        return details;
    }
}
