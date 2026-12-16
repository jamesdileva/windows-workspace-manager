namespace WindowsWorkspaceManager;

/// <summary>
/// Minimal local file logger: <c>%AppData%\WindowsWorkspaceManager\logs\app.log</c>.
/// Local-only, never uploaded (docs/architecture/04). Falls back to no-op if
/// the folder is unwritable — logging must never crash the daemon.
/// </summary>
internal static class FileLogger
{
    private static readonly object Gate = new();
    private static StreamWriter? _writer;

    public static void Initialize()
    {
        try
        {
            var dir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "WindowsWorkspaceManager", "logs");
            Directory.CreateDirectory(dir);
            _writer = new StreamWriter(Path.Combine(dir, "app.log"), append: true) { AutoFlush = true };
        }
        catch
        {
            _writer = null;
        }
    }

    public static void Write(string level, string message)
    {
        var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}";
        lock (Gate)
        {
            try { _writer?.WriteLine(line); } catch { /* logging is best-effort */ }
        }
    }

    public static void Info(string message) => Write("INFO", message);

    public static void Warn(string message) => Write("WARN", message);

    public static void Error(string message, Exception? ex = null)
        => Write("ERROR", ex is null ? message : $"{message}: {ex}");
}
