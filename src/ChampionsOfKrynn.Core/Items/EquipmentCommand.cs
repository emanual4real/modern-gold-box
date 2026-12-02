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
            if (!EquipmentItemEffect.IsSupported(item))
                return new(false, true, EquipmentToggleFailure.UnsupportedSpecialEffect);

            var handsAfterRemoval = CalculateHands(character, item, false);
            item.Equipped = false;
            try
            {
                EquipmentItemEffect.Apply(character, item, false);
            }
            catch (ArgumentException)
            {
                item.Equipped = true;
                throw;
            }
            character.Runtime.HandsEquipped = handsAfterRemoval;
            return new(true, false);
        }

        var hands = character.Inventory
            .Where(current => current.Equipped)
            .Sum(current => baseItems.Require(current.Type).Hands);
        var failure = EquipmentToggleFailure.None;
        if (hands + definition.Hands > 2)
            failure = EquipmentToggleFailure.HandsFull;

        var occupying = GetOccupyingItem(
            character,
            definition);
        if (occupying is not null)
            failure = EquipmentToggleFailure.SlotOccupied;

        if (item.Type.Value == 39 &&
            !ScrollMatchesRobeOrder(
                character,
                item))
            failure = EquipmentToggleFailure.WrongMagicalOrder;

        if (item.Type.Value == 67 &&
            character.Identity.Race != Race.Kender)
            failure = EquipmentToggleFailure.KenderOnly;

        if (item.Type.Value is 30 or 12)
        {
            var specialOccupant = character.Inventory.FirstOrDefault(
                current => current.Equipped && current.Type == item.Type);
            if (specialOccupant is not null)
            {
                occupying = specialOccupant;
                failure = EquipmentToggleFailure.SlotOccupied;
            }
        }

        if ((definition.ClassMask & character.Runtime.ClassMask) == 0)
            failure = EquipmentToggleFailure.WrongClass;
        if (failure != EquipmentToggleFailure.None)
            return new(false, false, failure, failure == EquipmentToggleFailure.SlotOccupied ? occupying?.Id : null);
        if (!EquipmentItemEffect.IsSupported(item))
            return new(false, false, EquipmentToggleFailure.UnsupportedSpecialEffect);

        var handsAfterEquipping = CalculateHands(character, item, true);
        item.Equipped = true;
        try
        {
            EquipmentItemEffect.Apply(character, item, true);
        }
        catch (ArgumentException)
        {
            item.Equipped = false;
            throw;
        }
        character.Runtime.HandsEquipped = handsAfterEquipping;
        return new(true, true);
    }

    private Item? GetOccupyingItem(
        Character character,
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

        return null;
    }

    private byte CalculateHands(Character character, Item changed, bool equipping) =>
        checked((byte)character.Inventory
            .Where(item => item == changed ? equipping : item.Equipped)
            .Sum(item => baseItems.Require(item.Type).Hands));

    private static bool ScrollMatchesRobeOrder(
        Character character,
        Item item) =>
        character.Identity.RobeOrder == 1 &&
            (item.UnidentifiedMask & 0x20) != 0 ||
        character.Identity.RobeOrder == 2 &&
            (item.UnidentifiedMask & 0x10) != 0;
}
