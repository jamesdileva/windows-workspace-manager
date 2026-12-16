using Windows.Win32;
using System.Runtime.InteropServices;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>Display info for one top-level window (Settings list, logging).</summary>
public sealed record WindowInfo(nint Handle, string Title, string ClassName, uint ProcessId, string ProcessImagePath);

/// <summary>
/// Read-only Win32 queries about a window. This is the only place (besides the
/// feature services) that converts between <see cref="nint"/> handles (public
/// API) and CsWin32's <see cref="HWND"/> wrapper (internal).
/// </summary>
public static class WindowQueries
{
    internal static HWND ToHwnd(nint handle) => new(handle);

    internal static unsafe nint FromHwnd(HWND hwnd) => (nint)hwnd.Value;

    public static nint GetForegroundWindowHandle() => FromHwnd(PInvoke.GetForegroundWindow());

    public static bool IsWindow(nint handle)
        => handle != 0 && PInvoke.IsWindow(ToHwnd(handle)).Value != 0;

    public static bool IsWindowVisibleSafe(nint handle)
        => handle != 0 && PInvoke.IsWindowVisible(ToHwnd(handle)).Value != 0;

    public static bool IsIconic(nint handle)
        => handle != 0 && PInvoke.IsIconic(ToHwnd(handle)).Value != 0;

    public static bool IsZoomed(nint handle)
        => handle != 0 && PInvoke.IsZoomed(ToHwnd(handle)).Value != 0;

    public static uint GetDpiForWindow(nint handle)
        => handle == 0 ? 0 : PInvoke.GetDpiForWindow(ToHwnd(handle));

    /// <summary>Current cursor position, or (-1,-1) on failure (peek hover checks).</summary>
    public static (int X, int Y) GetCursorPosition()
    {
        var point = new System.Drawing.Point();
        unsafe
        {
            return PInvoke.GetCursorPos(&point).Value != 0 ? (point.X, point.Y) : (-1, -1);
        }
    }

    /// <summary>
    /// Root owner of a window (its top-level owner, itself if unowned).
    /// Dim/spotlight layers sit behind this window so owned popups, dialogs
    /// and menus stay above the dim (docs/architecture/03, R7).
    /// </summary>
    public static nint GetRootOwner(nint handle)
    {
        if (handle == 0) return 0;
        var root = PInvoke.GetAncestor(ToHwnd(handle), GET_ANCESTOR_FLAGS.GA_ROOTOWNER);
        return root.IsNull ? handle : FromHwnd(root);
    }

    public static bool TryGetExtendedFrameBounds(nint handle, out WindowRect bounds)
    {
        bounds = default;
        Span<byte> buffer = stackalloc byte[Marshal.SizeOf<RECT>()];
        var hr = PInvoke.DwmGetWindowAttribute(ToHwnd(handle), DWMWINDOWATTRIBUTE.DWMWA_EXTENDED_FRAME_BOUNDS, buffer);
        if (hr.Value < 0) return false;
        bounds = WindowRect.FromRect(MemoryMarshal.Read<RECT>(buffer));
        return true;
    }

    public static bool TryGetWindowRect(nint handle, out WindowRect bounds)
    {
        bounds = default;
        unsafe
        {
            var rect = new RECT();
            if (PInvoke.GetWindowRect(ToHwnd(handle), &rect).Value == 0) return false;
            bounds = WindowRect.FromRect(rect);
            return true;
        }
    }

    public static WindowInfo? GetWindowInfo(nint handle)
    {
        if (!IsWindow(handle)) return null;
        var hwnd = ToHwnd(handle);
        var processId = GetProcessId(handle);
        return new WindowInfo(
            handle,
            GetText(hwnd, PInvoke.GetWindowTextLength(hwnd)),
            GetText(hwnd, 256, className: true),
            processId,
            GetProcessImagePath(processId));
    }

    public static uint GetProcessId(nint handle)
    {
        unsafe
        {
            uint pid = 0;
            _ = PInvoke.GetWindowThreadProcessId(ToHwnd(handle), &pid);
            return pid;
        }
    }

    private static string GetProcessImagePath(uint processId)
    {
        if (processId == 0) return string.Empty;
        var handle = PInvoke.OpenProcess(PROCESS_ACCESS_RIGHTS.PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
        if (handle.IsNull) return string.Empty;
        try
        {
            var buffer = new char[1024];
            uint size = (uint)buffer.Length;
            unsafe
            {
                fixed (char* p = buffer)
                {
                    if (PInvoke.QueryFullProcessImageName(handle, PROCESS_NAME_FORMAT.PROCESS_NAME_WIN32, new PWSTR(p), &size).Value == 0)
                        return string.Empty;
                }
            }
            return new string(buffer, 0, (int)size);
        }
        finally
        {
            _ = PInvoke.CloseHandle(handle);
        }
    }

    private static string GetText(HWND hwnd, int maxLength, bool className = false)
    {
        if (maxLength <= 0) return string.Empty;
        var buffer = new char[maxLength + 1];
        int copied;
        unsafe
        {
            fixed (char* p = buffer)
            {
                copied = className
                    ? PInvoke.GetClassName(hwnd, new PWSTR(p), buffer.Length)
                    : PInvoke.GetWindowText(hwnd, new PWSTR(p), buffer.Length);
            }
        }
        return copied > 0 ? new string(buffer, 0, copied) : string.Empty;
    }
}
