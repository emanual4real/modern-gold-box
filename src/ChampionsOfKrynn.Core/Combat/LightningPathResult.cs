namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas:1835-1910 LightningPath: every creature the bolt struck, in
/// order, and how many times a wall turned it back.
/// </summary>
public sealed record LightningPathResult(
    IReadOnlyList<LightningAttackResult> Hits,
    int Bounces);
