namespace ModernGoldBox.Core.Combat;

/// <summary>
/// One entry of a game's combat terrain table (CoK types.pas TTerrainRec and gdconsts.pas terrainInfo; DKK types.pas TTerrain
/// and gdconsts.pas terrain, lines 1501-1560: the same four bytes in both). The table itself is per game (decisions CM-8
/// and P-1: the entry numbers index each game's own tile set).
/// </summary>
/// <param name="MovementCost">What a step onto the cell costs; 255 cannot be entered.</param>
/// <param name="Clearance">How much room the cell leaves for a large creature.</param>
/// <param name="Blocking">0 open, 2 blocks sight and shots.</param>
/// <param name="TileId">The tile the picture uses (CoK <c>tileId</c>, DKK <c>code</c>).</param>
public readonly record struct CombatTerrain(byte MovementCost, byte Clearance, byte Blocking, byte TileId)
{
    public const byte Impassable = 255;

    public bool IsPassable => MovementCost != Impassable;
}
