namespace ChampionsOfKrynn.Formats.Items;

public sealed class ItemCollectionCodec
{
    private readonly ItemRecordCodec itemCodec = new();

    public IReadOnlyList<ItemRecordDto> Read(ReadOnlySpan<byte> data)
    {
        EnsureWholeRecords(data.Length, ItemRecordCodec.SerializedLength, "TItemRec", ".STF");
        var records = new List<ItemRecordDto>(data.Length / ItemRecordCodec.SerializedLength);
        for (var offset = 0; offset < data.Length; offset += ItemRecordCodec.SerializedLength)
        {
            records.Add(itemCodec.Read(data.Slice(offset, ItemRecordCodec.SerializedLength)));
        }

        return records;
    }

    public byte[] Write(IReadOnlyList<ItemRecordDto> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        var result = new byte[checked(records.Count * ItemRecordCodec.SerializedLength)];
        for (var index = 0; index < records.Count; index++)
        {
            itemCodec.Write(records[index]).CopyTo(result, index * ItemRecordCodec.SerializedLength);
        }

        return result;
    }

    internal static void EnsureWholeRecords(int length, int recordLength, string recordName, string extension)
    {
        if (length % recordLength != 0)
        {
            throw new EndOfStreamException(
                $"{extension} length {length} is not a whole number of {recordName} records ({recordLength} bytes each).");
        }
    }
}
