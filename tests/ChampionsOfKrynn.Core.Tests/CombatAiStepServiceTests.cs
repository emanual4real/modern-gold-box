using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiStepServiceTests
{
    [Fact]
    public void AppliesEntireSourceDirectionOffsetTable()
    {
        byte[,] offsets =
        {
            { 0, 7, 6, 1, 2 },
            { 0, 1, 2, 7, 6 },
            { 7, 1, 0, 6, 2 },
            { 1, 7, 0, 2, 6 },
            { 0, 7, 6, 5, 4 },
            { 0, 1, 2, 3, 4 },
        };
        var actor = Combatant(new(25, 12));
        var session = new CombatSession(
            [actor],
            new FixedRandom(1));
        var service = new CombatAiStepService(
            new FixedRandom(1));

        for (byte stance = 1; stance <= 6; stance++)
        {
            actor.ArtificialIntelligenceStance = stance;
            actor.Movement = 100;
            for (var attempt = 1; attempt <= 5; attempt++)
            {
                var result = service.Check(
                    session,
                    actor,
                    attempt,
                    0);

                Assert.Equal(
                    offsets[stance - 1, attempt - 1],
                    result.Direction);
                Assert.True(result.CanStep);
            }
        }
    }

    [Fact]
    public void RejectsOccupiedAndOffArenaSteps()
    {
        var actor = Combatant(new(0, 0), 1);
        actor.ArtificialIntelligenceStance = 1;
        actor.Movement = 100;
        var occupant = Combatant(new(0, 1), 2);
        var session = new CombatSession(
            [actor, occupant],
            new FixedRandom(1));
        var service = new CombatAiStepService(
            new FixedRandom(1));

        var offMap = service.Check(session, actor, 1, 0);
        var occupied = service.Check(session, actor, 5, 2);

        Assert.True(offMap.LeavesMap);
        Assert.False(offMap.CanStep);
        Assert.False(occupied.CanStep);
        Assert.False(occupied.LeavesMap);
    }

    private static CombatantState Combatant(
        CombatPosition position,
        int id = 1) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"AI {id}",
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
            CombatSide.Player,
            position,
            true);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
