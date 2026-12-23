using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTargetAcquisitionServiceTests
{
    [Fact]
    public void KeepsValidExistingTargetRegardlessOfRange()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var target = CreateCombatant(
            2,
            new(20, 20),
            CombatSide.Enemy);
        var session = CreateSession(actor, target);
        Assert.True(session.SetTarget(
            actor.Character.Identity.Id,
            target.Character.Identity.Id));

        var found = new CombatTargetAcquisitionService(
            new FixedRandom(1))
            .Acquire(session, actor, 1);

        Assert.True(found);
        Assert.Equal(target.Character.Identity.Id, actor.Target);
    }

    [Fact]
    public void ForceNewClearsAndReacquiresExistingTarget()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var original = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        var replacement = CreateCombatant(
            3,
            new(1, 2),
            CombatSide.Enemy);
        var session = CreateSession(actor, original, replacement);
        actor.Target = original.Character.Identity.Id;

        var found = new CombatTargetAcquisitionService(
            new FixedRandom(2))
            .Acquire(
                session,
                actor,
                range: 3,
                forceNew: true);

        Assert.True(found);
        Assert.Equal(replacement.Character.Identity.Id, actor.Target);
    }

    [Fact]
    public void VetoedCandidateIsSkippedAndTargetLockIsCleared()
    {
        var actor = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var target = CreateCombatant(
            2,
            new(2, 1),
            CombatSide.Enemy);
        target.Character.AddEffect(
            new(KnownEffectIds.Invisibility, 0, 5, 0));
        var session = CreateSession(actor, target);
        actor.Target = target.Character.Identity.Id;

        var found = new CombatTargetAcquisitionService(
            new FixedRandom(1))
            .Acquire(session, actor, range: 3);

        Assert.False(found);
        Assert.Null(actor.Target);
    }

    private static CombatSession CreateSession(
        params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1));
        session.Start();
        return session;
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
