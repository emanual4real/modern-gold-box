using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DaxPictureCodecTests
{
    [Fact]
    public void ReadsPackedEgaPixelsAndFrames()
    {
        var decoded = new byte[17 + 8];
        using (var writer = new BinaryWriter(
                   new MemoryStream(decoded, writable: true)))
        {
            writer.Write((ushort)2);
            writer.Write((ushort)1);
            writer.Write((ushort)5);
            writer.Write((ushort)3);
            writer.Write((byte)1);
            writer.Write(new byte[8]);
        }
        Array.Copy(
            new byte[] { 0x01, 0x23, 0x45, 0x67, 0x89, 0xab, 0xcd, 0xef },
            0,
            decoded,
            17,
            8);

        var picture = new DaxPictureCodec().Read(
            CreateArchive(1, decoded),
            1);

        Assert.Equal(2, picture.Height);
        Assert.Equal(8, picture.PixelWidth);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7],
            picture.Frames[0][..8]
                .Select(value => (int)value));
        Assert.Equal([8, 9, 10, 11, 12, 13, 14, 15],
            picture.Frames[0][8..]
                .Select(value => (int)value));
    }

    [Fact]
    public void RejectsPictureWithTrailingData()
    {
        var decoded = new byte[18 + 4];
        decoded[0] = 1;
        decoded[2] = 1;
        decoded[8] = 1;

        Assert.Throws<InvalidDataException>(
            () => new DaxPictureCodec().Read(
                CreateArchive(2, decoded),
                2));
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
