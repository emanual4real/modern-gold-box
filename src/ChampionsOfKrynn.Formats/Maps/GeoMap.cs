namespace ChampionsOfKrynn.Formats.Maps;

public sealed record GeoMap(
    ReadOnlyMemory<byte> NorthEastWalls,
    ReadOnlyMemory<byte> SouthWestWalls,
    ReadOnlyMemory<byte> Events,
    ReadOnlyMemory<byte> Barriers);
