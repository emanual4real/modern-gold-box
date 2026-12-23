namespace ModernGoldBox.Engine;

public static class GridDirectionPolicy
{
    public static bool IsToward(
        GridPoint start,
        GridPoint target,
        GridDirection direction,
        int width = 50,
        int height = 25)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (!IsInside(start, width, height) ||
            !IsInside(target, width, height))
        {
            return false;
        }

        if (direction is GridDirection.Any or GridDirection.Center)
        {
            return true;
        }

        if (!Enum.IsDefined(direction))
        {
            throw new ArgumentOutOfRangeException(
                nameof(direction),
                direction,
                "Direction must be cardinal, intercardinal, center, or any.");
        }

        var next = Step(start, direction);
        if (start == target || next == target)
        {
            return true;
        }

        var (nextX, nextY) = next;
        var (targetX, targetY) = target;
        return direction switch
        {
            GridDirection.North =>
                (targetX >= nextX &&
                    targetY <= nextX - targetX + nextY) ||
                (targetX <= nextX &&
                    targetY <= targetX - nextX + nextY),
            GridDirection.NorthEast =>
                (targetX >= nextX &&
                    targetY <= nextX - targetX + nextY) ||
                (targetX >= nextX + nextY - targetY &&
                    targetY <= nextY),
            GridDirection.East =>
                (targetX >= nextX + nextY - targetY &&
                    targetY <= nextY) ||
                (targetX >= nextX + targetY - nextY &&
                    targetY >= nextY),
            GridDirection.SouthEast =>
                (targetX >= nextX + targetY - nextY &&
                    targetY >= nextY) ||
                (targetX >= nextX &&
                    targetY >= targetX - nextX + nextY),
            GridDirection.South =>
                (targetX >= nextX &&
                    targetY >= targetX - nextX + nextY) ||
                (targetX <= nextX &&
                    targetY >= nextX - targetX + nextY),
            GridDirection.SouthWest =>
                (targetX <= nextX &&
                    targetY >= nextX - targetX + nextY) ||
                (targetX <= nextX + nextY - targetY &&
                    targetY >= nextY),
            GridDirection.West =>
                (targetX <= nextX + nextY - targetY &&
                    targetY >= nextY) ||
                (targetX <= nextX + targetY - nextY &&
                    targetY <= nextY),
            GridDirection.NorthWest =>
                (targetX <= nextX + targetY - nextY &&
                    targetY <= nextY) ||
                (targetX <= nextX &&
                    targetY <= targetX - nextX + nextY),
            _ => throw new InvalidOperationException(
                "Unsupported grid direction."),
        };
    }

    private static bool IsInside(
        GridPoint point,
        int width,
        int height) =>
        point.X >= 0 &&
        point.X < width &&
        point.Y >= 0 &&
        point.Y < height;

    private static GridPoint Step(
        GridPoint point,
        GridDirection direction) =>
        direction switch
        {
            GridDirection.North => point with { Y = point.Y - 1 },
            GridDirection.NorthEast =>
                new(point.X + 1, point.Y - 1),
            GridDirection.East => point with { X = point.X + 1 },
            GridDirection.SouthEast =>
                new(point.X + 1, point.Y + 1),
            GridDirection.South => point with { Y = point.Y + 1 },
            GridDirection.SouthWest =>
                new(point.X - 1, point.Y + 1),
            GridDirection.West => point with { X = point.X - 1 },
            GridDirection.NorthWest =>
                new(point.X - 1, point.Y - 1),
            _ => throw new InvalidOperationException(
                "Only directional steps can be resolved."),
        };
}
