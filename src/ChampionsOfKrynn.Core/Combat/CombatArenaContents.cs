namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// cbtmap.pas:249-258 GetArenaContents' outputs for one cell.
/// </summary>
/// <param name="Occupant">The creature whose icon covers the cell (the
/// source's <c>creatureIndex</c>); null for none or off the arena.</param>
/// <param name="TerrainId">The cell's source terrain index with the
/// combat overlays applied (acid pool 29, stinking cloud 30, corpse 31,
/// c_terr.pas:8-12); 0 off the 50x25 arena, as in the source; null when
/// the arena map does not model raw terrain IDs.</param>
public readonly record struct CombatArenaContents(
    CombatantState? Occupant,
    byte? TerrainId);
