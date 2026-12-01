using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

public sealed class LittleEndianCodecTests
{
    [Fact]
    public void ReaderAndWriterRoundTripSupportedWidths()
    {
        Span<byte> bytes = stackalloc byte[12];
        var writer = new LittleEndianWriter(bytes);
        writer.WriteByte(0x12);
        writer.WriteSByte(-7);
        writer.WriteUInt16(0x3456);
        writer.WriteInt32(unchecked((int)0xFEDCBA98));
        writer.WriteUInt32(0x89ABCDEF);

        var reader = new LittleEndianReader(bytes);

        Assert.Equal(0x12, reader.ReadByte());
        Assert.Equal(-7, reader.ReadSByte());
        Assert.Equal(0x3456, reader.ReadUInt16());
        Assert.Equal(unchecked((int)0xFEDCBA98), reader.ReadInt32());
        Assert.Equal(0x89ABCDEFu, reader.ReadUInt32());
        Assert.Equal(12, reader.Position);
    }

    [Fact]
    public void ReaderRejectsTruncatedInput()
    {
        Assert.Throws<EndOfStreamException>(() =>
        {
            var reader = new LittleEndianReader([1]);
            reader.ReadUInt16();
        });
    }

    [Fact]
    public void WriterRejectsOutputOverflow()
    {
        Assert.Throws<EndOfStreamException>(() =>
        {
            Span<byte> destination = stackalloc byte[1];
            var writer = new LittleEndianWriter(destination);
            writer.WriteUInt16(1);
        });
    }
}
