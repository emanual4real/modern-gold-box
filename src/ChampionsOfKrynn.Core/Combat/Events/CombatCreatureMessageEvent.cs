using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// charhlp.pas PrintCreatureMessage in combat: the creature's name and a
/// message in the side panel, such as "sweeps" (cbtacts.pas:636) or
/// "is disrupted" (effhndlr.pas:2093).
/// </summary>
public sealed record CombatCreatureMessageEvent(
    CharacterId Creature,
    string Text) : CombatEvent;
