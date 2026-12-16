using System.Text.Json;
using WindowsWorkspaceManager.Core.Config;

namespace WindowsWorkspaceManager.Core.Workspaces;

/// <summary>
/// Persists workspace profiles to <c>profiles.json</c> as an envelope
/// <c>{ schemaVersion, workspaces: [...] }</c> (per-workspace shape follows
/// docs/architecture/04). Atomic writes; corrupt files are backed up to
/// <c>.bak</c> and load as empty (docs/architecture/04 migration rules).
/// </summary>
public static class ProfileStore
{
    public const int CurrentSchemaVersion = 1;

    private sealed record ProfilesFile
    {
        public int SchemaVersion { get; init; } = CurrentSchemaVersion;

        public List<WorkspaceProfile> Workspaces { get; init; } = new();
    }

    public static List<WorkspaceProfile> Load(string path, Action<string>? log = null)
    {
        if (!File.Exists(path)) return new List<WorkspaceProfile>();
        try
        {
            var file = JsonSerializer.Deserialize<ProfilesFile>(File.ReadAllText(path), AtomicFile.JsonOptions);
            if (file is null)
            {
                AtomicFile.BackupCorrupt(path, "empty content", log);
                return new List<WorkspaceProfile>();
            }
            if (file.SchemaVersion > CurrentSchemaVersion)
            {
                AtomicFile.BackupCorrupt(path, $"schema v{file.SchemaVersion} is newer than supported v{CurrentSchemaVersion}", log);
                return new List<WorkspaceProfile>();
            }
            // v0/missing -> treated as v1 (only version shipped so far).
            return file.Workspaces ?? new List<WorkspaceProfile>();
        }
        catch (JsonException ex)
        {
            AtomicFile.BackupCorrupt(path, ex.Message, log);
            return new List<WorkspaceProfile>();
        }
        catch (IOException ex)
        {
            log?.Invoke($"Could not read profiles '{path}' ({ex.Message}); starting with none.");
            return new List<WorkspaceProfile>();
        }
    }

    public static void Save(string path, IReadOnlyList<WorkspaceProfile> profiles)
    {
        var file = new ProfilesFile { Workspaces = profiles.ToList() };
        AtomicFile.WriteAtomic(path, JsonSerializer.Serialize(file, AtomicFile.JsonOptions));
    }
}
