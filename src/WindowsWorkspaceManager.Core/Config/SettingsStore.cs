using System.Text.Json;

namespace WindowsWorkspaceManager.Core.Config;

/// <summary>Loads/saves <see cref="AppSettings"/> with corrupt-file fallback (docs/architecture/04).</summary>
public static class SettingsStore
{
    public static AppSettings Load(string path, Action<string>? log = null)
    {
        if (!File.Exists(path)) return new AppSettings();
        try
        {
            var settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), AtomicFile.JsonOptions);
            if (settings is null)
            {
                AtomicFile.BackupCorrupt(path, "empty content", log);
                return new AppSettings();
            }
            if (settings.SchemaVersion > AppSettings.CurrentSchemaVersion)
            {
                AtomicFile.BackupCorrupt(path, $"schema v{settings.SchemaVersion} is newer than supported v{AppSettings.CurrentSchemaVersion}", log);
                return new AppSettings();
            }
            return settings.Normalized();
        }
        catch (JsonException ex)
        {
            AtomicFile.BackupCorrupt(path, ex.Message, log);
            return new AppSettings();
        }
        catch (IOException ex)
        {
            log?.Invoke($"Could not read settings '{path}' ({ex.Message}); using defaults.");
            return new AppSettings();
        }
    }

    public static void Save(string path, AppSettings settings)
        => AtomicFile.WriteAtomic(path, JsonSerializer.Serialize(settings.Normalized(), AtomicFile.JsonOptions));
}
