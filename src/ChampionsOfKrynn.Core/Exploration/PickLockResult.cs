using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed record PickLockResult(
    bool Opened,
    CharacterId? SuccessfulCharacter,
    IReadOnlyList<int> Rolls);
