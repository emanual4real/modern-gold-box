using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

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

    // combat.pas:484-486: the attacks of opportunity come before
    // CombatMoveCreature, so a mover they take out of play stays on its
    // starting cell and never steps.
    [Fact]
    public void MoverDownedByAnOpportunityAttackDoesNotStep()
    {
        var mover = CreateCombatant(1, new(2, 2), CombatSide.Player);
        mover.Character.CurrentHitPoints = 1;
        var enemy = CreateCombatant(2, new(1, 2), CombatSide.Enemy);
        ConfigureWeapon(enemy);
        var session = CreateSession(mover, enemy);
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new SequenceRandom(20, 1)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(3, 2));

        Assert.True(result.Moved);
        Assert.False(mover.IsInPlay);
        Assert.Equal(new CombatPosition(2, 2), mover.Position);
        Assert.Null(result.From);
        Assert.Null(result.To);
        Assert.DoesNotContain(result.Events, e => e is CombatMoveStepEvent);
        Assert.DoesNotContain(result.Events, e => e is CombatSoundEvent
        {
            Cue: CombatSoundCue.Step,
        });
    }

    // cbtacts.pas:391-431 CombatMoveCreature with no attacker about: the
    // step, then soundIds[6]. Every direction (gdconsts dirDeltaX/Y):
    // terrain cost 1 × 2 orthogonally, × 3 diagonally (lines 407-410).
    [Theory]
    [InlineData(0, 0, -1, 2)]
    [InlineData(1, 1, -1, 3)]
    [InlineData(2, 1, 0, 2)]
    [InlineData(3, 1, 1, 3)]
    [InlineData(4, 0, 1, 2)]
    [InlineData(5, -1, 1, 3)]
    [InlineData(6, -1, 0, 2)]
    [InlineData(7, -1, -1, 3)]
    public void StepRecordsTheStepThenItsSound(
        int direction,
        int deltaX,
        int deltaY,
        int cost)
    {
        var mover = CreateCombatant(1, new(5, 5), CombatSide.Player);
        var enemy = CreateCombatant(2, new(15, 15), CombatSide.Enemy);
        var session = CreateSession(mover, enemy);
        var before = mover.Movement;
        var destination = new CombatPosition(5 + deltaX, 5 + deltaY);
        Assert.Equal(
            direction,
            CombatSession.StepDirection(mover.Position, destination));
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new FixedRandom(10)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            destination);

        Assert.True(result.Moved);
        Assert.Equal(new CombatPosition(5, 5), result.From);
        Assert.Equal(destination, result.To);
        Assert.Equal(destination, mover.Position);
        Assert.Equal(before - cost, mover.Movement);
        Assert.Equal(
            [
                new CombatMoveStepEvent(
                    mover.Character.Identity.Id,
                    new(5, 5),
                    destination),
                new CombatSoundEvent(CombatSoundCue.Step),
            ],
            result.Events);
    }

    // combat.pas:484-488: the attack of opportunity's events, then the
    // step and its sound.
    [Fact]
    public void OpportunityAttackEventsComeBeforeTheStep()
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

        var attackEvents = Assert.Single(result.Attacks).Result.Events;
        Assert.Equal(
            [
                .. attackEvents,
                new CombatMoveStepEvent(
                    mover.Character.Identity.Id,
                    new(2, 2),
                    new(3, 2)),
                new CombatSoundEvent(CombatSoundCue.Step),
            ],
            result.Events);
    }

    // cbtacts.pas:431-432: soundIds[6], then GuardersAttack.
    [Fact]
    public void GuardAttackEventsComeAfterTheStep()
    {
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

        var attackEvents = Assert.Single(result.Attacks).Result.Events;
        Assert.NotEmpty(attackEvents);
        Assert.Equal(
            [
                new CombatMoveStepEvent(
                    mover.Character.Identity.Id,
                    new(1, 1),
                    new(2, 1)),
                new CombatSoundEvent(CombatSoundCue.Step),
                .. attackEvents,
            ],
            result.Events);
    }

    // combat.pas:488 / combatai.pas:452: CombatMoveCreature runs only
    // while the mover has movement left.
    [Fact]
    public void NoMovementLeftTakesNoStep()
    {
        var mover = CreateCombatant(1, new(5, 5), CombatSide.Player);
        var enemy = CreateCombatant(2, new(15, 15), CombatSide.Enemy);
        var session = CreateSession(mover, enemy);
        mover.Movement = 0;
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new FixedRandom(10)));

        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(6, 5));

        Assert.True(result.Moved);
        Assert.Equal(new CombatPosition(5, 5), mover.Position);
        Assert.Null(result.To);
        Assert.Empty(result.Events);
    }

    // cbtacts.pas:407-414: a step costing more than the movement left
    // drops it to 0 and is still taken.
    [Fact]
    public void StepCostingMoreThanTheMovementLeftDropsItToZero()
    {
        var mover = CreateCombatant(1, new(5, 5), CombatSide.Player);
        var enemy = CreateCombatant(2, new(15, 15), CombatSide.Enemy);
        var session = CreateSession(mover, enemy);
        mover.Movement = 2;

        session.MoveCreature(mover, new(6, 6));

        Assert.Equal(new CombatPosition(6, 6), mover.Position);
        Assert.Equal(0, mover.Movement);
    }

    // cbtacts.pas:391-430 checks nothing: a mover an attack of opportunity
    // left helpless still steps (lines 433-434 then drop its movement).
    [Fact]
    public void MoveCreatureStepsAHelplessCreature()
    {
        var mover = CreateCombatant(1, new(5, 5), CombatSide.Player);
        var enemy = CreateCombatant(2, new(15, 15), CombatSide.Enemy);
        var session = CreateSession(mover, enemy);
        mover.Character.AddEffect(new(KnownEffectIds.Helpless, 0, 0, 0));
        Assert.False(session.CanMove(mover.Character.Identity.Id, new(5, 4)));

        session.MoveCreature(mover, new(5, 4));

        Assert.Equal(new CombatPosition(5, 4), mover.Position);
    }

    [Fact]
    public void MoveCreatureRejectsANonAdjacentCell()
    {
        var mover = CreateCombatant(1, new(5, 5), CombatSide.Player);
        var enemy = CreateCombatant(2, new(15, 15), CombatSide.Enemy);
        var session = CreateSession(mover, enemy);

        Assert.Throws<ArgumentException>(
            () => session.MoveCreature(mover, new(7, 5)));
        Assert.Equal(new CombatPosition(5, 5), mover.Position);
    }

    // CombatEncounterAction.Events carries the move's events in order.
    [Fact]
    public void EncounterActionEventsIncludeTheStep()
    {
        var mover = CreateCombatant(1, new(5, 5), CombatSide.Player);
        var enemy = CreateCombatant(2, new(15, 15), CombatSide.Enemy);
        var session = CreateSession(mover, enemy);
        var command = new CombatMoveCommand(
            new CombatAttackCommand(new FixedRandom(10)));
        var result = command.Execute(
            session,
            mover.Character.Identity.Id,
            new(6, 5));

        var action = new CombatEncounterAction(
            session.Round,
            mover.Character.Identity.Id,
            new(CombatAiIntent.Move),
            Movement: result);

        Assert.Equal(result.Events, action.Events);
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
