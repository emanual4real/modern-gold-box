using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatArenaStateTests
{
    [Fact]
    public void SourceTerrainTableMatchesAllSixtyFiveRows()
    {
        // gdconsts.pas:488-554 defines the complete 65-row terrain table.
        byte[] movement =
        [
            255, 255, 255, 255, 1, 255, 255, 255, 1, 255, 1, 255,
            1, 255, 1, 255, 1, 255, 255, 255, 255, 255, 1, 1, 255,
            2, 1, 1, 1, 1, 1, 255, 255, 255, 255, 255, 255, 1, 1,
            1, 1, 255, 255, 1, 1, 1, 1, 2, 2, 2, 2, 2, 2, 1, 1, 1,
            1, 1, 1, 1, 4, 4, 4, 1, 1,
        ];
        byte[] clearance =
        [
            1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
            1, 1, 1, 1, 1, 1, 1, 1, 2, 1, 1, 1, 1, 1, 1, 1, 1,
            1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1,
            1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 1, 1,
        ];
        byte[] blocking =
        [
            2, 2, 2, 2, 0, 2, 2, 2, 0, 2, 0, 2, 0, 2, 0, 2, 0,
            2, 2, 2, 2, 2, 0, 0, 2, 0, 0, 0, 0, 0, 0, 2, 2, 2,
            2, 2, 2, 0, 0, 0, 0, 2, 2, 0, 0, 0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0,
        ];
        byte[] tile =
        [
            0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15,
            16, 17, 18, 19, 20, 21, 22, 23, 24, 34, 35, 36, 37, 38,
            39, 0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14,
            15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28,
            29, 30, 31, 32, 33,
        ];

        for (var terrainId = 1; terrainId <= 65; terrainId++)
        {
            var actual = SourceCombatTerrainCatalog.Get(
                (byte)terrainId);
            var index = terrainId - 1;
            Assert.Equal(
                new CombatTerrainDefinition(
                    movement[index],
                    clearance[index],
                    blocking[index],
                    tile[index]),
                actual);
        }
    }

    [Fact]
    public void ArenaRoundTripsBoundedSourceTerrainIds()
    {
        var bytes = Enumerable
            .Range(0, CombatArenaState.SerializedLength)
            .Select(index => (byte)(index % 65 + 1))
            .ToArray();
        var arena = new CombatArenaState(bytes);

        arena.SetTerrainId(new(49, 24), 31);

        var restored = new CombatArenaState(arena.ToByteArray());
        Assert.Equal(31, restored.GetTerrainId(new(49, 24)));
        Assert.Equal(bytes.Take(bytes.Length - 1),
            restored.ToByteArray().Take(bytes.Length - 1));
    }

    [Fact]
    public void ArenaMapsSourceTerrainSemantics()
    {
        var arena = new CombatArenaState();
        var position = new CombatPosition(10, 10);

        arena.SetTerrainId(position, 26);
        Assert.Equal(2, arena.GetMovementCost(position));
        Assert.Equal(2, arena.GetClearance(position));
        Assert.Equal(0, arena.GetBlockingLevel(position));

        arena.SetTerrainId(position, 25);
        Assert.Null(arena.GetMovementCost(position));
        Assert.Equal(2, arena.GetBlockingLevel(position));

        arena.SetTerrainId(position, 29);
        Assert.Equal(CombatTerrainKind.AcidPool, arena.GetTerrain(position));
        arena.SetTerrainId(position, 30);
        Assert.True(arena.IsStinkingCloud(position));
        arena.SetTerrainId(position, 31);
        Assert.Equal(CombatTerrainKind.Corpse, arena.GetTerrain(position));
    }

    [Fact]
    public void ArenaRejectsInvalidLengthAndTerrainIds()
    {
        Assert.Throws<ArgumentException>(
            () => new CombatArenaState(new byte[CombatArenaState.SerializedLength - 1]));
        Assert.Throws<ArgumentOutOfRangeException>(
            () => new CombatArenaState(0));

        var arena = new CombatArenaState();
        Assert.Throws<ArgumentOutOfRangeException>(
            () => arena.SetTerrainId(new(0, 0), 66));
    }
}
