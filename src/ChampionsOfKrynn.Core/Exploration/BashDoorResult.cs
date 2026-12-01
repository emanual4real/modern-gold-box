using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed record BashDoorResult(
    bool Opened,
    CharacterId? SuccessfulCharacter,
    IReadOnlyList<int> Rolls);
