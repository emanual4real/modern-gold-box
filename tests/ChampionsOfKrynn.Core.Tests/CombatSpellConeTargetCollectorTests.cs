using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatSpellConeTargetCollectorTests
{
    [Theory]
    [InlineData(11, 10, 12, 10)]
    [InlineData(11, 9, 12, 8)]
    [InlineData(10, 9, 10, 8)]
    [InlineData(9, 9, 8, 8)]
    [InlineData(9, 10, 8, 10)]
    [InlineData(9, 11, 8, 12)]
    [InlineData(10, 11, 10, 12)]
    [InlineData(11, 11, 12, 12)]
    public void ExtendsEveryDirectionToTheDoubledReach(
        int aimedX,
        int aimedY,
        int endpointX,
        int endpointY)
    {
        var caster = Combatant(1, new(10, 10));
        var target = Combatant(
            2,
            new(endpointX, endpointY),
            CombatSide.Enemy);
        var session = Session(caster, target);

        var collected = new CombatSpellConeTargetCollector().Collect(
            session,
            caster,
            new(aimedX, aimedY),
            rays: 1,
            reach: 2);

        Assert.Equal(new CombatPosition(endpointX, endpointY), collected.Endpoint);
        Assert.Same(target, Assert.Single(collected.Targets));
    }

    [Fact]
    public void ThreeRaysCollectBothSideLinesInSourceRayOrder()
    {
        var caster = Combatant(1, new(10, 10));
        var firstRay = Combatant(2, new(13, 11), CombatSide.Enemy);
        var secondRay = Combatant(3, new(13, 9), CombatSide.Enemy);
        var session = Session(caster, firstRay, secondRay);

        var collected = new CombatSpellConeTargetCollector().Collect(
            session,
            caster,
            new(11, 10),
            rays: 3,
            reach: 4);

        Assert.Equal([firstRay, secondRay], collected.Targets);
    }

    [Fact]
    public void RepeatedMainLineFootprintStopsAllLaterMainLineTargets()
    {
        // magic.pas:1088-1097 leaves found true after a repeated creature, so
        // later distinct creatures on that line are not added.
        var caster = Combatant(1, new(10, 10));
        var largeTarget = Combatant(2, new(12, 10), CombatSide.Enemy);
        largeTarget.Character.Appearance = new() { IconDimensions = 4 };
        var skippedTarget = Combatant(3, new(14, 10), CombatSide.Enemy);
        var session = Session(caster, largeTarget, skippedTarget);

        var collected = new CombatSpellConeTargetCollector().Collect(
            session,
            caster,
            new(11, 10),
            rays: 1,
            reach: 4);

        Assert.Same(largeTarget, Assert.Single(collected.Targets));
    }

    [Fact]
    public void AreaRaysPreserveMainLineEntriesPastAreaListLength()
    {
        // magic.pas:1113-1118 overwrites list entries but never terminates the
        // replacement list at targetCount, so old later entries remain.
        var caster = Combatant(1, new(10, 10));
        var staleMainLineTarget = Combatant(2, new(11, 10), CombatSide.Enemy);
        var session = Session(caster, staleMainLineTarget);

        var collected = new CombatSpellConeTargetCollector().Collect(
            session,
            caster,
            new(11, 10),
            rays: 255,
            reach: 8);

        Assert.Same(staleMainLineTarget, Assert.Single(collected.Targets));
    }

    private static CombatSession Session(params CombatantState[] combatants) =>
        new(
            combatants,
            new FixedRandom(1),
            arenaMap: new OpenArena());

    private static CombatantState Combatant(
        int id,
        CombatPosition position,
        CombatSide side = CombatSide.Player) =>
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
                Appearance = new() { IconDimensions = 1 },
            },
            side,
            position,
            isPartyMember: side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) =>
            1;

        public int GetBlockingLevel(CombatPosition position) =>
            0;

        public int GetClearance(CombatPosition position) =>
            1;

        public bool IsStinkingCloud(CombatPosition position) =>
            false;
    }
}
