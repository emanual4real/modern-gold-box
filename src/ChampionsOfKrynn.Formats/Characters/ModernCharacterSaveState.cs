namespace ChampionsOfKrynn.Formats.Characters;

public sealed record ModernCharacterSaveState(
    int Version,
    IReadOnlyList<long> Clock,
    int NaturalHealingElapsedMinutes,
    int SaveCountSinceChallenge,
    IReadOnlyDictionary<int, int> SpellPreparationElapsedMinutes);
