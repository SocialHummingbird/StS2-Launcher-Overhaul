using System;
using System.Threading.Tasks;
using STS2Mobile.Launcher;

namespace STS2Mobile.GameIdentityTests;

internal static partial class Program
{
    private static void LaunchDuringSaveSync()
    {
        foreach (var success in new[] { false, true })
        {
            var launchCount = 0;
            var pending = new System.Collections.Generic.Queue<Action>();
            var displayed = 0;
            var op = new LauncherSaveSyncOperation(pending.Enqueue, progress => displayed = progress.Completed);
            op.Report(new("Downloading saves", 1, 10));
            op.Report(new("Downloading saves", 2, 10));
            Equal(1, pending.Count, "Batch progress updates until the next UI frame.");
            pending.Dequeue()();
            Equal(2, displayed, "Show the most recent verified file count.");
            op.LaunchWhenReady(() => launchCount++);
            op.LaunchWhenReady(() => launchCount++);
            True(!op.Token.IsCancellationRequested && launchCount == 0, "Play should wait without interrupting sync.");
            op.Report(new("Downloading saves", 3, 10));
            op.Finish(success);
            pending.Dequeue()();
            Equal(2, displayed, "Late progress cannot replace the final status.");
            Equal(success ? 1 : 0, launchCount, "Only launch once, after a successful sync.");
        }
    }

    private static void LaunchOperationTimeout()
    {
        var operation = new LauncherStartupOperation("attempt-timeout");
        var source = new TaskCompletionSource<bool>();
        var task = operation.StartGame(() => source.Task);
        Throws<TimeoutException>(() => operation.WaitAsync(task, new LauncherAsyncSignalWaiter(new LaunchTestSignals()),
            LauncherMonotonicDeadline.Start(TimeSpan.FromMilliseconds(10))).GetAwaiter().GetResult());
        True(operation.RequiresRestart, "Timeout must fail the operation without starting another game task.");
        source.SetResult(true);
        True(!operation.Complete(), "Timed-out work cannot revive the operation.");
    }

    private sealed class LaunchTestSignals : ILauncherAsyncSignalSource
    {
        public Task WaitForProcessFrameAsync() => Task.CompletedTask;
        public Task WaitForFramePostDrawAsync() => Task.CompletedTask;
        public Task WaitForDelayAsync(int milliseconds, System.Threading.CancellationToken token) => Task.Delay(milliseconds, token);
    }

    private static void LaunchOperationLateSuccess()
    {
        var operation = new LauncherStartupOperation("attempt-a");
        var source = new TaskCompletionSource<bool>();
        operation.StartGame(() => source.Task);
        operation.Fail();
        source.SetResult(true);
        operation.Observation.GetAwaiter().GetResult();
        True(!operation.Complete(), "A late successful task must not complete a failed attempt.");
        True(operation.RequiresRestart, "An abandoned game startup requires a fresh process.");
        Equal(LauncherStartupStage.Failed, operation.Stage, "Failure is terminal.");
    }

    private static void LaunchOperationLateFault()
    {
        Exception? observed = null;
        var operation = new LauncherStartupOperation("attempt-b", ex => observed = ex);
        var source = new TaskCompletionSource<bool>();
        operation.StartGame(() => source.Task);
        operation.Fail();
        var failure = new InvalidOperationException("late initialization failure");
        source.SetException(failure);
        operation.Observation.GetAwaiter().GetResult();
        True(ReferenceEquals(failure, observed), "The original task's late exception must be observed.");
        Equal(LauncherStartupStage.Failed, operation.Stage, "Late failure cannot change the terminal outcome.");
    }

    private static void LaunchOperationRejectsOverlap()
    {
        var operation = new LauncherStartupOperation("attempt-c");
        var calls = 0;
        operation.StartGame(() => { calls++; return Task.CompletedTask; });
        Throws<InvalidOperationException>(() => operation.StartGame(() => { calls++; return Task.CompletedTask; }));
        Equal(1, calls, "A second factory must never run.");
        True(operation.Complete(), "A completed owned task can finish the attempt.");
        operation.Fail();
        Equal(LauncherStartupStage.Running, operation.Stage, "Successful completion is terminal.");
    }

    private static void LaunchOperationFactoryDoesNotHoldStateLock()
    {
        var operation = new LauncherStartupOperation("factory-lock");
        Task<LauncherStartupStage>? inspection = null;
        var work = operation.StartGame(() =>
        {
            inspection = Task.Factory.StartNew(() => operation.Stage,
                System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            True(inspection.Wait(TimeSpan.FromSeconds(2)),
                "Game code must not hold the operation lock while waiting for another thread to inspect launch state.");
            Equal(LauncherStartupStage.Starting, inspection.Result, "Ownership must be reserved before invoking game code.");
            return Task.CompletedTask;
        });
        try { work.GetAwaiter().GetResult(); }
        finally { inspection?.GetAwaiter().GetResult(); }
        True(operation.Complete(), "Moving invocation outside the lock must preserve normal completion.");
    }

    private static void LaunchOperationCanFailDuringFactory()
    {
        var operation = new LauncherStartupOperation("factory-failure");
        Task? failure = null;
        var source = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var work = operation.StartGame(() =>
        {
            failure = Task.Factory.StartNew(operation.Fail,
                System.Threading.CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            True(failure.Wait(TimeSpan.FromSeconds(2)),
                "A failure notification must not wait for synchronous game initialization to return.");
            return source.Task;
        });
        try
        {
            if (work.IsFaulted) work.GetAwaiter().GetResult();
            True(ReferenceEquals(source.Task, work), "Keep observing the original game task after a concurrent failure.");
            source.SetResult(true);
            operation.Observation.GetAwaiter().GetResult();
            True(operation.RequiresRestart && !operation.Complete(), "Late success cannot revive a failed launch.");
        }
        finally { failure?.GetAwaiter().GetResult(); }
    }
}
