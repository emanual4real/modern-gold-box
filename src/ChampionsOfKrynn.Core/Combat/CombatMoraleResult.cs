namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatMoraleResult(
    CombatMoraleOutcome Outcome,
    int Morale,
    int OwnHitPointLossPercent,
    int HostileHitPointPercent,
    bool GroupCheckApplied);
