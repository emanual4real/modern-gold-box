namespace ChampionsOfKrynn.Core.Magic;

public sealed record SavingThrowResult(
    bool Saved,
    int Roll,
    int AdjustedRoll);
