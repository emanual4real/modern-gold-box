using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;

namespace PoolOfRadiance.Formats.Items;

/// <summary>A block of ITEM1.DAX to ITEM8.DAX: item records end to end (OVL03.PAS:1327-1355).</summary>
public static class PoolItemBlock
{
    // OVL22.PAS:2020-2025: a scroll's slot kind is above $A and below $E.
    private const int ScrollSlotAbove = 0x0A;
    private const int ScrollSlotBelow = 0x0E;

    /// <summary>The items in the order of the file.</summary>
    /// <param name="table">The base items of ITEMS, which tell which types are scrolls.</param>
    /// <exception cref="InvalidDataException">The block is not a whole number of records.</exception>
    public static IReadOnlyList<Item> Read(ReadOnlySpan<byte> block, BaseItemTable table)
    {
        if (block.Length % ItemRecord.Length != 0)
        {
            throw new InvalidDataException($"An item block holds records of {ItemRecord.Length} bytes; found {block.Length} bytes.");
        }
        var items = new Item[block.Length / ItemRecord.Length];
        for (var index = 0; index < items.Length; index++)
        {
            items[index] = ItemRecord.Read(
                block.Slice(index * ItemRecord.Length, ItemRecord.Length),
                type => table[type].Slot is > ScrollSlotAbove and < ScrollSlotBelow);
        }
        return items;
    }
}
