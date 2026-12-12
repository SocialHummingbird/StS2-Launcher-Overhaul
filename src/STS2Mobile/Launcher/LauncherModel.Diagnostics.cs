namespace STS2Mobile.Launcher;

internal partial class LauncherModel
{
    internal string WriteDiagnosticsReport()
        => CreateDiagnosticsSnapshot().WriteDiagnosticsReport();

    internal string BuildDiagnosticsSummaryForDisplay()
        => CreateDiagnosticsSnapshot().BuildDiagnosticsSummary();

    internal string BuildRawErrorLogForClipboard()
        => CreateDiagnosticsSnapshot().BuildRawErrorLog();

    internal string BuildRedactedIssueLog()
        => LauncherGitHubIssue.Redact(BuildRawErrorLogForClipboard(), _credentialStore.AccountNameOrEmpty(), _dataDir);

    private LauncherDiagnostics.Snapshot CreateDiagnosticsSnapshot()
        => new(
            _dataDir,
            _credentialStore.AccountNameOrEmpty(),
            _credentialStore.HasUsableCredentials(),
            _sessionState.ToString(),
            _failReason
        );
}
