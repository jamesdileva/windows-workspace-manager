using System.Runtime.InteropServices;

namespace WindowsWorkspaceManager.Core.Startup;

/// <summary>Outcome of a start-with-Windows (de)registration attempt.</summary>
public sealed record StartupRegistrationResult(bool Success, string Message);

/// <summary>
/// Run-at-logon registration via a shortcut in the per-user **Startup
/// folder** (<c>%APPDATA%\Microsoft\Windows\Start Menu\Programs\Startup</c>),
/// created only when the user toggles the setting: user-writable by design
/// (no elevation, no registry writes), visible in Task Manager → Startup
/// apps. The shortcut points at the current exe path; launch-time
/// reconciliation (App) re-creates it if the portable exe moved.
/// (Scheduled tasks were the first choice, but `schtasks /Create` returns
/// Access Denied for standard users on the test machine — Sprint 7 finding.)
/// Path helpers are pure and unit-tested; COM is touched only on
/// toggle/startup — never in the runtime loop.
/// </summary>
public static class StartupRegistration
{
    public const string ShortcutFileName = "WindowsWorkspaceManager.lnk";

    public static StartupRegistrationResult Register(string executablePath)
    {
        if (string.IsNullOrWhiteSpace(executablePath))
            return new StartupRegistrationResult(false, "No executable path available to register.");
        if (!File.Exists(executablePath))
            return new StartupRegistrationResult(false, $"Executable not found: {executablePath}");

        try
        {
            var folder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
            Directory.CreateDirectory(folder);
            var shortcutPath = BuildShortcutPath(folder);
            WriteShortcut(shortcutPath, executablePath);
            return new StartupRegistrationResult(true, $"Startup shortcut created: {shortcutPath} -> {executablePath}");
        }
        catch (Exception ex)
        {
            return new StartupRegistrationResult(false, $"Creating startup shortcut failed: {ex.Message}");
        }
    }

    public static StartupRegistrationResult Unregister()
    {
        try
        {
            var shortcutPath = BuildShortcutPath(Environment.GetFolderPath(Environment.SpecialFolder.Startup));
            if (File.Exists(shortcutPath)) File.Delete(shortcutPath);
            return new StartupRegistrationResult(true, "Startup shortcut removed.");
        }
        catch (Exception ex)
        {
            return new StartupRegistrationResult(false, $"Removing startup shortcut failed: {ex.Message}");
        }
    }

    /// <summary>True when our startup shortcut exists AND targets <paramref name="executablePath"/>.</summary>
    public static bool IsRegisteredFor(string executablePath)
    {
        var shortcutPath = BuildShortcutPath(Environment.GetFolderPath(Environment.SpecialFolder.Startup));
        if (!File.Exists(shortcutPath)) return false;
        var target = TryReadShortcutTarget(shortcutPath);
        return target is not null && PathsEqual(target, executablePath);
    }

    // ---- pure helpers (unit-tested) ----------------------------------------

    public static string BuildShortcutPath(string startupFolder)
        => Path.Combine(startupFolder, ShortcutFileName);

    /// <summary>Path equality ignoring surrounding quotes and case (shortcut targets vs env paths).</summary>
    public static bool PathsEqual(string? left, string? right)
        => string.Equals(
            left?.Trim().Trim('"'),
            right?.Trim().Trim('"'),
            StringComparison.OrdinalIgnoreCase);

    // ---- WScript.Shell COM (toggle/startup only) ----------------------------

    private static void WriteShortcut(string shortcutPath, string executablePath)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
            ?? throw new InvalidOperationException("WScript.Shell COM is unavailable.");
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            try
            {
                shortcut.TargetPath = executablePath;
                shortcut.WorkingDirectory = Path.GetDirectoryName(executablePath) ?? string.Empty;
                shortcut.Description = "Windows Workspace Manager — tray daemon";
                shortcut.Save();
            }
            finally
            {
                Marshal.ReleaseComObject(shortcut);
            }
        }
        finally
        {
            Marshal.ReleaseComObject(shell);
        }
    }

    private static string? TryReadShortcutTarget(string shortcutPath)
    {
        try
        {
            var shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType is null) return null;
            dynamic shell = Activator.CreateInstance(shellType)!;
            try
            {
                dynamic shortcut = shell.CreateShortcut(shortcutPath);
                try { return shortcut.TargetPath as string; }
                finally { Marshal.ReleaseComObject(shortcut); }
            }
            finally
            {
                Marshal.ReleaseComObject(shell);
            }
        }
        catch
        {
            return null;
        }
    }
}
