using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed record AgedEffect(
    CharacterId Character,
    EffectId Id,
    byte Strength,
    byte OnRemove,
    bool HandlerApplied = false,
    int DamageApplied = 0,
    bool HandlerIncomplete = false);
