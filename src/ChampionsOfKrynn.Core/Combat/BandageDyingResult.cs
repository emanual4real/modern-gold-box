using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

public sealed record BandageDyingResult(
    bool Found,
    Character? Bandaged);
