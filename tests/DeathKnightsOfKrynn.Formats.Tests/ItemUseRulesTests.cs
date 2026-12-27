using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from viewchar.pas (DKK) UseItem, 762-830.
public sealed class ItemUseRulesTests
{
    private static Item Thing(byte type = 1, byte effect = 0, byte special = 0, byte charges = 0, byte quantity = 0) =>
        ResistanceEffectTests.Held(type).With(_w => { _w.Effect = effect; _w.Special = special; _w.Charges = charges; _w.Quantity = quantity; });

    private static DeathKnightsCharacter Character(int level = 0, sbyte value = 0, params Item[] items)
    {
        var member = ResistanceEffectTests.Creature(0, 5).Character;
        var levels = new sbyte[8];
        levels[level] = value;
        return member.With(_w => { _w.Progression = member.Progression.With(_w => { _w.ClassLevels = levels; }); _w.Items = items; });
    }

    // viewchar.pas:792-797: an effect below $80 is cast as its low seven bits; one at $80 or more is not an effect to use.
    [Fact]
    public void AnItemCastsItsEffect()
    {
        Assert.Equal(3, ItemUseRules.EffectSpell(Thing(effect: 3)));
        Assert.Equal(0, ItemUseRules.EffectSpell(Thing(effect: 3, special: 0x80)));
        Assert.Equal(0, ItemUseRules.EffectSpell(Thing()));
    }

    // viewchar.pas:822-830: a stack gives up one, else a charge goes, and the last charge takes the item.
    [Fact]
    public void UsingSpendsAStackThenChargesThenTheItem()
    {
        var stacked = Character(items: Thing(effect: 3, charges: 2, quantity: 3));
        ItemUseRules.Spend(stacked, 0, 3);
        Assert.Equal(2, stacked.Items[0].Quantity);
        var charged = Character(items: Thing(effect: 3, charges: 2));
        ItemUseRules.Spend(charged, 0, 3);
        Assert.Equal(1, charged.Items[0].Charges);
        ItemUseRules.Spend(charged, 0, 3);
        Assert.Empty(charged.Items);
    }

    [Fact]
    public void AnItemWithNoChargesIsNotSpent() =>
        SpentSingle();

    private static void SpentSingle()
    {
        var c = Character(items: Thing(effect: 3));
        ItemUseRules.Spend(c, 0, 3);
        Assert.Single(c.Items);
    }

    // viewchar.pas:799-808: a mage or cleric reads a scroll; a thief above 9 does on a roll of 75 or less; others do not.
    [Fact]
    public void ScrollsAreReadByMagesClericsAndSkilledThieves()
    {
        var scroll = Thing(39);
        Assert.True(ItemUseRules.MayCast(Character(5, 1), scroll, () => 100));
        Assert.True(ItemUseRules.MayCast(Character(0, 1), scroll, () => 100));
        Assert.True(ItemUseRules.MayCast(Character(6, 10), scroll, () => 75));
        Assert.False(ItemUseRules.MayCast(Character(6, 10), scroll, () => 76));
        Assert.False(ItemUseRules.MayCast(Character(6, 9), scroll, () => 1));
        Assert.False(ItemUseRules.MayCast(Character(2, 5), scroll, () => 1));
    }

    [Fact]
    public void AnythingButAScrollAlwaysCasts() => Assert.True(ItemUseRules.MayCast(Character(2, 5), Thing(effect: 3), () => 100));
}
