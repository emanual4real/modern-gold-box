using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Core.Combat;

/// <param name="Moved">The step was accepted: its attacks of opportunity
/// were resolved and, unless they took the mover out of play, the mover
/// stepped (<see cref="From"/> and <see cref="To"/>).</param>
public sealed record CombatMoveResult(
    bool Moved,
    IReadOnlyList<CombatMoveAttack> Attacks,
    CombatTerrainEffectResult? TerrainEffects = null)
{
    /// <summary>The mover's cell before a step that was taken.</summary>
    public CombatPosition? From { get; init; }

    /// <summary>The mover's cell after a step that was taken.</summary>
    public CombatPosition? To { get; init; }

    /// <summary>
    /// The move's events in source order: the attacks of opportunity
    /// (cbtacts.pas:437-528), the step (<see cref="CombatMoveStepEvent"/>
    /// and its <see cref="CombatSoundCue.Step"/> sound, lines 391-431),
    /// then the guard attacks (line 432, 370-389).
    /// </summary>
    public IReadOnlyList<CombatEvent> Events { get; init; } = [];
}
