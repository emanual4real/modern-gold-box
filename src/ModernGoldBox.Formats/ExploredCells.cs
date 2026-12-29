namespace ModernGoldBox.Formats;

/// <summary>
/// The cells of each 16x16 3D map that the party has stood in, one bit per
/// cell, kept by GEO map id. The area map shows only these. Also keeps the
/// secret doors the party knows of.
/// </summary>
public sealed class ExploredCells
{
    /// <summary>The bytes of one map's bits.</summary>
    public const int MapLength = 32;

    /// <summary>The bytes of one map's revealed door sides, one a cell.</summary>
    public const int DoorsLength = 256;

    private readonly SortedDictionary<byte, byte[]> maps = [];

    private readonly SortedDictionary<byte, byte[]> doors = [];

    /// <summary>Forgets every map.</summary>
    public void Clear()
    {
        maps.Clear();
        doors.Clear();
    }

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

    /// <summary>Records that the party knows of a secret door.</summary>
    public void RevealDoor(byte mapId, int x, int y, MapFacing facing)
    {
        _ = Locate(x, y);
        if (!doors.TryGetValue(mapId, out var sides))
        {
            sides = new byte[DoorsLength];
            doors.Add(mapId, sides);
        }

        sides[y * 16 + x] |= SideBit(facing);
    }

    public bool IsDoorRevealed(byte mapId, int x, int y, MapFacing facing) =>
        doors.TryGetValue(mapId, out var sides) &&
        (sides[y * 16 + x] & SideBit(facing)) != 0;

    /// <summary>A copy of one map's revealed sides, or null for none.</summary>
    public byte[]? ExportDoors(byte mapId) =>
        doors.TryGetValue(mapId, out var sides) ? [.. sides] : null;

    /// <summary>Replaces one map's revealed sides with saved ones.</summary>
    public void ImportDoors(byte mapId, ReadOnlySpan<byte> sides)
    {
        if (sides.Length != DoorsLength)
        {
            throw new ArgumentException(
                $"A map has {DoorsLength} bytes of revealed doors.",
                nameof(sides));
        }

        doors[mapId] = sides.ToArray();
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

    private static byte SideBit(MapFacing facing) =>
        (byte)(1 << ((int)facing / 2));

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
