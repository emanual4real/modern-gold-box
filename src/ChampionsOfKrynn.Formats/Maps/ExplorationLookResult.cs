namespace ChampionsOfKrynn.Formats.Maps;

public sealed record ExplorationLookResult(
    ushort EntryPoint,
    bool SearchActive,
    bool LookPending);
