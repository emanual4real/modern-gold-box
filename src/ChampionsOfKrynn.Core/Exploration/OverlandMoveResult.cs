namespace ChampionsOfKrynn.Core.Exploration;

public sealed record OverlandMoveResult(
    bool Moved,
    int PreviousX,
    int PreviousY,
    int X,
    int Y,
    int HoursAdvanced);
