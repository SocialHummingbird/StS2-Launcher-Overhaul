using Godot;
using System;
using System.Text;

namespace STS2Mobile;

internal static class AndroidGodotAppBridge
{
    private const string GetInstanceMethod = "getInstance";
    private const string GodotAppClass = "com.game.sts2launcher.GodotApp";
    private const string HasStoragePermissionMethod = "hasStoragePermission";
    private const string JavaClassWrapper = "JavaClassWrapper";
    private const string RequestStoragePermissionMethod = "requestStoragePermission";
    private const string WrapMethod = "wrap";

    internal static void RestartApp() => CallVoid("restartApp");

    internal static void NotifyLauncherFirstFrameReady(Rect2 mark)
        => CallVoid("notifyLauncherFirstFrameReady", Mathf.RoundToInt(mark.GetCenter().X),
            Mathf.RoundToInt(mark.GetCenter().Y), Mathf.RoundToInt(mark.Size.X));

    internal static void NotifyLauncherUiActive(bool active)
        => CallVoid("notifyLauncherUiActive", active);

    internal static void NotifyLauncherTextEditingRequested(bool requested)
        => CallVoid("notifyLauncherTextEditingRequested", requested);

    internal static Launcher.LauncherRestartAcceptance RequestLaunchRestart(Launcher.LauncherRestartRequest request)
        => Launcher.LauncherRestartAcceptance.Parse(AndroidBridgeDispatcher.Run(
            () => (string)(GetInstanceOnCurrentThread()?.Call("requestLaunchRestart", request.Serialize()) ?? "")), request.AttemptId);

    internal static void FinishLaunchRestart(string attemptId)
    {
        var problem = AndroidBridgeDispatcher.Run(() => (string)(GetInstanceOnCurrentThread()?.Call(
            "finishLaunchRestart", attemptId) ?? "Android restart completion bridge is unavailable."));
        if (!string.IsNullOrWhiteSpace(problem))
            throw new InvalidOperationException(problem);
    }

    internal static string ConsumeLaunchRestartRequest()
        => AndroidBridgeDispatcher.Run(() => (string)(GetInstanceOnCurrentThread()?.Call("consumeLaunchRestartRequest") ?? ""));

    internal static bool RecordHandoffEvent(
        string eventName,
        string attemptId,
        string overlayVisible,
        string godotReadiness
    ) => AndroidBridgeDispatcher.Run(
        () => (bool)(GetInstanceOnCurrentThread()?.Call(
            "recordHandoffEvent",
            eventName ?? "unknown",
            attemptId ?? "unknown",
            overlayVisible ?? "unknown",
            godotReadiness ?? "unknown"
        ) ?? false)
    );

    internal static string GetHandoffVisibilityConfirmation()
        => AndroidBridgeDispatcher.Run(
            () =>
            {
                var instance = GetInstanceOnCurrentThread()
                    ?? throw new InvalidOperationException(
                        "Android handoff visibility bridge is unavailable."
                    );
                return (string)instance.Call(
                    "getHandoffVisibilityConfirmation"
                );
            }
        );


    internal static string PrepareRuntimePackForLaunch(
        string branch,
        string gameIdentityId,
        string runtimePackId
    ) => AndroidBridgeDispatcher.RunFileWork(
        () => (string)(GetInstanceOnCurrentThread()
            ?? throw new InvalidOperationException("Android runtime preparation bridge is unavailable."))
            .Call("startRuntimePackPreparation", branch, gameIdentityId, runtimePackId),
        PollFileWork);

    internal static string FileSha256Base64(string path) => AndroidBridgeDispatcher.RunFileWork(
        () => (string)GetGodotAppWrapper().Call("startFileSha256", path), PollFileWork);

    private static string PollFileWork(string id)
        => (string)GetGodotAppWrapper().Call("pollLauncherFileWork", id);

    internal static bool ShareTextFile(string path)
        => AndroidBridgeDispatcher.Run(
            () => (bool)(GetInstanceOnCurrentThread()?.Call("shareTextFile", path) ?? false)
        );

    internal static string GetLogcatTail(int lineCount)
        => AndroidBridgeDispatcher.Run(
            () => (string)GetInstanceOnCurrentThread()?.Call("getLogcatTail", lineCount)
        );

    internal static string GetExternalFilesDirPath()
        => AndroidBridgeDispatcher.Run(
            () => (string)GetInstanceOnCurrentThread()?.Call("getExternalFilesDirPath")
        );

