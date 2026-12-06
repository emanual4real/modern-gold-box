namespace ChampionsOfKrynn.Core.Magic;

public sealed record EffectCureResult(
    bool Cured,
    string? Message);
