using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatFleeCommandTests
{
    [Fact]
    public void FasterCreatureEscapes()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 24);
        mover.InitiativeModifier = 5;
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
        mover.InitiativeModifier = 5;
        var enemy = CreateCombatant(2, CombatSide.Enemy, 12);
        var session = CreateSession(mover, enemy);

        new CombatFleeCommand(new FixedRandom(2)).Execute(session, mover);

        Assert.Equal(
            [new CombatCreatureRemovedEvent(mover.Character.Identity.Id, "Got Away")],
            session.TakeEvents());
    }

    // cbtacts.pas:552: a blocked escape removes nothing.
    [Fact]
    public void BlockedEscapeRecordsNoRemoval()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 12);
        mover.InitiativeModifier = 5;
        var enemy = CreateCombatant(2, CombatSide.Enemy, 24);
        var session = CreateSession(mover, enemy);

        new CombatFleeCommand(new FixedRandom(1)).Execute(session, mover);

        Assert.Empty(session.TakeEvents());
    }

    [Fact]
    public void TiedMovementUsesSourceTieRoll()
    {
        var mover = CreateCombatant(1, CombatSide.Player, 24);
        mover.InitiativeModifier = 5;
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
        mover.InitiativeModifier = 5;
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
        mover.InitiativeModifier = 5;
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
        mover.InitiativeModifier = 5;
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

    private static CombatSession CreateSession(params CombatantState[] combatants)
    {
        var session = new CombatSession(combatants, new FixedRandom(1));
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
