using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class GameFontCodecTests
{
    [Fact]
    public void ReadsFontEntryFromDaxArchive()
    {
        var expected = Enumerable.Range(0, GameFontCodec.DecodedLength)
            .Select(index => checked((byte)(index % 251)))
            .ToArray();

        var actual = new GameFontCodec().Read(
            CreateArchive(GameFontCodec.EntryId, expected));

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void RejectsWrongFontLength()
    {
        var wrongLength = new byte[GameFontCodec.DecodedLength - 1];

        var exception = Assert.Throws<InvalidDataException>(
            () => new GameFontCodec().Read(
                CreateArchive(GameFontCodec.EntryId, wrongLength)));

        Assert.Contains("1416 bytes", exception.Message);
    }

    [Fact]
    public void RejectsMissingFontEntry()
    {
        var exception = Assert.Throws<KeyNotFoundException>(
            () => new GameFontCodec().Read(
                CreateArchive(200, new byte[GameFontCodec.DecodedLength])));

        Assert.Contains("201", exception.Message);
    }

    [Fact]
    public void GlyphSelectionAndBitOrientationMatchOriginalTextRenderer()
    {
        var font = Enumerable.Repeat<byte>(0, GameFontCodec.DecodedLength)
            .ToArray();
        font[1 * GameFontCodec.GlyphSize] = 0x80;
        font[32 * GameFontCodec.GlyphSize] = 0x01;

        var uppercaseA = GameFontCodec.Glyph(font, 'a');
        var space = GameFontCodec.Glyph(font, ' ');

        Assert.True(GameFontCodec.IsPixelSet(uppercaseA, 0, 0));
        Assert.False(GameFontCodec.IsPixelSet(uppercaseA, 0, 7));
        Assert.True(GameFontCodec.IsPixelSet(space, 0, 7));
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
            writer.Flush();
        }
        archive.Write(payload.ToArray());
        return archive.ToArray();
    }
}
