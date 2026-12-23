using Krynn.Core.Combat;

namespace Krynn.Core.Tests;

public sealed class CombatGeometryTests
{
    [Theory]
    [InlineData(5, 5, 5, 5, CombatFacing.North)]
    [InlineData(5, 5, 5, 1, CombatFacing.North)]
    [InlineData(5, 5, 9, 5, CombatFacing.East)]
    [InlineData(5, 5, 5, 9, CombatFacing.South)]
    [InlineData(5, 5, 1, 5, CombatFacing.West)]
    [InlineData(5, 5, 8, 2, CombatFacing.NorthEast)]
    [InlineData(5, 5, 8, 8, CombatFacing.SouthEast)]
    [InlineData(5, 5, 2, 8, CombatFacing.SouthWest)]
    [InlineData(5, 5, 2, 2, CombatFacing.NorthWest)]
    public void FindsTheConeHoldingTheTarget(int x1, int y1, int x2, int y2, CombatFacing expected) =>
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
        Assert.Equal(CombatFacing.South, CombatGeometry.Opposite(CombatFacing.North));
        Assert.Equal(CombatFacing.North, CombatGeometry.Opposite(CombatFacing.South));
        Assert.Equal(4, CombatGeometry.FacingAngle(CombatFacing.North, CombatFacing.South));
        Assert.Equal(1, CombatGeometry.FacingAngle(CombatFacing.NorthWest, CombatFacing.North));
        Assert.Equal(3, CombatGeometry.ChebyshevDistance(0, 0, 3, -2));
    }
}
