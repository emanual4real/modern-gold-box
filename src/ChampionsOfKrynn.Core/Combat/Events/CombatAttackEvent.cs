using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// One cbtacts.pas ProcessAttackResult call (lines 299-336): the attack
/// line, the defender's name and either the hit text with
/// <paramref name="ShownDamage"/> or "and Misses". RollAttacks makes one
/// per hit, or one miss when no swing hit. <paramref name="DefenderGone"/>
/// is the defender's status check after InflictDamage (line 334): a Gone
/// defender's result text is not printed.
/// </summary>
public sealed record CombatAttackEvent(
    CharacterId Attacker,
    CharacterId Defender,
    CombatAttackManner Manner,
    bool Hit,
    byte ShownDamage,
    bool DefenderGone = false) : CombatEvent;
