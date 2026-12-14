namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// charhlp.pas ClearMessageWindow: the side-panel message rows are
/// cleared, such as at the end of KillCreature (fxengine.pas:259) or after
/// each creature turned undead (cbtacts.pas:725).
/// </summary>
public sealed record CombatMessageWindowClearedEvent : CombatEvent;
