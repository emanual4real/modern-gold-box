using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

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

    // SOURCE DEFECT (cbtmap.pas:556-558 with line 611): a body downed under
    // a stinking cloud records terrain 30. Once the cloud clears, reviving
    // the body writes 30 back, leaving a cloud cell that no cloud owns.
    [Fact]
    public void BodyUnderAClearedCloudWritesTheCloudBack()
    {
        var (session, arena, member) = Setup(cellTerrain: 23);
        var owner = new CharacterId(7);
        session.Terrain.CreateStinkingCloud(owner, 1, Cell);
        Down(session, member);
        Assert.Equal((byte?)30, Assert.Single(session.DownedBodies).UnderlyingTerrainId);
        session.Terrain.ClearStinkingCloud(owner, 1);
        Assert.Equal((byte)23, session.GetArenaTerrainId(10, 10));

        Assert.True(Revive(session, member, moving: true));

        Assert.Equal((byte)30, arena.GetTerrainId(Cell));
        Assert.True(session.Terrain.IsStinkingCloud(Cell));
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
