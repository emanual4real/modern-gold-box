using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtmap.pas:576-617 IsValidCreatureLoc at the creature's own cell, as
/// fxengine.pas:1088 ReviveDeadCreature calls it with moving True.
/// </summary>
public sealed class CombatRestoreToArenaTests
{
    private static readonly CombatPosition Cell = new(10, 10);

    // Lines 597-611: a revived party member's body entry is cleared and
    // the cell gets the terrain the entry recorded (line 556).
    [Fact]
    public void MovingRestoresThePartyMembersBodyTerrain()
    {
        var (session, arena, member) = Setup(cellTerrain: 26);
        Down(session, member);
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));

        Assert.True(Revive(session, member, moving: true));

        Assert.Empty(session.DownedBodies);
        Assert.Equal((byte)26, arena.GetTerrainId(Cell));
        Assert.Equal((byte)26, session.GetArenaTerrainId(10, 10));
        Assert.Equal(CombatTerrainKind.Normal, session.Terrain.GetTerrain(Cell));
        Assert.Same(member, session.GetArenaOccupant(Cell));
    }

    // Line 597: without moving, the body and the corpse terrain stay.
    [Fact]
    public void NotMovingLeavesTheBodyAndCorpse()
    {
        var (session, _, member) = Setup(cellTerrain: 26);
        Down(session, member);

        Assert.True(Revive(session, member, moving: false));

        Assert.Single(session.DownedBodies);
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));
        Assert.Same(member, session.GetArenaOccupant(Cell));
    }

    // Line 598: nonPartyMember <> 0 skips the branch, so a corpse on the
    // cell stays.
    [Fact]
    public void NonPartyMemberLeavesTheCellAlone()
    {
        var (session, _, _) = Setup(cellTerrain: 26);
        var enemy = CombatCreatureGridTests.Creature(
            2,
            new(20, 20),
            side: CombatSide.Enemy);
        session = new CombatSession(
            [enemy],
            new FixedRandom(1),
            arenaMap: new CombatArenaState(26));
        session.Terrain.MarkCorpse(enemy.Position);
        Down(session, enemy);

        Assert.True(Revive(session, enemy, moving: true));

        Assert.Equal((byte)31, session.GetArenaTerrainId(20, 20));
    }

    // Lines 600-602: an entry whose terrain is the corpse does not replace
    // t. A second CreatureDowned (the duplicate-check SOURCE DEFECT on
    // CombatSession.CreatureDowned) records 31 after the real terrain;
    // both entries are cleared and the first one's terrain is written.
    [Fact]
    public void CorpseEntriesDoNotReplaceTheRestoredTerrain()
    {
        var (session, arena, member) = Setup(cellTerrain: 26);
        Down(session, member);
        session.CreatureDowned(member);
        Assert.Equal(
            [(byte?)26, 31],
            session.DownedBodies.Select(body => body.UnderlyingTerrainId));

        Assert.True(Revive(session, member, moving: true));

        Assert.Empty(session.DownedBodies);
        Assert.Equal((byte)26, arena.GetTerrainId(Cell));
    }

    // Lines 600-602 with several non-corpse entries: the last one wins.
    // The bodies are recorded on two cells so the entries differ; only
    // the creature's current cell is written.
    [Fact]
    public void TheLastNonCorpseEntryWins()
    {
        var (session, arena, member) = Setup(cellTerrain: 26);
        arena.SetTerrainId(new(11, 10), 5);
        Down(session, member);
        member.MoveTo(new(11, 10));
        session.CreatureDowned(member);

        Assert.True(Revive(session, member, moving: true));

        Assert.Equal((byte)5, arena.GetTerrainId(new(11, 10)));
        // The first body's cell is not written back: it keeps the corpse.
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));
    }

    // Lines 592 and 600: with only corpse entries, t is ProbeDirection's
    // terrainIndex over the footprint, written to the anchor cell alone.
    // A size-2 icon (gdconsts.pas:557: tiles (0,0), (0,1)) lying on a
    // corpse with terrain 26 below writes 26 into the anchor.
    [Fact]
    public void WithOnlyCorpseEntriesTheProbeTerrainIsWritten()
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(Cell, 31);
        arena.SetTerrainId(new(10, 11), 26);
        var member = CombatCreatureGridTests.Creature(1, Cell, iconSize: 2);
        var session = Session(member, arena);
        Down(session, member);
        Assert.Equal((byte?)31, Assert.Single(session.DownedBodies).UnderlyingTerrainId);

        Assert.True(Revive(session, member, moving: true));

        Assert.Equal((byte)26, arena.GetTerrainId(Cell));
        Assert.Equal((byte)26, arena.GetTerrainId(new(10, 11)));
    }

    // Lines 605-610: another body on the cell keeps the cell as it is,
    // but the revived creature's own entry is still cleared.
    [Fact]
    public void AnotherBodyOnTheCellKeepsTheCorpse()
    {
        var arena = new CombatArenaState(26);
        var member = CombatCreatureGridTests.Creature(1, Cell);
        var other = CombatCreatureGridTests.Creature(2, new(12, 12));
        var session = new CombatSession(
            [member, other],
            new FixedRandom(1),
            arenaMap: arena);
        Down(session, member);
        other.MoveTo(Cell);
        Down(session, other);

        Assert.True(Revive(session, member, moving: true));

        var remaining = Assert.Single(session.DownedBodies);
        Assert.Equal(other.Character.Identity.Id, remaining.Creature);
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));
    }

    // CM-5 (DKK cbtmap.pas CreatureDowned): a body in a cloud saves the ground beneath, so reviving it after the cloud
    // has gone leaves no cloud behind (CoK saved the cloud, 30).
    [Fact]
    public void ABodyInACloudSavesTheGroundBeneath()
    {
        var (session, arena, member) = Setup(cellTerrain: 23);
        session.Terrain.CreateCloud(new(7), CombatTerrainKind.StinkingCloud, Cell, 3);
        Down(session, member);
        Assert.Equal((byte?)23, Assert.Single(session.DownedBodies).UnderlyingTerrainId);
        foreach (var cloud in session.Terrain.Clouds)
        {
            cloud.Countdown = ModernGoldBox.Core.Combat.CombatCloud.Dispelled;
        }

        session.CountDownClouds(true);

        Assert.True(Revive(session, member, moving: true));

        Assert.Equal((byte)23, arena.GetTerrainId(Cell));
        Assert.False(session.Terrain.IsStinkingCloud(Cell));
    }

    // Lines 593-594: an occupied footprint fails; nothing else changes.
    [Fact]
    public void FailsWhenAnotherCreatureCoversTheCell()
    {
        var arena = new CombatArenaState(26);
        var member = CombatCreatureGridTests.Creature(1, Cell);
        var other = CombatCreatureGridTests.Creature(2, new(12, 12));
        var session = new CombatSession(
            [member, other],
            new FixedRandom(1),
            arenaMap: arena);
        Down(session, member);
        other.MoveTo(Cell);

        Assert.False(Revive(session, member, moving: true));

        Assert.Single(session.DownedBodies);
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));
        Assert.Same(other, session.GetArenaOccupant(Cell));
    }

    // Line 593: impassable terrain under the footprint fails.
    [Fact]
    public void FailsOnImpassableTerrain()
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(new(10, 11), 1);
        var member = CombatCreatureGridTests.Creature(1, Cell, iconSize: 2);
        var session = Session(member, arena);
        Down(session, member);

        Assert.False(Revive(session, member, moving: true));

        Assert.Single(session.DownedBodies);
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));
        // PORT DEFECT: line 594 takes the icon off the grid; the port keeps
        // an in-play creature on it (see CombatSession.TryRestoreToArena).
    }

    // Lines 590-592: the arena position is set to (x, y) before the probe,
    // so the footprint is checked at the new cell. Lines 600-611 then
    // write the cleared entry's terrain (26) into the new cell, while the
    // old cell keeps its corpse terrain.
    [Fact]
    public void AnotherCellIsProbedAfterThePositionIsSet()
    {
        var (session, arena, member) = Setup(cellTerrain: 26);
        var target = new CombatPosition(12, 10);
        arena.SetTerrainId(target, 5);
        Down(session, member);
        member.Character.Status = CreatureStatus.Okay;
        member.Character.InPlay = true;

        Assert.True(session.TryRestoreToArena(member, target, moving: true));

        Assert.Equal(target, member.Position);
        Assert.Same(member, session.GetArenaOccupant(target));
        Assert.Null(session.GetArenaOccupant(Cell));
        Assert.Empty(session.DownedBodies);
        Assert.Equal((byte)26, arena.GetTerrainId(target));
        Assert.Equal((byte)31, session.GetArenaTerrainId(10, 10));
    }

    // Lines 590-591 and 593-594: the probe at the new cell fails when
    // another creature covers it, even though the creature's own cell is
    // clear; the position stays at (x, y), as the source leaves arenaLoc.
    [Fact]
    public void AnotherCellFailsWhenOccupiedAndKeepsThePosition()
    {
        var arena = new CombatArenaState(26);
        var target = new CombatPosition(12, 12);
        var member = CombatCreatureGridTests.Creature(1, Cell);
        var other = CombatCreatureGridTests.Creature(2, target);
        var session = new CombatSession(
            [member, other],
            new FixedRandom(1),
            arenaMap: arena);
        Assert.True(session.CanOccupyCurrentPosition(member));

        Assert.False(session.TryRestoreToArena(member, target, moving: false));

        Assert.Equal(target, member.Position);
    }

    // Line 593: impassable terrain at the new cell fails although the
    // current cell is passable.
    [Fact]
    public void AnotherCellFailsOnImpassableTerrain()
    {
        var arena = new CombatArenaState(26);
        var target = new CombatPosition(14, 10);
        arena.SetTerrainId(target, 1);
        var member = CombatCreatureGridTests.Creature(1, Cell);
        var session = Session(member, arena);

        Assert.False(session.TryRestoreToArena(member, target, moving: false));

        Assert.Equal(target, member.Position);
    }

    // Line 589 over the whole byte domain: arenaLoc.size is
    // iconDimensions and $7F. Sizes 1-4 (bits 3-6 clear, so placement's
    // $07 agrees) cover the gdconsts.pas:557-559 footprint, with zero
    // (0x00, 0x80) normalized to one cell as at placement. Sizes 5-127
    // index past iconDelta[1..4] in the source (SOURCE DEFECT on
    // CombatSession.TryRestoreToArena); the port rejects them before the
    // position is set.
    [Fact]
    public void IconSizeIsMaskedWith7FOverEveryIconDimension()
    {
        var target = new CombatPosition(20, 12);
        for (var value = 0; value <= byte.MaxValue; value++)
        {
            var dimensions = (byte)value;
            var member = CombatCreatureGridTests.Creature(
                1,
                Cell,
                iconSize: dimensions);
            var session = Session(member, new CombatArenaState(23));
            var size = dimensions & 0x7F;
            if (size > 4)
            {
                Assert.Throws<InvalidOperationException>(() =>
                    session.TryRestoreToArena(member, target, moving: false));
                Assert.Equal(Cell, member.Position);
                continue;
            }

            Assert.True(
                session.TryRestoreToArena(member, target, moving: false),
                $"0x{dimensions:X2}");
            Assert.Equal((byte)Math.Max(1, size), CombatCreatureGrid.GetIconSize(member));
            var expected = GridIconFootprint.GetTiles(
                new(target.X, target.Y),
                (byte)Math.Max(1, size));
            for (var x = target.X - 1; x <= target.X + 2; x++)
            {
                for (var y = target.Y - 1; y <= target.Y + 2; y++)
                {
                    var covered = expected.Contains(new GridPoint(x, y));
                    Assert.Equal(
                        covered ? member : null,
                        session.GetArenaOccupant(new CombatPosition(x, y)));
                }
            }
        }
    }

    // A map without raw terrain IDs: the corpse overlay is dropped and the
    // map's own terrain shows again.
    [Fact]
    public void MapWithoutRawIdsDropsTheCorpse()
    {
        var member = CombatCreatureGridTests.Creature(1, Cell);
        var session = new CombatSession(
            [member],
            new FixedRandom(1),
            arenaMap: new CostOnlyArena());
        Down(session, member);
        Assert.Equal(CombatTerrainKind.Corpse, session.Terrain.GetTerrain(Cell));

        Assert.True(Revive(session, member, moving: true));

        Assert.Empty(session.DownedBodies);
        Assert.Equal(CombatTerrainKind.Normal, session.Terrain.GetTerrain(Cell));
    }

    private static (CombatSession Session, CombatArenaState Arena, CombatantState Member) Setup(
        byte cellTerrain)
    {
        var arena = new CombatArenaState(23);
        arena.SetTerrainId(Cell, cellTerrain);
        var member = CombatCreatureGridTests.Creature(1, Cell);
        return (Session(member, arena), arena, member);
    }

    private static CombatSession Session(
        CombatantState combatant,
        CombatArenaState arena) =>
        new([combatant], new FixedRandom(1), arenaMap: arena);

    private static void Down(CombatSession session, CombatantState creature)
    {
        creature.Character.Status = CreatureStatus.Dead;
        creature.Character.InPlay = false;
        session.CreatureDowned(creature);
    }

    // effhndlr.pas:862-865: the handlers set Okay and in play before
    // ReviveDeadCreature.
    private static bool Revive(
        CombatSession session,
        CombatantState creature,
        bool moving)
    {
        creature.Character.Status = CreatureStatus.Okay;
        creature.Character.InPlay = true;
        return session.TryRestoreToArena(creature, moving);
    }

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
