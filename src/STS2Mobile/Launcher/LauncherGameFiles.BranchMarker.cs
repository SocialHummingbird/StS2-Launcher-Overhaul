using System.IO;
using STS2Mobile.Patches;
using STS2Mobile.Steam;

namespace STS2Mobile.Launcher;

internal enum LauncherInstallRoute
{
    Ready,
    Download,
    Resume,
    Repair,
    Redownload
}

internal static partial class LauncherGameFiles
{
    internal static LauncherInstallRoute InspectInstall(string dataDir, string branch)
    {
        branch = SteamGameBranch.Normalize(branch);
        if (LauncherPendingDownload.Inspect(dataDir, branch).CanResume)
            return LauncherInstallRoute.Resume;
        if (!IsValidPck(PckPath(dataDir, branch)))
            return LauncherInstallRoute.Download;

        return LocalPckRepairOperation.ClassifyForLauncherRouting(dataDir, branch) switch
        {
            InstalledGameVersionReadiness.AutomaticRepair => LauncherInstallRoute.Repair,
            InstalledGameVersionReadiness.Ready => LauncherInstallRoute.Ready,
            _ => LauncherInstallRoute.Redownload
        };
    }

    internal static bool BranchMarkerReady(string dataDir, string branch)
    {
        branch = SteamGameBranch.Normalize(branch);
        var markerPath = SteamGameInstallPaths.BranchMarkerPath(dataDir, branch);
        if (!File.Exists(markerPath))
            return string.Equals(branch, SteamGameBranch.Public, System.StringComparison.OrdinalIgnoreCase);

        try
        {
            foreach (var line in File.ReadLines(markerPath))
            {
                if (!line.StartsWith(LauncherBranchMarkerFields.Branch, System.StringComparison.OrdinalIgnoreCase))
                    continue;

                var markerBranch = SteamGameBranch.Normalize(line.Substring(LauncherBranchMarkerFields.Branch.Length));
                if (!string.Equals(markerBranch, branch, System.StringComparison.OrdinalIgnoreCase))
                    return false;

                return string.Equals(branch, SteamGameBranch.Public, System.StringComparison.OrdinalIgnoreCase)
                    || (
                        BranchMarkerHasDepotManifestProvenance(markerPath)
                        && BranchMarkerHasInstallSlotProvenance(markerPath, dataDir, branch)
                        && BranchMarkerHasIntegrityProvenance(markerPath)
                    );
            }
        }
        catch (System.Exception ex)
        {
            PatchHelper.Log($"[Launcher] Failed to read Steam branch marker: {ex.Message}");
        }

        return false;
    }
}
