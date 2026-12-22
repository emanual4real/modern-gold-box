using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// CoK's dungeon arena (combatst.pas:336-495): the shared
/// <see cref="DungeonArenaBuilder"/> with CoK's terrain ids.
/// </summary>
public sealed class DungeonArenaGenerator
{
    public const byte WallOpen = DungeonArenaBuilder.WallOpen;
    public const byte WallSolid = DungeonArenaBuilder.WallSolid;
    public const byte WallDoor = DungeonArenaBuilder.WallDoor;

    // The terrain that starts a CoK arena is floor (23), and its tile 22 is
    // the floor a feature may replace (combatst.pas:488, 466).
    private static readonly DungeonArenaProfile Profile = new(
        FillTerrain: 23,
        NorthWestDoorPassageTile: 13,
        NorthEastDoorOpenTile: 1,
        IsFloor: id => SourceCombatTerrainCatalog.Get(id).TileId == 22);

    private readonly DungeonArenaBuilder builder;

    public DungeonArenaGenerator(IRandom random)
    {
        builder = new DungeonArenaBuilder(
            random ?? throw new ArgumentNullException(nameof(random)),
            Profile);
    }

    public CombatArenaState Generate(
        IDungeonArenaSource source,
        int partyX,
        int partyY) =>
        new(builder.Build(source, partyX, partyY));

    public byte WallBetween(
        IDungeonArenaSource source,
        int x,
        int y,
        GridDirection direction,
        int partyY) =>
        builder.WallBetween(source, x, y, direction, partyY);
}
