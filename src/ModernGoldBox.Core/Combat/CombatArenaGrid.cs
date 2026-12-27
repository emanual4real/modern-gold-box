namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The arena a fight is played on: 50 by 25 cells, each holding a terrain number of the game's table
/// (types.pas:TArena, <c>cells[row, column]</c>, the same record in CoK and DKK; shared-combat-plan.md C1).
/// The game's <see cref="ICombatPolicy"/> gives the terrain each number stands for.
/// </summary>
public class CombatArenaGrid
{
    public const int Width = DungeonArenaBuilder.Width;
    public const int Height = DungeonArenaBuilder.Height;
    public const int CellCount = Width * Height;

    private readonly byte[] cells;

    /// <summary>An arena whose every cell is <paramref name="fill"/>.</summary>
    public CombatArenaGrid(ICombatPolicy policy, byte fill)
    {
        ArgumentNullException.ThrowIfNull(policy);
        Policy = policy;
        _ = policy.GetTerrain(fill);
        cells = new byte[CellCount];
        Array.Fill(cells, fill);
    }

    /// <summary>
    /// An arena from its cells, a row at a time (index = y * <see cref="Width"/> + x). The cells are not checked against the
    /// terrain table: DKK builds blank arenas of terrain 0 before its builders fill them, and a game that wants the check
    /// makes it (CoK's <c>CombatArenaState</c>).
    /// </summary>
    public CombatArenaGrid(ICombatPolicy policy, ReadOnlySpan<byte> cells)
    {
        ArgumentNullException.ThrowIfNull(policy);
        if (cells.Length != CellCount)
        {
            throw new ArgumentException($"An arena has {CellCount} cells.", nameof(cells));
        }
        Policy = policy;
        this.cells = cells.ToArray();
    }

    public ICombatPolicy Policy { get; }

    public static bool IsOnArena(int x, int y) => x is >= 0 and < Width && y is >= 0 and < Height;

    /// <summary>The terrain number of a cell.</summary>
    public byte TerrainId(int x, int y) => cells[Index(x, y)];

    public CombatTerrain Terrain(int x, int y) => Policy.GetTerrain(TerrainId(x, y));

    /// <summary>The cost to enter a cell, or null for an impassable cell (movement cost 255).</summary>
    public int? MovementCost(int x, int y)
    {
        var cost = Terrain(x, y).MovementCost;
        return cost == byte.MaxValue ? null : cost;
    }

    /// <summary>Sets a cell, as a feature, a body, a fire or a cloud does.</summary>
    public void SetTerrain(int x, int y, byte terrainId)
    {
        _ = Policy.GetTerrain(terrainId);
        cells[Index(x, y)] = terrainId;
    }

    public bool IsStinkingCloud(int x, int y) => TerrainId(x, y) == Policy.SpecialTerrains.StinkingCloud;

    public byte[] ToByteArray() => [.. cells];

    private static int Index(int x, int y)
    {
        if (!IsOnArena(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The cell is off the arena.");
        }
        return y * Width + x;
    }
}
