using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Formats.Items;

public static class BaseItemCatalogBuilder
{
    public static BaseItemCatalog Build(
        IReadOnlyList<BaseItemRecordDto> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        Validate(records);
        var mapper = new BaseItemRecordMapper();
        return new(
            records.Select((record, index) =>
                new KeyValuePair<ItemTypeId, BaseItemDefinition>(
                    new(checked((byte)index)),
                    mapper.ToDomain(record))));
    }

    public static ItemClassMaskCatalog BuildClassMasks(
        IReadOnlyList<BaseItemRecordDto> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        Validate(records);

        return new(
            records.Select((record, index) =>
                new KeyValuePair<ItemTypeId, byte>(
                    new(checked((byte)index)),
                    record.ClassMask)));
    }

    private static void Validate(
        IReadOnlyList<BaseItemRecordDto> records)
    {
        if (records.Count is not (BaseItemRecordCodec.ObservedItemCount or BaseItemRecordCodec.ItemCount))
        {
            throw new ArgumentException(
                $"A base-item catalog requires {BaseItemRecordCodec.ObservedItemCount} or {BaseItemRecordCodec.ItemCount} records.",
                nameof(records));
        }
    }
}
