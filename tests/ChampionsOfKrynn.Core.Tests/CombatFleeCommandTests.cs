using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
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
