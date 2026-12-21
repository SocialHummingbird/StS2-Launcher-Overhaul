using System.Reflection;
using SteamKit2;
using SteamKit2.Internal;
using STS2Mobile.Steam;
using STS2Mobile.Steam.Workshop;

static partial class TrialRegressions
{
    internal static void Check(Action<bool, string> assert)
    {
        var failures = new List<string>();
        void Test(bool satisfied, string description)
        {
            if (satisfied) assert(true, description);
            else { failures.Add(description); Console.WriteLine("FAIL " + description); }
        }
        SessionChecks(Test);
        RevisionChecks(Test);
        ModTraceChecks(Test);
        BranchChecks(Test);
        CharacterSelectChecks.Run(Test);
        ManagerStartupChecks.Run(Test);
        if (failures.Count != 0) throw new InvalidOperationException(string.Join(", ", failures));
    }

    private static void ModTraceChecks(Action<bool, string> test)
    {
        // The game catches initializer exceptions and writes their formatted text to Log.Error.
        var sink = new List<string>();
        ulong? active = null;
        var logger = typeof(TrialRegressions).GetMethod(nameof(FixtureError), BindingFlags.NonPublic | BindingFlags.Static)!;
        var observer = new HarmonyLib.Harmony("trial.mod-errors.test");
        try
        {
            TrialModTrace.Attach(observer, logger, () => active, sink.Add);
            FixtureError("System.Exception: outside mod loading", 1);
            active = 42;
            FixtureError("normal log line", 1);
            FixtureError("Initialization failed: System.Reflection.TargetInvocationException: fixture path\n"
                + " ---> System.MissingMethodException: sensitive details\n"
                + "   at ExampleMod.Init(System.String privateArgument) in /private/path:line 42", 1);
            active = null;
            FixtureError("System.Exception: after initialization", 1);
            test(sink.Count == 1 && sink[0].Contains("42") && sink[0].Contains("System.MissingMethodException")
                && sink[0].Contains("ExampleMod.Init"), "Only active Workshop initialization reports exception types and methods");
            test(!sink.Any(line => line.Contains("private") || line.Contains("sensitive") || line.Contains("fixture")),
                "Mod diagnostics omit paths, arguments and exception messages");
            test(fixtureLogCalls == 4, "Observing mod errors does not swallow or replay game log calls");
        }
        finally { observer.UnpatchAll(observer.Id); }
    }

    private static int fixtureLogCalls;

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private static void FixtureError(string message, int skip) => fixtureLogCalls++;

    private static void SessionChecks(Action<bool, string> test)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = typeof(SteamConnection);
        var details = type.GetMethod("CreateLogOnDetails", flags)!;
        uint? LoginId(SteamConnection session) =>
            ((SteamUser.LogOnDetails)details.Invoke(session, null)!).LoginID;
        using var launcher = new SteamConnection("fixture", "unused");
        using var cloud = new SteamConnection("fixture", "unused", 90000);
        var first = LoginId(launcher);
        test(first is > 0 && LoginId(cloud) is > 0 && first != LoginId(cloud),
            "Concurrent Cloud and launcher sessions have distinct nonzero login IDs");
        test(first == LoginId(launcher), "A connection keeps its login ID when reconnecting");

        var state = type.GetProperty("State", flags)!;
        var client = (SteamClient)type.GetField("_client", flags)!.GetValue(launcher)!;
        var callbacks = (CallbackManager)type.GetField("_callbackManager", flags)!.GetValue(launcher)!;
        state.SetValue(launcher, Enum.Parse(state.PropertyType, "Connected"));
        void Disconnect(bool expected)
        {
            client.PostCallback(new SteamClient.DisconnectedCallback(expected));
            callbacks.RunCallbacks();
        }
        Disconnect(true);
        test(state.GetValue(launcher)!.ToString() == "Connected",
            "A late user-initiated disconnect does not put the current connection into backoff");
        state.SetValue(launcher, Enum.Parse(state.PropertyType, "Connected"));
        Disconnect(false);
        test(state.GetValue(launcher)!.ToString() == "Backoff", "Unexpected disconnects still trigger backoff");
    }

    private static void RevisionChecks(Action<bool, string> test)
    {
        const EPublishedFileRevision latest = EPublishedFileRevision.k_EPublishedFileRevision_Latest;
        const EPublishedFileRevision approved = EPublishedFileRevision.k_EPublishedFileRevision_ApprovedSnapshot;
        var detail = new PublishedFileDetails { publishedfileid = 42, result = (uint)EResult.OK,
            consumer_appid = SteamGameApp.AppId, time_updated = 12, revision = latest, hcontent_file = 101 };
        var info = new CPublishedFile_GetItemInfo_Response.WorkshopItemInfo {
            published_file_id = 42, time_updated = 12, revision = approved, manifest_id = 101 };
        bool Resolves()
        {
            try { return SteamWorkshopRevisionResolver.Resolve(detail, info, "public").ManifestId == info.manifest_id; }
            catch (InvalidOperationException) { return false; }
        }
        test(Resolves(), "Latest and ApprovedSnapshot can identify the exact same current depot");
        info.time_updated++;
        test(!Resolves(), "The alias cannot mask different timestamps");
        info.time_updated--;
        info.published_file_id++;
        test(!Resolves(), "The alias cannot mask different item IDs");
        info.published_file_id--;
        info.manifest_id++;
        test(!Resolves(), "The alias cannot mask different content handles");
        info.manifest_id = detail.hcontent_file = 0;
        detail.file_url = "https://example.invalid/fixture";
        test(!Resolves(), "URL-only metadata cannot prove two revisions identical");
        info.manifest_id = detail.hcontent_file = 101;
        info.revision = EPublishedFileRevision.k_EPublishedFileRevision_RejectedSnapshot;
        test(!Resolves(), "Rejected and unrelated revisions remain blocked");
        info.revision = approved;
        detail.author_snapshots.Add(new PublishedFileAuthorSnapshot { manifestid = 100, timestamp = 9 });
        test(!Resolves(), "The alias cannot override mismatched author snapshots");
        detail.author_snapshots.Clear();
        info.revision = latest;
        test(Resolves(), "Equal revision labels remain accepted");
    }
}
