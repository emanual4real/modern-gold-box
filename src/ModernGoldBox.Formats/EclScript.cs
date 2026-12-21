namespace ModernGoldBox.Formats;

public sealed record EclScript(
    IReadOnlyList<ushort> EntryPoints,
    ReadOnlyMemory<byte> Code,
    int HeaderLength);
