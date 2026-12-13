using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtmap.pas:516-574 CreatureDowned: the creature leaves the arena with
/// the skull flash. Raised when it is still out of play and not Exploded
/// after its hit-point-zero effects (cbtacts.pas:358-361,
/// fxengine.pas:256-257).
/// </summary>
public sealed record CombatCreatureDownedEvent(CharacterId Creature) : CombatEvent;
