using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class DaxItemBlockCodec
{
    public const int MaximumItems = 64;

    private readonly DaxArchiveCodec archive = new();
    private readonly ItemCollectionCodec items = new();
    private readonly ItemRecordMapper mapper = new();

    public IReadOnlyList<Item> Read(
        ReadOnlySpan<byte> dax,
        byte entryId,
        int firstItemId)
    {
        ArgumentOutOfRangeException
            .ThrowIfNegative(firstItemId);
        var entry = archive.ReadEntry(
            dax,
            entryId,
            checked(
                MaximumItems *
                ItemRecordCodec.SerializedLength));
        var records = items.Read(entry.Data);
        if (records.Count > MaximumItems)
        {
            throw new InvalidDataException(
                $"ITEM DAX entry {entryId} contains {records.Count} items; maximum is {MaximumItems}.");
        }
        return records
            .Select((record, index) =>
                RecomposeName(
                    mapper.ToDomain(
                        record,
                        new(
                            checked(firstItemId + index)))))
            .ToArray();
    }

    private static Item RecomposeName(Item item)
    {
        var ids = item.FirstNameId |
                  item.SecondNameId |
                  item.ThirdNameId;
        if (ids == 0)
        {
            return item;
        }
        var name =
            ItemDisplayNameService.Format(item);
        return item.Copy(
            item.Id,
            item.Quantity,
            item.Equipped,
            name);
    }
}
