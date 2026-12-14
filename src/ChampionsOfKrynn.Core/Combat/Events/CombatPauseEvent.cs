namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// textrend.pas:514-517 PauseOnly: the screen holds for gameDelay × 100 ms,
/// such as after KillCreature's CreatureDowned (fxengine.pas:258) or
/// "turns undead..." (cbtacts.pas:690).
/// </summary>
public sealed record CombatPauseEvent : CombatEvent;
