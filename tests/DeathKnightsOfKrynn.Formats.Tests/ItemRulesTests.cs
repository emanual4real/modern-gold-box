using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from viewchar.pas (DKK): ToggleItemEffect 569-613, JoinItem, HalveItem, CheckItemAvail and CannotCarryItem;
// magic.pas ItemReadable; c_effect.pas SPIRITUAL_HAMMER.
public sealed class ItemRulesTests
{
    private static Item Stack(int quantity, byte type = 1, byte[]? ids = null, byte charges = 0, bool equipped = false) =>
        ResistanceEffectTests.Held(type).With(_w => { _w.Quantity = (byte)quantity; _w.NameIds = ids ?? [1, 2, 3]; _w.Charges = charges; _w.Equipped = equipped; _w.Weight = 10; });

    private static DeathKnightsCharacter With(params Item[] items) =>
        ResistanceEffectTests.Creature(0, 5).Character.With(_w => { _w.Items = items; });

    [Theory]
    [InlineData(39, true)]
    [InlineData(40, true)]
    [InlineData(1, false)]
    public void OnlyScrollsAndCasesAreReadable(int type, bool readable) =>
        Assert.Equal(readable, ItemRules.ItemReadable(Stack(1, (byte)type)));

    [Fact]
    public void ANullItemIsNotReadable() => Assert.False(ItemRules.ItemReadable(null));

    [Fact]
    public void JoinItemMergesStacksOfTheSameKind()
    {
        var destination = Stack(10);
        var other = Stack(20);
        var different = Stack(5, ids: [9, 9, 9]);
        var character = With(other, destination, different);

        ItemRules.JoinItem(character, destination);
        var result = character;

        Assert.Equal([5, 30], result.Items.Select(i => (int)i.Quantity).OrderBy(q => q));
        Assert.Equal(2, result.Items.Count);
        Assert.Equal(30, result.Items.Single(i => i.NameIds.SequenceEqual(new byte[] { 1, 2, 3 })).Quantity);
    }

    [Fact]
    public void JoinItemFillsTo255ThenCarriesTheExcessIntoTheNextStack()
    {
        var destination = Stack(200);
        var other = Stack(100);
        var character = With(destination, other);

        ItemRules.JoinItem(character, destination);
        var result = character;

        Assert.Equal([255, 45], result.Items.Select(i => (int)i.Quantity));
    }

    [Fact]
    public void JoinItemSkipsStacksOfTwoOrMoreChargesAndItemsWithNoQuantity()
    {
        var destination = Stack(10);
        var charged = Stack(5, charges: 2);
        var single = Stack(0);
        var result = With(destination, charged, single);
        ItemRules.JoinItem(result, destination);

        Assert.Equal([10, 5, 0], result.Items.Select(i => (int)i.Quantity));
    }

    [Fact]
    public void HalveItemSplitsAStackAfterItself()
    {
        var item = Stack(7, equipped: true);
        var other = Stack(1, ids: [4, 4, 4]);

        var result = With(item, other);
        var halved = ItemRules.HalveItem(result, item);

        Assert.True(halved);
        Assert.Equal([4, 3, 1], result.Items.Select(i => (int)i.Quantity));
        Assert.Equal([true, false, false], result.Items.Select(i => i.Equipped));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(0)]
    public void ASingleItemCannotBeHalved(int quantity)
    {
        var item = Stack(quantity);
        var character = With(item);

        var halved = ItemRules.HalveItem(character, item);

        Assert.False(halved);
        Assert.Single(character.Items);
    }

    [Fact]
    public void ACheckRefusesAReadiedItemAndAsksAboutASpellScroll()
    {
        Assert.False(ItemRules.CheckItemAvail(Stack(1, equipped: true), () => true));
        Assert.True(ItemRules.CheckItemAvail(Stack(1), () => false)); // not readable: no question
        var scroll = Stack(1, 39).With(_w => { _w.Special = 0x85; });
        Assert.False(ItemRules.CheckItemAvail(scroll, () => false));
        Assert.True(ItemRules.CheckItemAvail(scroll, () => true));
        Assert.True(ItemRules.CheckItemAvail(Stack(1, 39), () => false)); // a scroll with nothing on it
    }

