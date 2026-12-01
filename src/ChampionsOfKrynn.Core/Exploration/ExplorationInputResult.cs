namespace ChampionsOfKrynn.Core.Exploration;

public sealed record ExplorationInputResult(
    bool Finished,
    bool MovementRequested,
    OverlandFacing? Facing = null,
    OverlandMoveResult? Move = null);
