using System;
using System.IO;
using System.Linq;

namespace STS2Mobile.Steam;

// Keep this separate from logcat. A single large history pull can displace the entire logcat tail.
internal static class SaveDiagnostics
{
    private static readonly object Gate = new();
    internal const int MaxBytes = 16 * 1024;
    internal static string LogPath(string root) => Path.Combine(root, ".sts2-launcher", "save-diagnostics.log");

    // Only these game-defined paths may be included. Never record arbitrary Steam filenames.
    internal static readonly string[] ProgressPaths = (
        from prefix in new[] { "", "modded/" }
        from profile in Enumerable.Range(1, 3)
        from suffix in new[] { "", ".backup" }
        select $"{prefix}profile{profile}/saves/progress.save{suffix}"
    ).ToArray();

    // InitProgressData and the primary/backup reads it makes are synchronous.
    [ThreadStatic] internal static string LastProgressRead;

    internal static string Describe(SaveSyncService.ManifestEntry entry)
        => entry == null ? "missing" : $"{entry.Size}B sha1={entry.ContentHash}";

    internal static void GameplayFile(string root, string action, string path, byte[] bytes)
    {
        if (action == "read") LastProgressRead = path;
        var stamp = bytes == null ? "failed" : $"{bytes.Length}B sha1={Convert.ToHexString(ManagedSha1.Hash(bytes))}";
        Record(root, $"game {action} {path} {stamp}");
    }

    internal static void Record(string root, string message)
    {
        try
        {
            var path = LogPath(root);
            lock (Gate)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                var file = new FileInfo(path);
                if (file.Exists && file.Length >= MaxBytes)
                    File.Move(path, path + ".previous", overwrite: true);
                File.AppendAllText(path, $"{DateTime.UtcNow:O} {message}\n");
            }
        }
        catch (Exception ex)
        {
            // Diagnostics must never prevent a load, a local commit or its upload notification.
            PatchHelper.Log($"[Save] Could not record save diagnostics: {ex.GetType().Name}");
        }
    }
}
