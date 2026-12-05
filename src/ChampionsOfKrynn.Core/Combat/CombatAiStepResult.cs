namespace ChampionsOfKrynn.Core.Combat;

public sealed record CombatAiStepResult(
    CombatPosition? Destination,
    byte Direction,
    bool CanStep,
    bool LeavesMap);
