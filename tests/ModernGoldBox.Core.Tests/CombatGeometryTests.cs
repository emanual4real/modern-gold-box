using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

public sealed class CombatGeometryTests
{
    [Theory]
    [InlineData(5, 5, 5, 5, GridDirection.North)]
    [InlineData(5, 5, 5, 1, GridDirection.North)]
    [InlineData(5, 5, 9, 5, GridDirection.East)]
    [InlineData(5, 5, 5, 9, GridDirection.South)]
    [InlineData(5, 5, 1, 5, GridDirection.West)]
    [InlineData(5, 5, 8, 2, GridDirection.NorthEast)]
    [InlineData(5, 5, 8, 8, GridDirection.SouthEast)]
    [InlineData(5, 5, 2, 8, GridDirection.SouthWest)]
    [InlineData(5, 5, 2, 2, GridDirection.NorthWest)]
    public void FindsTheConeHoldingTheTarget(int x1, int y1, int x2, int y2, GridDirection expected) =>
        Assert.Equal(expected, CombatGeometry.DirectionToward(x1, y1, x2, y2));

    [Fact]
    public void EveryOffsetFallsInSomeCone()
    {
        for (var dx = -20; dx <= 20; dx++)
        {
            for (var dy = -20; dy <= 20; dy++)
            {
                CombatGeometry.DirectionToward(0, 0, dx, dy);
            }
        }
    }

    [Fact]
    public void OppositeAndAngleWrapAroundTheCompass()
    {
        Assert.Equal(GridDirection.South, CombatGeometry.Opposite(GridDirection.North));
        Assert.Equal(GridDirection.North, CombatGeometry.Opposite(GridDirection.South));
        Assert.Equal(4, CombatGeometry.FacingAngle(GridDirection.North, GridDirection.South));
        Assert.Equal(1, CombatGeometry.FacingAngle(GridDirection.NorthWest, GridDirection.North));
        Assert.Equal(3, CombatGeometry.ChebyshevDistance(0, 0, 3, -2));
    }

    // gdconsts.pas:directionX and directionY.
    [Theory]
    [InlineData(GridDirection.North, 5, 4)]
    [InlineData(GridDirection.SouthEast, 6, 6)]
    [InlineData(GridDirection.West, 4, 5)]
    public void TheCellBesideOneLiesInTheDirection(GridDirection direction, int x, int y) =>
        Assert.Equal((x, y), CombatScroll.Beside(5, 5, direction));
}
