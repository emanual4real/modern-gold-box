using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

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

    /// <summary>
    /// The carries of the minute EndOfRound adds to the game clock
    /// (combat.pas:373), or null when the session keeps no clock. A carry
    /// out of the hours into a new day redraws the clock ornaments
    /// (gametime.pas:174).
    /// </summary>
    public GameClockAdvance? ClockAdvance { get; init; }
}
