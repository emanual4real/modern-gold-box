using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatDownedBody(
    CharacterId Creature,
    CombatPosition Position,
    CombatTerrainKind UnderlyingTerrain);
