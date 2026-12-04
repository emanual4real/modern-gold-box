using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record EffectRemovalResult(
    bool Removed,
    ActiveEffect? Effect,
    bool HandlerApplied,
    bool HandlerIncomplete);
