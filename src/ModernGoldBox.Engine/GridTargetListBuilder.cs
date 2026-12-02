namespace ModernGoldBox.Engine;

public static class GridTargetListBuilder
{
    public static IReadOnlyList<GridTargetEntry<T>> Build<T>(
        GridPoint origin,
        byte iconSize,
        int range,
        GridDirection filter,
        IEnumerable<GridTargetCandidate<T>> candidates,
        Func<GridPoint, int?> blockingLevel,
        int startClearance,
        bool ignoreTerrain = false)
    {
        ArgumentNullException.ThrowIfNull(candidates);
        ArgumentNullException.ThrowIfNull(blockingLevel);

        var entries = new List<GridTargetEntry<T>>();
        var sourceTiles = GridIconFootprint.GetTiles(
            origin,
            iconSize);
        foreach (var candidate in candidates)
        {
            if (candidate is null)
            {
                throw new ArgumentException(
                    "Target candidates cannot be null.",
                    nameof(candidates));
            }

            var found = false;
            var bestDistance = int.MaxValue;
            var bestSource = sourceTiles.FirstOrDefault();
            var bestTarget = GridPoint.Zero;
            foreach (var targetTile in GridIconFootprint.GetTiles(
                candidate.Position,
                candidate.IconSize))
            {
                foreach (var sourceTile in sourceTiles)
                {
                    if (!GridDirectionPolicy.IsToward(
                        sourceTile,
                        targetTile,
                        filter))
                    {
                        continue;
                    }

                    var line = GridLineWalker.Walk(
                        sourceTile,
                        targetTile,
                        range,
                        startClearance,
                        ignoreTerrain
                            ? _ => 0
                            : blockingLevel);
                    if (line.Reached &&
                        line.DoubledDistance < bestDistance)
                    {
                        found = true;
                        bestDistance = line.DoubledDistance;
                        bestSource = sourceTile;
                        bestTarget = targetTile;
                    }
                }
            }

            if (!found)
            {
                continue;
            }

            var direction = filter;
            if (direction is GridDirection.Center or GridDirection.Any)
            {
                direction = GridDirection.North;
                while (!GridDirectionPolicy.IsToward(
                    bestSource,
                    bestTarget,
                    direction))
                {
                    direction = (GridDirection)((byte)direction + 1);
                    if (direction > GridDirection.NorthWest)
                    {
                        throw new InvalidOperationException(
                            "No direction cone contains the selected target.");
                    }
                }
            }

            entries.Add(new(
                candidate.Target,
                bestDistance,
                direction));
        }

        SortTargets(entries);
        return entries;
    }

    private static void SortTargets<T>(
        List<GridTargetEntry<T>> entries)
    {
        for (var outer = 0; outer < entries.Count - 1; outer++)
        {
            for (var inner = outer + 1;
                 inner < entries.Count;
                 inner++)
            {
                var directionI = (int)entries[outer].Direction;
                var directionJ = (int)entries[inner].Direction;
                if (entries[inner].DoubledDistance <
                        entries[outer].DoubledDistance ||
                    entries[inner].DoubledDistance ==
                        entries[outer].DoubledDistance &&
                    directionJ < directionI &&
                    directionJ % 2 <= directionI % 2)
                {
                    (entries[outer], entries[inner]) =
                        (entries[inner], entries[outer]);
                }
            }
        }
    }
}
