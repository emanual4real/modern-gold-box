using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatRoundResult(
    CombatOutcome Outcome,
    int Round,
    int PlayerSurvivors,
    int EnemySurvivors,
    IReadOnlyList<AgedEffect> ExpiredEffects,
    IReadOnlyList<CombatTerrainEffectResult>? TerrainEffects = null,
    IReadOnlyList<CombatEffectConditionResult>? ConditionEffects = null,
    BandageDyingResult? DyingPartyMember = null)
{
    public bool Complete => Outcome != CombatOutcome.Continuing;

    /// <summary>
    /// Events recorded during the round's end processing (CreatureDowned,
    /// "explodes."), in source order, for presentation after the round's
    /// last action.
    /// </summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = [];
}
