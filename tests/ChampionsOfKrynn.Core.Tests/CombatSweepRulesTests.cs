using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSweepRulesTests
{
    [Fact]
    public void DefenderIsFirstAndLowLevelTargetsFillSweepBudget()
    {
        var attacker = Create(1, new(1, 1), level: 3);
        attacker.SweepTargets = 2;
        attacker.AttacksLeft1 = 1;
        attacker.AttacksLeft2 = 0;
        var veteran = Create(2, new(1, 0), level: 4);
        var firstWeak = Create(3, new(2, 1), level: 0);
        var chosenWeak = Create(4, new(1, 2), level: 0);

        var result = CombatSweepRules.SelectTargets(
            attacker,
            chosenWeak,
            [
                new(veteran, 2, GridDirection.North),
                new(firstWeak, 2, GridDirection.East),
                new(chosenWeak, 2, GridDirection.South),
            ]);

        Assert.Equal(
            [chosenWeak, firstWeak],
            result);
    }

    [Fact]
    public void RefusesSweepWhenAttacksAlreadyMeetBudget()
    {
        var attacker = Create(1, new(1, 1), level: 3);
        attacker.SweepTargets = 2;
        attacker.AttacksLeft1 = 2;
        attacker.AttacksLeft2 = 0;
        var defender = Create(2, new(1, 0), level: 0);

        Assert.Empty(CombatSweepRules.SelectTargets(
            attacker,
            defender,
            [new(defender, 2, GridDirection.North)]));
    }

    [Fact]
    public void RefusesSweepWhenWeakTargetsDoNotExceedAttacks()
    {
        var attacker = Create(1, new(1, 1), level: 3);
        attacker.SweepTargets = 3;
        attacker.AttacksLeft1 = 2;
        attacker.AttacksLeft2 = 0;
        var defender = Create(2, new(1, 0), level: 0);

        Assert.Empty(CombatSweepRules.SelectTargets(
            attacker,
            defender,
            [new(defender, 2, GridDirection.North)]));
    }

    [Fact]
    public void RefusesNonAdjacentOrNonZeroLevelDefender()
    {
        var attacker = Create(1, new(1, 1), level: 3);
        attacker.SweepTargets = 3;
        var distant = Create(2, new(4, 4), level: 0);
        var adjacentVeteran = Create(3, new(1, 0), level: 1);

        Assert.Empty(CombatSweepRules.SelectTargets(
            attacker,
            distant,
            [new(distant, 6, GridDirection.South)]));
        Assert.Empty(CombatSweepRules.SelectTargets(
            attacker,
            adjacentVeteran,
            [new(adjacentVeteran, 2, GridDirection.North)]));
    }

    private static CombatantState Create(
        int id,
        CombatPosition position,
        sbyte level)
    {
        var character = new Character(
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
            Progression = new()
            {
                HighestLevel = level,
            },
        };
        return new(
            character,
            CombatSide.Enemy,
            position,
            isPartyMember: false);
    }
}
