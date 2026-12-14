namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatMoveResult(
    bool Moved,
    IReadOnlyList<CombatMoveAttack> Attacks,
    CombatTerrainEffectResult? TerrainEffects = null)
{
    /// <summary>The mover's cell before a step that was taken.</summary>
    public CombatPosition? From { get; init; }

    /// <summary>The mover's cell after a step that was taken.</summary>
    public CombatPosition? To { get; init; }
}
