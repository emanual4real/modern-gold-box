using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// A party member's <c>downedCreatures</c> entry (cbtmap.pas:556-563,
/// combatst.pas:780-785).
/// </summary>
/// <param name="Creature">The downed creature.</param>
/// <param name="Position">The cell the body lies on.</param>
/// <param name="UnderlyingTerrain">The kind of terrain the body covered.</param>
/// <param name="UnderlyingTerrainId">The entry's <c>terrain</c>: the cell's
/// source terrain index before the corpse was written, overlays included;
/// null when the arena map does not model raw terrain IDs.</param>
public sealed record CombatDownedBody(
    CharacterId Creature,
    CombatPosition Position,
    CombatTerrainKind UnderlyingTerrain,
    byte? UnderlyingTerrainId = null);
