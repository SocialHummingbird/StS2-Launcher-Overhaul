using System;
using System.Collections.Concurrent;
using System.Threading;

namespace STS2Mobile;

internal static class AndroidBridgeDispatcher
{
    private const int BridgeTimeoutMs = 180_000;
    private static readonly ConcurrentQueue<Action> Requests = new();
    private static readonly object StateLock = new();
    private static int _mainThreadId;
    private static bool _registered;

    internal static void RegisterCurrentThread()
    {
        if (!OperatingSystem.IsAndroid())
            return;

        lock (StateLock)
        {
            _mainThreadId = Environment.CurrentManagedThreadId;
            _registered = true;
        }
    }

    internal static void UnregisterCurrentThread()
    {
        if (!OperatingSystem.IsAndroid())
            return;

        lock (StateLock)
        {
            if (_mainThreadId != Environment.CurrentManagedThreadId)
                return;

            _registered = false;
            _mainThreadId = 0;
        }
    }

    internal static void Pump()
    {
        if (!CanPumpOnCurrentThread())
            return;

        // Work submitted by a poll must wait for the next frame.
        for (var remaining = Requests.Count; remaining > 0 && Requests.TryDequeue(out var request); remaining--)
            request();
    }

    internal static T Run<T>(Func<T> action)
    {
        if (!ShouldDispatch())
            return action();

        var request = new BridgeRequest<T>(action);
        Requests.Enqueue(request.Execute);
        return request.Wait(BridgeTimeoutMs);
    }

    internal static string RunFileWork(Func<string> start, Func<string, string> poll)
    {
        if (!ShouldDispatch())
            throw new InvalidOperationException("Android file preparation requires a worker and the Godot frame pump.");

        var submit = new BridgeRequest<string>(start);
        Requests.Enqueue(submit.Execute);
        var id = submit.Wait(BridgeTimeoutMs);
        if (string.IsNullOrEmpty(id))
            throw new InvalidOperationException("Android did not accept the file operation.");

        // Once submitted, keep the caller's preparation lock until the native mutation settles.
        // The frame pump polls once per frame, including after a suspended app resumes.
        while (true)
        {
            var request = new BridgeRequest<string>(() => poll(id));
            Requests.Enqueue(request.Execute);
            var result = request.Wait(Timeout.Infinite);
            if (result == "") continue;
            if (result?.StartsWith("+", StringComparison.Ordinal) == true) return result[1..];
            throw new InvalidOperationException(result?.TrimStart('-') ?? "Android file result is unavailable.");
        }
    }

    private static bool ShouldDispatch()
    {
        if (!OperatingSystem.IsAndroid())
            return false;

        lock (StateLock)
        {
            return _registered && _mainThreadId != Environment.CurrentManagedThreadId;
        }
    }

    private static bool CanPumpOnCurrentThread()
    {
        if (!OperatingSystem.IsAndroid())
            return true;

        lock (StateLock)
        {
            return _registered && _mainThreadId == Environment.CurrentManagedThreadId;
        }
    }

    internal sealed class BridgeRequest<T>
    {
        private Func<T> _action;
        private readonly ManualResetEventSlim _completed = new();
        private Exception _exception;
        private T _result;

        internal BridgeRequest(Func<T> action)
        {
            _action = action;
        }

        internal void Execute()
        {
            var action = Interlocked.Exchange(ref _action, null);
            if (action == null) return;
            try
            {
                _result = action();
            }
            catch (Exception ex)
            {
                _exception = ex;
            }
            finally
            {
                _completed.Set();
            }
        }

        internal T Wait(int timeoutMs)
        {
            if (!_completed.Wait(timeoutMs))
            {
                if (Interlocked.Exchange(ref _action, null) != null)
                    throw new TimeoutException("Android bridge call timed out waiting for the Godot main thread.");

                // The frame already took ownership. Do not let a retry overlap its writes.
                _completed.Wait();
            }

            if (_exception != null)
                throw _exception;

            return _result;
        }
    }
}
