namespace ChampionsOfKrynn.Formats.Presentation;

public sealed record WallSetDefinition(
    byte SourceId,
    ushort SymbolSetId,
    IReadOnlyList<byte[]> Blocks,
    int SymbolShift = 0);
