using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Tabs;

/// <summary>
/// Pure drop-detection geometry for modifier-drag grouping: a dragged window
/// groups with a target when the dragged window's centre lands inside the
/// target, or at least half the dragged window overlaps it (unit-tested).
/// </summary>
public static class DropOverlap
{
    public static double OverlapFraction(WindowRect dragged, WindowRect target)
    {
        var draggedArea = (long)dragged.Width * dragged.Height;
        if (draggedArea <= 0) return 0;
        var overlapWidth = Math.Max(0, Math.Min(dragged.Right, target.Right) - Math.Max(dragged.Left, target.Left));
        var overlapHeight = Math.Max(0, Math.Min(dragged.Bottom, target.Bottom) - Math.Max(dragged.Top, target.Top));
        return (double)((long)overlapWidth * overlapHeight) / draggedArea;
    }

    public static bool ShouldGroupOnDrop(WindowRect dragged, WindowRect target)
    {
        if (dragged.Width <= 0 || dragged.Height <= 0) return false;
        var centreX = dragged.Left + dragged.Width / 2;
        var centreY = dragged.Top + dragged.Height / 2;
        var centreInside = centreX >= target.Left && centreX < target.Right
                           && centreY >= target.Top && centreY < target.Bottom;
        return centreInside || OverlapFraction(dragged, target) >= 0.5;
    }
}
