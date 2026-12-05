namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatTurnPreparationResult(
    IReadOnlyList<CombatEffectConditionResult> Conditions,
    bool CanAct);
