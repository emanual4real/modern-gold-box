using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class WildernessArenaGeneratorTests
{
    [Fact]
    public void WildernessTerrainClassesMatchAllSourceEntries()
    {
        // gdconsts.pas:129-132 defines all 32 overland terrain classes.
        byte[] expected =
        [
            0x00, 0x18, 0x11, 0x15, 0x01, 0x01, 0x60, 0x14,
            0x08, 0x01, 0x00, 0x21, 0x71, 0x09, 0x06, 0x04,
            0x01, 0x09, 0x09, 0x08, 0x59, 0x00, 0x11, 0x11,
            0x00, 0x00, 0x01, 0x11, 0x00, 0x00, 0x20, 0x20,
        ];

        for (var terrainType = 0;
             terrainType < expected.Length;
             terrainType++)
        {
            Assert.Equal(
                expected[terrainType],
                SourceWildernessTerrainCatalog.Get(
                    (byte)terrainType));
        }
    }

    [Fact]
    public void BuildWildernessTerrainFifteenLeavesGrassWithoutFeaturesAtHighRoll()
    {
        // combatst.pas:479-497 sets source terrain 15, but high d100 results
        // decline its river/tree/scatter opportunities.
        var arena = new WildernessArenaGenerator(
            new FixedRandom(100))
            .Generate(15);

        Assert.All(
            arena.ToByteArray(),
            terrainId => Assert.Equal(23, terrainId));
    }

    [Fact]
    public void RiverUsesSourceColumnAlignmentAndFordCells()
    {
        // combatst.pas:363-401 starts at 34-5d4, aligns to a multiple of 7
        // plus 5, advances right each row, and plots two-cell fords.
        var arena = new CombatArenaState(25);
        new WildernessArenaGenerator(new FixedRandom(1))
            .PlaceRiver(arena, 0x10);

        Assert.Equal(60, arena.GetTerrainId(new(26, 0)));
        Assert.Equal(64, arena.GetTerrainId(new(27, 0)));
        Assert.Equal(60, arena.GetTerrainId(new(27, 1)));
        Assert.Equal(64, arena.GetTerrainId(new(28, 1)));
        Assert.Equal(25, arena.GetTerrainId(new(25, 0)));
    }

    [Fact]
    public void TreesUseTwoRollBranchesAndSourceCellIds()
    {
        // combatst.pas:402-428: a first passing roll enters the pair branch;
        // a failing second roll plots a 1d6 upper and 1d4 lower tree pair.
        var arena = new CombatArenaState(25);
        arena.SetTerrainId(new(0, 0), 23);
        arena.SetTerrainId(new(0, 1), 23);
        var generator = new WildernessArenaGenerator(
            new SequenceRandom(1, 11, 1, 1));

        generator.PlaceTrees(arena, 0);

        Assert.Equal(32, arena.GetTerrainId(new(0, 0)));
        Assert.Equal(38, arena.GetTerrainId(new(0, 1)));
    }

    [Theory]
    [InlineData(0x82, 55)]
    [InlineData(0x06, 48)]
    [InlineData(0x00, 48)]
    [InlineData(0x40, 58)]
    [InlineData(0x30, 58)]
    public void ScatterUsesEverySourceWeightBand(
        byte terrainClass,
        byte expectedTerrain)
    {
        // combatst.pas:433-473 has five class-weight ranges and stacked d100
        // bands. The class values select -20, 20, 50, 70, and 90 weights.
        var arena = new CombatArenaState(25);
        arena.SetTerrainId(new(5, 5), 23);
        var generator = new WildernessArenaGenerator(
            new FixedRandom(1));

        generator.ScatterFeatures(arena, terrainClass);

        Assert.Equal(
            expectedTerrain,
            arena.GetTerrainId(new(5, 5)));
    }

    [Fact]
    public void WildernessTerrainCatalogRejectsOutOfRangeType()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => SourceWildernessTerrainCatalog.Get(32));
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive)
        {
            var value = values[index++ % values.Length];
            return Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
        }
    }
}
