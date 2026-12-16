using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Workspaces;

/// <summary>Visual bounds in JSON shape ({x,y,width,height}); converts to/from <see cref="WindowRect"/>.</summary>
public sealed record WindowBoundsDto(int X, int Y, int Width, int Height)
{
    public WindowRect ToRect() => new(X, Y, X + Width, Y + Height);

    public static WindowBoundsDto FromRect(WindowRect rect)
        => new(rect.Left, rect.Top, rect.Width, rect.Height);
}

/// <summary>
/// One captured window in a workspace (schema v1, docs/architecture/04).
/// Bounds are *visual* bounds (extended frame), with the monitor device id,
/// so restore re-applies border compensation + DPI handling per monitor.
/// </summary>
public sealed record WindowLayoutEntry
{
    public string AppName { get; init; } = string.Empty;

    /// <summary>Full exe path — or a launch URI/AppUserModelID target for UWP-hosted apps.</summary>
    public string ExecutablePath { get; init; } = string.Empty;

    public string LaunchArgs { get; init; } = string.Empty;

    /// <summary>Exact title at capture (fast path for matching).</summary>
    public string Title { get; init; } = string.Empty;

    public string TitleMatchRegex { get; init; } = string.Empty;

    /// <summary>Monitor device name, e.g. <c>\\.\DISPLAY1</c>.</summary>
    public string MonitorId { get; init; } = string.Empty;

    public WindowBoundsDto Bounds { get; init; } = new(0, 0, 0, 0);

    public bool IsPinned { get; init; }

    public bool IsGhosted { get; init; }

    /// <summary>Window lives inside ApplicationFrameHost.exe (UWP) — matching is title-based.</summary>
    public bool IsUwpHosted { get; init; }
}

/// <summary>A named workspace layout (schema v1).</summary>
public sealed record WorkspaceProfile
{
    public string WorkspaceName { get; init; } = string.Empty;

    /// <summary>Assigned restore slot label (e.g. "Ctrl+Alt+1"); informational, list order binds the slot.</summary>
    public string? Hotkey { get; init; }

    /// <summary>Opt-in only — defaults false so restore never closes unrelated windows.</summary>
    public bool CloseUnlistedWindows { get; init; }

    public List<WindowLayoutEntry> Windows { get; init; } = new();
}
