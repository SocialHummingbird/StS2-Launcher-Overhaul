using STS2Mobile.Patches;

internal static class ManagerStartupChecks
{
    private static bool waiting, deferred;
    private static int releases;
    private static bool ShouldSuspend() => waiting;
    private static void DisableDeferral() => deferred = false;
    private static void FailOpen(string reason) { waiting=false; releases++; }

    internal static void Run(Action<bool,string> test)
    {
        var scope = typeof(ManagerStartupChecks);
        deferred = waiting = true;
        test(!ManagerStartup.ResumeSelection(scope, scope, rootReady:false) && deferred && waiting,
            "Preserve a manager whose root can still signal Ready");
        test(!ManagerStartup.ResumeSelection(scope, typeof(object), rootReady:true) && deferred && waiting,
            "Do not partially change an unknown manager API");
        test(ManagerStartup.ResumeSelection(scope, scope, rootReady:true) && !deferred && !waiting && releases==1,
            "An already-ready game must load the remaining launcher selection");
        test(!ManagerStartup.ResumeSelection(scope, scope, rootReady:true) && releases==1,
            "Never resume the same manager twice");
    }
}
