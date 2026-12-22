using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from DKK combatst.pas:305-450 (PlaceRiver, PlaceTrees, ScatterFeatures,
// BuildWildernessArena) and the terrain table of gdconsts.pas:1501.
public sealed class WildernessArenaTests
{
    private static byte At(CombatArena arena, int x, int y) => arena.TerrainId(x, y);

    [Fact]
    public void WithoutADecorFlagThereIsNoRiverAndEveryTileIsOfTheTable()
    {
        var arena = CombatArena.ForWilderness(0, new Dice(low: true));

        for (var y = 0; y < CombatArena.Height; y++)
        {
            for (var x = 0; x < CombatArena.Width; x++)
            {
                var id = At(arena, x, y);
                Assert.InRange(id, 1, CombatTerrainTable.Count);
                Assert.False(id is >= 52 and <= 61, "river tile without a river");
            }
        }
    }

    [Fact]
    public void GroundThatRollsNothingStaysOpen()
    {
        // Every d100 is 100: no tree (2 in 100) and no feature (22 in 100 at score 40).
        var arena = CombatArena.ForWilderness(0, new Dice(low: false));

        Assert.All(arena.ToByteArray(), id => Assert.Equal(69, id));
    }

    [Fact]
    public void ARiverWithoutAFordHasBanksAndImpassableWater()
    {
        // Every die is at its highest: the first column is 34 - 20 = 14, moved down to 12 so that
        // (x + 2) is a multiple of 7. The ford chance of 1 in 20 is missed (20 > 1).
        var arena = CombatArena.ForWilderness(1, new Dice(low: false));

        Assert.Equal(52, At(arena, 12, 0));
        Assert.Equal(54, At(arena, 13, 0));
        Assert.Equal(55, At(arena, 14, 0));
        Assert.Equal(55, At(arena, 15, 0));
        Assert.Equal(57, At(arena, 16, 0));
        Assert.Equal(52, At(arena, 17, 0));
        // The river drifts one column a row.
        Assert.Equal(52, At(arena, 13, 1));
        Assert.Equal(255, CombatTerrainTable.Get(At(arena, 14, 0)).MovementCost);
    }

    [Fact]
    public void AFordReplacesTheWaterAndStartsTheChanceAgain()
    {
        // Every die is 1: the first column is 29, moved down to 26; the d20 of 1 is at most the
        // chance of 1, so every row has a ford.
        var arena = CombatArena.ForWilderness(1, new Dice(low: true));

        Assert.Equal(52, At(arena, 26, 0));
        Assert.Equal(58, At(arena, 27, 0));
        Assert.Equal(59, At(arena, 28, 0));
        Assert.Equal(59, At(arena, 29, 0));
        Assert.Equal(61, At(arena, 30, 0));
        Assert.Equal(52, At(arena, 31, 0));
        Assert.Equal(52, At(arena, 27, 1));
        Assert.True(CombatTerrainTable.Get(58).IsPassable);
    }

    [Fact]
    public void ARiverRunningOffTheRightEdgeIsClipped()
    {
        // A row of the river that starts past column 49 is skipped; the tiles stop at column 49.
        var arena = CombatArena.ForWilderness(1, new Dice(low: true));

        // Column 26 + 24 = 50 on the last row: nothing is drawn there, and nothing throws.
        Assert.Equal(25, CombatArena.Height);
        Assert.InRange(At(arena, 49, 24), 1, CombatTerrainTable.Count);
    }

    // Always the lowest or the highest value of a die.
    private sealed class Dice(bool low) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => low ? minimumInclusive : maximumInclusive;
    }
}
