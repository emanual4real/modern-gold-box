using System.Buffers.Binary;

namespace ModernGoldBox.Formats;

public ref struct LittleEndianReader
{
    private readonly ReadOnlySpan<byte> data;
    private int position;

    public LittleEndianReader(ReadOnlySpan<byte> data)
    {
        this.data = data;
    }

    public int Position => position;
    public int Remaining => data.Length - position;

    public byte ReadByte()
    {
        EnsureAvailable(1);
        return data[position++];
    }

    public sbyte ReadSByte() => unchecked((sbyte)ReadByte());

    public ushort ReadUInt16()
    {
        EnsureAvailable(sizeof(ushort));
        var value = BinaryPrimitives.ReadUInt16LittleEndian(data[position..]);
        position += sizeof(ushort);
        return value;
    }

    public int ReadInt32()
    {
        EnsureAvailable(sizeof(int));
        var value = BinaryPrimitives.ReadInt32LittleEndian(data[position..]);
        position += sizeof(int);
        return value;
    }

    public uint ReadUInt32()
    {
        EnsureAvailable(sizeof(uint));
        var value = BinaryPrimitives.ReadUInt32LittleEndian(data[position..]);
        position += sizeof(uint);
        return value;
    }

    public ReadOnlySpan<byte> ReadBytes(int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(length);
        EnsureAvailable(length);
        var value = data.Slice(position, length);
        position += length;
        return value;
    }

    private void EnsureAvailable(int length)
    {
        if (length > Remaining)
        {
            throw new EndOfStreamException(
                $"Cannot read {length} bytes at offset {position}; only {Remaining} bytes remain.");
        }
    }
}
