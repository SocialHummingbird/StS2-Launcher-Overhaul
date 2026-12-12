using System.Text;

namespace STS2Mobile.Launcher;
internal static partial class LauncherDiagnostics
{
    private static void AppendGameRuntimeSlot(StringBuilder sb, string dataDir, LauncherRuntimeSlotEvidence.Snapshot evidence)
    {
        sb.AppendLine($"Runtime slot evidence marker path: {LauncherRuntimeSlotEvidence.MarkerPath(dataDir)}");
        sb.AppendLine($"Runtime slot evidence marker present: {BoolText(evidence.Present)}");
        sb.AppendLine($"Runtime slot evidence selected branch: {evidence.Branch}");
        sb.AppendLine($"Runtime slot evidence game identity ID: {evidence.GameIdentityId}");
        sb.AppendLine($"Runtime slot evidence install generation: {evidence.InstallGeneration}");
        sb.AppendLine($"Runtime slot evidence PCK SHA256: {evidence.PckSha256}");
        sb.AppendLine($"Runtime slot evidence source assembly SHA256: {evidence.SourceAssemblySha256}");
        sb.AppendLine($"Runtime slot evidence runtime pack ID: {evidence.RuntimePackId}");
        sb.AppendLine($"Runtime slot evidence readiness problem: {ValueOrMissing(evidence.ReadinessProblem)}");
        sb.AppendLine($"Runtime slot evidence runtime pack usability status: {evidence.RuntimePackUsabilityStatus}");
        sb.AppendLine($"Runtime slot evidence patch compatibility status: {evidence.PatchCompatibilityStatus}");
        AppendRuntimePatchValidationEvidence(sb, dataDir);
        AppendRuntimeCacheEvidence(sb, dataDir);
    }

    private static void AppendRuntimePatchValidationEvidence(StringBuilder sb, string dataDir)
    {
        var evidence = LauncherRuntimePatchValidationEvidence.ReadSnapshot(dataDir);
        sb.AppendLine($"Runtime patch validation marker filename: {LauncherRuntimePatchValidationEvidence.MarkerFileName}");
        sb.AppendLine($"Runtime patch validation marker path: {LauncherRuntimePatchValidationEvidence.MarkerPath(dataDir)}");
        sb.AppendLine($"Runtime patch validation marker present: {BoolText(evidence.Present)}");
        sb.AppendLine($"Runtime patch validation UTC: {evidence.Utc}");
        sb.AppendLine($"Runtime patch validation UTC parseable: {BoolText(evidence.UtcParseable)}");
        sb.AppendLine($"Runtime patch validation status: {evidence.Status}");
        sb.AppendLine($"Runtime patch validation selected branch: {evidence.SelectedBranch}");
        sb.AppendLine($"Runtime patch validation selected version: {evidence.SelectedVersion}");
        sb.AppendLine($"Runtime patch validation game identity ID: {evidence.GameIdentityId}");
        sb.AppendLine($"Runtime patch validation selected PCK SHA256: {evidence.SelectedPckSha256}");
        sb.AppendLine($"Runtime patch validation selected source sts2.dll SHA256: {evidence.SelectedSourceAssemblySha256}");
        sb.AppendLine($"Runtime patch validation active Android sts2.dll SHA256: {evidence.ActiveAndroidAssemblySha256}");
        sb.AppendLine($"Runtime patch validation runtime pack id: {ValueOrMissing(evidence.RuntimePackId)}");
        sb.AppendLine($"Runtime patch validation runtime pack status: {evidence.RuntimePackStatus}");
        sb.AppendLine($"Runtime patch validation applied patch count: {evidence.AppliedPatchCount}");
        sb.AppendLine($"Runtime patch validation failed patch count: {evidence.FailedPatchCount}");
        sb.AppendLine($"Runtime patch validation total patch count: {evidence.TotalPatchCount}");
        sb.AppendLine($"Runtime patch validation failure messages: {evidence.FailureMessages}");
    }

    private static void AppendRuntimeCacheEvidence(StringBuilder sb, string dataDir)
    {
        var evidence = LauncherRuntimeCacheEvidence.ReadSnapshot(dataDir);
        sb.AppendLine($"Runtime cache marker filename: {LauncherRuntimeCacheEvidence.MarkerFileName}");
        sb.AppendLine($"Runtime cache marker path: {LauncherRuntimeCacheEvidence.MarkerPath(dataDir)}");
        sb.AppendLine($"Runtime cache marker present: {BoolText(evidence.Present)}");
        sb.AppendLine($"Runtime cache marker UTC millis: {evidence.UtcMillis}");
        sb.AppendLine($"Runtime cache marker package: {evidence.Package}");
        sb.AppendLine($"Runtime cache marker version name: {evidence.VersionName}");
        sb.AppendLine($"Runtime cache marker version code: {evidence.VersionCode}");
        sb.AppendLine($"Runtime cache marker assembly cache schema: {evidence.AssemblyCacheSchema}");
        sb.AppendLine($"Runtime cache marker active branch: {evidence.ActiveBranch}");
        sb.AppendLine($"Runtime cache marker game identity ID: {evidence.GameIdentityId}");
        sb.AppendLine($"Runtime cache marker runtime pack ID: {evidence.RuntimePackId}");
        sb.AppendLine($"Runtime cache marker runtime pack directory: {evidence.RuntimePackDirectory}");
        sb.AppendLine($"Runtime cache marker runtime pack game assembly: {evidence.RuntimePackGameAssembly}");
        sb.AppendLine($"Runtime cache marker runtime pack sts2.dll SHA256: {evidence.RuntimePackAssemblySha256}");
        sb.AppendLine($"Runtime cache marker publish cache directory: {evidence.PublishCacheDirectory}");
        sb.AppendLine($"Runtime cache marker publish cache active sts2.dll SHA256: {evidence.PublishCacheActiveAssemblySha256}");
    }
}
