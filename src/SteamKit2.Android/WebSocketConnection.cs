using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using SteamKit2.Discovery;
using SteamKit2.Internal;

namespace SteamKit2;

// The launcher supplies this client only for HttpClientPurpose.CMWebSocket.
// HTTP and CDN requests keep using the existing Android HTTPS bridge.
public abstract class NativeSocketClient : HttpClient
{
    public abstract int Open(string host, int port);
    public abstract string Poll(int handle);
    public abstract bool Write(int handle, string payload);
    public abstract void Close(int handle);
    public abstract void Report(string message);
    public abstract Task<EndPoint?> TcpServerAsync(CancellationToken token);
}

// One instance per CM connection attempt. SteamKit gets a single Connected
// event and cannot send an auth request until a transport has been selected.
internal sealed class WebSocketConnection : IConnection, IDisposable
{
    private readonly SmartCMServerList servers;
    private readonly NativeSocketClient bridge;
    private readonly Func<IConnection> createTcp;
    private readonly CancellationTokenSource stop = new();
    private readonly object gate = new();
    private volatile IConnection? tcp;
    private volatile int handle;
    private volatile bool finished;
    private bool established;

    public WebSocketConnection(ILogContext log, HttpMessageInvoker http)
        : this((NativeSocketClient)http, () => new EnvelopeEncryptedConnection(
            new TcpConnection(log), ((CMClient)log).Universe, log, ((CMClient)log).DebugNetworkListener),
            ((CMClient)log).Servers) { }

    internal WebSocketConnection(NativeSocketClient bridge, Func<IConnection> createTcp, SmartCMServerList servers)
    {
        this.servers = servers;
        this.bridge = bridge;
        this.createTcp = createTcp;
    }

    public event EventHandler<NetMsgEventArgs>? NetMsgReceived;
    public event EventHandler? Connected;
    public event EventHandler<DisconnectedEventArgs>? Disconnected;
    public EndPoint? CurrentEndPoint { get; private set; }
    public ProtocolTypes ProtocolTypes => tcp?.ProtocolTypes ?? ProtocolTypes.WebSocket;
    public IPAddress? GetLocalIP() => tcp?.GetLocalIP() ?? IPAddress.None;

    public void Connect(EndPoint endPoint, int timeout = 8000)
    {
        CurrentEndPoint = endPoint;
        var token = stop.Token;
        _ = Task.Run(() => RunAsync(endPoint, timeout, token));
    }

    private async Task RunAsync(EndPoint endPoint, int timeout, CancellationToken token)
    {
        try
        {
            try
            {
                RunWebSocket(endPoint, timeout, token);
                return;
            }
            catch (Exception ex) when (!established && !token.IsCancellationRequested)
            {
                // SteamKit only scores CurrentEndPoint when disconnecting. Once
                // TCP takes over it can no longer see the failed WebSocket host.
                servers.TryMark(endPoint, ProtocolTypes.WebSocket, ServerQuality.Bad);
                bridge.Report($"Native WSS setup failed ({ex.GetType().Name}). Trying encrypted TCP.");
            }
            finally
            {
                int id = handle;
                handle = 0;
                if (id > 0) bridge.Close(id);
            }

            token.ThrowIfCancellationRequested();
            var fallback = await bridge.TcpServerAsync(token).WaitAsync(token).ConfigureAwait(false);
            if (fallback == null) throw new IOException("No TCP server");
            var next = createTcp();
            next.Connected += OnTcpConnected;
            next.NetMsgReceived += OnTcpPacket;
            next.Disconnected += OnTcpDisconnected;
            lock (gate)
            {
                token.ThrowIfCancellationRequested();
                CurrentEndPoint = fallback;
                tcp = next;
            }
            // TcpConnection.Connect can block. Do not hold the lifecycle lock
            // while connecting, delivering callbacks or dispatching to Godot.
            if (!finished) next.Connect(fallback, timeout);
            if (finished) next.Disconnect(true);
        }
        catch (Exception ex)
        {
            if (!finished)
            {
                bridge.Report($"Steam transport stopped ({ex.GetType().Name}).");
                Finish(false);
            }
        }
    }

    private void RunWebSocket(EndPoint endpoint, int timeout, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (endpoint is not DnsEndPoint dns) throw new InvalidOperationException();
        var clock = Stopwatch.StartNew();
        handle = bridge.Open(dns.Host, dns.Port);
        if (handle <= 0) throw new IOException();
        while (!finished)
        {
            string batch = bridge.Poll(handle);
            if (finished) return;
            if (!established && clock.ElapsedMilliseconds >= timeout) throw new TimeoutException();
            if (batch == "") continue;
            if (batch == "open" && !established)
            {
                MarkConnected();
                continue;
            }
            if (!established || !batch.StartsWith("data:", StringComparison.Ordinal)) throw new IOException();
            foreach (var frame in batch[5..].Split('\n'))
            {
                if (finished) return;
                NetMsgReceived?.Invoke(this, new NetMsgEventArgs(Convert.FromBase64String(frame), endpoint));
            }
        }
    }

    private void OnTcpConnected(object? sender, EventArgs e) => MarkConnected();
    private void OnTcpPacket(object? sender, NetMsgEventArgs e)
    {
        if (!finished) NetMsgReceived?.Invoke(this, e);
    }
    private void OnTcpDisconnected(object? sender, DisconnectedEventArgs e) => Finish(e.UserInitiated);

    private void MarkConnected()
    {
        lock (gate)
        {
            if (finished || established) return;
            established = true;
        }
        bridge.Report(tcp == null ? "Native WSS connected." : "Encrypted TCP fallback connected.");
        if (!finished) Connected?.Invoke(this, EventArgs.Empty);
    }

    public void Send(Memory<byte> data)
    {
        if (finished) return;
        try
        {
            var current = tcp;
            if (current != null) current.Send(data);
            else if (handle <= 0 || !bridge.Write(handle, Convert.ToBase64String(data.Span)))
                Disconnect(false);
        }
        catch (Exception) { Disconnect(false); }
    }

    private bool Finish(bool user)
    {
        lock (gate)
        {
            if (finished) return false;
            finished = true;
        }
        stop.Cancel();
        Disconnected?.Invoke(this, new DisconnectedEventArgs(user));
        return true;
    }

    public void Disconnect(bool userInitiated)
    {
        if (!Finish(userInitiated)) return;
        if (tcp is { } current)
            _ = Task.Run(() => current.Disconnect(userInitiated));
    }

    public void Dispose()
    {
        Disconnect(true);
        bridge.Dispose();
        stop.Dispose();
    }
}
