using System;
using System.Threading;
using System.Threading.Tasks;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void BridgeTimeoutRejectsQueuedWork()
    {
        var writes = 0;
        var request = new AndroidBridgeDispatcher.BridgeRequest<int>(() => ++writes);
        try
        {
            request.Wait(0);
            throw new InvalidOperationException("A queued request did not time out");
        }
        catch (TimeoutException) { }
        request.Execute();
        Equal(0, writes, "Expired work ran on a later frame");
    }

    private static void BridgeTimeoutDrainsRunningWork()
    {
        using var started = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var request = new AndroidBridgeDispatcher.BridgeRequest<int>(() =>
        {
            started.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5))) throw new TimeoutException("Test stalled");
            return 42;
        });
        var running = Task.Run(request.Execute);
        True(started.Wait(TimeSpan.FromSeconds(5)), "Work did not start");
        var waiting = Task.Run(() => request.Wait(0));
        try
        {
            True(!waiting.Wait(50), "Request abandoned a running mutation");
        }
        finally
        {
            release.Set();
            running.GetAwaiter().GetResult();
        }
        Equal(42, waiting.GetAwaiter().GetResult(), "The caller lost its running work");
    }
}
