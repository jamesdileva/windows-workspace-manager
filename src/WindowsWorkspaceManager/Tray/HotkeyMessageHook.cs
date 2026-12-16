using System.Runtime.InteropServices;

namespace WindowsWorkspaceManager.Tray;

/// <summary>
/// Subclasses the (hidden) Settings window to intercept <c>WM_HOTKEY</c>
/// messages posted by <c>RegisterHotKey</c>. Shell-owned window, hence the
/// two P/Invokes live here (feature Win32 lives in Core — AGENTS.md rule 2).
/// </summary>
public sealed class HotkeyMessageHook : IDisposable
{
    private const uint WM_HOTKEY = 0x0312;
    private static readonly nuint SubclassId = 1;

    private readonly nint _window;
    private readonly SUBCLASSPROC _proc; // rooted
    private bool _installed;

    public HotkeyMessageHook(nint window)
    {
        _window = window;
        _proc = WindowProc;
    }

    /// <summary>Arg: the hotkey id passed to <c>RegisterHotKey</c> (wParam).</summary>
    public event Action<int>? HotkeyPressed;

    public void Install()
    {
        if (_installed || _window == 0) return;
        _installed = SetWindowSubclass(_window, _proc, SubclassId, 0);
    }

    public void Dispose()
    {
        if (_installed)
        {
            _ = RemoveWindowSubclass(_window, _proc, SubclassId);
            _installed = false;
        }
    }

    private nint WindowProc(nint hwnd, uint msg, nuint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData)
    {
        if (msg == WM_HOTKEY)
        {
            HotkeyPressed?.Invoke((int)wParam);
            return 0;
        }
        return DefSubclassProc(hwnd, msg, wParam, lParam);
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SUBCLASSPROC(nint hWnd, uint uMsg, nuint wParam, nint lParam, nuint uIdSubclass, nuint dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hWnd, SUBCLASSPROC pfnSubclass, nuint uIdSubclass, nint dwRefData);

    [DllImport("comctl32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hWnd, SUBCLASSPROC pfnSubclass, nuint uIdSubclass);

    [DllImport("comctl32.dll")]
    private static extern nint DefSubclassProc(nint hWnd, uint uMsg, nuint wParam, nint lParam);
}
