namespace ChampionsOfKrynn.Core.Combat;

public static class SourceWildernessTerrainCatalog
{
    public static byte Get(byte terrainType)
    {
        if (terrainType > 31)
        {
            throw new ArgumentOutOfRangeException(
                nameof(terrainType),
                "Wilderness terrain types are 0 through 31.");
        }

        return Classes[terrainType];
    }

    private static byte[] Classes { get; } =
    [
        0x00, 0x18, 0x11, 0x15, 0x01, 0x01, 0x60, 0x14,
        0x08, 0x01, 0x00, 0x21, 0x71, 0x09, 0x06, 0x04,
        0x01, 0x09, 0x09, 0x08, 0x59, 0x00, 0x11, 0x11,
        0x00, 0x00, 0x01, 0x11, 0x00, 0x00, 0x20, 0x20,
    ];
}
