namespace ModernGoldBox.Core.Items;

/// <summary>What stacking, carrying and giving up an item read of it (the item record both games share).</summary>
public interface IStackableItem
{
    byte Quantity { get; set; }

    /// <summary>The three name part ids, packed.</summary>
    int NameKey { get; }

    byte BaseType { get; }

    sbyte Plus { get; }

    sbyte SaveBonus { get; }

    bool Cursed { get; }

    bool Equipped { get; }

    ushort Weight { get; }

    /// <summary>The record's last three bytes; on a scroll they hold its spells, bit 7 for one being scribed.</summary>
    byte Charges { get; }

    byte Effect { get; }

    byte Special { get; }
}

/// <summary>viewchar.pas:CheckItemAvail: whether an item may be traded or dropped.</summary>
public enum ItemRemovalAvailability
{
    Available,
    MustUnready,

    /// <summary>A scroll holds a spell being scribed; the player is asked whether to lose it.</summary>
    PendingScribing,
}

/// <summary>viewchar.pas:HalveItem, JoinItem, CannotCarryItem and CheckItemAvail, for both Krynn games.</summary>
public static class ItemStackRules
{
    private const int MostStack = byte.MaxValue;
    private const int ItemLimit = 15;

    /// <summary>Stacks of one kind: the same names, type, plus, save bonus and curse.</summary>
    // DECIDED (user, 2026-12-21 for CoK, 2026-12-26 for DKK): the source also requires equal weight (viewchar.pas JoinItem,
    // CoK 746, DKK 760-ff; PoR OVL19.PAS:687-736, user 2026-12-27), which keeps apart otherwise identical stacks from different places. The merged stack keeps the
    // destination's weight and value.
    public static bool SameKind(IStackableItem a, IStackableItem b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        return a.NameKey == b.NameKey && a.BaseType == b.BaseType && a.Plus == b.Plus && a.SaveBonus == b.SaveBonus &&
            a.Cursed == b.Cursed;
    }

    /// <summary>
    /// JoinItem: merges into <paramref name="destination"/> each other stack of its kind that has a quantity and fewer than 2
    /// charges. When the total would pass 255 the destination is filled and the merging goes on into the stack that keeps the
    /// excess. Returns how many stacks <paramref name="remove"/> was called for.
    /// </summary>
    // SOURCE DEFECT: viewchar.pas JoinItem compares each stack's charges, effect and special with themselves where it means the
    // destination's, so stacks differing in those still merge. Kept.
    public static int Join<T>(IReadOnlyList<T> items, T destination, Action<T> remove)
        where T : class, IStackableItem
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(remove);
        var quantity = (int)destination.Quantity;
        var removed = 0;
        foreach (var candidate in items.ToArray())
        {
            if (ReferenceEquals(candidate, destination) || candidate.Quantity == 0 || candidate.Charges >= 2 ||
                !SameKind(candidate, destination))
            {
                continue;
            }

            if (quantity + candidate.Quantity <= MostStack)
            {
                quantity += candidate.Quantity;
                remove(candidate);
                removed++;
                continue;
            }

            destination.Quantity = MostStack;
            candidate.Quantity = (byte)(candidate.Quantity - (MostStack - quantity));
            destination = candidate;
            quantity = candidate.Quantity;
        }

        destination.Quantity = (byte)quantity;
        return removed;
    }

    /// <summary>HalveItem: takes half the stack, rounded down, off the item; 0, changing nothing, when it cannot be halved.</summary>
    public static byte TakeHalf(IStackableItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var half = (byte)(item.Quantity / 2);
        item.Quantity = (byte)(item.Quantity - half);
        return half;
    }

    /// <summary>
    /// HalveItem (DKK viewchar.pas; PoR OVL19.PAS:657-685): the half goes into the list after the stack, not readied. False,
    /// changing nothing, when the item is not in the list or cannot be halved.
    /// </summary>
    public static bool Halve(IList<Item> items, Item item)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(item);
        var index = items.IndexOf(item);
        var half = index < 0 ? (byte)0 : TakeHalf(item);
        if (half == 0)
        {
            return false;
        }

        var copy = item.Clone();
        copy.Quantity = half;
        copy.Equipped = false;
        items.Insert(index + 1, copy);
        return true;
    }

    /// <summary>CannotCarryItem's stacking test: a stack already carried takes the item, so it does not count against the 15.</summary>
    public static bool JoinsCarriedStack(IEnumerable<IStackableItem> items, IStackableItem item)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(item);
        return item.Quantity > 0 && items.Any(current =>
            SameKind(current, item) && current.Charges < 2 && current.Charges == item.Charges &&
            current.Effect == item.Effect && current.Special == item.Special);
    }

    /// <summary>
    /// What an item weighs: its weight, times its quantity when it has one (charhlp.pas:RecalcStats, RES12.PAS:667-673).
    /// A Word, which wraps.
    /// </summary>
    public static ushort StackWeight(IStackableItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return item.Quantity > 0 ? unchecked((ushort)(item.Weight * item.Quantity)) : item.Weight;
    }

    /// <summary>
    /// CannotCarryItem: more than 15 items carried (unless the item joins a stack), or the load with the item over
    /// <paramref name="capacity"/>.
    /// </summary>
    public static bool CannotCarry(int itemCount, bool joinsStack, long encumbrance, long capacity, IStackableItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var weight = StackWeight(item);
        return (itemCount > ItemLimit && !joinsStack) || encumbrance + weight > capacity;
    }

    /// <summary>
    /// CheckItemAvail: not while readied; a scroll (<paramref name="isScroll"/>) holding a spell being scribed asks first.
    /// </summary>
    public static ItemRemovalAvailability CheckRemoval(IStackableItem item, bool isScroll)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (item.Equipped)
        {
            return ItemRemovalAvailability.MustUnready;
        }

        return isScroll && (item.Charges | item.Effect | item.Special) > 0x7F
            ? ItemRemovalAvailability.PendingScribing
            : ItemRemovalAvailability.Available;
    }
}
