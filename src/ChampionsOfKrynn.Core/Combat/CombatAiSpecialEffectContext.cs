namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAiSpecialEffectContext(
    CombatPosition Aim,
    IReadOnlyList<CombatantState> Targets);
