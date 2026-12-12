using STS2Mobile.Patches;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher;

internal partial class LauncherModel
{
    internal bool HasOwnershipMarker() => _steamSession.HasOwnershipMarker();

    internal FastPathOutcome StartSession()
    {
        _connectionResolved = false;
        _credentialStore.Load();
        SaveSyncService.Configure(_credentialStore);
        if (!_credentialStore.HasUsableCredentials()) return FastPathOutcome.ShowLogin;
        return HasOwnershipMarker() ? FastPathOutcome.ReadyToLaunch : FastPathOutcome.AutoConnect;
    }
}
