using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public static class BaseItemCatalogBuilder
{
    public static ItemClassMaskCatalog BuildClassMasks(
        IReadOnlyList<BaseItemRecordDto> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        if (records.Count != BaseItemRecordCodec.ItemCount)
        {
            throw new ArgumentException(
                $"A base-item catalog requires exactly {BaseItemRecordCodec.ItemCount} records.",
                nameof(records));
        }

        return new(
            records.Select((record, index) =>
                new KeyValuePair<ItemTypeId, byte>(
                    new(checked((byte)index)),
                    record.ClassMask)));
    }
}
