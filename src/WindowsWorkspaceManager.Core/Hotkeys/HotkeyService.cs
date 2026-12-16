using Windows.Win32;

namespace WindowsWorkspaceManager.Core.Hotkeys;

/// <summary>
/// Thin wrapper over <c>RegisterHotKey</c> for one host window. Registration
/// failure (e.g. chord already taken by another app) is reported by returning
/// <c>false</c> — the UI surfaces it instead of failing silently (R11).
/// <c>MOD_NOREPEAT</c> is always added so holding the chord fires once.
/// </summary>
public sealed class HotkeyService : IDisposable
{
    private readonly nint _hostWindow;
    private readonly List<int> _registeredIds = new();

    public HotkeyService(nint hostWindow)
    {
        _hostWindow = hostWindow;
    }

    /// <param name="id">Caller-chosen id echoed back as <c>WM_HOTKEY</c> wParam.</param>
    public bool TryRegister(int id, HotkeyChord chord)
    {
        var modifiers = (HOT_KEY_MODIFIERS)(uint)chord.Modifiers | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        var ok = PInvoke.RegisterHotKey(new HWND(_hostWindow), id, modifiers, chord.VirtualKeyCode).Value != 0;
        if (ok) _registeredIds.Add(id);
        return ok;
    }

    public void UnregisterAll()
    {
        foreach (var id in _registeredIds)
        {
            _ = PInvoke.UnregisterHotKey(new HWND(_hostWindow), id);
        }
        _registeredIds.Clear();
    }

    public void Dispose() => UnregisterAll();
}
