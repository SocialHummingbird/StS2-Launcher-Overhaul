using System;
using System.Threading;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher;

// Report can run on any transfer worker. Launch and completion belong to the UI thread.
internal sealed class LauncherSaveSyncOperation(Action<Action> dispatch, Action<SaveSyncProgress> show)
{
    private readonly CancellationTokenSource _cancel = new();
    private SaveSyncProgress _pending;
    private Action _launch;
    private bool _finished;
    internal CancellationToken Token => _cancel.Token;

    internal void Report(SaveSyncProgress next)
    {
        if (Interlocked.Exchange(ref _pending, next) != null) return;
        dispatch(() =>
        {
            var progress = Interlocked.Exchange(ref _pending, null);
            if (!_finished && !Token.IsCancellationRequested) show(progress);
        });
    }

    internal bool LaunchPending => _launch != null;
    internal void LaunchWhenReady(Action launch) => _launch ??= launch;
    internal void Cancel() => _cancel.Cancel();

    internal void Finish(bool success)
    {
        _finished = true;
        _cancel.Dispose();
        if (success) _launch?.Invoke();
    }
}
