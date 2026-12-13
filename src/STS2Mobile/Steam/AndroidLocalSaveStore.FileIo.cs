using System;
using System.IO;
using System.Text;
using System.Threading;

namespace STS2Mobile.Steam;

internal sealed partial class AndroidLocalSaveStore
{
    private bool IsGameplayProgress(string path)
        => _mutationCommitted != null && Array.IndexOf(SaveDiagnostics.ProgressPaths, RelativePath(path)) >= 0;

    private string ReadTextFile(string path)
    {
        if (!IsGameplayProgress(path)) return File.ReadAllText(FullPath(path));

        // Hash the exact bytes the game read, including any BOM. Keep ReadAllText's encoding detection.
        byte[] bytes = null;
        try
        {
            bytes = ReadBytes(path);
            using var reader = new StreamReader(new MemoryStream(bytes, writable: false));
            return reader.ReadToEnd();
        }
        finally
        {
            SaveDiagnostics.GameplayFile(RootPath, "read", RelativePath(path), bytes);
        }
    }

    internal byte[] ReadBytes(string path) => File.ReadAllBytes(FullPath(path));

    private void WriteTextFile(string path, string content)
    {
        WriteBytesFile(path, Encoding.UTF8.GetBytes(content));
    }

    private void WriteBytesFile(string path, byte[] bytes)
    {
        var fullPath = FullPath(path);
        var committed = false;
        try
        {
            EnsureParentDirectory(fullPath);
            CancellableAtomicFile.WriteAllBytesAsync(
                fullPath,
                bytes,
                overwrite: true,
                CancellationToken.None
            ).GetAwaiter().GetResult();
            committed = true;
        }
        finally
        {
            if (IsGameplayProgress(path))
                SaveDiagnostics.GameplayFile(RootPath, "write", RelativePath(path), committed ? bytes : null);
        }
        PatchHelper.Log($"[Save] Android local save write: {path} -> {fullPath} ({bytes.Length} bytes)");
        NotifyMutationCommitted(path);
    }
}
