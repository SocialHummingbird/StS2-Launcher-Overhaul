using System;
using System.Collections.Generic;
using System.IO;
using Godot;

namespace STS2Mobile.Launcher;
internal sealed class ShaderWarmupMarker
{
    internal const int Version = 10;
    private readonly string _key;
    private readonly string _path;
    internal string StatusPath { get; }
    internal bool Interrupted { get; private set; }

    internal ShaderWarmupMarker(string directory, string identity, string renderer)
    {
        _key = string.IsNullOrWhiteSpace(identity) ? null : $"{Version}|{identity}|{renderer}";
        _path = Path.Combine(directory, LauncherStorageNames.ShaderWarmupVersion);
        StatusPath = Path.Combine(directory, LauncherStorageNames.ShaderWarmupStatus);
    }

    internal static ShaderWarmupMarker ForCurrentDevice(string identity)
        => new(OS.GetUserDataDir(), identity, $"{RenderingServer.GetCurrentRenderingDriverName()}|{RenderingServer.GetCurrentRenderingMethod()}|{RenderingServer.GetVideoAdapterName()}|{LauncherPreferences.ReadRendererMode()}");

    internal bool NeedsWarmup()
    {
        Interrupted = false;
        try
        {
            if (File.Exists(StatusPath))
            {
                var status = File.ReadAllText(StatusPath);
                Interrupted = status.Contains("Status: rendering", StringComparison.OrdinalIgnoreCase)
                    || status.Contains("Status: watchdog-warning", StringComparison.OrdinalIgnoreCase);
            }
            if (Interrupted || _key == null || !File.Exists(_path)) return true;
            var marker = File.ReadAllText(_path).Trim();
            // A budget-limited run is reusable for this configuration, without claiming it finished.
            return marker != $"complete|{_key}" && marker != $"limited|{_key}";
        }
        catch (Exception error)
        {
            PatchHelper.Log($"[ShaderWarmup] Marker check failed: {error.Message}");
            return true;
        }
    }

    internal void Record(bool limited)
    {
        if (_key == null) return;
        try
        {
            File.WriteAllText(_path, (limited ? "limited|" : "complete|") + _key);
        }
        catch (Exception error)
        {
            PatchHelper.Log($"[ShaderWarmup] Marker write failed: {error.Message}");
        }
    }

    internal static bool ShouldCheckpoint(int batchIndex) => batchIndex % 16 == 0;
}

internal sealed partial class ShaderWarmupScreen
{
    private ShaderWarmupMarker _marker;
    private readonly List<string> _deviceDiagnostics = new();

    private void WriteWarmupStatus(string status, string detail, params string[] evidence)
    {
        try
        {
            var lines = new List<string>
            {
                "StS2 Launcher shader warmup status",
                $"UTC: {DateTime.UtcNow:O}",
                $"Status: {SanitizeStatus(status)}",
                $"Detail: {SanitizeStatus(detail)}",
                $"Warmup version: {ShaderWarmupMarker.Version}",
                $"Warmup time budget seconds: {WarmupTimeBudgetSeconds}",
            };
            lines.AddRange(_deviceDiagnostics);
            foreach (var item in evidence)
                lines.Add(SanitizeStatus(item));
            File.WriteAllText(_marker.StatusPath, lines.ToArray().JoinLines());
        }
        catch (Exception ex)
        {
            PatchHelper.Log(Message.StatusMarkerWriteFailed(ex));
        }
    }

    private static string[] MergeEvidence(params string[][] groups)
    {
        var lines = new List<string>();
        foreach (var group in groups)
            lines.AddRange(group);
        return lines.ToArray();
    }

    private static string SanitizeStatus(string value) => string.IsNullOrWhiteSpace(value) ? "<none>" : value.Replace('\r', ' ').Replace('\n', ' ').Trim();
    private static void AppendDeviceDiagnostics(List<string> lines)
    {
        if (!OperatingSystem.IsAndroid())
            return;
        try
        {
            var diagnostics = AndroidGodotAppBridge.GetDeviceDiagnostics();
            if (string.IsNullOrWhiteSpace(diagnostics))
                return;
            foreach (var line in diagnostics.Split('\n'))
            {
                var clean = SanitizeStatus(line);
                if (clean != "<none>")
                    lines.Add(clean);
            }
        }
        catch (Exception ex)
        {
            lines.Add($"Device diagnostics: <unavailable:{ex.GetType().Name}>");
        }
    }

}
