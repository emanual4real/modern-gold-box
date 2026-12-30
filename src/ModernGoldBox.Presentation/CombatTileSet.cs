namespace ModernGoldBox.Presentation;

/// <summary>
/// The arena's tiles by their numbers (the Load24x24Set calls of CoK's and Pool of Radiance's combat maps): the ground set from
/// number 0 and RANDCOM's tiles from number 34.
/// </summary>
public static class CombatTileSet
{
    public const int FirstRandomTile = 34;
    public const int Count = 40;

    /// <summary>A number neither set fills, and a set the game does not have, gives a black tile.</summary>
    /// <param name="groundCount">How many of the ground set's tiles are used.</param>
    public static IReadOnlyList<byte[]> Compose(
        IReadOnlyList<byte[]>? ground, int groundCount, IReadOnlyList<byte[]>? random)
    {
        var tiles = new byte[Count][];
        var blank = new byte[CombatTilePixels * CombatTilePixels];
        Array.Fill(tiles, blank);
        Copy(ground, 0, groundCount);
        Copy(random, FirstRandomTile, Count - FirstRandomTile);
        return tiles;

        void Copy(IReadOnlyList<byte[]>? set, int first, int count)
        {
            for (var index = 0; set is not null && index < count && index < set.Count; index++)
            {
                tiles[first + index] = set[index];
            }
        }
    }

    private const int CombatTilePixels = 24;
}
