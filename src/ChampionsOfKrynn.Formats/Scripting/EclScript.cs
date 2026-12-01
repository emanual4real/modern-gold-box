namespace ChampionsOfKrynn.Formats.Scripting;

public sealed record EclScript(
    IReadOnlyList<ushort> EntryPoints,
    ReadOnlyMemory<byte> Code,
    int HeaderLength);
