using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// fxengine.pas:1035-1053 AddEffectWithMessage for a taken effect in
/// combat: PrintNameStringAnim (charhlp.pas:1245-1288) prints the
/// creature's name and <paramref name="Text"/> from row 10 with the
/// icon-slot 22 effect flash, then ClearMessageWindow. Used for YellTaunt's
/// "wants to kill" (fxengine.pas:230-243).
/// </summary>
public sealed record CombatEffectMessageEvent(
    CharacterId Creature,
    string Text) : CombatEvent;
