using Windows.Win32;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>Live modifier-key state for drag detection (sampled on tracker events, never polled).</summary>
public static class InputState
{
    private const int VK_CONTROL = 0x11;
    private const int VK_MENU = 0x12; // Alt

    public static bool IsControlOrAltDown()
        => IsDown(VK_CONTROL) || IsDown(VK_MENU);

    private static bool IsDown(int virtualKey)
        => (PInvoke.GetAsyncKeyState(virtualKey) & unchecked((short)0x8000)) != 0;
}
