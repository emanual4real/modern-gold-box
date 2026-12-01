namespace ChampionsOfKrynn.Formats.Items;

public sealed class MonsterItemCollectionCodec
{
    private const int OpaqueNameLength = 41;
    private readonly ItemRecordCodec itemCodec = new();

    public IReadOnlyList<ItemRecordDto> Read(ReadOnlySpan<byte> data)
    {
        ItemCollectionCodec.EnsureWholeRecords(
            data.Length,
            ItemRecordCodec.SerializedLength,
            "TItemRec",
            "MONxITM.DAX");
        var records = new List<ItemRecordDto>(
            data.Length / ItemRecordCodec.SerializedLength);
        Span<byte> normalized = stackalloc byte[
            ItemRecordCodec.SerializedLength];
        for (var offset = 0;
             offset < data.Length;
             offset += ItemRecordCodec.SerializedLength)
        {
            var source = data.Slice(
                offset,
                ItemRecordCodec.SerializedLength);
            source.CopyTo(normalized);
            normalized[0] = 0;
            normalized.Slice(1, OpaqueNameLength - 1).Clear();
            var record = itemCodec.Read(normalized);
            record.Name = PascalString40.Create(
                $"Monster item {offset / ItemRecordCodec.SerializedLength + 1}");
            records.Add(record);
        }

        return records;
    }
}
