using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class EquipmentCommandTests
{
    [Fact]
    public void WrongClassOverridesEarlierHandsAndSlotFailures()
    {
        // viewchar.pas:632-660 overwrites earlier error codes with Wrong Class.
        var character = CreateCharacter();
        var held = CreateItem(3);
        held.Equipped = true;
        var candidate = CreateItem(4);
        character.AddItem(held);
        character.AddItem(candidate);
        var command = CreateCommand(
            ((byte)3, Definition(0, 2, 0x08)),
            ((byte)4, Definition(0, 1, 0x01)));

        Assert.Equal(EquipmentToggleFailure.WrongClass, command.Toggle(character, candidate).Failure);
        Assert.False(candidate.Equipped);
    }

    [Fact]
    public void EquipsAllowedItemAndUpdatesHands()
    {
        var character = CreateCharacter();
        var item = CreateItem(3, slot: 0);
        character.AddItem(item);
        var command = CreateCommand(
            ((byte)3, Definition(slot: 0, hands: 2, mask: 0x08)));

        var result = command.Toggle(character, item);

        Assert.True(result.Succeeded);
        Assert.True(item.Equipped);
        Assert.Equal(2, character.Runtime.HandsEquipped);
    }

    [Fact]
    public void RefusesHandsSlotAndClassFailures()
    {
        var character = CreateCharacter();
        var held = CreateItem(3, slot: 0);
        held.Equipped = true;
        var wrongClass = CreateItem(4, slot: 1);
        character.AddItem(held);
        character.AddItem(wrongClass);
        var command = CreateCommand(
            ((byte)3, Definition(slot: 0, hands: 2, mask: 0x08)),
            ((byte)4, Definition(slot: 1, hands: 0, mask: 0x01)));

        var newWeapon = CreateItem(5);
        character.AddItem(newWeapon);
        var handsCommand = CreateCommand(
            ((byte)3, Definition(slot: 0, hands: 2, mask: 0x08)),
            ((byte)4, Definition(slot: 1, hands: 0, mask: 0x01)),
            // viewchar.pas:632-638: an occupied slot overrides hands-full.
            ((byte)5, Definition(slot: 3, hands: 1, mask: 0x08)));
        var hands = handsCommand.Toggle(character, newWeapon);
        var wrong = command.Toggle(character, wrongClass);

        Assert.Equal(
            EquipmentToggleFailure.HandsFull,
            hands.Failure);
        Assert.Equal(
            EquipmentToggleFailure.WrongClass,
            wrong.Failure);
    }

    [Fact]
    public void RefusesOccupiedNormalSlotAndCursedRemoval()
    {
        var character = CreateCharacter();
        var first = CreateItem(3, slot: 2);
        first.Equipped = true;
        var second = CreateItem(4, slot: 2);
        character.AddItem(first);
        character.AddItem(second);
        var command = CreateCommand(
            ((byte)3, Definition(slot: 2, hands: 0, mask: 0x08)),
            ((byte)4, Definition(slot: 2, hands: 0, mask: 0x08)));

        var occupied = command.Toggle(character, second);
        Assert.Equal(
            EquipmentToggleFailure.SlotOccupied,
            occupied.Failure);
    }

    [Fact]
    public void CursedEquippedItemCannotBeRemoved()
    {
        var character = CreateCharacter();
        var item = CreateItem(3, cursed: true, slot: 0);
        item.Equipped = true;
        character.AddItem(item);
        var command = CreateCommand(
            ((byte)3, Definition(slot: 0, hands: 1, mask: 0x08)));

        var result = command.Toggle(character, item);

        Assert.Equal(
            EquipmentToggleFailure.Cursed,
            result.Failure);
        Assert.True(item.Equipped);
    }

    [Fact]
    public void SlotNineAllowsTwoItemsThenRejectsThird()
    {
        var character = CreateCharacter();
        var first = CreateItem(3, slot: 9);
        var second = CreateItem(4, slot: 9);
        var third = CreateItem(5, slot: 9);
        first.Equipped = true;
        second.Equipped = true;
        character.AddItem(first);
        character.AddItem(second);
        character.AddItem(third);
        var command = CreateCommand(
            ((byte)3, Definition(slot: 9, hands: 0, mask: 0x08)),
            ((byte)4, Definition(slot: 9, hands: 0, mask: 0x08)),
            ((byte)5, Definition(slot: 9, hands: 0, mask: 0x08)));

        var result = command.Toggle(character, third);

        Assert.Equal(
            EquipmentToggleFailure.SlotOccupied,
            result.Failure);
    }

    [Fact]
    public void HoopakRequiresKenderAndScrollRequiresRobeOrder()
    {
        var character = CreateCharacter();
        var hoopak = CreateItem(67, slot: 0);
        var scroll = CreateItem(39, slot: 8);
        character.AddItem(hoopak);
        character.AddItem(scroll);
        var command = CreateCommand(
            ((byte)67, Definition(slot: 0, hands: 1, mask: 0x08)),
            ((byte)39, Definition(slot: 8, hands: 0, mask: 0x08)));

        Assert.Equal(
            EquipmentToggleFailure.KenderOnly,
            command.Toggle(character, hoopak).Failure);
        Assert.Equal(
            EquipmentToggleFailure.WrongMagicalOrder,
            command.Toggle(character, scroll).Failure);
    }

    [Theory]
    [InlineData(0x80, 5)]
    [InlineData(0x80, 19)]
    [InlineData(0x80, 24)]
    [InlineData(0x80, 92)]
    [InlineData(0x80, 102)]
    [InlineData(0x80, 109)]
    [InlineData(0x82, 5)]
    [InlineData(0x82, 19)]
    [InlineData(0x82, 24)]
    [InlineData(0x82, 92)]
    [InlineData(0x82, 102)]
    [InlineData(0x82, 109)]
    public void EquipmentGrantsAndRemovesEffectsWithEmptyRemovalHandlers(byte special, byte effectId)
    {
        // viewchar.pas:598-603,621-628,658-665; effhndlr.pas:2111-2119,2127-2235;
        // fxengine.pas:274-304,637-657: append permanent effect and remove the first match.
        var character = CreateCharacter();
        var existing = new ActiveEffect(new(effectId), 12, 4, 0);
        character.AddEffect(existing);
        var item = new Item(new(3), "Special", new(3), new StandardItemData(0, new(effectId), special));
        character.AddItem(item);
        var command = CreateCommand((3, Definition(0, 1, 0x08)));

        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.True(item.Equipped);
        Assert.Equal(new ActiveEffect(new(effectId), 0, 255, 1), character.Effects[1]);
        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.False(item.Equipped);
        Assert.Equal(new ActiveEffect(new(effectId), 0, 255, 1), Assert.Single(character.Effects));
        Assert.Equal(0, character.Runtime.HandsEquipped);
    }

    [Fact]
    public void TwoGrantedItemsPreserveDistinctNodesAndRemoveOneAtATime()
    {
        // effhndlr.pas:2111-2119 appends permanent item effects.
        // Unloading one item removes the first matching node only.
        var character = CreateCharacter();
        var first = new Item(
            new(3),
            "Special one",
            new(3),
            new StandardItemData(0, KnownEffectIds.DetectInvisibility, 0x80));
        var second = new Item(
            new(4),
            "Special two",
            new(4),
            new StandardItemData(0, KnownEffectIds.DetectInvisibility, 0x80));
        character.AddItem(first);
        character.AddItem(second);
        var command = CreateCommand(
            ((byte)3, Definition(0, 1, 0x08)),
            ((byte)4, Definition(1, 1, 0x08)));

        Assert.True(command.Toggle(character, first).Succeeded);
        Assert.True(command.Toggle(character, second).Succeeded);
        Assert.Equal(2, character.Effects.Count(effect =>
            effect.Id == KnownEffectIds.DetectInvisibility));

        Assert.True(command.Toggle(character, first).Succeeded);
        Assert.Single(character.Effects,
            effect => effect.Id == KnownEffectIds.DetectInvisibility);
    }

    [Theory]
    [InlineData(0x81)]
    [InlineData(0x88)]
    public void ExplicitNoOpSpecialKindsLeaveEffectsUnchanged(byte special)
    {
        // viewchar.pas:604,608: kinds 1 and 8 have empty toggle branches.
        var character = CreateCharacter();
        var item = new Item(new(3), "Special", new(3), new StandardItemData(0, new(23), special));
        character.AddItem(item);
        var command = CreateCommand((3, Definition(0, 1, 0x08)));

        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Empty(character.Effects);
    }

    [Theory]
    [InlineData(0x80, 13)]
    [InlineData(0x82, 15)]
    [InlineData(0x86, 24)]
    public void UnsupportedSpecialEffectsAreRejectedWithoutMutation(byte special, byte effectId)
    {
        var character = CreateCharacter();
        var item = new Item(new(3), "Special", new(3), new StandardItemData(0, new(effectId), special));
        character.AddItem(item);
        var command = CreateCommand((3, Definition(0, 1, 0x08)));

        Assert.Equal(EquipmentToggleFailure.UnsupportedSpecialEffect, command.Toggle(character, item).Failure);
        Assert.False(item.Equipped);
        Assert.Empty(character.Effects);
        Assert.Equal(0, character.Runtime.HandsEquipped);

        item.Equipped = true;
        character.Runtime.HandsEquipped = 1;
        Assert.Equal(EquipmentToggleFailure.UnsupportedSpecialEffect, command.Toggle(character, item).Failure);
        Assert.True(item.Equipped);
        Assert.Empty(character.Effects);
        Assert.Equal(1, character.Runtime.HandsEquipped);
    }

    [Fact]
    public void EquipmentRemovalRunsImplementedItemBackedCallback()
    {
        // viewchar.pas:598-603 and effhndlr.pas:2111-2119 route kind 0/2
        // through the item override; fxengine.pas:274-304 then dispatches the
        // granted node's normal removal handler.
        var character = CreateCharacter();
        character.Abilities[Ability.Strength] = new(10, 20);
        character.AddEffect(new(
            KnownEffectIds.StrengthBonusTwelve,
            1,
            120,
            0));
        var item = new Item(
            new(3),
            "Strength item",
            new(3),
            new StandardItemData(
                0,
                KnownEffectIds.StrengthBonusTwelve,
                0x82));
        character.AddItem(item);
        var command = CreateCommand((3, Definition(0, 1, 0x08)));

        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Equal(2, character.Effects.Count);
        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.Single(character.Effects);
        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.StrengthBonusTwelve,
                0,
                255,
                1),
            Assert.Single(character.Effects));
        Assert.Equal(27, character.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void SpecialKindNineRemovesSpiritualHammerEffectOnlyOnUnequip()
    {
        // viewchar.pas:605-606 leaves kind 9 alone when equipped and removes
        // effect 23 through its handler when unequipped.
        var character = CreateCharacter();
        var item = new Item(
            new(3),
            "Hammer relic",
            new(3),
            new StandardItemData(0, new(0), 0x89));
        character.AddItem(item);
        character.AddEffect(new(
            KnownEffectIds.SpiritualHammer,
            0,
            255,
            1));
        var command = CreateCommand((3, Definition(0, 1, 0x08)));

        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.True(character.HasEffect(KnownEffectIds.SpiritualHammer));
        Assert.True(command.Toggle(character, item).Succeeded);
        Assert.False(character.HasEffect(KnownEffectIds.SpiritualHammer));
    }

    [Fact]
    public void ScrollVariantOverlaysSpecialAndEffectBytes()
    {
        // types.pas:34-39 overlays spells[2..3] with effect and special.
        var character = CreateCharacter();
        var scroll = new Item(new(40), "Scroll", new(40), new ScrollData(
            new(new(0), false), new(new(24), false), new(new(2), true)));
        character.AddItem(scroll);
        var command = CreateCommand((40, Definition(0, 1, 0x08)));

        Assert.True(command.Toggle(character, scroll).Succeeded);
        Assert.Equal(new ActiveEffect(new(24), 0, 255, 1), Assert.Single(character.Effects));
        Assert.True(command.Toggle(character, scroll).Succeeded);
        Assert.Empty(character.Effects);
    }

    [Fact]
    public void NormalValidationPrecedesUnsupportedEffectFailure()
    {
        // viewchar.pas:632-660 checks class before applying an item effect.
        var character = CreateCharacter();
        var item = new Item(new(3), "Special", new(3), new StandardItemData(0, new(23), 0x80));
        character.AddItem(item);
        var command = CreateCommand((3, Definition(0, 0, 0x01)));

        Assert.Equal(EquipmentToggleFailure.WrongClass, command.Toggle(character, item).Failure);
        Assert.False(item.Equipped);
    }

    [Fact]
    public void MissingEquippedDefinitionDoesNotPartiallyRemoveEffect()
    {
        var character = CreateCharacter();
        var item = new Item(new(3), "Special", new(3), new StandardItemData(0, new(24), 0x80))
        {
            Equipped = true,
        };
        var unknown = CreateItem(4);
        unknown.Equipped = true;
        character.AddItem(item);
        character.AddItem(unknown);
        character.AddEffect(new(new(24), 0, 255, 1));
        character.Runtime.HandsEquipped = 2;
        var command = CreateCommand((3, Definition(0, 1, 0x08)));

        Assert.Throws<InvalidOperationException>(() => command.Toggle(character, item));
        Assert.True(item.Equipped);
        Assert.Single(character.Effects);
        Assert.Equal(2, character.Runtime.HandsEquipped);
    }

    private static Character CreateCharacter()
    {
        var character = new Character(
            new(
                new(1),
                "Equipper",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new());
        character.Runtime.ClassMask = 0x08;
        return character;
    }

    private static EquipmentCommand CreateCommand(
        params (byte Type, BaseItemDefinition Definition)[] rows) =>
        new(new(
            rows.Select(row =>
                new KeyValuePair<ItemTypeId, BaseItemDefinition>(
                    new(row.Type),
                    row.Definition))));

    private static Item CreateItem(
        byte type,
        bool cursed = false,
        byte slot = 0) =>
        new(
            new(type),
            $"Item {type}",
            new(type),
            new StandardItemData(0, new(0), 0))
        {
            Cursed = cursed,
        };

    private static BaseItemDefinition Definition(
        byte slot,
        byte hands,
        byte mask) =>
        new(
            slot,
            hands,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0,
            mask,
            0);

}
