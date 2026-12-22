using DeathKnightsOfKrynn.Core.Items;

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

    // The stacking test of JoinItem (viewchar.pas:JoinItem) and CannotCarryItem: the same name ids, type, plus, save bonus, curse and
    // weight; the charges, effect and special tests the source writes compare an item with itself in JoinItem, so there they always pass.
    private static bool SameKind(Item a, Item b) =>
        a.NameIds.SequenceEqual(b.NameIds) && a.Type == b.Type && a.Plus == b.Plus && a.SaveBonus == b.SaveBonus
        && a.Cursed == b.Cursed && a.Weight == b.Weight;

    /// <summary>
    /// ViewChar.JoinItem: merges into <paramref name="destination"/> each other stack of the character's with a quantity and the same
    /// kind and fewer than 2 charges. When the total would pass 255 the destination is filled to 255 and the merging goes on into the
    /// stack that keeps the excess.
    /// </summary>
    // SOURCE DEFECT: viewchar.pas JoinItem tests `current^.charges = current^.charges`, `current^.effect = current^.effect` and `current^.special =
    // current^.special`, which always hold, where it means to compare them with the destination's; so stacks differing in those still
    // merge. Kept.
    public static DeathKnightsCharacter JoinItem(DeathKnightsCharacter character, Item destination)
    {
        var items = character.Items.ToList();
        var destinationIndex = items.FindIndex(item => ReferenceEquals(item, destination));
        if (destinationIndex < 0)
        {
            return character;
        }

        unchecked
        {
            var quantity = (int)destination.Quantity;
            var remaining = items.ToList();
            foreach (var current in remaining)
            {
                var currentIndex = items.FindIndex(item => ReferenceEquals(item, current));
                if (currentIndex == destinationIndex || currentIndex < 0 || current.Quantity == 0
                    || !SameKind(current, items[destinationIndex]) || current.Charges >= 2)
                {
                    continue;
                }

                if (quantity + current.Quantity <= 255)
                {
                    quantity += current.Quantity;
                    items.RemoveAt(currentIndex);
                    if (currentIndex < destinationIndex)
                    {
                        destinationIndex--;
                    }
                }
                else
                {
                    items[destinationIndex] = items[destinationIndex] with { Quantity = 255 };
                    var left = (byte)(current.Quantity - (255 - quantity));
                    items[currentIndex] = current with { Quantity = left };
                    quantity = left;
                    destinationIndex = currentIndex;
                }
            }

            items[destinationIndex] = items[destinationIndex] with { Quantity = (byte)quantity };
        }

        return character with { Items = items };
    }

    /// <summary>
    /// ViewChar.HalveItem: splits a stack: the new stack, put after the item, has half (rounded down) and is not readied. False, with
    /// the character unchanged, when there is no half ("Can't halve that").
    /// </summary>
    // Unimplemented: the "Can't halve that" message (CharHlp.PrintBottomLine); the slot pool and heap allocation of the new item.
    public static (DeathKnightsCharacter Character, bool Halved) HalveItem(DeathKnightsCharacter character, Item item)
    {
        var index = character.Items.ToList().FindIndex(other => ReferenceEquals(other, item));
        var half = (byte)(item.Quantity / 2);
        if (index < 0 || half == 0)
        {
            return (character, false);
        }

        var items = character.Items.ToList();
        items[index] = item with { Quantity = (byte)(item.Quantity - half) };
        items.Insert(index + 1, item with { Quantity = half, Equipped = false });
        return (character with { Items = items }, true);
    }

    /// <summary>
    /// ViewChar.CheckItemAvail: whether an item may be traded or dropped: not while readied; and a scroll or case that holds a spell (charges,
    /// effect or special above $7F) only when the player agrees to lose it (<paramref name="confirmLoss"/>).
    /// </summary>
    // Unimplemented: the "Must be unreadied" message and the screen of the question (the scribe message, MenuCore.YesNoMenu).
    public static bool CheckItemAvail(Item item, Func<bool> confirmLoss)
    {
        if (item.Equipped)
        {
            return false;
        }

        if (!ItemReadable(item))
        {
            return true;
        }

        return item.Charges > 0x7F || item.Effect > 0x7F || item.Special > 0x7F ? confirmLoss() : true;
    }

    /// <summary>
    /// ViewChar.CannotCarryItem: true when taking the item would be too many (more than 15 items, unless it joins a stack of the same kind)
    /// or too heavy (the load, with the item's weight times its quantity, over the weight allowance plus 1500). The statistics are worked out first.
    /// </summary>
    public static bool CannotCarryItem(
        DeathKnightsCharacter character, bool mayStack, Item item, BaseItemTable table, byte partyMoveModifier)
    {
        character = CharacterStats.Recalculate(character, table, partyMoveModifier).Character;
        var duplicate = false;
        if (item.Quantity > 0 && mayStack)
        {
            duplicate = character.Items.Any(current => SameKind(current, item) && current.Charges == item.Charges && current.Charges < 2
                && current.Effect == item.Effect && current.Special == item.Special);
        }

        var cannot = character.ItemCount > 15 && !duplicate;
        var weight = (int)item.Weight;
        if (item.Quantity > 0)
        {
            weight = unchecked((ushort)(weight * item.Quantity));
        }

        return cannot || character.Encumbrance + weight > CharacterMovement.WeightAllowance(character) + 1500;
    }
}