    [Fact]
    public void ACharacterWithSixteenItemsCannotTakeAnotherUnlessItStacks()
    {
        var table = ResistanceEffectTests.Table();
        var items = Enumerable.Range(0, 16).Select(i => Stack(0, ids: [(byte)(10 + i), 0, 0]).With(_w => { _w.Weight = 0; })).ToArray();
        var character = With(items);
        var newItem = Stack(0, ids: [99, 0, 0]).With(_w => { _w.Weight = 0; });

        Assert.True(ItemRules.CannotCarryItem(character, false, newItem, table, 0));

        var stacking = Stack(3, ids: [10, 0, 0]).With(_w => { _w.Weight = 0; });
        var withStack = With([.. items.Select((item, i) => i == 0 ? item.With(_w => { _w.Quantity = 2; }) : item)]);
        Assert.False(ItemRules.CannotCarryItem(withStack, true, stacking, table, 0));
        Assert.True(ItemRules.CannotCarryItem(withStack, false, stacking.With(_w => { _w.Quantity = 0; }), table, 0));
    }

    [Fact]
    public void AnItemThatIsTooHeavyCannotBeCarried()
    {
        var table = ResistanceEffectTests.Table();
        var character = With();
        // RecalcStats counts the coins in the load, so the room is the allowance less what it works out.
        CharacterStats.Recalculate(character, table, 0);
        var load = character.Encumbrance;
        var allowance = CharacterMovement.WeightAllowance(character) + 1500 - load;
        var heavy = Stack(0).With(_w => { _w.Weight = (ushort)(allowance + 1); });
        var fits = Stack(0).With(_w => { _w.Weight = (ushort)allowance; });

        Assert.True(ItemRules.CannotCarryItem(character, false, heavy, table, 0));
        Assert.False(ItemRules.CannotCarryItem(character, false, fits, table, 0));
        Assert.True(ItemRules.CannotCarryItem(character, false, Stack(3).With(_w => { _w.Weight = (ushort)(allowance / 2); }), table, 0)); // weight times quantity
    }

    [Fact]
    public void ReadyingAnItemOfSpecialZeroGrantsItsEffectAndUnreadyingTakesItAway()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Character = creature.Character.With(_w => { _w.Effects = []; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        var item = Stack(1).With(_w => { _w.Special = 0; _w.Effect = 60; });

        engine.ToggleItemEffect(creature, item, true);
        Assert.Equal(60, Assert.Single(creature.Character.Effects).Id);

        engine.ToggleItemEffect(creature, item.With(_w => { _w.Special = 2; }), false);
        Assert.Empty(creature.Character.Effects);
    }

    [Fact]
    public void AStrengthItemWorksStrengthOutAgain()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Character = creature.Character.With(_w => { _w.Items = [Stack(1, equipped: true).With(_w => { _w.Special = 0x83; })]; _w.Effects = []; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);

        engine.ToggleItemEffect(creature, creature.Character.Items[0], true);

        Assert.Equal(18, creature.Character.Abilities[0].Current);
        Assert.Equal(100, creature.Character.ExceptionalStrength);
    }

    [Fact]
    public void UnreadyingAnItemOfSpecialNineEndsTheSpiritualHammer()
    {
        var creature = ResistanceEffectTests.Creature(0, 5);
        creature.Character = creature.Character.With(_w => { _w.Effects = [new Effect(23, 0, 255, 0)]; });
        var engine = ResistanceEffectTests.Engine(false, 1, creature);
        var item = Stack(1).With(_w => { _w.Special = 9; });

        engine.ToggleItemEffect(creature, item, true);
        Assert.Single(creature.Character.Effects);
        engine.ToggleItemEffect(creature, item, false);
        Assert.Empty(creature.Character.Effects);
    }
}
