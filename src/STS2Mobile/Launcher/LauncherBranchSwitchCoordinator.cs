namespace STS2Mobile.Launcher;

internal sealed class LauncherBranchSwitchCoordinator
{
    internal event System.Action GameBranchApplied;
    private readonly LauncherModel _model;
    private readonly LauncherView _view;
    private readonly LauncherVersionCoordinator _versions;
    private readonly LauncherDownloadCoordinator _downloads;

    internal LauncherBranchSwitchCoordinator(
        LauncherModel model,
        LauncherView view,
        LauncherVersionCoordinator versions,
        LauncherDownloadCoordinator downloads
    )
    {
        _model = model;
        _view = view;
        _versions = versions;
        _downloads = downloads;
    }

    internal void GameBranchChanged(string branch)
    {
        var previous = LauncherPreferences.ReadGameBranch();
        if (string.Equals(previous, branch, System.StringComparison.OrdinalIgnoreCase))
            return;

        _view.ShowConfirmation(
            BranchSwitchConfirmationMessage(previous, branch),
            () => ApplyGameBranchChanged(previous, branch),
            () => _view.SetGameBranch(previous),
            "Switch Version",
            "Keep Current"
        );
    }

    private string BranchSwitchConfirmationMessage(string previousBranch, string branch)
    {
        var previous = STS2Mobile.Steam.SteamGameBranch.DisplayName(previousBranch);
        var selected = STS2Mobile.Steam.SteamGameBranch.DisplayName(branch);
        var selectedNote = STS2Mobile.Steam.SteamGameBranch.SelectorInstallSlotHelpText(branch);
        var visibleBranches = LauncherBranchCatalog.ReadVisibleBranches(_model.DataDir);
#if ANDROID_NATIVE_WSS
        var availableBranches = _versions.ReadGameBranchOptions();
#else
        var availableBranches = LauncherBranchCatalog.ReadSelectableBranches(
            _model.DataDir,
            visibleBranches
        );
#endif
        var selectedStatus = LauncherBranchCatalog.SelectedOptionStatus(branch, availableBranches);
        var selectedProblem = LauncherBranchCatalog.SelectedOptionDownloadProblem(
            branch,
            visibleBranches
        );
        var message =
            $"Switch game version from {previous} to {selected}?\n"
            + "This can require another download, and saves may not be compatible between Steam branches.\n\n"
            + selectedNote
            + "\n"
            + selectedStatus;

        if (!string.IsNullOrWhiteSpace(selectedProblem))
            message += "\n\n" + selectedProblem;

        return message;
    }

    private void ApplyGameBranchChanged(string previousBranch, string branch)
    {
        LauncherPreferences.SaveGameBranch(branch);
        GameBranchApplied?.Invoke();
        LauncherLaunchReadinessCache.Clear($"branch changed from {previousBranch} to {branch}");
        LauncherBranchAvailabilityStatus.Clear(_model.DataDir);
        var branches = _versions.ReadGameBranchOptions();
        _view.SetActionPreferences(LauncherPreferences.ReadActionPreferences(branch), branches);
        _view.AppendLog($"Game version set to {STS2Mobile.Steam.SteamGameBranch.DisplayName(branch)}.");
        _view.AppendLog(STS2Mobile.Steam.SteamGameBranch.SelectorInstallSlotHelpText(branch));

        _ = _downloads.ShowSelectedVersionAsync();
    }
}
