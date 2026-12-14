using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class LightningPathServiceTests
{
    [Fact]
    public void WalksBeyondTargetAndHitsDifferentCreature()
    {
        var caster = Combatant(
            1,
            new(0, 0),
            CombatSide.Player);
        var target = Combatant(
            2,
            new(1, 0),
            CombatSide.Enemy);
        var beyond = Combatant(
            3,
            new(2, 0),
            CombatSide.Enemy);
        var session = new CombatSession(
            [caster, target, beyond],
            new FixedRandom(1));

        var result =
            new LightningPathService(
                new FixedRandom(1)).Execute(
                    session,
                    caster.Character.Identity.Id,
                    target.Position,
                    3,
                    20,
                    4,
                    elementMask: 0x0C,
                    bounce: false,
                    view3d: true);

        Assert.Single(result.Hits);
        Assert.Same(beyond, result.Hits[0].Target);
        Assert.Equal(0, beyond.Character.CurrentHitPoints);
        Assert.True(result.DistanceSpent >= 2);
    }

    private static CombatantState Combatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
        new(
            new Character(
                new(
                    new(id),
                    $"C{id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 20,
            },
            side,
            position,
            side == CombatSide.Player);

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
}
