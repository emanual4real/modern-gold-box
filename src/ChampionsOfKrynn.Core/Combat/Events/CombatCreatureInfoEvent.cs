namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// A call of charhlp.pas:606-641 CombatPrintCreatureInfo, which redraws the
/// side panel only while GDVars.panelDirty is set and then clears it.
/// <paramref name="MarkDirty"/> is the caller's panelDirty := 1 just before
/// (cbtacts.pas:898 and 911 MakeAttack; 524 after an attack of
/// opportunity; combat.pas:209 turn start; cbtacts.pas:1279-1281 a player's
/// cast).
/// </summary>
public sealed record CombatCreatureInfoEvent(
    CombatCreatureInfoSnapshot Info,
    bool MarkDirty = true) : CombatEvent;
