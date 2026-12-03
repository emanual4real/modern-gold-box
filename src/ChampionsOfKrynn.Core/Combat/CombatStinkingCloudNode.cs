using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatStinkingCloudNode(
    CharacterId Owner,
    byte InstanceId,
    CombatPosition Origin,
    IReadOnlyDictionary<CombatPosition, CombatTerrainKind> UnderlyingTerrain);
