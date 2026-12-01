namespace ModernGoldBox.Engine;

public sealed class GridPathfinder
{
    private static readonly GridPoint[] Directions =
    [
        new(0, -1),
        new(1, -1),
        new(1, 0),
        new(1, 1),
        new(0, 1),
        new(-1, 1),
        new(-1, 0),
        new(-1, -1),
    ];

    public static GridPath Find(
        GridPoint start,
        GridPoint destination,
        Func<GridPoint, GridPoint, int?> movementCost,
        Func<GridPoint, bool>? isOccupied = null)
    {
        ArgumentNullException.ThrowIfNull(movementCost);
        var frontier = new PriorityQueue<GridPoint, int>();
        var previous = new Dictionary<GridPoint, GridPoint>();
        var costs = new Dictionary<GridPoint, int>
        {
            [start] = 0,
        };
        frontier.Enqueue(start, 0);
        while (frontier.TryDequeue(out var current, out _))
        {
            if (current == destination)
            {
                return BuildPath(previous, start, destination, costs[destination]);
            }

            foreach (var direction in Directions)
            {
                var next = new GridPoint(
                    current.X + direction.X,
                    current.Y + direction.Y);
                var stepCost = movementCost(current, next);
                if (stepCost is null or <= 0 ||
                    next != destination && isOccupied?.Invoke(next) == true)
                {
                    continue;
                }

                var nextCost = costs[current] + stepCost.Value;
                if (costs.TryGetValue(next, out var existing) && existing <= nextCost)
                {
                    continue;
                }

                costs[next] = nextCost;
                previous[next] = current;
                frontier.Enqueue(next, nextCost);
            }
        }

        return new([], 0);
    }

    private static GridPath BuildPath(
        IReadOnlyDictionary<GridPoint, GridPoint> previous,
        GridPoint start,
        GridPoint destination,
        int cost)
    {
        var points = new List<GridPoint> { destination };
        var current = destination;
        while (current != start)
        {
            current = previous[current];
            points.Add(current);
        }

        points.Reverse();
        return new(points, cost);
    }
}
