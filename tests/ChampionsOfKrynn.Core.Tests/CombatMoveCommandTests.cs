using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatMoveCommandTests
{
    [Fact]
    public void ResolvesOpportunityAttackAfterLeavingAdjacency()
    {
        var mover = CreateCombatant(1, new(2, 2), CombatSide.Player);
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        ConfigureWeapon(enemy);
        var session = CreateSession(mover, enemy);
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new SequenceRandom(20, 2)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(3, 2));

        Assert.True(result.Moved);
        var attack = Assert.Single(result.Attacks);
        Assert.Equal(CombatMoveKind.Opportunity, attack.Kind);
        Assert.True(attack.Result.Hit);
        Assert.Equal(8, mover.Character.CurrentHitPoints);
    }

    // cbtacts.pas:523-526: after an attack of opportunity that leaves the
    // mover in play, the panel shows the mover again, as the attack left
    // it (10 - 2 = 8 hit points).
    [Fact]
    public void OpportunityAttackReprintsTheMoverAfterwards()
    {
        var mover = CreateCombatant(1, new(2, 2), CombatSide.Player);
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        ConfigureWeapon(enemy);
        var session = CreateSession(mover, enemy);
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new SequenceRandom(20, 2)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(3, 2));

        var events = Assert.Single(result.Attacks).Result.Events;
        var attackerPrint = Assert.IsType<CombatCreatureInfoEvent>(events[0]);
        Assert.Equal(enemy.Character.Identity.Id, attackerPrint.Info.Creature);
        var moverPrint = Assert.IsType<CombatCreatureInfoEvent>(events[^1]);
        Assert.True(moverPrint.MarkDirty);
        Assert.Equal(mover.Character.Identity.Id, moverPrint.Info.Creature);
        Assert.Equal(8, moverPrint.Info.HitPoints);
    }

    [Fact]
    public void GuarderAttacksAfterMoverEntersAdjacency()
    {
        // cbtacts.pas:370-393 consumes guarding before a free post-move attack.
        var mover = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy);
        ConfigureWeapon(enemy);
        var session = CreateSession(mover, enemy);
        enemy.Guarding = true;
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new SequenceRandom(20, 3)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(2, 1));

        var attack = Assert.Single(result.Attacks);
        Assert.Equal(CombatMoveKind.Guard, attack.Kind);
        Assert.True(attack.Result.Hit);
        Assert.False(enemy.Guarding);
    }

    [Fact]
    public void StopsSubsequentMoveAttacksWhenMoverGoesDown()
    {
        var mover = CreateCombatant(1, new(2, 2), CombatSide.Player);
        mover.Character.CurrentHitPoints = 1;
        var first = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        var second = CreateCombatant(3, new(2, 1), CombatSide.Enemy);
        ConfigureWeapon(first);
        ConfigureWeapon(second);
        var session = CreateSession(mover, first, second);
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new SequenceRandom(20, 1)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(3, 3));

        Assert.Single(result.Attacks);
        Assert.False(mover.IsInPlay);
        Assert.Equal(0, mover.Movement);
    }

    [Fact]
    public void InvalidMoveProducesNoAttacks()
    {
        var mover = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        ConfigureWeapon(enemy);
        var session = CreateSession(mover, enemy);
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new FixedRandom(20)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            enemy.Position);

        Assert.False(result.Moved);
        Assert.Empty(result.Attacks);
    }

    private static CombatSession CreateSession(params CombatantState[] combatants)
    {
        var session = new CombatSession(combatants, new FixedRandom(6));
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side)
    {
        var character = new Character(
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
            Progression = new()
            {
                BaseThac0 = 20,
                BaseArmorClass = 10,
                MovementBase = 12,
            },
        };
        return new(character, side, position, side == CombatSide.Player);
    }

    private static void ConfigureWeapon(CombatantState combatant) =>
        combatant.SetPrimaryWeapon(new(2, 1, 4));

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
