namespace ModernGoldBox.Core.Items;

/// <summary>GDVars.baseItems (DKK gdvars.pas:334) and Pool of Radiance's ItemTable (POOLVARS.PAS:2404): the base items by
/// item kind, 0..128.</summary>
public sealed class BaseItemTable
{
    /// <summary>The array has 129 entries.</summary>
    public const int Count = 129;

    private readonly BaseItem[] items;

    /// <param name="items">The kinds in order; a table shorter than 129 is padded with zero records.</param>
    public BaseItemTable(IReadOnlyList<BaseItem> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        if (items.Count > Count)
        {
            throw new ArgumentException($"A table holds at most {Count} base items.", nameof(items));
        }

        this.items = new BaseItem[Count];
        for (var index = 0; index < items.Count; index++)
        {
            this.items[index] = items[index];
        }
    }

    /// <summary>The record of an item kind.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The kind is past 128.</exception>
    // SOURCE DEFECT: the source indexes baseItems by a Byte (gdvars.pas:334, 0..128) with range checks off, so a
    // kind above 128 reads the memory after the array. C# has no such read, so a kind past 128 is an error.
    public BaseItem this[int itemType] =>
        itemType is >= 0 and < Count
            ? items[itemType]
            : throw new ArgumentOutOfRangeException(nameof(itemType), itemType, "The base-item table has kinds 0..128.");
}
