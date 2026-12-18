using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

// portrait.pas:LoadAnimation('SPRIT', id, 1, ...), lines 104-186.
public sealed class DaxSpriteAnimationCodecTests
{
    [Fact]
    public void FramesKeepTheirOwnSizeAndOrigin()
    {
        // Lines 143-160: each frame reads its own height, width and origin;
        // SPRIT is not a delta archive (line 128), so frame 2 is not XORed.
        var decoded = new byte[1 + (21 + 8) + (21 + 4)];
        decoded[0] = 2;
        WriteFrame(decoded, 1, height: 2, originX: 2, originY: 1,
            [0x01, 0x23, 0x45, 0x67, 0x89, 0xAB, 0xCD, 0xEF]);
        WriteFrame(decoded, 30, height: 1, originX: 4, originY: 3,
            [0x11, 0x11, 0x11, 0x11]);

        var sprite = new DaxSpriteAnimationCodec().Read(
            CreateArchive(35, decoded),
            35);

        Assert.Equal(2, sprite.Frames.Count);
        Assert.Equal((2, 1, 2, 1), (sprite.Frames[0].Height,
            sprite.Frames[0].Width, sprite.Frames[0].OriginX,
            sprite.Frames[0].OriginY));
        Assert.Equal((1, 4, 3), (sprite.Frames[1].Height,
            sprite.Frames[1].OriginX, sprite.Frames[1].OriginY));
        Assert.All(sprite.Frames[1].Image.Pixels, value => Assert.Equal(1, value));
    }

    [Fact]
    public void ColorZeroIsTransparentAndThirteenIsOpaqueBlack()
    {
        // blit.pas:ExpandPicFrames masks colour 0; RemapPic then draws 13
        // as 0 (gdconsts.pas, lines 316-320; portrait.pas, lines 174-175).
        var decoded = new byte[1 + 21 + 4];
        decoded[0] = 1;
        WriteFrame(decoded, 1, height: 1, originX: 0, originY: 0,
            [0x0D, 0x5D, 0x00, 0x00]);

        var frame = new DaxSpriteAnimationCodec().Read(
            CreateArchive(1, decoded),
            1).Frames[0];

        Assert.Equal(
            [0, 0, 5, 0, 0, 0, 0, 0],
            frame.Image.Pixels.Select(value => (int)value));
        Assert.Equal(
            [true, false, false, false, true, true, true, true],
            frame.Image.Transparent);
    }

    private static void WriteFrame(
        byte[] destination,
        int offset,
        ushort height,
        short originX,
        short originY,
        byte[] packed)
    {
        using var writer = new BinaryWriter(
            new MemoryStream(destination, offset, 21 + packed.Length));
        writer.Write(0);
        writer.Write(height);
        writer.Write((ushort)1);
        writer.Write(originX);
        writer.Write(originY);
        writer.Write((byte)0);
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
