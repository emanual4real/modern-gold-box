namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// magic.pas:984: CastSpell ends in combat with Border.ClearBox(0, 23, 39,
/// 23), erasing the "Item:" line of <see cref="CombatItemUsedEvent"/>.
/// </summary>
public sealed record CombatItemLineClearedEvent : CombatEvent;
