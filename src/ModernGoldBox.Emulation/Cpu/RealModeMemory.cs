namespace ModernGoldBox.Emulation.Cpu;

/// <summary>One megabyte of real-mode memory, addressed by segment and offset; linear addresses wrap at 20 bits as
/// on the 8086.</summary>
public sealed class RealModeMemory
{
    public const int Size = 0x100000;

    private readonly byte[] bytes = new byte[Size];

    public static int Linear(ushort segment, ushort offset) =>
        ((segment << 4) + offset) & (Size - 1);

    public byte Read8(ushort segment, ushort offset) =>
        bytes[Linear(segment, offset)];

    public ushort Read16(ushort segment, ushort offset) =>
        (ushort)(Read8(segment, offset) |
            (Read8(segment, (ushort)(offset + 1)) << 8));

    public void Write8(ushort segment, ushort offset, byte value) =>
        bytes[Linear(segment, offset)] = value;

    public void Write16(ushort segment, ushort offset, ushort value)
    {
        Write8(segment, offset, (byte)value);
        Write8(segment, (ushort)(offset + 1), (byte)(value >> 8));
    }

    /// <summary>Copies data to segment:0000 onwards. The data must fit in the segment.</summary>
    public void Load(ushort segment, ReadOnlySpan<byte> data)
    {
        if (data.Length > 0x10000)
        {
            throw new ArgumentException(
                "A real-mode image cannot exceed one 64 KiB segment.",
                nameof(data));
        }

        for (var index = 0; index < data.Length; index++)
        {
            Write8(segment, (ushort)index, data[index]);
        }
    }

    /// <summary>Zeroes a whole 64 KiB segment.</summary>
    public void ClearSegment(ushort segment)
    {
        for (var offset = 0; offset < 0x10000; offset++)
        {
            Write8(segment, (ushort)offset, 0);
        }
    }
}
