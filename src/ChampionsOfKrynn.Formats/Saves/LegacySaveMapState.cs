namespace ChampionsOfKrynn.Formats.Saves;

public sealed record LegacySaveMapState(
    sbyte X,
    sbyte Y,
    byte Facing,
    byte WallAhead,
    byte Event);
