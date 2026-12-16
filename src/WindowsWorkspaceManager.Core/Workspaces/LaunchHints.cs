namespace WindowsWorkspaceManager.Core.Workspaces;

/// <summary>
/// Known launch behaviour per executable (blueprint §2 pitfalls):
/// Electron/Chromium apps launched plainly reuse the running instance —
/// <c>--new-window</c> gets a fresh window for restore to place; UWP apps
/// hosted in ApplicationFrameHost.exe are launched by URI/AppUserModelID
/// target instead of the host exe. Pure logic (unit-tested).
/// </summary>
public static class LaunchHints
{
    public const string ApplicationFrameHostFileName = "ApplicationFrameHost.exe";

    /// <summary>Extra launch arguments for a (re)launch of this exe path, or "" for none.</summary>
    public static string ArgumentsForExecutable(string? executablePath)
    {
        var file = FileNameOf(executablePath);
        return file.ToLowerInvariant() switch
        {
            "code.exe" => "--new-window",
            "chrome.exe" => "--new-window",
            "msedge.exe" => "--new-window",
            _ => string.Empty,
        };
    }

    /// <summary>
    /// Launch target (exe or URI) for a UWP-hosted window identified only by
    /// its title, or null if unknown (caller falls back to the host exe,
    /// which is a no-op launch — matching will simply time out honestly).
    /// </summary>
    public static string? LaunchTargetForUwpTitle(string? title)
    {
        if (string.IsNullOrWhiteSpace(title)) return null;
        if (title.Contains("Calculator", StringComparison.OrdinalIgnoreCase)) return "calculator://";
        if (string.Equals(title.Trim(), "Settings", StringComparison.OrdinalIgnoreCase)) return "ms-settings:";
        if (title.Contains("Windows Terminal", StringComparison.OrdinalIgnoreCase)) return "wt.exe";
        return null;
    }

    public static bool IsApplicationFrameHost(string? executablePath)
        => string.Equals(FileNameOf(executablePath), ApplicationFrameHostFileName, StringComparison.OrdinalIgnoreCase);

    internal static string FileNameOf(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;
        var trimmed = path.Trim().TrimEnd('\\', '/');
        var idx = trimmed.LastIndexOfAny(new[] { '\\', '/' });
        return idx >= 0 ? trimmed[(idx + 1)..] : trimmed;
    }
}
