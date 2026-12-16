namespace WindowsWorkspaceManager.Core.Windows;

/// <summary>
/// Invisible-border compensation (blueprint §2, docs/architecture/03 rule 1).
/// Windows 10/11 adds ~7 invisible resize pixels on the left/right/bottom edges:
/// <c>GetWindowRect</c> includes them, <c>DWMWA_EXTENDED_FRAME_BOUNDS</c> does not.
/// The delta between the two rects is what <c>SetWindowPos</c> must add so a
/// window placed at its *visual* bounds sits flush with zero gaps.
/// Pure logic — unit-tested, no Win32 calls.
/// </summary>
public readonly record struct BorderCompensation(int Left, int Top, int Right, int Bottom)
{
    public static BorderCompensation Zero => new(0, 0, 0, 0);

    public static BorderCompensation Compute(WindowRect windowRect, WindowRect extendedFrameBounds)
        => new(
            extendedFrameBounds.Left - windowRect.Left,
            extendedFrameBounds.Top - windowRect.Top,
            extendedFrameBounds.Right - windowRect.Right,
            extendedFrameBounds.Bottom - windowRect.Bottom);

    /// <summary>
    /// Expand a desired visual rect into the rect to pass to <c>SetWindowPos</c>.
    /// Subtraction on every edge: left/top deltas are typically positive
    /// (extended frame starts inside the window rect) while right/bottom
    /// deltas are negative — subtracting either sign grows the rect outward.
    /// </summary>
    public WindowRect AdjustForSetWindowPos(WindowRect visualBounds)
        => new(
            visualBounds.Left - Left,
            visualBounds.Top - Top,
            visualBounds.Right - Right,
            visualBounds.Bottom - Bottom);
}
