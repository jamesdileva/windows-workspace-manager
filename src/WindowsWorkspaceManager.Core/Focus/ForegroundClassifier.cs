namespace WindowsWorkspaceManager.Core.Focus;

/// <summary>
/// Decides whether Focus Mode dimming must suspend for a foreground window
/// (docs/architecture/05: Start Menu / Alt-Tab / taskbar are never dimmed).
/// Pure logic over class name + title (unit-tested). Conservative by design:
/// suspending dimming for a shell surface is always the safe failure mode.
/// </summary>
public static class ForegroundClassifier
{
    private static readonly HashSet<string> ExcludedClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "Shell_TrayWnd",             // primary taskbar
        "Shell_SecondaryTrayWnd",    // secondary-monitor taskbar
        "Progman",                   // desktop
        "WorkerW",                   // desktop wallpaper worker panes
        "TaskbarExtendedUIFlyout",   // Win11 taskbar flyouts (clock/calendar, widgets button…)
        "XamlExplorerHostIslandWindow", // Alt-Tab switcher, widgets board, overflow islands
    };

    public static bool IsExcluded(string? className, string? title, bool isOwnProcess)
    {
        if (isOwnProcess) return true;
        if (!string.IsNullOrEmpty(className) && ExcludedClasses.Contains(className)) return true;
        // Win11 shell hosts (Start, Search, widgets, notification centre) are
        // top-level CoreWindows — titled ("Search") or not. Real UWP apps are
        // hosted in ApplicationFrameHost with class ApplicationFrameWindow,
        // so excluding top-level CoreWindow never hits a normal app window.
        // (Verified live: Win key -> CoreWindow titled "Search", SearchHost.exe.)
        if (string.Equals(className, "Windows.UI.Core.CoreWindow", StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
