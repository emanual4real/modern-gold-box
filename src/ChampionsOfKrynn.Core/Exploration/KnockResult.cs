using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed record KnockResult(
    bool Opened,
    CharacterId? Caster,
    byte? Slot);
