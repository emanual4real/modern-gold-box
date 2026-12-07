using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclDamageApplication(
    CharacterId Target,
    int Damage,
    int Applied,
    bool Saved,
    bool Hit,
    string? Message);
