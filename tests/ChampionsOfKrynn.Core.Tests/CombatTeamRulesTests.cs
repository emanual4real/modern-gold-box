using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTeamRulesTests
{
    private static int nextId;

    [Theory]
    [InlineData(CombatSide.Player, CombatSide.Enemy)]
    [InlineData(CombatSide.Enemy, CombatSide.Player)]
    public void EnemyTeamOpposesSourceSide(
        CombatSide side,
        CombatSide expected)
    {
        Assert.Equal(expected, CombatTeamRules.Enemy(side));
    }

    [Fact]
    public void CountsOnlyInPlayCombatantsBySide()
    {
        var first = CreateCombatant(CombatSide.Player, true);
        var second = CreateCombatant(CombatSide.Player, false);
        var third = CreateCombatant(CombatSide.Enemy, true);
        var fourth = CreateCombatant(CombatSide.Enemy, true);

        Assert.Equal(
            new CombatTeamCounts(1, 2),
            CombatTeamRules.Count(
                [first, second, third, fourth]));
    }

    [Fact]
    public void SessionCountsUpdateAfterDamageTransition()
    {
        var defender = CreateCombatant(CombatSide.Player, true);
        defender.Character.CurrentHitPoints = 1;
        var enemy = CreateCombatant(CombatSide.Enemy, true);
        var session = new CombatSession(
            [defender, enemy],
            new FixedRandom());

        CombatDamageService.Apply(defender, 1);

        Assert.Equal(new CombatTeamCounts(0, 1), session.TeamCounts);
    }

    private static CombatantState CreateCombatant(
        CombatSide side,
        bool inPlay)
    {
        var character = new Character(
            new(
                new(++nextId),
                "Team",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            InPlay = inPlay,
            CurrentHitPoints = 10,
        };
        return new(
            character,
            side,
            new(nextId, 0),
            true);
    }

    private sealed class FixedRandom : ModernGoldBox.Core.IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
