using System.Net;
using SteamKit2;
using STS2Mobile.Steam;

static void Assert(bool result, string description)
{
    if (!result) throw new InvalidOperationException(description);
    Console.WriteLine("PASS " + description);
}

const string primary = """
    "response" { "success" "1" "serverlist" {
        "0" { "type" "netfilter" "endpoint" "tcp.example.com:27017" }
        "1" { "type" "websockets" "endpoint" "ws.example.com:443" }
    } }
    """;
using var handler = new DirectoryReply(primary);
var config = SteamConnectionConfigurationFactory.CreateAndroid(_ => new HttpClient(handler, false));
var first = await config.ServerList.GetNextServerCandidateAsync(config.ProtocolTypes);
Assert(first?.ProtocolTypes == ProtocolTypes.WebSocket && first.GetHost() == "ws.example.com",
    "Native WebSockets win even when TCP appears first");
Assert(config.ProtocolTypes == (ProtocolTypes.Tcp | ProtocolTypes.WebSocket), "UDP excluded");

using (var bridge = config.HttpClientFactory(HttpClientPurpose.CMWebSocket))
{
    Assert(bridge is GodotSocketClient, "CM connections use the Godot bridge");
    var server = await ((NativeSocketClient)bridge).TcpServerAsync(default);
    Assert(server is DnsEndPoint { Host: "tcp.example.com", Port: 27017 } && handler.Count == 1,
        "Cached TCP fallback uses its own Steam endpoint");
}

const string tcpOnly = """
    "response" { "success" "1" "serverlist" {
        "0" { "type" "netfilter" "endpoint" "tcp.example.com:27017" }
    } }
    """;
using var tcpHandler = new DirectoryReply(tcpOnly);
var tcpConfig = SteamConnectionConfigurationFactory.CreateAndroid(_ => new HttpClient(tcpHandler, false));
var tcp = await tcpConfig.ServerList.GetNextServerCandidateAsync(tcpConfig.ProtocolTypes);
Assert(tcp?.ProtocolTypes == ProtocolTypes.Tcp && tcp.GetPort() == 27017, "TCP-only directory remains usable");
using var wsHandler = new DirectoryReply(tcpOnly.Replace("netfilter", "websockets").Replace("27017", "443"), tcpOnly);
var wsDirectory = new AndroidWssDirectory(_ => new HttpClient(wsHandler, false));
var wsOnly = await wsDirectory.FetchServerListAsync();
Assert(wsOnly.Single().ProtocolTypes == ProtocolTypes.WebSocket && wsHandler.Count == 1,
    "A WebSocket-only list does not delay startup");
Assert(await wsDirectory.TcpServerAsync(default) is DnsEndPoint { Port: 27017 } && wsHandler.Count == 2,
    "TCP is discovered on demand after a WebSocket-only list");
using var missing = new DirectoryReply("""
    "response" { "success" "1" "serverlist" {
        "0" { "type" "websockets" "endpoint" "bad.example.com:not-a-port" }
    } }
    """, tcpOnly);
var recovered = await new AndroidWssDirectory(_ => new HttpClient(missing, false)).FetchServerListAsync();
Assert(recovered.Single().ProtocolTypes.HasFlag(ProtocolTypes.Tcp), "Malformed WSS endpoint recovers through the TCP directory");

await Routes.Check(Assert);
await SaveIsolation.Check(Assert);
TrialRegressions.Check(Assert);

sealed class DirectoryReply(params string[] replies) : HttpMessageHandler
{
    public int Count { get; private set; }
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (request.RequestUri?.Host != "api.steampowered.com") throw new InvalidOperationException();
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(replies[Count++]) });
    }
}
