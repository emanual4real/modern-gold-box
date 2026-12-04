namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatSpellTargetCollectionResult(
    IReadOnlyList<CombatantState> Targets,
    CombatPosition Endpoint);
