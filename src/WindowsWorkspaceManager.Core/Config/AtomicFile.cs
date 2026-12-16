using System.Text.Json;
using System.Text.Json.Serialization;

namespace WindowsWorkspaceManager.Core.Config;

/// <summary>
/// Shared JSON persistence helpers (docs/architecture/04): atomic writes
/// (temp file + replace in same folder) and corrupt-file recovery
/// (original preserved as <c>.bak</c>, caller falls back to defaults —
/// user data is never silently wiped).
/// </summary>
internal static class AtomicFile
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    internal static void WriteAtomic(string path, string contents)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
        var tempPath = path + ".tmp";
        File.WriteAllText(tempPath, contents);
        File.Move(tempPath, path, overwrite: true);
    }

    internal static void BackupCorrupt(string path, string reason, Action<string>? log)
    {
        try
        {
            if (File.Exists(path)) File.Copy(path, path + ".bak", overwrite: true);
        }
        catch (Exception ex)
        {
            log?.Invoke($"Could not back up corrupt config '{path}': {ex.Message}");
        }
        log?.Invoke($"Recovered from corrupt config '{path}' ({reason}); original saved as .bak, using defaults.");
    }
}
