using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Items;

public sealed class EquipmentCommand
{
    private readonly BaseItemCatalog baseItems;

    public EquipmentCommand(BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
    }

    public EquipmentToggleResult Toggle(
        Character character,
        Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(item);
        if (!character.Inventory.Contains(item))
        {
            throw new InvalidOperationException(
                "The item is not in the character's inventory.");
        }

        var definition = baseItems.Require(item.Type);
        if (item.Equipped)
        {
            if (item.Cursed)
            {
                return new(
                    false,
                    true,
                    EquipmentToggleFailure.Cursed);
            }

            item.Equipped = false;
            RecalculateHands(character);
            return new(true, false);
        }

        var hands = character.Inventory
            .Where(current => current.Equipped)
            .Sum(current => baseItems.Require(current.Type).Hands);
        if (hands + definition.Hands > 2)
        {
            return new(
                false,
                false,
                EquipmentToggleFailure.HandsFull);
        }

        if ((definition.ClassMask &
             character.Runtime.ClassMask) == 0)
        {
            return new(
                false,
                false,
                EquipmentToggleFailure.WrongClass);
        }

        var occupying = GetOccupyingItem(
            character,
            item,
            definition);
        if (occupying is not null)
        {
            return new(
                false,
                false,
                EquipmentToggleFailure.SlotOccupied,
                occupying.Id);
        }

        if (item.Type.Value == 39 &&
            !ScrollMatchesRobeOrder(
                character,
                item))
        {
            return new(
                false,
                false,
                EquipmentToggleFailure.WrongMagicalOrder);
        }

        if (item.Type.Value == 67 &&
            character.Identity.Race != Race.Kender)
        {
            return new(
                false,
                false,
                EquipmentToggleFailure.KenderOnly);
        }

        item.Equipped = true;
        RecalculateHands(character);
        return new(true, true);
    }

    private Item? GetOccupyingItem(
        Character character,
        Item item,
        BaseItemDefinition definition)
    {
        var equipped = character.Inventory
            .Where(current => current.Equipped)
            .ToArray();
        if (definition.Slot <= 8)
        {
            return equipped.FirstOrDefault(current =>
                baseItems.Require(current.Type).Slot ==
                definition.Slot);
        }

        if (definition.Slot == 9 &&
            equipped.Count(current =>
                baseItems.Require(current.Type).Slot == 9) >= 2)
        {
            return equipped.First(current =>
                baseItems.Require(current.Type).Slot == 9);
        }

        if (item.Type.Value == 30)
        {
            return equipped.FirstOrDefault(
                current => current.Type.Value == 30);
        }

        if (item.Type.Value == 12)
        {
            return equipped.FirstOrDefault(
                current => current.Type.Value == 12);
        }

        return null;
    }

    private void RecalculateHands(Character character) =>
        character.Runtime.HandsEquipped = checked((byte)(
            character.Inventory
                .Where(item => item.Equipped)
                .Sum(item => baseItems.Require(item.Type).Hands)));

    private static bool ScrollMatchesRobeOrder(
        Character character,
        Item item) =>
        character.Identity.RobeOrder == 1 &&
            (item.UnidentifiedMask & 0x20) != 0 ||
        character.Identity.RobeOrder == 2 &&
            (item.UnidentifiedMask & 0x10) != 0;
}
