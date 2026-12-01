namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatFleeResult(
    bool Escaped,
    int CreatureMovement,
    int EnemyMovement);
