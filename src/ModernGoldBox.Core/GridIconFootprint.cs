namespace ModernGoldBox.Engine;

public static class GridIconFootprint
{
    public static IReadOnlyList<GridPoint> GetTiles(
        GridPoint origin,
        byte iconSize)
    {
        var tiles = new List<GridPoint>();
        if (iconSize == 0)
        {
            return tiles;
        }

        if (iconSize is < 1 or > 4)
        {
            throw new ArgumentOutOfRangeException(
                nameof(iconSize),
                iconSize,
                "Icon size must be 0 through 4.");
        }

        tiles.Add(origin);
        if (iconSize == 2)
        {
            tiles.Add(new(origin.X, origin.Y + 1));
        }
        else if (iconSize == 3)
        {
            tiles.Add(new(origin.X + 1, origin.Y));
        }
        else if (iconSize == 4)
        {
            tiles.Add(new(origin.X + 1, origin.Y));
            tiles.Add(new(origin.X, origin.Y + 1));
            tiles.Add(new(origin.X + 1, origin.Y + 1));
        }

        return tiles;
    }
}
