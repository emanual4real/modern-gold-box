using Xunit;

namespace ModernGoldBox.Core.Tests;

/// <summary>pathing.pas:IsDirToward (CoK 211-243, DKK 202-239; the same in both, docs/dev/krynn/dkk/compare/pathing.md).</summary>
public sealed class GridDirectionPolicyTests
{
    private static bool Toward(int x, int y, int tx, int ty, int direction) =>
        GridDirectionPolicy.IsToward(new GridPoint(x, y), new GridPoint(tx, ty), (GridDirection)direction);

    [Fact]
    public void TargetOnStartOrNextCellAlwaysCounts()
    {
        Assert.True(Toward(5, 5, 5, 5, 2));
        Assert.True(Toward(5, 5, 6, 5, 2));
    }

    [Fact]
    public void NorthConeAcceptsCellsAheadAndRejectsBehind()
    {
        Assert.True(Toward(10, 10, 10, 3, 0));
        Assert.True(Toward(10, 10, 12, 5, 0));
        Assert.False(Toward(10, 10, 10, 15, 0));
        Assert.False(Toward(10, 10, 20, 10, 0));
    }

    [Fact]
    public void EastConeAcceptsEastward()
    {
        Assert.True(Toward(10, 10, 20, 12, 2));
        Assert.False(Toward(10, 10, 2, 10, 2));
    }

    [Fact]
    public void AnyDirectionOrCenterAlwaysCountsOnTheArena()
    {
        Assert.True(Toward(0, 0, 49, 24, 255));
        Assert.True(Toward(0, 0, 49, 24, 8));
    }

    [Fact]
    public void OffArenaIsFalse()
    {
        Assert.False(Toward(-1, 0, 3, 3, 255));
        Assert.False(Toward(0, 0, 50, 3, 255));
        Assert.False(Toward(0, 0, 3, 25, 255));
    }

    // Decision P-D1 (user, 2026-12-23): the source leaves the result unset for directions 9 to 254; the port reads False.
    [Theory]
    [InlineData(9)]
    [InlineData(100)]
    [InlineData(254)]
    public void UnsetDirectionReadsFalse(int direction) => Assert.False(Toward(5, 5, 9, 9, direction));
}
