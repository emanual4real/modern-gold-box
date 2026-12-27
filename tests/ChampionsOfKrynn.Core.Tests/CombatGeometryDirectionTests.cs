using ModernGoldBox.Core;
using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatGeometryDirectionTests
{
    [Theory]
    [InlineData(20, 2, GridDirection.North)]
    [InlineData(25, 7, GridDirection.NorthEast)]
    [InlineData(28, 12, GridDirection.East)]
    [InlineData(25, 17, GridDirection.SouthEast)]
    [InlineData(20, 22, GridDirection.South)]
    [InlineData(15, 17, GridDirection.SouthWest)]
    [InlineData(12, 12, GridDirection.West)]
    [InlineData(15, 7, GridDirection.NorthWest)]
    public void DirectionUsesPascalOctants(
        int targetX,
        int targetY,
        GridDirection expected)
    {
        Assert.Equal(
            expected,
            CombatPositionGeometry.DirectionToward(
                new(20, 12),
                new(targetX, targetY)));
    }

    [Fact]
    public void DirectionMatchesPascalPredicatesAcrossGrid()
    {
        var origin = new CombatPosition(20, 12);
        for (var dx = -20; dx <= 20; dx++)
        {
            for (var dy = -12; dy <= 12; dy++)
            {
                if (dx == 0 && dy == 0)
                {
                    Assert.Equal(
                        GridDirection.North,
                        CombatPositionGeometry.DirectionToward(
                            origin,
                            new(20, 12)));
                    continue;
                }

                var expected = ReferenceDirection(dx, dy);
                Assert.Equal(
                    expected,
                    CombatPositionGeometry.DirectionToward(
                        origin,
                        new(20 + dx, 12 + dy)));
            }
        }
    }

    private static GridDirection ReferenceDirection(int dx, int dy)
    {
        var absX = Math.Abs(dx);
        var absY = Math.Abs(dy);
        var steep = 618 * absX / 256;
        var shallow = 106 * absX / 256;
        if (dy <= 0 && steep <= absY)
        {
            return GridDirection.North;
        }

        if (dy < 0 && dx > 0 &&
            steep >= absY && shallow <= absY)
        {
            return GridDirection.NorthEast;
        }

        if (dx >= 0 && shallow >= absY)
        {
            return GridDirection.East;
        }

        if (dy > 0 && dx > 0 &&
            steep >= absY && shallow <= absY)
        {
            return GridDirection.SouthEast;
        }

        if (dy >= 0 && steep <= absY)
        {
            return GridDirection.South;
        }

        if (dy > 0 && dx < 0 &&
            steep >= absY && shallow <= absY)
        {
            return GridDirection.SouthWest;
        }

        if (dx <= 0 && shallow >= absY)
        {
            return GridDirection.West;
        }

        return GridDirection.NorthWest;
    }
}
