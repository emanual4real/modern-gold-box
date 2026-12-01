using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAttackCommandTests
{
    [Fact]
    public void NaturalOneAlwaysMisses()
    {
        var (session, attacker, defender) = CreateEncounter();

        var result = Execute(session, attacker, defender, 5, 1);

        Assert.False(result.Hit);
        Assert.Equal(10, defender.Character.CurrentHitPoints);
        Assert.False(attacker.MadeAttack);
    }

    [Fact]
    public void NaturalTwentyAlwaysHitsAndAppliesDamage()
    {
        var (session, attacker, defender) = CreateEncounter();

        var result = Execute(session, attacker, defender, 4, 20);

        Assert.True(result.Hit);
        Assert.Equal(4, result.DamageApplied);
        Assert.Equal(6, defender.Character.CurrentHitPoints);
        Assert.True(attacker.MadeAttack);
        Assert.Equal(defender.Character.Identity.Id, attacker.Target);
    }

    [Fact]
    public void HitUsesThac0AgainstArmorClass()
    {
        var (session, attacker, defender) = CreateEncounter();
        attacker.Character.Progression = new()
        {
            BaseThac0 = 15,
            BaseArmorClass = 0,
            MovementBase = 12,
        };
        defender.Character.Progression = new()
        {
            BaseThac0 = 20,
            BaseArmorClass = 7,
            MovementBase = 12,
        };

        var result = Execute(session, attacker, defender, 1, 8);

        Assert.True(result.Hit);
    }

    [Fact]
    public void ExactZeroHitPointsMakesDefenderUnconscious()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 4;

        var result = Execute(session, attacker, defender, 4, 20);

        Assert.Equal(CreatureStatus.Unconscious, result.DefenderStatus);
        Assert.False(defender.Character.InPlay);
        Assert.Equal(0, defender.Initiative);
    }

    [Fact]
    public void OverkillUpToNineMakesDefenderDying()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;

        var result = Execute(session, attacker, defender, 10, 20);

        Assert.Equal(CreatureStatus.Dying, result.DefenderStatus);
        Assert.Equal(9, result.Overkill);
    }

    [Fact]
    public void OverkillPastNineKillsDefender()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;

        var result = Execute(session, attacker, defender, 11, 20);

        Assert.Equal(CreatureStatus.Dead, result.DefenderStatus);
        Assert.Equal(0, result.Overkill);
    }

    [Fact]
    public void AnimatedDefenderIsKilledAtZeroHitPoints()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.Status = CreatureStatus.Animated;
        defender.Character.CurrentHitPoints = 2;

        var result = Execute(session, attacker, defender, 2, 20);

        Assert.Equal(CreatureStatus.Dead, result.DefenderStatus);
    }

    [Fact]
    public void RejectsNonAdjacentMeleeTarget()
    {
        var (session, attacker, defender) = CreateEncounter();
        session.TryMove(defender.Character.Identity.Id, new(3, 1));

        Assert.Throws<InvalidOperationException>(
            () => Execute(session, attacker, defender, 1, 20));
    }

    [Fact]
    public void WeaponProfileRollsMultipleAttacksAndDamageDice()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 20;
        var random = new SequenceRandom(20, 4, 20, 4);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(2, 1, 8, 1));

        Assert.Equal(2, result.AttacksAttempted);
        Assert.Equal(2, result.Hits);
        Assert.Equal(10, result.DamageRolled);
        Assert.Equal(10, result.DamageApplied);
        Assert.Equal(0, attacker.Initiative);
        Assert.Equal(0, attacker.Movement);
    }

    [Fact]
    public void WeaponProfileStopsAfterDefenderGoesDown()
    {
        var (session, attacker, defender) = CreateEncounter();
        defender.Character.CurrentHitPoints = 1;
        var random = new SequenceRandom(20, 1);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(3, 1, 4));

        Assert.Equal(1, result.AttacksAttempted);
        Assert.False(defender.IsInPlay);
    }

    [Fact]
    public void WeaponProfileDoesNotRollDamageAfterMiss()
    {
        var (session, attacker, defender) = CreateEncounter();
        var random = new SequenceRandom(1);

        var result = new CombatAttackCommand(random).Execute(
            session,
            attacker,
            defender,
            new CombatAttackProfile(1, 1, 8));

        Assert.Equal(0, result.DamageRolled);
        Assert.Equal(0, result.Hits);
    }

    private static CombatAttackResult Execute(
        CombatSession session,
        CombatantState attacker,
        CombatantState defender,
        int damage,
        int roll) =>
        new CombatAttackCommand(new FixedRandom(roll)).Execute(
            session,
            attacker,
            defender,
            damage);

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender)
        CreateEncounter()
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        attacker.InitiativeModifier = 5;
        var defender = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        var session = new CombatSession(
            [attacker, defender],
            new FixedRandom(1));
        session.Start();
        session.BeginRound();
        return (session, attacker, defender);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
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
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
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

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
