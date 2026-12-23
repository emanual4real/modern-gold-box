using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAiItemSelectionServiceTests
{
    [Fact]
    public void SelectsFirstQualifiedEquippedItemByShiftedPriorityAndCastsTheRawEffect()
    {
        var combatant = Combatant();
        combatant.ItemUseAllowed = true;
        var scroll = new Item(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), true),
                new(new(0), false),
                new(new(0), false)));
        scroll.Equipped = true;
        var item = new Item(
            new(2),
            "Wand",
            new(10),
            new StandardItemData(1, 64, 0));
        item.Equipped = true;
        combatant.Character.AddItem(scroll);
        combatant.Character.AddItem(item);
        var service = new CombatAiItemSelectionService(
            new FixedRandom(1));

        var selected = service.Select(
            combatant,
            hasEnemies: true,
            antiMagic: false,
            (spell, priority) =>
                spell == new SpellId(SpellKind.DispelMagic) &&
                priority == 7);

        Assert.NotNull(selected);
        Assert.Same(item, selected.Item);
        // combatai.pas:236-240 checks priority with effect - 23 (41); the cast
        // goes through ViewChar.UseItem as effect and $7F (viewchar.pas:772).
        Assert.Equal(new SpellId(SpellKind.Spell64), selected.Spell);
    }

    [Fact]
    public void RejectsItemUseWhenSilencedOrAntiMagic()
    {
        var combatant = Combatant();
        combatant.ItemUseAllowed = false;
        var service = new CombatAiItemSelectionService(
            new FixedRandom(1));

        Assert.Null(service.Select(
            combatant,
            true,
            false,
            (_, _) => true));
        combatant.ItemUseAllowed = true;
        Assert.Null(service.Select(
            combatant,
            true,
            true,
            (_, _) => true));
    }

    private static CombatantState Combatant() =>
        new(
            new Character(
                new(
                    new(1),
                    "AI",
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
            new(1, 1),
            true);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
