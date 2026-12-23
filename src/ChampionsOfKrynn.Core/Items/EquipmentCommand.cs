using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

public sealed class EquipmentCommand
{
    private readonly BaseItemCatalog baseItems;

    public EquipmentCommand(BaseItemCatalog baseItems)
    {
        this.baseItems = baseItems ??
            throw new ArgumentNullException(nameof(baseItems));
    }

    /// <param name="storedState">
    /// Check hands and slots as viewchar.pas:ToggleReadyItem does
    /// (lines 632-656): against the stored handsEquipped and equipped[]
    /// that the last RecalcStats left, which the toggle does not update.
    /// The AI's equipment pass (combatai.pas:851-896) relies on that. When
    /// false, the check recomputes them from the inventory and the toggle
    /// updates HandsEquipped.
    /// </param>
    public EquipmentToggleResult Toggle(
        Character character,
        Item item,
        bool storedState = false)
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

            var handsAfterRemoval = CalculateHands(character, item, false);
            item.Equipped = false;
            EffectRemovalResult? removal;
            try
            {
                // viewchar.pas:625-627.
                removal = EquipmentItemEffect.Apply(character, item, false);
            }
            catch (ArgumentException)
            {
                item.Equipped = true;
                throw;
            }
            if (!storedState)
            {
                character.Runtime.HandsEquipped = handsAfterRemoval;
            }
            return new(true, false, EffectRemoval: removal);
        }

        var hands = storedState
            ? character.Runtime.HandsEquipped
            : character.Inventory
                .Where(current => current.Equipped)
                .Sum(current => baseItems.Require(current.Type).Hands);
        var failure = EquipmentToggleFailure.None;
        if (hands + definition.Hands > 2)
            failure = EquipmentToggleFailure.HandsFull;

        var occupying = storedState
            ? GetStoredOccupyingItem(character, definition)
            : GetOccupyingItem(character, definition);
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
            // viewchar.pas:648-655: equipped[11] (type 30) or [12] (type 12).
            var specialOccupant = storedState
                ? character.Runtime.Equipped[item.Type.Value == 30 ? 11 : 12]
                : character.Inventory.FirstOrDefault(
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
        var handsAfterEquipping = CalculateHands(character, item, true);
        item.Equipped = true;
        try
        {
            // viewchar.pas:658-661.
            EquipmentItemEffect.Apply(character, item, true);
        }
        catch (ArgumentException)
        {
            item.Equipped = false;
            throw;
        }
        if (!storedState)
        {
            character.Runtime.HandsEquipped = handsAfterEquipping;
        }
        return new(true, true);
    }

    /// <summary>viewchar.pas:636-640: equipped[slot] for slots 0-8, equipped[10] for 9.</summary>
    private static Item? GetStoredOccupyingItem(
        Character character,
        BaseItemDefinition definition) =>
        definition.Slot switch
        {
            <= 8 => character.Runtime.Equipped[definition.Slot],
            9 => character.Runtime.Equipped[10],
            _ => null,
        };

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
        ScrollCastingRules.MatchesRobeOrder(character, item);
}
