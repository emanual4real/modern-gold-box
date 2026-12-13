using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Events;

/// <summary>
/// One cbtacts.pas ProcessAttackResult call (lines 299-336): the attack
/// line, the defender's name and either the hit text with
/// <paramref name="ShownDamage"/> or "and Misses". RollAttacks makes one
/// per hit, or one miss when no swing hit.
/// </summary>
public sealed record CombatAttackEvent(
    CharacterId Attacker,
    CharacterId Defender,
    CombatAttackManner Manner,
    bool Hit,
    byte ShownDamage) : CombatEvent;
