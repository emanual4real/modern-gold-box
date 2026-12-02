using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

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
