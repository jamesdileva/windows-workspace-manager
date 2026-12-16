using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Monitors;

/// <summary>One physical monitor: device name (stable profile identity, e.g. <c>\\.\DISPLAY1</c>), full bounds, work area.</summary>
public sealed record MonitorInfo(string DeviceName, WindowRect Bounds, WindowRect WorkArea, bool IsPrimary);
