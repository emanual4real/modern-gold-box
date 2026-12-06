using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class DaxPictureAnimationCodecTests
{
    [Fact]
    public void ReadsDeltaFramesFromPicAnimationContainer()
    {
        var decoded = new byte[1 + 2 * (21 + 4)];
        decoded[0] = 2;
        WriteFrame(decoded, 1, [0x01, 0x23, 0x45, 0x67]);
        WriteFrame(decoded, 26, [0xff, 0xff, 0x00, 0x00]);

        var picture = new DaxPictureAnimationCodec().Read(
            CreateArchive(70, decoded),
            70);

        Assert.Equal(2, picture.Frames.Count);
        Assert.Equal([10, 10], picture.FrameDurations);
        Assert.Equal(
            [0, 1, 2, 3, 4, 5, 6, 7],
            picture.Frames[0].Select(value => (int)value));
        Assert.Equal(
            [15, 14, 13, 12, 4, 5, 6, 7],
            picture.Frames[1].Select(value => (int)value));
    }

    private static void WriteFrame(
        byte[] destination,
        int offset,
        byte[] packed)
    {
        using var writer = new BinaryWriter(
            new MemoryStream(destination, offset, 21 + packed.Length));
        writer.Write(10);
        writer.Write((ushort)1);
        writer.Write((ushort)1);
        writer.Write((ushort)2);
        writer.Write((ushort)3);
        writer.Write((byte)1);
        writer.Write(new byte[8]);
        writer.Write(packed);
    }

    private static byte[] CreateArchive(
        byte entryId,
        byte[] decoded)
    {
        using var payload = new MemoryStream();
        payload.WriteByte(checked((byte)(decoded.Length - 1)));
        payload.Write(decoded);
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
