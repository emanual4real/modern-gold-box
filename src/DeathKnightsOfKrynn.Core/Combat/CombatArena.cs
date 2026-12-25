using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// The 50 by 25 arena a fight is played on (types.pas:TArena, cells[row, column]).
/// Each cell holds a terrain number of <see cref="CombatTerrainTable"/>.
/// </summary>
public sealed class CombatArena
{
    public const int Width = DungeonArenaBuilder.Width;
    public const int Height = DungeonArenaBuilder.Height;

    // combatst.pas:290: DKK starts a dungeon arena as terrain 22, a wall.
    private const byte DungeonFill = 22;

    // gdconsts.pas:terrain: the terrain whose code is 22 is the floor a feature may replace.
    private const byte FloorCode = 22;

    // CS-7: the two corner tiles that differ from CoK (combatst.pas:177, 231).
    private static readonly DungeonArenaProfile DungeonProfile = new(
        FillTerrain: DungeonFill,
        NorthWestDoorPassageTile: 0,
        NorthEastDoorOpenTile: 7,
        IsFloor: id => CombatTerrainTable.Get(id).TileId == FloorCode);

    private readonly byte[] cells;

    public CombatArena(byte[] cells)
    {
        ArgumentNullException.ThrowIfNull(cells);
        if (cells.Length != Width * Height)
        {
            throw new ArgumentException($"An arena has {Width * Height} cells.", nameof(cells));
        }
        this.cells = [.. cells];
    }

    /// <summary>
    /// The arena of a fight in a dungeon (combatst.pas:BuildDungeonArena, lines
    /// 77-278), built from the map around the party. Shares its builder with
    /// Champions of Krynn.
    /// </summary>
    public static CombatArena ForDungeon(IDungeonArenaSource map, int partyX, int partyY, IRandom random) =>
        new(new DungeonArenaBuilder(random, DungeonProfile).Build(map, partyX, partyY));

    /// <summary>
    /// The arena of a fight on the overland map (combatst.pas:BuildWildernessArena, lines
    /// 432-450). <paramref name="combatDecor"/> is the zone's combatDecor byte: not 0 puts
    /// a river across the arena.
    /// </summary>
    public static CombatArena ForWilderness(byte combatDecor, IRandom random) =>
        new(new WildernessArenaBuilder(random).Build(combatDecor));

    /// <summary>The terrain number of a cell.</summary>
    public byte TerrainId(int x, int y) => cells[Index(x, y)];

    public CombatTerrain Terrain(int x, int y) => CombatTerrainTable.Get(TerrainId(x, y));

    /// <summary>Sets a cell, as a feature, a fire or a cloud does.</summary>
    public void SetTerrain(int x, int y, byte terrainId)
    {
        _ = CombatTerrainTable.Get(terrainId);
        cells[Index(x, y)] = terrainId;
    }

    public byte[] ToByteArray() => [.. cells];

    private static int Index(int x, int y)
    {
        if (x is < 0 or >= Width || y is < 0 or >= Height)
        {
            throw new ArgumentOutOfRangeException(nameof(x), "The cell is off the arena.");
        }
        return y * Width + x;
    }
}
