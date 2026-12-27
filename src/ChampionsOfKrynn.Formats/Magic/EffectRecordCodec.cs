using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Magic;

public sealed class EffectRecordCodec
{
    public const int SerializedLength = 9;

    public EffectRecordDto Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < SerializedLength)
        {
            throw new EndOfStreamException(
                $"A TEffectRec requires {SerializedLength} bytes; only {data.Length} bytes are available.");
        }

        var reader = new LittleEndianReader(data);
        var id = reader.ReadByte();
        var duration = reader.ReadUInt16();
        var strength = reader.ReadByte();
        var onRemove = reader.ReadByte();
        var pointer = reader.ReadBytes(4).ToArray();
        return new(EffectId.FromChampions(id), duration, strength, onRemove, pointer);
    }

    public byte[] Write(EffectRecordDto record)
    {
        ArgumentNullException.ThrowIfNull(record);
        if (record.NextPointer.Length != 4)
        {
            throw new ArgumentException("The effect next-pointer field requires 4 bytes.", nameof(record));
        }

        var data = new byte[SerializedLength];
        var writer = new LittleEndianWriter(data);
        writer.WriteByte(record.Id.ChampionsNumber);
        writer.WriteUInt16(record.Duration);
        writer.WriteByte(record.Strength);
        writer.WriteByte(record.OnRemove);
        writer.WriteBytes(record.NextPointer.Span);
        return data;
    }
}
