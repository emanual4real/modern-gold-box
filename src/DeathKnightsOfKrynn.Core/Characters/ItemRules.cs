using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Items;
using ModernGoldBox.Core.Items;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>
/// The item rules with no screen: viewchar.pas (DKK) JoinItem (HalveItem, CheckItemAvail and CannotCarryItem are here too) and
/// magic.pas:ItemReadable. Each returns the changed character.
/// </summary>
public static class ItemRules
{
    private const byte Scroll = 39;
    private const byte ScrollCase = 40;

    /// <summary>magic.pas:ItemReadable: a scroll (type 39) or a scroll case (40).</summary>
    public static bool ItemReadable(Item? item) => item is { Type: Scroll or ScrollCase };

    /// <summary>ViewChar.JoinItem (<see cref="ItemStackRules.Join"/>) on the character's items.</summary>
    public static void JoinItem(DeathKnightsCharacter character, Item destination)
    {
        var items = character.Items.ToList();
        if (!items.Contains(destination))
        {
            return;
        }

        ItemStackRules.Join(items.ToArray(), destination, joined => items.Remove(joined));
        character.Items = items;
    }

    /// <summary>
    /// ViewChar.HalveItem: splits a stack: the new stack, put after the item, has half (rounded down) and is not readied. False, with
    /// the character unchanged, when there is no half ("Can't halve that").
    /// </summary>
    // Unimplemented: the "Can't halve that" message (CharHlp.PrintBottomLine); the slot pool and heap allocation of the new item.
    public static bool HalveItem(DeathKnightsCharacter character, Item item)
    {
        var items = character.Items.ToList();
        var index = items.FindIndex(other => ReferenceEquals(other, item));
        var half = index < 0 ? (byte)0 : ItemStackRules.TakeHalf(item);
        if (half == 0)
        {
            return false;
        }

        items.Insert(index + 1, item.With(_w => { _w.Quantity = half; _w.Equipped = false; }));
        character.Items = items;
        return true;
    }

    /// <summary>
    /// ViewChar.CheckItemAvail: whether an item may be traded or dropped: not while readied; and a scroll or case that holds a spell (charges,
    /// effect or special above $7F) only when the player agrees to lose it (<paramref name="confirmLoss"/>).
    /// </summary>
    // Unimplemented: the "Must be unreadied" message and the screen of the question (the scribe message, MenuCore.YesNoMenu).
    public static bool CheckItemAvail(Item item, Func<bool> confirmLoss)
    {
        return ItemStackRules.CheckRemoval(item, ItemReadable(item)) switch
        {
            ItemRemovalAvailability.MustUnready => false,
            ItemRemovalAvailability.PendingScribing => confirmLoss(),
            _ => true,
        };
    }

    /// <summary>
    /// ViewChar.CannotCarryItem: true when taking the item would be too many (more than 15 items, unless it joins a stack of the same kind)
    /// or too heavy (the load, with the item's weight times its quantity, over the weight allowance plus 1500). The statistics are worked out first.
    /// </summary>
    public static bool CannotCarryItem(
        DeathKnightsCharacter character, bool mayStack, Item item, BaseItemTable table, byte partyMoveModifier)
    {
        CharacterStats.Recalculate(character, table, partyMoveModifier);
        return ItemStackRules.CannotCarry(
            character.ItemCount,
            mayStack && ItemStackRules.JoinsCarriedStack(character.Items, item),
            character.Encumbrance,
            CharacterMovement.WeightAllowance(character) + 1500,
            item);
    }
}
