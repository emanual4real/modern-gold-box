using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Maps;

public sealed record ExplorationSearchRunResult(
    EclCoordinatorResult Script,
    bool SearchActive,
    bool LookPending);
