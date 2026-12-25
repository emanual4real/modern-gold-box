using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatArenaContentsTests
{
    // cbtmap.pas:249-258 GetArenaContents: off the 0..49 x 0..24 arena
    // both outputs are 0 (lines 255-256). Whole boundary: each edge just
    // outside and just inside.
    [Theory]
    [InlineData(-1, 0, false)]
    [InlineData(0, -1, false)]
    [InlineData(50, 0, false)]
    [InlineData(0, 25, false)]
    [InlineData(-1, 24, false)]
    [InlineData(49, 25, false)]
    [InlineData(0, 0, true)]
    [InlineData(49, 0, true)]
    [InlineData(0, 24, true)]
    [InlineData(49, 24, true)]
    public void OffTheArenaIsTerrainZeroAndNoCreature(
        int x,
        int y,
        bool onArena)
    {
        var bystander = Bystander();
        var session = Session([bystander], new CombatArenaState(26));

        var contents = session.GetArenaContents(x, y);

        Assert.Equal((x, y) == (49, 24) ? bystander : null, contents.Occupant);
        Assert.Equal(onArena ? (byte)26 : (byte)0, contents.TerrainId);
    }

    // Line 252: terrainIndex is arena^.cells[y, x] unchanged, for every
    // source terrain ID 1-65.
    [Fact]
    public void ReportsTheRawTerrainIdOfEveryCatalogEntry()
    {
        var arena = new CombatArenaState(23);
        var session = Session([Bystander()], arena);
        for (byte terrainId = 1; terrainId <= 65; terrainId++)
        {
            arena.SetTerrainId(new(20, 12), terrainId);

            Assert.Equal(terrainId, session.GetArenaContents(20, 12).TerrainId);
        }
    }

    // Line 253 with BuildArenaArrays (lines 238-242): every tile of a
    // large icon reports its creature, alongside the cell's terrain.
    [Fact]
    public void ReportsTheCreatureOnEveryTileOfItsIcon()
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(11, 11), 26);
        var large = CombatCreatureGridTests.Creature(1, new(10, 10), 4);
        var session = Session([large], arena);

        Assert.Equal(new CombatArenaContents(large, 23), session.GetArenaContents(10, 10));
        Assert.Equal(new CombatArenaContents(large, 23), session.GetArenaContents(11, 10));
        Assert.Equal(new CombatArenaContents(large, 23), session.GetArenaContents(10, 11));
        Assert.Equal(new CombatArenaContents(large, 26), session.GetArenaContents(11, 11));
        Assert.Equal(new CombatArenaContents(null, 23), session.GetArenaContents(12, 10));
    }

    // c_terr.pas:8-12: the source writes acid pool 29, stinking cloud 30
    // and corpse 31 into arena^.cells; the port's overlays report them.
    [Fact]
    public void ReportsCombatOverlaysAsTheirTerrainIds()
    {
        var arena = new CombatArenaState(5);
        var session = Session([Bystander()], arena);
        session.Terrain.MarkCorpse(new(1, 1));
        session.Terrain.CreateAcidPool(new(7), 0, new(3, 3));
        session.Terrain.CreateCloud(new(7), CombatTerrainKind.StinkingCloud, new(20, 20), 3);

        Assert.Equal((byte)31, session.GetArenaContents(1, 1).TerrainId);
        Assert.Equal((byte)29, session.GetArenaContents(3, 3).TerrainId);
        Assert.Equal((byte)30, session.GetArenaContents(20, 20).TerrainId);
        Assert.Equal((byte)30, session.GetArenaContents(21, 21).TerrainId);
        Assert.Equal((byte)5, session.GetArenaContents(22, 22).TerrainId);
    }

    // An acid pool on a stinking-cloud cell shows the pool, as in
    // CombatTerrainState.GetTerrain.
    [Fact]
    public void AcidPoolTakesPrecedenceOverACloud()
    {
        var session = Session([Bystander()], new CombatArenaState(23));
        session.Terrain.CreateCloud(new(7), CombatTerrainKind.StinkingCloud, new(20, 20), 3);
        session.Terrain.CreateAcidPool(new(7), 0, new(20, 20));

        Assert.Equal((byte)29, session.GetArenaContents(20, 20).TerrainId);
    }

    [Fact]
    public void WithoutAnArenaMapEveryCellIsTerrain23()
    {
        var session = Session([Bystander()]);

        Assert.Equal((byte)23, session.GetArenaContents(0, 0).TerrainId);
        Assert.Equal((byte)0, session.GetArenaContents(50, 0).TerrainId);
    }

    // A session needs one combatant; this one stands at (49,24), away
    // from the cells under test.
    private static CombatantState Bystander() =>
        CombatCreatureGridTests.Creature(9, new(49, 24));

    private static CombatSession Session(
        IEnumerable<CombatantState> combatants,
        CombatArenaState? arena = null) =>
        new(combatants, new FixedRandom(1), arenaMap: arena);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
