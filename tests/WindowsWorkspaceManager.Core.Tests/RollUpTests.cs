using WindowsWorkspaceManager.Core.RollUp;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Tests;

public class RollUpTests
{
    [Theory]
    [InlineData(96u, 34)]    // 32 @96dpi + 2 border
    [InlineData(144u, 50)]   // 150% scaling
    [InlineData(192u, 66)]   // 200% scaling
    [InlineData(0u, 34)]     // unknown DPI falls back to 96
    [InlineData(288u, 80)]   // clamped high (32*3+2=98 -> 80)
    [InlineData(48u, 24)]    // clamped low (18 -> 24)
    public void TitleBarHeightForDpi_ScalesAndClamps(uint dpi, int expected)
    {
        Assert.Equal(expected, RollUpService.TitleBarHeightForDpi(dpi));
    }

    [Fact]
    public void SyncedOriginalRect_PreservesHeightWhenWindowMovesDown()
    {
        var original = new WindowRect(257, 200, 743, 593); // 486x393
        var currentRolled = new WindowRect(357, 300, 843, 334); // moved +100,+100, rolled

        var synced = RollUpService.SyncedOriginalRect(original, currentRolled);

        Assert.Equal(new WindowRect(357, 300, 843, 693), synced);
        Assert.Equal(393, synced.Height);
    }

    [Theory]
    [InlineData(100, 100, true)]   // top-left corner inside
    [InlineData(299, 199, true)]   // bottom-right inside (exclusive)
    [InlineData(300, 150, false)]  // right edge excluded
    [InlineData(150, 200, false)]  // bottom edge excluded
    [InlineData(99, 150, false)]
    [InlineData(150, 99, false)]
    public void ContainsPoint_Edges(int x, int y, bool expected)
    {
        var rect = new WindowRect(100, 100, 300, 200);
        Assert.Equal(expected, RollUpService.ContainsPoint(rect, x, y));
    }
}
