using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SteamKit2;
using SteamKit2.Discovery;
using STS2Mobile.Launcher;
using STS2Mobile.Steam;
using CdnClient = SteamKit2.CDN.Client;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void AndroidSteamCdnAllowsBufferedResponses()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.OK, "netfilter");
        Equal(TimeSpan.FromSeconds(60), CdnClient.RequestTimeout, "Android must allow time to buffer the entire CDN response.");
    }

    private static void AndroidSteamDirectoryRequestsTcpServers()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.OK, "netfilter");
        var candidate = directory.GetCandidate();
        Equal("cm.example.com", candidate?.GetHost(), "Prefer the filtered Steam directory.");
        Equal(ProtocolTypes.Tcp, candidate?.ProtocolTypes, "Android needs a TCP candidate.");
        Equal(1, directory.Requests, "A usable primary response needs only one directory request.");
    }

    private static void AndroidSteamDirectoryRecoversFromServerError()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.InternalServerError, "");
        var candidate = directory.GetCandidate();
        Equal("192.0.2.1", candidate?.GetHost(), "HTTP 500 must not prevent TCP discovery.");
        Equal(ProtocolTypes.Tcp, candidate?.ProtocolTypes, "The alternate server must use TCP.");
        directory.GetCandidate();
        Equal(2, directory.Requests, "SteamKit must keep the usable list across connection attempts.");
    }

    private static void AndroidSteamDirectoryRecoversFromWebSocketsOnly()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.OK, "websockets");
        Equal("192.0.2.1", directory.GetCandidate()?.GetHost(), "Ignore incompatible WebSocket endpoints.");
    }

    private static void AndroidSteamDirectoryRejectsFailedFallback()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.InternalServerError, "", 2);
        var error = Throws<InvalidOperationException>(() => directory.GetCandidate());
        True(error.Message.Contains("GetCMList failed"), "Reject unsuccessful Steam results even if they include addresses.");
    }

    private static void AndroidSteamDirectoryPreservesAccessErrors()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.Forbidden, "");
        var error = Throws<HttpRequestException>(() => directory.GetCandidate());
        Equal(HttpStatusCode.Forbidden, error.StatusCode, "Preserve the directory's HTTP status.");
        Equal(1, directory.Requests, "Do not retry access errors against another endpoint.");
    }

    private static void SteamAuthReportsDirectoryDisconnects()
    {
        using var directory = new SteamDirectoryFixture(HttpStatusCode.InternalServerError, "", 2);
        using var auth = new SteamAuth(_ => throw new InvalidOperationException("Unexpected Steam Guard prompt."), directory.Config);
        var error = Throws<IOException>(() => auth.LoginWithCredentialsAsync("", "", "").GetAwaiter().GetResult());
        Equal("steam-connection", SteamAuthFailureReport.From(error).Category, "Immediate disconnects are connection failures.");
        Equal(6, directory.Requests, "Each of three desktop retries must try both directory methods.");
    }

    private sealed class SteamDirectoryFixture : HttpMessageHandler
    {
        private readonly TimeSpan _previousRequestTimeout = CdnClient.RequestTimeout;
        private readonly HttpStatusCode _primaryStatus;
        private readonly string _type;
        private readonly int _result;

        internal SteamDirectoryFixture(HttpStatusCode primaryStatus, string type, int result = 1)
        {
            _primaryStatus = primaryStatus;
            _type = type;
            _result = result;
            Config = SteamConnectionConfigurationFactory.CreateAndroid(_ => new HttpClient(this, false));
        }

        internal int Requests { get; private set; }
        internal SteamConfiguration Config { get; }

        protected override void Dispose(bool disposing)
        {
            CdnClient.RequestTimeout = _previousRequestTimeout;
            base.Dispose(disposing);
        }

        internal ServerRecord? GetCandidate() => Config.ServerList
            .GetNextServerCandidateAsync(Config.ProtocolTypes).GetAwaiter().GetResult();

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests++;
            var uri = request.RequestUri!;
            Equal(HttpMethod.Get, request.Method, "Directory lookup must use GET.");
            Equal("https://api.steampowered.com", uri.GetLeftPart(UriPartial.Authority), "Steam directory host.");
            if (Requests % 2 == 1)
            {
                Equal("/ISteamDirectory/GetCMListForConnect/v1/", uri.AbsolutePath, "Primary directory method.");
                True(uri.Query.Contains("cmtype=netfilter"), "Ask Steam for TCP-capable servers.");
                return Task.FromResult(new HttpResponseMessage(_primaryStatus)
                {
                    Content = new StringContent($$"""
                        "response" {
                            "serverlist" { "0" { "type" "{{_type}}" "endpoint" "cm.example.com:27017" } }
                            "success" "1"
                        }
                        """)
                });
            }
            Equal("/ISteamDirectory/GetCMList/v1/", uri.AbsolutePath, "Alternate directory method.");
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent($$"""
                    "response" {
                        "serverlist" { "0" "invalid" "1" "192.0.2.1:27017" }
                        "serverlist_websockets" { "0" "ws.example.com:443" }
                        "result" "{{_result}}"
                    }
                    """)
            });
        }
    }
}
