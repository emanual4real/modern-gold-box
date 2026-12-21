namespace ChampionsOfKrynn.Formats.Maps;

/// <summary>
/// The cells of each 16x16 3D map that the party has stood in, one bit per
/// cell, kept by GEO map id. The area map shows only these.
/// </summary>
public sealed class ExploredCells
{
    /// <summary>The bytes of one map's bits.</summary>
    public const int MapLength = 32;

    private readonly SortedDictionary<byte, byte[]> maps = [];

    /// <summary>The ids of the maps with at least one explored cell.</summary>
    public IEnumerable<byte> MapIds => maps.Keys;

    public void Mark(byte mapId, int x, int y)
    {
        var (index, bit) = Locate(x, y);
        if (!maps.TryGetValue(mapId, out var cells))
        {
            cells = new byte[MapLength];
            maps.Add(mapId, cells);
        }

        cells[index] |= bit;
    }

    public bool Contains(byte mapId, int x, int y)
    {
        var (index, bit) = Locate(x, y);
        return maps.TryGetValue(mapId, out var cells) &&
            (cells[index] & bit) != 0;
    }

    /// <summary>A copy of one map's bits, row by row.</summary>
    public byte[] Export(byte mapId) =>
        maps.TryGetValue(mapId, out var cells)
            ? [.. cells]
            : new byte[MapLength];

    /// <summary>Replaces one map's bits with saved ones.</summary>
    public void Import(byte mapId, ReadOnlySpan<byte> cells)
    {
        if (cells.Length != MapLength)
        {
            throw new ArgumentException(
                $"A map has {MapLength} bytes of explored cells.",
                nameof(cells));
        }

        maps[mapId] = cells.ToArray();
    }

    private static (int Index, byte Bit) Locate(int x, int y)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(x, 15);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(y, 15);
        var cell = y * 16 + x;
        return (cell / 8, (byte)(1 << (cell % 8)));
    }
}
