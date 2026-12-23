using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatGeometryDirectionTests
{
    [Theory]
    [InlineData(20, 2, CombatFacing.North)]
    [InlineData(25, 7, CombatFacing.NorthEast)]
    [InlineData(28, 12, CombatFacing.East)]
    [InlineData(25, 17, CombatFacing.SouthEast)]
    [InlineData(20, 22, CombatFacing.South)]
    [InlineData(15, 17, CombatFacing.SouthWest)]
    [InlineData(12, 12, CombatFacing.West)]
    [InlineData(15, 7, CombatFacing.NorthWest)]
    public void DirectionUsesPascalOctants(
        int targetX,
        int targetY,
        CombatFacing expected)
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
                        CombatFacing.North,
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

    private static CombatFacing ReferenceDirection(int dx, int dy)
    {
        var absX = Math.Abs(dx);
        var absY = Math.Abs(dy);
        var steep = 618 * absX / 256;
        var shallow = 106 * absX / 256;
        if (dy <= 0 && steep <= absY)
        {
            return CombatFacing.North;
        }

        if (dy < 0 && dx > 0 &&
            steep >= absY && shallow <= absY)
        {
            return CombatFacing.NorthEast;
        }

        if (dx >= 0 && shallow >= absY)
        {
            return CombatFacing.East;
        }

        if (dy > 0 && dx > 0 &&
            steep >= absY && shallow <= absY)
        {
            return CombatFacing.SouthEast;
        }

        if (dy >= 0 && steep <= absY)
        {
            return CombatFacing.South;
        }

        if (dy > 0 && dx < 0 &&
            steep >= absY && shallow <= absY)
        {
            return CombatFacing.SouthWest;
        }

        if (dx <= 0 && shallow >= absY)
        {
            return CombatFacing.West;
        }

        return CombatFacing.NorthWest;
    }
}
