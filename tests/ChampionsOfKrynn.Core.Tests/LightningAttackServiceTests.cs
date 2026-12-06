using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class LightningAttackServiceTests
{
    [Fact]
    public void HitsTargetAndHalvesDamageOnSave()
    {
        var target = Combatant(2, 10, 20);
        target.Character.SavingThrows.Set(4, 1);
        var session = new CombatSession(
            [target],
            new MaximumRandom());
        var service = new LightningAttackService(
            new FixedRandom(20));

        var result = service.AttackAt(
            session,
            target.Position,
            20,
            4,
            null,
            previouslyBlocked: false,
            view3d: false);

        Assert.Same(target, result.Target);
        Assert.Equal(10, result.Damage);
        Assert.Equal(0, target.Character.CurrentHitPoints);
    }

    [Fact]
    public void ExcludedCreatureIsNotHit()
    {
        var target = Combatant(2, 10, 20);
        var session = new CombatSession(
            [target],
            new MaximumRandom());

        var result =
            new LightningAttackService(
                new FixedRandom(1)).AttackAt(
                    session,
                    target.Position,
                    20,
                    4,
                    target.Character.Identity.Id,
                    previouslyBlocked: false,
                    view3d: false);

        Assert.Null(result.Target);
        Assert.Equal(10, target.Character.CurrentHitPoints);
    }

    private static CombatantState Combatant(
        int id,
        byte hp,
        byte maximum) =>
        new(
            new Character(
                new(
                    new(id),
                    $"Target {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = hp,
                MaximumHitPoints = maximum,
            },
            CombatSide.Enemy,
            new(1, 1),
            isPartyMember: false);

    private sealed class FixedRandom(int value) :
        IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class MaximumRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            maximumInclusive;
    }
}
