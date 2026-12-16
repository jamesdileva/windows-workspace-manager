using System.Runtime.InteropServices;
using Windows.Win32;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Monitors;

/// <summary>
/// Monitor enumeration via <c>EnumDisplayMonitors</c>/<c>GetMonitorInfo(W)</c>.
/// CsWin32 generates <c>GetMonitorInfo</c> against the base MONITORINFO;
/// we pass a pinned MONITORINFOEXW (cbSize set) so the device name lands in
/// the trailing buffer, then read it back — the standard documented pattern.
/// </summary>
public static class MonitorQueries
{
    private const uint MONITORINFOF_PRIMARY = 0x00000001;

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct MonitorInfoExW
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
        public fixed char szDevice[32];
    }

    public static IReadOnlyList<MonitorInfo> All()
    {
        var result = new List<MonitorInfo>();
        unsafe
        {
            // MONITORENUMPROC is an unsafe delegate (RECT* param) — creation
            // must be inside an unsafe context.
            MONITORENUMPROC callback = (hMonitor, _, _, _) =>
            {
                if (TryGetMonitorInfo(hMonitor, out var info)) result.Add(info);
                return new BOOL(1);
            };
            _ = PInvoke.EnumDisplayMonitors(default(HDC), null, callback, 0);
        }
        return result;
    }

    /// <summary>Device name of the monitor containing most of the window (nearest fallback).</summary>
    public static string? GetMonitorDeviceNameForWindow(nint hwnd)
    {
        var monitor = PInvoke.MonitorFromWindow(WindowQueries.ToHwnd(hwnd), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        return TryGetMonitorInfo(monitor, out var info) ? info.DeviceName : null;
    }

    private static unsafe bool TryGetMonitorInfo(HMONITOR hMonitor, out MonitorInfo info)
    {
        info = null!;
        var ex = new MonitorInfoExW { cbSize = (uint)Marshal.SizeOf<MonitorInfoExW>() };
        if (PInvoke.GetMonitorInfo(hMonitor, (MONITORINFO*)&ex).Value == 0) return false;

        var deviceName = new Span<char>(ex.szDevice, 32);
        var nul = deviceName.IndexOf('\0');
        if (nul >= 0) deviceName = deviceName[..nul];

        info = new MonitorInfo(
            DeviceName: deviceName.ToString(),
            Bounds: WindowRect.FromRect(ex.rcMonitor),
            WorkArea: WindowRect.FromRect(ex.rcWork),
            IsPrimary: (ex.dwFlags & MONITORINFOF_PRIMARY) != 0);
        return true;
    }
}
