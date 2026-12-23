namespace ModernGoldBox.Engine;

public sealed class GridLineWalker
{
    public static GridLineResult Walk(
        GridPoint start,
        GridPoint destination,
        int range,
        int startClearance,
        Func<GridPoint, int?> blockingLevel)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(range);
        ArgumentOutOfRangeException.ThrowIfNegative(startClearance);
        ArgumentNullException.ThrowIfNull(blockingLevel);

        var deltaX = Math.Abs(destination.X - start.X);
        var deltaY = Math.Abs(destination.Y - start.Y);
        var stepX = Math.Sign(destination.X - start.X);
        var stepY = Math.Sign(destination.Y - start.Y);
        var error = 0;
        var distance = 0;
        var maximumDistance = range * 2 + 1;
        var current = start;
        var points = new List<GridPoint> { current };
        while (true)
        {
            var blocking = blockingLevel(current);
            if (blocking is null ||
                blocking > startClearance ||
                distance > maximumDistance)
            {
                return new(false, current, distance, points);
            }

            var previous = current;
            if (deltaX >= deltaY)
            {
                if (current.X == destination.X)
                {
                    return new(true, current, distance, points);
                }

                current = new(current.X + stepX, current.Y);
                error += deltaY * 2;
                distance += 2;
                if (error >= deltaX)
                {
                    error -= deltaX * 2;
                    current = new(current.X, current.Y + stepY);
                    distance++;
                }
            }
            else
            {
                if (current.Y == destination.Y)
                {
                    return new(true, current, distance, points);
                }

                current = new(current.X, current.Y + stepY);
                error += deltaX * 2;
                distance += 2;
                if (error >= deltaY)
                {
                    error -= deltaY * 2;
                    current = new(current.X + stepX, current.Y);
                    distance++;
                }
            }

            if (current == previous)
            {
                return new(false, current, distance, points);
            }

            points.Add(current);
        }
    }
}
