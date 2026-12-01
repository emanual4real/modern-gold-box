namespace ChampionsOfKrynn.Core.Magic;

public sealed record SpellDefinition(
    SpellId Id,
    byte Level,
    byte CastClass = 0,
    string Name = "");
