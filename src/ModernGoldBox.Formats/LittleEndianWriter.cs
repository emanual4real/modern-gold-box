using System.Buffers.Binary;

namespace ModernGoldBox.Formats;

public ref struct LittleEndianWriter
{
    private readonly Span<byte> destination;
    private int position;

    public LittleEndianWriter(Span<byte> destination)
    {
        this.destination = destination;
    }

    public int Position => position;
    public int Remaining => destination.Length - position;

    public void WriteByte(byte value)
    {
        EnsureAvailable(1);
        destination[position++] = value;
    }

    public void WriteSByte(sbyte value) => WriteByte(unchecked((byte)value));

    public void WriteUInt16(ushort value)
    {
        EnsureAvailable(sizeof(ushort));
        BinaryPrimitives.WriteUInt16LittleEndian(destination[position..], value);
        position += sizeof(ushort);
    }

    public void WriteInt32(int value)
    {
        EnsureAvailable(sizeof(int));
        BinaryPrimitives.WriteInt32LittleEndian(destination[position..], value);
        position += sizeof(int);
    }

    public void WriteUInt32(uint value)
    {
        EnsureAvailable(sizeof(uint));
        BinaryPrimitives.WriteUInt32LittleEndian(destination[position..], value);
        position += sizeof(uint);
    }

    public void WriteBytes(ReadOnlySpan<byte> value)
    {
        EnsureAvailable(value.Length);
        value.CopyTo(destination[position..]);
        position += value.Length;
    }

    private void EnsureAvailable(int length)
    {
        if (length > Remaining)
        {
            throw new EndOfStreamException(
                $"Cannot write {length} bytes at offset {position}; only {Remaining} bytes remain.");
        }
    }
}
