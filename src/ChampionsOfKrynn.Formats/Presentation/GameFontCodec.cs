using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Presentation;

public sealed class GameFontCodec
{
    public const byte EntryId = 201;
    public const int GlyphCount = 177;
    public const int GlyphSize = 8;
    public const int DecodedLength = GlyphCount * GlyphSize;

    private readonly DaxArchiveCodec dax = new();

    public byte[] Read(ReadOnlySpan<byte> archive)
    {
        var entry = dax.ReadEntry(
            archive,
            EntryId,
            DecodedLength);
        if (entry.DecodedSize != DecodedLength ||
            entry.Data.Length != DecodedLength)
        {
            throw new InvalidDataException(
                $"DAX font entry {EntryId} must decode to " +
                $"{DecodedLength} bytes, not {entry.Data.Length}.");
        }

        return entry.Data;
    }

    public static ReadOnlySpan<byte> Glyph(
        ReadOnlySpan<byte> font,
        char character)
    {
        if (font.Length != DecodedLength)
        {
            throw new ArgumentException(
                $"A game font must contain {DecodedLength} bytes.",
                nameof(font));
        }

        var normalized = character > 0xff
            ? '?'
            : char.ToUpperInvariant(character);
        var index = normalized % 64;
        return font.Slice(index * GlyphSize, GlyphSize);
    }

    public static bool IsPixelSet(
        ReadOnlySpan<byte> glyph,
        int row,
        int column)
    {
        if (glyph.Length != GlyphSize)
        {
            throw new ArgumentException(
                $"A glyph must contain {GlyphSize} rows.",
                nameof(glyph));
        }
        if ((uint)row >= (uint)GlyphSize)
        {
            throw new ArgumentOutOfRangeException(nameof(row));
        }
        if ((uint)column >= (uint)GlyphSize)
        {
            throw new ArgumentOutOfRangeException(nameof(column));
        }

        return (glyph[row] & 1 << 7 - column) != 0;
    }
}
