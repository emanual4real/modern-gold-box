using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

public sealed class DaxArchiveCodecTests
{
    [Fact]
    public void DecodesLiteralAndRepeatedRuns()
    {
        var archive = CreateArchive(
            (7, 5, [0x01, 0x41, 0x42, 0xFD, 0x43]),
            (9, 3, [0x02, 0x78, 0x79, 0x7A]));
        var codec = new DaxArchiveCodec();

        var parsed = codec.Read(archive);

        Assert.Equal([7, 9], parsed.Entries.Select(entry => entry.Id));
        Assert.Equal("ABCCC"u8.ToArray(), parsed.Entries[0].Data);
        Assert.Equal("xyz"u8.ToArray(), parsed.Entries[1].Data);
        Assert.Equal(7, codec.GetEntry(parsed, 7).Id);
    }

    [Fact]
    public void FirstDuplicateEntryMatchesSourceScan()
    {
        var parsed = new DaxArchiveCodec().Read(CreateArchive(
            (3, 1, [0x00, 0x41]),
            (3, 1, [0x00, 0x42])));

        Assert.Equal((byte)'A', parsed.Entries[0].Data[0]);
        Assert.Equal((byte)'A', new DaxArchiveCodec().GetEntry(parsed, 3).Data[0]);
    }

    // daxio.pas:LoadDax (119-): the source gives size 0 for a block the archive does not hold; here that is an exception.
    [Fact]
    public void AMissingBlockIsNotGiven()
    {
        var codec = new DaxArchiveCodec();
        var parsed = codec.Read(CreateArchive((3, 1, [0x00, 0x41])));

        Assert.Null(codec.TryGetEntry(parsed, 4));
        Assert.Throws<KeyNotFoundException>(() => codec.GetEntry(parsed, 4));
    }

    [Theory]
    [InlineData(new byte[] { 0x01 })]
    [InlineData(new byte[] { 0x01, 0x00 })]
    public void RejectsTruncatedOrInvalidDirectory(byte[] archive)
    {
        Assert.ThrowsAny<Exception>(
            () => new DaxArchiveCodec().Read(archive));
    }

    [Fact]
    public void RejectsTruncatedRun()
    {
        var archive = CreateArchive((7, 2, [0x01, 0x41]));

        var error = Assert.Throws<InvalidDataException>(
            () => new DaxArchiveCodec().Read(archive));

        Assert.Contains("truncated", error.Message);
    }

    [Fact]
    public void RejectsNonAdvancingControlByte()
    {
        var archive = CreateArchive((7, 1, [0x7F, 0x41]));

        var error = Assert.Throws<InvalidDataException>(
            () => new DaxArchiveCodec().Read(archive));

        Assert.Contains("0x7F", error.Message);
    }

    private static byte[] CreateArchive(
        params (byte Id, ushort Size, byte[] Stored)[] entries)
    {
        var directoryLength = entries.Length * DaxArchiveCodec.EntrySize;
        var data = new byte[2 + directoryLength + entries.Sum(entry => entry.Stored.Length)];
        Span<byte> destination = data;
        var writer = new LittleEndianWriter(destination);
        writer.WriteUInt16((ushort)directoryLength);
        var relativeOffset = 0;
        foreach (var entry in entries)
        {
            writer.WriteByte(entry.Id);
            writer.WriteUInt32((uint)relativeOffset);
            writer.WriteUInt16(entry.Size);
            writer.WriteUInt16((ushort)entry.Stored.Length);
            relativeOffset += entry.Stored.Length;
        }

        var payloadOffset = 2 + directoryLength;
        foreach (var entry in entries)
        {
            entry.Stored.CopyTo(data, payloadOffset);
            payloadOffset += entry.Stored.Length;
        }

        return data;
    }
}