    internal static string GetInternalFilesDirPath()
        => AndroidBridgeDispatcher.Run(
            () => (string)GetInstanceOnCurrentThread()?.Call("getInternalFilesDirPath")
        );

    internal static string GetVersionName()
        => AndroidBridgeDispatcher.Run(
            () => (string)GetInstanceOnCurrentThread()?.Call("getVersionName")
        );

    internal static void CheckLauncherAppUpdates(bool manual)
        => CallVoid("checkLauncherAppUpdates", manual);

#if STS2_VALIDATE_DEFERRED_PRELOAD
    internal static bool IsDeferredPreloadExperimentEnabled()
        => AndroidBridgeDispatcher.Run(
            () => (bool)(GetInstanceOnCurrentThread()?.Call(
                "isDeferredPreloadExperimentEnabled"
            ) ?? false)
        );

#endif
    internal static string GetDeviceDiagnostics()
        => AndroidBridgeDispatcher.Run(
            () => (string)(GetInstanceOnCurrentThread()?.Call("getDeviceDiagnostics") ?? "")
        );

    internal static long GetUsableSpaceBytes(string path)
        => AndroidBridgeDispatcher.Run(
            () => (long)(GetInstanceOnCurrentThread()?.Call("getUsableSpaceBytes", path) ?? -1L)
        );

    internal static bool HasStoragePermission()
        => AndroidBridgeDispatcher.Run(
            () => (bool)(GetInstanceOnCurrentThread()?.Call(HasStoragePermissionMethod) ?? false)
        );

    internal static void RequestStoragePermission()
        => CallVoid(RequestStoragePermissionMethod);

    internal static void ShowSteamLoginCredentialPanel()
        => CallVoid("showSteamLoginCredentialPanel");

    internal static void HideSteamLoginCredentialPanel()
        => CallVoid("hideSteamLoginCredentialPanel");

    internal enum LoginPoll { Waiting, Closed, Submitted, Expired }

    internal static LoginPoll PollSteamLoginCredentialResult(out string username, out string password)
    {
        username = "";
        password = "";

        var result = AndroidBridgeDispatcher.Run(
            () => (string)(GetInstanceOnCurrentThread()?.Call("consumeSteamLoginCredentialResult") ?? "")
        );
        if (result == "waiting") return LoginPoll.Waiting;
        if (result == "expired") return LoginPoll.Expired;
        if (string.IsNullOrEmpty(result)) return LoginPoll.Closed;
        var parts = result.Split('\n');
        if (parts.Length != 2)
            throw new InvalidOperationException("Invalid Steam sign-in result.");

        username = DecodeBase64Utf8(parts[0]).Trim();
        password = DecodeBase64Utf8(parts[1]);
        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Incomplete Steam sign-in result.");
        return LoginPoll.Submitted;
    }

    internal static bool TryGetInstance(out GodotObject godotApp)
    {
        godotApp = AndroidBridgeDispatcher.Run(GetInstanceOnCurrentThread);
        return godotApp != null;
    }

    internal static bool TryGetInstance(
        out GodotObject godotApp,
        string unavailableLogMessage
    )
    {
        try
        {
            return TryGetInstance(out godotApp);
        }
        catch (Exception ex)
        {
            PatchHelper.Log($"{unavailableLogMessage}: {ex.Message}");
            godotApp = null;
            return false;
        }
    }

    private static void CallVoid(string method, params Variant[] arguments)
        => AndroidBridgeDispatcher.Run(
            () =>
            {
                GetInstanceOnCurrentThread()?.Call(method, arguments);
                return true;
            }
        );

    private static GodotObject GetInstanceOnCurrentThread()
    {
        try
        {
            return (GodotObject)GetGodotAppWrapper()
                .Call(GetInstanceMethod);
        }
        catch
        {
            return null;
        }
    }

    private static string DecodeBase64Utf8(string value)
    {
        try
        {
            return Encoding.UTF8.GetString(Convert.FromBase64String(value ?? ""));
        }
        catch
        {
            return "";
        }
    }

    private static GodotObject GetGodotAppWrapper()
    {
        var javaClassWrapper = Engine.GetSingleton(JavaClassWrapper);
        return (GodotObject)javaClassWrapper.Call(
            WrapMethod,
            GodotAppClass
        );
    }
}
