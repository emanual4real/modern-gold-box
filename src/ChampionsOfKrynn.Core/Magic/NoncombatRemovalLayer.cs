using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// The part of a removal handler that needs RecalcStats outside combat,
/// for effects 23 and 30 (EffectHandlerDispatcher
/// .NoncombatRemovalNeedsOuterLayer). The portable half has already run in
/// EffectHandlerDispatcher.Call.
/// </summary>
internal static class NoncombatRemovalLayer
{
    public static bool Handles(EffectId id) =>
        id == KnownEffectIds.SpiritualHammer ||
        id == KnownEffectIds.Coughing;

    /// <returns>
    /// False when no <paramref name="statsRecalculation"/> (item catalog)
    /// was supplied, so the removal stays incomplete.
    /// </returns>
    /// <remarks>
    /// - 23 EffSpiritualHammer: RecalcStats after the hammer is taken
    ///   (effhndlr.pas:982); PORT DEFECT: skipped without an item catalog.
    /// - 30 EffCoughing: RecalcStats (effhndlr.pas:1026).
    ///   DECIDED (user, 2026-12-24, EH-3): DKK's cough worsens the armor
    ///   class only in a fight (effhndlr.pas:952-964, DKK); CoK's
    ///   (1027-1031) also does as it ends in camp.
    /// Any other id has no noncombat layer; true is returned.
    /// </remarks>
    public static bool Apply(
        Character character,
        EffectId id,
        Action<Character>? statsRecalculation)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!Handles(id))
        {
            return true;
        }
        statsRecalculation?.Invoke(character);
        return statsRecalculation is not null;
    }
}
