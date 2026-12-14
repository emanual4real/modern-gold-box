namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// charhlp.pas:965-971 PrintBottomLine: <paramref name="Text"/> on row 24
/// for PauseOnly, such as "Magic On" from a key read during a computer
/// turn (combatai.pas:623-625).
/// </summary>
public sealed record CombatBottomLineEvent(string Text) : CombatEvent;
