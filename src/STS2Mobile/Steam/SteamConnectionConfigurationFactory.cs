using System;
using System.Text.RegularExpressions;
using System.Threading;
using SteamKit2;

namespace STS2Mobile.Steam;

internal static partial class SteamConnectionConfigurationFactory
{
#if ANDROID_NATIVE_WSS
    private const ProtocolTypes AndroidProtocolTypes = ProtocolTypes.WebSocket | ProtocolTypes.Tcp;
    private const string AndroidTransport = "native WSS, encrypted TCP fallback";
#else
    private const ProtocolTypes AndroidProtocolTypes = ProtocolTypes.Tcp;
    private const string AndroidTransport = "TCP";
#endif
    internal const bool SteamKitDebugLogsSanitized = true;
    internal static bool SteamKitDebugLogsOptInEnabled
        => OperatingSystem.IsAndroid()
            && string.Equals(
                Environment.GetEnvironmentVariable("STS2_STEAMKIT_DEBUG_LOGS"),
                "1",
                StringComparison.Ordinal
            );
    private static readonly Regex SensitiveJsonValueRegex = new Regex(
        "\"(?<key>password|passwd|refresh[_-]?token|access[_-]?token|login[_-]?key|steamLoginSecure|sessionid|shared[_-]?secret|identity[_-]?secret|guard[_-]?code|twofactorcode|authorization)\"\\s*:\\s*\"[^\"]*\"",
        RegexOptions.IgnoreCase
    );
    private static readonly Regex SensitiveKeyValueRegex = new Regex(
        "\\b(?<key>password|passwd|refresh[_-]?token|access[_-]?token|login[_-]?key|steamLoginSecure|sessionid|shared[_-]?secret|identity[_-]?secret|guard[_-]?code|twofactorcode|authorization)\\b\\s*[:=]\\s*['\"]?[^'\"\\s,;&]+",
        RegexOptions.IgnoreCase
    );
    private static readonly Regex BearerTokenRegex = new Regex(
        "\\bBearer\\s+[A-Za-z0-9._~+/=-]+",
        RegexOptions.IgnoreCase
    );
    private static int _androidProtocolLogged;
    private static int _androidSteamKitDebugLogged;

    internal static SteamConfiguration Create()
    {
        AndroidJavaHttpMessageHandler.Prime();
        ConfigureAndroidSteamKitDebugLogOnce();
        LogAndroidProtocolConfigurationOnce();

        var config = OperatingSystem.IsAndroid()
            ? CreateAndroid(AndroidJavaHttpMessageHandler.CreateClient)
            : SteamConfiguration.Create(builder => builder.WithProtocolTypes(ProtocolTypes.WebSocket));

        SeedAndroidMachineIdCache(config);
        return config;
    }

    internal static SteamConfiguration CreateAndroid(HttpClientFactory createClient)
    {
        // The Java bridge buffers the entire body before SteamKit receives the headers.
        SteamKit2.CDN.Client.RequestTimeout = SteamKit2.CDN.Client.ResponseBodyTimeout;
#if ANDROID_NATIVE_WSS
        var directory = new AndroidWssDirectory(createClient);
        HttpClientFactory transport = purpose => purpose == HttpClientPurpose.CMWebSocket
            ? new GodotSocketClient(directory)
            : createClient(purpose);
#else
        var directory = new AndroidSteamDirectory(createClient);
        var transport = createClient;
#endif
        return SteamConfiguration.Create(builder => builder
            .WithProtocolTypes(AndroidProtocolTypes)
            .WithHttpClientFactory(transport)
#if ANDROID_NATIVE_WSS
            .WithConnectionTimeout(TimeSpan.FromSeconds(8))
#endif
            .WithDirectoryFetch(false)
            .WithServerListProvider(directory)
            .WithMachineInfoProvider(AndroidMachineInfo));
    }

    private static void LogAndroidProtocolConfigurationOnce()
    {
        if (!OperatingSystem.IsAndroid())
            return;

        if (Interlocked.Exchange(ref _androidProtocolLogged, 1) == 0)
            PatchHelper.Log("[Auth] Android Steam CM protocol configured: " + AndroidTransport);
    }

    private static void ConfigureAndroidSteamKitDebugLogOnce()
    {
        if (!OperatingSystem.IsAndroid())
            return;

        if (Interlocked.Exchange(ref _androidSteamKitDebugLogged, 1) != 0)
            return;

        if (!SteamKitDebugLogsOptInEnabled)
        {
            DebugLog.Enabled = false;
            PatchHelper.Log("[Auth] Android SteamKit debug logging disabled by default; set sts2_steamkit_debug_logs=1 to enable sanitized diagnostics");
            return;
        }

        DebugLog.Enabled = true;
        PatchHelper.Log("[Auth] Android SteamKit debug logging enabled with credential/token sanitization");
        DebugLog.AddListener((category, message) =>
        {
            if (
                string.IsNullOrWhiteSpace(category)
                || string.IsNullOrWhiteSpace(message)
            )
                return;

            PatchHelper.Log(
                $"[Auth][SteamKit:{SanitizeSteamKitDebugMessage(category)}] {SanitizeSteamKitDebugMessage(message)}"
            );
        });
    }

    private static string SanitizeSteamKitDebugMessage(string value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        var sanitized = SensitiveJsonValueRegex.Replace(
            value,
            match => $"\"{match.Groups["key"].Value}\":\"<redacted>\""
        );
        sanitized = SensitiveKeyValueRegex.Replace(
            sanitized,
            match => $"{match.Groups["key"].Value}=<redacted>"
        );
        return BearerTokenRegex.Replace(sanitized, "Bearer <redacted>");
    }
}
