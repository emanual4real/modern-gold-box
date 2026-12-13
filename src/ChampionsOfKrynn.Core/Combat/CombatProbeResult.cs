namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// cbtmap.pas:468-514 ProbeDirection's outputs for a creature's footprint
/// shifted one step.
/// </summary>
/// <param name="Occupant">Another creature on any shifted tile (the last
/// one found, in tile order); the prober itself is ignored.</param>
/// <param name="LeavesArena">A shifted tile is off the arena (the source's
/// terrain index 0).</param>
/// <param name="MovementCost">The terrain movement cost of the costliest
/// shifted tile, stinking clouds and acid pools excluded; the default
/// terrain 23's cost when no other tile counts; null for impassable
/// terrain or when <paramref name="LeavesArena"/> is set.</param>
/// <param name="StinkingCloud">A shifted tile holds a stinking cloud (the
/// source's <c>adjacentCorpse</c> output).</param>
/// <param name="AcidPool">A shifted tile holds an acid pool (the source's
/// <c>adjacentWater</c> output).</param>
public readonly record struct CombatProbeResult(
    CombatantState? Occupant,
    bool LeavesArena,
    int? MovementCost,
    bool StinkingCloud,
    bool AcidPool);
