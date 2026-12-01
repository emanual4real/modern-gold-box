using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class ItemRecordCodec
{
    public const int SerializedLength = 63;

    public ItemRecordDto Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < SerializedLength)
        {
            throw new EndOfStreamException(
                $"A TItemRec requires {SerializedLength} bytes; only {data.Length} bytes are available.");
        }

        var reader = new LittleEndianReader(data);
        var name = PascalString40.Parse(reader.ReadBytes(PascalString40.SerializedLength));
        var record = new ItemRecordDto
        {
            Name = name,
            InUse = reader.ReadByte(),
        };

        record.SetNextPointer(reader.ReadBytes(4));
        record.SetItemType(reader.ReadByte());
        record.SetNameIds(reader.ReadBytes(3));
        record.SetCoreData(
            reader.ReadSByte(),
            reader.ReadSByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadUInt16(),
            reader.ReadByte(),
            reader.ReadUInt16());
        record.SetVariant(reader.ReadBytes(3));

        if (reader.Position != SerializedLength)
        {
            throw new InvalidOperationException($"TItemRec parsing consumed {reader.Position} bytes instead of {SerializedLength}.");
        }

        return record;
    }

    public byte[] Write(ItemRecordDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var data = new byte[SerializedLength];
        var writer = new LittleEndianWriter(data);
        writer.WriteBytes(record.SerializedName());
        writer.WriteByte(record.InUse);
        writer.WriteBytes(record.NextPointer.Span);
        writer.WriteByte(record.ItemType.Value);
        writer.WriteBytes(record.NameIds.Span);
        writer.WriteSByte(record.Plus);
        writer.WriteSByte(record.SaveBonus);
        writer.WriteByte(record.Equipped);
        writer.WriteByte(record.UnidentifiedMask);
        writer.WriteByte(record.Cursed);
        writer.WriteUInt16(record.Weight);
        writer.WriteByte(record.Quantity);
        writer.WriteUInt16(record.Value);
        writer.WriteBytes(record.Variant.Span);
        return data;
    }
}
