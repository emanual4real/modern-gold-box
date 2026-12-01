using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatRoundResult(
    CombatOutcome Outcome,
    int Round,
    int PlayerSurvivors,
    int EnemySurvivors,
    IReadOnlyList<AgedEffect> ExpiredEffects)
{
    public bool Complete => Outcome != CombatOutcome.Continuing;
}
