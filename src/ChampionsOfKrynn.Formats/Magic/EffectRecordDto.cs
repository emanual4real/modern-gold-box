using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Formats.Magic;

public sealed record EffectRecordDto(
    EffectId Id,
    ushort Duration,
    byte Strength,
    byte OnRemove,
    ReadOnlyMemory<byte> NextPointer);
