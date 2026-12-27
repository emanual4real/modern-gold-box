using Krynn.Core.Characters;
using Krynn.Core.Items;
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
        var equipped = character.Inventory.Where(current => current.Equipped).ToArray();
        Item? Occupant(int slot) => storedState
            ? character.Runtime.Equipped[slot]
            : slot switch
            {
                9 or 10 => equipped.Where(current => baseItems.Require(current.Type).Slot == 9).Skip(slot - 9).FirstOrDefault(),
                11 or 12 => equipped.FirstOrDefault(current => current.Type == item.Type),
                _ => equipped.FirstOrDefault(current => baseItems.Require(current.Type).Slot == slot),
            };

        var (refusal, refusedSlot) = ReadyItemRules.Check(
            new(item.Type.Value, definition.Slot, definition.Hands, definition.ClassMask, item.UnidentifiedMask),
            new(
                hands,
                (byte)character.Identity.RobeOrder,
                character.Progression.ClassLevels[(int)CharacterClass.Thief],
                character.Identity.Race == Race.Kender,
                character.Runtime.ClassMask),
            slot => Occupant(slot) is not null);
        if (refusal != ReadyRefusal.None)
        {
            return new(false, false, Failure(refusal), refusal == ReadyRefusal.SlotOccupied ? Occupant(refusedSlot)?.Id : null);
        }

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

    private static EquipmentToggleFailure Failure(ReadyRefusal refusal) => refusal switch
    {
        ReadyRefusal.WrongClass => EquipmentToggleFailure.WrongClass,
        ReadyRefusal.SlotOccupied => EquipmentToggleFailure.SlotOccupied,
        ReadyRefusal.HandsFull => EquipmentToggleFailure.HandsFull,
        ReadyRefusal.WrongMagicalOrder => EquipmentToggleFailure.WrongMagicalOrder,
        ReadyRefusal.KenderOnly => EquipmentToggleFailure.KenderOnly,
        ReadyRefusal.ThiefLevelTooLow => EquipmentToggleFailure.ThiefLevelTooLow,
        _ => throw new ArgumentOutOfRangeException(nameof(refusal), refusal, "Nothing was refused."),
    };

    private byte CalculateHands(Character character, Item changed, bool equipping) =>
        checked((byte)character.Inventory
            .Where(item => item == changed ? equipping : item.Equipped)
            .Sum(item => baseItems.Require(item.Type).Hands));
}
