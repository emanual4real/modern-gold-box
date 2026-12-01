using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Camp;

public sealed record NaturalHealing(
    CharacterId Character,
    int HitPointsRestored);
