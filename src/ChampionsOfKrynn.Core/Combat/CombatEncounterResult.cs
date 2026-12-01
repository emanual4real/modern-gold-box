namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatEncounterResult(
    CombatEndResult Outcome,
    IReadOnlyList<CombatEncounterAction> Actions,
    IReadOnlyList<CombatRoundResult> Rounds);
