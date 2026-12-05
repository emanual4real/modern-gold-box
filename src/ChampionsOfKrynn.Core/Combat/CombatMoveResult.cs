namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatMoveResult(
    bool Moved,
    IReadOnlyList<CombatMoveAttack> Attacks,
    CombatTerrainEffectResult? TerrainEffects = null);
