namespace ModernGoldBox.Core.Items;

/// <summary>
/// What a character has equipped, by slot: <c>equipped[0..12]</c> and <c>handsEquipped</c> as CharHlp.RecalcStats fills them
/// (DKK charhlp.pas:709-745), and SlotItems and HandsInUse as RecalcCombatValues fills them (PoR RES12.PAS:649-700).
/// </summary>
// PORT DEFECT: DKK charhlp.pas:709-745 and PoR RES12.PAS:649-700 keep the slots as state that is refreshed only when the
// statistics are recalculated, so after an item is readied or removed it can be stale until then. The port builds it from the
// items when it is asked, as if they had just been recalculated.
public sealed class EquippedSlots
{
    /// <summary>Slots 0..12: 0 the weapon hand, 2 armor or shield, 9 and 10 rings, 11 arrows, 12 quarrels.</summary>
    public const int Count = 13;

    private readonly Item?[] slots = new Item?[Count];

    private EquippedSlots()
    {
    }

    /// <summary>The item in a slot, or null.</summary>
    public Item? this[int slot] => slots[slot];

    /// <summary>The hands of everything equipped, a Byte.</summary>
    public byte HandsEquipped { get; private set; }

    /// <param name="arrows">The item type that fills slot 11; each game numbers its own.</param>
    /// <param name="quarrels">The item type that fills slot 12.</param>
    public static EquippedSlots Of(IEnumerable<Item> items, BaseItemTable table, byte arrows, byte quarrels)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(table);
        var result = new EquippedSlots();
        foreach (var item in items)
        {
            if (!item.Equipped)
            {
                continue;
            }

            var info = table[item.Type];
            switch (info.Slot)
            {
                case <= 8:
                    result.slots[info.Slot] = item;
                    break;
                case 9:
                    // The first ring takes slot 9, the second slot 10, a third is not worn.
                    if (result.slots[9] is not null)
                    {
                        result.slots[10] ??= item;
                    }
                    else
                    {
                        result.slots[9] = item;
                    }

                    break;
            }

            if (item.Type == arrows)
            {
                result.slots[11] = item;
            }

            if (item.Type == quarrels)
            {
                result.slots[12] = item;
            }

            result.HandsEquipped = unchecked((byte)(result.HandsEquipped + info.Hands));
        }

        return result;
    }
}
