namespace ChampionsOfKrynn.Core.Combat;

public sealed record LightningPathResult(
    IReadOnlyList<LightningAttackResult> Hits,
    bool Bounced,
    int DistanceSpent);
