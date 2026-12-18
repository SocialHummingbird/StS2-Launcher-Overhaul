using System.Collections.Concurrent;
using System.Net;
using SteamKit2;
using SteamKit2.Discovery;

static class Routes
{
    internal static async Task Check(Action<bool, string> assert)
    {
        // Exercise the actual SteamKit callback path with no network and no sign-in.
        var fixture = new FakeSocket();
        var config = SteamConfiguration.Create(b => b.WithDirectoryFetch(false)
            .WithProtocolTypes(ProtocolTypes.WebSocket).WithHttpClientFactory(_ => fixture)
            .WithMachineInfoProvider(new EmptyIdentity()));
        var client = new SteamClient(config);
        fixture.Events.Enqueue("open");
        client.Connect(SteamKit2.Discovery.ServerRecord.CreateWebSocketServer("fixture.example.com:443"));
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        var connected = await client.WaitForCallbackAsync(limit.Token);
        assert(connected is SteamClient.ConnectedCallback && fixture.Writes == 1 &&
            client.SteamID == null && client.SessionID == null, "SteamKit sends ClientHello over the bridge without login");
        client.Disconnect();
        await fixture.Closed.Task.WaitAsync(limit.Token);
        assert(await client.WaitForCallbackAsync(limit.Token) is SteamClient.DisconnectedCallback { UserInitiated: true },
            "SteamKit receives the user disconnect callback");

        foreach (var outcome in new[] { "open", "failure", "timeout", "cancel", "drop", "noTcp", "tcpFail" })
        {
            var native = new FakeSocket { OfferTcp = outcome != "noTcp" };
            var tcp = new FakeTcp { Fail = outcome == "tcpFail" };
            config.ServerList.ReplaceList([
                ServerRecord.CreateWebSocketServer("ws.example.com:443"),
                ServerRecord.CreateWebSocketServer("second.example.com:443")
            ], writeProvider: false);
            using var route = new WebSocketConnection(native, () => tcp, config.ServerList);
            var online = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var offline = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            int opens = 0, closes = 0, messages = 0;
            route.Connected += (_, _) => { Interlocked.Increment(ref opens); online.TrySetResult(true); };
            route.Disconnected += (_, e) => { Interlocked.Increment(ref closes); offline.TrySetResult(e.UserInitiated); };
            route.NetMsgReceived += (_, e) => { if (e.Data.AsSpan().SequenceEqual(new byte[] {1, 2, 3})) Interlocked.Increment(ref messages); };
            route.Connect(new DnsEndPoint("ws.example.com", 443), outcome == "timeout" ? 35 : 5000);
            await native.Started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            if (outcome == "cancel")
                route.Disconnect(true);
            else if (outcome != "timeout")
                native.Events.Enqueue(outcome is "open" or "drop" ? "open" : "closed");
            if (outcome is "noTcp" or "tcpFail" or "cancel")
            {
                var user = await offline.Task.WaitAsync(TimeSpan.FromSeconds(2));
                assert(user == (outcome == "cancel") && opens == 0 && closes == 1 &&
                    tcp.Attempts == (outcome == "tcpFail" ? 1 : 0), outcome + " terminates once");
                if (outcome is "tcpFail" or "cancel")
                {
                    var next = await config.ServerList.GetNextServerCandidateAsync(ProtocolTypes.WebSocket);
                    assert(next?.GetHost() == (outcome == "cancel" ? "ws.example.com" : "second.example.com"),
                        outcome == "cancel" ? "Cancellation preserves WebSocket host order"
                            : "A failed WebSocket and blocked TCP move the next attempt to another WebSocket host");
                }
                continue;
            }
            await online.Task.WaitAsync(TimeSpan.FromSeconds(2));
            bool fallback = outcome is "failure" or "timeout";
            assert(opens == 1 && closes == 0 && tcp.Attempts == (fallback ? 1 : 0) &&
                route.ProtocolTypes == (fallback ? ProtocolTypes.Tcp : ProtocolTypes.WebSocket),
                outcome + " selects one transport");
            route.Send(new byte[] { 9, 8 });
            route.Send(new byte[] { 7 });
            assert((fallback ? tcp.Writes : native.Writes) == 2, outcome + " routes repeated frames");
            if (!fallback)
            {
                native.Events.Enqueue("data:AQID\nAQID");
                if (!SpinWait.SpinUntil(() => Volatile.Read(ref messages) == 2, 1500)) throw new TimeoutException();
            }
            if (outcome == "drop") native.Events.Enqueue("closed");
            else route.Disconnect(true);
            var requested = await offline.Task.WaitAsync(TimeSpan.FromSeconds(2));
            route.Disconnect(true);
            assert(requested == (outcome != "drop") && closes == 1 && tcp.Attempts == (fallback ? 1 : 0),
                outcome + " never replays an established connection");
            await native.Closed.Task.WaitAsync(TimeSpan.FromSeconds(2));
        }
    }

    sealed class EmptyIdentity : IMachineInfoProvider
    {
        public byte[] GetMachineGuid() => [];
        public byte[] GetMacAddress() => [];
        public byte[] GetDiskId() => [];
    }

    sealed class FakeSocket : NativeSocketClient
    {
        public readonly ConcurrentQueue<string> Events = new();
        public readonly TaskCompletionSource<bool> Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource<bool> Closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool OfferTcp;
        public int Writes;
        public override int Open(string host, int port) { Started.TrySetResult(true); return 1; }
        public override string Poll(int id) { Thread.Sleep(1); return Events.TryDequeue(out var item) ? item : ""; }
        public override bool Write(int id, string data) { Writes++; return true; }
        public override void Close(int id) => Closed.TrySetResult(true);
        public override void Report(string message) { }
        public override Task<EndPoint?> TcpServerAsync(CancellationToken token) =>
            Task.FromResult<EndPoint?>(OfferTcp ? new DnsEndPoint("tcp.example.com", 27017) : null);
    }

    sealed class FakeTcp : IConnection
    {
        public bool Fail;
        public int Attempts, Writes;
        public event EventHandler<NetMsgEventArgs>? NetMsgReceived { add { } remove { } }
        public event EventHandler? Connected;
        public event EventHandler<DisconnectedEventArgs>? Disconnected;
        public EndPoint? CurrentEndPoint { get; private set; }
        public ProtocolTypes ProtocolTypes => ProtocolTypes.Tcp;
        public void Connect(EndPoint endpoint, int timeout)
        {
            CurrentEndPoint = endpoint;
            Attempts++;
            if (Fail) Disconnect(false); else Connected?.Invoke(this, EventArgs.Empty);
        }
        public void Disconnect(bool user) => Disconnected?.Invoke(this, new DisconnectedEventArgs(user));
        public void Send(Memory<byte> data) => Writes++;
        public IPAddress GetLocalIP() => IPAddress.Loopback;
    }
}
