namespace ModernGoldBox.Formats;

/// <summary>
/// An 8x8d block (sym8x8.pas:Load8x8Set): a picture one cell wide and one
/// high whose frames are the symbols, 64 pixels each.
/// </summary>
public sealed class SymbolSetCodec
{
    public const int SymbolPixels = 64;

    private readonly DaxPictureCodec pictures;

    /// <param name="countOf255IsFull">Death Knights of Krynn counts the 256th frame of a picture
    /// (docs/dev/krynn/dkk/compare/blit.md).</param>
    public SymbolSetCodec(bool countOf255IsFull = false) => pictures = new(countOf255IsFull);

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
