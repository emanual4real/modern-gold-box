namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatTerrainDefinition(
    byte MovementCost,
    byte Clearance,
    byte Blocking,
    byte TileId);
