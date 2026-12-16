using System.Text.RegularExpressions;
using Windows.Win32;
using Windows.Win32.Graphics.Dwm;
using WindowsWorkspaceManager.Core.Focus;
using WindowsWorkspaceManager.Core.Monitors;
using WindowsWorkspaceManager.Core.Workspaces;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>
/// Live top-level window enumeration for capture/restore snapshots.
/// Filters (docs/architecture/03): visible only, no tool windows, no
/// cloaked UWP backgrounds, no own-process or shell windows, must have a
/// title (untitled windows cannot be matched reliably on restore).
/// </summary>
public static class WindowEnumerator
{
    private const int WS_EX_TOOLWINDOW = 0x00000080;

    public static List<WindowInfo> EnumerateTopLevelWindows()
    {
        var handles = new List<nint>();
        unsafe
        {
            WNDENUMPROC callback = (hwnd, _) =>
            {
                handles.Add((nint)hwnd.Value);
                return new BOOL(1);
            };
            _ = PInvoke.EnumWindows(callback, 0);
        }

        var ownProcessId = (uint)Environment.ProcessId;
        var result = new List<WindowInfo>();
        foreach (var handle in handles)
        {
            if (!WindowQueries.IsWindowVisibleSafe(handle)) continue;
            var exStyle = PInvoke.GetWindowLongPtr(WindowQueries.ToHwnd(handle), WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
            if ((exStyle & WS_EX_TOOLWINDOW) != 0) continue;
            if (IsCloaked(handle)) continue;

            var info = WindowQueries.GetWindowInfo(handle);
            if (info is null) continue;
            if (info.ProcessId == ownProcessId) continue;
            if (string.IsNullOrEmpty(info.Title)) continue;
            if (ForegroundClassifier.IsExcluded(info.ClassName, info.Title, isOwnProcess: false)) continue;
            result.Add(info);
        }
        return result;
    }

    /// <summary>Capture the current desktop as layout entries (visual bounds + monitor + pin/ghost state).</summary>
    public static List<WindowLayoutEntry> CaptureEntries(IReadOnlyCollection<nint> pinnedHandles, IReadOnlyCollection<nint> ghostedHandles)
    {
        var entries = new List<WindowLayoutEntry>();
        foreach (var info in EnumerateTopLevelWindows())
        {
            // Minimized windows report off-screen placeholder bounds
            // (-32000-ish); capturing them would restore tiny offscreen
            // windows. They can still be *matched* on restore (candidates
            // include them) — only capture skips them.
            if (WindowQueries.IsIconic(info.Handle)) continue;
            if (!WindowQueries.TryGetExtendedFrameBounds(info.Handle, out var visual)
                && !WindowQueries.TryGetWindowRect(info.Handle, out visual))
            {
                continue;
            }

            var isFrameHost = LaunchHints.IsApplicationFrameHost(info.ProcessImagePath);
            var executablePath = info.ProcessImagePath;
            if (isFrameHost)
            {
                // Relaunching ApplicationFrameHost.exe does nothing; store the
                // UWP launch target (URI/wt.exe) or a marker when unknown.
                executablePath = LaunchHints.LaunchTargetForUwpTitle(info.Title)
                                 ?? LaunchHints.ApplicationFrameHostFileName;
            }

            entries.Add(new WindowLayoutEntry
            {
                AppName = string.IsNullOrEmpty(info.ProcessImagePath)
                    ? info.ClassName
                    : LaunchHints.FileNameOf(info.ProcessImagePath),
                ExecutablePath = executablePath,
                LaunchArgs = isFrameHost ? string.Empty : LaunchHints.ArgumentsForExecutable(info.ProcessImagePath),
                Title = info.Title,
                TitleMatchRegex = ".*" + Regex.Escape(info.Title) + ".*",
                MonitorId = MonitorQueries.GetMonitorDeviceNameForWindow(info.Handle) ?? string.Empty,
                Bounds = WindowBoundsDto.FromRect(visual),
                IsPinned = pinnedHandles.Contains(info.Handle),
                IsGhosted = ghostedHandles.Contains(info.Handle),
                IsUwpHosted = isFrameHost,
            });
        }
        return entries;
    }

    private static bool IsCloaked(nint handle)
    {
        Span<byte> buffer = stackalloc byte[4];
        var hr = PInvoke.DwmGetWindowAttribute(
            WindowQueries.ToHwnd(handle), DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, buffer);
        return hr.Value >= 0 && System.Buffers.Binary.BinaryPrimitives.ReadUInt32LittleEndian(buffer) != 0;
    }
}
