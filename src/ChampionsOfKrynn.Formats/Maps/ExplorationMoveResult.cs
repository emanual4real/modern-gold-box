namespace ChampionsOfKrynn.Formats.Maps;

public sealed record ExplorationMoveResult(
    bool Moved,
    bool LeaveMap,
    int X,
    int Y,
    byte Event);
