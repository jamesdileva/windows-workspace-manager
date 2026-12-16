using Windows.Win32;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Pinning;

/// <summary>
/// Ghost mode: layered + translucent + click-through (<c>WS_EX_LAYERED |
/// WS_EX_TRANSPARENT</c>, alpha via <c>SetLayeredWindowAttributes(LWA_ALPHA)</c>).
/// The window's original ex-style is remembered and restored exactly on
/// untoggle — including on app exit via <see cref="RestoreAll"/>.
/// Note: some hardware-accelerated/Electron windows may ignore layered alpha;
/// that is an OS/app limitation, surfaced by the manual matrix, not hidden.
/// </summary>
public sealed class GhostService
{
    private const int WS_EX_TRANSPARENT = 0x00000020;
    private const int WS_EX_LAYERED = 0x00080000;

    private readonly Dictionary<nint, nint> _originalExStyles = new();

    public byte DefaultAlpha { get; set; } = 128; // ~50%

    public bool IsGhosted(nint handle) => _originalExStyles.ContainsKey(handle);

    public IReadOnlyCollection<nint> GhostedWindows => _originalExStyles.Keys.ToArray();

    /// <summary>Toggle ghost; returns the resulting ghosted state.</summary>
    public bool Toggle(nint handle)
    {
        if (IsGhosted(handle))
        {
            Restore(handle);
            return false;
        }
        return Apply(handle, DefaultAlpha);
    }

    public bool Apply(nint handle, byte alpha)
    {
        if (handle == 0 || _originalExStyles.ContainsKey(handle) || !WindowQueries.IsWindow(handle)) return false;
        var hwnd = new HWND(handle);
        var original = PInvoke.GetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        var ghosted = original | WS_EX_LAYERED | WS_EX_TRANSPARENT;
        _ = PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, ghosted);
        if (PInvoke.SetLayeredWindowAttributes(hwnd, new COLORREF(0), alpha, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA).Value == 0)
        {
            _ = PInvoke.SetWindowLongPtr(hwnd, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, original);
            return false;
        }
        _originalExStyles[handle] = original;
        return true;
    }

    public bool Restore(nint handle)
    {
        if (!_originalExStyles.Remove(handle, out var original)) return false;
        if (WindowQueries.IsWindow(handle))
        {
            _ = PInvoke.SetWindowLongPtr(new HWND(handle), WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE, original);
        }
        return true;
    }

    /// <summary>Restore every ghosted window (app exit / unpin). Destroyed windows are simply forgotten.</summary>
    public void RestoreAll()
    {
        foreach (var handle in _originalExStyles.Keys.ToArray()) Restore(handle);
    }
}
