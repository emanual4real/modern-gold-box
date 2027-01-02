using ModernGoldBox.Formats;

namespace ModernGoldBox.Formats.Tests;

public sealed class DaxPictureCodecTests
{
    // Death Knights of Krynn blit.pas:AllocPic and ExpandPicFrames hold 256
    // frames when the count byte is 255 (docs/dev/krynn/dkk/compare/blit.md).
    [Fact]
    public void ACountOf255IsFullWhenAskedFor()
    {
        var archive = CreateArchive(1, Picture(frames: 256, countByte: 255));

        var picture = new DaxPictureCodec(countOf255IsFull: true).Read(archive, 1);

        Assert.Equal(256, picture.Frames.Count);
        Assert.Equal(64, picture.Frames[255].Length);
        // The pixels of each frame are its nibbles, high first.
        Assert.Equal([0x1, 0x2, 0x1, 0x2, 0x1, 0x2, 0x1, 0x2], picture.Frames[0][..8]);
    }

    // Champions of Krynn counts 255 frames, so 256 frames of data do not fit.
    [Fact]
    public void ACountOf255IsAsWrittenByDefault()
    {
        var archive = CreateArchive(1, Picture(frames: 256, countByte: 255));

        Assert.Throws<InvalidDataException>(() => new DaxPictureCodec().Read(archive, 1));
    }

    // blit.pas:LoadPic: the header gives the height in scanlines, the width in eight-pixel cells, the origin and the frame count;
    // the frames follow it, four packed bytes to a cell on each scanline.
    [Fact]
    public void APictureIsReadFrameByFrame()
    {
        var data = new List<byte> { 2, 0, 2, 0, 3, 0, 4, 0, 2 };
        data.AddRange(new byte[8]);
        data.AddRange(Enumerable.Range(0, 32).Select(at => (byte)at));
        var archive = CreateArchive(7, [.. data]);

        var picture = new DaxPictureCodec().Read(archive, 7);

        Assert.Equal((2, 2, 3, 4), (picture.Height, picture.Width, picture.OriginX, picture.OriginY));
        Assert.Equal(2, picture.Frames.Count);
        // The second scanline of the first frame starts at its ninth byte; the second frame at the seventeenth.
        Assert.Equal([0x0, 0x8, 0x0, 0x9], picture.Frames[0][16..20]);
        Assert.Equal([0x1, 0x0, 0x1, 0x1], picture.Frames[1][..4]);
    }

    // The port refuses a block that is not in the archive (see the PORT DEFECT on the caller's load).
    [Fact]
    public void AMissingPictureIsRefused()
    {
        var archive = CreateArchive(1, Picture(frames: 1, countByte: 1));

        Assert.ThrowsAny<Exception>(() => new DaxPictureCodec().Read(archive, 2));
    }

    private static byte[] Picture(int frames, byte countByte)
    {
        var data = new List<byte> { 8, 0, 1, 0, 0, 0, 0, 0, countByte };
        data.AddRange(new byte[8]);
        for (var frame = 0; frame < frames; frame++)
        {
            data.AddRange(Enumerable.Repeat((byte)0x12, 32));
        }
        return [.. data];
    }

    private static byte[] CreateArchive(byte entryId, byte[] decoded)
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
        using (var writer = new BinaryWriter(archive, System.Text.Encoding.UTF8, leaveOpen: true))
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
