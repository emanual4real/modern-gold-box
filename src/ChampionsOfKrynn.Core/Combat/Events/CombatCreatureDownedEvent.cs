using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtmap.pas:516-574 CreatureDowned in combat: the view scrolls to the
/// creature unless its icon is wholly visible, the icon is erased, the
/// skull flashes over its footprint (sound soundIds[1], nine 10 ms frames),
/// PauseOnly holds the last frame, and the cell is redrawn (a party
/// member's as a corpse). Recorded by <see cref="CombatSession"/> for every
/// source caller: ProcessAttackResult (cbtacts.pas:358-360), KillCreature
/// (fxengine.pas:256-257), InflictNonWeaponDamage (fxengine.pas:1024-1026),
/// ProcessExplodingCreatures (fxengine.pas:1133-1135) and turn undead's
/// destroy branch (cbtacts.pas:713-714).
/// </summary>
public sealed record CombatCreatureDownedEvent(CharacterId Creature) : CombatEvent;
