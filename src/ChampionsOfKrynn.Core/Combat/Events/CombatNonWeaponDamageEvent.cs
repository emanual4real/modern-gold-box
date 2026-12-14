using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// fxengine.pas:989-1003 InflictNonWeaponDamage: an in-play creature
/// taking <paramref name="Damage"/> (GDVars.currentDamage, after
/// conditions 6 and 20 and the save) prints "takes N points of damage"
/// with its element through PrintNameStringAnim(cr, 0, s): the damage
/// flash (icon slot 23) and damageSnd, the text left on the panel from
/// row 10, and PauseOnly. <paramref name="ElementMask"/> is
/// GDVars.elementMask, which picks the "from ..." suffix.
/// </summary>
public sealed record CombatNonWeaponDamageEvent(
    CharacterId Creature,
    byte Damage,
    byte ElementMask) : CombatEvent;
