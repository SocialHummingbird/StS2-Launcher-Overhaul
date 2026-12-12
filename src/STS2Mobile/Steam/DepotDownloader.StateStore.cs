#nullable enable

using System;
using System.IO;
using SteamKit2;

namespace STS2Mobile.Steam;
internal sealed partial class DepotDownloader
{
    private sealed partial class DownloadStateStore
    {
        private readonly DepotDownloader _owner;
        private readonly string _stateDir;
        internal DownloadStateStore(DepotDownloader owner, string stateDir)
        {
            _owner = owner;
            _stateDir = stateDir;
        }

        internal ulong LoadManifestId(uint depotId)
        {
            var path = Path.Combine(_stateDir, $"{depotId}.id");
            if (!File.Exists(path))
                return 0;
            try
            {
                var raw = File.ReadAllText(path).Trim();
                if (ulong.TryParse(raw, out var id))
                    return id;
                Log($"Ignoring malformed cached manifest id for depot {depotId}: {raw}");
                MoveBadStateFile(path);
                return 0;
            }
            catch (Exception ex)
            {
                Log($"Could not read cached manifest id for depot {depotId}: {ex.Message}");
                return 0;
            }
        }

        internal bool ManifestChanged(DepotManifestReference depot) => LoadManifestId(depot.DepotId) != depot.ManifestId;
        internal DepotManifest? LoadManifest(uint depotId)
        {
            var path = Path.Combine(_stateDir, $"{depotId}.manifest");
            if (!File.Exists(path))
                return null;
            try
            {
                using var fs = File.OpenRead(path);
                return DepotManifest.Deserialize(fs);
            }
            catch (Exception ex)
            {
                Log($"Cached manifest for depot {depotId} could not be loaded: {ex.Message}");
                MoveBadStateFile(path);
                return null;
            }
        }

        internal void SaveManifest(DepotManifestReference depot, DepotManifest manifest)
        {
            var depotId = depot.DepotId;
            var manifestPath = Path.Combine(_stateDir, $"{depotId}.manifest");
            var manifestTempPath = manifestPath + ".tmp";
            using (var fs = File.Create(manifestTempPath))
            {
                manifest.Serialize(fs);
            }

            CommitStateFile(manifestTempPath, manifestPath);
            var idPath = Path.Combine(_stateDir, $"{depotId}.id");
            var idTempPath = idPath + ".tmp";
            File.WriteAllText(idTempPath, depot.ManifestId.ToString());
            CommitStateFile(idTempPath, idPath);
            DeleteQuietly(manifestPath + ".bad");
            DeleteQuietly(idPath + ".bad");
        }

        internal void Prepare()
        {
            Directory.CreateDirectory(_stateDir);
            CleanupTempFiles();
        }

        private void Log(string message) => _owner.Log(message);
        private void CleanupTempFiles()
        {
            try
            {
                foreach (var path in Directory.GetFiles(_stateDir, "*.tmp"))
                    DeleteQuietly(path);
            }
            catch (Exception ex)
            {
                Log($"Could not clean download state temp files: {ex.Message}");
            }
        }

        private void MoveBadStateFile(string path)
        {
            try
            {
                if (!File.Exists(path))
                    return;
                var badPath = path + ".bad";
                if (File.Exists(badPath))
                    File.Delete(badPath);
                File.Move(path, badPath);
            }
            catch (Exception ex)
            {
                Log($"Could not quarantine bad state file {Path.GetFileName(path)}: {ex.Message}");
            }
        }

        private static void CommitStateFile(string tempPath, string targetPath)
        {
            try
            {
                File.Move(tempPath, targetPath, overwrite: true);
            }
            catch (Exception ex)
            {
                DeleteQuietly(tempPath);
                throw new IOException($"Failed to commit downloader state file {Path.GetFileName(targetPath)}: {ex.Message}", ex);
            }
        }
    }
}
