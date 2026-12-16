using Windows.Win32;

namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>Screen-space rectangle (mirrors Win32 RECT, without Win32 types in the public API).</summary>
public readonly record struct WindowRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public int X => Left;

    public int Y => Top;

    internal static WindowRect FromRect(RECT rect) => new(rect.left, rect.top, rect.right, rect.bottom);

    internal RECT ToRect() => new(Left, Top, Right, Bottom);
}
