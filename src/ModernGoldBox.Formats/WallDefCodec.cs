namespace ModernGoldBox.Formats;

/// <summary>
/// A WALLDEF block (view3d.pas:LoadWallSet, lines 444-500): whole entries of
/// five wall types, each a row of 156 symbol numbers, one per cell of the
/// view's slices (gdconsts.pas:sliceSymbolStart).
/// </summary>
public sealed class WallDefCodec
{
    public const int RowLength = 156;
    public const int RowsPerEntry = 5;
    public const int EntryLength = RowLength * RowsPerEntry;
    public const int MaximumEntries = 4;

    private readonly DaxArchiveCodec dax = new();

    /// <summary>The block as its entries of five rows each.</summary>
    public IReadOnlyList<byte[][]> Read(ReadOnlySpan<byte> archive, byte blockId)
    {
        var data = dax.ReadEntry(archive, blockId, EntryLength * MaximumEntries).Data;
        if (data.Length == 0 || data.Length % EntryLength != 0)
        {
            throw new InvalidDataException(
                $"WALLDEF block {blockId} must hold whole {EntryLength}-byte entries.");
        }
        var entries = new List<byte[][]>();
        for (var offset = 0; offset < data.Length; offset += EntryLength)
        {
            var rows = new byte[RowsPerEntry][];
            for (var row = 0; row < RowsPerEntry; row++)
            {
                rows[row] = data.AsSpan(offset + row * RowLength, RowLength).ToArray();
            }
            entries.Add(rows);
        }
        return entries;
    }

}
