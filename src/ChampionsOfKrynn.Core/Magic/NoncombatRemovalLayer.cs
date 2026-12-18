using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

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
    /// - 30 EffCoughing (effhndlr.pas:1026-1031): RecalcStats, then acCur[1]
    ///   drops by 2 when above 52, else becomes 50, and acCur[0] takes it,
    ///   as CombatEffectLifecycleService does in combat.
    ///   SOURCE DEFECT (effhndlr.pas:1023-1025): 'is coughing' is printed
    ///   when combatAddr^.itemUseAllowed is nonzero, and both writes go
    ///   through combatAddr^, a nil or stale pointer outside combat; C# has
    ///   no such pointer, so there is no message.
    ///   PORT DEFECT (effhndlr.pas:1026): without an item catalog the armor
    ///   class is adjusted from the stored value, not a recalculated one.
    ///   Unimplemented: CombatPrintCreatureInfo for curChar
    ///   (effhndlr.pas:1032-1033), a combat panel the camp view does not
    ///   show.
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
        if (id == KnownEffectIds.Coughing)
        {
            var rear = CombatEffectLifecycleService.CoughedArmorClass(
                character.Runtime.RearArmorClass ??
                character.Progression.BaseArmorClass);
            character.Runtime.FrontArmorClass = rear;
            character.Runtime.RearArmorClass = rear;
        }
        return statsRecalculation is not null;
    }
}
