using System.Collections.Concurrent;
using STS2Mobile.Launcher;
using Branch = STS2Mobile.Launcher.LauncherBranchCatalog.BranchOption;

static partial class TrialRegressions
{
    private static void BranchChecks(Action<bool,string> test)
    {
        var main = Environment.CurrentManagedThreadId;
        using var posted = new BlockingCollection<Action>();
        var visible = new[] { new Branch("public", metadataVisible: true) };
        var verified = new[] { visible[0].WithInstalled() };
        int worker = 0, calls = 0;
        IReadOnlyList<Branch>? published = null;
        var scanner = new LauncherBranchScan(() =>
        {
            worker = Environment.CurrentManagedThreadId;
            return Interlocked.Increment(ref calls) == 1 ? visible : verified;
        }, posted.Add, result =>
        {
            test(Environment.CurrentManagedThreadId == main, "Only the UI thread publishes installed branches");
            published = result;
        });
        var initial = scanner.Read(Array.Empty<Branch>());
        test(initial.Count == 0, "The first display need not wait for file hashing");
        if (!posted.TryTake(out var old, 3000))
        {
            test(false, "Worker returns branch inspection through the dispatcher");
            return;
        }
        test(main != worker, "Installed branch verification runs on a worker");
        scanner.Read(visible);
        if (!posted.TryTake(out var latest, 3000)) throw new TimeoutException();
        latest();
        old();
        test(published?.Single().IsInstalled == true, "A late scan cannot replace a newer verified installation");
    }
}
