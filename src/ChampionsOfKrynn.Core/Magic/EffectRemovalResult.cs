using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

/// <param name="HandlerIncomplete">
/// The removal handler did not run, or part of it needs the combat layer
/// (<see cref="EffectHandlerDispatcher.RemovalNeedsOuterLayer"/>). This is
/// the flag a removal in combat reads.
/// </param>
public sealed record EffectRemovalResult(
    bool Removed,
    ActiveEffect? Effect,
    bool HandlerApplied,
    bool HandlerIncomplete)
{
    /// <summary>
    /// <see cref="HandlerIncomplete"/> for a removal outside combat: the
    /// handler did not run, or part of it needs a noncombat outer layer
    /// (<see cref="EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer"/>).
    /// The combat-only layers of 11, 21, 27, 31, 51-53, 106, 107, 111, 40
    /// and 117 have nothing to act on outside combat, so they do not count.
    /// </summary>
    public bool NoncombatHandlerIncomplete =>
        HandlerIncomplete &&
        (!HandlerApplied ||
         Effect is null ||
         EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer(Effect.Id));
}
