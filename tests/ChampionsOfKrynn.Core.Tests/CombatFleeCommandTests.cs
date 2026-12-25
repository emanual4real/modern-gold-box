using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatFleeCommandTests
{
    [Fact]
    public void FasterCreatureEscapes()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 24);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 12);
        var session = CreateSession(mover, enemy);

        var result = new CombatFleeCommand(new FixedRandom(2))
            .Execute(session, mover);

        Assert.True(result.Escaped);
        Assert.Equal(CreatureStatus.Running, mover.Character.Status);
        Assert.False(mover.IsInPlay);
        Assert.Equal(0, mover.Movement);
        Assert.True(mover.CanCast);
    }

    // cbtacts.pas:550: PutOutOfPlayWithStatus(creature, RUNNING, 'Got Away').
    [Fact]
    public void EscapeRecordsGotAway()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 24);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 12);
        var session = CreateSession(mover, enemy);

        new CombatFleeCommand(new FixedRandom(2)).Execute(session, mover);

        Assert.Equal(
            [new CombatCreatureRemovedEvent(mover.Character.Identity.Id, "Got Away")],
            session.TakeEvents());
    }

    // cbtacts.pas:552: a blocked escape removes nothing and prints
    // 'Escape is blocked' on the bottom line.
    [Fact]
    public void BlockedEscapePrintsEscapeIsBlocked()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 24);
        var session = CreateSession(mover, enemy);

        new CombatFleeCommand(new FixedRandom(1)).Execute(session, mover);

        Assert.Equal(
            [new CombatBottomLineEvent("Escape is blocked")],
            session.TakeEvents());
    }

    [Fact]
    public void TiedMovementUsesSourceTieRoll()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 24);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 24);
        var session = CreateSession(mover, enemy);

        var result = new CombatFleeCommand(new FixedRandom(1))
            .Execute(session, mover);

        Assert.True(result.Escaped);
    }

    [Fact]
    public void SlowerCreatureFailsToEscape()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 24);
        var session = CreateSession(mover, enemy);

        var result = new CombatFleeCommand(new FixedRandom(1))
            .Execute(session, mover);

        Assert.False(result.Escaped);
        Assert.True(mover.IsInPlay);
        Assert.Equal(0, mover.Movement);
    }

    [Fact]
    public void FleeUsesCurrentMovementRateInsteadOfRemainingMovement()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        mover.Character.Runtime.CurrentMovement = 24;
        var enemy = CreateCombatant(2, CombatSide.Enemy, 18);
        var session = CreateSession(mover, enemy);
        mover.Movement = 2;

        var result = new CombatFleeCommand(new FixedRandom(2))
            .Execute(session, mover);

        Assert.True(result.Escaped);
        Assert.Equal(24, result.CreatureMovement);
        Assert.Equal(18, result.EnemyMovement);
    }

    [Fact]
    public void FleeMovementIncludesHaste()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        mover.Character.AddEffect(
            new(KnownEffectIds.Hasted, 0, 0, 0));
        var enemy = CreateCombatant(2, CombatSide.Enemy, 18);
        var session = CreateSession(mover, enemy);

        var result = new CombatFleeCommand(new FixedRandom(2))
            .Execute(session, mover);

        Assert.True(result.Escaped);
        Assert.Equal(24, result.CreatureMovement);
        Assert.Equal(18, result.EnemyMovement);
    }

    // cbtacts.pas:541 and 246-248: the fleeing party member's movement
    // adds the zone's modPartyMove: 12 + 7 = 19 outruns an enemy of 18.
    [Fact]
    public void ZoneModifierSpeedsAFleeingPartyMember()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 18);
        var session = CreateSession(7, mover, enemy);

        var result = new CombatFleeCommand(new FixedRandom(2))
            .Execute(session, mover);

        Assert.True(result.Escaped);
        Assert.Equal(19, result.CreatureMovement);
        Assert.Equal(18, result.EnemyMovement);
    }

    // cbtacts.pas:542 HighestEnemyMovement (lines 1436-1453) uses
    // CalcCreatureMovement, so pursuing party members add modPartyMove:
    // 12 + 7 = 19 blocks an enemy of 18, and the enemy's own movement
    // ignores it.
    [Fact]
    public void ZoneModifierSpeedsPursuingPartyMembers()
    {
        var player = CreateCombatant(1, CombatSide.Player, 12);
        var mover = CreateCombatant(2, CombatSide.Enemy, 18);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var session = CreateSession(7, player, mover);

        var result = new CombatFleeCommand(new FixedRandom(2))
            .Execute(session, mover);

        Assert.False(result.Escaped);
        Assert.Equal(18, result.CreatureMovement);
        Assert.Equal(19, result.EnemyMovement);
    }

    // cbtacts.pas:1436-1453: the highest in-play enemy wins, each with the
    // zone modifier: 6 + 7 = 13 and 10 + 7 = 17; the out-of-play 24 is
    // skipped.
    [Fact]
    public void HighestEnemyMovementTakesTheFastestInPlayEnemy()
    {
        var slow = CreateCombatant(1, CombatSide.Player, 6);
        var fast = CreateCombatant(2, CombatSide.Player, 10);
        var gone = CreateCombatant(3, CombatSide.Player, 24);
        var mover = CreateCombatant(4, CombatSide.Enemy, 17);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var session = CreateSession(7, slow, fast, gone, mover);
        gone.Character.InPlay = false;

        var result = new CombatFleeCommand(new FixedRandom(1))
            .Execute(session, mover);

        // A tie at 17 takes RollDice(1, 2) = 1 (line 546).
        Assert.True(result.Escaped);
        Assert.Equal(17, result.EnemyMovement);
    }

    // cbtacts.pas:246-250: the Word sum is assigned to a Byte, so 0xFFF8
    // takes 8 off. CH-2 (user, 2026-12-24): no 1..96 limit, and the port
    // stops at 0 where the source's byte wraps.
    [Theory]
    [InlineData((ushort)0xFFF0, 0)]
    [InlineData((ushort)0xFFF8, 4)]
    public void ZoneModifierUsesTheSourceByteAssignment(
        ushort modifier,
        int expectedMovement)
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(2, CombatSide.Enemy, 6);
        var session = CreateSession(modifier, mover, enemy);

        var result = new CombatFleeCommand(new FixedRandom(2))
            .Execute(session, mover);

        Assert.False(result.Escaped);
        Assert.Equal(expectedMovement, result.CreatureMovement);
    }

    // cbtacts.pas:538: CountTargets(creature, 255) = 0, no enemy in sight, always escapes.
    [Fact]
    public void AFasterEnemyBehindAWallDoesNotStopTheEscape()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 6);
        mover.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var enemy = CreateCombatant(3, CombatSide.Enemy, 24);
        var session = new CombatSession([mover, enemy], new FixedRandom(1), arenaMap: new WallAtColumnTwo());
        session.Start();
        session.BeginRound();

        Assert.True(new CombatFleeCommand(new FixedRandom(2)).Execute(session, mover).Escaped);
    }

    private sealed class WallAtColumnTwo : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => position.X == 2 ? null : 1;
        public int GetBlockingLevel(CombatPosition position) => position.X == 2 ? 9 : 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private static CombatSession CreateSession(params CombatantState[] combatants) =>
        CreateSession(0, combatants);

    private static CombatSession CreateSession(
        ushort partyMovementModifier,
        params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            partyMovementModifier: partyMovementModifier);
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatSide side,
        byte movement) =>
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
                Progression = new() { MovementBase = movement },
            },
            side,
            new(id, 1),
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
