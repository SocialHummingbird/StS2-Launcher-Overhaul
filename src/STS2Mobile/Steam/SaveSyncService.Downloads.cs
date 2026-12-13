using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace STS2Mobile.Steam;

internal sealed record SaveSyncProgress(string Stage, int Completed = 0, int Total = 0, int Reused = 0)
{
    internal string Detail => Total == 0 ? $"{Stage}…" : $"{Stage} · {Completed:N0} of {Total:N0}"
        + (Reused > 0 ? $" ({Reused:N0} resumed)" : "");
}

internal sealed partial class SaveSyncService
{
    // Owned by the active sync under _syncLock, including reconnect notifications.
    private Action<SaveSyncProgress> _progress;

    private sealed class TransferProgress
    {
        private readonly object _gate = new();
        private readonly Action<SaveSyncProgress> _report;
        private SaveSyncProgress _value;

        internal TransferProgress(Action<SaveSyncProgress> report, string stage, int total)
        {
            _report = report;
            _value = new(stage, 0, total);
            if (total > 0) report?.Invoke(_value);
        }

        internal void Advance(bool resumed = false)
        {
            if (_report == null) return;
            lock (_gate)
            {
                _value = _value with { Completed = _value.Completed + 1, Reused = _value.Reused + (resumed ? 1 : 0) };
                _report(_value);
            }
        }
    }

    private async Task<CapturedSaveSet> CaptureRemoteSetAsync(
        ISaveRemote transport,
        IReadOnlyList<SteamCloudTransport.RemoteFile> remoteFiles,
        CapturedSaveSet local,
        CancellationToken cancellationToken)
    {
        var files = new Dictionary<string, CapturedFile>(StringComparer.Ordinal);
        var missing = new List<SteamCloudTransport.RemoteFile>();
        foreach (var remote in remoteFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!TryGetManagedSavePath(remote.Path, out var path)) continue;
            if (files.Count == MaxSaveFiles) throw new SaveFileLimitExceededException();
            var entry = new ManifestEntry
            {
                Path = path, Size = remote.Size, ContentHash = NormalizeRemoteHash(remote.ContentHash)
            };
            var file = remote with { Path = path };
            files.Add(path, new CapturedFile(entry, null, file));
            if (entry.ContentHash == null || entry.Size < 0) missing.Add(file);
        }

        // Without a trusted hash, a previous download cannot establish current Steam content.
        if (missing.Count > 0)
        {
            var checking = new TransferProgress(_progress, "Checking Steam files", missing.Count);
            await transport.DownloadBatchAsync(missing, async (remote, bytes, token) =>
            {
                var file = files[remote.Path];
                var actual = CreateEntry(remote.Path, bytes);
                if ((file.Entry.Size >= 0 && file.Entry.Size != actual.Size)
                    || (file.Entry.ContentHash != null && file.Entry.ContentHash != actual.ContentHash))
                    throw new InvalidDataException("Steam save changed during comparison");
                file.Entry = actual;
                if (!MatchesLocal(local, actual))
                    await StageFileAsync(file, bytes, token).ConfigureAwait(false);
                checking.Advance();
            }, cancellationToken).ConfigureAwait(false);
        }
        return new CapturedSaveSet(CreateManifest(files.Values.Select(file => file.Entry)), files);
    }

    private static bool MatchesLocal(CapturedSaveSet local, ManifestEntry entry)
        => local.Files.TryGetValue(entry.Path, out var existing) && EntriesEqual(existing.Entry, entry);

    private async Task StagePullAsync(
        ISaveRemote transport, CapturedSaveSet remote, CapturedSaveSet local, CancellationToken token)
    {
        var changed = remote.Files.Values.Where(file => !file.Staged && !MatchesLocal(local, file.Entry))
            .OrderBy(file => file.Entry.Path, StringComparer.Ordinal).ToList();
        var progress = new TransferProgress(_progress, "Downloading saves", changed.Count);
        var pending = new List<SteamCloudTransport.RemoteFile>();
        foreach (var file in changed)
        {
            token.ThrowIfCancellationRequested();
            var entry = file.Entry;
            var staged = new FileInfo(StagedPath(entry.Path));
            if (staged.Exists && staged.Length == entry.Size
                && EntriesEqual(entry, CreateEntry(entry.Path, await File.ReadAllBytesAsync(staged.FullName, token).ConfigureAwait(false))))
            {
                file.Staged = true;
                progress.Advance(resumed: true);
                continue;
            }
            pending.Add(file.Remote);
        }

        if (pending.Count > 0)
        {
            await transport.DownloadBatchAsync(pending, async (item, bytes, cancellation) =>
            {
                var file = remote.Files[item.Path];
                VerifyFile(file.Entry, bytes);
                await StageFileAsync(file, bytes, cancellation).ConfigureAwait(false);
                progress.Advance();
            }, token).ConfigureAwait(false);
        }
        if (changed.Any(file => !file.Staged))
            throw new InvalidDataException("Steam did not deliver the full set of requested saves");
        PatchHelper.Log($"[Cloud] Pull staging validated: {remote.Files.Count} files, {changed.Count - pending.Count} resumed");
    }

    private async Task StageFileAsync(CapturedFile file, byte[] bytes, CancellationToken token)
    {
        var path = StagedPath(file.Entry.Path);
        await CancellableAtomicFile.WriteAllBytesAsync(path, bytes, overwrite: true, token).ConfigureAwait(false);
        VerifyFile(file.Entry, await File.ReadAllBytesAsync(path, token).ConfigureAwait(false));
        file.Staged = true;
    }

    private static void VerifyFile(ManifestEntry expected, byte[] bytes)
    {
        if (!EntriesEqual(expected, CreateEntry(expected.Path, bytes)))
            throw new InvalidDataException("Steam save does not match the expected size and hash");
    }
}
