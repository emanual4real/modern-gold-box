using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAcidPoolNode(
    CharacterId Owner,
    byte InstanceId,
    CombatPosition Position,
    CombatTerrainKind UnderlyingTerrain);
