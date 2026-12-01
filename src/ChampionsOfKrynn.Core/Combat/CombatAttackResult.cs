using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAttackResult(
    bool Hit,
    int AttackRoll,
    int DamageRolled,
    int DamageApplied,
    CreatureStatus DefenderStatus,
    byte Overkill,
    int AttacksAttempted = 1,
    int Hits = 0);
