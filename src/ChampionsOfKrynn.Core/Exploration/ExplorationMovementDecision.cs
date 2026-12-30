using ModernGoldBox.Core.Exploration;

namespace ChampionsOfKrynn.Core.Exploration;

public sealed record ExplorationMovementDecision(
    MovementDisposition Disposition,
    byte BarrierType,
    DoorOptions? DoorOptions = null);
