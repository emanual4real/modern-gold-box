namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// One observable step of a combat action, in the order the source
/// produces it. Rules code appends events; presentation reads them to
/// print messages, play sounds and animate without re-deriving the rules.
/// </summary>
public abstract record CombatEvent;
