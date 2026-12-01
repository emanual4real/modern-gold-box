using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampRestResult(
    int Minutes,
    bool Interrupted,
    int ElapsedMinutes,
    IReadOnlyList<CampSpellCompletion> Completions);
