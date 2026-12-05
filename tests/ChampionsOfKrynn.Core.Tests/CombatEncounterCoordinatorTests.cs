using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatEncounterCoordinatorTests
{
    [Fact]
    public void RunsMultiRoundEncounterThroughMoveAttackAndCleanup()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        player.InitiativeModifier = 5;
        player.SetPrimaryWeapon(new(2, 1, 4));
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy, 4);
        enemy.SetPrimaryWeapon(new(2, 1, 4));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(20)));

        var result = coordinator.Run(session, new(MaximumRounds: 3));

        Assert.Equal(CombatOutcome.PlayerVictory, result.Outcome.Outcome);
        Assert.Single(result.Rounds);
        Assert.Contains(
            result.Actions,
            action => action.Decision.Intent == CombatAiIntent.Move);
        Assert.Contains(
            result.Actions,
            action => action.Decision.Intent == CombatAiIntent.MeleeAttack);
        Assert.False(session.IsActive);
        Assert.Equal(10, player.Character.CurrentHitPoints);
    }

    [Fact]
    public void StopsAtConfiguredRoundLimit()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 100);
        var enemy = CreateCombatant(2, new(20, 20), CombatSide.Enemy, 100);
        player.SetPrimaryWeapon(new(2, 1, 2));
        enemy.SetPrimaryWeapon(new(2, 1, 2));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        Assert.Equal(CombatOutcome.RoundLimit, result.Outcome.Outcome);
        Assert.Single(result.Rounds);
    }

    [Fact]
    public void AttemptsSweepBeforeOrdinaryMeleeAttack()
    {
        // combat.pas:514-520; cbtacts.pas:608-652.
        var attacker = CreateCombatant(
            1,
            new(1, 1),
            CombatSide.Player,
            20,
            iconDimensions: 1,
            level: 3);
        attacker.InitiativeModifier = 10;
        attacker.Character.Runtime.AttackLevel = 2;
        attacker.SetPrimaryWeapon(new(2, 1, 4));
        var weakTarget = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy,
            20,
            iconDimensions: 1);
        var secondWeakTarget = CreateCombatant(
            3,
            new(1, 2),
            CombatSide.Enemy,
            20,
            iconDimensions: 1);
        var veteran = CreateCombatant(
            4,
            new(0, 0),
            CombatSide.Enemy,
            20,
            iconDimensions: 1,
            level: 4);
        var session = new CombatSession(
            [attacker, weakTarget, secondWeakTarget, veteran],
            new FixedRandom(1));
        Assert.True(session.SetTarget(
            attacker.Character.Identity.Id,
            weakTarget.Character.Identity.Id));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        var result = coordinator.Run(session, new(MaximumRounds: 1));

        var action = Assert.Single(
            result.Actions,
            candidate =>
                candidate.Actor == attacker.Character.Identity.Id &&
                candidate.Sweep is not null);
        Assert.NotNull(action.Sweep);
        Assert.Null(action.Attack);
        Assert.Equal(2, action.Sweep.Attacks.Count);
    }

    [Fact]
    public void RefreshesHostileHitPointPercentForMoraleFromCombatantState()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(2, 1), CombatSide.Enemy, 1);
        enemy.Character.Identity.SetNpc(129);
        enemy.Character.MaximumHitPoints = 10;
        enemy.InitiativeModifier = 5;
        enemy.SetPrimaryWeapon(new(2, 1, 4));
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        var coordinator = new CombatEncounterCoordinator(
            new CombatAttackCommand(new FixedRandom(1)));

        // combatst.pas:863 initializes this value; combat.pas:375 refreshes
        // it each round before end-of-round processing.
        var result = coordinator.Run(
            session,
            new(
                HostileHitPointPercent: 100,
                HostileMoraleBase: 60,
                MaximumRounds: 1));

        var enemyAction = Assert.Single(
            result.Actions,
            action => action.Actor == enemy.Character.Identity.Id);
        Assert.Equal(CombatAiIntent.Flee, enemyAction.Decision.Intent);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        byte hitPoints,
        byte iconDimensions = 0,
        sbyte level = 0) =>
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
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = hitPoints,
                Appearance = new()
                {
                    IconDimensions = iconDimensions,
                },
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    HighestLevel = level,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
