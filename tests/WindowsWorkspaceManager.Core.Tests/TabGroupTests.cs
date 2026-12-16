using WindowsWorkspaceManager.Core.Tabs;
using WindowsWorkspaceManager.Core.Windows;

namespace WindowsWorkspaceManager.Core.Tests;

public class TabGroupTests
{
    private static WindowRect Rect(int x, int y, int w, int h) => new(x, y, x + w, y + h);

    [Fact]
    public void OverlapFraction_None()
    {
        Assert.Equal(0, DropOverlap.OverlapFraction(Rect(0, 0, 100, 100), Rect(500, 500, 100, 100)));
    }

    [Fact]
    public void OverlapFraction_Full()
    {
        Assert.Equal(1.0, DropOverlap.OverlapFraction(Rect(0, 0, 100, 100), Rect(0, 0, 100, 100)));
    }

    [Fact]
    public void OverlapFraction_HalfByWidth()
    {
        Assert.Equal(0.5, DropOverlap.OverlapFraction(Rect(0, 0, 100, 100), Rect(50, 0, 100, 100)));
    }

    [Fact]
    public void ShouldGroupOnDrop_CentreInsideTarget()
    {
        // Dragged centre (250,250) inside a large target, overlap < 50%.
        Assert.True(DropOverlap.ShouldGroupOnDrop(Rect(200, 200, 100, 100), Rect(0, 0, 1000, 1000)));
    }

    [Fact]
    public void ShouldGroupOnDrop_HalfOverlapWithoutCentre()
    {
        // Dragged (0,0,100,100) right half overlaps target starting x=50;
        // centre (50,50) is NOT < target.Right-side test? centre x=50 >= 50 true.
        // Use vertical: target below, centre above target, overlap exactly half height.
        Assert.True(DropOverlap.ShouldGroupOnDrop(Rect(0, 0, 100, 100), Rect(0, 50, 100, 100)));
    }

    [Fact]
    public void ShouldGroupOnDrop_SlightOverlap_IsFalse()
    {
        Assert.False(DropOverlap.ShouldGroupOnDrop(Rect(0, 0, 100, 100), Rect(90, 90, 100, 100)));
    }

    [Fact]
    public void ShouldGroupOnDrop_EmptyDragged_IsFalse()
    {
        Assert.False(DropOverlap.ShouldGroupOnDrop(Rect(0, 0, 0, 0), Rect(0, 0, 500, 500)));
    }

    [Fact]
    public void TabGroup_AddRemoveContains()
    {
        var group = new TabGroup(1);
        Assert.True(group.Contains(1));
        Assert.Equal(1, group.Count);
        Assert.True(group.Add(2));
        Assert.False(group.Add(2)); // dedup
        Assert.False(group.Add(0));
        Assert.Equal(2, group.Count);
        Assert.True(group.Remove(1));
        Assert.False(group.Remove(99));
        Assert.Equal(1, group.Count);
    }
}
