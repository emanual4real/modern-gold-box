using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Items;

/// <summary>Why an item was not readied or put away.</summary>
public enum PoolReadyRefusal
{
    None,
    WrongClass,
    SlotOccupied,
    HandsFull,
    Cursed,
}

/// <summary>What a character carries: weight, slots and readying (OVL19.PAS and RES12.PAS).</summary>
public static class PoolInventory
{
    public const byte Arrows = 0x49;
    public const byte Quarrels = 0x1C;

    private const byte HoldingNameId = 0xBA;
    private const int HeldWeight = 5000;

    public static EquippedSlots Slots(PoolCharacter character, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(character);
        return EquippedSlots.Of(character.Items, table, Arrows, Quarrels);
    }

    /// <summary>
    /// RES12.PAS:649-766, RecalcCombatValues: the items and a coin of each coin held. A readied Bag of Holding takes 5000
    /// off, but never below the weight of what is readied.
    /// </summary>
    public static int CarriedWeight(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        static int Weight(Item item) => ItemStackRules.StackWeight(item);
        var total = character.Items.Sum(Weight) + character.Coins.Sum(amount => amount);
        if (character.Items.Any(item => item.Equipped && item.NameIds[0] == HoldingNameId))
        {
            total = Math.Max(total - HeldWeight, character.Items.Where(item => item.Equipped).Sum(Weight));
        }
        return total;
    }

    /// <summary>OVL21.PAS, CarryLimit: 1500 and the strength's allowance (RES12.PAS:907-927).</summary>
    public static int Capacity(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return CarryingRules.Capacity(StrengthRules.Translated(
            character.Score(Ability.Strength), character.ExceptionalStrength));
    }

    /// <summary>OVL19.PAS:1149-1170, WouldOverloadInventory: a sixteenth item past fifteen, or too much weight.</summary>
    public static bool CannotCarry(PoolCharacter character, Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        return ItemStackRules.CannotCarry(
            character.Items.Count, false, CarriedWeight(character), Capacity(character), item);
    }

    /// <summary>
    /// OVL19.PAS:547-630, ReadyItem: readies the item, or puts a readied one away. Returns why not, and for a taken slot
    /// what is in it.
    /// </summary>
    /// <remarks>The item's own effect is the caller's to start and end (<see cref="Combat.PoolEffectEngine.ItemReadied"/>).</remarks>
    public static (PoolReadyRefusal Refusal, Item? Occupant) ToggleReady(
        PoolCharacter character, Item item, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Equipped)
        {
            if (item.Cursed)
            {
                return (PoolReadyRefusal.Cursed, null);
            }
            item.Equipped = false;
            return (PoolReadyRefusal.None, null);
        }

        var slots = Slots(character, table);
        var info = table[item.Type];
        var (failure, slot) = ReadyRules.Check(
            item.Type, info.Slot, info.Hands, info.ClassMask, slots.HandsEquipped, character.UsableItemBits,
            taken => slots[taken] is not null, Arrows, Quarrels);
        switch (failure)
        {
            case ReadyFailure.HandsFull:
                return (PoolReadyRefusal.HandsFull, null);
            case ReadyFailure.SlotOccupied:
                return (PoolReadyRefusal.SlotOccupied, slots[slot]);
            case ReadyFailure.WrongClass:
                return (PoolReadyRefusal.WrongClass, null);
            default:
                item.Equipped = true;
                return (PoolReadyRefusal.None, null);
        }
    }

    /// <summary>OVL19.PAS:657-685, HalveItem: the half goes after the stack, not readied.</summary>
    public static bool Halve(PoolCharacter character, Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        return ItemStackRules.Halve(character.Items, item);
    }

    /// <summary>
    /// The character gets a copy of the item (OVL06.PAS:74-119, AddInventoryItem); false, with nothing given, when
    /// they cannot carry it.
    /// </summary>
    // DECIDED (user, 2026-12-28): a stack joins a matching one, as in the Krynn games; the original adds a line.
    public static bool Give(PoolCharacter character, Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (CannotCarry(character, item))
        {
            return false;
        }
        var copy = item.Clone();
        character.Items.Add(copy);
        if (copy.Quantity > 0)
        {
            Join(character, copy);
        }
        return true;
    }

    /// <summary>OVL19.PAS:687-736, JoinItem.</summary>
    // DECIDED (user, 2026-12-27): OVL19.PAS:687-736 also wants equal weights; as in the Krynn games, the port does not. The
    // joined stack keeps the chosen item's weight and value.
    public static void Join(PoolCharacter character, Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ItemStackRules.Join(character.Items, item, other => character.Items.Remove(other));
    }
}
