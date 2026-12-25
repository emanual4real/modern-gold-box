using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// DKK's arena: the shared <see cref="CombatArenaGrid"/> read through <see cref="CombatTerrainTable"/>, with DKK's dungeon
/// and wilderness builders.
/// </summary>
public sealed class CombatArena : CombatArenaGrid
{
    private static readonly DeathKnightsCombatPolicy DeathKnightsPolicy = new();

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

    public CombatArena(byte[] cells)
        : base(DeathKnightsPolicy, cells ?? throw new ArgumentNullException(nameof(cells)))
    {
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
}
