using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

public sealed record CampTimeAdvance(
    GameClockAdvance Clock,
    IReadOnlyList<AgedEffect> ExpiredEffects,
    IReadOnlyList<NaturalHealing> NaturalHealing);
