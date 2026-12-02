using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Items;

public sealed class BaseItemRecordCodec
{
    public const int SerializedLength = 16;
    public const int HeaderLength = 2;
    public const int ItemCount = 129;
    public const int FileLength = HeaderLength + ItemCount * SerializedLength;
    public const int ObservedItemCount = 128;
    public const int ObservedFileLength = HeaderLength + ObservedItemCount * SerializedLength;

    public BaseItemRecordDto Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < SerializedLength)
        {
            throw new EndOfStreamException(
                $"A TBaseItem requires {SerializedLength} bytes; only {data.Length} bytes are available.");
        }

        var reader = new LittleEndianReader(data);
        var record = new BaseItemRecordDto(
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadSByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadSByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte(),
            reader.ReadByte());
        if (reader.Position != SerializedLength)
        {
            throw new InvalidOperationException(
                $"TBaseItem parsing consumed {reader.Position} bytes instead of {SerializedLength}.");
        }

        return record;
    }

    public IReadOnlyList<BaseItemRecordDto> ReadItemsFile(
        ReadOnlySpan<byte> data)
    {
        if (data.Length is not (FileLength or ObservedFileLength))
        {
            throw new InvalidDataException(
                $"The ITEMS file must be {ObservedFileLength} or {FileLength} bytes; found {data.Length}.");
        }

        var records = new BaseItemRecordDto[(data.Length - HeaderLength) / SerializedLength];
        for (var index = 0; index < records.Length; index++)
        {
            records[index] = Read(
                data.Slice(
                    HeaderLength + index * SerializedLength,
                    SerializedLength));
        }

        return records;
    }

    public byte[] Write(BaseItemRecordDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var data = new byte[SerializedLength];
        var writer = new LittleEndianWriter(data);
        writer.WriteByte(record.Slot);
        writer.WriteByte(record.Hands);
        writer.WriteByte(record.LargeDamageRolls);
        writer.WriteByte(record.LargeDamageDice);
        writer.WriteSByte(record.LargeDamageModifier);
        writer.WriteByte(record.RateOfFire);
        writer.WriteByte(record.ArmorDescription);
        writer.WriteByte(record.DefenseFlags);
        writer.WriteByte(record.WeaponFlag);
        writer.WriteByte(record.SmallDamageRolls);
        writer.WriteByte(record.SmallDamageDice);
        writer.WriteSByte(record.SmallDamageModifier);
        writer.WriteByte(record.Range);
        writer.WriteByte(record.ClassMask);
        writer.WriteByte(record.Properties);
        writer.WriteByte(record.PropertiesTail);
        return data;
    }
}
