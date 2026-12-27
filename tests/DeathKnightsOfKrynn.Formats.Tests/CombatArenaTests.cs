using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Formats;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from DKK combatst.pas:77-278 and the terrain table of gdconsts.pas:1501.
public sealed class CombatArenaTests
{
    [Fact]
    public void AnOpenMapMakesAnArenaOfFloor()
    {
        var map = new GeoMapCodec().Read(new byte[GeoMapCodec.SerializedLength]);
        // Wall type 0 is open, but a barrier of 0 is solid: the empty map is walled in.
        var arena = CombatArena.ForDungeon(new GeoDungeonArenaSource(map), 7, 7, new Minimum());

        Assert.All(Enumerable.Range(0, CombatArena.Width * CombatArena.Height), i =>
            Assert.True(CombatTerrainTable.Get(arena.ToByteArray()[i]).MovementCost > 0));
    }

    [Fact]
    public void ACellHoldsOnlyATerrainOfTheTable()
    {
        var arena = new CombatArena(new byte[CombatArena.Width * CombatArena.Height].Select(_ => (byte)23).ToArray());

        Assert.Equal(1, arena.Terrain(3, 3).MovementCost);
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.SetTerrain(0, 0, 70));
        Assert.Throws<ArgumentOutOfRangeException>(() => arena.TerrainId(50, 0));
    }

    // gdconsts.pas:1501-1560: terrain 23 is open floor (code 22), 22 a wall (code 21).
    [Theory]
    [InlineData(22, 255, 21)]
    [InlineData(23, 1, 22)]
    [InlineData(26, 2, 38)]
    [InlineData(69, 1, 37)]
    public void TheTerrainTableIsDkks(byte id, byte cost, byte code)
    {
        var terrain = CombatTerrainTable.Get(id);

        Assert.Equal(cost, terrain.MovementCost);
        Assert.Equal(code, terrain.TileId);
    }

    private sealed class Minimum : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => minimumInclusive;
    }
}
