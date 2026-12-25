using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatProbeDirectionTests
{
    // gdconsts.pas:482-486 dirDeltaX/dirDeltaY for directions 0-8.
    private static readonly int[] DeltaX = [0, 1, 1, 1, 0, -1, -1, -1, 0];
    private static readonly int[] DeltaY = [-1, -1, 0, 1, 1, 1, 0, -1, 0];

    // cbtmap.pas:491-498: every footprint tile shifted by the direction is
    // read from the creature grid, and the prober's own slot is ignored.
    // Whole domain: each direction and each of a 2x2 icon's four tiles.
    [Fact]
    public void ReportsACreatureOnAnyShiftedTile()
    {
        var offsets = new (int X, int Y)[] { (0, 0), (1, 0), (0, 1), (1, 1) };
        for (var direction = 0; direction <= 8; direction++)
        {
            foreach (var (tileX, tileY) in offsets)
            {
                var prober = CombatCreatureGridTests.Creature(
                    1,
                    new(10, 10),
                    iconSize: 4);
                var x = 10 + tileX + DeltaX[direction];
                var y = 10 + tileY + DeltaY[direction];
                if (x == 10 && y == 10)
                {
                    // The session refuses two creatures on one anchor.
                    continue;
                }
                var blocker = CombatCreatureGridTests.Creature(
                    2,
                    new(x, y),
                    side: CombatSide.Enemy);
                var ownCell = x is 10 or 11 && y is 10 or 11;
                var session = Session(
                    ownCell ? [blocker, prober] : [prober, blocker]);

                var probe = session.ProbeDirection(prober, direction);

                // A blocker under the prober's own icon is overwritten by
                // the prober's later slot, so it is not seen.
                Assert.Equal(ownCell ? null : blocker, probe.Occupant);
            }
        }
    }

    [Fact]
    public void IgnoresItself()
    {
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 4);
        var session = Session([prober]);

        for (var direction = 0; direction <= 8; direction++)
        {
            Assert.Null(session.ProbeDirection(prober, direction).Occupant);
        }
    }

    // Lines 499-500: a tile off the arena (terrain 0) makes the result
    // terrain 0, which the callers read as leaving the arena.
    [Theory]
    [InlineData(0, 0, 1, 0)]
    [InlineData(0, 0, 1, 6)]
    [InlineData(0, 0, 1, 7)]
    [InlineData(49, 24, 1, 3)]
    [InlineData(48, 10, 4, 2)]
    [InlineData(10, 23, 4, 4)]
    [InlineData(10, 23, 2, 4)]
    public void LeavesArenaWhenAShiftedTileIsOff(
        int x,
        int y,
        byte iconSize,
        int direction)
    {
        var prober = CombatCreatureGridTests.Creature(1, new(x, y), iconSize);
        var session = Session([prober]);

        var probe = session.ProbeDirection(prober, direction);

        Assert.True(probe.LeavesArena);
        Assert.Null(probe.MovementCost);
    }

    [Fact]
    public void StaysOnArenaWhenEveryShiftedTileIsOn()
    {
        var prober = CombatCreatureGridTests.Creature(1, new(47, 10), 4);
        var session = Session([prober]);

        var probe = session.ProbeDirection(prober, 2);

        Assert.False(probe.LeavesArena);
        Assert.Equal(1, probe.MovementCost);
    }

    // Lines 503-508 and gdconsts.pas:487 terrainInfo: the costliest
    // shifted tile sets the cost; terrain 26 costs 2, terrain 1 is
    // impassable (255).
    [Theory]
    [InlineData(23, 23, 1)]
    [InlineData(26, 23, 2)]
    [InlineData(23, 26, 2)]
    [InlineData(1, 23, null)]
    [InlineData(23, 1, null)]
    [InlineData(31, 23, 1)]
    public void UsesTheCostliestShiftedTile(
        byte firstTerrain,
        byte secondTerrain,
        int? expected)
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(10, 9), firstTerrain);
        arena.SetTerrainId(new(11, 9), secondTerrain);
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = Session([prober], arena);

        Assert.Equal(expected, session.ProbeDirection(prober, 0).MovementCost);
    }

    // Lines 501-503: stinking cloud (30) and acid pool (29) tiles set the
    // flags and are left out of the cost, which keeps terrain 23's.
    [Theory]
    [InlineData(30, 30, true, false, 1)]
    [InlineData(29, 29, false, true, 1)]
    [InlineData(30, 29, true, true, 1)]
    [InlineData(30, 26, true, false, 2)]
    public void CloudsAndPoolsSetFlagsWithoutCost(
        byte firstTerrain,
        byte secondTerrain,
        bool cloud,
        bool acid,
        int cost)
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(10, 9), firstTerrain);
        arena.SetTerrainId(new(11, 9), secondTerrain);
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = Session([prober], arena);

        var probe = session.ProbeDirection(prober, 0);

        Assert.Equal(cloud, probe.StinkingCloud);
        Assert.Equal(acid, probe.AcidPool);
        Assert.Equal(cost, probe.MovementCost);
    }

    // Decision CM-3 (user, 2026-12-24): DKK's rule (DKK cbtmap.pas:524-525)
    // reads the cloud flags on every on-arena tile, so an acid pool after an
    // off-arena tile is flagged. (CoK's line 499 skipped it.)
    [Fact]
    public void TilesAfterLeavingArenaStillSetFlags()
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(0, 10), 29);
        var prober = CombatCreatureGridTests.Creature(1, new(0, 10), 3);
        var session = Session([prober], arena);

        var probe = session.ProbeDirection(prober, 6);

        Assert.True(probe.LeavesArena);
        Assert.True(probe.AcidPool);
    }

    // cbtmap.pas:484 and 503-508: terrainIndex starts at 23 and takes the
    // ID of each tile whose cost is at least the highest so far, so at equal
    // cost the later tile wins. Decision CM-3 (user, 2026-12-24): as in DKK
    // (cbtmap.pas:526-531), cloud and pool tiles (29 and 30, cost 1) compete
    // too; CoK's source left them out, giving 23 for 30-30 and 29-29 and 5
    // for 5-29. Tile order is
    // gdconsts.pas:558 iconDelta[3]: (0,0) then (1,0). terrainInfo costs:
    // 5, 9, 23, 31 cost 1; 26 costs 2; 1 is impassable (255).
    [Theory]
    [InlineData(23, 23, 23)]
    [InlineData(26, 23, 26)]
    [InlineData(23, 26, 26)]
    [InlineData(1, 23, 1)]
    [InlineData(23, 1, 1)]
    [InlineData(1, 26, 1)]
    [InlineData(31, 23, 23)]
    [InlineData(23, 31, 31)]
    [InlineData(5, 9, 9)]
    [InlineData(9, 5, 5)]
    [InlineData(30, 30, 30)]
    [InlineData(29, 29, 29)]
    [InlineData(30, 26, 26)]
    [InlineData(5, 29, 29)]
    public void ReportsTheCostliestShiftedTerrainId(
        byte firstTerrain,
        byte secondTerrain,
        byte expected)
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(10, 9), firstTerrain);
        arena.SetTerrainId(new(11, 9), secondTerrain);
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = Session([prober], arena);

        Assert.Equal(expected, session.ProbeDirection(prober, 0).TerrainId);
    }

    // Lines 499-500: an off-arena tile sets terrainIndex to 0, and it
    // stays 0 even when a later tile is costlier.
    [Theory]
    [InlineData(0, 10, 3, 6)]
    [InlineData(49, 10, 3, 2)]
    [InlineData(10, 0, 1, 0)]
    public void LeavingTheArenaReportsTerrainZero(
        int x,
        int y,
        byte iconSize,
        int direction)
    {
        var arena = new CombatArenaState(26);
        var prober = CombatCreatureGridTests.Creature(1, new(x, y), iconSize);
        var session = Session([prober], arena);

        Assert.Equal((byte)0, session.ProbeDirection(prober, direction).TerrainId);
    }

    // cbtmap.pas:559 writes corpse terrain 31 into arena^.cells; the port
    // keeps it as an overlay, which the probe reports as that ID.
    [Fact]
    public void ReportsCorpseOverlayAsTerrain31()
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(11, 9), 5);
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = Session([prober], arena);
        session.Terrain.MarkCorpse(new(11, 9));

        var probe = session.ProbeDirection(prober, 0);

        Assert.Equal((byte)31, probe.TerrainId);
        Assert.Equal(1, probe.MovementCost);
    }

    // Lines 502-503: an acid pool overlay (terrain 29) over costlier
    // terrain sets the flag and leaves terrainIndex at 23.
    [Fact]
    public void AcidPoolOverlayHidesTheTerrainUnderIt()
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(10, 9), 26);
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = Session([prober], arena);
        session.Terrain.CreateAcidPool(new(7), 0, new(10, 9));

        var probe = session.ProbeDirection(prober, 0);

        Assert.True(probe.AcidPool);
        Assert.Equal((byte)23, probe.TerrainId);
        Assert.Equal(1, probe.MovementCost);
    }

    [Fact]
    public void WithoutAnArenaMapEveryCellIsTerrain23()
    {
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = Session([prober]);

        Assert.Equal((byte)23, session.ProbeDirection(prober, 0).TerrainId);
    }

    [Fact]
    public void AMapWithoutRawIdsReportsNoTerrainId()
    {
        var prober = CombatCreatureGridTests.Creature(1, new(10, 10), 3);
        var session = new CombatSession(
            [prober],
            new FixedRandom(1),
            arenaMap: new CostOnlyArena());

        var probe = session.ProbeDirection(prober, 0);

        Assert.Null(probe.TerrainId);
        Assert.Equal(1, probe.MovementCost);
    }

    // combat.pas:467-470 with the grid: the second tile of a large enemy
    // blocks a step just as its anchor does.
    [Fact]
    public void LargeCreatureBlocksMovementOnEveryTile()
    {
        var mover = CombatCreatureGridTests.Creature(1, new(10, 10));
        var large = CombatCreatureGridTests.Creature(
            2,
            new(10, 11),
            iconSize: 3,
            side: CombatSide.Enemy);
        var session = Session([mover, large]);

        Assert.False(session.TryMove(mover.Character.Identity.Id, new(11, 11)));
        Assert.Equal(new CombatPosition(10, 10), mover.Position);
    }

    private static CombatSession Session(
        IEnumerable<CombatantState> combatants,
        CombatArenaState? arena = null) =>
        new(combatants, new FixedRandom(1), arenaMap: arena);

    private sealed class CostOnlyArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 0;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
