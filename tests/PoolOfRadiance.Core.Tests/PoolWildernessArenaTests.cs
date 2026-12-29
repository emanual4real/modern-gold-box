using ModernGoldBox.Core;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Core.Tests;

// Expectations from OVL10.PAS:75-108 (ScatterRareTiles), 185-227 (BlockTerrainFlags) and 371-560 (the river and features).
public sealed class PoolWildernessArenaTests
{
    private sealed class Lowest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }

    // Overlapping ranges go to the first listed; ruins turn into plain ground when word 435 is 255.
    [Theory]
    [InlineData(0x01, false, 0x01)]
    [InlineData(0x04, false, 0x03)]
    [InlineData(0x07, false, 0x03)]
    [InlineData(0x0A, false, 0x02)]
    [InlineData(0x29, false, 0x01)]
    [InlineData(0x2A, false, 0x05)]
    [InlineData(0x7C, false, 0x08)]
    [InlineData(0xF5, false, 0x20)]
    [InlineData(0x6D, false, 0x80)]
    [InlineData(0x6D, true, 0x01)]
    [InlineData(0x00, false, 0x00)]
    public void TheSquareSaysWhatTheArenaHolds(byte block, bool ruinsGone, byte flags) =>
        Assert.Equal(flags, PoolWildernessArena.Flags(block, ruinsGone));

    [Fact]
    public void PlainGroundStaysWhereEveryRollIsHigh()
    {
        var arena = PoolWildernessArena.Build(0x01, false, 0, new Highest());

        Assert.All(arena.ToByteArray(), terrain => Assert.Equal(23, terrain));
    }

    // With every die showing 1 the river starts at column 26, a bridge is under every d20, and, as square $B2 has only kinds 4 to 6,
    // the first tall feature is kind 4: tile $27 under tile $23.
    [Fact]
    public void ARiverIsBridgedAndFeaturesStandOnTheGround()
    {
        var arena = PoolWildernessArena.Build(0xB2, false, 0, new Lowest());

        Assert.Equal((0x34, 0x35), (arena.TerrainId(26, 0), arena.TerrainId(27, 0)));
        // Row 23 reaches the last column, where only the western half fits.
        Assert.Equal((0x34, 0x35), (arena.TerrainId(27, 1), arena.TerrainId(28, 1)));
        Assert.Equal(0x34, arena.TerrainId(49, 23));
        Assert.Equal((0x23, 0x27), (arena.TerrainId(0, 0), arena.TerrainId(0, 1)));
    }
}
