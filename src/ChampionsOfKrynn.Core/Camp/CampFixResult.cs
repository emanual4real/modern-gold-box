namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampFixResult(
    int MissingHitPoints,
    int HealingRolled,
    int HealingApplied,
    int RestMinutes,
    bool Interrupted);
