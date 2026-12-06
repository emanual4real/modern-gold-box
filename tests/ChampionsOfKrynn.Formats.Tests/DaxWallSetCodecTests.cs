using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DaxWallSetCodecTests
{
    [Fact]
    public void ReadsWholeWallDefinitionBlocks()
    {
        var decoded = Enumerable.Range(
                0,
                DaxWallSetCodec.BlockLength * 2)
            .Select(value => (byte)(value % 251))
            .ToArray();

        var definition = new DaxWallSetCodec().Read(
            CreateArchive(7, decoded),
            7);

        Assert.Equal(2, definition.Blocks.Count);
        Assert.Equal(7, definition.SourceId);
        Assert.Equal(7, definition.SymbolSetId);
        Assert.Equal(decoded[..DaxWallSetCodec.BlockLength],
            definition.Blocks[0]);
    }

    [Fact]
    public void RejectsPartialWallDefinitionBlock()
    {
        Assert.Throws<InvalidDataException>(
            () => new DaxWallSetCodec().Read(
                CreateArchive(
                    7,
                    new byte[DaxWallSetCodec.BlockLength - 1]),
                7));
    }

    private static byte[] CreateArchive(
        byte entryId,
        byte[] decoded)
    {
        using var payload = new MemoryStream();
        for (var offset = 0; offset < decoded.Length;)
        {
            var count = Math.Min(127, decoded.Length - offset);
            payload.WriteByte(checked((byte)(count - 1)));
            payload.Write(decoded, offset, count);
            offset += count;
        }

        using var archive = new MemoryStream();
        using (var writer = new BinaryWriter(
                   archive,
                   System.Text.Encoding.UTF8,
                   leaveOpen: true))
        {
            writer.Write((ushort)DaxArchiveCodec.EntrySize);
            writer.Write(entryId);
            writer.Write(0u);
            writer.Write(checked((ushort)decoded.Length));
            writer.Write(checked((ushort)payload.Length));
        }
        archive.Write(payload.ToArray());
        return archive.ToArray();
    }
}
