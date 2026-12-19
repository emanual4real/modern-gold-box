using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// effhndlr.pas:1589-1594 EffReflectSpell: BuildIconFacings(18), then
/// CombatAnimateMovingIcon flies the spell icon from the reflecting
/// creature's cell to the cell of the first spell target, after
/// spellTargets has been rewritten to the caster. Presentation only;
/// <paramref name="To"/> is the creature at that cell.
/// </summary>
public sealed record CombatReflectedSpellFlightEvent(
    CharacterId From,
    CharacterId To) : CombatEvent;
