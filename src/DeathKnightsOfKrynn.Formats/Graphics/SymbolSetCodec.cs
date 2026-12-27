using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Graphics;

/// <summary>
/// An 8x8d block (sym8x8.pas:Load8x8Set): a picture one cell wide and one
/// high whose frames are the symbols, 64 pixels each.
/// </summary>
public sealed class SymbolSetCodec
{
    public const int SymbolPixels = 64;

    // Death Knights of Krynn counts the 256th frame of a picture (docs/krynn/dkk/compare/blit.md).
    private readonly DaxPictureCodec pictures = new(countOf255IsFull: true);

    public IReadOnlyList<byte[]> Read(ReadOnlySpan<byte> archive, byte blockId)
    {
        var picture = pictures.Read(archive, blockId);
        if (picture.Width != 1 || picture.Height != 8)
        {
            throw new InvalidDataException($"8x8d block {blockId} is not a symbol set.");
        }
        return picture.Frames;
    }
}
