using ChampionsOfKrynn.Core.Combat.Events;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// The observable half of effhndlr.pas:1579-1597 EffReflectSpell, run when
/// the effect reflects a spell (a d10 of 1 with spell area below 8, or
/// area above 14). The callers move the spell's target to the caster
/// themselves (the rewrite of spellTargets and targetX/targetY, lines
/// 1585-1588, 1595).
/// </summary>
internal static class ReflectSpellEffect
{
    /// <remarks>
    /// PORT DEFECT (effhndlr.pas:1590-1594): the flight ends at
    /// spellTargets[1]. The port reflects one target at a time, so the
    /// flight always ends at the caster; the source ends it at another
    /// creature when the reflecting one was not the first target of an
    /// area spell.
    /// </remarks>
    public static void Record(
        CombatSession? session,
        CombatantState reflector,
        CombatantState caster)
    {
        if (session is null)
        {
            return;
        }

        // Line 1584: PrintCreatureMessage(creature, 'reflects the spell',
        // 10, False): row 10, no pause.
        session.RecordEvent(new CombatCreatureMessageEvent(
            reflector.Character.Identity.Id,
            "reflects the spell"));
        session.RecordEvent(new CombatReflectedSpellFlightEvent(
            reflector.Character.Identity.Id,
            caster.Character.Identity.Id));
    }
}
