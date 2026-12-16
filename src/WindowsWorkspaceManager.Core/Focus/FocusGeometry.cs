using WindowsWorkspaceManager.Core.Monitors;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Focus;

/// <summary>Pure geometry/selection helpers for Focus Mode (unit-tested, no Win32).</summary>
public static class FocusGeometry
{
    /// <summary>Union of all monitor bounds (the virtual screen). Empty input → empty rect.</summary>
    public static WindowRect VirtualScreenBounds(IEnumerable<WindowRect> bounds)
    {
        var list = bounds.ToList();
        if (list.Count == 0) return new WindowRect(0, 0, 0, 0);
        return new WindowRect(
            list.Min(b => b.Left),
            list.Min(b => b.Top),
            list.Max(b => b.Right),
            list.Max(b => b.Bottom));
    }

    /// <summary>Monitors to dim in per-monitor mode: every monitor except the active one.</summary>
    public static IReadOnlyList<MonitorInfo> MonitorsToDim(IReadOnlyList<MonitorInfo> monitors, string? activeDeviceName)
        => monitors.Where(m => !string.Equals(m.DeviceName, activeDeviceName, StringComparison.OrdinalIgnoreCase)).ToArray();

    /// <summary>
    /// Intermediate alpha values for a fade from <paramref name="from"/> to
    /// <paramref name="to"/> in <paramref name="steps"/> equal steps
    /// (excludes the starting value, includes the target).
    /// </summary>
    public static IReadOnlyList<byte> FadeAlphaSteps(byte from, byte to, int steps)
    {
        if (steps <= 0) return new[] { to };
        var result = new byte[steps];
        for (var i = 1; i <= steps; i++)
        {
            result[i - 1] = (byte)Math.Round(from + (to - from) * (i / (double)steps));
        }
        return result;
    }
}
