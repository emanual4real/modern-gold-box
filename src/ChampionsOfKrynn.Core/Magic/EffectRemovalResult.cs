namespace ChampionsOfKrynn.Core.Magic;

/// <param name="HandlerIncomplete">
/// The removal handler did not run, or part of it could not for want of dice or an item catalog.
/// </param>
/// <param name="Messages">What the handler printed outside a fight, in order; empty in one, whose engine reports its own.</param>
public sealed record EffectRemovalResult(
    bool Removed,
    ActiveEffect? Effect,
    bool HandlerApplied,
    bool HandlerIncomplete,
    IReadOnlyList<CreatureMessage> Messages)
{
}
