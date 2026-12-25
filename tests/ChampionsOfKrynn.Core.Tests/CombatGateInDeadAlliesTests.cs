using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatGateInDeadAlliesTests
{
    // A passable terrain that is not the plain floor (23).
    private const byte OtherTerrain = 25;

    public static TheoryData<byte, byte> HitPointDomain()
    {
        var data = new TheoryData<byte, byte>();
        foreach (var maximum in new byte[] { 10, 11 })
        {
            for (byte current = 0; current <= maximum; current++)
            {
                data.Add(current, maximum);
            }
        }
        return data;
    }

    [Theory]
    [MemberData(nameof(HitPointDomain))]
    public void GatesOnlyBelowHalfMaximumHitPoints(byte current, byte maximum)
    {
        // effhndlr.pas:1661-1662: hpCur < hpMax div 2; effect 76 is
        // removed (line 1721) only inside that test.
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var creature = LowCreature(2, new(30, 10));
        var removed = Removed(3, new(40, 20));
        creature.Character.CurrentHitPoints = current;
        creature.Character.MaximumHitPoints = maximum;
        var session = Session(new CombatArenaState(), target, creature, removed);

        var gated = Gate(session, creature);

        var expected = current < maximum / 2;
        Assert.Equal(
            expected ? [removed.Character.Identity.Id] : [],
            gated);
        Assert.Equal(expected, removed.IsInPlay);
        Assert.Equal(
            !expected,
            creature.Character.HasEffect(KnownEffectIds.GateInDeadAllies));
    }

    [Fact]
    public void SkipsOtherTerrainAndOccupiedCellsClockwiseFromNorth()
    {
        // Line 1697: the cell must be empty and terrain 23. Directions run
        // 0 north, 1 north-east, 2 east (gdconsts.pas:482-486).
        var arena = new CombatArenaState();
        arena.SetTerrainId(new(10, 9), OtherTerrain);
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var occupant = Combatant(2, CombatSide.Enemy, new(11, 9));
        var creature = LowCreature(3, new(30, 10));
        var removed = Removed(4, new(40, 20));
        var session = Session(arena, target, occupant, creature, removed);

        var gated = Gate(session, creature);

        Assert.Equal([removed.Character.Identity.Id], gated);
        Assert.Equal(new CombatPosition(11, 10), removed.Position);
        Assert.Equal(CreatureStatus.Okay, removed.Character.Status);
        Assert.Equal(
            removed.Character.MaximumHitPoints,
            removed.Character.CurrentHitPoints);
    }

    [Fact]
    public void GatesTheRunOfRemovedCreaturesAroundSuccessiveTargets()
    {
        // Lines 1666-1669, 1677-1682, 1704-1706: the first target has one
        // free cell (direction 5); the search then moves to the next
        // creature of the other side and goes on from direction 0 after
        // each revive. The run of removed creatures ends at a living one.
        var arena = new CombatArenaState();
        var first = new CombatPosition(10, 10);
        for (var direction = 0; direction < 8; direction++)
        {
            if (direction != 5)
            {
                arena.SetTerrainId(Step(first, direction), OtherTerrain);
            }
        }
        var targetA = Combatant(1, CombatSide.Player, first);
        var targetB = Combatant(2, CombatSide.Player, new(20, 10));
        var creature = LowCreature(3, new(30, 20));
        var removed1 = Removed(4, new(40, 1));
        var removed2 = Removed(5, new(40, 3));
        var removed3 = Removed(6, new(40, 5));
        var living = Combatant(7, CombatSide.Enemy, new(40, 20));
        var removedAfterLiving = Removed(8, new(40, 7));
        var session = Session(
            arena,
            targetA,
            targetB,
            creature,
            removed1,
            removed2,
            removed3,
            living,
            removedAfterLiving);

        var gated = Gate(session, creature);

        Assert.Equal(
            [
                removed1.Character.Identity.Id,
                removed2.Character.Identity.Id,
                removed3.Character.Identity.Id,
            ],
            gated);
        Assert.Equal(new CombatPosition(9, 11), removed1.Position);
        Assert.Equal(new CombatPosition(20, 9), removed2.Position);
        Assert.Equal(new CombatPosition(21, 9), removed3.Position);
        Assert.Equal(new CombatPosition(40, 20), living.Position);
        Assert.False(removedAfterLiving.IsInPlay);
    }

    [Fact]
    public void SearchesAroundTheCreatureOnceTheOtherSideRunEnds()
    {
        // Lines 1677-1682: the next creature in the list is on the
        // creature's side, so the creature becomes the target and done is
        // set; one round runs around it, and a revive ends the handler.
        var arena = new CombatArenaState();
        var first = new CombatPosition(10, 10);
        for (var direction = 0; direction < 8; direction++)
        {
            arena.SetTerrainId(Step(first, direction), OtherTerrain);
        }
        var target = Combatant(1, CombatSide.Player, first);
        var creature = LowCreature(2, new(30, 10));
        var removed1 = Removed(3, new(40, 1));
        var removed2 = Removed(4, new(40, 3));
        var session = Session(arena, target, creature, removed1, removed2);

        var gated = Gate(session, creature);

        Assert.Equal([removed1.Character.Identity.Id], gated);
        Assert.Equal(new CombatPosition(30, 9), removed1.Position);
        Assert.False(removed2.IsInPlay);
    }

    [Fact]
    public void RemovesTheEffectWhenNoCellIsFree()
    {
        // Line 1721: RemoveEffect runs whatever the search found.
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var creature = LowCreature(2, new(30, 10));
        var removed = Removed(3, new(40, 20));
        var session = Session(
            new CombatArenaState(OtherTerrain),
            target,
            creature,
            removed);

        var gated = Gate(session, creature);

        Assert.Empty(gated);
        Assert.False(removed.IsInPlay);
        Assert.Equal(CreatureStatus.Removed, removed.Character.Status);
        Assert.False(creature.Character.HasEffect(
            KnownEffectIds.GateInDeadAllies));
    }

    [Fact]
    public void FailedReviveMovesOnToTheNextRemovedCreature()
    {
        // Lines 1698-1706: the 2-cell icon (size 3, gdconsts.pas:558)
        // placed at (10,9) also needs (11,9), which is occupied, so
        // ReviveDeadCreature fails (fxengine.pas:1088). It stays removed
        // at that cell, and the next removed creature takes direction 2.
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var creature = LowCreature(2, new(30, 10));
        var wide = Removed(3, new(40, 1), iconDimensions: 3);
        var removed = Removed(4, new(40, 3));
        var blocker = Combatant(5, CombatSide.Enemy, new(11, 9));
        var session = Session(
            new CombatArenaState(),
            target,
            creature,
            wide,
            removed,
            blocker);

        var gated = Gate(session, creature);

        Assert.Equal([removed.Character.Identity.Id], gated);
        Assert.Equal(new CombatPosition(10, 9), wide.Position);
        Assert.Equal(CreatureStatus.Removed, wide.Character.Status);
        Assert.False(wide.IsInPlay);
        Assert.Equal(new CombatPosition(11, 10), removed.Position);
    }

    [Fact]
    public void FailedReviveMovesAndHealsTheNextCreatureEvenWhenNotRemoved()
    {
        // SOURCE DEFECT: after the failed revive, walk is the next creature
        // in the list whatever its status (line 1704); done is set (lines
        // 1705-1706) but the inner search goes on (line 1711), so the
        // living creature is moved to direction 2 and healed to full.
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var creature = LowCreature(2, new(30, 10));
        var wide = Removed(3, new(40, 1), iconDimensions: 3);
        var living = Combatant(4, CombatSide.Enemy, new(40, 20));
        living.Character.CurrentHitPoints = 3;
        var blocker = Combatant(5, CombatSide.Enemy, new(11, 9));
        var session = Session(
            new CombatArenaState(),
            target,
            creature,
            wide,
            living,
            blocker);

        var gated = Gate(session, creature);

        Assert.Equal([living.Character.Identity.Id], gated);
        Assert.Equal(new CombatPosition(11, 10), living.Position);
        Assert.Equal(10, living.Character.CurrentHitPoints);
    }

    [Fact]
    public void OffArenaDirectionIsSkipped()
    {
        // SOURCE DEFECT: line 1710 increments dir only on the arena, so a
        // target on row 0 hangs the source at direction 0. The port goes
        // on: directions 0 and 1 are off the arena, direction 2 is (11,0).
        var target = Combatant(1, CombatSide.Player, new(10, 0));
        var creature = LowCreature(2, new(30, 10));
        var removed = Removed(3, new(40, 20));
        var session = Session(new CombatArenaState(), target, creature, removed);

        var gated = Gate(session, creature);

        Assert.Equal([removed.Character.Identity.Id], gated);
        Assert.Equal(new CombatPosition(11, 0), removed.Position);
    }

    [Fact]
    public void RejectsAnArenaWithoutRawTerrainIds()
    {
        // Line 1697 needs the raw terrain index; a map that does not model
        // it is rejected rather than guessed.
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var creature = LowCreature(2, new(30, 10));
        var removed = Removed(3, new(40, 20));
        var session = Session(new NoTerrainIdArena(), target, creature, removed);

        Assert.Throws<InvalidOperationException>(
            () => Gate(session, creature));
    }

    // effhndlr.pas:1646-1724, viewchar.pas:598-602: unreadying an item that
    // grants effect 76 below half hit points gates in the removed creature.
    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void ItemRemovalGatesInTheRemovedBelowHalfHitPoints(
        byte current,
        bool gated)
    {
        var target = Combatant(1, CombatSide.Player, new(10, 10));
        var creature = Combatant(2, CombatSide.Enemy, new(30, 10));
        creature.Character.CurrentHitPoints = current;
        var removed = Removed(3, new(40, 20));
        var session = Session(new CombatArenaState(), target, creature, removed);

        creature.Character.AddEffect(new(KnownEffectIds.GateInDeadAllies, 0, 255, 1));
        Assert.True(creature.Character.RemoveEffect(KnownEffectIds.GateInDeadAllies));
        Assert.False(creature.Character.HasEffect(KnownEffectIds.GateInDeadAllies));

        Assert.Equal(gated, removed.IsInPlay);
        Assert.Equal(
            gated ? CreatureStatus.Okay : CreatureStatus.Removed,
            removed.Character.Status);
    }

    private static IReadOnlyList<CharacterId> Gate(
        CombatSession session,
        CombatantState creature) =>
        new CombatConditionFifteenTargetService(new FixedRandom(1))
            .GateInDeadAllies(session, creature);

    private static CombatPosition Step(CombatPosition origin, int direction)
    {
        int[] dx = [0, 1, 1, 1, 0, -1, -1, -1];
        int[] dy = [-1, -1, 0, 1, 1, 1, 0, -1];
        return new(origin.X + dx[direction], origin.Y + dy[direction]);
    }

    private static CombatSession Session(
        ICombatArenaMap arena,
        params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            arenaMap: arena);
        session.Start();
        return session;
    }

    private static CombatantState LowCreature(int id, CombatPosition position)
    {
        var creature = Combatant(id, CombatSide.Enemy, position);
        creature.Character.CurrentHitPoints = 4;
        creature.Character.AddEffect(new(
            KnownEffectIds.GateInDeadAllies,
            0,
            255,
            0));
        return creature;
    }

    private static CombatantState Removed(
        int id,
        CombatPosition position,
        byte iconDimensions = 1)
    {
        var removed = Combatant(
            id,
            CombatSide.Enemy,
            position,
            iconDimensions);
        removed.Character.CurrentHitPoints = 0;
        removed.Character.Status = CreatureStatus.Removed;
        removed.Character.InPlay = false;
        return removed;
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position,
        byte iconDimensions = 1) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Appearance = new()
                {
                    IconDimensions = iconDimensions,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class NoTerrainIdArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
