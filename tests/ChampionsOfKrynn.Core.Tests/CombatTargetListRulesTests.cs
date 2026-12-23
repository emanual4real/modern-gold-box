using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTargetListRulesTests
{
    [Fact]
    public void KeepsOpponentsInOriginalExchangeSortedOrder()
    {
        var attacker = CreateCombatant(1, CombatSide.Player);
        var ally = CreateCombatant(2, CombatSide.Player);
        var enemy1 = CreateCombatant(3, CombatSide.Enemy);
        var enemy2 = CreateCombatant(4, CombatSide.Enemy);
        IReadOnlyList<GridTargetEntry<CombatantState>> entries =
        [
            new(ally, 2, GridDirection.East),
            new(enemy1, 4, GridDirection.East),
            new(enemy2, 6, GridDirection.South),
        ];

        var targets = CombatTargetListRules.CountTargets(
            attacker,
            entries);

        Assert.Equal([enemy1, enemy2], targets.Select(target => target.Target));
    }

    [Fact]
    public void Effect91MovesPreferredTargetToFrontOnce()
    {
        var attacker = CreateCombatant(1, CombatSide.Player);
        attacker.Character.AddEffect(new(new(EffectKind.Effect91), 1, 0, 0));
        var first = CreateCombatant(2, CombatSide.Enemy);
        var preferred = CreateCombatant(3, CombatSide.Enemy);
        var last = CreateCombatant(4, CombatSide.Enemy);
        IReadOnlyList<GridTargetEntry<CombatantState>> entries =
        [
            new(first, 2, GridDirection.East),
            new(preferred, 4, GridDirection.East),
            new(last, 6, GridDirection.East),
        ];

        var targets = CombatTargetListRules.CountTargets(
            attacker,
            entries,
            preferred);

        Assert.Equal(
            [preferred, first, last],
            targets.Select(target => target.Target));
    }

    [Fact]
    public void DuplicateTauntNodesMovePreferredTargetToFrontOnce()
    {
        var attacker = CreateCombatant(1, CombatSide.Player);
        attacker.Character.AddEffect(new(KnownEffectIds.Taunted, 1, 0, 0));
        attacker.Character.AddEffect(new(KnownEffectIds.Taunted, 1, 0, 0));
        var first = CreateCombatant(2, CombatSide.Enemy);
        var preferred = CreateCombatant(3, CombatSide.Enemy);
        IReadOnlyList<GridTargetEntry<CombatantState>> entries =
        [
            new(first, 2, GridDirection.East),
            new(preferred, 4, GridDirection.East),
        ];

        var targets = CombatTargetListRules.CountTargets(
            attacker,
            entries,
            preferred);

        Assert.Equal(
            [preferred, first],
            targets.Select(target => target.Target));
    }

    [Fact]
    public void PreferredTargetIsIgnoredWithoutEffect91()
    {
        var attacker = CreateCombatant(1, CombatSide.Player);
        var first = CreateCombatant(2, CombatSide.Enemy);
        var preferred = CreateCombatant(3, CombatSide.Enemy);
        var entries = new[]
        {
            new GridTargetEntry<CombatantState>(
                first, 2, GridDirection.East),
            new GridTargetEntry<CombatantState>(
                preferred, 4, GridDirection.East),
        };

        var targets = CombatTargetListRules.CountTargets(
            attacker,
            entries,
            preferred);

        Assert.Same(first, targets[0].Target);
    }

    [Fact]
    public void DistanceUsesWholeStepsAndLastEntryWhenAbsent()
    {
        var present = CreateCombatant(1, CombatSide.Enemy);
        var absent = CreateCombatant(2, CombatSide.Enemy);
        var last = CreateCombatant(3, CombatSide.Enemy);
        var entries = new[]
        {
            new GridTargetEntry<CombatantState>(
                present, 5, GridDirection.East),
            new GridTargetEntry<CombatantState>(
                last, 11, GridDirection.East),
        };

        Assert.Equal(
            2,
            CombatTargetListRules.DistanceTo(entries, present));
        Assert.Equal(
            5,
            CombatTargetListRules.DistanceTo(entries, absent));
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatSide side)
    {
        var character = new Character(
            new(
                new(id),
                $"Target {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        return new(character, side, new(0, 0), true);
    }
}
