using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// What a step of game time did. <see cref="Messages"/> holds, in the order
/// they were printed, the messages of the effect handlers that ran as
/// effects timed out.
/// </summary>
public sealed record CampTimeAdvance(
    GameClockAdvance Clock,
    IReadOnlyList<AgedEffect> ExpiredEffects,
    IReadOnlyList<NaturalHealing> NaturalHealing,
    IReadOnlyList<CreatureMessage> Messages);
