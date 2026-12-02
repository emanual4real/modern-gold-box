namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSweepAttackResult(
    IReadOnlyList<(CombatantState Target, CombatAttackResult Result)> Attacks);
