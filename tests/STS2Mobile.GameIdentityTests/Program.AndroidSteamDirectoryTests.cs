using System.Net.Http;
using STS2Mobile.Steam;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private const string SteamDirectoryUrl =
        "https://api.steampowered.com/ISteamDirectory/GetCMListForConnect/v1/?cellid=0&format=vdf";

    private static void AndroidSteamDirectoryRequestsTcpServers()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, SteamDirectoryUrl);

        Equal(
            SteamDirectoryUrl + "&cmtype=netfilter",
            AndroidJavaHttpMessageHandler.GetBridgeRequestUri(request)?.AbsoluteUri,
            "The bridge should request TCP-capable servers and preserve SteamKit's existing query"
        );
    }

    private static void AndroidSteamDirectoryFilterPreservesOtherRequests()
    {
        var cases = new[]
        {
            (HttpMethod.Post, SteamDirectoryUrl),
            (HttpMethod.Get, "https://api.steampowered.com/ISteamDirectory/GetCMList/v1/?cellid=0"),
            (HttpMethod.Get, "https://example.com/ISteamDirectory/GetCMListForConnect/v1/?cellid=0"),
            (HttpMethod.Put, "https://example.com/cloud/save?signature=test%2Bvalue"),
        };

        foreach (var (method, url) in cases)
        {
            using var request = new HttpRequestMessage(method, url);
            Equal(
                url,
                AndroidJavaHttpMessageHandler.GetBridgeRequestUri(request)?.AbsoluteUri,
                "The bridge should preserve other request URLs"
            );
        }
    }
}
