using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed record ExplorationLoopResult(
    ExplorationMovementDecision Movement,
    ExplorationMoveResult? Move = null,
    DoorActionResult? Door = null,
    EclCoordinatorResult? Search = null,
    byte MovementLock = 0,
    EclCoordinatorResult? MapEvent = null);
