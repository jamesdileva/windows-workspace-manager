using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Tests;

public class BorderCompensationTests
{
    // Typical Win10/11 window: GetWindowRect includes ~7px invisible borders
    // on left/right/bottom; DWM extended frame bounds are the visual rect.
    private static readonly WindowRect WindowRect = new(93, 100, 1107, 907);
    private static readonly WindowRect ExtendedFrame = new(100, 100, 1100, 900);

    [Fact]
    public void Compute_DerivesInvisibleBorderDelta()
    {
        var compensation = BorderCompensation.Compute(WindowRect, ExtendedFrame);

        Assert.Equal(7, compensation.Left);
        Assert.Equal(0, compensation.Top);
        Assert.Equal(-7, compensation.Right);
        Assert.Equal(-7, compensation.Bottom);
    }

    [Fact]
    public void AdjustForSetWindowPos_ExpandsVisualBoundsByDelta()
    {
        var compensation = BorderCompensation.Compute(WindowRect, ExtendedFrame);
        var visual = new WindowRect(0, 0, 1280, 1400);

        var adjusted = compensation.AdjustForSetWindowPos(visual);

        // SetWindowPos with this rect lands the *visual* edge exactly at (0,0)-(1280,1400).
        Assert.Equal(new WindowRect(-7, 0, 1287, 1407), adjusted);
    }

    [Fact]
    public void ZeroCompensation_LeavesRectUnchanged()
    {
        var visual = new WindowRect(10, 20, 410, 320);
        Assert.Equal(visual, BorderCompensation.Zero.AdjustForSetWindowPos(visual));
    }

    [Fact]
    public void Compute_IdenticalRects_IsZero()
    {
        var rect = new WindowRect(5, 5, 505, 305);
        Assert.Equal(BorderCompensation.Zero, BorderCompensation.Compute(rect, rect));
    }
}
