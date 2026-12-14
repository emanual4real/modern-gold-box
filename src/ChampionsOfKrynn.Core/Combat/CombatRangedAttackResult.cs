namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatRangedAttackResult(
    CombatAttackResult Attack,
    int DoubledDistance,
    int RangePenalty,
    int AmmunitionConsumed,
    bool ItemRemoved = false);
