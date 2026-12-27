using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Items;

/// <summary>
/// What a character has equipped, by slot: the source's <c>equipped[0..12]</c> and <c>handsEquipped</c>, which
/// <c>CharHlp.RecalcStats</c> fills from the character's items (charhlp.pas, DKK, lines 709-745).
/// </summary>
// PORT DEFECT: charhlp.pas:709-745 (RecalcStats) keeps equipped[] as state that is refreshed only when RecalcStats runs, so after an item is
// readied or removed it can be stale until then. The port builds it from the items when it is asked, as if RecalcStats
// had just run. The two differ only in the moments between a change and the next RecalcStats.
public sealed class EquippedSlots
{
    /// <summary>Slots 0..12: 0 the weapon hand, 2 armor or shield, 9 and 10 rings, 11 arrows, 12 quarrels.</summary>
    public const int Count = 13;

    private const byte ArrowsType = 30;
    private const byte QuarrelsType = 12;

    private readonly Item?[] slots = new Item?[Count];

    private EquippedSlots()
    {
    }

    /// <summary>The item in a slot, or null.</summary>
    public Item? this[int slot] => slots[slot];

    /// <summary>combat.handsEquipped: the hands of everything equipped, a Byte.</summary>
    public byte HandsEquipped { get; private set; }

    /// <summary>charhlp.pas:709-745.</summary>
    public static EquippedSlots Of(DeathKnightsCharacter character, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(table);
        var result = new EquippedSlots();
        foreach (var item in character.Items)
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

            if (item.Type == ArrowsType)
            {
                result.slots[11] = item;
            }

            if (item.Type == QuarrelsType)
            {
                result.slots[12] = item;
            }

            result.HandsEquipped = unchecked((byte)(result.HandsEquipped + info.Hands));
        }

        return result;
    }
}
