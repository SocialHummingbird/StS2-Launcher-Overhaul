#if ANDROID_NATIVE_WSS
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using SteamKit2;

namespace STS2Mobile.Steam;

// Only the registered Godot thread may access JavaClassWrapper or its Variants.
// Worker threads see a socket handle and binary frames encoded for the bridge.
internal sealed class GodotSocketClient(AndroidWssDirectory directory) : NativeSocketClient
{
    private GodotObject wrapper;
    private GodotObject Bridge => wrapper ??= (GodotObject)Engine.GetSingleton("JavaClassWrapper")
        .Call("wrap", "com.game.sts2launcher.SteamWebSocketBridge");

    public override int Open(string host, int port) => AndroidBridgeDispatcher.Run(
        () => (int)Bridge.Call("openSocket", host, port));
    public override string Poll(int id) => AndroidBridgeDispatcher.Run(
        () => (string)Bridge.Call("pollSocket", id));
    public override bool Write(int id, string payload) => AndroidBridgeDispatcher.Run(
        () => (bool)Bridge.Call("writeSocket", id, payload));
    public override void Close(int id) => AndroidBridgeDispatcher.Run(() =>
    {
        Bridge.Call("closeSocket", id);
        return true;
    });
    public override Task<EndPoint> TcpServerAsync(CancellationToken token) => directory.TcpServerAsync(token);
    public override void Report(string message) => PatchHelper.Log("[Transport] " + message);
}
#endif
