using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// cbtacts.pas:337-344: damage to a creature casting a spell prints
/// "lost a spell" and loses it.
/// </summary>
public sealed record CombatSpellLostEvent(CharacterId Creature) : CombatEvent;
