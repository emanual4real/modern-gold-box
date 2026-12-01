namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatRoundResult(
    CombatOutcome Outcome,
    int Round,
    int PlayerSurvivors,
    int EnemySurvivors)
{
    public bool Complete => Outcome != CombatOutcome.Continuing;
}
